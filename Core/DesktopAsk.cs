namespace Lens;

public static class DesktopAsk {
    public const string Title="Build önerisi";
    public static bool Target(string document,bool header,bool project)=>document==Title && header && project;
    public readonly record struct Button(string Name,bool Enabled,bool Visible);
    public static bool IsSend(string label)=>label.Trim() is "Send" or "Send message" or "Send prompt" or "Gönder" or "Mesaj gönder";
    public static bool Empty(string text)=>text.All(c=>char.IsWhiteSpace(c) || c is '\u200b' or '\ufeff' or '\u2060' or '\u200e' or '\u200f');
    public static string? BlockReason(string text,IEnumerable<Button> controls,bool beforeWrite){
        if(beforeWrite && !Empty(text))
            return "ChatGPT draft present. Text left unchanged.";
        foreach(var button in controls){
            var n=button.Name.Trim();
            if(n.StartsWith("Remove attachment",StringComparison.OrdinalIgnoreCase) ||
               n.StartsWith("Remove file",StringComparison.OrdinalIgnoreCase) ||
               n.StartsWith("Eki kaldır",StringComparison.OrdinalIgnoreCase) || n.StartsWith("Dosyayı kaldır",StringComparison.OrdinalIgnoreCase))
                return "ChatGPT attachment present.";
            if(!button.Visible || !button.Enabled)continue;
            if(n is "Stop" or "Stop generating" or "Stop streaming" or "Stop response" or "Durdur" or "Yanıtı durdur")
                return "ChatGPT is still responding.";
            if(beforeWrite && IsSend(n))return "Send is active. Check ChatGPT draft.";
        }
        return null;
    }
    public static bool Active(bool cancelled,long elapsed,bool sourceOpen)=>!cancelled && elapsed>=0 && elapsed<27000 && sourceOpen;
    public static bool Duplicate(string? last,string current,long elapsed)=>last==current && elapsed<60000;
    // Chromium may flatten editor paragraphs, or expose blank lines and NBSPs.
    public static string EditorText(string text)=>string.Join("  |  ",text.ReplaceLineEndings("\n").Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries));
    static string Normal(string text)=>string.Join(" ",text.Trim('\u200b','\ufeff','\u2060').Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
    public static bool Matches(string expected,string actual)=>Normal(expected)==Normal(actual);
    public static string? PendingTag(string draft,string actual){
        var tag=System.Text.RegularExpressions.Regex.Match(actual,@"\[(EL[a-f0-9]{10})\]").Groups[1].Value;
        if(tag.Length!=12)return null;
        var request=Request(draft,tag);
        return Matches(request,actual) || Matches(EditorText(request),actual)?tag:null;
    }
    public static string Request(string draft,string tag)=>
        draft.StartsWith("PoE 2. [EN]",StringComparison.Ordinal) || draft.StartsWith(VendorOffer.Prefix+" [EN]",StringComparison.Ordinal)
        ?draft+$"\r\n\r\n[{tag}] "+Prompts.EnglishFormat(VendorOffer.IsDraft(draft))
        :draft+
        $"\r\n\r\n[{tag}] ile başla, [SON] ile bitir. Her özgün @numarası için tek satır, en çok 400 karakter. Başka @ kullanma. "+
        (VendorOffer.IsDraft(draft)?VendorOffer.Format:
        "Biçim: @1 Bunu tak // slot, eylem ve neden // kazanç // kayıp. Karar seçenekleri: Bunu tak, Üzerindeki kalsın, Önce kontrol et, Sonraya sakla, Zaten takılı. ")+
        "Her satırda üç // kullan. Adaya geçiş farklarını işaretsiz ve birimli yaz. Resistance farkı puan olsun. Bilinmiyorsa ?, fark yoksa Yok. Markdown kullanma.";
    public static string? Answer(string text,string tag){
        string start="["+tag+"]";
        if(!text.TrimStart().StartsWith(start,StringComparison.Ordinal))return null;
        text=text.TrimStart()[start.Length..];
        int end=text.IndexOf("[SON]",StringComparison.Ordinal);
        if(end<1 || end>6500)return null;
        string result=string.Join(" ",text[..end].Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
        return result.Length>0 ? result.Replace(" // ",Environment.NewLine):null;
    }
}
