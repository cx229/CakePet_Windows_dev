using System.Text.Json;
using System.Text.Json.Nodes;
namespace CakePet.Core;

// Only visual overrides are role-owned. Unedited keys continue to follow the shared package.
public static class RoleLook
{
    private static readonly string[] Fields=["appearance","wardrobe","foodImages","modes","eyePresets","facePresets","coatPresets"];
    private static JsonObject? Delta(JsonNode? basis,JsonNode? edited)
    {
        if(JsonNode.DeepEquals(basis,edited))return null;
        if(basis is JsonObject a&&edited is JsonObject b){
            var changes=new JsonObject();
            foreach(var key in a.Select(x=>x.Key).Union(b.Select(x=>x.Key))){
                if(!b.ContainsKey(key))changes[key]=new JsonObject{["remove"]=true};
                else if(Delta(a[key],b[key]) is {} diff)changes[key]=diff;
            }
            return new JsonObject{["fields"]=changes};
        }
        if(basis is JsonArray old&&edited is JsonArray next&&old.Count==next.Count&&
            edited.Parent is JsonObject&&edited.GetPropertyName() is "frames" or "keyframes"){
            var frames=new JsonObject();
            for(int i=0;i<next.Count;i++)if(Delta(old[i],next[i]) is {} diff)frames[i.ToString()]=diff;
            return new JsonObject{["frames"]=frames};
        }
        return new JsonObject{["set"]=edited?.DeepClone()};
    }
    private static JsonNode? Merge(JsonNode? current,JsonObject diff)
    {
        if(diff.ContainsKey("set"))return diff["set"]?.DeepClone();
        if(diff["fields"] is JsonObject fields&&current is JsonObject obj){
            foreach(var (key,change) in fields){
                if(change is not JsonObject edit)continue;
                if(edit.ContainsKey("remove"))obj.Remove(key);
                else if(edit.ContainsKey("set"))obj[key]=edit["set"]?.DeepClone();
                else Merge(obj[key],edit);
            }
        }
        if(diff["frames"] is JsonObject frames&&current is JsonArray list){
            foreach(var (key,change) in frames)
                if(int.TryParse(key,out var i)&&i>=0&&i<list.Count&&change is JsonObject frame){
                    if(frame.ContainsKey("set"))list[i]=frame["set"]?.DeepClone();else Merge(list[i],frame);
                }
        }
        return current;
    }
    public static string Capture(JsonObject source,JsonObject edited)
    {
        var patch=new JsonObject();
        foreach(var key in Fields)if(Delta(source[key],edited[key]) is {} change)patch[key]=change;
        return patch.Count==0?"":patch.ToJsonString();
    }
    public static void Apply(JsonObject doc,string? look)
    {
        if(string.IsNullOrWhiteSpace(look))return;
        var patch=JsonNode.Parse(look)!.AsObject();
        foreach(var key in Fields)if(patch[key] is JsonObject diff){
            if(diff.ContainsKey("set"))doc[key]=diff["set"]?.DeepClone();else Merge(doc[key],diff);
        }
    }
    public static RolePackage Load(string root,RoleEntry role,string? assets,Func<string,bool>? check=null)
    {
        if(string.IsNullOrEmpty(role.Look))return RolePackage.Load(root,check);
        var e=new PackageEditor(root);
        Apply(e.Document,role.Look);
        var pack=RolePackage.FromDraft(root,e.Document.ToJsonString(),check??File.Exists,assets);
        if(pack.PlayableModes.Count==0)throw new InvalidDataException("当前形象没有可用动画。");
        return pack;
    }

    // Resource imports already use PackageEditor.CopyImageFile/ImportAnimation to assign
    // collision-free names. Persist only the referenced additions, never a copy of the rig.
    private static IEnumerable<string> Resources(JsonNode? n)
    {
        if(n is JsonObject obj){
            foreach(var (key,node) in obj){
                if(key is "rig" or "res"&&node is JsonValue v&&v.TryGetValue<string>(out var path)&&path.Length!=0)yield return path;
                else foreach(var p in Resources(node))yield return p;
            }
        }else if(n is JsonArray a)foreach(var item in a)foreach(var p in Resources(item))yield return p;
    }
    internal static bool SameFile(string a,string b)
    {
        using var left=File.OpenRead(a);using var right=File.OpenRead(b);
        if(left.Length!=right.Length)return false;
        int size=(int)Math.Min(32768,left.Length);
        var l=new byte[size];var r=new byte[size];
        while(left.Position<left.Length){
            int n=(int)Math.Min(size,left.Length-left.Position);
            left.ReadExactly(l,0,n);right.ReadExactly(r,0,n);
            if(!l.AsSpan(0,n).SequenceEqual(r.AsSpan(0,n)))return false;
        }
        return true;
    }
    public static bool SaveExtras(PackageEditor source,PackageEditor edited,string target)
    {
        if(source.Root==edited.Root)return false;
        bool copied=false;
        foreach(var path in Resources(edited.Document).Distinct(StringComparer.OrdinalIgnoreCase)){
            var original=source.ResourcePath(path);
            var file=edited.ResourcePath(path);
            if(!File.Exists(file))continue;
            if(File.Exists(original)&&SameFile(original,file))continue;
            var dest=Path.Combine(target,Path.GetRelativePath(edited.Root,file));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);File.Copy(file,dest);copied=true;
        }
        return copied;
    }
    public static void CopyExtras(string? source,string dest)
    {
        if(source==null)return;
        if(!Directory.Exists(source))throw new InvalidDataException("找不到角色装扮资源。");
        foreach(var file in Directory.EnumerateFiles(source,"*",SearchOption.AllDirectories)){
            var rel=Path.GetRelativePath(source,file);
            if(rel.Equals("modes.jsonc",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("无效的角色资源。");
            var path=Path.Combine(dest,rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.Copy(file,path,true);
        }
    }
    private static readonly string[] LocalOnly=["MonitorId","OffsetLeft","OffsetRight","OffsetTop","OffsetBottom","Count","ClickThrough","FullScreen","ScreenConnect","HorizontalWrap"];
    private static readonly string[] Desktop=["WatchCursor","GazeMode","GazeSeconds","GazeRest","GazeSpeed","GazeRange","CursorThreshold","FollowInterest","MouseFollow","MouseSpeed","MouseDistance","FollowMode","FollowDelay","QuietTyping","DimTyping","TypingResume","PreferMouse","MouseEvents","MouseLeft","MouseRight","MouseWheel"];
    public static JsonObject Portable(RoleSettings settings)
    {
        var fields=JsonSerializer.SerializeToNode(settings,CoreJson.Default.RoleSettings)!.AsObject();
        foreach(var key in LocalOnly)fields.Remove(key);
        var windows=new JsonObject();
        foreach(var key in Desktop)if(fields.Remove(key,out var value))windows[key]=value;
        fields["windows"]=windows;
        JsonObject? saved=null;
        try{if(!string.IsNullOrWhiteSpace(settings.ProfileData))saved=JsonNode.Parse(settings.ProfileData) as JsonObject;}
        catch(JsonException){}
        fields.Remove("ProfileData");
        if(saved!=null){
            foreach(var k in saved.Select(k=>k.Key).Where(k=>k!=settings.ProfileId).ToArray())saved.Remove(k);
            fields["ProfileData"]=saved.ToJsonString();
        }
        return fields;
    }
    public static RoleSettings Recommend(RoleSettings current,JsonObject fields)
    {
        var input=fields.DeepClone().AsObject();
        foreach(var key in input.Select(x=>x.Key).Where(k=>LocalOnly.Contains(k,StringComparer.OrdinalIgnoreCase)).ToArray())input.Remove(key);
        if(input.Remove("windows",out var platform)&&platform is JsonObject windows)
            foreach(var k in Desktop)if(windows[k]!=null)input[k]=windows[k]!.DeepClone();
        return ArchiveIO.Overlay(current,input);
    }
    public static void Export(string root,RoleEntry role,string? assets,string output,string name,string author,string note,bool customized,bool settings)
    {
        using var stage=new PackageDraft(root);
        var e=new PackageEditor(stage.Root);
        if(customized){Apply(e.Document,role.Look);CopyExtras(assets,stage.Root);}
        var doc=e.Document;
        if(!e.IsAuthored)e.UpgradeLegacy();
        if(!e.IsAuthored)throw new InvalidDataException("请先在素材包编辑器升级功能格式。");
        doc["sourcePackageId"]=doc["id"]?.DeepClone();
        doc["contentVersion"]??="1.0";
        doc["id"]=Guid.NewGuid().ToString("N");doc["name"]=name.Trim();
        doc["shortName"]=role.ShortName;doc["note"]=note.Trim();
        if(doc["appearance"]?["sourceAuthors"] is JsonArray credits){
            var names=(doc["authors"]??=new JsonArray()).AsArray();
            foreach(var value in credits)if(value!=null&&!names.Any(a=>a?.ToString()==value.ToString()))names.Add(value.DeepClone());
        }
        if(!string.IsNullOrWhiteSpace(author)){
            var authors=(doc["authors"]??=new JsonArray()).AsArray();
            if(!authors.Any(a=>a?.ToString()==author.Trim()))authors.Insert(0,JsonValue.Create(author.Trim()));
        }
        doc.Remove("draft");doc.Remove("recommendedSettings");
        if(settings)doc["recommendedSettings"]=Portable(role.Settings);
        var verified=e.Save();
        foreach(var file in Resources(doc).Distinct(StringComparer.OrdinalIgnoreCase))
            if(!File.Exists(verified.ResolveAsset(file)))throw new InvalidDataException("缺少素材文件："+file);
        ArchiveIO.Zip(output,zip=>ArchiveIO.Tree(zip,stage.Root));
    }
}
