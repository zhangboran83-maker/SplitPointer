using System;
using System.Drawing;

internal static class DesktopMath
{
    // Candidate and system are screen pixels from the same mouse event.
    // Use long throughout so subtracting opposite signed coordinates is safe.
    internal static Point Shift(Point old, Point candidate, Point system, Rectangle bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
            throw new ArgumentOutOfRangeException("bounds");

        return new Point(
            Clamp((long)old.X + candidate.X - system.X, bounds.X, bounds.Width),
            Clamp((long)old.Y + candidate.Y - system.Y, bounds.Y, bounds.Height));
    }

    static int Clamp(long value, int origin, int length)
    {
        // Rectangle excludes its right and bottom edges.
        long last = Math.Min((long)origin + length - 1, int.MaxValue);
        return (int)Math.Max(origin, Math.Min(value, last));
    }

    internal static IntPtr Pack(Point p)
    {
        if (p.X < short.MinValue || p.X > short.MaxValue ||
            p.Y < short.MinValue || p.Y > short.MaxValue)
            throw new ArgumentOutOfRangeException("p");
        return Words(p.X, p.Y);
    }

    // WM_MOUSEWHEEL stores a signed delta in the high word. Keep MK_SHIFT and MK_CONTROL in the low word.
    internal static IntPtr Wheel(int signedDelta,int modifiers=0)
    {
        if (signedDelta < short.MinValue || signedDelta > short.MaxValue)
            throw new ArgumentOutOfRangeException("signedDelta");
        return Words(modifiers & 12, signedDelta);
    }

    static IntPtr Words(int low, int high)
    {
        uint bits = unchecked((uint)(ushort)low | ((uint)(ushort)high << 16));
        return IntPtr.Size == 8 ? new IntPtr((long)bits) : new IntPtr(unchecked((int)bits));
    }
}
