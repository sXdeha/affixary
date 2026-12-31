namespace Lens;
// Words of the local helpers added in 1.14.0.
public static partial class Words
{
    public static string PobSet(string open, int count) => English
        ? $"This code holds {count} setups. The one open in it was used: {open}."
        : $"Bu kodda {count} kurulum var. Kodda açık olan alındı: {open}.";
    public static string PobProblem(PobIssue issue) => issue switch
    {
        PobIssue.Link => English ? "Open this link in your browser, copy the build code there, then press Import from clipboard."
            : "Bu bağlantıyı tarayıcında aç, oradaki build kodunu kopyala, sonra Panodan aktar düğmesine bas.",
        PobIssue.OtherGame => English ? "This code is for the first Path of Exile. Copy a Path of Exile 2 code." : "Bu kod ilk Path of Exile için. Path of Exile 2 kodunu kopyala.",
        _ => English ? "This build code is incomplete. Copy all of it again." : "Bu build kodu eksik. Tamamını yeniden kopyala."
    };
    public static string TopRolls(IEnumerable<ModTier> tiers) => (English ? "Top rolls: " : "Güçlü modlar: ") + string.Join("   ·   ", tiers.Select(t => "T" + t.Tier + " " + t.Name));
    public static string TierHeading => English ? "Modifier tiers, T1 is the best" : "Mod tier'ları, en iyisi T1";
    public static string AfterSwap => English ? "If worn" : "Takınca";
    public static string SearchCopy => English ? "Copy vendor search" : "Satıcı aramasını kopyala";
    public static string SearchWants(string[] wants) => (English ? "Highlights " : "Parlayacaklar: ") + Listed(wants);
    public static string SearchCopied => English ? "Copied. Click the vendor's search box and press Ctrl+V." : "Kopyalandı. Satıcının arama kutusuna tıkla, Ctrl+V yap.";
    // 1.15.0
    public static string UpgradeSteps(string steps) => English
        ? $"Do not wear it yet. Improve it with {steps.Replace(", ", " and ")}, then copy it again."
        : $"Şimdilik takma. {steps.Replace(", ", " ve ")} ile geliştir, sonra yeniden kopyala.";
    public static string FitsBuild(IEnumerable<ModTier> tiers) => (English ? "Good for your build: " : "Build'ine uyan modlar: ") + string.Join("   ·   ", tiers.Select(t => t.Name));
    public static string ComparedInstead(string slot) => English ? $"Compared with {slot} instead." : $"Bu yüzden {slot} ile karşılaştırıldı.";
    public static string SecondSlotToo(string slot) => English ? $"{slot} does not work either." : $"{slot} için de uygun değil.";
    // 1.15.1
    // The reason a slot was passed over. The advice to repair it first belongs to a refusal, not to an item that is worn elsewhere.
    public static string WhyNot(string slot, string guard) {
        string plain = System.Text.RegularExpressions.Regex.Replace(guard, @" (?:Takmadan önce|Recover|Equip it once|Get|Önce başka yerden|\w+ değerin \d+ olunca) [^.]*\.$", "");
        return plain == guard ? guard : slot + ": " + plain;
    }
    // 1.21.0
    // What an attribute is missing for, and the value on the character sheet that settles it. An older record says how old it is.
    public static string AttributeShort(string who, int need, string stat, double left) => string.Format(Culture, English
        ? "{0} needs {1} {2}, {3:0} would be left." : "{0} için {1} {2} gerekiyor, {3:0} kalıyor.", who, need, stat, left);
    static string AttributeMore(string who, double more, string stat) => English
        ? $"You need {more:0} more {stat} for {who}." : $"{who} için {more:0} {stat} daha gerekiyor.";
    // The game marks the requirement as unmet and nobody knows the value itself.
    public static string OfferNotMet(string who, (string Key, int Need)[] marked) {
        string all = string.Join(English ? " and " : " ve ", marked.Select(m => m.Key == "Level" ? "Level " + m.Need : m.Need + " " + ChatDraft.StatName(m.Key)));
        return English ? $"{who} needs {all}, you do not have that yet." : $"{who} için {all} gerekiyor, sende henüz o kadar yok.";
    }
    // Nothing confirmed in the slot. It may be empty as well, which only the player can see.
    public static string WornUnknown(string slot, bool wear) => (English
        ? $"If {slot} already holds an item, hover it and press Ctrl+C." : $"{slot} slotun doluysa takılı olanın üstüne gelip Ctrl+C yap.") +
        (!wear ? "" : English ? " If it is empty, wear this one." : " Slot boşsa bunu tak.");
    public static string AttributeGoal(string stat, int goal, int now, int level) => English
        ? $"Equip it once your {stat} is {goal}, " + (level > 0 ? $"it was {now} at Level {level}." : $"it is {now} now.")
        : $"{stat} değerin {goal} olunca tak, " + (level > 0 ? $"Level {level} kaydında {now}." : $"şu an {now}.");
    // When the swap takes nothing away, what it needs and what is there say everything.
    public static string AttributeNeed(string who, int need, string stat, double left, int goal, int now, int level, bool more = false) => level == 0 && left == now && need > now
        // more: it works today, and the new item is what asks for more.
        ? English ? $"{who} {(more ? "would need" : "needs")} {need} {stat}, you have {now}." : $"{who} için {need} {stat} {(more ? "gerekecek" : "gerekiyor")}, sende {now} var."
        : AttributeShort(who, need, stat, left) + " " + AttributeGoal(stat, goal, now, level);
    // 1.22.1. An item that is better but cannot be worn today: what is missing, and what to do with it until then.
    // Attributes come from a few passives, so a small gap closes by itself. A large one is only worth the room.
    public static string NotYet((string Key, int Need, int? Have)[] missing, int level, string without, bool wanted = false, Halt? by = null) {
        bool one = missing.Length == 1; string who = by == null || by.Own ? "" : by.Who[0];
        string all = string.Join(English ? " and " : " ve ", missing.Select(m => m.Key == "Level" ? "Level " + m.Need : m.Need + " " + ChatDraft.StatName(m.Key)));
        string have = !one || missing[0].Have is not int now ? "" : missing[0].Key == "Level" ? English ? $", you are {now}" : $", şu an {now}" :
            // The bonus of a worn item does not count for its own requirement.
            by is { Own: false, Skill: false } ? English ? $", {now} would be left without its own bonus" : $", kendi bonusu olmadan {now} kalıyor" :
            without != "" ? English ? $", you have {now} without {without}" : $", {without} çıkınca {now} kalıyor" :
            level > 0 ? English ? $", you had {now} at Level {level}" : $", Level {level} kaydında {now}" : English ? $", you have {now}" : $", sende {now} var";
        bool far = missing.Any(m => m.Have is int h && m.Need - h > (m.Key == "Level" ? 8 : 25));
        return (English ? who == "" ? $"Needs {all}{have}. " : $"{who} needs {all}{have}. " : (who == "" ? "" : who + " için ") + $"{all} gerekiyor{have}. ") + (wanted
            ? English ? "Your guide requires it, so keep it." : "Rehberinde gerekli, sakla." : far
            ? English ? "That is far off, sell it if you need the room." : "Buna daha çok var, yer lazımsa sat."
            : English ? "Keep it until then." : "O zamana kadar sakla.");
    }
    // Everything that stops working, the skills first, and what has to come from elsewhere.
    public static string Halted(IReadOnlyList<Halt> halts, int level) {
        string And(IEnumerable<string> parts) { var a = parts.ToArray(); return a.Length < 2 ? string.Concat(a) : string.Join(", ", a[..^1]) + (English ? " and " : " ve ") + a[^1]; }
        string Who(Halt h) => h.Who.Length <= 3 ? And(h.Who) : And([h.Who[0], h.Who[1], h.Who.Length - 2 + (English ? " more" : h.Skill ? " skill daha" : " eşya daha")]);
        // Several items ask for different values and each keeps its own bonus, so only what is missing holds for all of them.
        string One(Halt h) => h.Who.Length > 1 && !h.Skill ? AttributeMore(Who(h), Math.Ceiling(h.Need - h.Left), ChatDraft.StatName(h.Key)) : h.Who.Length == 1 ? AttributeShort(h.Who[0], h.Need, ChatDraft.StatName(h.Key), h.Left) : string.Format(Culture, English
            ? "{0} need up to {1} {2}, {3:0} would be left." : "{0} için {1} {2} gerekiyor, {3:0} kalıyor.", Who(h), h.Need, ChatDraft.StatName(h.Key), h.Left);
        string text = string.Join(" ", halts.OrderByDescending(h => h.Skill).ThenByDescending(h => h.Need - h.Left).Select(One));
        if (halts.Count == 1) {
            var h = halts[0]; int goal = h.Goal;
            return h.Who.Length == 1 ? AttributeNeed(h.Who[0], h.Need, ChatDraft.StatName(h.Key), h.Left, goal, h.Recorded, level, !h.Own) : text + " " + AttributeGoal(ChatDraft.StatName(h.Key), goal, h.Recorded, level);
        }
        string get = And(halts.GroupBy(h => h.Key).Select(g => (g.Key, Most: Math.Ceiling(g.Max(h => h.Need - h.Left)))).OrderByDescending(g => g.Most).Select(g => $"{g.Most:0} {ChatDraft.StatName(g.Key)}"));
        return text + (English ? $" Get {get} elsewhere first." : $" Önce başka yerden {get} bul.");
    }
    public static string WornTogether => English ? "Worn together: " : "Birlikte takılınca: ";
    public static string StillMissing => English ? "Still missing:  " : "Eksiğin:  ";
    public static string VendorOnTitle => English ? "Vendor mode is on" : "Satıcı modu açık";
    public static string VendorOnDetail(string key) => English ? $"Copy what the vendor sells with Ctrl+C. Press {key} again to go back to your own finds." : $"Satıcıdaki eşyaları Ctrl+C ile kopyala. Kendi eşyalarına dönmek için yine {key} tuşlarına bas.";
    public static string VendorOffTitle => English ? "Vendor mode is off" : "Satıcı modu kapalı";
    public static string VendorOffDetail => English ? "What you copy now is compared as your own find." : "Kopyaladığın eşyalar yine kendi eşyan olarak değerlendirilir.";
    public static string DescShortcutVendor(bool busy) => busy ? English ? "Another program holds this key. Choose a different one." : "Bu tuşu başka bir program kullanıyor. Farklı bir tuş seç." :
        English ? "Turns vendor mode on and off while you play." : "Satıcı modunu oyundan çıkmadan açıp kapatır.";
    public static string WhenMet(string needs) => English ? $"Needs {needs}, then equip it." : $"{needs} gerekiyor, sonra tak.";
    // The overview when something without a slot of its own is wrong.
    public static (string Text, bool Accent)[] SomethingToFix => English ? [("One thing to ", false), ("put right", true)] : [("Düzeltilecek ", false), ("bir şey", true), (" var", false)];
    public static string OpenSkills => English ? "Open skills" : "Skill'leri aç";
    public static string OpenGaps => English ? "See what is missing" : "Eksikleri gör";
    public static string TabNext => English ? "Overview" : "Özet";
    public static string TabSkills => English ? "Skills" : "Skill'ler";
    public static string TabGuide => English ? "Guide" : "Rehber";
    public static string TabCharacter => English ? "Character" : "Karakter";
    public static string SessionTab => English ? "This session" : "Bu oturum";
    public static string BackTo(string page) => English ? "Back to " + page : page + " sayfasına dön";
    public static string VendorMode => English ? "Vendor mode" : "Satıcı modu";
    public static string NoSkillsYet => English ? "No skills recorded yet" : "Henüz kayıtlı skill yok";
    public static string CopiedGems => English ? "Copied in the game" : "Oyunda kopyaladıkların";
    public static string AddShort => English ? "Add" : "Ekle";
    public static string Ignore => English ? "Ignore" : "Yoksay";
    public static string NoGuideTitle => English ? "No build guide yet" : "Henüz build rehberi yok";
    public static string NoGuideNote => English ? "Add the guide you follow, and items are judged by what it asks for." : "Takip ettiğin rehberi ekle, eşyalar onun istediklerine göre değerlendirilsin.";
    public static string OpenVerdict => English ? "Open this verdict" : "Bu kararı aç";
    public static string BuildHasChanged => English ? "Open this verdict. Your build has changed since then." : "Bu kararı aç. O günden sonra build'in değişti.";
    // 1.16.0
    public static string BiggestHit(string element) => English ? $"Biggest {element} hit you survive" : $"Dayanabildiğin en büyük {element} vuruşu";
    public static string BiggestHits => English ? "Biggest hit you survive" : "Dayanabildiğin en büyük vuruş";
    // Chaos may be lower. It is no element, so the sentence says what it speaks of.
    public static string WeakestHit(string name) => English ? "Your weakest element is still " + name : "En zayıf elementin yine " + name;
    // Under the number of a card: the share of hits an enemy misses, or the share Armour takes off a usual Physical hit.
    public static string DefenceShare(bool evasion, int was, int then) => English ? $"{(evasion ? "evades" : "absorbs")} ~{was}% → {then}%" : $"{(evasion ? "kaçınma" : "emilen")} ~{was}% → {then}%";
    public static string BiggestHitsNote => English ? "From Life, Energy Shield and Resistances, without Armour or Evasion." : "Life, Energy Shield ve Resistance ile hesaplandı, Armour ve Evasion hariç.";
    static string Listed(string[] parts) => parts.Length < 2 ? string.Concat(parts) : string.Join(", ", parts[..^1]) + (English ? " and " : " ve ") + parts[^1];
    // Up to three skills by name, the rest as a number.
    static string Some(string[] skills) => skills.Length <= 3 ? Listed(skills) : string.Join(", ", skills[..3]) + (English ? $" and {skills.Length - 3} more" : $" ve {skills.Length - 3} skill daha");
    public static string EquipTogether => English ? "Equip together" : "Birlikte tak";
    public static string WearTogether(string name, string slot, string[] stats) => English
        ? $"{name} ({slot}) makes up for the lost {Listed(stats)}." : $"{name} ({slot}), {Listed(stats)} kaybını kapatıyor.";
    public static string WearFirst(string name, string slot, string[] stats) => English
        ? $"Put on {name} ({slot}) first. It brings the {Listed(stats)} you need." : $"Önce {name} ({slot}) tak. Gereken {Listed(stats)} onda var.";
    public static string FitsAfter(string name, string slot) => English ? $"After this you can wear {name} ({slot}) as well." : $"Bundan sonra {name} ({slot}) da takılabilir.";
    public static string WrongCall => English ? "Wrong verdict?" : "Karar yanlış mı?";
    // What the player would have done instead. The first one is the opposite of the verdict.
    public static string[] WrongCallKinds(bool take, bool vendor) => vendor
        ? English ? [take ? "I should not buy it" : "I should buy it", "The verdict is right, the text is wrong"] : [take ? "Almamam gerekirdi" : "Almam gerekirdi", "Karar doğru, yazılanlar yanlış"]
        : English ? [take ? "I should not wear it" : "I should wear it", "The verdict is right, the text is wrong"] : [take ? "Takmamam gerekirdi" : "Takmam gerekirdi", "Karar doğru, yazılanlar yanlış"];
    public static string WrongCallSaved => English ? "Noted. The record stays on this computer." : "Not alındı. Kayıt bu bilgisayarda kalır.";
    public static string WrongCallFailed => English ? "The note could not be saved." : "Not kaydedilemedi.";
    public static string WrongCallTitle(int n) => (English ? "Verdicts you marked as wrong" : "Yanlış dediğin kararlar") + (n > 0 ? "  ·  " + n : "");
    public static string WrongCallNote => English ? "The record stays on this computer and is never sent." : "Kayıt bu bilgisayarda kalır, hiçbir yere gönderilmez.";
    public static string HandFalls(string name) => English ? $"It needs both hands, so {name} comes off too." : $"İki elle tutuluyor, Off Hand'deki {name} çıkar.";
    // Why another item goes with this swap: a weapon for both hands, or a rule that closes a slot.
    public static string Falls(Profile p, Item next, string slot, string name) => Rules.Closes(next, slot) switch {
        "" => HandFalls(name),
        _ => English ? $"{name} cannot be worn with it." : $"{name} bununla takılamaz." };
    // What the headline of the card names when two items come off for one.
    public static string WearingBoth(Item next, string slot, string main, string off) => WearingNow(Rules.Closes(next, slot) switch {
        "" => English ? "Both hands" : "İki el", "Body" => slot, _ => English ? "Both rings" : "İki Ring" }, main + (English ? " and " : " ve ") + off);
    // Effects that are no number. A line that forbids something arrives with the item, so it is new on the side of the losses as well.
    public static string OtherEffects => English ? "Other effects" : "Diğer etkiler";
    public static string EffectWord(bool fresh) => fresh ? English ? "New" : "Yeni" : English ? "Lost" : "Gider";
    // The game writes the line in English, so only the word in front is translated.
    public static string EffectLine(string line, bool fresh) => EffectWord(fresh) + ": " + line + ".";
    public static string EffectChange(string line, bool gain) => gain || Rules.Costs(line) ? English ? "New" : "Yeni" : English ? "Lost" : "Gider";
    public static string SlotIsClosed(string owner, string slot, string next) => English
        ? $"{owner} allows no {(slot == "Body" ? "Body Armour" : "second ring")}. Take it off first to wear {next}."
        : $"{owner} takılıyken {(slot == "Body" ? "Body Armour" : "ikinci Ring")} kullanılamıyor. {next} için önce onu çıkar.";
    // Rules of an item that no other gear and no waiting can make up for.
    public static string SkillsForbidden(string[] skills, string what) {
        string names = Some(skills);
        string kind = what switch { "Warcries" => "Warcry", "Shield Skills" => "Shield Skill", _ => "Projectile Attack" };
        return English ? $"It forbids {what}, so {names} would stop working." : $"{kind} kullanımını kapatır, {names} çalışmaz.";
    }
    public static string SpiritGone(string[] skills) {
        string names = Some(skills);
        return English ? $"It takes all your Spirit, so {names} would turn off." : $"Bütün Spirit'i götürür, {names} kapanır.";
    }
    // Skills that only work with other weapons than the new one.
    public static string WrongWeapon((string Skill, string[] Weapons)[] skills, string kind) {
        static string Name(string k) => k switch { "Great mace" => "Mace", "Great sword" => "Sword", "Great axe" => "Axe", "Buckler" => "Shield", _ => k };
        string names = Some([.. skills.Select(s => s.Skill)]);
        string[][] of = skills.Select(s => s.Weapons.Select(Name).Distinct().ToArray()).ToArray();
        // One weapon is named, a long list is not. The great and the small mace have one name here, so the new kind must not be among them.
        if (of.All(w => w.Length == 1 && w[0] == of[0][0]) && Name(kind) != of[0][0])
            return English ? $"{names} {(skills.Length == 1 ? "only works" : "only work")} with a {of[0][0]}." : $"{names} yalnız {of[0][0]} ile çalışır.";
        string with = kind switch { "Great mace" => "Two Hand Mace", "Great sword" => "Two Hand Sword", "Great axe" => "Two Hand Axe", "Mace" or "Sword" or "Axe" => "One Hand " + kind, _ => kind };
        return English ? $"{names} {(skills.Length == 1 ? "does" : "do")} not work with a {with}." : $"{names}, {with} ile çalışmaz.";
    }
    public static string ForBuild(string kind) => English ? $"Fits {kind} builds." : $"{kind} build'lerine yarar.";
    public static string ResistanceGone((string Name, int Now)[] rows) {
        string names = rows.Length == 3 && rows.All(r => !r.Name.StartsWith("Chaos", StringComparison.Ordinal)) ? "Elemental" : string.Join(English ? " and " : " ve ", rows.Select(r => r.Name.Split(' ')[0])), now = Listed(rows.Select(r => r.Now).Distinct().Count() == 1 ? [English ? $"{rows[0].Now}%" : $"%{rows[0].Now}"] : [.. rows.Select(r => English ? $"{r.Now}%" : $"%{r.Now}")]);
        return English ? $"It keeps your {names} Resistance at 0, now {now}." : $"{names} Resistance değerini 0'da tutar, şu an {now}.";
    }
    // The small panel after a gem was copied.
    public static string GemContext(int level) => level > 0 ? "Skill  ·  Level " + level : "Skill";
    public static string GemUpdatedTitle => English ? "Updated" : "Güncellendi";
    public static string GemKnownTitle => English ? "Up to date" : "Kayıt güncel";
    public static string GemCopiedTitle => English ? "Copied" : "Kopyalandı";
    public static string GemUpdatedDetail(string needs) => needs == "" ? English ? "Verdicts now count with this gem." : "Kararlar artık bu gem'e göre verilecek." :
        English ? $"It needs {Listed(needs)}. Verdicts now count with that." : $"{Listed(needs)} istiyor. Kararlar artık buna göre verilecek.";
    public static string GemKnownDetail(string needs) => needs == "" ? English ? "This skill is part of your build." : "Bu skill build'inde kayıtlı." :
        English ? $"It needs {Listed(needs)}." : $"{Listed(needs)} istiyor.";
    public static string GemNewDetail(string key) => English ? $"It is not part of your build yet. If you use it, press {key} to add it." : $"Build'inde kayıtlı değil. Kullanıyorsan eklemek için {key} tuşlarına bas.";
    public static string GemAddedTitle => English ? "Added to your build" : "Build'ine eklendi";
    public static string GemLowerDetail(int level, string key) => English ? $"Your record stays at Level {level}. Press {key} to use this one instead." : $"Kaydın Level {level} olarak kalıyor. Bunu kullanmak için {key} tuşlarına bas.";
    public static string RestoredTitle => English ? "Restored" : "Geri alındı";
    public static string GemMayNeed(string name, int need, string stat, double left) => string.Format(Culture, English
        ? "If you have leveled {0}, it may need {1} {2} and {3:0} would be left. Copy the gem to be sure."
        : "{0} seviye atladıysa {1} {2} isteyebilir, {3:0} kalır. Emin olmak için gem'i kopyala.", name, need, stat, left);
    public static string HandIsTaken(string main, string next) => English ? $"{main} leaves no free hand for {next}." : $"{main} iki elle tutuluyor, yanına {next} takılamaz.";
    public static string QuiverNeedsBow(string quiver) => English ? $"{quiver} needs a Bow in the other hand." : $"{quiver} için diğer elde Bow gerekir.";
    public static string NoBetterLine(bool same) => same
        ? English ? "It has the same values as the one you wear." : "Değerleri üzerindekiyle aynı."
        : English ? "Nothing on it is better than on the one you wear." : "Hiçbir değeri üzerindekinden iyi değil.";
    public static string OnlyBetter => English ? "Nothing on it is worse than on the one you wear." : "Hiçbir değeri üzerindekinden kötü değil.";
    public static string KeepForGuide(string item) => English ? $"Keep {item}. Your guide requires it." : $"{item} rehberinde gerekli. Sakla.";
    public static string OneSided => English ? "The reverse comparison did not answer, so this was judged from one side." : "Ters yönde karşılaştırma yanıt vermedi, karar tek yönlü verildi.";
    public static string NoWorseLine => English ? "Its values are better, but the AI does not find it right for your build. Keep it for now." : "Değerleri daha iyi ama yapay zekâ build'ine uygun bulmadı. Şimdilik elinden çıkarma.";
    public static string LevelShort(string item, int need, int now) => English ? $"{item} needs Level {need}, you are {now}." : $"{item} için Level {need} gerekiyor, şu an {now}.";
    public static string BetterNotBought => English ? "Its values are better, but the AI does not find it worth buying." : "Değerleri daha iyi ama yapay zekâ almaya değer bulmadı.";
    public static string LowerButWanted => English ? "Its values are lower, but the AI finds it the better fit for your build." : "Değerleri daha düşük ama yapay zekâ build'ine daha uygun buldu.";
    public static string WeaponAddsNoDamage(string name, bool minions) => English
        ? $"{name} adds nothing to your {(minions ? "minions" : "spells")}" : $"{name} {(minions ? "minion" : "Spell")} hasarına bir şey katmıyor";
    public static string NoAddedDamage => English ? "Gloves and rings add no damage to attacks" : "Gloves ve Ring'ler saldırı hasarı eklemiyor";
    public static string NoAddedDamageHelp => English ? "Look for Added Damage to Attacks on gloves or a ring." : "Gloves veya Ring üzerinde Added Damage to Attacks ara.";
    public static string RankOf(double rank, int uncounted, bool special) => (uncounted > 0 || special ? English ? "at least " : "en az " : "") + rank.ToString("0", Culture) + "/100";
    public static string RankNote(int uncounted, bool special) => special
        ? English ? "special effects are not counted" : "özel etkileri sayılmadı"
        : uncounted <= 0 ? "" : English ? uncounted == 1 ? "1 modifier is not counted" : uncounted + " modifiers are not counted" : uncounted + " mod sayılmadı";
    public static string RankHelp(int level, bool weapon) => (weapon ? English
        ? $"100 is a very good weapon for a Level {level} character, by damage, speed and critical chance."
        : $"100 puan, Level {level} bir karakter için çok iyi bir silah demek. Hasar, hız ve Critical Hit Chance ile ölçülür." : English
        ? $"100 is a very good item for this slot that a Level {level} character can find: three prefixes and three suffixes that help the build, at the best tiers."
        : $"100 puan, Level {level} bir karakterin bu slotta bulabileceği çok iyi bir eşya demek: build'ine yarayan üç prefix ve üç suffix, en iyi tier'larda.") +
        (English ? " Strong starts at 60, Good at 40, Limited at 20." : " Güçlü 60, İyi 40, Sınırlı 20 puandan başlar.");
    public static string RankFrom(string[] parts)
    {
        string list = Listed(parts);
        return English ? $" Here most of it comes from {list}." : $" Bu eşyada puanı en çok {list} getiriyor.";
    }
    public static string Unclear => English ? "Unclear" : "Belirsiz";
}
