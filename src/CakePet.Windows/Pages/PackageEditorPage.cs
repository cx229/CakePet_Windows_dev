using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using CakePet.Core;
using Frame = CakePet.Core.Frame;
namespace CakePet.Windows;

internal sealed partial class PackageEditorPage:UserControl
{
    private PackageEditor editor;
    private readonly bool bindCopy;
    private readonly Func<string,string,Task<string>>? saveCopy;
    private readonly Action saved,back;
    private readonly ContentControl host=new();
    private readonly Grid editorLayers=new();
    private Func<bool>? finishFunctionEdit;
    private bool FinishFunctionEdit()=>finishFunctionEdit?.Invoke()??true;
    private StackPanel? animationList;private ContentControl? animationDetail;private string? selectedAnimation;private JsonObject? resourceCreationSnapshot;private HashSet<string>? resourceCreationImages;
    private readonly TextBlock status=Ui.Text("",12,true);
    private bool dirty;private long editorRevision;private string selectedFolder="";private readonly IReadOnlyList<(string Name,string Root)> otherPacks;private string? selectedText;
    private readonly string[] requiredPaths={"standby/pool","standby/static_pool","pat_head/pat_head","snap/snap_head","snap/pool","snap/pat_head/pat_head","snap/feed/lure","snap/feed/lure_fail","snap/feed/eat","feed/lure","feed/lure_fail","feed/food","feed/eat","touch/lift_up/slow","touch/lift_up/left_medium","touch/lift_up/left_fast","touch/lift_up/right_medium","touch/lift_up/right_fast","touch/roll","touch/jump_down","climb/leap/leap","climb/leap/landing","climb/forage/move","menu/pool","menu/preview","menu/summoned"};
    public PackageEditorPage(string root,Action saved,Action back,IReadOnlyList<(string Name,string Root)>? otherPacks=null,string? linkedScope=null,string? linkedId=null,string? linkedCommand=null,RoleWorkspace? role=null,string? initialTab=null,int initialSection=0,Func<int>? packageUsage=null,Func<string,string,Task<string>>? saveCopy=null,string? jump=null,string? operation=null,bool bindCopy=false)
    {
        this.bindCopy=bindCopy;this.packageUsage=packageUsage;this.saveCopy=saveCopy;
        originalRoot=root;editor=new PackageEditor(root);this.saved=saved;this.back=back;this.otherPacks=otherPacks??Array.Empty<(string,string)>();
        var layout=new DockPanel{Margin=new Thickness(20,12,20,6)};Content=editorLayers;editorLayers.Children.Add(layout);
        this.role=role;section=initialSection;
        jumpId=jump;jumpOperation=operation;
        if(role!=null)LoadLook(role.Current().Look,role.Extras());
        if(Staged)CaptureSaved();
        if(linkedScope!=null&&editor.IsAuthored)
        {
            var done=Ui.Light("返回",()=>{if(ConfirmDiscard())back();});
            done.HorizontalAlignment=HorizontalAlignment.Left;DockPanel.SetDock(done,Dock.Top);layout.Children.Add(done);
            layout.Children.Add(host);AuthoredFunctions(linkedId,linkedCommand is "new" or "copy",linkedScope,linkedCommand);
        }
        else BuildNavigation(layout,initialTab??(role==null?"基本信息":"设置"));
        Unloaded+=(_,_)=>draft?.Dispose();
    }
    internal bool HasUnsavedChanges=>dirty||pending;
    internal string? QuitBarrier=>editingOutfit?"请先保存或取消右侧的装扮编辑":
        busy?"素材包正在处理中，请稍后再退出":
        editorLayers.Children.Count>1?"请先完成当前编辑，再退出 CakePet":
        HasUnsavedChanges?(role!=null?"形象尚未保存":"素材包已修改，已取消退出"):null;
    internal bool ConfirmDiscard()
    {
        if(OutfitPending()||busy||editorLayers.Children.Count>1)return false;
        if(Staged)return !HasUnsavedChanges||ConfirmLeave(false);
        if(!FinishFunctionEdit())return false;
        if(!dirty||CommitChanges(false))return true;
        return Notice.Show("离开后将放弃本次素材包修改。\n"+status.Text,"无法保存素材包",MessageBoxButton.YesNo)==MessageBoxResult.Yes;
    }
    private void Changed(){editorRevision++;dirty=true;if(Staged)MarkPage(activeTab);else status.Text="素材包已修改";}
    private void Safe(Action a)
    {
        try{a();}
        catch(InvalidOperationException e)
        {
            System.Diagnostics.Trace.TraceError(e.ToString());
            Notice.Show("暂时无法完成此操作，请重新选择后再试。","素材包编辑");
        }
        catch(Exception e){Notice.Show(e.Message,"素材包编辑");}
    }
    private bool CommitChanges(bool notify=true){if(!dirty)return true;try{
            if(role!=null||Staged&&draft is {InMemory:true}){dirty=false;pending=true;RefreshUsage();return true;}
            var pack=editor.Save(WpfImageCache.IsReadable);dirty=false;if(Staged){pending=true;status.Text="";RefreshUsage();return true;}status.Text=pack.Warnings.Count==0?"已保存":$"已保存 · {pack.Warnings.Count} 项动画警告";saved();return true;}catch(Exception e){status.Text=e.Message;if(notify)Notice.Show(e.Message,"保存素材包");return false;}}
    private void Save(){if(Staged)Publish(false);else CommitChanges();}
    private HashSet<string> SnapshotImages()=>editor.Images().ToHashSet(StringComparer.OrdinalIgnoreCase);
    private void RemoveNewImages(HashSet<string> original){foreach(var path in editor.Images().Where(x=>!original.Contains(x)))try{if(!editor.ImageReferenced(path))File.Delete(editor.ResourcePath(path));}catch(IOException){}catch(UnauthorizedAccessException){}}
    private void RestoreDocument(JsonObject snapshot){editor.Document.Clear();foreach(var pair in snapshot)editor.Document[pair.Key]=pair.Value?.DeepClone();dirty=false;status.Text="";RefreshMarks();}
    private StackPanel Page(string title,string note)
    {var p=new StackPanel{MaxWidth=900};var header=Ui.Caption(title,note,true);((TextBlock)header.Children[0]).FontSize=24;header.Margin=new Thickness(0,0,0,18);p.Children.Add(header);host.Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};return p;}
    private void Field(StackPanel panel,string label,string value,Action<string> set,bool multiline=false)
    {var box=new TextBox{Text=value,AcceptsReturn=multiline,TextWrapping=TextWrapping.Wrap,MinHeight=multiline?75:32};box.TextChanged+=(_,_)=>{set(box.Text);Changed();};panel.Children.Add(Ui.Card(Ui.Pair(Ui.Caption(label),box,300)));}
    private void Info()
    {
        animationDetail=null;animationList=null;var p=Page("基本信息","");p.MaxWidth=680;p.Margin=new Thickness(32,8,32,12);
        var form=new StackPanel();var card=Ui.Card(form);card.Padding=new Thickness(20,12,20,12);p.Children.Add(card);
        void Row(string label,string value,Action<string>? set,bool multi=false)
        {
            var grid=new Grid{Margin=new Thickness(0,7,0,7)};grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(112)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            var text=Ui.Text(label);text.VerticalAlignment=multi?VerticalAlignment.Top:VerticalAlignment.Center;text.Margin=new Thickness(0,multi?8:0,12,0);grid.Children.Add(text);
            FrameworkElement field;if(set==null)field=Ui.Text(value,13,true);else{var input=new TextBox{Text=value,AcceptsReturn=multi,TextWrapping=TextWrapping.Wrap,MinHeight=multi?90:34,VerticalScrollBarVisibility=multi?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled};input.TextChanged+=(_,_)=>{set(input.Text);Changed();};field=input;}
            Grid.SetColumn(field,1);grid.Children.Add(field);form.Children.Add(grid);
        }
        foreach(var key in new[]{"name","shortName","id"}){var k=key;Row(k switch{"name"=>"素材包名称","shortName"=>"默认角色简称",_=>"标识"},editor.Document[k]?.ToString()??"",v=>{editor.Document[k]=v;if(k=="name"&&role==null)title.Text=v;});}
        var authors=editor.Document["authors"] as JsonArray;Row("作者",authors!=null?string.Join("\n",authors.Select(x=>x?.ToString())):editor.Document["author"]?.ToString()??"",v=>editor.Document["authors"]=StringNodes(v.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x.Length>0)),true);
        Row("备注",editor.Document["note"]?.ToString()??"",v=>editor.Document["note"]=v,true);Row("使用说明",editor.Document["usage"]?.ToString()??"",v=>editor.Document["usage"]=v,true);
        Row("素材包版本",editor.Document["version"]?.ToString()??"1.12",null);
        if(!editor.IsAuthored)p.Children.Add(Ui.Card(Ui.Pair(Ui.Caption("升级功能配置","保留动画、文本和原有绑定，将固定功能转换为条件与行为。"),Ui.Button("升级至 1.30",()=>Safe(()=>{editor.UpgradeLegacy();Changed();SelectTab("功能");})))));
    }
    private static string LoopTitle(string? key)=>key switch{"timed"=>"定时循环","infinite"=>"无限循环",_=>"播放一次"};
    private static string FunctionTitle(string path)=>string.Join(" / ",path.Split('/').Select((x,i)=>x switch{"standby"=>"待机","static_pool"=>"静止待机池","pool"=>path=="menu/pool"?"菜单动画池":"待机池","pat_head"=>"摸摸头","snap"=>"吸附","feed"=>"投食","touch"=>"抛掷","lift_up"=>"提起","roll"=>"滚动","jump_down"=>"落地","climb"=>"攀岩","leap"=>"飞跃","landing"=>"落地","forage"=>"觅食","move"=>"移动","menu"=>"菜单动画","preview"=>"预览","summoned"=>"已召唤","food"=>"食物","eat"=>"吃","lure"=>"引诱","lure_fail"=>"引诱失败","snap_head"=>"吸附","slow"=>"缓慢","left_medium"=>"左中速","left_fast"=>"左快速","right_medium"=>"右中速","right_fast"=>"右快速",_=>x}));
    private void ThinkingBinding(StackPanel page,JsonObject node,bool inherit)
    {
        var card=new SettingCard("碎碎念","设置播放方式与已绑定文本。",collapsible:false);page.Children.Add(card);card.SetExpanded(true);
        var keys=inherit?new[]{"inherit","cycle","hold","off"}:new[]{"cycle","hold","off"};
        string Label(string key)=>key switch{"inherit"=>"继承功能","cycle"=>"轮播","hold"=>"持续",_=>"不播放"};
        var policy=node["thinking"]?["policy"]?.ToString()??(inherit?"inherit":"cycle");
        var combo=new ComboBox{ItemsSource=keys.Select(Label).ToArray(),SelectedIndex=Math.Max(0,Array.IndexOf(keys,policy)),Width=140};
        card.Add(Ui.Pair(Ui.Caption("播放策略",inherit?"继承时使用所属功能的配置。":""),combo));
        var poolPanel=new StackPanel();card.Add(poolPanel);
        JsonObject Ensure(){if(node["thinking"] is not JsonObject t){t=new JsonObject();node["thinking"]=t;}if(t["pool"] is not JsonObject)t["pool"]=new JsonObject();return t;}
        void Refresh()
        {
            poolPanel.Children.Clear();if(combo.SelectedIndex<0||keys[combo.SelectedIndex] is "inherit" or "off"){poolPanel.Visibility=Visibility.Collapsed;return;}poolPanel.Visibility=Visibility.Visible;
            var chosen=node["thinking"]?["pool"] as JsonObject;
            poolPanel.Children.Add(Ui.Pair(Ui.Caption("已绑定碎碎念",(chosen?.Count??0)+" 条文本"),Ui.Light("编辑 ›",()=>{if(EditThinkingPool(node))Refresh();})));

        }
        combo.SelectionChanged+=(_,_)=>{if(combo.SelectedIndex<0)return;Ensure()["policy"]=keys[combo.SelectedIndex];Changed();Refresh();};Refresh();
    }
    private void Functions()
    {
        animationDetail=null;animationList=null;
        if(editor.IsAuthored){
            var id=jumpId;var op=jumpOperation;jumpId=jumpOperation=null;
            if(op=="mouse"||op?.StartsWith("link:")==true)AuthoredFunctions(id,false,"role",op);
            else if(op is "new" or "copy" or "edit" or "delete" or "toggle")AuthoredFunctions(id,op is "new" or "copy","food",op);
            else AuthoredFunctions(id);
            if(op=="plans")Dispatcher.BeginInvoke(new Action(()=>{if(IsLoaded&&EditBehavior())CommitChanges();}));
            return;
        }
        var layout=new DockPanel();var title=Ui.Caption("功能映射","选择一个功能，再为它绑定动画。",true);((TextBlock)title.Children[0]).FontSize=24;title.Margin=new Thickness(0,0,0,12);DockPanel.SetDock(title,Dock.Top);layout.Children.Add(title);
        var tree=new StackPanel{MaxWidth=900};layout.Children.Add(new ScrollViewer{Content=tree,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});host.Content=layout;
        var paths=requiredPaths.Concat(editor.FunctionPaths()).Distinct().ToArray();
        var ordered=new[]{"standby","pat_head","snap","feed","touch","climb","menu"};
        var groups=ordered.Select(x=>(Name:FunctionTitle(x),Paths:paths.Where(p=>p.Split('/')[0]==x&&requiredPaths.Contains(p)).ToArray())).Concat(new[]{(Name:"未定义",Paths:paths.Where(p=>!requiredPaths.Contains(p)).ToArray())});
        var buttons=new Dictionary<string,Button>();string? selected=null;
        void Show(string path)
        {
            selected=path;foreach(var pair in buttons)pair.Value.Background=Ui.Brush(pair.Key==path?"AccentSoft":"Sidebar");
            if(!CommitChanges())return;var snapshot=editor.Document.DeepClone().AsObject();var originalFiles=SnapshotImages();var dialog=EditorDialog(FunctionTitle(path),680,580);
            var page=new StackPanel();var header=Ui.Caption(FunctionTitle(path),path=="standby/pool"?"至少保留一个有效动画。":"为此功能选择可以播放的动画。",true);header.Margin=new Thickness(0,0,0,10);page.Children.Add(header);
            var summary=new StackPanel();page.Children.Add(Ui.Card(summary));
            void RefreshCount(){summary.Children.Clear();var names=editor.Function(path)["modes"]!.AsArray().Select(x=>x?.ToString()??"").ToArray();summary.Children.Add(Ui.Pair(Ui.Caption("绑定动画",names.Length==0?"当前动画：未绑定":"当前动画："+string.Join(" · ",names)),Ui.Light("编辑 ›",()=>{var result=PickResources("动画",names,true);if(result==null)return;if(!TrySetFunctionPool(path,result))return;RefreshCount();})));}

            RefreshCount();if(requiredPaths.Contains(path))ThinkingBinding(page,editor.Function(path),false);else summary.IsEnabled=false;
            DialogBody(dialog,page,()=>{if(CommitChanges())dialog.DialogResult=true;});if(dialog.ShowDialog()!=true){RestoreDocument(snapshot);RemoveNewImages(originalFiles);}
        }
        foreach(var group in groups.Where(g=>g.Paths.Length>0))
        {
            var children=new StackPanel();var folder=ResourceFolder("function:"+group.Name,group.Name,group.Paths.Length+" 个功能",children);
            foreach(var path in group.Paths){var label=FunctionTitle(path);var b=ResourceRow(string.Join(" / ",label.Split(" / ").Skip(1)), "",null,null,()=>Show(path));b.ToolTip=label;buttons[path]=b;children.Children.Add(b);}tree.Children.Add(folder);
        }
        
    }
    private void CreateGroup(bool thinking,Action refresh)
    {
        var name=AskName("新建分组","分组名称");if(name==null)return;Safe(()=>{editor.AddGroup(thinking,name);Changed();refresh();});
    }
    private void GroupList(StackPanel list,bool thinking,string filter,string? selected,Action<string> select,Action refresh)
    {
        list.Children.Clear();foreach(var group in editor.Grouped(thinking))
        {
            var ids=group.Ids.Where(id=>id.Contains(filter,StringComparison.OrdinalIgnoreCase)||(thinking&&(editor.Thinkings[id]?["text"]?.ToString()??"").Contains(filter,StringComparison.OrdinalIgnoreCase))).ToArray();
            if(filter.Length>0&&ids.Length==0)continue;
            var head=new DockPanel();if(group.Name!="未分组"){var more=Ui.Light("⋯",()=>{});more.Width=24;more.MinWidth=0;more.Padding=new Thickness(2);more.Margin=new Thickness(0);var menu=new ContextMenu();foreach(var (label,action) in new (string,Action)[]{("上移",()=>editor.MoveGroup(thinking,group.Name,-1)),("下移",()=>editor.MoveGroup(thinking,group.Name,1)),("解散",()=>{if(Notice.Show("解散分组？资源会保留。","解散",MessageBoxButton.YesNo)==MessageBoxResult.Yes)editor.DissolveGroup(thinking,group.Name);})}){var item=new MenuItem{Header=label};item.Click+=(_,_)=>Safe(()=>{action();Changed();refresh();});menu.Items.Add(item);}more.ContextMenu=menu;more.Click+=(_,_)=>menu.IsOpen=true;DockPanel.SetDock(more,Dock.Right);head.Children.Add(more);}
            
            var body=new StackPanel();var folder=ResourceFolder((thinking?"text:":"animation:")+group.Name,group.Name,group.Ids.Length+" 个",body,head,filter.Length>0);
            LoadOnExpand(folder,()=>{foreach(var id in ids){var label=thinking?(editor.Thinkings[id]?["text"]?.ToString()??id):id;var res=thinking?null:editor.Frames(id).FirstOrDefault()?["res"]?.ToString();var button=ResourceRow(thinking?label:label+" · "+editor.Frames(id).Count+"帧",thinking?"":LoopTitle(editor.Mode(id)["loopMode"]?.ToString())+(editor.Mode(id)["nextMode"] is JsonNode next?" · → "+next.ToString():""),res==null?null:Thumbnail(editor,res,40),null,()=>{select(id);Highlight(list,id);});button.Tag=id;button.Background=Ui.Brush(id==(thinking?selectedText:selectedAnimation)?"AccentSoft":"Surface");var more=Ui.More(("编辑",()=>{select(id);Highlight(list,id);}));more.Width=24;more.Padding=new Thickness(2);more.Margin=new Thickness(2,0,0,0);var item=new Grid();item.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});item.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(24)});item.Children.Add(button);Grid.SetColumn(more,1);item.Children.Add(more);body.Children.Add(item);}});
            list.Children.Add(folder);
        }
    }
    private void MembershipEditor(StackPanel page,bool thinking,string id,Action refresh)
    {
        var summary=Ui.Caption("所属分组",string.Join(" · ",editor.Membership(thinking,id)));page.Children.Add(Ui.Card(Ui.Pair(summary,Ui.Light("编辑 ›",()=>{
            var dialog=EditorDialog("修改所属分组",440,460);var panel=new StackPanel();var chosen=editor.Membership(thinking,id).ToHashSet();
            foreach(var group in editor.Groups(thinking)){var check=ResourceCheck(chosen.Contains(group));check.Click+=(_,_)=>{if(check.IsChecked==true)chosen.Add(group);else chosen.Remove(group);};panel.Children.Add(Ui.Card(Ui.Pair(Ui.Caption(group),check)));}
            DialogBody(dialog,panel,()=>{editor.SetMembership(thinking,id,chosen);Changed();dialog.DialogResult=true;});if(dialog.ShowDialog()==true)refresh();
        }))));
    }
    // Animation list and detail are independent. Merely selecting a mode must not
    // create an editing transaction, scan assets or construct the frame editor.
    private Action? refreshAnimationList;
    
    private static string PlaybackSummary(JsonObject mode)
    {
        var kind=PlaybackKind(mode);
        if(kind!="timed")return LoopTitle(kind);
        var lo=ReadInt(mode["duration"]?["min"],3000);var hi=Math.Max(lo,ReadInt(mode["duration"]?["max"],4000));
        return "定时循环（"+(lo==hi?lo.ToString():lo+"–"+hi)+"ms）";
    }
    private static string PlaybackKind(JsonObject mode)=>mode["loopMode"]?.ToString()??(mode["loop"]?.ToString()=="true"?(mode["duration"] is JsonObject?"timed":"infinite"):"off");
    private string[] ModeChainNames(string start,JsonObject? overrides=null)
    {
        var names=new List<string>();var visited=new HashSet<string>();string? next=start;
        while(!string.IsNullOrEmpty(next))
        {
            if(!visited.Add(next)){names.Add(next);names.Add("◎");break;}
            names.Add(next);var mode=overrides?[next] as JsonObject??editor.Modes[next] as JsonObject;
            if(mode==null)break;if(PlaybackKind(mode)=="infinite"){names.Add("∞");break;}next=mode["nextMode"]?.ToString();
        }
        return names.ToArray();
    }
    private string SuccessorSummary(JsonObject mode)=>mode["nextMode"] is JsonNode next&&!string.IsNullOrWhiteSpace(next.ToString())?string.Join(" > ",ModeChainNames(next.ToString())):"自动（由系统决定）";
    private static string AnimationThinkingSummary(JsonObject mode)=>mode["thinking"]?["policy"]?.ToString() switch{"cycle"=>"轮播 · "+(mode["thinking"]?["pool"] as JsonObject)?.Count+" 条","hold"=>"持续 · "+(mode["thinking"]?["pool"] as JsonObject)?.Count+" 条","off"=>"不播放",_=>"跟随功能"};
    private static bool ValidAnimationName(string name)=>!string.IsNullOrWhiteSpace(name)&&name.Length<=40&&name.IndexOfAny(new[]{'/','\\','\r','\n'})<0;
    private void Animations()
    {
        var split=new Grid();split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(320),MinWidth=220});split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(6)});split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var left=new DockPanel();var search=Input();search.ToolTip="搜索动画";search.Margin=new Thickness(0,0,0,6);var field=Ui.Search(search,"搜索动画");DockPanel.SetDock(field,Dock.Top);left.Children.Add(field);
        var toolbar=ResourceToolbar("动画",()=>NewAnimation(null),()=>Safe(()=>{var n=AskName("新建动画组","动画组名称");if(n==null)return;if(n=="全部"||n=="未分组"||!ValidAnimationName(n)||editor.Groups(false).Contains(n))throw new InvalidDataException("动画组名称不合法或已存在。");editor.AddGroup(false,n);Changed();refreshAnimationList?.Invoke();}),()=>ChooseExternal("动画",(source,id)=>{var next=editor.ImportAnimation(source,id,"导入");Changed();refreshAnimationList?.Invoke();OpenAnimation(next);}));
        DockPanel.SetDock(toolbar,Dock.Top);left.Children.Add(toolbar);
        animationList=new StackPanel();left.Children.Add(new ScrollViewer{Content=animationList,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        animationDetail=new ContentControl{Margin=new Thickness(10,0,0,0)};var splitter=new GridSplitter{Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,Background=Ui.Brush("Line")};Grid.SetColumn(splitter,1);animationDetail.Margin=new Thickness(0);var pane=Ui.ContentPane(animationDetail);Grid.SetColumn(pane,2);split.Children.Add(left);split.Children.Add(splitter);split.Children.Add(pane);host.Content=split;
        refreshAnimationList=()=>{
            if(!ReferenceEquals(host.Content,split)||animationList==null)return;
            var list=animationList;list.Children.Clear();var filter=search.Text.Trim();var imageExists=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);bool ImageExists(string? res){if(string.IsNullOrWhiteSpace(res))return false;if(imageExists.TryGetValue(res,out var ok))return ok;try{return imageExists[res]=File.Exists(editor.ResourcePath(res));}catch{return imageExists[res]=false;}}var groups=new[]{(Name:"全部",Ids:editor.Modes.Select(x=>x.Key).ToArray())}.Concat(editor.Grouped(false));
            foreach(var group in groups)
            {
                var groupName=group.Name;var ids=group.Ids.Where(id=>id.Contains(filter,StringComparison.OrdinalIgnoreCase)).ToArray();if(filter.Length>0&&ids.Length==0)continue;
                var buttons=new StackPanel{Orientation=Orientation.Horizontal};
                if(groupName!="全部")buttons.Children.Add(Ui.Light("＋",()=>NewAnimation(groupName=="未分组"?null:groupName)));
                if(groupName!="全部"&&groupName!="未分组")
                {
                    buttons.Children.Add(Ui.More(("重命名",()=>Safe(()=>{var name=AskName("重命名动画组","动画组名称",groupName);if(name==null||name==groupName)return;if(name=="全部"||name=="未分组"||!ValidAnimationName(name)||editor.Groups(false).Contains(name))throw new InvalidDataException("动画组名称不合法或已存在。");var renamedGroups=editor.Groups(false).Select(x=>x==groupName?name:x);editor.Document["modeGroups"]=StringNodes(renamedGroups);foreach(var id in editor.Modes.Select(x=>x.Key).ToArray())if(editor.Membership(false,id).Contains(groupName))editor.SetMembership(false,id,editor.Membership(false,id).Select(x=>x==groupName?name:x));Changed();refreshAnimationList?.Invoke();})),("上移",()=>{editor.MoveGroup(false,groupName,-1);Changed();refreshAnimationList?.Invoke();}),("下移",()=>{editor.MoveGroup(false,groupName,1);Changed();refreshAnimationList?.Invoke();}),("解散",()=>{if(Notice.Show("确认解散动画组？组内动画不会删除。","解散动画组",MessageBoxButton.YesNo)==MessageBoxResult.Yes){editor.DissolveGroup(false,groupName);Changed();refreshAnimationList?.Invoke();}})));
                }
                var body=new StackPanel();var folder=ResourceFolder("animation:"+groupName,groupName,group.Ids.Length+" 个动画",body,buttons,filter.Length>0);
                LoadOnExpand(folder,()=>{
                    foreach(var id in ids)
                    {
                        var mode=editor.Mode(id);var frames=editor.Frames(id);var first=frames.FirstOrDefault() as JsonObject;
                        var thumb=first==null?null:AnimationThumbnail(first,54);
                        var content=new DockPanel();if(thumb!=null){DockPanel.SetDock(thumb,Dock.Left);content.Children.Add(thumb);}
                        var labels=new StackPanel();
                        labels.Children.Add(Ui.CompactText(id,14));
                        var kind=MotionType(mode);
                        var badge=new Border{Background=Ui.Brush(kind=="帧动画"?"Apricot":"AccentSoft"),
                            CornerRadius=new CornerRadius(7),Padding=new Thickness(6,1,6,1),HorizontalAlignment=HorizontalAlignment.Left,
                            Child=Ui.Text(kind+(kind!="帧动画"&&editor.Document["appearance"]?["skeletonEnabled"]?.ToString()=="false"?" · 已禁用":""),11)};
                        labels.Children.Add(badge);labels.Children.Add(Ui.Text(PlaybackSummary(mode),10,true));
                        if(first==null||string.IsNullOrWhiteSpace(first["res"]?.ToString())||(mode["motion"]==null&&!ImageExists(first["res"]?.ToString())))labels.Children.Add(Ui.Text("动画异常",10,true));
                        if(PlaybackKind(mode)!="infinite"&&mode["nextMode"]!=null)
                        {
                            var chain=new WrapPanel();var names=ModeChainNames(id);
                            for(int i=0;i<names.Length;i++){var name=names[i];if(i>0)chain.Children.Add(Ui.Text(" > ",10,true));if(name is "∞" or "◎"||!editor.Modes.ContainsKey(name))chain.Children.Add(Ui.Text(name,10,true));else{var link=Ui.Light(name,()=>OpenAnimationDetails(name));link.FontSize=10;link.MinWidth=0;link.Padding=new Thickness(1);link.Margin=new Thickness(0);chain.Children.Add(link);}}labels.Children.Add(chain);
                        }
                        content.Children.Add(labels);var select=ClickableEditorBody(content,()=>OpenAnimation(id));if(select is Button button){button.Tag=id;button.Background=Ui.Brush(id==selectedAnimation?"AccentSoft":"Surface");button.Padding=new Thickness(4);}
                        var more=Ui.More(("详情 / 编辑",()=>OpenAnimation(id)),("复制动画",()=>CopyAnimation(id)),("动画组",()=>EditAnimationMembership(id)),("删除动画",()=>DeleteAnimation(id)));more.Width=30;
                        var item=Ui.Card(Ui.Pair(select,more));item.Padding=new Thickness(4,3,2,3);item.Margin=new Thickness(0,2,0,2);body.Children.Add(item);
                    }
                });list.Children.Add(folder);
            }
        };
        search.TextChanged+=(_,_)=>refreshAnimationList?.Invoke();refreshAnimationList();
        if(selectedAnimation!=null&&editor.Modes.ContainsKey(selectedAnimation))OpenAnimation(selectedAnimation);
        else{selectedAnimation=null;animationDetail.Content=StartPane("动画","选择动作即可预览播放、编辑帧或查看关联功能。","新建动画",()=>NewAnimation(null));}
    }
    private void OpenAnimation(string id)
    {
        if(animationDetail==null||!editor.Modes.ContainsKey(id))return;if(selectedAnimation==id&&animationDetail.Content is ScrollViewer)return;selectedAnimation=id;
        if(animationList!=null)Highlight(animationList,id);
        var panel=new StackPanel();BuildAnimationDetail(panel,id,()=>refreshAnimationList?.Invoke(),true);
        animationDetail.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }
    private void Animation(string id){if(animationDetail!=null)animationDetail.Content=null;OpenAnimation(id);}
    private static FrameworkElement StartPane(string label,string tip,string action,Action click)
    {
        var content=new StackPanel{MaxWidth=330,Margin=new Thickness(12),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        if(label!="功能"){var mark=CakeArt.Mark();mark.HorizontalAlignment=HorizontalAlignment.Center;content.Children.Add(mark);}
        var title=Ui.Text(label,20);title.FontWeight=FontWeights.SemiBold;title.TextAlignment=TextAlignment.Center;
        title.Margin=new Thickness(0,12,0,6);content.Children.Add(title);
        var text=Ui.Text(tip,13,true);text.TextAlignment=TextAlignment.Center;text.Margin=new Thickness(0,0,0,14);content.Children.Add(text);
        var create=Ui.Button("＋ "+action,click,true);create.HorizontalAlignment=HorizontalAlignment.Center;content.Children.Add(create);
        return content;
    }
    private static string MotionType(JsonObject mode)
    {
        if(mode["type"]?.ToString()=="skeletal")return "骨骼动画";
        var frames=mode["frames"] as JsonArray;
        if(frames==null||frames.Count==0)return "帧动画";
        int count=frames.Count(f=>SkeletalRigAsset.IsAsset(f?["res"]?.ToString()??""));
        return count==0?"帧动画":count==frames.Count?"骨骼动画":"混合动画";
    }
    private void NewAnimation(string? group)
    {
        Safe(()=>
        {
            var name=AskName("新建动画","动画名称");if(name==null)return;
            if(!ValidAnimationName(name)||editor.Modes.ContainsKey(name))throw new InvalidDataException("动画名称不合法或已存在。");
            string? kind = ChooseAnimationKind();
            if (kind == null) return;
            if (kind == "motion")
            {
                if (!EditMotion(name, group)) return;
                refreshAnimationList?.Invoke();
                OpenAnimation(name);
                return;
            }
            if(kind=="rig")
            {
                var rigs=editor.SkeletalAssets();string rig;
                if(IsBaiSu&&rigs.Contains("skeletal/baisu.cp3d.json"))rig="skeletal/baisu.cp3d.json";
                else if(rigs.Count>0)rig=rigs[0];
                else
                {
                    var file=new OpenFileDialog{Title="导入骨骼模型",Filter="CakePet 骨骼模型 (*.cp3d.json)|*.cp3d.json"};
                    if(file.ShowDialog()!=true)return;rig=editor.CopySkeletalFile(file.FileName);
                }
                using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllText(editor.ResourcePath(rig)));
                var poses=doc.RootElement.GetProperty("poses");var pose=poses.TryGetProperty("idle",out _)? "idle":poses.EnumerateObject().First().Name;
                editor.Modes[name]=new JsonObject{["type"]="skeletal",["rig"]=rig,["loopMode"]="infinite",["groups"]=group==null?new JsonArray():StringNodes(new[]{group}),["keyframes"]=new JsonArray(new JsonObject{["pose"]=pose,["delay"]=600})};
            }
            else
            {
                var source=editor.Modes.Where(x=>x.Value?["type"]?.ToString()!="skeletal").Select(x=>x.Value?["frames"] is JsonArray f?f.FirstOrDefault()?["res"]?.ToString():null).FirstOrDefault(x=>!string.IsNullOrWhiteSpace(x))??"";
                editor.Modes[name]=new JsonObject{["type"]="frames",["loopMode"]="off",["groups"]=group==null?new JsonArray():StringNodes(new[]{group}),["frames"]=new JsonArray(new JsonObject{["res"]=source,["delay"]=120})};
            }
            Changed();refreshAnimationList?.Invoke();OpenAnimation(name);EditAnimationFrames(name);
            if(animationDetail!=null){animationDetail.Content=null;OpenAnimation(name);}
        });
    }
    private void CopyAnimation(string id)
    {
        Safe(()=>{var name=AskName("复制动画","新动画名称",id+"副本");if(name==null)return;if(!ValidAnimationName(name)||editor.Modes.ContainsKey(name))throw new InvalidDataException("动画名称不合法或已存在。");editor.Modes[name]=editor.Mode(id).DeepClone();Changed();refreshAnimationList?.Invoke();OpenAnimation(name);EditAnimationFrames(name);});
    }
    private void DeleteAnimation(string id)
    {
        if(!editor.Modes.ContainsKey(id))return;var affected=editor.IsAuthored?editor.AuthoredActions().Where(x=>x.Action["type"]?.ToString()=="animation.set"&&x.Action["modes"] is JsonArray pool&&pool.Any(m=>m?.ToString()==id)&&!pool.Any(m=>m?.ToString() is string other&&other!=id&&editor.Modes.ContainsKey(other))).Select(x=>editor.Function(x.Id)["name"]?.ToString()??x.Id).Distinct().ToArray():Array.Empty<string>();var note="删除「"+id+"」并移除引用？"+(affected.Length>0?"\n\n以下功能中的部分动画行为将失去候选动画：\n"+string.Join("\n",affected):"");if(Notice.Show(note,"删除动画",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        editor.DeleteMode(id);Changed();if(selectedAnimation==id){selectedAnimation=null;if(animationDetail!=null)animationDetail.Content=StartPane("动画","选择动作即可预览播放、编辑帧或查看关联功能。","新建动画",()=>NewAnimation(null));}refreshAnimationList?.Invoke();
    }
    private void EditAnimationMembership(string id)
    {
        var dialog=EditorDialog(id+" · 动画组",480,500);var panel=new StackPanel();var chosen=editor.Membership(false,id).ToHashSet();var groups=editor.Groups(false).ToList();
        var list=new StackPanel();panel.Children.Add(list);
        void Draw(){list.Children.Clear();foreach(var group in groups){var check=ResourceCheck(chosen.Contains(group));check.Click+=(_,_)=>{if(check.IsChecked==true)chosen.Add(group);else chosen.Remove(group);};list.Children.Add(Ui.Card(Ui.Pair(Ui.Caption(group),check)));}}
        var name=Input();panel.Children.Add(Ui.Pair(name,Ui.Light("＋ 新建动画组",()=>{var n=name.Text.Trim();if(!ValidAnimationName(n)||n=="全部"||n=="未分组"||groups.Contains(n))return;groups.Add(n);chosen.Add(n);name.Clear();Draw();})));Draw();
        DialogBody(dialog,panel,()=>{editor.Document["modeGroups"]=StringNodes(groups);editor.SetMembership(false,id,chosen);Changed();dialog.DialogResult=true;});
        if(dialog.ShowDialog()==true){refreshAnimationList?.Invoke();if(selectedAnimation==id)OpenAnimation(id);}
    }
    private FrameworkElement AnimationSetting(string title,string note,Action click)
    {
        var card=Ui.Card(Ui.Pair(Ui.Caption(title,note),Ui.Text("›",20,true)));card.Padding=new Thickness(10,7,10,7);card.Margin=new Thickness(0,0,0,6);return ClickableEditorBody(card,click);
    }
    private void BuildAnimationDetail(StackPanel panel,string id,Action changed,bool heading)
    {
        if(heading)
        {
            var name=Ui.Text(id+"  ✎",20);name.TextDecorations=TextDecorations.Underline;
            panel.Children.Add(Ui.Pair(ClickableEditorBody(name,()=>Safe(()=>{var next=AskName("重命名动画","动画名称",id);if(next==null||next==id)return;if(!ValidAnimationName(next))throw new InvalidDataException("动画名称不合法。");editor.RenameMode(id,next);Changed();refreshAnimationList?.Invoke();OpenAnimation(next);})),Ui.More(("复制动画",()=>CopyAnimation(id)),("动画组",()=>EditAnimationMembership(id)),("删除动画",()=>DeleteAnimation(id)))));
        }
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var settings=new StackPanel();Button? edit=null;AnimationPreviewPanel? preview=null;
        preview=AnimationLivePreview(id,()=>editor.Mode(id),target=>{var revision=editorRevision;OpenAnimationDetails(target);if(revision!=editorRevision){DrawSettings();preview?.Reload();}});
        preview.Margin=new Thickness(0,0,8,0);grid.Children.Add(preview);
        Grid.SetColumn(settings,1);grid.Children.Add(settings);
        void Arrange(){bool narrow=grid.ActualWidth>0&&grid.ActualWidth<490;grid.ColumnDefinitions[0].Width=new GridLength(1,GridUnitType.Star);grid.ColumnDefinitions[1].Width=narrow?new GridLength(0):new GridLength(1,GridUnitType.Star);Grid.SetColumn(settings,narrow?0:1);Grid.SetRow(settings,narrow?1:0);preview.Margin=narrow?new Thickness(0,0,0,6):new Thickness(0,0,8,0);}
        grid.SizeChanged+=(_,_)=>Arrange();panel.Children.Add(grid);
        edit=Ui.Button("",()=>{var revision=editorRevision;EditAnimationFrames(id);if(revision!=editorRevision){DrawSettings();preview.Reload();changed();}},true);edit.HorizontalAlignment=HorizontalAlignment.Stretch;panel.Children.Add(edit);
        void DrawSettings()
        {
            if(!editor.Modes.ContainsKey(id))return;var mode=editor.Mode(id);settings.Children.Clear();
            var playback=new StackPanel();playback.Children.Add(ClickableEditorBody(Ui.Pair(Ui.Caption("播放循环",PlaybackSummary(mode)),Ui.Text("›",20,true)),()=>{if(EditPlayback(id,mode)){Changed();DrawSettings();preview.Reload();changed();}}));
            if(PlaybackKind(mode)!="infinite"){playback.Children.Add(new Border{Height=1,Background=Ui.Brush("Line"),Margin=new Thickness(0,5,0,5)});playback.Children.Add(ClickableEditorBody(Ui.Pair(Ui.Caption("后续动画",SuccessorSummary(mode)),Ui.Text("›",20,true)),()=>{var next=PickResources("动画",new[]{mode["nextMode"]?.ToString()??""},false);if(next==null)return;if(next.Count==0)mode.Remove("nextMode");else mode["nextMode"]=next[0];Changed();DrawSettings();preview.Reload();changed();}));}
            var playbackCard=Ui.Card(playback);playbackCard.Padding=new Thickness(10,7,10,7);playbackCard.Margin=new Thickness(0,0,0,6);settings.Children.Add(playbackCard);
            settings.Children.Add(AnimationSetting("绑定功能",BoundFunctions(id),()=>{if(EditFunctionBindings(id))DrawSettings();}));
            settings.Children.Add(AnimationSetting("碎碎念配置",AnimationThinkingSummary(mode),()=>{if(EditAnimationThinking(id,mode)){Changed();DrawSettings();}}));
            if(edit!=null)edit.Content=mode["motion"]!=null?"编辑骨骼动作":editor.Mode(id)["type"]?.ToString()=="skeletal"?"编辑骨骼动画":"编辑动画 · "+editor.Frames(id).Count+"帧";
        }
        if(editor.Mode(id)["type"]?.ToString()=="skeletal"&&editor.Mode(id)["keyframes"] is JsonArray)
            panel.Children.Add(Ui.Light("插入图片帧 · 混合编辑",()=>{
                var revision=editorRevision;EditAnimationFrames(id,true);
                if(revision!=editorRevision){preview.Reload();DrawSettings();changed();}
            }));
        DrawSettings();
    }
    private void OpenAnimationDetails(string id)
    {
        if(!editor.Modes.ContainsKey(id))return;var dialog=EditorDialog(id,680,500);var page=new StackPanel();BuildAnimationDetail(page,id,()=>refreshAnimationList?.Invoke(),false);
        DialogBody(dialog,page,()=>dialog.DialogResult=true);dialog.ShowDialog();
    }
    private bool EditPlayback(string id,JsonObject mode)
    {
        var dialog=EditorDialog("播放循环",500,400);var panel=new StackPanel();var kind=LabeledChoice(new[]{"off","timed","infinite"},LoopTitle,PlaybackKind(mode));FieldRow(panel,"播放循环",kind);
        var timed=new StackPanel();var lo=Input((mode["duration"]?["min"]?.ToString()??"3000"));var hi=Input((mode["duration"]?["max"]?.ToString()??"4000"));FieldRow(timed,"最短时长（ms）",lo);FieldRow(timed,"最长时长（ms）",hi);var finish=Ui.Switch(mode["finishCycle"]?.ToString()!="false");FieldRow(timed,"结束前播完当前一轮",finish);panel.Children.Add(timed);
        var nextId=mode["nextMode"]?.ToString()??"";var next=Ui.Caption("后续动画",nextId.Length==0?"自动（由系统决定）":string.Join(" > ",ModeChainNames(nextId)));
        var row=ClickableEditorBody(Ui.Card(Ui.Pair(next,Ui.Text("›",20,true))),()=>{var result=PickResources("动画",new[]{nextId},false);if(result==null)return;nextId=result.FirstOrDefault()??"";UpdateCaption(next,nextId.Length==0?"自动（由系统决定）":string.Join(" > ",ModeChainNames(nextId)));});panel.Children.Add(row);
        void Draw(){timed.Visibility=ChoiceValue(kind)=="timed"?Visibility.Visible:Visibility.Collapsed;row.Visibility=ChoiceValue(kind)=="infinite"?Visibility.Collapsed:Visibility.Visible;}kind.SelectionChanged+=(_,_)=>Draw();Draw();
        DialogBody(dialog,panel,()=>{var k=ChoiceValue(kind);if(k=="timed"){if(!int.TryParse(lo.Text,out var a)||!int.TryParse(hi.Text,out var b)||a<=0||b<a){Notice.Show("时长必须为正数，最长不得小于最短。");return;}mode["duration"]=new JsonObject{["min"]=a,["max"]=b};mode["finishCycle"]=finish.IsChecked==true;}mode["loopMode"]=k;if(nextId.Length==0)mode.Remove("nextMode");else mode["nextMode"]=nextId;dialog.DialogResult=true;});return dialog.ShowDialog()==true;
    }
    private bool EditAnimationThinking(string id,JsonObject mode)
    {
        var dialog=EditorDialog("碎碎念配置",540,460);var panel=new StackPanel();var draft=mode.DeepClone().AsObject();var policy=LabeledChoice(new[]{"inherit","cycle","hold","off"},x=>x switch{"cycle"=>"轮播","hold"=>"持续","off"=>"不播放",_=>"跟随功能"},draft["thinking"]?["policy"]?.ToString()??"inherit");FieldRow(panel,"播放方式",policy);var body=new StackPanel();panel.Children.Add(body);
        void Draw(){body.Children.Clear();var key=ChoiceValue(policy);if(key is "inherit" or "off"){body.Children.Add(Ui.Text(key=="inherit"?"使用当前功能的碎碎念设置":"保持休息状态，不选择新文本",12,true));return;}var pool=draft["thinking"]?["pool"] as JsonObject;body.Children.Add(AnimationSetting("碎碎念文本",(pool?.Count??0)+" 条",()=>{if(EditThinkingPool(draft,false))Draw();}));if(pool!=null)foreach(var item in pool)body.Children.Add(Ui.Card(Ui.Caption(editor.Thinkings[item.Key]?["text"]?.ToString()??"缺失文本",ReadInt(item.Value?["min"],500)+"–"+ReadInt(item.Value?["max"],4000)+"ms")));}
        policy.SelectionChanged+=(_,_)=>Draw();Draw();DialogBody(dialog,panel,()=>{var thinking=draft["thinking"] as JsonObject??new JsonObject();thinking["policy"]=ChoiceValue(policy);mode["thinking"]=thinking.DeepClone();dialog.DialogResult=true;});return dialog.ShowDialog()==true;
    }
    private void ChooseExternal(string type,Action<PackageEditor,string> accept)
    {
        var chosen=BrowseResources(type,Array.Empty<string>(),false,true);if(chosen==null||chosen.Count==0)return;Safe(()=>accept(chosen[0].Source,chosen[0].Id));
    }
    private readonly Dictionary<string,BitmapSource> thumbnailCache=new(StringComparer.OrdinalIgnoreCase);
    private Image Thumbnail(PackageEditor source,string res,int size,string? pose=null)
    {
        if (SkeletalMotion.FromResource(res) is { } motion) return MotionThumbnail(source, motion, size);
        var image=new Image{Width=size,Height=size,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,8,0)};try{var path=source.ResourcePath(res);var key=path+"|"+File.GetLastWriteTimeUtc(path).Ticks+"|"+pose+"|"+source.Document["appearance"]?.ToJsonString();if(!thumbnailCache.TryGetValue(key,out var bitmap)){if(SkeletalRigAsset.IsAsset(path)){var pack=source.Preview();bitmap=new WpfImageCache(pack).Get(new Frame(res,new Interval(100,100),0,0,-1,null,"bottom","none",pose??"idle"));}else{var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=256;b.UriSource=new Uri(path);b.EndInit();b.Freeze();bitmap=b;}if(thumbnailCache.Count>=512)thumbnailCache.Clear();thumbnailCache[key]=bitmap;}image.Source=bitmap;}catch{}return image;
    }
    private void Images()
    {
        animationDetail=null;animationList=null;
        if(!Directory.Exists(editor.ResourcePath(selectedFolder)))selectedFolder="";
        var tree=new StackPanel();var left=new DockPanel();var detail=new ContentControl();var split=new Grid();
        split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(255),MinWidth=170});split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(6)});split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var divider=new GridSplitter{Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,Background=Ui.Brush("Line")};
        var pane=Ui.ContentPane(detail);Grid.SetColumn(divider,1);Grid.SetColumn(pane,2);split.Children.Add(left);split.Children.Add(divider);split.Children.Add(pane);host.Content=split;
        string Parent(string folder)=>folder.Contains('/')?folder[..folder.LastIndexOf('/') ]:"";
        string Join(string folder,string name)=>folder.Length==0?name:folder+"/"+name;
        string[] imagePaths=editor.Images().ToArray();
        // Skeleton-only directories contain models rather than editable bitmaps.
        string[] PictureFolders(string folder)=>editor.Folders(folder).Where(name=>
            folder.Length!=0||!name.Equals("skeletal",StringComparison.OrdinalIgnoreCase)||
            imagePaths.Any(path=>path.StartsWith(name+"/",StringComparison.OrdinalIgnoreCase))).ToArray();
        var query=new TextBox();var rootLabel=Ui.Text("图片目录",16);rootLabel.FontWeight=FontWeights.SemiBold;
        var treeScroll=new ScrollViewer{Content=tree,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var header=Ui.Pair(rootLabel,Ui.More(("新建文件夹",()=>CreateFolder()),("导入图片",()=>Import()),("从其他素材包导入",()=>ImportExternal())));header.Margin=new Thickness(0,0,0,8);DockPanel.SetDock(header,Dock.Top);left.Children.Add(header);
        var field=Ui.Search(query,"搜索图片");DockPanel.SetDock(field,Dock.Top);left.Children.Add(field);left.Children.Add(treeScroll);
        query.TextChanged+=(_,_)=>RenderContent();
        void Select(string folder){selectedFolder=folder;bool changed=expandedFolders.Add("image-tree:");for(var current=folder;current.Length>0;current=Parent(current))changed|=expandedFolders.Add("image-tree:"+current);if(changed)DrawTree();else Highlight(tree,folder);RenderContent();}
        void Refresh(){imagePaths=editor.Images().ToArray();DrawTree();RenderContent();}
        void CreateFolder()=>Safe(()=>{var name=AskName("新建文件夹","文件夹名称");if(name==null)return;selectedFolder=editor.NewFolder(selectedFolder,name);for(var current=selectedFolder;current.Length>0;current=Parent(current))expandedFolders.Add("image-tree:"+current);expandedFolders.Add("image-tree:");Changed();Refresh();});
        void Import()=>Safe(()=>{var dialog=new OpenFileDialog{Filter="图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp",Multiselect=true};if(dialog.ShowDialog()!=true)return;foreach(var file in dialog.FileNames)if(WpfImageCache.IsReadable(file))editor.CopyImageFile(file,selectedFolder);Changed();Refresh();});
        void ImportExternal()=>ChooseExternal("图片",(source,id)=>{editor.CopyImageFrom(source.Root,id,selectedFolder);Changed();Refresh();});
        void DrawTree()
        {
            var offset=treeScroll.VerticalOffset;tree.Children.Clear();
            void AddFolder(StackPanel parent,string folder,string label,int depth)
            {
                if(depth>64)return;var names=PictureFolders(folder);var children=new StackPanel();var key="image-tree:"+folder;
                var row=new DockPanel{LastChildFill=true};var fold=Ui.Fold(()=>{if(!expandedFolders.Add(key))expandedFolders.Remove(key);DrawTree();});fold.Visibility=names.Length==0?Visibility.Hidden:Visibility.Visible;fold.Content=Ui.Glyph(expandedFolders.Contains(key)?"M4,7 L10,13 L16,7":"M7,4 L13,10 L7,16",11);DockPanel.SetDock(fold,Dock.Left);row.Children.Add(fold);
                if(folder.Length>0){var name=Path.GetFileName(folder);var more=Ui.More(("上移",()=>{editor.MoveFolderOrder(Parent(folder),name,-1);Changed();DrawTree();}),("下移",()=>{editor.MoveFolderOrder(Parent(folder),name,1);Changed();DrawTree();}));more.Width=24;DockPanel.SetDock(more,Dock.Right);row.Children.Add(more);}
                var count=imagePaths.Count(x=>Parent(x)==folder);var caption=new DockPanel();var glyph=Ui.Glyph("M2,5 L8,5 L10,7 L18,7 L18,16 L2,16 Z",15);glyph.Margin=new Thickness(0,0,6,0);DockPanel.SetDock(glyph,Dock.Left);caption.Children.Add(glyph);var text=Ui.Text(label+(count>0?" ("+count+")":""),13);text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;caption.Children.Add(text);var select=Ui.Nav("",()=>Select(folder));select.Content=caption;select.Tag=folder;select.Padding=new Thickness(5,3,5,3);select.MinHeight=30;select.Background=Ui.Brush(folder==selectedFolder?"AccentSoft":"Surface");row.Children.Add(select);parent.Children.Add(row);
                if(names.Length==0||!expandedFolders.Contains(key))return;children.Margin=new Thickness(depth<6?12:4,0,0,0);foreach(var name in names)AddFolder(children,Join(folder,name),name,depth+1);parent.Children.Add(children);
            }
            AddFolder(tree,"","全部图片",0);treeScroll.ScrollToVerticalOffset(offset);
        }
        void Preview(string res)
        {
            var dialog=EditorDialog(Path.GetFileName(res),640,580);var panel=new StackPanel();var picture=Thumbnail(editor,res,320);picture.Margin=new Thickness(0,8,0,12);panel.Children.Add(picture);panel.Children.Add(Ui.Text(res,12,true));var references=editor.ImageReferences(res);var list=new SettingCard("引用位置",references.Count+" 处引用",initiallyExpanded:true);foreach(var reference in references)list.Add(Ui.Text(reference,12));panel.Children.Add(list);DialogBody(dialog,panel,()=>dialog.DialogResult=true);dialog.ShowDialog();
        }
        void RenderContent()
        {
            var folder=selectedFolder;var page=new DockPanel();var title=Ui.Text(folder.Length==0?"全部图片":"全部图片 / "+folder,16);title.FontWeight=FontWeights.SemiBold;var actions=new StackPanel{Orientation=Orientation.Horizontal};actions.Children.Add(Ui.Light("＋ 导入",Import));actions.Children.Add(Ui.More(("新建文件夹",CreateFolder),("从其他素材包导入",ImportExternal)));var toolbar=Ui.Pair(title,actions);toolbar.Margin=new Thickness(0,0,0,8);DockPanel.SetDock(toolbar,Dock.Top);page.Children.Add(toolbar);
            var body=new StackPanel();var folders=query.Text.Length==0?PictureFolders(folder):Array.Empty<string>();if(folders.Length>0){var folderGrid=new WrapPanel();foreach(var name in folders){var child=Join(folder,name);var button=Ui.Nav("",()=>Select(child));button.Content=Ui.Pair(Ui.Caption(name),Ui.Glyph("M7,4 L13,10 L7,16",11));button.Width=145;button.Margin=new Thickness(3);button.Background=Ui.Brush("Control");folderGrid.Children.Add(button);}body.Children.Add(folderGrid);}
            var items=imagePaths.Where(x=>query.Text.Length>0?x.Contains(query.Text,StringComparison.OrdinalIgnoreCase):string.Equals(Parent(x),folder,StringComparison.OrdinalIgnoreCase)).ToArray();var grid=new WrapPanel{Margin=new Thickness(0,6,0,0)};body.Children.Add(grid);
            foreach(var res in items)
            {
                var refs=editor.ImageReferences(res);var stack=new StackPanel{Width=116};var image=Thumbnail(editor,res,92);image.Margin=new Thickness(0);var imageBox=new Border{Height=100,Background=Ui.Brush("Sidebar"),CornerRadius=new CornerRadius(5),Child=image};stack.Children.Add(imageBox);
                var name=Ui.Text(Path.GetFileName(res),12);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=res;stack.Children.Add(name);
                var more=Ui.More(("查看引用",()=>Preview(res)),("替换引用",()=>{var chosen=PickResources("图片",Array.Empty<string>(),false,folder,res);if(chosen==null||chosen.Count==0)return;editor.ReplaceImageReferences(res,chosen[0]);Changed();RenderContent();}),("删除",()=>Safe(()=>{if(editor.ImageReferenced(res))throw new InvalidDataException("图片仍被动画引用，请先替换引用。");if(Notice.Show("永久删除图片？","删除",MessageBoxButton.YesNo)==MessageBoxResult.Yes){File.Delete(editor.ResourcePath(res));Refresh();}})));more.Width=24;stack.Children.Add(Ui.Pair(Ui.Text(refs.Count+" 处引用",11,true),more));
                var card=Ui.Card(stack);card.Padding=new Thickness(6);card.Margin=new Thickness(3);imageBox.MouseLeftButtonUp+=(_,_)=>Preview(res);name.MouseLeftButtonUp+=(_,_)=>Preview(res);grid.Children.Add(card);
            }
            if(items.Length==0&&folders.Length==0)body.Children.Add(StartPane("图片",query.Text.Length>0?"没有匹配的图片":"此文件夹为空","导入图片",Import));page.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});detail.Content=page;
        }
        if(selectedFolder.Length>0)expandedFolders.Add("image-tree:");for(var current=selectedFolder;current.Length>0;current=Parent(current))expandedFolders.Add("image-tree:"+current);DrawTree();RenderContent();
    }
    private string selectedThinkingGroup="全部";
    private void Thinking()
    {
        animationDetail=null;animationList=null;
        var left=new DockPanel();var groups=new StackPanel();var content=new DockPanel();var texts=new StackPanel();var detail=new ContentControl();
        var split=new Grid();split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(210),MinWidth=150});split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(6)});split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var outerDivider=new GridSplitter{Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,Background=Ui.Brush("Line")};var pane=Ui.ContentPane(content);Grid.SetColumn(outerDivider,1);Grid.SetColumn(pane,2);split.Children.Add(left);split.Children.Add(outerDivider);split.Children.Add(pane);host.Content=split;
        var title=Ui.Text("",16);
        var search=new TextBox{ToolTip="搜索文本",Margin=new Thickness(0,0,0,6)};
        string? active=null;JsonObject? snapshot=null;HashSet<string>? originalFiles=null;bool pendingNew=false;
        var groupTitle=Ui.Text("碎碎念组",16);groupTitle.FontWeight=FontWeights.SemiBold;var groupHead=Ui.Pair(groupTitle,Ui.Light("＋",CreateGroupRow));DockPanel.SetDock(groupHead,Dock.Top);left.Children.Add(groupHead);left.Children.Add(new ScrollViewer{Content=groups,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        title.FontWeight=FontWeights.SemiBold;var tools=new StackPanel{Orientation=Orientation.Horizontal};tools.Children.Add(Ui.Light("＋ 文本",CreateText));tools.Children.Add(Ui.More(("从其他素材包导入",ImportText)));var heading=Ui.Pair(title,tools);heading.Margin=new Thickness(0,0,0,8);DockPanel.SetDock(heading,Dock.Top);content.Children.Add(heading);
        var textPane=new DockPanel();var field=Ui.Search(search,"搜索碎碎念");DockPanel.SetDock(field,Dock.Top);textPane.Children.Add(field);textPane.Children.Add(new ScrollViewer{Content=texts,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        var inner=new Grid();inner.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(324),MinWidth=232});inner.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(6)});inner.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star),MinWidth=170});var divider=new GridSplitter{Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,Background=Ui.Brush("Line")};var detailPane=Ui.ContentPane(detail);detailPane.Padding=new Thickness(8);detailPane.Margin=new Thickness(4,0,0,0);Grid.SetColumn(divider,1);Grid.SetColumn(detailPane,2);inner.Children.Add(textPane);inner.Children.Add(divider);inner.Children.Add(detailPane);content.Children.Add(inner);
        string[] GroupNames()=>new[]{"全部"}.Concat(editor.Groups(true)).Append("未分组").Distinct().ToArray();
        string[] GroupIds(string group)=>group=="全部"?editor.Thinkings.Select(x=>x.Key).ToArray():editor.Grouped(true).FirstOrDefault(g=>g.Name==group).Ids??Array.Empty<string>();
        void DrawGroups()
        {
            if(!GroupNames().Contains(selectedThinkingGroup))selectedThinkingGroup="全部";groups.Children.Clear();
            foreach(var group in GroupNames())
            {
                var button=Ui.Nav("",()=>{if(group==selectedThinkingGroup)return;if(!FinishFunctionEdit())return;selectedThinkingGroup=group;selectedText=null;DrawGroups();DrawTexts();});button.Content=Ui.Caption(group,GroupIds(group).Length+" 条");button.Background=Ui.Brush(group==selectedThinkingGroup?"AccentSoft":"Surface");button.Padding=new Thickness(8,5,5,5);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                FrameworkElement row=button;if(group is not ("全部" or "未分组"))row=Ui.Pair(button,Ui.More(("重命名",()=>RenameGroup(group)),("上移",()=>{if(!FinishFunctionEdit())return;editor.MoveGroup(true,group,-1);Changed();CommitChanges();DrawGroups();}),("下移",()=>{if(!FinishFunctionEdit())return;editor.MoveGroup(true,group,1);Changed();CommitChanges();DrawGroups();}),("解散",()=>{if(!FinishFunctionEdit()||Notice.Show("解散分组？文本会保留。","解散",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;editor.DissolveGroup(true,group);Changed();CommitChanges();DrawGroups();DrawTexts();})));
                var card=Ui.Card(row);card.Padding=new Thickness(3);card.Margin=new Thickness(0,0,0,5);groups.Children.Add(card);
            }
        }
        void CreateGroupRow()=>Safe(()=>{if(!FinishFunctionEdit())return;var name=AskName("新建分组","分组名称");if(name==null)return;if(name=="全部")throw new InvalidDataException("分组名称无效。");editor.AddGroup(true,name);Changed();CommitChanges();selectedThinkingGroup=name;DrawGroups();DrawTexts();});
        void RenameGroup(string group)=>Safe(()=>{if(!FinishFunctionEdit())return;var name=AskName("重命名分组","分组名称",group);if(name==null||name==group)return;if(string.IsNullOrWhiteSpace(name)||GroupNames().Contains(name))throw new InvalidDataException("分组名称无效或已存在。");editor.Document["thinkingGroups"]=StringNodes(editor.Groups(true).Select(x=>x==group?name:x));foreach(var id in editor.Thinkings.Select(x=>x.Key).ToArray())if(editor.Membership(true,id).Contains(group))editor.SetMembership(true,id,editor.Membership(true,id).Select(x=>x==group?name:x));if(selectedThinkingGroup==group)selectedThinkingGroup=name;Changed();CommitChanges();DrawGroups();DrawTexts();});
        void DrawTexts()
        {
            string filter=search.Text.Trim();
            string group=selectedThinkingGroup.Length>0?selectedThinkingGroup:filter.Length>0?"全部":"";
            title.Text=group.Length>0?group:"碎碎念清单";
            texts.Children.Clear();
            if(group.Length==0)
            {
                texts.Children.Add(Ui.Light("查看全部碎碎念 · "+editor.Thinkings.Count,()=>{
                    selectedThinkingGroup="全部";DrawGroups();DrawTexts();
                }));
                return;
            }
            foreach(var id in GroupIds(group))
            {
                var value=editor.Thinkings[id]?["text"]?.ToString()??"";if(!value.Contains(filter,StringComparison.OrdinalIgnoreCase)&&!id.Contains(filter,StringComparison.OrdinalIgnoreCase))continue;
                var count=editor.ThinkingReferences(id).Count();var caption=Ui.Caption(value.Length==0?"无效碎碎念 · 文本为空":value,count==0?"未被引用":count+" 次引用");var line=(TextBlock)caption.Children[0];line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;line.ToolTip=value;
                var button=Ui.Nav("",()=>Show(id));button.Content=caption;button.Tag=id;button.Background=Ui.Brush(id==active?"AccentSoft":"Surface");button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=new Thickness(7,5,7,5);var card=Ui.Card(button);card.Padding=new Thickness(3);card.Margin=new Thickness(0,0,0,5);texts.Children.Add(card);
            }
            if(texts.Children.Count==0)texts.Children.Add(Ui.Text("暂无文本",12,true));
        }
        void Clear(){active=null;selectedText=null;snapshot=null;originalFiles=null;pendingNew=false;finishFunctionEdit=null;detail.Content=StartPane("碎碎念","从清单中选择文本，预览气泡或调整引用。","写一条碎碎念",CreateText);DrawGroups();DrawTexts();}
        void Cancel(){if(snapshot!=null)RestoreDocument(snapshot);if(originalFiles!=null)RemoveNewImages(originalFiles);Clear();}
        bool Accept(){if(active!=null&&editor.Thinkings[active] is JsonObject n&&string.IsNullOrWhiteSpace(n["text"]?.ToString())){Notice.Show("文本不能为空。","碎碎念");return false;}if(!CommitChanges())return false;Clear();return true;}
        void Begin(string id,bool newlyCreated)
        {
            active=selectedText=id;pendingNew=newlyCreated;finishFunctionEdit=()=>{if(!dirty&&!pendingNew){Clear();return true;}if(Staged)return Accept();var choice=Notice.Show("保存当前碎碎念的修改？","碎碎念",MessageBoxButton.YesNoCancel);if(choice==MessageBoxResult.Cancel)return false;if(choice==MessageBoxResult.Yes)return Accept();Cancel();return true;};DrawGroups();DrawTexts();Render();
        }
        void Show(string id){if(active==id)return;if(!FinishFunctionEdit()||!CommitChanges())return;snapshot=editor.Document.DeepClone().AsObject();originalFiles=SnapshotImages();Begin(id,false);}
        void CreateText(){if(!FinishFunctionEdit()||!CommitChanges())return;snapshot=editor.Document.DeepClone().AsObject();originalFiles=SnapshotImages();var id="t"+Guid.NewGuid().ToString("N").Substring(0,8);editor.Thinkings[id]=new JsonObject{["text"]=""};if(selectedThinkingGroup=="")selectedThinkingGroup="全部";if(selectedThinkingGroup is not ("全部" or "未分组"))editor.SetMembership(true,id,new[]{selectedThinkingGroup});Changed();Begin(id,true);}
        void ImportText(){if(!FinishFunctionEdit()||!CommitChanges())return;ChooseExternal("碎碎念",(source,id)=>{snapshot=editor.Document.DeepClone().AsObject();originalFiles=SnapshotImages();var imported=editor.ImportText(source,id);if(selectedThinkingGroup=="")selectedThinkingGroup="全部";if(selectedThinkingGroup is not ("全部" or "未分组"))editor.SetMembership(true,imported,editor.Membership(true,imported).Append(selectedThinkingGroup));Changed();Begin(imported,true);});}
        void Render()
        {
            if(active==null)return;var id=active;var node=editor.Thinkings[id]!.AsObject();var dock=new DockPanel();var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};footer.Children.Add(Ui.Light("取消",Cancel));footer.Children.Add(Ui.Button("确定",()=>Accept(),true));DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);
            var page=new StackPanel();var textTitle=Ui.Text("文本内容",15);textTitle.FontWeight=FontWeights.SemiBold;page.Children.Add(Ui.Pair(textTitle,Ui.More(("删除文本",()=>{if(Notice.Show("删除文本并取消引用？","删除",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;var before=editor.Document.DeepClone().AsObject();editor.DeleteThinking(id);Changed();if(!Accept()){RestoreDocument(before);Changed();Render();}}))));
            var input=new TextBox{Text=node["text"]?.ToString()??"",AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,FontSize=16,Height=132,Padding=new Thickness(10),VerticalContentAlignment=VerticalAlignment.Top,Margin=new Thickness(0,8,0,10),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};input.TextChanged+=(_,_)=>{node["text"]=input.Text;Changed();};page.Children.Add(input);
            var bubble=Ui.Text(input.Text,14);bubble.TextAlignment=TextAlignment.Center;var preview=new Border{Child=bubble,CornerRadius=new CornerRadius(10),Padding=new Thickness(10,7,10,7),Background=Ui.Brush("Sidebar"),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),Margin=new Thickness(0,0,0,8)};page.Children.Add(Ui.Light("预览碎碎念",()=>{bubble.Text=input.Text;preview.Visibility=preview.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;}));preview.Visibility=Visibility.Collapsed;page.Children.Add(preview);input.TextChanged+=(_,_)=>bubble.Text=input.Text;
            MembershipEditor(page,true,id,()=>{DrawGroups();DrawTexts();Render();});
            var refs=editor.ThinkingReferences(id).ToArray();var references=new SettingCard("引用位置",refs.Length+" 处引用",initiallyExpanded:false,androidLayout:true);foreach(var reference in refs){var check=ResourceCheck(true);var pool=(reference.Node["type"]?.ToString()=="thinking.set"?reference.Node["pool"]:reference.Node["thinking"]?["pool"])!.AsObject();var entry=pool[id]!.DeepClone();check.Click+=(_,_)=>{if(check.IsChecked==true)pool[id]=entry.DeepClone();else pool.Remove(id);Changed();};references.Add(Ui.Pair(Ui.Caption(reference.Label),check));}page.Children.Add(references);
            dock.Children.Add(new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});detail.Content=dock;
        }
        search.TextChanged+=(_,_)=>DrawTexts();DrawGroups();DrawTexts();detail.Content=StartPane("碎碎念","从清单中选择文本，预览气泡或调整引用。","写一条碎碎念",CreateText);
        if(selectedText!=null&&editor.Thinkings.ContainsKey(selectedText)){var id=selectedText;selectedText=null;Show(id);}
    }
}
