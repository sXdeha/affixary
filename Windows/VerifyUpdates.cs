#if VERIFY_UI
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
namespace Lens;
// 1.13.0. One press on Update, played against an invented release. Nothing is downloaded, started or replaced.
internal static class VerifyUpdates {
    sealed class Release:HttpMessageHandler {
        internal byte[] Data=RandomNumberGenerator.GetBytes(200_000);
        internal string Tag="v99.1.0";
        internal bool Offline,Spoiled;
        internal int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token){
            Calls++;
            if(Offline)throw new HttpRequestException();
            string name=$"AffixaryUpdate-{Tag[1..]}.exe",url=$"https://github.com/{Updates.Repository}/releases/download/{Tag}/{name}";
            HttpContent body=r.RequestUri!.AbsoluteUri==url?new ByteArrayContent(Spoiled?new byte[Data.Length]:Data):
                new StringContent(JsonSerializer.Serialize(new{tag_name=Tag,draft=false,prerelease=false,assets=new[]{new{name,size=Data.Length,digest="sha256:"+Convert.ToHexString(SHA256.HashData(Data)),browser_download_url=url}}}));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=body,RequestMessage=r});
        }
    }
    static void Wait(Task work){long end=Environment.TickCount64+5000;while(!work.IsCompleted && Environment.TickCount64<end){Application.DoEvents();Thread.Sleep(2);}work.GetAwaiter().GetResult();Application.DoEvents();}
    internal static void Run(string folder,Action<bool,string> check){
        string at=Path.Combine(folder,"update-"+Guid.NewGuid().ToString("N")),home0=Path.Combine(at,"copy");
        Directory.CreateDirectory(home0);
        foreach(string lang in new[]{"en","tr"}){
            var state=new State{ShowOverlay=false,ChatMode=true,UseApi=true,ProviderId="google",UiLanguage=lang,ReplyLanguage=lang,ReplySound=false};
            Words.Apply(state);
            state.Active.Name="Aangully";state.Active.Level=48;state.Active.PlanPending=false;
            var web=new Release();
            using var client=new HttpClient(web);
            ProcessStartInfo? run=null;
            byte[]? started=null;
            var app=new Session(new Store(Path.Combine(at,lang)),state,()=>""){TestBridge=true,UpdateSimulation=client,UpdateHome=home0,UpdateLaunch=i=>{run=i;if(File.Exists(i.FileName))started=File.ReadAllBytes(i.FileName);}};
            app.Capture.PreviewListening();
            app.SaveCredential("google",DecisionModel.Id,"synthetic-test-token",false);app.LoadRoute();
            using var home=new Home(app,0);app.Window=home;
            home.TestOpen(0);
            app.LookForUpdate(Environment.TickCount64+9999999);
            check(home.TestUpdate==null && web.Calls==0,"nothing about updates is shown before there is one "+lang);
            web.Offline=true;Wait(app.CheckUpdates(false));
            check(app.UpdateState==UpdateStage.Idle && home.TestUpdate==null,"an automatic check without connection stays silent "+lang);
            app.PressUpdate();Wait(app.UpdateWork);
            check(app.UpdateState==UpdateStage.Failed && app.UpdateLine==Words.UpdateFailed(UpdateError.Offline) && app.UpdateButton==Words.UpdateCheckNow,"a check by hand says what went wrong and can be repeated "+lang);
            web.Offline=false;web.Tag="v1.0.0";app.PressUpdate();Wait(app.UpdateWork);
            check(app.UpdateState==UpdateStage.Newest && app.UpdateLine.Contains(Updates.Current.ToString()),"the newest version is named "+lang);
            web.Tag="v99.1.0";
            long half=30*60*1000,then=Environment.TickCount64;int calls=web.Calls;
            app.LookForUpdate(then+half-60000);
            check(web.Calls==calls && app.Offer==null,"coming back within half an hour asks nothing "+lang);
            state.CheckUpdates=false;app.LookForUpdate(then+half+1000);
            check(web.Calls==calls && app.Offer==null,"coming back asks nothing when the check is off "+lang);
            state.CheckUpdates=true;app.LookForUpdate(then+half+1000);Wait(app.UpdateWork);
            check(web.Calls==calls+1 && app.Offer?.Version.Major==99,"coming back after half an hour finds the release "+lang);
            app.LookForUpdate(then+3*half);
            check(web.Calls==calls+1,"a known release is not asked for again "+lang);
            home.TestSize(1010,624);home.TestOpen(0);
            check(app.Offer?.Version.Major==99 && run==null && home.TestUpdate is {IsDisposed:false,Text.Length:>0} shown && shown.AccessibleName==Words.UpdateTo(app.Offer.Version),"a new version is offered and nothing starts by itself "+lang);
            foreach(int width in new[]{1400,928,860,700})foreach(bool compact in new[]{false,true}){
                state.CompactView=compact;
                home.TestSize(width,624);home.TestOpen(0);
                var bar=home.TestBar.ToArray();
                check(bar.Any(c=>c==home.TestUpdate) && !bar.Any(a=>bar.Any(b=>a!=b && a.Bounds.IntersectsWith(b.Bounds))),$"the update button overlaps nothing {width} {(compact?"compact":"full")} {lang}");
                if(width is 928 or 700)home.Preview(Path.Combine(folder,$"update-{lang}-{width}{(compact?"-compact":"")}.png"),width,624,0,0);
            }
            state.CompactView=false;
            home.Preview(Path.Combine(folder,$"update-settings-{lang}.png"),928,720,4,0);
            home.Preview(Path.Combine(folder,$"update-system-{lang}.png"),928,720,4,5);
            using(var fresh=new Home(app,4)){
                app.Window=fresh;fresh.TestOpen(4);
                check(fresh.TestUpdateRow?.Text==Words.UpdateShort,"Settings offers the same update "+lang);
                app.PressUpdate();app.PressUpdate();Wait(app.UpdateWork);
                check(run!=null && run.FileName==Updates.Page && run.UseShellExecute && app.UpdateState==UpdateStage.Offered,"a copy that cannot replace itself opens the download page "+lang);
                run=null;File.WriteAllText(Path.Combine(home0,"portable.flag"),"");
                web.Spoiled=true;app.PressUpdate();Wait(app.UpdateWork);
                check(run==null && app.UpdateState==UpdateStage.Failed && app.UpdateLine==Words.UpdateFailed(UpdateError.Damaged) && app.UpdateButton==Words.UpdateShort,"a damaged download is never started and can be tried again "+lang);
                web.Spoiled=false;
                bool left=false;app.ThreadExit+=(_,_)=>left=true;
                app.PressUpdate();Wait(app.UpdateWork);
                check(started!=null && started.SequenceEqual(web.Data) && run!.ArgumentList.SequenceEqual(lang=="tr"?["--from",home0,"--tr"]:["--from",home0]) && left && app.UpdateState==UpdateStage.Installing,"one press downloads, starts the package and closes the app "+lang);
                File.Delete(Path.Combine(home0,"portable.flag"));
            }
            Directory.Delete(Path.GetDirectoryName(run!.FileName)!,true);
            app.Dispose();
        }
        EnglishOnly(Path.Combine(at,"english"),check);
        Words.Apply(new State());
        Directory.Delete(at,true);
    }
    // Someone who never chose Turkish must not meet a single Turkish word.
    static readonly System.Text.RegularExpressions.Regex Turkish=new(@"[ğĞşŞıİçÇöÖüÜ]|\b(?:ve|veya|yok|kaydet|sayfa|eksik|takma|Tak|Sat|karakter|ekipman|bulunamad)\b");
    static void EnglishOnly(string dir,Action<bool,string> check){
        using var app=Showcase.Make(dir);
        var found=new SortedSet<string>();int seen=0;
        void Look(string where,IEnumerable<string?> texts){foreach(string text in texts.OfType<string>().Where(t=>t!="")){seen++;if(text!="Türkçe" && Turkish.IsMatch(text))found.Add(where+": "+text);}}
        IEnumerable<string?> All(Control c)=>c.Controls.Cast<Control>().SelectMany(x=>new[]{x.Text,x.AccessibleName,x.AccessibleDescription}.Concat(All(x)));
        foreach(bool filled in new[]{false,true}){
            if(filled){app.Replies.AddRange(Showcase.Replies());app.AnswerText="GPT  /  Storm Trail  /  Demo";}
            for(int page=0;page<=12;page++)for(int tab=0;tab<(page is 0 or 4?6:page==8?2:1);tab++){
                using var home=new Home(app,page);
                int p=page,t=tab;
                home.PageCheck=(body,_)=>Look($"page {p}.{t}",body.Painted.Concat(All(body)));
                home.Preview(Path.Combine(dir,"page.png"),1010,720,page,tab);
            }
        }
        using(var first=new FirstRun(State.Fresh())){_=first.Handle;first.LayoutForm();Look("first run",All(first).Concat(first.Controls.OfType<Sheet>().SelectMany(s=>s.Painted)));}
        foreach(string lang in new[]{"en","tr"})foreach(var provider in Provider.All){
            var state=State.Fresh();state.UiLanguage=state.ReplyLanguage=lang;state.ProviderId=provider.Id;Words.Apply(state);
            using var start=new FirstRun(state);_=start.Handle;start.LayoutForm();
            using var sheet=start.Controls.OfType<Sheet>().Single();start.Controls.Remove(sheet);sheet.CreateControl();bool free=provider.Id=="google";
            var buttons=sheet.Controls.OfType<ActionButton>().ToArray();
            using(var picture=new Bitmap(sheet.Width,sheet.Height)){sheet.DrawToBitmap(picture,sheet.ClientRectangle);picture.Save(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(dir))!,$"first-{provider.Id}-{lang}.png"));}
            check(sheet.Painted.Contains(Words.ServiceNote(provider.Id)) && buttons.All(b=>b.Bottom<=sheet.Height),$"the first screen explains the cost of {provider.Id} in {lang}");
            buttons.Single(b=>b.AccessibleName==(free?Words.FreeKey:Words.Begin)).PerformClick();
            check(start.DialogResult==DialogResult.OK && start.ConnectRequested==free && state.ProviderId==provider.Id && !state.UseApi && state.AutoSend=="",$"the main button of {provider.Id} {(free?"opens the free key setup":"starts without a key")} in {lang}");
        }
        Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
        check(found.Count==0 && seen>300,$"no Turkish text in the English app, {seen} texts read{(found.Count==0?"":". "+string.Join(" | ",found.Take(20)))}");
    }
}
#endif
