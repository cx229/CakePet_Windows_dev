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
        if(args.Length>0&&args[0]=="--memory-probe")return WpfMemoryProbe.Run(args);
        var root=Path.Combine(AppContext.BaseDirectory,"assets","default");
        if(args.Length>=2&&args[0] is "--package" or "--validate-assets")root=Path.GetFullPath(args[1]);
        if(args.Length>0&&args[0]=="--validate-assets")
        {
            var pack=RolePackage.Load(root,WpfImageCache.IsReadable);
            if(pack.Warnings.Count>0)throw new InvalidDataException(string.Join(Environment.NewLine,pack.Warnings));
            var cache=new WpfImageCache(pack);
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
        using var mutex=new System.Threading.Mutex(true,"Local\\CakePet.Settings",out bool first);
        if(!first)return 0;
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        Launcher? launcher=null;
        using var startupCancel=new CancellationTokenSource();
        var loading=new Window{Title="CakePet",Width=440,Height=190,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        var panel=new StackPanel{Margin=new Thickness(24)};
        var status=new TextBlock{Text="正在连接桌宠…",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,16)};
        var retry=new Button{Content="重试",Width=100,HorizontalAlignment=HorizontalAlignment.Left,IsEnabled=false};
        panel.Children.Add(status);panel.Children.Add(retry);loading.Content=panel;app.MainWindow=loading;
        loading.Closed+=(_,_)=>{if(launcher==null){startupCancel.Cancel();app.Shutdown();}};
        async Task Connect()
        {
            retry.IsEnabled=false;status.Text="正在连接桌宠…";
            try
            {
                var initial=await HostConnection.CallAsync(new("snapshot"),cancellation:startupCancel.Token);
                if(startupCancel.IsCancellationRequested)return;
                launcher=new Launcher(root,initial);
                launcher.StartResident();
                if(args.Length>1&&Guid.TryParse(args[1],out var role))launcher.OpenRole(role);
                else if(args.Length>1&&args[1]=="global")launcher.OpenGlobalSettings();else launcher.ShowLauncher();
                loading.Close();
            }
            catch(OperationCanceledException) when(startupCancel.IsCancellationRequested){}
            catch(Exception e)
            {
                if(startupCancel.IsCancellationRequested)return;
                launcher?.Dispose();launcher=null;
                status.Text="无法读取桌宠设置："+e.Message;retry.IsEnabled=true;
            }
        }
        retry.Click+=async(_,_)=>await Connect();
        loading.Show();
        app.Dispatcher.BeginInvoke(new Action(async()=>await Connect()),DispatcherPriority.Background);
        try{return app.Run();}finally{launcher?.Dispose();}
    }
}

internal sealed class Launcher : IDisposable
{
    private readonly string defaultRoot;
    private readonly CatalogStorage storage;
    private RoleCatalog catalog=>storage.Catalog;
    private Window? window;
    internal Dispatcher Dispatcher {get;}=System.Windows.Threading.Dispatcher.CurrentDispatcher;
    private bool IsVisible=>window?.IsVisible==true;
    private WrapPanel roleCards=null!;
    private ContentControl navigationHost=null!;
    private FrameworkElement? homeShell;private Action? openGlobalPage;
    private readonly List<(Image Image,PreviewPlayer Player,WpfImageCache Cache)> previews=new();
    private readonly DispatcherTimer saveTimer=new(){Interval=TimeSpan.FromMilliseconds(400)};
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
        if(navigationHost?.Content is RoleSettingsPage rolePage)rolePage.RefreshGlobalLimits();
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
        defaultRoot=root;storage=new CatalogStorage(root,true,initialCatalog:initial.Catalog);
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
        next.StateChanged+=(_,_)=>{
            if(next.WindowState!=WindowState.Minimized||shuttingDown)return;
            if(saving||commandBusy||dirty){next.Hide();UpdateTickRate();return;}
            if(navigationHost?.Content is PackageEditorPage editor&&editor.HasUnsavedChanges){next.Hide();UpdateTickRate();}
            else Dispatcher.BeginInvoke(new Action(()=>{if(ReferenceEquals(window,next)&&next.WindowState==WindowState.Minimized)next.Close();}));
        };
        next.Closing+=(_,e)=>{
            if(shuttingDown||closeApproved)return;
            if(closingRequested){e.Cancel=true;return;}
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
                if(MessageBox.Show(target,"设置尚未保存。是否放弃未同步的修改并关闭？","保存设置",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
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
        roleCards=new WrapPanel();packCards=new WrapPanel();navigationHost=new ContentControl();status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)};
        var shell=new DockPanel{Margin=new Thickness(16,8,16,8)};homeShell=shell;window!.Content=navigationHost;navigationHost.Content=shell;
        var nav=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(12,8,12,8)};DockPanel.SetDock(nav,Dock.Top);shell.Children.Add(nav);var logo=Ui.Text("CakePet",24);logo.FontWeight=FontWeights.SemiBold;logo.Margin=new Thickness(0,0,18,0);nav.Children.Add(logo);
        var pages=new ContentControl{Margin=new Thickness(20,18,20,18)};shell.Children.Add(pages);
        var navItems=new List<Button>();void Navigate(FrameworkElement page,int index){pages.Content=page;for(int i=0;i<navItems.Count;i++)navItems[i].Background=Ui.Brush(i==index?"AccentSoft":"Sidebar");}
        var roles=new DockPanel{Margin=new Thickness(12)};
        var homeActions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        homeActions.Children.Add(Ui.Button("＋ 新建角色",NewRole,true));var all=Ui.Light("⋯",()=>{});all.Width=32;all.ToolTip="全部角色操作";var allMenu=new ContextMenu();
        void AllAction(string name,Action action){var item=new MenuItem{Header=name};item.Click+=(_,_)=>Safe(action);allMenu.Items.Add(item);}
        AllAction("召唤全部",()=>_ = RunCommandAsync(new("summon"),RefreshCards));AllAction("召回全部",()=>_ = RunCommandAsync(new("recall"),RefreshCards));AllAction("恢复全部点击",RestoreInput);all.ContextMenu=allMenu;all.Click+=(_,_)=>allMenu.IsOpen=true;homeActions.Children.Add(all);
        var homeTitle=new StackPanel();homeTitle.Children.Add(Ui.Text("我的角色",26));status.Margin=new Thickness(0,5,0,0);homeTitle.Children.Add(status);
        var homeHeading=Ui.Pair(homeTitle,homeActions);homeHeading.Margin=new Thickness(0,0,0,16);DockPanel.SetDock(homeHeading,Dock.Top);roles.Children.Add(homeHeading);roles.Children.Add(new ScrollViewer{Content=roleCards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var materials=new DockPanel{Margin=new Thickness(12)};var importRow=new StackPanel{Orientation=Orientation.Horizontal};
        var import=Ui.Button("导入 ▾",()=>{});var importMenu=new ContextMenu();var zipItem=new MenuItem{Header="导入 ZIP"};zipItem.Click+=(_,_)=>ImportArchive();importMenu.Items.Add(zipItem);var dirItem=new MenuItem{Header="导入目录"};dirItem.Click+=(_,_)=>ImportPack();importMenu.Items.Add(dirItem);import.ContextMenu=importMenu;import.Click+=(_,_)=>importMenu.IsOpen=true;importRow.Children.Add(import);
        importRow.Children.Add(Ui.Button("＋ 新建",()=>CreateNamedPack(defaultRoot,true),true));
        
        var materialsTitle=Ui.Pair(Ui.Caption("素材包管理","创建/导入/编辑 素材包和角色",true),importRow);((TextBlock)((StackPanel)materialsTitle.Children[0]).Children[0]).FontSize=26;materialsTitle.Margin=new Thickness(0,0,0,16);DockPanel.SetDock(materialsTitle,Dock.Top);materials.Children.Add(materialsTitle);materials.Children.Add(new ScrollViewer{Content=packCards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var global=new StackPanel{Margin=new Thickness(12),MaxWidth=900};global.Children.Add(Ui.Text("全局设置",24));
        void GlobalGroup(string name){var t=Ui.Text(name,12,true);t.Margin=new Thickness(2,14,0,7);global.Children.Add(t);}
        GlobalGroup("个性化");
        var themeChoice=new ComboBox{ItemsSource=new[]{"跟随系统","浅色","深色"},SelectedIndex=Ui.ThemePreference(),Width=175};themeChoice.SelectionChanged+=(_,_)=>{if(themeChoice.SelectedIndex<0||themeChoice.SelectedIndex==Ui.ThemePreference())return;Safe(()=>{Ui.SetThemePreference(themeChoice.SelectedIndex);MessageBox.Show("主题将在下次启动软件时生效。","主题");});};global.Children.Add(Ui.Card(Ui.SettingsRow("主题","选择软件界面的显示主题",themeChoice,175)));
        global.Children.Add(Ui.Card(Ui.Pair(Ui.Caption("用户习惯","新角色的设置与默认值"),Ui.Light("进入 ›",EditDefaults))));
        
        var gatesCard=new SettingCard("功能总开关","",initiallyExpanded:false);
        foreach(var feature in RoleMenus.Switches)
        {
            var sw=Ui.Switch(feature.Allowed(catalog.FeatureLimits));
            sw.Click+=async(_,_)=>await ChangeGlobalLimitAsync(feature,sw.IsChecked==true,sw);
            void SyncGate(){if(sw.IsEnabled)sw.IsChecked=feature.Allowed(catalog.FeatureLimits);}
            globalGateRefresh.Add(SyncGate);sw.IsVisibleChanged+=(_,_)=>SyncGate();
            gatesCard.Add(Ui.Pair(Ui.Caption(feature.Name,"允许角色按各自设置运行"),sw));
        }
        global.Children.Add(gatesCard);
        
        var thinkingCard=new SettingCard("碎碎念","控制所有角色和打字统计的显示方式。");
        var policies=new ComboBox{ItemsSource=new[]{"无","仅显示最新","重叠"},SelectedIndex=(int)catalog.ThinkingPolicy,Width=175};
        var policyNote=Ui.Caption("显示策略","新的碎碎念会隐藏此前显示的消息。");
        var locations=new ComboBox{ItemsSource=new[]{"主屏幕底部","托盘左侧","任务栏左侧"},SelectedIndex=(int)catalog.ThinkingLocation,Width=175};
        var typingLink=Ui.Light("设置 ›",EditTyping);
        var typingCaption=Ui.Caption("打字统计","自定义按键计数消息及其显示样式。");
        void UpdateThinkingUi()
        {
            bool enabled=catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None;
            ((TextBlock)policyNote.Children[1]).Text=catalog.ThinkingPolicy switch{ThinkingDisplayPolicy.None=>"关闭所有碎碎念，包括打字统计。",ThinkingDisplayPolicy.Overlap=>"同一位置重叠，新的消息显示在上方。",_=>"新的碎碎念会直接隐藏此前显示的消息。"};
            locations.IsEnabled=enabled;
            ((TextBlock)typingCaption.Children[0]).Foreground=enabled?Ui.Brush("Ink"):System.Windows.Media.Brushes.IndianRed;
            ((TextBlock)typingCaption.Children[1]).Text=enabled?"自定义按键计数消息及其显示样式。":"全局设置 > 碎碎念已关闭";
            ((TextBlock)typingCaption.Children[1]).Foreground=enabled?Ui.Brush("Muted"):System.Windows.Media.Brushes.IndianRed;
        }
        policies.IsVisibleChanged+=(_,_)=>{policies.SelectedIndex=(int)catalog.ThinkingPolicy;UpdateThinkingUi();};
        policies.SelectionChanged+=(_,_)=>{if(policies.SelectedIndex<0)return;Safe(()=>{ChangeThinkingPolicy((ThinkingDisplayPolicy)policies.SelectedIndex);UpdateThinkingUi();});};
        locations.IsVisibleChanged+=(_,_)=>locations.SelectedIndex=(int)catalog.ThinkingLocation;
        locations.SelectionChanged+=(_,_)=>{if(locations.SelectedIndex<0||catalog.ThinkingLocation==(ThinkingLocation)locations.SelectedIndex)return;catalog.ThinkingLocation=(ThinkingLocation)locations.SelectedIndex;QueueSave();};
        thinkingCard.Add(Ui.Pair(policyNote,policies));thinkingCard.Add(Ui.Pair(Ui.Caption("显示位置","所有碎碎念共用的显示区域。"),locations));thinkingCard.Add(Ui.Pair(typingCaption,typingLink));global.Children.Add(thinkingCard);
        UpdateThinkingUi();
        
        var performance=new SettingCard("运行频率","",initiallyExpanded:false);
        performance.Add(Ui.NumberRow("刷新间隔","数值越小，移动越流畅，CPU 占用可能越高（默认 3ms）。",catalog.RefreshIntervalMs,1,50,1,"ms",v=>{catalog.RefreshIntervalMs=(int)v;QueueSave();}));
        GlobalGroup("数据与备份");
        var backup=new SettingCard("备份与恢复","",collapsible:false);backup.Add(Ui.Pair(Ui.Caption("导出软件备份","将软件设置与数据保存为备份文件"),Ui.Button("导出",ExportBackup)));backup.Add(Ui.Pair(Ui.Caption("导入软件备份","从备份文件恢复软件设置与数据"),Ui.Button("导入",ImportArchive)));backup.Add(Ui.Pair(Ui.Caption("重置软件","恢复首次安装状态"),Ui.Button("重置",ResetSoftware)));global.Children.Add(backup);
        GlobalGroup("后台运行");
        var launch=Ui.Switch(catalog.AutoSummon);launch.IsVisibleChanged+=(_,_)=>launch.IsChecked=catalog.AutoSummon;
        launch.Click+=(_,_)=>{catalog.AutoSummon=launch.IsChecked==true;QueueSave();};global.Children.Add(Ui.Card(Ui.Pair(Ui.Caption("启动时召唤角色","软件启动后自动召唤第一个角色"),launch)));
        global.Children.Add(Ui.Card(Ui.Pair(Ui.Caption("托盘图标","在 Windows 设置中选择让 CakePet 始终显示在任务栏通知区域。"),Ui.Light("打开系统设置 ›",OpenTraySettings))));
        GlobalGroup("系统与调试");global.Children.Add(performance);
        global.Children.Add(Ui.Card(Ui.Pair(Ui.Caption("调试","测试与排查软件运行问题"),Ui.Light("进入 ›",OpenDiagnostics))));
        var cleanup=new SettingCard("清理桌面","不修改角色设置。");cleanup.Add(Ui.Pair(Ui.Caption("清除全部食物"),Ui.Button("清除",()=>_ = RunCommandAsync(new("clear-food")))));cleanup.Add(Ui.Pair(Ui.Caption("清除全部定格"),Ui.Button("清除",()=>_ = RunCommandAsync(new("clear-freezes")))));global.Children.Add(cleanup);
        var globalPage=new ScrollViewer{Content=global,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};openGlobalPage=()=>Navigate(globalPage,2);
        foreach(var item in new[]{("首页",(FrameworkElement)roles),("+/-",materials),("全局设置",globalPage)}){int i=navItems.Count;var page=item.Item2;var b=Ui.Light(item.Item1,()=>Navigate(page,i));if(i==1)b.ToolTip="创建/导入/编辑 素材包和角色";navItems.Add(b);nav.Children.Add(b);}
        nav.Children.Add(Ui.Text(Version,11,true));Navigate(roles,0);RefreshCards();
    }
    private void ReleaseLauncherUi()
    {
        if(navigationHost!=null)navigationHost.Content=null;
        homeShell=null;openGlobalPage=null;previews.Clear();globalGateRefresh.Clear();
        roleCards=null!;packCards=null!;navigationHost=null!;status=null;
        ReleaseIdleImages();UpdateTickRate();
    }
    private void ReleaseIdleImages(){foreach(var pair in packages.Values)pair.Images.Clear();packages.Clear();}
    internal void StartResident(){if(started)return;started=true;lastPoll=lastTick=clock.ElapsedMilliseconds;UpdateTickRate();}
    internal void OpenGlobalSettings(){if(navigationHost?.Content is PackageEditorPage draft&&!draft.ConfirmDiscard())return;ShowLauncher();navigationHost.Content=homeShell;openGlobalPage?.Invoke();}
    internal void ShowLauncher(){if(shuttingDown)return;BuildLauncherUi();window!.WindowState=WindowState.Normal;window.Show();window.Activate();UpdateTickRate();}
    private static bool IsStale(HostReply reply)=>reply.SnapshotTick>0&&Environment.TickCount64-reply.SnapshotTick>3000;
    private void Refresh()
    {
        var notice=operationNotice??syncNotice;
        if(window!=null)window.Title="CakePet · "+Version+(closingRequested?" · 正在完成设置操作…":notice!=null?" · "+notice:"");
        if(status!=null)status.Text=$"已召唤 {pets.Count} 个角色"+(notice==null?"":"\n"+notice);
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
        if(IsVisible&&navigationHost?.Content==homeShell&&roleCards!=null&&roleCards.IsVisible)foreach(var preview in previews){preview.Player.Advance(dt);var bitmap=preview.Player.Cursor is {} cursor?preview.Cache.Get(cursor.Current):null;if(preview.Image.Source!=bitmap)preview.Image.Source=bitmap;}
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
            var before=pets.Select(x=>x.InstanceId).ToArray();
            try{UpdateLive(reply);}
            catch(Exception e){LogSyncError("instance update",e);return;}
            if(!dirty&&reply.Catalog!=null)
            {
                try{var priorLimits=catalog.FeatureLimits;storage.AdoptIfChanged(reply.Catalog);if(priorLimits!=catalog.FeatureLimits){foreach(var sync in globalGateRefresh)sync();if(navigationHost?.Content is RoleSettingsPage rolePage)rolePage.RefreshGlobalLimits();}}
                catch(Exception e){LogSyncError("catalog parsing",e);}
            }
            try
            {
                if(!before.SequenceEqual(pets.Select(x=>x.InstanceId))&&navigationHost?.Content==homeShell)RefreshCards();else Refresh();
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
    private void ShowMessage(string message,string title){if(window?.IsVisible==true)MessageBox.Show(window,message,title);else NativeMessage.Show(message,title);}
    private void RestoreInput()=>_ = RunCommandAsync(new("restore-input"),RefreshCards);
    private void BackHome(){navigationHost.Content=homeShell;RefreshCards();if(dirty)StartSave();}
    private void ChangeThinkingPolicy(ThinkingDisplayPolicy value){if(value==catalog.ThinkingPolicy)return;catalog.ThinkingPolicy=value;QueueSave();}
    internal void OpenDiagnostics()=>Safe(()=>{
        if(navigationHost?.Content is PackageEditorPage draft&&!draft.ConfirmDiscard()){ShowLauncher();return;}
        ShowLauncher();
        navigationHost.Content=new DiagnosticsPage(BackHome,OpenMemoryDiagnostics);
    });
    private void OpenMemoryDiagnostics()=>Safe(()=>{
        navigationHost.Content=new DiagnosticsPage(OpenDiagnostics,memoryOnly:true);
    });
    private void EditTyping()=>Safe(()=>{
        var page=new StackPanel{MaxWidth=850,Margin=new Thickness(22)};page.Children.Add(Ui.Light("‹ 返回",BackHome));var heading=Ui.Caption("打字统计","只统计按键次数，不记录按键内容；关闭后停止监听。",true);heading.Margin=new Thickness(0,16,0,16);page.Children.Add(heading);
        var deps=new List<Action>();void Set(Func<TypingSettings,TypingSettings> patch)=>Safe(()=>{ChangeTyping(patch);foreach(var d in deps)d();});var s=catalog.Typing;bool globalEnabled=catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None;
        var main=new SettingCard("打字统计总开关","每次按键触发消息并刷新显示时长。",globalEnabled&&s.Enabled,v=>Set(x=>x with{Enabled=v}),available:globalEnabled,collapsible:false);if(!globalEnabled)main.SetWarning("全局设置 > 碎碎念已关闭");page.Children.Add(main);
        var options=new SettingCard("统计与播放","最近一分钟的按键次数与当天累计值。");page.Children.Add(options);void Refresh()=>options.SetAvailable(globalEnabled&&catalog.Typing.Enabled);deps.Add(Refresh);Refresh();
        options.Add(Ui.NumberRow("显示时长","最后一次按键后保留的时间。",s.Seconds,1,30,1,"秒",v=>Set(x=>x with{Seconds=(int)v})));
        void Flag(string title,string note,bool value,Func<TypingSettings,bool,TypingSettings> patch){var sw=Ui.Switch(value);sw.Click+=(_,_)=>Set(x=>patch(x,sw.IsChecked==true));options.Add(Ui.Pair(Ui.Caption(title,note),sw));}
        Flag("按键速度","最近一分钟内的按键次数。",s.ShowSpeed,(x,v)=>x with{ShowSpeed=v});Flag("今日累计","当天累计的按键次数。",s.ShowToday,(x,v)=>x with{ShowToday=v});
        ThinkingStyleSettings.Add(page,()=>catalog.Typing.Style,patch=>Set(x=>x with{Style=patch(x.Style)}),"打字：126 次/分钟　今日：8,642 次",()=>globalEnabled&&catalog.Typing.Enabled,deps);
        navigationHost.Content=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    });
    private void EditDefaults()=>EditDefaultsAt(0);
    private void EditDefaultsAt(int section)=>Safe(()=>{
        navigationHost.Content=new RoleSettingsPage(()=>new RoleEntry(Guid.Empty,Guid.Empty,"新角色",catalog.Defaults),null,patch=>{catalog.Defaults=SettingLimits.Clamp(patch(new RoleEntry(Guid.Empty,Guid.Empty,"新角色",catalog.Defaults)).Settings.Normalize());QueueSave();},BackHome,true,true,ApplyHabits,ExportHabits,ImportHabits,ResetHabits,section,EditDefaultsAt);
    });
    private void ExportHabits()=>Safe(()=>{var path=ChooseSave("CakePet-user-habits.json","JSON 文件|*.json");if(path!=null)ArchiveIO.Write(path,new System.Text.Json.Nodes.JsonObject{["type"]="cakepet-user-habits",["platform"]="windows",["settings"]=System.Text.Json.JsonSerializer.SerializeToNode(catalog.Defaults,ArchiveIO.Options)}.ToJsonString(ArchiveIO.Options));});
    private void ImportHabits()=>Safe(()=>{var d=new OpenFileDialog{Filter="用户习惯|*.json"};if(d.ShowDialog(window!)!=true)return;var doc=ArchiveIO.Read(d.FileName);if(doc["type"]?.ToString()!="cakepet-user-habits"||doc["platform"]?.ToString()!="windows"||doc["settings"] is not System.Text.Json.Nodes.JsonObject fields)throw new InvalidDataException("不支持的用户习惯文件。");if(MessageBox.Show(window!,"导入后只影响以后新建的角色，已有角色不受影响。","导入用户习惯",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;catalog.Defaults=SettingLimits.Clamp(ArchiveIO.Overlay(catalog.Defaults,fields));QueueSave();EditDefaults();});
    private void ResetHabits()=>Safe(()=>{if(MessageBox.Show(window!,"恢复软件自带的用户习惯？已有角色不受影响。","恢复默认",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;catalog.Defaults=new RoleSettings();QueueSave();EditDefaults();});
    private void ApplyHabits(string group)=>Safe(()=>{
        if(MessageBox.Show(window!,group=="全部"?"将全部用户习惯应用到已有角色？":"将「"+(group.StartsWith("item:")?SettingLimits.Specs.First(x=>x.Key==group[5..]).Label:group)+"」的默认设置和阈值应用到所有已有角色？","应用用户习惯",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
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
        try{await previous;await WaitForPendingSave();var pack=await storage.ImportPackZipAsync(archive);RefreshCards();if(!closingRequested)ShowMessage("已导入素材包："+pack.Name,"导入完成");}
        catch(Exception e){LogSyncError("import-zip",e);operationNotice="导入未完成："+e.Message;Refresh();}
        finally{commandBusy=--queuedCommands>0;if(!commandBusy&&dirty&&!shuttingDown)saveTimer.Start();}
    }
    private void CreateNamedPack(string source,bool edit,string initial="")
    {
        var d=new Window{Title=edit?"创建素材包":"复制素材包",Owner=window,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=420,Height=190,Background=Ui.Brush("Canvas"),ResizeMode=ResizeMode.NoResize};
        var panel=new StackPanel{Margin=new Thickness(20)};panel.Children.Add(Ui.Caption("素材包名称"));var input=new TextBox{Text=initial,Margin=new Thickness(0,8,0,12)};panel.Children.Add(input);
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};row.Children.Add(Ui.Light("取消",()=>d.DialogResult=false));void Confirm(){if(string.IsNullOrWhiteSpace(input.Text)||input.Text.Trim().Length>60){input.Focus();return;}d.DialogResult=true;}
        row.Children.Add(Ui.Button("确定",Confirm,true));panel.Children.Add(row);d.Content=panel;d.Loaded+=(_,_)=>{input.Focus();input.SelectAll();};input.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Confirm();};if(d.ShowDialog()==true)_=RunImportAsync(source,edit,input.Text.Trim());
    }
    private Task RunImportAsync(string source,bool edit=false,string? name=null)
    {
        if(shuttingDown||closingRequested)return Task.CompletedTask;
        var previous=commandTail;queuedCommands++;commandBusy=true;commandRevision++;saveTimer.Stop();
        return commandTail=ExecuteImportAsync(previous,source,edit,name);
    }
    private async Task ExecuteImportAsync(Task previous,string source,bool edit,string? name)
    {
        try
        {
            await previous;await WaitForPendingSave();
            var pack=await storage.ImportAsync(source,name);RefreshCards();if(edit&&!closingRequested)EditPack(pack);
        }
        catch(Exception e){LogSyncError("import",e);operationNotice="导入未完成："+e.Message;Refresh();}
        finally{commandBusy=--queuedCommands>0;if(!commandBusy&&dirty&&!shuttingDown)saveTimer.Start();}
    }
    private string? ChooseSave(string filename,string filter){var d=new SaveFileDialog{FileName=filename,Filter=filter};return d.ShowDialog(window!)==true?d.FileName:null;}
    private void ExportBackup()=>Safe(()=>{var path=ChooseSave("CakePet-backup-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".zip","ZIP 文件|*.zip");if(path!=null)_=RunDataOperationAsync(s=>{s.ExportBackup(path,Version);return "备份已导出。";});});
    private void ImportArchive()=>Safe(()=>{
        var d=new OpenFileDialog{Filter="CakePet ZIP|*.zip"};if(d.ShowDialog(window!)!=true)return;
        if(MessageBox.Show(window!,"导入 ZIP。若为软件备份，将选择性覆盖可兼容的数据，其他数据保留。","导入",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        if(!storage.IsSoftwareBackup(d.FileName)){_=RunZipImportAsync(d.FileName);return;}
        var path=d.FileName;_=RunDataOperationAsync(s=>s.ImportZip(path),true);
    });
    private void ResetSoftware()=>Safe(()=>{if(MessageBox.Show(window!,"清空角色、素材包和设置，恢复首次安装状态？请先导出备份。","重置软件",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;_=RunDataOperationAsync(s=>{s.Reset(defaultRoot);return "已重置软件。";},true);});
    private void ExportRole(RoleEntry role)=>Safe(()=>{var path=ChooseSave("CakePet-role-settings.json","JSON 文件|*.json");if(path!=null)storage.ExportRole(catalog.Roles.Single(x=>x.Id==role.Id),path);});
    private void ImportRole(RoleEntry role)=>Safe(()=>{var d=new OpenFileDialog{Filter="角色设置|*.json"};if(d.ShowDialog(window!)!=true)return;var next=storage.ImportRole(catalog.Roles.Single(x=>x.Id==role.Id),d.FileName);catalog.Update(next);QueueSave();StartSave();RefreshCards();});
    private void EditPack(PackEntry p)=>Safe(()=>{navigationHost.Content=new PackageEditorPage(storage.Resolve(p),()=>{
        if(packages.Remove(storage.Resolve(p),out var old))old.Images.Clear();
        _=RunCommandAsync(new("reload-pack",Pack:p),RefreshCards);
    },BackHome,catalog.Packs.Where(x=>x.Id!=p.Id).Select(x=>(x.Name,storage.Resolve(x))).ToArray());});
    private void ExportPack(PackEntry p)=>Safe(()=>{var pack=GetPack(p.Id).Pack;var name=string.Concat(pack.Name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c));var path=ChooseSave(name+"-v"+pack.Version+".zip","ZIP 文件|*.zip");if(path!=null)_=RunDataOperationAsync(s=>{s.ExportPack(p,path);return "素材包已导出。";});});
    private void NewRole()=>Safe(()=>{
        if(catalog.Packs.Count==0){ImportPack();return;}
        var panel=new StackPanel{Margin=new Thickness(24),MaxWidth=700};panel.Children.Add(Ui.Button("‹ 返回",BackHome));panel.Children.Add(Ui.Text("选择素材包",24));
        foreach(var pack in catalog.Packs){var choice=Ui.Button(pack.Name,()=>Safe(()=>{var role=catalog.AddRole(pack.Id,pack.Name);QueueSave();RefreshCards();Edit(role);}));panel.Children.Add(Ui.Card(choice));}
        navigationHost.Content=new ScrollViewer{Content=panel};
    });
    private void Edit(RoleEntry entry)=>EditAt(entry,0);
    private void EditAt(RoleEntry entry,int section)=>Safe(()=>{
        if(navigationHost?.Content is PackageEditorPage draft&&!draft.ConfirmDiscard()){ShowLauncher();return;}
        ShowLauncher();
        navigationHost!.Content=new RoleSettingsPage(()=>catalog.Roles.Single(x=>x.Id==entry.Id),GetPack(entry.PackId).Pack,patch=>Safe(()=>{
            var old=catalog.Roles.Single(x=>x.Id==entry.Id);var next=patch(old);if(next==old)return;if(!old.Settings.RandomMode.Enabled&&next.Settings.RandomMode.Enabled)next=next with{Settings=next.Settings.RandomMode.Apply(next.Settings,Random.Shared)};if(old.Settings.RandomMode!=next.Settings.RandomMode)randomSchedule.Forget(entry.Id);catalog.Update(next);QueueSave();var latest=catalog.Roles.Single(x=>x.Id==entry.Id);
            // Debounced save sends the changed catalog to the resident host, which reconciles live instances.
            if(!old.Settings.RandomMode.Enabled&&latest.Settings.RandomMode.Enabled&&navigationHost.Content is RoleSettingsPage page){int selected=page.SelectedSection;Dispatcher.BeginInvoke(new Action(()=>{if(ReferenceEquals(navigationHost?.Content,page))EditAt(latest,selected);}));}
        }),BackHome,false,catalog.ThinkingPolicy!=ThinkingDisplayPolicy.None,initialSection:section,reopen:i=>EditAt(catalog.Roles.Single(r=>r.Id==entry.Id),i),instances:()=>pets.Where(p=>p.RoleId==entry.Id).ToArray(),debugInstance:id=>_ = RunCommandAsync(new("debug-instance",entry.Id,id)),globalLimits:()=>catalog.FeatureLimits);
    });
    private void RefreshCards()
    {
        if(homeShell==null){ReleaseIdleImages();Refresh();return;}
        previews.Clear();roleCards.Children.Clear();packCards.Children.Clear();
        foreach(var r in catalog.Roles)
        {
            var panel=new StackPanel{Width=260};
            var header=new Grid();header.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});var identity=Ui.Caption(r.Name,catalog.Packs.FirstOrDefault(p=>p.Id==r.PackId)?.Name??"缺失素材包",true);header.Children.Add(identity);panel.Children.Add(header);
            var image=new Image{Width=230,Height=174,Stretch=System.Windows.Media.Stretch.Uniform};
            var previewArea=new Border{Background=Ui.Brush("Canvas"),CornerRadius=new CornerRadius(9),Padding=new Thickness(10),Margin=new Thickness(0,12,0,10),Child=image};panel.Children.Add(previewArea);
            var active=pets.Any(p=>p.RoleId==r.Id);
            try{var pair=GetPack(r.PackId);var player=new PreviewPlayer(pair.Pack,active?"summoned":"static_pool");if(player.Cursor is {} cursor)image.Source=pair.Images.Get(cursor.Current);previews.Add((image,player,pair.Images));previewArea.MouseLeftButtonUp+=(_,_)=>{player.Tap();image.Source=player.Cursor is {} selected?pair.Images.Get(selected.Current):null;};}catch{}
            
            panel.Children.Add(Ui.Text(active?$"已召唤 · {pets.Count(p=>p.RoleId==r.Id)} 个实例":"未召唤",12,true));
            var row=new WrapPanel{Margin=new Thickness(0,12,0,0)};
            row.Children.Add(Ui.Button(active?"归位":"召唤",()=>_ = RunCommandAsync(new(active?"home":"summon",r.Id),RefreshCards),!active));if(active)row.Children.Add(Ui.Button("召回",()=>_ = RunCommandAsync(new("recall",r.Id),RefreshCards)));row.Children.Add(Ui.Light("设置 ›",()=>Edit(r)));
            var more=Ui.Light("⋯",()=>{});var menu=new ContextMenu();var exportSettings=new MenuItem{Header="导出角色设置"};exportSettings.Click+=(_,_)=>ExportRole(r);menu.Items.Add(exportSettings);var importSettings=new MenuItem{Header="导入角色设置"};importSettings.Click+=(_,_)=>ImportRole(r);menu.Items.Add(importSettings);
            var delete=new MenuItem{Header="删除角色"};delete.Click+=(_,_)=>Safe(()=>{if(MessageBox.Show(window!,"删除角色及其设置？素材包将保留。","删除角色",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;catalog.Roles.RemoveAll(x=>x.Id==r.Id);QueueSave();RefreshCards();});menu.Items.Add(delete);more.ContextMenu=menu;more.Click+=(_,_)=>menu.IsOpen=true;more.Margin=new Thickness(0);more.Padding=new Thickness(10,5,10,5);Grid.SetColumn(more,1);header.Children.Add(more);panel.Children.Add(row);
            var card=Ui.Card(panel);card.Margin=new Thickness(0,0,14,14);roleCards.Children.Add(card);
        }
        foreach(var p in catalog.Packs)
        {
            var left=new StackPanel{Width=240};
            var preview=new Image{Height=126,Stretch=System.Windows.Media.Stretch.Uniform};
            var previewArea=new Border{Background=Ui.Brush("Canvas"),CornerRadius=new CornerRadius(9),Padding=new Thickness(8),Margin=new Thickness(0,0,0,8),Child=preview};left.Children.Add(previewArea);
            previewArea.MouseLeftButtonUp+=(_,_)=>EditPack(p);
            string detail="素材包 · "+catalog.Roles.Count(r=>r.PackId==p.Id)+" 个角色使用";
            try{var pair=GetPack(p.Id);detail="v"+pair.Pack.Version+" · "+catalog.Roles.Count(r=>r.PackId==p.Id)+" 个角色使用";var id=pair.Pack.Candidates("standby/static_pool").Concat(pair.Pack.Candidates("standby/pool")).Concat(pair.Pack.PlayableModes).FirstOrDefault();if(id!=null)preview.Source=pair.Images.Get(pair.Pack.Modes[id].Frames[0]);}catch{}
            left.Children.Add(Ui.Caption(p.Name,detail,true));
            var actions=new StackPanel{Orientation=Orientation.Horizontal};actions.Children.Add(Ui.Button("编辑",()=>EditPack(p)));var more=Ui.Light("⋯",()=>{});more.Width=32;more.ToolTip="素材包操作";var menu=new ContextMenu();
            void Menu(string title,Action action){var item=new MenuItem{Header=title};item.Click+=(_,_)=>Safe(action);menu.Items.Add(item);}
            Menu("加入首页",()=>{catalog.AddRole(p.Id,p.Name);QueueSave();RefreshCards();});Menu("复制素材包",()=>CreateNamedPack(storage.Resolve(p),false,p.Name));Menu("导出素材包",()=>ExportPack(p));Menu("删除素材包",()=>{var count=catalog.Roles.Count(r=>r.PackId==p.Id);if(MessageBox.Show(window!,count==0?"删除这个素材包？":$"删除素材包及使用它的 {count} 个角色？相关角色设置也将删除。","删除素材包",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;_=RunDataOperationAsync(s=>{s.RemovePack(p);return null;});});
            more.ContextMenu=menu;more.Click+=(_,_)=>menu.IsOpen=true;actions.Children.Add(more);actions.HorizontalAlignment=HorizontalAlignment.Right;actions.Margin=new Thickness(0,8,0,0);left.Children.Add(actions);var card=Ui.Card(left);card.Margin=new Thickness(0,0,12,12);packCards.Children.Add(card);
        }
        foreach(var pair in packages.Values)if(!previews.Any(p=>ReferenceEquals(p.Cache,pair.Images)))pair.Images.Clear();
        Refresh();
    }
}
