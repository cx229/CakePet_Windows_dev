using System.Text.Json.Nodes;
namespace CakePet.Core;

// The editable document preserves unknown fields and ordering. Only modes.jsonc is rewritten.
public sealed partial class PackageEditor
{
    public string Root {get;private set;}
    public void UseDraft(PackageDraft draft)=>Root=draft.Root;
    public JsonObject Document {get;}
    public JsonObject Modes=>Object("modes");
    public JsonObject Functions=>Object("functions");
    public JsonObject Thinkings=>Object("thinkings");
    public void UpgradeLegacy(){if(IsAuthored)return;PackageMigration.Upgrade(Document);}
    public bool IsAuthored=>System.Version.TryParse(Document["version"]?.ToString(),out var version)&&version>=new System.Version(1,20)||Functions.Any(x=>x.Value is JsonObject f&&f["actions"] is JsonArray);
    public IEnumerable<JsonObject> ActionNodes(JsonArray? actions){if(actions==null)yield break;foreach(var action in actions.OfType<JsonObject>()){yield return action;foreach(var child in ActionNodes(action["actions"] as JsonArray))yield return child;}}
    public IEnumerable<(string Id,JsonObject Action)> AuthoredActions()=>Functions.Where(x=>x.Value is JsonObject).SelectMany(x=>ActionNodes(x.Value?["actions"] as JsonArray).Select(a=>(x.Key,a)));
    public PackageEditor(string root)
    {
        Root=Path.GetFullPath(root);
        Document=ArchiveIO.Read(Path.Combine(Root,"modes.jsonc"));
        PackageMigration.MoveMealReactions(Document);
        CatProfiles.UpgradeStock(Document);
        // Bring old stock swatches in line with the renderer without changing custom eye colours.
        if(Document["appearance"] is JsonObject form && form["preset"]?.ToString()=="黑酥" &&
            form["eyeLineColor"]==null && form["furColor"]?.ToString()=="000000" &&
            form["irisColor"]?.ToString()=="FFFFFF" && form["pupilColor"]?.ToString()=="050506")
        {
            form["irisColor"]=CatTemplates.Default("irisColor","黑酥");
            form["eyeLineColor"]=CatTemplates.Default("eyeLineColor","黑酥");
        }
    }
    private JsonObject Object(string key){if(Document[key] is not JsonObject o){o=new JsonObject();Document[key]=o;}return o;}
    public JsonObject Mode(string id)=>Modes[id] as JsonObject??throw new InvalidDataException("Unknown animation.");
    public JsonArray Frames(string id)
    {
        var mode=Mode(id);
        if(mode["frames"] is JsonArray frames)return frames;
        if(mode["type"]?.ToString()=="skeletal" && SkeletalMotion.Find(mode["motion"]?.ToString()) is { } motion)
            return new JsonArray(new JsonObject { ["res"]=motion.Resource, ["pose"]="0", ["delay"]=25 });
        if(mode["type"]?.ToString()!="skeletal"||mode["keyframes"] is not JsonArray keys)throw new InvalidDataException("Missing animation keyframes.");
        var rig=mode["rig"]?.ToString()??"";
        return new JsonArray(keys.OfType<JsonObject>().Select(k=>(JsonNode?)new JsonObject{["res"]=rig,["pose"]=k["pose"]?.DeepClone()??JsonValue.Create("idle"),["delay"]=k["delay"]?.DeepClone()??JsonValue.Create(120)}).ToArray());
    }
    public JsonObject Function(string path)
    {
        if(IsAuthored)return Functions[path] as JsonObject??throw new InvalidDataException("功能不存在。");
        var node=Functions;foreach(var part in path.Split('/',StringSplitOptions.RemoveEmptyEntries)){if(node[part] is not JsonObject child){var previous=node[part];child=new JsonObject();if(previous is JsonArray array)child["modes"]=array.DeepClone();node[part]=child;}node=child;}
        if(node["modes"] is not JsonArray)node["modes"]=new JsonArray();return node;
    }
    public IEnumerable<string> FunctionPaths()
    {
        IEnumerable<string> Walk(JsonObject o,string prefix)
        {foreach(var p in o){var path=prefix.Length==0?p.Key:prefix+"/"+p.Key;if(p.Key is "modes" or "thinking")continue;if(p.Value is JsonArray){yield return path;continue;}if(p.Value is not JsonObject child)continue;if(child["modes"] is JsonArray)yield return path;else foreach(var sub in Walk(child,path))yield return sub;}}
        return IsAuthored?Functions.Where(x=>x.Value is JsonObject).Select(x=>x.Key):Walk(Functions,"");
    }
    public void SetPool(string path,IEnumerable<string> modes)=>Function(path)["modes"]=new JsonArray(modes.Distinct().Select(x=>(JsonNode?)JsonValue.Create(x)).ToArray());
    public void RenameMode(string old,string name)
    {
        if(string.IsNullOrWhiteSpace(name)||Modes.ContainsKey(name))throw new InvalidDataException("动画名称为空或重复。");
        foreach(var item in Wearables(Document))
        {
            if(item["clip"]?.ToString()==old)item["clip"]=name;
            if(item["mode"]?.ToString()==old)item["mode"]=name;
        }
        var node=Mode(old).DeepClone();Modes.Remove(old);Modes[name]=node;
        foreach(var mode in Modes.Select(x=>x.Value).OfType<JsonObject>())if(mode["nextMode"]?.ToString()==old)mode["nextMode"]=name;
        if(IsAuthored){foreach(var (_,action) in AuthoredActions())if(action["type"]?.ToString()=="animation.set"&&action["modes"] is JsonArray p)for(int i=0;i<p.Count;i++)if(p[i]?.ToString()==old)p[i]=JsonValue.Create(name);}
        else foreach(var path in FunctionPaths().ToArray()){var pool=(JsonArray)Function(path)["modes"]!;for(int i=0;i<pool.Count;i++)if(pool[i]?.ToString()==old)pool[i]=JsonValue.Create(name);}
    }
    public void DeleteMode(string id)
    {
        foreach(var item in Wearables(Document).Where(a=>a["mode"]?.ToString()==id||a["clip"]?.ToString()==id).ToArray())
            (item.Parent as JsonArray)?.Remove(item);
        Modes.Remove(id);foreach(var mode in Modes.Select(x=>x.Value).OfType<JsonObject>())if(mode["nextMode"]?.ToString()==id)mode.Remove("nextMode");
        if(IsAuthored){foreach(var (_,action) in AuthoredActions())if(action["type"]?.ToString()=="animation.set"&&action["modes"] is JsonArray p)for(int i=p.Count-1;i>=0;i--)if(p[i]?.ToString()==id)p.RemoveAt(i);}
        else foreach(var path in FunctionPaths().ToArray()){var pool=(JsonArray)Function(path)["modes"]!;for(int i=pool.Count-1;i>=0;i--)if(pool[i]?.ToString()==id)pool.RemoveAt(i);}
    }
    public void AddMode(string name,string image)
    {
        if(string.IsNullOrWhiteSpace(name)||Modes.ContainsKey(name))throw new InvalidDataException("动画名称为空或重复。");
        Modes[name]=new JsonObject{["loopMode"]="off",["frames"]=new JsonArray(new JsonObject{["res"]=image,["delay"]=100})};
    }
    public void DeleteThinking(string id)
    {
        Thinkings.Remove(id);
        void Clean(JsonObject node){if(node["thinking"] is JsonObject t&&t["pool"] is JsonObject p)p.Remove(id);}
        foreach(var mode in Modes.Select(x=>x.Value).OfType<JsonObject>())Clean(mode);
        if(IsAuthored){foreach(var (_,action) in AuthoredActions())if(action["type"]?.ToString()=="thinking.set"&&action["pool"] is JsonObject p)p.Remove(id);}
        else foreach(var path in FunctionPaths().ToArray())Clean(Function(path));
    }
    private static IEnumerable<JsonObject> Wearables(JsonObject doc)=>
        ((doc["appearance"] as JsonObject)?["attachments"] as JsonArray??new JsonArray()).OfType<JsonObject>()
            .Concat((doc["wardrobe"] as JsonArray??new JsonArray()).OfType<JsonObject>())
            .Concat((doc["foodImages"] as JsonArray??new JsonArray()).OfType<JsonObject>());
    private static bool MatchesAttachment(JsonObject item,string path)=>
        string.Equals(item["res"]?.ToString().Replace((char)92,'/'),path.Replace((char)92,'/'),StringComparison.OrdinalIgnoreCase);
    public bool ImageReferenced(string path)
    {
        bool Has(JsonObject doc)=>References(doc["modes"] as JsonObject??new JsonObject(),path)||Wearables(doc).Any(i=>MatchesAttachment(i,path));
        return Has(Document)||Has(ArchiveIO.Read(Path.Combine(Root,"modes.jsonc")));
    }
    private static bool References(JsonObject modes,string path)=>modes.Select(x=>x.Value).OfType<JsonObject>().SelectMany(x=>x["frames"] as JsonArray??new JsonArray()).OfType<JsonObject>().Any(x=>string.Equals(x["res"]?.ToString().Replace('\\','/'),path.Replace('\\','/'),StringComparison.OrdinalIgnoreCase));
    public IReadOnlyList<string> Images()=>Directory.EnumerateFiles(Root,"*",SearchOption.AllDirectories).Where(x=>new[]{".png",".jpg",".jpeg",".webp",".bmp",".gif"}.Contains(Path.GetExtension(x),StringComparer.OrdinalIgnoreCase)).Select(x=>Path.GetRelativePath(Root,x).Replace('\\','/')).OrderBy(x=>x).ToArray();
    public IEnumerable<(string Label,JsonObject Node)> ThinkingReferences(string id)
    {
        foreach(var pair in Modes)if(pair.Value is JsonObject m&&m["thinking"]?["pool"] is JsonObject p&&p.ContainsKey(id))yield return ("动画 / "+pair.Key,m);
        if(IsAuthored){foreach(var (fid,action) in AuthoredActions())if(action["type"]?.ToString()=="thinking.set"&&action["pool"] is JsonObject p&&p.ContainsKey(id))yield return ("功能 / "+(Function(fid)["name"]?.ToString()??fid),action);}
        else foreach(var path in FunctionPaths()) {var f=Function(path);if(f["thinking"]?["pool"] is JsonObject p&&p.ContainsKey(id))yield return ("功能 / "+path,f);}
    }
    private string? previewJson,previewRoot;
    private RolePackage? previewCache;
    public void InvalidatePreview()=>previewCache=null;
    public RolePackage Preview()
    {
        string json=Document.ToJsonString();
        if(previewCache!=null&&previewRoot==Root&&previewJson==json)return previewCache;
        var model=RolePackage.FromDraft(Root,json,File.Exists);
        previewJson=json;previewRoot=Root;return previewCache=model;
    }
    public IReadOnlyList<string> Groups(bool thinking)=> (Document[thinking?"thinkingGroups":"modeGroups"] as JsonArray??new JsonArray()).Select(x=>x?.ToString()??"").Where(x=>x.Length>0).Distinct().ToArray();
    public IReadOnlyList<string> Membership(bool thinking,string id)=>((thinking?Thinkings:Modes)[id]?["groups"] as JsonArray??new JsonArray()).Select(x=>x?.ToString()??"").ToArray();
    public void SetMembership(bool thinking,string id,IEnumerable<string> groups){var item=(thinking?Thinkings:Modes)[id]!.AsObject();item["groups"]=new JsonArray(groups.Distinct().Select(x=>(JsonNode?)JsonValue.Create(x)).ToArray());}
    private void WriteGroups(bool thinking,IEnumerable<string> groups)=>Document[thinking?"thinkingGroups":"modeGroups"]=new JsonArray(groups.Select(x=>(JsonNode?)JsonValue.Create(x)).ToArray());
    public void AddGroup(bool thinking,string name){name=name.Trim();var groups=Groups(thinking);if(name.Length==0||name=="未分组"||groups.Contains(name))throw new InvalidDataException("分组名称为空或重复。");WriteGroups(thinking,groups.Append(name));}
    public void DissolveGroup(bool thinking,string name){WriteGroups(thinking,Groups(thinking).Where(x=>x!=name));foreach(var id in (thinking?Thinkings:Modes).Select(x=>x.Key).ToArray())if(Membership(thinking,id).Contains(name))SetMembership(thinking,id,Membership(thinking,id).Where(x=>x!=name));}
    public void MoveGroup(bool thinking,string name,int direction){var groups=Groups(thinking).ToList();var i=groups.IndexOf(name);var j=i+direction;if(i<0||j<0||j>=groups.Count)return;(groups[i],groups[j])=(groups[j],groups[i]);WriteGroups(thinking,groups);}
    public IEnumerable<(string Name,string[] Ids)> Grouped(bool thinking)
    {
        var groups=Groups(thinking);var ids=(thinking?Thinkings:Modes).Select(x=>x.Key).ToArray();
        foreach(var group in groups)yield return (group,ids.Where(id=>Membership(thinking,id).Contains(group)).ToArray());
        yield return ("未分组",ids.Where(id=>!Membership(thinking,id).Any(groups.Contains)).ToArray());
    }
    public RolePackage Save(Func<string,bool>? imageReady=null)
    {
        if(Version.TryParse(Document["version"]?.ToString(),out var schema)&&schema>Version.Parse(RolePackage.ContractVersion))
            throw new InvalidDataException("这个素材包由较新版本制作，请升级 CakePet 后再保存。");
        var path=Path.Combine(Root,"modes.jsonc");var old=File.ReadAllText(path);Document["version"]=IsAuthored?RolePackage.ContractVersion:(Document["version"]?.ToString()??"1.12");
        ArchiveIO.Write(path,Document.ToJsonString(ArchiveIO.Options));
        try{return RolePackage.Load(Root,imageReady);}catch{ArchiveIO.Write(path,old);throw;}
    }
}
