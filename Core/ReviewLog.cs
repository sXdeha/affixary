using System.Security.Cryptography;
using System.Text;
using System.Text.Json;


namespace Lens;

public record ReviewEntry(Guid Request,string Build,string Query,int Count,DateTimeOffset When,LootReply Reply){
    public string Kind {get;init;}="";
}

public sealed class ReviewLog {
    public const int Limit=50;
    readonly List<ReviewEntry> rows=[];
    public IReadOnlyList<ReviewEntry> Rows=>rows;
    readonly string file;
    readonly Guid owner;
    byte[]? expected;
    public bool Available {get;private set;}=true;
    public ReviewLog(string folder,Guid profile){
        owner=profile;
        file=Path.Combine(folder,$"reviews-{profile:N}.json");
        Recover();
        if(!File.Exists(file))return;
        try{
            expected=SafeFile.Read(file);
            var data=JsonSerializer.Deserialize<ReviewEntry[]>(Encoding.UTF8.GetString(expected).TrimStart('\uFEFF'))??throw new JsonException();
            if(data.Length>Limit || data.Any(r=>r is not {Reply:{Name:not null,Verdict:not null,Reason:not null,Gains:not null,Losses:not null,Unreadable:false},Count:>0 and <=VendorOffer.Limit}))throw new JsonException();
            rows.AddRange(data);
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){
            Available=false;
        }
    }
    // A crash between writing and renaming leaves the temporary file behind. The renamed file is always complete,
    // so the leftover is set aside. It is used only when no history was ever finished and it can be read.
    void Recover(){
        string left=file+".tmp";
        if(!File.Exists(left))return;
        try{
            if(!File.Exists(file)){
                try{
                    if(JsonSerializer.Deserialize<ReviewEntry[]>(Encoding.UTF8.GetString(File.ReadAllBytes(left)).TrimStart('\uFEFF'))!=null){File.Move(left,file);return;}
                }catch(JsonException){ }
            }
            File.Move(left,file+".unfinished",true);
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Available=false;}
    }
    static string Digest(object value)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
    // Dates of identical slot rechecks and private notes have no bearing on comparison.
    public static string BuildKey(Profile p)=>Digest(new{
        version=30,spare=Fit.Spare(p),gems=p.Skills.Select(p.SeenNow),pool=p.Carried.OrderBy(x=>x.Key,StringComparer.Ordinal),phase=p.TargetBuild?.ResolveProgression(p),p.Act,p.Focus,p.SelectedSkill,p.SheetLevel,p.SheetAt,p.MemoryId,p.Class,p.Ascendancy,Plan=p.PlanPending?null:p.PlanKey,p.Set,p.EffectiveLevel,p.Estimated,p.Cap,
        target=p.TargetBuild is {HasData:true} tb?tb.Digest():null,
        stats=p.Totals.OrderBy(x=>x.Key,StringComparer.Ordinal),skills=p.Skills.OrderBy(x=>x.Name,StringComparer.Ordinal).Select(Gem.Identity),
        gear=LiveBuild.SlotsFor(p).Select(slot=>new{slot,raw=p.Gear.GetValueOrDefault(slot),source=p.Sources.GetValueOrDefault(slot)})
    });
    static string QueryKey(IReadOnlyList<Item> items)=>Digest(items.Select(i=>new{i.Vendor,i.Raw}));
    public bool Record(Profile p,IReadOnlyList<Item> items,IReadOnlyList<LootReply> results)=>Enter(p,items,results) && Saved();
    // The rows stand at once. The file is written beside the caller, who asks Saved when there is time to wait for it.
    Task<bool> writing=Task.FromResult(true);
    public Task<bool> Written=>writing;
    public bool Saved()=>writing.GetAwaiter().GetResult();
    public bool Enter(Profile p,IReadOnlyList<Item> items,IReadOnlyList<LootReply> results){
        Saved();
        if(!Available || owner!=p.MemoryId || items.Count==0 || items.Count>VendorOffer.Limit || results.Count!=items.Count || results.Any(r=>r.Unreadable || r.Doctor || r.Cached || r.Archive!=null) ||
            !results.Select(x=>x.Candidate).Order().SequenceEqual(Enumerable.Range(1,items.Count)))return false;
        foreach(var row in results){
            var item=items[row.Candidate-1];
            if(row.Name!=item.Name || row.Price!=(item.Vendor?item.Price:null))return false;
        }
        var request=Guid.TryParseExact(results[0].RequestId,"N",out var uid)?uid:Guid.NewGuid();
        var build=BuildKey(p);var query=QueryKey(items);var when=DateTimeOffset.Now;
        rows.InsertRange(0,results.Select(x=>new ReviewEntry(request,build,query,items.Count,when,x.Verdict is "SAT" or "PARÇALA" ? x with { SavedDisposal=DecisionHeadline.FormatDisposal(items[x.Candidate-1],x.Verdict,true) } : x){Kind=items[x.Candidate-1].Kind}));
        if(rows.Count>Limit)rows.RemoveRange(Limit,rows.Count-Limit);
        var all=rows.ToArray();writing=Task.Run(()=>Persist(all));
        return true;
    }
    static readonly JsonSerializerOptions options=new(){IgnoreReadOnlyProperties=true};
    // Puts one record into words and forgets it, so the first real one does not wait for the code.
    public static void Warm(Profile p,Item item,LootReply[] replies){
        string build=BuildKey(p);
        _=JsonSerializer.SerializeToUtf8Bytes(replies.Select(r=>new ReviewEntry(Guid.NewGuid(),build,QueryKey([item]),1,DateTimeOffset.Now,r){Kind=item.Kind}).ToList(),options);
    }
    bool Persist(ReviewEntry[] rows){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var data=JsonSerializer.SerializeToUtf8Bytes(rows,options);
            if(expected==null ? File.Exists(file) : !File.Exists(file) || !expected.AsSpan().SequenceEqual(SafeFile.Read(file))){
                Available=false;return false;
            }
            SafeFile.Write(file,data,expected!=null,file+".tmp");expected=data;
            return true;
        // A locked file is no reason to end the history. The next reply writes these rows too.
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return false;}
    }
    public bool Clear(){
        Saved();
        try{
            if(Directory.Exists(Path.GetDirectoryName(file)))foreach(string end in new[]{".unfinished",".tmp",""})SafeFile.Patient(()=>{File.Delete(file+end);return true;});
            rows.Clear();expected=null;Available=true;return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return false;}
    }
    // Do not put arbitrary old model responses into a new prompt. Only bounded labels and matching kinds.
    internal void AppendRelevant(StringBuilder text,Profile p,IReadOnlyList<Item> items,UniversalRequest? request=null){
        if(!Available || owner!=p.MemoryId || rows.Count==0)return;
        string? key=request?.Build;
        int used=0;
        foreach(var entry in rows){
            var row=entry.Reply;
            if(request!=null && row.Route!=request.Route)continue;
            if(entry.Kind is null or "" || row.Unreadable || row.Verdict is not ("TAK" or "KORU" or "BUY" or "PASS" or "TEMP") ||
                row.Vendor!=items[0].Vendor || !items.Any(i=>i.Kind==entry.Kind) || items.Any(i=>i.Name==row.Name) ||
                entry.Build!=(key??=BuildKey(p)) || row.Name.Length>64 || row.Name.Any(c=>char.IsControl(c)||c=='@'))continue;
            if(used++==0)text.Append(Prompts.PriorAdviceForThisBuild);
            else text.Append(", ");
            text.Append(row.Name).Append(" (").Append(Prompts.Decision(row)).Append(')');
            if(used==2)break;
        }
        if(used>0)text.AppendLine(".");
    }
    public LootReply[] Find(Profile p,IReadOnlyList<Item> items,string? responseLanguage=null,string? route=null){
        if(!Available || owner!=p.MemoryId || items.Count==0 || rows.Count==0)return [];
        var query=QueryKey(items);string? build=null;
        var hit=rows.FirstOrDefault(r=>(route==null || r.Reply.Route==route) && r.Query==query && r.Count==items.Count && r.Build==(build??=BuildKey(p)) &&
            (responseLanguage==null || r.Reply.Local || (r.Reply.ResponseLanguage??"tr")==responseLanguage));
        if(hit==null)return [];
        var group=rows.Where(r=>r.Request==hit.Request && r.Build==build && r.Query==query).Select(r=>r.Reply).ToArray();
        if(route!=null && group.Any(r=>r.Route!=route) || group.Any(r=>responseLanguage!=null && !r.Local && (r.ResponseLanguage??"tr")!=responseLanguage) ||
            !group.Select(r=>r.Candidate).Order().SequenceEqual(Enumerable.Range(1,items.Count)) ||
            group.Any(r=>r.Name!=items[r.Candidate-1].Name || r.Vendor!=items[r.Candidate-1].Vendor || r.Vendor && r.Price!=items[r.Candidate-1].Price || r.Unreadable || r.Inconsistent))return [];
        return group.Select(r=>r with{Cached=true}).ToArray();
    }
}
