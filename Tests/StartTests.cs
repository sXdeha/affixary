using System.Reflection;
using System.Reflection.Emit;
using Lens;

// 1.23.10. While the app starts, the record is read beside the first work of the window, and later the rules are warmed up beside it.
// Two classes that each need the other for their first use would then wait for one another, and one of them would be used half made.
// This reads the compiled rules and shows that there is no such pair, not even over a third class.
static class StartTests {
    const BindingFlags All=BindingFlags.DeclaredOnly|BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly Dictionary<short,OpCode> Codes=typeof(OpCodes).GetFields().Select(f=>(OpCode)f.GetValue(null)!).ToDictionary(c=>c.Value);
    // Everything a method calls, makes or reads.
    static List<MemberInfo> Names(MethodBase m){
        var found=new List<MemberInfo>();
        if(m.GetMethodBody()?.GetILAsByteArray() is not {} il)return found;
        var type=m.DeclaringType is {IsGenericType:true} t?t.GetGenericArguments():null;var own=m.IsGenericMethod?m.GetGenericArguments():null;
        for(int i=0;i<il.Length;){
            int first=il[i++];var code=Codes[first==0xFE?(short)(0xFE00|il[i++]):(short)first];
            if(code.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineTok && m.Module.ResolveMember(BitConverter.ToInt32(il,i),type,own) is {} named)found.Add(named);
            i+=code.OperandType switch{
                OperandType.InlineNone=>0,OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar=>1,OperandType.InlineVar=>2,
                OperandType.InlineI8 or OperandType.InlineR=>8,OperandType.InlineSwitch=>4+4*BitConverter.ToInt32(il,i),_=>4};
        }
        return found;
    }
    // The classes whose first use can happen while this one is made ready. Code that is only stored for later counts as well.
    static HashSet<Type> Needs(Type t){
        var found=new HashSet<Type>();var seen=new HashSet<MethodBase>();var open=new Stack<MethodBase>([t.TypeInitializer!]);
        while(open.TryPop(out var m)){
            if(!seen.Add(m))continue;
            foreach(var named in Names(m)){
                if(named.DeclaringType is not {} of || of.Assembly!=t.Assembly)continue;
                if(of!=t && of.TypeInitializer!=null && (named is FieldInfo {IsStatic:true} or ConstructorInfo or MethodBase {IsStatic:true}))found.Add(of);
                if(named is MethodBase next)open.Push(next);
            }
        }
        return found;
    }
    // The way from a class back to itself, empty when there is none.
    internal static string[] Loops(Assembly rules){
        var needs=rules.GetTypes().Where(t=>t.TypeInitializer!=null && !t.ContainsGenericParameters).ToDictionary(t=>t,Needs);
        var loops=new List<string>();
        foreach(var start in needs.Keys){
            var from=new Dictionary<Type,Type>();var open=new Queue<Type>([start]);
            while(open.TryDequeue(out var t))foreach(var next in needs.GetValueOrDefault(t)??[])if(from.TryAdd(next,t) && next!=start)open.Enqueue(next);
            if(!from.TryGetValue(start,out var back))continue;
            var way=new List<string>{start.Name};for(;back!=start;back=from[back])way.Add(back.Name);
            loops.Add(string.Join(" < ",way.Append(start.Name)));
        }
        return [..loops,..needs.Count>40?Array.Empty<string>():[$"only {needs.Count} classes found"]];
    }
    // Two classes made to need each other, so the reading above is known to see it.
    static class One{internal static readonly int A=Two.B+1;}
    static class Two{internal static readonly int B=Pass();static int Pass()=>One.A;}
    public static void Run(Action<bool,string> check){
        check(Needs(typeof(One)).Contains(typeof(Two)) && Needs(typeof(Two)).Contains(typeof(One)),"two classes that wait for each other are seen");
        var loops=Loops(typeof(Reader).Assembly);
        check(loops.Length==0,"no two classes of the rules wait for each other when they are first used side by side"+string.Concat(loops.Take(8).Select(l=>"\n"+l)));
    }
}
