using System.Text.Json.Nodes;

namespace CakePet.Core;

// Same authored food stages as Android. Conversion is only applied to the editor draft.
public static class FoodLifecycle
{
    public const string Created="object.created",Eaten="food.eaten";
    private static JsonObject Event(string name)=>new(){["event"]=name};
    public static JsonObject? Stage(JsonObject function,string phase)=>(function["actions"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(a=>a["foodPhase"]?.ToString()==phase);
    public static bool IsLifecycle(JsonObject function)=>function["scope"]?.ToString()=="food"&&function["foodLifecycle"]?.ToString()=="true";
    private static JsonObject Phase(string phase,JsonArray actions)=>new(){["type"]="actions.sequence",["foodPhase"]=phase,["conditions"]=Event(phase),["actions"]=actions};
    public static JsonArray EnsureStage(JsonObject function,string phase)
    {
        if(function["actions"] is not JsonArray actions){actions=new();function["actions"]=actions;}
        var section=Stage(function,phase);
        if(section==null){section=Phase(phase,new());actions.Add(section);}
        section["type"]="actions.sequence";section["conditions"]=Event(phase);
        if(section["actions"] is not JsonArray children){children=new();section["actions"]=children;}
        return children;
    }
    public static void Prepare(JsonObject function,bool preserveLegacyGrowth)
    {
        // Older Windows migration wrote the flag without creating stage nodes.
        if(IsLifecycle(function)&&Stage(function,Created)!=null)
        {EnsureStage(function,Created);EnsureStage(function,Eaten);return;}
        var previous=function["actions"]?.DeepClone() as JsonArray??new();
        var condition=function["conditions"]?.DeepClone() as JsonObject;
        bool simple=condition==null||condition["event"]?.ToString()==Created||condition["all"] is JsonArray all&&all.Count==0;
        var created=simple||previous.Count==0?previous:new JsonArray(new JsonObject{["type"]="actions.sequence",["conditions"]=condition,["actions"]=previous});
        var eaten=new JsonArray();
        if(preserveLegacyGrowth)eaten.Add(new JsonObject{["type"]="size.add",["value"]="[event.foodOwner.config.feedGrowFactor]",["conditions"]=new JsonObject{["compare"]=new JsonArray(JsonValue.Create("[event.foodOwner.config.feedGrowEnabled]"),JsonValue.Create("=="),JsonValue.Create(true))}});
        function["scope"]="food";function["foodLifecycle"]=true;function["probability"]=1d;
        function["conditions"]=new JsonObject{["any"]=new JsonArray(Event(Created),Event(Eaten))};
        function["actions"]=new JsonArray(Phase(Created,created),Phase(Eaten,eaten));function.Remove("continuation");
    }
}
