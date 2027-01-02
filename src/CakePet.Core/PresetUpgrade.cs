using System.Text.Json.Nodes;

namespace CakePet.Core;

// Only touch known experimental templates. A custom sequence or replacement PNG is user data.
public static class PresetUpgrade
{
    // Installed presets have private copies of both files. Add missing ledge keys
    // first, so even an interrupted update leaves the old manifest playable.
    public static bool AddLedgePoses(string path,JsonObject local,string bundled,JsonObject stock)
    {
        if(local["ledgeEdition"]!=null||stock["ledgeEdition"]?.ToString()!="1"||
           local["version"]?.ToString()!=RolePackage.ContractVersion||local["id"]?.ToString()!="baisu-rig"||
           local["modes"] is not JsonObject modes||stock["modes"] is not JsonObject clips||
           modes.ContainsKey("吸附预备")||modes.ContainsKey("吸附起身"))return false;
        const string file="skeletal/baisu.cp3d.json";
        var target=Path.Combine(path,file);
        var model=ArchiveIO.Read(target);
        if(model["renderer"]?.ToString()!=CatPose.Renderer||model["poses"] is not JsonObject poses||
           poses["探头·1"]==null||ArchiveIO.Read(Path.Combine(bundled,file))["poses"] is not JsonObject keys)return false;
        string[] names=["吸附预备","吸附起身"];
        foreach(var name in names){
            string key=name+"·1";
            if(keys[key]==null||clips[name]==null||poses.ContainsKey(key)&&!JsonNode.DeepEquals(poses[key],keys[key]))return false;
        }
        bool changed=false;
        foreach(var name in names){
            string key=name+"·1";
            if(poses[key]==null){poses[key]=keys[key]!.DeepClone();changed=true;}
            modes[name]=clips[name]!.DeepClone();
        }
        if(local["functions"]?["f010"] is JsonObject fn&&stock["functions"]?["f010"] is JsonObject preset){
            var old=preset.DeepClone().AsObject();
            var actions=old["actions"]!.AsArray();
            actions[0]!["modes"]![0]="探头中";
            actions.Insert(0,new JsonObject{["type"]="facing.randomize"});
            if(JsonNode.DeepEquals(fn,old))local["functions"]!["f010"]=preset.DeepClone();
        }
        if(changed){
            ArchiveIO.Write(target,model.ToJsonString());
            SkeletalRigAsset.Invalidate(target);
        }
        local["ledgeEdition"]=1;
        if(local["contentVersion"]?.ToString()=="1.4")local["contentVersion"]="1.5";
        return true;
    }

    // Compare against the exact faulty definitions shipped in the Windows trial.
    // The catalog calls this only for shared built-ins. Never overwrite authored edits.
    public static bool RepairWindowsClicks(JsonObject local,JsonObject stock)
    {
        if(local["id"]?.ToString()!="baisu-rig"||local["version"]?.ToString()!=RolePackage.ContractVersion||
           local["contentVersion"]?.ToString() is not ("1.2" or "1.3")||
           local["functions"] is not JsonObject functions||stock["functions"] is not JsonObject presets)return false;
        bool changed=false;
        foreach(string key in new[]{"f_size_reset_four","f_food_create_three"}){
            if(functions[key] is not JsonObject current||current["platform"]?.ToString()!="android"||
               presets[key] is not JsonObject replacement||replacement["platform"]!=null)continue;
            var prior=replacement.DeepClone().AsObject();prior["platform"]="android";
            if(prior["actions"]?[0] is not JsonObject cue||cue["type"]?.ToString()!="vibration.play")continue;
            cue.Remove("platform");
            if(!JsonNode.DeepEquals(current,prior))continue;
            functions[key]=replacement.DeepClone();changed=true;
        }
        return changed;
    }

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

    // Upgrade an untouched stock priority list only. Keep custom functions, clips and order.
    private static void AddMouseBindings(PackageEditor editor,PackageEditor template)
    {
        var doc=editor.Document;
        if(doc["mousePresetVersion"]!=null||template.Document["mousePresetVersion"]?.ToString()!="1"||
           doc["functionOrder"] is not JsonArray order||doc["functionGroups"] is not JsonArray groups||
           doc["rules"]?["r004"]?["selection"] is not JsonArray {Count:1} selection||
           selection[0]?["functions"] is not JsonArray priority||
           !priority.Select(x=>x?.ToString()).SequenceEqual(new[]{"f020","f018","f016","f001"}))return;
        var functions=template.Functions.Select(p=>p.Key).Where(k=>k.StartsWith("f_mouse_",StringComparison.Ordinal)).ToArray();
        var clips=template.Modes.Select(p=>p.Key).Where(id=>template.Membership(false,id).Contains("鼠标交互")).ToArray();
        if(functions.Length!=6||clips.Length!=4||functions.Any(editor.Functions.ContainsKey)||clips.Any(editor.Modes.ContainsKey))return;
        foreach(string id in clips)editor.Modes[id]=template.Modes[id]!.DeepClone();
        if(!editor.Groups(false).Contains("鼠标交互"))editor.AddGroup(false,"鼠标交互");
        if(!groups.Any(x=>x?.ToString()=="鼠标交互"))groups.Add("鼠标交互");
        int insert=order.TakeWhile(x=>x?.ToString()!="f001").Count();
        if(insert<order.Count)insert++;
        foreach(string id in functions)
        {
            editor.Functions[id]=template.Functions[id]!.DeepClone();
            if(!order.Any(x=>x?.ToString()==id))order.Insert(insert++,JsonValue.Create(id));
        }
        priority.Insert(3,JsonValue.Create("f_mouse_walk"));
        priority.Insert(4,JsonValue.Create("f_mouse_park"));
        // Only augment the original proximity condition. User conditions take precedence.
        if(editor.Functions["f_role_encounter"]?["actions"] is JsonArray {Count:>0} encounter&&
           encounter[0] is JsonObject greet&&template.Functions["f_role_encounter"]?["actions"]?[0]?["conditions"] is JsonObject guard&&
           JsonNode.DeepEquals(greet["conditions"],guard["all"]?[0]))greet["conditions"]=guard.DeepClone();
        doc["mousePresetVersion"]=1;
    }

    // Reconstruct the last shipped values for comparison only. A renamed or
    // edited binding, a custom duration or any changed frame stays intact.
    private static JsonObject PreviousBindings(PackageEditor stock)
    {
        var prior=new JsonObject();
        foreach(string id in new[]{"f001","f019","f028","f_pat_window","f_landscape_home","f_landscape_quiet"})
            prior[id]=stock.Functions[id]?.DeepClone();
        if(stock.Document["feedbackEdition"]==null)return prior;
        foreach(string id in new[]{"f_landscape_home","f_landscape_quiet"})prior[id]?.AsObject().Remove("platform");
        foreach(var action in prior["f001"]!["actions"]!.AsArray().Take(2))
            if(action?["modes"] is JsonArray modes)
                for(int i=modes.Count-1;i>=0;i--)if(modes[i]?.ToString() is "侧尾" or "拍尾" or "打哈欠" or "伸懒腰")modes.RemoveAt(i);
        var preview=prior["f028"]!["actions"]![0]!.AsObject();
        preview.Remove("avoidCurrent");preview["modes"]=new JsonArray("摸摸头");
        var pat=prior["f019"]!.AsObject();pat["name"]="摸摸头－复杂";
        var actions=pat["actions"]!.AsArray();
        var bonus=actions[2];actions.RemoveAt(2);actions.Insert(1,bonus);
        var branches=actions[2]!["actions"]!.AsArray();
        branches[0]!["conditions"]!["compare"]![2]=4;
        branches[1]!["conditions"]=new JsonObject{["compare"]=new JsonArray("[self.vars.mood]",">=",5)};
        branches[2]!["conditions"]!["compare"]![2]=-3;
        var normal=branches[3]!["actions"]!.AsArray();
        while(normal.Count>3)normal.RemoveAt(3);
        prior["f_pat_simple"]=new JsonObject{["name"]="摸摸头－简单",["enabled"]=false,
            ["groups"]=pat["groups"]!.DeepClone(),["conditions"]=pat["conditions"]!.DeepClone(),["actions"]=normal.DeepClone()};
        return prior;
    }
    internal static void UpgradeFeedback(PackageEditor editor,PackageEditor stock)
    {
        var doc=editor.Document;
        if(doc["feedbackEdition"]!=null||stock.Document["feedbackEdition"]?.ToString()!="1"||
            doc["id"]?.ToString()!="baisu-rig"||doc["appearance"]?["model"]?.ToString()!="baisu/2")return;
        var prior=PreviousBindings(stock);
        var functions=editor.Functions;
        bool Unchanged(string id)=>JsonNode.DeepEquals(functions[id],prior[id]);
        var oldRule=new JsonObject{["conditions"]=prior["f019"]!["conditions"]!.DeepClone(),
            ["selection"]=new JsonArray(new JsonObject{["type"]="priority",["functions"]=new JsonArray("f_pat_simple","f019")})};
        if(Unchanged("f019")&&Unchanged("f_pat_simple")&&Unchanged("f_pat_window")&&doc["rules"] is JsonObject rules&&
            JsonNode.DeepEquals(rules["r_pat_choice"],oldRule)&&
            !rules.Any(x=>x.Key!="r_pat_choice"&&x.Value?.ToJsonString().Contains("f_pat_simple")==true))
        {
            functions["f019"]=stock.Functions["f019"]!.DeepClone();
            functions.Remove("f_pat_simple");rules.Remove("r_pat_choice");
            if(doc["functionOrder"] is JsonArray order)
                for(int i=order.Count-1;i>=0;i--)if(order[i]?.ToString()=="f_pat_simple")order.RemoveAt(i);
        }
        foreach(string id in new[]{"f028","f_landscape_home","f_landscape_quiet"})
            if(Unchanged(id))functions[id]=stock.Functions[id]!.DeepClone();
        foreach(var (id,entry) in stock.Functions)
        {
            if(!id.StartsWith("f_mouse_",StringComparison.Ordinal)||entry is not JsonObject next)continue;
            var prev=next.DeepClone().AsObject();prev.Remove("platform");
            if(JsonNode.DeepEquals(functions[id],prev))functions[id]=next.DeepClone();
        }
        if(Unchanged("f001")&&new[]{"侧尾","拍尾","打哈欠","伸懒腰"}.All(editor.Modes.ContainsKey))
            functions["f001"]=stock.Functions["f001"]!.DeepClone();
        if(doc["variables"]?["mood"] is JsonObject mood)
        {
            foreach(var key in new[]{"idlePools","idleRhythm"})
                if(JsonNode.DeepEquals(mood[key],PriorMood(stock,key)))mood[key]=stock.Document["variables"]!["mood"]![key]!.DeepClone();
        }
        doc["feedbackEdition"]=1;
    }
    private static JsonNode PriorMood(PackageEditor stock,string key)
    {
        var previous=stock.Document["variables"]!["mood"]![key]!.DeepClone();
        if(stock.Document["feedbackEdition"]==null)return previous;
        if(key=="idleRhythm")
        {
            previous["steadyMs"]=new JsonArray(16000,32000);previous["restAfterMs"]=90000;previous["accentChance"]=.35;
        }
        else if(previous is JsonArray {Count:4})
            foreach(var (i,lo,hi) in new[]{(0,7,10),(1,3,6),(2,-6,-3),(3,-10,-7)})
            {previous[i]!["from"]=lo;previous[i]!["to"]=hi;}
        return previous;
    }

    internal static void UpgradeIdle(PackageEditor editor,PackageEditor stock)
    {
        var doc=editor.Document;
        if(doc["idleEdition"]!=null||stock.Document["idleEdition"]?.ToString()!="1")return;
        var functions=editor.Functions;
        var priorBindings=PreviousBindings(stock);
        if(doc["variables"]?["mood"] is JsonObject mood && mood["idleRhythm"]==null &&
           JsonNode.DeepEquals(functions["f001"],priorBindings["f001"]) &&
           JsonNode.DeepEquals(mood["idlePools"],PriorMood(stock,"idlePools")))
            mood["idleRhythm"]=stock.Document["variables"]!["mood"]!["idleRhythm"]!.DeepClone();
        var old=priorBindings["f019"]!.DeepClone();
        old.AsObject().Remove("keepCurrentReaction");
        var actions=old["actions"]!.AsArray();
        actions.RemoveAt(3);
        actions[1]!.AsObject().Remove("conditions");
        var branches=actions[2]!["actions"]!.AsArray();
        var overload=branches[0]!["actions"]!.AsArray();
        overload.RemoveAt(overload.Count-1);
        foreach(var (index,op) in new[]{(1,"subtract"),(2,"add")})
            branches[index]!["actions"]!.AsArray().Add(new JsonObject{
                ["type"]="variable.set",["variable"]="mood",["operation"]=op,["value"]=3});
        if(!functions.ContainsKey("f_pat_window")&&JsonNode.DeepEquals(functions["f019"],old))
        {
            functions["f019"]=(functions.ContainsKey("f_pat_simple")?priorBindings:stock.Functions)["f019"]!.DeepClone();
            functions["f_pat_window"]=stock.Functions["f_pat_window"]!.DeepClone();
            if(doc["functionOrder"] is JsonArray order&&!order.Any(n=>n?.ToString()=="f_pat_window"))order.Add("f_pat_window");
        }
        foreach(var name in new[]{"摸摸头","摸摸头-探头","摇头"})
        {
            var prior=stock.Mode(name).DeepClone();
            if(name!="摇头")prior["duration"]=new JsonObject{["min"]=name=="摸摸头"?2000:3000,["max"]=4000};
            if(name!="摸摸头-探头")prior["nextMode"]=name=="摸摸头"?"摇头":"生气";
            if(JsonNode.DeepEquals(prior,editor.Modes[name]))editor.Modes[name]=stock.Mode(name).DeepClone();
        }
        doc["idleEdition"]=1;
    }

    public static void Run(string root,string? bundled=null)
    {
        const string rig="skeletal/baisu.cp3d.json";
        if(!File.Exists(Path.Combine(root,rig)))return;
        var outside=Path.Combine(root,"外出");
        var file=Path.Combine(root,"modes.jsonc");
        var raw=File.ReadAllText(file);
        if((bundled==null||raw.Contains("\"feedbackEdition\"")&&raw.Contains("\"idleEdition\"")&&raw.Contains("\"interactionEdition\"")&&raw.Contains("\"tailAnchorEdition\"")&&raw.Contains("\"comicEdition\"")&&raw.Contains("\"restEdition\"")&&raw.Contains("\"boxNapEdition\"")&&raw.Contains("\"mousePresetVersion\""))&&!Directory.Exists(outside)&&!raw.Contains("\"炸毛-立毛\""))return;
        if(bundled!=null&&raw.Contains("\"f_mouse_walk\"")&&!raw.Contains("\"mousePresetVersion\""))
            UpgradeMouseTrial(root,bundled);
        var editor=new PackageEditor(root);
        var doc=editor.Document;
        if(doc["id"]?.ToString()!="baisu-rig"||doc["appearance"]?["model"]?.ToString()!="baisu/2")return;
        var modes=editor.Modes;
        bool changed=false;
        if(bundled!=null&&doc["tailAnchorEdition"]==null)
        {
            var stock=new PackageEditor(bundled);
            foreach(var id in new[]{"拍尾","闹脾气","暴怒"})
            {
                if(modes[id] is not JsonObject mode||stock.Modes[id]?["defaultComic"] is not JsonObject preset)continue;
                var previous=preset.DeepClone().AsObject();
                previous["side"]=1;
                if(!JsonNode.DeepEquals(mode["defaultComic"],previous))continue;
                if(JsonNode.DeepEquals(mode["comic"],previous))mode["comic"]=preset.DeepClone();
                mode["defaultComic"]=preset.DeepClone();
            }
            doc["tailAnchorEdition"]=1;
            changed=true;
        }
        // Add missing presets once. Preserve renamed, edited or deleted actions
        // on later launches and only expand an untouched stock menu.
        if(bundled!=null&&(doc["comicEdition"]==null||doc["restEdition"]==null||doc["boxNapEdition"]==null||doc["mousePresetVersion"]==null)&&SkeletalRigAsset.HasPose(editor.ResourcePath(rig),"idle")&&
           CatPose.IsCat(SkeletalRigAsset.Model(editor.ResourcePath(rig))))
        {
            var template=new PackageEditor(bundled);
            bool missingActions=doc["comicEdition"]==null||doc["restEdition"]==null||doc["boxNapEdition"]==null;
            AddMouseBindings(editor,template);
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
            changed=missingActions||doc["mousePresetVersion"]!=null;
        }
        if(bundled!=null&&doc["interactionEdition"]==null)
        {
            var template=new PackageEditor(bundled);
            foreach(var (id,was,next) in new[]{("wheelUp","抬头回应","高兴"),("wheelDown","短暂趴下","摸头低落")})
                if(editor.Functions["f_mouse_"+id]?["actions"] is JsonArray {Count:1} cmds&&
                   cmds[0]?["modes"] is JsonArray {Count:1} list&&list[0]?.ToString()==was&&modes[next]!=null)
                    list[0]=next;
            if(modes["摊平睡"]?["comic"]?["gesture"]?.ToString()=="sprawl")
            {
                (doc["hiddenModes"]??=new JsonObject())["摊平睡"]=modes["摊平睡"]!.DeepClone();
                void RemoveReference(JsonNode? node)
                {
                    if(node is JsonObject obj)
                    {
                        if(obj["modes"] is JsonArray ids)
                            for(int i=ids.Count-1;i>=0;i--)if(ids[i]?.ToString()=="摊平睡")ids.RemoveAt(i);
                        foreach(var item in obj)RemoveReference(item.Value);
                    }
                    else if(node is JsonArray array)foreach(var child in array)RemoveReference(child);
                }
                RemoveReference(editor.Functions);modes.Remove("摊平睡");
            }
            if(doc["variables"]?["mood"] is JsonObject mood&&template.Document["variables"]?["mood"] is JsonObject bounded)
                foreach(string key in new[]{"min","max","idlePools"})mood[key]??=bounded[key]?.DeepClone();
            if(editor.Functions["f_role_encounter"] is JsonObject encounter&&
                JsonNode.DeepEquals(encounter["conditions"],template.Functions["f_role_encounter"]?["conditions"]))
                encounter["pairGreeting"]=true;
            doc["interactionEdition"]=1;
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
            return res.StartsWith("外出/")&&CatTemplates.StockPortrait(res,path)!=null;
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
        if(bundled!=null&&doc["idleEdition"]==null)
        {
            UpgradeIdle(editor,new PackageEditor(bundled));
            changed|=doc["idleEdition"]!=null;
        }
        if(bundled!=null&&doc["feedbackEdition"]==null)
        {
            UpgradeFeedback(editor,new PackageEditor(bundled));
            changed|=doc["feedbackEdition"]!=null;
        }
        if(changed)editor.Save();
        // Upgrading a manifest never removes files from the material directory.
    }
}
