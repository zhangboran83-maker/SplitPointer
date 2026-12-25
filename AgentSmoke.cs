using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;

// Optional interactive integration test. All input targets this window only.
// Never run as part of the build. Use an empty area on the secondary display.
internal sealed class AgentSmoke : Form
{
    readonly string exe;
    int left,right,doubles,wheels,net;
    int result=1;
    bool outputOpen;
    AgentSmoke(string path)
    {
        exe=path;
        Text="SplitPointer test";
        StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;TopMost=true;ClientSize=new Size(360,130);
        BackColor=Color.FromArgb(18,67,114);
        ForeColor=Color.White;
        var area=Array.Find(Screen.AllScreens,s=>!s.Primary).WorkingArea;
        Location=new Point(area.Left+90,area.Top+110);
        Shown+=delegate{var work=new Thread(Run){IsBackground=true};work.Start();};
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override void OnPaint(PaintEventArgs e)
    {
        using(var font=new Font("Microsoft YaHei UI",13)){
            e.Graphics.DrawString("SplitPointer  ·  B 输入自测\n仅测试此窗口    Esc 急停",font,Brushes.White,38,36);
        }
    }
    protected override void WndProc(ref Message m)
    {
        switch(m.Msg){
            case 0x21:m.Result=new IntPtr(3);return;
            case 0x202:Interlocked.Increment(ref left);break;
            case 0x203:Interlocked.Increment(ref doubles);break;
            case 0x205:Interlocked.Increment(ref right);break;
            case 0x20A:
                Interlocked.Increment(ref wheels);Interlocked.Add(ref net,(short)((long)m.WParam>>16));break;
        }
        base.WndProc(ref m);
    }
    class Response
    {
        public bool ok{get;set;}
        public string session{get;set;}
        public string error{get;set;}
        public string state{get;set;}
        public long hwnd{get;set;}
        public int pid{get;set;}
    }
    Response Call(string args,string error=null)
    {
        using(var p=Process.Start(new ProcessStartInfo(exe,args){
            RedirectStandardOutput=true,UseShellExecute=false,CreateNoWindow=true
        })){
            if(!p.WaitForExit(9000))throw new Exception("CLI timeout");
            var r=new JavaScriptSerializer().Deserialize<Response>(p.StandardOutput.ReadLine());
            if(!p.StandardOutput.ReadToEndAsync().Wait(500))outputOpen=true;
            string op=args.Split(' ')[0];
            Console.WriteLine(op+" "+(r.ok?(r.state??"ok"):r.error));
            if((error==null)!=r.ok||r.error!=error)throw new Exception("Unexpected response to "+op);
            return r;
        }
    }
    void Run()
    {
        string id=null;
        try{
            int pid=Process.GetCurrentProcess().Id;
            long h=(long)Invoke(new Func<long>(()=>Handle.ToInt64()));
            Point pt=(Point)Invoke(new Func<Point>(()=>PointToScreen(new Point(60,70))));
            string xy=" "+pt.X+" "+pt.Y;
            string target=" "+h+" "+pid+xy;
            var at=Call("at"+xy);
            if(at.hwnd!=h||at.pid!=pid||Call("window "+h).pid!=pid)throw new Exception("Occluded");
            if(Call("status").state!="idle")throw new Exception("Busy");
            id=Call("start").session;
            if(outputOpen)throw new Exception("CLI pipe still open");
            Call("start","busy");
            Call("status "+id);
            Call("move "+Guid.NewGuid().ToString("N")+target,"session_not_found");
            Call("click "+id+" "+h+" "+(pid+1)+xy,"TargetChanged");
            Call("move "+id+target);
            Call("click "+id+target);
            Call("right "+id+target);
            Call("down "+id+target);
            Call("up "+id+target);
            Call("double "+id+" "+h+" "+pid+" "+(pt.X+170)+" "+pt.Y);
            Thread.Sleep(120);
            string old=id;
            Call("stop "+id);id=null;
            Thread.Sleep(160);
            Call("click "+old+target,"session_not_found");
            if(Call("status").state!="idle")throw new Exception("Did not stop");
            Console.WriteLine("Left ups={0} right ups={1} doubles={2} wheels={3} net={4}",left,right,doubles,wheels,net);
            if(left!=3||right!=1||doubles!=1||wheels!=2||net!=0)throw new Exception("Delivery mismatch");
            result=0;
        }catch(Exception e){Console.WriteLine(e.Message);}
        finally{
            if(id!=null)try{Call("stop "+id);}catch(Exception e){Console.WriteLine(e.Message);}
            BeginInvoke(new Action(Close));
        }
    }
    [STAThread]
    static int Main(string[] args)
    {
        Native.SetProcessDpiAwarenessContext(new IntPtr(-4));
        if(args.Length!=2||args[0]!="--test-own-window"||!File.Exists(args[1])||
           Array.Find(Screen.AllScreens,s=>!s.Primary)==null)return 2;
        using(var f=new AgentSmoke(Path.GetFullPath(args[1]))){
            Application.Run(f);
            return f.result;
        }
    }
}
