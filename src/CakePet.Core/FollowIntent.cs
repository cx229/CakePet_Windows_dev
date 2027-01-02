namespace CakePet.Core;

// A decision is made once per host sample. A resting pet remembers a fixed cursor
// location, so sub-pixel jitter is ignored but a slow, deliberate move still adds up.
public enum FollowDecision { Free, Wait, Track }
public sealed class FollowIntent
{
    private long since=-1,hover=-1,rest=-1,releaseUntil;
    private Point? parkedAt,waitForMove;
    private bool dropped;
    private Point? travelling;private long motionAt;
    public void Reset()
    {
        since=hover=rest=-1;releaseUntil=0;travelling=parkedAt=waitForMove=null;dropped=false;
    }
    public void Released(long now,bool drag)
    {
        Reset();dropped=drag;releaseUntil=now+(drag?5000:1500);
    }
    public FollowDecision Decide(RoleSettings options,long now,Point cursor,Point center,double size,
        bool walking,bool parked,bool hit,bool through,int stagger=0)
    {
        var distance=(cursor-center).Length;
        if(dropped){
            waitForMove=cursor;
            if(now<releaseUntil)return FollowDecision.Free;
            dropped=false;
        }
        if(now<releaseUntil)return FollowDecision.Wait;
        if(waitForMove is Point previous){
            if((cursor-previous).Length<options.CursorThreshold*size)return FollowDecision.Free;
            waitForMove=null;
        }
        if(hit){
            if(hover<0)hover=now;
            since=rest=-1;parkedAt=null;
            if(now-hover<(through?850:2500))return FollowDecision.Wait;
            return FollowDecision.Track;
        }
        hover=-1;
        if(walking){
            rest=since=-1;parkedAt=null;
            if(travelling is not Point origin||(origin-cursor).Length>=size*options.CursorThreshold){travelling=cursor;motionAt=now;}
            if(options.FollowMode!="focus"&&now-motionAt>options.FollowInterest*1000){
                Reset();waitForMove=cursor;return FollowDecision.Free;
            }
            return FollowDecision.Track;
        }
        travelling=null;
        if(parked){
            if(rest<0){rest=now;parkedAt=cursor;}
            var stable=parkedAt.HasValue&&(cursor-parkedAt.Value).Length<options.CursorThreshold*size;
            if(distance>=.62*size&&(stable||distance<=(options.MouseDistance+.24)*size)){
                since=-1;
                if(!stable){parkedAt=cursor;rest=now;}
                if(options.FollowMode!="focus"&&now-rest>=options.FollowInterest*(options.FollowMode=="free"?360:1000)){
                    Reset();waitForMove=cursor;return FollowDecision.Free;
                }
                return FollowDecision.Wait;
            }
        }else{
            rest=-1;parkedAt=null;
            if(options.FollowMode=="free"&&distance<3*size){since=-1;return FollowDecision.Free;}
        }
        if(since<0)since=now;
        var delay=options.FollowDelay*(options.FollowMode=="free"?2:1);
        return now-since>=delay+(delay>0?stagger:0)?FollowDecision.Track:FollowDecision.Wait;
    }
}

// Look in bursts. A fresh movement cannot extend the current burst indefinitely.
public sealed class CursorInterest
{
    private Point? origin;
    private long until,next;
    public bool Observe(Point? cursor,long now,double size,RoleSettings s,double variation)
    {
        if(cursor is not Point p){origin=null;until=next=0;return false;}
        if(s.GazeMode=="always")return true;
        if(origin is not Point last||(last-p).Length>=Math.Max(4,size*s.CursorThreshold*.65)){
            origin=p;
            if(now>=next&&now>=until){
                var gain=s.GazeMode switch{"glance"=>.45,"often"=>1.65,_=>1d};
                until=now+(long)(s.GazeSeconds*1000*gain*(.82+.36*variation));
                next=until+(long)(1000*s.GazeRest*(.8+.4*variation)/gain);
            }
        }
        return now<until;
    }
}

// No key codes, text or window identity. Two consecutive presses start a quiet interval.
public sealed class TypingPause
{
    private long last=-100000,active=-100000;
    public void Press(long now){
        if(now-last<=850||now-active<3000)active=now;
        last=now;
    }
    public long Age(long now)=>now-active;
}
