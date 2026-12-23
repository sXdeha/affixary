using System.Runtime.InteropServices;
namespace Lens;

internal sealed partial class GameCopy
{
    [DllImport("user32.dll")]static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")]static extern bool CloseClipboard();
    [DllImport("user32.dll")]static extern bool EmptyClipboard();
    [DllImport("user32.dll")]static extern nint SetClipboardData(uint format,nint data);
    [DllImport("kernel32.dll")]static extern nint GlobalAlloc(uint flags,nuint bytes);
    [DllImport("kernel32.dll")]static extern nint GlobalLock(nint handle);
    [DllImport("kernel32.dll")]static extern bool GlobalUnlock(nint handle);
    [DllImport("kernel32.dll")]static extern nint GlobalFree(nint handle);
    static nint UnicodeBlock(string text){
        var chars=(text+'\0').ToCharArray();
        nint block=GlobalAlloc(2,(nuint)(chars.Length*2));
        var ptr=block==0?0:GlobalLock(block);
        if(ptr==0){if(block!=0)GlobalFree(block);return 0;}
        Marshal.Copy(chars,0,ptr,chars.Length);
        GlobalUnlock(block);
        return block;
    }
    [DllImport("user32.dll")]static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll")]static extern nint GetClipboardData(uint format);
    [DllImport("kernel32.dll")]static extern nuint GlobalSize(nint handle);
    // Only read bounded Unicode text under the same sequence lock. Never block the UI on another clipboard holder.
    string? ReadCopy(CopyTicket ticket){
        if(!OpenClipboard(Handle))return null;
        try{
            if(!Current(ticket))return "";
            var data=GetClipboardData(13);
            if(data==0)return IsClipboardFormatAvailable(13)?null:"";
            nuint bytes=GlobalSize(data);
            if(bytes<2 || bytes>65536)return "";
            var ptr=GlobalLock(data);
            if(ptr==0)return null;
            try{
                var value=Marshal.PtrToStringUni(ptr,(int)bytes/2)!;
                int end=value.IndexOf('\0');
                return end is >0 and <=16384?value[..end]:"";
            }finally{GlobalUnlock(data);}
        }finally{CloseClipboard();}
    }
    // Recheck the sequence under the clipboard lock so a newer copy always wins.
    public uint Sequence=>GetClipboardSequenceNumber();
    public bool Publish(uint expected,string original,string draft,bool gameOnly){
        if(expected==0 || expected!=Sequence)return false;
        nint data=UnicodeBlock(draft),backup=UnicodeBlock(original);
        try{
            if(data==0 || backup==0)return false;
            bool opened=false;
            for(int attempt=0;attempt<3;attempt++){
                if(Sequence!=expected || (gameOnly && GetForegroundWindow()!=source))return false;
                if(OpenClipboard(Handle)){opened=true;break;}
                if(attempt<2)Thread.Sleep(15);
            }
            if(!opened)return false;
            try{
                if(Sequence!=expected || (gameOnly && GetForegroundWindow()!=source) || !EmptyClipboard())return false;
                if(SetClipboardData(13,data)==0){
                    if(SetClipboardData(13,backup)!=0)backup=0;
                    return false;
                }
                data=0;
                last=Sequence;
                return true;
            }finally{CloseClipboard();}
        }finally{
            if(data!=0)GlobalFree(data);
            if(backup!=0)GlobalFree(backup);
        }
    }
}
