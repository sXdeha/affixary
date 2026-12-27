#if VERIFY_UI
using System.Net;
using System.Text.Json;
namespace Lens;
/// <summary>From the text of a guide to the plan the player confirms, with the model most players use and without a network.</summary>
internal static class VerifyGuide {
    sealed class Reader(Func<string,string> answer):HttpMessageHandler{
        public string To="",Body="";public int Calls;public HttpStatusCode Refuse=HttpStatusCode.OK;public bool Silent;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken token){
            Calls++;To=message.RequestUri!.AbsoluteUri;Body=await message.Content!.ReadAsStringAsync(token);
            if(Silent)await Task.Delay(Timeout.Infinite,token);
            if(Refuse!=HttpStatusCode.OK)return new(Refuse);
            try{
                using var doc=JsonDocument.Parse(Body);
                string prompt=doc.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
                return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{candidates=new[]{new{finishReason="STOP",content=new{parts=new[]{new{text=answer(prompt)}}}}}}))};
            }catch(Exception e) when(e is JsonException or KeyNotFoundException){return new(HttpStatusCode.BadRequest);}
        }
    }
    const string Gap="Skill Gems section is missing.",Page="https://mobalytics.gg/poe-2/builds/an-older-guide";
    static readonly string Text="Gas Arrow Shadow\nEquipment\nRequired Unique: The Flame of Hope\nHelmet: rare with Life and Resistance\nEndgame goal: Wear The Vertex\n"+string.Join('\n',Enumerable.Range(0,12).Select(i=>$"Paragraph {i} describes the gear of this build in a few more words."));
    static string Answer(string prompt){
        int at=prompt.IndexOf("{\"id\":\"",StringComparison.Ordinal)+7;
        return JsonSerializer.Serialize(new{id=prompt.Substring(at,32),title="Gas Arrow",requiredGear=new[]{"The Flame of Hope"},defensiveRequirements=new[]{"Spirit 90"},endgameGoal="Wear The Vertex",
            progressionStages=new[]{new{name="Maps",kind="endgame",minLevel=1,maxLevel=0,requirements="The Vertex",summary="Keep The Vertex equipped."}},warnings=new[]{Gap,"The guide names two different helmets for the same stage and does not say which one it prefers.","Level ranges are taken from headings."}});
    }
    internal static void Run(string folder,Action<bool,string> check){
        // An answer comes back on the thread of the window, as in the application. Without a message loop Windows Forms would drop that after every DoEvents.
        var was=SynchronizationContext.Current;bool own=WindowsFormsSynchronizationContext.AutoInstall;
        WindowsFormsSynchronizationContext.AutoInstall=false;SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        try{Guides(folder,check);}
        finally{SynchronizationContext.SetSynchronizationContext(was);WindowsFormsSynchronizationContext.AutoInstall=own;}
    }
    static void Guides(string folder,Action<bool,string> check){
        foreach(string lang in new[]{"tr","en"}){
            string at=Path.Combine(folder,"guide-"+Guid.NewGuid().ToString("N"));
            var state=new State{ShowOverlay=false,UseApi=true,QuickChecks=false,ReplySound=false,ProviderId="google",UiLanguage=lang,ReplyLanguage=lang};
            Words.Apply(state);state.Active.Level=state.Active.SheetLevel=82;
            var fake=new Reader(Answer);using var client=new HttpClient(fake);
            using(var app=new Session(new Store(at),state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true}){
                app.SaveCredential("google",DecisionModel.Id,"synthetic-test-token",false);app.LoadRoute();app.Simulation=client;
                app.P.TargetBuild=new(){Title="Older",Verified=true,SourceKind="mobalytics",SourceUrl=Page,EndgameGoal="Older goal"};
                BuildBlueprint? kept;
                using(var d=new BuildGuideDialog(app,app.P.TargetBuild,false)){
                    _=d.Handle;d.PreviewState(1,false);
                    check(Button(d,Words.GuideAnalyzeFromText)==null,"an empty field offers nothing to analyze "+lang);
                    Field(d,Words.GuideTextLabel).Text=Text.Replace("\n",Environment.NewLine);Application.DoEvents();
                    var press=Button(d,Words.GuideAnalyzeFromText);
                    check(press!=null && Field(d,Words.GuideTextLabel).Text.Contains("The Flame of Hope"),"text put into the field can be analyzed at once "+lang);
                    if(press==null){d.PreviewState(1,false);press=Button(d,Words.GuideAnalyzeFromText)!;}
                    // Waiting can be stopped, and whatever goes wrong the text stays and the page says what to do next.
                    void Settle(){long end=Environment.TickCount64+5000;while(Environment.TickCount64<end && Button(d,Words.GuideAnalyzeFromText) is not {Enabled:true}){Application.DoEvents();Thread.Sleep(5);}}
                    fake.Silent=true;press.Exercise();Application.DoEvents();
                    var stop=Button(d,Words.Cancel2);
                    check(stop is {Enabled:true} && d.TestStatus==Words.GuideReading,"the wait is explained and can be stopped "+lang);
                    stop!.Exercise();Settle();fake.Silent=false;
                    check(!d.IsDisposed && Field(d,Words.GuideTextLabel).Text.Contains("The Flame of Hope") && d.TestStatus!=Words.GuideReading,"stopping keeps the window and the text "+lang);
                    foreach(var (code,error) in new[]{(HttpStatusCode.ServiceUnavailable,ApiError.Busy),(HttpStatusCode.TooManyRequests,ApiError.Limit),(HttpStatusCode.NotFound,ApiError.Configuration)}){
                        fake.Refuse=code;int before=fake.Calls;Button(d,Words.GuideAnalyzeFromText)!.Exercise();Settle();
                        check(fake.Calls==before+1 && d.TestStatus==Words.GuideReadProblem(error) && Field(d,Words.GuideTextLabel).Text.Contains("The Flame of Hope") && Button(d,Words.GuideCopyPrompt) is {Enabled:true},$"{error} is explained and nothing is sent again {lang}");
                    }
                    fake.Refuse=HttpStatusCode.OK;fake.Calls=0;press=Button(d,Words.GuideAnalyzeFromText)!;
                    press.Exercise();
                    long until=Environment.TickCount64+5000;while(Environment.TickCount64<until && !Fields(d).Any(t=>t.Text=="Gas Arrow")){Application.DoEvents();Thread.Sleep(5);if(Button(d,Words.GuideAnalyzeFromText) is {Enabled:true})break;}
                    bool json=true;try{JsonDocument.Parse(fake.Body).Dispose();}catch(JsonException){json=false;}
                    check(json && fake.Calls==1 && fake.To.EndsWith("/"+DecisionModel.GuideReader+":generateContent",StringComparison.Ordinal) && fake.Body.Contains("\"thinkingLevel\":\""+DecisionModel.GuideEffort+"\""),$"a model that can write reads the guide {lang}: {fake.To} {json}");
                    check(Fields(d).Any(t=>t.Text=="Gas Arrow"),"the answer fills the form "+lang);
                    if(!Fields(d).Any(t=>t.Text=="Gas Arrow"))continue;
                    using(var shot=Shot(d))shot.Save(Path.Combine(folder,$"guide-form-{lang}.png"));
                    check(!fake.Body.Contains("an-older-guide"),"a new text does not go out under the old address "+lang);
                    Button(d,Words.ConfirmAndSaveBlueprint)!.Exercise();
                    kept=d.Result;
                    check(kept is {Verified:true} && kept.Warnings.Contains(Gap),"the gap is still named after saving "+lang);
                    check(kept!.SourceUrl=="" && kept.SourceKind!="mobalytics","the old address does not stay with a new guide "+lang);
                    check(app.SaveTargetBuild(kept) && BuildProgress.Analyze(app.P).Goal=="Keep The Vertex equipped.","the stage of the guide is the goal "+lang);
                }
                using(var d=new BuildGuideDialog(app,app.P.TargetBuild,true)){
                    _=d.Handle;d.LayoutView();
                    Button(d,Words.ConfirmAndSaveBlueprint)!.Exercise();
                    check(d.Result!.ProgressionStages.Single().Summary!="" && d.Result.Digest()==app.P.TargetBuild!.Digest(),"saving without a change changes nothing "+lang);
                }
                using(var d=new BuildGuideDialog(app,app.P.TargetBuild,true)){
                    _=d.Handle;d.LayoutView();
                    Fields(d).Single(t=>t.Text=="Wear The Vertex").Text="Use a rare helmet instead.";
                    Button(d,Words.ConfirmAndSaveBlueprint)!.Exercise();
                    check(app.SaveTargetBuild(d.Result) && BuildProgress.Analyze(app.P).Goal=="Use a rare helmet instead." && !app.P.TargetBuild!.FormatForContext(app.P).Contains("The Vertex"),"a goal written by the player replaces the old one everywhere "+lang);
                }
            }
            Directory.Delete(at,true);
        }
    }
    static IEnumerable<Control> All(BuildGuideDialog d)=>d.Controls[0].Controls[0].Controls.Cast<Control>();
    static IEnumerable<TextBox> Fields(BuildGuideDialog d)=>All(d).OfType<TextBox>();
    static TextBox Field(BuildGuideDialog d,string name)=>Fields(d).Single(t=>t.AccessibleName==name);
    static ActionButton? Button(BuildGuideDialog d,string text)=>All(d).OfType<ActionButton>().SingleOrDefault(b=>b.Text==text);
    static Bitmap Shot(BuildGuideDialog d){
        var panel=d.Controls[0];var s=panel.Controls[0];panel.Controls.Remove(s);s.CreateControl();
        var shot=new Bitmap(s.Width,s.Height);s.DrawToBitmap(shot,s.ClientRectangle);panel.Controls.Add(s);return shot;
    }
}
#endif
