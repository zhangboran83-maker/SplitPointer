using System;
using System.Diagnostics;
using System.Text;
using System.Windows.Automation;

internal static class Page
{
    internal static bool Match(IntPtr h)
    {
        if(h==IntPtr.Zero || !Desk.IsWindowVisible(h) || !Desk.ClassName(h).StartsWith("Chrome_WidgetWin"))return false;
        var title=new StringBuilder(500);
        Native.GetWindowText(h,title,title.Capacity);
        return title.ToString().Contains("/SplitPointer: Two pointers on one Windows desktop");
    }
    internal static IntPtr Browser()
    {
        int n=0;IntPtr win=IntPtr.Zero;
        Native.EnumWindows(delegate(IntPtr h,IntPtr arg){
            if(Match(h)){win=h;n++;}
            return true;
        },IntPtr.Zero);
        return n==1?win:IntPtr.Zero;
    }
    internal static AutomationElement Find(AutomationElement scope,string name)
    {
        return scope.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,name));
    }
    internal static AutomationElement Document(IntPtr win)
    {
        return AutomationElement.FromHandle(win).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
    }
    internal sealed class Reading {
        internal int Top, Bottom, Height, Width, Left, Y;
        internal bool Table, AtStart;
        internal double Percent;
    }
    internal static Reading Read(IntPtr win,bool full)
    {
        if(!Match(win))return null;
        var doc=Document(win);
        if(doc==null)return null;
        var head=Find(doc,"怎么判断结果");
        var last=Find(doc,"同时移动");
        if(head==null||last==null)return null;
        var r=doc.Current.BoundingRectangle;
        var t=head.Current.BoundingRectangle;
        var z=last.Current.BoundingRectangle;
        if(r.IsEmpty||t.IsEmpty||z.IsEmpty||z.Top<t.Top)return null;
        bool ok=t.Top>=r.Top+58 && z.Bottom<=r.Bottom-8 && !head.Current.IsOffscreen && !last.Current.IsOffscreen;
        if(full && ok)
        {
            foreach(var label in new[]{"A 发送 / 收到","A 命中","B 发送 / 按钮响应","同时移动"}){
                var row=Find(doc,label);
                if(row==null || row.Current.IsOffscreen || row.Current.BoundingRectangle.Top<r.Top ||
                   row.Current.BoundingRectangle.Bottom>r.Bottom) {ok=false;break;}
            }
        }
        object scroll;
        if(!doc.TryGetCurrentPattern(ScrollPattern.Pattern,out scroll))return null;
        double pct=((ScrollPattern)scroll).Current.VerticalScrollPercent;
        if(pct<0||pct>100||double.IsNaN(pct))return null;
        return new Reading{AtStart=pct<0.001,Percent=pct,Top=(int)(t.Top-r.Top),Bottom=(int)(z.Bottom-r.Top),Height=(int)r.Height,Width=(int)r.Width,
                           Left=(int)r.Left,Y=(int)r.Top,Table=ok};
    }
}
