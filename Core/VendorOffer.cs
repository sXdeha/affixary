using System.Text;
using System.Text.RegularExpressions;
namespace Lens;

public static class VendorOffer {
    public const int Limit=12;
    public const long QuietMs=3500;
    public const string Prefix="PoE 2 / Vendor Mode";
    public static bool IsDraft(string draft)=>draft.StartsWith(Prefix,StringComparison.Ordinal);
    public const string Format="Her satırda tam üç // ayırıcı kullan. Biçim: @1 Satın al // hangi slot için ne yapmalıyım ve fiyatına değer mi // kazanacaklarım // kaybedeceklerim. "+
        "Karar ifadeleri: Fiyatına değen kalıcı yükseltme için “Satın al”, fiyat yoksa güçlü öneri için “Alınabilir”, kısa süreli fayda için “Geçici yükseltme”, değmezse “Satın alma”, eksik bilgi kararı etkiliyorsa “Önce kontrol et”. ";
    static readonly Regex Cost=new(@"^(?:Purchase (?:Price|Cost)|Buy Price|Price|Cost|Costs|Vendor Price)(?:\s*:\s*|\s+)(?<amount>(?:\d{1,3}(?:[., \u00a0\u202f]\d{3})+|\d{1,10}))\s*(?:x\s*)?Gold\s*$",
        RegexOptions.CultureInvariant|RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(100));
    static readonly Regex Header=new(@"^(?:Purchase (?:Price|Cost)|Buy Price|Price|Cost|Costs|Vendor Price)\s*:$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    // How many lines from here state the price, 0 when they do not. The price may stand on the line below its title.
    internal static int CostLines(string[] lines,int at)=>Cost.IsMatch(lines[at])?1:
        Header.IsMatch(lines[at]) && at+1<lines.Length && Cost.IsMatch(lines[at]+" "+lines[at+1])?2:0;
    internal static bool OnlyCost(string suffix){
        string price=string.Join(" ",suffix.ReplaceLineEndings("\n").Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Where(l=>!l.StartsWith("-----")));
        return Cost.IsMatch(price);
    }
    public static string Price(string raw){
        var lines=raw.ReplaceLineEndings("\n").Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        string result="";
        for(int i=0;i<lines.Length;i++){
            var line=lines[i];
            if(line.EndsWith(':') && i+1<lines.Length)line+=" "+lines[i+1];
            var match=Cost.Match(line);
            if(!match.Success)continue;
            string digits=new string(match.Groups["amount"].Value.Where(char.IsAsciiDigit).ToArray());
            if(!long.TryParse(digits,out long value)||value>9999999999L)return "";
            string normalized=value.ToString("N0",System.Globalization.CultureInfo.GetCultureInfo("tr-TR"))+" Gold";
            if(result!="" && result!=normalized)return "";
            result=normalized;
        }
        return result;
    }
    public static string Compose(Profile profile,IReadOnlyList<Item> items,ReviewLog? history=null)=>
        ContextEngine.Compose(profile,items,null,history,true);

}
