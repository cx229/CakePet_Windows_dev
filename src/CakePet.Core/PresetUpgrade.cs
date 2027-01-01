using System.Text.Json.Nodes;

namespace CakePet.Core;

// Only touch known experimental templates. A custom sequence or replacement PNG is user data.
public static class PresetUpgrade
{
    // Only migrate the empty event stubs shipped in the first mouse trial.
    // The marker also preserves an action deliberately cleared after this upgrade.
    public static void UpgradeMouseTrial(string root,string bundled)
    {
        var path=Path.Combine(root,"modes.jsonc");
        var text=File.ReadAllText(path);
        if(text.Contains("\"mousePresetVersion\"")||!text.Contains("\"f_mouse_walk\""))return;
        var editor=new PackageEditor(root);
        var doc=editor.Document;
        if(doc["id"]?.ToString()!="baisu-rig"||doc["modeGroups"] is not JsonArray groups)return;
        var stock=ArchiveIO.Read(Path.Combine(bundled,"modes.jsonc"));
        if(stock["mousePresetVersion"]?.ToString()!="1")return;
        bool changed=false;
        foreach(var cue in new[]{"leftDown","rightDown","wheelUp","wheelDown"})
        {
            var key="f_mouse_"+cue;
            if(editor.Functions[key] is not JsonObject current||current["actions"] is not JsonArray {Count:0}||
                stock["functions"]?[key] is not JsonObject preset||preset["actions"] is not JsonArray actions||
                actions[0]?["modes"]?[0]?.ToString() is not string name||editor.Modes.ContainsKey(name)||
                stock["modes"]?[name] is not JsonObject mode)continue;
            var stub=preset.DeepClone().AsObject();stub["actions"]=new JsonArray();
            if(!JsonNode.DeepEquals(current,stub))continue;
            editor.Modes[name]=mode.DeepClone();
            current["actions"]=actions.DeepClone();
            changed=true;
        }
        if(!changed)return;
        if(!groups.Any(g=>g?.ToString()=="鼠标交互"))groups.Add(JsonValue.Create("鼠标交互"));
        doc["mousePresetVersion"]=1;
        editor.Save();
    }

    public static void Run(string root)
    {
        const string rig="skeletal/baisu.cp3d.json";
        if(!File.Exists(Path.Combine(root,rig)))return;
        var outside=Path.Combine(root,"外出");
        var fish=Path.Combine(root,"支鱼");
        var file=Path.Combine(root,"modes.jsonc");
        if(!Directory.Exists(outside)&&!Directory.Exists(fish)&&!File.ReadAllText(file).Contains("\"炸毛-立毛\""))return;
        var editor=new PackageEditor(root);
        var doc=editor.Document;
        if(doc["id"]?.ToString()!="baisu-rig"||doc["appearance"]?["model"]?.ToString()!="baisu/2")return;
        var modes=editor.Modes;
        bool changed=false;
        if(modes["炸毛"]?["keyframes"] is JsonArray {Count:4} keys&&keys[2]?["pose"]?.ToString()=="炸毛·3"&&
           modes["炸毛-立毛"]?["keyframes"]?[0]?["pose"]?.ToString()=="炸毛-立毛·1"&&modes["生气"]==null)
        {
            editor.RenameMode("炸毛","生气");
            editor.RenameMode("炸毛-立毛","炸毛");
            var angry=editor.Mode("生气");
            var preset=new JsonObject{["left"]="angry",["right"]="angry",["transition"]="cut"};
            angry["defaultEyes"]=preset;angry["eyes"]??=preset.DeepClone();
            var third=angry["keyframes"]![2]!.AsObject();
            if(JsonNode.DeepEquals(third["eyes"],new JsonObject{["left"]="angry",["transition"]="cut"}))
            {third.Remove("eyes");third.Remove("defaultEyes");}
            changed=true;
        }
        foreach(var (id,index,eye) in new[]{("落地",0,"squeeze"),("落地",1,"squeeze"),("扒鱼",3,"squeeze"),
            ("扒鱼",4,"squeeze"),("吸引落空",-1,"round"),("吸引落空-探头",-1,"round")})
        {
            if(modes[id] is not JsonObject mode||mode["rig"]?.ToString()!=rig)continue;
            var target=index<0?mode:mode["keyframes"] is JsonArray frames&&frames.Count>index?frames[index] as JsonObject:null;
            if(target==null||target["defaultEyes"]!=null)continue;
            var expected=new JsonObject{["left"]=eye,["transition"]="cut"};
            if(JsonNode.DeepEquals(expected,target["eyes"])){target["defaultEyes"]=expected;changed=true;}
        }
        bool Recognized(string res)
        {
            var path=editor.ResourcePath(res);
            if(!File.Exists(path))return false;
            if(res.StartsWith("外出/"))return CatTemplates.StockPortrait(res,path)!=null;
            var name=res switch{"支鱼/芝麻酥.png"=>"Sesame","支鱼/雪花酥.png"=>"Snow",_=>null};
            if(name==null)return false;
            using var image=typeof(CatTemplates).Assembly.GetManifestResourceStream("CakePet.Food."+name);
            using var source=File.OpenRead(path);
            return image!=null&&image.Length==source.Length&&
                System.Security.Cryptography.SHA256.HashData(image).AsSpan().SequenceEqual(System.Security.Cryptography.SHA256.HashData(source));
        }
        if(doc["appearance"]?["skeletonEnabled"]?.ToString()!="false"&&
           modes["外出"] is JsonObject away&&away["frames"] is JsonArray {Count:1} framesOut&&
           framesOut[0] is JsonObject item&&item["res"]?.ToString() is string res&&res.StartsWith("外出/")&&
           item.All(p=>p.Key is "res" or "delay")&&Recognized(res)&&SkeletalRigAsset.HasPose(editor.ResourcePath(rig),"外出·1"))
        {
            away.Remove("frames");away["type"]="skeletal";away["rig"]=rig;
            away["keyframes"]=new JsonArray(new JsonObject{["pose"]="外出·1",["delay"]=item["delay"]?.DeepClone()??120});
            changed=true;
        }
        if(changed)editor.Save();
        bool Used(JsonNode? n,string name)=>n switch{
            JsonArray list=>list.Any(v=>Used(v,name)),JsonObject o=>o.Any(p=>Used(p.Value,name)),
            JsonValue value=>string.Equals(value.ToString().Replace('\\','/'),name,StringComparison.OrdinalIgnoreCase),_=>false};
        foreach(var name in CatTemplates.Names.Select(k=>"外出/"+k+".png").Concat(new[]{"支鱼/芝麻酥.png","支鱼/雪花酥.png"}))
            if(!Used(doc,name)&&Recognized(name))File.Delete(editor.ResourcePath(name));
        foreach(var dir in new[]{outside,fish})
            if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
    }
}
