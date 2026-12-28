using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Lens;

public enum UpdateError {None,Offline,Busy,Unpublished,Invalid,Damaged,Disk}
public sealed record UpdateOffer(Version Version,string Url,long Size,string Sha256);
public sealed record UpdateCheck(UpdateError Error,UpdateOffer? Offer);

/// <summary>
/// Reads the newest published release and fetches its package. Both addresses are fixed.
/// A request carries the program version and nothing about the player, the characters or the items.
/// </summary>
public static class Updates
{
    public const string Repository="sXdeha/affixary";
    public const string Feed="https://api.github.com/repos/"+Repository+"/releases/latest";
    public const string Page="https://github.com/"+Repository+"/releases/latest";
    const string Files="https://github.com/"+Repository+"/releases/download/";
    const long Largest=64L<<20;
    public static Version Current {get;}=Short(typeof(Updates).Assembly.GetName().Version!);
    static Version Short(Version v)=>new(v.Major,v.Minor,Math.Max(0,v.Build));

    /// <summary>Null means the published release is not newer. Anything unexpected throws FormatException.</summary>
    public static UpdateOffer? Read(string json,Version current){
        try{
            using var doc=JsonDocument.Parse(json);
            var root=doc.RootElement;
            if(root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean())return null;
            string tag=root.GetProperty("tag_name").GetString()??"";
            if(!Regex.IsMatch(tag,@"\Av\d{1,4}\.\d{1,4}\.\d{1,4}\z"))throw new FormatException();
            var version=Version.Parse(tag[1..]);
            if(version<=current)return null;
            string name=$"AffixaryUpdate-{version}.exe",url=Files+tag+"/"+name;
            foreach(var file in root.GetProperty("assets").EnumerateArray()){
                if(file.GetProperty("name").GetString()!=name)continue;
                string digest=file.GetProperty("digest").GetString()??"";
                long size=file.GetProperty("size").GetInt64();
                if(file.GetProperty("browser_download_url").GetString()!=url || size is <=0 or >Largest ||
                   !Regex.IsMatch(digest,@"\Asha256:[0-9a-fA-F]{64}\z"))throw new FormatException();
                return new(version,url,size,digest[7..].ToUpperInvariant());
            }
            // Published moments ago, the package is still on its way.
            return null;
        }catch(Exception e) when(e is JsonException or KeyNotFoundException or InvalidOperationException or OverflowException or ArgumentException){
            throw new FormatException("release",e);
        }
    }

    static HttpRequestMessage Get(string url,string accept){
        var request=new HttpRequestMessage(HttpMethod.Get,url);
        request.Headers.UserAgent.ParseAdd("Affixary/"+Current);
        request.Headers.Accept.ParseAdd(accept);
        return request;
    }

    public static async Task<UpdateCheck> Check(HttpClient client,Version current,CancellationToken stop){
        // The limit of the client ends with the head of the reply. The rest has to arrive in the same time.
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop);limit.CancelAfter(client.Timeout);var token=limit.Token;
        try{
            using var request=Get(Feed,"application/vnd.github+json");
            using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
            if(response.StatusCode==HttpStatusCode.NotFound)return new(UpdateError.Unpublished,null);
            if(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests || (int)response.StatusCode>=500)return new(UpdateError.Busy,null);
            if(!response.IsSuccessStatusCode)return new(UpdateError.Invalid,null);
            await response.Content.LoadIntoBufferAsync(1<<20,token).ConfigureAwait(false);
            return new(UpdateError.None,Read(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false),current));
        }catch(FormatException){return new(UpdateError.Invalid,null);}
        catch(Exception e) when(e is HttpRequestException or OperationCanceledException or IOException){return new(UpdateError.Offline,null);}
    }

    // GitHub hands the file over from its own storage host.
    static bool Trusted(Uri? at)=>at is {Scheme:"https"} && (at.Host=="github.com" || at.Host.EndsWith(".githubusercontent.com",StringComparison.Ordinal));

    /// <summary>Writes the package only when its size and SHA256 match the release. A failed download leaves no file.</summary>
    public static async Task<UpdateError> Download(HttpClient client,UpdateOffer offer,string path,Action<int>? progress,CancellationToken token,int quietMs=30000){
        string part=path+".part";
        bool done=false;
        using var quiet=CancellationTokenSource.CreateLinkedTokenSource(token);
        try{
            quiet.CancelAfter(quietMs);
            using var request=Get(offer.Url,"application/octet-stream");
            using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,quiet.Token).ConfigureAwait(false);
            if(!response.IsSuccessStatusCode)return response.StatusCode==HttpStatusCode.NotFound?UpdateError.Unpublished:UpdateError.Busy;
            if(!Trusted(response.RequestMessage?.RequestUri))return UpdateError.Invalid;
            using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long total=0;int shown=-1;
            using(var source=await response.Content.ReadAsStreamAsync(quiet.Token).ConfigureAwait(false))
            {
                FileStream target;
                try{Directory.CreateDirectory(Path.GetDirectoryName(path)!);target=new(part,FileMode.Create,FileAccess.Write,FileShare.None);}
                catch(Exception e) when(e is IOException or UnauthorizedAccessException){return UpdateError.Disk;}
                using(target){
                    var buffer=new byte[81920];
                    for(;;){
                        quiet.CancelAfter(quietMs);
                        int n=await source.ReadAsync(buffer,quiet.Token).ConfigureAwait(false);
                        if(n==0)break;
                        total+=n;
                        if(total>offer.Size)return UpdateError.Damaged;
                        sha.AppendData(buffer,0,n);
                        try{target.Write(buffer,0,n);}catch(IOException){return UpdateError.Disk;}
                        int percent=(int)(total*100/offer.Size);
                        if(percent!=shown)progress?.Invoke(shown=percent);
                    }
                    try{target.Flush(true);}catch(IOException){return UpdateError.Disk;}
                }
            }
            if(total!=offer.Size || Convert.ToHexString(sha.GetHashAndReset())!=offer.Sha256)return UpdateError.Damaged;
            try{File.Move(part,path,true);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){return UpdateError.Disk;}
            done=true;
            return UpdateError.None;
        }catch(Exception e) when(e is HttpRequestException or OperationCanceledException or IOException){return UpdateError.Offline;}
        finally{if(!done)try{File.Delete(part);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}}
    }

    /// <summary>Only a copy made by Setup or an extracted package may be replaced. Developer builds are left alone.</summary>
    // The updater leaves this mark while it replaces program files.
    const string Mark="ExileLens program files";
    // True when the files here may belong to two versions. A mark that breaks off was written before the first file changed, so it is removed.
    public static bool Interrupted(string dir){
        string path=Path.Combine(dir,".lens-update.pending");
        try{
            if(!File.Exists(path))return false;
            string text=File.ReadAllText(path).Trim('\0');
            if(text==Mark || !Mark.StartsWith(text,StringComparison.Ordinal))return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return true;}
        try{File.Delete(path);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        return false;
    }
    public static bool Managed(string dir)=>File.Exists(Path.Combine(dir,".lens-install")) || File.Exists(Path.Combine(dir,"portable.flag"));

    /// <summary>Checks the file once more while nobody can change it, then starts it.</summary>
    public static bool Launch(string package,UpdateOffer offer,string dir,bool turkish,Action<ProcessStartInfo>? start=null){
        try{
            using var hold=new FileStream(package,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(Convert.ToHexString(SHA256.HashData(hold))!=offer.Sha256)return false;
            var info=new ProcessStartInfo(package){UseShellExecute=false,WorkingDirectory=Path.GetTempPath()};
            info.ArgumentList.Add("--from");info.ArgumentList.Add(Path.TrimEndingDirectorySeparator(dir));
            if(turkish)info.ArgumentList.Add("--tr");
            if(start!=null){start(info);return true;}
            using var process=Process.Start(info);
            return process!=null;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception){return false;}
    }
}
