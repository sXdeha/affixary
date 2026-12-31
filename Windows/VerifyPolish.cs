#if VERIFY_UI
using System.Net;
using System.Text.Json;
namespace Lens;
// 1.11.0. Whole window compact view, one next step per page, no idle wait before a request, faults that never cover the game.
internal static class VerifyPolish {
    sealed class Slow:HttpMessageHandler {
        internal readonly List<string> Bodies=[];
        internal TaskCompletionSource Gate=new();
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken token){
            Bodies.Add(await message.Content!.ReadAsStringAsync(token));
            await Gate.Task.WaitAsync(token);
// Every asked decision gets an answer, so a group of items is complete.
            using var doc=JsonDocument.Parse(Bodies[^1]);
            JsonElement Questions(JsonElement e)=>e.ValueKind==JsonValueKind.Object?e.TryGetProperty("questions",out var q)?q:e.EnumerateObject().Select(p=>Questions(p.Value)).FirstOrDefault(x=>x.ValueKind!=JsonValueKind.Undefined):default;
            var answers=Questions(doc.RootElement).EnumerateObject().Where(p=>p.Name.StartsWith("decision",StringComparison.Ordinal))
                .ToDictionary(p=>p.Name,_=>new{choice="EQUIP",probabilities=new{EQUIP=.9,KEEP=.1}});
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{answers}))};
        }
    }
    // The mark is the first thing that is drawn in the middle of the page. Below it stands text, which may warn in its own color.
    // The colors of the two verdicts.
    static bool Mint(Color p)=>p.G>85 && p.G-p.R>30;
    static bool Coral(Color p)=>p.R>85 && p.R-p.G>30;
    static bool WhiteMark(Control page){
        using var shot=new Bitmap(page.Width,page.Height);
        page.DrawToBitmap(shot,new(0,0,page.Width,page.Height));
        int lit=0,dark=0;
        {
            // The mark lies in the glass, in the middle of the orb. A page that was never shown does not draw its parts, so the orb is asked itself.
            if(page is not Sheet{Globe:{} globe})return false;
            globe.DrawToBitmap(shot,new(0,0,globe.Width,globe.Height));
            int cx=globe.Width/2,cy=globe.Height/2,part=globe.Width/6;
            for(int y=cy-part;y<cy+part;y++)for(int x=cx-part;x<cx+part;x++){
                var p=shot.GetPixel(x,y);int top=Math.Max(p.R,Math.Max(p.G,p.B)),low=Math.Min(p.R,Math.Min(p.G,p.B));
                if(top<150)continue;
                // Gold like the ring. A warning would turn it red.
                lit++;if(p.B!=low || p.R!=top || p.G<p.R*.6)return false;
            }
            return lit>200;
        }
        for(int y=0;y<shot.Height && dark<10;y++){
            bool any=false;
            for(int x=page.Width/2-60;x<page.Width/2+60;x++){
                var p=shot.GetPixel(x,y);int top=Math.Max(p.R,Math.Max(p.G,p.B)),low=Math.Min(p.R,Math.Min(p.G,p.B));
                if(top<150)continue;
                any=true;lit++;if(top-low>40)return false;
            }
            if(any)dark=0;else if(lit>0)dark++;
        }
        return lit>200;
    }
    internal static bool Until(Func<bool> done,int ms){
        long end=Environment.TickCount64+ms;
        while(!done() && Environment.TickCount64<end){Application.DoEvents();Thread.Sleep(2);}
        return done();
    }
    const string Gear="Item Class: Boots\nRarity: Rare\nOld Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nItem Level: 31\n--------\n+10 to maximum Life\n+30% to Fire Resistance";
    static Item Boots(string name,int life)=>Reader.Parse(Gear.Replace("Old Trail",name).Replace("+10","+"+life));
    internal static void Run(string folder,Action<bool,string> check){
        // Parts that do not depend on each other. LENS_ONLY names the ones to run, separated by commas, so they can run beside each other.
        var parts=new (string Name,Action Run)[]{
            ("page",()=>{foreach(string lang in new[]{"tr","en"})Window(folder,check,lang);Speed(folder,check);Menus(check);Sending(folder,check);VerifyUpdates.Run(folder,check);}),
            ("card",()=>Panel(folder,check)),("news",()=>News(folder,check)),("later",()=>Later(folder,check)),
            ("gear",()=>{foreach(float unit in new[]{1f,1.25f,1.5f,2f,.8f})Dock(folder,check,unit);Marks(check);Knob(folder,check);Frames(folder,check);Resize(folder,check);}),
            ("filled",()=>Filled(folder,check)),("window",()=>VerifyWindow.Run(folder,check)),("looks",()=>VerifyLooks.Run(folder,check)),
            ("seams",()=>VerifySeams.Run(folder,check)),("dock",()=>VerifySeams.Dock(folder,check)),("flow",()=>VerifySeams.Flow(folder,check)),("between",()=>VerifySeams.Flow(folder,check,between:true)),("words",()=>Whole(folder,check)),("middle",()=>VerifyMiddle.Run(folder,check))};
        var only=(Environment.GetEnvironmentVariable("LENS_ONLY")??"").Split(',',StringSplitOptions.RemoveEmptyEntries);
        foreach(var part in parts)if(only.Length==0 || only.Contains(part.Name))part.Run();
    }
    internal static double Glow(Bitmap b){
        long sum=0,n=0;
        for(int y=0;y<b.Height;y+=5)for(int x=0;x<b.Width;x+=5){var c=b.GetPixel(x,y);sum+=c.R+c.G+c.B;n++;}
        return (double)sum/n;
    }
    // The window glides between its two sizes, turns around in the middle and never goes dark. A dock press keeps moving.
    static void Resize(string folder,Action<bool,string> check){
        var old=ActionButton.MotionOverride;ActionButton.MotionOverride=true;
        string at=Path.Combine(folder,"resize-"+Guid.NewGuid().ToString("N"));
        var state=new State{ShowOverlay=false,QuickChecks=false,ReplySound=false};
        Words.Apply(state);state.Active.Level=state.Active.SheetLevel=48;state.Active.Record("Boots",Reader.Parse(Gear));
        try{
            using(var app=new Session(new Store(at),state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true}){
                using var home=new Home(app,7){StartPosition=FormStartPosition.Manual,ShowInTaskbar=false,Opacity=.01};
                app.Window=home;home.Show();Until(()=>home.TestDock.Visible,2000);Until(()=>false,700);
                var full=home.ClientSize;var body=home.TestBody;
                home.SetCompact(true);
                var morph=home.TestFlight;
                check(morph is {Moving:true} && home.TestBody!=body && state.CompactView && home.ClientSize.Width<full.Width,"the compact page is ready at once and stands under the movement");
                if(morph==null)return;
                morph.TestPause();
                int last=int.MaxValue;bool steady=true;double first=0,least=double.MaxValue,end=0;int widest=0,wide=0;
                for(int ms=0;ms<=600;ms+=20){
                    var (window,picture)=morph.TestAt(ms);
                    using(picture){double glow=Glow(picture);if(ms==0)first=glow;end=glow;least=Math.Min(least,glow);}
                    if(last!=int.MaxValue)widest=Math.Max(widest,last-window.Width);
                    steady&=window.Width<=last;last=wide=window.Width;
                }
                check(steady && wide==morph.Goal.Width && widest<(full.Width-wide)/2,"the window shrinks without a jump and ends at its goal");
                check(least>=Math.Min(first,end)*.9,"the picture never goes dark on the way");
                morph.TestResume();
                Until(()=>morph.TestPlace>.3,1000);double reached=morph.TestPlace;
                home.SetCompact(false);
                check(home.TestFlight==morph && !state.CompactView && morph.Back && reached<.95 && morph.TestPlace>0,"a second press turns around from the size on screen");
                check(Until(()=>home.TestArrived,3000) && home.ClientSize==full && home.TestBody.ScaleDpi==body.ScaleDpi,"the window comes back to its exact size");
                home.SetCompact(true);home.Go(8);
                check(home.TestArrived && home.ClientSize.Width<full.Width && home.Page==8,"another page during the change lets the window arrive at once");
                home.SetCompact(false);Until(()=>home.TestArrived,3000);home.Go(7);Until(()=>false,700);
                var dock=home.TestDock;var tile=dock.Tiles[5];float x=tile.Left+tile.Size/2,y=GearDock.FullHeight-40;
                dock.TestPointer(x,y);Until(()=>false,250);
                body=home.TestBody;dock.TestDown(x,y);Until(()=>false,40);dock.TestUp(x,y);
                check(home.Page==1 && home.TestBody!=body && dock.Moving,"a dock press opens the slot while the dock keeps moving");
                dock.TestLeave();
                check(Until(()=>!MotionClock.Active,3000),"nothing runs after the last movement");
                home.Location=new(140,90);Until(()=>false,50);
                var place=home.Location;home.WindowState=FormWindowState.Maximized;Until(()=>false,300);
                int large=home.Width;home.SetCompact(true);
                check(home.WindowState==FormWindowState.Normal && home.TestFlight is {Moving:true} f && f.TestBeats[0].Window.Width>large-40,"a maximized window leaves from the size it had on screen");
                check(Until(()=>home.TestArrived,3000) && home.Location==place && home.ClientSize.Width<full.Width,"it arrives as a compact window at its earlier place");
                home.SetCompact(false);Until(()=>home.TestArrived,3000);
                ActionButton.MotionOverride=false;home.SetCompact(true);
                check(home.TestArrived && home.ClientSize.Width<full.Width,"without animation effects the size changes at once");
                home.Close();
            }
        }finally{ActionButton.MotionOverride=old;}
        if(Directory.Exists(at))Directory.Delete(at,true);
    }
    // The button of the window that fills the monitor: the window glides there with its page, turns around on the way and
    // comes back to the place it had.
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    // Every page, window of its own and card in both languages, small and large. No sentence of the application may end in three dots.
    static void Whole(string folder,Action<bool,string> check){
        string at=Path.Combine(folder,"words");Showcase.Pages(at);
        string error=Path.Combine(at,"error.txt");check(!File.Exists(error),"every page can be drawn: "+(File.Exists(error)?File.ReadAllText(error):""));
        var cuts=File.ReadAllLines(Path.Combine(at,"cuts.txt"));
        check(cuts.Length==0,"every text fits where it stands: "+string.Join(" / ",cuts));
        // Texts of one line stand on one height, and a page scrolls only when it has more to say than the window can hold.
        // The numbers in the bars are drawn from their own corner, so they are not on the line of the tabs.
        static string[] Uneven(IEnumerable<string> lines)=>[..lines.Where(l=>!l.EndsWith("|  Character") && !l.EndsWith("|  Karakter"))];
        static string[] Rolling(IEnumerable<string> lines)=>[..lines.Where(l=>l.Contains("  |  scrolls ") && !new[]{"skills","guide","gaps"}.Any(l.Contains))];
        var steps=Uneven(File.ReadAllLines(Path.Combine(at,"steps.txt")));
        check(steps.Length==0,"texts of one line stand on one height: "+string.Join(" / ",steps));
        var rolls=Rolling(File.ReadAllLines(Path.Combine(at,"edges.txt")));
        check(rolls.Length==0,"a page that has room for its lines does not scroll: "+string.Join(" / ",rolls));
        // The same at every size Windows offers.
        string scaled=Path.Combine(folder,"scaled");Showcase.Pages(scaled,"en");
        error=Path.Combine(scaled,"error.txt");check(!File.Exists(error),"every page can be drawn in every size of Windows: "+(File.Exists(error)?File.ReadAllText(error):""));
        if(File.Exists(error))return;
        var fit=File.ReadAllLines(Path.Combine(scaled,"fit.txt"));var off=Rolling(fit).Concat(Uneven(fit.Where(l=>!l.Contains("  |  scrolls ")))).ToArray();
        check(off.Length==0,"every page fits and stands even in every size of Windows: "+string.Join(" / ",off));
    }
    static void Filled(string folder,Action<bool,string> check){
        var old=ActionButton.MotionOverride;ActionButton.MotionOverride=true;
        string at=Path.Combine(folder,"filled-"+Guid.NewGuid().ToString("N"));
        var state=new State{ShowOverlay=false,QuickChecks=false,ReplySound=false};
        Words.Apply(state);state.Active.Level=state.Active.SheetLevel=48;state.Active.Record("Boots",Reader.Parse(Gear));
        try{
            using(var app=new Session(new Store(at),state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true}){
                using var home=new Home(app,7){StartPosition=FormStartPosition.Manual,ShowInTaskbar=false,Opacity=.01};
                app.Window=home;home.Show();Until(()=>home.TestDock.Visible,2000);Until(()=>false,700);
                home.Location=new(140,90);Until(()=>false,50);
                var rest=home.Bounds;int small=home.TestBody.ScaleDpi;
                void Press(int what)=>SendMessageW(home.Handle,0x0112,(IntPtr)what,IntPtr.Zero);
                Press(0xF030);
                var morph=home.TestFlight;
                check(morph is {Moving:true} && home.Bounds==rest && home.WindowState==FormWindowState.Normal,"the window starts to fill the monitor from its own place");
                if(morph==null)return;
                int large=home.TestBody.ScaleDpi;var client=home.TestExtent;
                check(large>=small && (client.Height<1100 || large>small),$"a page that fills the monitor is drawn larger {small} {large}");
                morph.TestPause();
                Rectangle last=home.RectangleToScreen(home.ClientRectangle);bool grows=true;double first=0,end=0,least=double.MaxValue,slow=0;
                using var sheet=new Bitmap(7*640,400);using(var g=Graphics.FromImage(sheet))for(int ms=0;ms<=700;ms+=20){
                    long began=System.Diagnostics.Stopwatch.GetTimestamp();
                    var (window,picture)=morph.TestAt(ms);double took=System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;if(ms>40)slow=Math.Max(slow,took);
                    using(picture){double glow=Glow(picture);if(ms==0)first=glow;end=glow;least=Math.Min(least,glow*window.Width*window.Height);if(ms%60==0&&ms<420)g.DrawImage(picture,new Rectangle(ms/60*640+(640-window.Width/4)/2,0,window.Width/4,window.Height/4));}
                    grows&=window.Width>=last.Width&&window.Height>=last.Height&&window.X<=last.X&&window.Y<=last.Y;last=window;
                }
                sheet.Save(Path.Combine(folder,"filled.png"));
                check(grows && last==morph.Goal,"it grows to every side without a step back");
                check(least>=first*rest.Width*rest.Height*.85,"the picture never goes dark while it grows");
                File.WriteAllText(Path.Combine(folder,"filled.txt"),$"slowest picture with a copy {slow:0.0} ms, {client.Width}x{client.Height}, dpi {small} to {large}, light {first:0.0} {end:0.0}");
                morph.TestResume();
                check(Until(()=>home.TestArrived,3000) && home.WindowState==FormWindowState.Maximized,"Windows takes the window over once it stands");
                check(home.ClientSize==home.TestExtent && Math.Abs(home.ClientSize.Width-client.Width)<=2 && Math.Abs(home.ClientSize.Height-client.Height)<=2 && home.TestBody.ScaleDpi==large,$"the page fits the finished window {home.ClientSize} {client}");
                Press(0xF120);
                check(home.TestFlight is {Moving:true} && home.WindowState==FormWindowState.Normal && home.Bounds==rest && home.TestFlight!.TestBeats[0].Window.Width>client.Width-4 && home.TestBody.ScaleDpi==small,"it leaves from the size it had on the monitor");
                var down=home.TestFlight!;Until(()=>down.TestPlace>.3,1000);double turned=down.TestPlace;Press(0xF030);
                check(home.TestFlight==down && down.Back && turned<.95 && down.TestPlace>0 && home.TestBody.ScaleDpi==large,"a second press turns around from the size on screen");
                Until(()=>home.TestArrived,3000);Press(0xF120);
                check(Until(()=>home.TestArrived,3000) && home.Bounds==rest && home.TestBody.ScaleDpi==small && home.WindowState==FormWindowState.Normal,$"it comes back to its exact place {rest} {home.Bounds}");
                foreach(int way in new[]{0xF030,0xF120}){
                    double begun=MotionClock.NowMs;Press(way);double block=MotionClock.NowMs-begun;var beats=home.TestFlight!.TestBeats;Until(()=>home.TestArrived,3000);
                    double[] frames;lock(beats)frames=beats.Where(b=>b.Shown>0||b.Window!=beats[0].Window).Select(b=>b.At).ToArray();
                    double gap=frames.Zip(frames.Skip(1)).Select(f=>f.Second-f.First).DefaultIfEmpty(0).Max(),mean=(frames[^1]-frames[0])/Math.Max(1,frames.Length-1);
                    File.AppendAllText(Path.Combine(folder,"filled.txt"),$"\n{(way==0xF030?"fills":"back")}: page made in {block:0}, first step after {frames[0]-begun:0}, {frames.Length} pictures in {frames[^1]-frames[0]:0} ms, one every {mean:0.0}, longest gap {gap:0.0}, stands after {MotionClock.NowMs-begun:0}");
                    check(frames.Length>20,$"the glide has its frames: {frames.Length}, longest gap {gap:0.0}");
                }
                foreach(int page in new[]{0,4,8,7}){
                    home.Go(page,fromKeyboard:true);Press(0xF030);Until(()=>home.TestArrived,3000);
                    using(var shot=new Bitmap(home.ClientSize.Width,home.ClientSize.Height)){home.DrawToBitmap(shot,new(0,0,shot.Width,shot.Height));shot.Save(Path.Combine(folder,$"filled-{page}.png"));}
                    check(home.WindowState==FormWindowState.Maximized && home.TestBody.ScaleDpi==large,$"page {page} fills the monitor");
                    Press(0xF120);Until(()=>home.TestArrived,3000);
                    check(home.Bounds==rest && home.TestBody.ScaleDpi==small,$"page {page} comes back");
                }
                home.WindowState=FormWindowState.Maximized;Until(()=>false,200);
                check(home.TestArrived && home.TestBody.ScaleDpi==large,"a window that Windows itself has moved shows the finished page");
                Press(0xF120);Until(()=>home.TestArrived,3000);check(home.Bounds==rest,"and it still knows its place");
                Press(0xF030);home.Go(8);check(home.TestArrived && home.WindowState==FormWindowState.Maximized && home.Page==8,"another page on the way lets the window arrive at once");
                home.SetCompact(true);Until(()=>home.TestArrived,3000);
                check(home.WindowState==FormWindowState.Normal && home.Location==rest.Location && home.TestBody.ScaleDpi<small,"the compact view leaves the full monitor for its earlier place");
                Press(0xF030);Until(()=>home.TestArrived,3000);check(home.WindowState==FormWindowState.Maximized && state.CompactView,"the compact window can fill the monitor too");
                Press(0xF120);Until(()=>home.TestArrived,3000);home.SetCompact(false);Until(()=>home.TestArrived,3000);
                ActionButton.MotionOverride=false;Press(0xF030);
                check(home.TestArrived && home.WindowState==FormWindowState.Maximized && home.TestBody.ScaleDpi==large,"without animation effects the window fills the monitor at once");
                check(Until(()=>!MotionClock.Active,3000),"nothing runs after the window stands");
                home.Close();
            }
        }finally{ActionButton.MotionOverride=old;}
        if(Directory.Exists(at))Directory.Delete(at,true);
    }
    // What keeps every movement whole on a busy or very large window.
    static void Frames(string folder,Action<bool,string> check){
        var time=new FrameTime();time.Reset();
        check(time.Step(5000)==0 && time.Step(5010)==10 && time.Step(5400)==34,"a movement starts with its first frame and a pause costs one short step");
        using(var picture=Backdrop.Light(Color.FromArgb(70,40,90),301,173)){
            using var direct=new Bitmap(301,173,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(direct))picture.Show(g);
            bool same=true;
            for(int y=0;y<173;y+=4)for(int x=0;x<301;x+=4)same&=(direct.GetPixel(x,y).ToArgb()&0xFFFFFF)==(picture.Image.GetPixel(x,y).ToArgb()&0xFFFFFF);
            check(same && (direct.GetPixel(150,86).ToArgb()&0xFFFFFF)!=0,"a frame sent straight to the screen is the same picture");
        }
        using(var light=new Backdrop()){
            light.Set(Color.FromArgb(80,0,0),96,new(100,100),200,200);
            check(!light.Blend(.5f),"a light that stays the same asks for no painting");
            light.Set(Color.FromArgb(0,0,80),96,new(100,100),200,200);
            bool changing=light.Blend(.5f);
            using var shot=new Bitmap(200,200);using(var g=Graphics.FromImage(shot))light.Paint(g,Point.Empty,true);
            var middle=shot.GetPixel(100,100);
            Color End(Color ink){using var one=new Backdrop();one.Set(ink,96,new(100,100),200,200);using var at=new Bitmap(200,200);using(var g=Graphics.FromImage(at))one.Paint(g,Point.Empty,true);return at.GetPixel(100,100);}
            var first=End(Color.FromArgb(80,0,0));var last=End(Color.FromArgb(0,0,80));
            check(changing && Math.Abs(middle.R*2-first.R-last.R)<12 && Math.Abs(middle.B*2-first.B-last.B)<12 && first.R-last.R>20 && last.B-first.B>20,"a change of light passes through the middle of both colors");
            check(light.Blend(1) && !light.Blend(1),"the change of light ends once");
            var near=new Rectangle(90,90,20,20);var far=new Rectangle(300,300,20,20);bool only=light.Reaches(near) && !light.Reaches(far);
            light.Set(Color.FromArgb(0,0,80),96,new(310,310),200,200);bool both=light.Reaches(near) && light.Reaches(far);light.Blend(1);bool still=light.Reaches(near);
            light.Set(Color.FromArgb(0,60,0),96,new(310,310),200,200);
            check(only && both && still && !light.Reaches(near) && light.Reaches(far),"what the light has left is painted once more, what it never reached is left alone");
        }
        {
            // A large picture that is used again begins empty, and after a moment nothing of it is kept.
            Canvas.Sweep();using(var one=new Canvas(1000,600))one.Row(5).Fill(0xFFABCDEF);
            int kept=Canvas.TestSpare;using(var two=new Canvas(1000,600)){bool empty=true;for(int y=0;y<600;y++)empty&=two.Row(y).IndexOfAnyExcept(0u)<0;check(kept==1 && Canvas.TestSpare==0 && empty,"a large picture is used again and begins empty");}
            Canvas.Sweep();check(Canvas.TestSpare==0,"and its memory goes back");
            // Many points at once give the same colors as one after the other.
            var roll=new Random(7);bool same=true;
            foreach(int show in new[]{1,77,200,255,256})for(int wide=1;wide<40;wide++){
                var under=new uint[wide];var glass=new uint[wide];
                for(int i=0;i<wide;i++){uint a=(uint)(i%5==0?0:i%7==0?255:roll.Next(256));under[i]=(uint)roll.Next();glass[i]=a<<24|(uint)roll.Next((int)a+1)<<16|(uint)roll.Next((int)a+1)<<8|(uint)roll.Next((int)a+1);}
                var whole=(uint[])under.Clone();Canvas.Cover(whole,glass,show);
                for(int i=0;i<wide;i++){Canvas.Cover(under.AsSpan(i,1),glass.AsSpan(i,1),show);same&=under[i]==whole[i];}
            }
            check(same,"glass laid many points at once looks like glass laid point by point");
        }
        var old=ActionButton.MotionOverride;ActionButton.MotionOverride=true;
        string at=Path.Combine(folder,"frames-"+Guid.NewGuid().ToString("N"));
        try{
            using(var app=new Session(new Store(at),new State(),()=>throw new Exception("Unexpected clipboard access")){TestBridge=true})
            using(var wait=new Popup(app,null,Popup.Pending){TestOffscreen=true,TestAnimation=true}){
                wait.Display();Until(()=>false,350);
                var seen=new HashSet<float>();Until(()=>{seen.Add(wait.TracePhase);return false;},500);
                check(seen.Count>=20,"the light of a running request moves with every frame");
                // The gold mark breathes, and nothing outside the part that is drawn again has to change for it.
                var tools=wait.Dismiss!;
                Bitmap Look(Func<float,bool> when){
                    Until(()=>when(wait.TracePhase),3000);
                    var shot=new Bitmap(tools.Width,tools.Height);using var g=Graphics.FromImage(shot);tools.RenderTools(g);return shot;
                }
                using(var bright=Look(p=>p is >.2f and <.3f))using(var calm=Look(p=>p is >.7f and <.8f)){
                    int more=0,outside=0;
                    // The orb in the middle turns by itself, so only the side of the mark is compared.
                    for(int y=0;y<bright.Height;y++)for(int x=0;x<bright.Width/4;x++)if(bright.GetPixel(x,y)!=calm.GetPixel(x,y)){if(tools.Lens.Contains(x,y))more++;else outside++;}
                    check(more>100 && outside==0,$"the mark breathes while an answer is on its way {more} {outside}");
                    bright.Save(Path.Combine(folder,"wait-bright.png"));calm.Save(Path.Combine(folder,"wait-calm.png"));
                }
                wait.DismissPanel();
                check(Until(()=>wait.IsDisposed || !wait.Visible,2000) && Until(()=>!MotionClock.Active,1000),"the clock rests when the request panel has closed");
            }
        }finally{ActionButton.MotionOverride=old;}
        if(Directory.Exists(at))Directory.Delete(at,true);
    }
    // The switch keeps its whole way when the interface pauses, and the page waits until it has arrived.
    static void Knob(string folder,Action<bool,string> check){
        var old=ActionButton.MotionOverride;
        string at=Path.Combine(folder,"knob-"+Guid.NewGuid().ToString("N"));
        var state=new State{ShowOverlay=false,ChatMode=true,UseApi=true,QuickChecks=false,ReplySound=false,ProviderId="google"};
        Words.Apply(state);state.Active.Level=state.Active.SheetLevel=48;state.Active.Record("Boots",Reader.Parse(Gear));
        try{
            using(var app=new Session(new Store(at),state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true}){
                app.Capture.PreviewListening();app.SaveCredential("google",DecisionModel.Id,"synthetic-test-token",false);app.LoadRoute();
                ActionButton.MotionOverride=true;
                using var home=new Home(app,0){StartPosition=FormStartPosition.Manual,Location=new(-6000,100),ShowInTaskbar=false};
                app.Window=home;home.Show();home.Location=new(-6000,100);
                Until(()=>{home.RefreshPage();return home.TestSwitch!=null;},3000);
                var knob=home.TestSwitch;var page=home.TestBody;
                knob.TestPress();
                check(app.AutoAsk && knob.Sliding && home.TestBody==page && home.TestSwitch==knob,"sending is on at once, the switch moves before the page is rebuilt");
                double now=MotionClock.NowMs+1000;
                knob.TestFrame(now);float first=knob.TestKnob;
                knob.TestFrame(now+16);knob.TestFrame(now+32);float third=knob.TestKnob;
                knob.TestFrame(now+400);float late=knob.TestKnob;
                check(first<.01f && third>first && late<.75f && late-third<.4f,"a pause of the interface does not skip the movement");
                knob.TestPress();
                check(!app.AutoAsk && knob.Sliding && knob.TestKnob>.02f,"a second press turns around from the place on screen");
                check(Until(()=>!knob.Sliding && home.TestBody!=page,3000) && home.TestSwitch.TestKnob==0,"the page follows when the switch has arrived");
                page=home.TestBody;ActionButton.MotionOverride=false;
                knob=home.TestSwitch;knob.TestPress();
                check(app.AutoAsk && !knob.Sliding && knob.TestKnob==1 && home.TestBody!=page,"without animation effects switch and page change at once");
                home.Close();
            }
        }finally{ActionButton.MotionOverride=old;}
        if(Directory.Exists(at))Directory.Delete(at,true);
    }
    // A press on a switch that only concerns looks or sound is seen at once and written after the movement. Nothing of it may get lost.
    static void Later(string folder,Action<bool,string> check){
        var old=ActionButton.MotionOverride;ActionButton.MotionOverride=true;
        string at=Path.Combine(folder,"later-"+Guid.NewGuid().ToString("N")),file=Path.Combine(at,"profiles.json");
        var state=new State{ShowOverlay=false,ChatMode=true,UseApi=true,QuickChecks=false,ReplySound=false,ProviderId="google"};
        Words.Apply(state);state.Active.Level=state.Active.SheetLevel=48;state.Active.Record("Boots",Reader.Parse(Gear));
        State Kept()=>new Store(at).Load();
        try{
            using(var app=new Session(new Store(at),state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true}){
                app.Capture.PreviewListening();app.SaveCredential("google",DecisionModel.Id,"synthetic-test-token",false);app.LoadRoute();app.Save(false);
                using var home=new Home(app,4){StartPosition=FormStartPosition.Manual,ShowInTaskbar=false,Opacity=.01};
                app.Window=home;home.Show();Until(()=>home.TestBody!=null,3000);Until(()=>false,300);home.Everything.OfType<ActionButton>().First(b=>b.Text==Words.SettingsCatOverlay).Exercise();Until(()=>false,500);
                ObsidianSwitch Show()=>home.TestBody.Controls.OfType<ObsidianSwitch>().Single(s=>s.AccessibleName==Words.Display);
                ObsidianSwitch Sound()=>home.TestBody.Controls.OfType<ObsidianSwitch>().Single(s=>s.AccessibleName==Words.Chime);
                Label Note()=>home.TestBody.Controls.OfType<Label>().Last(l=>l.Text==Words.SettingsSaved || l.Text=="");
                string before=File.ReadAllText(file);
                Show().Checked=true;
                check(app.S.ShowOverlay && app.Unwritten && File.ReadAllText(file)==before,"a switch is seen at once and does not wait for the disk");
                check(Until(()=>!app.Unwritten,1500) && Kept().ShowOverlay,"it is written as soon as nothing moves any more");
                Show().Checked=false;Sound().Checked=true;app.P.Notes="another save";
                check(app.Save(false) && !app.Unwritten && Kept() is {ShowOverlay:false,ReplySound:true},"any other save takes it along");
                // Something that never comes to rest may not keep it from being written.
                Action<double> busy=_=>{};MotionClock.Subscribe(busy);
                try{Show().Checked=true;check(Until(()=>!app.Unwritten,3200) && Kept().ShowOverlay,"it is written after two seconds even when something still moves");}
                finally{MotionClock.Unsubscribe(busy);}
                if(!app.AutoAsk)app.ToggleAsk();bool sent=app.AutoAsk;
                using(File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    Show().Checked=false;
                    check(sent && Until(()=>!app.Unwritten,1500) && app.Error!="" && !app.AutoAsk && !app.S.ShowOverlay,"when it cannot be written the player is told, and what is seen stays");
                }
                check(Kept().ShowOverlay && app.Save(false) && !Kept().ShowOverlay && app.AutoAsk,"the next save that works writes it and sending goes on");
                home.Go(4);home.Everything.OfType<ActionButton>().First(b=>b.Text==Words.SettingsCatOverlay).Exercise();Until(()=>false,400);
                app.ToggleAsk();Show().Checked=true;
                check(Until(()=>!app.Unwritten,1500) && !app.AutoAsk,"a switch that is written later never turns sending on again");
                Preview(home,app,check);
                Behind(home,check);
                Sound().Checked=false;
                check(app.Unwritten && Kept().ReplySound,"the last press still waits when the program ends");
            }
            check(Kept() is {ReplySound:false,ShowOverlay:true},"the end of the program writes what waited");
            using(var app=new Session(new Store(at),Kept(),()=>throw new Exception("Unexpected clipboard access")){TestBridge=true}){
                ActionButton.MotionOverride=false;
                using var home=new Home(app,4){StartPosition=FormStartPosition.Manual,ShowInTaskbar=false,Opacity=.01};
                app.Window=home;home.Show();Until(()=>home.TestBody!=null,3000);home.Everything.OfType<ActionButton>().First(b=>b.Text==Words.SettingsCatOverlay).Exercise();
                home.TestBody.Controls.OfType<ObsidianSwitch>().Single(s=>s.AccessibleName==Words.Chime).Checked=true;
                check(!app.Unwritten && Kept().ReplySound,"without animation effects it is written at once");
            }
        }finally{ActionButton.MotionOverride=old;}
        if(Directory.Exists(at))Directory.Delete(at,true);
    }
    // Another window above this one hides it only when it covers all of it and lets nothing through.
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,uint how);
    static void Behind(Home home,Action<bool,string> check){
        using var game=new Quiet{FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,BackColor=Color.Black,Opacity=1};
        var cover=Rectangle.Inflate(home.Bounds,40,40);game.Bounds=new(-30000,-30000,60,60);game.Show();
        // Only for this look and outside of every screen, so nothing is seen of it.
        var was=home.Bounds;home.Location=new(-20000,-20000);cover=Rectangle.Inflate(home.Bounds,40,40);
        void Above(Rectangle at){game.Bounds=at;SetWindowPos(home.Handle,game.Handle,0,0,0,0,0x13);}
        Above(cover);bool all=Home.Hidden(home.Handle);
        Above(new(cover.X,cover.Y,cover.Width/2,cover.Height));bool half=Home.Hidden(home.Handle);
        Above(cover);game.Opacity=.5;bool glass=Home.Hidden(home.Handle);game.Opacity=1;
        SetWindowPos(game.Handle,home.Handle,0,0,0,0,0x13);bool below=Home.Hidden(home.Handle);
        Above(cover);game.Hide();bool gone=Home.Hidden(home.Handle);
        home.Bounds=was;
        check(all && !half && !glass && !below && !gone,$"a window is hidden only by one that covers all of it: {all} {half} {glass} {below} {gone}");
    }
    sealed class Quiet:Form{protected override bool ShowWithoutActivation=>true;}
    // The card in the settings grows from the size it has on screen, also in the middle of a change, and ends as the picture that stays.
    static void Preview(Home home,Session app,Action<bool,string> check){
        var box=home.TestBody.Controls.OfType<CrossfadePreviewBox>().Single();
        void Size(int percent)=>home.TestBody.Controls.OfType<ActionButton>().First(b=>b.Text==Words.Percent(percent)).Exercise();
        Bitmap Seen(){var seen=new Bitmap(box.Width,box.Height);box.DrawToBitmap(seen,new(0,0,box.Width,box.Height));return seen;}
        Size(100);Until(()=>!box.TestMoving && !MotionClock.Active,2000);
        float rest=box.TestWide;Size(130);
        check(box.TestWide==rest && app.S.PanelScale==130,"the size of the card changes at once, its picture leaves from where it is");
        Until(()=>box.TestWide>rest+(rest*.3f*.4f),1000);float on=box.TestWide;Size(85);
        check(Math.Abs(box.TestWide-on)<.01f && box.TestMoving,$"another size in the middle goes on from the size on screen: {on:0} {box.TestWide:0}");
        check(Until(()=>!box.TestMoving,2000) && Math.Abs(box.TestWide/rest-.85f)<.02f,$"the card ends at its size: {box.TestWide/rest:0.000}");
        Size(100);Until(()=>box.TestWide>rest*.9f,1000);bool held=box.TestAt(.9999f);
        using var last=Seen();Until(()=>!box.TestMoving,2000);using var still=Seen();int off=0,most=0;
        for(int y=0;y<still.Height;y+=2)for(int x=0;x<still.Width;x+=2){int d=Math.Abs(still.GetPixel(x,y).G-last.GetPixel(x,y).G);most=Math.Max(most,d);if(d>12)off++;}
        check(held && off==0,$"the last moment of the movement is the picture that stays: {off} points differ, {most} at most");
        Until(()=>!app.Unwritten,3000);
    }
    // Presses the real switch in a shown window and writes when each frame of the knob was painted.
    internal static void Switch(string target){
        var lines=new List<string>();var old=ActionButton.MotionOverride;ActionButton.MotionOverride=true;
        try{
            foreach(var (w,h) in new[]{(928,624),(1500,940)})for(int round=0;round<3;round++){
                string at=Path.Combine(Path.GetTempPath(),"lens-switch-"+Guid.NewGuid().ToString("N"));
                var state=new State{ShowOverlay=false,ChatMode=true,UseApi=true,QuickChecks=false,ReplySound=false,ProviderId="google"};
                Words.Apply(state);state.Active.Level=state.Active.SheetLevel=48;state.Active.Record("Boots",Reader.Parse(Gear));
                using(var app=new Session(new Store(at),state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true}){
                    app.Capture.PreviewListening();app.SaveCredential("google",DecisionModel.Id,"synthetic-test-token",false);app.LoadRoute();
                    using var home=new Home(app,0){StartPosition=FormStartPosition.Manual,Location=new(-6000,100),ShowInTaskbar=false};
                    app.Window=home;home.Show();home.Location=new(-6000,100);home.ClientSize=new(w,h);home.RefreshPage();Until(()=>false,500);
                    foreach(string turn in new[]{"on","off"}){
                        var log=ActionButton.KnobLog=[];double start=MotionClock.NowMs;
                        home.TestPressSwitch();
                        Until(()=>false,700);ActionButton.KnobLog=null;
                        var moving=log.Where(x=>x.Knob is >.002f and <.998f).ToList();
                        var end=log.FirstOrDefault(x=>turn=="on"?x.Knob>=.998f:x.Knob<=.002f && moving.Count>0 && x.At>moving[^1].At);
                        float jump=0,last=turn=="on"?0:1;double gap=0,prev=start;
                        foreach(var x in log.Where(x=>x.At<=(end.At>0?end.At:double.MaxValue))){jump=Math.Max(jump,Math.Abs(x.Knob-last));last=x.Knob;gap=Math.Max(gap,x.At-prev);prev=x.At;}
                        double pause=moving.Zip(moving.Skip(1)).Select(p=>p.Second.At-p.First.At).DefaultIfEmpty(0).Max();
                        lines.Add($"{w}x{h} {turn}: longest pause while moving {pause:F0} ms, moving frames {moving.Count}, first {(moving.Count>0?moving[0].At-start:-1):F0} ms, end {end.At-start:F0} ms, largest jump {jump:P0}, longest gap {gap:F0} ms");
                    }
                    home.Close();
                }
                if(Directory.Exists(at))Directory.Delete(at,true);
            }
        }catch(Exception e){lines.Add(e.ToString());}
        ActionButton.MotionOverride=old;File.WriteAllLines(target,lines);
    }
    // The dock is played frame by frame with its own clock, so nothing here depends on the speed of the machine.
    static void Dock(string folder,Action<bool,string> check,float unit){
        string at=" at "+(unit*100).ToString("0");
        string[] names=["Main I","Off I","Helmet","Body","Gloves","Boots","Belt","Amulet","Ring L","Ring R"];
        DockSlot[] Slots(string boots)=>[..names.Select(n=>new DockSlot(n,n=="Boots"?boots:"",n=="Boots",false))];
        using var dock=new GearDock{ForceMotion=true,Bounds=new(0,0,(int)(900*unit),(int)(GearDock.FullHeight*unit))};
        string opened="";dock.Open=s=>opened=s;
        dock.Show(Slots("Old Trail"),"Boots",Theme.Good,unit,true,true);
        var rest=dock.Tiles;
        check(!dock.Moving && rest.Length==10 && rest.All(t=>t.Left>0 && t.Left+t.Size<900) && rest[5].Size>rest[0].Size,"the dock rests with the chosen slot larger"+at);
        float Middle(int i)=>rest[i].Left+rest[i].Size/2;
        const float y=GearDock.FullHeight-40;
        dock.TestPointer(Middle(2),y);
        var sizes=new List<float>();
        for(int f=0;f<6;f++){dock.TestAdvance(32);sizes.Add(dock.Tiles[2].Size);Film(f);}
        void Film(int f){
            if(unit!=1)return;
            using var shot=new Bitmap(dock.Width,dock.Height);
            using(var g=Graphics.FromImage(shot)){g.Clear(Color.Black);dock.DrawTiles(g);}
            shot.Save(Path.Combine(folder,"dock-"+f+".png"));
        }
        check(sizes.Zip(sizes.Skip(1)).All(p=>p.Second>=p.First-.6f) && sizes[0]>rest[2].Size,"tiles grow steadily under the pointer"+at);
        dock.TestAdvance(900);
        var grown=dock.Tiles;
        check(!dock.Moving && grown[2].Size>80 && grown[2].Size>grown[1].Size && grown[1].Size>grown[0].Size && grown[3].Size>grown[4].Size,"growth falls off to both sides and then rests"+at);
        check(grown.Zip(grown.Skip(1)).All(p=>p.First.Left+p.First.Size<=p.Second.Left+.01f) && grown[0].Left>=0 && grown[^1].Left+grown[^1].Size<=900,"grown tiles never overlap or leave the window"+at);
        check(Math.Abs(grown[2].Left+grown[2].Size/2-Middle(2))<1.5f,"the pointed tile stays under the pointer"+at);
        for(int i=0;i<10;i++){
            dock.TestPointer(Middle(i),y);dock.TestAdvance(700);opened="";dock.TestClick(Middle(i),y);
            check(opened==names[i],"a click opens the tile that is seen, slot "+i+at);
            dock.TestAdvance(900);
        }
        // Cost of one moving frame, for the report only.
        using(var shot=new Bitmap(dock.Width,dock.Height))using(var g=Graphics.FromImage(shot)){
            var costs=new List<double>();
            for(int f=0;f<80;f++){
                dock.TestPointer(rest[0].Left+f*9,y);
                long start=System.Diagnostics.Stopwatch.GetTimestamp();dock.TestAdvance(8);dock.DrawTiles(g);
                costs.Add(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }
            costs.Sort();File.AppendAllText(Path.Combine(folder,"frames.txt"),$"dock{at} median {costs[40]:F2} ms, p95 {costs[75]:F2} ms{Environment.NewLine}");
        }
        // Turning around in the middle continues from the size on screen.
        dock.TestLeave();dock.TestAdvance(80);float before=dock.Tiles[9].Size;
        dock.TestPointer(Middle(9),y);dock.TestAdvance(8);
        check(Math.Abs(dock.Tiles[9].Size-before)<6,"a movement turns around without a jump"+at);
        dock.TestLeave();dock.TestAdvance(1500);
        check(!dock.Moving && dock.Tiles.Zip(rest).All(p=>Math.Abs(p.First.Size-p.Second.Size)<.5f && Math.Abs(p.First.Left-p.Second.Left)<.5f),"the dock returns to rest and its clock stops"+at);
        check(dock.Region!=null && !dock.Region.IsVisible(new Point(5,2)),"the page owns the space above a resting dock"+at);
        opened="";dock.TestKey(Keys.Home);dock.TestAdvance(700);dock.TestKey(Keys.Right);dock.TestAdvance(700);dock.TestKey(Keys.Enter);
        check(opened=="Off I" && dock.Tiles[1].Size>dock.Tiles[3].Size,"arrow keys move the lens and Enter opens the slot"+at);
        dock.TestLeave();dock.TestAdvance(2500);
        dock.Show(Slots("New Trail"),"Boots",Theme.Good,unit,true);
        check(dock.Moving,"a new record makes its tile jump"+at);
        dock.TestAdvance(1500);check(!dock.Moving,"one jump, then rest"+at);
        dock.Judge("Boots");dock.TestAdvance(1000);bool jumping=dock.Moving;dock.TestAdvance(5000);
        check(jumping && !dock.Moving,"a waiting slot jumps for a few seconds at most"+at);
        dock.ForceMotion=false;
        var old=ActionButton.MotionOverride;
        try{
            ActionButton.MotionOverride=false;
            dock.Judge("");dock.TestPointer(Middle(2),y);
            check(!dock.Moving && Math.Abs(dock.Tiles[2].Size-rest[2].Size)<.5f,"without animation effects the dock stays still"+at);
        }finally{ActionButton.MotionOverride=old;}
    }
    // A choice bar is drawn finished. On screen its marker starts from the last place and always ends on the choice.
    static void Marks(Action<bool,string> check){
        Sheet.ForgetPlaces();
        string[] names=["One","Two","Three"];
        for(int i=0;i<3;i++){
            using var sheet=new Sheet(96,Color.Black){W=400,Size=new Size(400,60)};
            var made=sheet.Choices("polish",0,0,300,names,i,_=>{});
            check(made.Length==3 && made.Count(b=>b.Kind=="segOn")==1 && made[i].Kind=="segOn" && Math.Abs(sheet.Markers[0].X-made[i].Left)<=4,"the marker is drawn on choice "+i);
        }
        Sheet.ForgetPlaces();
    }
    static void Window(string folder,Action<bool,string> check,string lang){
        string at=Path.Combine(folder,"polish-"+Guid.NewGuid().ToString("N"));
        var store=new Store(at);
        var state=new State{ShowOverlay=false,ChatMode=true,UseApi=true,QuickChecks=false,ReplySound=false,ProviderId="google",UiLanguage=lang,ReplyLanguage=lang};
        Words.Apply(state);
        state.Active.Level=state.Active.SheetLevel=48;
        using var app=new Session(store,state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true};
        app.Capture.PreviewListening();
        ActionButton Button(Home h,string label)=>h.TestBody.Controls.OfType<ActionButton>().Single(b=>b.AccessibleName==label);
        // The one button on an empty home page is whatever is still missing.
        using(var home=new Home(app,0)){
            home.TestOpen(0);
            check(!app.Configured && Button(home,Words.AddKey).Kind=="primary","home asks for the key first "+lang);
            app.SaveCredential("google",DecisionModel.Id,"synthetic-test-token",false);app.LoadRoute();home.RefreshPage();
            check(Button(home,Words.TurnOnSending).Kind=="primary","home then asks to turn on sending "+lang);
            app.AskWarning=true;app.LastDiagnosticCode="rate_limited";home.RefreshPage();
            check(WhiteMark(home.TestBody),"the mark on the empty page keeps its color after a warning "+lang);
            app.AskWarning=false;
            Button(home,Words.TurnOnSending).Exercise();home.RefreshPage();
            check(!app.AsksFirst,"the decision model is turned on without a question "+lang);
            check(app.AutoAsk && home.TestBody.Painted.Contains(Words.FirstGearTitle) &&
                home.TestBody.Controls.OfType<ActionButton>().Count(b=>b.Kind=="primary")==1,"home then asks for the worn gear with a single main button "+lang);
            state.Active.Record("Boots",Reader.Parse(Gear));home.RefreshPage();
            check(!home.TestBody.Painted.Contains(Words.FirstGearTitle),"the first step ends with the first record "+lang);
        }
        // On every screen that is connected, so the result never depends on where the pointer rests.
        foreach(var screen in Screen.AllScreens)foreach(int dpi in new[]{96,120,144,192}){
            state.CompactView=false;
            using var home=new Home(app,3){TestDpi=dpi};
            home.TestSize(928,624);home.Location=screen.WorkingArea.Location;home.TestOpen(3);
            var full=home.ClientSize;int scale=home.TestBody.ScaleDpi;
            var goal=home.TestBody.Controls.OfType<TextBox>().First(b=>b.Text==state.Active.Plan || b.AccessibleName==Words.BuildGoal);
            goal.Text="typed but not saved "+dpi;
            home.SetCompact(true);
            check(state.CompactView && home.TestBody.ScaleDpi<scale && home.ClientSize.Width<full.Width && home.ClientSize.Height<=full.Height,"compact view shrinks the window and the page at "+dpi+" "+lang);
            check(home.TestBody.Controls.OfType<TextBox>().Any(b=>b.Text=="typed but not saved "+dpi),"compact view keeps typed profile text at "+dpi+" "+lang);
            check(home.TestBody.Controls.OfType<Control>().Where(c=>c.Visible).All(c=>c.Right<=home.TestBody.Width+1),"nothing leaves the compact page at "+dpi+" "+lang);
            check(new Store(at).Load().CompactView,"compact view is saved at "+dpi+" "+lang);
            home.SetCompact(false);
            // A window larger than the screen it stands on comes back as large as that screen allows.
            var room=Screen.FromControl(home).WorkingArea;int margin(int n)=>(int)Math.Round(n*dpi/96d);
            var back=new Size(Math.Min(full.Width,room.Width-margin(40)),Math.Min(full.Height,room.Height-margin(68)));
            check(!state.CompactView && home.ClientSize==back && (back==full?home.TestBody.ScaleDpi==scale:home.TestBody.ScaleDpi<=scale) && home.TestBody.Controls.OfType<TextBox>().Any(b=>b.Text=="typed but not saved "+dpi),
                "leaving compact view restores size and text at "+dpi+" "+lang+" "+home.ClientSize+" of "+full+" on "+room);
        }
        using(var home=new Home(app,0)){
            home.TestOpen(0);
            var before=home.TestBody;
            home.TestFail=true;
            bool thrown=false;
            try{home.RefreshPage();}catch(InvalidOperationException){thrown=true;}
            home.TestFail=false;
            check(thrown && home.TestBody==before && !before.IsDisposed && before.Parent!=null,"a page that fails to draw leaves the previous one "+lang);
            home.RefreshPage();
            check(home.TestBody!=before && home.TestBody.Parent!=null,"the window draws again after a failed page "+lang);
        }
        app.Fault();app.Fault();
        check(app.AskStatus==Words.UnexpectedFault && app.LastDiagnosticCode=="ui_exception" && app.AskWarning,"an unexpected fault is a line on the page, not a box "+lang);
        Directory.Delete(at,true);
    }
    static void Menus(Action<bool,string> check){
        foreach(int dpi in new[]{96,120,144,192})foreach(string[] lines in new string[][]{["Panodan incele","Satıcı eşyalarını karşılaştır","Oturum özeti"],["Inspect clipboard","Compare vendor items","Session summary"],["A"]}){
            using var menu=Home.BuildMenu(_=>{},lines,dpi);
            menu.PerformLayout();_=menu.Handle;menu.Size=menu.GetPreferredSize(Size.Empty);menu.PerformLayout();
            var all=menu.Items.Cast<ToolStripItem>().Select(i=>i.Bounds).ToArray();
            int left=all.Min(b=>b.Left),right=menu.Width-all.Max(b=>b.Right),top=all.Min(b=>b.Top),bottom=menu.Height-all.Max(b=>b.Bottom);
            check(left==right && top==bottom && left==top && left>0 && all.All(b=>b.Width==all[0].Width && b.Left==left) &&
                all.Zip(all.Skip(1)).All(p=>p.Second.Top==p.First.Bottom),$"a menu has the same room on all four sides at {dpi}, {lines.Length} lines, {lines[0]}");
        }
        foreach(string lang in new[]{"tr","en"}){
            Words.Apply(new State{UiLanguage=lang,ReplyLanguage=lang});
            foreach(var provider in Provider.All)foreach(int dpi in new[]{96,120,144,192}){
                using var font=Obsidian.CreateFont(13*dpi/96);
                int high=TextRenderer.MeasureText(Words.ApiCost(provider.Id)+Words.SendsAfterSaving,font,new Size(532*dpi/96,int.MaxValue),TextFormatFlags.WordBreak).Height;
                check(high<=56*dpi/96+1,$"the note about sending fits the key window, {provider.Id} {lang} {dpi}");
            }
            bool en=lang=="en";
            check(Obsidian.Spelled("+1500")==(en?"+1,500":"+1.500") && Obsidian.Spelled("+15%")=="+15%" && Obsidian.Spelled("12.5")==(en?"12.5":"12,5"),"a large number is written the same on every card "+lang);
            check(!Theme.Caption(Reader.Parse(Gear)).Contains("iLvl",StringComparison.OrdinalIgnoreCase) &&
                Theme.Caption(Reader.Parse(Gear.Replace("Leather Boots\n--------","Leather Boots\n--------\nRequirements:\nLevel: 45\n--------"))).Contains(Words.NeedsLevel(45)),"an item shows the level it needs, not its item level "+lang);
        }
        using var many=Home.BuildMenu(_=>{},Enumerable.Range(0,200).Select(i=>"Line "+i),96);
        check(many.GetPreferredSize(Size.Empty).Height>0 && many.Items.Count==200,"a menu longer than the screen keeps the layout that scrolls");
        // The line that is chosen now is marked, and nothing else in the list looks different.
        static Bitmap Shown(int current){
            using var menu=Home.BuildMenu(_=>{},["First goal","Second goal","Third goal"],96,current:current);
            menu.PerformLayout();_=menu.Handle;menu.Size=menu.GetPreferredSize(Size.Empty);menu.PerformLayout();
            var shot=new Bitmap(menu.Width,menu.Height);menu.DrawToBitmap(shot,new(Point.Empty,menu.Size));return shot;
        }
        using(var plain=Shown(-1))using(var chosen=Shown(1)){
            int third=plain.Height/3;
            int[] rows=[..Enumerable.Range(0,plain.Height).Where(y=>Enumerable.Range(0,plain.Width).Any(x=>plain.GetPixel(x,y)!=chosen.GetPixel(x,y)))];
            check(rows.Length>0 && rows[0]>=third-4 && rows[^1]<=third*2+4,"a list marks the line that is chosen now and leaves the others alone");
        }
        check(new LensCue(17,"Hold · 12 more Int",Color.White) is {Word:"Hold",Missing:"12 more Int"} && new LensCue(1,"Equip · now",Color.White) is {Word:"Equip · now",Missing:""},"the orb says the verdict alone, what is missing stands below it");
    }
    // Sending turns itself on as soon as everything is set up. Only the switch turns it off for good.
    static void Sending(string folder,Action<bool,string> check){
        string at=Path.Combine(folder,"sending-"+Guid.NewGuid().ToString("N"));
        var store=new Store(at);
        var state=new State{ShowOverlay=false,ChatMode=true,UseApi=true,QuickChecks=false,ReplySound=false,ProviderId="google",BatchCompare=true};
        Words.Apply(state);
        state.Active.Level=state.Active.SheetLevel=48;state.Active.Record("Boots",Reader.Parse(Gear));
        var slow=new Slow();
        using var client=new HttpClient(slow);
        Session Open(){var made=new Session(store,state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true,Simulation=client};made.Capture.PreviewListening();made.LoadRoute();return made;}
        using(var app=Open()){
            app.ResumeSending();
            check(!app.AutoAsk,"sending stays off without a key");
            // The same button the player presses after typing a key.
            using var home=new Home(app,4);
            home.TestOpen(4);home.TestKey(DecisionModel.Id,"synthetic-test-token");
            check(app.AutoAsk && state.AutoSend=="google" && slow.Bodies.Count==0 && new Store(at).Load().AutoSend=="google","saving the key turns sending on and sends nothing by itself");
            check(home.TestBody.Painted.Contains(Words.SavedAndSending) || home.TestNote==Words.SavedAndSending,"the page says that sending is on");
            state.AutoCopy=false;app.StopSending();app.ResumeSending();
            check(!app.AutoAsk && state.AutoSend=="google","without copying there is nothing to send, the choice is kept");
            state.AutoCopy=true;app.ResumeSending();
            check(app.AutoAsk,"sending returns with copying");
        }
        using(var app=Open()){
            app.ResumeSending();
            check(app.AutoAsk && slow.Bodies.Count==0,"the next start begins with sending on and sends nothing by itself");
            app.ToggleAsk();app.ResumeSending();
            check(!app.AutoAsk && new Store(at).Load().AutoSend=="off","the switch turns sending off for good");
        }
        using(var app=Open()){
            app.ResumeSending();check(!app.AutoAsk,"a new start respects the switch");
            state.AutoSend="";app.ResumeSending();
            check(app.AutoAsk,"an older record with the decision model starts with sending on");
            app.StopSending();
            app.SaveCredential("google","gemini-flash-lite-latest","synthetic-test-token",false);app.LoadRoute();app.ResumeSending();
            check(app.AsksFirst && !app.AutoAsk,"an older record with a model that costs more waits for the switch");
            state.AutoSend="openai";app.ResumeSending();
            check(!app.AutoAsk,"the agreement for one service is not used for another");
        }
        if(Directory.Exists(at))Directory.Delete(at,true);
    }
    // The panel may move as much as it likes. It ends on the finished picture, never shows two verdicts in one place and rests.
    static void Panel(string folder,Action<bool,string> check){
        var old=ActionButton.MotionOverride;ActionButton.MotionOverride=true;
        string at=Path.Combine(folder,"panel-"+Guid.NewGuid().ToString("N"));
        static long Far(Bitmap a,Bitmap b,Rectangle part){
            long worst=0;
            for(int y=part.Top;y<Math.Min(part.Bottom,Math.Min(a.Height,b.Height));y+=1)for(int x=part.Left;x<Math.Min(part.Right,Math.Min(a.Width,b.Width));x++){
                var p=a.GetPixel(x,y);var q=b.GetPixel(x,y);
                worst=Math.Max(worst,Math.Max(Math.Abs(p.R-q.R),Math.Max(Math.Abs(p.G-q.G),Math.Abs(p.B-q.B))));
            }
            return worst;
        }
        static int Lit(Bitmap image,Rectangle part){
            int lit=0;
            for(int y=part.Top;y<Math.Min(part.Bottom,image.Height);y++)for(int x=Math.Max(0,part.Left);x<Math.Min(part.Right,image.Width);x++){var p=image.GetPixel(x,y);if(Math.Max(p.R,Math.Max(p.G,p.B))>105)lit++;}
            return lit;
        }
        // The smoke in the orb comes to rest a moment after the panel, so the orb is measured on its own.
        static void Blank(Popup pop,params Bitmap[] shots){
            if(pop.OrbPlace is not {} orb)return;
            // The letters are still a little warm then, they are measured by their numbers.
            foreach(var shot in shots)using(var g=Graphics.FromImage(shot)){g.FillEllipse(Brushes.Black,shot.Width/2f-orb.R*1.4f,orb.At.Y-orb.R*1.4f,orb.R*2.8f,orb.R*2.8f);if(pop.WordPlace is {} word)g.FillRectangle(Brushes.Black,word with{X=0,Width=shot.Width});}
        }
        static (int Mint,int Coral) Inks(Bitmap image,Rectangle part){
            int mint=0,coral=0;
            for(int y=part.Top;y<Math.Min(part.Bottom,image.Height);y++)for(int x=Math.Max(0,part.Left);x<Math.Min(part.Right,image.Width);x++){
                var p=image.GetPixel(x,y);
                if(Mint(p))mint++;else if(Coral(p))coral++;
            }
            return (mint,coral);
        }
        try{
            var state=new State{UiLanguage="tr",ReplyLanguage="tr"};Words.Apply(state);
            using var app=new Session(new Store(at),state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true};
            var cards=Session.DemoCards();
            // What only a pointer needs comes in beside the cross and the key. Those two never move away under the hand.
            using(var pop=new Popup(app,null,"GPT  /  ",cards){TestOffscreen=true,TestAnimation=true,Demo=true}){
                pop.Display();pop.TestRest();var bar=pop.Dismiss!;
                Bitmap Bar(){var b=new Bitmap(bar.Width,bar.Height);bar.DrawToBitmap(b,bar.ClientRectangle);return b;}
                int Differs(Bitmap a,Bitmap b,Rectangle r){int n=0;for(int y=r.Top;y<Math.Min(r.Bottom,a.Height);y++)for(int x=r.Left;x<r.Right;x++)if(a.GetPixel(x,y)!=b.GetPixel(x,y))n++;return n;}
                pop.TestPointed=false;Until(()=>bar.TestOpen==0,1500);
                using var rest=Bar();
                pop.TestPointed=true;Until(()=>bar.TestOpen>.2f,1500);
                float between=bar.TestOpen;using var way=Bar();
                Until(()=>bar.TestOpen==1,1500);using var full=Bar();
                rest.Save(Path.Combine(folder,"bar-rest.png"));way.Save(Path.Combine(folder,"bar-way.png"));full.Save(Path.Combine(folder,"bar-full.png"));
                var all=new Rectangle(Point.Empty,rest.Size);
                check(Differs(rest,full,all)>200 && (between>=1 || Differs(rest,way,all)>100 && Differs(way,full,all)>100),"the buttons of the card come in softly "+between);
                check(Differs(rest,full,bar.TestCross)==0,"the cross stands still "+Differs(rest,full,bar.TestCross));
            }
            using(var pop=new Popup(app,null,"GPT  /  ",cards){TestOffscreen=true,TestAnimation=true,Demo=true}){
                pop.Display();pop.TestHold();
                var show=pop.TestShow!;var word=show.Word;
                check(show.Length is >600 and <1400 && pop.ContactMs is >60 and <140,"a verdict arrives in about a second and the sound meets the landing");
                pop.TestBounds(9999);
                using var early=pop.TestAt(40);using var hit=pop.TestAt(PanelShow.Contact+40);using var end=pop.TestAt(show.Length);
                check(Inks(early,word).Mint<Inks(end,word).Mint/4 && Far(hit,end,new(0,word.Top,end.Width,60))>40,"the verdict builds itself up in front of the player");
                using var read=pop.TestAt(420);
                check(Lit(read,word)>Lit(end,word)*.8,"the verdict can be read after less than half a second");
                pop.TestRest();
                using var rest=pop.CaptureLiveComposite();
                Blank(pop,end,rest);
                int step=0;for(int x=60;x<rest.Width-60;x+=7)for(int y=0;y<5;y++){var p=end.GetPixel(x,y);var q=rest.GetPixel(x,y);step=Math.Max(step,Math.Max(Math.Abs(p.R-q.R),Math.Max(Math.Abs(p.G-q.G),Math.Abs(p.B-q.B))));}
                check(step<=6,$"the line around the panel stays as it is when the movement ends {step}");
                check(pop.TestShow==null && Far(end,rest,new(0,0,rest.Width,rest.Height-14))<=3,"the last moment is the finished picture");
                pop.Turn(1);pop.TestHold();
                show=pop.TestShow!;word=Rectangle.Union(word,show.Word);
                bool mixed=false;string told="";
                for(int i=0;i<12;i++)mixed|=Orb.Forged(Orb.Cools,i,12,48,i%2==0,1)!=(1,0,0,1);
                // Metal glows while it is told, so in the orb look there has to be a dark moment between the two words.
                for(float ms=100;ms<240;ms+=8){using var shot=pop.TestAt(ms);int lit=Lit(shot,word with{X=8,Width=shot.Width-16});mixed|=lit>25;if(lit>25)told+=$" {ms}:{lit}";}
                check(!mixed,"two verdicts never share the screen"+told);
                using var turned=pop.TestAt(show.Length);pop.TestRest();using var second=pop.CaptureLiveComposite();Blank(pop,turned,second);
                if(Far(turned,second,new(0,0,second.Width,second.Height-14))>3){turned.Save(Path.Combine(folder,"card-turned.png"));second.Save(Path.Combine(folder,"card-second.png"));}
                check(Far(turned,second,new(0,0,second.Width,second.Height-14))<=3,"a turned card ends on its finished picture");
                pop.Turn(-1);pop.TestHold();pop.TestAt(120).Dispose();pop.Turn(1);pop.TestHold();
                check(pop.TestShow!=null && pop.Number==2,"a second press takes over in the middle of the first");
                pop.TestRest();
                using var folded=pop.CaptureLiveComposite();
                pop.ToggleDetails();pop.TestHold();word=pop.TestShow!.Word;
                bool still=true;
                for(float ms=0;ms<500;ms+=60){pop.TestBounds(ms);using var shot=pop.TestAt(ms);int mid=(shot.Width-folded.Width)/2;using var part=new Bitmap(folded.Width,word.Bottom);using(var g=Graphics.FromImage(part))g.DrawImageUnscaled(shot,-mid,0);
                    var a=Inks(folded,word with{X=0,Width=folded.Width});var b=Inks(part,word with{X=0,Width=folded.Width});still&=Math.Abs(a.Coral-b.Coral)<=a.Coral/12+4;}
                check(still,"the verdict stands still while the details unfold");
            }
            using(var wait=new Popup(app,null,Popup.Pending){TestOffscreen=true,TestAnimation=true}){
                wait.Display();Until(()=>false,320);
                using var pop=new Popup(app,null,"GPT  /  ",cards){TestOffscreen=true,TestAnimation=true,Demo=true};
                pop.GrowFrom(wait);var small=wait.Bounds;byte bright=wait.CurrentOpacity;
                pop.Display();
                check(pop.TestShow!=null && pop.CurrentOpacity>=bright && pop.Height<small.Height+90,"the answer grows out of the waiting panel without going dark");
                check(Until(()=>pop.TestShow==null && !pop.IsMorphing,3000) && pop.Width>=small.Width && pop.Height>small.Height+60,"it arrives at its own size");
                wait.Close();
                // Names of stats that used to end in three dots, three side by side as on the closed card.
                string[] stats=["Base crit","Crit %","Life on kill","Mana on kill","Life on hit","Life/s","Physical Thorns","Item rarity %","Armour applied to Elemental Damage %","Extra Projectile chance %","Attack Critical Damage Bonus","Lightning res","Flammability Magnitude %","Deflection from Evasion %","Mana regen %","Str"];
                var worst=new HashSet<string>();
                foreach(int dpi in new[]{96,144}){
                    using var sheet=new Sheet(dpi,Obsidian.Void,app.Fonts){W=440-2*Odak.Group};
                    foreach(string a in stats)foreach(string b in stats)foreach(string c in stats){
                        if(string.CompareOrdinal(a,b)>=0 || string.CompareOrdinal(b,c)>=0)continue;
                        foreach(string cut in sheet.TestColumns([..new[]{a,b,c}.Select(k=>("+108",ChatDraft.StatName(k).TrimEnd('%',' '),Color.White))]))worst.Add(cut);
                    }
                }
                // Every name beside two usual ones, and the longest names among themselves.
                string[] usual=["Life","Mana","Evasion","Armour","ES","Fire res","Cold res","Chaos res","Dex","Attack %","Move %","Crit %","Added Cold","Spirit"];
                string[] every=[..ChatDraft.DeltaKeys.Concat(stats).Concat(GameLines.StatNames).Concat(["Extra chaos %","Thorns %","Lucky ambush","Life flask %","Mana flask %","Life leech %","Stun threshold","Poison duration reduction %","Maximum Lightning Resistance"]).Distinct()];
                using(var sheet=new Sheet(96,Obsidian.Void,app.Fonts){W=440-2*Odak.Group}){
                    void Try(params string[] keys){foreach(string cut in sheet.TestColumns([..keys.Select(k=>("+108",ChatDraft.StatName(k).TrimEnd('%',' '),Color.White))]))worst.Add(cut);}
                    foreach(string k in every)for(int i=0;i<usual.Length;i++)for(int j=i+1;j<usual.Length;j++)if(k!=usual[i] && k!=usual[j])Try(k,usual[i],usual[j]);
                    check(worst.Count==0,"every name of a stat fits beside two usual ones: "+string.Join(" / ",worst));
                    string[] longest=[..every.OrderByDescending(k=>ChatDraft.StatName(k).Length).Take(24)];
                    for(int i=0;i<longest.Length;i++)for(int j=i+1;j<longest.Length;j++)for(int k=j+1;k<longest.Length;k++)Try(longest[i],longest[j],longest[k]);
                    check(!every.Any(k=>new[]{1,2,3}.Any(step=>Sheet.Brief(ChatDraft.StatName(k),step).Contains(".s"))),"no short name is broken");
                }
                check(worst.Count==0,"no name of a stat ends in three dots on the card: "+string.Join(" / ",worst));
                pop.DismissPanel();check(Until(()=>pop.IsDisposed || !pop.Visible,2000) && Until(()=>!MotionClock.Active,1000),"nothing runs after the panel has gone");
            }
            // Windows shows a window white until it has painted. On a real screen, almost transparent.
            using(var wait=new Popup(app,null,Popup.Pending){TestOffscreen=true,TestGhost=true,TestAnimation=true}){
                wait.Display();Until(()=>false,320);
                using var pop=new Popup(app,null,"GPT  /  ",cards){TestOffscreen=true,TestGhost=true,TestAnimation=true,Demo=true};
                pop.GrowFrom(wait);pop.Display();
                check(!wait.TestBare && !pop.TestBare && pop.CurrentOpacity>2 && pop.Dismiss!.TestPainted,$"the bar of a new card is painted before it can be seen {wait.TestBare} {pop.TestBare} {pop.CurrentOpacity}");
            }
            ActionButton.MotionOverride=false;
            using(var calm=new Popup(app,null,"GPT  /  ",cards){TestOffscreen=true,TestAnimation=true,Demo=true}){
                calm.Display();
                check(calm.TestShow==null && !calm.IsMorphing && calm.ContactMs==0,"without animation effects the panel stands finished at once");
                calm.Turn(1);check(calm.TestShow is not {} show || show.Length<200,"without animation effects a card changes with a short fade at most");
            }
        }finally{ActionButton.MotionOverride=old;if(Directory.Exists(at))Directory.Delete(at,true);}
    }
    // 1.16.0. What the card does well, on the pages: something new is told once, walking around stays quick.
    static void News(string folder,Action<bool,string> check){
        bool? old=ActionButton.MotionOverride;ActionButton.MotionOverride=true;
        string at=Path.Combine(folder,"news-"+Guid.NewGuid().ToString("N"));
        static int Worst(Bitmap a,Bitmap b){
            int worst=0;
            for(int y=0;y<Math.Min(a.Height,b.Height);y+=2)for(int x=0;x<Math.Min(a.Width,b.Width);x++){
                var p=a.GetPixel(x,y);var q=b.GetPixel(x,y);
                worst=Math.Max(worst,Math.Max(Math.Abs(p.R-q.R),Math.Max(Math.Abs(p.G-q.G),Math.Abs(p.B-q.B))));
            }
            return worst;
        }
        static (int Mint,int Coral) Inks(Bitmap image,int top,int bottom){
            int mint=0,coral=0;
            for(int y=top;y<Math.Min(bottom,image.Height);y+=2)for(int x=0;x<image.Width;x+=2){
                var p=image.GetPixel(x,y);
                if(Mint(p))mint++;else if(Coral(p))coral++;
            }
            return (mint,coral);
        }
        try{
            var state=new State{ChatMode=true,ShowOverlay=false,UiLanguage="tr",ReplyLanguage="tr"};Words.Apply(state);
            var p=state.Active;p.Class="Monk";p.Level=48;p.Set="I";p.Plan="Chaos dagger";p.PlanPending=false;
            state.Profiles.Add(new Profile{Name="Vespera",Class="Ranger",Level=62,Set="I",Plan="Lightning Arrow",PlanPending=false});
            p.Record("Boots",Boots("Old Trail",10));
            using var app=new Session(new Store(at),state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true};
            using var home=new Home(app,0){StartPosition=FormStartPosition.Manual,Location=new(-6000,100),ShowInTaskbar=false};
            home.Show();home.Location=new(-6000,100);home.ClientSize=new(928,624);app.Window=home;Until(()=>false,250);
            var stage=home.TestStage;
            bool Rest()=>Until(()=>!stage.IsAnimating && !home.TestDock.Moving,4000);
            LootReply Verdict(string name,bool wear)=>new(name,wear?"TAK":"KORU",wear?"Movement Speed ve Cold Resistance artıyor.":"Fire Resistance açığını büyütüyor.",wear?"+15% Movement Speed, +22% Cold Resistance":"+9 Intelligence",wear?"-12 Life":"-30% Fire Resistance"){Slot="Boots",Candidate=1};
            // Waits until the pictures of a change exist, then stops the time.
            bool Started(){bool made=Until(()=>{using var goal=stage.TestGoal();return goal!=null;},1500);stage.TestHold();return made;}
            void Film(string name){
                float[] moments=[0,60,110,150,200,260,330,420,520,640];
                using var sheet=new Bitmap(5*460,2*270);
                using(var g=Graphics.FromImage(sheet)){
                    g.Clear(Color.FromArgb(46,54,62));g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    for(int i=0;i<moments.Length;i++){using var shot=stage.SampleAt(Math.Min(moments[i],(float)stage.Length))!;g.DrawImage(shot,new Rectangle(i%5*460,i/5*270,456,shot.Height*456/shot.Width));}
                }
                sheet.Save(Path.Combine(folder,"news-"+name+".png"));
            }
            string off="";
            bool Lands(){
                using var end=stage.SampleAt((float)stage.Length)!;using var goal=stage.TestGoal()!;off="";
                // The moving orb is laid down by our own code and the resting one by GDI+, they round a little differently.
                if(Worst(end,goal)<=(5))return true;
                int l=9999,t=9999,r=0,b=0;
                for(int y=0;y<end.Height;y++)for(int x=0;x<end.Width;x++){var p=end.GetPixel(x,y);var q=goal.GetPixel(x,y);if(Math.Abs(p.G-q.G)>3||Math.Abs(p.R-q.R)>3||Math.Abs(p.B-q.B)>3){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);}}
                off=$" ({Worst(end,goal)} at {l},{t}-{r},{b} of {end.Width}x{end.Height}, tells {stage.Tells})";return false;
            }
            void Tell(Home on,LootReply one){app.Replies.Clear();app.Replies.Add(one);app.AnswerText="Test";on.RefreshPage();}
            void Go(){stage.TestResume();Rest();}

            Tell(home,Verdict("Storm Trail",true));
            check(Started() && stage.Tells,"a new verdict is told letter by letter on the page");
            Film("verdict");
            check(stage.Length<(1100),"the page is told in about a second");
            using(var read=stage.SampleAt(430)!)using(var end=stage.SampleAt((float)stage.Length)!)
                check(Inks(read,0,end.Height).Mint>Inks(end,0,end.Height).Mint*.75,"the verdict on the page can be read after less than half a second");
            check(Lands(),"the last moment of the page is the finished page");
            Go();
            home.RefreshPage();check(!stage.IsAnimating,"painting the same verdict again moves nothing");
            home.Go(8,fromKeyboard:false);Rest();home.Go(0,fromKeyboard:false);
            check(Started() && !stage.Tells,"coming back to a verdict does not tell it again");Go();

            Tell(home,Verdict("Ember Step",false));
            check(Started() && stage.Tells,"the next verdict is news again");
            Film("next");
            bool mixed=false;
            // The light that runs over the word later colors the edges of its letters, so the look ends before it.
            for(float ms=0;ms<400;ms+=5){var (gone,seen)=stage.TestShown(ms);mixed|=gone>.04f && seen>.04f;}
            check(!mixed,"two verdicts never share the page"+off);
            // A press in the middle continues from the picture on screen.
            using(var before=stage.SampleAt(180)!){
                Tell(home,Verdict("Storm Trail II",true));
                check(stage.IsAnimating,"news in the middle of news takes over");
                Started();using var first=stage.SampleAt(0)!;
                // The smoke in the orb goes on while the new page is made.
                foreach(var one in new[]{before,first})using(var g=Graphics.FromImage(one))g.FillRectangle(Brushes.Black,stage.TestOrb(0));
                check(Worst(before,first)<=3,"it takes over from the picture on screen");
            }
            Go();

            app.Replies.Clear();app.Replies.AddRange([Verdict("Storm Trail III",true),Verdict("Ember Step II",false)]);home.RefreshPage();Started();Go();
            home.TestStep(1);
            check(Started() && !stage.Tells && stage.Length<520,"the arrows between verdicts stay quick");
            Film("turn");
            mixed=false;for(float ms=0;ms<400;ms+=5){var (gone,seen)=stage.TestShown(ms);mixed|=gone>.06f && seen>.06f;}
            check(!mixed,"the arrows never show two verdicts at once");
            check(Lands(),"a turned page ends on its finished picture");Go();

            home.Go(1,fromKeyboard:false);Rest();home.OpenSlot("Boots");Rest();
            p.Record("Boots",Boots("New Trail",48));home.RefreshPage();
            check(Started() && stage.Tells,"new gear in the open slot turns its numbers");
            check(home.TestDock.Rings,"a ring of light leaves the tile that was recorded");
            Film("gear");check(Lands(),"the numbers stop exactly on the finished ones");Go();
            check(!home.TestDock.Rings && !home.TestDock.Moving,"the ring goes out and the dock rests");
            home.Go(7,fromKeyboard:false);Rest();
            string goal=home.TestDock.Selected;
            foreach(var slot in LiveBuild.SlotsFor(p).Where(x=>x!=goal).ToArray())p.Record(slot,null);
            home.RefreshPage();Rest();goal=home.TestDock.Selected;
            p.Record(goal,Reader.Parse("Item Class: Boots\nRarity: Rare\nGoal Piece\nLeather Boots\n--------\nEvasion Rating: 330\n--------\nItem Level: 48\n--------\n+90 to maximum Life\n30% increased Movement Speed\n+38% to Fire Resistance\n+36% to Cold Resistance"));home.RefreshPage();
            check(home.TestDock.Selected!=goal,"the goal moves on after "+goal);
            check(Started() && stage.Tells,"the next goal is told when it changes");Film("goal");check(Lands(),"the goal ends on its finished picture");Go();
            app.SwitchProfile(1);
            check(!home.TestDock.Rings,"another character is no new record");
            Started();check(!stage.Tells,"another character is no news");Go();
            check(Until(()=>!MotionClock.Active,1500),"nothing runs after the news");

            home.SetCompact(true);Until(()=>false,700);home.Go(0,fromKeyboard:false);Rest();
            Tell(home,Verdict("Compact Trail",true));
            check(Started() && stage.Tells && Lands(),"the compact view tells its news and ends on the finished page"+off);Go();
            using(var large=new Home(app,0){TestDpi=144,StartPosition=FormStartPosition.Manual,Location=new(-6000,100),ShowInTaskbar=false}){
                large.Show();large.Location=new(-6000,100);large.ClientSize=new(1392,936);Until(()=>false,250);
                stage=large.TestStage;Tell(large,Verdict("Ember Large",false));
                check(Started() && stage.Tells && Lands(),"at 150% the news ends on the finished page"+off);Film("large");stage.TestResume();
                Until(()=>!stage.IsAnimating,2000);large.Close();
            }
            stage=home.TestStage;
            ActionButton.MotionOverride=false;
            home.Go(0,fromKeyboard:false);Tell(home,Verdict("Calm Trail",true));
            check(home.TestBody.Painted.Contains("Calm Trail") && !stage.Tells && Until(()=>!stage.IsAnimating,600),"without animation effects news only fades");
            home.Close();
        }catch(Exception e){check(false,"news: "+e);}
        finally{ActionButton.MotionOverride=old;if(Directory.Exists(at))Directory.Delete(at,true);}
    }
    static void Speed(string folder,Action<bool,string> check){
        string at=Path.Combine(folder,"speed-"+Guid.NewGuid().ToString("N"));
        var state=new State{ShowOverlay=false,ChatMode=true,UseApi=true,QuickChecks=false,ReplySound=true,ProviderId="google",BatchCompare=true};
        Words.Apply(state);
        state.Active.Level=state.Active.SheetLevel=48;state.Active.Record("Boots",Reader.Parse(Gear));
        var slow=new Slow();
        using var client=new HttpClient(slow);
        using var app=new Session(new Store(at),state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true};
        app.Capture.PreviewListening();
        app.SaveCredential("google",DecisionModel.Id,"synthetic-test-token",false);app.LoadRoute();app.Simulation=client;
        int none=slow.Bodies.Count;
        app.ToggleAsk();Until(()=>false,300);
        check(none==0 && slow.Bodies.Count==0,"turning on sending makes no request");
        app.Enqueue(Boots("First Trail",40));
        check(Until(()=>slow.Bodies.Count>0,1500),"a decision model gets the first item without the collecting wait");
        app.Enqueue(Boots("Second Trail",50));app.Enqueue(Boots("Third Trail",60));
        int played=Chime.Played;
        app.Enqueue(Boots("Third Trail",60));
        check(Chime.Played==played+1 && app.Backlog==2,"copying a waiting item again sounds and adds nothing");
        slow.Gate.SetResult();
        check(Until(()=>app.Backlog==0 && !app.Asking,8000),"items copied meanwhile are answered next");
        played=Chime.Played;
        app.Enqueue(Boots("First Trail",40));
        check(app.Replies.Count==1 && app.Replies[0].Cached && Chime.Played==played+1,"a saved verdict sounds too");
        app.ToggleAsk();app.SaveCredential("google","gemini-flash-lite-latest","synthetic-test-token",false);app.LoadRoute();
        check(app.AsksFirst,"another model still asks before the first send");
        app.SaveCredential("google",DecisionModel.Id,"synthetic-test-token",false);app.LoadRoute();
        check(app.Swift && !DecisionModel.Is("google","gemini-flash-lite-latest") && !DecisionModel.Is("openai",DecisionModel.Id),"only the decision model skips the wait");
        if(Directory.Exists(at))Directory.Delete(at,true);
    }
}
#endif
