namespace CakePet.Core;

// Shared authored setting vocabulary; keys match Android while values are backed by
// Windows role settings and the existing setting limits.
public sealed record AuthoredSetting(string Key,string Name,string Group,string Type,Func<RoleSettings,object> Read,Func<RoleSettings,object,RoleSettings> Write,string? LimitKey=null,double Factor=1);
public static class RoleSettingCapabilities
{
    private static AuthoredSetting Bool(string key,string name,string group,Func<RoleSettings,bool> read,Func<RoleSettings,bool,RoleSettings> write)
        =>new(key,name,group,"boolean",s=>read(s),(s,v)=>write(s,(bool)v));
    private static AuthoredSetting Num(string key,string name,string group,string limit,double factor,Func<RoleSettings,double> read,Func<RoleSettings,double,RoleSettings> write)
        =>new(key,name,group,"number",s=>read(s)*factor,(s,v)=>write(s,(double)v/factor),limit,factor);
    public static IReadOnlyDictionary<string,AuthoredSetting> Entries {get;}=new AuthoredSetting[]{
        Bool("mouseFollow","跟随鼠标","鼠标交互",s=>s.MouseFollow,(s,v)=>s with{MouseFollow=v}),
        Bool("quietTyping","输入时勿扰","鼠标交互",s=>s.QuietTyping,(s,v)=>s with{QuietTyping=v}),
        Bool("dimTyping","输入时淡化","鼠标交互",s=>s.DimTyping,(s,v)=>s with{DimTyping=v}),
        Num("gazeSeconds","视线关注时长","鼠标交互","GazeSeconds",1,s=>s.GazeSeconds,(s,v)=>s with{GazeSeconds=v}),
        Num("gazeRest","视线休息间隔","鼠标交互","GazeRest",1,s=>s.GazeRest,(s,v)=>s with{GazeRest=v}),
        Num("gazeSpeed","视线移动速度","鼠标交互","GazeSpeed",1,s=>s.GazeSpeed,(s,v)=>s with{GazeSpeed=v}),
        Num("gazeRange","眼球移动幅度","鼠标交互","GazeRange",1,s=>s.GazeRange,(s,v)=>s with{GazeRange=v}),
        Num("cursorThreshold","重新关注距离","鼠标交互","CursorThreshold",1,s=>s.CursorThreshold,(s,v)=>s with{CursorThreshold=v}),
        Num("followInterest","跟随停留时间","鼠标交互","FollowInterest",1,s=>s.FollowInterest,(s,v)=>s with{FollowInterest=v}),
        Num("followDelay","跟随反应时间","鼠标交互","FollowDelay",1,s=>s.FollowDelay,(s,v)=>s with{FollowDelay=v}),
        Num("typingResume","输入后恢复","鼠标交互","TypingResume",1,s=>s.TypingResume,(s,v)=>s with{TypingResume=v}),
        Bool("preferMouse","优先跟随鼠标","鼠标交互",s=>s.PreferMouse,(s,v)=>s with{PreferMouse=v}),
        Bool("mouseEvents","响应鼠标操作","鼠标交互",s=>s.MouseEvents,(s,v)=>s with{MouseEvents=v}),
        Bool("mouseLeft","左键反应","鼠标交互",s=>s.MouseLeft,(s,v)=>s with{MouseLeft=v}),
        Bool("mouseRight","右键反应","鼠标交互",s=>s.MouseRight,(s,v)=>s with{MouseRight=v}),
        Bool("mouseWheel","滚轮反应","鼠标交互",s=>s.MouseWheel,(s,v)=>s with{MouseWheel=v}),
        Num("mouseSpeed","跟随速度","鼠标交互","MouseSpeed",1,s=>s.MouseSpeed,(s,v)=>s with{MouseSpeed=v}),
        Num("mouseDistance","停靠距离","鼠标交互","MouseDistance",1,s=>s.MouseDistance,(s,v)=>s with{MouseDistance=v}),
        Bool("autoFeed","自动刷新食物","投食",s=>s.AutoFeed,(s,v)=>s with{AutoFeed=v}),
        Bool("watchCursor","视线跟随鼠标","鼠标交互",s=>s.WatchCursor,(s,v)=>s with{WatchCursor=v}),
        Bool("moveEnabled","移动开关","移动",s=>s.Move,(s,v)=>s with{Move=v}),
        Bool("gravityEnabled","重力开关","移动",s=>s.GravityEnabled,(s,v)=>s with{GravityEnabled=v}),
        Bool("reboundEnabled","反弹开关","移动",s=>s.BounceEnabled,(s,v)=>s with{BounceEnabled=v}),
        Bool("snapEnabled","吸附开关","吸附边缘",s=>s.Snap,(s,v)=>s with{Snap=v}),
        Bool("throwEnabled","抛掷开关","移动",s=>s.Throw,(s,v)=>s with{Throw=v}),
        Bool("wallClimb","攀岩开关","移动",s=>s.Climb,(s,v)=>s with{Climb=v}),
        Bool("leapEnabled","飞跃开关","移动",s=>s.Leap,(s,v)=>s with{Leap=v}),
        Bool("autoForage","自动觅食开关","觅食",s=>s.Forage,(s,v)=>s with{Forage=v}),
        Bool("forageLeap","飞跃觅食开关","觅食",s=>s.ForageLeap,(s,v)=>s with{ForageLeap=v}),
        Bool("feedingEnabled","投食开关","投食",s=>s.Feed,(s,v)=>s with{Feed=v}),
        Bool("feedingEdgeRefresh","边缘刷新食物","投食",s=>s.FoodAtEdge,(s,v)=>s with{FoodAtEdge=v}),
        Bool("feedGrowEnabled","投食变大开关","投食",s=>s.Grow,(s,v)=>s with{Grow=v}),
        Bool("thinkingEnabled","碎碎念开关","碎碎念",s=>s.Thinking,(s,v)=>s with{Thinking=v}),
        Bool("gravityTop","上边重力","移动",s=>s.GravityEdges.HasFlag(Edge.Top),(s,v)=>s with{GravityEdges=v?(s.GravityEdges&~Edge.Bottom)|Edge.Top:s.GravityEdges&~Edge.Top}),
        Bool("gravityBottom","下边重力","移动",s=>s.GravityEdges.HasFlag(Edge.Bottom),(s,v)=>s with{GravityEdges=v?(s.GravityEdges&~Edge.Top)|Edge.Bottom:s.GravityEdges&~Edge.Bottom}),
        Bool("gravityLeft","左边重力","移动",s=>s.GravityEdges.HasFlag(Edge.Left),(s,v)=>s with{GravityEdges=v?(s.GravityEdges&~Edge.Right)|Edge.Left:s.GravityEdges&~Edge.Left}),
        Bool("gravityRight","右边重力","移动",s=>s.GravityEdges.HasFlag(Edge.Right),(s,v)=>s with{GravityEdges=v?(s.GravityEdges&~Edge.Left)|Edge.Right:s.GravityEdges&~Edge.Right}),
        Bool("reboundTop","上边反弹","移动",s=>s.BounceEdges.HasFlag(Edge.Top),(s,v)=>s with{BounceEdges=v?s.BounceEdges|Edge.Top:s.BounceEdges&~Edge.Top}),
        Bool("reboundBottom","下边反弹","移动",s=>s.BounceEdges.HasFlag(Edge.Bottom),(s,v)=>s with{BounceEdges=v?s.BounceEdges|Edge.Bottom:s.BounceEdges&~Edge.Bottom}),
        Bool("reboundLeft","左边反弹","移动",s=>s.BounceEdges.HasFlag(Edge.Left),(s,v)=>s with{BounceEdges=v?s.BounceEdges|Edge.Left:s.BounceEdges&~Edge.Left}),
        Bool("reboundRight","右边反弹","移动",s=>s.BounceEdges.HasFlag(Edge.Right),(s,v)=>s with{BounceEdges=v?s.BounceEdges|Edge.Right:s.BounceEdges&~Edge.Right}),
        Bool("snapTop","上边吸附","吸附边缘",s=>s.SnapEdges.HasFlag(Edge.Top),(s,v)=>s with{SnapEdges=v?s.SnapEdges|Edge.Top:s.SnapEdges&~Edge.Top}),
        Bool("snapBottom","下边吸附","吸附边缘",s=>s.SnapEdges.HasFlag(Edge.Bottom),(s,v)=>s with{SnapEdges=v?s.SnapEdges|Edge.Bottom:s.SnapEdges&~Edge.Bottom}),
        Bool("snapLeft","左边吸附","吸附边缘",s=>s.SnapEdges.HasFlag(Edge.Left),(s,v)=>s with{SnapEdges=v?s.SnapEdges|Edge.Left:s.SnapEdges&~Edge.Left}),
        Bool("snapRight","右边吸附","吸附边缘",s=>s.SnapEdges.HasFlag(Edge.Right),(s,v)=>s with{SnapEdges=v?s.SnapEdges|Edge.Right:s.SnapEdges&~Edge.Right}),
        Num("scale","大小","显示与交互","Scale",1,s=>s.Scale,(s,v)=>s with{Scale=v}),
        Num("alpha","透明度","显示与交互","Opacity",100,s=>s.Opacity,(s,v)=>s with{Opacity=v}),
        Num("gravity","重力强度","移动","Gravity",1,s=>s.Gravity,(s,v)=>s with{Gravity=v}),
        Num("reboundRatio","反弹系数","移动","Bounce",1,s=>s.Bounce,(s,v)=>s with{Bounce=v}),
        Num("maxSpeed","最大速度","移动","MaxSpeed",1,s=>s.MaxSpeed,(s,v)=>s with{MaxSpeed=v}),
        Num("throwCoeff","抛掷系数","移动","ThrowCoefficient",1,s=>s.ThrowCoefficient,(s,v)=>s with{ThrowCoefficient=v}),
        Num("snapThreshold","吸附距离","吸附边缘","SnapDistance",1,s=>s.SnapDistance,(s,v)=>s with{SnapDistance=v}),
        Num("leapProbability","飞跃概率","移动","LeapProbability",1,s=>s.LeapProbability,(s,v)=>s with{LeapProbability=v}),
        Num("forageMultiplier","觅食移动倍率","觅食","ForageMultiplier",1,s=>s.ForageMultiplier,(s,v)=>s with{ForageMultiplier=v}),
        new("forageStrategy","飞跃觅食策略","觅食","string",s=>s.ForageStrategy,(s,v)=>s with{ForageStrategy=(string)v}),
        Num("forageMinDistance","最短飞跃距离","觅食","ForageMinDistance",1,s=>s.ForageMinDistance,(s,v)=>s with{ForageMinDistance=v}),
        Num("forageLandingRange","落点避让范围","觅食","ForageLandingRange",1,s=>s.ForageLandingRange,(s,v)=>s with{ForageLandingRange=v}),
        Num("forageLandingLimit","同一落点飞跃上限","觅食","ForageLandingLimit",1,s=>s.ForageLandingLimit,(s,v)=>s with{ForageLandingLimit=(int)Math.Round(v)}),
        Num("forageLeapInterval","飞跃觅食间隔","觅食","ForageLeapInterval",1,s=>s.ForageLeapInterval,(s,v)=>s with{ForageLeapInterval=v}),
        Num("forageLeapProbability","觅食飞跃概率","觅食","ForageLeapProbability",1,s=>s.ForageLeapProbability,(s,v)=>s with{ForageLeapProbability=v}),
        Num("feedingFishScale","食物大小","投食","FoodScale",1,s=>s.FoodScale,(s,v)=>s with{FoodScale=v}),
        Num("feedingFishAlpha","食物透明度","投食","FoodOpacity",1,s=>s.FoodOpacity,(s,v)=>s with{FoodOpacity=v}),
        Num("feedingMaxCount","食物数量上限","投食","FoodLimit",1,s=>s.FoodLimit,(s,v)=>s with{FoodLimit=(int)Math.Round(v)}),
        Num("feedingExpireTime","食物过期时间","投食","FoodLifetimeSeconds",1,s=>s.FoodLifetimeSeconds,(s,v)=>s with{FoodAutoExpire=s.FoodExpires,FoodLifetimeSeconds=(int)Math.Round(Math.Max(1,v))}),
        Num("feedGrowFactor","投食变大系数","投食","FeedGrowth",1,s=>s.FeedGrowth,(s,v)=>s with{FeedGrowth=v}),
        Bool("feedingAutoExpire","食物自动过期","投食",s=>s.FoodExpires,(s,v)=>s.WithFoodExpiry(v)),
    }.ToDictionary(x=>x.Key,StringComparer.Ordinal);
    public static object? Read(RoleSettings settings,string key)=>Entries.TryGetValue(key,out var entry)?entry.Read(settings):null;
    public static bool TryApply(RoleSettings settings,string key,string operation,object? raw,out RoleSettings result)
    {
        result=settings;if(!Entries.TryGetValue(key,out var entry))return false;
        var old=entry.Read(settings);object? next;
        if(operation=="reset")next=entry.Read(new RoleSettings());
        else if(operation=="toggle")next=old is bool b?!b:null;
        else if(entry.Type=="string")next=operation=="set"&&raw is "smart" or "free" or "far" or "avoid"?raw:null;
        else if(entry.Type=="boolean")next=operation=="set"&&raw is bool flag?flag:null;
        else
        {
            if(!FunctionProgram.TryNumber(raw,out var n)||!FunctionProgram.TryNumber(old,out var previous))return false;
            next=operation switch{"set"=>n,"add"=>previous+n,"subtract"=>previous-n,"multiply"=>previous*n,"divide" when n!=0=>previous/n,_=>null};
        }
        if(next==null)return false;
        if(entry.Type=="number")
        {
            if(!FunctionProgram.TryNumber(next,out var n))return false;
            var spec=SettingLimits.Specs.FirstOrDefault(s=>s.Key==entry.LimitKey);if(spec==null)return false;
            var limits=SettingLimits.Get(settings,spec);next=Math.Clamp(n,limits.Min*entry.Factor,limits.Max*entry.Factor);
        }
        result=SettingLimits.Clamp(entry.Write(settings,next).Normalize());return true;
    }
    public static string Help(string key,bool modify=false)=>Entries.TryGetValue(key,out var entry)?(modify?"修改":"读取")+"当前角色设置中的「"+entry.Name+"」。设置路径：角色设置 › "+entry.Group+" › "+entry.Name:"";
}
