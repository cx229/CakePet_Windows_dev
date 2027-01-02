using System.Text.Json;
using static CakePet.Core.FunctionProgram;

namespace CakePet.Core;

// Instance values and active conditions belong to one running object. Nothing here
// writes defaults or transient values back into a material package.
public sealed class FunctionRuntime
{
    private readonly FunctionProgram program;
    private readonly Random random;
    private readonly string scope;
    private readonly string? onlyFunction;
    private IReadOnlyDictionary<string,object?> currentData=new Dictionary<string,object?>();
    public bool IsEventDispatch {get;private set;}
    public string? CurrentEvent {get;private set;}
    public object? EventValue(string key)=>currentData.GetValueOrDefault(key);
    public long DispatchSerial {get;private set;}
    private readonly Dictionary<string,object?> values=new(StringComparer.Ordinal);
    private readonly Dictionary<string,long> timers=new(StringComparer.Ordinal);
    private readonly HashSet<string> active=new(StringComparer.Ordinal);
    private readonly Queue<(string? Event, IReadOnlyDictionary<string,object?> Data,bool Refresh,FunctionProgram? Source,JsonElement Actions)> queue=new();
    private FunctionProgram? externalSource;
    private string scene="";
    private HashSet<string> exclusiveResources=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> resourceOwners=new(StringComparer.Ordinal);
    private readonly HashSet<string> presented=new(StringComparer.Ordinal);
    private HashSet<string> restrictions=new(StringComparer.Ordinal);
    private readonly HashSet<string> pendingRestrictions=new(StringComparer.Ordinal);
    private static bool Restriction(string type)=>type is "food.forageSuppress" or "food.refreshSuppress";
    public bool IsRestricted(string type)=>restrictions.Contains(type);
    public Action<bool,bool>? StatePresentationSelected {get;set;}
    public void ForgetObject(object identity){foreach(var key in values.Keys.ToArray())if(ReferenceEquals(values[key],identity))values[key]=null;}
    private HashSet<string> disabled=new();
    private Dictionary<string,object> parameters=new();
    private (string Id,string Data)? applied;
    public bool NeedsClickCount=>program.CountedBindings.Any(Allows);
    internal bool CountedGestureSelected {get;private set;}
    public bool Allows(string id)=>!disabled.Contains(id);
    public object? Parameter(string name)=>parameters.GetValueOrDefault(name);
    internal bool Configure(RoleSettings s)
    {
        if(applied==(s.ProfileId,s.ProfileData))return false;
        bool switched=applied is {} prev&&prev.Id!=s.ProfileId;
        applied=(s.ProfileId,s.ProfileData);
        parameters=program.Profiles.Values(s);
        disabled=program.Profiles.Disabled(s);
        if(switched){
            active.Clear();timers.Clear();pausedTimers.Clear();restrictions.Clear();scene="";
            foreach(var p in program.Variables)values[p.Key]=Literal(Field(p.Value,"default"));
        }
        return switched;
    }
    private bool running;
    public Func<string,object?> ReadSystem {get;set;}=_=>null;
    public Func<object?,IReadOnlyDictionary<string,object?>?>? LiveObject {get;set;}
    private IReadOnlyDictionary<string,object?> currentBindings=new Dictionary<string,object?>();
    public bool IsTimerRunning(string name)=>timers.ContainsKey(name);
    private readonly HashSet<string> pausedTimers=new(StringComparer.Ordinal);
    public Func<string,JsonElement,bool,bool>? ExecuteAction {get;set;}
    public IReadOnlyDictionary<string,object?> Values=>values;
    public (string Name,bool Running,double RemainingSeconds)[] DebugTimers()=>timers.OrderBy(pair=>pair.Key,StringComparer.Ordinal).Select(pair=>(pair.Key,!pausedTimers.Contains(pair.Key),pair.Value/1000d)).ToArray();
    public FunctionRuntime(FunctionProgram program,Random random,string scope="role",string? onlyFunction=null)
    {
        this.program=program;Configure(new RoleSettings());this.random=random;this.scope=scope;this.onlyFunction=onlyFunction;
        foreach(var pair in program.Variables)values[pair.Key]=Literal(Field(pair.Value,"default"));
    }
    private object? Read(string key,IReadOnlyDictionary<string,object?> data)
    {
        if(key=="self.platform")return "windows";
        if(key.StartsWith("self.params.",StringComparison.Ordinal))return Parameter(key[12..]);
        if(key.StartsWith("self.vars.",StringComparison.Ordinal))
        {
            var name=key[10..];
            if(values.TryGetValue(name,out var value))return ResolveLive(name,value);
            var prefix=values.Keys.Where(x=>name.StartsWith(x+".",StringComparison.Ordinal)).OrderByDescending(x=>x.Length).FirstOrDefault();
            if(prefix==null)return null;
            var obj=ResolveLive(prefix,values[prefix]);return Fact(obj,name[(prefix.Length+1)..]);
        }
        if(key.StartsWith("self.timers.",StringComparison.Ordinal))
        {
            var parts=key[12..].Split('.',2);var exists=timers.TryGetValue(parts[0],out var remaining);
            return parts.Length<2?exists:parts[1] switch{"running"=>exists&&!pausedTimers.Contains(parts[0]),"paused"=>exists&&pausedTimers.Contains(parts[0]),"remaining" or "remainingSeconds"=>exists?remaining/1000d:0d,_=>null};
        }
        if(key.StartsWith("event.",StringComparison.Ordinal))return data.GetValueOrDefault(key[6..]);
        return ReadSystem(key);
    }
    private object? ResolveLive(string name,object? value)
    {
        if(value==null||LiveObject==null||!program.Variables.TryGetValue(name,out var definition)||Text(Field(definition,"type"))!="object")return value;
        return LiveObject(value);
    }
    private bool SetValue(string key,object? value)
    {
        if(key.StartsWith("self.vars.",StringComparison.Ordinal))key=key[10..];
        if(!program.Variables.TryGetValue(key,out var definition))return false;
        var kind=Text(Field(definition,"type"));
        if(kind=="object")
        {
            if(value!=null&&Fact(value,"object")==null&&value is not PetEngine&&value is not FoodInstance)return false;
            values[key]=value==null?null:Identity(value);return true;
        }
        if(value==null||kind=="number"&&!TryNumber(value,out _)||kind=="boolean"&&value is not bool||kind=="string"&&value is not string)return false;
        if(kind=="number"&&TryNumber(value,out var mood)&&Field(definition,"min") is {ValueKind:JsonValueKind.Number} lower&&
            Field(definition,"max") is {ValueKind:JsonValueKind.Number} upper&&lower.TryGetDouble(out var lo)&&upper.TryGetDouble(out var hi)&&lo<=hi)
            value=Math.Clamp(mood,lo,hi);
        values[key]=value;return true;
    }
    public void Advance(long elapsed)
    {
        if(elapsed<=0)return;
        foreach(var id in timers.Keys.ToArray())
        {
            if(!timers.TryGetValue(id,out var remaining)||pausedTimers.Contains(id))continue;
            remaining-=elapsed;
            if(remaining>0)timers[id]=remaining;
            else{timers.Remove(id);pausedTimers.Remove(id);Dispatch("timer.ended",new Dictionary<string,object?>{{"timer",id}});}
        }
    }
    public void Dispatch(string? evt=null,IReadOnlyDictionary<string,object?>? data=null,bool refresh=false)
    {
        queue.Enqueue((evt,data??new Dictionary<string,object?>(),refresh,null,default));Drain();
    }
    public void DispatchExternal(string evt,IReadOnlyDictionary<string,object?> data,FunctionProgram source,JsonElement actions)
    {
        queue.Enqueue((evt,data,false,source,actions));Drain();
    }
    private void Drain()
    {
        if(running)return;
        running=true;
        try
        {
            int budget=128;
            while(queue.Count>0&&budget-->0){var next=queue.Dequeue();if(next.Source==null)Run(next.Event,next.Data,next.Refresh);else RunExternal(next.Event!,next.Data,next.Source,next.Actions);}
            if(queue.Count>0)queue.Clear();
        }
        finally{running=false;externalSource=null;}
    }
    private void RunExternal(string evt,IReadOnlyDictionary<string,object?> data,FunctionProgram source,JsonElement actions)
    {
        currentData=data;currentBindings=new Dictionary<string,object?>();IsEventDispatch=true;CurrentEvent=evt;DispatchSerial++;
        exclusiveResources.Clear();resourceOwners.Clear();presented.Clear();externalSource=source;
        object? ReadAction(string key)=>ReadBound(currentBindings,key,k=>Read(k,data));
        int budget=8192;
        try{foreach(var action in Items(actions))Execute("@external",action,evt,ReadAction,true,false,0,ref budget);}
        finally{externalSource=null;currentBindings=new Dictionary<string,object?>();}
    }
    private static bool PrivateReference(JsonElement node,int depth=0)
    {
        if(depth>48)return true;
        return node.ValueKind switch{JsonValueKind.String=>Text(node).Contains("self.vars.",StringComparison.Ordinal),JsonValueKind.Object=>node.EnumerateObject().Any(p=>PrivateReference(p.Value,depth+1)),JsonValueKind.Array=>Items(node).Any(v=>PrivateReference(v,depth+1)),_=>false};
    }
    private void Run(string? evt,IReadOnlyDictionary<string,object?> data,bool refresh)
    {
        currentData=data;currentBindings=new Dictionary<string,object?>();IsEventDispatch=evt!=null;CurrentEvent=evt;DispatchSerial++;
        object? ReadValue(string key)=>Read(key,data);
        var snapshot=new Dictionary<string,object?>();
        object? ReadSnapshot(string key){if(!snapshot.TryGetValue(key,out var value))snapshot[key]=value=ReadValue(key);return value;}
        bool Allowed(KeyValuePair<string,JsonElement> f)=>Allows(f.Key)&&(onlyFunction==null||f.Key==onlyFunction)&&
            (evt!="role.nearEntered"||data.ContainsKey("pairedGreeting")==(Field(f.Value,"pairGreeting").ValueKind==JsonValueKind.True));
        var candidates=program.Functions.Where(f=>Allowed(f)&&Scope(f.Value)==scope&&program.Enabled(f.Value)).OrderBy(f=>f.Key,StringComparer.Ordinal).ToArray();
        var states=candidates.Select(f=>(Function:f,Context:program.Evaluate(Field(f.Value,"conditions"),null,ReadSnapshot))).Where(x=>x.Context.Matched==true).ToArray();
        var rising=states.Where(x=>!active.Contains(x.Function.Key)).Select(x=>x.Function.Key).ToHashSet();
        var explicitEvents=evt==null?states.Take(0).ToArray():candidates.Select(f=>(Function:f,Context:program.Evaluate(Field(f.Value,"conditions"),evt,ReadSnapshot))).Where(x=>x.Context.Matched==true&&x.Context.EventMatched).ToArray();
        IEnumerable<string> Inspect(JsonElement actions,string prefix,Func<string,object?> read,int depth=0)
        {
            if(depth>48)yield break;int index=0;
            foreach(var action in Items(actions))
            {
                var path=prefix+"."+index++;var guard=Field(action,"conditions");
                var context=guard.ValueKind==JsonValueKind.Undefined?null:program.Evaluate(guard,null,read);
                if(context!=null&&context.Matched!=true)continue;
                object? Bound(string key)=>context==null?read(key):ReadBound(context.Bindings,key,read);
                var type=Text(Field(action,"type"));if(Resource(type) is string resource)yield return path+":"+resource;else if(Restriction(type))yield return path+":"+type;
                foreach(var item in Inspect(Field(action,"actions"),path,Bound,depth+1))yield return item;
            }
        }
        var presentation=states.SelectMany(f=>Inspect(Field(f.Function.Value,"actions"),f.Function.Key,k=>ReadBound(f.Context.Bindings,k,ReadSnapshot))).ToArray();
        var ruleSignature=program.Rules.Where(x=>program.Match(Field(x.Value,"conditions"),null,ReadSnapshot)==true).Select(x=>x.Key);
        var signature=string.Join("|",states.Select(x=>x.Function.Key).Concat(presentation).Concat(ruleSignature));
        var stateSelection=evt==null&&(refresh||signature!=scene);
        if(evt==null){scene=signature;active.Clear();active.UnionWith(states.Select(x=>x.Function.Key));}
        var eligible=evt==null?states.Where(x=>rising.Contains(x.Function.Key)||stateSelection).ToArray():explicitEvents;
        if(evt=="menu.actionSelected"&&data.GetValueOrDefault("mode") is string chosen)
        {
            eligible=eligible.Where(f=>program.PresentationModes(scope,evt,ReadSnapshot,f.Function.Key).Contains(chosen)).Take(1).ToArray();
        }
        var selected=program.Select(eligible.Where(f=>
        {
            var p=Field(f.Function.Value,"probability");var probability=p.ValueKind==JsonValueKind.Undefined?1:TryNumber(program.Value(p,k=>ReadBound(f.Context.Bindings,k,ReadValue),random),out var n)?Math.Clamp(n,0,1):0;
            return onlyFunction!=null||evt=="menu.actionSelected"||random.NextDouble()<probability;
        }).Select(f=>f.Function.Key),scope,evt,ReadSnapshot,random);
        if(evt=="input.clicks")CountedGestureSelected=selected.Count!=0;
        exclusiveResources=program.EffectiveRules(scope,evt,ReadSnapshot).SelectMany(rule=>Items(Field(rule,"exclusiveResources")).Select(Text)).ToHashSet(StringComparer.Ordinal);
        resourceOwners.Clear();presented.Clear();pendingRestrictions.Clear();
        int actionBudget=8192;
        foreach(var id in selected)
        {
            var context=eligible.First(x=>x.Function.Key==id).Context;
            foreach(var write in context.Writes)SetValue(write.Key,write.Value);
            // Capture writes are committed only for the actual selected function.
            currentBindings=context.Bindings.Where(x=>!x.Key.StartsWith("self.vars.",StringComparison.Ordinal)).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
            object? ReadAction(string key)=>ReadBound(currentBindings,key,ReadValue);
            bool effects=evt!=null||rising.Contains(id);
            foreach(var action in Items(Field(program.Functions[id],"actions")))Execute(id,action,evt,ReadAction,effects,refresh,0,ref actionBudget);
        }
        if(stateSelection){restrictions=new HashSet<string>(pendingRestrictions,StringComparer.Ordinal);StatePresentationSelected?.Invoke(presented.Contains("animation"),presented.Contains("thinking"));}
        currentBindings=new Dictionary<string,object?>();
    }
    private bool Execute(string id,JsonElement action,string? evt,Func<string,object?> read,bool effects,bool refresh,int depth,ref int budget)
    {
        if(!OnWindows(action)||depth>48||budget--<=0)return false;
        var evaluator=externalSource??program;
        bool crossPack=externalSource!=null&&!ReferenceEquals(externalSource,program);
        var condition=Field(action,"conditions");
        if(crossPack&&PrivateReference(condition))return false;
        if(condition.ValueKind!=JsonValueKind.Undefined)
        {
            var guarded=evaluator.Evaluate(condition,evt,read);
            if(guarded.Matched!=true)return false;
            if(!crossPack)foreach(var write in guarded.Writes)SetValue(write.Key,write.Value);
            if(guarded.Bindings.Count>0){var bindings=currentBindings.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);foreach(var pair in guarded.Bindings)if(!pair.Key.StartsWith("self.vars.",StringComparison.Ordinal))bindings[pair.Key]=pair.Value;currentBindings=bindings;}
        }
        var type=Text(Field(action,"type"));
        if(type is "actions.sequence" or "actions.priority" or "actions.random")
        {
            var children=Items(Field(action,"actions")).ToArray();
            if(children.Length==0)return false;
            if(type=="actions.random"){var choices=children.Where(a=>evaluator.Guard(a,evt,read)).ToArray();return choices.Length>0&&Execute(id,Pick(choices,a=>Weight(a),random),evt,read,effects,refresh,depth+1,ref budget);}
            bool done=false;
            foreach(var child in children){var success=Execute(id,child,evt,read,effects,refresh,depth+1,ref budget);done|=success;if(type=="actions.priority"&&success)break;}
            return done;
        }
        if(Restriction(type)){if(evt==null)pendingRestrictions.Add(type);return evt==null;}
        if(crossPack&&(type is "animation.set" or "variable.set" or "variable.clear"||type=="thinking.set"&&Text(Field(action,"policy"))!="off"||PrivateReference(action)))return false;
        if(Resource(type) is string resource)
        {
            if(exclusiveResources.Contains(resource)&&resourceOwners.TryGetValue(resource,out var owner)&&owner!=id)return false;
            var success=ExecuteAction?.Invoke(id,action,refresh)==true;
            if(success){presented.Add(resource);if(exclusiveResources.Contains(resource))resourceOwners[resource]=id;}
            return success;
        }
        if(!effects)return false;
        if(type is "variable.set" or "variable.clear")
        {
            var key=Text(Field(action,"variable"));if(key.StartsWith("self.vars."))key=key[10..];if(!program.Variables.TryGetValue(key,out var definition))return false;
            var current=values.GetValueOrDefault(key);var operation=Text(Field(action,"operation"));var raw=Field(action,"value");
            object? next=program.Value(raw,read,random);
            if(type=="variable.clear"){values[key]=null;return true;}
            if(operation=="reset"||Field(raw,"initial").ValueKind==JsonValueKind.True)next=Literal(Field(definition,"default"));
            else if(operation=="toggle")next=current is bool b?!b:null;
            else if(operation is "add" or "subtract" or "multiply" or "divide")
            {
                if(!TryNumber(current,out var a)||!TryNumber(next,out var b))return false;
                next=operation switch{"add"=>a+b,"subtract"=>a-b,"multiply"=>a*b,"divide" when b!=0=>a/b,_=>double.NaN};
            }
            return SetValue(key,next);
        }
        if(type is "timer.start" or "timer.cancel" or "timer.stop" or "timer.pause" or "timer.resume")
        {
            var name=Text(Field(action,"timer"));if(name.Length==0)return false;
            if(type is "timer.cancel" or "timer.stop"){timers.Remove(name);pausedTimers.Remove(name);return true;}
            if(type=="timer.pause")return timers.ContainsKey(name)&&pausedTimers.Add(name);
            if(type=="timer.resume")return pausedTimers.Remove(name);
            if(!TryNumber(program.Value(Field(action,"seconds"),read,random),out var seconds)||seconds<=0)return false;
            timers[name]=(long)Math.Clamp(seconds*1000,1,86400000*365d);pausedTimers.Remove(name);return true;
        }
        return ExecuteAction?.Invoke(id,action,refresh)==true;
    }
    public object? Resolve(JsonElement expression)=>program.Value(expression,k=>ReadBound(currentBindings,k,key=>Read(key,currentData)),random);
}
