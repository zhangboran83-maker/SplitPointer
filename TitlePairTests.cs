using System;
using System.Drawing;

internal static class TitlePairTests
{
    static TitlePair pair=new TitlePair();
    static int count;
    static void Check(bool expected,uint stamp,int x=100,int y=50,int window=5,uint pid=10,bool zoomed=false){
        bool got=pair.Tap((IntPtr)window,pid,zoomed,new Point(x,y),stamp,500,new Size(4,4));
        if(got!=expected)throw new Exception("Unexpected tap result "+count);
        count++;
    }
    static void Main(){
        Check(false,100);Check(true,600,102,48);
        Check(false,630);Check(true,740);
        Check(false,800);Check(false,1301);Check(false,1350,103);
        Check(false,1400,103,53);Check(false,1450,window:6);
        Check(false,1500,window:6,pid:11);
        Check(false,1550,window:6,pid:11,zoomed:true);
        Check(true,1590,window:6,pid:11,zoomed:true);
        Check(false,1700);pair.Clear();Check(false,1800);
        pair.Clear();Check(false,uint.MaxValue-45);Check(true,80);
        Check(false,200,-350,-200);Check(true,320,-351,-199);
        Console.WriteLine("PASS: "+count+" title-bar tap checks.");
    }
}
