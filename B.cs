using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

// One local B action. Requires an active, manually started free-mode trial.
// Hit-test again after moving. No virtual desktop switch or window activation API.
internal static class B
{
    static int Main(string[] args)
    {
        Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
        int x,y; long root;
        if(args.Length!=4 || !long.TryParse(args[1],out root) || root<=0 ||
           !int.TryParse(args[2],out x)||!int.TryParse(args[3],out y) ||
           (args[0]!="move" && args[0]!="click" && args[0]!="up" && args[0]!="down"))
        {
            Console.Error.WriteLine("B.exe move|click|up|down topLevelHwnd screenX screenY");
            return 2;
        }
        EventWaitHandle live;
        if(!EventWaitHandle.TryOpenExisting("Local\\SplitPointerBManualV2",out live))return 3;
        using(live)
        {
            IntPtr expected=(IntPtr)root;
            var p=new Point(x,y);
            bool wheel=args[0]=="up"||args[0]=="down";
            if(!Screen.FromPoint(p).Bounds.Contains(p)||!Ready(live,p,expected,wheel))return 4;
            Rectangle r=SystemInformation.VirtualScreen;
            if(Native.Send(Native.Event(0xC001,Native.Normalize(x,r.Left,r.Width),Native.Normalize(y,r.Top,r.Height)))!=1)return 5;
            Thread.Sleep(65);
            Point now;
            if(!Native.GetCursorPos(out now)||p!=now||!Ready(live,p,expected,wheel))return 6;
            if(args[0]=="move")return 0;
            if(wheel)
            {
                var input=Native.Event(0x800);input.m.data=unchecked((uint)(args[0]=="down"?-120:120));
                return Native.Send(input)==1?0:7;
            }
            uint count=Native.Send(Native.Event(2),Native.Event(4));
            if(count==1) Native.Send(Native.Event(4));
            return count==2?0:8;
        }
    }
    static bool Ready(EventWaitHandle live,Point p,IntPtr expected,bool wheel)
    {
        return live.WaitOne(0)&&!Desk.Key(27)&&!Desk.Modifier()&&!Desk.Key(1)&&!Desk.Key(2)&&
               Desk.At(p)==expected && Desk.Free(expected) && Desk.Free(Native.GetForegroundWindow()) &&
               (!wheel||Desk.Routing()==2);
    }
}
