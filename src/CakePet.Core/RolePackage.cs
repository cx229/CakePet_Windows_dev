using System.Text.Json;
namespace CakePet.Core;

public readonly record struct Interval(int Min, int Max)
{
    public int Sample(Random random) => (int)random.NextInt64(Min, (long)Max + 1);
}
public enum LoopKind { Off, Timed, Infinite }
public sealed record Frame(string Resource, Interval Delay, int Dx, int Dy, int AnchorX, int? AnchorY, string Align, string Transform, string? Pose = null)
{
    public bool InstantMove {get;init;}
    public int EyeKey {get;init;}
    public string? LayerMode { get; init; }
}
public sealed record Thinking(string Policy, IReadOnlyDictionary<string, Interval> Pool)
{
    public static Thinking Empty { get; } = new("cycle", new Dictionary<string, Interval>());
}
public sealed record Mode(string Id, IReadOnlyList<Frame> Frames, LoopKind Loop, Interval? Duration, bool FinishCycle, string? Next, Thinking? Thinking, string Type = "frames");
public sealed record Function(IReadOnlyList<string> Modes, Thinking Thinking);

public sealed partial class RolePackage
{
    public const string ContractVersion = "1.30";
    public BehaviorProfiles Profiles=>Authored?.Profiles??BehaviorProfiles.Empty;
    public PackageCapabilities Capabilities {get;}
    public FunctionProgram? Authored {get;}
    public bool HasAuthoredFoodEffects=>Authored?.Foods().Count>0&&Authored.Foods().All(f=>Authored.HasFoodConsumption(f.Id)&&!Authored.Functions[f.Id].GetRawText().Contains("event.foodOwner.config.feedGrow",StringComparison.Ordinal));
    public IReadOnlyList<string> PlayableModes=>Modes.Keys.Where(IsPlayable).ToArray();
    public bool HasFood(RoleSettings settings)
    {
        if(Authored==null)return Supports("feed/food");
        var disabled=Profiles.Disabled(settings);
        return Authored.Foods().Any(f=>!disabled.Contains(f.Id)&&f.Modes.Any(IsPlayable));
    }
    public bool IsPlayable(string id)=>playable.GetValueOrDefault(id);
    private readonly HashSet<string> timedModes=new(StringComparer.Ordinal);
    public bool FixedPreview(string id)
    {
        if(!Modes.TryGetValue(id,out var mode)||mode.Frames.Count!=1)return false;
        var pose=CatAt(mode.Frames[0]);
        if(pose?.Has("outing")==true)return true;
        if(HasTimedLayers(id)||pose?.HasEyeCues==true||pose?.Procedural==true)return false;
        return pose==null||id is not ("摸头低落" or "摸头低落-探头" or "高兴" or "高兴-探头" or "吸引落空" or "吸引落空-探头" or "探头中");
    }
    public bool HasTimedLayers(string mode)=>timedModes.Contains(mode);
    public static bool IsSkeletal(Mode mode)=>mode.Type=="skeletal"||mode.Frames.Any(f=>SkeletalRigAsset.IsAsset(f.Resource));
    // Legacy image packs may contain sample rig clips but no editable character.
    public bool HasSkeletalAppearance=>Appearance.ValueKind==JsonValueKind.Object&&Modes.Values.Any(IsSkeletal);
    public bool SkeletonEnabled=>Appearance.ValueKind!=JsonValueKind.Object||!Appearance.TryGetProperty("skeletonEnabled",out var enabled)||enabled.ValueKind!=JsonValueKind.False;
    public bool SupportsGaze=>SkeletonEnabled&&catFrames.Values.Any(p=>p.HasBody);
    public bool HasCatAttachments=>CatTemplates.HasAttachments(Appearance);
    public JsonElement Appearance { get; }
    public string Root { get; }
    public IReadOnlyList<string> ModeGroupOrder {get;}
    private readonly Dictionary<string,string[]> modeTags=new(StringComparer.Ordinal);
    public IReadOnlyList<string> ModeTags(string id)=>modeTags.TryGetValue(id,out var tags)?tags:Array.Empty<string>();
    public string Id { get; }
    public string Name { get; }
    public string ShortName { get; }
    public string FoodName { get; }
    public string Version { get; }
    public int AnchorRes { get; }
    public int SourceRes { get; }
    public int DecodeTarget { get; }
    public IReadOnlyDictionary<string, Mode> Modes { get; }
    public IReadOnlyDictionary<string, Function> Functions { get; }
    public IReadOnlyDictionary<string, string> Texts { get; }
    public IReadOnlyList<string> Warnings { get; }
    private readonly Dictionary<Frame,CatPose> catFrames=new();
    public CatPose? CatAt(Frame frame)=>catFrames.GetValueOrDefault(frame);
    private readonly string? stockPortrait;
    public Stream OpenPreviewImage(Frame frame)
    {
        // Existing image-only packages may still carry the old baked caption.
        // Read the new fallback in memory without rewriting the user's package.
        if(stockPortrait!=null&&ReferenceEquals(frame,Modes["外出"].Frames[0])&&
            typeof(CatTemplates).Assembly.GetManifestResourceStream("CakePet.Still."+stockPortrait) is {} image)
            return image;
        return File.OpenRead(ResolveAsset(frame.Resource));
    }
    private readonly Dictionary<string, bool> playable = new(StringComparer.Ordinal);

    private readonly string? overrides;
    public System.Text.Json.Nodes.JsonObject? RecommendedSettings {get;}
    private RolePackage(string root, JsonElement doc, Func<string,bool> imageReady,bool requireStandby=true,string? overrides=null)
    {
        if (Prop(doc, "appearance") is { ValueKind: JsonValueKind.Object } appearance)
            Appearance = CatTemplates.Upgrade(appearance.Clone());
        Root = root;this.overrides=overrides;
        if(Prop(doc,"recommendedSettings") is {ValueKind:JsonValueKind.Object} rec)
            RecommendedSettings=System.Text.Json.Nodes.JsonNode.Parse(rec.GetRawText())!.AsObject();
        Id = Str(doc, "id", "unknown"); Name = Str(doc, "name", Id); ShortName=Str(doc,"shortName","");FoodName=Str(doc,"foodName","食物");
        Version = Str(doc, "version", ""); AnchorRes = Math.Max(1, Int(doc, "anchorRes", 128)); SourceRes=Math.Max(1,Int(doc,"sourceRes",1000));
        DecodeTarget = Math.Max(0, Int(doc, "decodeTarget", 256));
        var warnings = new List<string>();
        LoadFoodPictures(doc,warnings);
        var wardrobe=Prop(doc,"wardrobe") is {ValueKind:JsonValueKind.Array} closet?
            System.Text.Json.Nodes.JsonNode.Parse(closet.GetRawText())!.AsArray():null;
        int eyeKey=0;
        var catKeys=new Dictionary<(string,string),CatPose>();
        var modes = new Dictionary<string, Mode>(StringComparer.Ordinal);
        var functions = new Dictionary<string, Function>(StringComparer.Ordinal);
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        Modes = modes; Functions = functions; Texts = texts; Warnings = warnings;
        if (Prop(doc,"modes").ValueKind != JsonValueKind.Object || Prop(doc,"functions").ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Missing modes or functions object.");
        static string[] Tags(JsonElement list)=>FunctionProgram.Items(list).Select(FunctionProgram.Text)
            .Where(t=>!string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.Ordinal).ToArray();
        ModeGroupOrder=Tags(Prop(doc,"modeGroups"));
        foreach (var entry in Prop(doc,"modes").EnumerateObject())
        {
            try
            {
                if(CatTemplates.NeedsClock(Appearance,entry.Name))timedModes.Add(entry.Name);
                var m = entry.Value;
                modeTags[entry.Name]=Tags(Prop(m,"groups"));
                var instant=Str(m,"movement","smooth")=="instant";
                var comic=ComicTrack.Read(m);
                var loop = Str(m,"loopMode","") switch {
                    "off" => LoopKind.Off, "timed" => LoopKind.Timed, "infinite" => LoopKind.Infinite,
                    _ => Bool(m,"loop") ? (Prop(m,"duration").ValueKind == JsonValueKind.Object ? LoopKind.Timed : LoopKind.Infinite) : LoopKind.Off };
                if(comic!=null&&loop!=LoopKind.Off)comic=comic with {SustainSleep=true};
                Interval? duration = loop == LoopKind.Timed ? Range(Prop(m,"duration")) : null;
                var type = Str(m,"type","frames");
                if (type == "skeletal" && Prop(m,"motion").ValueKind == JsonValueKind.String)
                {
                    var motion = SkeletalMotion.Find(Str(m,"motion","")) ?? throw new InvalidDataException("未知骨骼动作。");
                    var samples = motion.Frames(Int(m,"dx",motion.Dx), Int(m,"dy",0)).Select(f=>f with{InstantMove=instant}).ToArray();
                    var following = Str(m,"nextMode","");
                    modes.Add(entry.Name,new Mode(entry.Name,samples,loop,duration,Prop(m,"finishCycle").ValueKind != JsonValueKind.False,
                        string.IsNullOrWhiteSpace(following) || following == "null" ? null : following,ReadThinking(Prop(m,"thinking"),warnings),type));
                    continue;
                }
                var sourceFrames = type == "skeletal" ? Prop(m,"keyframes") : Prop(m,"frames");
                if (type is not ("frames" or "skeletal") || sourceFrames.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Unknown animation type or missing keyframes.");
                var rig = type == "skeletal" ? Str(m,"rig","") : "";
                // A missing stock thumbnail can be reconstructed from this pack's own rig.
                // Only do this in memory. Existing pictures and authored clips take priority.
                const string sharedRig="skeletal/baisu.cp3d.json";
                bool recoverOuting=entry.Name=="外出"&&type=="frames"&&loop==LoopKind.Infinite&&
                    SkeletonEnabled&&Id=="baisu-rig"&&Appearance.ValueKind==JsonValueKind.Object&&Str(Appearance,"model","")=="baisu/2"&&
                    sourceFrames.GetArrayLength()==1&&sourceFrames[0].ValueKind==JsonValueKind.Object&&
                    sourceFrames[0].EnumerateObject().All(p=>p.Name is "res" or "delay")&&
                    Str(sourceFrames[0],"res","") is string missing&&
                    (missing=="外出/out-1.png"||CatTemplates.Names.Any(n=>missing=="外出/"+n+".png"))&&
                    !File.Exists(ResolveAsset(missing))&&SkeletalRigAsset.HasPose(ResolveAsset(sharedRig),"外出·1");
                if(recoverOuting){type="skeletal";rig=sharedRig;}
                int swallowStep=0;
                var frames = sourceFrames.EnumerateArray().Select(f => {
                    var res = type == "skeletal" ? rig : Str(f,"res","");
                    var path = ResolveAsset(res);
                    var pose=recoverOuting?"外出·1":Str(f,"pose","idle");
                    if (type == "skeletal" ? !SkeletalRigAsset.IsAsset(path)||!SkeletalRigAsset.IsReadable(path)||!SkeletalRigAsset.HasPose(path,pose) : (SkeletalRigAsset.IsAsset(path) ? !SkeletalRigAsset.IsReadable(path)||!SkeletalRigAsset.HasPose(path,pose) : !imageReady(path))) throw new InvalidDataException("Missing or unreadable animation resource or pose: "+res);
                    var frame=new Frame(res, Range(Prop(f,"delay")), Int(f,"dx",0), Int(f,"dy",0), Int(f,"anchorX",-1),
                        Prop(f,"anchorY").TryInt(), Str(f,"verticalAlign","bottom"), Str(f,"transform","none"), pose){InstantMove=Str(f,"movement",instant?"instant":"smooth")=="instant"};
                    if(SkeletalRigAsset.IsAsset(path))
                    {
                        var model=SkeletalRigAsset.Model(path);
                        if (CatPose.IsCat(model))
                        {
                            // Old packages stored the sleep cue on idle. Resolve it to
                            // the same rig key used by 趴着, before applying frame edits.
                            if(comic?.Gesture=="prone"&&pose=="idle"&&model.GetProperty("poses").TryGetProperty("蠕动·1",out _))
                                pose="蠕动·1";
                            if(!catKeys.TryGetValue((path,pose),out var key))
                                catKeys[(path,pose)]=key=CatPose.Read(model.GetProperty("poses").GetProperty(pose));
                            if(HasCatAttachments||entry.Name is "生气" or "炸毛" or "外出")
                            {
                                frame=frame with {LayerMode=entry.Name};
                                key=key.Timed(entry.Name,0);
                            }
                            key=key.SetTrack(m,f,Appearance,wardrobe);
                            if(comic!=null&&key.HasBody&&!key.Has("outing"))
                            {
                                key=key.WithComic(comic);
                                frame=frame with {LayerMode=entry.Name,EyeKey=++eyeKey};
                                timedModes.Add(entry.Name);
                            }
                            if(key.FrameLook.ValueKind==JsonValueKind.Object)
                            {
                                key=key.Timed(entry.Name,0);
                                frame=frame with{LayerMode=entry.Name,EyeKey=++eyeKey};
                                if(CatTemplates.NeedsClock(key.FrameLook,entry.Name))timedModes.Add(entry.Name);
                            }
                            // Give repeated swallow frames distinct cache keys without changing the shared rig.
                            if(Math.Abs(key.Chew)>.01f)key=key.WithSwallow(++swallowStep);
                            else swallowStep=0;
                            if(key.SwallowStep>0||key.Eyes!=null||key.HasEyeCues)frame=frame with{EyeKey=++eyeKey};
                            catFrames[frame]=key;
                        }
                    }
                    return frame;
                }).ToArray();
                if (frames.Length == 0) throw new InvalidDataException("No frames.");
                var next = Str(m,"nextMode","");
                modes.Add(entry.Name,new Mode(entry.Name,frames,loop,duration,Prop(m,"finishCycle").ValueKind != JsonValueKind.False,
                    string.IsNullOrWhiteSpace(next) || next == "null" ? null : next, ReadThinking(Prop(m,"thinking"),warnings), type));
            }
            catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
            { warnings.Add(entry.Name+": "+e.Message); }
        }
        // Keep the portable single-image mode in the document for image-only players.
        // Promote only the unmodified built-in portrait, never an authored sequence.
        if(modes.TryGetValue("外出",out var away) && away is {Type:"frames",Frames.Count:1,Loop:LoopKind.Infinite} &&
            away.Frames[0] is {Transform:"none",Pose:"idle"} still &&
            CatTemplates.StockPortrait(still.Resource,ResolveAsset(still.Resource)) is {} preset)
        {
            if(SkeletonEnabled && Appearance.ValueKind==JsonValueKind.Object &&
                catFrames.Keys.FirstOrDefault(f=>f.Resource=="skeletal/baisu.cp3d.json") is {} rigFrame &&
                SkeletalRigAsset.Model(ResolveAsset(rigFrame.Resource)).GetProperty("poses").TryGetProperty("外出·1",out var portrait) &&
                CatPose.Read(portrait) is {HasBody:true} key && key.Has("outing"))
            {
                var frame=still with {Resource=rigFrame.Resource,Pose="外出·1",LayerMode=away.Id};
                var raw=Prop(Prop(doc,"modes"),away.Id);
                catFrames[frame]=key.Timed(away.Id,0).SetTrack(raw,Prop(raw,"frames")[0],Appearance,wardrobe);
                modes[away.Id]=away with {Frames=[frame],Type="skeletal"};
                timedModes.Remove(away.Id);
            }
            else stockPortrait=preset;
        }
        void Walk(JsonElement node,string path)
        {
            if(node.ValueKind==JsonValueKind.Array){functions[path]=new Function(node.EnumerateArray().Where(x=>x.ValueKind==JsonValueKind.String).Select(x=>x.GetString()!).ToArray(),Thinking.Empty);return;}
            if (node.ValueKind != JsonValueKind.Object) return;
            var pool = Prop(node,"modes");
            if (pool.ValueKind == JsonValueKind.Array)
            {
                functions[path] = new Function(pool.EnumerateArray().Where(x=>x.ValueKind==JsonValueKind.String)
                    .Select(x=>x.GetString()!).ToArray(),ReadThinking(Prop(node,"thinking"),warnings,"cycle") ?? Thinking.Empty);
                return;
            }
            foreach(var child in node.EnumerateObject()) if(child.Name!="thinking"&&child.Name!="modes")Walk(child.Value,path.Length==0?child.Name:path+"/"+child.Name);
        }
        Capabilities=new PackageCapabilities(doc,SkeletonEnabled&&modes.Values.Any(IsSkeletal),SupportsGaze);
        if(FunctionProgram.IsAuthored(doc))Authored=new FunctionProgram(doc,Capabilities);else Walk(Prop(doc,"functions"),"");
        var t = Prop(doc,"thinkings");
        if(t.ValueKind==JsonValueKind.Object) foreach(var entry in t.EnumerateObject())
        {
            var value=Str(entry.Value,"text","");
            if(!string.IsNullOrWhiteSpace(value)) texts[entry.Name]=value;
        }
        var disabled=new HashSet<string>(StringComparer.Ordinal);
        if(!SkeletonEnabled)
        {
            foreach(var mode in modes.Values.Where(IsSkeletal))disabled.Add(mode.Id);
            // A frame animation remains usable even if its follow-up animation was disabled.
            foreach(var mode in modes.Values.Where(m=>m.Next!=null&&disabled.Contains(m.Next)).ToArray())
                modes[mode.Id]=mode with{Next=null};
        }
        foreach(var key in modes.Keys) playable[key]=!disabled.Contains(key)&&CheckChain(key);
        if(requireStandby&&PlayableModes.Count==0&&!(Version==ContractVersion&&Prop(doc,"draft").ValueKind==JsonValueKind.True)) throw new InvalidDataException("素材包没有可读取的动画资源。");
        if(Authored!=null)foreach(var pair in Authored.Functions){foreach(var action in FunctionProgram.Nodes(FunctionProgram.Field(pair.Value,"actions"))){var type=FunctionProgram.Text(FunctionProgram.Field(action,"type"));if(type=="animation.set")foreach(var mode in FunctionProgram.Items(FunctionProgram.Field(action,"modes")).Select(FunctionProgram.Text))if(!IsPlayable(mode)&&!disabled.Contains(mode))warnings.Add((FunctionProgram.Text(FunctionProgram.Field(pair.Value,"name")) is {Length:>0} label?label:pair.Key)+" · 动画不可用："+mode);}}
    }
    public static RolePackage Load(string root, Func<string,bool>? imageReady=null)
    {
        root=Path.GetFullPath(root);
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"modes.jsonc")),new JsonDocumentOptions { AllowTrailingCommas=true, CommentHandling=JsonCommentHandling.Skip });
        var check=imageReady ?? (p=>File.Exists(p)&&new FileInfo(p).Length>0);
        var cache=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
        return new RolePackage(root,doc.RootElement,p=>{ if(!cache.TryGetValue(p,out var valid)) cache[p]=valid=check(p); return valid; });
    }
    public static RolePackage FromDraft(string root,string json,Func<string,bool> imageReady,string? overrides=null)
    {
        using var doc=JsonDocument.Parse(json);
        var cache=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
        return new RolePackage(Path.GetFullPath(root),doc.RootElement,p=>{if(!cache.TryGetValue(p,out var valid))cache[p]=valid=imageReady(p);return valid;},false,overrides);
    }
    public string ResolveAsset(string resource)
    {
        if(overrides!=null){
            var local=ResolveUnder(overrides,resource);
            if(File.Exists(local))return local;
        }
        return ResolveUnder(Root,resource);
    }
    private static string ResolveUnder(string Root,string resource)
    {
        if(string.IsNullOrWhiteSpace(resource)||Path.IsPathRooted(resource)||resource.Contains(':')) throw new InvalidDataException("Invalid resource path.");
        var path=Path.GetFullPath(Path.Combine(Root,resource));
        var rel=Path.GetRelativePath(Root,path);
        if(rel==".."||rel.StartsWith(".."+Path.DirectorySeparatorChar)||Path.IsPathRooted(rel)) throw new InvalidDataException("Resource escapes package.");
        // Reject reparse points/symlinks in package descendants.
        for(var cursor=path; !string.Equals(cursor,Root,StringComparison.OrdinalIgnoreCase); cursor=Path.GetDirectoryName(cursor)!)
            if((File.Exists(cursor)||Directory.Exists(cursor)) && (File.GetAttributes(cursor)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Linked resources are not supported.");
        return path;
    }
    private bool CheckChain(string id)
    {
        var seen=new HashSet<string>(StringComparer.Ordinal);
        string? current=id;
        while(current!=null && seen.Add(current))
        {
            if(!Modes.TryGetValue(current,out var mode)) return false;
            if(mode.Loop==LoopKind.Infinite) return true;
            current=mode.Next;
        }
        return true;
    }
    public IReadOnlyList<string> Candidates(string path)
    {
        if(Authored==null)return Functions.TryGetValue(path,out var f)?f.Modes.Where(IsPlayable).ToArray():Array.Empty<string>();
        if(path=="feed/food")return Authored.Foods().SelectMany(f=>f.Modes).Where(IsPlayable).Distinct().ToArray();
        string? scope=path switch{"feed/food"=>"food","menu/preview" or "menu/summoned" or "standby/static_pool" or "standby/pool"=>"preview","menu/pool" or "pat_head/pat_head" or "snap/pat_head/pat_head"=>"role",_=>null};
        if(scope==null)return Array.Empty<string>();
        var evt=path switch{"feed/food"=>"object.created","menu/pool"=>"menu.actionSelected","pat_head/pat_head" or "snap/pat_head/pat_head"=>Authored.PatEvent,_=>null};
        var style=path switch{"menu/summoned"=>"summoned","menu/preview"=>"preview","standby/static_pool"=>"static_pool",_=>"standby"};
        object? Read(string key)=>key switch{
            "self.previewStyle" or "self.previewSource"=>style,"self.previewPatEnabled"=>true,"event.count"=>(double)Authored.PatClicks,
            "self.snapped"=>path.StartsWith("snap/"),"self.dragging" or "self.throwing" or "self.flying" or "self.foodLureActive" or "self.forageTravelActive" or "self.mouseFollowing" or "self.mouseWalking" or "self.mouseParked"=>false,
            "self.config.moveEnabled"=>style!="static_pool",_=>null};
        return Authored.PresentationModes(scope,evt,Read).Where(IsPlayable).ToArray();
    }
    public bool Supports(string path)=>Candidates(path).Count>0;
    public Thinking ResolveThinking(string mode,string function) =>
        Modes.TryGetValue(mode,out var m)&&m.Thinking is { Policy: not "inherit" } t ? t :
        Functions.TryGetValue(function,out var f)?f.Thinking:Thinking.Empty;
    internal static Thinking? ReadThinking(JsonElement e,List<string> warnings,string fallback="inherit")
    {
        if(e.ValueKind!=JsonValueKind.Object) return null;
        var policy=Str(e,"policy",fallback);
        if(policy is not ("inherit" or "off" or "hold" or "cycle") || (policy=="inherit"&&fallback!="inherit")) policy=fallback;
        var pool=new Dictionary<string,Interval>();
        var p=Prop(e,"pool");
        if(p.ValueKind==JsonValueKind.Object) foreach(var v in p.EnumerateObject())
            try { pool[v.Name]=ThinkingRange(v.Value); } catch(InvalidDataException) { warnings.Add("Invalid thinking interval: "+v.Name); }
        return new Thinking(policy,pool);
    }
    private static Interval ThinkingRange(JsonElement e)
    {
        var min=Prop(e,"min").TryInt()??500; var max=Prop(e,"max").TryInt()??4000;
        if(min<0||max<min) throw new InvalidDataException("Invalid thinking interval.");
        return new Interval(min,max);
    }
    private static Interval Range(JsonElement e)
    {
        int? min=null,max=null;
        if(e.ValueKind==JsonValueKind.Number) min=max=e.TryInt();
        else if(e.ValueKind==JsonValueKind.Array&&e.GetArrayLength()==2){ min=e[0].TryInt();max=e[1].TryInt(); }
        else if(e.ValueKind==JsonValueKind.Object){min=Prop(e,"min").TryInt();max=Prop(e,"max").TryInt();}
        if(min is null||max is null||min<=0||max<min) throw new InvalidDataException("Invalid time interval.");
        return new Interval(min.Value,max.Value);
    }
    private static JsonElement Prop(JsonElement e,string k)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(k,out var v)?v:default;
    private static string Str(JsonElement e,string k,string fallback)=>Prop(e,k) is { ValueKind: JsonValueKind.String } v?v.GetString()!:fallback;
    private static int Int(JsonElement e,string k,int fallback)=>Prop(e,k).TryInt()??fallback;
    private static bool Bool(JsonElement e,string k)=>Prop(e,k).ValueKind==JsonValueKind.True;
}
internal static class JsonExtensions
{
    internal static int? TryInt(this JsonElement e)=>e.ValueKind==JsonValueKind.Number&&e.TryGetInt32(out var v)?v:null;
}
