using System.Text.Json;

namespace CakePet.Core;

// Platform-neutral authored function document. JSON is deliberately preserved as data:
// the editor and runtime consume the same nodes rather than maintaining parallel enums.
public sealed class FunctionProgram
{
    public IReadOnlyDictionary<string,JsonElement> Functions { get; }
    public IReadOnlyDictionary<string,JsonElement> Variables { get; }
    public IReadOnlyDictionary<string,JsonElement> Compounds { get; }
    public IReadOnlyDictionary<string,JsonElement> Rules { get; }
    public IReadOnlySet<string> DisabledGroups { get; }
    public FunctionProgram(JsonElement root)
    {
        Functions=Map(Field(root,"functions"));
        Variables=Map(Field(root,"variables"));
        Compounds=Map(Field(root,"compoundConditions"));
        Rules=Map(Field(root,"rules"));
        DisabledGroups=Items(Field(root,"disabledFunctionGroups")).Select(Text).ToHashSet(StringComparer.Ordinal);
    }
    public static bool IsAuthored(JsonElement root)
    {
        if(Version.TryParse(Text(Field(root,"version")),out var version)&&version>=new Version(1,20))return true;
        var functions=Field(root,"functions");
        return functions.ValueKind==JsonValueKind.Object&&functions.EnumerateObject().Any(p=>Field(p.Value,"actions").ValueKind==JsonValueKind.Array);
    }
    public static JsonElement Field(JsonElement node,string name)=>node.ValueKind==JsonValueKind.Object&&node.TryGetProperty(name,out var v)?v:default;
    public static string Text(JsonElement node)=>node.ValueKind==JsonValueKind.String?node.GetString()??"":"";
    public static IEnumerable<JsonElement> Items(JsonElement node)=>node.ValueKind==JsonValueKind.Array?node.EnumerateArray().ToArray():Array.Empty<JsonElement>();
    private static Dictionary<string,JsonElement> Map(JsonElement node)=>node.ValueKind==JsonValueKind.Object?node.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.Clone(),StringComparer.Ordinal):new(StringComparer.Ordinal);
    public static string Scope(JsonElement node)=>Text(Field(node,"scope")) is {Length:>0} scope?scope:"role";
    public bool Enabled(JsonElement node)=>Field(node,"enabled").ValueKind!=JsonValueKind.False&&!Items(Field(node,"groups")).Select(Text).Any(DisabledGroups.Contains);
    public static IEnumerable<JsonElement> Nodes(JsonElement array,int depth=0)
    {
        if(depth>48)yield break;
        foreach(var action in Items(array)){yield return action;foreach(var child in Nodes(Field(action,"actions"),depth+1))yield return child;}
    }
    internal static bool TryNumber(object? value,out double number)
    {
        number=value switch{double n=>n,int n=>n,long n=>n,float n=>n,_=>double.NaN};return double.IsFinite(number);
    }
    internal static object? Literal(JsonElement value)=>value.ValueKind switch
    {
        JsonValueKind.Number when value.TryGetDouble(out var d)&&double.IsFinite(d)=>d,
        JsonValueKind.True=>true,JsonValueKind.False=>false,JsonValueKind.String=>value.GetString(),_=>null
    };
    internal object? Value(JsonElement value,Func<string,object?> read,Random? random=null,int depth=0)
    {
        if(depth>32)return null;
        if(value.ValueKind==JsonValueKind.String&&Text(value) is var t&&t.StartsWith('[')&&t.EndsWith(']'))return read(t[1..^1]);
        if(value.ValueKind==JsonValueKind.Object)
        {
            var reference=Text(Field(value,"var"));if(reference.Length>0)return read(reference);
            var calc=Field(value,"calc");if(calc.ValueKind==JsonValueKind.Object)value=calc;
            var op=Text(Field(value,"op"));
            if(op.Length>0&&TryNumber(Value(Field(value,"left"),read,random,depth+1),out var a)&&TryNumber(Value(Field(value,"right"),read,random,depth+1),out var b))
            {
                double result=op switch{"+"=>a+b,"-"=>a-b,"*"=>a*b,"/" when b!=0=>a/b,_=>double.NaN};
                return double.IsFinite(result)?result:null;
            }
            var range=Field(value,"random");if(random!=null&&range.ValueKind==JsonValueKind.Object&&TryNumber(Value(Field(range,"min"),read,random,depth+1),out var lo)&&TryNumber(Value(Field(range,"max"),read,random,depth+1),out var hi)&&lo<=hi){if(Field(range,"integer").ValueKind==JsonValueKind.True){lo=Math.Ceiling(lo);hi=Math.Floor(hi);if(lo>hi||lo< -9007199254740991d||hi>9007199254740991d)return null;return (double)random.NextInt64((long)lo,(long)hi+1);}var fraction=random.NextDouble();return lo*(1-fraction)+hi*fraction;}
        }
        return Literal(value);
    }
    // Null means unsupported/invalid, not false: NOT must not turn unknown capabilities into matches.
    internal bool? Match(JsonElement condition,string? evt,Func<string,object?> read,int depth=0)
    {
        if(depth>48||condition.ValueKind!=JsonValueKind.Object)return null;
        var time=Field(condition,"timeRange");
        if(time.ValueKind==JsonValueKind.Object&&TryNumber(Literal(Field(time,"start")),out var start)&&TryNumber(Literal(Field(time,"end")),out var end)&&TryNumber(read("self.timeMinute"),out var minute))
            return start<=end?minute>=start&&minute<=end:minute>=start||minute<=end;
        var all=Field(condition,"all");var any=Field(condition,"any");
        if(all.ValueKind==JsonValueKind.Array||any.ValueKind==JsonValueKind.Array)
        {
            bool conjunction=all.ValueKind==JsonValueKind.Array;
            var results=Items(conjunction?all:any).Select(c=>Match(c,evt,read,depth+1)).ToArray();
            if(results.Any(x=>x==null))return null;
            return conjunction?results.All(x=>x==true):results.Any(x=>x==true);
        }
        var not=Field(condition,"not");
        if(not.ValueKind==JsonValueKind.Object)return Match(not,evt,read,depth+1) is bool x?!x:null;
        if(not.ValueKind==JsonValueKind.Array){var v=Items(not).Select(c=>Match(c,evt,read,depth+1)).ToArray();return v.Any(x=>x==null)?null:v.All(x=>x==false);}
        var compound=Text(Field(condition,"compound"));
        if(compound.Length>0)return Compounds.TryGetValue(compound,out var definition)?Match(Field(definition,"conditions"),evt,read,depth+1):null;
        var eventName=Text(Field(condition,"event"));
        if(eventName.Length>0)return eventName==evt;
        var signal=Field(condition,"signal");
        if(signal.ValueKind==JsonValueKind.Object)
        {
            var id=Text(Field(signal,"event"));if(id.Length==0)return null;if(id!=evt)return false;
            var filters=Items(Field(signal,"filters")).Select(c=>Match(c,evt,read,depth+1)).ToArray();
            return filters.Any(x=>x==null)?null:filters.All(x=>x==true);
        }
        var compare=Items(Field(condition,"compare")).ToArray();
        if(compare.Length==3)
        {
            var a=Value(compare[0],read);var b=Value(compare[2],read);var op=Text(compare[1]);
            if(a==null||b==null)return null;
            if(TryNumber(a,out var n)&&TryNumber(b,out var m))return op switch{"=="=>n==m,"!="=>n!=m,">"=>n>m,">="=>n>=m,"<"=>n<m,"<="=>n<=m,_=>null};
            if(a.GetType()!=b.GetType())return null;
            return op switch{"=="=>Equals(a,b),"!="=>!Equals(a,b),_=>null};
        }
        return null;
    }
    internal bool MatchedEvent(JsonElement condition,string evt,Func<string,object?> read,int depth=0)
    {
        if(depth>48||Match(condition,evt,read)!=true)return false;
        if(Text(Field(condition,"event"))==evt||Text(Field(Field(condition,"signal"),"event"))==evt)return true;
        var compound=Text(Field(condition,"compound"));
        if(compound.Length>0&&Compounds.TryGetValue(compound,out var def))return MatchedEvent(Field(def,"conditions"),evt,read,depth+1);
        return Items(Field(condition,"all")).Concat(Items(Field(condition,"any"))).Any(c=>MatchedEvent(c,evt,read,depth+1));
    }
    internal bool Guard(JsonElement action,string? evt,Func<string,object?> read)
    {var c=Field(action,"conditions");return c.ValueKind==JsonValueKind.Undefined||Match(c,evt,read)==true;}
    internal IEnumerable<KeyValuePair<string,JsonElement>> Eligible(string scope,string? evt,Func<string,object?> read)
        =>Functions.Where(f=>Scope(f.Value)==scope&&Enabled(f.Value)&&Match(Field(f.Value,"conditions"),evt,read)==true).OrderBy(f=>f.Key,StringComparer.Ordinal);
    internal static double Weight(JsonElement node,string field="weight",double fallback=1)
        =>TryNumber(Literal(Field(node,field)),out var n)&&n>0?n:fallback;
    internal static T Pick<T>(IReadOnlyList<T> items,Func<T,double> weight,Random random)
    {
        var max=items.Max(weight);var normalized=items.Select(x=>weight(x)/max).ToArray();var draw=random.NextDouble()*normalized.Sum();
        for(int i=0;i<items.Count;i++){draw-=normalized[i];if(draw<0)return items[i];}
        return items[^1];
    }
    // Rules operate on eligible functions only. A disabled candidate never occupies a slot.
    internal List<string> Select(IEnumerable<string> eligible,string scope,string? evt,Func<string,object?> read,Random random)
    {
        var selected=eligible.Distinct().ToList();
        var matching=Rules.Values.Where(r=>(Text(Field(r,"scope")).Length==0||Scope(r)==scope)&&Match(Field(r,"conditions"),evt,read)==true).ToArray();
        for(int k=0;k<matching.Length;k++)
        {
            var condition=Field(matching[k],"conditions");
            if(matching.Where((_,i)=>i!=k).Any(other=>
                ImpliesScene(Field(other,"conditions"),condition)&&
                (!ImpliesScene(condition,Field(other,"conditions"))||
                 Text(Field(matching[k],"scope")).Length==0&&Text(Field(other,"scope")).Length>0)))continue;
            var rule=matching[k];var exclude=Items(Field(rule,"exclude")).Select(Text).ToHashSet();
            selected.RemoveAll(exclude.Contains);
            foreach(var group in Items(Field(rule,"selection")))
            {
                var kind=Text(Field(group,"type"));
                if(kind is not ("priority" or "random" or "ranked"))continue;
                var entries=Items(Field(group,"functions")).Select(n=>(Id:n.ValueKind==JsonValueKind.String?Text(n):Text(Field(n,"id")),Node:n)).Where(x=>selected.Contains(x.Id)).DistinctBy(x=>x.Id).ToArray();
                if(entries.Length==0)continue;
                var pool=entries;
                if(kind=="ranked"){var rank=entries.Min(x=>Weight(x.Node,"priority"));pool=entries.Where(x=>Weight(x.Node,"priority")==rank).ToArray();}
                var winner=kind=="priority"?pool[0].Id:Pick(pool,x=>Weight(x.Node),random).Id;
                selected.RemoveAll(x=>x!=winner&&entries.Any(e=>e.Id==x));
            }
            var order=Items(Field(rule,"order")).Select(Text).Where(selected.Contains).Distinct().ToArray();
            var positions=Enumerable.Range(0,selected.Count).Where(i=>order.Contains(selected[i])).ToArray();
            for(int i=0;i<positions.Length;i++)selected[positions[i]]=order[i];
        }
        return selected;
    }
    // Logical implication for inherited rules, with bounded disjunction expansion.
    private static string Canonical(JsonElement n)
    {
        return n.ValueKind switch
        {
            JsonValueKind.Object=>"{"+string.Join(",",n.EnumerateObject().Where(p=>p.Name is not ("capture" or "saveAs")).OrderBy(p=>p.Name,StringComparer.Ordinal).Select(p=>JsonSerializer.Serialize(p.Name)+":"+Canonical(p.Value)))+"}",
            JsonValueKind.Array=>"["+string.Join(",",Items(n).Select(Canonical))+"]",
            JsonValueKind.Undefined=>"",
            _=>n.GetRawText()
        };
    }
    private static (string Key,string Op,object Value)? Comparison(JsonElement node)
    {
        var negated=Field(node,"not");bool not=negated.ValueKind==JsonValueKind.Object;
        var a=Items(Field(not?negated:node,"compare")).ToArray();
        if(a.Length!=3)return null;
        var key=Text(a[0]);var op=Text(a[1]);var value=Literal(a[2]);
        if(!key.StartsWith('[')||!key.EndsWith(']')||value==null||value is string v&&v.StartsWith('[')&&v.EndsWith(']'))return null;
        if(not&&value is not bool)return null;
        if(not)op=op switch{"=="=>"!=", "!="=>"==", ">"=>"<=", ">="=>"<", "<"=>">=", "<="=>">",_=>""};
        if(op is not ("==" or "!=" or ">" or ">=" or "<" or "<="))return null;
        if(value is bool b&&op=="!="){op="==";value=!b;}
        return (key,op,value);
    }
    private static bool Accepts(double v,string op,double bound)=>op switch{"=="=>v==bound,"!="=>v!=bound,">"=>v>bound,">="=>v>=bound,"<"=>v<bound,"<="=>v<=bound,_=>false};
    private static bool FactImplies(JsonElement actual,JsonElement wanted)
    {
        if(Canonical(actual)==Canonical(wanted))return true;
        if(Comparison(actual) is not {} a||Comparison(wanted) is not {} b||a.Key!=b.Key)return false;
        if(TryNumber(a.Value,out var x)&&TryNumber(b.Value,out var y))
        {
            var lo=Math.Min(x,y);var hi=Math.Max(x,y);
            var points=new[]{Math.BitDecrement(lo),lo,lo/2+hi/2,hi,Math.BitIncrement(hi)};
            return !points.Where(double.IsFinite).Any(v=>Accepts(v,a.Op,x)&&!Accepts(v,b.Op,y));
        }
        if(a.Value.GetType()!=b.Value.GetType())return false;
        return a.Op==b.Op&&Equals(a.Value,b.Value)||a.Op=="=="&&b.Op=="!="&&!Equals(a.Value,b.Value);
    }
    private List<List<JsonElement>>? Branches(JsonElement node,int depth=0)
    {
        if(depth>32||node.ValueKind!=JsonValueKind.Object)return null;
        var compound=Text(Field(node,"compound"));
        if(compound.Length>0)return Compounds.TryGetValue(compound,out var d)?Branches(Field(d,"conditions"),depth+1):null;
        var all=Field(node,"all");var any=Field(node,"any");
        if(all.ValueKind==JsonValueKind.Array)
        {
            var result=new List<List<JsonElement>>{new()};
            foreach(var child in Items(all))
            {
                var next=Branches(child,depth+1);if(next==null||result.Count*next.Count>64)return null;
                result=result.SelectMany(a=>next.Select(b=>a.Concat(b).ToList())).ToList();
            }
            return result;
        }
        if(any.ValueKind==JsonValueKind.Array)
        {
            var result=new List<List<JsonElement>>();
            foreach(var child in Items(any)){var next=Branches(child,depth+1);if(next==null||result.Count+next.Count>64)return null;result.AddRange(next);}
            return result;
        }
        return new(){new(){node}};
    }
    private bool ImpliesScene(JsonElement actual,JsonElement wanted)
    {
        var a=Branches(actual);var b=Branches(wanted);
        return a!=null&&b!=null&&a.Count>0&&a.All(branch=>b.Any(required=>required.All(fact=>branch.Any(value=>FactImplies(value,fact)))));
    }
    public IReadOnlyList<(string Id,string Name,string[] Modes)> Foods()
    {
        var result=new List<(string,string,string[])>();
        foreach(var f in Functions)
        {
            if(Scope(f.Value)!="food"||!Enabled(f.Value))continue;
            var name=Text(Field(f.Value,"name"));if(name.Length==0)name=f.Key;
            object? Read(string key)=>key switch{"self.foodName"=>name,"self.held"=>false,_=>null};
            var modes=PresentationModes("food","object.created",Read,f.Key).ToArray();
            if(modes.Length>0)result.Add((f.Key,name,modes));
        }
        return result;
    }
    public bool HasFoodConsumption(string id)
    {
        if(!Functions.TryGetValue(id,out var f))return false;
        bool ContainsEvent(JsonElement node,int depth=0)
        {
            if(depth>48)return false;
            if(Text(Field(node,"event"))=="food.eaten"||Text(Field(Field(node,"signal"),"event"))=="food.eaten")return true;
            var compound=Text(Field(node,"compound"));if(compound.Length>0&&Compounds.TryGetValue(compound,out var def))return ContainsEvent(Field(def,"conditions"),depth+1);
            return Items(Field(node,"all")).Concat(Items(Field(node,"any"))).Any(n=>ContainsEvent(n,depth+1));
        }
        return ContainsEvent(Field(f,"conditions"))||Nodes(Field(f,"actions")).Any(a=>ContainsEvent(Field(a,"conditions")));
    }
    // These projections serve legacy host presentation entry points only. Role behavior
    // is evaluated by FunctionRuntime, never projected into fixed role animation pools.
    public IReadOnlyList<string> PresentationModes(string scope,string? evt,Func<string,object?> read,string? onlyFunction=null)
    {
        IEnumerable<string> Visit(JsonElement actions,int depth=0)
        {
            if(depth>48)yield break;
            foreach(var action in Items(actions))
            {
                if(!Guard(action,evt,read))continue;
                if(Text(Field(action,"type"))=="animation.set")foreach(var mode in Items(Field(action,"modes")).Select(Text))yield return mode;
                foreach(var mode in Visit(Field(action,"actions"),depth+1))yield return mode;
            }
        }
        return Eligible(scope,evt,read).Where(f=>(onlyFunction==null||f.Key==onlyFunction)&&(evt==null||MatchedEvent(Field(f.Value,"conditions"),evt,read))).SelectMany(f=>Visit(Field(f.Value,"actions"))).Distinct().ToArray();
    }
}
