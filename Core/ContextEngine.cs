using System.Text;
namespace Lens;

internal static class ContextEngine {
    internal static string Compose(Profile p,IReadOnlyList<Item> items,string? worn,ReviewLog? history,bool shopping=false,UniversalRequest? request=null,bool anonymous=false){
        bool vendor=shopping||items[0].Vendor;
        var b=new StringBuilder(request==null?2048:4096);
        var build=new LiveBuild(p,true,request!=null || anonymous,items);
        if(vendor){
            b.AppendLine(Prompts.VendorPrefix+" · "+items.Count+Prompts.ItemsRankTheBestPurchase);
            b.AppendLine(ChatDraft.LanguageRule);
            b.AppendLine(Prompts.ChooseAtMostOneMeaningful);
            if(items.Count>1){
                var groups=items.Select((item,index)=>(item,index)).GroupBy(x=>string.Join("/",Slots.For(x.item.Kind).Where(s=>Slots.Shared(s)||Slots.Set(s)==p.Set)));
                foreach(var group in groups)b.AppendLine(group.Key+Prompts.Candidates+string.Join(", ",group.Select(x=>x.index+1))+".");
            }
        }else if(worn!=null)b.AppendLine(Prompts.PoEENGiveTwoUpgrade(worn)+ChatDraft.LanguageRule);
        else b.AppendLine("PoE 2. "+ChatDraft.PlainAdvice);
        b.Append(build.Context);
        bool hands=items.Any(i=>!Slots.Shared(Slots.For(i.Kind)[0]));
        string[] slots=items.SelectMany(i=>Slots.For(i.Kind)).Where(Slots.Shared)
            .Concat(hands?["Main "+p.Set,"Off "+p.Set]:Array.Empty<string>()).Distinct().ToArray();
        if(items.Count>1)b.AppendLine(Prompts.CompareTogetherAnswerEveryCandidate);
        if(hands)b.AppendLine(Prompts.CheckBothHandsDistinguishWeapon);
        if(items.Any(i=>i.Kind=="Ring"))b.AppendLine(Prompts.DistinguishRingLAndRing);
        b.AppendLine(Prompts.UseActualRollsExcludeEach);
        if(worn==null){
            history?.AppendRelevant(b,p,items,request);
            foreach(string slot in slots){
                if(!build.Worn.TryGetValue(slot,out var recorded) || p.Sources.GetValueOrDefault(slot)==AutoGear.Drop)continue;
                var latest=p.Changes.FirstOrDefault(c=>c.Slot==slot);
                if(latest?.Before!=null && latest.After==recorded.Name && latest.Before!=latest.After &&
                    !items.Any(i=>p.LastRemovedRaw.GetValueOrDefault(slot)==i.Raw || p.Undo.Any(u=>u.Slot==slot && u.Before==i.Raw)))
                    b.AppendLine(Prompts.LastChangeTo(slot,latest.Before,recorded.Name));
            }
        }
        foreach(var slot in slots){
            if(slot==worn)continue;
            b.Append(Prompts.Equipped).Append(slot);
            if(!build.Worn.TryGetValue(slot,out var item)){b.AppendLine(Prompts.Unknown);continue;}
            if(p.Sources.GetValueOrDefault(slot)==AutoGear.Drop)b.Append(Prompts.InferredUnverified);
            int same=-1;
            for(int n=0;n<items.Count;n++)if(items[n].Raw==item.Raw){same=n;break;}
            if(same>=0)b.AppendLine(Prompts.MatchesCandidate(same+1));
            else b.AppendLine().AppendLine(item.Raw);
        }
        for(int n=0;n<items.Count;n++){
            var item=items[n];
            b.AppendLine(vendor?Prompts.VendorCost(n+1)+Prompts.VendorPrice(item.Price):
                worn==null?Prompts.Candidate(n+1):Prompts.EquippedItem(worn));
            b.AppendLine(item.Raw);
            if(worn!=null)continue;
            foreach(string slot in Slots.For(item.Kind)){
                if(!slots.Contains(slot)||!build.Worn.TryGetValue(slot,out var current)||current.Unidentified||item.Unidentified)continue;
                if(item.Raw==current.Raw){if(items.Count>1)b.AppendLine(Prompts.IdenticalText(slot));}
                else if(p.Sources.GetValueOrDefault(slot)!=AutoGear.Drop){
                    if(!vendor)ChatDraft.AppendChanges(b,item,current,slot);
                    string projection=SwapProjection.For(p,slot,item).Context();
                    if(projection!="")b.Append("Sheet ").Append(slot).Append(": ").AppendLine(projection);
                }
            }
            foreach(string slot in Slots.For(item.Kind))if(slots.Contains(slot))ItemFacts.Append(b,p,item,slot);
        }
        while(b.Length>0 && char.IsWhiteSpace(b[^1]))b.Length--;
        request?.AppendFormat(b,p);
        return b.ToString();
    }
}
