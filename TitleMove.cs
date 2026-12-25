using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Direct manipulation by the person holding A. Window coordinates only,
// never the window title, document, text, or native cursor position.
internal sealed class TitleMove
{
    const string U="user32.dll";
    [DllImport(U)] static extern bool IsZoomed(IntPtr h);
    [DllImport(U)] static extern bool ShowWindowAsync(IntPtr h,int command);
    [DllImport(U)] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport(U)] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport(U)] static extern IntPtr SendMessageTimeout(IntPtr h,int msg,IntPtr key,IntPtr p,uint flags,uint timeout,out IntPtr result);

    [DllImport(U)] static extern uint GetDoubleClickTime();
    readonly TitlePair taps=new TitlePair();
    uint downAt;
    IntPtr pendingZoom;
    uint zoomPid;
    long zoomDeadline;
    bool wantMax;
    internal int Toggles, Maximized, Restored, Unconfirmed;
    internal void InterruptTap(){taps.Clear();}
    internal IntPtr Window;
    uint pid;
    internal Point Down;
    Rectangle initial;
    bool fromMax, restoreSent, released, moving, pending, client;
    long restoreAt;
    Point desired, last;
    bool sent;
    internal int Starts, Finalized, Restores, Frames, WithB, Cancelled;
    internal string Problem;
    internal bool Busy {get{return Window!=IntPtr.Zero;}}
    internal bool Moving {get{return Busy && moving;}}
    internal bool Released {get{return released && Busy;}}

    internal bool TryBegin(IntPtr root,Point p,uint timestamp)
    {
        if(Busy || root==IntPtr.Zero || Desk.IsIconic(root) || !Desk.IsWindowVisible(root))return false;
        Desk.Rect r;
        if(!Desk.GetWindowRect(root,out r)||!r.Area.Contains(p))return false;

        int dpi=(int)GetDpiForWindow(root);
        if(dpi<=0)dpi=96;
        if(p.Y-r.top>Math.Max(80,64*dpi/96))return false;
        IntPtr h;
        if(SendMessageTimeout(root,0x84,IntPtr.Zero,DesktopMath.Pack(p),0x23,35,out h)==IntPtr.Zero)return false;
        int hit=unchecked((int)h.ToInt64());
        if(!WindowMath.Header(hit,r.Area,p,dpi))return false;
        if(hit==1 && (GetWindowLong(root,-16)&0x00C00000)==0 && !Desk.ClassName(root).StartsWith("Chrome_WidgetWin"))return false;
        Native.GetWindowThreadProcessId(root,out pid);
        downAt=timestamp;Window=root;initial=r.Area;Down=p;desired=p;client=hit==1;
        fromMax=IsZoomed(root);
        restoreSent=released=moving=pending=sent=false;
        if(root!=Native.GetForegroundWindow())Desk.SetForegroundWindow(root);
        return true;
    }
    internal void Track(Point p)
    {
        if(!Busy||released)return;
        desired=p;
        if(!moving && WindowMath.Moved(Down,p,SystemInformation.DragSize)){
            taps.Clear();Starts++;moving=true;
        }
        pending=moving;
    }
    // True only for a tap on a custom client header (for example a tab).
    internal bool Release(Point p,long ms)
    {
        Track(p);
        if(!moving){
            IntPtr h=Window;Window=IntPtr.Zero;
            if(!Native.Belongs(h,(int)pid) || Desk.At(p)!=h || Native.GetForegroundWindow()!=h ||
                (GetWindowLong(h,-16)&0x00010000)==0 || IsZoomed(h)!=fromMax){
                taps.Clear();return client;
            }
            if(!taps.Tap(h,pid,fromMax,Down,downAt,GetDoubleClickTime(),SystemInformation.DoubleClickSize))return client;
            if(pendingZoom!=IntPtr.Zero)return false;
            wantMax=!fromMax;Toggles++;
            // Send exactly one standard window command. Do not synthesize a
            // system click or borrow B. Read the actual window state back.
            if(!Native.PostMessage(h,0x112,(IntPtr)(wantMax?0xF030:0xF120),IntPtr.Zero)){
                Unconfirmed++;return false;
            }
            pendingZoom=h;zoomPid=pid;zoomDeadline=ms+1200;
            return false;
        }
        released=true;
        return false;
    }
    void Drop(string why)
    {
        Problem=why;Window=IntPtr.Zero;Cancelled++;
    }
    internal void Pump(long ms)
    {
        if(pendingZoom!=IntPtr.Zero){
            if(!Native.Belongs(pendingZoom,(int)zoomPid)){Unconfirmed++;pendingZoom=IntPtr.Zero;}
            else if(IsZoomed(pendingZoom)==wantMax && !Desk.IsIconic(pendingZoom)){
                if(wantMax)Maximized++;else Restored++;
                pendingZoom=IntPtr.Zero;
            }else if(ms>zoomDeadline){Unconfirmed++;pendingZoom=IntPtr.Zero;}
        }
        if(!Moving)return;
        if(!Native.Belongs(Window,(int)pid) || Desk.IsIconic(Window) || !Desk.IsWindowVisible(Window))
        {Drop("拖动窗口状态变化");return;}
        if(IsZoomed(Window))
        {
            if(!restoreSent && fromMax){
                restoreSent=true;restoreAt=ms;Restores++;
                if(!ShowWindowAsync(Window,9))Drop("最大化窗口还原失败");
            }
            else if(!fromMax || ms-restoreAt>900)Drop("等待还原超时");
            return;
        }
        Desk.Rect current;
        if(!Desk.GetWindowRect(Window,out current)){Drop("窗口位置读取失败");return;}
        if(pending){
            Point origin=WindowMath.Origin(initial,Down,desired,current.Area.Size,fromMax,Screen.FromPoint(desired).WorkingArea);
            // SWP_ASYNCWINDOWPOS | NOOWNERZORDER | NOACTIVATE | NOZORDER | NOSIZE
            if(!sent || last!=origin){
                if(!Native.SetWindowPos(Window,IntPtr.Zero,origin.X,origin.Y,0,0,0x4215))
                {Drop("目标应用拒绝移动");return;}
                Frames++;last=origin;sent=true;
            }
            pending=false;
            if(released)restoreAt=ms;
        }
        if(released)
        {
            if(Math.Abs(current.left-last.X)<=3 && Math.Abs(current.top-last.Y)<=3){
                if(current.left!=initial.Left || current.top!=initial.Top)Finalized++;
                Window=IntPtr.Zero;
            }
            else if(ms-restoreAt>450)Drop("拖动落点未核实");
        }
    }
}
