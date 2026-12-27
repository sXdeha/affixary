namespace Lens;

// 1.18.5. A gem asks for more of its attributes with every level. The recorded one may have been improved since,
// so a swap can switch off a skill although the record says that enough is left.
public static class GemGrowth {
    // The character level each gem level needs, and the rule for the attributes. Checked against Path of Building and copied gems.
    static readonly int[] Levels=[0,3,6,10,14,18,22,26,31,36,41,46,52,58,64,66,72,78,84,90];
    static int Need(int level,int share){
        if(share==0)return 0;
        int need=(int)Math.Floor((5+(Levels[level-1]-3)*1.7)*Math.Pow(share/100d,.9)+.5)+4;
        return need<8?0:need;
    }
    // Gear can raise the level a gem shows, never what it asks for. So the attributes tell its own level. Null when they fit none.
    static (int Level,int Share)? Own(Gem gem,string key){
        int have=gem.Required(key),sum=Item.Attr.Sum(gem.Required);
        if(have==0 || gem.Level is <1 or >30)return null;
        for(int level=Math.Min(gem.Level,Levels.Length);level>=1;level--)
            for(int share=5;share<=100;share+=5){
                if(Need(level,share)!=have)continue;
                // The shares of all attributes make up the whole gem.
                if(sum==have?share==100:Item.Attr.Where(k=>k!=key).Any(k=>gem.Required(k)>0 && Need(level,100-share)==gem.Required(k)))return (level,share);
            }
        return null;
    }
    // What the next levels ask for, as far as this character can have raised the gem.
    public static IEnumerable<int> Next(Gem gem,string key,int character){
        if(Own(gem,key) is not var (level,share))yield break;
        for(int next=level+1;next<=Levels.Length && Levels[next-1]<=character;next++)yield return Need(next,share);
    }
    // Only a hint. A verdict turns on the recorded requirement alone, see SmartLoot.Verify.
    public static string Risk(Profile p,Item item,string slot){
        if(p.ReadSlot(slot) is not {Unidentified:false} worn || p.EffectiveLevel==0 || Rules.GemsFree(p,slot,item))return "";
        var falls=HandSwap.Falls(p,item,slot);
        foreach(string key in Item.Attr){
            if(!ResistanceRisk.Known(p,key))continue;
            int total=p.Totals[key];
            double after=total+Rules.Own(p,item,slot,key)-Rules.Own(p,worn,slot,key)-(falls?[key]??0);
            if(after>=total)continue;
            foreach(var gem in p.Skills){
                if(gem.Support || p.GemSeen.GetValueOrDefault(gem.Name)>=p.EffectiveLevel || gem.Required(key)>after)continue;
                // A level the character could not use today is not the one in the skill panel.
                if(Next(gem,key,p.EffectiveLevel).FirstOrDefault(n=>n>after && n<=total) is >0 and var need)
                    return Words.GemMayNeed(gem.Name,need,ChatDraft.StatName(key),after);
            }
        }
        return "";
    }
}
