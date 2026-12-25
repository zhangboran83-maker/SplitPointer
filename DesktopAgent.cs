using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

internal sealed partial class Desktop
{
    readonly AgentLink agent;
    int startCode=10;
    volatile int expectedPacket;
    Point agentPoint;
    long agentStopAt=-1;
    volatile bool buttonBlocked;

    void ConfigureAgent()
    {
        Text="SplitPointer  ·  B";
        trial.Visible=manual.Visible=hint.Visible=false;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        ClientSize=new Size(375,36);
        state.SetBounds(9,0,360,36);
        state.TextAlign=ContentAlignment.MiddleCenter;
        state.Text="正在连接助手    Esc 紧急停止";
        Shown+=delegate{
            armed=true;
            try{
                Point p;
                IntPtr fore=Native.GetForegroundWindow();
                if(agent.Stop.WaitOne(0)||Desk.Key(27)||LockKeys()){startCode=11;End("按键未松开");return;}
                if(!Native.GetCursorPos(out p)||!Valid(p)){startCode=12;End("桌面不可用");return;}
                if(fore==IntPtr.Zero||Our(fore)||!Desk.Free(fore)){startCode=13;End("前台窗口忙");return;}
                startCode=14;
                StartSession(p);
                if(running)startCode=0;
            }catch(Exception){End("无法启动");}
        };
    }

    // Give the UI a short opportunity to restore A on stop. Stop accepting
    // tagged packets immediately, even if the UI thread is unresponsive.
    bool AgentWatchdog()
    {
        if(Desk.Key(27)||watch.ElapsedMilliseconds>=Duration||
           (!agent.StartAck.WaitOne(0)&&watch.ElapsedMilliseconds>2500))agent.Stop.Set();
        if(!agent.Stop.WaitOne(0))return false;
        if(agentStopAt<0)agentStopAt=watch.ElapsedMilliseconds;
        return watch.ElapsedMilliseconds-agentStopAt>120;
    }

    // Only called on the input thread. A matching up always releases an
    // accepted down, including when the user intervenes between packets.
    bool AgentPacket(int msg,Native.MouseData data)
    {
        int expected=expectedPacket;
        if(expected==0||msg!=expected)return false;
        if((msg==Native.Up||msg==0x205)&&bHeld){
            bHeld=false;bClicks++;expectedPacket=0;return true;
        }
        if(!Active()||blockB||humanDown||Desk.Modifier()||data.pt!=agentPoint)return false;
        if(msg==Native.Motion){b=data.pt;bMoves++;moved=true;expectedPacket=0;}
        else if(msg==0x20A){bWheels++;expectedPacket=0;}
        else if(msg==Native.Down||msg==0x204){
            bHeld=true;expectedPacket=msg+1;
        }else return false;
        return true;
    }

    AgentResult Check(AgentRequest r,bool wheel)
    {
        if(!Active()||!r.Fresh)return AgentResult.Expired;
        if(blockB||humanDown||buttonBlocked||LockKeys()||watch.ElapsedMilliseconds<quietUntil||
           !Desk.Free(Native.GetForegroundWindow()))return AgentResult.BusyA;
        if(Our(r.Window)||!AgentTarget.Matches(r.Window,r.Pid,r.Point)||
           !Desk.Free(r.Window)||(wheel&&Desk.Routing()!=2))return AgentResult.TargetChanged;
        return AgentResult.Delivered;
    }

    bool Inject(int msg,params Native.Input[] packets)
    {
        if(!Active()||humanDown||blockB||buttonBlocked)return false;
        expectedPacket=msg;
        uint sent=Native.Send(packets);
        if(sent==1&&packets.Length==2)Native.Send(packets[1]);
        // SendInput's return value alone cannot confirm that our hook let
        // the packet through. Fail closed on an unacknowledged packet.
        for(int n=0;n<50&&expectedPacket!=0&&Active();n++)Thread.Sleep(2);
        bool ok=sent==packets.Length&&expectedPacket==0;
        expectedPacket=0;
        if(!ok)Fail("B 输入未确认");
        return ok;
    }

    AgentResult Perform(AgentRequest r)
    {
        buttonBlocked=false;
        bool wheel=r.Op==AgentOp.Up||r.Op==AgentOp.Down;
        AgentResult state=Check(r,wheel);
        if(state!=AgentResult.Delivered)return state;
        Desk.Rect frame;
        if(!Desk.GetWindowRect(r.Window,out frame))return AgentResult.TargetChanged;
        agentPoint=r.Point;
        if(!Inject(Native.Motion,Native.Event(0xC001,
            Native.Normalize(r.Point.X,screen.Left,screen.Width),
            Native.Normalize(r.Point.Y,screen.Top,screen.Height))))return AgentResult.Uncertain;
        int count=r.Op==AgentOp.Double?2:1;
        for(int i=0;i<count;i++){
            Thread.Sleep(65);
            Point now;Desk.Rect after;
            state=Check(r,wheel);
            if(state!=AgentResult.Delivered)return i==0?state:AgentResult.Uncertain;
            if(!Native.GetCursorPos(out now)||now!=r.Point||
               !Desk.GetWindowRect(r.Window,out after)||after.Area!=frame.Area)
                return i==0?AgentResult.TargetChanged:AgentResult.Uncertain;
            if(r.Op==AgentOp.Move)return AgentResult.Delivered;
            if(wheel){
                var packet=Native.Event(0x800);
                packet.m.data=unchecked((uint)(r.Op==AgentOp.Down?-120:120));
                return Inject(0x20A,packet)?AgentResult.Delivered:AgentResult.Uncertain;
            }
            bool right=r.Op==AgentOp.Right;
            if(!Inject(right?0x204:Native.Down,Native.Event(right?8u:2u),Native.Event(right?16u:4u)))
                return AgentResult.Uncertain;
        }
        return AgentResult.Delivered;
    }
}
