using System;
using System.Drawing;

// Pair complete, non-dragging taps. Use the physical packet clock, not the
// time the UI thread happened to process the two events.
internal sealed class TitlePair
{
    IntPtr window;
    uint pid, time;
    Point last;
    bool zoomed;

    internal void Clear(){window=IntPtr.Zero;}
    internal bool Tap(IntPtr w,uint process,bool maximized,Point point,uint stamp,
                      uint interval,Size area)
    {
        long dx=(long)point.X-last.X,dy=(long)point.Y-last.Y;
        if(window!=IntPtr.Zero && window==w && pid==process && maximized==zoomed &&
           unchecked(stamp-time)<=interval && 2*Math.Abs(dx)<=area.Width && 2*Math.Abs(dy)<=area.Height)
        {
            Clear();
            return true;
        }
        window=w;pid=process;zoomed=maximized;last=point;time=stamp;
        return false;
    }
}
