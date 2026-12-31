using System.Text;
using System.Text.RegularExpressions;
namespace Lens;

public sealed class SmartQueue {
    public const int Capacity=32, MaxBatch=6;
    public const long QuietMs=2500;
    readonly List<Item> waiting=[];
    Item[] retry=[];
    public IReadOnlyList<Item> Waiting=>waiting;
    public Item[] Active {get;private set;}=[];
    public int Count=>waiting.Count+Active.Length;
    public long Due {get;private set;}
    public bool Paused {get;private set;}
    // Paused only because the service turned a request away before working on it. The next copy goes on with everything.
    public bool Held {get;private set;}
    public enum Added { Queued,Duplicate,Full }
    public bool Contains(Item item)=>Active.Concat(waiting).Any(x=>x.Vendor==item.Vendor && x.Raw==item.Raw);
    public Added Add(Item item,long now,bool batch){
        if(Contains(item))return Added.Duplicate;
        if(Count>=Capacity)return Added.Full;
        waiting.Add(item);
        Due=Math.Max(waiting.Count==1?0:Due,now+(item.Vendor?VendorOffer.QuietMs:batch?QuietMs:0));
        return Added.Queued;
    }
    public void Flush(){Due=0;Paused=Held=false;}
    // Alone, the refused group is forgotten and simply copied again. With others behind it nothing is lost, it goes first.
    public bool Refuse(Item[] owner){
        if(!Finish(owner,false,waiting.Count==0))return false;
        Held=Paused;
        return true;
    }
    public Item[] Take(long now,bool batch){
        if(Paused || Active.Length!=0 || waiting.Count==0 || (now<Due && waiting.Count<Capacity))return [];
        if(retry.Length!=0){
            Active=retry;retry=[];
            foreach(var item in Active)waiting.Remove(item);
            return Active;
        }
        var first=waiting[0];
        int chars=0;
        Active=waiting.Where(i=>i.Vendor==first.Vendor && (first.Vendor||i.Kind==first.Kind)).Take(first.Vendor?VendorOffer.Limit:batch?MaxBatch:1)
            .TakeWhile(i=>(chars+=i.Raw.Length)<=18000).ToArray();
        foreach(var i in Active)waiting.Remove(i);
        return Active;
    }
    public bool Finish(Item[] owner,bool success,bool attempted){
        if(owner.Length==0 || !ReferenceEquals(owner,Active))return false;
        Finish(success,attempted);
        return true;
    }
    public void Finish(bool success,bool attempted){
        if(Active.Length==0)return;
        if(!success && !attempted){retry=Active.ToArray();waiting.InsertRange(0,retry);}
        Active=[];
        Paused=!success && waiting.Count>0;
    }
    public int RemoveWorn(Profile p){
        int removed=waiting.RemoveAll(item=>!item.Vendor && Rules.InUse(p).Any(slot=>p.Gear.GetValueOrDefault(slot)==item.Raw && p.Sources.GetValueOrDefault(slot)!=AutoGear.Drop));
        if(removed>0)retry=retry.Where(waiting.Contains).ToArray();
        if(waiting.Count==0)Paused=Held=false;
        return removed;
    }
    public void PauseAfterSleep(bool attempted){
        if(Active.Length>0)Finish(false,attempted);
        Held=false;Paused=waiting.Count!=0;
    }
    public void ClearWaiting(){waiting.Clear();retry=[];Paused=Held=false;Due=0;}
    public void Reset(){ClearWaiting();Active=[];}
}

public sealed record LootReply(string Name,string Verdict,string Reason,string Gains,string Losses){
    public bool ProtectFromSale {get;init;}
    public string? LocalGuard {get;init;}
    // The item won, but something the player can still change keeps it off for now.
    public bool Waits {get;init;}
    // Why an item that won is not worn. It is the reason of the card, before anything the model writes.
    [System.Text.Json.Serialization.JsonIgnore] public string? Obstacle=>LocalGuard is {Length:>0}?LocalGuard:
        Verdict=="SAKLA" && Certainty!=null && Reason is not ("" or "-")?Reason:null;
    // The model contradicted the item or the recorded gear. Kept in history, never reused as an answer.
    public bool Inconsistent {get;init;}
    public string? SavedDisposal {get;init;}
    // Set only by a decision model. It writes no text, so Reason is empty unless the application has something to add.
    public double? Certainty {get;init;}
    // Nothing is recorded in the slot, so there is no comparison.
    public bool NeedsGear {get;init;}
    // The copied item is the one already equipped.
    public bool Worn {get;init;}
    // Settled by comparing the two items line by line. The model's share says nothing about it.
    public bool Counted {get;init;}
    // What to do with an item that is not worn.
    public Disposal? Out {get;init;}
    // Another find this verdict was given with, and the mark of the one that was tried. See Pairing.
    public Companion? With {get;init;}
    public string Tried {get;init;}="";
    internal static readonly Dictionary<string,string> Labels=new(){
        ["TAK"]="Bunu tak",["KORU"]="Üzerindeki kalsın",["KONTROL"]="Önce kontrol et",
        ["SAKLA"]="Sonraya sakla",["TAKILI"]="Zaten takılı",
        ["BUY"]="Satın al",["TEMP"]="Geçici yükseltme",["PASS"]="Satın alma",["VALUE"]="Alınabilir"
    };
    public string? ProviderId {get;init;}
    public string? Route {get;init;}
    public string? RequestId {get;init;}
    public string Conditions {get;init;}="";
    public string? ResponseLanguage {get;init;}
    public bool Unreadable {get;init;}
    public bool Local {get;init;}
    public bool TopPick {get;init;}
    public Evidence Evidence {get;init;}
    public string Slot {get;init;}="";
    public string Confidence=>Unreadable || Evidence==Evidence.Missing?Words.MissingData:
        Local && Evidence==Evidence.Verified?Words.Verified2:Words.Conditional;
    public string Source=>Cached?Words.Cached2:Local?Words.Local3:Provider.Find(ProviderId)?.Label??"ChatGPT";
    public int Candidate {get;init;}
    public string? Price {get;init;}
    public bool Vendor=>Price!=null;
    public long Milliseconds {get;init;}
    public bool Cached {get;init;}
    public string? Archive {get;init;}
    public bool Doctor {get;init;}
    public string Timing=>Milliseconds>0?(Milliseconds/1000d).ToString("0.0",Words.Culture)+Words.S:"";
    public string PriceLabel=>Price==""?Words.PriceUnknown:Words.Price(Price??"");
    public string Decision=>Doctor?Words.Nav[5]:Unreadable?Words.UnreadableReply:Verdict switch{
        "MATCH"=>Words.SameRecord,"LEVEL"=>Words.CannotEquipYet,"IDENTIFY"=>Words.IdentifyFirst,
        "GİY"=>Words.Equip,"SAT"=>Words.Sell,"PARÇALA"=>Words.Disenchant,
        "ATLA" or "GEÇ"=>Words.Skip,_=>Words.English?Words.EnglishLabels.GetValueOrDefault(Verdict,"Check first"):Labels.GetValueOrDefault(Verdict,"Önce kontrol et")
    };
    public string ActionHeadline=>DecisionHeadline.Format(this);
    public bool HasChanges=>!Unreadable && Verdict!="TAKILI" && (Gains!="" || Losses!="");
    static string Stat(string value)=>value.Trim() switch{"" or "?"=>Words.Unknown2,var s=>s};
    public string GainText=>Stat(Gains);
    public string LossText=>Stat(Losses);
    public string Body=>Decision+(Doctor?"":"    ·    "+Confidence)+(Vendor?"    ·    "+PriceLabel:"")+(Reason==""?"":Environment.NewLine+Reason)+(HasChanges?
        Environment.NewLine+Words.IfEquipped+Environment.NewLine+Words.Gains2+GainText+
        Environment.NewLine+Words.Losses2+LossText:"");
    public string Summary=>(TopPick?Words.TopPick3:"")+Name+"  /  "+Body;
}

public static class BatchPrompt {
    public static string Compose(Profile profile,IReadOnlyList<Item> items,ReviewLog? history=null)=>
        items.Count==1 && !items[0].Vendor ? ChatDraft.Compose(profile,items[0],null,history):ContextEngine.Compose(profile,items,null,history);
    static readonly Dictionary<string,string> Decisions=LootReply.Labels.ToDictionary(p=>p.Value,p=>p.Key,StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"),true));
    static string? Code(string label){
        if(Decisions.TryGetValue(label,out var code))return code;
        foreach(var pair in Words.EnglishLabels)
            if(pair.Value.Equals(label,StringComparison.OrdinalIgnoreCase))return pair.Key;
        if(LootReply.Labels.ContainsKey(label) || label is "GİY" or "GEÇ" or "ATLA" or "SAT" or "PARÇALA" or "İNCELE")return label;
        return null;
    }
    // Validate only actionable recommendations. Never infer a slot from the highest local score.
    public static LootReply Verify(Profile p,IReadOnlyList<Item> items,LootReply row)=>Verify(p,items,row,out _);
    internal static LootReply Verify(Profile p,IReadOnlyList<Item> items,LootReply row,out string target){
        target="";
        if(row.Unreadable)return row;
        LootReply Check(string why)=>row with{Verdict="KONTROL",Reason=why,LocalGuard=why,Gains="",Losses="",Evidence=Evidence.Missing};
        if(row.Candidate<1 || row.Candidate>items.Count)return Check(Words.ReplyDoesNotMatchThe);
        var item=items[row.Candidate-1];
        if(row.Name!=item.Name || row.Vendor!=item.Vendor)return Check(Words.ReplyDoesNotMatchThe);
        if(row.Verdict=="TAKILI"){
            bool same=Rules.InUse(p).Any(s=>p.Gear.GetValueOrDefault(s)==item.Raw && p.Sources.GetValueOrDefault(s)!=AutoGear.Drop);
            return same?row with{Verdict="MATCH",Reason=Words.SameItemTextAsEquipped,Gains="",Losses=""}:
                Check(Words.MatchUnverifiedCopyTheEquipped);
        }
        if(row.Verdict=="KONTROL" && (row.Gains=="?" || row.Losses=="?"))return row with{Evidence=Evidence.Missing};
        if(row.Verdict is "KORU" or "PASS" && (row.Gains=="?" || row.Losses=="?"))
            return Check(Words.VerifyMissingStatsAndEquipped);
        if(row.Verdict=="KORU" && !Slots.For(item.Kind).Any(s=>(Slots.Shared(s)||Slots.Set(s)==p.Set) &&
            p.Gear.ContainsKey(s) && p.Sources.GetValueOrDefault(s)!=AutoGear.Drop))
            return Check(Words.CopyEquippedGearInIts);
        if(row.Verdict is not ("TAK" or "GİY" or "BUY" or "TEMP" or "VALUE"))return row;
        if(!BuildFit.Matches(p,item))return Check(Words.ConflictsWithThePlanCheck(item.Kind));
        if(new BuildIntent(p).Conflict)return Check(Words.MainSkillConflictsWithBuild);
        if(item.Unidentified)return Check(Words.MissingModifiersFor(item.Name));
        var slots=Slots.For(item.Kind).Where(s=>Slots.Shared(s)||Slots.Set(s)==p.Set).ToArray();
        if(row.Slot!=""){
            // A structured reply names its slot in a field. The explanation may mention other slots freely.
            slots=slots.Where(s=>s==row.Slot).ToArray();
        }else{
            bool Named(string name)=>Regex.IsMatch(row.Reason,@"(?<!\p{L})"+Regex.Escape(name)+@"(?!\p{L})",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            if(slots.Any(s=>!Slots.Shared(s)) && (Named(p.Set=="I"?"Set II":"Set I") ||
               Slots.For(item.Kind).Any(s=>!Slots.Shared(s) && Slots.Set(s)!=p.Set && Named(s))))
                return Check(Words.SuggestedSlotDoesNotMatch(p.Set));
            if(slots.Length>1){
                var named=slots.Where(s=>Named(s) ||
                    (!Slots.Shared(s) && row.Reason.Contains(s.Split(' ')[0]+" Hand",StringComparison.OrdinalIgnoreCase))).ToArray();
                if(named.Length==0)named=slots.Where(s=>p.At(s) is Item old && Named(old.Name)).ToArray();
                if(named.Length!=1)return Check(Words.AmbiguousSlotForVerify(item.Name,string.Join(Words.English?" or ":" veya ",slots)));
                slots=named;
            }
        }
        if(slots.Length!=1)return Check(Words.ActiveSlotNotVerified);
        var slot=slots[0];
        if(p.At(slot) is not Item current || current.Unidentified || p.Sources.GetValueOrDefault(slot)==AutoGear.Drop)
            return Check(Words.CopyEquippedGearToVerify(slot));
        // What stays an obstacle whatever the character gains is the first thing to say.
        if(Loadout.Lasting(p,item,slot) is {Length:>0} lasting)return Check(lasting);
        // Without a recorded level the requirement is written on the card, it does not turn a two sided verdict around.
        if(item.Level>(p.EffectiveLevel>0?p.EffectiveLevel:current.Level) && !(p.EffectiveLevel==0 && row.Certainty!=null))
            return Check(p.EffectiveLevel>0?Words.LevelShort(item.Name,item.Level,p.EffectiveLevel):Words.RequiresLevelVerifyCharacterLevel(item.Name,item.Level));
        // The game marks what the character lacks, also when no value was ever typed in. Gold is not spent on such an offer.
        if(item.Vendor && row.Certainty!=null && ItemFacts.Short(p,item,slot).Where(m=>m.Have==null).ToArray() is {Length:>0} marked)
            return Check(Words.OfferNotMet(item.Name,[..marked.Select(m=>(m.Key,m.Need))]));
        bool attrUnverified=p.SheetDerived || p.SheetAt==null || p.SheetLevel>p.EffectiveLevel || LiveBuild.SlotsFor(p).Any(s=>p.Sources.GetValueOrDefault(s)==AutoGear.Drop);
        // A decision model gives a two sided verdict. Only a known obstacle may turn it around, a missing total may not.
        // Requirements that could not be checked are written on the card, see ItemFacts.Unchecked.
        bool firm=row.Certainty!=null;
        // Totals carried over a confirmed swap are counted, not guessed. They were skipped here, so a ring could switch off a skill.
        if(firm && attrUnverified && Item.Attr.Any(k=>ResistanceRisk.Known(p,k)))attrUnverified=false;
        foreach(string key in Item.Attr){
            double own=Rules.Own(p,current,slot,key),delta=Rules.Own(p,item,slot,key)-own;
            int need=Rules.Asked(p,item,slot).GetValueOrDefault(key);
            if(delta>=0 && need<=Rules.Asked(p,current,slot).GetValueOrDefault(key))continue;
            string name=ChatDraft.StatName(key);
            if(!p.Totals.TryGetValue(key,out int total) || attrUnverified){
                if(firm)continue;
                return Check(Words.VerifyCurrentBeforeReplacing(slot,name));
            }
        }
        // With something else coming off, HandSwap.Guard says so and names the same values.
        var halts=HandSwap.Falls(p,item,slot)!=null?[]:Halt.Told(Halt.Swap(p,item,slot,firm));
        if(halts.Count>0)return Check(Words.Halted(halts,p.SheetLevel<p.EffectiveLevel?p.SheetLevel:0));
        var gaps=new List<(string,int,int)>();
        foreach(string key in Item.Res)
            if(Rules.Own(p,item,slot,key)-Rules.Own(p,current,slot,key) is <0 and var less){
                if(!ResistanceRisk.Known(p,key)){
                    if(firm)continue;
                    if(gaps.Count>0)break;
                    return Check(Words.ConfirmUncappedBeforeChanging(slot,ChatDraft.StatName(key)));
                }
                // A confirmed sheet is judged in SwapProjection, after requirements.
                int total=p.Totals[key],after=(int)Math.Floor(total+less);
                if(p.Estimated && ResistanceRisk.Loses(p,key,total,after,!firm) && !ResistanceRisk.Shifted(p,key,k=>Rules.Own(p,item,slot,k)-Rules.Own(p,current,slot,k)))gaps.Add((key,total,after));
            }
        if(gaps.Count>0)return Check(ResistanceRisk.Tell(p,gaps,reserve:!firm));
        if(row.Gains=="?" || row.Losses=="?")return Check(Words.UnverifiedGainsOrLossesFor(slot));
        target=slot;
        return row;
    }
    public static LootReply[] Parse(IReadOnlyList<Item> items,string text){
        var parts=Regex.Split(text.Replace("**","").Replace("＠","@"),@"(?=@[0-9]+\b)").Select(t=>t.Trim()).Where(t=>t.StartsWith('@')).ToArray();
        var used=new HashSet<int>();
        var rows=new List<LootReply>();
        foreach(var part in parts){
            var match=Regex.Match(part,@"^@(\d+)\s*[:.)-]?\s*(.*)$",RegexOptions.Singleline);
            if(!match.Success || !int.TryParse(match.Groups[1].Value,out int n) || n<1 || n>items.Count || !used.Add(n))continue;
            var fields=match.Groups[2].Value.ReplaceLineEndings("\n").Split(new[]{"//","\n"},StringSplitOptions.TrimEntries);
            if(fields.Length!=4 || fields.Any(string.IsNullOrWhiteSpace) || part.Length>550)continue;
            var code=Code(fields[0].Trim((char)8220,(char)8221,(char)34).TrimEnd('.','!',':').Trim());
            if(code==null)continue;
            var item=items[n-1];
            bool shopping=code is "BUY" or "TEMP" or "PASS" or "VALUE";
            if(code!="KONTROL" && shopping!=item.Vendor)continue;
            if(code=="BUY" && item.Price=="")code="VALUE";
            rows.Add(new(item.Name,code,fields[1],fields[2],fields[3]){Candidate=n,Price=item.Vendor?item.Price:null});
        }
        if(rows.Count!=items.Count || parts.Length!=items.Count)
            return [new LootReply(items.Count==1?items[0].Name:Words.Items3(items.Count),"KONTROL",
                Words.CouldNotMatchReplyTo,"",""){Unreadable=true}];
        return rows.ToArray();
    }
}

public sealed class ReadingClock {
    readonly long milliseconds;
    public ReadingClock(long duration){milliseconds=Remaining=duration;}
    public long Remaining {get;private set;}
    // Do not expire a card because Windows slept, changed monitors or blocked the UI thread.
    public static long Elapsed(long now,long last)=>Math.Clamp(now-last,0,250);
    public bool Advance(long delta,bool paused){
        if(milliseconds==0 || paused)return false;
        Remaining=Math.Max(0,Remaining-Math.Max(0,delta));
        return Remaining==0;
    }
}
