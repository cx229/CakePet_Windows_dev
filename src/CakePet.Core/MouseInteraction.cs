namespace CakePet.Core;

public enum MouseCue { None, Left, Right, WheelUp, WheelDown }

// Per-instance state only. The host supplies a single desktop sample per tick.
// Neither the pointer nor the reserved stopping position is a world object.
public sealed partial class PetEngine
{
    private Point? pointer, parking, blockedAt;
    private bool pointerHeld, walking;
    private double followSpeed;
    private int preferredSide;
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
        pointer=position;
        pointerHeld=hold;
        if(position==null){StopFollowing();return;}
        if(!hold&&input!=MouseCue.None)pendingCue=input;
    }

    private void StopFollowing()
    {
        pendingCue=MouseCue.None;
        if(!FollowingMouse)return;
        parking=blockedAt=null;
        walking=MouseParked=false;
        preferredSide=0;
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
        var signal=input switch{
            MouseCue.Left=>"mouse.leftDown",MouseCue.Right=>"mouse.rightDown",
            MouseCue.WheelUp=>"mouse.wheelUp",MouseCue.WheelDown=>"mouse.wheelDown",_=>null};
        if(signal!=null)Role.Dispatch(signal);
    }

    private Point ParkingPoint(Point cursor,double gap)
    {
        var size=DisplaySize;
        var area=ActivityArea??new Bounds(Bounds.Left,Bounds.Top,Bounds.Right+size,Bounds.Bottom+size);
        if(Space!=null)
            foreach(var a in Space.Areas)
                if(cursor.X>=a.Left&&cursor.X<=a.Right&&cursor.Y>=a.Top&&cursor.Y<=a.Bottom){area=a;break;}
        double Fit(double v,double a,double b)=>b-a<size?(a+b)/2:Math.Clamp(v,a+size*.5,b-size*.5);
        // Keep the same side during small motions. Pick another slot near edges
        // or when an earlier follower already reserved this one.
        if(preferredSide==0||(Center.X-cursor.X)*preferredSide< -size*.65)
            preferredSide=Center.X<cursor.X?-1:1;
        double bestCost=double.PositiveInfinity;
        Point best=Center;
        int side=preferredSide;
        for(int i=0;i<8;i++)
        {
            int sign=i%2==0?preferredSide:-preferredSide;
            double row=(i/2) switch{1=>-1,2=>1,_=>0};
            var wanted=cursor+new Point(sign*(gap+(i>=6?1.05:0)),.22+row*1.05)*size;
            var candidate=new Point(Fit(wanted.X,area.Left,area.Right),Fit(wanted.Y,area.Top,area.Bottom));
            double cost=i*.08+(candidate-wanted).Length/size;
            if((Center.X-cursor.X)*sign< -size*.6)cost+=.25;
            if(Math.Abs(candidate.X-cursor.X)<size*.65&&Math.Abs(candidate.Y-cursor.Y)<size*.65)cost+=20;
            if(Neighbours is {} pets)
                for(int j=0;j<pets.Count;j++)
                {
                    var other=pets[j];
                    if(other==this)continue;
                    var offset=candidate-(other.parking??other.Center);
                    double separation=Math.Max(Math.Abs(offset.X),Math.Abs(offset.Y));
                    cost+=Math.Max(0,1-separation/((size+other.DisplaySize)*.5))*6;
                }
            if(cost<bestCost){best=candidate;bestCost=cost;side=sign;}
            if(cost==0)break;
        }
        preferredSide=side;
        return best;
    }

    // A short steering correction for a pet in our path. Do not push it,
    // teleport either participant or take control of the other engine.
    private Point Steer(Point delta)
    {
        if(Neighbours is not {} pets||pets.Count<2)return delta;
        var forward=delta*(1/delta.Length);
        var normal=new Point(-forward.Y,forward.X);
        double nearest=delta.Length;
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
            double side=across>0?-1:1;
            if(Space!=null&&!Space.Contains(other.Center+normal*(side*clearance)))side=-side;
            result=offset+normal*(side*clearance);
        }
        return result;
    }

    private bool AdvanceMouse(long ms)
    {
        if(!FollowingMouse&&pointer==null)return false;
        if(pointer is not Point cursor||!double.IsFinite(cursor.X)||!double.IsFinite(cursor.Y)||!CanInteract||Role.StaticStandby||
           Role.Snapped||Body.SnappedEdge!=Edge.None||movementTarget!=null||forageTarget.HasValue||
           IsLuring||Body.MaxSpeed<=0||Space!=null&&!Space.Contains(cursor))
        {
            StopFollowing();
            return false;
        }
        // Edge forage needs gravity to return the pet to a walkable surface.
        // Track forage can take over directly from anywhere in the work area.
        if(CanForage&&ForagePathSetting=="edge"&&Body.GravitySurface!=Edge.None&&ForageAvailable?.Invoke()==true)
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
        if(pointerHeld||blockedAt!=null)
        {
            followSpeed=0;
            if(walking)
            {
                walking=false;
                Role.RefreshFunctions();
            }
            return FollowingMouse;
        }
        if(!FollowingMouse)
        {
            surfaceSegment=null;
            Body.Reset(Body.Position);
            Role.SetClimbing(false);
        }
        parking=ParkingPoint(cursor,MouseDistance);
        var delta=parking.Value-Center;
        double remaining=delta.Length;
        // Hysteresis keeps hand tremor from restarting the walk animation.
        walking=remaining>DisplaySize*(wasParked ? .19 : .035);
        if(walking)
        {
            double dt=Math.Min(ms,100)/1000d;
            double limit=Math.Min(Body.MaxSpeed,MouseSpeed*DisplaySize);
            followSpeed=Math.Min(Math.Min(limit,remaining*8),followSpeed+limit*dt*6);
            var direction=Steer(delta);
            var step=direction*(Math.Min(remaining,followSpeed*dt)/Math.Max(.001,direction.Length));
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
        if(!walking){followSpeed=0;Face(cursor);}
        MouseParked=!walking&&blockedAt==null;
        PublishMouse(starting,wasWalking,wasParked,input);
        return FollowingMouse;
    }
}
