using System;
using System.Drawing;

// Pure arithmetic only. No windows, hooks, or device access.
internal static class DesktopTests
{
    static int checks;

    static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        checks++;
    }

    static void Reject(Action call, string parameter)
    {
        try { call(); }
        catch (ArgumentOutOfRangeException ex)
        {
            Check(ex.ParamName == parameter, "exception parameter");
            return;
        }
        throw new InvalidOperationException("Expected exception for " + parameter);
    }

    static void ShiftTests()
    {
        var r = new Rectangle(-1920, 37, 1920, 1080);
        var pos = new Point(-100, 250);
        var system = new Point(2030, 520);
        var next = new Point(2044, 515);
        var moved = DesktopMath.Shift(pos, next, system, r);
        Check(moved == new Point(-86, 245), "relative delta in negative monitor");
        Check(DesktopMath.Shift(moved, system, next, r) == pos, "reverse delta");
        Check(DesktopMath.Shift(pos, next, next, r) == pos, "stationary");

        Point lo = new Point(int.MinValue, int.MinValue);
        Point hi = new Point(int.MaxValue, int.MaxValue);
        Point corner = DesktopMath.Shift(pos, hi, lo, r);
        Check(corner == new Point(-1, 1116), "right and bottom exclusive");
        Check(DesktopMath.Shift(corner, new Point(-1, -1), Point.Empty, r) ==
            new Point(-2, 1115), "move back from clipped corner");
        Check(DesktopMath.Shift(pos, lo, hi, r) == r.Location, "left and top inclusive");
        Check(DesktopMath.Shift(hi, lo, hi, new Rectangle(99, -2, 1, 1)) ==
            new Point(99, -2), "single pixel");
        Check(DesktopMath.Shift(hi, hi, lo, new Rectangle(1, 1, int.MaxValue, int.MaxValue)) ==
            hi, "large origin plus extent");
        Reject(() => DesktopMath.Shift(pos, next, system, Rectangle.Empty), "bounds");
        Reject(() => DesktopMath.Shift(pos, next, system, new Rectangle(1, 2, 3, -4)), "bounds");
    }

    static void WordTests()
    {
        int[] values = { short.MinValue, -1920, -120, -1, 0, 1, 37, 120, short.MaxValue };
        foreach (int y in values)
        {
            long wheel = DesktopMath.Wheel(y).ToInt64();
            Check((wheel & 0xffff) == 0 && unchecked((short)(wheel >> 16)) == y,
                  "wheel direction, precision and empty modifier mask");
            foreach (int x in values)
            {
                long raw = DesktopMath.Pack(new Point(x, y)).ToInt64();
                Check(unchecked((short)raw) == x && unchecked((short)(raw >> 16)) == y,
                      "signed coordinate round trip");
            }
        }
        if (IntPtr.Size == 8)
        {
            Check(DesktopMath.Pack(new Point(-1, -1)).ToInt64() == 0xffffffffL, "LPARAM layout");
            Check(DesktopMath.Wheel(-120).ToInt64() == 0xff880000L, "WPARAM layout");
        }
        foreach (int bad in new int[] { int.MinValue, -32769, 32768, int.MaxValue })
        {
            Reject(() => DesktopMath.Pack(new Point(bad, 0)), "p");
            Reject(() => DesktopMath.Pack(new Point(0, bad)), "p");
            Reject(() => DesktopMath.Wheel(bad), "signedDelta");
        }
    }

    public static int Main()
    {
        try
        {
            ShiftTests();
            WordTests();
            Check(DesktopMath.Wheel(-120,8).ToInt64()==0xff880008L,"Ctrl down");
            Check(DesktopMath.Wheel(120,4).ToInt64()==0x780004L,"Shift up");
            Check(DesktopMath.Wheel(30,15).ToInt64()==0x1e000cL,"high-resolution Ctrl+Shift");
            Console.WriteLine("PASS: {0} desktop arithmetic checks. No hardware input.", checks);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL: " + ex.Message);
            return 1;
        }
    }
}
