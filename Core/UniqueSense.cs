using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
namespace Lens;

// After 1.22.1. Lines of a Unique that no stat can hold. Some change a rule, "You have no Spirit" or "Can't use Body Armour", and cost what the
// character has elsewhere. Some can be calculated from the recorded totals. The rest counts only at times, see Sometimes.
// Everything here is told only as far as the record goes. A number that is not known is left out, never guessed.
public static class Rules {
    const RegexOptions Any=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Attributes="Strength|Dexterity|Intelligence";
    static readonly Regex
        NoBody=new(@"^Can't use Body Armour$",Any),NoRing=new(@"^Can't use other Rings$",Any),
        OneHand=new(@"^You can wield Two-Handed Axes, Maces and Swords in one hand$|^Giant's Blood$",Any),
        // Nothing in these lines moves a total. What they do is told in another place.
        Aside=new(@"^Can't use (?:Body Armour|other Rings)$|^This item gains bonuses from Socketed .+ as though it was|^Cannot use (?:Life Flasks|Projectile Attacks|Shield Skills|Warcries)$|^Charms cannot be Used$|^You cannot Sprint$",Any),
        PerLevel=new(@"^-(\d+) to all Attributes per Level$",Any),Reflect=new(@"^Reflects opposite Ring$",Any),
        Percent=new(@"^(\d+)% (increased|reduced) (Strength|Dexterity|Intelligence|Spirit)$",Any),
        Per=new(@"^(?<what>.+?) (?:per|for every) (?:(?<n>\d+) )?(?<source>Strength|Dexterity|Intelligence|maximum Life|maximum Mana|maximum Energy Shield|Spirit)$",Any),
        PerItem=new(@"^(?<what>.+?) per Equipped Item with a (?<res>Fire|Cold|Lightning) Resistance Modifier$",Any),
        Bonus=new(@"^(\d+)% increased bonuses gained from (left Equipped Ring|right Equipped Ring|Equipped Quiver)$",Any),
        Gain=new(@"^Gain (\d+)% of (maximum Life|maximum Mana|Evasion Rating) as (?:Extra )?(maximum Energy Shield|Armour)$",Any),
        Convert=new(@"^(\d+)% of Maximum Life Converted to Energy Shield$",Any),
        Uncapped=new(@"^(Armour|Energy Shield|Evasion Rating) is increased by Uncapped (Fire|Cold|Lightning) Resistance$",Any),
        Equal=new(@"^Your maximum Energy Shield is equal to (\d+)% of your Strength$",Any),
        NoShield=new(@"^Cannot have Energy Shield$|^Eldritch Battery$|^Convert 100% of maximum Energy Shield to maximum Divinity$",Any),
        NoSpiritLine=new(@"^You have no Spirit$",Any),ToEvasion=new(@"^Convert All Armour to Evasion Rating$",Any),
        NoMana=new(@"^Blood Magic$",Any),Battery=new(@"^Eldritch Battery$",Any),
        NoResistance=new(@"^You have no (Elemental|Fire|Cold|Lightning) Resistances?$|^(Chaos) Resistance is zero$",Any),
        Needs=new(@"^Equipment and Skill Gems have (\d+)% increased Attribute Requirements$",Any),FreeGem=new(@"^Skill Gems have no Attribute Requirements$",Any),FreeGearLine=new(@"^Equipment has no Attribute Requirements$",Any),
        FreeMainLine=new(@"^Ignore Strength Requirements of main hand Weapon$",Any),StrengthLine=new(@"^Strength can satisfy other Attribute Requirements of Melee Weapons and Melee Skills$",Any),
        NoSkill=new(@"^Cannot use (Projectile Attacks|Shield Skills|Warcries)$",Any),
        Socket=new(@"^(?<what>.+?) per Socket filled$",Any),Number=new(@"\d+(?:\.\d+)?",Any),
        // What takes something away. On the card it belongs to the losses of the item that has it.
        Harsh=new(@"^(?:Can't use|Cannot (?:use|have|Block|Evade|inflict|load|Immobilise)|You cannot (?:Sprint|increase|Regenerate|Recover|Leech)|You have no (?!Accuracy)|Deal no|Charms cannot|Flasks do not|Maximum Chance to Evade is|Maximum Physical Damage Reduction is)\b|\bis zero$|\bare zero$|\bis not applied$|\bdo not apply$|^(?:Fire|Cold|Lightning|Chaos) Resistance does not affect\b",Any);
    // What the player should know about a rule without a number.
    static readonly (Regex Line,Func<World,Item,string> Tell)[] Meaning=[
        (new(@"^Blood Magic$",Any),(w,_)=>"there is no Mana and every skill costs Life instead"),
        (Battery,(w,_)=>"Energy Shield becomes Mana and protects no longer, and all Mana costs are doubled"),
        (new(@"^Unwavering Stance$",Any),(_,_)=>"no Light Stun any more, and Sprinting gives half the speed"),
        (new(@"^Vaal Pact$",Any),(_,_)=>"Life comes back from Leech alone, so Life Flasks and Life Regeneration do nothing"),
        (new(@"^Zealot's Oath$",Any),(_,_)=>"Life Regeneration that is left over fills Energy Shield, which no longer recharges by itself"),
        (new(@"^Avatar of Fire$",Any),(_,_)=>"75% of all damage becomes Fire and the rest is not dealt"),
        (new(@"^Giant's Blood$",Any),(_,_)=>"Two-Handed Axes, Maces and Swords fit in one hand, with three times their Attribute requirements, and Strength gives half as much Life"),
        (new(@"^Whispers of Doom$",Any),(_,_)=>"one more Curse can be active, but Curses take twice as long to appear"),
        (new(@"^Ancestral Bond$",Any),(_,_)=>"twice as many Totems, and each one reserves 75 Spirit"),
        (new(@"^Pain Attunement$",Any),(_,_)=>"more Damage only after being hit on Low Life, and enemies crit much harder"),
        (new(@"% less Attack Damage$",Any),(_,i)=>i.Weaker>0?F($"every Attack deals {i.Weaker}% less, which its Weapon DPS of {i.Rate:0} already has in it"):""),
        (new(@"^Cannot Block$",Any),(w,_)=>"Block chance does nothing"+(w.Sum("Block %") is >0 and var block?F($", the gear gives {block:0.#}%"):"")),
        (new(@"^Cannot Evade Enemy Attacks$",Any),(w,_)=>"Evasion no longer avoids Attacks"+(w.Now("Evasion") is >0 and var evasion?F($", now {evasion:0}"):"")),
        (new(@"^Maximum Chance to Evade is 50%$",Any),(w,_)=>"at most half of all hits are evaded"+(w.Now("Evasion") is >0 and var evasion && w.Level>0?F($", now {100*Defence.Evades(evasion,w.Level):0}% of usual hits are"):"")),
        (new(@"^Maximum Physical Damage Reduction is 50%$",Any),(_,_)=>"Armour takes off at most half of a Physical hit, which matters only for high Armour or small hits"),
        (new(@"^You have no Life Regeneration$|^Life Recovery from Regeneration is not applied$",Any),(w,_)=>"Life Regeneration does nothing"+(w.Sum("Life/s") is >0 and var life?F($", the gear gives {life:0.#} per second"):"")),
        (new(@"^Flasks do not recover Life$|^Cannot use Life Flasks$",Any),(_,_)=>"no healing by using a Life Flask"),
        (new(@"^Charms cannot be Used$",Any),(_,_)=>"every worn Charm and every Charm line does nothing"),
        (new(@"^You have no Critical Damage Bonus$",Any),(_,_)=>"a Critical Hit deals no extra damage, so lines for Critical Hits bring almost nothing"),
        (new(@"^Deal no Elemental Damage$",Any),(w,_)=>"only Physical and Chaos Damage are left"+(w.Skills(k=>k is "fire" or "cold" or "lightning") is {Length:>0} s?", recorded elemental skills: "+string.Join(", ",s):"")),
        (new(@"^Magnitudes of Curses you inflict are zero$",Any),(w,_)=>"Curses weaken nobody"+(w.Skills(k=>k=="curse") is {Length:>0} s?", recorded Curses: "+string.Join(", ",s):"")),
        (new(@"^Lightning Resistance does not affect Lightning damage taken$",Any),(w,_)=>"Lightning Resistance does nothing"+(w.Today("Lightning res") is double bolt?F($", now {bolt:0}%"):"")+", only what else the item gives stops Lightning Damage"),
        (new(@"^Other Modifiers to Movement Speed except for Sprinting do not apply$",Any),(_,_)=>"no other Movement Speed counts, from any item or passive"),
        (new(@"^Your other Modifiers to Rarity of Items found do not apply$|^You cannot increase the Rarity of Items found$",Any),(w,_)=>"Rarity from other gear does nothing"+(w.Sum("Item rarity %") is >0 and var luck?F($", now {luck:0}%"):"")),
        (new(@"^Cannot load or fire Ammunition$",Any),(_,_)=>"no Ammunition skill can be used with this Crossbow"),
        (new(@"^Cannot inflict Elemental Ailments$",Any),(_,_)=>"no Ignite, Chill, Freeze or Shock"),
        (new(@"^You cannot Sprint$",Any),(_,_)=>"no Sprinting between fights"),
        (NoBody,(_,_)=>"no Body Armour can be worn with it"),(NoRing,(_,_)=>"the other Ring slot stays unused"),
        (FreeGem,(_,_)=>"gems need no Strength, Dexterity or Intelligence while it is worn"),
        (FreeGearLine,(_,_)=>"no worn item needs Strength, Dexterity or Intelligence while it is worn"),
        (Needs,(_,_)=>"every other item and gem asks for a quarter more Strength, Dexterity or Intelligence")];
    static string F(FormattableString text)=>text.ToString(CultureInfo.InvariantCulture);

    static readonly ConcurrentDictionary<string,bool> speaks=new();
    static readonly Regex[] Counts=[PerLevel,Reflect,Percent,Per,PerItem,Bonus,Gain,Convert,Uncapped,Equal,NoShield,NoSpiritLine,ToEvasion,NoMana,NoResistance];
    static bool Counted(string line){
        if(speaks.Count>4000)speaks.Clear();
        return speaks.GetOrAdd(line,static l=>Counts.Any(r=>r.IsMatch(l)));
    }
    static IEnumerable<Match> Of(Item? i,Regex rule)=>i is not {Unidentified:false} || i.Unknown.Count==0?[]:i.Effects.Select(l=>rule.Match(l)).Where(m=>m.Success);
    static bool Has(Item? i,Regex rule)=>Of(i,rule).Any();
    static bool Worn(Profile p,string slot)=>p.Sources.GetValueOrDefault(slot)!=AutoGear.Drop && p.ReadSlot(slot)!=null;

    // Lines that leave every total as it is.
    internal static bool Plain(string line)=>Aside.IsMatch(line);
    internal static bool Wields(Profile p)=>LiveBuild.SlotsFor(p).Any(s=>Has(p.ReadSlot(s),OneHand));
    // The slot that is of no use while the item is worn in this one, or "".
    public static string Closes(Item? i,string slot)=>slot=="Helmet" && Has(i,NoBody)?"Body":slot.StartsWith("Ring ",StringComparison.Ordinal) && Has(i,NoRing)?slot=="Ring L"?"Ring R":"Ring L":"";
    // The worn item that closes this slot, or null.
    internal static Item? ClosedBy(Profile p,string slot)=>LiveBuild.SlotsFor(p).Where(s=>s!=slot && Worn(p,s) && Closes(p.ReadSlot(s),s)==slot).Select(s=>p.ReadSlot(s)).FirstOrDefault();

    // The slots that count today. An item in a closed one is only a record. Whatever adds up gear asks here.
    internal static IEnumerable<string> InUse(Profile p)=>LiveBuild.SlotsFor(p).Where(s=>ClosedBy(p,s)==null);

    // What an item brings to an Attribute or a Resistance once its own rule is counted: a loss for every level, or the other ring.
    // Both numbers are exact, so requirements may rest on them.
    public static double Own(Profile p,Item? i,string slot,string key){
        if(i==null)return 0;
        double value=i[key];
        if(slot.StartsWith("Ring ",StringComparison.Ordinal) && Worn(p,slot=="Ring L"?"Ring R":"Ring L") && p.ReadSlot(slot=="Ring L"?"Ring R":"Ring L") is {Unidentified:false} other &&
            // Next to a ring that forbids the other one there is nothing to mirror.
            (Has(other,Reflect) || Has(i,Reflect)) && !Has(i,NoRing) && !Has(other,NoRing)){
            if(Has(other,Reflect))value*=Has(i,Reflect)?1:2;
            else if(Has(i,Reflect))value+=other[key];
        }
        if(Item.Attr.Contains(key))foreach(var m in Of(i,PerLevel))value-=int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture)*p.EffectiveLevel;
        return value;
    }
    // True when Own holds all that this line does to a total. A mirror needs both rings on record.
    internal static bool Exact(Profile p,string line)=>Reflect.IsMatch(line) && new[]{"Ring L","Ring R"}.All(s=>Worn(p,s) && p.ReadSlot(s) is {Unidentified:false}) || p.EffectiveLevel>0 && PerLevel.IsMatch(line);
    // The ring on the other side copies this one, so every other value of it counts twice.
    internal static bool Mirrored(Profile p,string slot)=>slot.StartsWith("Ring ",StringComparison.Ordinal) && Has(p.ReadSlot(slot=="Ring L"?"Ring R":"Ring L"),Reflect) && ClosedBy(p,slot=="Ring L"?"Ring R":"Ring L")==null;
    internal static bool Mirrors(Item? i)=>Has(i,Reflect);

    // The character before or after a swap. The numbers of today belong to the first, the second is counted from there.
    internal sealed class World {
        internal readonly Profile P;internal readonly (string Slot,Item Item)[] Gear;readonly World? from;
        internal World(Profile p,(string,Item)[] gear,World? from=null){P=p;Gear=gear;this.from=from;}
        internal int Level=>P.EffectiveLevel;
        internal double Sum(string key)=>Gear.Sum(x=>x.Item[key]);
        double Owned(string key)=>Gear.Sum(x=>Own(x,key));
        double Own((string Slot,Item Item) x,string key){
            double value=x.Item[key];
            if(Item.Attr.Contains(key))foreach(var m in Of(x.Item,PerLevel))value-=int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture)*Level;
            if(Has(x.Item,Reflect) && Opposite(x.Slot) is Item other && !Has(other,Reflect))value+=other[key];
            return value;
        }
        internal Item? Opposite(string slot)=>slot switch{"Ring L"=>At("Ring R"),"Ring R"=>At("Ring L"),_=>null};
        internal Item? At(string slot)=>Gear.FirstOrDefault(x=>x.Slot==slot).Item;
        double Share(string key)=>Gear.Sum(x=>Of(x.Item,Percent).Where(m=>Key(m.Groups[3].Value)==key && !Local(x.Item,key)).Sum(m=>(m.Groups[2].Value.StartsWith('r')?-1:1)*double.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture))-
            (key=="Life"?Of(x.Item,Convert).Sum(m=>double.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture)):0));
        // A sceptre shows its Spirit with this in it.
        static bool Local(Item i,string key)=>key=="Spirit" && i.Kind=="Sceptre";
        // The recorded total of today. Null when nobody knows it.
        internal double? Today(string key)=>
            Item.Attr.Contains(key) || Item.Res.Contains(key)?ResistanceRisk.Known(P,key)?P.Totals[key]:null:
            key is "Life" or "ES"?Endurance.Pool(P) is {} pool?key=="Life"?pool.Life:pool.Shield:null:
            Defence.Keys.Contains(key)?Defence.Recorded(P,key):
            !P.Estimated && P.Totals.TryGetValue(key,out int total)?total:null;
        // The total before what raises or converts a share of it.
        double? Base(string key)=>(from??this).Today(key) is not double now?null:from==null?now/(1+Share(key)/100):from.Base(key)+Owned(key)-from.Owned(key);
        internal double? Now(string key)=>from!=null && from.Fixed().ContainsKey(key)?null:Base(key) is double b?Item.Res.Contains(key)?b:Math.Max(0,b*(1+Share(key)/100)):null;
        // The least there is when no total is recorded.
        internal double Least(string key)=>Now(key)??Sum(key);
        // Values a rule sets, whatever the gear gives. Null when the value itself is not known.
        internal Dictionary<string,double?> Fixed(){
            var set=new Dictionary<string,double?>(StringComparer.Ordinal);
            foreach(var (_,i) in Gear){
                foreach(var m in Of(i,Equal))set["ES"]=Now("Str") is double s?s*double.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture)/100:null;
                foreach(var m in Of(i,NoResistance)){
                    string of=m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Value;
                    foreach(string key in Item.Res)if(of.Equals("Elemental",StringComparison.OrdinalIgnoreCase)?key!="Chaos res":key.StartsWith(of,StringComparison.OrdinalIgnoreCase))set[key]=0;
                }
                if(Has(i,NoSpiritLine))set["Spirit"]=0;
                if(Has(i,NoMana))set["Mana"]=0;
                if(Has(i,ToEvasion))set["Armour"]=0;
            }
            foreach(var (_,i) in Gear)if(Has(i,NoShield))set["ES"]=0;
            return set;
        }
        internal string[] Skills(Func<string,bool> kind)=>[..P.Skills.Where(g=>!g.Support && Kinds(g).Any(kind)).Select(g=>g.Name).Distinct()];
        internal static string[] Kinds(Gem g)=>GameLines.Kinds(g.Name)??g.Tags?.ToLowerInvariant().Split(", ")??[];
        // What the calculated lines give, by stat. told gets every line that was counted, with its result in words.
        internal Dictionary<string,double> Gives(Action<Item,string,string>? told=null){
            var sum=new Dictionary<string,double>(StringComparer.Ordinal);
            void Add(string key,double value)=>sum[key]=sum.GetValueOrDefault(key)+value;
            double N(Match m,int at=1)=>double.Parse(m.Groups[at].Value,CultureInfo.InvariantCulture);
            var set=Fixed();
            foreach(string key in Item.Attr.Append("Spirit").Append("Life"))if(Share(key) is not 0 and var share && Base(key) is double b)Add(key,b*share/100);
            foreach(var (slot,i) in Gear)foreach(string line in i.Unidentified?[]:i.Effects.Distinct()){
                if(!Counted(line))continue;
                void Tell(string text)=>told?.Invoke(i,line,text);
                // The numbers of a line, as many times as the character has what it asks for.
                void Times(string what,double times,string because){
                    string text=Number.Replace(what,m=>(double.Parse(m.Value,CultureInfo.InvariantCulture)*times).ToString("0.##",CultureInfo.InvariantCulture));
                    foreach(var (key,value) in Reader.Stats(text))Add(key,value);
                    Tell(F($"with {because} that is \"{text}\""));
                }
                if(PerLevel.Match(line) is {Success:true} level && Level>0){
                    foreach(string key in Item.Attr)Add(key,-N(level)*Level);
                    Tell(F($"takes {N(level)*Level:0} from every Attribute at Level {Level}, and more with each level"));
                }else if(Reflect.IsMatch(line) && Opposite(slot) is {Unidentified:false} other && !Has(other,Reflect)){
                    foreach(var (key,value) in other.Stats)Add(key,value);
                    Tell($"gives everything {other.Name} gives a second time");
                }else if(Percent.Match(line) is {Success:true} percent && !Local(i,Key(percent.Groups[3].Value)) && Base(Key(percent.Groups[3].Value)) is double whole)
                    Tell(F($"about {(percent.Groups[2].Value.StartsWith('r')?-1:1)*whole*N(percent)/100:+0;-0} {percent.Groups[3].Value}"));
                else if(Per.Match(line) is {Success:true} per && Key(per.Groups["source"].Value) is var source && !set.ContainsKey(source) && Now(source) is double has)
                    Times(per.Groups["what"].Value,per.Groups["n"].Success?Math.Floor(has/double.Parse(per.Groups["n"].Value,CultureInfo.InvariantCulture)):Math.Floor(has),F($"{has:0} {per.Groups["source"].Value}"));
                else if(PerItem.Match(line) is {Success:true} each){
                    int count=Gear.Count(x=>x.Item[each.Groups["res"].Value+" res"]>0);
                    Times(each.Groups["what"].Value,count,$"{count} such item{(count==1?"":"s")} worn");
                }else if(Bonus.Match(line) is {Success:true} bonus){
                    string from=bonus.Groups[2].Value;
                    var giver=from.StartsWith("left",StringComparison.OrdinalIgnoreCase)?At("Ring L"):from.StartsWith("right",StringComparison.OrdinalIgnoreCase)?At("Ring R"):At("Off "+P.Set) is {Kind:"Quiver"} quiver?quiver:null;
                    if(giver is not {Unidentified:false})continue;
                    foreach(var (key,value) in giver.Stats)Add(key,value*N(bonus)/100);
                    // The largest parts in numbers, so nobody has to work them out.
                    string[] parts=[..giver.Stats.Select(x=>(x.Key,Part:x.Value*N(bonus)/100)).Where(x=>Math.Abs(x.Part)>=1).OrderByDescending(x=>ItemFacts.Weight(x.Key,x.Part,P,giver.Stats)).Take(6)
                        .Select(x=>F($"{x.Part:+0;-0}{(ChatDraft.Percent(x.Key) && !ChatDraft.StatName(x.Key).EndsWith('%')?"%":"")} {ChatDraft.StatName(x.Key)}"))];
                    Tell(F($"adds {N(bonus):0}% of what {giver.Name} gives once more")+(parts.Length>0?", about "+string.Join(", ",parts):""));
                }else if(Gain.Match(line) is {Success:true} gain){
                    string into=gain.Groups[3].Value.Equals("Armour",StringComparison.OrdinalIgnoreCase)?"Armour":"ES";
                    if(set.ContainsKey(into) || Now(Key(gain.Groups[2].Value)) is not double origin)continue;
                    Add(into,origin*N(gain)/100);Tell(F($"about +{origin*N(gain)/100:0} {ChatDraft.StatName(into)}"));
                }else if(Convert.Match(line) is {Success:true} convert && Base("Life") is double life){
                    if(!set.ContainsKey("ES"))Add("ES",life*N(convert)/100);
                    Tell(F($"about {life*N(convert)/100:0} Life becomes Energy Shield"));
                }else if(Uncapped.Match(line) is {Success:true} raise && Now(raise.Groups[2].Value+" res") is double total){
                    string into=Key(raise.Groups[1].Value);
                    if(set.ContainsKey(into) || total<=0)continue;
                    Add(into+" %",total);Tell(F($"{total:0}% increased {ChatDraft.StatName(into)}"));
                }else if(Equal.IsMatch(line) && set.GetValueOrDefault("ES") is >0 and var shield)
                    Tell(F($"Energy Shield is {shield:0}, and Energy Shield on the gear adds nothing"));
                else if(ToEvasion.IsMatch(line) && Raw("Armour") is >0 and var armour){
                    Add("Evasion",armour);Tell(F($"about {armour:0} Armour becomes Evasion, and none is left"));
                }else if(Battery.IsMatch(line) && !set.ContainsKey("Mana") && Raw("ES") is >0 and var pool){
                    Add("Mana",pool);Tell(F($"about {pool:0} Energy Shield becomes Mana and protects no longer, and all Mana costs are doubled"));
                }
            }
            return sum;
        }
        // What would be there without the rule that sets it. A character that has the rule today shows nothing of it, so the gear tells how much that is.
        double Raw(string key)=>from==null?Fixed().ContainsKey(key)?Sum(key):0:from.Fixed().ContainsKey(key)?Sum(key):Base(key)??Sum(key);
    }
    static string Key(string word)=>word.ToLowerInvariant() switch{"strength"=>"Str","dexterity"=>"Dex","intelligence"=>"Int","maximum life"=>"Life","maximum mana"=>"Mana",
        "maximum energy shield" or "energy shield"=>"ES","evasion rating"=>"Evasion","armour"=>"Armour","spirit"=>"Spirit",_=>word};

    internal static (World Before,World After)? Worlds(Profile p,Item item,string slot){
        if(item.Unidentified || !LiveBuild.SlotsFor(p).Contains(slot) || !Worn(p,slot) || p.ReadSlot(slot) is not {Unidentified:false} worn || worn.Raw==item.Raw)return null;
        string? freed=HandSwap.Falls(p,item,slot)!=null?HandSwap.Freed(p,item,slot):null;
        var rest=LiveBuild.SlotsFor(p).Where(s=>s!=slot && Worn(p,s) && ClosedBy(p,s)==null).Select(s=>(s,p.ReadSlot(s)!)).ToArray();
        var before=new World(p,[(slot,worn),..rest]);
        return (before,new(p,[(slot,item),..rest.Where(x=>x.s!=freed)],before));
    }
    static bool Quiet(Profile p,Item item,string slot)=>!item.Effects.Any(Counted) && !LiveBuild.SlotsFor(p).Any(s=>p.ReadSlot(s) is {Unknown.Count:>0} i && i.Effects.Any(Counted));

    // What the swap changes beyond the stats on both items.
    public static (string Key,double Delta)[] Changes(Profile p,Item item,string slot){
        if(Quiet(p,item,slot) || Worlds(p,item,slot) is not var (before,after))return [];
        var worn=p.ReadSlot(slot)!;var falls=HandSwap.Falls(p,item,slot);
        Dictionary<string,double> now=before.Gives(),then=after.Gives();
        Dictionary<string,double?> was=before.Fixed(),set=after.Fixed();
        var rows=new List<(string,double)>();
        foreach(string key in now.Keys.Union(then.Keys).Union(was.Keys).Union(set.Keys)){
            double delta=item[key]-worn[key]-(falls?[key]??0),extra=then.GetValueOrDefault(key)-now.GetValueOrDefault(key);
            // Gear shows at least this much of them. For a Resistance the penalty of the campaign is missing, so nothing is said.
            bool shown=key is "ES" or "Spirit" or "Armour";
            if(set.TryGetValue(key,out double? to))
                extra=was.TryGetValue(key,out double? old)?to is double a && old is double b?a-b-delta:-delta:
                    to is double end && (before.Now(key)??(shown?before.Sum(key):null)) is double start?end-start-delta:0;
            else if(was.TryGetValue(key,out double? gone)){
                if(!shown || gone is not double from)continue;
                extra=after.Sum(key)+then.GetValueOrDefault(key)-from-delta;
            }
            // The digits behind the point matter for small numbers alone.
            extra=Math.Abs(extra)>=10?Math.Round(extra):Math.Round(extra,1);
            if(extra!=0)rows.Add((key,extra));
        }
        return [..rows];
    }
    // Spirit is all or nothing with such a rule. Null when no rule speaks of it.
    internal static double? Spirit(Profile p,Item item,string slot){
        if(Quiet(p,item,slot) || Worlds(p,item,slot) is not var (before,after))return null;
        bool was=before.Fixed().ContainsKey("Spirit"),set=after.Fixed().ContainsKey("Spirit");
        return was==set?was?0:null:set?-before.Least("Spirit"):after.Sum("Spirit");
    }
    // Effects the card already shows as numbers, or as an item that is no longer worn.
    internal static HashSet<string> Shown(Profile p,Item item,string slot){
        var lines=new HashSet<string>(StringComparer.Ordinal);
        if(Worlds(p,item,slot) is not var (before,after))return lines;
        if(!Quiet(p,item,slot)){
            foreach(var world in new[]{before,after}){
                world.Gives((_,line,_)=>lines.Add(line));
                var set=world.Fixed();
                foreach(var (_,i) in world.Gear)foreach(string line in i.Effects)
                    if(NoSpiritLine.IsMatch(line) || NoShield.IsMatch(line) && !Battery.IsMatch(line) || NoResistance.IsMatch(line) && set.Keys.Where(Item.Res.Contains).Any(k=>before.Today(k)!=null))lines.Add(line);
            }
        }
        if(HandSwap.Falls(p,item,slot)!=null)foreach(string line in item.Effects)if(NoBody.IsMatch(line) || NoRing.IsMatch(line))lines.Add(line);
        return lines;
    }
    public static bool Costs(string line)=>Harsh.IsMatch(line);

    // The recorded skills this line switches off.
    static string[] Stops(World w,string what)=>what.ToLowerInvariant() switch{
        "warcries"=>w.Skills(k=>k=="warcry"),
        "shield skills"=>[..w.P.Skills.Where(g=>!g.Support && g.Name.Split(' ').Contains("Shield",StringComparer.OrdinalIgnoreCase)).Select(g=>g.Name).Distinct()],
        _=>[..w.P.Skills.Where(g=>!g.Support && World.Kinds(g) is var k && k.Contains("projectile") && k.Contains("attack")).Select(g=>g.Name).Distinct()]};
    // Obstacles that time or other gear cannot remove. All of them, the skills first.
    internal static string Final(Profile p,Item item,string slot){
        if(Worlds(p,item,slot) is not var (before,after))return "";
        var parts=new List<string>();
        foreach(var m in Of(item,NoSkill))
            if(!before.Gear.Any(x=>x.Item.Effects.Contains(m.Value)) && Stops(after,m.Groups[1].Value) is {Length:>0} skills)parts.Add(Words.SkillsForbidden(skills,m.Groups[1].Value));
        // Without any Spirit a buff that holds some is as forbidden as an Attack above. Buffs that may be off already prove nothing.
        if(Has(item,NoSpiritLine) && !before.Gear.Any(x=>Has(x.Item,NoSpiritLine)) && SpiritSense.On(p) is {Length:>0} buffs)parts.Add(Words.SpiritGone(buffs));
        if(Has(item,NoResistance)){
            var was=before.Fixed();
            var gone=after.Fixed().Keys.Where(k=>Item.Res.Contains(k) && !was.ContainsKey(k) && ResistanceRisk.Known(p,k) && ResistanceRisk.Loses(p,k,p.Totals[k],0,false)).OrderBy(k=>Array.IndexOf(Item.Res,k)).ToArray();
            if(gone.Length>0)parts.Add(Words.ResistanceGone([..gone.Select(k=>(ChatDraft.StatName(k),p.Totals[k]))]));
        }
        if(Fit.Stops(p,item,slot) is {Length:>0} idle)parts.Insert(0,Words.WrongWeapon(idle,item.Kind));
        return string.Join(" ",parts);
    }
    internal static bool EndsSpirit(Item i)=>Has(i,NoSpiritLine);
    // By which part an item raises the requirements of everything.
    internal static double Raised(Item? i)=>Of(i,Needs).Sum(m=>double.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture))/100;
    internal static bool FreeGems(Item? i)=>Has(i,FreeGem);
    internal static bool FreeGear(Item? i)=>Has(i,FreeGearLine);
    // The gems ask for no Attributes, today or once the item is worn in this slot.
    internal static bool GemsFree(Profile p,string slot="",Item? next=null)=>FreeGems(next) || InUse(p).Any(s=>s!=slot && FreeGems(p.ReadSlot(s)));
    // The item is one the character already has on. A record in a slot another item closes is not worn.
    internal static bool Wears(Profile p,Item item)=>p.Gear.Any(x=>x.Value==item.Raw && ClosedBy(p,x.Key)==null);
    // The Attributes an item asks for once it is worn in this slot. Nothing next to a Unique that lifts the requirements.
    public static IReadOnlyDictionary<string,int> Asked(Profile p,Item item,string slot){
        if(item.Needs.Count==0)return item.Needs;
        var others=InUse(p).Where(s=>s!=slot && Worn(p,s)).Select(s=>p.ReadSlot(s)!).ToArray();
        if(FreeGear(item) || others.Any(FreeGear))return nothing;
        if(!others.Any(Lifting))return item.Needs;
        // What comes off with the worn item takes its Strength along.
        double strength=p.Totals.GetValueOrDefault("Str")-Own(p,p.ReadSlot(slot),slot,"Str")-(HandSwap.Falls(p,item,slot)?["Str"]??0);
        return item.Needs.Where(n=>!Lifted(others,item,slot,n.Key,n.Value,strength)).ToDictionary(n=>n.Key,n=>n.Value);
    }
    // Some gloves lift one requirement of the weapon in the hand and leave all others alone.
    internal static bool Lifting(Item? i)=>Has(i,FreeMainLine) || Has(i,StrengthLine);
    static bool Melee(string kind)=>kind is "Dagger" or "Claw" or "Spear" or "Flail" or "Quarterstaff" or "Mace" or "Sword" or "Axe" or "Great mace" or "Great sword" or "Great axe";
    internal static bool Lifted(IEnumerable<Item?> worn,Item target,string slot,string key,int need,double strength)=>
        (key=="Str"?slot.StartsWith("Main",StringComparison.Ordinal):strength>=need) && Liftable(worn.Where(o=>!ReferenceEquals(o,target)),target,key);
    // Whether gloves of this kind say anything about this requirement. Then the item is no proof of the Attribute.
    internal static bool Liftable(IEnumerable<Item?> worn,Item target,string key)=>target.Weapon && (key=="Str"?worn.Any(o=>Has(o,FreeMainLine)):Melee(target.Kind) && worn.Any(o=>Has(o,StrengthLine)));
    static readonly Dictionary<string,int> nothing=new();
    // The same, and what more Attributes would solve.
    internal static string Guard(Profile p,Item item,string slot){
        if(Final(p,item,slot) is {Length:>0} final)return final;
        if(Worlds(p,item,slot)==null)return "";
        var halts=Halt.Told(Halt.Swap(p,item,slot));
        return halts.Count==0?"":Words.Halted(halts,p.SheetLevel<p.EffectiveLevel?p.SheetLevel:0);
    }

    // The calculated lines of the request. back tells the same swap with the items the other way round. Every sentence speaks of the
    // time while the item is worn, so it is true in both directions.
    internal const string Mark="Rules ",SometimesMark="Not always ";
    public static string Context(Profile p,Item item,string slot,bool back=false){
        if(Worlds(p,item,slot) is not var (before,after))return "";
        var worn=p.ReadSlot(slot)!;var lines=new List<string>();
        string Side(Item i,World w,Item other,bool today){
            var told=new Dictionary<string,string>(StringComparer.Ordinal);
            if(!Quiet(p,item,slot))w.Gives((of,line,text)=>{if(ReferenceEquals(of,i))told[line]=text;});
            var facts=new List<string>();
            foreach(string line in i.Effects.Distinct().Except(other.Effects)){
                string text=told.GetValueOrDefault(line)??Zero(line,w,today)??Array.Find(Meaning,x=>x.Line.IsMatch(line)).Tell?.Invoke(today?w:before,i)??"";
                if(NoSkill.Match(line) is {Success:true} ban)text=Stops(w,ban.Groups[1].Value) is {Length:>0} s?"these recorded skills cannot be used: "+string.Join(", ",s):p.Skills.Any(g=>!g.Support)?"no recorded skill is one":"";
                if(Socket.Match(line) is {Success:true} each && i.Sockets>0)
                    text=$"{Number.Replace(each.Groups["what"].Value,m=>(double.Parse(m.Value,CultureInfo.InvariantCulture)*i.Sockets).ToString("0.##",CultureInfo.InvariantCulture))} once all {i.Sockets} sockets are filled";
                if(text!="" && facts.Count<8)facts.Add($"\"{line}\": {text}.");
            }
            return facts.Count==0?"":$" With the {(ReferenceEquals(i,item)!=back?"Candidate":"Equipped item")}: {string.Join(" ",facts)}";
        }
        string rules=Side(item,after,worn,false)+Side(worn,before,item,true);
        if(rules!="")lines.Add(Mark+slot+"."+rules);
        if(Sometimes(p,item,worn,slot,back) is {Length:>0} times)lines.Add(times);
        return string.Join('\n',lines);
        // today: the item is worn now, so the recorded total already has the rule in it.
        string? Zero(string line,World w,bool today){
            var now=before;
            if(NoSpiritLine.IsMatch(line)){
                double had=now.Least("Spirit");string skills=string.Join(", ",p.Skills.Where(g=>!g.Support && SpiritSense.Cost(g.Name)>0).Select(g=>g.Name).Distinct());
                return "Spirit stays 0"+(!today && had>0?F($", now {had:0}"):"")+", so nothing that reserves Spirit can be active"+(skills==""?"":". Recorded skills that need it: "+skills);
            }
            if(NoResistance.Match(line) is {Success:true}){
                var keys=Item.Res.Where(k=>line.Contains("Elemental",StringComparison.OrdinalIgnoreCase)?k!="Chaos res":line.Contains(k.Split(' ')[0],StringComparison.OrdinalIgnoreCase)).ToArray();
                string text=string.Join(", ",keys.Select(k=>k.Split(' ')[0]))+(keys.Length>1?" Resistances stay":" Resistance stays")+" 0, whatever the gear gives";
                if(today || !keys.All(k=>now.Today(k)!=null))return text;
                double[] totals=[..keys.Select(k=>Math.Min(now.Today(k)!.Value,p.CapOf(k)))];
                return text+F($", now {string.Join(", ",totals.Select(t=>F($"{t:0}%")))}")+(totals.Max() is >0 and var most?F($", so that damage hits up to {100/(100-most):0.#} times as hard"):totals.Max()<0?", so this is a gain":"");
            }
            if(NoShield.IsMatch(line) && !Battery.IsMatch(line)){
                double had=now.Least("ES");
                return (line.StartsWith("Convert",StringComparison.OrdinalIgnoreCase)?"Energy Shield is turned into Divinity, which pays for skills and does not protect":"Energy Shield stays 0, whatever the gear gives")+(!today && had>0?F($", now {had:0}")+(now.Now("Life") is double life?F($" next to {life:0} Life"):""):"");
            }
            return null;
        }
    }

    // When a line with a condition works. Only conditions with one clear meaning, the first that fits.
    static readonly (Regex When,string Means)[] Conditions=[
        (new(@"\b(?:while|when)(?: you are)? on Low Life\b",Any),"only at 35% Life or less"),(new(@"\b(?:while|when)(?: you are)? on Low Mana\b",Any),"only at 35% Mana or less"),
        (new(@"\b(?:while|when)(?: you are)? on Full Life\b",Any),"only until Life is damaged"),(new(@"\b(?:while|when)(?: you are)? on Full Mana\b",Any),"only with full Mana"),
        (new(@"\bwhile Sprinting\b",Any),"only while running without using a skill"),
        (new(@"\bwhile stationary\b",Any),"only while standing still"),(new(@"\bwhile moving\b",Any),"only while moving"),
        (new(@"\bif you (?:have not|haven't) been Hit Recently\b",Any),"only after 4 seconds without a hit"),(new(@"\bif you have been Hit Recently\b",Any),"for 4 seconds after being hit"),
        (new(@"\bif (?:you haven't|you have not)\b.*\bRecently\b",Any),"only when that did not happen in the last 4 seconds"),(new(@"\bRecently\b",Any),"for 4 seconds after that happened"),
        (new(@"\b(?:per|while you have|at maximum) (?:Power|Frenzy|Endurance) Charges?\b",Any),"only with such Charges active"),
        (new(@"\bwhile Shapeshifted\b",Any),"only in animal form"),(new(@"\bwhile Surrounded\b",Any),"only with many enemies close by"),
        (new(@"\bwhile (?:you are )?(?:Ignited|Chilled|Frozen|Shocked|Bleeding|Poisoned)\b",Any),"only while the character suffers from it"),
        (new(@"\bwhile Leeching\b",Any),"only while Leech is active"),(new(@"\bwhile Channell?ing\b",Any),"only while Channelling"),
        (new(@"\bwhile (?:Unarmed|both of your hand slots are empty)\b",Any),"only without a weapon"),(new(@"\bin Stealth\b",Any),"only in Stealth"),
        (new(@"\bduring (?:any )?(?:\w+ )?Flask Effect\b",Any),"only while a Flask works"),
        (new(@"\bwhen you (?:Dodge Roll|Block|Parry)\b",Any),"only at the moment that happens"),
        (new(@"\bper (?:Undead )?Minion\b",Any),"grows with the number of Minions"),(new(@"\bper \d* ?Rage\b|\bat maximum Rage\b",Any),"only with Rage built up")];
    public static string When(string line)=>// A line that goes on from the one before it says only half of it.
        line.Length==0 || char.IsLower(line[0])?"":Array.Find(Conditions,x=>x.When.IsMatch(line)).Means??"";
    static string Sometimes(Profile p,Item item,Item worn,string slot,bool back){
        // The words of a Rare are plain enough, and answers about them were measured without this.
        if(item.Rarity!="Unique" && worn.Rarity!="Unique")return "";
        string Side(Item i,Item other){
            var rows=i.Effects.Distinct().Except(other.Effects).Select(l=>(Line:l,When:When(l))).Where(x=>x.When!="").Take(4).Select(x=>$"\"{x.Line}\" ({x.When})").ToArray();
            return rows.Length==0?"":$" {(ReferenceEquals(i,item)!=back?"Candidate":"Equipped")}: {string.Join("; ",rows)}.";
        }
        string text=Side(item,worn)+Side(worn,item);
        return text==""?"":SometimesMark+slot+". These lines work only while their condition is met. One that is rarely met is worth little."+text;
    }
}
