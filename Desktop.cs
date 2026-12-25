using System;

using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;


// Local opt-in experiment. Windows has one focus and one mouse capture.
// No keyboard hook, driver, network endpoint, clipboard or stored screen images.
internal sealed partial class Desktop : Form
{
    int Duration {get{return agent==null?30000:AgentLink.Duration;}}
    const string Live="Local\\SplitPointerBManualV2";
    readonly Button trial=new Button(), manual=new Button();
    readonly Label state=new Label(), hint=new Label();
    readonly Timer pump=new Timer { Interval=15 };
    readonly Marker purple=new Marker(true), blue=new Marker(false);
    readonly Native.Callback cb;
    readonly Stopwatch watch=new Stopwatch();
    readonly object sync=new object();
    System.Threading.Timer watchdog;
    System.Threading.EventWaitHandle live;
    IntPtr page, held, anchor;
    InputPump input;
    volatile bool humanDown, blockB;
    uint pagePid, heldPid;
    Point a, b, prevA, prevB, target, armedAt;
    Rectangle screen, pageBox;
    long next, lastA, quietUntil;
    volatile bool running,moved;
    bool armed, scripted, bPending, tracking, bHeld;
    volatile bool timedOut;
    int seq, aMoves, aClicks, aWheels, ignored, bMoves, bWheels, bClicks, unknown, samples, changes;
    int attempts, verified, focusLost, mismatches, direction, distance, movementDuringTrial;
    volatile string fault;
    System.Threading.Tasks.Task<Page.Reading> reading;
    int baseTop, previousTop, turnAt, rowCount;
    bool atTop, turning, corrected, resume, shifted;
    double previousPercent;
    int retries,stableFailures;
    long sentAt;
    string stage;
    [DllImport("user32.dll",EntryPoint="GetClassLongPtrW")]
    static extern IntPtr GetClassStyle(IntPtr window,int index);
    readonly TitlePair bodyPair=new TitlePair();
    uint packetTime;
    int heldKey, rightCount, middleCount, sideCount;
    int packetKeys, contentDoubles, horizontal, modifiedWheels, suppressed;
    Point bodyDown;
    TitleMove drag=new TitleMove();
    int ownPid=Process.GetCurrentProcess().Id;

    Desktop(AgentLink link)
    {
        agent=link;
        cb=MouseHook;
        Text="SplitPointer  0.6.0    /    桌面双鼠标";
        Font=new Font("Microsoft YaHei UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.FixedSingle;
        StartPosition=FormStartPosition.Manual;
        ClientSize=new Size(495,181);TopMost=true;MaximizeBox=false;
        BackColor=Color.FromArgb(244,248,252);ForeColor=Color.FromArgb(28,49,74);
        state.SetBounds(15,10,469,65);
        state.Text="紫色 A 跟随你的鼠标，蓝色 B 使用系统光标。\n点蓝色按钮，再到主屏点一下窗口内容区。\n看到紫色 A 后，可拖动或双击标题栏中间空白处。";
        trial.SetBounds(14,78,335,47);manual.SetBounds(362,78,118,47);
        trial.BackColor=Color.FromArgb(15,92,163);trial.ForeColor=Color.White;trial.FlatStyle=FlatStyle.Flat;
        trial.Text="开始网页任务和拖窗测试  ·  30 秒";manual.Text="仅自由模式";
        hint.SetBounds(15,135,465,43);
        hint.Text="Esc 紧急停止。只做浏览和选择，勿编辑重要内容。\n自由模式下 B 等待本机指令，不会自动操作。";
        Controls.AddRange(new Control[]{state,trial,manual,hint});
        trial.Click+=delegate{try{Arm(true);}catch(Exception){state.Text="项目页读取失败，未接管。请检查浏览器。";}};manual.Click+=delegate{Arm(false);};
        pump.Tick+=delegate{
            try { Step(); } catch(Exception ex){ End("异常停止 "+ex.GetType().Name); }
        };
        FormClosing+=delegate {End("关闭");};
        if(agent!=null)ConfigureAgent();
        var win=agent==null?Page.Browser():IntPtr.Zero;var display=win==IntPtr.Zero?
            (Array.Find(Screen.AllScreens,x=>!x.Primary)??Screen.PrimaryScreen):Screen.FromHandle(win);
        var r=display.WorkingArea;
        Location=new Point(r.Right-Width-18,r.Bottom-Height-15);
        pump.Start();
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    static bool Valid(Point p) {return Screen.FromPoint(p).Bounds.Contains(p);}
    bool Our(IntPtr h) {return Native.Belongs(h,ownPid);}
    static bool LockKeys() {return Desk.Key(1)||Desk.Key(2)||Desk.Key(4)||Desk.Key(5)||Desk.Key(6)||Desk.Modifier();}
    void Arm(bool auto)
    {
        if(armed||running)return;
        scripted=auto;fault=null;
        page=IntPtr.Zero;
        if(auto)
        {
            page=Page.Browser(); Desk.Rect rect;
            if(page==IntPtr.Zero||!Desk.GetWindowRect(page,out rect)||rect.Area.Width<750||rect.Area.Height<600)
            {state.Text="需要一个可见的GitHub 项目页，请先显示项目页。";return;}
            pageBox=rect.Area;
            Native.GetWindowThreadProcessId(page,out pagePid);
            if(Desk.Routing()!=2){state.Text="当前滚轮设置不支持后台滚动，未接管鼠标。";return;}
            Desk.SetForegroundWindow(page);
            var before=Page.Read(page,true);
            if(before==null || before.Width<680 || before.Height<460){
                state.Text="无法读取 GitHub 项目正文。请显示项目页重试。";return;
            }
            target=new Point(before.Left+before.Width/3,before.Y+before.Height/2);
            baseTop=previousTop=before.Top;
            resume=before.Table;
            previousPercent=before.Percent;
            if(!PageVisible()){state.Text="请将 GitHub 项目窗口放在副屏最上层。";return;}
        }
        if(!Native.GetCursorPos(out armedAt))return;
        trial.Enabled=manual.Enabled=false;
        armed=true; watch.Restart();
        state.Text="现在还没接管。请用鼠标左键点一下你要操作的应用。\n松手后看到紫色 A 和蓝色 B 即开始。\n请选普通窗口内容区，Esc 取消。";
    }
    bool PageVisible()
    {
        Desk.Rect r;
        if(!Native.Belongs(page,(int)pagePid)||Desk.IsIconic(page)||!Desk.IsWindowVisible(page)||
           !Desk.GetWindowRect(page,out r)||r.Area!=pageBox || Desk.At(target)!=page) return false;
        return Page.Match(page);
    }
    void StartSession(Point start)
    {
        if(scripted && !PageVisible()){End("网页位置变化或被遮挡");return;}
        screen=SystemInformation.VirtualScreen;
        a=start;b=start;drag=new TitleMove();bodyPair.Clear();
        contentDoubles=horizontal=modifiedWheels=suppressed=0;
        heldKey=rightCount=middleCount=sideCount=0;
        held=anchor=IntPtr.Zero;timedOut=tracking=bPending=moved=bHeld=false;
        aMoves=aClicks=aWheels=ignored=bMoves=bWheels=bClicks=unknown=samples=changes=0;
        attempts=verified=focusLost=mismatches=direction=distance=movementDuringTrial=0;
        lastA=quietUntil=0;next=900;fault=null;
        reading=null;turnAt=rowCount=retries=stableFailures=0;atTop=turning=corrected=shifted=false;stage="下滚查找表格";
        purple.Place(a);blue.Place(b);
        prevA=a;prevB=b;
        input=new InputPump(cb);humanDown=blockB=false;
        if(!input.Start()){End("无法启动拦截");return;}
        armed=false;running=true; watch.Restart();
        int id=++seq;
        if(!scripted&&agent==null)live=new System.Threading.EventWaitHandle(true,System.Threading.EventResetMode.ManualReset,Live);
        watchdog=new System.Threading.Timer(delegate {
            lock(sync)
            {
                if(seq!=id)return;
                if(agent!=null?AgentWatchdog():(watch.ElapsedMilliseconds>Duration+250 || Desk.Key(27)))
                {
                    if(agent!=null)agent.Stop.Set();
                    timedOut=true;
                    input.Stop();
                }
            }
        },null,80,50);
        if(agent!=null)agent.Open();
        else if(scripted){
            MoveB(target);
            if(resume){stage="表格已核对，准备回顶";rowCount=4;turning=true;turnAt=baseTop;}
        }
        else {
            Rectangle rr=Screen.FromControl(this).WorkingArea;
            MoveB(new Point(rr.Right-260,rr.Bottom-245));
        }
    }
    void Fail(string message){if(fault==null)fault=message;}
    bool Active(){return running&&!timedOut&&fault==null&&watch.ElapsedMilliseconds<Duration&&!Desk.Key(27)&&
                         (agent==null||!agent.Stop.WaitOne(0));}
    IntPtr MouseHook(int n,IntPtr w,IntPtr l)
    {
        if(n<0||!running||timedOut)return Native.CallNextHookEx(IntPtr.Zero,n,w,l);
        try{
            var d=(Native.MouseData)Marshal.PtrToStructure(l,typeof(Native.MouseData));
            int msg=(int)w;
            Lane lane=SignalGate.Classify(d.flags,d.extra.ToUInt64(),Native.Tag);
            if(lane==Lane.Unknown){unknown++;Fail("未知模拟输入");return (IntPtr)1;}
            if(lane==Lane.Program)
            {
                if(agent!=null)return AgentPacket(msg,d)?Native.CallNextHookEx(IntPtr.Zero,n,w,l):(IntPtr)1;
                if(msg==Native.Up && bHeld){bHeld=false;bClicks++;return Native.CallNextHookEx(IntPtr.Zero,n,w,l);}
                if(!Active() || (scripted && msg!=Native.Motion && msg!=0x20A)) return (IntPtr)1;
                if(!scripted&&(blockB||humanDown))return (IntPtr)1;
                if(msg==Native.Motion){
                    if(scripted && d.pt!=target){Fail("B 位移与任务不符");return (IntPtr)1;}
                    b=d.pt;bMoves++;moved=true;
                }
                else {
                    if((humanDown&&!blockB)||Desk.Modifier()||
                       (scripted&&(msg!=0x20A||d.pt!=target||Native.GetForegroundWindow()!=anchor)))
                    { Fail("B 目标或捕获变化");return (IntPtr)1; }
                    if(msg==0x20A)bWheels++;
                    else if(msg==Native.Down)bHeld=true;
                    else return (IntPtr)1;
                }
                return Native.CallNextHookEx(IntPtr.Zero,n,w,l);
            }

            if(!Active())return (IntPtr)1;
            Point real;
            if(!Native.GetCursorPos(out real)){Fail("位置不可读");return (IntPtr)1;}
            int high=unchecked((short)(d.data>>16));
            int press=Buttons.Down(msg,high), release=Buttons.Up(msg,high);
            if(agent!=null&&(press!=0||release!=0||msg==0x20A||msg==0x20E))buttonBlocked=true;
            if(press!=0)humanDown=true;
            if(release!=0)humanDown=false;
            if(msg==Native.Motion||press!=0||release!=0||msg==0x20A||msg==0x20E)
                input.Queue.Enqueue(new InputPump.Packet {msg=msg,time=d.time,keys=(Desk.Key(16)?4:0)|(Desk.Key(17)?8:0),x=d.pt.X-real.X,y=d.pt.Y-real.Y,
                    delta=unchecked((short)(d.data>>16))});
            else suppressed++;
        }catch(Exception){Fail("分流异常");}
        return (IntPtr)1;
    }
    void ProcessHuman(InputPump.Packet e)
    {
            int msg=e.msg;packetTime=e.time;packetKeys=e.keys;
            if(msg==Native.Motion){
                Point p=DesktopMath.Shift(a,new Point(e.x,e.y),Point.Empty,screen);
                if(!Valid(p)){
                    var m=Screen.FromPoint(p).Bounds;
                    p=DesktopMath.Shift(p,p,p,m);
                }
                if(p!=a){
                    a=p;aMoves++;lastA=watch.ElapsedMilliseconds;
                    if(attempts>0)movementDuringTrial++;
                }
                // Coalesce hover events. Never defer a button transition.
                if(drag.Busy)drag.Track(a);
                else if(held!=IntPtr.Zero)Route(Native.Motion,0);
                else tracking=true;
            }
            else {
                if(msg!=Native.Down && msg!=Native.Up){bodyPair.Clear();drag.InterruptTap();}
                lastA=watch.ElapsedMilliseconds;

                if(drag.Busy)
                {
                    if(msg==Native.Up && !drag.Released)
                    {
                        IntPtr window=drag.Window;
                        if(drag.Release(a,watch.ElapsedMilliseconds) && Desk.At(a)==window && Native.GetForegroundWindow()==window)
                        {
                            Route(Native.Down,0);Route(Native.Up,0);
                        }
                    }
                    else if(msg==Native.Down)ignored++;
                    return;
                }
                if(msg==Native.Down && held==IntPtr.Zero)
                {
                    IntPtr root=Desk.At(a);
                    if(root!=IntPtr.Zero&&!Our(root)&&root!=page&&drag.TryBegin(root,a,e.time)){
                        bodyPair.Clear();tracking=false;return;
                    }
                }
                if(msg==Native.Down||msg==0x20A)drag.InterruptTap();
                if(msg==Native.Up&&held!=IntPtr.Zero)Route(Native.Motion,0);
                Route(msg,e.delta);
            }
    }
    void Route(int msg,int delta)
    {
        IntPtr dest=held!=IntPtr.Zero?held:Native.WindowFromPoint(a);
        IntPtr root=Desk.Root(dest);
        int press=Buttons.Down(msg,delta), release=Buttons.Up(msg,delta);
        if(release!=0 && (held==IntPtr.Zero || heldKey!=release))return;
        if(press!=0 && held!=IntPtr.Zero){ignored++;return;}
        if(held!=IntPtr.Zero && !Native.Belongs(held,(int)heldPid)){held=IntPtr.Zero;Fail("A 接收窗口已变化");return;}
        bool wheel=msg==0x20A||msg==0x20E;
        if(wheel && held!=IntPtr.Zero){ignored++;return;}
        if(held==IntPtr.Zero){
            if(dest==IntPtr.Zero||root==IntPtr.Zero||Our(root)||(scripted&&root==page)){
                if(msg!=Native.Motion)ignored++;return;
            }
            bool popup=Desk.ClassName(root)=="#32768";
            if(!popup && msg==Native.Motion && Native.GetForegroundWindow()!=root)return;
            if(!popup && press!=0 && root!=Native.GetForegroundWindow()){
                // First click on a different application activates only.
                bodyPair.Clear();Desk.SetForegroundWindow(root);changes++;quietUntil=watch.ElapsedMilliseconds+350;
                if(press!=Buttons.Right||Native.GetForegroundWindow()!=root||Desk.At(a)!=root)return;
            }
        }
        Point client=a;Desk.Rect cr;
        if(!Desk.ScreenToClient(dest,ref client)||!Desk.GetClientRect(dest,out cr)){
            if(msg!=Native.Motion)Fail("A 坐标不可用");return;
        }
        if(held==IntPtr.Zero && !cr.Area.Contains(client)){if(msg!=Native.Motion)ignored++;return;}
        if(press!=0){
            heldKey=press;
            held=dest;Native.GetWindowThreadProcessId(held,out heldPid);bodyDown=a;
            if(press==Buttons.Left && (GetClassStyle(dest,-26).ToInt64()&8)!=0){
                if(bodyPair.Tap(dest,heldPid,false,a,packetTime,(uint)SystemInformation.DoubleClickTime,SystemInformation.DoubleClickSize)){
                    msg=0x203;contentDoubles++;
                }
            }else bodyPair.Clear();
        }
        if(held!=IntPtr.Zero && WindowMath.Moved(bodyDown,a,SystemInformation.DragSize))bodyPair.Clear();
        IntPtr keys=Buttons.Flags(msg,heldKey,packetKeys);
        Point location=client;
        if(wheel){keys=DesktopMath.Wheel(delta,packetKeys);location=a;}
        if(!Native.PostMessage(dest,msg,keys,DesktopMath.Pack(location))){Fail("应用拒绝 A 消息");return;}
        if(release!=0){
            if(release==Buttons.Left)aClicks++;
            else if(release==Buttons.Right)rightCount++;
            else if(release==Buttons.Middle)middleCount++;
            else sideCount++;
            held=IntPtr.Zero;heldKey=0;
            quietUntil=watch.ElapsedMilliseconds+(release==Buttons.Right?700:180);
        }
        if(wheel){aWheels++;if(msg==0x20E)horizontal++;if(packetKeys!=0)modifiedWheels++;}
    }

    void MoveB(Point p)
    {
        if(!Active()||!Valid(p))return;
        if(Native.Send(Native.Event(0xC001,Native.Normalize(p.X,screen.Left,screen.Width),
                Native.Normalize(p.Y,screen.Top,screen.Height)))!=1)Fail("B 移动失败");
    }

    void RunTrial(long ms)
    {
        if(ms<next || atTop)return;
        if(!PageVisible()){Fail("项目页位置变化或被遮挡");return;}
        IntPtr fore=Native.GetForegroundWindow();
        if(bPending)
        {
            if(bWheels!=attempts){Fail("B 滚轮标记计数不一致");return;}
            if(fore==page){focusLost++;Fail("网页意外获得焦点");return;}
            if(reading==null)
            {
                IntPtr win=page;
                reading=System.Threading.Tasks.Task.Factory.StartNew<Page.Reading>(delegate {
                    try{return Page.Read(win,true);}catch(Exception){return null;}
                });
                return;
            }
            if(!reading.IsCompleted)return;
            Page.Reading result=reading.Result;reading=null;
            if(result==null){Fail("无法核对网页位置");return;}
            int offset=previousTop-result.Top;
            double progress=(result.Percent-previousPercent)*direction;
            if(progress>0 && (offset*direction>=8 || (turning&&result.AtStart))){
                verified++;distance+=offset;stableFailures=0;
            }
            else if(ms-sentAt<1100){next=ms+100;return;}
            else {
                mismatches++;stableFailures++;bPending=false;
                if(stableFailures>1||progress<0){Fail("网页未按预期位移");return;}
                retries++;next=ms+450;stage="等待用户松手再核实";
                return;
            }
            previousTop=result.Top;previousPercent=result.Percent;
            bPending=false;next=ms+120;
            if(!turning && result.Table)
            {
                turnAt=result.Top;rowCount=4;turning=true;
                next=ms+2300;stage="四行已核对，准备回顶";
            }
            else if(!turning && result.Top<58)
            {
                if(corrected){Fail("未能定位完整表格");return;}
                corrected=true;
            }
            else if(turning && result.AtStart)
            {atTop=true;stage="已核对 4 行并回到起点";}
            return;
        }
        if(ms>Duration-1200||attempts>=56)return;
        if(stableFailures>0 && (drag.Moving||humanDown))return;
        if((humanDown&&!drag.Moving)||held!=IntPtr.Zero||Desk.Modifier()||ms<quietUntil||!Desk.Free(fore)||!Desk.Free(page))return;
        if(fore==page||fore==IntPtr.Zero||Our(fore)){Fail("请让 A 保持在其他应用");return;}
        if(Desk.Routing()!=2){Fail("滚轮路由变化");return;}
        if(b!=target||bMoves==0){Fail("B 未到达网页");return;}
        if(!shifted){
            target.X+=attempts%2==0?42:-42;
            if(Desk.At(target)!=page){Fail("目标点被挡");return;}
            MoveB(target);
            shifted=true;next=ms+105;return;
        }
        anchor=fore;direction=turning||corrected?-1:1;
        if(turning)stage="正在滚回页首";
        if(!Active()||!PageVisible()||Native.GetForegroundWindow()!=anchor||held!=IntPtr.Zero)return;
        Native.Input wheel=Native.Event(0x800);
        int ticks=turning||previousTop>640?240:120;
        wheel.m.data=unchecked((uint)((corrected&&!turning?-60:-ticks)*direction));
        if(Native.Send(wheel)!=1){Fail("滚轮发送失败");return;}
        attempts++;if(drag.Moving&&!drag.Released)drag.WithB++;
        if(ms-lastA<900 && lastA>0)samples++;
        shifted=false;bPending=true;sentAt=ms;next=ms+430;
    }
    void Step()
    {
        if(!running&&!armed)return;
        long ms=watch.ElapsedMilliseconds;
        if(Desk.Key(27)||timedOut){End("已停止");return;}
        Point real;
        if(!Native.GetCursorPos(out real)){End("读取指针失败");return;}
        if(armed)
        {
            if(ms>=30000){End("等待超时");return;}
            IntPtr app=Native.GetForegroundWindow();
            if(ms<350||LockKeys()||app==IntPtr.Zero||Our(app)||app==page||app!=Desk.At(real)||real==armedAt||!Desk.Free(app))return;
            StartSession(real);return;
        }
        if(!Active()){End(fault??"到时结束");return;}
        if(bPending&&Native.GetForegroundWindow()==page){focusLost++;End("网页意外获得焦点");return;}
        if(real!=b && ms>120 && (!shifted||ms>=next)){End("发现无法归属的系统位移");return;}
        InputPump.Packet packet;
        for(int k=0;k<256 && input.Queue.TryDequeue(out packet);k++)ProcessHuman(packet);
        blockB=drag.Moving || (agent!=null&&(drag.Busy||held!=IntPtr.Zero));
        if(a!=prevA){purple.Place(a);prevA=a;}
        if(b!=prevB){blue.Place(b);prevB=b;}
        drag.Pump(ms);
        if(drag.Problem!=null){End(drag.Problem);return;}
        if(tracking&&!drag.Busy){tracking=false;Route(Native.Motion,0);}
        if(scripted)RunTrial(ms);
        if(agent!=null){
            if(agent.StartAck.WaitOne(0))agent.Poll(Perform);
            string banner="A 你的鼠标    B 助手    "+((Duration-ms+999)/1000)+" 秒    Esc 紧急停止";
            if(state.Text!=banner)state.Text=banner;
            return;
        }
        string s="双鼠标工作中    "+(30-ms/1000)+" 秒   /   Esc 紧急停止\nA  点击 "+aClicks+"    右键 "+rightCount+"    滚动 "+aWheels+"    B  滚动 "+bWheels+"    拖窗 "+drag.Finalized+
            "\n"+(scripted?stage+"   "+verified+" 次":"自由模式   B 可跨应用")+"  最大化 "+drag.Maximized+"  还原 "+drag.Restored;
        if(state.Text!=s)state.Text=s;
    }
    void End(string why)
    {
        if(!armed&&!running)return;
        bool active=running;
        if(agent!=null)agent.Stop.Set();
        // Give the physical mouse back at A before unhooking. If the system
        // cursor already moved away from B, never snap it back.
        Point p;
        bool back=active && moved && !timedOut && Native.GetCursorPos(out p) && p==b &&
                  Native.SetCursorPos(a.X,a.Y) && Native.GetCursorPos(out p) && p==a;
        armed=running=false;
        lock(sync){
            seq++;
            if(live!=null){live.Reset();live.Dispose();live=null;}
            if(watchdog!=null){watchdog.Dispose();watchdog=null;}
            if(input!=null)input.Stop();
        }
        if(active&&held!=IntPtr.Zero&&Native.Belongs(held,(int)heldPid)){
            Point pt=a;
            if(Desk.ScreenToClient(held,ref pt))
                Native.PostMessage(held,Buttons.Release(heldKey),Buttons.Flags(Buttons.Release(heldKey),heldKey,0),DesktopMath.Pack(pt));
            held=IntPtr.Zero;why="结束时按键未松开";
        }
        reading=null;
        purple.Hide();blue.Hide();
        if(agent!=null){
            pump.Stop();
            if(IsHandleCreated&&!Disposing)BeginInvoke(new Action(Close));
            return;
        }
        trial.Enabled=manual.Enabled=true;
        if(!active){state.Text=why+"，尚未接管鼠标。";return;}

        bool observed=scripted&&atTop&&rowCount==4&&verified>=2&&movementDuringTrial>0&&samples>0&&
            bWheels==attempts&&verified==attempts&&unknown==0&&focusLost==0&&back&&fault==null;
        state.Text=why+" · "+(back?"已回到 A":"未确认回位")+" · "+(observed?"已观察到交错操作":"查看分流统计")+
            "\nA  移动 "+aMoves+"   左/右 "+aClicks+"/"+rightCount+"   拖窗 "+drag.Finalized+"/"+drag.Starts+"   双击 "+(drag.Maximized+drag.Restored)+"/"+drag.Toggles+
            "\nB  滚动 "+bWheels+"   确认 "+verified+"   表格 "+rowCount+"/4    回顶 "+(atTop?"是":"否");
        string report=DateTime.Now.ToString("s")+" "+state.Text.Replace("\n"," ")+" mode="+(scripted?"web":"free")+
            " foreign="+unknown+" skipped="+ignored+" switches="+changes+" focusChange="+focusLost+
            " Bsent="+attempts+" unmatched="+mismatches+" netPixels="+distance+" overlapWindows="+samples+
            " right="+rightCount+" middle="+middleCount+" side="+sideCount+" bodyDouble="+contentDoubles+" horizontal="+horizontal+" modifiedWheels="+modifiedWheels+" suppressed="+suppressed+" doubleTap="+drag.Toggles+" maximized="+drag.Maximized+" restored="+drag.Restored+" zoomFailures="+drag.Unconfirmed+" drag="+drag.Finalized+"/"+drag.Starts+" frames="+drag.Frames+" restores="+drag.Restores+" scrollWhileDragging="+drag.WithB+" retries="+retries+" percent="+previousPercent.ToString("F2")+" rows="+rowCount+" returned="+atTop+" top="+baseTop+" turn="+turnAt+" activeA="+movementDuringTrial+" ms="+watch.ElapsedMilliseconds+Environment.NewLine;
        try {File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"desktop-result.txt"),report);}
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    [STAThread]
    static int Main(string[] args)
    {
        Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
        Application.EnableVisualStyles();
        if(args.Length!=0&&(args.Length!=2||args[0]!="--agent"))return 1;
        bool first;
        using(var one=new System.Threading.Mutex(true,AgentLink.Singleton,out first)){
            if(!first){if(args.Length==0)MessageBox.Show("请先关闭已打开的 SplitPointer 实验窗口。");return 2;}
            AgentLink link=null;
            if(args.Length>0){
                try{link=new AgentLink(args[1],false);}catch(Exception){return 3;}
            }
            using(link){
                try{
                    using(var app=new Desktop(link)){
                        try{Application.Run(app);if(link!=null)return app.startCode;}
                        finally{app.End("退出");app.purple.Dispose();app.blue.Dispose();}
                    }
                }finally{if(link!=null)link.Finish();}
            }
        }
        return 0;
    }
}
