using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Lens;

// Never fall back to plaintext. Separate files bind each credential to one fixed provider.
internal sealed class PrivateStore(string folder){
    internal sealed class Credential {
        public string Model {get;set;}="";
        public string Secret {get;set;}="";
    }
    internal sealed record Pending(string Raw,bool Vendor);
    // Part of the encryption. Changing it would make saved keys unreadable.
    static byte[] Salt(string name)=>Encoding.UTF8.GetBytes("ExileLens/1/"+name);
    public T? Read<T>(string name) where T:class {
        var file=Path.Combine(folder,name+".dat");
        byte[] encrypted;
        try{encrypted=File.ReadAllBytes(file);}
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
        byte[] raw=ProtectedData.Unprotect(encrypted,Salt(name),DataProtectionScope.CurrentUser);
        try{return JsonSerializer.Deserialize<T>(raw)??throw new InvalidDataException();}
        finally{CryptographicOperations.ZeroMemory(raw);}
    }
    public void Write<T>(string name,T? value) where T:class{
        string file=Path.Combine(folder,name+".dat");
        if(value==null){if(Directory.Exists(folder))File.Delete(file);return;}
        Directory.CreateDirectory(folder);
        byte[] raw=JsonSerializer.SerializeToUtf8Bytes(value);
        try{
            byte[] data=ProtectedData.Protect(raw,Salt(name),DataProtectionScope.CurrentUser);
            string next=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var target=new FileStream(next,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                target.Write(data);target.Flush(true);
            }
            File.Move(next,file,true);
        }finally{CryptographicOperations.ZeroMemory(raw);}
    }
    internal static bool StorageError(Exception e)=>e is CryptographicException or UnauthorizedAccessException or IOException or
        System.Security.SecurityException or JsonException or InvalidDataException or PlatformNotSupportedException;
}

internal sealed partial class Session {
    readonly PrivateStore vault;
    private PrivateStore.Credential? credentials;
    internal Provider Service=>Provider.Find(S.ProviderId)!;
    internal bool Api=>S.ChatMode && S.UseApi;
    internal bool Configured=>Api && credentials!=null;
    internal string Model=>credentials?.Model??"";
    internal string Route=>UniversalRequest.RouteFor(S,Model);
    string QueueFile=>"pending-"+P.MemoryId.ToString("N")+"-"+Service.Id;
    bool queueUnavailable;
    internal PrivateStore.Credential? GetCredential(string provider){
        if(Provider.Find(provider)==null)return null;
        try{return vault.Read<PrivateStore.Credential>("api-"+provider);}
        catch(Exception e) when(PrivateStore.StorageError(e)){return null;}
    }
    internal bool SaveCredential(string provider,string model,string key,bool forget){
        if(Provider.Find(provider)==null)return false;
        if(!forget && (!Provider.ModelOk(model)||!Provider.KeyOk(key)))return false;
        try{
            vault.Write<PrivateStore.Credential>("api-"+provider,forget?null:new(){Model=model,Secret=key});
            return true;
        }catch(Exception e) when(PrivateStore.StorageError(e)){return false;}
    }
    internal void LoadRoute(){
        queueUnavailable=false;
        credentials=Api?GetCredential(Service.Id):null;
        if(credentials!=null && (!Provider.ModelOk(credentials.Model)||!Provider.KeyOk(credentials.Secret)))credentials=null;
        Connection=!S.ChatMode?Words.StatsMode:!Api?Words.NotTestedYet:Configured?Words.ApiReady:Words.KeyInvalid;
        if(!Api)return;
        try{
            var items=vault.Read<PrivateStore.Pending[]>(QueueFile);
            if(items==null)return;
            if(items.Length>SmartQueue.Capacity)throw new InvalidDataException();
            foreach(var saved in items){
                if(saved?.Raw==null)throw new InvalidDataException();
                var item=Reader.Parse(saved.Raw);item.Vendor=saved.Vendor;
                if(item.Raw.Length>18000 || Queue.Add(item,0,S.BatchCompare)!=SmartQueue.Added.Queued)
                    throw new InvalidDataException();
            }
            Queue.RemoveWorn(P);Queue.PauseAfterSleep(false);
            if(Queue.Paused)AskStatus=Words.PendingQueue;
        }catch(Exception ex) when(PrivateStore.StorageError(ex)||ex is FormatException or System.Text.RegularExpressions.RegexMatchTimeoutException){
            queueUnavailable=true;Queue.Reset();Connection=Words.JournalError;Failure(Connection);
        }
    }
    bool Checkpoint(){
        if(!Api)return true;
        if(!queueUnavailable)try{
            var items=Queue.Active.Concat(Queue.Waiting).Select(i=>new PrivateStore.Pending(i.Raw,i.Vendor)).ToArray();
            vault.Write<PrivateStore.Pending[]>(QueueFile,items.Length==0?null:items);
            return true;
        }catch(Exception ex) when(PrivateStore.StorageError(ex)){}
        Queue.PauseAfterSleep(false);Failure(Words.JournalError);Status(Words.JournalError,true,true);return false;
    }
}
