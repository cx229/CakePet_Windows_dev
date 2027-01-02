using System.Windows.Controls.Primitives;
using System.Windows;
using System.Windows.Controls;
using CakePet.Core;
namespace CakePet.Windows;
internal sealed partial class RoleSettingsPage:UserControl
{
    internal static readonly string[] FlightPolicies=["smart","free","avoid","far"];
    internal static string FlightPolicyName(string key)=>key switch{
        "smart"=>"智能飞跃","free"=>"自由飞跃","avoid"=>"避免扎堆","far"=>"远距离优先",_=>"沿用"};
    private sealed record Option(string Id,string Label);
    private readonly Func<RoleEntry> current;
    private readonly Action<Func<RoleEntry,RoleEntry>> change;
    private readonly List<Action> dependencies=new();
    private Action? refreshLimits;
    internal void RefreshGlobalLimits()=>refreshLimits?.Invoke();
    internal Guid RoleId=>current().Id;
    private Action? openMouse;
    internal void OpenMouse()=>openMouse?.Invoke();
    internal int SelectedSection {get;private set;}
    public RoleSettingsPage(Func<RoleEntry> current,RolePackage? pack,Action<Func<RoleEntry,RoleEntry>> change,Action back,bool defaults=false,bool globalThinking=true,Action<string>? applyHabits=null,Action? exportHabits=null,Action? importHabits=null,Action? resetHabits=null,int initialSection=0,Action<int>? reopen=null,Func<IReadOnlyList<LivePet>>? instances=null,Action<Guid>? debugInstance=null,Func<GlobalFeatureLimits>? globalLimits=null,Action? importRole=null,Action? exportRole=null,Action? renameRole=null,Action? editMaterial=null,Action? resetRole=null,Action? deleteRole=null,Action<string,string?>? editFood=null,Func<string,System.Windows.Media.ImageSource?>? foodPreview=null,bool embedded=false,bool advanced=false,Func<Grid>? dialogRoot=null)
    {
        this.current=current;this.change=change;
        var entry=current();var s=entry.Settings.Normalize();
        var profiles=pack?.Profiles??BehaviorProfiles.Empty;
        bool Supports(string path)=>pack?.Supports(path)??true;
        var petName=defaults?"角色":!string.IsNullOrWhiteSpace(entry.ShortName)?entry.ShortName:string.IsNullOrWhiteSpace(pack?.ShortName)?entry.Name:pack.ShortName;
        var foodName=string.IsNullOrWhiteSpace(pack?.FoodName)?"食物":pack.FoodName;
        GlobalFeatureLimits Limits()=>defaults?new():globalLimits?.Invoke()??new();
        bool MoveOn()=>Limits().Move&&current().Settings.Move;
        bool FoodOn()=>Limits().Feed&&current().Settings.Feed;
        bool ClimbOn()=>MoveOn()&&Limits().Climb&&current().Settings.Climb;
        var root=new DockPanel{Margin=embedded?new Thickness(0):new Thickness(16,8,16,12)};
        if(dialogRoot==null){var local=new Grid{Children={root}};Content=local;dialogRoot=()=>local;}
        else Content=root;
        var nav=new StackPanel();var host=new ContentControl();var overview=new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,0,6,0)};
        var columns=new Grid();columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(320),MinWidth=240});columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(6)});columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star),MinWidth=300});
        var divider=new GridSplitter{Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,Background=Ui.Brush("Line")};Grid.SetColumn(divider,1);var pane=Ui.ContentPane(host);Grid.SetColumn(pane,2);columns.Children.Add(overview);columns.Children.Add(divider);columns.Children.Add(pane);
        bool limitsChanged=false;TextBlock? noThreshold=null;var sections=new List<FrameworkElement>();var buttons=new List<Button>();var summaries=new List<Action>();var thresholdGroups=new List<(string Key,FrameworkElement Group)>();
        var grouped=new Dictionary<int,(int Parent,FrameworkElement Header)>();
        var groupsByParent=new Dictionary<int,int[]>();
        void Select(int index)
        {
            if(index!=SelectedSection)TeachingBar.Navigate(this,advanced?"高级":"设置");
            var requested=index;
            if(grouped.TryGetValue(index,out var link))index=link.Parent;
            SelectedSection=index;host.Content=sections[index];
            if(grouped.TryGetValue(requested,out var target))
                target.Header.Dispatcher.InvokeAsync(()=>target.Header.BringIntoView(),System.Windows.Threading.DispatcherPriority.Loaded);
            for(int i=0;i<buttons.Count;i++)buttons[i].Background=Ui.Brush(i==index?"AccentSoft":"Surface");
            foreach(var refresh in summaries)refresh();
        }
        int mouseIndex=-1;
        void OpenThreshold(int from,bool whole=false)
        {
            var groups=from==mouseIndex&&from>=0?new[]{"鼠标交互"}:from switch{0=>new[]{"显示与交互"},1=>new[]{"移动"},2=>new[]{"觅食"},3=>new[]{"吸附边缘"},4=>new[]{"投食"},5=>new[]{"碎碎念"},6=>new[]{"屏幕适应"},7=>new[]{"随机模式"},_=>new[]{"显示与交互","屏幕适应"}};
            if(whole&&groupsByParent.TryGetValue(from,out var members))
                groups=members.Select(i=>i==mouseIndex?"鼠标交互":i switch{1=>"移动",2=>"觅食",3=>"吸附边缘",4=>"投食",5=>"碎碎念",6=>"屏幕适应",7=>"随机模式",_=>"显示与交互"}).Distinct().ToArray();
            bool any=false;foreach(var g in thresholdGroups){bool show=from<0||groups.Contains(g.Key);g.Group.Visibility=show?Visibility.Visible:Visibility.Collapsed;any|=show;}if(noThreshold!=null)noThreshold.Visibility=any?Visibility.Collapsed:Visibility.Visible;
            var dialog=new PackageEditorPage.InlineEditorDialog(dialogRoot(),"数值范围"){PreferredWidth=860,Content=sections[8]};
            limitsChanged=false;
            try{dialog.ShowDialog();}
            finally{dialog.Content=null;}
            if(limitsChanged&&!advanced)reopen?.Invoke(SelectedSection);
        }
        var menuActions=new List<(string,Action)>();
        if(defaults)
        {
            if(importHabits!=null)menuActions.Add(("导入用户习惯",importHabits));if(exportHabits!=null)menuActions.Add(("导出用户习惯",exportHabits));if(applyHabits!=null)menuActions.Add(("全部应用到已有角色",()=>applyHabits("全部")));if(resetHabits!=null)menuActions.Add(("恢复初始用户习惯",resetHabits));
        }
        else
        {
            menuActions.Add(("数值范围",()=>OpenThreshold(SelectedSection,true)));
            foreach(var (label,action) in new (string,Action?)[]{("导入角色设置",importRole),("导出角色设置",exportRole),("重命名角色",renameRole),("编辑所属素材包",editMaterial),("重置角色",resetRole),("删除角色",deleteRole)})if(action!=null)menuActions.Add((label,action));
        }
        var topBar=new DockPanel{Margin=new Thickness(0,0,0,12)};var backButton=Ui.BackButton(back);DockPanel.SetDock(backButton,Dock.Left);if(!embedded)topBar.Children.Add(backButton);
        var more=Ui.More(menuActions.ToArray());DockPanel.SetDock(more,Dock.Right);topBar.Children.Add(more);foreach(var item in more.ContextMenu!.Items.OfType<MenuItem>().Where(x=>x.Header?.ToString() is "删除角色" or "重置角色" or "恢复初始用户习惯"))item.Foreground=Ui.Brush("Berry");
        var mainTitle=Ui.Caption(defaults?"用户习惯":"主设置",defaults?"":entry.Name,true);((TextBlock)mainTitle.Children[0]).FontSize=20;mainTitle.Margin=new Thickness(8,0,0,0);if(embedded){topBar.Children.Remove(more);nav.Children.Add(Ui.Pair(Ui.Caption(defaults?"新角色的初始设置":"角色设置"),more));}else{topBar.Children.Add(mainTitle);DockPanel.SetDock(topBar,Dock.Top);root.Children.Add(topBar);}root.Children.Add(columns);
        StackPanel Section(string name,string note,bool custom=false)
        {
            int index=sections.Count;var panel=new StackPanel{MaxWidth=820,Margin=new Thickness(16,4,16,12)};var layout=new DockPanel();
            var heading=Ui.Text(name,20);heading.FontWeight=FontWeights.SemiBold;var actions=new StackPanel{Orientation=Orientation.Horizontal};
            if(!custom&&index!=8&&name!="调试")
            {
                var items=new List<(string,Action)>{("数值范围",()=>OpenThreshold(index))};
                if(defaults&&applyHabits!=null)items.Add(("应用本页到已有角色",()=>applyHabits(name)));
                actions.Children.Add(Ui.More(items.ToArray()));
            }
            if(index!=8){var header=Ui.Pair(heading,actions);header.Margin=new Thickness(16,0,16,8);DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);}layout.Children.Add(new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
            sections.Add(layout);var button=Ui.Nav(name,()=>{if(index==8)OpenThreshold(-1);else Select(index);});
            if(index==8)button.ToolTip="数值范围";
            button.Margin=new Thickness(0,0,0,5);button.Padding=new Thickness(12,8,12,8);buttons.Add(button);return panel;
        }
        void Set(Func<RoleSettings,RoleSettings> patch){change(r=>r with{Settings=patch(r.Settings)});if(refreshLimits!=null)refreshLimits();else{foreach(var refresh in dependencies)refresh();foreach(var refresh in summaries)refresh();}}
        void Summary(Func<string> state){var b=buttons[^1];var label=b.Content.ToString()??"";var text=Ui.Text(label,13);var value=Ui.Text("",11,true);var row=Ui.Pair(text,value);row.MinHeight=0;b.Content=row;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;void Refresh(){value.Text=state();value.Foreground=(value.Text.Contains("强制")||value.Text.Contains("全局")||value.Text.Contains("已关闭")&&value.Text!="已关闭")?Ui.Brush("Berry"):Ui.Brush("Muted");}summaries.Add(Refresh);Refresh();}
        void Group(StackPanel page,string title,Func<bool>? visible=null){var t=Ui.Text(title,14,true);t.Margin=new Thickness(4,page.Children.Count==0?0:18,0,6);page.Children.Add(t);if(visible!=null){void Refresh(){t.Visibility=visible()?Visibility.Visible:Visibility.Collapsed;}dependencies.Add(Refresh);Refresh();}}
        SettingCard Card(StackPanel page,string name,string note,bool? enabled=null,Func<RoleSettings,bool,RoleSettings>? setter=null,bool available=true,bool details=true,bool expanded=true,Func<bool>? dependency=null,bool plain=false)
        {
            var c=new SettingCard(name,note,enabled,setter==null?null:v=>Set(r=>setter(r,v)),available,details,expanded,androidLayout:true,headerless:plain);page.Children.Add(c);
            if(!available)c.SetWarning(note);
            if(dependency!=null){void Refresh(){c.Visibility=dependency()?Visibility.Visible:Visibility.Collapsed;c.SetAvailable(available);}dependencies.Add(Refresh);Refresh();}return c;
        }
        var desktopGuide=new DesktopSettingsGuide();
        void HideDesktopGuide()=>desktopGuide.Hide();
        void ShowDesktopGuide(string key,double value)
        {
            var settings=current().Settings.Normalize();
            settings=key switch{"SnapDistance"=>settings with{SnapDistance=value},"OffsetLeft"=>settings with{OffsetLeft=value},"OffsetRight"=>settings with{OffsetRight=value},"OffsetTop"=>settings with{OffsetTop=value},"OffsetBottom"=>settings with{OffsetBottom=value},_=>settings};
            var live=instances?.Invoke();var monitorId=live?.OrderBy(x=>x.InstanceNumber).FirstOrDefault()?.MonitorId;
            var primary=DesktopPlatform.Primary;var monitor=DesktopPlatform.Resolve(string.IsNullOrEmpty(monitorId)?settings.MonitorId:monitorId,new CakePet.Core.Point((primary.Full.Left+primary.Full.Right)/2,(primary.Full.Top+primary.Full.Bottom)/2));
            desktopGuide.Show(settings,monitor,key);
        }
        Window? guideOwner=null;
        void GuideDeactivated(object? sender,EventArgs args)=>HideDesktopGuide();
        Loaded+=(_,_)=>{guideOwner=Window.GetWindow(this);if(guideOwner!=null)guideOwner.Deactivated+=GuideDeactivated;};
        Unloaded+=(_,_)=>{HideDesktopGuide();if(guideOwner!=null)guideOwner.Deactivated-=GuideDeactivated;guideOwner=null;};
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)HideDesktopGuide();};
        var thresholdRefresh=new Dictionary<string,Action>();
        Ui.RangeEdit? RangeFor(string? key,double factor)
        {
            if(key==null||SettingLimits.Specs.FirstOrDefault(x=>x.Key==key) is not {} spec)return null;
            return new(spec.Floor*factor,spec.Ceiling*factor,SettingLimits.FactoryValue(key)*factor,(low,high,normal)=>{
                Set(r=>{
                    var map=new Dictionary<string,SettingLimit>(r.Limits??new());
                    map[key]=new(low/factor,high/factor,normal/factor);
                    return SettingLimits.Clamp(r with{Limits=map});
                });
                if(thresholdRefresh.TryGetValue(key,out var refresh))refresh();
            },spec.Min*factor,spec.Max*factor);
        }
        void Number(SettingCard c,string name,string note,double value,double min,double max,double step,string unit,Func<RoleSettings,double,RoleSettings> setter,string? key=null,double factor=1)
        {
            double? reset=null;
            if(key!=null&&SettingLimits.Specs.FirstOrDefault(x=>x.Key==key) is NumericSetting spec){var limit=SettingLimits.Get(current().Settings,spec);min=limit.Min*factor;max=limit.Max*factor;step=spec.Step*factor;reset=SettingLimits.ResetValue(current().Settings,key)*factor;}
            bool guided=key is "SnapDistance" or "OffsetLeft" or "OffsetRight" or "OffsetTop" or "OffsetBottom";
            var control=Ui.NumberRow(name,note,value,min,max,step,unit,v=>Set(r=>setter(r,v)),androidLayout:true,showGuide:guided?v=>ShowDesktopGuide(key!,v):null,hideGuide:guided?HideDesktopGuide:null,defaultValue:reset,range:RangeFor(key,factor));if(defaults&&applyHabits!=null&&key!=null){var block=new DockPanel();var apply=Ui.Light("应用本项",()=>applyHabits("item:"+key));apply.HorizontalAlignment=HorizontalAlignment.Right;DockPanel.SetDock(apply,Dock.Top);block.Children.Add(apply);block.Children.Add(control);c.Add(block);}else c.Add(control);
        }
        void Flag(SettingCard c,string name,string note,bool value,Func<RoleSettings,bool,RoleSettings> setter){var sw=Ui.Switch(value);sw.Click+=(_,_)=>Set(r=>setter(r,sw.IsChecked==true));c.Add(Ui.Pair(Ui.Caption(name,note),sw));}
        void Directions(SettingCard c,string name,string note,Edge value,Func<RoleSettings,Edge,RoleSettings> setter,bool exclusive=false)
        {
            var row=new UniformGrid{Columns=4};var checks=new Dictionary<Edge,CheckBox>();
            foreach(var (edge,label) in new[]{(Edge.Top,"上"),(Edge.Bottom,"下"),(Edge.Left,"左"),(Edge.Right,"右")})
            {var b=new CheckBox{Content=label,IsChecked=value.HasFlag(edge),Style=(Style)Application.Current.FindResource("Direction"),Margin=new Thickness(4,0,0,0)};checks.Add(edge,b);row.Children.Add(b);b.Click+=(_,_)=>{if(exclusive&&b.IsChecked==true){var opposite=edge switch{Edge.Top=>Edge.Bottom,Edge.Bottom=>Edge.Top,Edge.Left=>Edge.Right,_=>Edge.Left};if(checks.TryGetValue(opposite,out var other))other.IsChecked=false;}Set(r=>setter(r,checks.Where(x=>x.Value.IsChecked==true).Aggregate(Edge.None,(mask,x)=>mask|x.Key)));};}
            var block=new StackPanel();block.Children.Add(Ui.Caption(name,note));row.Margin=new Thickness(0,6,0,0);block.Children.Add(row);c.Add(block);
        }
        var main=Section("基本设置","大小、点击穿透、召唤数量");Group(main,"显示");
        var appearance=Card(main,"","",details:false,plain:true);
        if(defaults||instances==null)Number(appearance,"大小","「"+petName+"」可大可大可大",s.Scale,.5,3,.05,"倍",(r,v)=>r with{Scale=v},"Scale",1);
        else
        {
            var scaleLimit=SettingLimits.Get(current().Settings,SettingLimits.Specs.First(x=>x.Key=="Scale"));
            var sizePanel=new StackPanel();
            var sizeHeader=new Grid();
            var instancePanel=new StackPanel{Margin=new Thickness(24,4,0,0),Visibility=Visibility.Collapsed};
            bool expanded=false;bool? drawnSizeFold=null;
            var fold=Ui.Fold(()=>{expanded=!expanded;instancePanel.Visibility=expanded?Visibility.Visible:Visibility.Collapsed;});
            fold.Width=18;fold.Padding=new Thickness(0);fold.Margin=new Thickness(-18,0,0,0);fold.HorizontalAlignment=HorizontalAlignment.Left;fold.VerticalAlignment=VerticalAlignment.Top;fold.Height=36;fold.Background=System.Windows.Media.Brushes.Transparent;
            var mainSize=Ui.NumberRow("大小","「"+petName+"」可大可大可大",s.Scale,scaleLimit.Min,scaleLimit.Max,.01,"倍",v=>Set(r=>r with{Scale=v}),androidLayout:true,defaultValue:SettingLimits.ResetValue(s,"Scale"),range:RangeFor("Scale",1));
            sizeHeader.Children.Add(mainSize);sizeHeader.Children.Add(fold);sizePanel.Children.Add(sizeHeader);sizePanel.Children.Add(instancePanel);appearance.Add(sizePanel);
            var refreshRows=new List<Action>();Guid[] previous=Array.Empty<Guid>();double previousMax=-1;
            void RefreshInstances()
            {
                var live=instances().ToArray();bool multi=live.Length>1;
                fold.Visibility=multi?Visibility.Visible:Visibility.Collapsed;
                if(drawnSizeFold!=expanded){drawnSizeFold=expanded;fold.Content=Ui.Glyph(expanded?"M4,7 L10,13 L16,7":"M7,4 L13,10 L7,16",11);}instancePanel.Visibility=multi&&expanded?Visibility.Visible:Visibility.Collapsed;
                var ids=live.Select(x=>x.InstanceId).ToArray();
                var latest=current().Settings;
                var bounds=SettingLimits.Get(latest,SettingLimits.Specs.First(x=>x.Key=="Scale"));
                if(bounds!=scaleLimit){scaleLimit=bounds;previousMax=-1;}
                double maximum=Math.Max(scaleLimit.Max,latest.MaxScale);
                if(!previous.SequenceEqual(ids)||previousMax!=maximum)
                {
                    previous=ids;previousMax=maximum;instancePanel.Children.Clear();refreshRows.Clear();
                    foreach(var pet in live)
                    {
                        var row=Ui.NumberRow("实例 "+pet.InstanceNumber,"",pet.CurrentScale,scaleLimit.Min,maximum,.01,"倍",pet.SetInstanceScale,()=>pet.CurrentScale,refreshRows.Add,androidLayout:true,defaultValue:SettingLimits.ResetValue(latest,"Scale"));
                        instancePanel.Children.Add(row);
                    }
                }
                if(expanded&&multi)foreach(var refresh in refreshRows)refresh();
            }
            fold.Click+=(_,_)=>RefreshInstances();
            dependencies.Add(RefreshInstances);RefreshInstances();
            var liveTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
            liveTimer.Tick+=(_,_)=>{if(main.IsVisible&&Window.GetWindow(this)?.WindowState!=WindowState.Minimized)RefreshInstances();};
            Loaded+=(_,_)=>{if(IsVisible)liveTimer.Start();};Unloaded+=(_,_)=>liveTimer.Stop();IsVisibleChanged+=(_,_)=>{if(IsVisible&&IsLoaded)liveTimer.Start();else liveTimer.Stop();};
        }
        
        var interactionPanel=new StackPanel();Group(interactionPanel,"显示");var input=Card(interactionPanel,"","",details:false,plain:true);
        var hit=new ComboBox{ItemsSource=new[]{"像素级命中","画布命中"},SelectedIndex=s.PixelHit?0:1,Width=160};hit.SelectionChanged+=(_,_)=>Set(r=>r with{PixelHit=hit.SelectedIndex==0});input.Add(Ui.Pair(Ui.Caption("命中模式","决定透明区域能否被点击"),hit));
        var clickNote=Ui.Caption("点击穿透","开启后，宠物将不可被点击（按住 Ctrl 临时恢复）");
        var clickSwitch=Ui.Switch(s.ClickThrough);clickSwitch.Click+=(_,_)=>{if(Limits().ClickThrough)Set(r=>r with{ClickThrough=clickSwitch.IsChecked==true});};
        appearance.Add(Ui.Pair(clickNote,clickSwitch));Number(appearance,"召唤数量","同时出现在桌面上的实例数。",s.Count,1,30,1,"个",(r,v)=>r with{Count=(int)v},"Count",1);
        Number(input,"透明度","「"+petName+"」的可见程度",s.Opacity*100,5,100,1,"%",(r,v)=>r with{Opacity=v/100},"Opacity",100);
        void LinkFunctions(StackPanel owner,string title,string ids)
        {
            if(defaults||pack?.Authored==null||editFood==null)return;
            var keys=ids.Split(' ').SelectMany(key=>profiles.FunctionsFor(key)).Distinct().Where(pack.Authored.Functions.ContainsKey).ToArray();
            if(keys.Length==0)return;
            var entry=Ui.Light("编辑功能 ›",()=>editFood("link:"+title,string.Join(" ",keys)));
            entry.ToolTip=title+"相关功能";
            owner.Children.Add(Ui.Pair(Ui.Caption(title),entry));
        }
        var motion=Section("移动","「"+petName+"」的运动行为轨迹学");Summary(()=>!Limits().Move?"全局关闭":MoveOn()?"已开启":"已关闭");Group(motion,"动动动");
        var move=Card(motion,"移动","关闭后，「"+petName+"」将会静悄悄地",s.Move,(r,v)=>r with{Move=v});
        Number(move,"最大速度","「"+petName+"」能跑多快",s.MaxSpeed,100,10000,50,"px/s",(r,v)=>r with{MaxSpeed=v},"MaxSpeed",1);
        LinkFunctions(motion,"拖动角色","motion.drag input.dragStart");
        var movementDetails=new StackPanel();motion.Children.Add(movementDetails);move.AttachFollowing(movementDetails);Group(movementDetails,"重重重");
        var gravity=Card(movementDetails,"重力","万有引力，来自地心的吸引",s.GravityEnabled,(r,v)=>r with{GravityEnabled=v});
        Number(gravity,"重力强度","重力越大，下坠越快",s.Gravity,0,10000,50,"px/s²",(r,v)=>r with{Gravity=v},"Gravity",1);Directions(gravity,"四边重力","上下互斥，左右互斥",s.GravityEdges,(r,v)=>r with{GravityEdges=v},true);
        Group(movementDetails,"弹弹弹");
        var bounce=Card(movementDetails,"边缘反弹","「"+petName+"」撞墙会反弹",s.BounceEnabled,(r,v)=>r with{BounceEnabled=v});Number(bounce,"反弹系数","撞墙后弹回的力道",s.Bounce,0,1,.01,"",(r,v)=>r with{Bounce=v},"Bounce",1);Directions(bounce,"四边弹力","触碰边界时触发反弹",s.BounceEdges,(r,v)=>r with{BounceEdges=v});
        Group(movementDetails,"抛抛抛");
        var thr=Card(movementDetails,"抛掷","拖动「"+petName+"」，抛出去！",s.Throw,(r,v)=>r with{Throw=v});
        Number(thr,"抛掷系数","抛出去的速度倍率",s.ThrowCoefficient,0,5,.05,"倍",(r,v)=>r with{ThrowCoefficient=v},"ThrowCoefficient",1);
        LinkFunctions(movementDetails,"滚动与落地","motion.roll physics.rollEntered physics.throwEnded");
        Group(movementDetails,"攀攀攀");
        var climb=Card(movementDetails,"攀岩走壁","无视重力，踏壁而行，如履平地！",s.Climb,(r,v)=>r with{Climb=v});
        var leap=Card(movementDetails,"飞跃","起跳，起飞！",s.Leap,(r,v)=>r with{Leap=v});
        movementDetails.Children.Remove(leap);climb.AddChild(leap);
        LinkFunctions(movementDetails,"飞跃与落地","motion.leap physics.leapStarted physics.leapLanded");
        var forage=Section("觅食","选择角色寻找食物的方式");
        Summary(()=>!MoveOn()?"移动已关闭":current().Settings.Forage?"已开启":"已关闭");
        Group(forage,"觅食");var forageMaster=Card(forage,"自动觅食","「"+petName+"」会自己找吃的",s.Forage,(r,v)=>r with{Forage=v});
        forageMaster.KeepDisabledRows=true;
        var foragePath=new ComboBox{ItemsSource=new[]{"边缘","跟踪"},SelectedIndex=s.ForagePath=="track"?1:0,Width=140};
        forageMaster.Add(Ui.Pair(Ui.Caption("觅食路径"),foragePath));
        foragePath.SelectionChanged+=(_,_)=>Set(r=>r with{ForagePath=foragePath.SelectedIndex==1?"track":"edge"});
        var forageLeap=Card(forage,"飞跃觅食","攀岩开启时，允许飞跃接近不同边缘的食物",s.ForageLeap,(r,v)=>r with{ForageLeap=v},dependency:()=>current().Settings.ForagePath!="track");
        forageLeap.KeepDisabledRows=true;forage.Children.Remove(forageLeap);forageMaster.AddChild(forageLeap);
        var policyBox=new ComboBox{ItemsSource=FlightPolicies.Select(FlightPolicyName).ToArray(),
            SelectedIndex=Array.IndexOf(FlightPolicies,s.ForageStrategy),MinWidth=128};
        var policyHint=Ui.Text("",12,true);
        forageLeap.Add(Ui.Pair(Ui.Caption("飞跃策略"),policyBox));forageLeap.Add(policyHint);
        Number(forageLeap,"觅食飞跃概率","满足起飞条件后尝试飞跃的概率。没有起飞也会继续沿边追逐。",s.ForageLeapProbability*100,0,100,1,"%",(r,v)=>r with{ForageLeapProbability=v/100},"ForageLeapProbability",100);
        var tuning=new SettingCard("起飞条件","只影响飞跃觅食，不限制一起追逐的角色数量。",initiallyExpanded:false,androidLayout:true);
        forageLeap.AddChild(tuning);
        Number(tuning,"最短飞跃距离","与预计落点的直线距离。",s.ForageMinDistance,0,8,.25,"身长",(r,v)=>r with{ForageMinDistance=v},"ForageMinDistance");
        Number(tuning,"飞跃觅食间隔","从上次飞扑起算，期间仍能走过去。",s.ForageLeapInterval,0,60,1,"秒",(r,v)=>r with{ForageLeapInterval=v},"ForageLeapInterval");
        Number(tuning,"落点避让范围","预计落点相距多近时算作同一处。",s.ForageLandingRange,.25,4,.25,"身长",(r,v)=>r with{ForageLandingRange=v},"ForageLandingRange");
        var capacity=new SettingCard("","",collapsible:false,androidLayout:true,headerless:true);
        Number(capacity,"同一落点飞跃上限","包括当前角色。",s.ForageLandingLimit,1,10,1,"只",(r,v)=>r with{ForageLandingLimit=(int)Math.Round(v)},"ForageLandingLimit");
        tuning.AddChild(capacity,false);
        void DescribeFlight(){
            var key=FlightPolicies[Math.Max(0,policyBox.SelectedIndex)];
            tuning.Visibility=key=="free"?Visibility.Collapsed:Visibility.Visible;
            capacity.Visibility=key=="avoid"?Visibility.Collapsed:Visibility.Visible;
            policyHint.Text=key switch{
                "free"=>"只按概率起飞，允许多只一起飞扑。",
                "avoid"=>"已有伙伴飞向同一处就沿边走。飞跃概率设为 100% 也会避让。",
                "far"=>"沿边路程至少有三个身长才考虑飞跃，也会避开拥挤落点。",
                _=>"有人正在飞向同一处时，起飞机会降至原来的 35%。达到上限就沿边走。"};
        }
        DescribeFlight();policyBox.SelectionChanged+=(_,_)=>{
            if(policyBox.SelectedIndex<0)return;
            DescribeFlight();Set(r=>r with{ForageStrategy=FlightPolicies[policyBox.SelectedIndex]});
        };
        Number(forageMaster,"觅食速度加成","「"+petName+"」将飞速奔向「"+foodName+"」",s.ForageMultiplier,.1,5,.05,"倍",(r,v)=>r with{ForageMultiplier=v},"ForageMultiplier",1);
        dependencies.Add(()=>{forageMaster.SetMasterState(current().Settings.Forage,Limits().Move,"「"+petName+"」会自己找吃的",!MoveOn()?"移动总开关已关闭，此功能暂不生效":null);forageLeap.SetMasterState(current().Settings.ForageLeap,Limits().Climb&&Limits().Leap,"攀岩开启时，允许飞跃接近不同边缘的食物",!ClimbOn()?"需开启移动与攀岩走壁":!Limits().Leap?"全局飞跃已关闭":null);});
        Number(leap,"飞跃概率","概率越高，次次起飞",s.LeapProbability*100,0,100,1,"%",(r,v)=>r with{LeapProbability=v/100},"LeapProbability",100);Number(leap,"飞跃速度","飞向目标边缘的速度。",s.LeapSpeed,100,5000,25,"px/s",(r,v)=>r with{LeapSpeed=v},"LeapSpeed",1);
        LinkFunctions(forage,"觅食移动与飞跃","motion.forage food.forageStarted");LinkFunctions(forage,"食物够不着","food.unreachable");LinkFunctions(forage,"吸引与落空","food.lure food.lureStarted food.lureLost");LinkFunctions(forage,"进食与后续动作","food.consumed");
        var climbing=Section("吸附边缘","贴在边缘休息一会儿");Summary(()=>current().Settings.Snap?"已开启":"已关闭");
        Group(climbing,"吸附边缘");var snap=Card(climbing,"吸附边缘","拖到屏幕边缘松手时吸附，拖出时解除。",s.Snap,(r,v)=>r with{Snap=v});
        Directions(snap,"四边吸附","",s.SnapEdges,(r,v)=>r with{SnapEdges=v});Number(snap,"吸附距离","正值向活动区内延伸，负值需要拖出活动边界后才能吸附。",s.SnapDistance,0,500,5,"px",(r,v)=>r with{SnapDistance=v},"SnapDistance",1);Number(snap,"吸附速度","允许吸附的松手速度上限。",s.SnapSpeed,0,5000,25,"px/s",(r,v)=>r with{SnapSpeed=v},"SnapSpeed",1);
        LinkFunctions(climbing,"吸附与探头","snap physics.snapEntered physics.snapExited");
        var feeding=Section("投食","给「"+petName+"」喂点吃的");bool foodSupported=defaults||pack?.HasFood(s)!=false;Func<bool> foodOn=FoodOn;Summary(()=>!Limits().Feed?"全局关闭":!foodSupported?"强制关闭":FoodOn()?"已开启":"已关闭");Group(feeding,"投食");
        var feedMaster=Card(feeding,"投食","随机刷新掉落「"+foodName+"」，可拖动给「"+petName+"」",s.Feed,(r,v)=>r with{Feed=v});
        var food=feedMaster;
        Number(food,"大小","「"+foodName+"」的大小",s.FoodScale,.1,5,.05,"倍",(r,v)=>r with{FoodScale=v},"FoodScale",1);Number(food,"透明度","「"+foodName+"」的可见程度",s.FoodOpacity*100,5,100,1,"%",(r,v)=>r with{FoodOpacity=v/100},"FoodOpacity",100);
        var feedDetails=new StackPanel();feeding.Children.Add(feedDetails);feedMaster.AttachFollowing(feedDetails);
        if(pack!=null)AddFoodFunctionCards(feedDetails,pack,editFood,foodPreview,()=>current().Settings,patch=>Set(patch));
        Group(feedDetails,"刷新范围");var scope=Card(feedDetails,"","",details:false,plain:true);Flag(scope,"边缘刷新","开启后「"+foodName+"」刷新在边缘",s.FoodAtEdge,(r,v)=>r with{FoodAtEdge=v});
        if(pack?.HasAuthoredFoodEffects!=true){Group(feedDetails,"投食变大");var grow=Card(feedDetails,"投喂变大","投食成功后「"+petName+"」会变大",s.Grow,(r,v)=>r with{Grow=v},expanded:false);
        Number(grow,"变大系数","每次投喂后胖一圈",s.FeedGrowth*100,0,100,1,"%",(r,v)=>r with{FeedGrowth=v/100},"FeedGrowth",100);}
        var maxSize=feedMaster;Number(maxSize,"最大大小","投喂后能长到的最大倍数。",s.MaxScale,.5,10,.05,"倍",(r,v)=>r with{MaxScale=v},"MaxScale",1);
        Group(feedDetails,"随机掉落");var drop=Card(feedDetails,"","",details:false,plain:true);Number(drop,"最大数量","同屏「"+foodName+"」的上限",s.FoodLimit,1,100,1,"个",(r,v)=>r with{FoodLimit=(int)v},"FoodLimit",1);
        var auto=Card(feedDetails,"自动刷新食物","隔一段时间，桌面上会出现「"+foodName+"」",s.AutoFeed,(r,v)=>r with{AutoFeed=v},foodSupported);feedDetails.Children.Remove(auto);drop.AddChild(auto,indent:false);
        auto.Add(new RangeSlider(1,Math.Max(300,s.FoodMaxSeconds),s.FoodMinSeconds,s.FoodMaxSeconds,(lo,hi)=>Set(r=>r with{FoodMinSeconds=(int)lo,FoodMaxSeconds=(int)hi})).SettingsRow("频率","「"+foodName+"」的刷新间隔（秒）"));
        Group(feedDetails,"自动过期");var expiry=Card(feedDetails,"自动过期","一段时间后「"+foodName+"」会消失",s.FoodExpires,(r,v)=>r.WithFoodExpiry(v),expanded:false);
        var expiryRange=SettingLimits.Get(s,SettingLimits.Specs.First(x=>x.Key=="FoodLifetimeSeconds"));var expiryMin=Math.Max(1,expiryRange.Min);var expiryMax=Math.Max(expiryMin,expiryRange.Max);
        var expiryRow=Ui.NumberRow("过期时间","「"+foodName+"」消失的时间（秒）",s.FoodLifetimeSeconds>0?s.FoodLifetimeSeconds:Math.Clamp(60,expiryMin,expiryMax),expiryMin,expiryMax,1,"秒",v=>Set(r=>r with{FoodAutoExpire=r.FoodExpires,FoodLifetimeSeconds=(int)v}),androidLayout:true,defaultValue:SettingLimits.ResetValue(s,"FoodLifetimeSeconds"),range:RangeFor("FoodLifetimeSeconds",1));
        expiry.Add(expiryRow);void RefreshExpiry(){expiryRow.IsEnabled=current().Settings.FoodExpires;}dependencies.Add(RefreshExpiry);RefreshExpiry();
        var thinking=Section("碎碎念","「"+petName+"」的碎碎念");Summary(()=>!globalThinking?"强制关闭":current().Settings.Thinking?"已开启":"已关闭");Group(thinking,"碎碎念");
        var thinkingSwitch=Card(thinking,"碎碎念","显示「"+petName+"」的碎碎念",globalThinking&&s.Thinking,(r,v)=>r with{Thinking=v},available:globalThinking);if(!globalThinking)thinkingSwitch.SetWarning("全局设置 > 碎碎念已关闭");
        var thinkingDetails=new StackPanel();thinking.Children.Add(thinkingDetails);thinkingSwitch.AttachFollowing(thinkingDetails);
        var positionChoice=new ComboBox{ItemsSource=new[]{"主屏幕底部","托盘左侧","任务栏左侧","角色正下方"},SelectedIndex=(int)s.ThoughtLocation,Width=160};
        positionChoice.SelectionChanged+=(_,_)=>{if(positionChoice.SelectedIndex>=0)Set(r=>r with{ThoughtLocation=(ThinkingLocation)positionChoice.SelectedIndex});};
        thinkingSwitch.Add(Ui.Pair(Ui.Caption("显示位置"),positionChoice));
        var frequency=new RangeSlider(1,Math.Max(60,s.ThoughtRestMax),s.ThoughtRestMin,s.ThoughtRestMax,(lo,hi)=>Set(r=>r with{ThoughtRestMin=(int)lo,ThoughtRestMax=(int)hi}),defaultLow:2,defaultHigh:15).SettingsRow("频率","碎碎念的更新时间间隔（秒）");
        ThinkingStyleSettings.Add(thinkingDetails,()=>current().Settings.ThoughtStyle,patch=>Set(r=>r with{ThoughtStyle=patch(r.ThoughtStyle)}),pack?.Texts.Values.FirstOrDefault(x=>!string.IsNullOrWhiteSpace(x))??"碎碎念预览",()=>globalThinking&&current().Settings.Thinking,dependencies,()=>current().Settings,defaults&&applyHabits!=null?key=>applyHabits("item:"+key):null,androidLayout:true,frequency:frequency,rangeFor:RangeFor);
        var area=Section("显示-适应","显示器、多屏幕策略");
        Group(area,"显示器");var display=Card(area,"","",details:false,plain:true);var options=new[]{new Option("","自动 / 主显示器")}.Concat(DesktopPlatform.Screens.Select(x=>new Option(x.Id,x.Id+(x.Primary?"（主显示器）":"")))).ToList();if(!options.Any(x=>x.Id==s.MonitorId))options.Add(new Option(s.MonitorId,s.MonitorId+"（未连接）"));
        var monitor=new ComboBox{ItemsSource=options,DisplayMemberPath="Label",SelectedValuePath="Id",SelectedValue=s.MonitorId,Width=190};monitor.SelectionChanged+=(_,_)=>Set(r=>r with{MonitorId=monitor.SelectedValue as string??""});display.Add(Ui.Pair(Ui.Caption("首选显示器","召唤时优先使用。"),monitor));
        var multi=new ComboBox{ItemsSource=new[]{"跨屏幕","关闭"},SelectedIndex=s.ScreenConnect?0:1,Width=160};multi.SelectionChanged+=(_,_)=>Set(r=>r with{ScreenConnect=multi.SelectedIndex==0});display.Add(Ui.Pair(Ui.Caption("多屏幕策略","跨屏幕时沿多个屏幕的活动区域移动；关闭后仍可手动拖到其他屏幕。"),multi));
        Group(interactionPanel,"活动范围");var activity=Card(interactionPanel,"","",details:false,plain:true);Flag(activity,"左右循环","从最左侧出去，从最右侧回来，反之亦然。",s.HorizontalWrap,(r,v)=>r with{HorizontalWrap=v});
        Flag(activity,"包含任务栏","允许角色活动到任务栏所在区域。",s.FullScreen,(r,v)=>r with{FullScreen=v});
        Group(interactionPanel,"四边偏移");var offsets=Card(interactionPanel,"","",details:false,plain:true);offsets.Add(Ui.Text("正值向内收缩，负值向外扩展。",12,true));Number(offsets,"左侧","",s.OffsetLeft,-500,500,1,"px",(r,v)=>r with{OffsetLeft=v},"OffsetLeft",1);Number(offsets,"右侧","",s.OffsetRight,-500,500,1,"px",(r,v)=>r with{OffsetRight=v},"OffsetRight",1);Number(offsets,"顶部","",s.OffsetTop,-500,500,1,"px",(r,v)=>r with{OffsetTop=v},"OffsetTop",1);Number(offsets,"底部","",s.OffsetBottom,-500,500,1,"px",(r,v)=>r with{OffsetBottom=v},"OffsetBottom",1);
        var random=Section("随机模式","「"+petName+"」的行为会偷偷改变");Summary(()=>current().Settings.RandomMode.Enabled?"已开启":"已关闭");Group(random,"随机模式");
        var randomConfig=s.RandomMode;var randomMaster=Card(random,"随机模式","「"+petName+"」的行为会偷偷改变",randomConfig.Enabled,(r,v)=>r with{RandomMode=r.RandomMode with{Enabled=v}});
        bool RandomOn()=>current().Settings.RandomMode.Enabled;
        var randomDetails=new StackPanel();random.Children.Add(randomDetails);randomMaster.AttachFollowing(randomDetails);Group(randomDetails,"随机项");var randomItems=Card(randomDetails,"","",details:false,plain:true);
        foreach(var (flag,label,note) in new (RandomItems,string,string)[]{(RandomItems.Scale,"大小","0.6–2 倍"),(RandomItems.Opacity,"透明度","30%–100%"),(RandomItems.GravityEnabled,"重力","随机开启或关闭"),(RandomItems.MaxSpeed,"最大速度","500–6000 px/s"),(RandomItems.Gravity,"重力强度","250–3500 px/s²"),(RandomItems.Bounce,"反弹系数","0.45–0.95"),(RandomItems.VerticalGravity,"四边重力 · 上下",""),(RandomItems.HorizontalGravity,"四边重力 · 左右",""),(RandomItems.BounceTop,"四边反弹 · 上",""),(RandomItems.BounceBottom,"四边反弹 · 下",""),(RandomItems.BounceLeft,"四边反弹 · 左",""),(RandomItems.BounceRight,"四边反弹 · 右","")})
            Flag(randomItems,label,note,randomConfig.Items.HasFlag(flag),(r,v)=>r with{RandomMode=r.RandomMode with{Items=v?r.RandomMode.Items|flag:r.RandomMode.Items&~flag}});
        Group(randomDetails,"周期");var period=Card(randomDetails,"","",details:false,plain:true);period.Add(new RangeSlider(1,Math.Max(120,randomConfig.MaxMinutes),randomConfig.MinMinutes,randomConfig.MaxMinutes,(lo,hi)=>Set(r=>r with{RandomMode=r.RandomMode with{MinMinutes=(int)lo,MaxMinutes=(int)hi}}),"分钟").SettingsRow("周期","随机间隔的上下限（分钟）"));
        var limitsPage=Section("数值范围",defaults?"新角色可以调整的数值范围":"限制当前角色设置中可调整的范围");noThreshold=Ui.Text("本页没有可调整的数值阈值。",12,true);noThreshold.Visibility=Visibility.Collapsed;limitsPage.Children.Add(noThreshold);
        foreach(var group in SettingLimits.Specs.GroupBy(x=>x.Group))
        {
            var groupPanel=new StackPanel();limitsPage.Children.Add(groupPanel);thresholdGroups.Add((group.Key,groupPanel));Group(groupPanel,group.Key);var limitsCard=Card(groupPanel,"","",details:false,plain:true);
            foreach(var spec in group)
            {
                var threshold=SettingLimits.Get(current().Settings,spec);var values=new WrapPanel();double factor=spec.Key is "Opacity" or "FoodOpacity" or "FeedGrowth" or "LeapProbability" or "ForageLeapProbability" or "ThoughtStyle.Alpha" or "ThoughtStyle.BackgroundAlpha"?100:1;var lo=Ui.NumericBox(threshold.Min*factor);var hi=Ui.NumericBox(threshold.Max*factor);var def=Ui.NumericBox(SettingLimits.ResetValue(current().Settings,spec.Key)*factor);
                thresholdRefresh[spec.Key]=()=>{
                    var now=current().Settings;var limit=SettingLimits.Get(now,spec);
                    string Format(double v)=>(v*factor).ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);
                    lo.Text=Format(limit.Min);hi.Text=Format(limit.Max);def.Text=Format(SettingLimits.ResetValue(now,spec.Key));
                };
                foreach(var (caption,box) in new[]{("最小",lo),("最大",hi),("默认",def)})
                {
                    box.Width=68;box.ToolTip=caption;var field=new StackPanel{Margin=new Thickness(3)};
                    field.Children.Add(Ui.Text(caption,11,true));field.Children.Add(box);values.Children.Add(field);
                }
                values.Children.Add(Ui.Light("↺",()=>{
                    var culture=System.Globalization.CultureInfo.InvariantCulture;
                    lo.Text=(spec.Min*factor).ToString("0.###",culture);hi.Text=(spec.Max*factor).ToString("0.###",culture);
                    def.Text=(SettingLimits.FactoryValue(spec.Key)*factor).ToString("0.###",culture);
                }));
                var validation=Ui.Text("",12);validation.Foreground=Ui.Brush("Berry");
                validation.Visibility=Visibility.Collapsed;
                values.Children.Add(Ui.Light("应用",()=>{if(!double.TryParse(lo.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var a)||!double.TryParse(hi.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var b)||!double.TryParse(def.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var d)||!double.IsFinite(d)||d<a||d>b||!double.IsFinite(a)||!double.IsFinite(b)||a/factor<spec.Floor||b/factor>spec.Ceiling||(b-a)/factor<spec.Step-1e-9){validation.Foreground=Ui.Brush("Berry");validation.Text=$"请输入 {spec.Floor*factor}～{spec.Ceiling*factor} 范围内的数值，上限需大于下限，默认值需在范围内";validation.Visibility=Visibility.Visible;return;}validation.Visibility=Visibility.Collapsed;Set(r=>{var map=new Dictionary<string,SettingLimit>(r.Limits??new());map[spec.Key]=new(a/factor,b/factor,d/factor);return SettingLimits.Clamp(r with{Limits=map});});limitsChanged=true;validation.Text="已应用";validation.Foreground=Ui.Brush("MintInk");validation.Visibility=Visibility.Visible;}));
                limitsCard.Add(Ui.Pair(Ui.Caption(spec.Label,(spec.Floor*factor)+"–"+(spec.Ceiling*factor)+" "+(factor==100?"%":spec.Unit)),values));limitsCard.Add(validation);
            }
        }
        if(!defaults&&instances!=null&&debugInstance!=null)
        {
            var diagnostics=Section("调试","查看所选实例的运行状态和变量当前值。");
            SetupDebugPage(diagnostics,instances,debugInstance);
        }
        int displayIndex=sections.Count;
        var interaction=Section("显示-交互","命中模式、透明度、活动范围");interaction.Children.Add(interactionPanel);
        mouseIndex=sections.Count;
        openMouse=()=>Select(mouseIndex);
        const string mouseNote="可以只看不追。预装按键反应随跟随一起启停。";
        var mouse=Section("鼠标交互",mouseNote);
        bool gaze=defaults||pack?.SupportsGaze==true;
        if(gaze){
            var eyes=Card(mouse,"视线跟随鼠标","看一会儿再移开视线，不会打断正在做的事。",s.WatchCursor,(r,v)=>r with{WatchCursor=v});
            string[] modes=["glance","natural","often","always"];
            var attention=new ComboBox{ItemsSource=new[]{"偶尔看一眼","自然关注","经常关注","持续注视"},SelectedIndex=Array.IndexOf(modes,s.GazeMode),MinWidth=118};
            var hint=Ui.Text("",12,true);
            eyes.Add(Ui.Pair(Ui.Caption("关注方式"),attention));eyes.Add(hint);
            var timing=new SettingCard("注视节奏","按自然关注设置基准时长。",initiallyExpanded:false,androidLayout:true);
            Number(timing,"注视时长","到时间就移开视线。",s.GazeSeconds,.5,20,.5,"秒",(r,v)=>r with{GazeSeconds=v},"GazeSeconds");
            Number(timing,"休息间隔","休息后再有明显移动才会重新看。",s.GazeRest,0,30,1,"秒",(r,v)=>r with{GazeRest=v},"GazeRest");
            void DescribeEyes(){
                timing.Visibility=attention.SelectedIndex==3?Visibility.Collapsed:Visibility.Visible;
                hint.Text=attention.SelectedIndex switch{
                    0=>"短暂瞥一眼，留更多时间自己玩。",2=>"看得更久，休息间隔更短。",
                    3=>"指针停住也会继续看，动作表情仍然优先。",_=>"指针明显移动时看一会儿，小幅晃动不会延长注视。"};
            }
            DescribeEyes();attention.SelectionChanged+=(_,_)=>{if(attention.SelectedIndex>=0){DescribeEyes();Set(r=>r with{GazeMode=modes[attention.SelectedIndex]});}};
            eyes.AddChild(timing);
            var eyeMotion=new SettingCard("眼球运动","调整目光转动的速度和幅度。",initiallyExpanded:false,androidLayout:true);
            Number(eyeMotion,"转动速度","",s.GazeSpeed,.3,3,.1,"倍",(r,v)=>r with{GazeSpeed=v},"GazeSpeed");
            Number(eyeMotion,"转动幅度","",s.GazeRange,.25,1.3,.05,"倍",(r,v)=>r with{GazeRange=v},"GazeRange");
            eyes.AddChild(eyeMotion);
        }
        bool desktop=pack?.Authored?.DesktopCues(s).Count>0;
        var cues=pack?.Authored?.ActiveMouseEvents(s)??new HashSet<string>();
        bool Has(string key)=>defaults||cues.Contains("mouse."+key);
        bool canReact=defaults||cues.Overlaps(new[]{"mouse.leftDown","mouse.rightDown","mouse.wheelUp","mouse.wheelDown"});
        bool FollowAllowed()=>MoveOn()&&Limits().MouseFollow;
        Summary(()=>{
            var v=current().Settings;var parts=new List<string>();
            if(gaze&&v.WatchCursor)parts.Add("视线");
            if(v.MouseFollow&&FollowAllowed())parts.Add("跟随");
            if(canReact&&v.MouseEvents&&(desktop||v.MouseFollow&&FollowAllowed()))parts.Add("按键");
            return parts.Count==0?"已关闭":string.Join(" · ",parts);
        });
        const string followNote="按住 Ctrl 暂停跟随，松开后继续。";
        var follow=Card(mouse,"跟随鼠标",followNote,s.MouseFollow,(r,v)=>r with{MouseFollow=v});
        var styleBox=new ComboBox{ItemsSource=new[]{"专注跟随","自然跟随","自由活动"},SelectedIndex=s.FollowMode switch{"focus"=>0,"free"=>2,_=>1},MinWidth=108};
        var explain=Ui.Text("",12,true);explain.TextWrapping=TextWrapping.Wrap;
        void Describe()=>explain.Text=styleBox.SelectedIndex switch{
            0=>"一直守在指针附近。拖动角色或食物仍然优先。",
            2=>"偶尔追随远处的指针，平时自由活动。",
            _=>"停靠一会儿后自由活动，指针明显移动时再回来。"};
        Describe();styleBox.SelectionChanged+=(_,_)=>{Describe();Set(r=>r with{FollowMode=styleBox.SelectedIndex switch{0=>"focus",2=>"free",_=>"natural"}});};
        follow.Add(Ui.Pair(Ui.Caption("跟随方式"),styleBox));follow.Add(explain);
        var timeout=new SettingCard("停止关注","指针不再明显移动时，恢复自主生活。",initiallyExpanded:false,androidLayout:true);
        Number(timeout,"等待时间","到达停靠点后，角色可以先休息一会儿。",s.FollowInterest,1,30,1,"秒",(r,v)=>r with{FollowInterest=v},"FollowInterest");
        follow.AddChild(timeout);
        void TimeoutVisibility()=>timeout.Visibility=styleBox.SelectedIndex==0?Visibility.Collapsed:Visibility.Visible;
        TimeoutVisibility();styleBox.SelectionChanged+=(_,_)=>TimeoutVisibility();
        Number(follow,"反应时间","停下后等一会儿再出发，方便直接抓住角色。",s.FollowDelay,0,2000,50,"毫秒",(r,v)=>r with{FollowDelay=v},"FollowDelay");
        Number(follow,"跟随速度","受「移动」中的最大速度限制。",s.MouseSpeed,.5,8,.25,"身长/秒",(r,v)=>r with{MouseSpeed=v},"MouseSpeed");
        Number(follow,"停靠距离","前方拥挤时，角色可能停得更远。",s.MouseDistance,.7,2,.05,"身长",(r,v)=>r with{MouseDistance=v},"MouseDistance");
        var priority=Ui.Switch(s.PreferMouse);
        priority.Click+=(_,_)=>Set(r=>r with{PreferMouse=priority.IsChecked==true});
        var preference=Ui.Pair(Ui.Caption("跟随优先于自动觅食","拖动食物投喂始终优先。"),priority);follow.Add(preference);
        void PriorityVisibility()=>preference.Visibility=styleBox.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;
        PriorityVisibility();styleBox.SelectionChanged+=(_,_)=>PriorityVisibility();
        var sensitivity=Card(mouse,"小范围移动","视线和身体共用灵敏度，眼睛会先注意到移动。",expanded:false);
        Number(sensitivity,"重新关注距离","距离越大，越不容易被小动作吸引。",s.CursorThreshold,.1,1,.05,"身长",(r,v)=>r with{CursorThreshold=v},"CursorThreshold");
        var quiet=Card(mouse,"输入时勿扰","连续按键时暂停跟随和鼠标反应。只检测按键节奏，不读取内容。",s.QuietTyping,(r,v)=>r with{QuietTyping=v},expanded:s.QuietTyping);
        Flag(quiet,"输入时淡化角色","输入结束后恢复原来的透明度。",s.DimTyping,(r,v)=>r with{DimTyping=v});
        Number(quiet,"恢复延迟","短暂停顿时保持勿扰。",s.TypingResume,1,15,.5,"秒",(r,v)=>r with{TypingResume=v},"TypingResume");
        dependencies.Add(()=>follow.SetMasterState(current().Settings.MouseFollow,FollowAllowed(),followNote,
            !Limits().MouseFollow?"全局鼠标跟随已关闭，原设置保留":!Limits().Move?"全局移动已关闭，原设置保留":!MoveOn()?"请先开启移动。":null));
        if(pack?.Authored!=null&&editFood!=null&&!defaults)
            mouse.Children.Add(Ui.Pair(Ui.Caption("鼠标事件"),Ui.Light("编辑功能 ›",()=>editFood("mouse",null))));
        if(canReact){
            var reactions=new SettingCard("响应鼠标操作",desktop?"此素材包允许部分操作在未跟随时触发。":"关闭跟随时暂停响应，保留下面的选择。",s.MouseEvents,v=>Set(r=>r with{MouseEvents=v}),initiallyExpanded:false,androidLayout:true);
            if(desktop)mouse.Children.Add(reactions);else follow.AddChild(reactions);
            if(Has("leftDown"))Flag(reactions,"鼠标左键","按下左键时触发。",s.MouseLeft,(r,v)=>r with{MouseLeft=v});
            if(Has("rightDown"))Flag(reactions,"鼠标右键","按下右键时触发。",s.MouseRight,(r,v)=>r with{MouseRight=v});
            if(Has("wheelUp")||Has("wheelDown"))Flag(reactions,"鼠标滚轮","按滚动方向触发对应动作。",s.MouseWheel,(r,v)=>r with{MouseWheel=v});
        }
        var hiddenSections=new HashSet<int>();
        var expandSections=new List<(int Index,string Title,string Note)>();
        string NativeKey(int i)=>i==mouseIndex?"mouse":i switch{1=>"motion",2=>"forage",3=>"snap",4=>"feed",5=>"thinking",7=>"random",_=>""};
        void NavGroup(string group,params (int Index,string Title,string Note)[] items)
        {
            if(!foodSupported)hiddenSections.Add(4);
            foreach(var it in items)if(NativeKey(it.Index) is {Length:>0} key&&!profiles.Shows(s,key)){
                if(profiles.SectionEnabled(s,key)&&!hiddenSections.Contains(it.Index))expandSections.Add(it);
                hiddenSections.Add(it.Index);
            }
            items=items.Where(it=>!hiddenSections.Contains(it.Index)).ToArray();
            if(items.Length==0)return;
            if(group.Length>0)Group(nav,group);var rows=new StackPanel();var card=Ui.Card(rows);card.Padding=new Thickness(0,8,0,8);card.Margin=new Thickness(0,0,0,8);
            foreach(var (index,title,note) in items)
            {
                if(rows.Children.Count>0)rows.Children.Add(new Border{Height=1,Background=Ui.Brush("Line"),Margin=new Thickness(16,0,16,0)});
                var button=buttons[index];var caption=Ui.Caption(title,note);var trailing=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
                if(button.Content is Grid oldRow&&oldRow.Children[1] is FrameworkElement value){oldRow.Children.Remove(value);trailing.Children.Add(value);}
                var arrow=Ui.Glyph("M7,4 L13,10 L7,16");arrow.Margin=new Thickness(8,0,0,0);trailing.Children.Add(arrow);
                var (path,tint,ink)=index switch
                {
                    var n when n==mouseIndex=>("M4 2 L17 10 L11 11 L15 17 L12 19 L8 13 L4 17 Z","Sky","SkyInk"),
                    1 or 3=>("M3 7 H17 L13 3 M17 13 H3 L7 17","Sky","SkyInk"),
                    2 or 4=>("M2 9 H18 Q16 17 10 17 Q4 17 2 9 Z M6 6 L7 3 M11 6 L12 3","Apricot","ApricotInk"),
                    5=>("M3 3 H17 V14 H10 L6 18 V14 H3 Z M7 8 H13","Peach","Berry"),
                    7=>("M10 2 Q11 9 18 10 Q11 11 10 18 Q9 11 2 10 Q9 9 10 2 Z","Peach","Berry"),
                    _=>("M2 3 H18 V15 H2 Z M10 15 V18 M6 18 H14","Mint","MintInk")
                };
                var symbol=(System.Windows.Shapes.Path)Ui.Glyph(path,14);symbol.Stroke=Ui.Brush("Primary");
                var icon=new Border{Child=symbol,Background=Ui.Brush("AccentSoft"),Width=26,Height=26,CornerRadius=new CornerRadius(9),Margin=new Thickness(0,0,8,0)};
                var label=new DockPanel{Children={icon,caption}};
                button.Content=Ui.Pair(label,trailing);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=new Thickness(14,8,12,8);button.Margin=new Thickness(0);rows.Children.Add(button);
            }
            nav.Children.Add(card);
        }
        if(advanced)
        {
            nav.Children.Clear();
            NavGroup("高级",(9,"调试","运行实例、状态和变量"),(8,"数值范围","在弹窗中调整各项设置的范围"));
        }
        else
        {
        // Keep the old section IDs, deep links and per-section tools. One scroll surface per topic.
        void Topic(string title,string note,params int[] candidates)
        {
            var ids=new List<int>();
            foreach(int id in candidates){
                string key=NativeKey(id);
                if(!foodSupported&&id is 2 or 4){hiddenSections.Add(id);continue;}
                if(key!=""&&!profiles.Shows(s,key)){
                    if(profiles.SectionEnabled(s,key))expandSections.Add((id,"",""));
                    hiddenSections.Add(id);continue;
                }
                ids.Add(id);
            }
            if(ids.Count==0)return;
            int parent=ids[0];
            if(ids.Count>1){
                var stack=new StackPanel{Margin=new Thickness(0,0,0,10)};
                foreach(int id in ids){
                    var source=(DockPanel)sections[id];
                    var head=(FrameworkElement)source.Children[0];
                    var scroller=(ScrollViewer)source.Children[1];
                    var body=(StackPanel)scroller.Content;
                    scroller.Content=null;source.Children.Remove(head);
                    if(stack.Children.Count>0)stack.Children.Add(new Border{Height=1,Margin=new Thickness(16,8,16,18),Background=Ui.Brush("Line")});
                    stack.Children.Add(head);stack.Children.Add(body);
                    grouped[id]=(parent,head);
                }
                groupsByParent[parent]=ids.ToArray();
                sections[parent]=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            }
            NavGroup("",(parent,title,note));
        }
        Topic("基本设置","大小、透明度与点击穿透",0,displayIndex);
        Topic("鼠标交互","视线、跟随与输入勿扰",mouseIndex);
        Topic("移动","速度、重力、抛掷与飞跃",1);
        Topic("吸附与边缘","靠边停一下吸附，往回拉一点轻放",3);
        Topic("投食与觅食","食物外观、刷新与觅食方式",4,2);
        Topic("碎碎念","气泡、内容与显示频率",5);
        Topic("屏幕与显示","显示器与多屏适配",6);
        Topic("随机模式","定时改变角色的行为",7);
        if(expandSections.Count>0){
            var extra=new StackPanel();
            foreach(var it in expandSections)extra.Children.Add(buttons[it.Index]);
            nav.Children.Add(new Expander{Header="查看方案收起的设置",Content=extra});
        }
        if(!embedded&&!defaults&&instances!=null&&debugInstance!=null){var debug=buttons[9];debug.HorizontalContentAlignment=HorizontalAlignment.Center;var card=Ui.Card(debug);card.Padding=new Thickness(0,4,0,4);nav.Children.Add(card);}
        }
        // Refresh only these controls on a host snapshot; never rebuild the settings page.
        void RefreshRestrictions()
        {
            var g=Limits();var raw=current().Settings;
            foreach(var refresh in dependencies)refresh();foreach(var refresh in summaries)refresh();
            clickSwitch.IsChecked=raw.ClickThrough;clickSwitch.IsEnabled=g.ClickThrough;
            var clickRemark=(TextBlock)clickNote.Children[1];clickRemark.Text=g.ClickThrough?"开启后，宠物将不可被点击（按住 Ctrl 临时恢复）":"开启后，宠物将不可被点击（全局点击穿透已关闭）";
            clickRemark.Foreground=g.ClickThrough?Ui.Brush("Muted"):Ui.Brush("Berry");
            move.SetMasterState(raw.Move,g.Move,"关闭后，「"+petName+"」将会静悄悄地",!g.Move?"全局移动已关闭":null);
            climb.SetMasterState(raw.Climb,g.Climb,"无视重力，踏壁而行，如履平地！",!g.Climb?"全局自动攀爬已关闭，原设置保留":null);
            leap.SetMasterState(raw.Leap,g.Leap,"起跳，起飞！",!g.Leap?"全局飞跃已关闭":null);
            feedMaster.SetMasterState(raw.Feed&&foodSupported,g.Feed&&foodSupported,"桌面上刷新食物，可以拖动喂给「"+petName+"」",!g.Feed?"全局投食已关闭，原设置保留":!foodSupported?"素材包缺少食物动画":null);
        }
        refreshLimits=RefreshRestrictions;RefreshRestrictions();
        Select(advanced?9:initialSection==8||hiddenSections.Contains(initialSection)?0:Math.Clamp(initialSection,0,sections.Count-1));
    }
}
