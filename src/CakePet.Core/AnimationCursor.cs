namespace CakePet.Core;

// Pure playback cursor: no role state, UI, or physics dependencies.
public sealed class AnimationCursor
{
    private readonly RolePackage package;
    private readonly Random random;
    private long frameElapsed, modeElapsed, target;
    private int delay;
    public string StartMode {get;}
    public ConsumedFood? Meal {get;init;}
    public long FrameElapsed=>frameElapsed;
    public int FrameDuration=>delay;
    public long ModeElapsed=>modeElapsed;
    public long? TargetDuration=>Mode.Loop==LoopKind.Timed?target:null;
    public IReadOnlyList<string> Chain
    {
        get
        {
            var result=new List<string>();var seen=new HashSet<string>();string? id=StartMode;
            while(id!=null&&package.Modes.TryGetValue(id,out var m))
            {if(!seen.Add(id)){result.Add(id+" ↻");break;}result.Add(id+(m.Loop==LoopKind.Infinite?" ◎":""));if(m.Loop==LoopKind.Infinite)break;id=m.Next;}
            return result;
        }
    }
    public Mode Mode { get; private set; }
    public int FrameIndex { get; private set; }
    public Frame Current => Mode.Frames[FrameIndex];
    public bool Ended { get; private set; }
    public event Action<Frame>? FrameEntered;
    public event Action<long>? TimeAdvanced;
    // A tick can span more than one key. Charge each key its own elapsed fraction
    // before changing Current, including the last frame of a clip.
    public event Action<Frame,double>? MotionAdvanced;
    public event Action<string>? ModeEntered;
    public AnimationCursor(RolePackage package,string id,Random random)
    {
        this.package=package; this.random=random; StartMode=id; Mode=package.Modes[id]; Reset();
    }
    // Only retime a stock timed clip selected by ambient playback. Authored
    // chains, explicit reactions and non-default duration ranges are untouched.
    internal void SetIdleTarget(int holdMs)
    {
        if(Mode.Loop!=LoopKind.Timed||Mode.Next!=null)return;
        if(holdMs>0 && ((Mode.Id is "静坐" or "探头")&&Mode.Duration==new Interval(3000,25000)
            ||Mode.Id=="趴着"&&Mode.Duration==new Interval(1000,4000)))target=holdMs;
        if(Mode.Id=="走路"&&Mode.Duration==new Interval(1000,10000))target=Math.Min(target,4000);
    }
    private void Reset()
    {
        FrameIndex=0;frameElapsed=modeElapsed=0;Ended=false;
        delay=Current.Delay.Sample(random);target=Mode.Duration?.Sample(random)??long.MaxValue;
    }
    private void NextMode()
    {
        if(Mode.Loop!=LoopKind.Infinite&&Mode.Next is string next&&package.Modes.TryGetValue(next,out var m))
        {
            Mode=m;Reset();ModeEntered?.Invoke(m.Id);FrameEntered?.Invoke(Current);
        }
        else Ended=true;
    }
    // Return unused time so the role controller can select the next function pool.
    public long Advance(long milliseconds)
    {
        if(milliseconds<0) throw new ArgumentOutOfRangeException(nameof(milliseconds));
        while(milliseconds>0&&!Ended)
        {
            long span=Math.Min(milliseconds,delay-frameElapsed);
            if(Mode.Loop==LoopKind.Timed&&!Mode.FinishCycle) span=Math.Min(span,Math.Max(0,target-modeElapsed));
            milliseconds-=span;frameElapsed+=span;modeElapsed+=span;
            if(span>0){
                if(!Current.InstantMove&&(Current.Dx!=0||Current.Dy!=0))
                    MotionAdvanced?.Invoke(Current,span/(double)delay);
                TimeAdvanced?.Invoke(span);
            }
            if(Mode.Loop==LoopKind.Timed&&!Mode.FinishCycle&&modeElapsed>=target){NextMode();continue;}
            if(frameElapsed<delay) continue;
            if(FrameIndex+1<Mode.Frames.Count) FrameIndex++;
            else if(Mode.Loop==LoopKind.Infinite||(Mode.Loop==LoopKind.Timed&&modeElapsed<target)) FrameIndex=0;
            else {NextMode();continue;}
            frameElapsed=0;delay=Current.Delay.Sample(random);FrameEntered?.Invoke(Current);
        }
        return milliseconds;
    }
}
