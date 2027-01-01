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
    private static readonly string[] FoodArtLabels=["跟随角色","白酥的鱼","芝麻酥的鱼","珍珠奶茶","糯米团的绿鱼","雪花酥的浅紫鱼","狼咪的 Switch","咖啡喵的黑尾鱼"];
    private void CatPalette(StackPanel panel,JsonObject form,Action update)
    {
        panel.Children.Clear();
        void Group(string title)
        {
            var heading=Ui.Text(title,13,true);
            heading.Margin=new Thickness(0,panel.Children.Count==0?0:16,0,6);
            panel.Children.Add(heading);
        }
        Group("套用配色");
        var presets=new WrapPanel();
        var pack=editor.Preview();
        foreach(var name in CatTemplates.Names)
        {
            var button=Ui.Light("",()=>{
                CatTemplates.Apply(form,name);
                CatTemplates.SelectStill(editor.Document,name,editor.Root);
                CatPalette(panel,form,update);update();
            });
            button.Width=78;button.Padding=new Thickness(3);button.Margin=new Thickness(2);
            button.BorderThickness=new Thickness(1);
            if(name==form["preset"]?.ToString()){button.Background=Ui.Brush("AccentSoft");button.BorderBrush=Ui.Brush("Accent");}
            var label=Ui.Text(name,12);label.TextAlignment=TextAlignment.Center;
            button.Content=new StackPanel{Children={new Image{Source=TemplateArt.Cat(pack,name),Height=48},label}};
            presets.Children.Add(button);
        }
        panel.Children.Add(presets);
        Group("毛色与花纹");
        var food=new ComboBox
        {
            ItemsSource=FoodArtLabels,
            SelectedIndex=Math.Max(0,Array.IndexOf(FoodArtIds,form["foodChoice"]?.ToString())),Width=140
        };
        food.SelectionChanged+=(_,_)=>
        {
            if(food.SelectedIndex<0)return;
            if(food.SelectedIndex==0)form.Remove("foodChoice");
            else form["foodChoice"]=FoodArtIds[food.SelectedIndex];
            update();
        };
        panel.Children.Add(Ui.Pair(Ui.Caption("投喂食物"),food));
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
            var button=Ui.Light("",()=>{
                if(!NativeColorDialog.TryChoose(Window.GetWindow(panel),0xff000000u|Convert.ToUInt32(value,16),out var argb))return;
                form[key]=value=(argb&0xffffff).ToString("X6");
                form.Remove("preset");
                Display();update();
            });
            button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={sample,code}};
            panel.Children.Add(Ui.Pair(Ui.Caption(label),button));
        }
        Paint("furColor","毛色");Paint("markColor","花纹颜色");Paint("outlineColor","描边");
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
        Group("配饰");
        Toggle("bow","灰色小蝴蝶结");
        if(form["faceStyle"]?.ToString()=="wolf")Toggle("visor","反光护目镜");
        if(form["faceStyle"]?.ToString()=="coffee")
        {
            Toggle("shades","圆墨镜");
            Toggle("scarf","黑色三角围巾");
        }
        Toggle("earTag","红色耳饰");
        Group("爪子与尾巴");
        Paint("wrapColor","绷带颜色");
        Toggle("wrapPaw","前爪绷带");Toggle("wrapTail","尾巴绷带");
        Toggle("pads","露出肉垫");Paint("padColor","肉垫颜色");
    }

    private void CatExtras(StackPanel panel,JsonObject form,string[] modes,Action update)
    {
        var items=form["attachments"] as JsonArray??new JsonArray();
        void Redraw(int expanded=-1)
        {
            panel.Children.Clear();
            panel.Children.Add(Ui.Caption("叠加挂件","从图片页导入 PNG、GIF，或直接使用素材包里的动画。"));
            var list=new StackPanel();
            void Add(JsonObject item)
            {
                if(items.Count>=24){status.Text="最多可同时添加 24 个挂件。";return;}
                if(form["attachments"]!=items)form["attachments"]=items;
                items.Add(item);
                Redraw(items.Count-1);update();
            }
            var add=new WrapPanel();
            add.Children.Add(Ui.Light("＋ 铃铛",()=>Add(new JsonObject{["kind"]="bell",["mount"]="脖子",["width"]=72,["y"]=0,["z"]=0})));
            void From(bool clip)
            {
                var selected=PickResources(clip?"动画":"图片",Array.Empty<string>(),false)?.FirstOrDefault();
                if(selected==null)return;
                Add(new JsonObject{[clip?"clip":"res"]=selected,["mount"]="头顶",["y"]=-28,["width"]=clip?220:128,["z"]=1});
            }
            add.Children.Add(Ui.Light("＋ 图片",()=>From(false)));
            add.Children.Add(Ui.Light("＋ 动画",()=>From(true)));
            panel.Children.Add(add);
            panel.Children.Add(list);
            for(int i=0;i<items.Count;i++)
            {
                if(items[i] is not JsonObject item)continue;
                int index=i;
                var options=new StackPanel();
                var title=item["clip"]?.ToString()??System.IO.Path.GetFileName(item["res"]?.ToString())??"铃铛";
                var fold=new Expander{Header=title,Content=options,IsExpanded=index==expanded,Margin=new Thickness(0,8,0,0)};
                list.Children.Add(fold);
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
                var filter=Ui.Light(item["mode"]?.ToString()??"全部角色动作",()=>{});
                filter.Click+=(_,_)=>{
                    var dialog=EditorDialog("适用动作",660,480);
                    var panel=new DockPanel{Margin=new Thickness(16)};
                    void Choose(string? mode)
                    {
                        if(mode==null)item.Remove("mode");else item["mode"]=mode;
                        filter.Content=mode??"全部角色动作";update();dialog.DialogResult=true;
                    }
                    var all=Ui.Light("全部角色动作",()=>Choose(null));
                    DockPanel.SetDock(all,Dock.Top);panel.Children.Add(all);
                    panel.Children.Add(MotionPicker(editor.Preview(),modes,Choose));dialog.Content=panel;dialog.ShowDialog();
                };
                options.Children.Add(Ui.Pair(Ui.Caption("适用动作"),filter));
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
                    var number=Ui.Text(value.ToString(),12,true);
                    options.Children.Add(Ui.Pair(Ui.Caption(label),number));options.Children.Add(slider);
                    slider.ValueChanged+=(_,_)=>{int n=(int)slider.Value;item[key]=n;number.Text=n.ToString();update();};
                }
                Slide("width","宽度",10,1000,120);
                Slide("x","水平偏移",-500,500,0);Slide("y","垂直偏移",-500,500,0);
                Slide("angle","旋转角度",-180,180,0);
                Slide("start","延迟显示（毫秒）",0,5000,0);
                Slide("duration","显示时长（毫秒，0 为持续）",0,10000,0);
                options.Children.Add(Ui.Light("移除挂件",()=>{items.RemoveAt(index);Redraw();update();}));
            }
        }
        Redraw();
    }
}
