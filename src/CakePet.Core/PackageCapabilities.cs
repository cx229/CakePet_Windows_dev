using System.Text.Json;
using System.Text.Json.Nodes;
using static CakePet.Core.FunctionProgram;

namespace CakePet.Core;

// Capabilities are explicit prerequisites, not a promise about the version on another device.
public sealed class PackageCapabilities
{
    private readonly HashSet<string> supported=new(StringComparer.Ordinal){"pointer.position","pointer.buttons","pointer.wheel","input.tap","input.clicks","role.observed","behavior.profiles"};
    private readonly List<string> issues=new();
    public IReadOnlyList<string> Issues=>issues;
    public string Summary {get;}
    public bool Supports(string key)=>supported.Contains(key);
    public bool Available(JsonElement node)=>OnWindows(node)&&Items(Field(node,"requires")).All(k=>Supports(Text(k)));
    public PackageCapabilities(JsonElement doc,bool skeleton,bool eyes)
    {
        if(skeleton)supported.Add("rig");
        if(eyes)supported.Add("eyes.gaze");
        if(skeleton&&Text(Field(Field(doc,"appearance"),"model")) is "baisu/1" or "baisu/2")
            foreach(var key in CatLayer.Mounts)supported.Add("mount."+key);
        var summary=new List<string>();
        if(skeleton)summary.Add(eyes?"骨骼 · 视线":"骨骼");
        var windows=0;var android=0;var pointer=false;
        void Check(JsonElement n,string label){
            if(!OnWindows(n))return;
            foreach(var value in Items(Field(n,"requires"))){
                var key=Text(value);
                if(!Supports(key))issues.Add(label+" · Windows 缺少 "+key);
            }
        }
        void Inspect(JsonElement item){
            if(item.ValueKind==JsonValueKind.Object){
                if(Text(Field(item,"event")).StartsWith("mouse."))pointer=true;
                foreach(var field in item.EnumerateObject())Inspect(field.Value);
            }else if(item.ValueKind==JsonValueKind.Array)foreach(var v in item.EnumerateArray())Inspect(v);
        }
        void InspectTable(JsonElement table,bool functions=false){
            if(table.ValueKind!=JsonValueKind.Object)return;
            foreach(var field in table.EnumerateObject()){
                var entry=field.Value;
                var name=Text(Field(entry,"name"));if(name=="")name=field.Name;
                Check(entry,name);
                if(!functions)continue;
                var platform=Text(Field(entry,"platform"));
                if(platform=="android")android++;
                if(platform=="windows")windows++;
                if(OnWindows(entry))Inspect(Field(entry,"conditions"));
            }
        }
        InspectTable(Field(doc,"functions"),true);
        Inspect(Field(doc,"compoundConditions"));
        var behavior=Field(doc,"behavior");
        foreach(var key in new[]{"modules","profiles","parameters"})InspectTable(Field(behavior,key));
        foreach(var page in Items(Field(behavior,"pages")))Check(page,Text(Field(page,"name")));
        if(pointer)summary.Add("Windows 鼠标交互");
        if(windows>0)summary.Add(windows+" 项仅 Windows");
        if(android>0)summary.Add(android+" 项仅 Android");
        if(issues.Count>0)summary.Add(issues.Count+" 项缺少能力");
        Summary=string.Join("  ·  ",summary);
    }
}
