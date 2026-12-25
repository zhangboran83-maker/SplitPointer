using System;
using System.Drawing;
using System.Runtime.InteropServices;

internal static class Native
{
    internal const int Motion = 0x200, Down = 0x201, Up = 0x202;
    internal const int Mode = 0x8001, Counts = 0x8002, Position = 0x8003,
        Faults = 0x8004, Active = 0x8005, Ready = 0x8006;
    internal const uint Tag = 0x53504231;
    const string U = "user32.dll";

    [StructLayout(LayoutKind.Sequential)]
    internal struct MouseData
    {
        public Point pt;
        public uint data, flags, time;
        public UIntPtr extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Mouse
    {
        public int x, y;
        public uint data, flags, time;
        public UIntPtr extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Input
    {
        public uint type;
        public Mouse m;
    }

    internal delegate IntPtr Callback(int n, IntPtr w, IntPtr l);
    internal delegate bool EnumCallback(IntPtr h, IntPtr arg);
    [DllImport(U)] internal static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport(U)] internal static extern IntPtr SetWindowsHookEx(int id, Callback cb, IntPtr mod, uint tid);
    [DllImport("kernel32.dll")] internal static extern IntPtr GetModuleHandle(string name);
    [DllImport(U)] internal static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport(U)] internal static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
    [DllImport(U)] internal static extern IntPtr GetForegroundWindow();
    [DllImport(U)] internal static extern IntPtr WindowFromPoint(Point p);
    [DllImport(U)] internal static extern bool GetCursorPos(out Point p);
    [DllImport(U)] internal static extern short GetAsyncKeyState(int k);
    [DllImport(U)] static extern uint SendInput(uint n, Input[] input, int size);
    [DllImport(U)] internal static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport(U)] internal static extern IntPtr GetMessageExtraInfo();
    [DllImport(U)] internal static extern bool SetCursorPos(int x, int y);
    [DllImport(U)] internal static extern bool EnumWindows(EnumCallback cb, IntPtr arg);
    [DllImport(U)] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport(U, CharSet=CharSet.Unicode)] internal static extern int GetWindowText(IntPtr hwnd, System.Text.StringBuilder s, int length);
    [DllImport(U)] internal static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
    [DllImport(U)] internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport(U)] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);

    internal static int Query(IntPtr h, int msg, int arg = 0)
    {
        IntPtr reply;
        if (h == IntPtr.Zero || SendMessageTimeout(h,msg,(IntPtr)arg,IntPtr.Zero,0x22,100,out reply)==IntPtr.Zero)
            return -1;
        return (int)reply;
    }

    internal static bool Belongs(IntPtr hwnd, int process)
    {
        uint pid;
        return hwnd != IntPtr.Zero && GetWindowThreadProcessId(hwnd,out pid)!=0 && pid==process;
    }

    internal static int Pack(Point p) { return p.X | (p.Y << 16); }
    internal static int Normalize(int x, int origin, int length)
    {
        return (int)(((long)(x-origin)*65536+32768)/length);
    }
    internal static Input Event(uint flags, int x=0, int y=0)
    {
        var i=new Input();
        i.m.flags=flags;
        i.m.x=x;
        i.m.y=y;
        i.m.extra=(UIntPtr)Tag;
        return i;
    }
    internal static uint Send(params Input[] list)
    {
        return SendInput((uint)list.Length,list,Marshal.SizeOf(typeof(Input)));
    }
}

// Only the mouse hook can call Route during a live test. No arbitrary target
// or desktop coordinates can be supplied by remote clients or command lines.
internal sealed class RouteA
{
    internal readonly IntPtr Window;
    internal Point Pointer = new Point(210,155);
    internal bool Held;
    internal int Clicks, ExpectedHits, Moves, OverlapMoves, InterleavedAt = -1;
    bool startedOnTarget;
    internal RouteA(IntPtr hwnd) { Window=hwnd; }

    internal static Point Shift(Point p, Point signal, Point system)
    {
        return new Point(Math.Max(0,Math.Min(419,p.X+signal.X-system.X)),
                         Math.Max(0,Math.Min(309,p.Y+signal.Y-system.Y)));
    }

    bool OnTarget()
    {
        int dx=Pointer.X-((ExpectedHits&1)==0?105:315);
        int dy=Pointer.Y-((ExpectedHits&1)==0?110:222);
        return dx*dx+dy*dy<=1600;
    }

    internal bool Route(int msg, Point signal, Point system, bool movingB, int clicksB)
    {
        if(msg==Native.Motion)
        {
            Point next=Shift(Pointer,signal,system);
            if(next!=Pointer) { Moves++; if(movingB)OverlapMoves++; }
            Pointer=next;
        }
        else if(msg==Native.Down && !Held) { Held=true; startedOnTarget=OnTarget(); }
        else if(msg==Native.Up && Held)
        {
            Held=false;
            Clicks++;
            if(startedOnTarget && OnTarget())
            {
                ExpectedHits++;
                if(clicksB>0 && InterleavedAt<0) InterleavedAt=clicksB;
            }
        }
        else return false;
        return Native.PostMessage(Window,msg,(IntPtr)(Held?1:0),(IntPtr)Native.Pack(Pointer));
    }

    internal bool Matches(int counts, int position, int errors)
    {
        return !Held && errors==0 && position==Native.Pack(Pointer) &&
               counts==(Clicks | (ExpectedHits<<16));
    }
    internal bool Concurrent(int clicksB)
    {
        return ExpectedHits>=2 && OverlapMoves>0 && InterleavedAt>0 && clicksB>InterleavedAt;
    }
}
