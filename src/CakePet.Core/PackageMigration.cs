using System.Text.Json.Nodes;

namespace CakePet.Core;

// Convert authored bindings, not template IDs or image paths. Unknown legacy
// paths are retained as disabled functions and in the original source snapshot.
public static class PackageMigration
{
    private static JsonObject All(params JsonNode[] nodes)=>new(){["all"]=new JsonArray(nodes)};
    private static JsonObject C(string key,string op,object value)=>new(){["compare"]=new JsonArray(JsonValue.Create("["+key+"]"),JsonValue.Create(op),value switch{bool b=>JsonValue.Create(b),double n=>JsonValue.Create(n),int n=>JsonValue.Create(n),string t=>JsonValue.Create(t),_=>null})};
    private static JsonObject E(string name)=>new(){["event"]=name};
    private static JsonObject Signal(string name,string key,object value)=>new(){["signal"]=new JsonObject{["event"]=name,["filters"]=new JsonArray(C("event."+key,"==",value))}};
    // Only move the original two stock links in an editor draft. Loading a
    // package never writes it back, and customized animation chains stay intact.
    internal static void MoveMealReactions(JsonObject root)
    {
        if(root["id"]?.ToString() is not ("baisu-rig" or "baiasu") ||
           root["modes"] is not JsonObject modes || root["functions"] is not JsonObject functions ||
           functions["f023"] is not JsonObject eat || !JsonNode.DeepEquals(eat["conditions"],E("food.consumed")) ||
           eat["actions"] is not JsonArray {Count:4} actions ||
           actions[0] is not JsonObject mood || mood["variable"]?.ToString()!="mood" ||
           actions[3] is not JsonObject thoughts || thoughts["type"]?.ToString()!="thinking.set")return;

        JsonObject Play(string mode,bool snapped)=>new()
        {
            ["type"]="animation.set",["modes"]=new JsonArray(JsonValue.Create(mode)),
            ["conditions"]=C("self.snapped","==",snapped)
        };
        bool Stock(string suffix,bool snapped,int index)
        {
            var bite=Play("投食"+suffix,snapped);
            bite["interrupt"]=true;
            return modes["投食"+suffix] is JsonObject mode && mode["nextMode"]?.ToString()=="高兴"+suffix &&
                modes["高兴"+suffix] is JsonObject && JsonNode.DeepEquals(actions[index],bite);
        }
        if(!Stock("",false,1)||!Stock("-探头",true,2))return;
        modes["投食"]!.AsObject().Remove("nextMode");
        modes["投食-探头"]!.AsObject().Remove("nextMode");
        actions.Insert(3,Play("高兴-探头",true));
        actions.Insert(2,Play("高兴",false));
    }

    public static bool Upgrade(JsonObject root)
    {
        if(root["version"]?.ToString()=="1.12")return Upgrade112(root);
        if(Version.TryParse(root["version"]?.ToString(),out var version)&&version>=new Version(1,20))return false;
        if(root["functions"] is not JsonObject original)return false;
        var old=new Dictionary<string,JsonNode>();
        void Walk(JsonNode? n,string path)
        {
            if(n is JsonArray||n is JsonObject o&&o["modes"] is JsonArray){old[path]=n!;return;}
            if(n is JsonObject group)foreach(var pair in group)if(pair.Key is not ("thinking" or "modes"))Walk(pair.Value,path.Length==0?pair.Key:path+"/"+pair.Key);
        }
        Walk(original,"");
        var used=new HashSet<string>();var functions=new JsonObject();var groups=new List<string>();
        void Add(string id,string name,string group,JsonObject condition,JsonArray actions,string scope="role",bool enabled=true)
        {
            if(!groups.Contains(group))groups.Add(group);
            functions[id]=new JsonObject{["name"]=name,["groups"]=new JsonArray(JsonValue.Create(group)),["scope"]=scope,["conditions"]=condition,["actions"]=actions,["enabled"]=enabled};
        }
        void Append(JsonArray actions,string path,JsonObject? guard=null,bool interrupt=false)
        {
            if(!old.TryGetValue(path,out var source))return;used.Add(path);
            var pool=source as JsonArray??source["modes"] as JsonArray;
            if(pool!=null&&pool.Count>0)
            {
                var animation=new JsonObject{["type"]="animation.set",["modes"]=pool.DeepClone()};
                if(interrupt)animation["interrupt"]=true;
                if(guard!=null)animation["conditions"]=guard.DeepClone();
                actions.Add(animation);
            }
            if(source is JsonObject f&&f["thinking"] is JsonObject thought)
            {
                var action=thought.DeepClone().AsObject();action["type"]="thinking.set";if(guard!=null)action["conditions"]=guard.DeepClone();actions.Add(action);
            }
        }
        JsonObject Ready()=>All(C("self.dragging","==",false),C("self.throwing","==",false),C("self.flying","==",false));
        JsonObject Idle()=>All(C("self.dragging","==",false),C("self.throwing","==",false),C("self.flying","==",false),C("self.foodLureActive","==",false),C("self.forageTravelActive","==",false));
        JsonObject Snapped(bool on)=>C("self.snapped","==",on);
        void One(string id,string name,string group,string path,JsonObject condition,bool interrupt=true)
        {var actions=new JsonArray();Append(actions,path,null,interrupt);if(actions.Count>0)Add(id,name,group,condition,actions);}
        void Pair(string id,string name,string group,string normal,string snapped,JsonObject condition)
        {var actions=new JsonArray();Append(actions,normal,Snapped(false),true);Append(actions,snapped,Snapped(true),true);if(actions.Count>0)Add(id,name,group,condition,actions);}
        var standby=new JsonArray();Append(standby,"standby/pool",All(Snapped(false),C("self.config.moveEnabled","==",true)));Append(standby,"standby/static_pool",All(Snapped(false),C("self.config.moveEnabled","==",false)));Append(standby,"snap/pool",Snapped(true));
        if(standby.Count>0)Add("idle","待机","待机与移动",Idle(),standby);
        One("snap_enter","吸附","待机与移动","snap/snap_head",E("physics.snapEntered"));
        var drag=new JsonArray();
        Append(drag,"touch/lift_up/slow",All(C("self.relativeVx",">",-1.5),C("self.relativeVx","<",1.5)),true);
        Append(drag,"touch/lift_up/left_medium",All(C("self.relativeVx",">",-3.5),C("self.relativeVx","<=",-1.5)),true);
        Append(drag,"touch/lift_up/left_fast",C("self.relativeVx","<=",-3.5),true);
        Append(drag,"touch/lift_up/right_medium",All(C("self.relativeVx",">=",1.5),C("self.relativeVx","<",3.5)),true);
        Append(drag,"touch/lift_up/right_fast",C("self.relativeVx",">=",3.5),true);
        if(drag.Count>0)Add("drag","拖动角色","拖动与抛掷",All(C("self.dragging","==",true),C("self.config.moveEnabled","==",true)),drag);
        One("throw","抛掷","拖动与抛掷","touch/roll",C("self.throwing","==",true));
        One("throw_landed","抛掷落地","拖动与抛掷","touch/jump_down",E("physics.throwEnded"));
        One("leap","飞跃","待机与移动","climb/leap/leap",C("self.flying","==",true));
        One("leap_landed","飞跃落地","待机与移动","climb/leap/landing",E("physics.leapLanded"));
        One("forage","觅食移动","觅食与投喂","climb/forage/move",All(C("self.forageTravelActive","==",true),Snapped(false)));
        Pair("lure","吸引","觅食与投喂","feed/lure","snap/feed/lure",C("self.foodLureActive","==",true));
        Pair("lure_lost","吸引落空","觅食与投喂","feed/lure_fail","snap/feed/lure_fail",All(E("food.lureLost"),Ready()));
        Pair("eat","吃到食物","觅食与投喂","feed/eat","snap/feed/eat",E("food.consumed"));
        Pair("pat","摸摸头","玩家交互","pat_head/pat_head","snap/pat_head/pat_head",All(Signal("input.clicks","count",2),Ready()));
        One("menu_action","菜单动作","玩家交互","menu/pool",All(E("menu.actionSelected"),Ready()));
        Add("food_create_three","三击生成食物","玩家交互",Signal("input.clicks","count",3),new JsonArray(new JsonObject{["type"]="food.create"}));
        Add("size_reset_four","四击恢复大小","玩家交互",Signal("input.clicks","count",4),new JsonArray(new JsonObject{["type"]="size.reset"}));
        var food=new JsonArray();Append(food,"feed/food");
        if(food.Count>0){Add("food","食物","食物",E("object.created"),food,"food");functions["food"]!["foodLifecycle"]=true;}
        var preview=new JsonArray();
        Append(preview,"menu/preview",C("self.previewStyle","==","static_pool"));
        if(!old.ContainsKey("menu/preview"))Append(preview,"standby/static_pool",C("self.previewStyle","==","static_pool"));
        Append(preview,"standby/pool",C("self.previewStyle","==","standby"));
        Append(preview,"menu/summoned",C("self.previewStyle","==","summoned"));
        if(preview.Count>0)Add("preview","首页展示","首页展示",All(),preview,"preview");
        int extra=0;
        foreach(var path in old.Keys.Where(x=>!used.Contains(x)).ToArray())
        {var actions=new JsonArray();Append(actions,path);Add("legacy_"+(++extra),path,"未定义",All(),actions,enabled:false);}
        root["legacyFunctions"]=original.DeepClone();root["functions"]=functions;
        root["functionGroups"]=new JsonArray(groups.Select(g=>(JsonNode?)JsonValue.Create(g)).ToArray());
        root["functionOrder"]=new JsonArray(functions.Select(f=>(JsonNode?)JsonValue.Create(f.Key)).ToArray());
        root["variables"]=new JsonObject();root["compoundConditions"]=new JsonObject();root["rules"]=new JsonObject();
        root["version"]=RolePackage.ContractVersion;
        root["usage"]="功能由条件与行为组成；物理、窗口与屏幕能力由引擎和设置提供。";
        return true;
    }

    // Frozen Android 1.12 migration contract at ee388d95. Resource IDs and user text
    // are copied from the input, never from the bundled white-cat package.
    private static bool Upgrade112(JsonObject root)
    {
        if(root["functions"] is not JsonObject original)return false;
        var template=JsonNode.Parse("""{"functionGroups":["待机","拖动与抛掷","吸附","摸摸头","投食","攀岩及移动","角色展示","其他"],"compoundConditions":{"c_idle":{"name":"非吸附待机","description":"角色未被拖动、抛掷、飞跃或吸附，也不在吸引食物或前往觅食的过程中。移动开关不影响这个判断；待机不等于静止。","group":"角色状态","scope":"role","conditions":{"all":[{"compare":["[self.dragging]","==",false]},{"compare":["[self.throwing]","==",false]},{"compare":["[self.flying]","==",false]},{"compare":["[self.snapped]","==",false]},{"compare":["[self.foodLureActive]","==",false]},{"compare":["[self.forageTravelActive]","==",false]}]}},"c_snap_idle":{"name":"吸附待机中","description":"角色吸附在边缘，没有被拖动、抛掷、飞跃，也未受到食物吸引。","group":"角色状态","scope":"role","conditions":{"all":[{"compare":["[self.dragging]","==",false]},{"compare":["[self.throwing]","==",false]},{"compare":["[self.flying]","==",false]},{"compare":["[self.snapped]","==",true]},{"compare":["[self.foodLureActive]","==",false]}]}},"c_ready":{"name":"可以互动","description":"角色未被拖动、抛掷或飞跃，可用于普通互动的条件判断。","group":"角色状态","scope":"role","conditions":{"all":[{"compare":["[self.dragging]","==",false]},{"compare":["[self.throwing]","==",false]},{"compare":["[self.flying]","==",false]}]}},"c_drag_slow":{"name":"轻晃拖动","description":"移动开启时，角色正在被拖动，横向速度较低（包括几乎没有横向位移）。移动关闭时仍可手动拖动，但引擎不采样拖动速度。rw/s 表示每秒移动的角色显示宽度数。","group":"玩家交互","scope":"role","conditions":{"all":[{"compare":["[self.dragging]","==",true]},{"compare":["[self.config.moveEnabled]","==",true]},{"compare":["[self.relativeVx]",">",-1.5]},{"compare":["[self.relativeVx]","<",1.5]}]}},"c_drag_left_medium":{"name":"中速向左拖动","description":"移动开启时，角色正在被玩家以中等横向速度向左拖动。移动关闭时仍可手动拖动，但引擎不采样拖动速度。rw/s 表示每秒移动的角色显示宽度数。","group":"玩家交互","scope":"role","conditions":{"all":[{"compare":["[self.dragging]","==",true]},{"compare":["[self.config.moveEnabled]","==",true]},{"compare":["[self.relativeVx]",">",-3.5]},{"compare":["[self.relativeVx]","<=",-1.5]}]}},"c_drag_left_fast":{"name":"快速向左拖动","description":"移动开启时，角色正在被玩家快速向左拖动。移动关闭时仍可手动拖动，但引擎不采样拖动速度。rw/s 表示每秒移动的角色显示宽度数。","group":"玩家交互","scope":"role","conditions":{"all":[{"compare":["[self.dragging]","==",true]},{"compare":["[self.config.moveEnabled]","==",true]},{"compare":["[self.relativeVx]","<=",-3.5]}]}},"c_drag_right_medium":{"name":"中速向右拖动","description":"移动开启时，角色正在被玩家以中等横向速度向右拖动。移动关闭时仍可手动拖动，但引擎不采样拖动速度。rw/s 表示每秒移动的角色显示宽度数。","group":"玩家交互","scope":"role","conditions":{"all":[{"compare":["[self.dragging]","==",true]},{"compare":["[self.config.moveEnabled]","==",true]},{"compare":["[self.relativeVx]",">=",1.5]},{"compare":["[self.relativeVx]","<",3.5]}]}},"c_drag_right_fast":{"name":"快速向右拖动","description":"移动开启时，角色正在被玩家快速向右拖动。移动关闭时仍可手动拖动，但引擎不采样拖动速度。rw/s 表示每秒移动的角色显示宽度数。","group":"玩家交互","scope":"role","conditions":{"all":[{"compare":["[self.dragging]","==",true]},{"compare":["[self.config.moveEnabled]","==",true]},{"compare":["[self.relativeVx]",">=",3.5]}]}},"c_throw":{"name":"正在抛掷","description":"移动及抛掷开关开启，且角色正处于抛掷状态。","group":"角色状态","scope":"role","conditions":{"all":[{"compare":["[self.throwing]","==",true]},{"compare":["[self.config.moveEnabled]","==",true]},{"compare":["[self.config.throwEnabled]","==",true]}]}}},"functions":{"f_menu_open":{"name":"打开菜单","scope":"role","groups":["其他"],"conditions":{"signal":{"event":"input.holdReleased","filters":[{"compare":["[event.seconds]",">=",0.5]}]}},"actions":[{"type":"menu.open"}]},"f_menu_vibrate":{"name":"长按振动","scope":"role","groups":["其他"],"conditions":{"signal":{"event":"input.holdReached","filters":[{"compare":["[event.seconds]","==",0.5]}]}},"actions":[{"type":"vibration.play","duration":30}]},"f001":{"name":"普通待机","groups":["待机"],"conditions":{"all":[{"compound":"c_idle"},{"compare":["[self.config.moveEnabled]","==",true]}]},"actions":[{"type":"animation.set","modes":[],"avoidCurrent":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f002":{"name":"静止待机","groups":["待机"],"conditions":{"all":[{"compound":"c_idle"},{"compare":["[self.config.moveEnabled]","==",false]}]},"actions":[{"type":"animation.set","modes":[],"avoidCurrent":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f003":{"name":"轻晃提起","groups":["拖动与抛掷"],"conditions":{"compound":"c_drag_slow"},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f004":{"name":"中速向左提起","groups":["拖动与抛掷"],"conditions":{"compound":"c_drag_left_medium"},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f005":{"name":"快速向左提起","groups":["拖动与抛掷"],"conditions":{"compound":"c_drag_left_fast"},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f006":{"name":"中速向右提起","groups":["拖动与抛掷"],"conditions":{"compound":"c_drag_right_medium"},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f007":{"name":"快速向右提起","groups":["拖动与抛掷"],"conditions":{"compound":"c_drag_right_fast"},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f008":{"name":"滚动","groups":["拖动与抛掷"],"conditions":{"compound":"c_throw"},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f009":{"name":"抛掷落地","groups":["拖动与抛掷"],"conditions":{"event":"physics.throwEnded"},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f010":{"name":"探头中","groups":["吸附"],"conditions":{"event":"physics.snapEntered"},"actions":[{"type":"facing.randomize"},{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}},{"type":"vibration.play","duration":30}]},"f011":{"name":"吸附待机","groups":["吸附"],"conditions":{"compound":"c_snap_idle"},"actions":[{"type":"animation.set","modes":[]},{"type":"thinking.set","policy":"off","pool":{}}]},"f012":{"name":"吸附摸摸头","groups":["摸摸头"],"conditions":{"all":[{"event":"input.doubleTap"},{"compare":["[self.snapped]","==",true]},{"compound":"c_ready"}]},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f019":{"name":"普通摸摸头","groups":["摸摸头"],"conditions":{"all":[{"event":"input.doubleTap"},{"compare":["[self.snapped]","==",false]},{"compound":"c_ready"}]},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f013":{"name":"吸附吸引","groups":["投食"],"conditions":{"all":[{"compare":["[self.foodLureActive]","==",true]},{"compare":["[self.snapped]","==",true]}]},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f014":{"name":"吸附吸引落空","groups":["投食"],"conditions":{"all":[{"event":"food.lureLost"},{"compare":["[self.snapped]","==",true]},{"compound":"c_ready"}]},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f015":{"name":"吸附投食","groups":["投食"],"conditions":{"all":[{"event":"food.consumed"},{"compare":["[self.snapped]","==",true]}]},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f020":{"name":"普通吸引","groups":["投食"],"conditions":{"all":[{"compare":["[self.foodLureActive]","==",true]},{"compare":["[self.snapped]","==",false]}]},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f021":{"name":"普通吸引落空","groups":["投食"],"conditions":{"all":[{"event":"food.lureLost"},{"compare":["[self.snapped]","==",false]},{"compound":"c_ready"}]},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f023":{"name":"普通投食","groups":["投食"],"conditions":{"all":[{"event":"food.consumed"},{"compare":["[self.snapped]","==",false]}]},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f016":{"name":"飞跃","groups":["攀岩及移动"],"conditions":{"all":[{"compare":["[self.flying]","==",true]}]},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f017":{"name":"飞跃落地","groups":["攀岩及移动"],"conditions":{"event":"physics.leapLanded"},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f018":{"name":"觅食移动","groups":["攀岩及移动"],"conditions":{"all":[{"compare":["[self.forageTravelActive]","==",true]},{"compare":["[self.snapped]","==",false]}]},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]},"f022":{"name":"食物展示","groups":["投食"],"scope":"food","conditions":{"event":"object.created"},"actions":[{"type":"animation.set","modes":[]}]},"f024":{"name":"首页预览","groups":["角色展示"],"scope":"preview","conditions":{"all":[{"compare":["[self.previewStyle]","==","preview"]}]},"actions":[{"type":"animation.set","modes":[]}]},"f025":{"name":"已召唤展示","groups":["角色展示"],"scope":"preview","conditions":{"all":[{"compare":["[self.previewStyle]","==","summoned"]}]},"actions":[{"type":"animation.set","modes":[]}]},"f026":{"name":"首页普通待机","groups":["角色展示"],"scope":"preview","conditions":{"all":[{"compare":["[self.previewStyle]","==","standby"]}]},"actions":[{"type":"animation.set","modes":[]}]},"f027":{"name":"首页静止待机","groups":["角色展示"],"scope":"preview","conditions":{"all":[{"compare":["[self.previewStyle]","==","static_pool"]}]},"actions":[{"type":"animation.set","modes":[]}]},"f028":{"name":"首页点击反应","groups":["角色展示"],"scope":"preview","conditions":{"all":[{"event":"input.tap"},{"compare":["[self.previewPatEnabled]","==",true]},{"compare":["[self.previewStyle]","!=","summoned"]}]},"actions":[{"type":"animation.set","modes":[],"interrupt":true}]},"f040":{"name":"菜单动作","groups":["其他"],"conditions":{"all":[{"event":"menu.actionSelected"},{"compound":"c_ready"}]},"actions":[{"type":"animation.set","modes":[],"interrupt":true},{"type":"thinking.set","policy":"off","pool":{}}]}},"rules":{"r004":{"conditions":{"compound":"c_ready"},"selection":[{"type":"priority","functions":["f020","f013","f011","f018","f016","f001","f002"]}]}}}""")!.AsObject();
        var paths=new Dictionary<string,string>(StringComparer.Ordinal){["f001"]="standby/pool",["f002"]="standby/static_pool",["f003"]="touch/lift_up/slow",["f004"]="touch/lift_up/left_medium",["f005"]="touch/lift_up/left_fast",["f006"]="touch/lift_up/right_medium",["f007"]="touch/lift_up/right_fast",["f008"]="touch/roll",["f009"]="touch/jump_down",["f010"]="snap/snap_head",["f011"]="snap/pool",["f012"]="snap/pat_head/pat_head",["f013"]="snap/feed/lure",["f014"]="snap/feed/lure_fail",["f015"]="snap/feed/eat",["f016"]="climb/leap/leap",["f017"]="climb/leap/landing",["f018"]="climb/forage/move",["f019"]="pat_head/pat_head",["f020"]="feed/lure",["f021"]="feed/lure_fail",["f022"]="feed/food",["f023"]="feed/eat",["f024"]="menu/preview",["f025"]="menu/summoned",["f026"]="standby/pool",["f027"]="standby/static_pool",["f028"]="pat_head/pat_head",["f040"]="menu/pool"};
        var definitions=template["functions"]!.AsObject();
        var output=new JsonObject();var retained=root["legacyUnmappedFunctions"]?.DeepClone() as JsonObject??new JsonObject();
        var known=paths.Values.ToHashSet(StringComparer.Ordinal);
        JsonNode? Leaf(string path)
        {
            JsonNode? current=original;foreach(var part in path.Split('/')){if(current is not JsonObject o)return null;current=o[part];}return current;
        }
        void Retain(string key,JsonNode? value)=>retained[key]=value?.DeepClone();
        void Scan(JsonObject obj,string prefix)
        {
            foreach(var pair in obj)
            {
                var key=prefix.Length==0?pair.Key:prefix+"/"+pair.Key;
                if(known.Contains(key)){if(pair.Value is JsonObject leaf)foreach(var field in leaf)if(field.Key is not ("modes" or "thinking" or "note" or "usage"))Retain(key+"/"+field.Key,field.Value);}
                else if(known.Any(p=>p.StartsWith(key+"/",StringComparison.Ordinal))&&pair.Value is JsonObject group)Scan(group,key);
                else Retain(key,pair.Value);
            }
        }
        Scan(original,"");
        foreach(var pair in definitions)
        {
            var fn=pair.Value!.DeepClone().AsObject();
            if(!paths.TryGetValue(pair.Key,out var path)){output[pair.Key]=fn;continue;}
            var old=Leaf(path);if(old==null)continue;
            var primary=pair.Key is not ("f026" or "f027" or "f028");
            var oldObject=old as JsonObject;var modes=old as JsonArray??oldObject?["modes"] as JsonArray;
            if(primary)
            {
                if(modes==null)Retain(path,old);
                else if(modes.Any(x=>x is not JsonValue v||!v.TryGetValue<string>(out var id)||string.IsNullOrWhiteSpace(id)||root["modes"] is not JsonObject catalog||!catalog.ContainsKey(id)))Retain(path+"/modes",modes);
                foreach(var field in new[]{"note","usage"})if(oldObject?[field] is JsonNode value)fn[field]=value.DeepClone();
            }
            var actions=fn["actions"]!.AsArray();var thought=oldObject?["thinking"] as JsonObject;
            foreach(var action in actions.OfType<JsonObject>())
            {
                if(action["type"]?.ToString()=="animation.set")action["modes"]=new JsonArray((modes??new JsonArray()).Where(x=>x is JsonValue v&&v.TryGetValue<string>(out _)).Select(x=>x!.DeepClone()).ToArray());
                if(action["type"]?.ToString()=="thinking.set"&&thought!=null){foreach(var field in thought)if(field.Key!="type")action[field.Key]=field.Value?.DeepClone();action["policy"]??="cycle";action["pool"]??=new JsonObject();}
            }
            if(primary&&oldObject?.ContainsKey("thinking")==true&&(thought==null||!actions.OfType<JsonObject>().Any(x=>x["type"]?.ToString()=="thinking.set")))Retain(path+"/thinking",oldObject["thinking"]);
            output[pair.Key]=fn;
        }
        var rules=template["rules"]!.DeepClone().AsObject();
        foreach(var entry in rules.ToArray())
        {
            if(entry.Value is not JsonObject rule||rule["selection"] is not JsonArray selection)continue;
            foreach(var group in selection.OfType<JsonObject>().ToArray())
            {
                var ids=(group["functions"] as JsonArray??new()).Where(x=>x!=null&&output.ContainsKey(x.ToString())).Select(x=>x!.DeepClone()).ToArray();
                if(ids.Length<2)selection.Remove(group);else group["functions"]=new JsonArray(ids);
            }
            if(selection.Count==0)rules.Remove(entry.Key);
        }
        root["legacyFunctions"]=original.DeepClone();root["functions"]=output;
        root["functionGroups"]=template["functionGroups"]!.DeepClone();root["compoundConditions"]=template["compoundConditions"]!.DeepClone();root["rules"]=rules;root["variables"]=new JsonObject();root["gestureSchema"]=1;root["version"]=RolePackage.ContractVersion;
        root["functionOrder"]=new JsonArray(output.Select(p=>(JsonNode?)JsonValue.Create(p.Key)).ToArray());
        if(retained.Count>0)root["legacyUnmappedFunctions"]=retained;
        return true;
    }
}
