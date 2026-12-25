using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Interlocked=System.Threading.Interlocked;

// B is a deterministic local automation client. Every destination is one
// of our own two push buttons. No external input commands are accepted.
internal sealed class SplitPointer : Form
{
    const int Duration=20000;
    readonly Label status=new Label(), score=new Label(), guide=new Label();
    readonly Button start=new Button();
    readonly Panel pad=new Panel();
    readonly Target[] buttons=new Target[2];
    readonly Timer timer=new Timer { Interval=22 };
    readonly Stopwatch clock=new Stopwatch();
    readonly Native.Callback callback;
    readonly Point inset=new Point(20,96);
    Process receiver;
    IntPtr a, hook;
    RouteA route;
    Point home, lastB;
    bool running, moved, inTransit, bDown, draining, unhooked, restored;
    int sent, confirmed, moveEvents, downs, ups, taggedDown, taggedUp, tagChanges;
    long nextClick, stopped;
    string reason;
    System.Threading.Timer guard;
    int generation;
    volatile bool expired;

    sealed class Target:Button
    {
        readonly SplitPointer app;
        internal Target(SplitPointer owner, int index)
        {
            app=owner;
            Text="B   /   0"+(index+1);
            Location=index==0?new Point(43,74):new Point(252,185);
            Size=new Size(126,70);
            FlatStyle=FlatStyle.System;
            TabStop=false;
        }
        protected override void WndProc(ref Message m)
        {
            if(app!=null && app.running && (m.Msg==Native.Down||m.Msg==Native.Up))
            {
                if(Native.GetMessageExtraInfo().ToInt64()!=Native.Tag) app.tagChanges++;
                // A queue's extra info may change during nested dispatch. Verify
                // against the tagged low-level event and exact destination.
                int v=(int)m.LParam;
                bool down=m.Msg==Native.Down;
                bool paired=down ? app.taggedDown==app.downs+1 && app.downs==app.ups
                                 : app.taggedUp==app.ups+1 && app.downs==app.ups+1;
                if(!paired || this!=app.Destination ||
                   (short)v!=Width/2 || (short)(v>>16)!=Height/2)
                {
                    app.Fail(!paired?"B 来源顺序异常":this!=app.Destination?"B 目标不符":"B 坐标不符");
                    m.Result=IntPtr.Zero;
                    return;
                }
                if(m.Msg==Native.Down) app.downs++; else app.ups++;
            }
            base.WndProc(ref m);
        }
        protected override void OnClick(EventArgs e)
        {
            if(app.running)
            {
                if(this!=app.Destination || app.downs!=app.confirmed+1 || app.ups!=app.downs)
                    app.Fail("B 按钮事件顺序异常");
                else app.confirmed++;
            }
            base.OnClick(e);
        }
    }
    Target Destination { get { return buttons[confirmed%2]; } }
    static string LocalFile(string file) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,file); }

    SplitPointer()
    {
        callback=Hook;
        Text="SplitPointer    /    跨进程双鼠标实验";
        Font=new Font("Microsoft YaHei UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        ClientSize=new Size(900,492);
        BackColor=Color.FromArgb(241,245,249);
        ForeColor=Color.FromArgb(27,49,78);
        StartPosition=FormStartPosition.Manual;
        Rectangle r=(Array.Find(Screen.AllScreens,s=>!s.Primary)??Screen.PrimaryScreen).WorkingArea;
        Location=new Point(r.Left+(r.Width-Width)/2,r.Top+(r.Height-Height)/2);
        status.SetBounds(20,15,860,77);
        status.Text="正在连接 A 窗口…";
        status.Font=new Font(Font.FontFamily,17,FontStyle.Bold,GraphicsUnit.Pixel);
        start.SetBounds(20,425,215,46);
        start.Text="开始测试   /   20 秒";
        start.Enabled=false;
        start.Click+=delegate { BeginTest(); };
        guide.SetBounds(256,438,625,36);
        guide.Text="测试中鼠标仅用于本实验。按 Esc 或右键退出，切换窗口也会停止。";
        pad.SetBounds(460,96,420,310);
        pad.BackColor=Color.White;
        score.SetBounds(14,14,395,38);
        score.ForeColor=Color.FromArgb(32,78,161);
        score.Text="B    系统指针    /    自动交替点击两个按钮";
        pad.Controls.Add(score);
        for(int i=0;i<2;i++) pad.Controls.Add(buttons[i]=new Target(this,i));
        var caption=new Label { Text="Windows 按钮   ·   系统鼠标由程序控制",AutoSize=true,Location=new Point(16,274) };
        pad.Controls.Add(caption);
        Controls.AddRange(new Control[]{start,guide,pad,status});
        timer.Tick+=delegate { Tick(); };
        KeyPreview=true;
        KeyDown+=delegate(object s,KeyEventArgs e) {
            if(running) { e.SuppressKeyPress=true; Stop(e.KeyCode==Keys.Escape?"按下 Esc":"键盘操作，已暂停"); }
        };
        Deactivate+=delegate { Stop("窗口失去焦点"); };
        LocationChanged+=delegate { Stop("窗口移动"); AlignA(); };
        Resize+=delegate { Stop("窗口尺寸变化"); AlignA(); };
        FormClosing+=delegate {
            Stop("窗口关闭");
            if(draining) Finish();
            if(OwnA()) Native.PostMessage(a,Native.Mode,(IntPtr)2,IntPtr.Zero);
        };
        Shown+=delegate {
            Point p=PointToScreen(inset);
            var info=new ProcessStartInfo(LocalFile("Receiver.exe"),
                Process.GetCurrentProcess().Id+" "+p.X+" "+p.Y+" "+Handle.ToInt64()) { UseShellExecute=false };
            try { receiver=Process.Start(info); }
            catch(System.ComponentModel.Win32Exception) { status.Text="无法启动 Receiver.exe，请重新运行 build.cmd。"; }
            timer.Start();
        };
    }
    protected override bool ShowWithoutActivation { get { return true; } }

    bool OwnA()
    {
        return receiver!=null && !receiver.HasExited && Native.Belongs(a,receiver.Id)
               && Native.GetWindow(a,4)==Handle;
    }
    void AlignA()
    {
        if(!OwnA() || WindowState==FormWindowState.Minimized) return;
        Point p=PointToScreen(inset);
        Native.SetWindowPos(a,IntPtr.Zero,p.X,p.Y,420,310,0x14);
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==Native.Ready && receiver!=null && a==IntPtr.Zero &&
           Native.Belongs(m.WParam,receiver.Id) && Native.GetWindow(m.WParam,4)==Handle)
        {
            a=m.WParam;
            AlignA();
            status.Text="你控制左侧紫色箭头，反复点击绿圆。右侧由程序自动点击。\n先点下方开始。测试期间请持续移动鼠标，不要切换应用。";
            start.Enabled=true;
            return;
        }
        base.WndProc(ref m);
    }

    void BeginTest()
    {
        if(running || draining || Native.GetForegroundWindow()!=Handle || !OwnA()) return;
        foreach(int k in new[]{1,2,4,16,17,18,27,91,92}) if(Native.GetAsyncKeyState(k)<0)
        { status.Text="请松开按键后再试。";return; }
        AlignA();
        if(!Native.GetCursorPos(out home) || Native.WindowFromPoint(PointToScreen(new Point(230,251)))!=a ||
           Native.Query(a,Native.Mode,1)!=1)
        { status.Text="请确认左侧窗口没有被遮挡，再点开始。";return; }

        route=new RouteA(a);
        sent=confirmed=downs=ups=moveEvents=taggedDown=taggedUp=tagChanges=0;
        nextClick=900;
        expired=moved=inTransit=bDown=false;
        reason=null;
        hook=Native.SetWindowsHookEx(14,callback,Native.GetModuleHandle(null),0);
        if(hook==IntPtr.Zero)
        {
            Native.PostMessage(a,Native.Mode,IntPtr.Zero,IntPtr.Zero);
            status.Text="鼠标拦截未启动，已取消。";
            return;
        }
        clock.Restart();
        running=true;
        start.Enabled=false;
        int round=Interlocked.Increment(ref generation);
        IntPtr thisHook=hook;
        // Independent of the UI message pump. Do not move the pointer from this thread.
        guard=new System.Threading.Timer(delegate {
            lock(clock)
            {
                if(round!=generation) return;
                if(clock.ElapsedMilliseconds>=Duration+250 || Native.GetAsyncKeyState(27)<0)
                {
                    expired=true;
                    if(Interlocked.CompareExchange(ref hook,IntPtr.Zero,thisHook)==thisHook)
                        Native.UnhookWindowsHookEx(thisHook);
                }
            }
        },null,60,60);
    }

    void Fail(string text) { if(reason==null)reason=text; }
    bool Allowed()
    {
        return running && !expired && reason==null && clock.ElapsedMilliseconds<Duration
            && Native.GetForegroundWindow()==Handle && Native.GetAsyncKeyState(27)>=0;
    }

    IntPtr Hook(int n, IntPtr w, IntPtr l)
    {
        if(n<0 || !running) return Native.CallNextHookEx(IntPtr.Zero,n,w,l);
        int id=(int)w;
        var d=(Native.MouseData)Marshal.PtrToStructure(l,typeof(Native.MouseData));
        if((d.flags&1)!=0 && d.extra.ToUInt64()==Native.Tag)
        {
            if(id==Native.Up)
            {
                if(!bDown) return (IntPtr)1;
                bDown=false;
                taggedUp++;
            }
            else if(!Allowed() || (id==Native.Down && Native.WindowFromPoint(d.pt)!=Destination.Handle))
            {
                Fail("B 目标或焦点变化");return (IntPtr)1;
            }
            else if(id==Native.Down) { bDown=true; taggedDown++; }
            else if(id==Native.Motion) moveEvents++;
            return Native.CallNextHookEx(IntPtr.Zero,n,w,l);
        }
        if(expired || Native.GetForegroundWindow()!=Handle) return Native.CallNextHookEx(IntPtr.Zero,n,w,l);
        if(reason!=null || clock.ElapsedMilliseconds>=Duration) return (IntPtr)1;
        if(id==516 || id==517) Fail("右键停止");
        else if(id==Native.Motion || id==Native.Down || id==Native.Up)
        {
            Point now;
            if((d.flags&1)!=0 || !Native.GetCursorPos(out now)) Fail("出现其他自动输入");
            else if(!Native.Belongs(a,receiver.Id) || !route.Route(id,d.pt,now,inTransit,confirmed))
                Fail("A 输入顺序或投递异常");
        }
        return (IntPtr)1;
    }
    void Tick()
    {
        if(draining)
        {
            if(!OwnA() || Native.Query(a,Native.Active)==0 || clock.ElapsedMilliseconds-stopped>650) Finish();
            return;
        }
        if(!running)
        {
            if(receiver!=null && receiver.HasExited && start.Enabled)
            { start.Enabled=false;status.Text="A 窗口已退出，请重新打开程序。"; }
            return;
        }
        long ms=clock.ElapsedMilliseconds;
        if(!Allowed() || !OwnA())
        {
            Stop(reason??(expired?"保护停止":ms>=Duration?"时间到":"取消或窗口变化"));
            return;
        }
        Point now;
        if(!Native.GetCursorPos(out now) || (moved && lastB!=now))
        { Stop("系统指针出现意外位移"); return; }

        status.Text="还剩 "+(20-ms/1000)+" 秒    移动紫色箭头，连续点击左侧绿圆\nA  已发 "+route.Clicks+
            " 次      B  按钮触发 "+confirmed+" 次      同时移动采样 "+route.OverlapMoves;
        score.Text="B    系统指针         发送 "+sent+"      按钮响应 "+confirmed;
        if(confirmed!=sent)
        {
            if(ms>=nextClick-500)Stop("B 未收到按钮确认");
            return;
        }
        if(ms>=Duration-150) return;
        var dest=Destination;
        Point target=dest.PointToScreen(new Point(dest.Width/2,dest.Height/2));
        if(Native.WindowFromPoint(target)!=dest.Handle)
        { Stop("B 按钮被遮挡");return; }
        inTransit=now!=target;
        if(!moved || inTransit)
        {
            Point p=target;
            if(moved)
            {
                p.X=now.X+Math.Sign(target.X-now.X)*Math.Min(11,Math.Abs(target.X-now.X));
                p.Y=now.Y+Math.Sign(target.Y-now.Y)*Math.Min(6,Math.Abs(target.Y-now.Y));
            }
            Rectangle r=SystemInformation.VirtualScreen;
            IntPtr under=Native.WindowFromPoint(p);
            if((under!=pad.Handle && under!=buttons[0].Handle && under!=buttons[1].Handle) || !Allowed())
            { Stop("B 路线被遮挡"); return; }

            if(Native.Send(Native.Event(0xC001,Native.Normalize(p.X,r.Left,r.Width),Native.Normalize(p.Y,r.Top,r.Height)))!=1)
            { Stop("B 移动失败");return; }
            lastB=p;
            moved=true;

            return;
        }
        if(ms>=nextClick)
        {
            if(moveEvents==0 || !Allowed() || Native.WindowFromPoint(now)!=dest.Handle || !Native.GetCursorPos(out now) || now!=target)
            { Stop("B 点击前目标变化");return; }
            uint count=Native.Send(Native.Event(2),Native.Event(4));
            if(count!=2)
            {
                if(count==1 && bDown)Native.Send(Native.Event(4));
                Stop("B 点击失败");return;
            }
            sent++;
            nextClick=ms+1050;
        }
    }

    void Stop(string text)
    {
        if(!running)return;
        running=false;
        Fail(text);
        lock(clock)
        {
            Interlocked.Increment(ref generation);
            guard.Dispose();
            IntPtr old=Interlocked.Exchange(ref hook,IntPtr.Zero);
            unhooked=old!=IntPtr.Zero && Native.UnhookWindowsHookEx(old);
        }
        Point p;
        restored=moved && !expired && Native.GetCursorPos(out p) && p==lastB &&
                 Native.SetCursorPos(home.X,home.Y) && Native.GetCursorPos(out p) && p==home;
        stopped=clock.ElapsedMilliseconds;
        draining=true;
        // Queue a barrier behind the last WM_MOUSE* before reading final counts.
        if(!OwnA() || !Native.PostMessage(a,Native.Mode,IntPtr.Zero,IntPtr.Zero)) Finish();
    }

    void Finish()
    {
        if(!draining)return;
        draining=false;
        bool synced=OwnA() && Native.Query(a,Native.Active)==0;
        int counts=synced?Native.Query(a,Native.Counts):-1;
        int position=synced?Native.Query(a,Native.Position):-1;
        int errors=synced?Native.Query(a,Native.Faults):-1;
        int received=counts<0?-1:counts&65535, hits=counts<0?-1:counts>>16;
        bool ac=synced && route.Matches(counts,position,errors);
        bool bc=sent==confirmed && downs==sent && ups==sent && taggedUp==sent && taggedDown==sent && !bDown;
        bool ok=reason=="时间到" && restored && unhooked && !expired && ac && bc &&
                sent>=5 && route.Concurrent(confirmed);
        status.Text=reason+"   /   "+(ok?"跨进程实验通过":"未通过完整验证")+"   /   "+
            (restored?"已核实回位":"未确认回位")+"\nA  发送 "+route.Clicks+"   收到 "+received+
            "   命中 "+hits+"      B  发送 "+sent+"   按钮响应 "+confirmed+"      同时移动 "+route.OverlapMoves;
        score.Text="B    系统指针     按下 "+downs+"   抬起 "+ups+"   响应 "+confirmed;
        start.Enabled=OwnA() && (unhooked||expired);
        start.Text="再次测试   /   20 秒";
        string result=DateTime.Now.ToString("s")+" "+status.Text.Replace("\n"," ")+"  "+
            "receivedOK="+ac+" faults="+errors+" expectedHits="+route.ExpectedHits+" bOK="+bc+
            " interleavedAt="+route.InterleavedAt+" unhooked="+unhooked+" timedOut="+expired+
            " tagged="+taggedDown+"/"+taggedUp+" button="+downs+"/"+ups+" queueTagChanges="+tagChanges+" ms="+stopped+Environment.NewLine;
        try { File.AppendAllText(LocalFile("result.txt"),result); }
        catch(IOException){ guide.Text="测试结果未写入，请查看上方计数。"; }
        catch(UnauthorizedAccessException){ guide.Text="目录只读，请查看上方计数。"; }
        if(!unhooked && !expired && !Disposing) BeginInvoke(new Action(Close));
    }

    [STAThread]
    static int Main()
    {
        Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
        Application.EnableVisualStyles();
        bool first;
        using(var single=new System.Threading.Mutex(true,"Local\\SplitPointerLabV1",out first))
        {
            if(!first)return 2;
            using(var form=new SplitPointer())
            {
                try { Application.Run(form); }
                finally { form.Stop("退出"); }
            }
        }
        return 0;
    }
}
