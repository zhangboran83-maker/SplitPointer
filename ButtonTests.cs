using System;
internal static class ButtonTests
{
    static int checks;
    static void Check(bool ok){if(!ok)throw new Exception("button test "+checks);checks++;}
    static void Pair(int msg,int id,int mask){
        Check(Buttons.Down(msg,id)==mask);
        Check(Buttons.Up(msg+1,id)==mask);
        Check(Buttons.Release(mask)==msg+1);
        Check(Buttons.Flags(msg,mask,0).ToInt64()==((id<<16)|mask));
        Check(Buttons.Flags(0x200,mask,4).ToInt64()==(mask|4));
        Check(Buttons.Flags(msg+1,mask,8).ToInt64()==((id<<16)|8));
        Check(Buttons.Up(msg,id)==0);
        Check(Buttons.Down(msg+1,id)==0);
    }
    static void Main(){
        Pair(0x201,0,1);Pair(0x204,0,2);Pair(0x207,0,16);
        Pair(0x20B,1,32);Pair(0x20B,2,64);
        Check(Buttons.Down(0x20B,0)==0);
        Check(Buttons.Up(0x20C,3)==0);
        Check(Buttons.Flags(0x203,1,0).ToInt64()==1);
        Console.WriteLine("PASS: "+checks+" mouse button and modifier checks.");
    }
}
