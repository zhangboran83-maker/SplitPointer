using System;

// Standard Win32 client messages. Only one button gesture at a time.
// XBUTTON1 / XBUTTON2 are distinguished by the high word of mouseData.
internal static class Buttons
{
    internal const int Left=1,Right=2,Middle=16,X1=32,X2=64;
    internal static int Down(int msg,int high)
    {
        switch(msg){
            case 0x201:return Left;
            case 0x204:return Right;
            case 0x207:return Middle;
            case 0x20B:return high==1?X1:high==2?X2:0;
            default:return 0;
        }
    }
    internal static int Up(int msg,int high){return Down(msg-1,high);}
    internal static int Release(int key)
    {
        switch(key){
            case Left:return 0x202;
            case Right:return 0x205;
            case Middle:return 0x208;
            case X1:case X2:return 0x20C;
            default:throw new ArgumentOutOfRangeException("key");
        }
    }
    internal static IntPtr Flags(int msg,int button,int modifiers)
    {
        int x=msg==0x20B||msg==0x20C ? (button==X1?1:2)<<16 : 0;
        bool up=button!=0 && msg==Release(button);
        return (IntPtr)(x|(up?0:button)|(modifiers&12));
    }
}
