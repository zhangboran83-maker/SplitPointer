using System;
using System.Drawing;
using System.IO.MemoryMappedFiles;
using System.Threading;

// A single fixed-size slot per session. No paths, scripts, key codes or sockets.
// The ID isolates cooperating callers. It is not a security boundary against
// other processes running as the same Windows user.
internal enum AgentOp { Move=1, Click, Right, Double, Up, Down }
internal enum AgentResult { Delivered=1, Invalid, BusyA, TargetChanged, Uncertain, Expired, Closed, InUse }

internal struct AgentRequest
{
    internal AgentOp Op;
    internal IntPtr Window;
    internal int Pid, Created;
    internal Point Point;
    internal bool Valid {
        get {return Op>=AgentOp.Move && Op<=AgentOp.Down && Pid>0 &&
                    Window.ToInt64()>0 && Window.ToInt64()<=uint.MaxValue;}
    }
    internal bool Fresh { get {return unchecked((uint)(Environment.TickCount-Created))<1200;} }
    internal static bool Parse(string[] args,out AgentRequest r)
    {
        r=new AgentRequest();
        int x,y,pid;
        uint hwnd;
        if(args.Length!=6||!uint.TryParse(args[2],out hwnd)||!int.TryParse(args[3],out pid)||
           !int.TryParse(args[4],out x)||!int.TryParse(args[5],out y))return false;
        switch(args[0]){
            case "move":r.Op=AgentOp.Move;break;
            case "click":r.Op=AgentOp.Click;break;
            case "right":r.Op=AgentOp.Right;break;
            case "double":r.Op=AgentOp.Double;break;
            case "up":r.Op=AgentOp.Up;break;
            case "down":r.Op=AgentOp.Down;break;
            default:return false;
        }
        r.Window=new IntPtr((long)hwnd);r.Pid=pid;r.Point=new Point(x,y);
        return r.Valid;
    }
}

internal sealed class AgentLink : IDisposable
{
    internal const string Singleton=@"Local\SplitPointerLabV1";
    internal const int Duration=180000;
    readonly string prefix;
    MemoryMappedFile file;
    MemoryMappedViewAccessor slot;
    internal EventWaitHandle Ready,Stop,Done,StartAck;
    EventWaitHandle pending,answered;
    static EventWaitHandle Signal(string name,bool create,bool manual)
    {
        if(!create)return EventWaitHandle.OpenExisting(name);
        bool first;
        var e=new EventWaitHandle(false,manual?EventResetMode.ManualReset:EventResetMode.AutoReset,name,out first);
        if(first)return e;
        e.Dispose();throw new InvalidOperationException();
    }
    internal AgentLink(string id,bool create)
    {
        Guid g;
        if(!Guid.TryParseExact(id,"N",out g)||g==Guid.Empty)throw new ArgumentException();
        prefix=@"Local\SplitPointer.B1."+g.ToString("N")+".";
        try {
            file=create?MemoryMappedFile.CreateNew(prefix+"slot",64):MemoryMappedFile.OpenExisting(prefix+"slot");
            slot=file.CreateViewAccessor(0,64);
            Ready=Signal(prefix+"ready",create,true);
            Stop=Signal(prefix+"stop",create,true);
            Done=Signal(prefix+"done",create,true);
            StartAck=Signal(prefix+"ack",create,true);
            pending=Signal(prefix+"request",create,false);
            answered=Signal(prefix+"answer",create,false);
        } catch { Dispose();throw; }
    }
    internal bool Live {get{return Ready.WaitOne(0)&&!Stop.WaitOne(0)&&!Done.WaitOne(0);}}
    internal int Remaining {get{return Math.Max(0,Duration-unchecked(Environment.TickCount-slot.ReadInt32(0)));}}
    internal void Open(){slot.Write(0,Environment.TickCount);Ready.Set();}
    internal void Finish(){Ready.Reset();Stop.Set();Done.Set();}
    internal AgentResult Send(AgentRequest r)
    {
        if(!r.Valid)return AgentResult.Invalid;
        if(!Live)return AgentResult.Closed;
        using(var writer=new Mutex(false,prefix+"writer")){
            try {if(!writer.WaitOne(0))return AgentResult.InUse;}
            catch(AbandonedMutexException){Stop.Set();return AgentResult.Uncertain;}
            try{
                if(!Live)return AgentResult.Closed;
                // A client that died between publication and reply leaves an
                // unresolved slot. Never allow a later action to consume it.
                if(slot.ReadInt32(4)!=0){Stop.Set();return AgentResult.Uncertain;}
                slot.Write(4,1);
                slot.Write(8,(int)r.Op);slot.Write(12,r.Pid);slot.Write(16,r.Window.ToInt64());
                slot.Write(24,r.Point.X);slot.Write(28,r.Point.Y);
                slot.Write(32,Environment.TickCount);
                pending.Set();
                if(WaitHandle.WaitAny(new WaitHandle[]{answered,Done},2200)!=0){
                    Stop.Set();return AgentResult.Uncertain;
                }
                AgentResult result=(AgentResult)slot.ReadInt32(36);
                slot.Write(4,0);
                return result;
            }finally{writer.ReleaseMutex();}
        }
    }
    internal void Poll(Func<AgentRequest,AgentResult> perform)
    {
        if(!pending.WaitOne(0))return;
        var r=new AgentRequest{Op=(AgentOp)slot.ReadInt32(8),Pid=slot.ReadInt32(12),
            Window=new IntPtr(slot.ReadInt64(16)),Point=new Point(slot.ReadInt32(24),slot.ReadInt32(28)),
            Created=slot.ReadInt32(32)};
        AgentResult result=!Live?AgentResult.Closed:!r.Valid?AgentResult.Invalid:
            !r.Fresh?AgentResult.Expired:perform(r);
        slot.Write(36,(int)result);
        answered.Set();
    }
    public void Dispose()
    {
        foreach(IDisposable d in new IDisposable[]{answered,pending,StartAck,Done,Stop,Ready,slot,file})
            if(d!=null)d.Dispose();
    }
}
