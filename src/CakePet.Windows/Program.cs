using System.IO;
using System.Diagnostics;
using System.Windows.Threading;
using System.Windows;
using System.Windows.Controls;
using CakePet.Core;
using Microsoft.Win32;
using System.Reflection;

namespace CakePet.Windows;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Render directly without launching the tray, settings or full asset validation.
        if(args.Length==4&&args[0]=="--cat-preview")
        {
            var previewPack=RolePackage.Load(Path.GetFullPath(args[1]),WpfImageCache.IsReadable);
            CatSheet.Preview(previewPack,args[2],args[3]);
            return 0;
        }
        if(args.Length>0&&args[0]=="--memory-probe")return WpfMemoryProbe.Run(args);
        var root=Path.Combine(AppContext.BaseDirectory,"assets","default");
        if(args.Length>=2&&args[0] is "--package" or "--validate-assets")root=Path.GetFullPath(args[1]);
        if(args.Length>0&&args[0]=="--validate-assets")
        {
            var pack=RolePackage.Load(root,WpfImageCache.IsReadable);
            if(pack.Warnings.Count>0)throw new InvalidDataException(string.Join(Environment.NewLine,pack.Warnings));
            var cache=new WpfImageCache(pack);
            if(args.Length==2&&pack.Id=="baisu-rig"&&pack.Profiles.Choices.Count>0)
                PackageEditorPage.ValidateRolePanels(root);
            if(args.Length==4 && args[2]=="--pose-sheet")
            {
                CatSheet.Write(pack,args[3]);
                if(pack.Id=="baisu-rig")PackageEditorPage.ValidateEyePanel(root);
            }
            foreach(var mode in pack.Modes.Values)foreach(var frame in mode.Frames)
                if(cache.Get(frame).PixelWidth<=0)throw new InvalidDataException(frame.Resource);
            foreach(var id in pack.Candidates("feed/food"))
            {var visual=cache.GetFoodVisual(id);if(visual.Frames.Count==0||visual.Width<=0||visual.Height<=0)throw new InvalidDataException(id);}
            cache.Clear();
            if(cache.CachedImageBytes!=0||cache.CachedFoodBytes!=0)throw new InvalidDataException("Image cache did not release entries.");
            var firstFrame=pack.Modes.Values.First().Frames[0];
            var bitmap=cache.Get(firstFrame);
            if(bitmap.PixelWidth<=0||!ReferenceEquals(bitmap,cache.Get(firstFrame)))throw new InvalidDataException("Image cache reload failed.");
            return 0;
        }
        if(args.Length==0||args[0]!="--settings-client")
        {
            var executable=Path.Combine(AppContext.BaseDirectory,"..","CakePet.exe");
            if(File.Exists(executable))Process.Start(new ProcessStartInfo(executable){UseShellExecute=true});
            else NativeMessage.Show("请从完整发布包启动 CakePet.exe。","CakePet");
            return 0;
        }
        root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","assets","default"));
        if(Guid.TryParseExact(args.FirstOrDefault(a=>a.StartsWith("--fixture="))?[10..],"N",out var test))
            HostConnection.Fixture=test;
        using var mutex=new System.Threading.Mutex(true,"Local\\CakePet.Settings"+HostConnection.Fixture?.ToString("N"),out bool first);
        if(!first)return 0;
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        Launcher? launcher=null;
        using var startupCancel=new CancellationTokenSource();
        var key=args.FirstOrDefault(a=>a.StartsWith("--session="));
        using var session=Guid.TryParse(key?[10..],out var channelId)?new SettingsSession(channelId):null;
        var wake=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
        Window? errorWindow=null;
        void Abort()
        {
            startupCancel.Cancel();wake.Stop();app.Shutdown();
        }
        wake.Tick+=async(_,_)=>{
            if(session==null)return;
            if(session.CancelStartup.WaitOne(0)&&launcher==null){Abort();return;}
            if(!session.Quit.WaitOne(0))return;
            if(launcher==null){Abort();return;}
            wake.Stop();
            bool closed=false;
            session.Deciding.Set();
            try{closed=await launcher.TryQuitAsync();}
            catch(Exception e){IpcLog.Write("settings",null,"quit",0,e);}
            finally{if(!closed){session.Blocked.Set();wake.Start();}session.Deciding.Reset();}
        };
        if(session!=null)wake.Start();
        async Task Connect()
        {
            try
            {
                var initial=await HostConnection.CallAsync(new("snapshot"),cancellation:startupCancel.Token);
                if(startupCancel.IsCancellationRequested)return;
                if(session!=null&&(session.CancelStartup.WaitOne(0)||session.Quit.WaitOne(0))){Abort();return;}
                launcher=new Launcher(root,initial);
                launcher.StartResident();
                if(args.Length>1&&Guid.TryParse(args[1],out var role))launcher.OpenRole(role);
                else if(args.Length>1&&args[1]=="global")launcher.OpenGlobalSettings();else launcher.ShowLauncher();
                errorWindow?.Close();
                app.Dispatcher.BeginInvoke(new Action(()=>session?.Ready.Set()),DispatcherPriority.Loaded);
            }
            catch(OperationCanceledException) when(startupCancel.IsCancellationRequested){}
            catch(Exception e)
            {
                if(startupCancel.IsCancellationRequested)return;
                IpcLog.Write("settings",null,"start",0,e);
                launcher?.Dispose();launcher=null;
                if(HostConnection.Fixture!=null){app.Shutdown(1);return;}
                session?.Ready.Set();
                if(errorWindow==null)
                {
                    var card=new StackPanel{Margin=new Thickness(22)};
                    card.Children.Add(Ui.Text("暂时无法连接桌宠",19));
                    card.Children.Add(Ui.Text("请确认 CakePet 仍在托盘运行，再试一次。",13,true));
                    var retry=Ui.Button("重试",()=>{},true);retry.Margin=new Thickness(0,16,0,0);
                    retry.Click+=async(_,_)=>{retry.IsEnabled=false;await Connect();retry.IsEnabled=true;};
                    card.Children.Add(retry);
                    errorWindow=new Window{Title="CakePet",Width=380,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
                        Background=Ui.Brush("Canvas"),WindowStartupLocation=WindowStartupLocation.CenterScreen};
                    AppWindowFrame.Attach(errorWindow,card);
                    errorWindow.Closed+=(_,_)=>{if(launcher==null)Abort();};errorWindow.Show();
                }
            }
        }
        app.Dispatcher.BeginInvoke(new Action(async()=>await Connect()),DispatcherPriority.Background);
        try{return app.Run();}finally{launcher?.Dispose();}
    }
}

internal sealed partial class Launcher : IDisposable
{
    private readonly string defaultRoot;
    private readonly CatalogStorage storage;
    private RoleCatalog catalog=>storage.Catalog;
    private Window? window;
    internal Dispatcher Dispatcher {get;}=System.Windows.Threading.Dispatcher.CurrentDispatcher;
    private bool IsVisible=>window is {IsVisible:true} visible&&visible.WindowState!=WindowState.Minimized;
    private WrapPanel roleCards=null!;
    private ContentControl navigationHost=null!;
    private Grid launcherLayers=null!;
    private RoleSettingsPage? CurrentSettings=>navigationHost?.Content as RoleSettingsPage??(navigationHost?.Content as PackageEditorPage)?.SettingsPage;
    private FrameworkElement? homeShell;private Action? openGlobalPage;
    private FrameworkElement? materialShell,globalShell;
    private readonly DispatcherTimer saveTimer=new(){Interval=TimeSpan.FromMilliseconds(180)};
    private bool dirty,saving,commandBusy;
    private Task? pendingSave;
    private Task commandTail=Task.CompletedTask;
    private int queuedCommands;
    private int saveFailures;
    private long nextSaveAt;
    private void QueueSave(){commandRevision++;dirty=true;saveFailures=0;nextSaveAt=0;saveTimer.Stop();saveTimer.Start();}
    private async Task SavePendingAsync()
    {
        if(saving||commandBusy||!dirty||shuttingDown)return;
        saving=true;storage.AsyncSaveInFlight=true;saveTimer.Stop();
        long revision=commandRevision;
        try
        {
            var request=storage.CaptureSave();
            var reply=await HostConnection.CallAsync(request);
            dirty=storage.CompleteSave(request,reply);
            saveFailures=0;nextSaveAt=0;
            if(revision==commandRevision){UpdateLive(reply);SyncGlobalControls();}
            syncNotice=null;Refresh();
        }
        catch(Exception e)
        {
            // Preserve unsaved edits, but do not make unrelated runtime commands wait for a failed save.
            dirty=true;saveFailures++;nextSaveAt=clock.ElapsedMilliseconds+Math.Min(10000,1000*saveFailures);
            LogSyncError("save-catalog",e);syncNotice="设置尚未同步，将自动重试。";Refresh();
        }
        finally{storage.AsyncSaveInFlight=false;saving=false;if(dirty&&!shuttingDown)saveTimer.Start();}
    }
    private void StartSave()
    {
        if(saving||commandBusy||!dirty||clock.ElapsedMilliseconds<nextSaveAt)return;
        pendingSave=SavePendingAsync();
    }
    private async Task WaitForPendingSave(){if(pendingSave!=null)await pendingSave;}
    // Called only by the serialized command queue, after any ordinary save has completed.
    private async Task SaveStrictAsync()
    {
        if(!dirty)return;
        var request=storage.CaptureSave();
        var reply=await HostConnection.CallAsync(request);
        dirty=storage.CompleteSave(request,reply);
        saveFailures=0;nextSaveAt=0;UpdateLive(reply);SyncGlobalControls();
    }
    private Task RunDataOperationAsync(Func<CatalogStorage,string?> operation,bool returnHome=false)
    {
        if(shuttingDown||closingRequested)return Task.CompletedTask;
        var previous=commandTail;queuedCommands++;commandBusy=true;commandRevision++;saveTimer.Stop();
        return commandTail=ExecuteDataOperationAsync(previous,operation,returnHome);
    }
    private async Task ExecuteDataOperationAsync(Task previous,Func<CatalogStorage,string?> operation,bool returnHome)
    {
        try
        {
            await previous;await WaitForPendingSave();
            dataOperationActive=true;navigationHost.IsEnabled=false;
            await SaveStrictAsync();
            if(dirty)throw new InvalidOperationException("设置仍有待同步的修改，请重试。");
            var live=await HostConnection.CallAsync(new("snapshot"));
            if(IsStale(live))throw new IOException("常驻进程状态尚未更新，请稍后重试。");
            AcceptCommand(live);
            var initial=storage.CaptureSave().Catalog!;
            var result=await Task.Run(()=>{
                var worker=new CatalogStorage(defaultRoot,true,initialCatalog:initial);
                var message=operation(worker);
                return (Message:message,Catalog:worker.CaptureSave().Catalog!);
            });
            storage.Adopt(result.Catalog);
            if(returnHome){ReleaseLauncherUi();ShowLauncher();}else RefreshCards();
            operationNotice=null;syncNotice=null;Refresh();
            if(result.Message!=null&&!closingRequested)ShowMessage(result.Message,"CakePet");
        }
        catch(Exception e){LogSyncError("data-operation",e);operationNotice="数据操作未完成："+e.Message;Refresh();}
        finally
        {
            dataOperationActive=false;
            if(navigationHost!=null&&!closingRequested)navigationHost.IsEnabled=true;
            commandBusy=--queuedCommands>0;if(!commandBusy&&dirty&&!shuttingDown)saveTimer.Start();
        }
    }
    private void SyncGlobalControls()
    {
        foreach(var sync in globalGateRefresh)sync();
        if(CurrentSettings is {} rolePage)rolePage.RefreshGlobalLimits();
    }
    private WrapPanel packCards=null!;
    private readonly List<LivePet> pets=new();
    private int foodCount;
    private long lastPoll,lastActivation;
    private bool polling,hostExitNotified;
    private int pollFailures;
    private long nextPollAt,commandRevision;
    private string? syncNotice,operationNotice;
    private readonly Dictionary<string,long> lastLog=new();
    private readonly Dictionary<string,(RolePackage Pack,WpfImageCache Images)> packages=new(StringComparer.OrdinalIgnoreCase);
    private readonly RandomSchedule randomSchedule=new();
    private void ChangeTyping(Func<TypingSettings,TypingSettings> patch){catalog.Typing=patch(catalog.Typing).Normalize();QueueSave();}
    private readonly DispatcherTimer timer=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(16)};
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private long lastTick;
    private void UpdateTickRate(){if(!shuttingDown&&started&&!timer.IsEnabled)timer.Start();}
    private bool shuttingDown,started,closingRequested,closeApproved,dataOperationActive;
    private string Version=>typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion??"dev";
    private TextBlock? status;
    private readonly List<Action> globalGateRefresh=new();
    public Launcher(string root,HostReply initial)
    {
        defaultRoot=root;storage=new CatalogStorage(root,true,dataRoot:HostConnection.Fixture is {} test?HostConnection.FixtureRoot(test):null,initialCatalog:initial.Catalog);
        UpdateLive(initial);
        saveTimer.Tick+=(_,_)=>StartSave();
        timer.Tick+=(_,_)=>Tick();
    }
    public void Dispose()
    {
        if(shuttingDown)return;shuttingDown=true;saveTimer.Stop();timer.Stop();
        foreach(var pair in packages.Values)pair.Images.Clear();packages.Clear();
    }
    private void UpdateLive(HostReply reply)
    {
        var existing=pets.ToDictionary(x=>x.InstanceId);pets.Clear();
        foreach(var data in reply.Instances){if(!existing.TryGetValue(data.InstanceId,out var pet))pet=new LivePet(data);else pet.Update(data);pets.Add(pet);}
        foodCount=reply.FoodCount;
        if(navigationHost?.Content is PackageEditorPage current)current.RefreshSummon();
    }
    private void AcceptCommand(HostReply reply)
    {
        UpdateLive(reply);
        if(reply.Catalog!=null)
        {
            if(dirty)storage.Rebase(reply.Catalog);else storage.Adopt(reply.Catalog);
            SyncGlobalControls();
        }
    }
    private Task RunCommandAsync(HostRequest request,Action? completed=null)
    {
        if(shuttingDown||closingRequested)return Task.CompletedTask;
        var previous=commandTail;queuedCommands++;commandBusy=true;commandRevision++;saveTimer.Stop();
        return commandTail=ExecuteCommandAsync(previous,request,completed);
    }
    private async Task ExecuteCommandAsync(Task previous,HostRequest request,Action? completed)
    {
        try
        {
            await previous;await WaitForPendingSave();
            // Summoning a newly created role requires its record to be confirmed first.
            if(request.Command=="summon"&&dirty)await SaveStrictAsync();
            var reply=await HostConnection.CallAsync(request);AcceptCommand(reply);
            operationNotice=null;completed?.Invoke();Refresh();
        }
        catch(Exception e){LogSyncError(request.Command,e);operationNotice="操作未确认："+e.Message;Refresh();}
        finally{commandBusy=--queuedCommands>0;if(!commandBusy&&dirty&&!shuttingDown)saveTimer.Start();}
    }
    private async Task ChangeGlobalLimitAsync(RoleMenus.Feature feature,bool allowed,CheckBox control)
    {
        if(shuttingDown){control.IsChecked=feature.Allowed(catalog.FeatureLimits);return;}
        // A single explicit command, shared with tray, not a full catalog save.
        control.IsEnabled=false;
        try{await RunCommandAsync(new("set-global-limit",Feature:feature.Name,Allowed:allowed));}
        finally{control.IsChecked=feature.Allowed(catalog.FeatureLimits);control.IsEnabled=true;}
    }
    internal void OpenRole(Guid id){if(catalog.Roles.FirstOrDefault(x=>x.Id==id) is RoleEntry entry)Edit(entry);else ShowLauncher();}
    private void CreateLauncherWindow()
    {
        if(window!=null)return;
        var next=new Window{Title="CakePet · "+Version,Width=1080,Height=740,MinWidth=800,MinHeight=500,Background=Ui.Brush("Canvas"),FontFamily=new System.Windows.Media.FontFamily("Microsoft YaHei UI, Segoe UI"),WindowStartupLocation=WindowStartupLocation.CenterScreen};
        var iconPath=Path.Combine(AppContext.BaseDirectory,"..","assets","CakePet.ico");
        if(File.Exists(iconPath)){using var stream=File.OpenRead(iconPath);next.Icon=System.Windows.Media.Imaging.BitmapFrame.Create(stream,System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);}
        window=next;Application.Current.MainWindow=next;
        // Minimizing preserves the window, navigation stack and uncommitted editor state.
        // Closing alone runs the save/discard and resource-release path.
        next.StateChanged+=(_,_)=>{lastTick=clock.ElapsedMilliseconds;UpdateTickRate();};
        next.Closing+=(_,e)=>{
            if(shuttingDown||closeApproved)return;
            if(closingRequested||launcherLayers?.Children.Count>1){e.Cancel=true;return;}
            if(navigationHost?.Content is PackageEditorPage editor&&!editor.ConfirmDiscard()){e.Cancel=true;return;}
            if(dirty||commandBusy||saving)
            {
                e.Cancel=true;closingRequested=true;
                if(navigationHost!=null)navigationHost.IsEnabled=false;
                _ = SaveAndCloseAsync(next);
            }
        };
        next.Closed+=(_,_)=>{
            if(ReferenceEquals(window,next))window=null;
            if(ReferenceEquals(Application.Current.MainWindow,next))Application.Current.MainWindow=null;
            next.Content=null;ReleaseLauncherUi();Application.Current.Shutdown();
        };
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="ShowWindow")]
    private static extern bool ShowLauncherWindow(nint hwnd,int command);
    private static void RestoreLauncher(Window target)
    {
        target.Show();
        if(target.WindowState==WindowState.Minimized)
        {
            // Restore synchronously before opening the editor's nested confirmation.
            // A posted system command can otherwise arrive after the dialog closes.
            const int SW_RESTORE=9;
            ShowLauncherWindow(new System.Windows.Interop.WindowInteropHelper(target).Handle,SW_RESTORE);
            if(target.WindowState==WindowState.Minimized)target.WindowState=WindowState.Normal;
        }
        target.Activate();
    }
    // A tray quit must never choose a publication target or discard a nested editor.
    internal async Task<bool> TryQuitAsync()
    {
        if(window is not {} target||closingRequested)return false;
        bool Block(string message)
        {
            RestoreLauncher(target);
            var handle=new System.Windows.Interop.WindowInteropHelper(target).Handle;
            if(handle!=0)BringToFront(handle);
            Notice.Show(message,"退出 CakePet");
            return false;
        }
        if(launcherLayers.Children.Count>1)return Block("请先完成当前操作，再退出 CakePet");
        PackageEditorPage? approved=null;
        if(navigationHost.Content is PackageEditorPage page&&page.QuitBarrier is {} reason)
        {
            if(!page.HasUnsavedChanges||!page.IsEnabled)return Block(reason);
            RestoreLauncher(target);
            if(!page.ConfirmLeave(true))return false;
            approved=page;
        }
        if(!target.IsEnabled)return Block("请先完成当前操作");
        // Commit a focused numeric editor before checking the autosave queue.
        System.Windows.Input.Keyboard.ClearFocus();
        closingRequested=true;
        navigationHost.IsEnabled=false;
        try
        {
            await commandTail;await WaitForPendingSave();nextSaveAt=0;
            await SavePendingAsync();
            if(dirty||saving||commandBusy)return Block("设置尚未保存，已取消退出。请重试。");
            if(launcherLayers.Children.Count>1||navigationHost.Content!=approved&&navigationHost.Content is PackageEditorPage {QuitBarrier:not null})
                return Block("还有未完成的修改，请先返回编辑器处理");
            closeApproved=true;target.Close();
            return window==null;
        }
        catch(Exception ex){LogSyncError("quit",ex);return Block("设置尚未保存，已取消退出");}
        finally
        {
            if(window!=null){closeApproved=closingRequested=false;navigationHost.IsEnabled=true;}
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SetForegroundWindow")]
    private static extern bool BringToFront(nint handle);
    private async Task SaveAndCloseAsync(Window target)
    {
        try
        {
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);
            operationNotice="正在完成设置操作…";Refresh();
            await commandTail;await WaitForPendingSave();nextSaveAt=0;await SavePendingAsync();
            if(!ReferenceEquals(window,target))return;
            if(dirty)
            {
                if(Notice.Show("设置尚未保存。是否放弃未同步的修改并关闭？","保存设置",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                dirty=false;
            }
            closeApproved=true;target.Close();
        }
        finally
        {
            closingRequested=false;
            if(!closeApproved&&ReferenceEquals(window,target))
            {
                operationNotice=null;if(navigationHost!=null)navigationHost.IsEnabled=true;Refresh();
            }
        }
    }
    private string BundledSource()
    {
        try{var path=Path.Combine(AppContext.BaseDirectory,"..","assets","windows-source.txt");var sha=File.Exists(path)?File.ReadAllText(path).Trim():"";return sha.Length>=8?sha[..8]:"本地";}catch(IOException){return "本地";}
    }
    private void OpenTraySettings()=>Safe(()=>Process.Start(new ProcessStartInfo("ms-settings:taskbar"){UseShellExecute=true}));
    private void BuildLauncherUi()
    {
        if(homeShell!=null)return;
        CreateLauncherWindow();
        var surface=new DockPanel();
        var tips=new TeachingBar(surface);DockPanel.SetDock(tips,Dock.Bottom);surface.Children.Add(tips);
        navigationHost=new PageHost(next=>tips.Visit(next switch{
            PackageEditorPage page=>page.TipTopic,RoleSettingsPage=>"设置",
            FrameworkElement {Tag:string topic}=>topic,
            _=>ReferenceEquals(next,homeShell)?"首页":"全局设置"}));
        surface.Children.Add(navigationHost);
        launcherLayers=new Grid();launcherLayers.Children.Add(surface);
        AppWindowFrame.Attach(window!,Notice.Attach(launcherLayers));
        BuildHomePage();navigationHost.Content=homeShell;
        BuildGlobalPage(tips);RefreshCards();
    }
    private void BuildGlobalPage(TeachingBar tips)
    {
        var global=new StackPanel{Margin=new Thickness(12),MaxWidth=900};
        void GlobalGroup(string name){var t=Ui.Text(name,14,true);t.Margin=new Thickness(4,global.Children.Count==0?0:18,0,6);global.Children.Add(t);}
        SettingCard GlobalCard(){var c=new SettingCard("","",collapsible:false,androidLayout:true,headerless:true);global.Children.Add(c);return c;}
        FrameworkElement LinkRow(string title,string note,Action action){var b=Ui.Nav("",action);b.Padding=new Thickness(0);b.Margin=new Thickness(0);b.Content=Ui.Pair(Ui.Caption(title,note),Ui.Glyph("M7,4 L13,10 L7,16"));b.HorizontalContentAlignment=HorizontalAlignment.Stretch;return b;}
        GlobalGroup("个性化");
        var personal=GlobalCard();
        personal.Add(LinkRow("个性化设置","首页与角色预览",OpenPersonalizationPage));
        var showTips=Ui.Switch(tips.Visibility==Visibility.Visible);
        showTips.Click+=(_,_)=>tips.Enable(showTips.IsChecked==true);
        personal.Add(Ui.Pair(Ui.Caption("软件碎碎念","在设置窗口底部显示操作小提示"),showTips));
        GlobalGroup("功能总开关");var gatesCard=new SettingCard("","",collapsible:false,androidLayout:true,headerless:true);
        foreach(var feature in RoleMenus.Switches)
        {
            var sw=Ui.Switch(feature.Allowed(catalog.FeatureLimits));
            sw.Click+=async(_,_)=>await ChangeGlobalLimitAsync(feature,sw.IsChecked==true,sw);
            void SyncGate(){if(sw.IsEnabled)sw.IsChecked=feature.Allowed(catalog.FeatureLimits);}
            globalGateRefresh.Add(SyncGate);sw.IsVisibleChanged+=(_,_)=>SyncGate();
            gatesCard.Add(Ui.Pair(Ui.Caption(feature.Name,"允许角色按各自设置运行"),sw));
        }
        global.Children.Add(gatesCard);
        
        GlobalGroup("碎碎念");var thinkingCard=new SettingCard("","",collapsible:false,androidLayout:true,headerless:true);
        var policies=new ComboBox{ItemsSource=new[]{"无","仅显示最新","重叠"},SelectedIndex=(int)catalog.ThinkingPolicy,Width=175};
        var policyNote=Ui.Caption("显示策略","新的碎碎念会隐藏此前显示的消息。");

        var typingLink=Ui.Light("设置 ›",EditTyping);
        var typingCaption=Ui.Caption("打字统计","自定义按键计数消息及其显示样式。");
        void UpdateThinkingUi()
        {
            bool enabled=catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None;
            ((TextBlock)policyNote.Children[1]).Text=catalog.ThinkingPolicy switch{ThinkingDisplayPolicy.None=>"关闭所有碎碎念，包括打字统计。",ThinkingDisplayPolicy.Overlap=>"同一位置重叠，新的消息显示在上方。",_=>"同一位置仅显示最新一条，角色下方的消息彼此独立。"};

            ((TextBlock)typingCaption.Children[0]).Foreground=enabled?Ui.Brush("Ink"):Ui.Brush("Berry");
            ((TextBlock)typingCaption.Children[1]).Text=enabled?"仅统计按键次数，不记录输入内容。":"全局设置 > 碎碎念已关闭";
            ((TextBlock)typingCaption.Children[1]).Foreground=enabled?Ui.Brush("Muted"):Ui.Brush("Berry");
        }
        policies.IsVisibleChanged+=(_,_)=>{policies.SelectedIndex=(int)catalog.ThinkingPolicy;UpdateThinkingUi();};
        policies.SelectionChanged+=(_,_)=>{if(policies.SelectedIndex<0)return;Safe(()=>{ChangeThinkingPolicy((ThinkingDisplayPolicy)policies.SelectedIndex);UpdateThinkingUi();});};


        thinkingCard.Add(Ui.Pair(policyNote,policies));thinkingCard.Add(Ui.Pair(typingCaption,typingLink));global.Children.Add(thinkingCard);
        UpdateThinkingUi();
        
        var performance=new SettingCard("","",collapsible:false,androidLayout:true,headerless:true);
        performance.Add(Ui.NumberRow("刷新间隔","数值越小，移动越流畅，CPU 占用可能越高。",catalog.RefreshIntervalMs,1,50,1,"ms",v=>{catalog.RefreshIntervalMs=(int)v;QueueSave();},androidLayout:true,defaultValue:RoleCatalog.DefaultRefreshIntervalMs));
        GlobalGroup("数据与备份");
        var backup=GlobalCard();backup.Add(LinkRow("导出软件备份","将软件设置与数据保存为备份文件",ExportBackup));backup.Add(LinkRow("导入软件备份","从备份文件恢复软件设置与数据",ImportArchive));
        GlobalGroup("后台运行");
        var launch=Ui.Switch(catalog.AutoSummon);launch.IsVisibleChanged+=(_,_)=>launch.IsChecked=catalog.AutoSummon;
        launch.Click+=(_,_)=>{catalog.AutoSummon=launch.IsChecked==true;QueueSave();};var background=GlobalCard();background.Add(Ui.Pair(Ui.Caption("启动时召唤角色","软件启动后自动召唤第一个角色"),launch));background.Add(LinkRow("托盘图标","在 Windows 设置中选择让 CakePet 始终显示在任务栏通知区域。",OpenTraySettings));
        GlobalGroup("系统与调试");global.Children.Add(performance);var diagnostic=GlobalCard();diagnostic.Add(LinkRow("调试","测试与排查软件运行问题",OpenDiagnostics));
        GlobalGroup("清理桌面");var cleanup=new SettingCard("","",collapsible:false,androidLayout:true,headerless:true);cleanup.Add(Ui.Pair(Ui.Caption("清除全部食物"),Ui.Button("清除",()=>_ = RunCommandAsync(new("clear-food")))));cleanup.Add(Ui.Pair(Ui.Caption("清除全部定格"),Ui.Button("清除",()=>_ = RunCommandAsync(new("clear-freezes")))));global.Children.Add(cleanup);
        var globalPage=new ScrollViewer{Content=global,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};globalShell=globalPage;openGlobalPage=EditDefaults;
    }
    private void ReleaseLauncherUi()
    {
        if(navigationHost!=null)navigationHost.Content=null;
        homeShell=null;materialShell=null;globalShell=null;openGlobalPage=null;homeViews.Clear();materialViews.Clear();materialMetadata.Clear();homeScroll=null;materialScroll=null;globalGateRefresh.Clear();
        roleCards=null!;packCards=null!;navigationHost=null!;launcherLayers=null!;status=null;
        ReleaseIdleImages();UpdateTickRate();
    }
    private void ReleaseIdleImages(){foreach(var pair in packages.Values)pair.Images.Clear();packages.Clear();}
    internal void StartResident(){if(started)return;started=true;lastPoll=lastTick=clock.ElapsedMilliseconds;UpdateTickRate();}
    internal void OpenGlobalSettings(){if(navigationHost?.Content is PackageEditorPage draft&&!draft.ConfirmDiscard())return;ShowLauncher();openGlobalPage?.Invoke();}
    internal void ShowLauncher(){if(shuttingDown)return;BuildLauncherUi();RestoreLauncher(window!);UpdateTickRate();RefreshCards();}
    private static bool IsStale(HostReply reply)=>reply.SnapshotTick>0&&Environment.TickCount64-reply.SnapshotTick>3000;
    private void Refresh()
    {
        if(navigationHost?.Content is PackageEditorPage workspace)workspace.RefreshUsage();
        var notice=operationNotice??syncNotice;
        if(window!=null)window.Title="CakePet · "+Version+(closingRequested?" · 正在完成设置操作…":notice!=null?" · "+notice:"");
        if(status!=null){status.Text=notice??"";status.Visibility=string.IsNullOrWhiteSpace(notice)?Visibility.Collapsed:Visibility.Visible;}
    }
    private void Tick()
    {
        var now=clock.ElapsedMilliseconds;var dt=Math.Clamp(now-lastTick,0,100);lastTick=now;
        if(now-lastActivation>=250&&!closingRequested&&!dataOperationActive){lastActivation=now;ReadActivationSignal();}
        if(now-lastPoll>=1000)
        {
            lastPoll=now;
            if(IsVisible&&!closingRequested&&!polling&&!saving&&!commandBusy&&now>=nextPollAt&&navigationHost?.Content is not DiagnosticsPage)_=PollHostAsync();
        }
        if(IsVisible)AdvanceLauncherPreviews(dt);
    }
    private void LogSyncError(string stage,Exception error)
    {
        // Bound repeated log volume; never let logging itself interrupt the UI.
        var key=stage+":"+error.GetType().Name;var now=clock.ElapsedMilliseconds;
        if(lastLog.TryGetValue(key,out var previous)&&now-previous<30000)return;lastLog[key]=now;
        try
        {
            var directory=Path.Combine(Path.GetDirectoryName(storage.FilePath)!,"diagnostics");Directory.CreateDirectory(directory);
            var file=Path.Combine(directory,"settings-sync.log");
            if(File.Exists(file)&&new FileInfo(file).Length>1024*1024)File.Move(file,file+".old",true);
            File.AppendAllText(file,$"[{DateTimeOffset.Now:O}] {stage}: {error}{Environment.NewLine}");
        }
        catch(Exception){}
    }
    private void ReadActivationSignal()
    {
        try
        {
            var signal=HostConnection.SettingsSignalPath;if(!File.Exists(signal))return;
            var claimed=signal+".reading";
            File.Move(signal,claimed,true);
            try{var value=File.ReadAllText(claimed);if(Guid.TryParse(value,out var id))OpenRole(id);else if(value=="global")OpenGlobalSettings();else ShowLauncher();}
            finally{File.Delete(claimed);}
        }
        catch(Exception e){LogSyncError("activation",e);}
    }
    private async Task PollHostAsync()
    {
        polling=true;long revision=commandRevision,storageRevision=storage.Revision;
        try
        {
            HostReply reply;
            try{reply=await HostConnection.CallAsync(new("snapshot"));}
            catch(Exception e)
            {
                if(shuttingDown||window==null)return;
                LogSyncError("IPC snapshot",e);
                pollFailures++;
                nextPollAt=clock.ElapsedMilliseconds+Math.Min(5000,500*pollFailures);
                bool exited=HostConnection.IsKnownHostRunning()==false;
                syncNotice=exited?"常驻进程已退出。":"运行状态暂未同步，正在自动重试…";
                Refresh();
                if(exited&&pollFailures>=2&&!hostExitNotified)
                {
                    hostExitNotified=true;syncNotice="常驻进程已退出，请关闭设置后重新启动 CakePet。";Refresh();
                }
                return;
            }
            if(shuttingDown||window==null)return;
            pollFailures=0;nextPollAt=0;hostExitNotified=false;
            if(IsStale(reply)){if(!dirty)syncNotice="常驻进程状态暂未更新。";Refresh();return;}
            if(!dirty)syncNotice=null;
            // A background response must never overwrite a more recent local edit or command.
            if(saving||commandBusy||revision!=commandRevision||storageRevision!=storage.Revision||navigationHost?.Content is DiagnosticsPage){Refresh();return;}
            try{UpdateLive(reply);}
            catch(Exception e){LogSyncError("instance update",e);return;}
            if(!dirty&&reply.Catalog!=null)
            {
                try{var priorLimits=catalog.FeatureLimits;
                    if(storage.AdoptIfChanged(reply.Catalog)&&navigationHost?.Content is PackageEditorPage active)active.SyncPlan();
                    if(priorLimits!=catalog.FeatureLimits){foreach(var sync in globalGateRefresh)sync();if(CurrentSettings is {} rolePage)rolePage.RefreshGlobalLimits();}}
                catch(Exception e){LogSyncError("catalog parsing",e);}
            }
            try
            {
                if(navigationHost?.Content==homeShell||navigationHost?.Content==materialShell)RefreshCards();else Refresh();
            }
            catch(Exception e){LogSyncError("UI refresh",e);}
        }
        finally{polling=false;}
    }
    private static Button Button(string text,Action action)=>Ui.Button(text,action);
    private (RolePackage Pack,WpfImageCache Images) GetPack(Guid id)
    {
        var entry=catalog.Packs.Single(p=>p.Id==id);var root=storage.Resolve(entry);
        if(!packages.TryGetValue(root,out var pair)){var pack=RolePackage.Load(root);pair=(pack,new WpfImageCache(pack));packages[root]=pair;}return pair;
    }
    private void Safe(Action action){try{action();}catch(Exception e){ShowMessage(e.Message,"CakePet");}}
    private void ShowMessage(string message,string title){if(window?.IsVisible==true)Notice.Show(message,title);else NativeMessage.Show(message,title);}
    private void RestoreInput()=>_ = RunCommandAsync(new("restore-input"),RefreshCards);
    private void BackHome(){Ui.SetArea(Ui.Area.Home);navigationHost.Content=homeShell;RefreshCards();if(dirty)StartSave();}
    private void ChangeThinkingPolicy(ThinkingDisplayPolicy value){if(value==catalog.ThinkingPolicy)return;catalog.ThinkingPolicy=value;QueueSave();}
    internal void OpenDiagnostics()=>Safe(()=>{
        if(navigationHost?.Content is PackageEditorPage draft&&!draft.ConfirmDiscard()){ShowLauncher();return;}
        ShowLauncher();
        navigationHost.Content=new DiagnosticsPage(OpenGlobalSettings,OpenMemoryDiagnostics);
    });
    private void OpenMemoryDiagnostics()=>Safe(()=>{
        navigationHost.Content=new DiagnosticsPage(OpenDiagnostics,memoryOnly:true);
    });
    private void EditTyping()=>Safe(()=>{
        var page=new StackPanel{MaxWidth=850,Margin=new Thickness(22)};page.Children.Add(Ui.BackButton(OpenGlobalSettings));var heading=Ui.Caption("打字统计","只统计按键次数，不记录按键内容；关闭后停止监听。",true);heading.Margin=new Thickness(0,16,0,16);page.Children.Add(heading);
        var deps=new List<Action>();void Set(Func<TypingSettings,TypingSettings> patch)=>Safe(()=>{ChangeTyping(patch);foreach(var d in deps)d();});var s=catalog.Typing;bool globalEnabled=catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None;
        var main=new SettingCard("打字统计总开关","每次按键触发消息并刷新显示时长。",globalEnabled&&s.Enabled,v=>Set(x=>x with{Enabled=v}),available:globalEnabled,collapsible:false,androidLayout:true);if(!globalEnabled)main.SetWarning("全局设置 > 碎碎念已关闭");page.Children.Add(main);
        var options=new SettingCard("统计与播放","最近一分钟的按键次数与当天累计值。");page.Children.Add(options);void Refresh()=>options.SetAvailable(globalEnabled&&catalog.Typing.Enabled);deps.Add(Refresh);Refresh();
        var location=new ComboBox{ItemsSource=new[]{"主屏幕底部","托盘左侧","任务栏左侧"},SelectedIndex=(int)s.Location,Width=160};
        location.SelectionChanged+=(_,_)=>{if(location.SelectedIndex>=0)Set(x=>x with{Location=(ThinkingLocation)location.SelectedIndex});};
        options.Add(Ui.Pair(Ui.Caption("显示位置"),location));
        options.Add(Ui.NumberRow("显示时长","最后一次按键后保留的时间。",s.Seconds,1,30,1,"秒",v=>Set(x=>x with{Seconds=(int)v}),androidLayout:true,defaultValue:5));
        void Flag(string title,string note,bool value,Func<TypingSettings,bool,TypingSettings> patch){var sw=Ui.Switch(value);sw.Click+=(_,_)=>Set(x=>patch(x,sw.IsChecked==true));options.Add(Ui.Pair(Ui.Caption(title,note),sw));}
        Flag("按键速度","最近一分钟内的按键次数。",s.ShowSpeed,(x,v)=>x with{ShowSpeed=v});Flag("今日累计","当天累计的按键次数。",s.ShowToday,(x,v)=>x with{ShowToday=v});
        ThinkingStyleSettings.Add(page,()=>catalog.Typing.Style,patch=>Set(x=>x with{Style=patch(x.Style)}),"打字：126 次/分钟　今日：8,642 次",()=>globalEnabled&&catalog.Typing.Enabled,deps,androidLayout:true);
        navigationHost.Content=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    });
    private void EditDefaults()=>Safe(()=>{
        Ui.SetArea(Ui.Area.Settings);
        FrameworkElement Extra(int index)
        {
            if(index==1)
            {
                if(globalShell!.Parent is ContentControl previous)previous.Content=null;
                return globalShell;
            }
            if(index==2)return AboutContent();
            var panel=new StackPanel{Margin=new Thickness(22)};
            panel.Children.Add(Ui.Caption("重置软件",$"将删除 {catalog.Roles.Count} 个角色和 {catalog.Packs.Count} 个素材包，恢复软件默认设置。",true));
            panel.Children.Add(Ui.Card(Ui.Text("重置后只保留骨骼版白酥。此操作无法撤销，已导出的备份不受影响。",14)));
            var reset=Ui.Light("重置软件…",ResetSoftware);reset.Foreground=Ui.Brush("Berry");
            panel.Children.Add(new WrapPanel{Children={Ui.Light("导出备份",ExportBackup),reset}});
            return panel;
        }
        var root=new DockPanel{Tag="全局设置",Margin=new Thickness(16,8,16,8)};
        var header=new DockPanel{Margin=new Thickness(0,0,0,12)};
        var back=Ui.BackButton(BackHome);DockPanel.SetDock(back,Dock.Left);
        header.Children.Add(back);
        var title=Ui.Caption("软件设置","",true);title.Margin=new Thickness(8,0,0,0);
        header.Children.Add(title);DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var rail=new StackPanel{Width=202,Margin=new Thickness(0,0,12,0)};
        DockPanel.SetDock(rail,Dock.Left);root.Children.Add(rail);
        var host=new ContentControl();root.Children.Add(Ui.ContentPane(host));
        var choices=new Dictionary<int,Button>();
        void Select(int index)
        {
            host.Content=Extra(index);
            foreach(var (id,button) in choices)button.Background=Ui.Brush(id==index?"AccentSoft":"Surface");
        }
        foreach(var (index,label) in new[]{(1,"全局设置"),(0,"用户习惯"),(2,"关于"),(3,"重置软件")})
        {
            var button=Ui.Nav(label,()=>{if(index==0)OpenHabits();else Select(index);});
            button.HorizontalContentAlignment=HorizontalAlignment.Left;
            button.Padding=new Thickness(14,11,14,11);button.Margin=new Thickness(0,index==3?18:2,0,3);
            if(index==0)button.ToolTip="在弹窗中设置新角色的初始习惯";
            if(index==3)button.Foreground=Ui.Brush("Berry");
            choices.Add(index,button);rail.Children.Add(button);
        }
        Select(1);navigationHost.Content=root;
    });
    private void OpenHabits()=>Safe(()=>{
        var dialog=new PackageEditorPage.InlineEditorDialog(launcherLayers,"用户习惯"){PreferredWidth=1040};
        RoleEntry Current()=>new(Guid.Empty,Guid.Empty,"新角色",catalog.Defaults);
        void Refresh(int section)
        {
            dialog.Content=new RoleSettingsPage(Current,null,patch=>{
                catalog.Defaults=SettingLimits.Clamp(patch(Current()).Settings.Normalize());QueueSave();
            },()=>dialog.DialogResult=true,defaults:true,applyHabits:ApplyHabits,exportHabits:ExportHabits,
                importHabits:()=>ImportHabits(()=>Refresh(0)),resetHabits:()=>ResetHabits(()=>Refresh(0)),
                initialSection:section,reopen:Refresh,embedded:true,dialogRoot:()=>launcherLayers)
                {Margin=new Thickness(14,0,14,14)};
        }
        Refresh(0);dialog.ShowDialog();
    });
    private void ExportHabits()=>Safe(()=>{var path=ChooseSave("CakePet-user-habits.json","JSON 文件|*.json");if(path!=null)ArchiveIO.Write(path,new System.Text.Json.Nodes.JsonObject{["type"]="cakepet-user-habits",["platform"]="windows",["settings"]=System.Text.Json.JsonSerializer.SerializeToNode(catalog.Defaults,ArchiveIO.Options)}.ToJsonString(ArchiveIO.Options));});
    private void ImportHabits(Action refresh)=>Safe(()=>{var d=new OpenFileDialog{Filter="用户习惯|*.json"};if(d.ShowDialog(window!)!=true)return;var doc=ArchiveIO.Read(d.FileName);if(doc["type"]?.ToString()!="cakepet-user-habits"||doc["platform"]?.ToString()!="windows"||doc["settings"] is not System.Text.Json.Nodes.JsonObject fields)throw new InvalidDataException("不支持的用户习惯文件。");if(Notice.Show("导入后只影响以后新建的角色，已有角色不受影响。","导入用户习惯",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;catalog.Defaults=SettingLimits.Clamp(ArchiveIO.Overlay(catalog.Defaults,fields));QueueSave();refresh();});
    private void ResetHabits(Action refresh)=>Safe(()=>{if(Notice.Show("恢复软件自带的用户习惯？已有角色不受影响。","恢复初始设置",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;catalog.Defaults=new RoleSettings();QueueSave();refresh();});
    private void ApplyHabits(string group)=>Safe(()=>{
        if(Notice.Show(group=="全部"?"将全部用户习惯应用到已有角色？":"将「"+(group.StartsWith("item:")?SettingLimits.Specs.First(x=>x.Key==group[5..]).Label:group)+"」的设置和阈值应用到所有已有角色？","应用用户习惯",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        foreach(var role in catalog.Roles.ToArray()){var next=group=="全部"?catalog.Defaults:group.StartsWith("item:")?SettingLimits.ApplyItem(role.Settings,catalog.Defaults,group[5..]):SettingLimits.ApplyGroup(role.Settings,catalog.Defaults,group);catalog.Update(role with{Settings=next});randomSchedule.Forget(role.Id);}
        QueueSave();StartSave();RefreshCards();
    });
    private void ImportPack()=>Safe(()=>{
        var dialog=new OpenFolderDialog{Title="选择包含 modes.jsonc 的目录"};if(dialog.ShowDialog(window!)!=true)return;
        _=RunImportAsync(dialog.FolderName);
    });
    private Task RunZipImportAsync(string archive)
    {
        if(shuttingDown||closingRequested)return Task.CompletedTask;
        var previous=commandTail;queuedCommands++;commandBusy=true;commandRevision++;saveTimer.Stop();
        return commandTail=ExecuteZipImportAsync(previous,archive);
    }
    private async Task ExecuteZipImportAsync(Task previous,string archive)
    {
        try{await previous;await WaitForPendingSave();var installed=catalog.Packs.Select(p=>p.Id).ToHashSet();var pack=await storage.ImportPackZipAsync(archive);RefreshCards();if(!closingRequested)Notice.Toast((installed.Contains(pack.Id)?"本地已有相同素材包 · ":"已导入素材包 · ")+pack.Name);}
        catch(Exception e){LogSyncError("import-zip",e);operationNotice="导入未完成："+e.Message;Refresh();}
        finally{commandBusy=--queuedCommands>0;if(!commandBusy&&dirty&&!shuttingDown)saveTimer.Start();}
    }
    private void CopyMaterial(PackEntry pack)
    {
        var dialog=new PackageEditorPage.InlineEditorDialog(launcherLayers,"复制素材包"){PreferredWidth=460};
        var name=new SuggestedField("素材包名称",260);name.Suggest(MaterialIdentity(pack).Name+" 副本");
        var body=new StackPanel{Margin=new Thickness(16)};body.Children.Add(name);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
        buttons.Children.Add(Ui.Light("取消",()=>dialog.DialogResult=false));
        buttons.Children.Add(Ui.Button("确定",()=>dialog.DialogResult=true,true));
        body.Children.Add(buttons);dialog.Content=body;
        if(dialog.ShowDialog()==true)_=RunImportAsync(storage.Resolve(pack),name.Value);
    }
    private async Task RunImportAsync(string source,string? name=null)
    {
        try{await RegisterAsync(source,name);}
        catch(Exception e){LogSyncError("import",e);operationNotice="导入未完成："+e.Message;Refresh();}
    }
    private string? ChooseSave(string filename,string filter){var d=new SaveFileDialog{FileName=filename,Filter=filter};return d.ShowDialog(window!)==true?d.FileName:null;}
    private void ExportBackup()=>Safe(()=>{var path=ChooseSave("CakePet-backup-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".zip","ZIP 文件|*.zip");if(path!=null)_=RunDataOperationAsync(s=>{s.ExportBackup(path,Version);return "备份已导出。";});});
    private void ImportArchive()=>Safe(()=>{
        var d=new OpenFileDialog{Filter="CakePet ZIP|*.zip"};if(d.ShowDialog(window!)!=true)return;
        if(Notice.Show("导入 ZIP。若为软件备份，将选择性覆盖可兼容的数据，其他数据保留。","导入",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        if(!storage.IsSoftwareBackup(d.FileName)){_=RunZipImportAsync(d.FileName);return;}
        var path=d.FileName;_=RunDataOperationAsync(s=>s.ImportZip(path),true);
    });
    private void ResetSoftware()=>Safe(()=>{
        var dialog=new PackageEditorPage.InlineEditorDialog(launcherLayers,"重置软件？"){PreferredWidth=444,Compact=true};
        var panel=new StackPanel{Margin=new Thickness(18,0,18,16)};
        panel.Children.Add(Ui.Text($"将删除 {catalog.Roles.Count} 个角色、{catalog.Packs.Count} 个素材包，并恢复默认设置。此操作无法撤销。",14));
        panel.Children.Add(Ui.Card(Ui.Text("重置后，首页只保留骨骼版白酥。已导出的备份不受影响。",13,true)));
        var row=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        bool backup=false;
        row.Children.Add(Ui.Light("取消",()=>dialog.DialogResult=false));
        row.Children.Add(Ui.Light("导出备份",()=>{backup=true;dialog.DialogResult=false;}));
        var clear=Ui.Light("确认重置",()=>dialog.DialogResult=true);clear.Foreground=Ui.Brush("Berry");
        row.Children.Add(clear);panel.Children.Add(row);dialog.Content=panel;
        if(dialog.ShowDialog()==true)_=RunDataOperationAsync(s=>{s.Reset(defaultRoot);return "已重置软件。";},true);
        else if(backup)ExportBackup();
    });
    private void ExportRole(RoleEntry role)=>Safe(()=>{var path=ChooseSave("CakePet-role-settings.json","JSON 文件|*.json");if(path!=null)storage.ExportRole(catalog.Roles.Single(x=>x.Id==role.Id),path);});
    private void ImportRole(RoleEntry role,Action? completed=null)=>Safe(()=>{var d=new OpenFileDialog{Filter="角色设置|*.json"};if(d.ShowDialog(window!)!=true)return;var next=storage.ImportRole(catalog.Roles.Single(x=>x.Id==role.Id),d.FileName);catalog.Update(next);QueueSave();StartSave();RefreshCards();completed?.Invoke();});
    private void EditPack(PackEntry p,Action? returnTo=null)=>Safe(()=>{navigationHost.Content=new PackageEditorPage(storage.Resolve(p),()=>{
        ForgetPackImages(storage.Resolve(p));
        materialMetadata.Remove(storage.Resolve(p));
        _=RunCommandAsync(new("reload-pack",Pack:p),RefreshCards);
    },returnTo??OpenMaterialPage,catalog.Packs.Where(x=>x.Id!=p.Id).Select(x=>(x.Name,storage.Resolve(x))).ToArray(),packageUsage:()=>catalog.Roles.Count(r=>r.PackId==p.Id),saveCopy:async (source,name)=>storage.Resolve(await RegisterAsync(source,name)));});
    private void ExportPack(PackEntry p)=>Safe(()=>{var pack=GetPack(p.Id).Pack;var name=string.Concat(pack.Name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c));var path=ChooseSave(name+"-v"+pack.Version+".zip","ZIP 文件|*.zip");if(path!=null)_=RunDataOperationAsync(s=>{s.ExportPack(p,path);return "素材包已导出。";});});
    private void ResetRoleSettings(Guid id,Action done)=>Safe(()=>{if(FindRole(id) is not {} role)return;if(Notice.Show("将本角色的设置与阈值恢复为初始值？","重置角色",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;catalog.Update(role with{Settings=new RoleSettings()});QueueSave();done();});
    private void Edit(RoleEntry entry)=>EditAt(entry,0);
    private void EditAt(RoleEntry entry,int section,string tab="设置")=>Safe(()=>{
        if(launcherLayers?.Children.Count>1)return;
        if(navigationHost?.Content is PackageEditorPage draft&&!draft.ConfirmDiscard()){ShowLauncher();return;}
        if(window?.IsVisible!=true||navigationHost==null||window.WindowState==WindowState.Minimized)ShowLauncher();
        var pack=FindPack(entry.PackId)??throw new InvalidDataException("找不到素材包。");
        var root=storage.Resolve(pack);
        PackageEditorPage? page=null;
        RoleEntry Current()=>catalog.Roles.Single(x=>x.Id==entry.Id);
        int Section()=>page?.SettingsPage?.SelectedSection??0;
        void Reopen(string label)=>EditAt(Current(),Section(),label);
        RoleSettingsPage Settings(RolePackage preview,int index,bool advanced)
        {
            var cache=new WpfImageCache(preview);
            var body=new RoleSettingsPage(Current,preview,patch=>Safe(()=>{
                var old=Current();var next=patch(old);if(next==old)return;
                bool random=!old.Settings.RandomMode.Enabled&&next.Settings.RandomMode.Enabled;
                if(random)next=next with{Settings=next.Settings.RandomMode.Apply(next.Settings,Random.Shared)};
                if(old.Settings.RandomMode!=next.Settings.RandomMode)randomSchedule.Forget(entry.Id);
                catalog.Update(next);QueueSave();
                if(random)Dispatcher.BeginInvoke(new Action(()=>{if(navigationHost?.Content==page)page?.RefreshSettings(Section());}));
            }),BackHome,false,catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None,
                initialSection:index,reopen:i=>page!.RefreshSettings(i),
                instances:()=>pets.Where(p=>p.RoleId==entry.Id).ToArray(),
                debugInstance:id=>_ = RunCommandAsync(new("debug-instance",entry.Id,id)),
                globalLimits:()=>catalog.FeatureLimits,
                importRole:()=>ImportRole(Current(),()=>page!.RefreshSettings(Section())),
                exportRole:()=>ExportRole(Current()),
                renameRole:()=>RenameHomeRole(entry.Id,()=>page!.Rename(Current().Name)),
                resetRole:()=>ResetRoleSettings(entry.Id,()=>page!.RefreshSettings(0)),
                deleteRole:()=>{if(!page!.ConfirmDiscard())return;DeleteHomeRole(entry.Id);if(FindRole(entry.Id)==null)BackHome();},
                editFood:(command,id)=>page!.EditFood(command,id),
                foodPreview:mode=>preview.Modes.TryGetValue(mode,out var animation)&&animation.Frames.Count>0?cache.Get(animation.Frames[0]):null,
                embedded:true,advanced:advanced,dialogRoot:()=>page!.DialogRoot);
            body.Unloaded+=(_,_)=>cache.Clear();
            return body;
        }
        var workspace=new RoleWorkspace(entry.Name,()=>catalog.Roles.Count(x=>x.PackId==Current().PackId),
            ()=>pets.Count(x=>x.RoleId==entry.Id),
            active=>RunCommandAsync(new(active?"recall":"summon",entry.Id),RefreshCards),Settings,
            async (source,name)=>storage.Resolve(await RegisterAsync(source,name,roleId:entry.Id)),Reopen,Current,
            ()=>storage.Resolve(FindPack(Current().PackId)!),()=>storage.Extras(Current()),
            (edit,look)=>SaveRoleAppearance(entry.Id,edit,look),value=>{catalog.Update(Current() with{Settings=value});QueueSave();},
            ()=>RenameHomeRole(entry.Id,()=>page!.Rename(Current().Name)));
        page=new PackageEditorPage(root,()=>{
            var bound=FindPack(Current().PackId)!;var path=storage.Resolve(bound);
            ForgetPackImages(path);
            materialMetadata.Remove(path);
            _=RunCommandAsync(new("reload-pack",Pack:bound),RefreshCards);
        },BackHome,catalog.Packs.Where(x=>x.Id!=pack.Id).Select(x=>(x.Name,storage.Resolve(x))).ToArray(),
            role:workspace,initialTab:tab,initialSection:section);
        navigationHost!.Content=page;
    });
    private Task<PackEntry> RegisterAsync(string source,string? name,string? preset=null,Guid? roleId=null,bool builtin=false,string? shortName=null,string? defaultProfile=null)
    {
        if(shuttingDown||closingRequested)throw new InvalidOperationException("窗口正在关闭。");
        var previous=commandTail;queuedCommands++;commandBusy=true;commandRevision++;saveTimer.Stop();
        async Task<PackEntry> Execute()
        {
            try
            {
                await previous;await WaitForPendingSave();await SaveStrictAsync();
                var result=await storage.ImportAsync(source,name,preset,roleId,builtin,shortName,defaultProfile);
                RefreshCards();return result;
            }
            finally{commandBusy=--queuedCommands>0;if(!commandBusy&&dirty&&!shuttingDown)saveTimer.Start();}
        }
        var task=Execute();
        // Errors go back to the open dialog, without poisoning later queued commands.
        commandTail=task.ContinueWith(_=>{},TaskScheduler.Default);
        return task;
    }
    private void RefreshCards()
    {
        if(homeShell==null){ReleaseIdleImages();Refresh();return;}
        if(navigationHost?.Content==homeShell)RefreshHomeCards();
        else if(materialShell!=null&&navigationHost?.Content==materialShell)RefreshMaterialCards();
        Refresh();
    }
    private void OpenPreviewEditor(PackEntry pack,bool interaction)=>Safe(()=>{
        var root=storage.Resolve(pack);
        var dialog=new PackageEditorPage.InlineEditorDialog(launcherLayers,"首页预览 · "+pack.Name){PreferredWidth=1120};
        var child=new PackageEditorPage(root,()=>{
            ForgetPackImages(root);
            _=RunCommandAsync(new("reload-pack",Pack:pack),RefreshCards);
        },()=>dialog.DialogResult=true,
            catalog.Packs.Where(x=>x.Id!=pack.Id).Select(x=>(x.Name,storage.Resolve(x))).ToArray(),
            "preview",null,interaction?"interaction":"display");
        dialog.CanClose=child.ConfirmDiscard;
        dialog.Content=child;dialog.ShowDialog();
    });
}
