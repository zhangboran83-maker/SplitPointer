using System;
using System.Threading;
using System.Drawing;

// Exercise the real IPC objects without opening a form or hooking input.
internal static class AgentLinkTests
{
    static int tests;
    static void Test(bool ok)
    {
        tests++;if(!ok)throw new Exception("Agent test "+tests);
    }
    static int Main()
    {
        AgentRequest request;
        string id=Guid.NewGuid().ToString("N");
        string[] args={"move",id,"41","73","-2560","740"};
        foreach(string op in new[]{"move","click","double","right","up","down"}){
            args[0]=op;
            Test(AgentRequest.Parse(args,out request)&&request.Point.X==-2560);
        }
        args[0]="sendkeys";Test(!AgentRequest.Parse(args,out request));
        args[0]="click";args[3]="0";Test(!AgentRequest.Parse(args,out request));
        args[3]="73";args[2]="4294967296";Test(!AgentRequest.Parse(args,out request));
        args[2]="41";Test(AgentRequest.Parse(args,out request));
        request.Created=unchecked(Environment.TickCount-1300);Test(!request.Fresh);
        using(var owner=new AgentLink(id,true))
        using(var host=new AgentLink(id,false))
        using(var other=new AgentLink(Guid.NewGuid().ToString("N"),true)){
            Test(!host.Live&&owner.Send(request)==AgentResult.Closed);
            host.Open();Test(owner.Live&&!other.Live&&owner.Remaining>170000);
            owner.StartAck.Set();Test(host.StartAck.WaitOne(0));
            int received=0;
            var worker=new Thread(delegate(){
                while(!host.Stop.WaitOne(1)){
                    host.Poll(delegate(AgentRequest r){
                        Interlocked.Increment(ref received);
                        return r.Valid&&r.Fresh&&r.Point==new Point(-2560,740)&&r.Window.ToInt64()==41&&
                            r.Pid==73&&r.Op==AgentOp.Click?AgentResult.Delivered:AgentResult.Invalid;
                    });
                }
                host.Finish();
            }){IsBackground=true};
            worker.Start();
            for(int i=0;i<25;i++)Test(owner.Send(request)==AgentResult.Delivered);
            Test(received==25);
            other.Stop.Set();Test(owner.Live);
            owner.Stop.Set();Test(owner.Done.WaitOne(2000)&&!owner.Live&&worker.Join(2000));
            Test(owner.Send(request)==AgentResult.Closed&&received==25);
        }
        try{using(var stale=new AgentLink(id,false)){return 1;}}
        catch(System.IO.FileNotFoundException){Test(true);}
        using(var orphan=new AgentLink(Guid.NewGuid().ToString("N"),true)){
            orphan.Open();
            Test(orphan.Send(request)==AgentResult.Uncertain&&!orphan.Live);
            Test(orphan.Send(request)==AgentResult.Closed);
        }
        Console.WriteLine("PASS: "+tests+" agent lifecycle and command checks. No hardware input.");
        return 0;
    }
}
