using System.Net;
using System.Text.Json;
using Lens;

static class UniversalTests {
    sealed class Fake:HttpMessageHandler {
        public int Calls;
        public string Response="";
        public HttpStatusCode Code=HttpStatusCode.OK;
        public bool Offline;
        public bool Listing;
        public string Host="",UriText="",Payload="",Auth="";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token){
            Calls++;
            Host=r.RequestUri!.Host;UriText=r.RequestUri.AbsoluteUri;
            Listing=r.Method==HttpMethod.Get && r.Content==null;
            Payload=r.Content==null?"":await r.Content.ReadAsStringAsync(token);
            Auth=r.Headers.ToString();
            if(Offline)throw new HttpRequestException();
            token.ThrowIfCancellationRequested();
            return new(Code){Content=new StringContent(Response)};
        }
    }
    public static void Run(Action<bool,string> check){
        const string key="synthetic-test-token",model="fixture-model";
        var s=new State{UseApi=true};
        var p=s.Active;p.Name="SENSITIVE_HERO";p.Notes="PRIVATE_NOTE";
        var i=Reader.Parse(File.ReadAllText("Tests/Fixtures/SoulStinger.txt"));
        var f=new Fake();
        using var client=new HttpClient(f);
        foreach(var provider in Provider.All){
            s.ProviderId=provider.Id;
            f.Offline=false;f.Code=HttpStatusCode.OK;
            string stem=provider.Id switch{"google"=>"gemini","anthropic"=>"claude",_=>"gpt"};
            string Listing(string id)=>provider.Id=="google"?
                JsonSerializer.Serialize(new{models=new[]{new{name="models/"+id,supportedGenerationMethods=new[]{"generateContent"}},
                    new{name="models/gemini-disabled",supportedGenerationMethods=new[]{"countTokens"}}}}):
                JsonSerializer.Serialize(new{data=new[]{new{id},new{id=stem+"-audio"},new{id="not-a-text-model"}}});
            f.Response=Listing(stem+"-fixture");
            var catalog=provider.ListModels(client,key,default).GetAwaiter().GetResult();
            check(f.Listing && f.Payload=="" && f.Auth.Contains(key) && !f.UriText.Contains(key) && f.UriText==provider.ModelsUrl &&
                catalog.Error==ApiError.None && catalog.Names.SequenceEqual(provider.Id=="google"?[DecisionModel.Id,stem+"-fixture"]:[stem+"-fixture"]),provider.Label+" catalog GET has no prompt, filters unsupported model types");
            f.Response=Listing(stem+"-bad/../url");
            check(provider.ListModels(client,key,default).Result.Error==ApiError.Format,provider.Label+" unsafe model excluded");
            f.Code=HttpStatusCode.Forbidden;
            check(provider.ListModels(client,key,default).Result.Error==ApiError.Access,provider.Label+" no authorization fallback for model listing");
            f.Code=HttpStatusCode.OK;
            var request=new UniversalRequest(p,s,model,[i],ChatDraft.Compose(p,i));
            string Row(string decision="CHECK",string slot="Main I")=>JsonSerializer.Serialize(new{id=request.Id,items=new[]{
                new{n=1,name=i.Name,slot,decision,reason="Need gear",gains="?",losses="?",conditions="unknown"}}});
            string body=Row();
            f.Response=provider.Id switch{
                "openai"=>JsonSerializer.Serialize(new{status="completed",output=new[]{new{type="message",content=new[]{new{type="output_text",text=body}}}}}),
                "google"=>JsonSerializer.Serialize(new{candidates=new[]{new{finishReason="STOP",content=new{parts=new[]{new{text=body}}}}}}),
                _=>JsonSerializer.Serialize(new{stop_reason="end_turn",content=new[]{new{type="text",text=body}}})};
            TransportResult Send()=>provider.Send(client,model,key,request.Prompt,default).GetAwaiter().GetResult();
            var reply=Send();string tag=provider.Label+" ";
            var read=request.Read(p,s,model,reply.Text);
            check(read.Length==1 && read[0].ProviderId==provider.Id && read[0].RequestId==request.Id && read[0].Slot=="Main I" && read[0].Gains=="?",tag+"envelope, binding and unknown changes");
            check(f.Auth.Contains(key) && !f.UriText.Contains(key) && !f.Payload.Contains(key) && !f.Payload.Contains(p.Name) && !f.Payload.Contains(p.Notes) && !JsonSerializer.Serialize(s).Contains(key),tag+"key limited to authentication header");
            check(f.Host==(provider.Id switch{"openai"=>"api.openai.com","google"=>"generativelanguage.googleapis.com",_=>"api.anthropic.com"}),tag+"fixed HTTPS host");
            check(request.Read(p,s,model,body.Replace(request.Id,"other")).Length==0 && request.Read(p,s,model,body.Replace(i.Name,"wrong")).Length==0 &&
                request.Read(p,s,model,Row("CHECK","Main II")).Length==0 && request.Read(p,s,model,Row("EQUIP")).Length==0,tag+"reject mismatched id, candidate, inactive slot and invented comparison");
            check(request.Read(p,s,model,"{}").Length==0 && request.Read(p,s,model,body+body).Length==0 && request.Read(p,s,model,body.Replace("conditions","losses")).Length==0,tag+"reject incomplete, duplicate or malformed");
            check(request.Read(new Profile(),s,model,body).Length==0 && request.Read(p,s,"other",body).Length==0,tag+"wrong character or model");
            p.Level++;check(request.Read(p,s,model,body).Length==0,tag+"stale build");p.Level--;
            s.ProviderId="other";check(request.Read(p,s,model,body).Length==0,tag+"provider switch");
            s.ProviderId=provider.Id;
            f.Response="{}";check(Send().Error==ApiError.Format,tag+"missing envelope");
            int calls=f.Calls;
            f.Code=HttpStatusCode.Unauthorized;check(Send().Error==ApiError.Key,tag+"invalid key");
            f.Code=HttpStatusCode.TooManyRequests;check(Send().Error==ApiError.Limit,tag+"limit");
            f.Offline=true;check(Send().Error==ApiError.Uncertain && f.Calls==calls+3,tag+"disconnect with no retry");
            f.Offline=false;f.Code=HttpStatusCode.OK;
        }
        check(UniversalRequest.Identify("{\"id\":\"\\uD800\",\"items\":[]}",out _)==ReplyIssue.Format,"invalid escaped Unicode rejected on manual import");
        check(UniversalRequest.Identify("{\"id\":\"\uD800\",\"items\":[]}",out _)==ReplyIssue.Format,"invalid clipboard Unicode rejected without throwing");
        check(!Provider.ModelOk("../bad?token") && !Provider.ModelOk("sk-secret") && !Provider.KeyOk("test\r\nsecret"),"no model URL or header injection");
        // 1.2.2 Desktop recovery: extract single unambiguous JSON from prose/code-block headers while rejecting multi-object or truncated payloads.
        var wrapReq=new UniversalRequest(p,s,model,[i],ChatDraft.Compose(p,i));
        string wrapBody=JsonSerializer.Serialize(new{id=wrapReq.Id,items=new[]{
            new{n=1,name=i.Name,slot="Main I",decision="CHECK",reason="Need gear",gains="?",losses="?",conditions="unknown"}}});
        string fencedWithProse="Here is the evaluation:\r\n```json\r\n"+wrapBody+"\r\n```\r\nGood luck!";
        string codeHeader="json\nCopy code\n"+wrapBody;
        check(UniversalRequest.Identify(fencedWithProse,out var fid)==ReplyIssue.None && fid==wrapReq.Id &&
            wrapReq.Read(p,s,model,fencedWithProse).Length==1,"extracts single JSON wrapped in markdown prose");
        check(UniversalRequest.Identify(codeHeader,out var cid)==ReplyIssue.None && cid==wrapReq.Id &&
            wrapReq.Read(p,s,model,codeHeader).Length==1,"extracts single JSON with UI code-block header");
        check(UniversalRequest.Identify("Prefix "+wrapBody+" and "+wrapBody,out _)==ReplyIssue.Format &&
            wrapReq.Read(p,s,model,"Prefix "+wrapBody+" and "+wrapBody).Length==0,"rejects multiple top-level JSON objects in prose");
        check(UniversalRequest.Identify("Here is the reply:\n"+wrapBody[..^4],out _)==ReplyIssue.Incomplete &&
            wrapReq.Read(p,s,model,"Here is the reply:\n"+wrapBody[..^4]).Length==0,"rejects truncated JSON wrapped in prose");
        // Fundamental PoE 2 parser fixes: (unmet) requirements, caster weapons without attack APS, crossbow reload time, spell/all skill levels, trade Note.
        var unmetItem=Reader.Parse("Item Class: Body Armours\nRarity: Rare\nDoom Shell\nExpert Hexer's Robe\n--------\nEnergy Shield: 245 (augmented)\n--------\nRequires: Level 65 (unmet), 112 Int (unmet)\n--------\nItem Level: 72\n--------\n+74 to maximum Life\n+28% to Cold Resistance\n--------\nMirrored\nNote: ~price 10 exalted");
        check(unmetItem.Level==65 && unmetItem.Needs.GetValueOrDefault("Int")==112 && unmetItem.Unknown.Count==0,"parses (unmet) level and attribute requirements without polluting Unknown");
        var wand=Reader.Parse("Item Class: Wands\nRarity: Rare\nGlyph Spire\nAttuned Wand\n--------\nRequires: Level 48, 86 Int\n--------\nItem Level: 52\n--------\n+3 to Level of all Spell Skills\n+2 to Level of all Skills\n+42 to maximum Mana");
        check(wand.Kind=="Wand" && wand["Spell levels"]==3 && wand["All levels"]==2 && wand.Unknown.Count==0,"parses caster wand and Spell/All skill levels without false attack warning");
        // Any new PoE 2 player can save and send a custom build goal (not restricted to the 3 legacy presets).
        var customDir=Path.Combine(Path.GetTempPath(),"affixary-custom-plan-"+Guid.NewGuid().ToString("N"));
        try{
            var customStore=new Store(customDir);
            var customState=new State();
            customState.Active.Name="SparkWitch";customState.Active.Class="Sorceress";customState.Active.Ascendancy="Stormweaver";
            customState.Active.Plan="Spark / Archmage Stormweaver";customState.Active.PlanPending=false;
            customStore.Save(customState);
            var reloaded=customStore.Load();
            var customReq=new UniversalRequest(reloaded.Active,reloaded,model,[wand]);
            check(reloaded.Active.Plan=="Spark / Archmage Stormweaver" && customReq.Prompt.Contains("Spark / Archmage Stormweaver"),"custom build goal persists and flows to AI context");
        }finally{if(Directory.Exists(customDir))Directory.Delete(customDir,true);}
        // Gemini requests JSON mode universally without fragile model-specific thinkingConfig overrides.
        var google=Provider.Find("google")!;
        string g25=google.Create("gemini-2.5-flash",key,"test").Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        string g38=google.Create("gemini-3.8-flash",key,"test").Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        string gLatest=google.Create("gemini-flash-latest",key,"test").Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        string gPro=google.Create("gemini-2.5-pro",key,"test").Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        check(g25.Contains("\"responseMimeType\":\"application/json\"") && !g25.Contains("thinkingConfig"),"Gemini 2.5 Flash requests JSON without model-specific thinkingConfig");
        check(g38.Contains("\"responseMimeType\":\"application/json\"") && !g38.Contains("thinkingConfig") && gLatest.Contains("\"responseMimeType\":\"application/json\"") && !gLatest.Contains("thinkingConfig"),"Gemini 3.x and aliases request JSON without thinkingConfig");
        check(gPro.Contains("\"responseMimeType\":\"application/json\"") && !gPro.Contains("thinkingConfig"),"Gemini Pro requests JSON cleanly");
        // Local requirement/sheet guard downgrades verdict to KONTROL while preserving the AI's reason, gains, and losses.
        var gloveOld=Reader.Parse("Item Class: Gloves\nRarity: Rare\nOld Grip\nVelvet Gloves\n--------\nEnergy Shield: 30\n--------\nRequires: Level 30, 30 Int\n--------\nItem Level: 35\n--------\n+20 to Dexterity\n+25 to maximum Life");
        var gloveNew=Reader.Parse("Item Class: Gloves\nRarity: Rare\nBlight Grip\nVelvet Gloves\n--------\nEnergy Shield: 45\n--------\nRequires: Level 30, 30 Int\n--------\nItem Level: 45\n--------\n+55 to maximum Life\n+24% to Lightning Resistance");
        var vetoState=new State{UseApi=true,ProviderId="google"};
        vetoState.Active.Level=53;vetoState.Active.Record("Gloves",gloveOld);
        var vetoReq=new UniversalRequest(vetoState.Active,vetoState,"gemini-flash-latest",[gloveNew]);
        string vetoJson=JsonSerializer.Serialize(new{id=vetoReq.Id,items=new[]{
            new{n=1,name=gloveNew.Name,slot="Gloves",decision="EQUIP",reason="Higher Life and Lightning Resistance",gains="+30 Life, +24% Lightning Resistance",losses="-20 Dexterity",conditions="-"}}});
        var vetoRows=vetoReq.Read(vetoState.Active,vetoState,"gemini-flash-latest",vetoJson);
        check(vetoRows.Length==1 && vetoRows[0].Verdict=="KONTROL" && vetoRows[0].Reason.Contains("Higher Life and Lightning Resistance") &&
            vetoRows[0].Gains.Contains("+30 Life") && vetoRows[0].Losses.Contains("-20 Dexterity"),
            "local sheet guard keeps AI reason, gains and losses instead of wiping the answer");
        // Verified Attribute total remains valid after leveling up (level-up never lowers Str/Dex/Int in PoE 2).
        vetoState.Active.Totals["Dex"]=110;vetoState.Active.SheetLevel=52;vetoState.Active.SheetAt=DateTimeOffset.UtcNow;vetoState.Active.SheetDerived=false;
        var levelUpReq=new UniversalRequest(vetoState.Active,vetoState,"gemini-flash-latest",[gloveNew]);
        string levelUpJson=JsonSerializer.Serialize(new{id=levelUpReq.Id,items=new[]{
            new{n=1,name=gloveNew.Name,slot="Gloves",decision="EQUIP",reason="Higher Life and Lightning Resistance",gains="+30 Life, +24% Lightning Resistance",losses="-20 Dexterity",conditions="-"}}});
        var levelUpRows=levelUpReq.Read(vetoState.Active,vetoState,"gemini-flash-latest",levelUpJson);
        check(levelUpRows.Length==1 && levelUpRows[0].Verdict=="TAK",
            "verified Dex total stays valid across level-up and allows EQUIP");
        // 1.6.2 Gemini API & Dual-Build regression: long Turkish Dual-Build reason (>320 chars), embedded newline, null/empty conditions, array gains/losses, mixed-case decision, and thoughtSignature parts.
        string longReason="Mevcut Build için anlık yükseltme sağlamıyor ancak Hedef Build (Acolyte of Chayula - Chaos Dagger) endgame aşamasında yüksek Energy Shield, Chaos Resistance ve kritik çarpan sinerjisi nedeniyle Endgame Potential taşıyor.\nMevcut takılı eldivendeki Dexterity kaybı şu an seviye 48 için riskli olduğundan şimdilik saklamak en güvenli seçenek olur.";
        check(longReason.Length>320,"test fixture exceeds legacy 320-char cutoff");
        string geminiFlexibleJson=JsonSerializer.Serialize(new{id=levelUpReq.Id,items=new[]{
            new{n=1,name=gloveNew.Name,slot="Gloves",decision="Stash",reason=longReason,gains=new[]{"+30 Life","+24% Lightning Resistance"},losses=new[]{"-20 Dexterity"},conditions=(string?)null}}});
        var flexRows=levelUpReq.Read(vetoState.Active,vetoState,"gemini-flash-latest",geminiFlexibleJson,out var flexIssue,out var flexDetail);
        check(flexRows.Length==1 && flexIssue==ReplyIssue.None && flexDetail=="" && flexRows[0].Verdict=="SAKLA" &&
            !flexRows[0].Reason.Contains('\n') && flexRows[0].Gains=="+30 Life, +24% Lightning Resistance" && flexRows[0].Conditions=="",
            "accepts long Dual-Build Turkish reason (>320 chars), array gains/losses, null conditions and mixed-case decision");
        // Non-text thoughtSignature parts from Gemini thinking models do not crash Extract.
        f.Response=JsonSerializer.Serialize(new{candidates=new[]{new{finishReason="STOP",content=new{parts=new object[]{
            new{thought=true,text="internal reasoning"},new{thoughtSignature="opaque-sig"},new{text=geminiFlexibleJson}}}}}});
        var thoughtReply=google.Send(client,"gemini-3.5-flash-lite",key,levelUpReq.Prompt,default).GetAwaiter().GetResult();
        check(thoughtReply.Error==ApiError.None && thoughtReply.Text==geminiFlexibleJson,"Gemini Extract ignores non-text thoughtSignature parts safely");
        // Strict verification still enforced with allowlisted diagnostic codes (no secrets/user text).
        string tooLongJson=JsonSerializer.Serialize(new{id=levelUpReq.Id,items=new[]{
            new{n=1,name=gloveNew.Name,slot="Gloves",decision="STASH",reason=new string('a',801),gains="-",losses="-",conditions="-"}}});
        check(levelUpReq.Read(vetoState.Active,vetoState,"gemini-flash-latest",tooLongJson,out var lenErr,out var lenCode).Length==0 &&
            lenErr==ReplyIssue.Format && lenCode=="reply_field_reason","rejects >800 char reason with allowlisted diagnostic code");
        string badDeltaJson=JsonSerializer.Serialize(new{id=levelUpReq.Id,items=new[]{
            new{n=1,name=gloveNew.Name,slot="Gloves",decision="EQUIP",reason="Higher life",gains="+999 Life",losses="-20 Dexterity",conditions="-"}}});
        check(levelUpReq.Read(vetoState.Active,vetoState,"gemini-flash-latest",badDeltaJson,out var confErr,out var confCode).Length==0 &&
            confErr==ReplyIssue.Conflict && confCode=="reply_conflict_delta","keeps Conflicts anti-hallucination guard active with allowlisted diagnostic code");
        string badIdJson=geminiFlexibleJson.Replace(levelUpReq.Id,"00000000000000000000000000000000");
        check(levelUpReq.Read(vetoState.Active,vetoState,"gemini-flash-latest",badIdJson,out var idErr,out var idCode).Length==0 &&
            idErr==ReplyIssue.Format && idCode=="reply_id_mismatch","rejects mismatched id with allowlisted diagnostic code");
        // 1.6.4 HTTP 503 Busy vs Timeout vs Network disconnect classification with allowlisted diagnostic codes.
        f.Offline=false;f.Code=HttpStatusCode.ServiceUnavailable;
        var busyReply=google.Send(client,"gemini-3.5-flash-lite",key,levelUpReq.Prompt,default).GetAwaiter().GetResult();
        check(busyReply.Error==ApiError.Busy && busyReply.Detail=="http_503","HTTP 503 maps to ApiError.Busy with http_503 diagnostic code");
        f.Code=HttpStatusCode.TooManyRequests;
        var limitReply=google.Send(client,"gemini-3.5-flash-lite",key,levelUpReq.Prompt,default).GetAwaiter().GetResult();
        check(limitReply.Error==ApiError.Limit && limitReply.Detail=="http_429","HTTP 429 maps to ApiError.Limit with http_429 diagnostic code");
        using var canceled=new CancellationTokenSource();canceled.Cancel();
        f.Code=HttpStatusCode.OK;
        var timeoutReply=google.Send(client,"gemini-3.5-flash-lite",key,levelUpReq.Prompt,canceled.Token).GetAwaiter().GetResult();
        check(timeoutReply.Error==ApiError.Timeout && timeoutReply.Detail=="provider_timeout","canceled/timed-out request maps to ApiError.Timeout with provider_timeout code");
    }
}
