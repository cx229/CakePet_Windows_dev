using System.Diagnostics;
using System.Runtime.InteropServices;
using CakePet.Core;
using P= CakePet.Core.Point;
using Frame= CakePet.Core.Frame;

namespace CakePet.Windows;

internal sealed class PetWindow
{
    private readonly PetEngine engine;
    private RoleRuntime role=>engine.Role;
    private PhysicsBody body=>engine.Body;
    private readonly NativeSpriteCache images;
    private readonly NativeLayer layer=new();
    private double opacity=1;
    private bool menuOpen;
    private int renderedFacing;
    private Edge renderedEdge;
    private bool renderedCanvas;
    internal event EventHandler? Closed;
    public void Show(){Render();layer.Show();}
    public void Close()=>layer.Dispose();
    private readonly List<FreezeWindow> freezes=new();
    private NativeDebugWindow? debug;
    private long debugTick;
    private readonly FoodWorld foodWorld;
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private long lastMouse;
    [DllImport("user32.dll")]private static extern uint GetDoubleClickTime();
    private readonly long clickWindow=Math.Clamp((long)GetDoubleClickTime(),300,480);
    private long feedbackUntil;
    private bool wasPreview,wasPress;
    private int clickCount;
    private long lastClick,pressedSince;
    private double[] holdThresholds=Array.Empty<double>();
    private double? releaseThreshold;
    private readonly HashSet<double> holdEmitted=new();
    private bool HoldConsumed=>holdEmitted.Count>0;
    private void ConfigureHoldThresholds()
    {
        if(role.Package.Authored is not {} program)return;
        var reached=new HashSet<double>();var released=new HashSet<double>();
        void Visit(System.Text.Json.JsonElement node,int depth=0)
        {
            if(depth>64)return;
            if(node.ValueKind==System.Text.Json.JsonValueKind.Object)
            {
                var e=FunctionProgram.Text(FunctionProgram.Field(node,"event"));
                var signal=FunctionProgram.Field(node,"signal");var evt=FunctionProgram.Text(FunctionProgram.Field(signal,"event"));
                if(e=="input.holdReached")reached.Add(.5);
                if(e=="input.holdReleased")released.Add(.5);
                if(evt is "input.holdReached" or "input.holdReleased")
                {
                    var seconds=FunctionProgram.Items(FunctionProgram.Field(signal,"filters")).Select(c=>FunctionProgram.Items(FunctionProgram.Field(c,"compare")).ToArray()).FirstOrDefault(c=>c.Length==3&&FunctionProgram.Text(c[0])=="[event.seconds]");
                    var t=seconds!=null&&seconds[2].ValueKind==System.Text.Json.JsonValueKind.Number&&seconds[2].TryGetDouble(out var d)?d:.5;
                    if(double.IsFinite(t)&&t>=.1&&t<=60)(evt=="input.holdReached"?reached:released).Add(t);
                }
                foreach(var child in node.EnumerateObject())if(child.Name!="signal")Visit(child.Value,depth+1);
            }
            else if(node.ValueKind==System.Text.Json.JsonValueKind.Array)foreach(var child in node.EnumerateArray())Visit(child,depth+1);
        }
        foreach(var node in program.Functions.Values.Concat(program.Compounds.Values))Visit(node);
        holdThresholds=reached.OrderBy(x=>x).ToArray();releaseThreshold=released.Count==0?null:released.Min();
    }
    private void CheckHold()
    {
        if(!pressed||dragging||!engine.CanInteract||role.Functions==null)return;
        var elapsed=(clock.ElapsedMilliseconds-pressedSince)/1000d;
        foreach(var seconds in holdThresholds)
        {
            if(elapsed<seconds||!holdEmitted.Add(seconds))continue;
            clickCount=0;role.Dispatch("input.holdReached",new Dictionary<string,object?>{{"seconds",seconds}});
            if(!pressed||dragging||!engine.CanInteract)break;
        }
    }
    private P pressedAt,previousMouse,clickLocation;
    private P pressedBody,velocity;
    private bool pressed,dragging,closed;
    private bool? lastInputPass;
    private nint lastInputHandle;
    private bool inputHitCached,inputHitResult;
    private P inputHitPointer,inputHitOrigin;
    private Frame? inputHitFrame;
    private double inputHitSize;
    private int inputHitFacing;
    private Edge inputHitEdge;
    private Func<Frame,FrameGeometry>? frameGeometry;
    private Frame? rendered;
    private string? snapPreview,restPreview;
    private bool previewResolved;
    private string? DropMode(bool snap){
        if(!previewResolved){
            previewResolved=true;
            var pack=role.Package;
            restPreview=pack.Candidates("standby/pool").FirstOrDefault();
            snapPreview=pack.IsPlayable("吸附预备")?"吸附预备":pack.Candidates("snap/pool").FirstOrDefault()??
                pack.Authored?.PresentationModes("role","physics.snapEntered",k=>k switch{
                    "self.snapped" or "self.interactionReady" or "self.snapIdle"=>true,
                    "self.dragging" or "self.throwing" or "self.flying" or "self.foodLureActive" or "self.forageTravelActive" or "self.mouseFollowing"=>false,
                    _=>null}).FirstOrDefault(pack.IsPlayable);
        }
        return snap?snapPreview:restPreview;
    }
    private long lastPoseTime;
    private string lastPoseMode="";
    private readonly CatTransition catTrack=new();
    private CatPose? displayedCat;
    private byte[]? catPixels;
    private P paintedOrigin,paintedAnchor,anchorShift;
    private long anchorStart;
    private double Side=>engine.RenderSize;
    internal PetEngine Engine=>engine;
    internal NativeSpriteCache NativeImages=>images;
#if !NATIVE_HOST
    internal WpfImageCache Images {get;private set;}=null!;
#endif
    private double renderedSize;
    private string monitorId;
    internal string CurrentMonitorId=>monitorId;
    private bool fullScreen,clickThrough,pixelHit=true,thinkingEnabled=true;
    private RoleSettings settings=new(),rawSettings=new();
    private GlobalFeatureLimits featureLimits=new();
    internal event Action<Guid,Func<RoleSettings,RoleSettings>>? ChangeSettings;
    internal event Action<Guid>? RecallRole;
    internal event Action<Guid>? OpenSettings;
    internal event Action<Guid>? ClearRoleFood;
    internal Func<IReadOnlyList<NativeMenu.Item>>? BuildContextMenu;
    internal bool HasFreezes=>freezes.Count>0;
    internal bool CanPat {get{var path=body.SnappedEdge==Edge.None?"pat_head/pat_head":"snap/pat_head/pat_head";return !closed&&(role.Functions!=null||role.Package.Supports(path))&&role.CanTrigger(path);}}
    internal bool CanFeed=>!closed&&engine.FeedingEnabled;
    internal bool CanMenuAnimation=>!closed&&role.CanTrigger("menu/pool");
    internal bool HasRoleFood=>foodWorld.Foods.Any(f=>f.Owner==engine);
    private void Change(Func<RoleSettings,RoleSettings> change)=>ChangeSettings?.Invoke(RoleId,change);
    private static HashSet<string>? settingChain;
    internal Guid RoleId {get;}
    internal Guid InstanceId {get;}=Guid.NewGuid();
    internal int InstanceNumber {get;}
    internal double CurrentScale=>engine.DisplaySize/role.Package.AnchorRes;
    internal string RoleName {get=>engine.InstanceName;set=>engine.InstanceName=string.IsNullOrWhiteSpace(value)?role.Package.Name:value;}
    internal ThinkingLocation ThoughtLocation=>settings.ThoughtLocation;
    private byte[]? displayedPixels;
    internal (byte[]? Pixels,int Size) MenuPortrait=>(displayedPixels,(int)renderedSize);
    private long lastOutline=-1000;
    private Bounds outline;
    private Edge outlineEdge;
    private int outlineSize;
    internal (Bounds Body,Bounds Screen,double Scale,Edge Edge) ThoughtAnchor()
    {
        int size=(int)renderedSize;var now=clock.ElapsedMilliseconds;
        var edge=engine.RenderEdge;
        if(displayedPixels==null||size<=0||displayedPixels.Length<size*size*4){
            var c=engine.Center;var r=engine.DisplaySize*.45;
            return(new Bounds(c.X-r,c.Y-r,c.X+r,c.Y+r),DesktopPlatform.At(c).Full,layer.Dpi,edge);
        }
        // At most 64x64 alpha samples every 100ms, only while there is a bubble.
        bool fresh=outlineEdge!=edge||outlineSize!=size;
        if(fresh||now-lastOutline>=100){
            int step=Math.Max(1,(size+63)/64),left=size,top=size,right=0,bottom=0;
            for(int y=0;y<size;y+=step)for(int x=0;x<size;x+=step){
                if(displayedPixels[4*(y*size+x)+3]<40)continue;
                left=Math.Min(left,x);top=Math.Min(top,y);right=Math.Max(right,x+step);bottom=Math.Max(bottom,y+step);
            }
            if(right==0){left=top=0;right=bottom=size;}
            double Smooth(double old,double value)=>fresh||Math.Abs(value-old)>size*.12?value:
                Math.Abs(value-old)<=step?old:old+(value-old)*.48;
            outline=new Bounds(Smooth(outline.Left,left),Smooth(outline.Top,top),
                Smooth(outline.Right,Math.Min(right,size)),Smooth(outline.Bottom,Math.Min(bottom,size)));
            outlineSize=size;outlineEdge=edge;lastOutline=now;
        }
        return(new Bounds(paintedOrigin.X+outline.Left,paintedOrigin.Y+outline.Top,
            paintedOrigin.X+outline.Right,paintedOrigin.Y+outline.Bottom),DesktopPlatform.At(engine.Center).Full,layer.Dpi,edge);
    }
    internal ThinkingStyle ThoughtStyle=>settings.ThoughtStyle;
    internal string? VisibleThought=>thinkingEnabled?role.Thoughts.VisibleText:null;
    internal bool IsAutomatic=>foodWorld.IsAutomatic(engine);
    internal void ApplySettings(RoleSettings value,bool primary,bool globalThinking=true,GlobalFeatureLimits? limits=null)
    {
        var old=settings;var oldRaw=rawSettings;var wasConfigured=configured;rawSettings=value;featureLimits=limits??new();settings=value.Effective(role.Package,featureLimits);
        if(!configured||old.MonitorId!=settings.MonitorId){monitorId=DesktopPlatform.Resolve(settings.MonitorId,engine.Center).Id;}
        var b=engine.Body;b.Gravity=settings.Gravity;b.GravityEnabled=settings.GravityEnabled;b.GravityEdges=settings.GravityEdges;b.MaxSpeed=settings.MaxSpeed;b.Bounce=settings.Bounce;b.BounceEnabled=settings.BounceEnabled;b.BounceEdges=settings.BounceEdges;b.ThrowCoefficient=settings.ThrowCoefficient;b.SnapDistance=settings.SnapDistance;b.SnapSpeed=settings.SnapSpeed;b.SnapEdges=settings.SnapEdges;
        engine.MouseSpeed=settings.MouseSpeed;
        engine.MouseDistance=settings.MouseDistance;
        engine.PreferMouse=settings.FollowMode=="focus"||settings.FollowMode=="natural"&&settings.PreferMouse;
        if(old.MouseFollow!=settings.MouseFollow||old.FollowMode!=settings.FollowMode)followIntent.Reset();
        if(!settings.QuietTyping)typingQuiet=false;
        WantsMouse=settings.MouseFollow;
        WantsCues=settings.MouseEvents;
        desktopCues=role.Package.Authored?.DesktopCues(settings)??new();
        if(!settings.WatchCursor||old.GazeMode!=settings.GazeMode)ObserveCursor(null);
        if(!WantsMouse)engine.SampleMouse(null);
        engine.ForageStrategy=settings.ForageStrategy;engine.ForageMinDistance=settings.ForageMinDistance;
        engine.ForageLandingRange=settings.ForageLandingRange;engine.ForageLandingLimit=settings.ForageLandingLimit;
        engine.ForageLeapInterval=settings.ForageLeapInterval;
        engine.ForageLeapEnabled=settings.ForageLeap;engine.ForageLeapProbability=settings.ForageLeapProbability;engine.LeapProbability=settings.LeapProbability;engine.LeapSpeed=settings.LeapSpeed;engine.ForageMultiplier=settings.ForageMultiplier;engine.FeedGrowth=role.Package.AnchorRes*settings.FeedGrowth;engine.MaxDisplaySize=role.Package.AnchorRes*settings.MaxScale;
        engine.DefaultScale=SettingLimits.ResetValue(settings,"Scale");
        if(old.Scale!=settings.Scale||!configured)engine.Resize(role.Package.AnchorRes*settings.Scale);
        else if(old.MaxScale!=settings.MaxScale&&CurrentScale>settings.MaxScale)engine.Resize(role.Package.AnchorRes*settings.MaxScale);
        configured=true;opacity=settings.Opacity;fullScreen=settings.FullScreen;ClickThrough=settings.ClickThrough;pixelHit=settings.PixelHit;thinkingEnabled=settings.Thinking&&globalThinking;role.Thoughts.Enabled=thinkingEnabled;role.Thoughts.RestDuration=new Interval(settings.ThoughtRestMin*1000,settings.ThoughtRestMax*1000);
        engine.Body.ThrowEnabled=settings.Throw;engine.Body.SnapEnabled=settings.Snap;
        engine.SetStaticStandby(!settings.Move,allowFallback:!featureLimits.Move);engine.SetClimbing(settings.Climb);engine.SetLeapEnabled(settings.Leap);engine.SetForagePath(settings.ForagePath);engine.SetAutoForage(settings.Forage);
        engine.FeedingEnabled=settings.Feed;engine.GrowOnFeed=settings.Grow;
        var automatic=primary&&engine.FeedingEnabled&&settings.AutoFeed;
        if(automatic!=foodWorld.IsAutomatic(engine)||(automatic&&(old.FoodMinSeconds!=settings.FoodMinSeconds||old.FoodMaxSeconds!=settings.FoodMaxSeconds)))foodWorld.SetAutomatic(engine,automatic,new Interval(settings.FoodMinSeconds*1000,settings.FoodMaxSeconds*1000),()=>SpawnFood());
        foreach(var food in foodWorld.Foods.Where(f=>f.Owner==engine))food.Opacity=settings.FoodOpacity;
        if(!engine.FeedingEnabled)foodWorld.Clear(engine);
        RefreshDesktopSpace();engine.SetActivityArea(ActivityArea,frameGeometry!);if(!wasConfigured||oldRaw.ProfileId!=value.ProfileId||oldRaw.ProfileData!=value.ProfileData)role.Configure(value);
        role.Initialize();Render();
        if(wasConfigured&&role.Functions!=null)
        {
            var current=rawSettings;
            foreach(var definition in RoleSettingCapabilities.Entries.Values)
            {
                var before=definition.Read(oldRaw);var after=definition.Read(current);
                if(Equals(before,after))continue;
                var data=new Dictionary<string,object?>{{"setting",definition.Key},{"oldValue",before},{"newValue",after},{"_settingChain",settingChain==null?new HashSet<string>():new HashSet<string>(settingChain)}};
                role.Dispatch("config.changed",data);
                if(definition.Key=="moveEnabled")role.Dispatch("config.movementChanged",data);
            }
        }
    }
    private bool configured;
    private FoodInstance? SpawnFood(string? foodId=null)=>foodWorld.Spawn(engine,ActivityArea,48,!settings.FoodExpires||settings.FoodLifetimeSeconds<=0?null:settings.FoodLifetimeSeconds*1000L,settings.FoodAtEdge,settings.FoodLimit,
        opacity:settings.FoodOpacity,weights:settings.FoodWeights,requestedFood:foodId,appearances:settings.FoodAppearances,disabledFoods:settings.DisabledFoods,
        measureFood:(id,art)=>{
            var v=images.GetFoodVisual(id,art);
            return new FoodExtent(v.LogicalWidth*settings.FoodScale,v.LogicalHeight*settings.FoodScale);
        });
    private bool HitAt(P pointer)
    {
        var snapshot=engine.RenderGeometry;
        if(catPixels!=null)
        {
            var pos=pointer-paintedOrigin;
            int side=(int)renderedSize;
            return pos.X>=0&&pos.Y>=0&&pos.X<side&&pos.Y<side&&catPixels[((int)pos.Y*side+(int)pos.X)*4+3]>8;
        }
        var offset=pointer-snapshot.Origin;if(offset.X<0||offset.Y<0||offset.X>=snapshot.Size||offset.Y>=snapshot.Size)return false;
        var local=AnchorGeometry.Inverse(offset,snapshot.Size,snapshot.Edge,snapshot.Facing);
        var g=snapshot.Geometry;var scale=(double)snapshot.Size/role.Package.AnchorRes;
        return images.OpaqueAt(snapshot.Frame,(local.X/scale-g.Left)/g.Width,(local.Y/scale-g.Top)/g.Height,snapshot.Facing);
    }
    private DesktopScreen Monitor=>DesktopPlatform.Resolve(monitorId,engine.Center);
    internal Bounds ActivityArea=>AreaOf(Monitor);
    private Bounds AreaOf(DesktopScreen screen)=>settings.ApplyOffsets(fullScreen?screen.Full:screen.Work);
    private long spaceRevision=-1;
    private RoleSettings? spaceSettings;
    private string? spaceMonitor;
    private void RefreshDesktopSpace()
    {
        var monitor=Monitor;var revision=DesktopPlatform.ScreenRevision;
        var selected=settings.ScreenConnect?"":monitor.Id;
        if(spaceRevision==revision&&spaceSettings==settings&&spaceMonitor==selected)return;
        spaceRevision=revision;spaceSettings=settings;spaceMonitor=selected;
        engine.SetDesktopSpace(DesktopPlatform.ActivitySpace(monitor,settings),settings.HorizontalWrap);
    }
    internal bool ClickThrough {get=>clickThrough;set{clickThrough=value;ApplyInputStyle();}}
    private void ApplyInputStyle()
    {
        var control=DesktopPlatform.ControlDown;
        var pass=!pressed&&!menuOpen&&!control&&clickThrough;
        if(!pressed&&!menuOpen&&!control&&!clickThrough&&pixelHit)
        {
            var snapshot=engine.RenderGeometry;var pointer=DesktopPlatform.Cursor();
            if(!inputHitCached||!pointer.Equals(inputHitPointer)||!snapshot.Origin.Equals(inputHitOrigin)||!Equals(snapshot.Frame,inputHitFrame)||snapshot.Size!=inputHitSize||snapshot.Facing!=inputHitFacing||snapshot.Edge!=inputHitEdge)
            {
                inputHitCached=true;inputHitPointer=pointer;inputHitOrigin=snapshot.Origin;inputHitFrame=snapshot.Frame;inputHitSize=snapshot.Size;inputHitFacing=snapshot.Facing;inputHitEdge=snapshot.Edge;
                inputHitResult=HitAt(pointer);
            }
            // A nod may briefly uncover the original hit pixel between presses.
            bool sameHit=clickCount>0&&(pointer-clickLocation).Length<=6*layer.Dpi;
            pass=!inputHitResult&&!sameHit;
        }
        var handle=layer.Handle;if(handle==0)return;
        if(lastInputPass==pass&&lastInputHandle==handle)return;
        layer.Pass(pass);lastInputPass=pass;lastInputHandle=handle;
    }
     #if !NATIVE_HOST
    public PetWindow(RoleRuntime role,WpfImageCache images,int index,FoodWorld world,Guid roleId=default,int instanceNumber=1):this(role,images.Native,index,world,roleId,instanceNumber){Images=images;}
#endif
    public PetWindow(RoleRuntime role,NativeSpriteCache images,int index,FoodWorld world,Guid roleId=default,int instanceNumber=1)
    {
        this.images=images;frameGeometry=images.Geometry;foodWorld=world;RoleId=roleId;InstanceNumber=instanceNumber;
        var monitor=DesktopPlatform.Primary;monitorId=monitor.Id;
        var b=DesktopGeometry.Fit(monitor.Work,160,160);engine=new PetEngine(role,b,160,new P(Math.Clamp((b.Left+b.Right)/2+index*30,b.Left,b.Right),b.Bottom));
        RefreshDesktopSpace();
        engine.SetActivityArea(monitor.Work,frameGeometry!);
        engine.ReturnHome();
        engine.OffsetInitialPosition(new P(index*30,0));
        
        layer.Down+=OnDown;layer.Move+=OnMove;layer.Up+=OnUp;layer.Menu+=OpenMenu;
        layer.Lost+=()=>{if(pressed){StopPressure();clickCount=0;pressed=false;if(dragging){velocity=default;FinishDrag(true);}}};
        ConfigureHoldThresholds();
        engine.ReadHostValue=key=>key switch{"self.pressed"=>pressed&&!dragging,"self.holdSeconds"=>pressed&&!dragging?(clock.ElapsedMilliseconds-pressedSince)/1000d:0d,"self.alpha"=>opacity*100,_=>key.StartsWith("self.config.",StringComparison.Ordinal)?RoleSettingCapabilities.Read(settings,key[12..]):null};
        engine.HostAction=(action,resolve)=>{
            switch(CakePet.Core.FunctionProgram.Text(CakePet.Core.FunctionProgram.Field(action,"type"))){
                case "opacity.set":if(resolve(CakePet.Core.FunctionProgram.Field(action,"value")) is double v&&double.IsFinite(v)){opacity=Math.Clamp(v,.05,1);return true;}return false;
                case "food.create":if(!CanFeed)return false;var foodId=resolve(CakePet.Core.FunctionProgram.Field(action,"food")) as string;var spawned=SpawnFood(foodId);if(spawned==null)return false;foodWorld.ResetSpawnTimer(engine);return true;
                case "menu.open":OpenMenu();return true;
                case "role.freeze":Freeze();return true;
                case "config.set":
                    var key=FunctionProgram.Text(FunctionProgram.Field(action,"setting"));
                    var operation=FunctionProgram.Text(FunctionProgram.Field(action,"operation"));if(operation.Length==0)operation="set";
                    var inherited=role.Functions?.EventValue("_settingChain") as HashSet<string>;
                    if(inherited?.Contains(key)==true||settingChain?.Contains(key)==true||ChangeSettings==null||!RoleSettingCapabilities.TryApply(rawSettings,key,operation,resolve(FunctionProgram.Field(action,"value")),out var changed))return false;
                    var def=RoleSettingCapabilities.Entries[key];if(Equals(def.Read(rawSettings),def.Read(changed)))return true;
                    var previous=settingChain;settingChain=new HashSet<string>(inherited??previous??new HashSet<string>(),StringComparer.Ordinal){key};
                    try{Change(_=>changed);}finally{settingChain=previous;}return true;
                default:return false;
            }
        };
        engine.GrowOnFeed=true;engine.FeedGrowth=role.Package.AnchorRes*.03;engine.MaxDisplaySize=role.Package.AnchorRes*3;
        layer.Closed+=()=>{if(pressed)StopPressure();closed=true;ClearFreezes();debug?.Close();engine.Dispose();Closed?.Invoke(this,EventArgs.Empty);};
    }
    private void OpenMenu()
    {
        if(closed)return;
        menuOpen=true;layer.Pass(false);
        try
        {
            var items=BuildContextMenu?.Invoke()??RoleMenus.Build(rawSettings,featureLimits,role.Package,new[]{this},this,
                null,()=>RecallRole?.Invoke(RoleId),()=>OpenSettings?.Invoke(RoleId),Change,()=>ClearRoleFood?.Invoke(RoleId),HasRoleFood);
            NativeMenu.Show(layer.Handle,items);
        }
        finally{menuOpen=false;ApplyInputStyle();}
    }
    private P Screen(){var p=DesktopPlatform.Cursor();return new P(p.X,p.Y);}
    internal Action<Action<P>?>? CaptureMotion {get;init;}
    private DesktopSpace? screenStops;
    private P rawMotion;
    private long lastRaw;
    private void StopPressure()
    {
        if(screenStops!=null)CaptureMotion?.Invoke(null);
        screenStops=null;rawMotion=default;
    }
    private void AccumulateMotion(P motion)
    {
        var now=clock.ElapsedMilliseconds;
        if(now-lastRaw>140)rawMotion=default;
        lastRaw=now;
        rawMotion+=motion;
    }
    private void CheckPressure()
    {
        if(!pressed||screenStops==null||!layer.IsCaptured||rawMotion==default)return;
        var p=Screen();
        var side=engine.PressureEdge(p,rawMotion,screenStops);
        if(side==Edge.None){
            if(rawMotion.Length>=8||clock.ElapsedMilliseconds-lastRaw>140)rawMotion=default;
            return;
        }
        rawMotion=default;
        // Don't convert the last sample of a fast throw into a stationary push.
        if((p-previousMouse).Length>6*layer.Dpi)return;
        if(!dragging){
            BeginGrab(p);
            previousMouse=p;lastMouse=clock.ElapsedMilliseconds;
        }
        engine.UpdatePlacement(p,DragVelocity,0,side);
    }
    private P DragVelocity=>clock.ElapsedMilliseconds-lastMouse>120?default:velocity;
    private void BeginGrab(P p)
    {
        dragging=true;clickCount=0;feedbackUntil=0;
        engine.BeginPointerDrag(pressedAt,pressedBody);
        engine.PlacementScale=layer.Dpi;
        engine.DragPointerTo(p,0);
        foodWorld.PreviewDrop(engine);
    }
    private void OnDown()
    {
        if(clickCount>0&&clock.ElapsedMilliseconds-lastClick>=clickWindow)FlushClicks();
        pressed=true;dragging=false;pressedAt=previousMouse=Screen();pressedBody=engine.AnchorWorld;velocity=default;lastMouse=clock.ElapsedMilliseconds;pressedSince=lastMouse;holdEmitted.Clear();engine.RegisterInteraction();
        if(!layer.Capture())pressed=false;
        else if(body.SnapEnabled&&body.SnapEdges!=Edge.None){
            screenStops=new DesktopSpace(DesktopPlatform.Screens.Select(s=>s.Full));
            rawMotion=default;
            CaptureMotion?.Invoke(AccumulateMotion);
        }
    }
    private void OnMove()
    {
        if(!pressed)return;
        var p=Screen();var dx=p.X-pressedAt.X;var dy=p.Y-pressedAt.Y;
        if(!dragging){
            // A short final move can reach the screen limit before normal drag slop.
            if(Math.Sqrt(dx*dx+dy*dy)<6*layer.Dpi&&
               (screenStops==null||Math.Max(Math.Abs(dx),Math.Abs(dy))<2*layer.Dpi||
                engine.PressureEdge(p,new P(dx,dy),screenStops,2*layer.Dpi)==Edge.None))return;
            BeginGrab(p);
        }
        if(p==previousMouse)return;
        var now=clock.ElapsedMilliseconds;var dt=Math.Max(1,now-lastMouse)/1000.0;
        var instant=new P((p.X-previousMouse.X)/dt,(p.Y-previousMouse.Y)/dt);
        velocity=velocity*.35+instant*.65;previousMouse=p;lastMouse=now;
        monitorId=DesktopPlatform.At(new P(p.X,p.Y)).Id;RefreshDesktopSpace();
        engine.DragPointerTo(p,velocity.X);engine.PlacementScale=layer.Dpi;engine.UpdatePlacement(p,velocity,0);foodWorld.PreviewDrop(engine);Render();
    }
    private void OnUp()
    {
        if(!pressed)return;CheckPressure();StopPressure();pressed=false;layer.Release();
        if(!dragging)followIntent.Released(clock.ElapsedMilliseconds,false);
        if(dragging){clickCount=0;FinishDrag();}
        else if(role.Functions==null)engine.PatHead();
        else if(engine.CanInteract)
        {
            var elapsed=(clock.ElapsedMilliseconds-pressedSince)/1000d;
            if(releaseThreshold is double minimum&&elapsed>=minimum){clickCount=0;role.Dispatch("input.holdReleased",new Dictionary<string,object?>{{"seconds",elapsed}});}
            else if(!HoldConsumed){
                var now=clock.ElapsedMilliseconds;
                if(!role.Functions.NeedsClickCount&&role.Package.Version==RolePackage.ContractVersion)
                    role.CompleteClicks(1);
                else{
                    clickCount++;lastClick=now;clickLocation=pressedAt;
                    feedbackUntil=now+210;
                }
            }
        }
        Render();
    }
    private void FlushClicks()
    {
        if(clickCount==0)return;int count=clickCount;clickCount=0;
        role.CompleteClicks(count);
    }
    private void FinishDrag(bool cancelled=false)
    {
        foodWorld.PreviewDrop(null);
        dragging=false;if(clock.ElapsedMilliseconds-lastMouse>120)velocity=default;
        RefreshDesktopSpace();engine.SetActivityArea(ActivityArea,frameGeometry!);
        if(cancelled){engine.CancelPlacement();engine.EndDrag(default);}
        else if(!foodWorld.TryDropPet(engine)){
            engine.UpdatePlacement(previousMouse,velocity,0);
            engine.EndDrag(velocity,previousMouse);
        }
        followIntent.Released(clock.ElapsedMilliseconds,true);
        Render();
    }
    internal void SetInstanceScale(double scale){if(closed||!double.IsFinite(scale))return;var bounds=SettingLimits.Get(settings,SettingLimits.Specs.First(x=>x.Key=="Scale"));engine.Resize(role.Package.AnchorRes*Math.Clamp(scale,bounds.Min,Math.Max(bounds.Max,settings.MaxScale)));Render();}
    internal void ResetSize(){if(!closed){engine.RestoreSize();Render();}}
    internal void ClearFreezes(){foreach(var freeze in freezes.ToArray())freeze.Close();}
    internal void ReturnHome(){if(!closed){engine.ReturnHome();Render();}}
    internal void Pat(){if(!closed){engine.PatHead();Render();}}
    internal void FeedNow(string? foodId=null){if(CanFeed&&SpawnFood(foodId)!=null)foodWorld.ResetSpawnTimer(engine);}
    private readonly List<(string Mode,long When)> recentAnimations=new();
    internal IEnumerable<(string Mode,long When)> RecentAnimations=>recentAnimations;
    internal void PlayMenuAnimation(string mode){
        if(closed||!engine.MenuAction(mode))return;
        recentAnimations.RemoveAll(a=>a.Mode==mode);
        recentAnimations.Insert(0,(mode,Environment.TickCount64));
        if(recentAnimations.Count>5)recentAnimations.RemoveAt(5);
        Render();
    }
    internal void Freeze()
    {
        if(closed)return;
        var snapshot=engine.RenderGeometry;
        var bitmap=images.Get(snapshot.Frame,snapshot.Size,displayedCat==null?snapshot.Facing:renderedFacing,snapshot.Edge,false,snapshot.Geometry,displayedCat);
        var freeze=new FreezeWindow(bitmap,displayedCat==null?snapshot.Origin:paintedOrigin,snapshot.Size);freezes.Add(freeze);freeze.Closed+=(_,_)=>freezes.Remove(freeze);freeze.Show();
    }
    internal void ToggleDebug()
    {
        if(closed)return;
        if(debug!=null){debug.Close();return;}
        var window=new NativeDebugWindow((string.IsNullOrWhiteSpace(RoleName)?role.Package.Name:RoleName)+" #"+InstanceNumber);debug=window;window.Closed+=(_,_)=>debug=null;UpdateDebug();window.Show();
    }
    internal bool DebugWindowOpen=>debug!=null;
    internal PetDebugSnapshot CaptureDebugSnapshot()
    {
        var target=engine.ForageTargetPosition;
        var food=target is CakePet.Core.Point point?foodWorld.Foods.FirstOrDefault(f=>(f.Center-point).Length<.1):null;
        return PetDiagnostics.Capture(engine,monitorId,layer.Dpi,foodWorld.Foods.Count(f=>f.Owner==engine),lastInputPass??ClickThrough,pixelHit,InstanceId,InstanceNumber,settings.Scale,settings.Count,DebugWindowOpen,food?.Name);
    }
    private void UpdateDebug(){if(debug!=null)debug.Refresh(CaptureDebugSnapshot());}
    internal bool WantsMouse {get;private set;}
    private readonly FollowIntent followIntent=new();
    private readonly int stagger=Random.Shared.Next(0,101);
    private bool typingQuiet;
    internal bool WantsQuiet=>settings.QuietTyping;
    internal void UpdateTyping(long age)
    {
        bool quiet=WantsQuiet&&age<settings.TypingResume*1000+stagger;
        if(quiet==typingQuiet)return;
        typingQuiet=quiet;followIntent.Reset();
        if(quiet){engine.SampleMouse(null);ObserveCursor(null);}
    }
    private double EffectiveOpacity=>typingQuiet&&settings.DimTyping&&!DirectInput?opacity*.45:opacity;
    internal bool WantsGaze=>settings.WatchCursor&&!typingQuiet;
    private P? gazeCursor;
    private double eyeX,eyeY;
    private readonly CursorInterest interest=new();
    private HashSet<string> desktopCues=new();
    private long lastGazeSample;
    internal void ObserveCursor(P? cursor)
    {
        gazeCursor=interest.Observe(cursor,clock.ElapsedMilliseconds,engine.DisplaySize,settings,stagger/100d)?cursor:null;
    }
    private static readonly EyeExpression DefaultEyes=new("auto","auto","auto",1,1,1,0,0,0,0,1,1,1);
    private CatPose LookAt(CatPose pose,long now,Edge edge,int facing)
    {
        var delta=Math.Clamp(now-lastGazeSample,1L,120L);
        lastGazeSample=now;
        var spec=pose.Eyes??DefaultEyes;
        if(pose.LedgeGrip>0||pose.Asleep||pose.HasEyeCues||pose.Has("outing")||role.Animation.Meal!=null||
           spec.Left is not ("auto" or "normal" or "half")||spec.Right is not ("auto" or "normal" or "half")||
           spec.X!=0||spec.Y!=0||spec.RightSettings is {X:not 0} or {Y:not 0}){
            eyeX=eyeY=0;return pose;
        }
        var target=foodWorld.AttentionTarget(engine);
        if(target==null&&WantsGaze&&!role.PresentationProtected&&!DirectInput)target=gazeCursor;
        double x=0,y=0;
        if(target is P point){
            var v=point-engine.Center;
            double scale=Math.Max(engine.DisplaySize*.85,v.Length);
            (double dx,double dy)=edge switch{
                Edge.Top=>(-v.X,-v.Y),Edge.Left=>(v.Y,-v.X),Edge.Right=>(-v.Y,v.X),_=>(v.X,v.Y)};
            x=dx*(facing<0?-1:1)*16/scale;
            y=dy*13/scale;
        }
        x*=settings.GazeRange;y*=settings.GazeRange;
        double blend=1-Math.Exp(-delta*settings.GazeSpeed/105d);
        eyeX+=(x-eyeX)*blend;eyeY+=(y-eyeY)*blend;
        float gx=(float)Math.Round(eyeX*2)/2,gy=(float)Math.Round(eyeY*2)/2;
        if(gx==0&&gy==0)return pose;
        var right=spec.RightSettings;
        var look=spec with{X=gx,Y=gy,RightSettings=right==null?null:right with{X=gx,Y=gy}};
        return pose.WithEyes(look,pose.PreviousEyes,pose.EyeProgress);
    }
    internal bool WantsCues {get;private set;}
    private bool DirectInput=>pressed||menuOpen||clickCount>0;
    internal bool HandlesMouse(P p)=>DirectInput||(!clickThrough||DesktopPlatform.ControlDown)&&(pixelHit?HitAt(p):engine.Contains(p));
    internal void SampleMouse(P? point,MouseCue cue,bool control)
    {
        if(!WantsCues)cue=MouseCue.None;
        if(cue switch {MouseCue.Left=>!settings.MouseLeft,MouseCue.Right=>!settings.MouseRight,
            MouseCue.WheelUp or MouseCue.WheelDown=>!settings.MouseWheel,_=>false})cue=MouseCue.None;
        if(typingQuiet)return;
        if(point is not P cursor){engine.SampleMouse(null);return;}
        bool independent=desktopCues.Contains(cue switch{
            MouseCue.Left=>"mouse.leftDown",MouseCue.Right=>"mouse.rightDown",MouseCue.WheelUp=>"mouse.wheelUp",MouseCue.WheelDown=>"mouse.wheelDown",_=>""});
        if(!independent&&!engine.FollowingMouse)cue=MouseCue.None;
        if(!WantsMouse){
            if(!control&&!HandlesMouse(cursor))engine.ReactToMouse(cue);
            return;
        }
        if(control||DirectInput){
            engine.SampleMouse(cursor,MouseCue.None,true);
            return;
        }
        if(engine.PlacementRest>0||role.Resting||displayedCat?.Asleep==true){
            engine.SampleMouse(null);return;
        }
        // Direct grabs always win. Passing behind a stationary cursor in transit
        // should not trap the pet on the way to its parking position.
        bool hit=!engine.WalkingToMouse&&engine.Contains(cursor)&&(!pixelHit||HitAt(cursor));
        var action=followIntent.Decide(settings,clock.ElapsedMilliseconds,cursor,engine.Center,engine.DisplaySize,
            engine.WalkingToMouse,engine.MouseParked,hit,clickThrough,stagger);
        if(action==FollowDecision.Track){engine.SampleMouse(cursor,cue);return;}
        if(action==FollowDecision.Free||!engine.FollowingMouse&&!hit)engine.SampleMouse(null);
        else engine.SampleMouse(cursor,MouseCue.None,true);
        if(!hit&&cue!=MouseCue.None&&(independent||action==FollowDecision.Wait&&engine.FollowingMouse))engine.ReactToMouse(cue);
    }
    internal void Step(long dt)
    {
        if(closed)return;
        engine.PlacementScale=layer.Dpi;
        CheckPressure();
        if(dragging)engine.UpdatePlacement(previousMouse,DragVelocity,dt);
        CheckHold();if(clickCount>0&&!pressed&&clock.ElapsedMilliseconds-lastClick>=clickWindow)FlushClicks();var monitor=Monitor;monitorId=monitor.Id;RefreshDesktopSpace();engine.SetActivityArea(AreaOf(monitor),frameGeometry!);engine.Step(dt);if(body.State!=PhysicalState.Dragging)monitorId=DesktopPlatform.At(engine.AnchorWorld).Id;
        if(freezes.Count>0)foreach(var freeze in freezes)freeze.Refresh();
        if(debug!=null){debugTick+=dt;if(debugTick>=150){debugTick=0;UpdateDebug();}}
    }
    internal void Render()
    {
        if(closed)return;
        engine.RefreshGeometry();
        var snapshot=engine.RenderGeometry;
        string? previewMode=null;long previewTime=0;
        if(dragging&&foodWorld.HighlightedFood==null&&engine.Placement is {} place&&DropMode(place.Snap) is string clip){
            previewMode=clip;previewTime=place.Age;
            var frames=role.Package.Modes[clip].Frames;
            var frameIndex=(int)Math.Min(previewTime/150,frames.Count-1);
            snapshot=engine.PreviewGeometry(place,frames[frameIndex]);
        }
        var size=snapshot.Size;var frame=snapshot.Frame;var facing=snapshot.Facing;var edge=snapshot.Edge;bool canvasHit=!pixelHit||DesktopPlatform.ControlDown;
        long now=clock.ElapsedMilliseconds;
        // Keep position, hit testing and the simulation at host cadence. Only
        // coalesce in-between poses, never a new key or a direction change.
        var mode=role.Animation.Mode.Id;
        int spacing=mode switch
        {
            "静坐" or "趴着" or "待机" or "趴卧" or "睡觉" or "安静" => 50,
            "走路" or "行走" or "走动短距离" => 33,
            _ => 0
        };
        // Keep reactions live. Slow breathing needs fewer redraws than entry and wake-up.
        bool resting=displayedCat?.Asleep==true&&displayedCat.RestAmount>=.999f;
        if(resting)spacing=50;
        bool reuse=!wasPress&&!wasPreview&&!catTrack.Turning&&feedbackUntil<=now&&spacing>0&&displayedCat!=null&&lastPoseMode==mode&&
            ReferenceEquals(rendered,frame)&&renderedFacing==facing&&renderedSize==size&&
            renderedEdge==edge&&now-lastPoseTime<spacing&&
            body.State is not (PhysicalState.Dragging or PhysicalState.Flying)&&
            (resting&&!role.Package.HasCatAttachments||!role.Package.HasTimedLayers(mode))&&role.Package.CatAt(frame)?.HasEyeCues!=true;
        var sample=previewMode!=null?catTrack.Sample(role.Package.CatAt(frame),previewMode,150,previewTime%150,now,true,previewTime):reuse?displayedCat:catTrack.Sample(role.Package,role.Animation,now,body,facing);
        if(!reuse){
            lastPoseTime=now;lastPoseMode=mode;
            if(sample!=null){
                sample=catTrack.Turn(sample,facing,now,out facing);
                sample=LookAt(sample,now,edge,facing);
            }
        }
        // Align the painted canvas across changes of anchor (e.g. pickup).
        // Physics and interaction events still follow the authored keyframes.
        bool preview=previewMode!=null;
        if(rendered==null||size!=renderedSize)anchorShift=default;
        else if(previewMode=="吸附预备"||wasPreview&&!preview&&mode=="吸附起身")anchorShift=default;
        else if(preview!=wasPreview||preview&&edge!=renderedEdge){
            anchorShift=paintedOrigin-snapshot.Origin;
            anchorStart=now;
        }
        else if(edge!=renderedEdge||sample==null||displayedCat==null)anchorShift=default;
        else if(rendered?.AnchorY!=frame.AnchorY||rendered?.AnchorX!=frame.AnchorX)
        {
            anchorShift=snapshot.AnchorOffset-paintedAnchor;
            anchorStart=now;
        }
        wasPreview=preview;
        double fraction=Math.Clamp((now-anchorStart)/180d,0,1);
        var shift=anchorShift*(1-fraction*fraction*(3-2*fraction));
        // A small visual press acknowledges the click without emitting a tap or changing the physics.
        wasPress=!dragging&&feedbackUntil>now;
        if(wasPress){
            double age=210-(feedbackUntil-now);
            double pulse=Math.Sin(Math.PI*Math.Min(120,age)/120d);
            var amount=Math.Min(3,size*.018)*pulse;
            if(sample is {HasBody:true})sample=sample.Press((float)Math.Sin(Math.PI*(age<70?age/140:.5+(age-70)/280)));
            shift+=SurfaceMotion.ToScreen(new P(0,amount),edge);
        }
        var origin=snapshot.Origin+shift;
        if(sample!=displayedCat||!paintedOrigin.Equals(origin))inputHitCached=false;
        paintedOrigin=origin;paintedAnchor=snapshot.AnchorOffset-shift;
        if(sample!=displayedCat||rendered!=frame||renderedSize!=size||renderedFacing!=facing||renderedEdge!=edge||renderedCanvas!=canvasHit)
        {
            var renderedPixels=images.Get(frame,size,facing,edge,canvasHit,snapshot.Geometry,sample);
            displayedPixels=renderedPixels;
            displayedCat=sample;catPixels=sample==null?null:renderedPixels;
            layer.Paint(renderedPixels,size,size,origin.X,origin.Y,EffectiveOpacity);
            rendered=frame;renderedSize=size;renderedFacing=facing;renderedEdge=edge;renderedCanvas=canvasHit;
        }
        else
        {
            layer.Place(origin.X,origin.Y,EffectiveOpacity);
        }
        ApplyInputStyle();
    }
}
