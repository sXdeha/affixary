using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Lens;

// Every answer comes from memory. No test here opens a connection or starts a program.
static class UpdateTests {
    sealed class Web:HttpMessageHandler {
        public Func<HttpRequestMessage,HttpResponseMessage> Answer=_=>new(HttpStatusCode.OK);
        public readonly List<HttpRequestMessage> Seen=[];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token){
            Seen.Add(r);
            var a=Answer(r);a.RequestMessage??=r;
            return Task.FromResult(a);
        }
    }
    // Sends the first half, then stays silent.
    sealed class Stalled(byte[] data):Stream {
        int at;
        public override async ValueTask<int> ReadAsync(Memory<byte> to,CancellationToken token=default){
            if(at>=data.Length/2)await Task.Delay(Timeout.Infinite,token);
            int n=Math.Min(to.Length,data.Length/2-at);data.AsMemory(at,n).CopyTo(to);at+=n;return n;
        }
        public override int Read(byte[] b,int o,int c)=>throw new NotSupportedException();
        public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
        public override long Length=>throw new NotSupportedException();
        public override long Position{get=>at;set=>throw new NotSupportedException();}
        public override void Flush(){}public override long Seek(long o,SeekOrigin w)=>throw new NotSupportedException();
        public override void SetLength(long v)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
    }
    static string Release(string tag,byte[] data,string? url=null,string? digest=null,string? name=null,bool draft=false,bool pre=false,long? size=null){
        string file=name??$"AffixaryUpdate-{tag.TrimStart('v')}.exe";
        return JsonSerializer.Serialize(new{tag_name=tag,draft,prerelease=pre,assets=new object[]{
            new{name="AffixarySetup-"+tag+".exe",size=5,digest=(string?)null,browser_download_url="https://example.invalid/"},
            new{name=file,size=size??data.Length,digest=digest??"sha256:"+Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant(),
                browser_download_url=url??$"https://github.com/{Updates.Repository}/releases/download/{tag}/{file}"}}});
    }
    public static void Run(Action<bool,string> check){
        var now=new Version(1,13,0);
        var data=RandomNumberGenerator.GetBytes(300_000);
        bool Broken(string json){try{Updates.Read(json,now);return false;}catch(FormatException){return true;}}
        check(Updates.Read(Release("v1.13.1",data),now) is {Version.Build:1} && Updates.Read(Release("v1.20.0",data),now) is {Version.Minor:20} && Updates.Read(Release("v2.0.0",data),now)!=null,"a later release is offered, also after skipped ones");
        check(Updates.Read(Release("v1.13.0",data),now)==null && Updates.Read(Release("v1.9.9",data),now)==null,"the same or an earlier release is not offered");
        check(Updates.Read(Release("v1.13.1",data,draft:true),now)==null && Updates.Read(Release("v1.13.1",data,pre:true),now)==null,"drafts and previews are not offered");
        check(Updates.Read(Release("v1.13.1",data,name:"Other.exe"),now)==null,"a release without its package is not offered yet");
        check(Broken("{}") && Broken("not json") && Broken("[]") && Broken(Release("1.13.1",data)) && Broken(Release("v1.13.1/../x",data)),"unreadable release data is refused");
        check(Broken(Release("v1.13.1",data,url:"https://github.com/someone/else/releases/download/v1.13.1/AffixaryUpdate-1.13.1.exe")) &&
            Broken(Release("v1.13.1",data,url:"http://github.com/"+Updates.Repository+"/releases/download/v1.13.1/AffixaryUpdate-1.13.1.exe")),"a package from another address is refused");
        check(Broken(Release("v1.13.1",data,digest:"")) && Broken(Release("v1.13.1",data,digest:"md5:00")) && Broken(Release("v1.13.1",data,size:1L<<40)) && Broken(Release("v1.13.1",data,size:0)),"a package without a checksum or with an absurd size is refused");

        var web=new Web();
        using var client=new HttpClient(web);
        UpdateCheck Ask()=>Updates.Check(client,now,default).GetAwaiter().GetResult();
        web.Answer=_=>new(HttpStatusCode.OK){Content=new StringContent(Release("v1.13.1",data))};
        var offer=Ask().Offer!;
        var sent=web.Seen.Single();
        check(offer.Size==data.Length && sent.RequestUri!.AbsoluteUri==Updates.Feed && sent.Method==HttpMethod.Get && sent.Content==null &&
            sent.Headers.Select(h=>h.Key).Order().SequenceEqual(["Accept","User-Agent"]) && sent.Headers.UserAgent.ToString()=="Affixary/"+Updates.Current,"the check sends the program version and nothing else");
        UpdateError Code(HttpStatusCode code){web.Answer=_=>new(code);return Ask().Error;}
        check(Code(HttpStatusCode.NotFound)==UpdateError.Unpublished && Code(HttpStatusCode.Forbidden)==UpdateError.Busy && Code(HttpStatusCode.TooManyRequests)==UpdateError.Busy &&
            Code(HttpStatusCode.BadGateway)==UpdateError.Busy && Code(HttpStatusCode.Moved)==UpdateError.Invalid,"server answers are told apart");
        web.Answer=_=>throw new HttpRequestException();
        check(Ask() is {Error:UpdateError.Offline,Offer:null},"no connection is reported as such");
        web.Answer=_=>new(HttpStatusCode.OK){Content=new StringContent(new string(' ',2<<20))};
        check(Ask().Error is UpdateError.Offline or UpdateError.Invalid,"an oversized answer is dropped");

        string root=Path.Combine(Path.GetTempPath(),"affixary-test-"+Guid.NewGuid().ToString("N")),file=Path.Combine(root,"new","AffixaryUpdate-1.13.1.exe");
        try{
            var steps=new List<int>();
            UpdateError Fetch(HttpContent body,Action<HttpResponseMessage>? change=null,int quiet=30000,string? to=null){
                web.Answer=_=>{var r=new HttpResponseMessage(HttpStatusCode.OK){Content=body};change?.Invoke(r);return r;};
                return Updates.Download(client,offer,to??file,steps.Add,default,quiet).GetAwaiter().GetResult();
            }
            bool Clean()=>!File.Exists(file) && (!Directory.Exists(Path.GetDirectoryName(file)) || Directory.GetFiles(Path.GetDirectoryName(file)!).Length==0);
            var bad=(byte[])data.Clone();bad[1234]^=1;
            check(Fetch(new ByteArrayContent(bad))==UpdateError.Damaged && Clean(),"a changed package is thrown away");
            check(Fetch(new ByteArrayContent(data[..^1]))==UpdateError.Damaged && Clean(),"a short package is thrown away");
            check(Fetch(new ByteArrayContent([..data,0]))==UpdateError.Damaged && Clean(),"a longer package is thrown away");
            check(Fetch(new StreamContent(new Stalled(data)),quiet:150)==UpdateError.Offline && Clean(),"a download that stops halfway gives up and leaves nothing behind");
            check(Fetch(new ByteArrayContent(data),r=>r.RequestMessage=new(HttpMethod.Get,"https://example.invalid/x"))==UpdateError.Invalid && Clean(),"a redirect to another host is refused");
            web.Answer=_=>new(HttpStatusCode.NotFound);
            check(Updates.Download(client,offer,file,null,default).GetAwaiter().GetResult()==UpdateError.Unpublished && Clean(),"a removed package is reported");
            File.WriteAllText(Path.Combine(root,"taken"),"");
            check(Fetch(new ByteArrayContent(data),to:Path.Combine(root,"taken","x.exe"))==UpdateError.Disk,"an unwritable folder is reported");
            steps.Clear();
            check(Fetch(new ByteArrayContent(data),r=>r.RequestMessage=new(HttpMethod.Get,"https://release-assets.githubusercontent.com/x"))==UpdateError.None &&
                File.ReadAllBytes(file).SequenceEqual(data) && steps.SequenceEqual(steps.Order().Distinct()) && steps[^1]==100 && Directory.GetFiles(Path.GetDirectoryName(file)!).Length==1,"a complete package is written once, with rising progress");

            System.Diagnostics.ProcessStartInfo? run=null;
            check(Updates.Launch(file,offer,@"C:\My Games\Affixary\",true,i=>run=i) && run!.FileName==file && !run.UseShellExecute &&
                run.ArgumentList.SequenceEqual(["--from",@"C:\My Games\Affixary","--tr"]),"the package learns which copy to replace and the language");
            run=null;
            File.AppendAllText(file,"x");
            check(!Updates.Launch(file,offer,root,false,i=>run=i) && run==null,"a file changed after the download is not started");
            check(!Updates.Launch(file+".gone",offer,root,false,i=>run=i) && run==null,"a missing file is not started");
            check(!Updates.Managed(root),"a developer build is not replaced");
            File.WriteAllText(Path.Combine(root,".lens-install"),"");
            check(Updates.Managed(root),"an installed copy can be replaced");
            string mark=Path.Combine(root,".lens-update.pending");check(!Updates.Interrupted(root),"no mark, no interrupted update");
            foreach(string torn in new[]{"","ExileLens pro","\0\0\0\0"}){File.WriteAllText(mark,torn);check(!Updates.Interrupted(root) && !File.Exists(mark),"a mark that breaks off does not lock the app");}
            foreach(string full in new[]{"ExileLens program files","something else"}){File.WriteAllText(mark,full);check(Updates.Interrupted(root) && File.Exists(mark),"an update that may have replaced files does");}
            File.Delete(mark);
        }finally{Directory.Delete(root,true);}
        foreach(string lang in new[]{"en","tr"}){
            Words.Apply(new State{UiLanguage=lang,ReplyLanguage=lang});
            var texts=Enum.GetValues<UpdateError>().Where(e=>e!=UpdateError.None).Select(Words.UpdateFailed).ToArray();
            check(texts.Distinct().Count()==texts.Length && texts.All(t=>t.EndsWith('.')),"every problem has its own sentence "+lang);
        }
        Words.Apply(new State());
    }
}
