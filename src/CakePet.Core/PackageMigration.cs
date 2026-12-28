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
    public static bool Upgrade(JsonObject root)
    {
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
        root["version"]="1.21";
        root["usage"]="功能由条件与行为组成；物理、窗口与屏幕能力由引擎和设置提供。";
        return true;
    }
}
