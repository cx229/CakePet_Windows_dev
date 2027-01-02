using System.Text.Json.Nodes;

namespace CakePet.Core;

// A library is local to the editor. Only the selected appearance is copied to the pack.
public sealed class AppearanceLibrary
{
    public static readonly (string Name,string Keys)[] Parts=[
        ("毛色与描边","furColor outlineColor"),
        ("身体花纹","pattern markColor stripeStyle stripeTipColor jadeScales"),
        ("眼睛配色","irisColor pupilColor irisTop gradientEyes eyeFill highlightColor eyeRimColor eyeLineColor eyeAccentColor"),
        ("眼型","eyeStyle"),
        ("脸型与嘴巴","faceStyle faceContour cheekFur whiskers chinStyle chinColor jadeCurl blush mole mouthColor"),
        ("耳朵","earSize earShape wolfLock earTag fireflyClip jadeEars lightEars darkEars cloudEarring rubyDrop moonHook iceFlower"),
        ("尾巴","tailLength tailWidths jadeStreak indigoTail brushTail whiteTip stars wrapTail jadeTail glowTail cloudTail seafoamTail lilacTail brassRing"),
        ("装扮","wolfLock bow bell trailScarf jadeBeads knotCharm windCharm silkHat iceFlower nightFlower moonHook petalCollar rangerHat crescentCollar songHalo featherWings starCape starPatch rubyDrop starCollar brassRing dragonHorns crownHorns cloudEarring tasselCollar goldGuard earTag visor shades scarf fireflyClip goldRibbon wrapPaw wrapTail wrapColor stars attachments"),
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
        copy["wolfLock"]??=copy["faceStyle"]?.ToString()=="wolf";
        copy["lightEars"]??=copy["faceStyle"]?.ToString()=="nuomi";
        copy["glowTail"]??=copy["faceStyle"]?.ToString()=="firefly";
        // Keep omitted switches explicit when borrowing from other palettes.
        foreach(string key in new[]{"brushTail","whiteTip","dragonHorns","jadeEars","jadeScales","jadeTail",
            "crownHorns","cloudEarring","tasselCollar","goldGuard","darkEars","cloudTail",
            "starPatch","rubyDrop","starCollar","brassRing","seafoamTail",
            "trailScarf","jadeBeads","jadeStreak","knotCharm","windCharm","indigoTail","silkHat","iceFlower","nightFlower","moonHook","petalCollar","rangerHat","crescentCollar","songHalo","featherWings","starCape","lilacTail"})copy[key]??=false;
        copy["stars"]??=copy["faceStyle"]?.ToString()=="nuomi";
        copy["bell"]??=copy["faceStyle"]?.ToString()=="yuan";
        return copy;
    }
    // Apply only editable visuals. Keep identity, food and imported attachments
    // on the destination, including when writing a sparse motion/frame layer.
    public static string[] CopyVisuals(JsonObject form,string name)
    {
        var source=Snapshot(Builtin(name));
        source["faceStyle"]??="";
        source["eyeFill"]??=source["gradientEyes"]?.ToString()=="true"?(name=="芝麻酥"?"split":"gradient"):"solid";
        foreach(string key in new[]{"bow","earTag","visor","shades","scarf","fireflyClip","goldRibbon"})
            source[key]??=false;
        var fields=Parts.SelectMany(part=>part.Keys.Split(' ')).Distinct()
            .Where(key=>key is not ("attachments" or "foodChoice" or "foodArt")).ToArray();
        foreach(string key in fields)
            if(source[key] is {} value)form[key]=value.DeepClone();else form.Remove(key);
        return fields;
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
    public JsonObject Archived=>Map("archived");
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
    // Compare effective appearance values, independent of UI metadata and how
    // the preset serialized omitted switches or 100% scale factors.
    private static JsonObject Comparable(JsonObject form)
    {
        var value=Snapshot(form);
        foreach(string key in new[]{"preset","skinName","foodChoice","foodChoices"})value.Remove(key);
        foreach(string key in new[]{"bow","earTag","visor","shades","scarf","fireflyClip","goldRibbon"})value[key]??=false;
        foreach(string key in new[]{"bodyWidth","headWidth","lineWidth","headSize","earSize","eyeSize","eyeSpacing","pawSize","tailLength"})
            value[key]??=1;
        if(value["attachments"] is JsonArray {Count:0})value.Remove("attachments");
        foreach(string key in value.Select(x=>x.Key).Where(x=>x.EndsWith("Color")||x=="irisTop").ToArray())
            value[key]=value[key]?.ToString().TrimStart('#').ToUpperInvariant();
        return value;
    }
    public static bool Same(JsonObject a,JsonObject b)=>Name(a)==Name(b)&&JsonNode.DeepEquals(Comparable(a),Comparable(b));
    public JsonObject Original(string name)=>Personal[name] is JsonObject saved?saved.DeepClone().AsObject():
        Builtin(CatTemplates.Names.Contains(name)?name:"白酥");
    public bool Modified(JsonObject data)=>!Same(data,Original(Name(data)));
    // Merge only this editor's pending changes into a freshly opened library.
    // A fork starts with the source pack's drafts, leaving its entries untouched.
    public void MergeSession(JsonObject looks,JsonObject recent,AppearanceLibrary? source=null)
    {
        if(source!=null)
            foreach(var (name,draft) in source.Drafts)Drafts[name]=draft?.DeepClone();
        foreach(var (name,value) in looks)
            if(value is JsonObject form)Stage(form);else Drafts.Remove(name);
        foreach(var (name,value) in recent)Recent[name]=value?.DeepClone();
    }
    public void Remember(JsonObject data)
    {
        Stage(data);
        Save();
    }
    public void Stage(JsonObject data)
    {
        if(Modified(data))Drafts[Name(data)]=Snapshot(data);
        else Drafts.Remove(Name(data));
    }
    public void SaveAs(string name,JsonObject data)
    {
        if(string.IsNullOrWhiteSpace(name)||CatTemplates.Names.Contains(name))throw new InvalidDataException("请使用新的形象名称。");
        var snapshot=Snapshot(data);snapshot["skinName"]=name;
        Personal[name]=snapshot;Archived.Remove(name);Drafts.Remove(name);Save();
    }
    public void Apply(PackageEditor editor,JsonObject form,string name,bool persist=true)
    {
        var copy=Snapshot(form);
        var current=editor.Document["appearance"]!.AsObject();
        if(current["skeletonEnabled"] is {} enabled)copy["skeletonEnabled"]=enabled.DeepClone();
        // Personal food selections survive full changes. Borrowing food is explicit.
        foreach(var field in new[]{"foodChoice","foodChoices"})
            if(current[field] is {} meal)copy[field]=meal.DeepClone();else copy.Remove(field);
        var still=copy["still"]?.ToString()??"白酥";
        CatTemplates.SelectStill(editor.Document,still,editor.Root);
        Recent[name]=DateTime.UtcNow.Ticks;if(persist)Save();
        editor.Document["appearance"]=copy;
    }
}
