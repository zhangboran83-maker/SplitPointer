using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// Hidden-process IPC and deterministic routing. No hook, SendInput, or cursor
// changes. Synthetic B movement and click counts only exercise the scoring.
internal static class Tests
{
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    static IntPtr h;
    static Process child;
    static int groups;

    static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException(what);
    }

    static void Passed(string what)
    {
        Console.WriteLine("ok {0}: {1}", ++groups, what);
    }

    static bool OwnHidden()
    {
        return !child.HasExited && Native.Belongs(h, child.Id) && !IsWindowVisible(h);
    }

    static void Connect()
    {
        Stopwatch time = Stopwatch.StartNew();
        while (!child.HasExited && time.ElapsedMilliseconds < 5000)
        {
            Native.EnumWindows(delegate(IntPtr window, IntPtr unused)
            {
                if (!Native.Belongs(window, child.Id)) return true;
                var name = new StringBuilder(64);
                Native.GetWindowText(window, name, name.Capacity);
                if (name.ToString() != "双鼠标实验 · A") return true;
                h = window;
                return false;
            }, IntPtr.Zero);
            if (OwnHidden() && Native.Query(h, Native.Active) == 0) return;
            Thread.Sleep(15);
        }
        throw new Exception("Hidden Receiver.exe did not become ready");
    }

    static RouteA Begin()
    {
        Check(OwnHidden(), "wrong target");
        var route = new RouteA(h);
        Check(Native.Query(h, Native.Mode, 1) == 1 && Native.Query(h, Native.Active) == 1, "start");
        Check(Matched(route), "reset");
        return route;
    }

    static bool Matched(RouteA r)
    {
        return r.Matches(Native.Query(h, Native.Counts), Native.Query(h, Native.Position),
                         Native.Query(h, Native.Faults));
    }

    static void Post(int msg, int keys, int point)
    {
        Check(OwnHidden() && Native.PostMessage(h, msg, (IntPtr)keys, (IntPtr)point), "post");
    }

    static void Drain()
    {
        // A synchronous query can overtake a PostMessage. A posted stop is
        // ordered after all previous mouse events in the receiver's queue.
        Post(Native.Mode, 0, 0);
        Stopwatch time = Stopwatch.StartNew();
        while (time.ElapsedMilliseconds < 3000)
        {
            if (Native.Query(h, Native.Active) == 0) return;
            Thread.Sleep(2);
        }
        throw new Exception("stop fence did not arrive");
    }

    static void Move(RouteA r, int x, int y, bool bMoving)
    {
        Point system = new Point(-850, 410);
        Point signal = new Point(system.X + x - r.Pointer.X, system.Y + y - r.Pointer.Y);
        Check(r.Route(Native.Motion, signal, system, bMoving, 0), "route move");
    }

    static void Button(RouteA r, int msg, int b)
    {
        Check(r.Route(msg, Point.Empty, Point.Empty, false, b), "route button");
    }

    static void Click(RouteA r, int b)
    {
        Button(r, Native.Down, b);
        Button(r, Native.Up, b);
    }

    static void Geometry()
    {
        Check(Marshal.SizeOf(typeof(Native.Input)) == 40, "x64 INPUT layout");
        Check(Native.Event(2).m.extra.ToUInt64() == Native.Tag, "B tag");
        foreach (int length in new[] { 1, 900, 1440, 1920, 3360, 3840, 7680 })
        {
            for (int px = 0; px < length; px++)
            {
                int n = Native.Normalize(px - 1920, -1920, length);
                Check(n >= 0 && n < 65536 && n * length / 65536 == px, "absolute pixel mapping");
            }
        }
        Passed("normalized absolute coordinates, negative origin, INPUT layout and B tag");
    }

    static void Run()
    {
        Connect();
        Check(Native.Query(h, Native.Mode, 9) == 0 && Native.Query(h, Native.Active) == 0, "invalid mode");
        Passed("hidden child receiver and invalid command");
        RouteA r = Begin();
        Move(r, -50, 499, true);
        Check(r.Pointer == new Point(0, 309), "bottom left clamp");
        Move(r, -1, 320, true);
        Move(r, 500, -20, false);
        Drain();
        Check(r.Pointer == new Point(419, 0) && r.Moves == 2 && r.OverlapMoves == 1 && Matched(r), "clamp");
        Passed("clipping on all edges and ignoring zero displacement");

        r = Begin();
        Check(!r.Route(Native.Up, Point.Empty, Point.Empty, false, 0), "unpaired up");
        Move(r, 146, 110, false);
        Button(r, Native.Down, 1);
        Check(!r.Route(Native.Down, Point.Empty, Point.Empty, false, 1), "duplicate down");
        Move(r, 105, 110, false);
        Button(r, Native.Up, 1);
        Check(r.InterleavedAt == -1 && r.ExpectedHits == 0, "drag into target is a miss");
        Button(r, Native.Down, 1);
        Move(r, 105, 151, false);
        Button(r, Native.Up, 1);
        Move(r, 105, 150, false);
        Click(r, 0);
        Move(r, 275, 222, false);
        Click(r, 0);
        Drain();
        Check(r.Clicks == 4 && r.ExpectedHits == 2 && !r.Concurrent(10) && Matched(r), "target boundaries");
        Passed("invalid button order, drag in/out, inclusive radius and alternating goals");

        r = Begin();
        Move(r, 105, 110, false);
        Click(r, 2);
        Check(!r.Concurrent(3), "one hit cannot pass");
        Move(r, 315, 222, false);
        Click(r, 3);
        Check(!r.Concurrent(4), "need overlapping motion");
        Move(r, 105, 110, true);
        Click(r, 6);
        Drain();
        Check(r.InterleavedAt == 2 && !r.Concurrent(2) && r.Concurrent(6) && Matched(r), "retained overlap");
        Check(!r.Matches(0, Native.Pack(r.Pointer), 0) &&
              !r.Matches(3 | (3 << 16), 0, 0) &&
              !r.Matches(3 | (3 << 16), Native.Pack(r.Pointer), 1), "false positive");
        Passed("simulated B-A-B interleave retained after late A clicks, mismatch rejection");

        r = Begin();
        Post(Native.Up, 0, 0);
        Post(Native.Motion, 1, 0);
        Post(Native.Motion, 0, 420);
        Post(Native.Motion, 0, 310 << 16);
        Post(Native.Down, 2, 0);
        Post(Native.Down, 1, 0);
        Post(Native.Down, 1, 0);
        Drain();
        Check(Native.Query(h, Native.Faults) == 7 && Native.Query(h, Native.Counts) == 0 && !Matched(r),
              "receiver detects malformed messages and outstanding press");
        Passed("receiver faults for order, flags, bounds and stopping while held");

        for (int cycle = 0; cycle < 3; cycle++)
        {
            r = Begin();
            for (int i = 0; i < 256; i++)
            {
                bool first = (i & 1) == 0;
                Move(r, first ? 105 : 315, first ? 110 : 222, first);
                Click(r, i);
            }
            Drain();
            Check(r.Clicks == 256 && r.ExpectedHits == 256 && r.OverlapMoves == 128 && Matched(r), "burst");
        }
        Passed("three reset and queue drain cycles, 768 clicks in a hidden process");
        Post(Native.Motion, 0, 0);
        Post(Native.Down, 1, 0);
        Post(Native.Up, 0, 0);
        Post(Native.Mode, 2, 0);
        Check(child.WaitForExit(3000) && child.ExitCode == 0, "receiver shutdown");
        Passed("child shutdown");
    }

    public static int Main()
    {
        try
        {
            Geometry();
            string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Receiver.exe");
            using (child = Process.Start(new ProcessStartInfo(exe, Process.GetCurrentProcess().Id + " 0 0 0")
                { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden }))
            {
                try { Run(); }
                finally
                {
                    if (OwnHidden())
                    {
                        Native.PostMessage(h, Native.Mode, (IntPtr)2, IntPtr.Zero);
                        child.WaitForExit(1000);
                    }
                }
            }
            Console.WriteLine("PASS: {0} groups. No hardware input or live B actions.", groups);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL: " + ex.Message);
            return 1;
        }
    }
}
