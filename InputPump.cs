using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// The hook thread never does accessibility queries, hit tests or window moves.
// Its queue is drained on the UI thread, in physical device order.
internal sealed class InputPump
{
    const uint Quit=0x12;
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint id,uint msg,IntPtr w,IntPtr l);
    internal struct Packet {public int msg,x,y,delta,keys; public uint time;}
    internal readonly ConcurrentQueue<Packet> Queue=new ConcurrentQueue<Packet>();
    readonly Native.Callback callback;
    readonly ManualResetEvent ready=new ManualResetEvent(false);
    IntPtr hook;
    uint tid;
    internal InputPump(Native.Callback cb){callback=cb;}
    internal bool Start()
    {
        var thread=new Thread(Run){IsBackground=true,Name="SplitPointer input"};
        thread.Start();
        if(!ready.WaitOne(2000)){Stop();return false;}
        return hook!=IntPtr.Zero;
    }
    volatile bool stopped;
    void Run()
    {
        tid=GetCurrentThreadId();
        try {
            using(var starter=new System.Windows.Forms.Timer()){
                starter.Interval=1;
                starter.Tick+=delegate{
                    starter.Stop();
                    if(!stopped)hook=Native.SetWindowsHookEx(14,callback,Native.GetModuleHandle(null),0);
                    ready.Set();
                    if(stopped||hook==IntPtr.Zero)Application.ExitThread();
                };
                starter.Start();
                Application.Run();
            }
        }finally{
            IntPtr h=Interlocked.Exchange(ref hook,IntPtr.Zero);
            if(h!=IntPtr.Zero)Native.UnhookWindowsHookEx(h);
            ready.Set();
        }
    }
    internal void Stop()
    {
        stopped=true;
        IntPtr h=Interlocked.Exchange(ref hook,IntPtr.Zero);
        if(h!=IntPtr.Zero)Native.UnhookWindowsHookEx(h);
        if(tid!=0)PostThreadMessage(tid,Quit,IntPtr.Zero,IntPtr.Zero);
    }
}
