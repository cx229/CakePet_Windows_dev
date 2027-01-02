using System.Text.Json;
namespace CakePet.Core;

public sealed record PackEntry(Guid Id,string Name,string Directory)
{
    // Only the shared instance created by selecting a built-in has this key.
    public string? Builtin {get;init;}
}
public sealed record RoleSettings
{
    public string ProfileId {get;init;}="";
    public string ProfileData {get;init;}="";
    public bool WatchCursor {get;init;}=true;
    public int Count {get;init;}=1;
    public double Scale {get;init;}=1.4;
    public double Opacity {get;init;}=1;
    public bool Move {get;init;}=true;
    public bool MouseFollow {get;init;}
    public bool MouseEvents {get;init;}=true;
    public string GazeMode {get;init;}="natural";
    public double GazeSeconds {get;init;}=3;
    public double GazeRest {get;init;}=4;
    public double GazeSpeed {get;init;}=1;
    public double GazeRange {get;init;}=1;
    public double CursorThreshold {get;init;}=.35;
    public double FollowInterest {get;init;}=5;
    public double MouseSpeed {get;init;}=3;
    public double MouseDistance {get;init;}=.85;
    public string FollowMode {get;init;}="natural";
    public double FollowDelay {get;init;}=500;
    public bool QuietTyping {get;init;}
    public bool DimTyping {get;init;}=true;
    public double TypingResume {get;init;}=3;
    public bool PreferMouse {get;init;}=true;
    public bool MouseLeft {get;init;}=true;
    public bool MouseRight {get;init;}=true;
    // First trial used a single switch. Consume it once when reading older settings.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? MouseClicks {get;init;}
    public bool MouseWheel {get;init;}=true;
    public bool Climb {get;init;}=true;
    public bool Leap {get;init;}
    public bool Forage {get;init;}=true;
    public string ForagePath {get;init;}="edge";
    public bool ForageLeap {get;init;}=true;
    public string ForageStrategy {get;init;}="smart";
    public double ForageMinDistance {get;init;}=1;
    public double ForageLandingRange {get;init;}=1;
    public int ForageLandingLimit {get;init;}=2;
    public double ForageLeapInterval {get;init;}=3;
    public double ForageLeapProbability {get;init;}=.9;
    public bool Feed {get;init;}=true;
    public bool AutoFeed {get;init;}=true;
    public bool Grow {get;init;}=true;
    public bool Throw {get;init;}=true;
    public bool Snap {get;init;}=true;
    public bool ScreenConnect {get;init;}=true;
    public bool HorizontalWrap {get;init;}
    public bool FullScreen {get;init;}
    public bool ClickThrough {get;init;}
    public bool PixelHit {get;init;}=true;
    public bool Thinking {get;init;}=true;
    public RandomSettings RandomMode {get;init;}=new();
    public Dictionary<string,SettingLimit> Limits {get;init;}=new();
    public ThinkingLocation ThoughtLocation {get;init;}=ThinkingLocation.BelowPet;
    public ThinkingStyle ThoughtStyle {get;init;}=new();
    public int ThoughtRestMin {get;init;}=2;
    public int ThoughtRestMax {get;init;}=15;
    public double Gravity {get;init;}=3000;
    public double MaxSpeed {get;init;}=7100;
    public double Bounce {get;init;}=.7;
    public bool BounceEnabled {get;init;}=true;
    public bool GravityEnabled {get;init;}=true;
    public Edge GravityEdges {get;init;}=Edge.Bottom;
    public Edge BounceEdges {get;init;}=Edge.All;
    public Edge SnapEdges {get;init;}=Edge.All;
    public double ThrowCoefficient {get;init;}=1;
    public double SnapSpeed {get;init;}=800;
    public double SnapDistance {get;init;}=100;
    public double LeapProbability {get;init;}=.1;
    public double LeapSpeed {get;init;}=840;
    public double ForageMultiplier {get;init;}=1;
    public int FoodMinSeconds {get;init;}=30;
    public int FoodMaxSeconds {get;init;}=120;
    public int FoodLifetimeSeconds {get;init;}=60;
    // Null preserves the legacy zero-means-off representation in old catalogs.
    public bool? FoodAutoExpire {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] public bool FoodExpires=>FoodAutoExpire??(FoodLifetimeSeconds>0);
    public RoleSettings WithFoodExpiry(bool enabled)=>this with{FoodAutoExpire=enabled,FoodLifetimeSeconds=FoodLifetimeSeconds>0?FoodLifetimeSeconds:60};
    public int FoodLimit {get;init;}=3;
    public double FoodScale {get;init;}=1.4;
    public double FoodOpacity {get;init;}=.7;
    public bool FoodAtEdge {get;init;}=true;
    public HashSet<string> DisabledFoods {get;init;}=new(StringComparer.Ordinal);
    public Dictionary<string,int> FoodWeights {get;init;}=new(StringComparer.Ordinal);
    public Dictionary<string,string> FoodAppearances {get;init;}=new(StringComparer.Ordinal);
    public RoleSettings WithFoodAppearance(string id,string? art)
    {
        var next=new Dictionary<string,string>(FoodAppearances??new(),StringComparer.Ordinal);
        if(CatTemplates.IsFoodArt(art))next[id]=art!;
        else next.Remove(id);
        return this with{FoodAppearances=next};
    }
    public double FeedGrowth {get;init;}=.03;
    public double MaxScale {get;init;}=3;
    public double OffsetLeft {get;init;}
    public double OffsetRight {get;init;}
    public double OffsetTop {get;init;}
    public double OffsetBottom {get;init;}
    public string MonitorId {get;init;}="";
    private static double N(double v,double min,double max,double fallback)=>double.IsFinite(v)?Math.Clamp(v,min,max):fallback;
    public RoleSettings Normalize()=>this with{Count=Math.Clamp(Count,1,30),Scale=double.IsFinite(Scale)?Math.Clamp(Scale,.5,3):1.4,Opacity=double.IsFinite(Opacity)?Math.Clamp(Opacity,0,1):1,
        RandomMode=(RandomMode??new()).Normalize(),ThoughtLocation=Enum.IsDefined(ThoughtLocation)?ThoughtLocation:ThinkingLocation.BelowPet,ThoughtStyle=(ThoughtStyle??new()).Normalize(),ThoughtRestMin=Math.Clamp(ThoughtRestMin,1,300),ThoughtRestMax=Math.Clamp(ThoughtRestMax,Math.Clamp(ThoughtRestMin,1,300),300),
        MouseLeft=MouseClicks??MouseLeft,MouseRight=MouseClicks??MouseRight,MouseClicks=null,
        GazeMode=GazeMode is "glance" or "often" or "always"?GazeMode:"natural",
        GazeSeconds=N(GazeSeconds,.5,20,3),GazeRest=N(GazeRest,0,30,4),GazeSpeed=N(GazeSpeed,.3,3,1),
        GazeRange=N(GazeRange,.25,1.3,1),CursorThreshold=N(CursorThreshold,.1,1,.35),FollowInterest=N(FollowInterest,1,30,5),
        FollowMode=FollowMode is "focus" or "free"?FollowMode:"natural",
        FollowDelay=N(FollowDelay,0,2000,500),TypingResume=N(TypingResume,1,15,3),
        MouseSpeed=N(MouseSpeed,.5,8,3),MouseDistance=N(MouseDistance,.7,2,.85),
        Gravity=N(Gravity,0,10000,3000),MaxSpeed=N(MaxSpeed,0,20000,7100),Bounce=N(Bounce,0,2,.7),
        GravityEdges=GravityEdges&Edge.All,BounceEdges=BounceEdges&Edge.All,SnapEdges=SnapEdges&Edge.All,
        ThrowCoefficient=N(ThrowCoefficient,0,5,1),SnapSpeed=N(SnapSpeed,0,5000,800),SnapDistance=N(SnapDistance,0,600,100),
        ForageStrategy=ForageStrategy is "free" or "far" or "avoid"?ForageStrategy:"smart",
        ForageMinDistance=N(ForageMinDistance,0,8,1),ForageLandingRange=N(ForageLandingRange,.25,4,1),
        ForageLandingLimit=Math.Clamp(ForageLandingLimit,1,10),ForageLeapInterval=N(ForageLeapInterval,0,60,3),
        ForagePath=ForagePath=="track"?"track":"edge",ForageLeapProbability=N(ForageLeapProbability,0,1,.9),LeapProbability=N(LeapProbability,0,1,.1),LeapSpeed=N(LeapSpeed,100,5000,840),ForageMultiplier=N(ForageMultiplier,0,5,1),
        FoodMinSeconds=Math.Clamp(FoodMinSeconds,1,3600),FoodMaxSeconds=Math.Clamp(FoodMaxSeconds,Math.Clamp(FoodMinSeconds,1,3600),3600),FoodLifetimeSeconds=Math.Clamp(FoodLifetimeSeconds,FoodAutoExpire==true?1:0,86400),FoodLimit=Math.Clamp(FoodLimit,1,100),FoodScale=N(FoodScale,.1,5,1.4),FoodOpacity=N(FoodOpacity,.05,1,.7),FeedGrowth=N(FeedGrowth,0,1,.03),MaxScale=N(MaxScale,Math.Clamp(double.IsFinite(Scale)?Scale:.5,.5,3),10,3),
        OffsetLeft=N(OffsetLeft,-500,600,0),OffsetRight=N(OffsetRight,-500,600,0),OffsetTop=N(OffsetTop,-500,1200,0),OffsetBottom=N(OffsetBottom,-500,1200,0),MonitorId=MonitorId??""};
    public Bounds ApplyOffsets(Bounds area)
    {
        var left=area.Left+OffsetLeft;var top=area.Top+OffsetTop;
        return new Bounds(left,top,Math.Max(left+1,area.Right-OffsetRight),Math.Max(top+1,area.Bottom-OffsetBottom));
    }
    public RoleSettings Effective(RolePackage pack,GlobalFeatureLimits? limits=null)
    {
        var g=limits??new GlobalFeatureLimits();var s=Normalize();
        bool move=g.Move&&s.Move;
        bool climb=move&&g.Climb&&s.Climb;
        bool feed=g.Feed&&s.Feed&&pack.Profiles.SectionEnabled(s,"feed");
        var inputs=pack.Authored?.ActiveMouseEvents(s)??new HashSet<string>();
        bool left=s.MouseLeft&&inputs.Contains("mouse.leftDown"),right=s.MouseRight&&inputs.Contains("mouse.rightDown");
        bool wheel=s.MouseWheel&&(inputs.Contains("mouse.wheelUp")||inputs.Contains("mouse.wheelDown"));
        return s with{Move=move,MouseLeft=left,MouseRight=right,MouseWheel=wheel,
            MouseEvents=s.MouseEvents&&(left||right||wheel)&&(move&&g.MouseFollow&&s.MouseFollow||pack.Authored?.DesktopCues(s).Count>0),WatchCursor=s.WatchCursor&&pack.SupportsGaze,MouseFollow=move&&g.MouseFollow&&s.MouseFollow,ClickThrough=g.ClickThrough&&s.ClickThrough,
            Climb=climb,Throw=move&&s.Throw,Snap=s.Snap,
            ForageLeap=climb&&g.Leap&&s.ForageLeap,Leap=climb&&g.Leap&&s.Leap,Forage=move&&(climb||s.ForagePath=="track")&&s.Forage&&pack.Profiles.SectionEnabled(s,"forage"),
            Feed=feed,AutoFeed=feed&&s.AutoFeed};
    }
}
// True means permitted, never forced on. Persist independently of every role.
public sealed record GlobalFeatureLimits
{
    public bool MouseFollow {get;init;}=true;
    public bool ClickThrough {get;init;}=true;
    public bool Feed {get;init;}=true;
    public bool Move {get;init;}=true;
    public bool Climb {get;init;}=true;
    public bool Leap {get;init;}=true;
}
public sealed record RoleEntry(Guid Id,Guid PackId,string Name,RoleSettings Settings)
{
    public string Look {get;init;}="";
    public Guid? LookAssets {get;init;}
    public string ShortName {get;init;}="";
}
public enum ThinkingLocation { PrimaryBottom, TrayLeft, TaskbarLeft, BelowPet }
public sealed class RoleCatalog
{
    public List<PackEntry> Packs {get;init;}=new();
    public List<string> SourceOrder {get;set;}=new();
    public List<string> TemplateOrder {get;set;}=new();
    public List<RoleEntry> Roles {get;init;}=new();
    public ThinkingDisplayPolicy ThinkingPolicy {get;set;}=ThinkingDisplayPolicy.Latest;
    public bool SingleThinking {set=>ThinkingPolicy=value?ThinkingDisplayPolicy.Latest:ThinkingDisplayPolicy.Overlap;}
    public TypingSettings Typing {get;set;}=new();
    public string TypingDay {get;set;}="";
    public long TypingToday {get;set;}
    
    public bool AutoSummon {get;set;}=true;
    public string PreviewSource {get;set;}="static_pool";
    public bool PreviewPat {get;set;}=true;
    public string HomePreviewMode {get;set;}="dynamic";
    public string SummonPosition {get;set;}="bottom_center";
    public const int DefaultRefreshIntervalMs=3;
    public int RefreshIntervalMs {get;set;}=DefaultRefreshIntervalMs;
    public RoleSettings Defaults {get;set;}=new();
    public GlobalFeatureLimits FeatureLimits {get;set;}=new();
    public static RoleCatalog Load(string file)
    {
        if(!File.Exists(file))return new();
        return Parse(File.ReadAllText(file));
    }
    public static RoleCatalog Parse(string json)
    {
        var data=JsonSerializer.Deserialize(json,CoreJson.Default.RoleCatalog)??throw new InvalidDataException("Invalid catalog.");
        if(data.Packs==null||data.Roles==null||data.Packs.Select(x=>x.Id).Distinct().Count()!=data.Packs.Count||data.Roles.Select(x=>x.Id).Distinct().Count()!=data.Roles.Count||data.Roles.Any(x=>x.Settings==null||!data.Packs.Any(p=>p.Id==x.PackId)))throw new InvalidDataException("Invalid role references.");
        data.SourceOrder??=new();data.TemplateOrder??=new();
        data.FeatureLimits??=new();
        if(data.PreviewSource is not ("standby" or "static_pool" or "blank"))data.PreviewSource="static_pool";
        if(data.HomePreviewMode is not ("always" or "dynamic"))data.HomePreviewMode="dynamic";
        if(data.SummonPosition is not ("bottom_center" or "random"))data.SummonPosition="bottom_center";
        data.RefreshIntervalMs=Math.Clamp(data.RefreshIntervalMs,1,50);
        data.Defaults=SettingLimits.Clamp((data.Defaults??new()).Normalize());for(int i=0;i<data.Roles.Count;i++)data.Roles[i]=data.Roles[i] with{Settings=SettingLimits.Clamp(data.Roles[i].Settings.Normalize())};
        return data;
    }
    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temp,JsonSerializer.Serialize(this,CoreJson.Indented.RoleCatalog));File.Move(temp,file,true);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public RoleEntry AddRole(Guid packId,string name,string shortName="")
    {
        if(!Packs.Any(p=>p.Id==packId))throw new ArgumentException("Unknown pack.");
        if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("Empty name.");
        var role=new RoleEntry(Guid.NewGuid(),packId,name.Trim(),SettingLimits.Clamp(Defaults.Normalize())){ShortName=shortName.Trim()};Roles.Add(role);return role;
    }
    public void RegisterForRole(PackEntry pack,Guid roleId)
    {
        var index=Roles.FindIndex(r=>r.Id==roleId);
        if(index<0)throw new InvalidDataException("找不到当前角色。");
        if(Packs.Any(p=>p.Id==pack.Id))throw new InvalidDataException("素材包标识冲突。");
        Packs.Add(pack);
        Roles[index]=Roles[index] with{PackId=pack.Id};
    }
    public void Update(RoleEntry role)
    {
        var index=Roles.FindIndex(x=>x.Id==role.Id);
        if(index<0||!Packs.Any(x=>x.Id==role.PackId)||string.IsNullOrWhiteSpace(role.Name))throw new ArgumentException("Invalid role.");
        Roles[index]=role with{Name=role.Name.Trim(),Settings=SettingLimits.Clamp(role.Settings.Normalize())};
    }
}
