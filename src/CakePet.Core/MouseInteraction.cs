namespace CakePet.Core;

public enum MouseCue { None, Left, Right, WheelUp, WheelDown }

// Per-instance state only. The host supplies a single desktop sample per tick.
// Neither the pointer nor the reserved stopping position is a world object.
public sealed partial class PetEngine
{
    private Point? pointer, parking, blockedAt;
    private bool pointerHeld, walking;
    private double followSpeed;
    // Fixed per instance, even when several pets start at exactly the same point.
    private static int nextFollower;
    private readonly double variation=(System.Threading.Interlocked.Increment(ref nextFollower)*.61803398875)%1;
    private Point? plannedCursor;
    private double plannedGap,plannedSize;
    public bool PreferMouse {get;set;}=true;
    internal bool SuppressAutoForage=>PlacementRest>0||pointer.HasValue&&(pointerHeld||PreferMouse)&&
        !Role.Snapped&&!Role.StaticStandby&&Body.SnappedEdge==Edge.None&&
        (FollowingMouse||CanInteract&&Body.MaxSpeed>0&&(Space==null||Space.Contains(pointer.Value)));
    internal Func<bool>? HeldTarget;
    private MouseCue pendingCue;
    public bool FollowingMouse=>parking.HasValue;
    public bool WalkingToMouse=>walking;
    public bool MouseParked {get;private set;}
    private Point? MouseOffset=>FollowingMouse?pointer-Center:null;
    internal IReadOnlyList<PetEngine>? Neighbours {get;set;}
    public double MouseSpeed {get;set;}=3;
    public double MouseDistance {get;set;}=.85;

    public void SampleMouse(Point? position,MouseCue input=MouseCue.None,bool hold=false)
    {
        if(hold&&FollowingMouse)position=pointer;
        if(position is Point p&&Space!=null&&double.IsFinite(p.X)&&double.IsFinite(p.Y)&&!Space.Contains(p))
            position=Space.Clamp(p);
        pointer=position;
        pointerHeld=hold;
        if(position==null){StopFollowing();return;}
        if(hold)pendingCue=MouseCue.None;
        else if(input!=MouseCue.None)pendingCue=input;
    }

    public void ReactToMouse(MouseCue cue)
    {
        if(cue==MouseCue.None||!CanInteract||IsLuring||Foraging||Role.PresentationProtected||
            Role.Package.CatAt(Role.Animation.Current)?.Asleep==true)return;
        var signal=cue switch{
            MouseCue.Left=>"mouse.leftDown",MouseCue.Right=>"mouse.rightDown",
            MouseCue.WheelUp=>"mouse.wheelUp",MouseCue.WheelDown=>"mouse.wheelDown",_=>null};
        if(signal!=null)Role.Dispatch(signal);
    }

    private void StopFollowing()
    {
        pendingCue=MouseCue.None;
        if(!FollowingMouse)return;
        parking=blockedAt=null;
        walking=MouseParked=false;
        plannedCursor=null;
        followSpeed=0;
        Role.RefreshFunctions();
    }

    // A state change selects ordinary package functions. Only edges emit events.
    // Consume input once, even if a package action interrupts movement.
    private void PublishMouse(bool starting,bool wasWalking,bool wasParked,MouseCue input)
    {
        if(starting||wasWalking!=walking||wasParked!=MouseParked)Role.RefreshFunctions();
        if(!FollowingMouse)return;
        if(starting)Role.Dispatch("mouse.followStarted");
        if(!FollowingMouse)return;
        if(walking&&!wasWalking)Role.Dispatch("mouse.walkStarted");
        else if(MouseParked&&!wasParked)Role.Dispatch("mouse.arrived");
        if(!FollowingMouse)return;
        ReactToMouse(input);
    }

    private Point ParkingPoint(Point cursor,double gap)
    {
        var size=DisplaySize;
        var area=ActivityArea??new Bounds(Bounds.Left,Bounds.Top,Bounds.Right+size,Bounds.Bottom+size);
        if(Space!=null)
            foreach(var a in Space.Areas)
                if(cursor.X>=a.Left&&cursor.X<=a.Right&&cursor.Y>=a.Top&&cursor.Y<=a.Bottom){area=a;break;}
        double Fit(double v,double a,double b)=>b-a<size?(a+b)/2:Math.Clamp(v,a+size*.5,b-size*.5);
        // Plan from the approach vector, not from a set of screen slots. Only
        // spread out when another pet is already on the same approach.
        var from=Center-cursor;
        double angle=from.Length<1 ? variation*2*Math.PI : Math.Atan2(from.Y,from.X);
        double radius=Math.Max(.76,gap+(variation-.5)*.12)*size;
        Point FitPoint(double direction,double distance)=>new(
            Fit(cursor.X+Math.Cos(direction)*distance,area.Left,area.Right),
            Fit(cursor.Y+Math.Sin(direction)*distance,area.Top,area.Bottom));
        var result=FitPoint(angle,radius);
        if((result-cursor).Length<radius*.8)
        {
            // At a screen edge, turn the approach gently back into the work area.
            var inward=new Point((area.Left+area.Right)*.5,(area.Top+area.Bottom)*.5)-cursor;
            angle=Math.Atan2(inward.Y,inward.X);
            result=FitPoint(angle,radius);
        }
        if(Neighbours is not {Count:>1} pets)return result;
        double best=double.PositiveInfinity;
        // Bounded local detours. A blocked path may end a few body lengths
        // farther out. No pet can evict an earlier arrival.
        double turn=variation<.5?-1:1;
        for(int i=0;i<13;i++)
        {
            double spread=i==0?0:Math.Sqrt(i)*(.36+.14*variation);
            double direction=angle+turn*spread;
            turn=-turn;
            double r=radius;
            var candidate=FitPoint(direction,r);
            for(int pass=0;pass<4;pass++)
            {
                double crowd=0;
                for(int j=0;j<pets.Count;j++)
                {
                    var other=pets[j];
                    if(other==this)continue;
                    var target=other.plannedCursor is Point p&&(p-cursor).Length<size*.55
                        ? other.parking??other.Center:other.Center;
                    double separation=(candidate-target).Length/((size+other.DisplaySize)*.5);
                    crowd+=Math.Max(0,1-separation);
                }
                double actual=(candidate-cursor).Length;
                double cost=spread*.27+Math.Abs(actual-radius)/size*.32+crowd*3+
                    Math.Max(0,.74-actual/size)*12;
                if(cost<best){result=candidate;best=cost;}
                if(crowd<.04||best<.04)break;
                r+=size*(.78+variation*.23);
                candidate=FitPoint(direction,r);
            }
            if(best<.04)break;
        }
        return result;
    }

    // Only soften the approach near a blocker. Keep a positive forward
    // component and taper steering to zero at the destination.
    private Point Steer(Point delta)
    {
        if(Neighbours is not {Count:>1} pets)return delta;
        double length=delta.Length;
        var forward=delta*(1/length);
        var normal=new Point(-forward.Y,forward.X);
        double nearest=length;
        Point result=delta;
        for(int i=0;i<pets.Count;i++)
        {
            var other=pets[i];
            if(other==this)continue;
            var offset=other.Center-Center;
            double clearance=(DisplaySize+other.DisplaySize)*.46;
            double ahead=forward.X*offset.X+forward.Y*offset.Y;
            double across=normal.X*offset.X+normal.Y*offset.Y;
            if(ahead<=0||ahead>=nearest||ahead>clearance*1.8||Math.Abs(across)>=clearance)continue;
            nearest=ahead;
            double side=Math.Abs(across)<.01?(variation<.5?-1:1):Math.Sign(-across);
            if(Space!=null&&!Space.Contains(other.Center+normal*(side*clearance)))side=-side;
            double pressure=(1-Math.Abs(across)/clearance)*(1-ahead/(clearance*1.8));
            result=(forward+normal*(side*pressure*Math.Min(1,length/clearance)))*(length*(1-.5*pressure));
        }
        return result;
    }

    private bool AdvanceMouse(long ms)
    {
        if(!FollowingMouse&&pointer==null)return false;
        // An active drag of real food outranks the cursor. Passive food does not.
        if(PreferMouse&&pointer!=null&&!pointerHeld&&CanInteract&&!Role.PresentationProtected&&
           !Role.Snapped&&!Role.StaticStandby&&Foraging&&HeldTarget?.Invoke()!=true)StopForage();
        if(pointer is not Point cursor||!double.IsFinite(cursor.X)||!double.IsFinite(cursor.Y)||!CanInteract||Role.StaticStandby||
           Role.Snapped||Body.SnappedEdge!=Edge.None||movementTarget!=null||forageTarget.HasValue||
           IsLuring||Body.MaxSpeed<=0||Space!=null&&!Space.Contains(cursor))
        {
            StopFollowing();
            return false;
        }
        // Edge forage needs gravity to return the pet to a walkable surface.
        // Track forage can take over directly from anywhere in the work area.
        if(!pointerHeld&&CanForage&&ForagePathSetting=="edge"&&Body.GravitySurface!=Edge.None&&ForageAvailable?.Invoke()==true)
        {
            StopFollowing();
            return false;
        }
        var input=pendingCue;
        pendingCue=MouseCue.None;
        bool starting=!FollowingMouse,wasWalking=walking,wasParked=MouseParked;
        if(blockedAt is Point blocked&&(blocked-cursor).Length>DisplaySize*.2)blockedAt=null;
        // Preserve the current edge during an authored reaction. Clearing
        // walking here would re-fire walkStarted after its own animation.
        if(Role.PresentationProtected){followSpeed=0;return FollowingMouse;}
        if(!FollowingMouse)
        {
            surfaceSegment=null;
            Body.Reset(Body.Position);
            Role.SetClimbing(false);
        }
        if(pointerHeld)
        {
            // Ctrl and direct interaction freeze the pet without releasing it
            // to gravity or emitting a spurious arrival or queued click.
            parking=Center;
            if(!wasParked)plannedCursor=null;
            followSpeed=0;
            walking=false;
            MouseParked=true;
            if(starting||wasWalking||!wasParked)Role.RefreshFunctions();
            return true;
        }
        if(blockedAt!=null)return true;
        // Once parked, nearby pets (including newcomers) cannot restart us.
        // Compare against the original pointer, so slow travel still accumulates.
        bool replan=plannedCursor is not Point last||plannedSize!=DisplaySize||plannedGap!=MouseDistance||
            (last-cursor).Length>DisplaySize*(wasParked ? .32 : .085);
        if(replan)
        {
            parking=ParkingPoint(cursor,MouseDistance);
            plannedCursor=cursor;plannedGap=MouseDistance;plannedSize=DisplaySize;
        }
        var delta=parking!.Value-Center;
        double remaining=delta.Length;
        // Hysteresis keeps hand tremor from restarting the walk animation.
        walking=remaining>DisplaySize*(wasParked ? .19 : .035);
        if(walking)
        {
            double dt=Math.Min(ms,100)/1000d;
            double limit=Math.Min(Body.MaxSpeed,MouseSpeed*DisplaySize);
            // Ease through the last two body lengths while respecting both speed ceilings.
            var cruise=limit*Math.Clamp(.32+remaining/(DisplaySize*3),.32,1);
            followSpeed=Math.Min(Math.Min(cruise,remaining*6),followSpeed+limit*dt*5);
            var direction=Steer(delta);
            var step=direction*(Math.Min(remaining,followSpeed*dt)/remaining);
            Face(Math.Abs(delta.X)>DisplaySize*.12?parking.Value:cursor);
            var start=Center;
            Body.MoveFrame(step,Bounds);
            if(step.Length>.01&&(Center-start).Length<.001)
            {
                // A gap between disconnected screens cannot be crossed by walking.
                parking=Center;
                walking=false;
                blockedAt=cursor;
            }
        }
        if(!walking){followSpeed=0;parking=Center;if(replan||wasWalking)Face(cursor);}
        MouseParked=!walking&&blockedAt==null;
        PublishMouse(starting,wasWalking,wasParked,input);
        return FollowingMouse;
    }
}
