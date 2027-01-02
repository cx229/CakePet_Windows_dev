using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private static string TemplateRoot=>Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","assets","baishu-rig"));

    private void SetSkeleton(bool enabled)
    {
        if(!enabled)
        {
            var model=editor.Preview();
            // A stock outing is promoted only at runtime. Its PNG becomes
            // playable again on disable, so it needs no generated duplicate.
            bool hasStill=model.PlayableModes.Any(id=>!RolePackage.IsSkeletal(model.Modes[id])||
                (model.CatAt(model.Modes[id].Frames[0])?.Has("outing")==true&&editor.Mode(id)["frames"] is JsonArray));
            if(!hasStill)
            {
                EnsureFiles();
                // A skeleton-only pack still needs a drawable standby frame.
                var cache=new WpfImageCache(model);
                try
                {
                    var frame=model.Modes.GetValueOrDefault("静坐")?.Frames[0]??model.Modes[model.PlayableModes.First()].Frames[0];
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(cache.Get(frame)));
                    string key="静态形象";
                    for(int i=2;editor.Modes.ContainsKey(key)||File.Exists(editor.ResourcePath(key+".png"));i++)key="静态形象-"+i;
                    using(var file=File.Create(editor.ResourcePath(key+".png")))png.Save(file);
                    editor.Modes[key]=new JsonObject{["loopMode"]="infinite",["frames"]=new JsonArray(new JsonObject{["res"]=key+".png",["delay"]=1000})};
                }
                finally{cache.Clear();}
            }
        }
        var form=(editor.Document["appearance"]??=new JsonObject()).AsObject();
        form["skeletonEnabled"]=enabled;
        Changed();thumbnailCache.Clear();AppearancePage();
    }

    private FrameworkElement SkeletonSwitch(bool enabled)
    {
        var toggle=Ui.Switch(enabled);
        toggle.ToolTip="使用骨骼形象";
        toggle.Click+=(_,_)=>Safe(()=>SetSkeleton(toggle.IsChecked==true));
        var label=Ui.Text("骨骼形象",12,true);
        label.VerticalAlignment=VerticalAlignment.Center;label.Margin=new Thickness(0,0,7,0);
        return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Children={label,toggle}};
    }

    private FrameworkElement AppearanceTools(string title)
    {
        var tools=new StackPanel{Orientation=Orientation.Horizontal};
        if(!Staged)tools.Children.Add(SkeletonSwitch(true));
        if(!Staged)tools.Children.Add(Ui.Button("保存",Save,true));
        return Ui.Pair(Ui.Caption(title),tools);
    }

    private void AppearanceStart(RolePackage pack)
    {
        var center=new StackPanel{MaxWidth=680,Margin=new Thickness(16)};
        var picture=new Image{Height=180,Opacity=pack.SkeletonEnabled?1:.42};
        var cache=new WpfImageCache(pack);
        try{picture.Source=TemplateArt.Preview(pack,cache);}finally{cache.Clear();}
        center.Children.Add(picture);
        var title=Ui.Text(!pack.SkeletonEnabled?"骨骼形象已禁用":"尚未创建骨骼形象",20);
        title.FontWeight=FontWeights.SemiBold;title.TextAlignment=TextAlignment.Center;center.Children.Add(title);
        var line=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,8,0,12)};
        var link=Ui.Light("动画",()=>{if(role!=null)OpenPackage("动画");else SelectTab("动画");});link.Margin=new Thickness(4,0,4,0);
        link.MouseRightButtonUp+=(_,e)=>{
            e.Handled=true;
            if(role!=null){OpenPackage("动画");return;}
            if(PickResources("动画",Array.Empty<string>(),false)?.FirstOrDefault() is {} selected)OpenAnimationDetails(selected);
        };
        link.ToolTip="右键查看动画详情";
        foreach(var item in new FrameworkElement[]{Ui.Text("角色形象由",14,true),link,Ui.Text("控制",14,true)})
        {item.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(item);}
        center.Children.Add(line);
        if(!pack.SkeletonEnabled)
        {

            var used=editor.AuthoredActions().Where(pair=>pair.Action["type"]?.ToString()=="animation.set"&&
                pair.Action["modes"] is JsonArray modes&&modes.Any(id=>pack.Modes.TryGetValue(id?.ToString()??"",out var mode)&&RolePackage.IsSkeletal(mode)))
                .Select(pair=>editor.Function(pair.Id)["name"]?.ToString()??pair.Id).Distinct().ToArray();
            if(used.Length>0)
            {
                var text=Ui.Text("关联功能   "+string.Join("、",used),12,true);
                text.TextAlignment=TextAlignment.Center;text.Margin=new Thickness(0,16,0,0);center.Children.Add(text);
            }
        }
        else
        {
            var add=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
            add.Children.Add(Ui.Button("创建猫形骨骼",()=>Safe(()=>{
                if(role!=null){OpenPackage("形象");return;}
                EnsureFiles();editor.AddCatAppearance(new PackageEditor(TemplateRoot),"白酥");Changed();AppearancePage();
            }),true));

            center.Children.Add(add);
        }
        var body=new DockPanel();
        if(!pack.SkeletonEnabled)
        {
            var commands=new StackPanel{Orientation=Orientation.Horizontal};if(!Staged)commands.Children.Add(SkeletonSwitch(false));
            if(!Staged){var save=Ui.Button("保存",Save,true);save.Margin=new Thickness(12,0,0,0);commands.Children.Add(save);}
            var row=Ui.Pair(Ui.Caption("已禁用"),commands);
            DockPanel.SetDock(row,Dock.Top);body.Children.Add(row);
        }
        body.Children.Add(new ScrollViewer{Content=center,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        host.Content=body;
    }

    private readonly List<string> recentClips=[];
    private readonly Dictionary<string,bool> motionSections=new();
    private static bool CustomEyes(JsonNode? owner)=>Difference(owner,"eyes")!=null||Difference(owner,"eyeCues")!=null;
    private FrameworkElement MotionPicker(CatPlayer player,RolePackage pack,IEnumerable<string> clips,Action<string> play,string? initial=null,
        System.Windows.Threading.DispatcherTimer? refreshTimer=null)
    {
        var area=new DockPanel{Margin=new Thickness(0,6,0,0)};
        var keys=clips.ToArray();
        var current=initial??keys.FirstOrDefault(k=>k=="静坐")??keys.FirstOrDefault()??"";
        var membership=keys.ToDictionary(k=>k,k=>editor.Membership(false,k).Where(g=>!string.IsNullOrWhiteSpace(g)).DefaultIfEmpty("未分组").ToArray());
        // A paired preview has no single-role mode. Keep it out of frame edits,
        // multi-select and the function engine, even if a pack uses the same title.
        const string pairGroup="角色互动";
        foreach(var id in PairClips.Keys)membership.Add(id,[pairGroup]);
        keys=[..keys,..PairClips.Keys];
        static bool Paired(string key)=>PairClips.ContainsKey(key);
        static string Title(string key)=>PairClips.TryGetValue(key,out var clip)?clip.Title:key;
        System.Text.Json.JsonElement CurrentLook()=>AppearanceLayers.Freeze(
            AppearanceLayers.Resolve(editor.Document["appearance"]!.AsObject(),editor.Document["wardrobe"] as JsonArray));
        var used=membership.Values.SelectMany(g=>g).ToHashSet();
        var categories=editor.Groups(false).Concat(membership.Values.SelectMany(x=>x)).Where(used.Contains).Distinct().ToList();
        // One tile per action in the overview. Filters still use every membership.
        string MainGroup(string key)=>membership[key].FirstOrDefault(g=>g!="待机")??"待机";
        string category="全部";
        var search=new TextBox{MinHeight=28,Padding=new Thickness(6,2,6,2)};
        var bar=new DockPanel();
        var field=Ui.Search(search,"搜索动作");field.Visibility=Visibility.Collapsed;
        var modes=new WrapPanel();
        var magnifier=Ui.Light("",()=>{
            bool show=field.Visibility!=Visibility.Visible;
            field.Visibility=show?Visibility.Visible:Visibility.Collapsed;
            modes.Visibility=show?Visibility.Collapsed:Visibility.Visible;
            if(show)search.Focus();else search.Clear();
        });
        magnifier.Content=Ui.Glyph("M14 8 A6 6 0 1 1 2 8 A6 6 0 1 1 14 8 M12 12 L18 18",16);
        magnifier.ToolTip="搜索动作";DockPanel.SetDock(magnifier,Dock.Right);bar.Children.Add(magnifier);
        var center=new Grid{Children={modes,field}};bar.Children.Add(center);
        search.LostKeyboardFocus+=(_,_)=>{if(search.Text.Length==0&&!magnifier.IsMouseOver){field.Visibility=Visibility.Collapsed;modes.Visibility=Visibility.Visible;}};
        search.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){search.Clear();field.Visibility=Visibility.Collapsed;modes.Visibility=Visibility.Visible;e.Handled=true;}};
        DockPanel.SetDock(bar,Dock.Top);area.Children.Add(bar);
        var checks=new Dictionary<string,Button>();
        var total=Ui.Text("",12,true);total.VerticalAlignment=VerticalAlignment.Center;
        bool Bulk()=>player.Scope.Kind==RangeKind.Multiple;
        var bulkBar=new WrapPanel();
        DockPanel.SetDock(bulkBar,Dock.Top);area.Children.Add(bulkBar);
        var tiles=new StackPanel();
        var sections=new List<(Expander? Header,string[] Ids)>();
        var filtered=Array.Empty<string>();
        var scroll=new ScrollViewer{Content=tiles,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        area.Children.Add(scroll);
        var cards=new Dictionary<string,(Button Button,Image Image,TextBlock Mark)>();
        var cache=new WpfImageCache(pack);
        bool Edited(string key)=>CustomEyes(editor.Mode(key))||
            (editor.Mode(key)["keyframes"]??editor.Mode(key)["frames"]) is JsonArray frames&&frames.Any(CustomEyes);
        bool Styled(string key)=>editor.Mode(key)["look"]!=null||
            (editor.Mode(key)["keyframes"]??editor.Mode(key)["frames"]) is JsonArray list&&list.Any(x=>x?["look"]!=null);
        void Mark(string key,TextBlock badge)
        {
            PaintBadge(badge,Paired(key)?Badge.None:MotionBadge(key));
        }
        bool queued=false;
        void DrawVisible()
        {
            if(queued)return;
            queued=true;
            scroll.Dispatcher.InvokeAsync(RenderBatch,System.Windows.Threading.DispatcherPriority.Background);
        }
        void RenderBatch()
        {
            queued=false;int budget=2;
            if(!scroll.IsVisible||scroll.ActualHeight<=0)return;
            foreach(var (id,(button,image,_)) in cards)
            {
                if(image.Source!=null||!button.IsVisible||!button.IsArrangeValid||!button.IsDescendantOf(scroll))continue;
                double y=button.TranslatePoint(new System.Windows.Point(),scroll).Y;
                if(y+button.ActualHeight<0||y>scroll.ActualHeight)continue;
                try
                {
                    if(PairClips.TryGetValue(id,out var clip))
                    {
                        image.Source=PairThumbnail(clip,CurrentLook(),pack);
                        if(--budget==0){DrawVisible();return;}
                        continue;
                    }
                    var frames=pack.Modes[id].Frames;
                    var frame=pack.CatAt(frames[0])?.Comic?.Gesture=="boxNap"?frames[^1]:frames[frames.Count/2];
                    if(pack.CatAt(frame) is {} pose)
                    {
                        if(pose.Comic is {} cue)
                        {
                            // The idle bind pose hides the gesture and any delayed effects.
                            int ms=Math.Max(1090,cue.Delay+(cue.Bubble=="dots"?(cue.Dots-1)*235+100:230));
                            if(CatPose.RestPreview(cue.Gesture)>0)ms=CatPose.RestPreview(cue.Gesture);
                            pose=new CatTransition().Sample(pose,id,frame.Delay.Min,0,ms,modeAge:ms)!;
                        }
                        image.Source=DrawCat(pose,pose.FrameLook.ValueKind==System.Text.Json.JsonValueKind.Object?pose.FrameLook:pack.Appearance,pack,112);
                    }
                    else image.Source=cache.Get(frame);
                    if(--budget==0){DrawVisible();return;}
                }
                catch(Exception){button.ToolTip="该动作暂时无法预览";}
            }
        }
        void Refresh(bool reset)
        {
            string group=search.Text.Trim().Length>0?"全部":category;
            var names=keys.Where(k=>(Title(k).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)||
                Paired(k)&&pairGroup.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))&&
                (group switch{
                    "全部" or "分类"=>true,"最近预览"=>recentClips.Contains(k),"已设表情"=>!Paired(k)&&Edited(k),"已调形象"=>!Paired(k)&&Styled(k),
                    "已设漫画"=>!Paired(k)&&pack.Modes[k].Frames.Any(f=>pack.CatAt(f)?.Comic!=null),
                    _=>membership[k].Contains(group)
                }));
            if(group=="最近预览")names=names.OrderBy(k=>recentClips.IndexOf(k));
            foreach(var section in sections)
                if(section.Header?.Content is WrapPanel old)old.Children.Clear();
            if(tiles.Children.Count==1&&tiles.Children[0] is WrapPanel flat)flat.Children.Clear();
            tiles.Children.Clear();sections.Clear();filtered=names.ToArray();
            void AddSection(string? title,string[] ids)
            {
                if(ids.Length==0)return;
                var row=new WrapPanel();
                foreach(var id in ids)
                {
                    var (button,_,mark)=cards[id];Ui.SelectTile(button,id==current);
                    Mark(id,mark);row.Children.Add(button);
                }
                if(title==null){tiles.Children.Add(row);sections.Add((null,ids));return;}
                bool searching=search.Text.Trim().Length>0;
                var label=Ui.Text(title+"  ·  "+ids.Length,12,true);
                label.FontWeight=FontWeights.SemiBold;
                var fold=new Expander{Header=label,Content=row,HorizontalContentAlignment=HorizontalAlignment.Stretch,FontSize=12,Padding=new Thickness(0),
                    Margin=new Thickness(0,1,0,1),IsExpanded=searching||motionSections.GetValueOrDefault(title,ids.Contains(current))};
                fold.Expanded+=(_,e)=>{
                    if(e.OriginalSource!=fold)return;
                    if(!searching)motionSections[title]=true;
                    scroll.Dispatcher.InvokeAsync(DrawVisible,System.Windows.Threading.DispatcherPriority.Loaded);
                };
                fold.Collapsed+=(_,e)=>{if(!searching&&e.OriginalSource==fold)motionSections[title]=false;};
                sections.Add((fold,ids));tiles.Children.Add(fold);
            }
            if(group=="分类")
            {
                var grouped=filtered.ToLookup(MainGroup);
                foreach(var title in categories.OrderBy(t=>t=="待机"?0:1))AddSection(title,grouped[title].ToArray());
            }
            else AddSection(null,filtered);
            if(filtered.Length==0)tiles.Children.Add(Ui.Text("没有匹配的动作",12,true));
            if(reset)scroll.ScrollToTop();
            scroll.Dispatcher.InvokeAsync(DrawVisible,System.Windows.Threading.DispatcherPriority.Loaded);
        }
        string? anchor=null;
        string[] VisibleKeys()=>sections.Where(s=>s.Header?.IsExpanded!=false).SelectMany(s=>s.Ids).Where(k=>!Paired(k)).ToArray();
        void Sync()
        {
            total.Text=$"已选 {player.Scope.Motions.Count} 个";
            bulkBar.Visibility=Bulk()?Visibility.Visible:Visibility.Collapsed;
            foreach(var (id,check) in checks)
            {
                check.Visibility=bulkBar.Visibility;
                bool active=player.Scope.Motions.Contains(id);
                check.Content=active?"✓":"";
                check.Background=Ui.Brush(active?"Primary":"Surface");
                check.Foreground=Ui.Brush(active?"OnPrimary":"Ink");
            }
        }
        void Toggle(string key)
        {
            var selected=player.Scope.Motions;
            var visible=VisibleKeys();
            int start=Array.IndexOf(visible,anchor),end=Array.IndexOf(visible,key);
            if(System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift)&&start>=0&&end>=0)
                selected.UnionWith(visible.Skip(Math.Min(start,end)).Take(Math.Abs(start-end)+1));
            else if(!selected.Add(key))selected.Remove(key);
            anchor=key;player.ScopeChanged?.Invoke();
        }
        bulkBar.Children.Add(Ui.Light("选中筛选结果",()=>{
            player.Scope.Motions.UnionWith(filtered.Where(k=>!Paired(k)));player.ScopeChanged?.Invoke();
        }));
        bulkBar.Children.Add(Ui.Light("清空选择",()=>{anchor=null;player.Scope.Motions.Clear();player.ScopeChanged?.Invoke();}));
        bulkBar.Children.Add(total);
        player.ScopeChanged+=Sync;
        void Pick(string key)
        {
            if(!cards.ContainsKey(key))return;
            if(!Paired(key)&&Bulk()&&(System.Windows.Input.Keyboard.Modifiers&(System.Windows.Input.ModifierKeys.Control|System.Windows.Input.ModifierKeys.Shift))!=0){Toggle(key);return;}
            recentClips.Remove(key);recentClips.Insert(0,key);
            if(recentClips.Count>12)recentClips.RemoveAt(12);
            if(PairClips.TryGetValue(key,out var pair))
            {
                Safe(()=>PairPreview(pair,player,CurrentLook()));
                if(category=="最近预览")Refresh(false);
                return;
            }
            current=key;
            foreach(var (id,entry) in cards)Ui.SelectTile(entry.Button,key==id);
            play(key);
            if(category=="最近预览")Refresh(false);
        }
        foreach(var key in keys)
        {
            var art=new Image{Height=38};
            var button=Ui.PreviewTile(art,Title(key),80,()=>Pick(key));
            button.Margin=new Thickness(2);button.Padding=new Thickness(2);button.MinWidth=0;
            if(PairClips.TryGetValue(key,out var pair))
            {
                button.ToolTip=pair.Title+" · 用两个当前形象预览";
                cards[key]=(button,art,new TextBlock());
                continue;
            }
            var badge=Ui.Text("",13);
            badge.HorizontalAlignment=HorizontalAlignment.Right;badge.VerticalAlignment=VerticalAlignment.Top;
            var stack=(StackPanel)button.Content;button.Content=null;
            var check=Ui.Light("",()=>Toggle(key));
            check.HorizontalAlignment=HorizontalAlignment.Left;check.VerticalAlignment=VerticalAlignment.Top;
            check.MinWidth=check.MinHeight=0;check.Width=check.Height=17;check.FontSize=11;
            check.Margin=new Thickness(0);check.Padding=new Thickness(0);check.BorderThickness=new Thickness(1);
            check.BorderBrush=Ui.Brush("Accent");check.ToolTip="选择 "+key+" · Shift 连选";
            checks[key]=check;
            button.Content=new Grid{Children={stack,badge,check}};
            button.ToolTip=key+" · "+pack.Modes[key].Frames.Count+" 帧";
            cards[key]=(button,art,badge);
        }
        Sync();
        repaintBadges=()=>{
            foreach(var (id,entry) in cards)Mark(id,entry.Mark);
            player.Markers();player.InvalidateStrip?.Invoke();
        };
        if(refreshTimer!=null)refreshTimer.Tick+=(_,_)=>{
            refreshTimer.Stop();if(!area.IsLoaded)return;
            cache.Clear();pack=editor.Preview();cache=new WpfImageCache(pack);
            foreach(var (key,card) in cards)
            {
                card.Image.Source=null;
                Mark(key,card.Mark);
            }
            if(category is "已设表情" or "已调形象" or "已设漫画")Refresh(false);
            else scroll.Dispatcher.InvokeAsync(DrawVisible,System.Windows.Threading.DispatcherPriority.Loaded);
        };
        area.Unloaded+=(_,_)=>cache.Clear();
        scroll.ScrollChanged+=(_,_)=>DrawVisible();
        scroll.Loaded+=(_,_)=>DrawVisible();
        scroll.IsVisibleChanged+=(_,_)=>{if(scroll.IsVisible)scroll.Dispatcher.InvokeAsync(DrawVisible);};
        var filters=new List<(string Id,Button Button)>();
        void Filter(string id){
            category=id;
            foreach(var pair in filters)pair.Button.Background=Ui.Brush(pair.Id==id?"AccentSoft":"Surface");
            Refresh(true);
            if(cards.TryGetValue(current,out var selected)&&filtered.Contains(current))
                scroll.Dispatcher.InvokeAsync(()=>selected.Button.BringIntoView(),System.Windows.Threading.DispatcherPriority.Loaded);
        }
        foreach(var id in new[]{"全部","分类","最近预览","已设表情","已调形象","已设漫画"}){
            var tab=Ui.Light(id,()=>Filter(id));tab.FontSize=12;tab.MinWidth=0;tab.Padding=new Thickness(7,4,7,4);
            tab.Margin=new Thickness(1);filters.Add((id,tab));modes.Children.Add(tab);
        }
        search.TextChanged+=(_,_)=>Refresh(true);
        Filter(category);
        return new Border{Child=area,Background=Ui.Brush("Surface"),CornerRadius=new CornerRadius(18),
            Padding=new Thickness(9,1,9,6)};
    }
}
