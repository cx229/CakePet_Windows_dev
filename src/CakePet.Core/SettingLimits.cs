using System.Text.Json.Nodes;
namespace CakePet.Core;
public sealed record SettingLimit(double Min,double Max,double? Default=null);
public sealed record NumericSetting(string Key,string Label,string Group,double Min,double Max,double Step,string Unit,
    double? HardMin=null,double? HardMax=null)
{
    // Min/Max are the comfortable factory span. Only edited bounds use the full domain.
    public double Floor=>HardMin??Min;
    public double Ceiling=>HardMax??Max;
}
public static class SettingLimits
{
    public static IReadOnlyList<NumericSetting> Specs {get;}=new NumericSetting[]{
        new("Count","召唤数量","显示与交互",1,30,1,"个"),new("Scale","大小","显示与交互",.5,3,.01,"倍",.01,30),new("Opacity","透明度","显示与交互",0,1,.01,""),
        new("MaxSpeed","最大速度","移动",0,20000,100,"px/s",0,80000),new("Gravity","重力强度","移动",0,10000,100,"px/s²",0,80000),new("Bounce","反弹系数","移动",0,2,.1,"",0,30),new("ThrowCoefficient","抛掷系数","移动",0,3,.05,"倍",0,10),new("ForageMultiplier","觅食速度加成","觅食",0,3,.05,"倍",0,20),new("ForageLeapProbability","觅食飞跃概率","觅食",0,1,.01,""),new("LeapProbability","飞跃概率","移动",0,.5,.01,"",0,1),new("LeapSpeed","飞跃速度","移动",100,5000,25,"px/s"),
        new("ForageMinDistance","最短飞跃距离","觅食",0,8,.25,"身长"),
        new("ForageLandingRange","落点避让范围","觅食",.25,4,.25,"身长"),
        new("ForageLandingLimit","同一落点飞跃上限","觅食",1,10,1,"只"),
        new("ForageLeapInterval","飞跃觅食间隔","觅食",0,60,1,"秒"),
        new("GazeSeconds","视线关注时长","鼠标交互",0.5,20,0.5,"秒"),
        new("GazeRest","视线休息间隔","鼠标交互",0,30,1,"秒"),
        new("GazeSpeed","视线移动速度","鼠标交互",0.3,3,0.1,"倍"),
        new("GazeRange","眼球移动幅度","鼠标交互",0.25,1.3,0.05,"倍"),
        new("CursorThreshold","重新关注距离","鼠标交互",0.1,1,0.05,"身长"),
        new("FollowInterest","跟随停留时间","鼠标交互",1,30,1,"秒"),
        new("FollowDelay","反应时间","鼠标交互",0,2000,50,"毫秒"),new("TypingResume","输入后恢复","鼠标交互",1,15,.5,"秒"),
        new("MouseSpeed","跟随速度","鼠标交互",.5,8,.25,"身长/秒"),new("MouseDistance","停靠距离","鼠标交互",.7,2,.05,"身长"),
        new("SnapDistance","吸附距离","吸附边缘",0,600,1,"px",-4000,4000),new("SnapSpeed","吸附速度","吸附边缘",0,5000,25,"px/s"),
        new("FoodScale","食物大小","投食",.5,3,.01,"倍",.01,30),new("FoodOpacity","食物透明度","投食",.1,1,.01,"",0,1),new("FoodLimit","最大数量","投食",1,10,1,"个",1,100),new("FoodLifetimeSeconds","过期时间","投食",1,120,1,"秒",1,360),new("FeedGrowth","变大系数","投食",.01,1,.01,"",.01,10),new("MaxScale","最大大小","投食",.5,10,.01,"倍",.01,30),
        new("ThoughtStyle.Size","字号","碎碎念",0,24,1,"DIP",0,80),new("ThoughtStyle.Alpha","文字透明度","碎碎念",0,1,.01,""),new("ThoughtStyle.Offset","位置偏移","碎碎念",-200,200,1,"px",-4000,4000),new("ThoughtStyle.BackgroundAlpha","背景透明度","碎碎念",0,1,.01,""),
        new("OffsetLeft","左侧偏移","屏幕适应",-300,600,1,"px",-4000,4000),new("OffsetRight","右侧偏移","屏幕适应",-300,600,1,"px",-4000,4000),new("OffsetTop","顶部偏移","屏幕适应",-300,1200,1,"px",-4000,4000),new("OffsetBottom","底部偏移","屏幕适应",-300,1200,1,"px",-4000,4000)
    };
    private static readonly JsonObject Factory=System.Text.Json.JsonSerializer.SerializeToNode(new RoleSettings(),CoreJson.Indented.RoleSettings)!.AsObject();
    public static double FactoryValue(string key)=>double.Parse(Parent(Factory,key)[Leaf(key)]!.ToString(),System.Globalization.CultureInfo.InvariantCulture);
    public static double ResetValue(RoleSettings settings,string key)
    {
        var spec=Specs.First(x=>x.Key==key);
        var limit=Get(settings,spec);
        return Math.Clamp(limit.Default is double value&&double.IsFinite(value)?value:FactoryValue(key),limit.Min,limit.Max);
    }
    public static SettingLimit Get(RoleSettings settings,NumericSetting spec)
    {
        if(settings.Limits==null||!settings.Limits.TryGetValue(spec.Key,out var limit)||limit==null||!double.IsFinite(limit.Min)||!double.IsFinite(limit.Max))return new(spec.Min,spec.Max);
        var min=Math.Clamp(limit.Min,spec.Floor,spec.Ceiling-spec.Step);
        var max=Math.Clamp(limit.Max,Math.Min(spec.Ceiling,min+spec.Step),spec.Ceiling);
        return new(min,max,limit.Default is double d&&double.IsFinite(d)?Math.Clamp(d,min,max):null);
    }
    private static JsonObject Parent(JsonObject root,string key)=>key.StartsWith("ThoughtStyle.")?root["ThoughtStyle"]!.AsObject():root;
    private static string Leaf(string key)=>key.Split('.').Last();
    public static RoleSettings Clamp(RoleSettings settings)
    {
        if(settings.Limits==null||settings.Limits.Count==0)return settings;
        var node=System.Text.Json.JsonSerializer.SerializeToNode(settings,CoreJson.Indented.RoleSettings)!.AsObject();
        foreach(var spec in Specs){if(!settings.Limits.ContainsKey(spec.Key))continue;var limit=Get(settings,spec);var parent=Parent(node,spec.Key);var leaf=Leaf(spec.Key);if(parent[leaf] is not JsonValue v||!double.TryParse(v.ToString(),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var n))continue;var value=Math.Clamp(n,limit.Min,limit.Max);parent[leaf]=spec.Key is "Count" or "ForageLandingLimit" or "FoodLimit" or "FoodLifetimeSeconds"?JsonValue.Create((int)Math.Round(value)):JsonValue.Create(value);}
        return node.DeserializeRole();
    }
    private static RoleSettings DeserializeRole(this JsonObject node)=>System.Text.Json.JsonSerializer.Deserialize(node.ToJsonString(),CoreJson.Indented.RoleSettings)??throw new InvalidDataException("无效设置");
    public static RoleSettings ApplyItem(RoleSettings target,RoleSettings source,string key)
    {
        if(!Specs.Any(s=>s.Key==key))return target;
        var dest=System.Text.Json.JsonSerializer.SerializeToNode(target,CoreJson.Indented.RoleSettings)!.AsObject();var src=System.Text.Json.JsonSerializer.SerializeToNode(source,CoreJson.Indented.RoleSettings)!.AsObject();
        if(key=="FoodLifetimeSeconds")dest["FoodAutoExpire"]=target.FoodExpires;
        Parent(dest,key)[Leaf(key)]=Parent(src,key)[Leaf(key)]?.DeepClone();var limits=new Dictionary<string,SettingLimit>(target.Limits??new());limits.Remove(key);if(source.Limits?.TryGetValue(key,out var limit)==true)limits[key]=limit;
        dest["Limits"]=System.Text.Json.JsonSerializer.SerializeToNode(limits,CoreJson.Indented.DictionaryStringSettingLimit);return Clamp(dest.DeserializeRole().Normalize());
    }
    public static RoleSettings ApplyGroup(RoleSettings target,RoleSettings source,string group)
    {
        var keys=group switch{
            "基本设置"=>new[]{"Count","Scale","ClickThrough"},
            "显示与交互"=>new[]{"Count","Scale","Opacity","ClickThrough","PixelHit"},
            "显示-交互"=>new[]{"Opacity","PixelHit","HorizontalWrap","FullScreen","OffsetLeft","OffsetRight","OffsetTop","OffsetBottom"},
            "显示-适应"=>new[]{"MonitorId","ScreenConnect"},
            "移动"=>new[]{"Move","MaxSpeed","GravityEnabled","Gravity","GravityEdges","BounceEnabled","Bounce","BounceEdges","Throw","ThrowCoefficient","Climb","Leap","LeapProbability","LeapSpeed"},
            "鼠标交互"=>new[]{"WatchCursor","GazeMode","GazeSeconds","GazeRest","GazeSpeed","GazeRange","CursorThreshold","FollowInterest","MouseEvents","MouseFollow","MouseSpeed","MouseDistance","FollowMode","FollowDelay","QuietTyping","DimTyping","TypingResume","PreferMouse","MouseLeft","MouseRight","MouseWheel"},
            "觅食"=>new[]{"Forage","ForagePath","ForageLeap","ForageStrategy","ForageMinDistance","ForageLandingRange","ForageLandingLimit","ForageLeapInterval","ForageLeapProbability","ForageMultiplier"},
            "吸附边缘"=>new[]{"Snap","SnapDistance","SnapSpeed","SnapEdges"},
            "投食"=>new[]{"Feed","AutoFeed","FoodMinSeconds","FoodMaxSeconds","FoodLimit","FoodLifetimeSeconds","FoodAutoExpire","FoodScale","FoodOpacity","FoodAtEdge","FoodWeights","FoodAppearances","Grow","FeedGrowth","MaxScale"},
            "碎碎念"=>new[]{"Thinking","ThoughtStyle","ThoughtLocation","ThoughtRestMin","ThoughtRestMax"},
            "屏幕适应"=>new[]{"MonitorId","ScreenConnect","HorizontalWrap","FullScreen","OffsetLeft","OffsetRight","OffsetTop","OffsetBottom"},
            "随机模式"=>new[]{"RandomMode"},_=>Array.Empty<string>()};
        var dest=System.Text.Json.JsonSerializer.SerializeToNode(target,CoreJson.Indented.RoleSettings)!.AsObject();var src=System.Text.Json.JsonSerializer.SerializeToNode(source,CoreJson.Indented.RoleSettings)!.AsObject();
        foreach(var key in keys)dest[key]=src[key]?.DeepClone();
        var limits=new Dictionary<string,SettingLimit>(target.Limits??new());foreach(var spec in Specs.Where(x=>x.Group==group||keys.Contains(x.Key))){limits.Remove(spec.Key);if(source.Limits?.TryGetValue(spec.Key,out var value)==true)limits[spec.Key]=value;}
        dest["Limits"]=System.Text.Json.JsonSerializer.SerializeToNode(limits,CoreJson.Indented.DictionaryStringSettingLimit);
        return Clamp(dest.DeserializeRole().Normalize());
    }
}
