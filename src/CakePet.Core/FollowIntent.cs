namespace CakePet.Core;

// A decision is made once per host sample. A resting pet remembers a fixed cursor
// location, so sub-pixel jitter is ignored but a slow, deliberate move still adds up.
public enum FollowDecision { Free, Wait, Track }
public sealed class FollowIntent
{
    private long since=-1,hover=-1,rest=-1,releaseUntil;
    private Point? parkedAt,waitForMove;
    private bool dropped;
    public void Reset()
    {
        since=hover=rest=-1;releaseUntil=0;parkedAt=waitForMove=null;dropped=false;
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
            if((cursor-previous).Length<.35*size)return FollowDecision.Free;
            waitForMove=null;
        }
        if(hit){
            if(hover<0)hover=now;
            since=rest=-1;parkedAt=null;
            if(now-hover<(through?850:2500))return FollowDecision.Wait;
            return FollowDecision.Track;
        }
        hover=-1;
        if(walking){rest=since=-1;parkedAt=null;return FollowDecision.Track;}
        if(parked){
            if(rest<0){rest=now;parkedAt=cursor;}
            var stable=parkedAt.HasValue&&(cursor-parkedAt.Value).Length<.35*size;
            if(distance>=.62*size&&(stable||distance<=(options.MouseDistance+.24)*size)){
                since=-1;
                if(!stable){parkedAt=cursor;rest=now;}
                if(options.FollowMode!="focus"&&now-rest>=(options.FollowMode=="free"?1800:5000)){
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
