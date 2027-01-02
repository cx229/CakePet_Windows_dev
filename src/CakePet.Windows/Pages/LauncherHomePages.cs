using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CakePet.Core;
using Microsoft.Win32;

namespace CakePet.Windows;

internal sealed partial class Launcher
{
    private sealed class LauncherCard
    {
        public required Border Card;
        public required Image Thumb;
        public required TextBlock Name;
        public required TextBlock Note;
        public TextBlock? Count,Warning;
        public Button? Summon,Recall;
        public Border? Activity;
        public TextBlock? Plan;
        public Grid? RoleActions;
        public Guid PackId;
        public string Root="",Author="";
        public RolePackage? Pack;
        public WpfImageCache? Cache;
        public PreviewPlayer? Player;
        public CatTransition Cat=new();
        public string PreviewStyle="";public bool PreviewTap;
        public bool? Active;
    }
    private readonly Dictionary<Guid,LauncherCard> homeViews=new(),materialViews=new();
    private readonly Dictionary<string,(long Stamp,string Authors,string Name)> materialMetadata=new(StringComparer.OrdinalIgnoreCase);
    private ScrollViewer? homeScroll,materialScroll;
    private static Button StretchButton(string name,Action click)
    {
        var b=Ui.Button(name,click);b.Margin=new Thickness(0);b.HorizontalAlignment=HorizontalAlignment.Stretch;b.MinHeight=36;return b;
    }
    private static FrameworkElement LauncherSubPage(string title,FrameworkElement content,Action back)
    {
        var page=new DockPanel{Tag=title,Margin=new Thickness(16,8,16,12)};
        var header=new DockPanel{Margin=new Thickness(0,0,0,12)};
        var arrow=Ui.BackButton(back);arrow.Margin=new Thickness(0,0,8,0);DockPanel.SetDock(arrow,Dock.Left);header.Children.Add(arrow);
        var text=Ui.Text(title,20);text.FontWeight=FontWeights.SemiBold;text.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(text);DockPanel.SetDock(header,Dock.Top);page.Children.Add(header);page.Children.Add(content);return page;
    }
    private void BuildHomePage()
    {
        Ui.SetArea(Ui.Area.Home);
        var shell=new DockPanel{Margin=new Thickness(16,8,16,12)};homeShell=shell;
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);shell.Children.Add(top);
        var bar=new DockPanel();
        var more=Ui.Light("软件设置",EditDefaults);
        more.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={
            Ui.Glyph("M8 2 H12 L13 5 L16 4 L18 8 L16 10 L18 12 L16 16 L13 15 L12 18 H8 L7 15 L4 16 L2 12 L4 10 L2 8 L4 4 L7 5 Z M13 10 A3 3 0 1 1 7 10 A3 3 0 1 1 13 10",16),
            Ui.Text(" 软件设置",14)}};more.ToolTip="软件设置";
        var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var create=Ui.Button("＋ 创建角色",()=>CreateRole(),true);
        var manage=Ui.Button("素材管理  ›",OpenMaterialPage);
        create.MinWidth=132;manage.Background=Ui.Brush("Surface");
        create.Height=manage.Height=more.Height=40;
        actions.Children.Add(create);actions.Children.Add(manage);actions.Children.Add(more);
        DockPanel.SetDock(actions,Dock.Right);bar.Children.Add(actions);
        var mark=CakeArt.Mark();mark.Margin=new Thickness(0,0,15,0);bar.Children.Add(mark);
        var branding=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var logo=Ui.Text("CakePet",29);logo.FontWeight=FontWeights.Bold;
        branding.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Children={logo,CakeArt.HomeStars()}});branding.Children.Add(Ui.Text("初心丶CX",12,true));bar.Children.Add(branding);
        top.Children.Add(new Border{Background=CakeArt.Wash("StageStart","StageEnd"),CornerRadius=new CornerRadius(23),
            Padding=new Thickness(20,15,15,15),Margin=new Thickness(0,6,10,16),Child=bar});
        status=Ui.Text("",11,true);status.Visibility=Visibility.Collapsed;DockPanel.SetDock(status,Dock.Bottom);shell.Children.Add(status);
        roleCards=new WrapPanel();homeScroll=CardScroll(roleCards);shell.Children.Add(homeScroll);
    }
    private ScrollViewer CardScroll(WrapPanel panel)
    {
        var scroll=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        void Arrange(){var width=scroll.ViewportWidth;if(width<=0||!double.IsFinite(width))return;int columns=Math.Max(1,(int)Math.Floor(width/304));panel.ItemWidth=width/columns;panel.Width=width;}
        scroll.SizeChanged+=(_,_)=>Arrange();scroll.ScrollChanged+=(_,e)=>{if(e.ViewportWidthChange!=0)Arrange();};return scroll;
    }
    private void OpenMaterialPage()
    {
        if(shuttingDown)return;
        Ui.SetArea(Ui.Area.Material);
        if(materialShell==null)
        {
            var body=new DockPanel();
            var actions=new Grid{Margin=new Thickness(0,0,0,12)};actions.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});actions.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            var hint=new Border{Background=Ui.Brush("AccentSoft"),Padding=new Thickness(16,11,16,11),CornerRadius=new CornerRadius(14),
                Child=Ui.Text("修改素材包会影响所有使用它的角色。如需独立编辑，请先复制素材包。",13),Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(hint,Dock.Top);body.Children.Add(hint);
            var create=StretchButton("＋ 新建素材包",()=>Safe(()=>{if(PickSource(true) is {} pack)EditPack(pack);}));create.Margin=new Thickness(0,0,4,0);create.Height=44;create.Background=Ui.Brush("Primary");create.Foreground=Ui.Brush("OnPrimary");actions.Children.Add(create);
            var imports=new Grid();imports.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});imports.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});var importGroup=new Border{Background=Ui.Brush("Surface"),CornerRadius=new CornerRadius(14),Child=imports,Margin=new Thickness(4,0,0,0)};
            Grid.SetColumn(importGroup,1);actions.Children.Add(importGroup);
            var import=StretchButton("导入 ZIP",ImportMaterialZip);import.Height=44;import.Background=Brushes.Transparent;imports.Children.Add(import);
            // Keep ZIP as the Android default; expose Windows directory import via an adjacent dropdown.
            var alternatives=Ui.Light("▾",()=>{});alternatives.Height=44;alternatives.MinWidth=28;alternatives.Margin=new Thickness(2,0,0,0);alternatives.ToolTip="其他导入方式";Grid.SetColumn(alternatives,1);imports.Children.Add(alternatives);
            var menu=new ContextMenu();var dir=new MenuItem{Header="导入目录"};dir.Click+=(_,_)=>ImportPack();menu.Items.Add(dir);alternatives.ContextMenu=menu;alternatives.Click+=(_,_)=>{menu.PlacementTarget=alternatives;menu.IsOpen=true;};
            DockPanel.SetDock(actions,Dock.Top);body.Children.Add(actions);packCards=new WrapPanel();materialScroll=CardScroll(packCards);body.Children.Add(materialScroll);materialShell=LauncherSubPage("素材管理",body,BackHome);
        }
        navigationHost.Content=materialShell;RefreshCards();
    }
    private void ImportMaterialZip()=>Safe(()=>{
        var picker=new OpenFileDialog{Filter="素材包 ZIP|*.zip"};if(picker.ShowDialog(window!)!=true)return;
        if(storage.IsSoftwareBackup(picker.FileName)){ShowMessage("这是软件备份，请在全局设置的备份与恢复中导入。","导入素材包");return;}
        if(Notice.Show("导入后可编辑素材包或加入首页，不会修改原 ZIP 文件。","导入素材包",MessageBoxButton.OKCancel)==MessageBoxResult.OK)_=RunZipImportAsync(picker.FileName);
    });
    private (string Authors,string Name) MaterialIdentity(PackEntry entry)
    {
        var root=storage.Resolve(entry);var path=Path.Combine(root,"modes.jsonc");long stamp=File.GetLastWriteTimeUtc(path).Ticks;
        if(materialMetadata.TryGetValue(root,out var cached)&&cached.Stamp==stamp)return(cached.Authors,cached.Name);
        string authors="",name=entry.Name;
        try
        {
            var doc=ArchiveIO.Read(path);name=doc["name"]?.ToString()??name;
            CatProfiles.UpgradeStock(doc);
            if(doc["authors"] is System.Text.Json.Nodes.JsonArray array)authors=string.Join(", ",array.Select(x=>x is System.Text.Json.Nodes.JsonObject o?o["name"]?.ToString():x?.ToString()).Where(x=>!string.IsNullOrWhiteSpace(x)));
            else authors=doc["author"]?.ToString()??"";
        }catch{}
        materialMetadata[root]=(stamp,authors,name);return(authors,name);
    }
    private RoleEntry? FindRole(Guid id)=>catalog.Roles.FirstOrDefault(x=>x.Id==id);
    private PackEntry? FindPack(Guid id)=>catalog.Packs.FirstOrDefault(x=>x.Id==id);
    private LauncherCard MakeHomeCard(Guid id)
    {
        var thumb=new Image{Width=78,Height=78,Stretch=Stretch.Uniform};
        var imageBox=CakeArt.Portrait(thumb,id,false);
        var name=Ui.CompactText("",17);name.FontWeight=FontWeights.SemiBold;
        var note=Ui.CompactText("",11,true);
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={name,note}};
        var activity=new Border{CornerRadius=new CornerRadius(10),Padding=new Thickness(8,3,8,3),
            HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,6,0,0),Child=Ui.Text("",11)};
        var plan=Ui.CompactText("",11,true);plan.VerticalAlignment=VerticalAlignment.Center;
        plan.Margin=new Thickness(7,6,0,0);
        DockPanel.SetDock(activity,Dock.Left);
        labels.Children.Add(new DockPanel{Children={activity,plan}});
        var top=new DockPanel();
        var grip=CakeArt.Grip();
        var cardMenu=new ContextMenu();var share=Ui.Light("⋯",()=>{cardMenu.IsOpen=true;});
        share.ToolTip="导出角色与更多操作";share.MinWidth=30;share.Padding=new Thickness(5,1,5,1);
        share.MinWidth=28;share.Width=30;share.Height=28;share.Padding=new Thickness(0);share.Margin=new Thickness(0,0,0,6);
        var rail=new StackPanel{Margin=new Thickness(4,0,0,0),VerticalAlignment=VerticalAlignment.Center,Children={share,grip}};
        DockPanel.SetDock(rail,Dock.Right);top.Children.Add(rail);
        top.Children.Add(imageBox);top.Children.Add(labels);
        var settings=StretchButton("设置",()=>{if(FindRole(id) is {} role)EditAt(role,0,"设置");});
        settings.Margin=new Thickness(6,0,0,0);settings.MinWidth=0;settings.Padding=new Thickness(6,4,6,4);
        settings.Background=Ui.Brush("Surface");
        var summon=StretchButton("召唤",()=>_ = RunCommandAsync(new(pets.Any(p=>p.RoleId==id)?"home":"summon",id),RefreshCards));
        var recall=StretchButton("召回",()=>_ = RunCommandAsync(new("recall",id),RefreshCards));
        var actions=new Grid{Margin=new Thickness(0,10,0,0)};
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(70)});
        Grid.SetColumn(summon,1);Grid.SetColumn(settings,2);
        actions.Children.Add(recall);actions.Children.Add(summon);actions.Children.Add(settings);
        var panel=new StackPanel();panel.Children.Add(top);panel.Children.Add(actions);var card=Ui.Card(panel);card.Padding=new Thickness(12);card.Margin=new Thickness(0,0,10,10);
        var view=new LauncherCard{Card=card,Thumb=thumb,Name=name,Note=note,Summon=summon,Recall=recall,RoleActions=actions,Activity=activity,Plan=plan};
        SetRoleActions(view,false);
        card.Cursor=Cursors.Hand;
        var menu=cardMenu;menu.PlacementTarget=share;
        var plans=new MenuItem{Header="切换玩法"};menu.Items.Add(plans);
        menu.Opened+=(_,_)=>{
            plans.Items.Clear();
            if(FindRole(id) is not {} current||view.Pack?.Profiles is not {} profiles){plans.Visibility=Visibility.Collapsed;return;}
            plans.Visibility=profiles.Choices.Count>0?Visibility.Visible:Visibility.Collapsed;
            foreach(var choice in profiles.Choices){
                var option=new MenuItem{Header=choice.Name,ToolTip=choice.Note,IsChecked=profiles.Active(current.Settings)?.Id==choice.Id};
                option.Click+=(_,_)=>{
                    if(FindRole(id) is not {} activeRole)return;
                    catalog.Update(activeRole with{Settings=profiles.Switch(activeRole.Settings,choice.Id)});
                    QueueSave();RefreshCards();
                };
                plans.Items.Add(option);
            }
        };
        AddMenu(menu,"重命名",()=>RenameHomeRole(id));AddMenu(menu,"导出角色…",()=>Safe(()=>ExportCharacter(id)));AddMenu(menu,"导出角色设置",()=>{if(FindRole(id) is {} r)ExportRole(r);});AddMenu(menu,"导入角色设置",()=>{if(FindRole(id) is {} r)ImportRole(r);});menu.Items.Add(new Separator());AddMenu(menu,"删除",()=>DeleteHomeRole(id));
        card.ContextMenu=menu;AttachCardDrag(card,id,false);
        return view;
    }
    private static string HomeTab(RolePackage pack)=>
        pack.HasSkeletalAppearance&&pack.SkeletonEnabled?"形象":"设置";
    private static void SetRoleActions(LauncherCard view,bool active)
    {
        view.Summon!.FontWeight=FontWeights.SemiBold;
        view.Summon.Background=Ui.Brush(active?"Panel":"AccentSoft");view.Summon.Foreground=Ui.Brush("Accent");
        view.Recall!.Background=Ui.Brush("Primary");view.Recall.Foreground=Ui.Brush("OnPrimary");
        view.Summon!.Content=active?"归位":"召唤";view.Recall!.Visibility=active?Visibility.Visible:Visibility.Collapsed;view.RoleActions!.ColumnDefinitions[0].Width=active?new GridLength(1.7,GridUnitType.Star):new GridLength(0);view.RoleActions.ColumnDefinitions[1].Width=new GridLength(1,GridUnitType.Star);view.Recall.Margin=active?new Thickness(0,0,6,0):new Thickness(0);
    }
    private LauncherCard MakeMaterialCard(Guid id)
    {
        var thumb=new Image{Width=64,Height=64,Stretch=Stretch.Uniform};var imageBox=CakeArt.Portrait(thumb,id,true);
        var name=Ui.Text("",18);name.FontWeight=FontWeights.SemiBold;var count=Ui.Text("",11,true);count.Margin=new Thickness(4,0,0,0);count.VerticalAlignment=VerticalAlignment.Bottom;var warning=Ui.Text("",11,true);warning.Foreground=Ui.Brush("Berry");warning.Margin=new Thickness(4,0,0,0);
        var title=new WrapPanel();title.Children.Add(name);title.Children.Add(count);title.Children.Add(warning);var note=Ui.Text("",12,true);var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};labels.Children.Add(title);labels.Children.Add(note);
        var more=Ui.More(("加入首页",()=>CreateRole(id)),("编辑",()=>{if(FindPack(id) is {} p)EditPack(p);}),("复制",()=>{if(FindPack(id) is {} p)CopyMaterial(p);}),("导出 ZIP",()=>{if(FindPack(id) is {} p)ExportPack(p);}),("删除",()=>DeleteMaterial(id)));
        more.VerticalAlignment=VerticalAlignment.Center;foreach(var item in more.ContextMenu!.Items.OfType<MenuItem>().Where(x=>Equals(x.Header,"删除")))item.Foreground=Ui.Brush("Berry");var row=new DockPanel();var grip=CakeArt.Grip();DockPanel.SetDock(grip,Dock.Right);row.Children.Add(grip);DockPanel.SetDock(more,Dock.Right);row.Children.Add(more);DockPanel.SetDock(imageBox,Dock.Left);row.Children.Add(imageBox);row.Children.Add(labels);
        var card=Ui.Card(row);card.Padding=new Thickness(12);card.Margin=new Thickness(0,0,10,10);
        var view=new LauncherCard{Card=card,Thumb=thumb,Name=name,Note=note,Count=count,Warning=warning,PackId=id};
        thumb.ToolTip="角色预览";thumb.MouseLeftButtonUp+=(_,e)=>{if(view.PreviewTap&&view.Player!=null){view.Player.Tap();RenderPreview(view);e.Handled=true;}};
        card.MouseLeftButtonUp+=(_,e)=>{if(e.Handled)return;more.ContextMenu!.PlacementTarget=more;more.ContextMenu.IsOpen=true;e.Handled=true;};
        AttachCardDrag(card,id,true);return view;
    }
    private void AddMenu(ContextMenu menu,string label,Action action){var item=new MenuItem{Header=label};if(label=="删除")item.Foreground=Ui.Brush("Berry");item.Click+=(_,_)=>Safe(action);menu.Items.Add(item);}
    private void AttachCardDrag(Border card,Guid id,bool material)
    {
        System.Windows.Point start=default;bool armed=false;string key=material?"CakePetMaterialOrder":"CakePetHomeOrder";
        card.BorderThickness=new Thickness(2);card.BorderBrush=Brushes.Transparent;
        card.Cursor=Cursors.Hand;
        bool target=false;
        void Highlight(bool drop)
        {
            target=drop;
            card.BorderBrush=drop?Ui.Brush("Accent"):card.IsMouseOver?Ui.Brush("AccentSoft"):Brushes.Transparent;
            card.Background=Ui.Brush(drop?"AccentSoft":"Surface");
        }
        card.MouseEnter+=(_,_)=>Highlight(target);
        card.MouseLeave+=(_,_)=>{armed=false;Highlight(target);};
        card.PreviewMouseLeftButtonDown+=(_,e)=>{
            armed=true;start=e.GetPosition(card);
            for(var obj=e.OriginalSource as DependencyObject;obj!=null&&obj!=card;obj=obj is Visual?VisualTreeHelper.GetParent(obj):LogicalTreeHelper.GetParent(obj))if(obj is Button||(material&&obj is Image)){armed=false;break;}
        };
        card.PreviewMouseLeftButtonUp+=(_,e)=>{
            var open=armed&&!material;armed=false;
            if(open&&FindRole(id) is {} role)
            {
                e.Handled=true;
                Safe(()=>EditAt(role,0,HomeTab(GetRolePreview(role).Pack)));
            }
        };
        card.PreviewMouseMove+=(_,e)=>{
            if(!armed||e.LeftButton!=MouseButtonState.Pressed)return;var point=e.GetPosition(card);if(Math.Abs(point.X-start.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(point.Y-start.Y)<SystemParameters.MinimumVerticalDragDistance)return;armed=false;
            card.Opacity=.55;
            try{DragDrop.DoDragDrop(card,new DataObject(key,id),DragDropEffects.Move);}
            finally{card.Opacity=1;Highlight(false);}
        };
        card.AllowDrop=true;
        card.DragOver+=(_,e)=>{
            bool ok=e.Data.GetData(key) is Guid from&&from!=id;
            if(ok!=target)Highlight(ok);
            e.Effects=ok?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;
        };
        card.DragLeave+=(_,_)=>Highlight(false);
        card.Drop+=(_,e)=>{Highlight(false);if(e.Data.GetData(key) is not Guid from||from==id)return;if(material)MoveSource(false,from.ToString("N"),id.ToString("N"));else{MoveCatalogItem(catalog.Roles,p=>p.Id,from,id);QueueSave();RefreshCards();}e.Handled=true;};
    }
    private static void MoveCatalogItem<T>(List<T> list,Func<T,Guid> key,Guid from,Guid to){int a=list.FindIndex(x=>key(x)==from),b=list.FindIndex(x=>key(x)==to);if(a<0||b<0||a==b)return;var item=list[a];list.RemoveAt(a);list.Insert(b,item);}
    private void RenameHomeRole(Guid id,Action? completed=null)=>Safe(()=>{
        if(FindRole(id) is not {} role)return;var d=Notice.Dialog("重命名角色",400);
        var p=new StackPanel{Margin=new Thickness(16)};p.Children.Add(Ui.Text("角色名称"));var input=new TextBox{Text=role.Name,Margin=new Thickness(0,6,0,12)};p.Children.Add(input);
        p.Children.Add(Ui.Text("角色简称（留空沿用素材包默认角色简称）"));var shortName=new TextBox{Text=role.ShortName,Margin=new Thickness(0,6,0,12)};p.Children.Add(shortName);
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};row.Children.Add(Ui.Light("取消",()=>d.DialogResult=false));void Confirm(){if(!string.IsNullOrWhiteSpace(input.Text))d.DialogResult=true;}row.Children.Add(Ui.Button("确定",Confirm,true));p.Children.Add(row);d.Content=p;d.Loaded+=(_,_)=>{input.Focus();input.SelectAll();};input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter)Confirm();};if(d.ShowDialog()==true&&FindRole(id) is {} latest){catalog.Update(latest with{Name=input.Text.Trim(),ShortName=shortName.Text.Trim()});QueueSave();RefreshCards();completed?.Invoke();}
    });
    private void DeleteHomeRole(Guid id)=>Safe(()=>{if(FindRole(id) is not {} role)return;if(Notice.Show("删除「"+role.Name+"」及其角色设置？素材包将保留。","删除角色",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;catalog.Roles.RemoveAll(r=>r.Id==id);QueueSave();RefreshCards();});
    private void DeleteMaterial(Guid id)=>Safe(()=>{if(FindPack(id) is not {} pack)return;var count=catalog.Roles.Count(r=>r.PackId==id);if(Notice.Show(count==0?"确定删除「"+pack.Name+"」？":"删除「"+pack.Name+"」及使用它的 "+count+" 个角色？"+Environment.NewLine+string.Join(Environment.NewLine,catalog.Roles.Where(r=>r.PackId==id).Select(r=>r.Name)),"删除素材包",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;_=RunDataOperationAsync(s=>{s.RemovePack(pack);return null;});});
    private void EnsurePreview(LauncherCard view,PackEntry? pack,bool active,RoleEntry? role=null)
    {
        try
        {
            if(pack==null){view.Player=null;view.Cache=null;view.Pack=null;view.Thumb.Source=absentPreview;view.Author="";view.Active=active;return;}
            var root=storage.Resolve(pack);var pair=role==null?GetPack(pack.Id):GetRolePreview(role);var authors=MaterialIdentity(pack).Authors;
            var style=catalog.PreviewSource=="blank"?"blank":active&&catalog.HomePreviewMode=="dynamic"?"summoned":catalog.PreviewSource;
            bool tap=view.RoleActions==null&&catalog.PreviewPat&&style!="blank"&&style!="summoned";
            view.Active=active;view.Author=authors;
            if(view.PackId==pack.Id&&view.Root==root&&ReferenceEquals(view.Cache,pair.Images)&&view.PreviewStyle==style&&view.PreviewTap==tap&&(style=="blank"||view.Player!=null))return;
            view.PackId=pack.Id;view.Root=root;view.Pack=pair.Pack;view.Cache=pair.Images;view.PreviewStyle=style;view.PreviewTap=tap;
            view.Cat=new();view.Player=style=="blank"?null:new PreviewPlayer(pair.Pack,style,tap);RenderPreview(view);
        }
        catch{view.Player=null;view.Cache=null;view.Pack=null;view.Thumb.Source=absentPreview;view.Active=active;view.PreviewTap=false;}
    }
    private static readonly ImageSource absentPreview=new DrawingImage(new GeometryDrawing(
        null,new Pen(Brushes.Gray,1.5),Geometry.Parse("M2,2 H28 V28 H2 Z M5,22 L12,14 L18,20 L23,16 L26,20 M5,5 L25,25")));
    private static void RenderPreview(LauncherCard view)
    {
        if(view.PreviewStyle=="blank"){view.Thumb.Source=null;return;}
        var cursor=view.Player?.Cursor;
        if(view.Pack is {} pack&&view.Cache is {} cache)
        {
            try
            {
                if(cursor!=null)
                {
                    // Shared static poses do not need transition sampling.
                    var sample=view.PreviewStyle=="summoned"&&pack.FixedPreview(cursor.Mode.Id)?null:view.Cat.Sample(pack,cursor,Environment.TickCount64);
                    view.Thumb.Source=cache.Get(cursor.Current,sample);
                    return;
                }
            }
            catch(Exception error){System.Diagnostics.Trace.TraceWarning("Card preview: {0}",error.Message);}
            if(view.PreviewStyle=="summoned"&&pack.SkeletonEnabled&&pack.IsPlayable("外出")&&
                pack.Modes.TryGetValue("外出",out var away)&&pack.CatAt(away.Frames[0])?.Has("outing")==true)
            {
                try{view.Thumb.Source=cache.Get(away.Frames[0]);return;}
                catch(Exception error){System.Diagnostics.Trace.TraceWarning("Outing preview: {0}",error.Message);}
            }
        }
        view.Thumb.Source=absentPreview;
    }
    private static void ReconcileCards<T>(WrapPanel panel,Dictionary<Guid,LauncherCard> views,IEnumerable<T> items,Func<T,Guid> key,Func<Guid,LauncherCard> create,Action<LauncherCard,T> update)
    {
        var ordered=items.ToArray();var ids=ordered.Select(key).ToHashSet();
        foreach(var stale in views.Keys.Where(x=>!ids.Contains(x)).ToArray()){panel.Children.Remove(views[stale].Card);views.Remove(stale);}
        for(int i=0;i<ordered.Length;i++)
        {
            var item=ordered[i];var id=key(item);if(!views.TryGetValue(id,out var view)){view=create(id);views.Add(id,view);}
            int old=panel.Children.IndexOf(view.Card);if(old!=i){if(old>=0)panel.Children.RemoveAt(old);panel.Children.Insert(i,view.Card);}update(view,item);
        }
    }
    private void RefreshHomeCards()
    {
        ReconcileCards(roleCards,homeViews,catalog.Roles,r=>r.Id,MakeHomeCard,(view,role)=>{
            bool active=pets.Any(p=>p.RoleId==role.Id);EnsurePreview(view,FindPack(role.PackId),active,role);
            view.Name.Text=role.Name;view.Name.ToolTip=role.Name;
            var plan=view.Pack?.Profiles.Active(role.Settings);
            var by=view.Author.Length==0?"未知作者":"by "+view.Author;
            view.Note.Text=by;view.Note.ToolTip=by;
            view.Plan!.Text=plan?.Name??"";view.Plan.ToolTip=plan?.Note;
            var badge=view.Activity!;var label=(TextBlock)badge.Child;
            badge.Background=Ui.Brush(active?"AccentSoft":"Panel");label.Foreground=Ui.Brush(active?"Accent":"Muted");
            label.Text=active?"✦ 已召唤":"○ 未召唤";
            badge.ToolTip=active?pets.Count(p=>p.RoleId==role.Id)+" 个实例":"未召唤";
            SetRoleActions(view,active);
        });
    }
    private void RefreshMaterialCards()
    {
        ReconcileCards(packCards,materialViews,catalog.Packs,p=>p.Id,MakeMaterialCard,(view,pack)=>{
            EnsurePreview(view,pack,false);var identity=MaterialIdentity(pack);view.Name.Text=identity.Name;var count=catalog.Roles.Count(x=>x.PackId==pack.Id);view.Count!.Foreground=Ui.Brush("SkyInk");view.Count.Text=count>0?$"{count} 个角色使用":"";view.Count.Visibility=count>0?Visibility.Visible:Visibility.Collapsed;
            view.Note.Text=identity.Authors.Length>0?"by "+identity.Authors:"";view.Note.Visibility=identity.Authors.Length>0?Visibility.Visible:Visibility.Collapsed;
            var warning=view.Pack?.Warnings.Count??1;view.Warning!.Text=warning>0?"异常":"";view.Warning.Visibility=warning>0?Visibility.Visible:Visibility.Collapsed;view.Warning.ToolTip=view.Pack!=null?string.Join("\n",view.Pack.Warnings):"素材包无法读取";
        });
    }
    private long previewBudget;
    private void AdvanceLauncherPreviews(long dt)
    {
        var active=navigationHost?.Content==homeShell?homeViews:navigationHost?.Content==materialShell?materialViews:null;var scroll=active==homeViews?homeScroll:materialScroll;if(active==null||scroll==null||!scroll.IsVisible)return;
        // Thumbnails need fewer redraws than the pet. Preserve elapsed playback time.
        previewBudget+=dt;
        if(previewBudget<50)return;
        dt=previewBudget;previewBudget=0;
        var viewport=new Rect(0,0,scroll.ViewportWidth,scroll.ViewportHeight);
        foreach(var view in active.Values)
        {
            if(view.Player==null||!view.Thumb.IsVisible||!view.Card.IsLoaded)continue;
            // EnsurePreview already rendered the static portrait. Revisit it
            // only when the card changes package, appearance or preview style.
            if(view.Thumb.Source!=null&&view.Thumb.Source!=absentPreview&&view.Player.Cursor is {Mode.Frames.Count:1,Mode.Loop:LoopKind.Infinite} portrait&&
                view.Pack is {} pack && pack.FixedPreview(portrait.Mode.Id))continue;
            try{var bounds=view.Card.TransformToAncestor(scroll).TransformBounds(new Rect(0,0,view.Card.ActualWidth,view.Card.ActualHeight));if(!bounds.IntersectsWith(viewport))continue;view.Player.Advance(dt);RenderPreview(view);}catch{}
        }
    }
    private void OpenPersonalizationPage()
    {
        Ui.SetArea(Ui.Area.Settings);
        var content=new StackPanel{MaxWidth=820,Margin=new Thickness(16,4,16,12)};
        SettingCard Module(string title)
        {
            var label=Ui.Text(title,14,true);label.Margin=new Thickness(4,content.Children.Count==0?0:18,0,6);content.Children.Add(label);
            var card=new SettingCard("","",collapsible:false,androidLayout:true,headerless:true);content.Children.Add(card);return card;
        }
        ComboBox Choose(string[] choices,int selected,Action<int> changed)
        {
            var box=new ComboBox{ItemsSource=choices,SelectedIndex=selected,Width=168,MinHeight=34};box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0){changed(box.SelectedIndex);QueueSave();}};return box;
        }
        var home=Module("首页");home.Add(Ui.Pair(Ui.Caption("召唤位置","每次召唤角色的初始位置"),Choose(new[]{"底部中间","随机位置"},catalog.SummonPosition=="random"?1:0,i=>catalog.SummonPosition=i==1?"random":"bottom_center")));
        var previews=Module("角色预览");var sources=new[]{"standby","static_pool","blank"};var patRow=new Grid();var modeRow=new Grid();var displayLink=Ui.Light("编辑功能/动画 ›",()=>OpenPreviewFunctionPicker("首页展示",false));
        void RefreshRows(){bool visible=catalog.PreviewSource!="blank";patRow.Visibility=modeRow.Visibility=displayLink.Visibility=visible?Visibility.Visible:Visibility.Collapsed;}
        FrameworkElement CaptionLink(string title,string note,Button link)
        {
            var p=new StackPanel();var heading=new WrapPanel();heading.Children.Add(Ui.Text(title,14));link.Padding=new Thickness(5,0,0,0);link.Margin=new Thickness(4,0,0,0);heading.Children.Add(link);p.Children.Add(heading);p.Children.Add(Ui.Text(note,12,true));return p;
        }
        var source=Choose(new[]{"普通","静止","空白"},Math.Max(0,Array.IndexOf(sources,catalog.PreviewSource)),i=>{catalog.PreviewSource=sources[i];RefreshRows();});
        previews.Add(Ui.Pair(CaptionLink("首页展示","选择首页角色卡片的展示方式",displayLink),source));
        patRow.Children.Add(Ui.Pair(CaptionLink("预览交互","点击预览角色触发摸摸头",Ui.Light("编辑功能/动画 ›",()=>OpenPreviewFunctionPicker("首页点击反应",true))),Choose(new[]{"开启","关闭"},catalog.PreviewPat?0:1,i=>catalog.PreviewPat=i==0)));
        modeRow.Children.Add(Ui.Pair(CaptionLink("召唤后","召唤后首页的预览方式",Ui.Light("编辑功能/动画 ›",()=>OpenPreviewFunctionPicker("首页展示",false))),Choose(new[]{"保持展示","切换为已召唤展示"},catalog.HomePreviewMode=="dynamic"?1:0,i=>catalog.HomePreviewMode=i==1?"dynamic":"always")));
        patRow.Margin=modeRow.Margin=new Thickness(10,0,0,0);previews.Add(patRow);previews.Add(modeRow);RefreshRows();
        var theme=Module("主题");
        var options=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
        var names=new[]{"跟随系统","浅色","深色"};
        void Mark(int value)
        {
            for(int n=0;n<options.Children.Count;n++)
            {
                var button=(Button)options.Children[n];
                Ui.SelectTile(button,n==value);
                System.Windows.Automation.AutomationProperties.SetName(button,names[n]+(n==value?"，已选":""));
            }
        }
        for(int n=0;n<names.Length;n++)
        {
            int index=n;
            var button=Ui.Light("",()=>Safe(()=>{Ui.SetThemePreference(index);Mark(index);}));
            button.Margin=new Thickness(3);button.Padding=new Thickness(6);
            button.HorizontalAlignment=HorizontalAlignment.Stretch;
            var contentRow=new StackPanel();
            var colors=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Height=22};
            foreach(var hex in (n switch
            {
                1=>new[]{"#FFF6EB","#FFE2A7","#B8F0D9","#6844D8"},
                2=>new[]{"#211E32","#503742","#22463F","#BFAAFF"},
                _=>new[]{"#FFE2A7","#FAD9EB","#55427A","#211E32"}
            }))
                colors.Children.Add(new Border{Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
                    CornerRadius=new CornerRadius(7),Margin=new Thickness(2,0,2,0),Width=24});
            contentRow.Children.Add(colors);
            var label=Ui.Text(names[n],13);label.TextAlignment=TextAlignment.Center;label.Margin=new Thickness(0,5,0,0);
            contentRow.Children.Add(label);button.Content=contentRow;options.Children.Add(button);
        }
        Mark(Ui.ThemePreference());theme.Add(options);
        navigationHost.Content=LauncherSubPage("个性化设置",new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},OpenGlobalSettings);
    }
    private void OpenPreviewFunctionPicker(string title,bool interaction)
    {
        var dialog=new PackageEditorPage.InlineEditorDialog(launcherLayers,title);
        var content=new StackPanel{MaxWidth=820,Margin=new Thickness(16,4,16,12)};
        foreach(var pack in catalog.Packs)
        {
            var id=pack.Id;var button=Ui.Nav("",()=>{if(FindPack(id) is {} latest){dialog.DialogResult=true;OpenPreviewEditor(latest,interaction);}});
            button.Content=Ui.Pair(Ui.Caption(MaterialIdentity(pack).Name),Ui.Glyph("M7,4 L13,10 L7,16"));button.HorizontalContentAlignment=HorizontalAlignment.Stretch;content.Children.Add(Ui.Card(button));
        }
        if(catalog.Packs.Count==0)content.Children.Add(Ui.Text("暂无素材包",12,true));
        dialog.Content=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};dialog.ShowDialog();
    }

}
