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
    public long DispatchSerial {get;private set;}
    private readonly Dictionary<string,object?> values=new(StringComparer.Ordinal);
    private readonly Dictionary<string,long> timers=new(StringComparer.Ordinal);
    private readonly HashSet<string> active=new(StringComparer.Ordinal);
    private readonly Queue<(string? Event, IReadOnlyDictionary<string,object?> Data,bool Refresh)> queue=new();
    private string scene="";
    private bool running;
    public Func<string,object?> ReadSystem {get;set;}=_=>null;
    public Func<string,JsonElement,bool,bool>? ExecuteAction {get;set;}
    public IReadOnlyDictionary<string,object?> Values=>values;
    public FunctionRuntime(FunctionProgram program,Random random,string scope="role",string? onlyFunction=null)
    {
        this.program=program;this.random=random;this.scope=scope;this.onlyFunction=onlyFunction;
        foreach(var pair in program.Variables)values[pair.Key]=Literal(Field(pair.Value,"default"));
    }
    private object? Read(string key,IReadOnlyDictionary<string,object?> data)
    {
        if(key.StartsWith("self.vars.",StringComparison.Ordinal))return values.GetValueOrDefault(key[10..]);
        if(key.StartsWith("event.",StringComparison.Ordinal))return data.GetValueOrDefault(key[6..]);
        return ReadSystem(key);
    }
    public void Advance(long elapsed)
    {
        if(elapsed<=0)return;
        foreach(var id in timers.Keys.ToArray())
        {
            if(!timers.TryGetValue(id,out var remaining))continue;
            remaining-=elapsed;
            if(remaining>0)timers[id]=remaining;
            else{timers.Remove(id);Dispatch("timer.ended",new Dictionary<string,object?>{{"timer",id}});}
        }
    }
    public void Dispatch(string? evt=null,IReadOnlyDictionary<string,object?>? data=null,bool refresh=false)
    {
        queue.Enqueue((evt,data??new Dictionary<string,object?>(),refresh));
        if(running)return;
        running=true;
        try
        {
            int budget=128;
            while(queue.Count>0&&budget-->0){var next=queue.Dequeue();Run(next.Event,next.Data,next.Refresh);}
            if(queue.Count>0)queue.Clear();
        }
        finally{running=false;}
    }
    private void Run(string? evt,IReadOnlyDictionary<string,object?> data,bool refresh)
    {
        currentData=data;IsEventDispatch=evt!=null;DispatchSerial++;
        object? ReadValue(string key)=>Read(key,data);
        var snapshot=new Dictionary<string,object?>();
        object? ReadSnapshot(string key){if(!snapshot.TryGetValue(key,out var value))snapshot[key]=value=ReadValue(key);return value;}
        bool Allowed(KeyValuePair<string,JsonElement> f)=>onlyFunction==null||f.Key==onlyFunction;
        var states=program.Eligible(scope,null,ReadSnapshot).Where(Allowed).ToArray();
        var rising=states.Where(x=>!active.Contains(x.Key)).Select(x=>x.Key).ToHashSet();
        var explicitEvents=evt==null?Array.Empty<KeyValuePair<string,JsonElement>>():program.Eligible(scope,evt,ReadSnapshot).Where(Allowed).Where(x=>program.MatchedEvent(Field(x.Value,"conditions"),evt,ReadSnapshot)).ToArray();
        var presentation=states.SelectMany(f=>Nodes(Field(f.Value,"actions")).Where(a=>Text(Field(a,"type")) is "animation.set" or "thinking.set").Select((a,i)=>f.Key+":"+i+":"+program.Guard(a,null,ReadValue))).ToArray();
        var ruleSignature=program.Rules.Where(x=>program.Match(Field(x.Value,"conditions"),null,ReadSnapshot)==true).Select(x=>x.Key);
        var signature=string.Join("|",states.Select(x=>x.Key).Concat(presentation).Concat(ruleSignature));
        var stateSelection=evt==null&&(refresh||signature!=scene);
        if(evt==null){scene=signature;active.Clear();active.UnionWith(states.Select(x=>x.Key));}
        var eligible=evt==null?states.Where(x=>rising.Contains(x.Key)||stateSelection):explicitEvents;
        var selected=program.Select(eligible.Where(f=>
        {
            var p=Field(f.Value,"probability");var probability=p.ValueKind==JsonValueKind.Undefined?1:TryNumber(program.Value(p,ReadValue,random),out var n)?Math.Clamp(n,0,1):0;
            return onlyFunction!=null||random.NextDouble()<probability;
        }).Select(f=>f.Key),scope,evt,ReadSnapshot,random);
        int actionBudget=8192;
        foreach(var id in selected)
        {
            bool effects=evt!=null||rising.Contains(id);
            foreach(var action in Items(Field(program.Functions[id],"actions")))Execute(id,action,evt,ReadValue,effects,refresh,0,ref actionBudget);
        }
    }
    private bool Execute(string id,JsonElement action,string? evt,Func<string,object?> read,bool effects,bool refresh,int depth,ref int budget)
    {
        if(depth>48||budget--<=0||!program.Guard(action,evt,read))return false;
        var type=Text(Field(action,"type"));
        if(type is "actions.sequence" or "actions.priority" or "actions.random")
        {
            var children=Items(Field(action,"actions")).ToArray();
            if(children.Length==0)return false;
            if(type=="actions.random"){var choices=children.Where(a=>program.Guard(a,evt,read)).ToArray();return choices.Length>0&&Execute(id,Pick(choices,a=>Weight(a),random),evt,read,effects,refresh,depth+1,ref budget);}
            bool done=false;
            foreach(var child in children){var success=Execute(id,child,evt,read,effects,refresh,depth+1,ref budget);done|=success;if(type=="actions.priority"&&success)break;}
            return done;
        }
        if(type is "animation.set" or "thinking.set")return ExecuteAction?.Invoke(id,action,refresh)==true;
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
            var kind=Text(Field(definition,"type"));
            if(kind=="number"&&!TryNumber(next,out _)||kind=="boolean"&&next is not bool||kind=="string"&&next is not string||kind=="object"||next==null)return false;
            values[key]=next;return true;
        }
        if(type is "timer.start" or "timer.cancel")
        {
            var name=Text(Field(action,"timer"));if(name.Length==0)return false;
            if(type=="timer.cancel"){timers.Remove(name);return true;}
            if(!TryNumber(program.Value(Field(action,"seconds"),read,random),out var seconds)||seconds<=0)return false;
            timers[name]=(long)Math.Clamp(seconds*1000,1,86400000*365d);return true;
        }
        return ExecuteAction?.Invoke(id,action,refresh)==true;
    }
    public object? Resolve(JsonElement expression)=>program.Value(expression,k=>Read(k,currentData),random);
}
