using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using CakePet.Core;
using MenuIcon=CakePet.Windows.NativeMenu.Symbol;
namespace CakePet.Windows;

internal static class HostProgram
{
    [STAThread]
    public static int Main(string[] args)
    {
        if(args.Length>0&&args[0] is "--framework-probe" or "--import-probe")return HostFrameworkProbe.Run(args);
        var root=Path.Combine(AppContext.BaseDirectory,"assets","default");
        if(args.Length>=2&&args[0]=="--package")root=Path.GetFullPath(args[1]);
        using var mutex=new Mutex(true,"Local\\CakePet.NativeHost",out bool first);
        if(!first){try{HostConnection.Call(new("open"));}catch(Exception){}return 0;}
        using var loop=new HostLoop();
        using var runtime=new ResidentHost(root,loop);
        runtime.Start();
        using var server=new HostServer(loop,runtime.Handle,snapshot:runtime.ReadSnapshot);
        return loop.Run();
    }
}
internal sealed partial class ResidentHost:IDisposable
{
    private readonly string defaultRoot;
    private readonly CatalogStorage storage;
    private RoleCatalog catalog=>storage.Catalog;
    private readonly HostLoop loop;
    private readonly List<PetWindow> pets=new();
    private readonly Dictionary<string,(RolePackage Pack,NativeSpriteCache Images)> packages=new(StringComparer.OrdinalIgnoreCase);
    private readonly FoodWorld world=new();
    private readonly Dictionary<FoodInstance,FoodWindow> foodWindows=new();
    private readonly ThinkingCoordinator thoughts=new();
    private readonly Dictionary<(ThinkingLocation Area,Guid Instance),ThinkingPresenter> presenters=new();
    private void ClearThoughts()
    {
        foreach(var view in presenters.Values)view.Dispose();
        presenters.Clear();
    }
    private readonly TypingThinking typing=new();
    private readonly TypingInput typingInput;
    private readonly TypingPause typingPause=new();
    private bool quietRequested;
    private readonly MouseInput mouseInput=new();
    private void SampleMouse(PetWindow[] live)
    {
        var requested=live.Any(p=>p.WantsQuiet);
        if(requested!=quietRequested){quietRequested=requested;SetTyping();}
        var age=typingPause.Age(clock.ElapsedMilliseconds);
        foreach(var pet in live)pet.UpdateTyping(age);
        mouseInput.Enable(live.Any(p=>p.WantsCues));
        var cue=mouseInput.Take();
        if(!live.Any(p=>p.WantsMouse||p.WantsGaze||p.WantsCues))return;
        var control=DesktopPlatform.ControlDown;
        if(control)cue=MouseCue.None;
        var cursor=DesktopPlatform.TryCursor();
        if(cue!=MouseCue.None&&cursor is Point p)
            foreach(var pet in live)
                if(pet.HandlesMouse(p)){cue=MouseCue.None;break;}
        foreach(var pet in live)
            {
                if(pet.WantsGaze)pet.ObserveCursor(control?null:cursor);
                if(pet.WantsMouse||pet.WantsCues)pet.SampleMouse(cursor,cue,control);
            }
    }
    private readonly RandomSchedule randomSchedule=new();
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private readonly bool probe;
    private long ticks;
    internal long TickCount=>ticks;
    private readonly NativeTray tray;
    private long lastTick,lastRandomCheck,lastTypingSave,lastThoughtPaint;
    private bool typingDirty,disposed;
    private RoleCatalog? cachedCatalog;
    private string? cachedCatalogJson;
    private void InvalidateCatalog()=>cachedCatalogJson=null;
    private string CatalogJson(){if(!ReferenceEquals(cachedCatalog,catalog)||cachedCatalogJson==null){cachedCatalog=catalog;cachedCatalogJson=JsonSerializer.Serialize(catalog,CoreJson.Default.RoleCatalog);}return cachedCatalogJson;}
    private HostReply? publishedSnapshot;
    private long lastSnapshotAt;
    private HostReply MakeSnapshot()=>new(true,null,pets.Select(p=>new LiveInstance(p.RoleId,p.InstanceId,p.InstanceNumber,p.CurrentScale,p.CurrentMonitorId,p.DebugWindowOpen)).ToArray(),world.Foods.Count,CatalogJson(),Environment.ProcessId,SnapshotTick:Environment.TickCount64);
    private HostReply PublishSnapshot(){var snapshot=MakeSnapshot();Volatile.Write(ref publishedSnapshot,snapshot);lastSnapshotAt=clock.ElapsedMilliseconds;return snapshot;}
    internal HostReply ReadSnapshot()=>Volatile.Read(ref publishedSnapshot)??throw new InvalidOperationException("常驻进程尚未初始化。");
    private readonly int homePalette;
    private Process? settingsProcess;
    private string Today()=>DateTime.Now.ToString("yyyy-MM-dd");
    public ResidentHost(string root,HostLoop loop,string? dataRoot=null,bool probe=false)
    {
        this.loop=loop;this.probe=probe;homePalette=probe?0:HomePalette.Choose();defaultRoot=root;storage=new(root,dataRoot:dataRoot);
        typingInput=new TypingInput(()=>{if(quietRequested)typingPause.Press(clock.ElapsedMilliseconds);if(catalog.Typing.Enabled&&catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None){typing.Press(clock.ElapsedMilliseconds,Today(),catalog.Typing);typingDirty=true;}});
        thoughts.Add(typing,location:()=>catalog.Typing.Location);thoughts.Policy=catalog.ThinkingPolicy;
        world.Spawned+=OnFoodSpawned;world.Removed+=OnFoodRemoved;
        tray=new NativeTray(Path.Combine(AppContext.BaseDirectory,"assets","CakePet.ico"),()=>OpenSettings(),a=>loop.Post(()=>Safe(a)),BuildTrayMenu,probe?new Guid("36fbddc0-3cd6-4e04-9349-c90700fb2140"):null,probe?"CakePet framework probe":"CakePet");
        loop.Tick+=Tick;
    }
    private void Safe(Action action){try{action();}catch(Exception e){if(probe)throw;ReportError("CakePet",e);}}
    private static void ReportError(string stage,Exception error)=>IpcLog.Write("host",null,stage,0,error);
    public void Start(){loop.IntervalMs=catalog.RefreshIntervalMs;ReloadTyping();if(catalog.AutoSummon&&catalog.Roles.FirstOrDefault() is RoleEntry r)Safe(()=>Summon(r));lastTick=clock.ElapsedMilliseconds;PublishSnapshot();}
    private void ReloadTyping(){typing.Restore(catalog.TypingDay,catalog.TypingToday,Today());typingDirty=false;SetTyping();}
    private void SetTyping(){try{typingInput.SetEnabled(quietRequested||catalog.Typing.Enabled&&catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None);}catch(Exception e){ReportError("无法启用打字统计",e);}}
    private void SaveTyping(){if(!typingDirty)return;catalog.TypingDay=typing.Day;catalog.TypingToday=typing.Today;storage.Save();InvalidateCatalog();typingDirty=false;lastTypingSave=clock.ElapsedMilliseconds;}
    private void Tick()
    {
        if(disposed)return;
        ticks++;
        var now=clock.ElapsedMilliseconds;var dt=Math.Clamp(now-lastTick,0,100);lastTick=now;
        if(launching||exitRequested)CheckSettings(now);
        if(now-lastRandomCheck>=1000){lastRandomCheck=now;foreach(var entry in catalog.Roles.Where(r=>pets.Any(p=>p.RoleId==r.Id)).ToArray())if(randomSchedule.Due(entry.Id,entry.Settings.RandomMode,now)){catalog.Update(entry with{Settings=entry.Settings.RandomMode.Apply(entry.Settings,Random.Shared)});ApplyRunning(catalog.Roles.Single(r=>r.Id==entry.Id));storage.Save();InvalidateCatalog();}}
        world.Advance(dt);var live=pets.ToArray();SampleMouse(live);foreach(var pet in live)pet.Step(dt);world.UpdateInteractions();foreach(var pet in live)pet.Render();foreach(var food in foodWindows.Values.ToArray())food.Render();
        if(catalog.Typing.Enabled&&catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None){if(typing.RollDay(Today()))typingDirty=true;typing.Advance(now);if(typingDirty&&now-lastTypingSave>=5000)SaveTyping();}
        if(now-lastSnapshotAt>=250&&(probe||settingsProcess is {HasExited:false}))PublishSnapshot();
        // Physics and movement follow the configured interval; text layout has its own deadline.
        if(now-lastThoughtPaint<16)return;
        lastThoughtPaint=now;
        if(catalog.ThinkingPolicy==ThinkingDisplayPolicy.None)return;
        var visible=pets.Where(p=>!string.IsNullOrWhiteSpace(p.VisibleThought)).ToArray();
        bool typed=!typing.Suppressed&&typing.CurrentText!=null;
        if(visible.Length==0&&!typed&&presenters.Count==0)return;
        var messages=new Dictionary<(ThinkingLocation,Guid),List<ThoughtMessage>>();
        void Add(ThinkingLocation area,Guid instance,ThoughtMessage message)
        {
            var key=(area,area==ThinkingLocation.BelowPet?instance:Guid.Empty);
            if(!messages.TryGetValue(key,out var list))messages[key]=list=new();
            list.Add(message);
            if(!presenters.ContainsKey(key))presenters[key]=new();
        }
        foreach(var pet in visible)
        {
            long order=thoughts.Order(pet.Engine.Role.Thoughts);
            Add(pet.ThoughtLocation,pet.InstanceId,new(pet.InstanceId+":"+order,pet.RoleName,pet.VisibleThought!,pet.ThoughtStyle,order));
        }
        if(typed)Add(catalog.Typing.Location,Guid.Empty,new("typing","打字统计",typing.CurrentText!,catalog.Typing.Style,thoughts.Order(typing)));
        foreach(var (key,view) in presenters.ToArray())
        {
            var owner=key.Area==ThinkingLocation.BelowPet?pets.FirstOrDefault(p=>p.InstanceId==key.Instance&&p.ThoughtLocation==key.Area):null;
            if(key.Area!=ThinkingLocation.BelowPet||owner!=null)
            {
                view.Render(messages.GetValueOrDefault(key)??[],key.Area,catalog.ThinkingPolicy,owner);
                if(!view.Empty)continue;
            }
            presenters.Remove(key);view.Dispose();
        }
    }
    private (RolePackage Pack,NativeSpriteCache Images) GetPack(Guid id)
    {
        var root=storage.Resolve(catalog.Packs.Single(p=>p.Id==id));
        if(!packages.TryGetValue(root,out var pair)){var pack=RolePackage.Load(root,GdiImageCache.IsReadable);pair=(pack,new NativeSpriteCache(pack));packages[root]=pair;}return pair;
    }
    private (RolePackage Pack,NativeSpriteCache Images) GetRolePack(RoleEntry entry)
    {
        if(string.IsNullOrEmpty(entry.Look))return GetPack(entry.PackId);
        var root=storage.Resolve(catalog.Packs.Single(p=>p.Id==entry.PackId));
        var key=root+"|"+entry.Id;
        if(!packages.TryGetValue(key,out var pair)){
            var pack=RoleLook.Load(root,entry,storage.Extras(entry),GdiImageCache.IsReadable);
            packages[key]=pair=(pack,new NativeSpriteCache(pack));
        }
        return pair;
    }
    private void ReleaseUnused(){foreach(var key in packages.Keys.ToArray())if(!pets.Any(p=>ReferenceEquals(p.NativeImages,packages[key].Images))){packages[key].Images.Dispose();packages.Remove(key);}}
    private void OnFoodSpawned(FoodInstance food)
    {
        var owner=pets.FirstOrDefault(p=>p.Engine==food.Owner);if(owner==null){world.Remove(food);return;}
        try{var window=new FoodWindow(world,food,owner.NativeImages,owner.NativeImages.GetFoodVisual(food.StartMode,food.ArtOverride));foodWindows.Add(food,window);window.Show();}
        catch(Exception e){world.Remove(food);if(probe)throw;ReportError("无法显示食物",e);}
    }
    private void OnFoodRemoved(FoodInstance food){if(foodWindows.Remove(food,out var window))window.CloseFromWorld();}
    private void ApplyRunning(RoleEntry entry){var group=pets.Where(p=>p.RoleId==entry.Id).ToArray();for(int i=0;i<group.Length;i++){group[i].RoleName=entry.Name;group[i].ApplySettings(entry.Settings,i==0,catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None,catalog.FeatureLimits);}thoughts.Reconcile();}
    private void ChangeRole(Guid id,Func<RoleSettings,RoleSettings> change){var r=catalog.Roles.Single(x=>x.Id==id);catalog.Update(r with{Settings=change(r.Settings)});storage.Save();InvalidateCatalog();ApplyRunning(catalog.Roles.Single(x=>x.Id==id));}
    private void RestoreInput()=>SetGlobalLimit(RoleMenus.Switches[0],false);
    private void SetGlobalLimit(RoleMenus.Feature feature,bool allowed)
    {
        var next=feature.SetLimit(catalog.FeatureLimits,allowed);
        if(next==catalog.FeatureLimits)return;
        var prior=catalog.FeatureLimits;catalog.FeatureLimits=next;try{storage.Save();}catch{catalog.FeatureLimits=prior;throw;}InvalidateCatalog();
        foreach(var entry in catalog.Roles.Where(r=>pets.Any(p=>p.RoleId==r.Id)).ToArray())ApplyRunning(entry);
    }
    // For recalled roles read package metadata only; do not allocate native image caches.
    private RolePackage? MenuPack(RoleEntry entry)
    {
        try
        {
            var root=storage.Resolve(catalog.Packs.Single(p=>p.Id==entry.PackId));
            var key=string.IsNullOrEmpty(entry.Look)?root:root+"|"+entry.Id;
            return packages.TryGetValue(key,out var pair)?pair.Pack:RoleLook.Load(root,entry,storage.Extras(entry));
        }
        catch(Exception){return null;}
    }
    private IReadOnlyList<NativeMenu.Item> BuildRoleMenu(Guid id,PetWindow? instance=null,RolePackage? pack=null)
    {
        var entry=catalog.Roles.Single(r=>r.Id==id);
        var live=pets.Where(p=>p.RoleId==id).OrderBy(p=>p.InstanceNumber).ToArray();
        var affected=instance==null?live:new[]{instance};
        return RoleMenus.Build(entry.Settings,catalog.FeatureLimits,pack??MenuPack(entry),live,instance,
            ()=>Summon(catalog.Roles.Single(r=>r.Id==id)),()=>Recall(id),()=>OpenSettings(id),patch=>ChangeRole(id,patch),
            ()=>{foreach(var p in affected)world.Clear(p.Engine);},
            affected.Any(p=>world.Foods.Any(f=>f.Owner==p.Engine)),catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None);
    }
    private IReadOnlyList<NativeMenu.Item> BuildTrayMenu()
    {
        var roles=catalog.Roles.ToArray();
        var counts=pets.GroupBy(p=>p.RoleId).ToDictionary(g=>g.Key,g=>g.Count());
        NativeMenu.Item Group(string title,bool active)
        {
            var group=roles.Where(r=>counts.ContainsKey(r.Id)==active).Select(r=>{
                int n=counts.GetValueOrDefault(r.Id);
                return new NativeMenu.Item(r.Name+(n>1?$"  × {n}":""),Lazy:()=>BuildRoleMenu(r.Id),Icon:MenuIcon.Pet);
            }).ToArray();
            return new($"{title}  {group.Length}",Enabled:group.Length>0,Children:group,Icon:active?MenuIcon.Sun:MenuIcon.Moon);
        }
        var items=new List<NativeMenu.Item>{
            new("打开首页",()=>OpenSettings(),Icon:MenuIcon.Home),new("软件设置",()=>OpenSettings(global:true),Icon:MenuIcon.Gear),new(null),
            Group("已召唤",true),Group("未召唤",false),new(null),
            new("召唤全部",()=>{foreach(var r in catalog.Roles.ToArray())Summon(r);},roles.Length>0,Icon:MenuIcon.Sun),
            new("归位全部",()=>{foreach(var p in pets.ToArray())p.ReturnHome();},pets.Count>0,Icon:MenuIcon.Home),
            new("召回全部",()=>Recall(null),pets.Count>0,Icon:MenuIcon.Moon),new(null)};
        var gates=new List<NativeMenu.Item>();
        foreach(var feature in RoleMenus.Switches)
        {
            bool allowed=feature.Allowed(catalog.FeatureLimits);
            gates.Add(new(feature.Name,()=>SetGlobalLimit(feature,!allowed),true,allowed));
        }
        items.Add(new("功能总开关",Children:gates,Icon:MenuIcon.Switch));items.Add(new("恢复全部点击",RestoreInput,catalog.FeatureLimits.ClickThrough,Icon:MenuIcon.Pointer));items.Add(new("清理桌面",Icon:MenuIcon.Clean,Children:new NativeMenu.Item[]{new("清除全部食物",()=>world.Clear(),world.Foods.Any()),new("清除全部定格",()=>{foreach(var p in pets)p.ClearFreezes();},pets.Any(p=>p.HasFreezes))}));items.Add(new(null));items.Add(new("退出 CakePet",RequestExit,Icon:MenuIcon.Exit));return items;
    }
    private void Recall(Guid? id){foreach(var pet in pets.Where(p=>id==null||p.RoleId==id).ToArray())pet.Close();ReleaseUnused();}
    private CakePet.Core.Point[] CurrentAnchors(Guid roleId)=>pets.Where(p=>p.RoleId==roleId)
        .OrderBy(p=>p.InstanceNumber).Select(p=>p.Engine.AnchorWorld).ToArray();
    private void Summon(RoleEntry entry,CakePet.Core.Point[]? anchors=null)
    {
        var pair=GetRolePack(entry);var settings=entry.Settings.Normalize();
        var existing=pets.Where(p=>p.RoleId==entry.Id).ToList();var created=new List<PetWindow>();
        while(existing.Count>settings.Count){var last=existing[^1];existing.RemoveAt(existing.Count-1);last.Close();}
        while(existing.Count<settings.Count)
        {
            var role=new RoleRuntime(pair.Pack,probe?new Random(1234+existing.Count):null);var pet=new PetWindow(role,pair.Images,pets.Count,world,entry.Id,existing.Count+1){RoleName=entry.Name,CaptureMotion=mouseInput.Capture};
            pet.BuildContextMenu=()=>BuildRoleMenu(entry.Id,pet);pet.OpenSettings+=id=>OpenSettings(id);pet.ChangeSettings+=ChangeRole;pet.RecallRole+=id=>Recall(id);
            pet.ClearRoleFood+=id=>{foreach(var p in pets.Where(p=>p.RoleId==id).ToArray())world.Clear(p.Engine);};
            pets.Add(pet);existing.Add(pet);world.Add(pet.Engine,entry.Id);role.Thoughts.Enabled=settings.Thinking&&catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None;thoughts.Add(role.Thoughts,pet.InstanceId,()=>pet.ThoughtLocation);
            pet.Closed+=(_,_)=>{world.Remove(pet.Engine);thoughts.Remove(role.Thoughts);pets.Remove(pet);if(!pets.Any(p=>p.RoleId==entry.Id))randomSchedule.Forget(entry.Id);};
            created.Add(pet);
        }
        for(int i=0;i<existing.Count;i++)existing[i].ApplySettings(settings,i==0,catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None,catalog.FeatureLimits);
        foreach(var pet in created){
            int i=pet.InstanceNumber-1;
            if(anchors!=null&&i>=0&&i<anchors.Length)pet.Engine.OffsetInitialPosition(anchors[i]-pet.Engine.AnchorWorld);
            else if(catalog.SummonPosition=="random")pet.Engine.RandomizeInitialPosition();
            pet.Show();
        }
    }
    private void OpenSettings(Guid? id=null,bool global=false)
    {
        PublishSnapshot();
        if(exitRequested)return;
        if(settingsProcess is {HasExited:false}){
            AllowSetForegroundWindow(settingsProcess.Id);
            HostConnection.SignalSettings(id,global);return;
        }
        requestedRole=id;requestedGlobal=global;
        if(guide!=null){nextCheck=0;return;}
        settingsProcess?.Dispose();settingsProcess=null;
        session?.Dispose();session=null;
        if(!probe)try{File.Delete(HostConnection.SettingsSignalPath);}catch(IOException){}catch(UnauthorizedAccessException){}
        var path=Path.Combine(AppContext.BaseDirectory,"settings","CakePet.exe");
        BeginWelcome();
        if(!File.Exists(path)||!File.Exists(Path.ChangeExtension(path,".dll"))||!File.Exists(Path.ChangeExtension(path,".runtimeconfig.json")))
        {
            ShowGuide(RuntimeGuide.Incomplete);return;
        }
        if(!DesktopRuntime.Installed()){ShowGuide(RuntimeGuide.Missing);return;}
        var info=new ProcessStartInfo(path){UseShellExecute=false};info.ArgumentList.Add("--settings-client");if(id.HasValue)info.ArgumentList.Add(id.Value.ToString());else if(global)info.ArgumentList.Add("global");
        info.Environment["DOTNET_DISABLE_GUI_ERRORS"]="1";
        info.Environment[HomePalette.Variable]=homePalette.ToString();
        var token=Guid.NewGuid();
        info.ArgumentList.Add("--session="+token.ToString("N"));
        if(probe&&fixtureId is {} fixture)info.ArgumentList.Add("--fixture="+fixture.ToString("N"));
        session=new SettingsSession(token);
        try{settingsProcess=Process.Start(info)??throw new IOException("无法启动设置");}
        catch(Exception e){ReportError("settings",e);ShowGuide(RuntimeGuide.Incomplete);}
    }
    internal Dictionary<string,object?> Sample(string phase)=>MemoryDiagnostics.Sample(phase,new(){["ticks"]=ticks,["intervalMs"]=loop.IntervalMs,["trayRegistered"]=tray.Registered,["pets"]=pets.Count,["foodWindows"]=foodWindows.Count,["settingsOpen"]=settingsProcess is {HasExited:false},["loadedPackages"]=packages.Count,["imageCacheBytes"]=0L,["foodCacheBytes"]=0L,["nativeCacheBytes"]=packages.Values.Sum(p=>p.Images.Bytes)});
    // Only host-owned counters are sampled here; OS process statistics are read in settings.
    private string DiagnosticCounters()
    {
        var gc=GC.GetGCMemoryInfo();
        return MemoryDiagnostics.ToJson(new(){["pid"]=Environment.ProcessId,["runtime"]=System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported?"JIT":"NativeAOT",["managedLiveBytes"]=GC.GetTotalMemory(false),["gcHeapBytes"]=gc.HeapSizeBytes,["gcCommittedBytes"]=gc.TotalCommittedBytes,["pets"]=pets.Count,["foodWindows"]=foodWindows.Count,["settingsOpen"]=settingsProcess is {HasExited:false},["loadedPackages"]=packages.Count,["imageCacheBytes"]=0L,["foodCacheBytes"]=0L,["nativeCacheBytes"]=packages.Values.Sum(p=>p.Images.Bytes),["ticks"]=ticks,["intervalMs"]=loop.IntervalMs});
    }
    private static bool SameRole(RoleEntry a,RoleEntry b)=>a==b||JsonSerializer.Serialize(a,CoreJson.Default.RoleEntry)==JsonSerializer.Serialize(b,CoreJson.Default.RoleEntry);
    // Host is the runtime owner. UI writes the catalog atomically, then asks host to reconcile.
    private void ReloadCatalog(bool reloadAssets,RoleCatalog? replacement=null)
    {
        SaveTyping();
        var oldPolicy=catalog.ThinkingPolicy;var oldLimits=catalog.FeatureLimits;
        var old=catalog.Roles.ToDictionary(r=>r.Id);var oldPacks=catalog.Packs.ToDictionary(p=>p.Id);
        var active=pets.Select(p=>p.RoleId).Distinct().ToArray();
        if(replacement!=null)storage.Commit(replacement);else storage.Reload();InvalidateCatalog();
        loop.IntervalMs=catalog.RefreshIntervalMs;thoughts.Policy=catalog.ThinkingPolicy;SetTyping();
        if(catalog.ThinkingPolicy==ThinkingDisplayPolicy.None||!catalog.Typing.Enabled){typing.Stop();if(catalog.ThinkingPolicy==ThinkingDisplayPolicy.None)ClearThoughts();}
        foreach(var id in active)
        {
            try{
            var next=catalog.Roles.FirstOrDefault(r=>r.Id==id);
            if(next==null){Recall(id);continue;}
            bool changed=reloadAssets||!old.TryGetValue(id,out var before)||before.PackId!=next.PackId||before.Look!=next.Look||before.LookAssets!=next.LookAssets||!oldPacks.TryGetValue(next.PackId,out var oldPack)||oldPack!=catalog.Packs.Single(p=>p.Id==next.PackId);
            if(changed){var positions=CurrentAnchors(id);Recall(id);Summon(next,positions);}
            else if(pets.Count(p=>p.RoleId==id)!=next.Settings.Count)Summon(next);
            else if(oldLimits!=catalog.FeatureLimits||oldPolicy!=catalog.ThinkingPolicy||!old.TryGetValue(id,out var prior)||!SameRole(prior,next))ApplyRunning(next);
            }catch(Exception e){ReportError("角色更新失败",e);}
        }
        thoughts.Reconcile();ReleaseUnused();
    }
    private void RegisterPack(PackEntry entry,Guid? roleId)
    {
        if(entry.Id==Guid.Empty||entry.Directory!=entry.Id.ToString("N")||string.IsNullOrWhiteSpace(entry.Name))throw new InvalidDataException("无效素材包记录。");
        var existing=catalog.Packs.FirstOrDefault(p=>p.Id==entry.Id);
        if(existing!=null){if(existing!=entry)throw new InvalidDataException("素材包标识冲突。");return;}
        var path=storage.Resolve(entry);
        if(!File.Exists(Path.Combine(path,"modes.jsonc")))throw new InvalidDataException("素材包目录不存在。");
        if(roleId is Guid target)
        {
            SaveTyping();
            var next=RoleCatalog.Parse(CatalogJson());
            next.RegisterForRole(entry,target);
            ReloadCatalog(false,next);
            return;
        }
        catalog.Packs.Add(entry);
        try{storage.Save();}catch{catalog.Packs.Remove(entry);throw;}
        InvalidateCatalog();
    }
    public HostReply Handle(HostRequest req)
    {
        switch(req.Command)
        {
            case "open":OpenSettings(req.RoleId);break;
            case "diagnostics":return new(true,null,Array.Empty<LiveInstance>(),0,DiagnosticCounters(),Environment.ProcessId);
            case "debug-snapshot":
                var debugPet=pets.FirstOrDefault(p=>p.InstanceId==req.InstanceId&&p.RoleId==req.RoleId);
                return new(true,null,Array.Empty<LiveInstance>(),0,HostPid:Environment.ProcessId,DebugSnapshot:debugPet?.CaptureDebugSnapshot());
            case "snapshot":break;
            case "set-global-limit":
                var feature=RoleMenus.Switches.SingleOrDefault(f=>f.Name==req.Feature)??throw new InvalidDataException("未知全局功能。");
                SetGlobalLimit(feature,req.Allowed??throw new InvalidDataException("缺少开关状态。"));break;
            case "register-pack":RegisterPack(req.Pack??throw new InvalidDataException("缺少素材包记录。"),req.RoleId);break;
            case "reload-pack":
                var pack=catalog.Packs.Single(p=>p.Id==req.Pack!.Id);
                var updated=RolePackage.Load(storage.Resolve(pack));
                var affected=catalog.Roles.Where(r=>r.PackId==pack.Id&&pets.Any(p=>p.RoleId==r.Id)).ToArray();
                var index=catalog.Packs.IndexOf(pack);catalog.Packs[index]=pack with{Name=updated.Name};
                try{storage.Save();}catch{catalog.Packs[index]=pack;throw;}
                InvalidateCatalog();
                var anchors=affected.ToDictionary(r=>r.Id,r=>CurrentAnchors(r.Id));
                foreach(var role in affected)Recall(role.Id);
                foreach(var role in affected)Summon(role,anchors[role.Id]);
                break;
            case "save-catalog":
                SaveTyping();
                var merged=CatalogMerge.Merge(req.Baseline??throw new InvalidDataException(),req.Catalog??throw new InvalidDataException(),CatalogJson());
                ReloadCatalog(false,merged);break;
            case "reload":ReloadCatalog(false);break;
            case "reload-assets":ReloadCatalog(true);break;
            case "summon":if(req.RoleId is Guid id)Summon(catalog.Roles.Single(r=>r.Id==id));else foreach(var r in catalog.Roles.ToArray())Summon(r);break;
            case "recall":Recall(req.RoleId);break;
            case "home":foreach(var p in pets.Where(p=>req.RoleId==null||p.RoleId==req.RoleId))p.Engine.ReturnHome();break;
            case "restore-input":RestoreInput();break;
            case "clear-food":world.Clear();break;
            case "clear-freezes":foreach(var p in pets)p.ClearFreezes();break;
            case "debug-instance":pets.FirstOrDefault(p=>p.InstanceId==req.InstanceId&&p.RoleId==req.RoleId)?.ToggleDebug();break;
            case "scale":pets.FirstOrDefault(p=>p.InstanceId==req.InstanceId)?.SetInstanceScale(req.Scale??.5);break;
            case "shutdown":loop.Post(loop.Stop);break;
            default:throw new InvalidOperationException("Unknown command: "+req.Command);
        }
        var snapshot=PublishSnapshot();
        // Runtime controls do not need the complete settings catalog in their IPC reply.
        // Keep it in the shared snapshot for normal polling, but avoid serializing and
        // copying it on every summon, home, recall, debug, and scale command.
        return req.Command is "save-catalog" or "set-global-limit" or "register-pack" or "reload-pack" or "reload" or "reload-assets"
            ?snapshot:snapshot with{Catalog=null};
    }
    internal void ConfigureProbe(int count,int interval)
    {
        catalog.AutoSummon=false;catalog.RefreshIntervalMs=Math.Clamp(interval,1,50);
        catalog.Typing=new TypingSettings{Enabled=false};
        // Same default settings, same assets and same engine for both compiler variants.
        catalog.ThinkingPolicy=ThinkingDisplayPolicy.Latest;
        if(catalog.Roles.FirstOrDefault() is not RoleEntry role)throw new InvalidDataException("Probe package missing");
        catalog.Update(role with{Settings=role.Settings with{Count=Math.Max(1,count)}});
        storage.Save();InvalidateCatalog();Start();
        if(count>0)Summon(catalog.Roles[0]);
        PublishSnapshot();
    }
    public void Dispose()
    {
        if(disposed)return;disposed=true;loop.Tick-=Tick;SaveTyping();typingInput.Dispose();mouseInput.Dispose();world.Clear();Recall(null);ClearThoughts();tray.Dispose();download?.Cancel();welcome?.Dispose();session?.Dispose();settingsProcess?.Dispose();
    }
}
