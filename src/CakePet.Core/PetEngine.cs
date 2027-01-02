using System.Text.Json;
using static CakePet.Core.FunctionProgram;
namespace CakePet.Core;

// Platform-independent role orchestration. The platform supplies time, bounds and input;
// it never chooses animation names or mutates role state directly.
public sealed partial class PetEngine : IDisposable
{
    private readonly Random random;
    public RoleRuntime Role { get; }
    public PhysicsBody Body { get; }
    public Bounds Bounds { get; private set; }
    public Bounds? ActivityArea {get;private set;}
    private Func<Frame,FrameGeometry>? geometryProvider;
    public Func<Bounds,Bounds>? ConnectedLimits {get;set;}
    public Func<Edge>? ConnectedEdges {get;set;}
    public Func<Point,Point,MotionProjection?>? ConnectedMotion {get;set;}
    public void AdoptMotionArea(Bounds area,Bounds limits){ActivityArea=area;Bounds=limits;}
    public DesktopSpace? Space {get;private set;}
    public bool HorizontalWrap {get;private set;}
    private int? surfaceSegment;
    private bool startingLeap;
    private bool forageEatPending;
    private bool forageEatHolding;
    private bool suspendedReaction;
    private bool AirborneFree=>Body.State==PhysicalState.Free&&Body.SnappedEdge==Edge.None&&
        Body.GravitySurface!=Edge.None&&!(Space?.Touching(AnchorWorld,HorizontalWrap)??SurfaceMotion.Touching(Body.Position,Bounds)).HasFlag(Body.GravitySurface);
    private long automaticDecision;
    public Func<JsonElement,Func<JsonElement,object?>,bool>? HostAction {get;set;}
    public Func<string,object?>? ReadHostValue {get;set;}
    private Point? dragPointer;
    private Point grabOffset;
    private Point? flightLaunchAnchor;
    public Point? FlightLaunchAnchor=>flightLaunchAnchor;
    public Edge LastFlightImpact {get;private set;}
    public Point AnchorWorld=>Space!=null?Body.WorldPosition:Body.Position+AnchorOffset;
    private void PlaceAnchor(Point world)
    {
        var offset=AnchorOffset;Body.SetOriginOffset(offset);Body.SetWorldPosition(world);
    }
    private void SyncAnchor()
    {
        if(Space==null)return;
        var next=AnchorOffset;
        Body.SetOriginOffset(next);
    }
    private Point ClampDragOrigin(Point origin)
    {
        if(Space==null)return new Point(Math.Clamp(origin.X,Bounds.Left,Bounds.Right),Math.Clamp(origin.Y,Bounds.Top,Bounds.Bottom));
        // Clamp the physical anchor, not the transparent sprite canvas.
        var offset=AnchorOffset;
        return Space.Clamp(origin+offset)-offset;
    }
    public void SetDesktopSpace(DesktopSpace? space,bool wrap)
    {
        if(ReferenceEquals(Space,space)&&HorizontalWrap==wrap)return;
        var world=AnchorWorld;Space=space;HorizontalWrap=wrap;surfaceSegment=null;Body.UseDesktopSpace=space!=null;Body.SpaceMotionProject=space==null?null:ProjectSpace;Body.FlightContacts=space==null?null:LaunchContactAt;
        if(space!=null){PlaceAnchor(world);if(Body.State!=PhysicalState.Dragging)ReconcileSpace();else Body.SetPosition(ClampDragOrigin(Body.Position));}else{Body.SetOriginOffset(default);Body.SetPosition(world-AnchorOffset);}
    }
    private Edge LaunchContactAt(Point point)=>Space!=null&&flightLaunchAnchor is Point start?Space.LaunchContacts(start,point,HorizontalWrap):Edge.None;
    private SpaceMotion ProjectSpace(Point from,Point next)
    {
        var flying=Body.State==PhysicalState.Flying;
        var motion=Space!.Move(from,next-from,HorizontalWrap,stopAtHit:flying,ignoreStopAt:flying?q=>LaunchContactAt(q)&Body.LeapLaunchEdges:null);
        if(flying&&forageTarget is Point food&&HeldTarget?.Invoke()!=true)
        {
            // Use the actual travel segment, including the final step before the sprite rotates.
            var center=RenderOrigin+new Point(RenderSize/2d,RenderSize/2d);
            if(SweepsFood(center,motion.Position-from,food,RenderSize/2d))flightContact=food;
        }
        return motion;
    }
    private void ReconcileSpace()
    {
        if(Space==null)return;
        SyncAnchor();if(Body.State==PhysicalState.Dragging){Body.SetPosition(ClampDragOrigin(Body.Position));return;}
        if(Body.State==PhysicalState.Flying){surfaceSegment=null;return;}
        if(Body.ClimbEdge!=Edge.None||Body.SnappedEdge!=Edge.None)
        {
            var side=Body.SnappedEdge!=Edge.None?Body.SnappedEdge:Body.ClimbEdge;
            if(surfaceSegment is int i&&i<Space.Edges.Count&&Space.Edges[i].Side==side&&Space.IsWalkable(i,HorizontalWrap)){PlaceAnchor(Space.Edges[i].Closest(AnchorWorld));return;}
            var contact=Space.Nearest(AnchorWorld,side,wrap:HorizontalWrap);
            if(contact!=null&&contact.Value.Distance<=Math.Max(2,DisplaySize)){surfaceSegment=contact.Value.Segment;PlaceAnchor(contact.Value.Position);return;}
            if(Body.SnappedEdge!=Edge.None){var world=Space.Clamp(AnchorWorld);Body.Reset(Body.Position);PlaceAnchor(world);Role.ResetToStandby();}else{Body.DetachClimb();Role.SetClimbing(false);}
        }
        surfaceSegment=null;PlaceAnchor(Space.Clamp(AnchorWorld));
    }
    private BoundaryContact? CurrentContact()
    {
        if(Space==null)return null;var side=Body.ClimbEdge!=Edge.None?Body.ClimbEdge:Body.SnappedEdge!=Edge.None?Body.SnappedEdge:RenderEdge;
        if(surfaceSegment is int i&&i<Space.Edges.Count&&Space.Edges[i].Side==side&&Space.IsWalkable(i,HorizontalWrap)&&(Body.ClimbEdge!=Edge.None||Body.SnappedEdge!=Edge.None))return new(i,Space.Edges[i].Closest(AnchorWorld),0);
        return Space.Nearest(AnchorWorld,side,wrap:HorizontalWrap)??Space.Nearest(AnchorWorld,wrap:HorizontalWrap);
    }
    private bool AttachSpace(BoundaryContact contact,bool snap=false)
    {
        if(Space==null||!Space.IsWalkable(contact.Segment,HorizontalWrap))return false;var edge=Space.Edges[contact.Segment].Side;
        Body.AttachSurface(edge,AnchorWorld,snap);surfaceSegment=contact.Segment;PlaceAnchor(Space.Edges[contact.Segment].Closest(contact.Position));if(!snap)Role.SetClimbing(true);return true;
    }
    public bool InActivitySpace(Point p)=>Space?.Contains(p)??(ActivityArea is Bounds b&&p.X>=b.Left&&p.X<=b.Right&&p.Y>=b.Top&&p.Y<=b.Bottom);
    public Point? FindEdgeFoodPosition(double width,double height,Random random)=>Space!=null&&(CurrentContact()??Space.Nearest(AnchorWorld,wrap:HorizontalWrap)) is BoundaryContact c?Space.SpawnEdge(c.Segment,width,height,HorizontalWrap,random):null;
    public double ForageDistance(Point target)
    {
        if(ForagePathSetting=="track")return (target-Center).Length;
        if(Space!=null&&CurrentContact() is BoundaryContact c)return Space.Route(c.Segment,c.Position,target,HorizontalWrap)?.Distance??double.PositiveInfinity;
        return PerimeterRoute.Calculate(Bounds,Body.Position,Body.ClimbEdge==Edge.None?RenderEdge:Body.ClimbEdge,target-new Point(DisplaySize/2,DisplaySize/2)).Distance;
    }
    public int RenderSize=>Math.Max(1,(int)Math.Round(DisplaySize));
    public Point RenderOrigin=>AnchorWorld-AnchorOffset;
    public PetRenderGeometry RenderGeometry=>CaptureRenderGeometry();
    public PetRenderGeometry CaptureRenderGeometry()
    {
        var frame=Role.Animation.Current;var size=RenderSize;var edge=RenderEdge;var facing=Facing;
        var geometry=geometryProvider?.Invoke(frame)??default;var scale=(double)size/Role.Package.AnchorRes;
        var raw=geometryProvider==null?new Point(size/2d,size):new Point(geometry.AnchorX*scale,geometry.AnchorY*scale);
        var offset=AnchorGeometry.Transform(raw,size,edge,facing);
        return new(frame,size,facing,edge,geometry,offset,AnchorWorld-offset);
    }
    public Point AnchorOffset=>AnchorAt(Space!=null?RenderSize:DisplaySize);
    private Point AnchorAt(double size)
    {
        if(geometryProvider==null)return AnchorGeometry.Transform(new Point(size/2,size),size,RenderEdge,Facing);
        var g=geometryProvider(Role.Animation.Current);var scale=size/Role.Package.AnchorRes;
        return AnchorGeometry.Transform(new Point(g.AnchorX*scale,g.AnchorY*scale),size,RenderEdge,Facing);
    }
    public void SetActivityArea(Bounds area,Func<Frame,FrameGeometry> geometry)
    {if(ActivityArea==area&&geometryProvider==geometry)return;ActivityArea=area;geometryProvider=geometry;RefreshGeometry();}
    public void RefreshGeometry()
    {
        SyncAnchor();
        if(Space!=null)
        {
            var areas=Space.Areas;Bounds=new Bounds(areas.Min(a=>a.Left),areas.Min(a=>a.Top),areas.Max(a=>a.Right),areas.Max(a=>a.Bottom));
        }
        else if(ActivityArea is Bounds area&&geometryProvider!=null)
        {
            var limits=AnchorGeometry.WindowBounds(area,DisplaySize,AnchorOffset,RenderEdge);
            UpdateBounds(ConnectedLimits?.Invoke(limits)??limits);
        }
        if(Space!=null)ReconcileSpace();
    }
    public string InstanceName {get;set;}="";
    public Func<string,IEnumerable<IReadOnlyDictionary<string,object?>>>? QueryObjects {get;set;}
    public Func<object?,IReadOnlyDictionary<string,object?>?>? ResolveObject {get;set;}
    public Action? AbandonForage {get;set;}
    public Func<bool>? ForageAvailable {get;set;}
    private object? movementTarget;
    private bool movingAway;
    private double movementDistance,movementSpeed;
    private string movementDistanceUnit="rw",movementSpeedUnit="rw/s";
    private IReadOnlyDictionary<string,object?>? lastMovementFacts;
    private long elapsedSinceAppeared,elapsedSinceInteraction;
    public double DisplaySize { get; private set; }
    public double MaxDisplaySize { get; set; }=400;
    public Point Center=>Space!=null?AnchorWorld+SurfaceMotion.ToScreen(new Point(0,-DisplaySize/2),RenderEdge):Body.Position+new Point(DisplaySize/2,DisplaySize/2);
    public bool CanInteract=>Body.State is PhysicalState.Free or PhysicalState.Climbing;
    public bool FeedingEnabled { get; set; }=true;
    public bool GrowOnFeed { get; set; }
    public double FeedGrowth { get; set; }=8;
    public bool AutoForageEnabled { get; private set; }
    public string ForagePathSetting {get;private set;}="edge";
    public void SetForagePath(string path){path=path=="track"?"track":"edge";if(ForagePathSetting==path)return;StopForage();ForagePathSetting=path;Role.RefreshFunctions();}
    public bool ForageLeapEnabled {get;set;}=true;
    public double ForageLeapProbability {get;set;}=.9;
    private Point? flightContact;
    internal bool TakeFlightContact(Point food)
    {
        var hit=flightContact==food;
        flightContact=null;
        return hit;
    }
    // Clip both axes to the same time interval so a diagonal near miss stays a miss.
    private static bool SweepsFood(Point center,Point delta,Point food,double half)
    {
        double start=0,end=1;
        bool Clip(double distance,double speed)
        {
            if(Math.Abs(speed)<1e-9)return Math.Abs(distance)<=half;
            var a=(distance-half)/speed;
            var b=(distance+half)/speed;
            start=Math.Max(start,Math.Min(a,b));
            end=Math.Min(end,Math.Max(a,b));
            return start<=end;
        }
        return Clip(food.X-center.X,delta.X)&&Clip(food.Y-center.Y,delta.Y);
    }
    public bool ForageFlying=>forageTarget.HasValue&&Body.State==PhysicalState.Flying;
    public double ForageMultiplier { get; set; }=1;
    public bool CanForage=>AutoForageEnabled&&Role.Functions?.IsRestricted("food.forageSuppress")!=true&&(ClimbEnabled||ForagePathSetting=="track")&&!Role.StaticStandby&&CanInteract&&Body.SnappedEdge==Edge.None&&movementTarget==null;
    public const string ForagePath="climb/forage/move";
    public bool Foraging=>forageTarget.HasValue&&(ForagePathSetting=="track"?Body.State==PhysicalState.Free:Body.State==PhysicalState.Climbing)&&(Role.Functions!=null||Role.StateFunction==ForagePath);
    public bool ForageDriving=>Foraging&&!Role.PresentationProtected&&!Role.UsesFallback&&(Role.Functions==null?Role.FunctionPath==ForagePath:Role.StateAnimationActive);
    private Point? forageTarget;
    public Point? ForageTargetPosition=>forageTarget;
    public Func<bool>? ChooseForage { get; set; }
    public bool IsLuring=>Role.StateFunction is "feed/lure" or "snap/feed/lure";
    private string FeedPath(string leaf)=>(Body.SnappedEdge==Edge.None?"feed/":"snap/feed/")+leaf;
    public bool Contains(Point p)=>Space!=null?Math.Abs(p.X-Center.X)<=DisplaySize/2&&Math.Abs(p.Y-Center.Y)<=DisplaySize/2:p.X>=Body.Position.X&&p.X<=Body.Position.X+DisplaySize&&p.Y>=Body.Position.Y&&p.Y<=Body.Position.Y+DisplaySize;
    public int Facing { get; private set; }=1;
    public bool ClimbEnabled { get; private set; }
    public bool LeapEnabled { get; private set; }
    public double LeapProbability { get; set; }=.10;
    public double LeapSpeed { get; set; }=840;
    public Edge RenderEdge=>FollowingMouse?Edge.Bottom:Body.State==PhysicalState.Flying?Edge.Bottom:
        Body.SnappedEdge!=Edge.None?Body.SnappedEdge:
        Body.ClimbEdge!=Edge.None?Body.ClimbEdge:
        Body.GravitySurface==Edge.None?Edge.Bottom:Body.GravitySurface;
    public PetEngine(RoleRuntime role,Bounds bounds,double displaySize,Point position,Random? random=null)
    {
        if(!double.IsFinite(displaySize)||displaySize<=0)throw new ArgumentOutOfRangeException(nameof(displaySize));
        Role=role;InstanceName=role.Package.Name;Bounds=bounds;DisplaySize=displaySize;this.random=random??new Random();
        Body=new PhysicsBody(position){SnapEnabled=true,ThrowEnabled=true,MotionEnabled=!role.StaticStandby};
        Body.Constrain(bounds);
        Role.SystemValue=ReadFunctionValue;Role.PlatformAction=ExecuteFunctionAction;
        Body.ProjectMotion=(from,next)=>Space==null?ConnectedMotion?.Invoke(from,next):null;
        Role.FrameEntered+=OnFrame;Role.MotionAdvanced+=ApplyFrameMotion;
        Role.ChooseAutomaticFunction=ChooseAmbientAction;
        ApplyEntryMotion(Role.Animation.Current);
    }
    private long nextFoodCheck,nextLeapCheck;
    internal long SatisfiedUntil;
    internal bool Resting=>Role.Resting;
    internal double Habit(string name,double fallback)=>Role.Functions?.Parameter(name) is double v?v:fallback;
    private bool ChooseAmbientAction(){
        if(PlacementRest>0||Resting||Foraging||movementTarget!=null||Role.PresentationProtected)return false;
        if(CanForage&&elapsedSinceAppeared>=nextFoodCheck&&ForageAvailable?.Invoke()==true){
            nextFoodCheck=elapsedSinceAppeared+random.Next(5000,11001);
            if(random.NextDouble()<Habit("appetite",1)&&ChooseForage?.Invoke()==true)return true;
        }
        if(!FollowingMouse&&CanStartLeap()&&elapsedSinceAppeared>=nextLeapCheck){
            nextLeapCheck=elapsedSinceAppeared+random.Next(8000,18001);
            return random.NextDouble()<Math.Clamp(LeapProbability,0,1)&&TryStartLeap();
        }
        return false;
    }
    private object? ReadFunctionValue(string key)=>key switch
    {
        "@query.role"=>QueryObjects?.Invoke("role"),"@query.food"=>QueryObjects?.Invoke("food"),
        "self.name"=>InstanceName,"self.packName"=>Role.Package.Name,"self.scale"=>DisplaySize/Role.Package.AnchorRes,
        "self.visible"=>true,"self.interactionReady"=>CanInteract,"self.idle"=>!FollowingMouse&&CanInteract&&!Role.Snapped&&!Foraging&&!IsLuring&&movementTarget==null,
        "self.mouseFollowing"=>FollowingMouse,"self.mouseWalking"=>WalkingToMouse,"self.mouseParked"=>MouseParked,
        "self.mouseDistance"=>MouseOffset?.Length,"self.mouseRelativeX"=>MouseOffset?.X,"self.mouseRelativeY"=>MouseOffset?.Y,
        "self.snapIdle"=>CanInteract&&Role.Snapped&&!IsLuring,"self.forageTravelActive"=>Foraging,"self.foodLureActive"=>IsLuring,
        "self.forageAvailable"=>ForageAvailable?.Invoke()==true,"self.foragePath"=>ForagePathSetting,"self.targetMoving"=>movementTarget!=null,
        "self.target"=>ResolveObject?.Invoke(movementTarget),"self.targetDistance"=>Fact(ResolveObject?.Invoke(movementTarget),"distance"),
        "self.roleCount"=>(double)(QueryObjects?.Invoke("role").Count()??0),"self.foodCount"=>(double)(QueryObjects?.Invoke("food").Count()??0),
        "self.facing"=>Facing<0?"left":"right","self.bounds.scaleMax"=>MaxDisplaySize/Role.Package.AnchorRes,
        "self.sinceAppeared"=>elapsedSinceAppeared/1000d,"self.sinceInteraction"=>elapsedSinceInteraction/1000d,
        "self.config.autoForage"=>AutoForageEnabled,"self.config.leapProbability"=>LeapProbability,"self.config.forageLeapProbability"=>ForageLeapProbability,
        "self.edgeLeftPx"=>EdgeDistance(Edge.Left),"self.edgeRightPx"=>EdgeDistance(Edge.Right),
        "self.edgeTopPx"=>EdgeDistance(Edge.Top),"self.edgeBottomPx"=>EdgeDistance(Edge.Bottom),
        "self.edgeLeft"=>EdgeDistance(Edge.Left)/DisplaySize,"self.edgeRight"=>EdgeDistance(Edge.Right)/DisplaySize,
        "self.edgeTop"=>EdgeDistance(Edge.Top)/DisplaySize,"self.edgeBottom"=>EdgeDistance(Edge.Bottom)/DisplaySize,
        "self.x"=>AnchorWorld.X,"self.y"=>AnchorWorld.Y,"self.viewWidth" or "self.viewHeight"=>DisplaySize,"self.config.forageLeapEnabled"=>ForageLeapEnabled,"self.speed"=>Body.Velocity.Length,"self.vx"=>Body.Velocity.X,"self.vy"=>Body.Velocity.Y,
        "self.relativeVy"=>Body.Velocity.Y/DisplaySize,"self.size"=>DisplaySize/Role.Package.AnchorRes,
        "self.config.throwEnabled"=>Body.ThrowEnabled,"self.config.climbEnabled" or "self.config.wallClimb"=>ClimbEnabled,
        "self.config.forageEnabled"=>AutoForageEnabled&&Role.Functions?.IsRestricted("food.forageSuppress")!=true&&!Role.StaticStandby,"self.config.leapEnabled"=>LeapEnabled,"self.config.snapEnabled"=>Body.SnapEnabled,
        "self.onFloor"=>Body.ClimbEdge==Edge.Bottom,"self.orientation"=>"landscape",_=>ReadHostValue?.Invoke(key)
    };
    private bool ExecuteFunctionAction(JsonElement action)=>ExecuteExternalAction(action,expression=>Role.Functions?.Resolve(expression),Role.Package);
    public bool ExecuteExternalAction(JsonElement action,Func<JsonElement,object?> resolve,RolePackage source)
    {
        var type=Text(Field(action,"type"));
        if(type=="animation.set")return ReferenceEquals(source,Role.Package)&&Role.PlayExternal(Items(Field(action,"modes")).Select(Text));
        if(type=="facing.randomize"){Facing=random.Next(2)==0?-1:1;return true;}
        if(type=="facing.reverse"){Facing=-Facing;return true;}
        if(type=="facing.set"){var direction=Text(Field(action,"direction"));if(direction is not ("left" or "right"))return false;Facing=direction=="left"?-1:1;return true;}
        if(type=="physics.leap"){Edge? edge=Text(Field(action,"target")) switch{"left"=>Edge.Left,"right"=>Edge.Right,"top"=>Edge.Top,"bottom"=>Edge.Bottom,_=>null};return TryStartLeap(edge);}
        if(type=="food.forageAbandon"){if(AbandonForage!=null)AbandonForage();else StopForage();return true;}
        if(type=="movement.forageStop"){StopForage();return true;}
        if(type is "movement.targetStop" or "movement.stop"){StopTargetMovement();if(type=="movement.stop"){StopForage();if(CanInteract&&!Role.Snapped)Body.Place(Body.Position);}return true;}
        if(type=="role.returnHome"){ReturnHome();return true;}
        if(type is "facing.target" or "physics.leapTo" or "movement.approach" or "movement.retreat")
        {
            var facts=ResolveObject?.Invoke(resolve(Field(action,"target")));
            if(facts==null||!TryNumber(Fact(facts,"x"),out var x)||!TryNumber(Fact(facts,"y"),out var y))return false;
            var target=new Point(x,y);
            if(type=="facing.target"){Face(target);return true;}
            if(type=="physics.leapTo")
            {
                if(!LeapEnabled||!ClimbEnabled||!CanInteract||Role.Snapped||Role.StaticStandby||Space==null||!Equals(Fact(facts,"inActivityRange"),true)||Space.Nearest(target,wrap:HorizontalWrap) is not BoundaryContact contact)return false;
                StopTargetMovement();StopForage();EndLure(false);return TryDirectedLeap(contact,null);
            }
            if(PlacementRest>0||!CanInteract||Role.StaticStandby||Role.Snapped||!Body.MotionEnabled||Body.MaxSpeed<=0)return false;
            var distance=TryNumber(resolve(Field(action,"distance")),out var d)?d:type=="movement.retreat"?2:.5;
            var speed=TryNumber(resolve(Field(action,"speed")),out var sp)?sp:1;
            if(distance<0||speed<=0)return false;
            StopFollowing();StopForage();EndLure(false);
            approachRemaining=TryNumber(resolve(Field(action,"durationMs")),out var timeout)&&timeout>0?timeout/1000d:null;
            movementTarget=Identity(facts);lastMovementFacts=facts;movingAway=type=="movement.retreat";movementDistance=distance;
            movementDistanceUnit=Text(Field(action,"distanceUnit"))=="px"?"px":"rw";movementSpeedUnit=Text(Field(action,"speedUnit"))=="px/s"?"px/s":"rw/s";
            movementSpeed=Math.Min(speed,movementSpeedUnit=="px/s"?10000:10);return true;
        }
        if(type=="size.reset"){RestoreSize();return true;}
        if(type is "size.set" or "size.add" or "size.subtract" or "size.multiply")
        {
            if(!TryNumber(resolve(Field(action,"value")),out var value))return false;
            var scale=DisplaySize/Role.Package.AnchorRes;
            var next=type switch{"size.add"=>scale+value,"size.subtract"=>scale-value,"size.multiply"=>scale*value,_=>value};
            if(!double.IsFinite(next)||next<=0)return false;
            // A reset or manual resize may already exceed the growth cap.
            if(type=="size.add"&&value>0&&DisplaySize>=MaxDisplaySize)return true;
            Resize(Math.Clamp(next*Role.Package.AnchorRes,1,Math.Max(1,MaxDisplaySize)));return true;
        }
        return HostAction?.Invoke(action,resolve)==true;
    }
    public void UpdateBounds(Bounds bounds)
    {
        if(bounds==Bounds)return;Bounds=bounds;Body.Constrain(bounds);
    }
    public void SetClimbing(bool enabled)
    {
        ClimbEnabled=enabled;
        if(!enabled&&ForagePathSetting=="edge")StopForage();
        if(!enabled){surfaceSegment=null;Body.DetachClimb();Role.SetClimbing(false);}
        else TryAttachCurrent();
        RefreshGeometry();
    }
    public void SetLeapEnabled(bool enabled)=>LeapEnabled=enabled;
    public void SetStaticStandby(bool enabled,bool allowFallback=false)
    {
        if(Role.StaticStandby==enabled)return;
        if(enabled){StopFollowing();StopForage();StopTargetMovement();}
        if(enabled&&Body.State==PhysicalState.Climbing){surfaceSegment=null;Body.DetachClimb();Role.SetClimbing(false);}
        if(enabled&&Body.State is PhysicalState.Throwing or PhysicalState.Flying)
        {Body.Reset(Body.Position,Bounds);Role.ResetToStandby();}
        Body.MotionEnabled=!enabled;
        Role.SetStaticStandby(enabled,allowFallback);
        if(!enabled)TryAttachCurrent();
        RefreshGeometry();
    }
    public void BeginDrag(){ResetPlacement();suspendedReaction=false;StopFollowing();dragPointer=null;elapsedSinceInteraction=0;StopTargetMovement();surfaceSegment=null;forageTarget=null;Body.Grab();Role.SetEnvironment(false,PhysicalState.Dragging);RefreshGeometry();}
    public void DragTo(Point p,double velocityX){Body.DragTo(ClampDragOrigin(p));Role.UpdateDragCondition(velocityX,DisplaySize);RefreshGeometry();}
    public void BeginPointerDrag(Point pointer,Point initialAnchor)
    {
        var oldSide=Body.SnappedEdge;
        BeginDrag();lastPointer=pointer;dragPointer=pointer;grabOffset=initialAnchor-pointer;
        if(oldSide!=Edge.None&&Space?.Nearest(pointer,oldSide,wrap:HorizontalWrap) is BoundaryContact wall){
            previewEdge=oldSide;closestDistance=entryDepth=Outward(wall.Position-pointer,oldSide);
            snapArmed=true;
        }
        if(Space!=null)PlaceAnchor(initialAnchor);
    }
    public void DragPointerTo(Point pointer,double velocityX)
    {
        if(Body.State!=PhysicalState.Dragging)return;
        dragPointer=pointer;SyncAnchor();DragTo(pointer+grabOffset-AnchorOffset,velocityX);
    }
    internal void ReleaseForMeal()
    {
        var anchor=AnchorWorld;dragPointer=null;ResetPlacement();
        Body.Reset(Body.Position);Role.SetEnvironment(false,PhysicalState.Free);
        PlaceAnchor(anchor);RefreshGeometry();
        Role.Dispatch("input.dragEnd",new Dictionary<string,object?>{
            ["canSnap"]=false,["snapSide"]="None",["vx"]=0d,["vy"]=0d,["feedSource"]="roleDrop"});
    }
    public void EndDrag(Point velocity,Point? pointer=null)
    {
        if(Body.State!=PhysicalState.Dragging)return;
        if(Space!=null&&dragPointer!=null)ReleasePointer(velocity);
        else if(Space!=null)
        {
            var snap=Body.SnapEnabled&&(!Body.MotionEnabled||velocity.Length<=Body.SnapSpeed)?Space.Nearest(pointer??AnchorWorld,Body.SnapEdges,wrap:HorizontalWrap):null;
            if(snap is BoundaryContact contact&&(Body.SnapDistance<0?Outward(contact.Position-(pointer??AnchorWorld),Space.Edges[contact.Segment].Side):contact.Distance)<=Body.SnapDistance){var edge=Space.Edges[contact.Segment];var world=edge.Closest(AnchorWorld);AttachSpace(new BoundaryContact(contact.Segment,world,0),true);Role.SetEnvironment(true,PhysicalState.Free);}
            else{var world=Space.Clamp(AnchorWorld);Body.Release(velocity);PlaceAnchor(world);Role.SetEnvironment(false,Body.State);}
        }
        else{Body.Release(velocity,Bounds,ActivityArea,AnchorOffset,pointer);Role.SetEnvironment(Body.SnappedEdge!=Edge.None,Body.State);}
        RefreshGeometry();TryAttachCurrent();
        Role.Dispatch("input.dragEnd",new Dictionary<string,object?>{{"canSnap",Body.SnapEnabled},{"snapSide",Body.SnappedEdge.ToString().ToLowerInvariant()},{"vx",velocity.X},{"vy",velocity.Y}});
    }
    public void ReturnHome()
    {
        ResetPlacement();
        SampleMouse(null);
        StopTargetMovement();surfaceSegment=null;forageTarget=null;
        Body.Reset(Body.Position);
        Role.ResetToStandby();RefreshGeometry();
        if(Space!=null)
        {
            var area=ActivityArea??Bounds;var home=new Point((area.Left+area.Right)/2,area.Bottom);
            PlaceAnchor(Space.Clamp(home));TryAttachCurrent();RefreshGeometry();return;
        }
        Body.Reset(new Point((Bounds.Left+Bounds.Right)/2,Bounds.Bottom),Bounds);TryAttachCurrent();RefreshGeometry();
    }
    public void OffsetInitialPosition(Point delta)
    {if(Space!=null)PlaceAnchor(Space.Clamp(AnchorWorld+delta));else Body.SetPosition(Body.Position+delta);RefreshGeometry();}
    private double EdgeDistance(Edge side)
    {
        if(Space!=null)return Space.Nearest(AnchorWorld,side,wrap:HorizontalWrap)?.Distance??double.PositiveInfinity;
        return Math.Max(0,side switch{Edge.Left=>Body.Position.X-Bounds.Left,Edge.Right=>Bounds.Right-Body.Position.X,Edge.Top=>Body.Position.Y-Bounds.Top,_=>Bounds.Bottom-Body.Position.Y});
    }
    public void RandomizeInitialPosition()
    {
        StopTargetMovement();surfaceSegment=null;forageTarget=null;
        var position=new Point(Bounds.Left+random.NextDouble()*(Bounds.Right-Bounds.Left),Bounds.Top+random.NextDouble()*(Bounds.Bottom-Bounds.Top));
        if(Space!=null){Body.Reset(Body.Position);PlaceAnchor(Space.Clamp(position));}else Body.Reset(position,Bounds);
        Role.SetEnvironment(false,Body.State);RefreshGeometry();TryAttachCurrent();
    }
    public bool PatHead(){elapsedSinceInteraction=0;return Role.Trigger(Body.SnappedEdge==Edge.None?"pat_head/pat_head":"snap/pat_head/pat_head");}
    public void RegisterInteraction(){elapsedSinceInteraction=0;EndVisit();}
    public bool MenuAction(string mode)=>Role.TriggerMode("menu/pool",mode);
    public void SetAutoForage(bool enabled)
    {AutoForageEnabled=enabled;if(!AutoForageEnabled)StopForage();}
    public bool StartForage(Point target,bool allowLeap=true)
    {
        if(!CanForage||movementTarget!=null||Role.PresentationProtected)return false;
        StopFollowing();
        if(ForagePathSetting=="track")
        {
            EndLure(false);surfaceSegment=null;Body.Reset(Body.Position);Role.SetClimbing(false);
            forageTarget=target;Face(target);RefreshGeometry();
            if(Role.Functions!=null){Role.RefreshFunctions();return true;}
            if(Role.EnterSustained(ForagePath,requireAnimation:false))return true;
            forageTarget=null;return false;
        }
        if(allowLeap&&ForageLeapEnabled&&Space!=null&&Space.Nearest(target,wrap:HorizontalWrap) is BoundaryContact destination&&TryDirectedLeap(destination,target))return true;
        forageTarget=target;TryAttachCurrent();
        if(Body.State!=PhysicalState.Climbing||!double.IsFinite(ForageDistance(target))){forageTarget=null;return false;}
        UpdateForageFacing();if(Role.Functions!=null){Role.RefreshFunctions();return true;}if(Role.EnterSustained(ForagePath,requireAnimation:false))return true;forageTarget=null;return false;
    }
    // Only gate the irreversible launch. Walking, tracking and choosing a food
    // remain independent of other eaters, including when the player moves a lure.
    public string ForageStrategy {get;set;}="smart";
    public double ForageMinDistance {get;set;}=1;
    public double ForageLandingRange {get;set;}=1;
    public int ForageLandingLimit {get;set;}=2;
    public double ForageLeapInterval {get;set;}=3;
    private bool foodFlight;
    private long? lastFoodLaunch;
    private bool ShouldLeapForFood(Point start,Point landing)
    {
        if(ForageStrategy=="free")return random.NextDouble()<ForageLeapProbability;
        if(lastFoodLaunch is long last&&elapsedSinceAppeared-last<ForageLeapInterval*1000)return false;
        var distance=(landing-start).Length;
        if(distance<DisplaySize*ForageMinDistance)return false;
        double probability=ForageLeapProbability;
        if(ForageStrategy=="far"){
            // Favour leaping only when following the edge would be a long detour or trip.
            if(ForageDistance(landing)<Math.Max(3,ForageMinDistance)*DisplaySize)return false;
        }
        if(Neighbours!=null){
            int incoming=0;
            foreach(var pet in Neighbours){
                if(pet==this||!pet.foodFlight||pet.Body.State!=PhysicalState.Flying||pet.Body.LeapTarget is not Point target)continue;
                if((target-landing).Length>ForageLandingRange*(DisplaySize+pet.DisplaySize)*.5)continue;
                if(ForageStrategy=="avoid"||++incoming>=ForageLandingLimit)return false;
                probability*=.35;
            }
        }
        return random.NextDouble()<probability;
    }
    private bool TryDirectedLeap(BoundaryContact destination,Point? food)
    {
        if(Space==null)return false;
        var start=AnchorWorld;var launch=Space.Touching(start,HorizontalWrap);
        var selected=Space.ForageLeapTarget(start,launch,destination,HorizontalWrap);
        if(selected is not {} choice)return false;
        if(food.HasValue&&!ShouldLeapForFood(start,choice.Target))return false;
        var delta=choice.Target-start;
        if(!Body.BeginLeapDirection(choice.Side,choice.Target,delta,launch,LeapSpeed))return false;
        foodFlight=food.HasValue;
        if(foodFlight)lastFoodLaunch=elapsedSinceAppeared;
        flightContact=null;forageTarget=food;surfaceSegment=null;flightLaunchAnchor=start;LastFlightImpact=Edge.None;
        if(Math.Abs(delta.X)>1e-7)Facing=delta.X<0?-1:1;
        startingLeap=true;try{Role.SetEnvironment(false,PhysicalState.Flying);PlaceAnchor(start);}finally{startingLeap=false;}
        RefreshGeometry();return true;
    }
    public void SetForageTarget(Point target){forageTarget=target;if(ForageDriving)UpdateForageFacing();}
    public void StopForage(bool resume=true)
    {flightContact=null;var was=forageTarget.HasValue;forageTarget=null;if(Role.StateFunction==ForagePath)Role.EndSustained(resume);else if(was&&resume&&Role.Functions!=null)Role.RefreshFunctions();}
    public bool StartLure(Point target)
    {
        if(!CanInteract||movementTarget!=null||(Role.PresentationProtected&&Role.Animation.Meal!=null)||(!Role.Snapped&&CanForage)||(Role.Functions==null&&!Role.Package.Supports(FeedPath("lure"))))return false;
        if(Role.Functions==null&&Role.FunctionPath is "snap/snap_head" or "feed/eat" or "snap/feed/eat")return false;
        StopFollowing();
        if(IsLuring){if(Role.FunctionPath==Role.StateFunction)Face(target);return true;}
        Face(target);var started=Role.EnterSustained(FeedPath("lure"));if(started)Role.Dispatch("food.lureStarted");return started;
    }
    public void EndLure(bool failed)
    {
        if(!IsLuring)return;
        if(failed&&CanInteract&&(Role.Functions!=null||Role.FunctionPath==Role.StateFunction))Role.EndSustainedWithEvent(FeedPath("lure_fail"));
        else Role.EndSustained();
    }
    public bool Eat(Point target,IReadOnlyDictionary<string,object?>? data=null)
    {
        if(!CanInteract)return false;
        StopFollowing();
        forageEatPending=ForagePathSetting=="track"&&Foraging;
        Face(target,true);forageTarget=null;
        var path=FeedPath("eat");
        if(IsLuring||Role.StateFunction==ForagePath)return Role.EndSustainedWithEvent(path,data);
        if(Role.Functions!=null)Role.RefreshFunctions();
        return Role.Trigger(path,data);
    }
    internal void CompleteFoodConsumption()
    {
        if(!forageEatPending)return;
        forageEatPending=false;
        forageEatHolding=Role.PresentationProtected;
        if(forageEatHolding)Body.StopMotion();
    }
    public void Grow(double amount)
    {
        if(!double.IsFinite(amount)||amount<=0)return;
        Resize(Math.Min(Math.Max(DisplaySize,MaxDisplaySize),DisplaySize+amount));
    }
    public double? DefaultScale {get;set;}
    // The feeding cap limits growth, not the user's reset marker.
    public void RestoreSize()=>Resize(Role.Package.AnchorRes*(DefaultScale??SettingLimits.ResetValue(Role.AppliedSettings,"Scale")));
    public void Resize(double size)
    {
        if(!double.IsFinite(size)||size<=0||size==DisplaySize)return;
        var diff=size-DisplaySize;var old=Body.Position;var oldAnchor=AnchorAt(DisplaySize);
        var offset=Body.State is PhysicalState.Dragging or PhysicalState.Throwing?default:RenderEdge switch
        {Edge.Left=>new Point(0,-diff/2),Edge.Right=>new Point(-diff,-diff/2),Edge.Top=>new Point(-diff/2,0),_=>new Point(-diff/2,-diff)};
        DisplaySize=size;
        if(Space!=null){if(Body.State==PhysicalState.Dragging&&dragPointer is Point pointer){grabOffset=(AnchorWorld-pointer)*(size/(size-diff));PlaceAnchor(Space.Clamp(pointer+grabOffset));grabOffset=AnchorWorld-pointer;}RefreshGeometry();return;}
        if(geometryProvider!=null&&ActivityArea!=null)
        {
            if(Space==null)Body.SetPosition(old+(Body.State is PhysicalState.Dragging or PhysicalState.Throwing?default:oldAnchor-AnchorAt(size)));
            RefreshGeometry();return;
        }
        // Window bounds are refreshed by the host; preserve the support-side anchor approximately.
        Bounds=new Bounds(Bounds.Left,Bounds.Top,Math.Max(Bounds.Left,Bounds.Right-diff),Math.Max(Bounds.Top,Bounds.Bottom-diff));
        Body.SetPosition(old+offset);Body.Constrain(Bounds);
    }
    private void Face(Point target,bool eating=false)
    {
        var forward=SurfaceMotion.ToScreen(new Point(1,0),RenderEdge);var delta=target-Center;
        var projection=forward.X*delta.X+forward.Y*delta.Y;
        if(Math.Abs(projection)>=12)Facing=(eating?projection>0:projection<0)?-1:1;
    }
    private void UpdateForageFacing()
    {
        if(forageTarget is not Point target)return;
        if(ForagePathSetting=="track"){Face(target);return;}
        if(Body.ClimbEdge==Edge.None)return;
        if(Space!=null&&CurrentContact() is BoundaryContact contact){if(Space.Route(contact.Segment,contact.Position,target,HorizontalWrap) is {} desktopRoute){Facing=-desktopRoute.Direction;PlaceAnchor(contact.Position);}return;}
        var route=PerimeterRoute.Calculate(Bounds,Body.Position,Body.ClimbEdge,target-new Point(DisplaySize/2,DisplaySize/2));
        Facing=route.Direction;
    }
    private bool CanStartLeap()=>PlacementRest==0&&!FollowingMouse&&LeapEnabled&&ClimbEnabled&&!Role.StaticStandby&&Body.SnappedEdge==Edge.None&&
        Body.State is PhysicalState.Free or PhysicalState.Climbing&&Role.StateFunction==null&&!Foraging&&movementTarget==null;
    public bool TryStartLeap(Edge? requested=null)
    {
        if(!CanStartLeap())return false;
        if(Space!=null)
        {
            var start=AnchorWorld;var launch=Space.Touching(start,HorizontalWrap);
            var choice=Space.LeapTarget(start,launch,requested,HorizontalWrap,random);
            if(choice is not {} selected)return false;
            var delta=selected.Target-start;
            if(!Body.BeginLeapDirection(selected.Side,selected.Target,delta,launch,LeapSpeed))return false;
            foodFlight=false;surfaceSegment=null;flightLaunchAnchor=start;LastFlightImpact=Edge.None;
            if(Math.Abs(delta.X)>1e-7)Facing=delta.X<0?-1:1;
            startingLeap=true;
            try{Role.SetEnvironment(false,PhysicalState.Flying);PlaceAnchor(start);}
            finally{startingLeap=false;}
            RefreshGeometry();ApplyEntryMotion(Role.Animation.Current);return true;
        }
        var touched=SurfaceMotion.Touching(Body.Position,Bounds);
        var open=ConnectedEdges?.Invoke()??Edge.None;var choices=SurfaceMotion.Sides.Where(x=>!touched.HasFlag(x)&&!open.HasFlag(x)).ToArray();
        if(choices.Length==0)return false;
        var side=requested??choices[random.Next(choices.Length)];
        if(!choices.Contains(side))return false;
        var p=new Point(Bounds.Left+random.NextDouble()*(Bounds.Right-Bounds.Left),
            Bounds.Top+random.NextDouble()*(Bounds.Bottom-Bounds.Top));
        if(!Body.BeginLeap(side,p,Bounds,LeapSpeed))return false;
        foodFlight=false;flightLaunchAnchor=Body.Position;LastFlightImpact=Edge.None;
        if(Body.Velocity.X!=0)Facing=Body.Velocity.X<0?-1:1;
        startingLeap=true;try{Role.SetEnvironment(false,PhysicalState.Flying);}finally{startingLeap=false;}
        RefreshGeometry();ApplyEntryMotion(Role.Animation.Current);return true;
    }
    private void TryAttachCurrent()
    {
        if(suspendedReaction||FollowingMouse||Role.PresentationProtected&&AirborneFree||!ClimbEnabled||Role.StaticStandby||Body.State!=PhysicalState.Free||Body.SnappedEdge!=Edge.None||ForagePathSetting=="track"&&forageTarget.HasValue)return;
        if(Space!=null){var contact=Space.Nearest(AnchorWorld,wrap:HorizontalWrap);if(contact is BoundaryContact c&&c.Distance<=.5)AttachSpace(c);return;}
        var touched=SurfaceMotion.Touching(Body.Position,Bounds);
        var open=ConnectedEdges?.Invoke()??Edge.None;
        var side=SurfaceMotion.Sides.FirstOrDefault(x=>touched.HasFlag(x)&&!open.HasFlag(x));
        if(Body.TryAttach(side,Bounds)){Role.SetClimbing(true);RefreshGeometry();}
    }
    private void OnFrame(Frame frame)
    {
        if(startingLeap)return;
        RefreshGeometry();ApplyEntryMotion(frame);RefreshGeometry();
    }
    private void ApplyEntryMotion(Frame frame)
    {
        if(frame.InstantMove)ApplyFrameMotion(frame,1);
    }
    private void ApplyFrameMotion(Frame frame,double fraction)
    {
        if(PlacementRest>0||suspendedReaction||FollowingMouse||Role.PresentationProtected&&(forageEatHolding||AirborneFree))return;
        if(Role.UsesFallback||movementTarget!=null||Role.StaticStandby||Body.SnappedEdge!=Edge.None||
           Body.State is not (PhysicalState.Free or PhysicalState.Climbing or PhysicalState.Flying)||frame.Dx==0&&frame.Dy==0)return;
        var scale=fraction*DisplaySize/Role.Package.AnchorRes;
        if(Foraging&&!ForageDriving)return;
        if(Foraging&&(Role.Functions==null||ForagePathSetting=="track"))return;
        if(ForageDriving&&Space!=null&&CurrentContact() is BoundaryContact forageContact&&forageTarget is Point target&&frame.Dy>=0)
        {
            if(Space.Route(forageContact.Segment,forageContact.Position,target,HorizontalWrap) is {} route){Facing=-route.Direction;double amount=frame.Dx*scale*Math.Max(0,ForageMultiplier);double travel=amount>=0?Math.Min(amount,route.Distance):amount;var forageStep=Space.Walk(forageContact.Segment,forageContact.Position,route.Direction*travel,HorizontalWrap);AttachSpace(new BoundaryContact(forageStep.Segment,forageStep.Position,0));}return;
        }
        var multiplier=ForageDriving?Math.Max(0,ForageMultiplier):1;
        var local=new Point(frame.Dx*scale*Facing*multiplier,frame.Dy*scale*multiplier);
        if(Body.State==PhysicalState.Flying){Body.MoveFrame(local,Bounds);return;}
        // Attach before applying the frame, so the first small step at a corner uses the contour.
        if(Space!=null&&local.Y>=0)TryAttachCurrent();
        if(Space!=null&&Body.State==PhysicalState.Climbing&&CurrentContact() is BoundaryContact contact&&local.Y>=0)
        {
            var result=Space.Walk(contact.Segment,contact.Position,-local.X,HorizontalWrap);AttachSpace(new BoundaryContact(result.Segment,result.Position,0));return;
        }
        var surface=RenderEdge;
        if(Body.State==PhysicalState.Climbing&&local.Y<0){surfaceSegment=null;Body.DetachClimb();Role.SetClimbing(false);}
        var delta=SurfaceMotion.ToScreen(local,surface);
        var next=Body.Position+delta;
        var hit=Body.MoveFrame(delta,Bounds);
        if(Space!=null){if(hit&&local.X!=0)Facing=-Facing;return;}
        if(Body.State==PhysicalState.Climbing)
        {
            var side=Body.ClimbEdge;
            var end=SurfaceMotion.NextWall(side,delta);var atEnd=SurfaceMotion.Touching(Body.Position,Bounds).HasFlag(end);
            if(atEnd&&!(ConnectedEdges?.Invoke()??Edge.None).HasFlag(end)&&Body.TryAttach(end,Bounds))RefreshGeometry();
        }
        else if(hit&&local.X!=0)Facing=-Facing;
    }
    // Travel speed is measured in role sizes per second, not animation frames.
    private void AdvanceForage(double seconds)
    {
        if(seconds<=0||forageTarget is not Point target)return;
        var speed=Math.Min(Body.MaxSpeed,DisplaySize*2*Math.Max(0,ForageMultiplier));
        var distance=speed*seconds;
        if(ForagePathSetting=="track")
        {
            if(Body.State!=PhysicalState.Free)return;
            var towards=target-Center;var length=towards.Length;
            if(length>.001)Body.MoveFrame(towards*(Math.Min(distance,length)/length),Bounds);
            return;
        }
        if(Body.State!=PhysicalState.Climbing)return;
        if(Space!=null&&CurrentContact() is BoundaryContact contact)
        {
            if(Space.Route(contact.Segment,contact.Position,target,HorizontalWrap) is not {} route)return;
            var travel=Math.Min(distance,Math.Max(0,route.Distance));
            var next=Space.Walk(contact.Segment,contact.Position,route.Direction*travel,HorizontalWrap);
            AttachSpace(new BoundaryContact(next.Segment,next.Position,0));return;
        }
        var side=Body.ClimbEdge;
        var perimeter=PerimeterRoute.Calculate(Bounds,Body.Position,side,target-new Point(DisplaySize/2,DisplaySize/2));
        var amount=Math.Min(distance,Math.Max(0,perimeter.Distance));
        if(amount<=0)return;
        var delta=SurfaceMotion.ToScreen(new Point(amount*perimeter.Direction,0),side);
        Body.MoveFrame(delta,Bounds);
        var end=SurfaceMotion.NextWall(side,delta);
        if(SurfaceMotion.Touching(Body.Position,Bounds).HasFlag(end)&&!(ConnectedEdges?.Invoke()??Edge.None).HasFlag(end)&&Body.TryAttach(end,Bounds))RefreshGeometry();
    }
    private double? approachRemaining;
    internal bool AvailableForCompany=>CanInteract&&!Resting&&!FollowingMouse&&!Foraging&&!IsLuring&&!Role.Snapped&&
        !Role.PresentationProtected&&movementTarget==null&&PlacementRest==0&&Body.MotionEnabled&&!Role.StaticStandby;
    internal void FaceCompanion(Point position)=>Face(position);
    internal void EndVisit(){if(movementTarget is PetEngine)StopTargetMovement();}
    private void StopTargetMovement(){movementTarget=null;lastMovementFacts=null;approachRemaining=null;}
    private void FinishTargetMovement(bool reached,IReadOnlyDictionary<string,object?>? facts)
    {
        facts??=lastMovementFacts;StopTargetMovement();
        Role.Dispatch(reached?"movement.targetReached":"movement.targetLost",new Dictionary<string,object?>{{"target",facts},{"target.name",Fact(facts,"name")},{"target.packName",Fact(facts,"packName")},{"target.distance",Fact(facts,"distance")}});
    }
    private void AdvanceTargetMovement(double seconds)
    {
        if(movementTarget==null)return;
        if(movementTarget is PetEngine peer&&(!peer.CanInteract||peer.FollowingMouse||peer.Foraging||peer.Role.Snapped))
        {StopTargetMovement();return;}
        if(approachRemaining.HasValue){
            approachRemaining-=seconds;
            if(approachRemaining<=0){FinishTargetMovement(false,lastMovementFacts);return;}
        }
        var facts=ResolveObject?.Invoke(movementTarget);
        if(facts==null||!CanInteract||Role.StaticStandby||Role.Snapped||!Equals(Fact(facts,"inActivityRange"),true)||!TryNumber(Fact(facts,"x"),out var x)||!TryNumber(Fact(facts,"y"),out var y))
        {FinishTargetMovement(false,facts);return;}
        lastMovementFacts=facts;
        var gap=DistanceOf(facts,movementDistanceUnit=="px"?"distancePx":"distance");
        if(movingAway?gap>=movementDistance:gap<=movementDistance){FinishTargetMovement(true,facts);return;}
        var target=new Point(x,y);var speed=Math.Min(Body.MaxSpeed,movementSpeed*(movementSpeedUnit=="px/s"?1:DisplaySize));
        var travel=Math.Min(speed*seconds,Math.Abs(gap-movementDistance)*(movementDistanceUnit=="px"?1:DisplaySize));
        if(travel<=0)return;
        if(Space!=null&&Body.State==PhysicalState.Climbing&&CurrentContact() is BoundaryContact contact)
        {
            var route=Space.Route(contact.Segment,contact.Position,target,HorizontalWrap);
            if(route==null){FinishTargetMovement(false,facts);return;}
            if(!movingAway&&route.Value.Distance<=.5){FinishTargetMovement(false,facts);return;}
            var direction=route.Value.Direction*(movingAway?-1:1);
            if(direction==0)direction=1;
            Facing=-direction;
            var next=Space.Walk(contact.Segment,contact.Position,direction*(movingAway?travel:Math.Min(travel,route.Value.Distance)),HorizontalWrap);
            AttachSpace(new BoundaryContact(next.Segment,next.Position,0));return;
        }
        var delta=target-Center;var length=delta.Length;
        if(length<.01){if(!movingAway){FinishTargetMovement(false,facts);return;}delta=new Point(Facing,0);length=1;}
        var sign=movingAway?-1:1;
        var motion=new Point(delta.X/length*travel*sign,delta.Y/length*travel*sign);
        Face(Center+motion);
        Body.MoveFrame(motion,Bounds);
    }
    public void Step(long milliseconds)
    {
        if(milliseconds<0)throw new ArgumentOutOfRangeException(nameof(milliseconds));
        PlacementRest=Math.Max(0,PlacementRest-milliseconds);
        elapsedSinceAppeared+=milliseconds;elapsedSinceInteraction+=milliseconds;
        RefreshGeometry();var holdForageReaction=forageEatHolding&&Role.PresentationProtected;
        if(forageEatHolding&&!holdForageReaction)forageEatHolding=false;
        bool freeze=Role.PresentationProtected&&AirborneFree&&movementTarget==null;
        var suspendedAt=AnchorWorld;
        bool following=!holdForageReaction&&AdvanceMouse(milliseconds);
        bool tracking=ForagePathSetting=="track"&&Foraging;
        if(freeze)suspendedReaction=true;
        else if(suspendedReaction)
        {
            suspendedReaction=false;
            if(!following&&!tracking&&movementTarget==null&&!IsLuring&&AirborneFree)
            {
                Body.BeginGravityRoll();
                Role.SetEnvironment(false,Body.State);
                RefreshGeometry();
            }
        }
        if(freeze||holdForageReaction||following)Body.StopMotion();
        else if(!tracking)AdvancePhysical(milliseconds/1000.0);
        if(ForageDriving&&!Role.PresentationProtected){UpdateForageFacing();if(Role.Functions==null||ForagePathSetting=="track")AdvanceForage(milliseconds/1000.0);}
        AdvanceTargetMovement(milliseconds/1000d);
        if(Role.Functions!=null)
        {
            Role.AdvanceFunctions(milliseconds);
            automaticDecision+=milliseconds;
            if(automaticDecision>=1000){automaticDecision%=1000;if(Role.StateFunction==null&&!Foraging&&movementTarget==null&&!Role.PresentationProtected)Role.ChooseAutomaticFunction?.Invoke();}
        }
        Role.Advance(milliseconds);
        if(freeze&&Body.State==PhysicalState.Free&&Body.SnappedEdge==Edge.None)
        {
            if(Space!=null)PlaceAnchor(suspendedAt);
            else Body.SetPosition(suspendedAt-AnchorOffset);
        }
        // Frame displacement can hit a wall during animation advancement. Finish that
        // flight now, after the cursor callback has unwound, without advancing time twice.
        if(Body.State==PhysicalState.Flying)AdvancePhysical(0);
        TryAttachCurrent();
    }
    private void AdvancePhysical(double seconds)
    {
        var previous=Body.State;
        if(!Body.Advance(seconds,Bounds))return;
        var impact=Body.LastImpactEdge;
        Point? impactAnchor=null;
        if(previous==PhysicalState.Flying)
        {
            LastFlightImpact=impact;
            if(Space!=null){impactAnchor=AnchorWorld;PlaceAnchor(impactAnchor.Value);}
        }
        if(ClimbEnabled&&!Role.StaticStandby)
        {
            if(Space!=null){var contact=Space.Nearest(impactAnchor??AnchorWorld,impact==Edge.None?Edge.All:impact,wrap:HorizontalWrap);if(contact is BoundaryContact c&&c.Distance<2)AttachSpace(c);}
            else Body.TryAttach(impact,Bounds);
        }
        if(previous==PhysicalState.Flying&&forageTarget is Point meal&&Contains(meal)&&HeldTarget?.Invoke()!=true)
            flightContact=meal;
        flightLaunchAnchor=null;
        Role.CompletePhysicalMotion(previous==PhysicalState.Flying?"climb/leap/landing":"touch/jump_down",Body.State);
        if(previous==PhysicalState.Flying&&forageTarget is Point target&&flightContact==null&&!StartForage(target,false))forageTarget=null;
    }
    public void Dispose()
    {
        Body.ProjectMotion=null;Body.FlightContacts=null;ConnectedLimits=null;ConnectedEdges=null;ConnectedMotion=null;Role.FrameEntered-=OnFrame;Role.MotionAdvanced-=ApplyFrameMotion;Role.ChooseAutomaticFunction=null;ChooseForage=null;
    }
}
