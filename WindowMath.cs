using System;
using System.Drawing;

internal static class WindowMath
{
    static int Clamp(long value, long min, long max)
    {
        long bounded = Math.Max(min, Math.Min(value, max));
        return (int)Math.Max(int.MinValue, Math.Min(bounded, int.MaxValue));
    }

    internal static Point Origin(Rectangle initial, Point start, Point now, Size restored,
                                 bool fromMaximized, Rectangle work)
    {
        long dx = (long)start.X - initial.Left;
        long dy = (long)start.Y - initial.Top;
        int width = initial.Width;
        if (fromMaximized)
        {
            width = restored.Width > 0 ? restored.Width : initial.Width;
            double fraction = Math.Max(0, Math.Min(1, dx / (double)Math.Max(1, initial.Width)));
            dx = (long)Math.Round(fraction * width, MidpointRounding.AwayFromZero);
            dy = Clamp(dy, 8, 32);
        }

        int keep = Math.Min(96, Math.Max(0, Math.Min(width, work.Width)));
        return new Point(
            Clamp((long)now.X - dx, (long)work.Left + keep - width,
                  (long)work.Left + work.Width - keep),
            Clamp((long)now.Y - dy, work.Top, (long)work.Top + work.Height - 36));
    }

    internal static bool Moved(Point start,Point now,Size threshold)
    {
        return Math.Abs((long)start.X-now.X)>=Math.Max(1,threshold.Width) ||
               Math.Abs((long)start.Y-now.Y)>=Math.Max(1,threshold.Height);
    }

    static long Pixels(int logical, int dpi)
    {
        return (logical * (long)(dpi > 0 ? dpi : 96) + 48) / 96;
    }

    // The HTCLIENT fallback is geometric only. The caller must still
    // distinguish empty custom title bars from interactive controls.
    internal static bool Header(int hit, Rectangle frame, Point start, int dpi)
    {
        long x = (long)start.X - frame.X, y = (long)start.Y - frame.Y;
        if (x < 0 || x >= frame.Width || y < 0 || y >= frame.Height) return false;
        if (hit == 2) return true;
        return hit == 1 && y >= Pixels(4, dpi) && y <= Pixels(43, dpi)
            && x >= Pixels(55, dpi) && x < frame.Width - Pixels(160, dpi);
    }
}
