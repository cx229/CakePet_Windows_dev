using System.Text.Json.Nodes;

namespace CakePet.Core;

// Only touch known experimental templates. A custom sequence or replacement PNG is user data.
public static class PresetUpgrade
{
    public static void Run(string root,string? bundled=null)
    {
        const string rig="skeletal/baisu.cp3d.json";
        if(!File.Exists(Path.Combine(root,rig)))return;
        var outside=Path.Combine(root,"外出");
        var fish=Path.Combine(root,"支鱼");
        var file=Path.Combine(root,"modes.jsonc");
        var raw=File.ReadAllText(file);
        if((bundled==null||raw.Contains("\"comicEdition\"")&&raw.Contains("\"restEdition\"")&&raw.Contains("\"boxNapEdition\""))&&!Directory.Exists(outside)&&!Directory.Exists(fish)&&!raw.Contains("\"炸毛-立毛\""))return;
        var editor=new PackageEditor(root);
        var doc=editor.Document;
        if(doc["id"]?.ToString()!="baisu-rig"||doc["appearance"]?["model"]?.ToString()!="baisu/2")return;
        var modes=editor.Modes;
        bool changed=false;
        // Add missing presets once. Preserve renamed, edited or deleted actions
        // on later launches and only expand an untouched stock menu.
        if(bundled!=null&&(doc["comicEdition"]==null||doc["restEdition"]==null||doc["boxNapEdition"]==null)&&SkeletalRigAsset.HasPose(editor.ResourcePath(rig),"idle")&&
           CatPose.IsCat(SkeletalRigAsset.Model(editor.ResourcePath(rig))))
        {
            var template=new PackageEditor(bundled);
            var additions=new List<string>();
            var stock=new List<string>{"静坐","宕机","摇头","趴着","扒鱼","走路","蠕动","翻滚","高兴"};
            foreach(var (group,edition) in new[]{("情绪","comicEdition"),("睡眠与休息","restEdition")})
            {
                bool installed=doc[edition]!=null;
                bool added=false;
                foreach(var (id,node) in template.Modes)
                {
                    if(id=="纸箱睡"||node is not JsonObject mode||mode["defaultComic"]==null||!template.Membership(false,id).Contains(group))continue;
                    if(installed){stock.Add(id);continue;}
                    if(modes.ContainsKey(id))continue;
                    modes[id]=mode.DeepClone();
                    additions.Add(id);added=true;
                }
                if(added&&!editor.Groups(false).Contains(group))editor.AddGroup(false,group);
                if(!installed)doc[edition]=1;
            }
            // The box is a standalone clip. Leave menu pools and custom bindings alone.
            if(doc["boxNapEdition"]==null&&template.Modes["纸箱睡"] is JsonObject box&&
                SkeletalRigAsset.HasPose(editor.ResourcePath(rig),"跳起·1"))
            {
                if(!modes.ContainsKey("纸箱睡"))
                {
                    modes["纸箱睡"]=box.DeepClone();
                    if(!editor.Groups(false).Contains("睡眠与休息"))editor.AddGroup(false,"睡眠与休息");
                }
                doc["boxNapEdition"]=1;
            }
            if(editor.Functions["f040"]?["actions"] is JsonArray {Count:>0} actions&&
               actions[0]?["type"]?.ToString()=="animation.set"&&actions[0]?["modes"] is JsonArray pool&&
               pool.Select(n=>n?.ToString()).SequenceEqual(stock))
                foreach(string id in additions)pool.Add(id);
            changed=true;
        }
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
