using System.Text.Json;
using static CakePet.Core.FunctionProgram;
namespace CakePet.Core;

public readonly record struct FoodExtent(double Width,double Height);

// Value snapshot only. Animation queues must not retain the food window or its owner.
public readonly record struct ConsumedFood(Guid Id,string? Art)
{
    public FoodPicture? Picture {get;init;}
}

public sealed class FoodInstance
{
    internal FoodInstance(PetEngine owner,AnimationCursor animation,Point center,FoodExtent extent,long? lifetime,string? artOverride)
    {
        Owner=owner;Animation=animation;Center=center;Extent=extent;RemainingMs=lifetime;
        var pack=owner.Role.Package;
        var frame=animation.Current;
        if(pack.CatAt(frame) is {} pose&&pose.Has("food"))
        {
            ArtOverride=artOverride;
            Art=artOverride??CatTemplates.Food(pose.FrameLook.ValueKind==JsonValueKind.Object?pose.FrameLook:pack.Appearance);
        }
        else if(frame.Resource=="支鱼/fish-1.png"&&pack.Id=="baiasu")Art="白酥";
    }
    public string? ArtOverride {get;}
    public string? Art {get;}
    internal ConsumedFood Snapshot=>new(Id,Art){Picture=Owner.Role.Package.Picture(Art)};
    public Guid Id { get; }=Guid.NewGuid();
    public PetEngine Owner { get; }
    public AnimationCursor Animation { get; }
    public Point Center { get; internal set; }
    public FoodExtent Extent { get; }
    public double Width=>Extent.Width;
    public double Height=>Extent.Height;
    public double Size=>Math.Max(Width,Height);
    public string StartMode { get; internal set; }="";
    public string Name {get;internal set;}="";
    internal string? DefinitionId {get;set;}
    internal FunctionRuntime? Functions {get;set;}
    public double Opacity {get;set;}=.7;
    public bool Held { get; internal set; }
    public long? RemainingMs { get; internal set; }
}

// One world owns food lifetime and cross-role interactions. Each food has its own cursor.
public sealed partial class FoodWorld
{
    private readonly Random random;
    private readonly List<PetEngine> pets=new();
    private readonly record struct ProximityRange(string Unit,double Distance);
    private readonly HashSet<(PetEngine Self,PetEngine Other,ProximityRange Range)> nearby=new();
    private readonly Dictionary<PetEngine,ProximityRange[]> proximityRanges=new();
    private readonly Dictionary<PetEngine,double[]> unreachableThresholds=new();
    private readonly Dictionary<PetEngine,(FoodInstance Target,Point Position,double Seconds,HashSet<double> Emitted)> unreachable=new();
    private readonly Dictionary<(PetEngine Pet,FoodInstance Food),Point> ignored=new();
    private static IEnumerable<JsonElement> Walk(JsonElement node,int depth=0)
    {
        if(depth>64)yield break;
        if(node.ValueKind==JsonValueKind.Object)
        {
            yield return node;
            foreach(var p in node.EnumerateObject())foreach(var x in Walk(p.Value,depth+1))yield return x;
        }
        else if(node.ValueKind==JsonValueKind.Array)foreach(var p in node.EnumerateArray())foreach(var x in Walk(p,depth+1))yield return x;
    }
    private static IEnumerable<JsonElement> AuthoredNodes(PetEngine pet)
    {
        var program=pet.Role.Package.Authored;
        if(program==null)return Array.Empty<JsonElement>();
        var seen=new HashSet<string>(StringComparer.Ordinal);
        IEnumerable<JsonElement> Visit(JsonElement root,int depth=0)
        {
            foreach(var node in Walk(root))
            {
                yield return node;
                var id=Text(Field(node,"compound"));
                if(depth<48&&program.Compounds.TryGetValue(id,out var compound)&&seen.Add(id))
                    foreach(var child in Visit(compound,depth+1))yield return child;
            }
        }
        return program.Functions.Values.Where(program.Enabled).Concat(program.Rules.Values).SelectMany(n=>Visit(n));
    }
    private static double Gap(PetEngine a,Point center,double width,double height)
    {
        var dx=Math.Max(0,Math.Abs(a.Center.X-center.X)-(a.DisplaySize+width)/2);
        var dy=Math.Max(0,Math.Abs(a.Center.Y-center.Y)-(a.DisplaySize+height)/2);
        return Math.Sqrt(dx*dx+dy*dy);
    }
    private static Dictionary<string,object?> RoleFacts(PetEngine a,PetEngine b)
    {
        var px=Gap(a,b.Center,b.DisplaySize,b.DisplaySize);
        return new(){["object"]=b,["source"]="role",["animation"]=b.Role.Animation.Mode.Id,["function"]=b.Role.FunctionPath,["name"]=b.InstanceName,["packName"]=b.Role.Package.Name,["distance"]=px/Math.Max(1,a.DisplaySize),["distancePx"]=px,["scale"]=b.DisplaySize/b.Role.Package.AnchorRes,["viewWidth"]=b.DisplaySize,["viewHeight"]=b.DisplaySize,["x"]=b.Center.X,["y"]=b.Center.Y,["relativeX"]=b.Center.X-a.Center.X,["relativeY"]=b.Center.Y-a.Center.Y,["snapped"]=b.Role.Snapped,["dragging"]=b.Body.State==PhysicalState.Dragging,["throwing"]=b.Body.State==PhysicalState.Throwing,["flying"]=b.Body.State==PhysicalState.Flying,["climbing"]=b.Body.State==PhysicalState.Climbing,["vx"]=b.Body.Velocity.X,["vy"]=b.Body.Velocity.Y,["facing"]=b.Facing<0?"left":"right",["inActivityRange"]=a.Space!=null?a.InActivitySpace(b.Center):b.Center.X>=a.Bounds.Left&&b.Center.X<=a.Bounds.Right+a.DisplaySize&&b.Center.Y>=a.Bounds.Top&&b.Center.Y<=a.Bounds.Bottom+a.DisplaySize};
    }
    private static Dictionary<string,object?> FoodFacts(PetEngine a,FoodInstance f)
    {
        var px=Gap(a,f.Center,f.Width,f.Height);
        return new(){["object"]=f,["source"]="food",["name"]=f.Name,
            ["art"]=f.Art,["definitionId"]=f.DefinitionId,["mode"]=f.StartMode,
            ["ownerName"]=f.Owner.InstanceName,["packName"]=f.Owner.Role.Package.Name,["owner"]=f.Owner,["x"]=f.Center.X,["y"]=f.Center.Y,["relativeX"]=f.Center.X-a.Center.X,["relativeY"]=f.Center.Y-a.Center.Y,["distance"]=px/Math.Max(1,a.DisplaySize),["distancePx"]=px,["routeDistance"]=a.ForageDistance(f.Center),["held"]=f.Held,["viewWidth"]=f.Width,["viewHeight"]=f.Height,["inActivityRange"]=InRange(a,f),["opacity"]=f.Opacity};
    }
    private static Dictionary<string,object?> RoleData(PetEngine a,PetEngine b)
    {
        var facts=RoleFacts(a,b);var result=new Dictionary<string,object?>{{"role",facts}};
        foreach(var p in facts)result["role."+p.Key]=p.Value;
        return result;
    }
    private static void EmitProximity(PetEngine a,PetEngine b,ProximityRange range,bool entering)
    {
        var data=RoleData(a,b);data["range"]=range.Distance;data["unit"]=range.Unit;
        a.Role.Dispatch(entering?"role.nearEntered":"role.nearLeft",data);
    }
    private long clockMs;
    private readonly HashSet<(PetEngine A,PetEngine B)> encounters=[];
    private readonly Dictionary<(PetEngine A,PetEngine B),long> pairReady=new();
    private readonly Dictionary<PetEngine,long> petReady=new();
    private static bool Greets(PetEngine p)=>p.Role.Package.Authored is {} program&&
        program.Functions.Any(pair=>Field(pair.Value,"pairGreeting").ValueKind==JsonValueKind.True&&
            p.Role.Functions!.Allows(pair.Key)&&program.Enabled(pair.Value)&&
            Nodes(Field(pair.Value,"actions")).Any(n=>Text(Field(n,"type"))=="animation.set"&&Items(Field(n,"modes")).Select(Text).Any(p.Role.Package.IsPlayable)));
    // Only direct events are observable. Reactions are never broadcast as new input.
    private bool observing;
    private int observerOffset;
    // Computed once per pet. Only skip a dispatch if every declared observer has a
    // numeric upper bound. Compound conditions and dynamic bounds still run normally.
    private readonly Dictionary<PetEngine,double> observeRange=new();
    private void Observe(PetEngine source,string action)
    {
        if(observing||pets.Count<2)return;
        observing=true;
        try{
            var candidates=pets.ToArray();
            observerOffset=(observerOffset+1)%candidates.Length;
            int start=observerOffset,responded=0;
            for(int i=0;i<candidates.Length;i++){
                var other=candidates[(start+i)%candidates.Length];
                if(other==source||other.PlacementRest>0||!other.CanInteract||other.Foraging||other.FollowingMouse||other.IsLuring||
                    other.Role.PresentationProtected||other.Role.ReadDebugValue("self.targetMoving") is true||
                    other.Role.Package.CatAt(other.Role.Animation.Current)?.Asleep==true||
                    clockMs<petReady.GetValueOrDefault(other)||other.Role.Functions==null)continue;
                if(!observeRange.TryGetValue(other,out var range)||
                    Gap(other,source.Center,source.DisplaySize,source.DisplaySize)>range*Math.Max(1,other.DisplaySize))continue;
                var data=RoleData(other,source);
                data["action"]=action;
                other.Role.Dispatch("role.observed",data);
                if(other.Role.PresentationProtected||other.Role.ReadDebugValue("self.targetMoving") is true){
                    petReady[other]=clockMs+5000;
                    if(++responded>=2)break;
                }
            }
        }finally{observing=false;}
    }
    private void Greet(PetEngine a,PetEngine b)
    {
        var pair=(a,b);
        double gap=Gap(a,b.Center,b.DisplaySize,b.DisplaySize)/Math.Max(1,Math.Min(a.DisplaySize,b.DisplaySize));
        if(gap>1.25){encounters.Remove(pair);return;}
        if(gap>1||!encounters.Add(pair)||clockMs<pairReady.GetValueOrDefault(pair))return;
        bool first=Greets(a),second=Greets(b);
        bool Ready(PetEngine p)=>p.PlacementRest==0&&p.CanInteract&&!p.Role.PresentationProtected&&!p.Foraging&&!p.IsLuring&&
            !p.FollowingMouse&&p.Role.ReadDebugValue("self.targetMoving") is not true&&
            p.Role.Package.CatAt(p.Role.Animation.Current)?.Asleep!=true&&clockMs>=petReady.GetValueOrDefault(p);
        if(!first&&!second||first&&!Ready(a)||second&&!Ready(b))return;
        // The first eligible encounter introduces the interaction. Subsequent
        // greetings retain both cooldowns and a chance to pass quietly.
        if(pairReady.ContainsKey(pair)&&random.NextDouble()>=.5)return;
        void Send(PetEngine self,PetEngine other)
        {
            var data=RoleData(self,other);
            data["range"]=1d;data["unit"]="rw";data["pairedGreeting"]=true;
            self.Role.Dispatch("role.nearEntered",data);
            petReady[self]=clockMs+5000;
        }
        pairReady[pair]=clockMs+60000;
        if(first)Send(a,b);
        if(second)Send(b,a);
    }
    private void UpdateNearby()
    {
        var live=pets.ToArray();
        for(int i=0;i<live.Length;i++)for(int j=i+1;j<live.Length;j++)Greet(live[i],live[j]);
        foreach(var a in live)foreach(var b in live)
        {
            if(a==b||!pets.Contains(a)||!pets.Contains(b))continue;
            foreach(var range in proximityRanges.GetValueOrDefault(a)??Array.Empty<ProximityRange>())
            {
                var pair=(a,b,range);var px=Gap(a,b.Center,b.DisplaySize,b.DisplaySize);
                var distance=range.Unit=="px"?px:px/Math.Max(1,a.DisplaySize);
                var was=nearby.Contains(pair);var inside=distance<=range.Distance+(was?(range.Unit=="px"?2:.08):0);
                if(was==inside)continue;
                if(inside)nearby.Add(pair);else nearby.Remove(pair);
                EmitProximity(a,b,range,inside);
            }
        }
    }
    private IEnumerable<IReadOnlyDictionary<string,object?>> Query(PetEngine pet,string source)=>source switch
    {
        "role"=>pets.Where(x=>x!=pet).Select(x=>(IReadOnlyDictionary<string,object?>)RoleFacts(pet,x)).ToArray(),
        "food"=>foods.Select(x=>(IReadOnlyDictionary<string,object?>)FoodFacts(pet,x)).ToArray(),
        _=>Array.Empty<IReadOnlyDictionary<string,object?>>()
    };
    private IReadOnlyDictionary<string,object?>? Live(PetEngine pet,object? raw)=>Identity(raw) switch
    {
        PetEngine target when pets.Contains(target)=>RoleFacts(pet,target),
        FoodInstance food when foods.Contains(food)=>FoodFacts(pet,food),
        _=>null
    };
    private void Configure(PetEngine pet)
    {
        var ranges=new HashSet<ProximityRange>();var thresholds=new HashSet<double>();
        foreach(var node in AuthoredNodes(pet))
        {
            if(Text(Field(node,"event"))=="role.observed"){
                var upper=double.PositiveInfinity;
                foreach(var filter in Items(Field(node,"filters"))){
                    var cmp=Items(Field(filter,"compare")).ToArray();
                    if(cmp.Length==3&&Text(cmp[0])=="[event.role.distance]"&&Text(cmp[1]) is "<" or "<="&&TryNumber(Literal(cmp[2]),out var nMax))
                        upper=Math.Min(upper,nMax);
                }
                observeRange[pet]=Math.Max(observeRange.GetValueOrDefault(pet),upper);
            }
            var p=Field(node,"proximity");var mode=Text(Field(p,"mode"));
            if(mode is "enter" or "leave"&&TryNumber(Literal(Field(p,"distance")),out var distance)&&distance>=0)
            {
                var unit=Text(Field(p,"unit"));ranges.Add(new(unit=="px"?"px":"rw",distance));
            }
            if(Text(Field(node,"event")) is "role.nearEntered" or "role.nearLeft")ranges.Add(new("rw",1));
            var signal=Field(node,"signal");var evt=Text(Field(signal,"event"));
            if(Text(Field(node,"event"))=="food.unreachable")thresholds.Add(3);
            if(evt=="food.unreachable")
            {
                var value=Items(Field(signal,"filters")).Select(x=>Items(Field(x,"compare")).ToArray()).FirstOrDefault(x=>x.Length==3&&Text(x[0])=="[event.seconds]");
                var seconds=value!=null&&TryNumber(Literal(value[2]),out var n)?n:3;
                if(seconds>=.1&&seconds<=3600)thresholds.Add(seconds);
            }
        }
        proximityRanges[pet]=ranges.ToArray();unreachableThresholds[pet]=thresholds.OrderBy(x=>x).ToArray();
        pet.QueryObjects=source=>Query(pet,source);
        pet.ResolveObject=raw=>Live(pet,raw);
        pet.AbandonForage=()=>Abandon(pet);
        pet.HeldTarget=()=>forage.TryGetValue(pet,out var target)&&target.Held;
        pet.ForageAvailable=()=>foods.Count!=0&&BestForage(pet)!=null;
        if(pet.Role.Functions!=null)pet.Role.Functions.LiveObject=raw=>Live(pet,raw);
    }
    private void Abandon(PetEngine pet)
    {
        if(forage.Remove(pet,out var food))ignored[(pet,food)]=food.Center;
        unreachable.Remove(pet);pet.StopForage();
    }
    private bool Ignored(PetEngine pet,FoodInstance food)=>ignored.TryGetValue((pet,food),out var position)&&(position-food.Center).Length<=3;
    private void UpdateUnreachable(long milliseconds)
    {
        foreach(var key in ignored.Keys.ToArray())if(!foods.Contains(key.Food)||!Ignored(key.Pet,key.Food))ignored.Remove(key);
        foreach(var pet in pets.ToArray())
        {
            if(!forage.TryGetValue(pet,out var food)||food.Held||!pet.ForageDriving||pet.ForageDistance(food.Center)>.5||pet.Contains(food.Center))
            {unreachable.Remove(pet);continue;}
            if(!unreachable.TryGetValue(pet,out var state)||state.Target!=food||(state.Position-food.Center).Length>3)
                state=(food,food.Center,0,new HashSet<double>());
            state.Seconds+=Math.Clamp(milliseconds,0,250)/1000d;unreachable[pet]=state;
            if(pet.Role.PresentationProtected)continue;
            foreach(var threshold in unreachableThresholds.GetValueOrDefault(pet)??Array.Empty<double>())
            {
                if(state.Seconds<threshold||!state.Emitted.Add(threshold))continue;
                var data=FoodData(pet,food);data["seconds"]=threshold;pet.Role.Dispatch("food.unreachable",data);
                if(!forage.TryGetValue(pet,out var current)||current!=food||pet.Role.PresentationProtected)break;
            }
        }
    }
    private static Dictionary<string,object?> FoodData(PetEngine pet,FoodInstance food)
    {
        var facts=FoodFacts(pet,food);return new(){["food"]=facts,["food.name"]=food.Name,
            ["food.art"]=food.Art,["food.definitionId"]=food.DefinitionId,["food.mode"]=food.StartMode,
            ["food.packName"]=food.Owner.Role.Package.Name,["food.ownerName"]=food.Owner.InstanceName,["relativeX"]=food.Center.X-pet.Center.X,["relativeY"]=food.Center.Y-pet.Center.Y,["foodOwner.config.feedGrowEnabled"]=food.Owner.GrowOnFeed,["foodOwner.config.feedGrowFactor"]=food.Owner.FeedGrowth/food.Owner.Role.Package.AnchorRes};
    }
    private readonly Dictionary<PetEngine,Guid> owners=new();
    private Guid Group(PetEngine p)=>owners.GetValueOrDefault(p);
    private bool SameOwner(PetEngine a,PetEngine b)=>a==b||(Group(a)!=Guid.Empty&&Group(a)==Group(b));
    private readonly List<FoodInstance> foods=new();
    private readonly Dictionary<PetEngine,FoodInstance> lures=new();
    private readonly Dictionary<PetEngine,FoodInstance> forage=new();
    private readonly Dictionary<PetEngine,(FoodInstance Food,Dictionary<string,object?> Data)> flightMeals=new();
    private readonly Dictionary<FoodInstance,HashSet<PetEngine>> contacts=new();
    public IReadOnlyList<FoodInstance> Foods=>foods.AsReadOnly();
    private readonly Dictionary<PetEngine,SpawnSchedule> schedules=new();
    private sealed record SpawnSchedule(Interval Period,Func<FoodInstance?> Spawn,long Remaining);
    public void SetAutomatic(PetEngine pet,bool enabled,Interval period,Func<FoodInstance?> spawn)
    {
        if(!enabled){schedules.Remove(pet);Clear(pet);return;}
        if(!pets.Contains(pet)||period.Min<=0||period.Max<period.Min)return;
        schedules[pet]=new(period,spawn,period.Sample(random));
    }
    public bool IsAutomatic(PetEngine pet)=>schedules.ContainsKey(pet);
    public void ResetSpawnTimer(PetEngine pet)
    {if(schedules.TryGetValue(pet,out var s))schedules[pet]=s with{Remaining=s.Period.Sample(random)};}
    public Point? AttentionTarget(PetEngine pet)=>forage.TryGetValue(pet,out var food)?food.Center:
        lures.TryGetValue(pet,out var held)?held.Center:VisitTarget(pet);
    public event Action<FoodInstance>? Spawned;
    public event Action<FoodInstance>? Removed;
    public FoodWorld(Random? random=null)=>this.random=random??new Random();
    public void Add(PetEngine pet,Guid ownerId=default)
    {
        if(pets.Contains(pet))return;
        pet.Role.Observed=action=>Observe(pet,action);pets.Add(pet);pet.Neighbours=pets;owners[pet]=ownerId;pet.ChooseForage=()=>ChooseForage(pet);Configure(pet);
    }
    public void Remove(PetEngine pet)
    {
        if(!pets.Remove(pet))return;
        pet.Role.Observed=null;pet.Neighbours=null;
        encounters.RemoveWhere(x=>x.A==pet||x.B==pet);
        foreach(var key in pairReady.Keys.Where(x=>x.A==pet||x.B==pet).ToArray())pairReady.Remove(key);
        CancelVisits(pet);petReady.Remove(pet);flightMeals.Remove(pet);
        foreach(var pair in nearby.Where(x=>x.Self==pet||x.Other==pet).ToArray()){nearby.Remove(pair);if(pair.Self!=pet)EmitProximity(pair.Self,pet,pair.Range,false);}
        observeRange.Remove(pet);proximityRanges.Remove(pet);unreachableThresholds.Remove(pet);unreachable.Remove(pet);
        foreach(var key in ignored.Keys.Where(x=>x.Pet==pet).ToArray())ignored.Remove(key);
        pet.QueryObjects=null;pet.ResolveObject=null;pet.AbandonForage=null;pet.ForageAvailable=null;pet.HeldTarget=null;if(pet.Role.Functions!=null)pet.Role.Functions.LiveObject=null;
        schedules.Remove(pet);owners.Remove(pet);foreach(var set in contacts.Values)set.Remove(pet);pet.ChooseForage=null;lures.Remove(pet);forage.Remove(pet);pet.EndLure(false);pet.StopForage();
        foreach(var food in foods.Where(f=>f.Owner==pet).ToArray())Remove(food);foreach(var other in pets)other.Role.Functions?.ForgetObject(pet);foreach(var food in foods)food.Functions?.ForgetObject(pet);
    }
    public FoodInstance? Spawn(PetEngine owner,Bounds area,double size=48,long? lifetimeMs=60000,bool edge=true,int maximum=10,Func<string,FoodExtent>? dimensions=null,double opacity=.7,IReadOnlyDictionary<string,int>? weights=null,string? requestedFood=null,
        IReadOnlyDictionary<string,string>? appearances=null,Func<string,string?,FoodExtent>? measureFood=null,IReadOnlySet<string>? disabledFoods=null)
    {
        if(!pets.Contains(owner)||!owner.FeedingEnabled||foods.Count(f=>SameOwner(f.Owner,owner))>=maximum)return null;
        var candidates=owner.Role.Package.Candidates("feed/food");
        if(candidates.Count==0||!double.IsFinite(size)||size<=0||lifetimeMs<=0)return null;
        var selected=candidates[random.Next(candidates.Count)];
        string? definition=null;var foodName=owner.Role.Package.FoodName;
        var pack=owner.Role.Package;
        var program=pack.Authored;
        string? art=null;
        if(program!=null)
        {
            double Weight(string id)=>Math.Clamp(weights?.GetValueOrDefault(id,1)??1,0,100);
            var choices=program.Foods().Where(f=>owner.Role.Functions?.Allows(f.Id)!=false&&f.Modes.Any(pack.IsPlayable))
                .SelectMany(f=>pack.FoodOptions(f.Id,f.Name).Select(option=>(Definition:f.Id,f.Modes,option.Id,option.Name,option.Art)))
                .Where(f=>disabledFoods?.Contains(f.Id)!=true&&
                    (requestedFood==null?Weight(f.Id)>0:f.Id==requestedFood||f.Definition==requestedFood)).ToArray();
            if(choices.Length==0)return null;
            var choice=Pick(choices,f=>requestedFood!=null?1:Weight(f.Id),random);
            definition=choice.Definition;foodName=choice.Name;
            art=choice.Art??appearances?.GetValueOrDefault(definition);
            var modes=choice.Modes.Where(pack.IsPlayable).ToArray();selected=modes[random.Next(modes.Length)];
        }
        if((!CatTemplates.IsFoodArt(art)&&pack.Picture(art)==null)||pack.CatAt(pack.Modes[selected].Frames[0])?.Has("food")!=true)art=null;
        var extent=measureFood?.Invoke(selected,art)??dimensions?.Invoke(selected)??new FoodExtent(size,size);
        if(!double.IsFinite(extent.Width)||!double.IsFinite(extent.Height)||extent.Width<=0||extent.Height<=0||area.Right<=area.Left||area.Bottom<=area.Top)return null;
        var scale=Math.Min(1,Math.Min((area.Right-area.Left)/extent.Width,(area.Bottom-area.Top)/extent.Height));
        extent=new FoodExtent(extent.Width*scale,extent.Height*scale);
        var hw=extent.Width/2;var hh=extent.Height/2;
        var b=new Bounds(area.Left+hw,area.Top+hh,Math.Max(area.Left+hw,area.Right-hw),Math.Max(area.Top+hh,area.Bottom-hh));
        var p=new Point(b.Left+random.NextDouble()*(b.Right-b.Left),b.Top+random.NextDouble()*(b.Bottom-b.Top));
        if(edge){if(owner.Space!=null){var position=owner.FindEdgeFoodPosition(extent.Width,extent.Height,random);if(position==null)return null;p=position.Value;}else {IReadOnlyList<Edge> sides=owner.HorizontalWrap?new[]{Edge.Bottom,Edge.Top}:SurfaceMotion.Sides; p=SurfaceMotion.OnEdge(p,b,sides[random.Next(sides.Count)]);}}
        var cursor=new AnimationCursor(owner.Role.Package,selected,new Random(random.Next()));
        var food=new FoodInstance(owner,cursor,p,extent,lifetimeMs,art){StartMode=cursor.Mode.Id,Opacity=opacity,Name=foodName,DefinitionId=definition};
        foods.Add(food);
        if(program!=null&&definition!=null){food.Functions=new FunctionRuntime(program,new Random(random.Next()),"food",definition){ReadSystem=key=>key switch{"self"=>FoodFacts(owner,food),"self.foodName"=>food.Name,"self.held"=>food.Held,"self.size"=>food.Size,"self.opacity"=>food.Opacity,"@query.role"=>Query(owner,"role"),"@query.food"=>Query(owner,"food"),_=>null},LiveObject=raw=>Live(owner,raw)};food.Functions.Configure(owner.Role.AppliedSettings);food.Functions.ExecuteAction=(_,action,_)=>ApplyFoodAction(food,action,null);food.Functions.Dispatch("object.created");}
        Spawned?.Invoke(food);return food;
    }
    private bool ApplyFoodAction(FoodInstance food,JsonElement action,PetEngine? eater)
    {
        var type=Text(Field(action,"type"));
        if(eater!=null)
        {
            if(type=="food.consume")return ReferenceEquals(Identity(food.Functions?.Resolve(Field(action,"target"))),food);
            return eater.ExecuteExternalAction(action,expression=>food.Functions?.Resolve(expression),food.Owner.Role.Package);
        }
        if(type=="food.name.set"&&food.Functions?.Resolve(Field(action,"name")) is string name&&!string.IsNullOrWhiteSpace(name)){food.Name=name;return true;}
        if(type=="opacity.set"&&TryNumber(food.Functions?.Resolve(Field(action,"value")),out var opacity)){food.Opacity=Math.Clamp(opacity,.05,1);return true;}
        // Initial animation was selected from this definition before its visual extent
        // and native window were created. It is not independently sampled again.
        return type=="animation.set";
    }
    public bool Hold(FoodInstance food)
    {if(!foods.Contains(food))return false;if(food.Held)return true;food.Held=true;contacts[food]=new();UpdateInteractions();return true;}
    public void Move(FoodInstance food,Point center,Point? pointer=null)
    {
        if(!foods.Contains(food)||!food.Held)return;
        food.Center=center;UpdateInteractions();
        // Contact gives automatic forage a chance to select immediately, without forcing an animation by ID.
        var now=pets.Where(p=>p.Contains(pointer??center)).ToHashSet();
        var previous=contacts.GetValueOrDefault(food)??new HashSet<PetEngine>();
        foreach(var pet in now.Where(p=>!previous.Contains(p)&&p.CanForage))ChooseForage(pet,food);
        contacts[food]=now;
    }
    public bool Release(FoodInstance food,Point pointer,bool cancelled=false,bool allowConsume=true)
    {
        if(!foods.Contains(food)||!food.Held)return false;
        food.Held=false;contacts.Remove(food);
        var eater=cancelled||!allowConsume?null:FindPet(pointer);
        if(eater!=null)Consume(food,eater,"foodDrop");
        if(cancelled&&!foods.Any(f=>f.Held))foreach(var p in lures.Where(x=>x.Value==food).Select(x=>x.Key).ToArray())
        {lures.Remove(p);p.EndLure(false);}
        UpdateInteractions();return eater!=null;
    }
    public void Remove(FoodInstance food)
    {
        if(!foods.Remove(food))return;
        if(HighlightedFood==food)HighlightedFood=null;
        food.Held=false;contacts.Remove(food);
        foreach(var key in ignored.Keys.Where(x=>x.Food==food).ToArray())ignored.Remove(key);
        foreach(var p in forage.Where(x=>x.Value==food).Select(x=>x.Key).ToArray())
        {forage.Remove(p);unreachable.Remove(p);p.StopForage();if(p.CanInteract)p.Role.Dispatch("food.lureLost");}
        foreach(var p in lures.Where(x=>x.Value==food).Select(x=>x.Key).ToArray()){lures.Remove(p);p.EndLure(p.CanInteract);}
        foreach(var pet in pets)pet.Role.Functions?.ForgetObject(food);
        foreach(var other in foods)other.Functions?.ForgetObject(food);
        Removed?.Invoke(food);
    }
    public void Clear(PetEngine? owner=null)
    {
        foreach(var food in foods.Where(f=>owner==null||f.Owner==owner).ToArray())Remove(food);
        UpdateInteractions();
    }
    private PetEngine? FindPet(Point p)=>pets.Where(x=>x.CanInteract&&x.Contains(p)).MinBy(x=>(x.Center-p).Length);
    // Use the body at release, never the grab offset, a projected landing or a swept path.
    public FoodInstance? HighlightedFood {get;private set;}
    public void PreviewDrop(PetEngine? pet)=>HighlightedFood=pet==null?null:DropTarget(pet);
    public FoodInstance? DropTarget(PetEngine pet)
    {
        if(!pet.FeedingEnabled||pet.Body.State!=PhysicalState.Dragging||!pets.Contains(pet))return null;
        FoodInstance? best=null;double nearest=double.PositiveInfinity;
        foreach(var food in foods){
            if(food.Held||!InRange(pet,food)||!pet.Contains(food.Center))continue;
            double distance=(pet.Center-food.Center).Length;
            if(distance<nearest){best=food;nearest=distance;}
        }
        return best;
    }
    public bool TryDropPet(PetEngine pet)
    {
        HighlightedFood=null;
        if(DropTarget(pet) is not {} food)return false;
        pet.ReleaseForMeal();
        Consume(food,pet,"roleDrop");
        UpdateInteractions();
        return true;
    }
    private void Consume(FoodInstance food,PetEngine pet,string source="forage")
    {
        // Success clears lure/forage before the next state-pool selection, without a failure event.
        lures.Remove(pet);forage.Remove(pet);unreachable.Remove(pet);
        var facts=FoodData(pet,food);
        facts["feedSource"]=source;
        if(pet.ForageFlying)
        {
            // Claim now. The flight owns the pose until physical contact with the wall.
            flightMeals[pet]=(food,facts);
            pet.StopForage(false);
        }
        else DeliverMeal(food,pet,facts);
        Remove(food);
    }
    private void DeliverMeal(FoodInstance food,PetEngine pet,Dictionary<string,object?> facts)
    {
        pet.SatisfiedUntil=clockMs+(long)(pet.Habit("satiety",0)*1000);
        pet.Eat(food.Center,facts);pet.StopForage(false);pet.EndLure(false);
        if(food.Functions!=null&&food.DefinitionId!=null&&food.Owner.Role.Package.Authored?.HasFoodConsumption(food.DefinitionId)==true)
        {
            var data=RoleData(food.Owner,pet);foreach(var p in facts)data[p.Key]=p.Value;
            var source=food.Owner.Role.Package.Authored!;
            var definition=source.Functions[food.DefinitionId];
            var eaten=Items(Field(definition,"actions")).FirstOrDefault(a=>Text(Field(a,"foodPhase"))=="food.eaten");
            if(eaten.ValueKind==JsonValueKind.Object&&pet.Role.Functions!=null)
                pet.Role.Functions.DispatchExternal("food.eaten",data,source,Field(eaten,"actions"));
            else
            {
                food.Functions.ExecuteAction=(_,action,_)=>ApplyFoodAction(food,action,pet);
                food.Functions.Configure(food.Owner.Role.AppliedSettings);
                food.Functions.Dispatch("food.eaten",data);
            }
        }
        else if(food.Owner.GrowOnFeed)pet.Grow(pet.Role.Package.AnchorRes*food.Owner.FeedGrowth/food.Owner.Role.Package.AnchorRes);
        pet.CompleteFoodConsumption();
    }
    private static bool InRange(PetEngine pet,FoodInstance f)
    {
        if(pet.Space!=null)return pet.InActivitySpace(f.Center);
        var b=pet.ActivityArea??new Bounds(pet.Bounds.Left,pet.Bounds.Top,pet.Bounds.Right+pet.DisplaySize,pet.Bounds.Bottom+pet.DisplaySize);
        return f.Center.X>=b.Left&&f.Center.X<=b.Right&&f.Center.Y>=b.Top&&f.Center.Y<=b.Bottom;
    }
    private FoodInstance? BestForage(PetEngine pet)=>foods.Where(f=>(f.Held||clockMs>=pet.SatisfiedUntil&&!pet.SuppressAutoForage&&!pet.Resting)&&!Ignored(pet,f)&&InRange(pet,f)&&double.IsFinite(pet.ForageDistance(f.Center))) .OrderByDescending(f=>f.Held).ThenBy(f=>pet.ForageDistance(f.Center)).FirstOrDefault();
    private bool ChooseForage(PetEngine pet,FoodInstance? preferred=null)
    {
        if(!pet.CanForage||flightMeals.ContainsKey(pet))return false;
        if(pet.SuppressAutoForage&&preferred?.Held!=true&&!foods.Any(f=>f.Held))return false;
        pet.Role.Dispatch("food.forageRequested");
        var target=preferred!=null&&!Ignored(pet,preferred)&&InRange(pet,preferred)&&double.IsFinite(pet.ForageDistance(preferred.Center))?preferred:BestForage(pet);
        if(target==null||!pet.StartForage(target.Center))return false;
        forage[pet]=target;unreachable.Remove(pet);pet.Role.Dispatch("food.forageStarted",FoodData(pet,target));return true;
    }
    public void UpdateInteractions()
    {
        foreach(var pet in pets.ToArray())
        {
            if(pet.CanInteract&&flightMeals.Remove(pet,out var meal))
            {
                DeliverMeal(meal.Food,pet,meal.Data);
                continue;
            }
            if(forage.TryGetValue(pet,out var locked))
            {
                // A landing event can protect its animation and clear Foraging in this same tick.
                var hit=pet.TakeFlightContact(locked.Center)||pet.ForageFlying&&pet.Contains(locked.Center);
                if(hit&&(pet.CanInteract||pet.ForageFlying)&&pet.AutoForageEnabled&&!locked.Held&&
                   pet.Role.Functions?.IsRestricted("food.forageSuppress")!=true&&foods.Contains(locked)&&InRange(pet,locked))
                {
                    Consume(locked,pet);
                    continue;
                }
                if(pet.ForageFlying&&foods.Contains(locked)&&pet.AutoForageEnabled){pet.SetForageTarget(locked.Center);continue;}
                var target=pet.CanForage&&pet.Foraging&&foods.Contains(locked)&&InRange(pet,locked)?locked:null;
                if(target==null){forage.Remove(pet);unreachable.Remove(pet);pet.StopForage();}
                else
                {
                    forage[pet]=target;pet.SetForageTarget(target.Center);
                    if(pet.ForageDriving&&!target.Held&&FindPet(target.Center)==pet){Consume(target,pet);continue;}
                }
            }
            var held=pet.CanInteract&&(!pet.CanForage||pet.Role.Snapped)?foods.Where(f=>f.Held).MinBy(f=>(f.Center-pet.Center).Length):null;
            if(held==null)
            {
                if(lures.Remove(pet))pet.EndLure(pet.CanInteract);
                continue;
            }
            if(lures.TryGetValue(pet,out var previous)&&previous!=held&&!pet.IsLuring)lures.Remove(pet);
            if(pet.StartLure(held.Center))lures[pet]=held;
            else if(lures.Remove(pet))pet.EndLure(false);
        }
    }
    public void Advance(long milliseconds)
    {
        if(milliseconds<0)throw new ArgumentOutOfRangeException(nameof(milliseconds));
        clockMs+=milliseconds;
        foreach(var pet in schedules.Keys.ToArray())
        {
            if(!schedules.TryGetValue(pet,out var s))continue;
            var remaining=s.Remaining-milliseconds;
            if(remaining<=0){if(pet.FeedingEnabled&&pet.Role.Functions?.IsRestricted("food.refreshSuppress")!=true)s.Spawn();remaining=s.Period.Sample(random);}
            if(schedules.ContainsKey(pet))schedules[pet]=s with{Remaining=remaining};
        }
        foreach(var food in foods.ToArray())
        {
            if(food.RemainingMs is long remaining)
            {
                food.RemainingMs=remaining-milliseconds;
                if(food.RemainingMs<=0){Remove(food);continue;}
            }
            food.Functions?.Advance(milliseconds);food.Functions?.Dispatch();
            food.Animation.Advance(milliseconds);
        }
        UpdateInteractions();UpdateUnreachable(milliseconds);UpdateNearby();InviteNearby();
    }
}
