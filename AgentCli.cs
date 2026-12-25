using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

internal static class AgentCli
{
    static int Fail(string error)
    {
        Console.WriteLine("{\"ok\":false,\"error\":\""+error+"\"}");
        return 1;
    }
    static int Ok(string fields)
    {
        Console.WriteLine("{\"ok\":true,"+fields+"}");
        return 0;
    }
    static bool Busy()
    {
        Mutex m;
        if(!Mutex.TryOpenExisting(AgentLink.Singleton,out m))return false;
        m.Dispose();return true;
    }
    static int Start()
    {
        if(Busy())return Fail("busy");
        string id=Guid.NewGuid().ToString("N");
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        string app=Path.Combine(dir,"Desktop.exe");
        if(!File.Exists(app))return Fail("missing_desktop");
        using(var link=new AgentLink(id,true))
        // Launch the fixed local GUI executable without inheriting a CLI
        // client's redirected output pipe (which would postpone EOF until stop).
        using(var host=Process.Start(new ProcessStartInfo(app,"--agent "+id){
            UseShellExecute=true,WorkingDirectory=dir,ErrorDialog=false
        })){
            var clock=Stopwatch.StartNew();
            while(clock.ElapsedMilliseconds<6000){
                if(host.HasExited){
                    switch(host.ExitCode){
                        case 2:return Fail("busy");
                        case 3:return Fail("session_unavailable");
                        case 11:return Fail("keys_held");
                        case 12:return Fail("no_desktop");
                        case 13:return Fail("foreground_busy");
                        case 14:return Fail("hook_unavailable");
                        default:return Fail("desktop_unavailable_"+host.ExitCode);
                    }
                }
                if(link.Ready.WaitOne(40)&&link.Live){
                    int result=Ok("\"session\":\""+id+"\",\"seconds\":"+AgentLink.Duration/1000+",\"pid\":"+host.Id);
                    link.StartAck.Set();
                    return result;
                }
            }
            link.Stop.Set();return Fail("start_timeout");
        }
    }
    static int Run(string[] args)
    {
        if(args.Length==0 || args[0]=="help")
            return Ok("\"usage\":\"status [session] | windows process | window hwnd | at X Y | start | move|click|right|double|up|down session hwnd pid X Y | stop session\"");
        if(args[0]=="at"||args[0]=="window"||args[0]=="windows")return AgentTarget.Inspect(args);
        if(args.Length==1&&args[0]=="status")
            return Ok("\"state\":\""+(Busy()?"busy":"idle")+"\",\"version\":\"0.6.0\"");
        if(args.Length==1&&args[0]=="start")return Start();
        bool status=args.Length==2&&args[0]=="status", stop=args.Length==2&&args[0]=="stop";
        AgentRequest request=new AgentRequest();
        if(!status&&!stop&&!AgentRequest.Parse(args,out request))return Fail("invalid_arguments");
        using(var link=new AgentLink(args[1],false)){
            if(stop){
                link.Stop.Set();
                return link.Done.WaitOne(3000)?Ok("\"state\":\"stopped\""):Fail("stop_unconfirmed");
            }
            if(!link.Live)return Fail("closed");
            if(status)return Ok("\"state\":\"active\",\"remainingMs\":"+link.Remaining);
            AgentResult sent=link.Send(request);
            return sent==AgentResult.Delivered?Ok("\"input\":\"delivered\""):Fail(sent.ToString());
        }
    }
    static int Main(string[] args)
    {
        try{
            Native.SetProcessDpiAwarenessContext(new IntPtr(-4));
            return Run(args);
        }
        catch(FileNotFoundException){return Fail("session_not_found");}
        catch(WaitHandleCannotBeOpenedException){return Fail("session_not_found");}
        catch(ArgumentException){return Fail("invalid_arguments");}
        catch(UnauthorizedAccessException){return Fail("access_denied");}
        catch(Exception){return Fail("controller_error");}
    }
}
