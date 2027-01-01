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
        var label=Ui.Text(enabled?"已启用":"已禁用",12,true);
        label.VerticalAlignment=VerticalAlignment.Center;label.Margin=new Thickness(0,0,7,0);
        return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Children={label,toggle}};
    }

    private FrameworkElement AppearanceTools(string title)
    {
        var tools=new StackPanel{Orientation=Orientation.Horizontal};
        tools.Children.Add(SkeletonSwitch(true));
        if(role==null)tools.Children.Add(Ui.Button("保存",Save,true));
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
        var link=Ui.Light("动画",()=>SelectTab("动画"));link.Margin=new Thickness(4,0,4,0);
        link.MouseRightButtonUp+=(_,e)=>{
            e.Handled=true;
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
                editor.AddCatAppearance(new PackageEditor(TemplateRoot),"白酥");Changed();AppearancePage();
            }),true));
            add.Children.Add(Ui.Light("添加内置动作骨骼",()=>Safe(()=>{AddMotionSet();AppearancePage();})));
            center.Children.Add(add);
        }
        var body=new DockPanel();
        if(!pack.SkeletonEnabled)
        {
            var commands=new StackPanel{Orientation=Orientation.Horizontal,Children={SkeletonSwitch(false)}};
            if(role==null){var save=Ui.Button("保存",Save,true);save.Margin=new Thickness(12,0,0,0);commands.Children.Add(save);}
            var row=Ui.Pair(Ui.Caption("骨骼形象"),commands);
            DockPanel.SetDock(row,Dock.Top);body.Children.Add(row);
        }
        body.Children.Add(new ScrollViewer{Content=center,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        host.Content=body;
    }

    private FrameworkElement MotionPicker(RolePackage pack,IEnumerable<string> clips,Action<string> play,string? initial=null)
    {
        var area=new DockPanel{Margin=new Thickness(0,6,0,0)};
        var bar=new DockPanel();
        var search=new TextBox{Width=128,ToolTip="搜索动作",MinHeight=28,Padding=new Thickness(6,2,6,2)};
        var field=Ui.Search(search,"搜索动作");DockPanel.SetDock(field,Dock.Right);bar.Children.Add(field);
        var filters=new WrapPanel();bar.Children.Add(filters);DockPanel.SetDock(bar,Dock.Top);area.Children.Add(bar);
        var tiles=new WrapPanel();
        var scroll=new ScrollViewer{Content=tiles,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        area.Children.Add(scroll);
        var keys=clips.ToArray();
        string Group(string key)=>key.Contains("探头")?"探头":key.Contains("提起")||key.Contains("落地")||key.Contains("翻滚")?"提起与落地":
            key.Contains("投食")||key.Contains("吸引")||key.Contains("扒鱼")||key=="食物"?"投食":"日常";
        var groups=new Dictionary<string,Button>();var cards=new Dictionary<string,Button>();
        string category="全部",current=initial??keys.FirstOrDefault(k=>k=="静坐")??keys.FirstOrDefault()??"";
        void Refresh()
        {
            foreach(var (name,b) in groups)b.Background=Ui.Brush(name==category?"AccentSoft":"Surface");
            foreach(var (key,b) in cards)
            {
                b.Visibility=(category=="全部"||category==Group(key))&&key.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)?Visibility.Visible:Visibility.Collapsed;
                Ui.SelectTile(b,key==current);
            }
        }
        foreach(var categoryName in new[]{"全部","日常","探头","提起与落地","投食"})
        {
            var b=Ui.Light(categoryName,()=>{category=categoryName;Refresh();scroll.ScrollToTop();});
            b.Margin=new Thickness(0,0,4,4);b.Padding=new Thickness(8,3,8,3);
            groups[categoryName]=b;filters.Children.Add(b);
        }
        search.TextChanged+=(_,_)=>{category="全部";Refresh();scroll.ScrollToTop();};
        var cache=new WpfImageCache(pack);
        area.Unloaded+=(_,_)=>cache.Clear();
        foreach(var key in keys.OrderBy(k=>k==current?0:k.StartsWith("骨骼")?2:1))
        {
            var art=new Image{Height=46};
            var button=Ui.PreviewTile(art,key,90,()=>{current=key;Refresh();play(key);});
            art.Loaded+=(_,_)=>{
                if(art.Source!=null)return;
                try
                {
                    var frames=pack.Modes[key].Frames;
                    art.Source=cache.Get(frames[frames.Count/2]);
                }
                catch(Exception){button.ToolTip="该动作暂时无法预览";}
            };
            cards[key]=button;tiles.Children.Add(button);
        }
        Refresh();return area;
    }
}
