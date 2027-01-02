namespace CakePet.Core;

// Use the painted message bounds, independent of the pet's allowed movement area.
public static class ThoughtPlacement
{
    public static Point Beside(Bounds body,Bounds screen,double width,double height,double gap,Edge edge)
    {
        if(edge is not (Edge.Left or Edge.Right))return Follow(body,screen,width,height,gap);
        double right=body.Right+gap,left=body.Left-gap-width;
        double x=edge==Edge.Left?right:left;
        if(x<screen.Left||x+width>screen.Right)x=edge==Edge.Left?left:right;
        return new(Math.Clamp(x,screen.Left,Math.Max(screen.Left,screen.Right-width)),
            Math.Clamp((body.Top+body.Bottom-height)/2,screen.Top,Math.Max(screen.Top,screen.Bottom-height)));
    }
    public static Point Follow(Bounds body,Bounds screen,double width,double height,double gap)
    {
        var left=(body.Left+body.Right-width)/2;
        var top=body.Bottom+gap;
        if(top+height>screen.Bottom)top=body.Top-gap-height;
        return new(Math.Clamp(left,screen.Left,Math.Max(screen.Left,screen.Right-width)),
            Math.Clamp(top,screen.Top,Math.Max(screen.Top,screen.Bottom-height)));
    }
}

// A single role timeline. Suppression only affects presentation, never its phase.
public sealed class ThinkingTimeline:IThinkingSource
{
    private readonly IReadOnlyDictionary<string,string> texts;
    private readonly Random random;
    private Thinking config=Thinking.Empty;
    private long elapsed,target;
    private bool first=true;
    public Interval RestDuration { get; set; }
    public string? CurrentId { get; private set; }
    public bool Suppressed { get; set; }
    private bool enabled=true;
    public bool Enabled
    {
        get=>enabled;
        set
        {
            if(enabled==value)return;
            enabled=value;CurrentId=null;Suppressed=true;elapsed=0;
            if(value){Rest();if(config.Policy=="hold")Choose();}
        }
    }
    public string? CurrentText=>Enabled&&CurrentId!=null?texts.GetValueOrDefault(CurrentId):null;
    public string? VisibleText => Suppressed?null:CurrentText;
    public event Action? NewText;
    public ThinkingTimeline(IReadOnlyDictionary<string,string> texts,Random? random=null,Interval? rest=null)
    {this.texts=texts;this.random=random??new Random();RestDuration=rest??new Interval(2000,15000);}
    private string[] Candidates()=>config.Pool.Keys.Where(x=>texts.TryGetValue(x,out var t)&&!string.IsNullOrWhiteSpace(t)).ToArray();
    private void Rest()
    {
        CurrentId=null;elapsed=0;target=Math.Max(1,RestDuration.Sample(random));
    }
    private void Show(string id)
    {
        CurrentId=id;elapsed=0;target=config.Pool[id].Sample(random);Suppressed=false;NewText?.Invoke();
    }
    private void Choose()
    {
        var options=Candidates();
        if(options.Length==0)Rest();else Show(options[random.Next(options.Length)]);
    }
    public void Apply(Thinking next)
    {
        config=next;if(!Enabled)return;var initial=first;first=false;
        if(config.Policy=="off")
        {if(CurrentId!=null)Rest();return;}
        if(config.Policy=="hold")
        {
            var options=Candidates();
            if(options.Length==0){config=config with {Policy="off"};if(CurrentId!=null)Rest();return;}
            var selected=options[random.Next(options.Length)];if(selected!=CurrentId)Show(selected);return;
        }
        if(CurrentId is string id)
        {
            if(!config.Pool.TryGetValue(id,out var interval)||!texts.ContainsKey(id))Rest();
            else if(target<interval.Min||target>interval.Max)target=interval.Sample(random);
        }
        else if(initial&&Candidates().Length>0)Choose();
        Advance(0);
    }
    public void Advance(long ms)
    {
        if(ms<0)throw new ArgumentOutOfRangeException(nameof(ms));
        if(!Enabled||config.Policy=="off"||(config.Policy=="hold"&&CurrentId!=null))return;
        while(true)
        {
            var remaining=Math.Max(0,target-elapsed);
            if(ms<remaining){elapsed+=ms;return;}
            ms-=remaining;
            if(CurrentId==null)Choose();else Rest();
            if(ms==0&&target>0)return;
        }
    }
}

public enum ThinkingDisplayPolicy { None, Latest, Overlap }

public sealed class ThinkingCoordinator
{
    private readonly Dictionary<IThinkingSource,Action> sources=new();
    private readonly Dictionary<IThinkingSource,long> order=new();
    private readonly Dictionary<IThinkingSource,Func<(ThinkingLocation,Guid)>> areas=new();
    private long sequence;
    public void Reconcile()
    {
        if(policy!=ThinkingDisplayPolicy.Latest)return;
        var used=new HashSet<(ThinkingLocation,Guid)>();
        foreach(var source in sources.Keys.Where(x=>x.CurrentText!=null&&!x.Suppressed).OrderByDescending(Order))
            if(!used.Add(areas[source]()))source.Suppressed=true;
    }
    private ThinkingDisplayPolicy policy=ThinkingDisplayPolicy.Overlap;
    public ThinkingDisplayPolicy Policy
    {
        get=>policy;
        set
        {
            if(policy==value)return;
            policy=value;
            if(value==ThinkingDisplayPolicy.None)
                foreach(var source in sources.Keys)source.Suppressed=true;
            else if(value==ThinkingDisplayPolicy.Latest)
            {
                Reconcile();
            }
        }
    }
    public long Order(IThinkingSource source)=>order.GetValueOrDefault(source);
    public void Add(IThinkingSource source,Guid group=default,Func<ThinkingLocation>? location=null)
    {
        if(sources.ContainsKey(source))return;
        areas[source]=()=>{
            var where=location?.Invoke()??ThinkingLocation.PrimaryBottom;
            return (where,where==ThinkingLocation.BelowPet?group:Guid.Empty);
        };
        Action callback=()=>OnNewText(source);sources.Add(source,callback);source.NewText+=callback;
        if(source.CurrentText!=null)OnNewText(source);
        else if(policy==ThinkingDisplayPolicy.None)source.Suppressed=true;
    }
    public void Remove(IThinkingSource source)
    {
        if(sources.Remove(source,out var callback))source.NewText-=callback;
        areas.Remove(source);order.Remove(source);source.Suppressed=false;
    }
    private void OnNewText(IThinkingSource source)
    {
        if(source.CurrentText==null)return;
        if(policy==ThinkingDisplayPolicy.None){source.Suppressed=true;return;}
        order[source]=++sequence;source.Suppressed=false;
        if(policy==ThinkingDisplayPolicy.Latest)foreach(var other in sources.Keys)if(other!=source&&areas[other]()==areas[source]())other.Suppressed=true;
    }
}
