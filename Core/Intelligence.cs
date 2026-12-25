namespace Lens;

// Stored preferences are explicit. A copied gem, recommendation or inspected item cannot set either.
public sealed partial class Profile {
    public string Focus {get;set;}="Auto";
    public string PrimarySkill {get;set;}="";
    public static readonly string[] Focuses=["Auto","Hasar","Savunma","Hareket"];
    [System.Text.Json.Serialization.JsonIgnore] public string SelectedSkill=>PrimarySkill.Length>0 && Skills.Any(g=>!g.Support && g.Name==PrimarySkill)?PrimarySkill:"";
    // The chosen main skill, or the only recorded active skill. Several skills without a choice stay undecided.
    [System.Text.Json.Serialization.JsonIgnore] public Gem? MainGem{get{
        var active=Skills.Where(g=>!g.Support).ToArray();
        return active.FirstOrDefault(g=>g.Name==PrimarySkill)??(active.Length==1?active[0]:null);
    }}
    // Its tags, when it is a spell with at least one damage type.
    [System.Text.Json.Serialization.JsonIgnore] public Gem? MainSpell=>MainGem is Gem g && g.Tagged("Spell") && Damage.Any(g.Tagged)?g:null;
    static readonly string[] Damage=["Fire","Cold","Lightning","Chaos","Physical"];
}

// Relative weights for item fit only. These are not game coefficients or a character health score.
public readonly struct BuildIntent {
    public readonly bool Early,Advanced,Conflict,ConfirmedSheet;
    public readonly double Offence,Defence,Movement,Elemental,Chaos,Projectile;
    public readonly string Primary,Goal;
    public readonly int Str,Dex,Int;
    readonly ClassGear? gear;
    // The tree around a class carries the defence of its own attributes further. A tie breaker, not a game value.
    internal double Suits(string defence)=>gear==null?1:gear.Suits(defence)?1.12:.88;
    public int Required(string key)=>key switch{"Str"=>Str,"Dex"=>Dex,"Int"=>Int,_=>0};
    public BuildIntent(Profile p){
        int level=p.EffectiveLevel;
        gear=ClassGear.Of(p);
        bool lateAct=p.Act is "Act 4" or "Endgame" or "Maps";
        Early=level is >0 and <=20 && !lateAct;
        Advanced=level>=45 || lateAct;
        ConfirmedSheet=p.Totals.Count>0 && !p.Estimated;
        string selected=p.SelectedSkill;
        string planned=p.Blade?"Blade of Night":p.Bow?"Lightning Arrow":"";
        bool matched=false;
        foreach(var g in p.Skills){
            if(!g.Support && g.Name.Equals(planned,StringComparison.OrdinalIgnoreCase))matched=true;
            if(g.Requirements.Length==0)continue;
            Str=Math.Max(Str,g.Required("Str"));Dex=Math.Max(Dex,g.Required("Dex"));Int=Math.Max(Int,g.Required("Int"));
        }
        Primary=selected!=""?selected:matched?planned:"";
        // A goal the player typed names no preset. It conflicts only when it names another recorded skill instead of the main one.
        bool own=!Profile.Plans.Contains(p.Plan),named=p.Plan.Contains(Primary,StringComparison.OrdinalIgnoreCase);
        string main=Primary;
        Conflict=(main=="Lightning Arrow" && !p.Bow || main=="Blade of Night" && !p.Blade) &&
            (!own || !named && p.Skills.Any(g=>!g.Support && g.Name!=main && p.Plan.Contains(g.Name,StringComparison.OrdinalIgnoreCase)));
        bool urgent=ConfirmedSheet && Item.Res.Take(3).Any(k=>p.Totals.TryGetValue(k,out int n) && n<p.Cap-20);
        bool offence=p.Focus=="Hasar",defence=p.Focus=="Savunma";
        Offence=offence?1.24:defence?.92:Early?1.09:1;
        Defence=defence?1.28:offence?.95:Advanced?1.08:1;
        Movement=p.Focus=="Hareket"?1.45:Early?1.18:1;
        Elemental=(urgent?1.18:1)*(Advanced?1.08:1);
        // Small tie breakers require both a compatible plan and a tracked skill.
        Chaos=p.Blade && Primary=="Blade of Night" && p.Class.Equals("Monk",StringComparison.OrdinalIgnoreCase)
            ?p.Ascendancy.Equals("Acolyte of Chayula",StringComparison.OrdinalIgnoreCase)?1.14:1.05:1;
        Projectile=p.Bow && Primary=="Lightning Arrow" && p.Class.Equals("Ranger",StringComparison.OrdinalIgnoreCase)
            ?p.Ascendancy.Equals("Deadeye",StringComparison.OrdinalIgnoreCase)?1.14:1.05:1;
        Goal=p.Focus switch{
            "Hasar"=>"Hasar","Savunma"=>"Savunma","Hareket"=>"Movement Speed",
            _ when urgent=>"Elemental Resistance",_ when Early=>p.Casting?"Skill Level ve Movement Speed":"Weapon DPS ve Movement Speed",
            _ when Advanced=>"Life ve Resistance",_=>"Dengeli"
        };
    }
    public string Attack(Profile p)=>Conflict?Words.CheckSkillAndWeaponCompatibility:
        p.Caster?"Spell Damage, Spell Skill Level, Cast Speed":p.Summoner?"Minion Damage, Minion Skill Level, Spirit":
        p.Blade?"Dagger, Attack Speed, Physical Damage, Chaos Damage":
        p.Bow?"Bow, Lightning Damage, Projectile Damage, Attack Speed":"Physical Damage, Attack Speed";
    public string Target(Profile p,string slot,string resistance){
        string defence=p.Casting?Words.LifeOrEnergyShield:p.Blade?Words.EvasionOrEnergyShield:p.Bow?"Evasion":Words.ArmourOrEvasion;
        string hit=p.Bow?"Added Lightning Damage to Attacks":p.Blade?"Added Damage to Attacks":"Added Physical Damage to Attacks";
        string main=Attack(p);
        if(p.Casting && slot is "Gloves" or "Ring L" or "Ring R")
            return (p.Caster?"Cast Speed":"Minion Damage")+", Life, "+resistance;
        return slot switch{
            "Boots"=>Words.MovementSpeedLifeAnd+resistance,
            "Gloves"=>p.Focus=="Savunma"?"Life, "+resistance+", Attack Speed":"Attack Speed, "+hit+", "+resistance,
            "Belt"=>"Life, "+resistance+", Charm Slots",
            "Amulet"=>"Skill Level, Attributes, "+resistance,
            "Ring L" or "Ring R"=>p.Focus=="Savunma"?$"Life, {resistance}, {hit}":$"{hit}, Life, {resistance}",
            "Main I" or "Main II"=>main,
            "Off I" or "Off II"=>p.Casting?main:p.Bow?"Quiver, Projectile Damage, Attack Speed":p.Blade?main:Words.WeaponCompatibilityBlockChanceOr,
            _=>p.Focus=="Hasar" && slot=="Helmet"?$"Skill Level, Life, {resistance}":$"{defence}, Life, {resistance}"
        };
    }
}
