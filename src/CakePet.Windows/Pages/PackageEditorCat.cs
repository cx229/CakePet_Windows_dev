using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private static readonly string[] FoodArtIds=["","白酥","芝麻酥","milk","糯米团","雪花酥","狼咪","咖啡喵"];
    private static readonly string[] FoodArtLabels=["跟随形象","白酥的鱼","芝麻酥的鱼","珍珠奶茶","糯米团的绿鱼","雪花酥的浅紫鱼","狼咪的 Switch","咖啡喵的黑尾鱼"];
    private void CatPalette(StackPanel panel,StackPanel face,JsonObject form,Action update,Action<string> selectMotion)
    {
        panel.Children.Clear();
        void Group(string title)
        {
            var heading=Ui.Text(title,13,true);
            heading.Margin=new Thickness(0,panel.Children.Count==0?0:16,0,6);
            panel.Children.Add(heading);
        }
        Group("毛色与花纹");
        var pack=editor.Preview();
        var baseline=SessionLibrary().Original(AppearanceLibrary.Name(form));
        var patterns=new[]{"plain","tabby","spots","mask"};
        var choice=new ComboBox{ItemsSource=new[]{"纯色","条纹","斑点","面罩"},SelectedIndex=Math.Max(0,Array.IndexOf(patterns,form["pattern"]?.ToString())),Width=120};
        choice.SelectionChanged+=(_,_)=>{if(choice.SelectedIndex>=0){form["pattern"]=patterns[choice.SelectedIndex];form.Remove("preset");update();}};
        panel.Children.Add(Ui.Pair(Ui.Caption("花纹"),choice));
        void Paint(string key,string label)
        {
            var value=form[key]?.ToString()?.TrimStart('#')??"";
            if(value.Length!=6||!uint.TryParse(value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out _))
                value=CatTemplates.Default(key,key=="mouthColor"?(form["preset"]??form["still"])?.ToString():null);
            var sample=new Border{Width=28,Height=18,CornerRadius=new CornerRadius(4),BorderBrush=Ui.Brush("Ink"),BorderThickness=new Thickness(.5)};
            var code=Ui.Text("",12);
            code.Margin=new Thickness(8,0,0,0);
            void Display()
            {
                sample.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+value));
                code.Text="#"+value;
            }
            Display();
            var buttonOwner=panel;
            var button=Ui.Light("",()=>{
                var colors=form.Where(x=>x.Key.EndsWith("Color")||x.Key=="irisTop")
                    .Select(x=>uint.TryParse(x.Value?.ToString()?.TrimStart('#'),NumberStyles.HexNumber,null,out var n)?n:0u);
                if(!NativeColorDialog.TryChoose(Window.GetWindow(buttonOwner),0xff000000u|Convert.ToUInt32(value,16),out var argb,colors))return;
                form[key]=value=(argb&0xffffff).ToString("X6");
                form.Remove("preset");
                Display();update();
            });
            button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={sample,code}};
            var reset=Ui.Light("↺",()=>{
                value=baseline[key]?.ToString()?.TrimStart('#')??CatTemplates.Default(key);
                form[key]=value;Display();update();
            });
            reset.ToolTip="恢复"+label;reset.Padding=new Thickness(5,2,5,2);
            panel.Children.Add(Ui.Pair(Ui.Caption(label),new StackPanel{Orientation=Orientation.Horizontal,Children={button,reset}}));
        }
        Paint("furColor","毛色");Paint("markColor","花纹颜色");Paint("outlineColor","描边");
        var outer=panel;panel=face;
        Group("基础眼型");
        var eyes=new WrapPanel();face.Children.Add(eyes);
        var idle=pack.Modes.Values.OrderByDescending(x=>x.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
        var styles=new Dictionary<string,Button>();
        void SelectEyes()
        {
            var style=(form["eyeStyle"]??form["faceStyle"])?.ToString()??"";
            foreach(var (id,b) in styles)Ui.SelectTile(b,id==style);
        }
        if(idle!=null)
        foreach(var (style,title) in new[]{("","圆眼"),("yuan","元咪"),("nuomi","糯米团"),("snow","雪花酥"),("wolf","狼咪"),("coffee","咖啡喵")})
        {
            var trial=AppearanceLibrary.Snapshot(form);trial["eyeStyle"]=style;
            trial["visor"]=false;trial["shades"]=false;trial.Remove("attachments");
            var image=new Image{Height=42,Source=EyeCloseup(idle.WithEyes(null),System.Text.Json.JsonSerializer.SerializeToElement(trial),pack)};
            var tile=Ui.PreviewTile(image,title,88,()=>{form["eyeStyle"]=style;SelectEyes();update();});
            styles[style]=tile;eyes.Children.Add(tile);
        }
        SelectEyes();
        Group("眼睛与嘴");
        Paint("irisColor","眼睛");Paint("pupilColor","瞳孔");Paint("mouthColor","嘴内颜色");
        void Toggle(string key,string label)
        {
            var toggle=Ui.Switch(bool.TryParse(form[key]?.ToString(),out var enabled)&&enabled);
            toggle.Checked+=(_,_)=>{form[key]=true;update();};
            toggle.Unchecked+=(_,_)=>{form[key]=false;update();};
            panel.Children.Add(Ui.Pair(Ui.Caption(label),toggle));
        }
        Toggle("gradientEyes","眼睛渐变");Paint("irisTop","眼睛上色");
        panel=outer;
        Group("肉垫");
        Toggle("pads","露出肉垫");Paint("padColor","肉垫颜色");
        if(form["wrapPaw"]?.ToString()=="true"||form["wrapTail"]?.ToString()=="true")
            Paint("wrapColor","绷带颜色");
        Group("互动道具");
        var foodTiles=new WrapPanel();panel.Children.Add(foodTiles);
        var foodCards=new List<Button>();
        void FoodSelection()
        {
            int index=Math.Max(0,Array.IndexOf(FoodArtIds,form["foodChoice"]?.ToString()));
            for(int n=0;n<foodCards.Count;n++)Ui.SelectTile(foodCards[n],n==index);
        }
        if(pack.Modes.TryGetValue("食物",out var food)&&pack.CatAt(food.Frames[0]) is {} prop)
        {
            for(int i=0;i<FoodArtIds.Length;i++)
            {
                int index=i;var trial=AppearanceLibrary.Snapshot(form);
                trial["foodChoice"]=FoodArtIds[i];
                var icon=new Image{Height=48,Source=DrawCat(prop,System.Text.Json.JsonSerializer.SerializeToElement(trial),pack,120)};
                var b=Ui.PreviewTile(icon,FoodArtLabels[i],91,()=>{
                    if(index==0)form.Remove("foodChoice");else form["foodChoice"]=FoodArtIds[index];
                    FoodSelection();update();
                });
                foodCards.Add(b);foodTiles.Children.Add(b);
            }
            FoodSelection();
            var preview=new WrapPanel();
            foreach(string id in new[]{"食物","投食","投食-探头"})
                if(pack.Modes.ContainsKey(id))preview.Children.Add(Ui.Light(id,()=>selectMotion(id)));
            panel.Children.Add(preview);
        }
        else
        {
            var foodChoice=new ComboBox{ItemsSource=FoodArtLabels,SelectedIndex=Math.Max(0,Array.IndexOf(FoodArtIds,form["foodChoice"]?.ToString()))};
            foodChoice.SelectionChanged+=(_,_)=>{
                if(foodChoice.SelectedIndex<=0)form.Remove("foodChoice");else form["foodChoice"]=FoodArtIds[foodChoice.SelectedIndex];
                update();
            };
            panel.Children.Add(foodChoice);
        }
    }

    private void CatExtras(StackPanel panel,StackPanel pinned,JsonObject form,string[] modes,Action update,CatPlayer player)
    {
        var items=form["attachments"] as JsonArray??new JsonArray();
        var add=new WrapPanel();pinned.Children.Add(add);
        var search=new TextBox();
        var searchField=Ui.Search(search,"搜索装扮、来源或挂件");
        pinned.Children.Add(searchField);
        var folds=new Dictionary<int,Expander>();
        var controls=new Dictionary<(int,string),Slider>();
        int active=-1;
        void ChooseItem(int index)
        {
            if(folds.TryGetValue(index,out var match)&&match.Visibility==Visibility.Collapsed)search.Clear();
            active=index;player.HighlightItem(index);
            if(folds.TryGetValue(index,out var row)&&!row.IsExpanded)
            {row.IsExpanded=true;row.BringIntoView();}
        }
        var outfits=new (string Group,string Key,string Name,string Origin)[]{
            ("头部","visor","反光护目镜","狼咪"),("头部","shades","圆墨镜","咖啡喵"),("耳部","earTag","红色耳饰","雪花酥"),
            ("颈部","bell","铃铛项圈","元咪"),("颈部","bow","银灰蝴蝶结","糯米团"),("颈部","scarf","黑色三角围巾","咖啡喵"),
            ("前爪","wrapPaw","前爪绷带","芝麻酥"),("尾巴","wrapTail","尾巴绷带","芝麻酥"),("尾巴","stars","尾巴星座","糯米团")};
        bool Worn(string key)=>form[key] is {} val?val.ToString()=="true":
            key=="bell"&&form["faceStyle"]?.ToString()=="yuan"||key=="stars"&&form["faceStyle"]?.ToString()=="nuomi";
        void Redraw(int expanded=-1)
        {
            folds.Clear();controls.Clear();
            searchField.Visibility=items.Count>0?Visibility.Visible:Visibility.Collapsed;
            panel.Children.Clear();
            var pack=editor.Preview();
            var pose=pack.Modes.Values.OrderByDescending(m=>m.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
            foreach(var group in outfits.Where(x=>(x.Group+x.Name+x.Origin).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).GroupBy(x=>x.Group))
            {
                var label=Ui.Text(group.Key,12,true);label.Margin=new Thickness(3,8,0,3);panel.Children.Add(label);
                var grid=new WrapPanel();panel.Children.Add(grid);
                foreach(var item in group)
                {
                    var trial=AppearanceLibrary.Snapshot(form);
                    foreach(var option in outfits.Where(o=>o.Group==item.Group))trial[option.Key]=false;
                    trial[item.Key]=true;
                    var image=new Image{Height=65};
                    if(pose!=null)image.Source=DrawCat(pose,System.Text.Json.JsonSerializer.SerializeToElement(trial),pack,158);
                    var card=Ui.PreviewTile(image,item.Name,91,()=>{
                        bool enable=!Worn(item.Key);
                        if(enable)foreach(var other in outfits.Where(x=>x.Group==item.Group))form[other.Key]=false;
                        form[item.Key]=enable;update();Redraw();
                    });
                    card.ToolTip=item.Name+" · "+item.Origin;
                    Ui.SelectTile(card,Worn(item.Key));
                    card.IsEnabled=item.Key!="bell"||Worn("bell")||!items.Any(i=>i?["kind"]?.ToString()=="bell");
                    grid.Children.Add(card);
                }
            }

            if(Worn("wrapTail")||Worn("wrapPaw"))
                panel.Children.Add(Ui.Light("调整绷带颜色",()=>{
                    uint.TryParse(form["wrapColor"]?.ToString()??"FFFFFF",NumberStyles.HexNumber,null,out var color);
                    if(NativeColorDialog.TryChoose(Window.GetWindow(panel),color,out var chosen)){form["wrapColor"]=(chosen&0xffffff).ToString("X6");update();}
                }));
            if(items.Count>0)panel.Children.Add(Ui.Caption("自定义挂件","拖动预览中的挂件移动，拖动圆点缩放和旋转。"));
            var list=new StackPanel();
            panel.Children.Add(list);
            for(int i=0;i<items.Count;i++)
            {
                if(items[i] is not JsonObject item)continue;
                int index=i;
                var options=new StackPanel();
                var title=item["clip"]?.ToString()??System.IO.Path.GetFileName(item["res"]?.ToString())??"铃铛";
                var fold=new Expander{Header=title,Content=options,IsExpanded=index==expanded,Margin=new Thickness(0,8,0,0)};
                fold.Visibility=title.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)?Visibility.Visible:Visibility.Collapsed;
                folds[index]=fold;
                fold.Expanded+=(_,_)=>ChooseItem(index);
                fold.Collapsed+=(_,_)=>{if(active==index){active=-1;player.HighlightItem(-1);}};
                list.Children.Add(fold);
                if(index==expanded)ChooseItem(index);
                if(index==expanded)fold.Loaded+=(_,_)=>fold.BringIntoView();
                void Select(string label,string key,string[] values,string[] labels,string fallback)
                {
                    var box=new ComboBox{ItemsSource=labels,SelectedIndex=Math.Max(0,Array.IndexOf(values,item[key]?.ToString()??fallback)),Width=140};
                    box.SelectionChanged+=(_,_)=>{
                        if(box.SelectedIndex<0)return;
                        var value=values[box.SelectedIndex];
                        if(key=="z")item[key]=int.Parse(value);
                        else item[key]=value;
                        update();
                    };
                    options.Children.Add(Ui.Pair(Ui.Caption(label),box));
                }
                var filter=Ui.Light((item["mode"]?.ToString()??"指定动作")+" 〉",()=>{});
                filter.Click+=(_,_)=>{
                    var dialog=EditorDialog("适用动作",660,480);
                    var panel=new DockPanel{Margin=new Thickness(16)};
                    void Choose(string? mode)
                    {
                        if(mode==null)item.Remove("mode");else item["mode"]=mode;
                        filter.Content=(mode??"指定动作")+" 〉";update();dialog.DialogResult=true;
                    }
                    var all=Ui.Light("全部角色动作",()=>Choose(null));
                    DockPanel.SetDock(all,Dock.Top);panel.Children.Add(all);
                    panel.Children.Add(MotionPicker(editor.Preview(),modes,Choose));dialog.Content=panel;dialog.ShowDialog();
                };
                var scope=new WrapPanel();
                var allModes=Ui.Light("全部动作",()=>{item.Remove("mode");update();Redraw(index);});
                var here=Ui.Light("当前动作",()=>{
                    if(player.Id=="")return;
                    item["mode"]=player.Id;update();Redraw(index);
                });
                foreach(var b in new[]{allModes,here,filter}){b.Padding=new Thickness(6,4,6,4);b.Margin=new Thickness(1);scope.Children.Add(b);}
                (item["mode"]==null?allModes:filter).Background=Ui.Brush("AccentSoft");
                options.Children.Add(scope);
                Select("挂点","mount",CatLayer.Mounts,CatLayer.Mounts,"头顶");
                Select("层级","z",["-1","0","1"],["身体后方","身体与头之间","前景"],"1");
                var follow=Ui.Switch(item["follow"]?.GetValue<bool>()!=false);
                follow.Checked+=(_,_)=>{item["follow"]=true;update();};
                follow.Unchecked+=(_,_)=>{item["follow"]=false;update();};
                options.Children.Add(Ui.Pair(Ui.Caption("跟随挂点旋转"),follow));
                void Slide(string key,string label,int min,int max,int fallback)
                {
                    int value=int.TryParse(item[key]?.ToString(),out var parsed)?Math.Clamp(parsed,min,max):fallback;
                    var slider=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=1,IsSnapToTickEnabled=true};
                    controls[(index,key)]=slider;
                    var number=Ui.Text(value.ToString(),12,true);
                    options.Children.Add(Ui.Pair(Ui.Caption(label),number));options.Children.Add(slider);
                    slider.ValueChanged+=(_,_)=>{int n=(int)slider.Value;item[key]=n;number.Text=n.ToString();update();};
                }
                Slide("width","宽度",10,1000,120);
                Slide("x","水平偏移",-500,500,0);Slide("y","垂直偏移",-500,500,0);
                Slide("angle","旋转角度",-180,180,0);
                Slide("start","延迟显示（毫秒）",0,5000,0);
                Slide("duration","显示时长（毫秒，0 为持续）",0,10000,0);
                options.Children.Add(Ui.Light("移除挂件",()=>{items.RemoveAt(index);active=-1;player.HighlightItem(-1);Redraw();update();}));
            }
        }
        void From(bool clip)
        {
            if(items.Count>=24){status.Text="最多可同时添加 24 个挂件。";return;}
            var selected=PickResources(clip?"动画":"图片",Array.Empty<string>(),false)?.FirstOrDefault();
            if(selected==null)return;
            if(form["attachments"]!=items)form["attachments"]=items;
            items.Add(new JsonObject{[clip?"clip":"res"]=selected,["mount"]="头顶",["y"]=-28,["width"]=clip?220:128,["z"]=1});
            search.Clear();Redraw(items.Count-1);update();
        }
        add.Children.Add(Ui.Button("＋ 图片",()=>Safe(()=>From(false))));
        add.Children.Add(Ui.Button("＋ 动画",()=>Safe(()=>From(true))));
        add.Margin=new Thickness(0,0,0,7);
        search.TextChanged+=(_,_)=>Redraw();
        panel.IsVisibleChanged+=(_,_)=>{
            if(panel.IsVisible)
            {
                player.SelectAccessory=ChooseItem;
                player.MoveAccessory=(i,k,v)=>{if(controls.TryGetValue((i,k),out var s))s.Value=Math.Clamp(v,s.Minimum,s.Maximum);};
                Redraw(active);
            }
            else {player.SelectAccessory=null;player.MoveAccessory=null;player.HighlightItem(-1);}
        };
    }
}
