using System.Text.RegularExpressions;
using System.Text;

namespace Lens;
public record LevelEvent(string Character,string Class,int Level);
public sealed class ProgressLog
{
    static readonly Regex LevelLine=new(@"^\d{4}/\d\d/\d\d \d\d:\d\d:\d\d \d+ [a-fA-F0-9]+ \[INFO Client \d+\] : ([\p{L}\p{M}_]{1,48}) \(([A-Za-z ']+)\) is now level (\d{1,3})\.?$",RegexOptions.CultureInvariant);
    static readonly Regex ZoneLine=new(@"^\d{4}/\d\d/\d\d \d\d:\d\d:\d\d \d+ [a-fA-F0-9]+ \[DEBUG Client \d+\] Generating level \d+ area ""([a-zA-Z0-9_]{1,64})"" with seed \d+$");
    readonly Dictionary<string,LevelEvent> levels=new(StringComparer.OrdinalIgnoreCase);
    public string LastZone{get;private set;}="";
    public string ZoneText {
        get {
            var m=Regex.Match(LastZone,@"^G([1-4])_(.+)$");
            if(!m.Success)return LastZone.Replace('_',' ');
            return "Act "+m.Groups[1].Value+"   /   "+(m.Groups[2].Value=="town"?"Town":LastZone);
        }
    }
    public void Feed(string line){
        if(line.Length>480)return;
        if(line.Contains(" is now level ")){
            var m=LevelLine.Match(line);
            if(!m.Success || !int.TryParse(m.Groups[3].Value,out var n)||n<1||n>100)return;
            var e=new LevelEvent(m.Groups[1].Value,m.Groups[2].Value,n);
            if(!levels.TryGetValue(e.Character,out var prior) || e.Level>=prior.Level)levels[e.Character]=e;
        }else if(line.Contains("Generating level ")){
            var m=ZoneLine.Match(line);
            if(m.Success)LastZone=m.Groups[1].Value;
        }
    }
    public ProgressLog Snapshot(){
        var copy=new ProgressLog{LastZone=LastZone};
        foreach(var item in levels)copy.levels.Add(item.Key,item.Value);
        return copy;
    }
    public LevelEvent? Match(Profile p){
        bool ClassMatches(LevelEvent e)=>e.Class.Equals(p.Class,StringComparison.OrdinalIgnoreCase) ||
            e.Class.Equals(p.Ascendancy,StringComparison.OrdinalIgnoreCase);
        if(levels.TryGetValue(p.Name,out var exact))return ClassMatches(exact)?exact:null;
        if(!p.Name.Equals(p.Class,StringComparison.OrdinalIgnoreCase))return null;
        var choices=levels.Values.Where(ClassMatches).Take(2).ToArray();
        return choices.Length==1?choices[0]:null;
    }
    // Only commit complete lines. Limit the initial read and ignore chat and partial writes.
    long offset,created;
    public bool Poll(string path){
        using var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,32768,FileOptions.SequentialScan);
        var stamp=File.GetCreationTimeUtc(path).Ticks;
        long end=fs.Length;
        bool reset=created!=stamp||end<offset;
        if(reset){created=stamp;offset=0;levels.Clear();LastZone="";}
        if(end==offset)return reset;
        const int max=8*1024*1024;
        bool skip=end-offset>max;
        if(skip)offset=end-max;
        fs.Position=offset;
        byte[] buffer=new byte[32768];
        var line=new byte[1024];
        int used=0;bool changed=reset;
        while(fs.Position<end){
            int read=fs.Read(buffer,0,(int)Math.Min(buffer.Length,end-fs.Position));
            if(read<=0)break;
            for(int j=0;j<read;j++){
                byte b=buffer[j];
                if(b==10){
                    var bytes=line.AsSpan(0,used);
                    if(!skip && (bytes.IndexOf(" is now level "u8)>=0||bytes.IndexOf("Generating level "u8)>=0)){
                        Feed(Encoding.UTF8.GetString(bytes).TrimEnd('\r'));changed=true;
                    }
                    offset=fs.Position-read+j+1;used=0;skip=false;
                }else if(used==line.Length)skip=true;
                else line[used++]=b;
            }
        }
        return changed;
    }
}
