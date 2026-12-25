using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text;

internal static class Desk
{
    const string U="user32.dll";
    [StructLayout(LayoutKind.Sequential)] internal struct Rect {
        public int left,top,right,bottom;
        public Rectangle Area { get { return Rectangle.FromLTRB(left,top,right,bottom); } }
    }
    [StructLayout(LayoutKind.Sequential)] struct Gui {
        public int size,flags;
        public IntPtr active,focus,capture,menu,move,caret;
        public Rect rc;
    }
    [DllImport(U)] internal static extern bool GetWindowRect(IntPtr h,out Rect rect);
    [DllImport(U)] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport(U)] internal static extern bool IsIconic(IntPtr h);
    [DllImport(U)] internal static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport(U)] internal static extern bool GetClientRect(IntPtr h,out Rect r);
    [DllImport(U)] internal static extern bool SetForegroundWindow(IntPtr h);
    [DllImport(U)] internal static extern IntPtr GetAncestor(IntPtr h,int mode);
    [DllImport(U)] static extern bool GetGUIThreadInfo(uint tid,ref Gui g);
    [DllImport(U)] static extern bool SystemParametersInfo(uint action,uint param,out uint val,uint flags);
    [DllImport(U, CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder sb,int len);

    internal static string ClassName(IntPtr h) {
        var sb=new StringBuilder(256); GetClassName(h,sb,sb.Capacity);return sb.ToString();
    }
    internal static IntPtr Root(IntPtr h) {return GetAncestor(h,2);}
    internal static IntPtr At(Point p) {return Root(Native.WindowFromPoint(p));}
    internal static uint Routing() {
        uint v; return SystemParametersInfo(0x201C,0,out v,0)?v:99;
    }
    internal static bool Free(IntPtr h) {
        uint pid; uint tid=Native.GetWindowThreadProcessId(h,out pid);
        Gui g=new Gui(); g.size=Marshal.SizeOf(typeof(Gui));
        return tid!=0 && GetGUIThreadInfo(tid,ref g) && g.capture==IntPtr.Zero &&
               g.menu==IntPtr.Zero && g.move==IntPtr.Zero && (g.flags&30)==0;
    }
    internal static bool Key(int k) {return Native.GetAsyncKeyState(k)<0;}
    internal static bool Modifier() {return Key(16)||Key(17)||Key(18)||Key(91)||Key(92);}
}
