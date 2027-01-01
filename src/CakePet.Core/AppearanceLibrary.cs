using System.Text.Json.Nodes;

namespace CakePet.Core;

// A library is local to the editor. Only the selected appearance is copied to the pack.
public sealed class AppearanceLibrary
{
    public static readonly (string Name,string Keys)[] Parts=[
        ("毛色与描边","furColor outlineColor"),
        ("身体花纹","pattern markColor"),
        ("眼睛配色","irisColor pupilColor irisTop gradientEyes"),
        ("眼型","eyeStyle"),
        ("脸型与嘴巴","faceStyle mouthColor"),
        ("耳朵","earSize earTag"),
        ("尾巴","tailLength tailWidths stars wrapTail"),
        ("装扮","bow bell earTag visor shades scarf wrapPaw wrapTail wrapColor stars attachments"),
        ("肉垫","pads padColor"),
        ("食物","foodChoice foodArt"),
        ("身体比例","bodyWidth headWidth headSize eyeSize eyeSpacing lineWidth pawSize tailLength earSize tailWidths")];
    public static string Name(JsonObject form)=>form["skinName"]?.ToString()??form["still"]?.ToString()??"白酥";
    public static JsonObject Builtin(string name)
    {
        var form=new JsonObject();CatTemplates.Apply(form,name);return form;
    }
    public static JsonObject Snapshot(JsonObject source)
    {
        var copy=Builtin(CatTemplates.Names.Contains(source["still"]?.ToString())?source["still"]!.ToString():"白酥");
        foreach(var (field,value) in source)copy[field]=value?.DeepClone();
        copy.Remove("skeletonEnabled");
        copy["eyeStyle"]??=copy["faceStyle"]?.ToString()??"";
        copy["stars"]??=copy["faceStyle"]?.ToString()=="nuomi";
        copy["bell"]??=copy["faceStyle"]?.ToString()=="yuan";
        return copy;
    }
    public static JsonObject Borrow(JsonObject current,JsonObject source,IEnumerable<int> parts)
    {
        var from=Snapshot(source);var result=Snapshot(current);
        foreach(int part in parts)
            foreach(var key in Parts[part].Keys.Split(' '))
                if(from[key]!=null)result[key]=from[key]!.DeepClone();else result.Remove(key);
        if(result["visor"]?.ToString()=="true")result["shades"]=false;
        if(result["wrapTail"]?.ToString()=="true")result["stars"]=false;
        result.Remove("preset");
        return result;
    }
    private readonly string path;
    private readonly string packKey;
    private readonly JsonObject store;
    private JsonObject Map(string key)=>(store[key]??=new JsonObject()).AsObject();
    public JsonObject Bundles=>Map("bundles");
    public JsonObject Personal=>Map("personal");
    public JsonObject Drafts=>(Map("drafts")[packKey]??=new JsonObject()).AsObject();
    public JsonObject Favorites=>Map("favorites");
    public JsonObject Recent=>Map("recent");
    public AppearanceLibrary(string directory,string packRoot)
    {
        Directory.CreateDirectory(directory);
        path=Path.Combine(directory,"appearances.json");
        packKey=Path.GetFullPath(packRoot).TrimEnd(Path.DirectorySeparatorChar);
        store=File.Exists(path)?ArchiveIO.Read(path):new JsonObject();
    }
    public void Save()=>ArchiveIO.Write(path,store.ToJsonString());
    public void Remember(JsonObject data)
    {
        Drafts[Name(data)]=Snapshot(data);
        Save();
    }
    public void SaveAs(string name,JsonObject data)
    {
        if(string.IsNullOrWhiteSpace(name)||CatTemplates.Names.Contains(name))throw new InvalidDataException("请使用新的形象名称。");
        var snapshot=Snapshot(data);snapshot["skinName"]=name;
        Personal[name]=snapshot;Drafts.Remove(name);Save();
    }
    public void Apply(PackageEditor editor,JsonObject form,string name)
    {
        var copy=Snapshot(form);
        var current=editor.Document["appearance"]!.AsObject();
        if(current["skeletonEnabled"] is {} enabled)copy["skeletonEnabled"]=enabled.DeepClone();
        // Personal food selections survive full changes. Borrowing food is explicit.
        if(current["foodChoice"] is {} meal)copy["foodChoice"]=meal.DeepClone();
        var still=copy["still"]?.ToString()??"白酥";
        CatTemplates.SelectStill(editor.Document,still,editor.Root);
        Recent[name]=DateTime.UtcNow.Ticks;Save();
        editor.Document["appearance"]=copy;
    }
}
