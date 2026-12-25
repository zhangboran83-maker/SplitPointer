using System;
using System.Drawing;

internal static class WindowMathTests
{
    static int count;

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
        count++;
    }

    static void Run()
    {
        Rectangle work = new Rectangle(-1920, -100, 1920, 1080);
        Rectangle frame = new Rectangle(-1600, 50, 1000, 680);
        Point start = new Point(-1290, 70);
        Size size = new Size(800, 530);
        Check(WindowMath.Origin(frame, start, start, size, false, work) == frame.Location, "identity");
        Check(WindowMath.Origin(frame, start, new Point(-1090, 43), size, false, work)
            == new Point(-1400, 23), "preserve offsets");
        Check(WindowMath.Origin(frame, start, new Point(-3900, -800), size, false, work)
            == new Point(-2824, -100), "top left clamp");
        Check(WindowMath.Origin(frame, start, new Point(999, 1600), size, false, work)
            == new Point(-96, 944), "bottom right clamp");
        Check(WindowMath.Origin(work, new Point(-1440, -98), new Point(-800, 70), size, true, work)
            == new Point(-1000, 62), "restore quarter width and minimum y");
        Check(WindowMath.Origin(work, new Point(-480, -50), new Point(-1000, 70), size, true, work)
            == new Point(-1600, 38), "restore three quarter width and maximum y");
        Check(WindowMath.Origin(work, new Point(-1440, -77), new Point(-900, 10), size, true, work)
            == new Point(-1100, -13), "restore keeps intermediate y");
        var second = new Rectangle(1920, 30, 1440, 852);
        Check(WindowMath.Origin(frame, start, new Point(2500, 80), size, false, second)
            == new Point(2190, 60), "switch monitor");
        Check(WindowMath.Origin(work, start, new Point(-5000, 80), size, true, second)
            == new Point(1216, 48), "use restored width for visibility");

        Check(WindowMath.Header(2, frame, new Point(-1599, 51), 96), "native caption");
        Check(!WindowMath.Header(2, frame, new Point(-1601, 51), 96), "outside frame");
        Check(!WindowMath.Header(8, frame, start, 96), "not client or caption");
        Check(WindowMath.Header(1, frame, new Point(-1545,54), 96), "top left inclusive");
        Check(WindowMath.Header(1, frame, new Point(-761,93), 96), "bottom right inclusive");
        Check(!WindowMath.Header(1, frame, new Point(-1546,70), 96), "left exclusion");
        Check(!WindowMath.Header(1, frame, new Point(-760,70), 96), "right exclusion");
        Check(!WindowMath.Header(1, frame, new Point(-1000,53), 96), "top exclusion");
        Check(!WindowMath.Header(1, frame, new Point(-1000,94), 96), "bottom exclusion");
        Check(WindowMath.Header(1, frame, new Point(-1490,136), 192), "scaled boundaries");
        Check(!WindowMath.Header(1, frame, new Point(-1491,60), 192), "scaled left exclusion");
        Check(!WindowMath.Header(1, frame, new Point(-920,60), 192), "scaled right exclusion");
        Check(!WindowMath.Header(1, frame, new Point(-1100,57), 192), "scaled top exclusion");
        Check(!WindowMath.Header(1, frame, new Point(-1100,137), 192), "scaled bottom exclusion");
    }

    public static int Main()
    {
        try
        {
            Run();
            Console.WriteLine("PASS: {0} window geometry checks.", count);
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("FAIL: " + e.Message);
            return 1;
        }
    }
}
