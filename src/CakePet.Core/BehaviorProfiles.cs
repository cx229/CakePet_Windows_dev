using System.Text.Json;
using System.Text.Json.Nodes;
using static CakePet.Core.FunctionProgram;

namespace CakePet.Core;

// One immutable definition per material. All edits belong to the role, never the shared pack.
public sealed class BehaviorProfiles
{
    public sealed record Choice(string Id,string Name,string Note,JsonElement Data)
    {
        public override string ToString()=>Name;
    }
    public sealed record Parameter(string Id,string Name,string Note,string Type,object Initial,double Min,double Max,string[] Options);
    public sealed record Module(string Id,string Name,string[] Functions,string[] Sections);
    public IReadOnlyList<Module> Modules=>moduleList;
    private readonly List<Module> moduleList=new();
    private readonly Dictionary<string,List<string>> refs=new();
    public IReadOnlyList<string> FunctionsFor(string key)=>refs.TryGetValue(key,out var list)?list:Array.Empty<string>();
    public string Links(string id)=>string.Join(" · ",Modules.Where(m=>m.Functions.Contains(id)).Select(m=>m.Name)
        .Concat(Parameters.Values.Where(p=>FunctionsFor(p.Id).Contains(id)).Select(p=>p.Name))
        .Concat(Pages.Where(p=>p.Keys.Any(k=>FunctionsFor(k).Contains(id))).Select(p=>p.Name)).Distinct());
    public sealed record Page(string Name,string Note,string[] Keys,string[] Modules);
    public IReadOnlyList<Choice> Choices {get;}
    public IReadOnlyDictionary<string,Parameter> Parameters {get;}
    public IReadOnlyList<Page> Pages {get;}
    public string DefaultId {get;}
    private readonly Dictionary<string,string[]> modules=new();
    private readonly HashSet<string> managed=new();
    private readonly HashSet<string> nativeKeys=new();
    public static BehaviorProfiles Empty {get;}=new(default);
    private static IEnumerable<JsonProperty> Fields(JsonElement n)=>n.ValueKind==JsonValueKind.Object?n.EnumerateObject():Enumerable.Empty<JsonProperty>();
    static string Label(JsonElement node,string fallback)=>Text(Field(node,"name")) is {Length:>0} name?name:fallback;
    static string[] Strings(JsonElement node,string key)=>Items(Field(node,key)).Select(Text).Where(x=>x.Length>0).ToArray();
    static double Numeric(JsonElement node,string key,double fallback)=>TryNumber(Literal(Field(node,key)),out var v)?v:fallback;
    public BehaviorProfiles(JsonElement root,PackageCapabilities? capabilities=null)
    {
        bool Available(JsonElement node)=>capabilities?.Available(node)??OnWindows(node);
        var schema=Field(root,"behavior");
        foreach(var p in Fields(Field(schema,"modules")))
        {
            var ids=Strings(p.Value,"functions");
            managed.UnionWith(ids);
            if(Available(p.Value)){
                modules[p.Name]=ids;
                moduleList.Add(new(p.Name,Label(p.Value,p.Name),ids,Strings(p.Value,"sections")));
            }
        }
        var pars=new Dictionary<string,Parameter>();
        foreach(var p in Fields(Field(schema,"parameters")))
        {
            var n=p.Value;if(!Available(n))continue;
            string type=Text(Field(n,"type"));
            double min=Numeric(n,"min",0),max=Numeric(n,"max",100);
            if(min>max)continue;
            var options=Strings(n,"options");
            object? value=type switch{
                "boolean"=>Field(n,"default").ValueKind==JsonValueKind.True,
                "number"=>Math.Clamp(Numeric(n,"default",min),min,max),
                "string"=>options.Length>0&&!options.Contains(Text(Field(n,"default")))?options[0]:Text(Field(n,"default")),
                _=>null};
            if(value!=null)pars[p.Name]=new(p.Name,Label(n,p.Name),Text(Field(n,"note")),type,value,min,max,options);
        }
        Parameters=pars;
        Pages=Items(Field(schema,"pages")).Where(Available)
            .Select(n=>new Page(Label(n,"玩法"),Text(Field(n,"note")),Strings(n,"keys"),Strings(n,"modules"))).ToArray();
        Choices=Fields(Field(schema,"profiles")).Where(p=>p.Value.ValueKind==JsonValueKind.Object&&Available(p.Value))
            .Select(p=>new Choice(p.Name,Label(p.Value,p.Name),Text(Field(p.Value,"note")),p.Value.Clone())).ToArray();
        void Link(string key,string id){
            if(!refs.TryGetValue(key,out var list))refs[key]=list=new();
            if(!list.Contains(id))list.Add(id);
        }
        foreach(var f in Fields(Field(root,"functions"))){
            if(!Available(f.Value))continue;
            foreach(var key in Strings(f.Value,"settingLinks"))Link(key,f.Name);
            var visited=new HashSet<string>();
            void Visit(JsonElement node){
                if(node.ValueKind==JsonValueKind.Object){
                    var compound=Text(Field(node,"compound"));
                    if(compound.Length>0&&visited.Add(compound))Visit(Field(Field(root,"compoundConditions"),compound));
                    var variable=Text(Field(node,"idleVariable"));
                    if(variable.Length>0)foreach(var field in Fields(Field(Field(Field(root,"variables"),variable),"idleRhythm")))
                        if(field.Name.EndsWith("Parameter")&&Text(field.Value) is {Length:>0} param)Link(param,f.Name);
                    if(Text(Field(node,"event")) is {Length:>0} evt){
                        Link(evt,f.Name);
                        if(evt.StartsWith("mouse."))Link("mouse",f.Name);
                    }
                    foreach(var field in Fields(node))Visit(field.Value);
                }else if(node.ValueKind==JsonValueKind.Array)foreach(var child in Items(node))Visit(child);
                else if(Text(node) is {Length:>0} val){
                    var path=val.Trim('[',']');
                    if(path.StartsWith("self.params."))Link(path[12..],f.Name);
                    if(path.StartsWith("self.config."))Link(path[12..],f.Name);
                }
            }
            Visit(f.Value);
        }
        DefaultId=Find(Text(Field(schema,"default")))?.Id??Choices.FirstOrDefault()?.Id??"";
        foreach(var choice in Choices)
            foreach(var p in Fields(Field(choice.Data,"settings")))
                if(RoleSettingCapabilities.Entries.ContainsKey(p.Name))nativeKeys.Add(p.Name);
    }
    public Choice? Find(string? id)=>Choices.FirstOrDefault(c=>c.Id==id);
    public Choice? Active(RoleSettings s)=>Find(s.ProfileId)??Find(DefaultId);
    private JsonObject? Saved(RoleSettings s)=>Read(s.ProfileData)[Active(s)?.Id??""] as JsonObject;
    public bool ModuleOn(RoleSettings s,string key)=>IsOn(Active(s),Saved(s),key);
    private static bool IsOn(Choice? active,JsonObject? saved,string key)
    {
        if(Scalar(saved?["module."+key]) is bool value)return value;
        return active==null||Field(active.Data,"modules").ValueKind!=JsonValueKind.Array||Strings(active.Data,"modules").Contains(key);
    }
    private RoleSettings Flag(RoleSettings s,string key,bool value)
    {
        var store=Read(s.ProfileData);Bucket(store,Active(s)?.Id??"")[key]=value;
        return s with{ProfileData=store.ToJsonString()};
    }
    public RoleSettings SetModule(RoleSettings s,string id,bool on)=>Flag(s,"module."+id,on);
    public RoleSettings SetFunction(RoleSettings s,string id,bool on)=>Flag(s,"function."+id,on);
    public bool Shows(RoleSettings s,string key)
    {
        if(Active(s) is {} c&&Strings(c.Data,"hide").Contains(key))return false;
        return SectionEnabled(s,key);
    }
    public bool SectionEnabled(RoleSettings s,string key)
    {
        var owners=Modules.Where(m=>m.Sections.Contains(key)).ToArray();
        return owners.Length==0||owners.Any(m=>ModuleOn(s,m.Id));
    }
    public bool ShowsPage(RoleSettings s,Page page,FunctionProgram? program)
    {
        if(page.Modules.Length==0)return true;
        if(program==null)return false;
        var blocked=Disabled(s);
        return page.Modules.Any(key=>ModuleOn(s,key)&&modules.TryGetValue(key,out var ids)&&
            ids.Any(id=>!blocked.Contains(id)&&program.Functions.TryGetValue(id,out var f)&&program.Enabled(f)));
    }
    public HashSet<string> Disabled(RoleSettings s)
    {
        var active=Active(s);var saved=Saved(s);
        var result=new HashSet<string>(managed);
        foreach(var (key,ids) in modules)if(IsOn(active,saved,key))result.ExceptWith(ids);
        if(saved!=null)foreach(var pair in saved)
            if(pair.Key.StartsWith("function.")&&Scalar(pair.Value) is false)result.Add(pair.Key[9..]);
        return result;
    }
    private static JsonObject Read(string? text)
    {
        if(string.IsNullOrEmpty(text))return new();
        try{return JsonNode.Parse(text) as JsonObject??new();}catch(JsonException){return new();}
    }
    private static object? Scalar(JsonNode? n)=>n is not JsonValue v?null:
        v.TryGetValue<bool>(out var b)?b:v.TryGetValue<double>(out var d)&&double.IsFinite(d)?d:v.TryGetValue<string>(out var t)?t:null;
    private static JsonNode? Node(object? v)=>v switch{bool b=>JsonValue.Create(b),double d=>JsonValue.Create(d),string t=>JsonValue.Create(t),_=>null};
    private static JsonObject Bucket(JsonObject store,string id)
    {
        if(store[id] is JsonObject bucket)return bucket;
        var next=new JsonObject();store[id]=next;return next;
    }
    public RoleSettings Switch(RoleSettings s,string id,bool reset=false)
    {
        if(Find(id) is not {} next)return s;
        var store=Read(s.ProfileData);
        // Retain the pre-switch value when another profile does not prescribe this option.
        var baseline=Bucket(store,"");
        foreach(var key in nativeKeys)baseline["config."+key]??=Node(RoleSettingCapabilities.Read(s,key));
        if(Find(s.ProfileId) is {} previous){
            var old=Bucket(store,previous.Id);
            foreach(var key in nativeKeys)old["config."+key]=Node(RoleSettingCapabilities.Read(s,key));
        }
        if(reset)store.Remove(id);
        var bucket=Bucket(store,id);
        foreach(var key in nativeKeys){
            var value=Scalar(bucket["config."+key])??Literal(Field(Field(next.Data,"settings"),key))??Scalar(baseline["config."+key]);
            if(value!=null&&RoleSettingCapabilities.TryApply(s,key,"set",value,out var updated))s=updated;
        }
        return s with{ProfileId=id,ProfileData=store.ToJsonString()};
    }
    private static object? Valid(Parameter p,object? v)=>v switch{
        double n when p.Type=="number"&&double.IsFinite(n)=>Math.Clamp(n,p.Min,p.Max),
        bool flag when p.Type=="boolean"=>flag,
        string t when p.Type=="string"&&(p.Options.Length==0||p.Options.Contains(t))=>t,
        _=>null};
    public RoleSettings Write(RoleSettings s,string key,object value)
    {
        if(!Parameters.TryGetValue(key,out var p)||Valid(p,value) is not {} v)return s;
        var store=Read(s.ProfileData);
        Bucket(store,Active(s)?.Id??"")["param."+key]=Node(v);
        return s with{ProfileData=store.ToJsonString()};
    }
    public Dictionary<string,object> Values(RoleSettings s)
    {
        var c=Active(s);var local=Read(s.ProfileData)[c?.Id??""] as JsonObject;
        var defaults=Field(c?.Data??default,"values");
        return Parameters.Values.ToDictionary(p=>p.Id,p=>Valid(p,Scalar(local?["param."+p.Id]))??Valid(p,Literal(Field(defaults,p.Id)))??p.Initial);
    }
}
