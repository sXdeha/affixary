namespace Lens;

// Only format application-owned classic advice. Item text, player input and model replies pass through untouched.
internal static class LocalText {
    internal static string Advice(Advice a,Result r)=>a.Action switch{
        "EQUIP"=>a.Slot+"   /   "+Theme.FitSummary(r),
        "CHECK UPGRADE"=>a.Slot+"   /   "+Note(r.Reason),
        _=>Note(a.Why)
    };
    internal static string Note(string text){
        if(Words.English)return text;
        if(text.Contains(" falls from ",StringComparison.Ordinal))return text.Replace(" falls from ","   ").Replace(" to "," → ");
        if(text.StartsWith("Wrong item type for ",StringComparison.Ordinal))return "Bu eşya türü plana uymuyor   /   "+text["Wrong item type for ".Length..];
        if(text.StartsWith("Check level ",StringComparison.Ordinal))return "Gereken Level "+text["Check level ".Length..].Replace(". Worn gear only establishes level ",". Ekipmana göre en az Level ");
        if(text.StartsWith("Check ",StringComparison.Ordinal) && text.EndsWith(" without the old item.",StringComparison.Ordinal))
            return "Mevcut eşya olmadan gereksinimi kontrol et   /   "+text[6..^" without the old item.".Length];
        if(text.StartsWith("Check gems at ",StringComparison.Ordinal))return "Gem gereksinimlerini kontrol et   /   "+text["Check gems at ".Length..];
        if(text.StartsWith("Loses ",StringComparison.Ordinal))return "Kayıp   /   "+text["Loses ".Length..].Replace(". Enter uncapped total.",". Uncapped toplamı gir.")
            .Replace(". Check requirements.",". Gereksinimleri kontrol et.").Replace(". Check skill damage.",". Skill hasarını kontrol et.");
        if(text.StartsWith("Upgrade for ",StringComparison.Ordinal))return "Yükseltme   /   "+text["Upgrade for ".Length..];
        if(text.StartsWith("Current gear scores higher.",StringComparison.Ordinal))return "Takılı eşyanın puanı daha yüksek."+text["Current gear scores higher.".Length..];
        if(text.StartsWith("Unscored: ",StringComparison.Ordinal))return "Puanlanamadı   /   "+text["Unscored: ".Length..];
        if(text.StartsWith("Current unscored: ",StringComparison.Ordinal))return "Takılı eşyada puanlanamadı   /   "+text["Current unscored: ".Length..];
        if(text.StartsWith("Record the worn item for ",StringComparison.Ordinal))return "Önce takılı eşyayı kaydet   /   "+text["Record the worn item for ".Length..].Replace(" first.","");
        if(text.StartsWith("Check pairing with ",StringComparison.Ordinal))return "Silah eşleşmesini kontrol et   /   "+text["Check pairing with ".Length..];
        if(text.StartsWith("Requires level ",StringComparison.Ordinal))return "Gereken Level "+text["Requires level ".Length..].Replace("You are level ","Güncel Level ");
        if(text.StartsWith("Needs ",StringComparison.Ordinal))return "Gereken   /   "+text["Needs ".Length..].Replace("Only ","Mevcut eşyayı çıkarınca ").Replace(" without old gear.", " kalır.");
        if(text.StartsWith("Other gear needs ",StringComparison.Ordinal))return "Diğer ekipmanın gereksinimi   /   "+text["Other gear needs ".Length..];
        return text switch{
            "No clear gain in modelled stats."=>"Ölçülen statlarda belirgin kazanç yok.",
            "Current slot inferred from drop."=>"Slot kaydı tahmini.",
            "Verify the inferred slot first."=>"Önce tahmini slotu doğrula.",
            "Check reserved Spirit before switching."=>"Önce ayrılmış Spirit miktarını kontrol et.",
            "Inactive set. Switch sets and check totals first."=>"Bu set etkin değil. Önce seti değiştir ve toplamları doğrula.",
            "Unique mechanics and market value need review."=>"Unique etkilerini ve market değerini kontrol et.",
            "Dual wield rules need review."=>"Dual Wield gereksinimlerini kontrol et.",
            "Check the main skill and weapon type."=>"Ana skill ve silah türünü doğrula.",
            "Lower weapon DPS. Check skill damage."=>"Weapon DPS düşüyor. Skill hasarını kontrol et.",
            "Elemental split unavailable."=>"Elemental Damage dağılımı bilinmiyor.",
            "Unidentified modifiers."=>"Modifier bilgisi eksik.",
            "Upgrade depends on conditional effects."=>"Yükseltme koşullu etkilere bağlı.",
            _=>text
        };
    }
}
