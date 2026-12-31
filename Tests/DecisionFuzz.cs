using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Lens;

// 1.15.1. Thousands of invented characters and items, rolled from the game's own modifier table, against invented model answers.
// The rules below are written without the application's own guards, so a mistake there cannot hide itself. The seed is fixed.
// dotnet run --project Tests -c Release -- --fuzz 20000 7    runs more of them and counts every broken rule.
static class DecisionFuzz {
    sealed record Line(char Side,string[] Classes,(int Level,string Text)[] Tiers);
    static readonly List<Line> pool=[];
    static readonly string[] Armour=["Helmets","Body Armours","Gloves","Boots","Shields","Foci","Bucklers"],Weapons=["Daggers","Bows","Wands","Staves","Quarterstaves","Spears","One Hand Maces","Two Hand Maces","Sceptres","Crossbows"];
    static void Load(){
        if(pool.Count>0)return;
        using var reader=new StreamReader(typeof(ModTiers).Assembly.GetManifestResourceStream("Affixary.ModTiers.txt")!);
        var lines=reader.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries).Where(l=>l[0]!='#').ToArray();
        var names=lines[0].Split('|');
        foreach(string l in lines.Skip(1)){
            var part=l.Split('|',3);
            pool.Add(new(part[0][0],part[1].Split(',').Select(n=>names[int.Parse(n)]).ToArray(),
                part[2].Split("||").Select(t=>(int.Parse(t[..t.IndexOf(':')]),t[(t.IndexOf(':')+1)..])).ToArray()));
        }
    }
    static string Roll(Random r,string text)=>Regex.Replace(text,@"\(([\d.]+)-([\d.]+)\)",m=>{
        double a=double.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture),b=double.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture);
        return m.Value.Contains('.')?(a+(b-a)*r.NextDouble()).ToString("0.0",CultureInfo.InvariantCulture):r.Next((int)Math.Min(a,b),(int)Math.Max(a,b)+1).ToString(CultureInfo.InvariantCulture);
    });
    static readonly string[] First=["Storm","Grey","Red","Hollow","Dusk","Raven","Ash","Frost","Vile","Bright"],Last=["Trail","Grip","Loop","Brow","Ward","Song","Knot","Cord","Fang","Reach"];
    // How often each situation came up. A rule that never had a chance to break proves nothing.
    internal static readonly Dictionary<string,int> Met=new();
    static void Meet(string what,bool now=true){if(now)Met[what]=Met.GetValueOrDefault(what)+1;}
    static int serial;
    // Text as the game copies it.
    static string Make(Random r,string cls,int level,string? rarity=null){
        rarity??=r.Next(10) switch{<1=>"Normal",<4=>"Magic",<9=>"Rare",_=>"Unique"};
        var b=new StringBuilder($"Item Class: {cls}\nRarity: {rarity}\n{First[r.Next(First.Length)]} {Last[r.Next(Last.Length)]} {(char)('A'+serial++%26)}\n");
        if(rarity is "Rare" or "Unique")b.Append("Test Base\n");
        b.Append("--------\n");
        if(r.Next(6)==0 && cls is not ("Rings" or "Amulets" or "Belts"))b.Append($"Quality: +{r.Next(1,21)}% (augmented)\n");
        string attr=r.Next(3) switch{0=>"Str",1=>"Dex",_=>"Int"};
        if(Armour.Contains(cls))b.Append(attr=="Str"?$"Armour: {r.Next(10,level*8+20)}\n":attr=="Dex"?$"Evasion Rating: {r.Next(10,level*8+20)}\n":$"Energy Shield: {r.Next(5,level*3+10)}\n");
        if(cls is "Shields" or "Bucklers")b.Append($"Block chance: {r.Next(20,31)}%\n");
        if(cls is "Belts")b.Append($"Charm Slots: {1+serial%3}\n");
        if(cls is "Sceptres")b.Append("Spirit: 100\n");
        else if(Weapons.Contains(cls) && cls is not ("Wands" or "Staves")){
            int low=r.Next(4,level*2+8);
            b.Append($"Physical Damage: {low}-{low*2}\n");
            if(r.Next(3)==0)b.Append($"{(r.Next(2)==0?"Lightning":"Cold")} Damage: 1-{r.Next(4,level*3+8)}\n");
            b.Append($"Critical Hit Chance: {r.Next(5,16)}.00%\nAttacks per Second: 1.{r.Next(10,80)}\n");
        }
        int need=r.Next(3)==0?0:Math.Max(1,level-r.Next(0,12)+(r.Next(8)==0?14:0));
        if(b[^2]!='-')b.Append("--------\n");
        if(need>0){
            b.Append($"Requires: Level {Math.Min(100,need)}");
            if(cls is not ("Rings" or "Amulets" or "Belts") && r.Next(4)>0)b.Append($", {r.Next(10,level*2+20)} {attr}");
            b.Append("\n--------\n");
        }
        if(r.Next(9)==0 && (Armour.Contains(cls)||Weapons.Contains(cls)))b.Append("Sockets: S"+(r.Next(2)==0?" S":"")+"\n--------\n");
        int ilvl=Math.Clamp(level+r.Next(-6,7),1,84);
        b.Append($"Item Level: {ilvl}\n--------\n");
        if(cls=="Rings" && r.Next(2)==0)b.Append(new[]{"+24% to Lightning Resistance (implicit)","+28% to Cold Resistance (implicit)","+9% to all Elemental Resistances (implicit)","Adds 1 to 4 Physical Damage to Attacks (implicit)"}[r.Next(4)]+"\n--------\n");
        if(rarity!="Normal" && r.Next(60)==0)return (b+"Unidentified").Trim();
        int most=rarity=="Magic"?1:rarity=="Unique"?2:3;
        int count=0;
        foreach(char side in "ps"){
            var fit=pool.Where(l=>l.Side==side && l.Classes.Contains(cls) && l.Tiers.Any(t=>t.Level<=ilvl)).OrderBy(_=>r.Next()).Take(rarity=="Normal"?0:r.Next(rarity=="Magic"?0:1,most+1));
            foreach(var l in fit){
                var open=l.Tiers.Where(t=>t.Level<=ilvl).ToArray();
                foreach(string s in open[r.Next(open.Length)].Text.Split(" / "))b.Append(Roll(r,s)).Append('\n');
                count++;
            }
        }
        if(rarity=="Magic" && count==0)b.Append("+7 to Strength\n");
        if(rarity=="Unique")b.Append(r.Next(2)==0?"+100 to Spirit\n":"").Append(cls=="Body Armours" && r.Next(3)==0?"You have no Spirit\n":"").Append("Gain no inherent bonus from Intelligence\n");
        if(r.Next(25)==0)b.Append("--------\nCorrupted\n");
        return b.ToString().Trim();
    }
    static readonly string[] Slot=["Helmet","Body","Gloves","Boots","Belt","Amulet","Ring L","Ring R"];
    static string Class(string slot,Random r)=>slot switch{"Helmet"=>"Helmets","Body"=>"Body Armours","Gloves"=>"Gloves","Boots"=>"Boots","Belt"=>"Belts","Amulet"=>"Amulets",_=>"Rings"};
    static Profile Hero(Random r){
        string[] classes=["Warrior","Ranger","Huntress","Witch","Sorceress","Mercenary","Duelist","Monk","Shadow","Druid","Unknown"];
        int plan=r.Next(Profile.Plans.Length);
        var p=new Profile{Name="SECRETHERO",Class=classes[r.Next(classes.Length)],Ascendancy="",Plan=Profile.Plans[plan],Level=r.Next(20)==0?0:r.Next(3,97)};
        int level=Math.Max(p.Level,20);
        foreach(string slot in Slot)if(r.Next(25)>0)p.Record(slot,Reader.Parse(Make(r,Class(slot,r),level,r.Next(12)==0?"Unique":r.Next(4)==0?"Magic":"Rare")));
        string main=plan switch{0=>"Daggers",1=>"Bows",2=>new[]{"Quarterstaves","Spears","One Hand Maces","Two Hand Maces"}[r.Next(4)],3=>r.Next(2)==0?"Wands":"Staves",_=>r.Next(2)==0?"Sceptres":"Wands"};
        p.Record("Main I",Reader.Parse(Make(r,main,level,"Rare")));
        if(plan==0)p.Record("Off I",Reader.Parse(Make(r,r.Next(2)==0?"Daggers":"Shields",level,"Rare")));
        else if(main is "Wands" or "Sceptres" or "One Hand Maces" or "Spears" && r.Next(2)==0)p.Record("Off I",Reader.Parse(Make(r,main=="Wands"?"Foci":"Shields",level,"Rare")));
        // A record left over from before the two handed weapon.
        else if(r.Next(4)==0)p.Record("Off I",Reader.Parse(Make(r,plan==3?"Foci":"Shields",level,"Rare")));
        // Totals of a character who can wear what it wears.
        var worn=LiveBuild.SlotsFor(p).Select(p.At).OfType<Item>().ToArray();
        p.Totals.Clear();
        foreach(string k in Item.Attr){
            int need=worn.Select(i=>i.Needs.TryGetValue(k,out int n)?n+(int)i[k]:0).DefaultIfEmpty(0).Max();
            if(r.Next(15)>0)p.Totals[k]=Math.Max(need,(int)worn.Sum(i=>i[k])+7)+(r.Next(3)==0?r.Next(0,8):r.Next(0,90));
        }
        foreach(string k in Item.Res)if(r.Next(15)>0)p.Totals[k]=(int)worn.Sum(i=>i[k])+r.Next(-40,30);
        p.Totals["Life"]=Math.Max(60,level*r.Next(14,34));if(r.Next(2)==0)p.Totals["Spirit"]=r.Next(0,160)+(int)worn.Sum(i=>i["Spirit"]);
        p.SheetLevel=p.EffectiveLevel;p.SheetAt=DateTimeOffset.UtcNow;p.SheetDerived=r.Next(6)==0;
        if(r.Next(12)==0){p.Totals.Clear();p.SheetAt=null;}
        if(r.Next(3)==0)p.Skills.Add(new Gem(new[]{"Herald of Ice","Wind Dancer","Archmage"}[r.Next(3)],r.Next(1,20)));
        if(r.Next(4)==0 && p.Totals.TryGetValue("Dex",out int dex))p.Skills.Add(new Gem("Test Strike",5,false,$"{Math.Max(1,dex-r.Next(0,30))} Dex"));
        return p;
    }
    static double Chance(Random r)=>Math.Round(r.Next(3) switch{0=>r.NextDouble(),1=>.5+.5*r.NextDouble(),_=>.45+.1*r.NextDouble()},3);
    static readonly string[] Loot=["EQUIP","STASH","KEEP","SELL","CHECK"],Shop=["BUY","TEMP","VALUE","PASS","CHECK"];
    static object Odds(Random r,string[] options){
        var w=options.Select(_=>Math.Pow(r.NextDouble(),3)).ToArray();double sum=w.Sum();
        var odds=options.Select((o,i)=>(o,v:Math.Round(w[i]/sum,4))).ToDictionary(x=>x.o,x=>x.v);
        return new{choice=odds.MaxBy(x=>x.Value).Key,probabilities=odds};
    }
    static string Answer(Random r,Profile p,Item[] items,out string[] slots){
        var body=new Dictionary<string,object>();slots=new string[items.Length];
        for(int i=0;i<items.Length;i++){
            string tag=items.Length==1?"":"_"+(i+1);
            body["decision"+tag]=Odds(r,items[i].Vendor?Shop:Loot);
            var open=Slots.For(items[i].Kind).Where(s=>Slots.Shared(s)||Slots.Set(s)==p.Set).ToArray();
            slots[i]=open[r.Next(open.Length)];
            if(open.Length>1){double sure=.5+.5*r.NextDouble();string s=slots[i];body["slot"+tag]=new{choice=s.Replace(' ','_'),probabilities=open.ToDictionary(x=>x.Replace(' ','_'),x=>x==s?sure:1-sure)};}
            if(r.Next(3)>0)body["worth"+tag]=Odds(r,["TRADE","SCRAP"]);
        }
        return JsonSerializer.Serialize(body);
    }
    // The independent judge: what the player would really have after the swaps.
    static string? Breaks(Profile p,Dictionary<string,Item> swaps,bool heavy=false){
        // Staves, crossbows and quarterstaves need both hands. A bow leaves only room for a quiver.
        var hand=swaps.GetValueOrDefault("Main "+p.Set)??p.At("Main "+p.Set);string offhand="Off "+p.Set;
        var second=swaps.GetValueOrDefault(offhand)??p.At(offhand);
        bool falls=hand!=null && second!=null && (hand.Kind is "Staff" or "Quarterstaff" or "Crossbow" || hand.Kind=="Bow"!=(second.Kind=="Quiver") || hand.Kind=="Great mace" && p.At("Main "+p.Set)!.Kind!="Great mace");
        if(falls && swaps.ContainsKey("Main "+p.Set) && p.At("Main "+p.Set) is {} held && (held.Kind is "Staff" or "Quarterstaff" or "Crossbow" || held.Kind=="Bow"!=(second!.Kind=="Quiver")) && !swaps.ContainsKey(offhand))falls=false;
        if(falls && swaps.ContainsKey(offhand))return "no free hand";
        // These two need a weapon to fight with, and a wand, a staff, a sceptre or what an off hand holds is none. Known without any total.
        static bool Fights(Item? i)=>i!=null && i.Kind is not ("Wand" or "Staff" or "Sceptre" or "Shield" or "Buckler" or "Focus" or "Quiver");
        Item? Held(string s)=>p.Sources.GetValueOrDefault(s)==AutoGear.Drop?null:p.At(s);
        if(swaps.Keys.Any(s=>s.Contains(" I",StringComparison.Ordinal)) && p.Skills.FirstOrDefault(g=>g.Name is "Herald of Ice" or "Wind Dancer") is Gem buff && (Fights(Held("Main "+p.Set)) || Fights(Held(offhand))) &&
            !Fights(hand) && !(Fights(second) && !falls) && !Slots.All.Where(s=>!Slots.Shared(s) && Slots.Set(s)!=p.Set).Any(s=>Fights(Held(s))))return buff.Name+" has no weapon to work with";
        // Without Spirit no buff stays on. One that could not be on before is no loss.
        static bool Empty(Item? i)=>i!=null && i.Raw.Split('\n').Any(l=>l.Trim()=="You have no Spirit");
        if(Empty(swaps.GetValueOrDefault("Body")) && Held("Body") is {Unidentified:false} vest && !Empty(vest) && p.Skills.FirstOrDefault(g=>g.Name is "Herald of Ice" or "Wind Dancer" or "Archmage") is Gem aura &&
            (!p.Totals.TryGetValue("Spirit",out int spirit) || spirit>=(aura.Name=="Archmage"?100:30)))return aura.Name+" has no Spirit";
        // Attributes carried over a swap are counted. Without a sheet, or with a guessed item, nothing is known.
        if(p.SheetAt==null || p.EffectiveLevel<p.SheetLevel || p.EffectiveLevel-p.SheetLevel>5 || LiveBuild.SlotsFor(p).Any(s=>p.Sources.GetValueOrDefault(s)==AutoGear.Drop))return null;
        double Lost(string k)=>falls && swaps.ContainsKey("Main "+p.Set)?p.At(offhand)?[k]??0:0;
        var after=LiveBuild.SlotsFor(p).Where(s=>!falls || s!=offhand || !swaps.ContainsKey("Main "+p.Set)).Select(s=>swaps.GetValueOrDefault(s)??p.At(s)).OfType<Item>().ToArray();
        foreach(string k in Item.Attr){
            if(!p.Totals.TryGetValue(k,out int total))continue;
            double now=total-Lost(k)+swaps.Sum(x=>x.Value[k]-(p.At(x.Key)?[k]??0));
            var before=LiveBuild.SlotsFor(p).Select(p.At).OfType<Item>();
            foreach(var i in after)if(i.Needs.TryGetValue(k,out int n) && now-i[k]<n && !(before.Any(b=>b.Raw==i.Raw) && total-i[k]<n))return $"{i.Name} needs {n} {k}, {now-i[k]} left";
            foreach(var g in p.Skills)if(g.Required(k)>now && g.Required(k)<=total)return $"{g.Name} needs {g.Required(k)} {k}, {now} left";
        }
        if(p.Estimated)return null;
        foreach(string k in Item.Res){
            if(!p.Totals.TryGetValue(k,out int total))continue;
            double now=total-Lost(k)+swaps.Sum(x=>x.Value[k]-(p.At(x.Key)?[k]??0));
            if(heavy && total<p.Cap && 100-now>=1.25*(100-total))return $"{k} drops far, {total} to {now}";
            // User decision, 26 December 2026: one item may take a Resistance below the cap when the character lasts longer with it.
            // Counted here with products of what gets through, on its own and without asking the application.
            if(total>=p.Cap && now<p.Cap && !heavy && Item.Res.All(p.Totals.ContainsKey) && p.Totals.GetValueOrDefault("Life")>0){
                double Gain(string x)=>swaps.Sum(y=>y.Value[x]-(p.At(y.Key)?[x]??0))-Lost(x);
                double Through(string x,bool then)=>100-Math.Min(p.Cap,p.Totals[x]+(then?Gain(x):0));
                double had=p.Totals["Life"]+p.Totals.GetValueOrDefault("ES"),has=had+Gain("Life")+Gain("ES");
                double before=1,later=1;foreach(string x in Item.Res){before*=Through(x,false);later*=Through(x,true);}
                bool hole=Item.Res[..3].Max(x=>Through(x,true))>=1.25*Item.Res[..3].Max(x=>Through(x,false));
                if(has>0 && !hole && Math.Pow(has/had,4)*before>=later*(1-1e-9))continue;
            }
            if(total>=p.Cap && now<p.Cap)return $"{k} falls below the cap, {total} to {now}";
        }
        return null;
    }
    static readonly Regex Turkish=new("[çğıöşüİĞŞÇÖÜ]"),English=new(@"\b(needs|you|the|with|without|left|would|and|does not|instead|reserves?|fits)\b");
    static string? Ugly(string text,bool en){
        if(text=="")return null;
        string bare=Regex.Replace(text,@"\b("+string.Join("|",First)+") ("+string.Join("|",Last)+@") [A-Z]\b","X");
        if(text.Contains("  ") && !text.Contains(" · "))return "double space";
        if(text.Contains("..") || text.Contains(" .") || text.Contains(",,") || text.Contains("NaN") || text.Contains('{') || text.Contains("--") || text.Contains("  ."))return "broken punctuation";
        if(Regex.IsMatch(text,@"\d[.,]\d{3,}"))return "too many digits";
        if(en && Turkish.IsMatch(bare))return "Turkish in English";
        if(!en && English.IsMatch(bare))return "English in Turkish";
        if(char.IsLower(text[0]))return "starts small";
        if(!text.EndsWith('.') && !text.EndsWith('%') && text.Contains(' ') && text.Length>40)return "no full stop";
        return null;
    }
    static readonly string[] Provider=["EQUIP","KEEP","STASH","SELL","CHECK"],Market=["BUY","TEMP","PASS","VALUE","CHECK"];
    // Everything around the verdict: written answers of other models, the local score, the vendor search and the explanation.
    static void More(Random r,Profile p,State s,Item[] items,LootReply[] rows,Action<string,string> bad){
        bool en=s.ReplyLanguage=="en";
        var other=new State{UseApi=true,ProviderId="openai",ReplyLanguage=s.ReplyLanguage,UiLanguage=s.UiLanguage};
        var request=new UniversalRequest(p,other,"any",items);
        var said=items.Select((i,n)=>{
            var open=Slots.For(i.Kind).Where(x=>Slots.Shared(x)||Slots.Set(x)==p.Set).ToArray();
            return new{n=n+1,name=i.Name,slot=open[r.Next(open.Length)],decision=(i.Vendor?Market:Provider)[r.Next(5)],reason=en?"Better for the build.":"Build için daha iyi.",gains="-",losses="-",conditions="-"};}).ToArray();
        foreach(var row in request.Read(p,other,"any",JsonSerializer.Serialize(new{id=request.Id,items=said}))){
            var item=items[row.Candidate-1];string slot=said[row.Candidate-1].slot;
            Meet("written "+row.Verdict);
            if(row.Verdict is not ("TAK" or "BUY" or "TEMP" or "VALUE"))continue;
            if(Breaks(p,new(){[slot]=item}) is string harm)bad("a written answer breaks the character",$"{row.Verdict} {slot} {harm}\n  NEW {item.Raw.Replace("\n"," | ")}\n  OLD {p.At(slot)?.Raw.Replace("\n"," | ")}");
            if(p.EffectiveLevel>0 && item.Level>p.EffectiveLevel)bad("a written answer ignores the level",item.Raw);
        }
        foreach(var item in items){
            foreach(var x in Compare.All(p,item)){
                if(double.IsNaN(x.Fit) || x.Build.Low>x.Build.High+1e-6)bad("the local score is no number",item.Raw);
                if(x.Current is not Item old || Slots.Set(x.Slot)!=p.Set && !Slots.Shared(x.Slot))continue;
                int line=Dominance.Of(item,old);
                string pair=$"{x.Slot} {x.Verdict} gap {x.Gap}\n  NEW {item.Raw.Replace("\n"," | ")}\n  OLD {old.Raw.Replace("\n"," | ")}";
                if(line<0 && x.Gap>.01)bad("no better line, but a higher score",pair);
                if(line>0 && x.Gap<-.01)bad("no worse line, but a lower score",pair);
                if(Dominance.Of(old,item)*line>0 && !Dominance.Same(item,old))bad("both are better than the other",pair);
                // One more useful line never lowers the score.
                if(item.Rarity!="Unique" && !item.Unidentified && !item.Weapon){
                    foreach(string add in new[]{"+30 to maximum Life","+20% to Fire Resistance","+25 to Spirit"}){
                        var more=Reader.Parse(item.Raw+"\n"+add);more.Vendor=item.Vendor;
                        if(Compare.All(p,more).First(y=>y.Slot==x.Slot).Fit<x.Fit-.01)bad("a useful line lowers the score",add+" "+pair);
                    }
                }
                // More Life, Strength, Energy Shield and Resistance never shorten a life, and less never prolongs it.
                var hits=Endurance.For(p,item,x.Slot);Meet("biggest hit",hits.Length>0);
                if(hits.Length>0 && p.At(x.Slot) is Item off && HandSwap.Falls(p,item,x.Slot)==null){
                    string[] counts=["Life","Life %","Str","ES","ES %"];
                    foreach(var h in hits){
                        var keys=counts.Append(h.Key).ToArray();
                        if(!double.IsFinite(h.After) || h.After<0 || h.Before<=0)bad("an impossible hit",pair);
                        if(keys.All(k=>item[k]>=off[k]) && h.After<h.Before-.01)bad("more defence, a smaller hit",h+" "+pair);
                        if(keys.All(k=>item[k]<=off[k]) && !item.Stats.Keys.Any(k=>k.StartsWith("Maximum ")) && h.After>h.Before+.01)bad("less defence, a bigger hit",h+" "+pair);
                    }
                }
                foreach(var t in SwapTotal.For(p,item,x.Slot))if(t.Before==t.After)bad("an empty Resistance change",pair);
            }
        }
        if(VendorSearch.For(p,BuildHealth.Analyze(p)) is {} search && search.Text.Length>50)bad("the vendor search is too long",search.Text);
        foreach(var row in rows.Where(x=>x.Verdict!="KONTROL")){
            string ask=DecisionModel.ExplainPrompt(p,items[row.Candidate-1],row,s.ReplyLanguage);
            if(ask.Length>20000 || ask.Contains("  ,") || ask.Contains(", ,"))bad("a broken explanation request",ask);
        }
    }
    // Several finds at once. The judge adds up both swaps by itself and never asks the application whether they fit.
    static void Pairs(Random r,Profile p,State s,Action<string,string> bad){
        int level=Math.Max(20,p.Level);
        var finds=Enumerable.Range(0,7).Select(_=>{var slot=Slot[r.Next(Slot.Length)];return Reader.Parse(Make(r,Class(slot,r),level,r.Next(8)==0?"Magic":"Rare"));}).DistinctBy(i=>i.Raw).ToArray();
        var item=r.Next(6)==0?Reader.Parse(Make(r,Weapons[r.Next(Weapons.Length)],level,"Rare")):finds[0];
        var others=finds.Where(i=>i.Raw!=item.Raw).ToArray();
        // An answer about an item that is worse in every line cannot be a yes, the application sees to that itself.
        var likes=others.ToDictionary(i=>i.Raw,i=>Dominance.Of(i,p.At(Slots.For(i.Kind).First(x=>Slots.Shared(x))))<0?0:r.Next(3));
        LootReply? Known(Item i){
            var slot=Slots.For(i.Kind).First(x=>Slots.Shared(x));
            return likes[i.Raw] switch{0=>null,1=>new(i.Name,"KORU","","-","-"){Certainty=.7,Slot=slot,Candidate=1,LocalGuard=r.Next(2)==0?"held":null},_=>new(i.Name,"TAK","","-","-"){Certainty=.7,Slot=slot,Candidate=1}};
        }
        string text=Answer(r,p,[item],out _),before=JsonSerializer.Serialize(p);
        var request=new UniversalRequest(p,s,DecisionModel.Id,[item]){Pairs=new()};
        int sent=0;
        Pairing.Join(request,p,s,DecisionModel.Id,text,others,Known,body=>{
            sent++;double yes=r.Next(4)==0?Chance(r):sent%2==1?.85:.15;
            using var q=JsonDocument.Parse(body);
            string at=q.RootElement.GetProperty("questions").TryGetProperty("slot",out var open)?open.GetProperty("criteria").EnumerateObject().ElementAt(r.Next(2)).Name:"none";
            return Task.FromResult(new TransportResult(r.Next(20)==0?ApiError.Timeout:ApiError.None,PairingTests.Says(yes,at)));},()=>true).GetAwaiter().GetResult();
        if(sent>4)bad("too many questions for one item",sent.ToString());
        if(before!=JsonSerializer.Serialize(p))bad("trying a pair changed the character","");
        if(request.Read(p,s,DecisionModel.Id,text) is not [var row])return;
        Meet("pair asked",sent>0);
        if(row.With is not {} with)return;
        var other=others.Single(i=>i.Raw==with.Raw);
        string info=$"{row.Verdict} {row.Slot} with {with.Slot} later {with.Later} sent {sent}\n  {p.Class} {p.Plan} level {p.Level} estimated {p.Estimated} totals {string.Join(" ",p.Totals.Select(x=>x.Key+"="+x.Value))}\n  A {item.Raw.Replace("\n"," | ")}\n  B {other.Raw.Replace("\n"," | ")}\n  a {p.At(row.Slot)?.Raw.Replace("\n"," | ")}\n  b {p.At(with.Slot)?.Raw.Replace("\n"," | ")}";
        Meet(with.Later?"another one fits after this":"worn together");Meet("worn together, four questions",!with.Later && sent==4);Meet("worn together, none asked",!with.Later && sent==0);
        if(row.Verdict!="TAK" || row.LocalGuard!=null || row.Out!=null)bad("a pair without a plain yes",info);
        if(row.Slot==with.Slot || !Slots.For(item.Kind).Contains(row.Slot) || !Slots.For(other.Kind).Contains(with.Slot))bad("a pair in the wrong slots",info);
        if(p.EffectiveLevel>0 && (item.Level>p.EffectiveLevel || other.Level>p.EffectiveLevel))bad("a pair above the level",info);
        var swaps=new Dictionary<string,Item>{[row.Slot]=item,[with.Slot]=other};
        // The judge reads an estimated sheet like a confirmed one here, because a pair is a promise.
        var firm=JsonSerializer.Deserialize<Profile>(before)!;firm.SheetDerived=false;firm.SheetLevel=firm.EffectiveLevel;firm.SheetAt=DateTimeOffset.UtcNow;
        if(Breaks(firm,swaps,true) is string harm)bad("a pair breaks the character",harm+" "+info);
        if(!with.Later && Breaks(firm,new(){[row.Slot]=item},true)==null && Item.Res.All(k=>item[k]>=p.At(row.Slot)![k]) && item.Needs.Count==0 && Item.Attr.All(k=>item[k]>=p.At(row.Slot)![k]) && !item.Weapon)bad("a second item without a reason",info);
        foreach(string t in new[]{row.Reason,Words.FitsAfter(with.Name,with.Slot)})if(Ugly(t,s.ReplyLanguage=="en") is string ugly)bad("text: "+ugly,t+" "+info);
        if(JsonSerializer.Deserialize<LootReply>(JsonSerializer.Serialize(row))!=row)bad("a saved pair differs",info);
        foreach(var h in Endurance.For(p,item,row.Slot,with))if(!double.IsFinite(h.After) || h.After<=0 || h.Before<=0)bad("an impossible hit of a pair",info);
        if(!with.Later)foreach(var t in SwapTotal.For(p,item,row.Slot,with))
            if(t.After!=p.Totals[t.Key]+(int)(swaps.Sum(x=>x.Value[t.Key]-p.At(x.Key)![t.Key])-(HandSwap.Falls(p,item,row.Slot)?[t.Key]??0)))bad("a wrong sum for two items",t+" "+info);
        // The player puts one on, copies the other again and must not read the opposite.
        foreach(bool turn in new[]{false,true}){
            if(turn && (with.Later || sent!=4))continue;
            var (a,at,b,bt)=turn?(other,with.Slot,item,row.Slot):with.Later?(other,with.Slot,item,row.Slot):(item,row.Slot,other,with.Slot);
            var q=JsonSerializer.Deserialize<Profile>(before)!;q.Sync(bt,b,false);
            // Only a verdict the model gave for that situation is a promise, a guard must not appear in any case.
            var ask=new UniversalRequest(q,s,DecisionModel.Id,[a]){Pairs=request.Pairs};
            var later=ask.Read(q,s,DecisionModel.Id,PairingTests.Says(request.Pairs!.Find(PairMemory.Key(q,a,q.At(at)!,at))!=null?.1:.9,at)).Single();
            Meet("the promise was kept");
            if(later.Slot==at && (later.Verdict!="TAK" || later.LocalGuard!=null))bad("the second item is refused after the first is worn",$"turn {turn} {later} {info}");
        }
    }
    // The totals a card asks for, read from its words. any: only whether it still speaks of a missing Attribute.
    static Dictionary<string,int> Goals(string text,Profile p,bool any=false){
        var goals=new Dictionary<string,int>();string Key(string name)=>name[..3];
        void Put(string name,int value){if(any || p.Totals.ContainsKey(Key(name)))goals[Key(name)]=Math.Max(value,goals.GetValueOrDefault(Key(name)));}
        const string Stat="(Strength|Dexterity|Intelligence)";
        if(Regex.IsMatch(text,@"does not work either|için de uygun değil|Worn together|Birlikte takılınca|Level \d+(?: and | ve |,| gerek)"))return goals;
        foreach(Match m in Regex.Matches(text,"once your "+Stat+@" is (\d+)"))Put(m.Groups[1].Value,int.Parse(m.Groups[2].Value));
        foreach(Match m in Regex.Matches(text,Stat+@" değerin (\d+) olunca tak"))Put(m.Groups[1].Value,int.Parse(m.Groups[2].Value));
        // "Get 17 Strength and 5 Dexterity elsewhere first."
        if(Regex.Match(text,@"(?:Get |Önce başka yerden )([^.]*)") is {Success:true} get)
            foreach(Match m in Regex.Matches(get.Groups[1].Value,@"(\d+) "+Stat))Put(m.Groups[2].Value,p.Totals.GetValueOrDefault(Key(m.Groups[2].Value))+int.Parse(m.Groups[1].Value));
        if(goals.Count>0 || !Regex.IsMatch(text,"until then|zamana kadar|far off|daha çok var"))return goals;
        var needs=Regex.Matches(text.Split('.')[0],@"(\d+) "+Stat);
        if(needs.Count>1)foreach(Match m in needs)Put(m.Groups[2].Value,int.Parse(m.Groups[1].Value));
        else if(needs.Count==1 && Regex.Match(text,@"you have (\d+)|(\d+) would be left|(\d+) kalıyor|sende (\d+) var") is {Success:true} have)
            Put(needs[0].Groups[2].Value,p.Totals.GetValueOrDefault(Key(needs[0].Groups[2].Value))+int.Parse(needs[0].Groups[1].Value)-int.Parse(have.Groups.Values.Skip(1).First(g=>g.Success).Value));
        return goals;
    }
    internal static Dictionary<string,int> Run(int count,int seed,Action<string,string>? broken=null){
        Load();
        var seen=new Dictionary<string,int>();
        for(int n=0;n<count;n++){
            var r=new Random(seed*1000003+n);serial=n;
            bool en=n%2==0;
            var s=new State{UseApi=true,ProviderId="google",ReplyLanguage=en?"en":"tr",UiLanguage=en?"en":"tr"};Words.Apply(s);
            Profile p;Item[] items;string trace="";
            void Bad(string rule,string detail){
                seen[rule]=seen.GetValueOrDefault(rule)+1;
                broken?.Invoke(rule,$"case {n} {detail}{trace}");
            }
            try{p=Hero(r);
                int size=r.Next(4)==0?r.Next(2,5):1;bool shop=r.Next(5)==0;int level=Math.Max(20,p.Level);
                var kinds=LiveBuild.SlotsFor(p).Select(p.At).OfType<Item>().Select(i=>i.Raw[12..].Split('\n')[0]).Append("Rings").ToArray();
                items=Enumerable.Range(0,size).Select(_=>{
                    string text=Make(r,r.Next(5)==0?Weapons[r.Next(Weapons.Length)]:r.Next(12)==0?new[]{"Foci","Shields"}[r.Next(2)]:kinds[r.Next(kinds.Length)],level);
                    if(shop && r.Next(4)>0)text+=$"\n--------\nCost: {r.Next(50,4000)} Gold";
                    var i=Reader.Parse(text);i.Vendor=shop;
                    return i;}).DistinctBy(i=>i.Name).ToArray();
            }catch(Exception e){Bad("setup "+e.GetType().Name,e.Message);continue;}
            try{
                string text=Answer(r,p,items,out var slots);
                var request=new UniversalRequest(p,s,DecisionModel.Id,items);
                trace=$"\n  {p.Class} {p.Plan} level {p.Level} estimated {p.Estimated} totals {string.Join(" ",p.Totals.Select(x=>x.Key+"="+x.Value))}\n  answer {text}";
                if(request.Prompt.Contains("SECRETHERO"))Bad("prompt names the character","");
                if(request.Prompt.Length>60000)Bad("prompt is too long",request.Prompt.Length.ToString());
                bool both=items.Length==1 && r.Next(2)==0;
                double back=Chance(r);
                if(both){request.Pairs=new();request.Reverse[0]=back;}
                string before=JsonSerializer.Serialize(p);
                var rows=request.Read(p,s,DecisionModel.Id,text,out _,out string why);
                if(before!=JsonSerializer.Serialize(p))Bad("reading changed the character","");
                if(rows.Length!=items.Length){
                    // Every item is unidentified or has nothing to compare with.
                    if(!(rows.Length==0 && why.StartsWith("reply_conflict_lacking")))Bad("a reply was refused",why);
                    continue;
                }
                var worn=new Dictionary<string,Item>();
                foreach(var row in rows){
                    var item=items[row.Candidate-1];
                    var old=p.At(row.Slot);bool known=old is {Unidentified:false};
                    string info=$"{row.Verdict} {row.Slot} sure {row.Certainty} guard {row.LocalGuard} reason {row.Reason} out {row.Out}\n  NEW {item.Raw.Replace("\n"," | ")}\n  OLD {old?.Raw.Replace("\n"," | ")}";
                    string[] allowed=item.Vendor?["BUY","TEMP","PASS","VALUE","KONTROL"]:["TAK","KORU","SAKLA","KONTROL"];
                    if(!allowed.Contains(row.Verdict))Bad("unknown verdict",info);
                    if(row.Verdict=="KONTROL" && known && !item.Unidentified)Bad("a third answer although both items are known",info);
                    if(row.Verdict!="KONTROL" && (!known || item.Unidentified))Bad("a verdict without both items",info);
                    if(row.Certainty is not (>=0 and <=1))Bad("certainty is no share",info);
                    // Only an item that is worn itself may take the slot from another one. Two swaps that fail together are told as such.
                    foreach(var rival in rows)
                        if(rival!=row && row.LocalGuard==null && rival.Slot==row.Slot && (row.Reason==rival.Name+" fits the same slot better." || row.Reason=="Aynı slot için "+rival.Name+" daha uygun.") &&
                            rival.Verdict is not ("TAK" or "BUY" or "TEMP" or "VALUE") && rows.Count(r=>r.LocalGuard is {Length:>30} told && rival.LocalGuard is {Length:>30} same && told[..30]==same[..30])<2)Bad("lost to an item that stays off itself",info+"\n  RIVAL "+rival);
                    bool take=row.Verdict is "TAK" or "BUY" or "TEMP" or "VALUE";
                    // The other direction: a refusal needs a cause that is really there.
                    if(row.LocalGuard!=null && known && row.Verdict!="KONTROL" && items.Length==1 && !p.Estimated && BuildFit.Matches(p,item) && row.LocalGuard!=Words.MainSkillConflictsWithBuild &&
                        !(p.EffectiveLevel>0 && item.Level>p.EffectiveLevel) && Breaks(p,new(){[row.Slot]=item},true)==null)Bad("refused without a cause",info);
                    if(take && row.LocalGuard!=null)Bad("taken against a guard",info);
                    // What the card tells the player to wait for has to be enough, and not more than needed.
                    if(items.Length==1 && known && !p.Estimated && p.SheetLevel>=p.EffectiveLevel && Goals(row.LocalGuard??row.Reason,p) is {Count:>0} goals){
                        Meet("a value to wait for");Meet("several values to wait for",goals.Count>1);
                        LootReply? At(int less){
                            var q=JsonSerializer.Deserialize<Profile>(before)!;foreach(var (key,value) in goals)q.Totals[key]=value-less;q.SheetDerived=false;
                            var again=new UniversalRequest(q,s,DecisionModel.Id,items);if(both){again.Pairs=new();again.Reverse[0]=back;}
                            return again.Read(q,s,DecisionModel.Id,text,out _,out _) is [var one] && one.Slot==row.Slot?one:null;
                        }

                        if(At(0) is {} then && Goals(then.LocalGuard??then.Reason,p,true).Count>0)Bad("the value on the card is not enough",$"{string.Join(" ",goals)} then {then.LocalGuard??then.Reason} {info}");
                        if(goals.Count==1 && At(1) is {} early && early.Verdict is "TAK" or "BUY" or "TEMP" or "VALUE")Bad("the value on the card is too high",$"{string.Join(" ",goals)} {info}");
                    }
                    Meet(row.Verdict);Meet("guard",row.LocalGuard!=null);Meet("counted",row.Counted);Meet("upgradable",row.Out?.Upgrade==true);Meet("trade",row.Out?.Trade==true);
                    Meet("both hands note",row.Reason==Words.HandFalls(p.At("Off "+p.Set)?.Name??""));Meet("both hands guard",row.LocalGuard?.StartsWith(Words.HandFalls(p.At("Off "+p.Set)?.Name??""))==true);
                    Meet("no free hand",row.LocalGuard!=null && row.LocalGuard==Words.HandIsTaken(p.At("Main "+p.Set)?.Name??"",item.Name));
                    Meet("other slot",row.Reason.EndsWith(Words.ComparedInstead(row.Slot)));Meet("second slot too",row.LocalGuard?.Contains(en?"does not work either":"için de uygun değil")==true);Meet("kept instead of thrown away",row.Reason==Words.NoWorseLine);
                    Meet("no better line",known && Dominance.Of(item,old)<0);Meet("no worse line",known && Dominance.Of(item,old)>0);Meet("unread line",item.Unknown.Count>0);
                    if(row.LocalGuard?.EndsWith(row.Slot+(en?" does not work either.":" için de uygun değil."))==true)Bad("the same slot is refused twice",info);
                    if(take && known){
                        if(!worn.TryAdd(row.Slot,item))Bad("two items for one slot",info);
                        if(Breaks(p,new(){[row.Slot]=item}) is string harm)Bad("a swap breaks the character",harm+" "+info);
                        if(p.EffectiveLevel>0 && item.Level>p.EffectiveLevel)Bad("the level is too low",info);
                        if(!BuildFit.Matches(p,item))Bad("an item of another build is taken",info);
                    }
                    if(row.Verdict=="VALUE" && item.Price!="" || row.Verdict=="BUY" && item.Price=="")Bad("price check does not follow the price",info);
                    if(row.Out!=null && (row.Verdict!="KORU" || row.LocalGuard!=null || item.Vendor || row.Worn))Bad("a disposal for an item that is not simply left",info);
                    if(row.Verdict=="KORU" && row.Out==null && row.LocalGuard==null && !row.Worn && !item.Vendor && row.Reason=="")Bad("left without a next step or a reason",info);
                    if(row.Out is {Upgrade:true} up && (item.Corrupt || item.Rarity is not ("Magic" or "Rare") || UpgradePath.Wanted(p,item,row.Slot).Length<2 || up.Detail==""))Bad("a wrong upgrade",info);
                    if(row.Out is {Upgrade:true} && (row.Certainty>=.8 || !Slots.Shared(row.Slot) && p.At(row.Slot) is Item hand && hand.Kind!=item.Kind &&
                        !(p.Bow && item.Kind=="Bow" || p.Blade && item.Kind=="Dagger")))Bad("currency for something this build does not hold",info);
                    // Strictly better or worse, with every line read on both sides.
                    if(known && !item.Unidentified && item.Unknown.Count+old!.Unknown.Count+item.Grants.Count+old.Grants.Count==0 && item.Rarity!="Unique" && old.Rarity!="Unique" && item.Kind==old.Kind){
                        var keys=item.Stats.Keys.Union(old.Stats.Keys).ToArray();
                        bool less=keys.All(k=>item[k]<=old[k]),more=keys.All(k=>item[k]>=old[k]),same=less&&more;
                        if(less && item.Sockets<=old.Sockets && take)Bad("worse in every line, still taken",info);
                        if(more && !same && !take && row.Verdict is "KORU" or "PASS" && row.LocalGuard==null && item.Sockets>=old.Sockets && row.Out is {Upgrade:false})Bad("better in every line, thrown away",info);
                        // Life helps every build. An item that has more of it and loses nothing is worn unless something named speaks against it.
                        if(more && item["Life"]>old["Life"] && !item.Vendor && !take && row.Verdict=="KORU" && row.LocalGuard==null && !row.Worn && item.Sockets>=old.Sockets &&
                            !row.Reason.Contains(en?"fits the same slot better":"daha uygun"))Bad("better in every line, still left",info);
                        if(same && item.Sockets<=old.Sockets && take)Bad("the same stats, still taken",info);
                        // The card must name what changes.
                        if(!same && row.Gains=="-" && row.Losses=="-")Bad("the card shows no change",string.Join(", ",keys.Where(k=>item[k]!=old[k]))+" "+info);
                        if(keys.FirstOrDefault(k=>k is "Block %" or "Charm slots" or "Life %" or "Item rarity %" or "Mana regen %" or "Life/s" && item[k]!=old[k] && !(row.Gains+row.Losses).Contains(ChatDraft.StatName(k).TrimEnd('%',' ')) && (row.Gains+row.Losses).Count(c=>c==',')<8) is string hidden)Bad("the card hides "+hidden,info);
                    }
                    if(known)foreach(string part in (row.Gains+", "+row.Losses).Split(", ").Where(x=>x!="-" && x!="?"))if(!Regex.IsMatch(part,@"^\d+(\.\d+)?%? \S"))Bad("a change is written oddly",part+" "+info);
                    foreach(string t in new[]{row.Reason,row.LocalGuard??"",SpiritSense.Note(p,item,row.Slot)})if(Ugly(t,en) is string ugly)Bad("text: "+ugly,t+" "+info);
                    if(JsonSerializer.Deserialize<LootReply>(JsonSerializer.Serialize(row))!=row)Bad("a saved card differs",info);
                    if(known && !item.Unidentified && item.Level<=Math.Max(p.EffectiveLevel,1)){
                        var fit=FitScale.Grade(p,item,row.Slot);
                        if(fit.Rank is not (>=0 and <=100) || double.IsNaN(fit.Score))Bad("rating out of range",fit.Rank+" "+info);
                        if(DecisionModel.ExplainPrompt(p,item,row,s.ReplyLanguage).Contains("SECRETHERO"))Bad("explanation names the character",info);
                    }
                }
                if(worn.Count>1 && Breaks(p,worn) is string sum)Bad("swaps that break the character together",sum);
                if(broken!=null || n%4==0)More(r,p,s,items,rows,Bad);
                for(int t=0;t<(broken==null?1:6);t++)Pairs(new Random(seed*7919+n*11+t),p,s,Bad);
                if(items.Length>1)continue;
                var one=rows[0];
                // The items change places: with the same memory only one of them can win.
                if(both && !items[0].Vendor && one.Verdict is "TAK" or "KORU" && one.LocalGuard==null && one.Slot is {Length:>0} && !one.Worn && p.At(one.Slot) is Item loser && loser.Raw!=items[0].Raw && !loser.Unidentified){
                    var memory=new PairMemory();
                    var ask=new UniversalRequest(p,s,DecisionModel.Id,items){Pairs=memory};ask.Reverse[0]=back;
                    var here=ask.Read(p,s,DecisionModel.Id,text)[0];
                    var q=JsonSerializer.Deserialize<Profile>(before)!;q.Gear[here.Slot]=items[0].Raw;
                    foreach(string k in LiveBuild.Keys)if(q.Totals.ContainsKey(k))q.Totals[k]+=(int)items[0][k]-(int)p.At(here.Slot)![k];
                    var turned=new UniversalRequest(q,s,DecisionModel.Id,[p.At(here.Slot)!]){Pairs=memory};turned.Reverse[0]=Chance(r);
                    string reply=Answer(r,q,turned.Items,out var picked);
                    var there=turned.Read(q,s,DecisionModel.Id,reply)[0];
                    Meet("changed places",there.Slot==here.Slot);
                    if(there.Slot==here.Slot && here.Verdict=="TAK" && there.Verdict=="TAK")Bad("both win against each other",$"{here}\n  {there}\n  A {items[0].Raw.Replace("\n"," | ")}\n  B {p.At(here.Slot)!.Raw.Replace("\n"," | ")}");
                }
                // Reading twice gives the same answer.
                var again=new UniversalRequest(p,s,DecisionModel.Id,items);
                if(both){again.Pairs=new();again.Reverse[0]=back;}
                var twin=again.Read(p,s,DecisionModel.Id,text)[0] with{RequestId=one.RequestId};
                if(twin!=one)Bad("the same answer is read differently",one+" / "+twin);
                // Rings on the other fingers.
                if(items[0].Kind=="Ring" && p.Gear.ContainsKey("Ring L") && p.Gear.ContainsKey("Ring R") && one.Verdict!="KONTROL"){
                    var q=JsonSerializer.Deserialize<Profile>(before)!;(q.Gear["Ring L"],q.Gear["Ring R"])=(q.Gear["Ring R"],q.Gear["Ring L"]);
                    var turn=new UniversalRequest(q,s,DecisionModel.Id,items);if(both){turn.Pairs=new();turn.Reverse[0]=back;}
                    var other=turn.Read(q,s,DecisionModel.Id,text.Replace("Ring_L","Ring_X").Replace("Ring_R","Ring_L").Replace("Ring_X","Ring_R"))[0];
                    if(other.Verdict!=one.Verdict || other.Slot==one.Slot && q.Gear["Ring L"]!=q.Gear["Ring R"])Bad("the finger changes the answer",$"{one.Verdict} {one.Slot} {one.Reason} / {other.Verdict} {other.Slot} {other.Reason}");
                }
            }catch(Exception e){Bad("crash "+e.GetType().Name,e.ToString()[..Math.Min(900,e.ToString().Length)]);}
        }
        Words.Apply(new State());
        return seen;
    }
}
