using System.Drawing.Drawing2D;
using System.Media;
namespace Lens;

internal readonly record struct LensCue(int Id,string Text,Color Ink)
{
    // An orb and a headline say the verdict alone. What is missing stands below them.
    int Gap=>Id==17?Text.IndexOf(" · ",StringComparison.Ordinal):-1;
    internal string Word=>Gap>0?Text[..Gap]:Text;
    internal string Missing=>Gap>0?Text[(Gap+3)..]:"";

    // Already worn, already saved or already being judged.
    internal const int Known=14;
    // A skill gem was copied. Only the Obsidian look has this sign and its sound.
    internal const int Skill=27;
    static Color Mint=>Obsidian.Equip;
    static Color Coral=>Obsidian.Sell;
    static Color Ice=>Obsidian.Info;
    // Not worn today, but worth a currency. Warmer than the information blue and calmer than a warning.
    static Color Amber=>Obsidian.Brass;
    internal static LensCue Gear(GearNotice n)=>new(n.Stone!=null?Skill:n.Cue>0?n.Cue:n.IsError?21:n.IsWarning?23:n.IsNoChange?14:n.PreviousName!=null?24:5,
        n.StatusLabel,n.IsError?Coral:n.Plain && n.IsWarning?Amber:Ice);
    internal static LensCue For(LootReply r,Item? item,string gap,string? local=null)
    {
        string T(string tr,string en)=>Words.English?en:tr;
        string label=local??Odak.Action(r,item);
        LensCue Info(int i,string text)=>new(i,text,Ice);
        if(r.Doctor)return Info(20,label);
        if(r.Unreadable)return new(21,T("Yanıtı yeniden kopyala","Copy reply again"),Coral);
        if(item==null && r.Verdict is "SAT" or "PARÇALA" && (r.Archive!=null || r.SavedDisposal!=null))
            return r.SavedDisposal switch {
                "Salvage"=>new(6,T("Salvage et","Salvage"),Coral),
                "Disenchant"=>new(7,T("Disenchant et","Disenchant"),Coral),
                "Sell"=>new(2,T("Sat","Sell"),Coral),
                _=>Info(25,T("Elden çıkar","Dispose of item")) };
        if(local==Words.MissingSlot)return Info(23,label);
        if(local!=null||r.Local)return Info(r.Verdict switch{"LEVEL"=>15,"IDENTIFY"=>16,"MATCH" or "TAKILI"=>14,_=>25},label);
        if(r.ProtectFromSale)return Info(19,T("Satma","Do not sell"));
        if(r.NeedsGear)return Info(23,Words.CopyWornFirst);
        if(r.Worn)return Info(14,T("Zaten takılı","Already equipped"));
        // "Do not equip" alone leaves the player with the item. The next step has its own icon, motion and sound.
        if(r.Out is {} way)return way.Upgrade?new(26,way.Title,Amber):way.Trade?Info(13,way.Title):new(way.Way switch{"SALVAGE"=>6,"DISENCHANT"=>7,_=>2},way.Title,Coral);
        // It won. The icon says keep it, the words say when.
        if(r.Verdict=="SAKLA" && r.Obstacle!=null)return new(8,T("Henüz takma","Do not equip yet"),Amber);
        if(r is {Verdict:"KORU",Waits:true})return new(3,T("Henüz takma","Do not equip yet"),Coral);
        // The other find closes the gap this item has alone.
        if(r is {Verdict:"TAK",With.Later:false})return new(1,Words.EquipTogether,Mint);
        if(gap!=""&&r.Verdict is "TAK" or "GİY" or "KONTROL")return new(17,Odak.Headline(r,gap,item),Coral);
        if(r.Verdict=="VALUE"||r.Verdict is "BUY" or "TEMP"&&string.IsNullOrWhiteSpace(r.Price))
            return Info(13,T("Fiyatı doğrula","Verify price"));
        if(r.Verdict=="KONTROL" && r.Vendor)return new(12,T("Satın alma","Do not buy"),Coral);
        if(r.Verdict=="KONTROL"||Odak.Guarded(r)&&r.Evidence==Evidence.Missing)
            return item?.Unidentified==true?Info(16,T("Eşyayı tanımla","Identify item")):new(3,T("Takma","Do not equip"),Coral);
        if(Odak.Guarded(r))return new(r.Verdict is "BUY" or "TEMP"?18:17,r.Verdict is "BUY" or "TEMP"?T("Henüz satın alma","Do not buy yet"):T("Henüz takma","Do not equip yet"),Coral);
        return r.Verdict switch{
            "TAK" or "GİY"=>new(1,T("Tak","Equip"),Mint),
            "KORU"=>new(3,T("Takma","Do not equip"),Coral),
            "SAT" or "PARÇALA"=>new(item is {Sockets:>0} or {Quality:>0}?6:item?.Rarity is "Rare" or "Unique"||item==null&&r.Verdict=="PARÇALA"?7:2,label,Coral),
            "BUY"=>new(10,label,Mint),"TEMP"=>new(11,label,Mint),"PASS"=>new(12,label,Coral),
            "SAKLA"=>Info(8,T("Sakla","Stash")),
            "GEÇ" or "ATLA"=>new(9,label,Coral),"LEVEL"=>new(15,label,Coral),
            "IDENTIFY"=>Info(16,label),"TAKILI" or "MATCH"=>Info(14,label),
            _=>Info(25,label)};
    }

    public int Lift => Id switch {1=>13,2 or 6 or 7=>4,3 or 12=>5,5 or 24=>8,_=>10};
    // Coordinates in a 32-unit lens. Separate contours keep corners sharp at small sizes.
    static readonly Dictionary<int,PointF[][]> art=new(){
        [1]=[[new(4,16),new(4,22),new(16,29),new(28,22),new(28,16)],[new(16,3),new(16,21)],[new(9,14),new(16,21),new(23,14)]],
        [2]=[[new(16,5),new(11,5),new(4,12),new(4,20),new(11,27),new(16,27)],[new(10,16),new(29,16)],[new(23,10),new(29,16),new(23,22)]],
        [3]=[[new(16,3),new(27,8),new(25,21),new(16,29),new(7,21),new(5,8),new(16,3)],[new(11,15),new(21,15)]],
        [5]=[[new(6,26),new(6,6),new(16,3),new(26,6),new(26,26),new(16,23),new(6,26)],[new(10,14),new(15,19),new(22,11)]],
        [6]=[[new(5,9),new(12,4),new(24,13),new(17,18),new(5,9)],[new(15,17),new(6,27)],[new(21,21),new(26,26)],[new(25,18),new(29,19)]],
        [7]=[[new(13,4),new(4,14),new(13,28),new(10,16),new(15,11),new(13,4)],[new(20,4),new(17,14),new(22,18),new(19,28),new(28,14),new(20,4)]],
        [8]=[[new(4,11),new(16,5),new(28,11),new(16,17),new(4,11)],[new(5,17),new(5,22),new(16,28),new(27,22),new(27,17)],[new(16,17),new(16,23)]],
        [9]=[[new(6,7),new(15,16),new(6,25)],[new(15,7),new(24,16),new(15,25)]],
        [10]=[[new(16,3),new(28,10),new(28,22),new(16,29),new(4,22),new(4,10),new(16,3)],[new(10,16),new(22,16)],[new(16,10),new(16,22)]],
        [11]=[[new(7,4),new(25,4),new(21,12),new(11,20),new(7,28),new(25,28),new(21,20),new(11,12),new(7,4)],[new(13,24),new(19,24)]],
        [12]=[[new(5,12),new(12,5),new(23,5),new(27,17),new(19,26),new(8,26),new(5,12)],[new(4,28),new(28,4)]],
        [13]=[[new(4,5),new(17,5),new(28,16),new(16,28),new(4,16),new(4,5)],[new(9,10),new(11,10)],[new(14,18),new(19,13)]],
        [14]=[[new(12,5),new(6,5),new(6,27),new(12,27)],[new(20,5),new(26,5),new(26,27),new(20,27)],[new(16,10),new(21,16),new(16,22),new(11,16),new(16,10)]],
        [15]=[[new(4,26),new(12,26),new(12,19),new(20,19),new(20,12),new(28,12)],[new(4,6),new(28,6)]],
        [16]=[[new(5,12),new(16,4),new(27,12),new(16,28),new(5,12),new(27,12)],[new(12,12),new(16,28),new(20,12)]],
        [17]=[[new(5,25),new(27,25)],[new(16,19),new(16,4)],[new(10,10),new(16,4),new(22,10)]],
        [18]=[[new(4,12),new(16,4),new(28,12)],[new(4,19),new(16,28),new(28,19)],[new(10,16),new(22,16)]],
        [19]=[[new(12,5),new(5,5),new(5,12)],[new(20,5),new(27,5),new(27,12)],[new(27,20),new(27,27),new(20,27)],[new(12,27),new(5,27),new(5,20)],[new(16,11),new(16,17)],[new(16,22),new(16,22.5f)]],
        [20]=[[new(3,16),new(9,16),new(13,7),new(18,25),new(22,16),new(29,16)]],
        [21]=[[new(5,13),new(5,8),new(16,3),new(27,8),new(27,13)],[new(5,19),new(5,24),new(16,29),new(27,24),new(27,19)],[new(11,11),new(21,21)],[new(21,11),new(11,21)]],
        [23]=[[new(6,27),new(6,6),new(16,3),new(26,6),new(26,27),new(16,23),new(6,27)],[new(11,14),new(21,14)],[new(16,9),new(16,19)]],
        [24]=[[new(4,11),new(26,11),new(20,5)],[new(28,21),new(6,21),new(12,27)]],
        [25]=[[new(5,26),new(5,15)],[new(16,26),new(16,5)],[new(27,26),new(27,10)]],
        [27]=[[new(16,3),new(26,11),new(16,29),new(6,11),new(16,3)],[new(6,11),new(12,13),new(20,13),new(26,11)]],
        [26]=[[new(7,14),new(16,5),new(25,14)],[new(7,22),new(16,13),new(25,22)],[new(9,28),new(23,28)]]};
    // Worth wearing or buying, or a record that was made. Sparks rise from these.
    internal bool Rises => Id is 1 or 5 or 10 or 11 or 24 or 26 or Skill;
    // The item is taken apart.
    internal bool Breaks => Id is 6 or 7;
    // Centered on a point. The caller owns the background.
    internal void Draw(Graphics g,float x,float y,float unit,float p)=>Paint(g,x,y,unit,p,1,0,0,0,0);
    // The icon draws itself and acts out what it says: an item is put on, a blow lands, two halves part, a head shakes.
    // It lands after PanelShow.Contact milliseconds and is at rest after half a second.
    internal const float PerformMs=560;
    internal void Perform(Graphics g,float x,float y,float unit,float ms)
    {
        float t=Math.Clamp(ms/PerformMs,0,1);
        if(t>=1){Draw(g,x,y,unit,1);return;}
        const float hit=PanelShow.Contact;
        float into=Math.Clamp(ms/hit,0,1),after=Math.Max(0,ms-hit),ring=MathF.Exp(-after/85)*(1-t);
        float seen=Math.Min(1,ms/90),size=1,turn=0,dx=0,dy=0,part=0;
        if(Id==1){dy=ms<hit?-19*(1-into*into):3.4f*ring*MathF.Sin(after/30);size=ms<hit?1:1+.13f*ring*MathF.Cos(after/36);}
        else if(Id==6){turn=ms<hit?-52*(1-into*into*into):15*ring*MathF.Cos(after/27);size=1.05f;}
        else if(Id==7){part=ms<hit?1:1-Pop(after/330);dx=ms<hit?1.3f*MathF.Sin(ms/9):0;}
        // The two marks start on the bar and climb off it.
        else if(Id==26){part=1-Pop(ms/430);size=.8f+.2f*Pop(ms/330);}
        else if(Id==2){dx=-20*(1-Pop(ms/420));}
        else if(Id is 3 or 9 or 12 or 17 or 18 or 21){size=.55f+.45f*Pop(ms/330);dx=ms<hit?0:4.6f*ring*MathF.Sin(after/24);}
        else if(Id is 5 or 23 or 24){dy=-15*(1-Pop(ms/420));size=.7f+.3f*Pop(ms/380);}
        else size=.45f+.55f*Pop(ms/400);
        Paint(g,x,y,unit,seen,size,turn,dx,dy,part,Math.Clamp(ms/300,0,1));
    }
    static float Pop(float t)=>t>=1?1:1-MathF.Exp(-5*t)*MathF.Cos(7*t);
    void Paint(Graphics g,float x,float y,float unit,float seen,float size,float turn,float dx,float dy,float part,float drawn=1)
    {
        if(!art.TryGetValue(Id,out var paths)||seen<=0)return;
        var save=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(x+dx*unit,y+dy*unit);
        if(turn!=0)g.RotateTransform(turn);
        g.ScaleTransform(unit*size*.92f,unit*size*.92f);
        g.TranslateTransform(-16,-16);
        using var pen=new Pen(Color.FromArgb((int)(255*Math.Min(1,seen)),Ink),2.15f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
        // Cut metal has corners.
        pen.LineJoin=LineJoin.Miter;pen.StartCap=pen.EndCap=LineCap.Triangle;
        for(int i=0;i<paths.Length;i++){
            var path=drawn>=1?paths[i]:Beginning(paths[i],1-(1-drawn)*(1-drawn));
            if(path.Length<2)continue;
            if(part!=0){var half=g.Save();if(Id==26)g.TranslateTransform(0,(i==0?14:i==1?6:0)*part);else g.TranslateTransform((i==0?4.2f:-4.2f)*part,0);g.DrawLines(pen,path);g.Restore(half);}
            else g.DrawLines(pen,path);
        }
        g.Restore(save);
    }
    static PointF[] Beginning(PointF[] path,float share)
    {
        float all=0;
        for(int i=1;i<path.Length;i++)all+=MathF.Sqrt((path[i].X-path[i-1].X)*(path[i].X-path[i-1].X)+(path[i].Y-path[i-1].Y)*(path[i].Y-path[i-1].Y));
        float left=all*Math.Clamp(share,.02f,1);
        var made=new List<PointF>{path[0]};
        for(int i=1;i<path.Length;i++){
            float ex=path[i].X-path[i-1].X,ey=path[i].Y-path[i-1].Y,leg=MathF.Sqrt(ex*ex+ey*ey);
            if(leg>=left){made.Add(new(path[i-1].X+ex*left/Math.Max(.001f,leg),path[i-1].Y+ey*left/Math.Max(.001f,leg)));break;}
            made.Add(path[i]);left-=leg;
        }
        return [..made];
    }
}
