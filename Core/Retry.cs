namespace Lens;

// Only wrap connection discovery and read-only polling, never the Send operation.
public static class Reconnect {
    public static async Task<T> Run<T>(Func<Task<T>> attempt,Func<Exception,bool> transient,
        Func<int,Task> pause,CancellationToken token){
        int[] waits=[1000,2000,4000,8000];
        for(int step=0;;step++){
            token.ThrowIfCancellationRequested();
            try{return await attempt();}
            catch(Exception ex) when(step<waits.Length && !token.IsCancellationRequested && transient(ex)){
                await pause(waits[step]);
            }
        }
    }
}

// A lost acknowledgement does not mean the application failed to submit.
public sealed class SendGate {
    int state;
    public bool Attempted=>Volatile.Read(ref state)==1;
    public bool TryClaim()=>Interlocked.CompareExchange(ref state,1,0)==0;
    public void Seal()=>Interlocked.CompareExchange(ref state,2,0);
}

public sealed class RecentSubmissions {
    readonly Queue<(string build,Item item,long stamp)> recent=new();
    public void Mark(string build,Item[] items,long now){
        foreach(var item in items)recent.Enqueue((build,item,now));
        while(recent.Count>64)recent.Dequeue();
    }
    public bool Contains(string build,Item item,long now){
        while(recent.Count>0 && now-recent.Peek().stamp>=60000)recent.Dequeue();
        return recent.Any(x=>x.build==build && item.Vendor==x.item.Vendor && item.Raw==x.item.Raw);
    }
}
