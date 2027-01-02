using System.Text.Json;
using static CakePet.Core.FunctionProgram;
namespace CakePet.Core;

public enum PhysicalState { Free, Dragging, Throwing, Climbing, Flying }
public sealed class RoleRuntime
{
    private readonly Random random;
    public RolePackage Package { get; }
    public FunctionRuntime? Functions {get;}
    public Func<string,object?>? SystemValue {get;set;}
    public Func<JsonElement,bool>? PlatformAction {get;set;}
    private Thinking? authoredThinking;
    private long thinkingDispatch=-1;
    private bool stateAnimationOwned;
    private double relativeVx;
    private bool initialized;
    private long functionScan;
    private long animationDispatch=-1;
    private readonly IdleRhythm rhythm=new();
    private bool ambient;
    // The source frame of a procedural nap is an awake sitting key. Sleep belongs to the runtime.
    public bool Resting=>ambient&&rhythm.Resting;
    private bool eventReaction;
    public bool PresentationProtected=>eventReaction&&!Animation.Ended;
    public bool StateAnimationActive=>stateAnimationOwned&&!PresentationProtected;
    private readonly Queue<(string Id,string Mode,ConsumedFood? Meal)> pendingAnimations=new();
    public IEnumerable<string> QueuedModes=>pendingAnimations.Select(item=>item.Mode);
    private static ConsumedFood? MealFor(object? food)=>(Identity(food) as FoodInstance)?.Snapshot;
    public bool UsesFallback {get;private set;}
    public ThinkingTimeline Thoughts { get; }
    public AnimationCursor Animation { get; private set; } = null!;
    public string FunctionPath { get; private set; } = "";
    public string? StateFunction { get; private set; }
    public PhysicalState Physics { get; private set; }
    public bool Snapped { get; private set; }
    public bool StaticStandby { get; private set; }
    public event Action<Frame>? FrameEntered;
    internal event Action<Frame,double>? MotionAdvanced;
    public event Action? ContextChanged;
    // Called only at a natural function-chain boundary, never on reset or state entry.
    public Func<bool>? ChooseAutomaticFunction { get; set; }
    public RoleRuntime(RolePackage package,Random? random=null)
    {
        Package=package;this.random=random??new Random();
        Thoughts=new ThinkingTimeline(package.Texts,new Random(this.random.Next()));
        if(package.Authored!=null){Functions=new FunctionRuntime(package.Authored,this.random){ReadSystem=ReadSystem,ExecuteAction=ExecuteAuthored,StatePresentationSelected=CompleteStatePresentation};Fallback();}
        else Resume();
    }
    public object? ReadDebugValue(string key)=>ReadSystem(key);
    private object? ReadSystem(string key)=>key switch{
        "self.snapped"=>Snapped,"self.dragging"=>Physics==PhysicalState.Dragging,"self.throwing"=>Physics==PhysicalState.Throwing,
        "self.flying"=>Physics==PhysicalState.Flying,"self.climbing"=>Physics==PhysicalState.Climbing,
        "self.foodLureActive"=>SystemValue?.Invoke(key)??(StateFunction is "feed/lure" or "snap/feed/lure"),"self.forageTravelActive"=>SystemValue?.Invoke(key)??(StateFunction==PetEngine.ForagePath),
        "self.config.moveEnabled"=>!StaticStandby,"self.relativeVx"=>relativeVx,
        "self.timeMinute"=>DateTime.Now.Hour*60d+DateTime.Now.Minute,"self.weekday"=>(double)(((int)DateTime.Now.DayOfWeek+6)%7+1),"self.date"=>DateTime.Now.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),"self.animation"=>Animation?.Mode.Id,_=>SystemValue?.Invoke(key)};
    internal RoleSettings AppliedSettings {get;private set;}=new();
    public void Configure(RoleSettings settings)
    {
        AppliedSettings=settings;
        if(Functions==null)return;
        if(Functions.Configure(settings)){
            pendingAnimations.Clear();rhythm.Reset();ambient=false;authoredThinking=null;
            if(initialized){
                Functions.Dispatch("role.initialized");
                if(Physics==PhysicalState.Free)eventReaction=false;
            }
        }
        if(initialized)RefreshFunctions(true);
    }
    public void Initialize()
    {
        if(initialized||Functions==null)return;initialized=true;
        Functions.Dispatch("role.instanceCreated");Functions.Dispatch("role.initialized");RefreshFunctions(true);
    }
    internal Action<string>? Observed;
    public void Dispatch(string evt,IReadOnlyDictionary<string,object?>? data=null)
    {
        if(!initialized)return;
        Functions?.Dispatch(evt,data);
        if(evt is "input.dragStart" or "physics.rollEntered" or "food.consumed" or "physics.throwEnded" or "physics.leapLanded" or "input.tap")Observed?.Invoke(evt);
    }
    public void CompleteClicks(int count)
    {
        if(!initialized||Functions==null||count<1)return;
        if(Package.Version!=RolePackage.ContractVersion){
            if(count==1)Dispatch("input.tap");
            Dispatch("input.clicks",new Dictionary<string,object?>{{"count",(double)count}});
            return;
        }
        if(Functions.NeedsClickCount){
            Dispatch("input.clicks",new Dictionary<string,object?>{{"count",(double)count}});
            if(Functions.CountedGestureSelected)return;
        }
        // Unclaimed sequences (including continuous pats) still belong to tap bindings.
        for(int i=0;i<count;i++)Dispatch("input.tap");
    }
    public void RefreshFunctions(bool force=false){if(initialized)Functions?.Dispatch(refresh:force);}
    public void AdvanceFunctions(long milliseconds){if(!initialized||Functions==null)return;Functions.Advance(milliseconds);functionScan+=milliseconds;if(functionScan>=50){functionScan%=50;RefreshFunctions();}}
    public bool PlayExternal(IEnumerable<string> modes){var valid=modes.Where(Package.IsPlayable).Distinct().ToArray();if(valid.Length==0)return false;pendingAnimations.Clear();eventReaction=true;return Play("external",valid[random.Next(valid.Length)]);}
    private void CompleteStatePresentation(bool animation,bool thinking)
    {
        if(animation)stateAnimationOwned=true;
        else if(stateAnimationOwned&&!PresentationProtected){stateAnimationOwned=false;pendingAnimations.Clear();Fallback();}
        if(!thinking&&!PresentationProtected&&authoredThinking!=null){authoredThinking=null;PublishContext();}
    }
    private bool ExecuteAuthored(string id,JsonElement action,bool refresh)
    {
        switch(Text(Field(action,"type")))
        {
            case "animation.set":
                var candidates=Items(Field(action,"modes")).Select(Text).Where(Package.IsPlayable).Distinct().ToArray();
                if(candidates.Length==0)return false;
                var explicitEvent=Functions!.IsEventDispatch;
                if(Functions.CurrentEvent=="menu.actionSelected"&&Functions.EventValue("mode") is string chosen&&candidates.Contains(chosen))candidates=new[]{chosen};
                var interrupt=Field(action,"interrupt").ValueKind==JsonValueKind.True;
                if(!explicitEvent&&PresentationProtected)return false;
                // Keep counting burst input without rewinding the same reaction.
                // Additional animation actions in a single dispatch still queue.
                if(explicitEvent&&PresentationProtected&&FunctionPath==id&&animationDispatch!=Functions.DispatchSerial&&
                    candidates.Length==1&&candidates[0]==Animation.Mode.Id&&
                    Package.Authored!.Functions.TryGetValue(id,out var binding)&&Field(binding,"keepCurrentReaction").ValueKind==JsonValueKind.True)
                    return true;
                var idleKey=Text(Field(Package.Authored!.Functions.GetValueOrDefault(id),"idleVariable"));
                if(idleKey.Length==0&&Package.Version!=RolePackage.ContractVersion&&id=="f001")idleKey="mood";
                if(idleKey.Length>0&&!explicitEvent&&
                    Package.Authored!.Variables.TryGetValue(idleKey,out var config)&&Field(config,"idleRhythm").ValueKind==JsonValueKind.Object&&
                    IdleRhythm.Eligible(candidates,Field(config,"idleRhythm"))&&
                    animationDispatch!=Functions.DispatchSerial)
                {
                    bool wall=Physics==PhysicalState.Climbing&&ReadSystem("self.onFloor") is not true;
                    if(ambient&&!Animation.Ended&&rhythm.Same(candidates,wall))return true;
                    TryNumber(Functions.Values.GetValueOrDefault(idleKey),out var value);
                    bool Supplemental(string m)=>Package.IsPlayable(m)&&Package.Modes[m].Loop!=LoopKind.Infinite&&Package.Modes[m].Next==null;
                    var pick=rhythm.Choose(candidates,config,value,wall,Supplemental,random,Functions.Parameter);
                    animationDispatch=Functions.DispatchSerial;pendingAnimations.Clear();eventReaction=false;stateAnimationOwned=true;
                    Play(id,pick.Mode,idle:true);
                    Animation.SetIdleTarget(pick.HoldMs);
                    return true;
                }
                if(!explicitEvent&&!refresh&&FunctionPath==id&&!Animation.Ended&&candidates.Contains(Animation.Mode.Id))return true;
                if(Field(action,"avoidCurrent").ValueKind==JsonValueKind.True&&candidates.Length>1)candidates=candidates.Where(x=>x!=Animation.Mode.Id).ToArray();
                // The package owns weights (repeated entries) and thresholds.
                // Keep locomotion, edge poses and authored one-shots independent.
                if(idleKey.Length>0&&!explicitEvent&&!Snapped&&candidates.Contains("静坐")&&
                    Package.Authored!.Variables.TryGetValue(idleKey,out var definition)&&
                    TryNumber(Functions.Values.GetValueOrDefault(idleKey),out var mood))
                    foreach(var band in Items(Field(definition,"idlePools")))
                    {
                        if(Field(band,"from") is not {ValueKind:JsonValueKind.Number} min||
                           Field(band,"to") is not {ValueKind:JsonValueKind.Number} max||
                           mood<min.GetDouble()||mood>max.GetDouble())continue;
                        var pool=Items(Field(band,"modes")).Select(Text).Where(Package.IsPlayable).ToArray();
                        if(pool.Length>0&&random.NextDouble()<.55)candidates=pool;
                        break;
                    }
                var mode=candidates[random.Next(candidates.Length)];
                var meal=Functions.CurrentEvent is "food.consumed" or "food.eaten"
                    ?MealFor(Functions.EventValue("food")):null;
                // food.eaten runs as a separate dispatch after the eater's own
                // function. Append same-meal actions, never overwrite its bite.
                if(animationDispatch==Functions.DispatchSerial ||
                    (Functions.CurrentEvent=="food.eaten" && meal is {} eaten &&
                     Animation.Meal?.Id==eaten.Id && PresentationProtected))
                {
                    pendingAnimations.Enqueue((id,mode,meal));
                    return true;
                }
                animationDispatch=Functions.DispatchSerial;pendingAnimations.Clear();eventReaction=explicitEvent;stateAnimationOwned=!explicitEvent;
                return Play(id,mode,meal:meal);
            case "thinking.set":
                var next=RolePackage.ReadThinking(action,new List<string>(),"cycle")??Thinking.Empty;
                if(thinkingDispatch==Functions!.DispatchSerial&&authoredThinking is {} previous&&next.Policy!="off")
                {
                    var pool=previous.Pool.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
                    foreach(var p in next.Pool)pool[p.Key]=p.Value;
                    next=new Thinking(previous.Policy=="off"?next.Policy:previous.Policy,pool);
                }
                thinkingDispatch=Functions!.DispatchSerial;authoredThinking=next;PublishContext();return true;
            default:return PlatformAction?.Invoke(action)==true;
        }
    }
    private void Fallback()
    {
        var mode=Animation?.Mode.Id;
        if(mode==null||!Package.IsPlayable(mode))mode=Package.Candidates("standby/static_pool").Concat(Package.Candidates("standby/pool")).Concat(Package.PlayableModes).FirstOrDefault();
        if(mode==null)throw new InvalidOperationException("素材包没有可播放动画。");
        Play("",mode,true);
    }
    private void PublishContext(){Thoughts.Apply(CurrentThinking);ContextChanged?.Invoke();}
    private bool Select(string path,string? exclude=null,ConsumedFood? meal=null)
    {
        var candidates=Package.Candidates(path);
        if(candidates.Count==0)return false;
        var alternatives=exclude==null?candidates:candidates.Where(x=>x!=exclude).ToArray();
        if(alternatives.Count==0)alternatives=candidates;
        return Play(path,alternatives[random.Next(alternatives.Count)],meal:meal);
    }
    private bool Play(string path,string mode,bool fallback=false,ConsumedFood? meal=null,bool idle=false)
    {
        ambient=idle;
        if(!idle)rhythm.Interrupt();
        UsesFallback=fallback;FunctionPath=path;
        Animation=new AnimationCursor(Package,mode,random){Meal=meal};
        Animation.FrameEntered+=f=>FrameEntered?.Invoke(f);
        Animation.ModeEntered+=_=>PublishContext();
        Animation.MotionAdvanced+=(f,part)=>MotionAdvanced?.Invoke(f,part);
        Animation.TimeAdvanced+=Thoughts.Advance;
        if(idle)Animation.TimeAdvanced+=rhythm.Advance;
        PublishContext();FrameEntered?.Invoke(Animation.Current);
        return true;
    }
    private void Resume(bool natural=false)
    {
        if(Functions!=null){if(natural&&pendingAnimations.TryDequeue(out var pending)){Play(pending.Id,pending.Mode,meal:pending.Meal);return;}if(natural)eventReaction=false;RefreshFunctions(natural);if(Animation.Ended)Fallback();return;}
        if(StateFunction is string state&&Select(state))return;
        if(Snapped&&Select("snap/pool"))return;
        if(natural&&StateFunction==null&&ChooseAutomaticFunction?.Invoke()==true)return;
        var exclude=natural?Animation.Mode.Id:null;
        if(StaticStandby&&Select("standby/static_pool",exclude))return;
        if(!Select("standby/pool",exclude))Fallback();
    }
    public void SetStaticStandby(bool enabled,bool allowFallback=false)
    {
        if(StaticStandby==enabled)return;
        StaticStandby=enabled;
        if(Physics==PhysicalState.Free&&!Snapped&&StateFunction==null)Resume();
    }
    public void SetClimbing(bool active)
    {
        if(!Snapped&&Physics is PhysicalState.Free or PhysicalState.Climbing)
            Physics=active?PhysicalState.Climbing:PhysicalState.Free;
    }
    public void ResetToStandby(){Snapped=false;Physics=PhysicalState.Free;StateFunction=null;Resume();Dispatch("role.reset");}
    public void SetEnvironment(bool snapped,PhysicalState state,string? stateFunction=null)
    {
        if(snapped&&state!=PhysicalState.Free)throw new ArgumentException("Snapped environment cannot be dragged or in flight.");
        var enteringSnap=snapped&&!Snapped;var exitingSnap=!snapped&&Snapped;var previous=Physics;
        stateFunction??=state switch {
            PhysicalState.Dragging when !StaticStandby=>"touch/lift_up/slow",
            PhysicalState.Throwing when !StaticStandby=>"touch/roll",
            PhysicalState.Flying=>"climb/leap/leap",
            _=>snapped?"snap/pool":null};
        if(Snapped==snapped&&Physics==state&&StateFunction==stateFunction)return;
        Snapped=snapped;Physics=state;StateFunction=stateFunction;
        if(previous!=state||enteringSnap||exitingSnap){eventReaction=false;pendingAnimations.Clear();}
        if(Functions!=null){RefreshFunctions();if(enteringSnap)Dispatch("physics.snapEntered");if(exitingSnap)Dispatch("physics.snapExited");if(previous!=state){if(state==PhysicalState.Dragging)Dispatch("input.dragStart");if(state==PhysicalState.Throwing)Dispatch("physics.rollEntered");if(state==PhysicalState.Flying)Dispatch("physics.leapStarted");}return;}
        if(enteringSnap&&Select("snap/snap_head"))return;
        Resume();
    }
    public void UpdateDragCondition(double vx,double width)
    {
        if(Physics!=PhysicalState.Dragging||StaticStandby)return;
        relativeVx=width>0?vx/width:0;if(Functions!=null){RefreshFunctions();return;}
        var condition=vx<=-width*3.5?"left_fast":vx<=-width*1.5?"left_medium":vx>=width*3.5?"right_fast":vx>=width*1.5?"right_medium":"slow";
        var path="touch/lift_up/"+condition;
        if(StateFunction==path)return;
        StateFunction=path;Resume();
    }
    public bool CanTrigger(string path)
    {
        if(Physics!=PhysicalState.Free&&Physics!=PhysicalState.Climbing)return false;
        if(path.StartsWith("snap/",StringComparison.Ordinal)&&!Snapped)return false;
        if(!path.StartsWith("snap/",StringComparison.Ordinal)&&Snapped&&!path.StartsWith("menu/",StringComparison.Ordinal))return false;
        return true;
    }
    public bool EnterSustained(string path,bool requireAnimation=true)
    {
        if(!CanTrigger(path)||(Functions==null&&requireAnimation&&Package.Candidates(path).Count==0))return false;
        if(StateFunction==path)return true;
        StateFunction=path;if(Functions!=null)RefreshFunctions();else if(!Select(path))Resume();return true;
    }
    public void EndSustained(bool resume=true)
    {
        var old=StateFunction;StateFunction=Snapped?"snap/pool":null;
        if(resume&&old!=null&&(Functions!=null||FunctionPath==old))Resume();
    }
    public bool EndSustainedWithEvent(string path,IReadOnlyDictionary<string,object?>? data=null)
    {
        var old=StateFunction;EndSustained(false);
        if(Functions!=null){RefreshFunctions();return Trigger(path,data);}
        if(CanTrigger(path)&&Select(path,meal:MealFor(data?.GetValueOrDefault("food"))))return true;
        if(old!=null&&FunctionPath==old)Resume();return false;
    }
    public bool IsNaturalStandby=>Functions!=null?StateFunction==null&&Physics is PhysicalState.Free or PhysicalState.Climbing:FunctionPath.StartsWith("standby/",StringComparison.Ordinal);
    public bool Trigger(string path,IReadOnlyDictionary<string,object?>? data=null)
    {
        if(!CanTrigger(path))return false;
        if(Functions==null)return Select(path,meal:MealFor(data?.GetValueOrDefault("food")));
        if(path.EndsWith("/pat_head")&&Package.Authored is {} bindings)
            Dispatch(bindings.PatEvent,bindings.PatEvent=="input.tap"?null:new Dictionary<string,object?>{{"count",(double)bindings.PatClicks}});
        else if(path.EndsWith("/eat"))Dispatch("food.consumed",data);
        else if(path.EndsWith("/lure_fail"))Dispatch("food.lureLost",data);
        else return false;
        return true;
    }
    public bool TriggerMode(string path,string mode)
    {
        if(!CanTrigger(path)||!Package.Candidates(path).Contains(mode))return false;
        if(Functions!=null){Functions.Dispatch("menu.actionSelected",new Dictionary<string,object?>{{"mode",mode}});return true;}
        return Play(path,mode);
    }
    public bool PhysicalEvent(string path)=>Functions==null?Select(path):false;
    public void CompletePhysicalMotion(string landing="touch/jump_down",PhysicalState nextState=PhysicalState.Free)
    {
        if(nextState is not (PhysicalState.Free or PhysicalState.Climbing))throw new ArgumentException("Invalid landing state.");
        Physics=nextState;Snapped=false;StateFunction=null;
        if(Functions!=null){RefreshFunctions();Dispatch(landing=="climb/leap/landing"?"physics.leapLanded":"physics.throwEnded");return;}
        if(!Select(landing))Resume();
    }
    public Thinking CurrentThinking=>Functions!=null?authoredThinking??Package.ResolveThinking(Animation.Mode.Id,FunctionPath):Package.ResolveThinking(Animation.Mode.Id,FunctionPath);
    public void Advance(long milliseconds)
    {
        if(milliseconds<0)throw new ArgumentOutOfRangeException(nameof(milliseconds));
        while(milliseconds>0)
        {
            milliseconds=Animation.Advance(milliseconds);
            if(!Animation.Ended)return;
            Resume(natural:true);
        }
    }
}
