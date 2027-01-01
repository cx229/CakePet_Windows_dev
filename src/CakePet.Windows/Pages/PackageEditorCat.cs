using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CakePet.Core;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private void CatPalette(StackPanel panel,StackPanel face,JsonObject form,Action update)
    {
        panel.Children.Clear();
        void Group(string title)
        {
            var heading=Ui.Text(title,13,true);
            heading.Margin=new Thickness(0,panel.Children.Count==0?0:16,0,6);
            panel.Children.Add(heading);
        }
        Group("毛色与花纹");
        string[] foods=["","白酥","芝麻酥","milk","糯米团","雪花酥","狼咪","咖啡喵"];
        var food=new ComboBox
        {
            ItemsSource=new[]{"跟随形象","白酥的鱼","芝麻酥的鱼","牛奶","糯米团的绿鱼","雪花酥的浅紫鱼","狼咪的 Switch","咖啡喵的黑尾鱼"},
            SelectedIndex=Math.Max(0,Array.IndexOf(foods,form["foodChoice"]?.ToString())),Width=140
        };
        food.SelectionChanged+=(_,_)=>
        {
            if(food.SelectedIndex<0)return;
            if(food.SelectedIndex==0)form.Remove("foodChoice");
            else form["foodChoice"]=foods[food.SelectedIndex];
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
        var outer=panel;panel=face;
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
    }

    private void CatExtras(StackPanel panel,JsonObject form,string[] modes,Action update)
    {
        var items=form["attachments"] as JsonArray??new JsonArray();
        void Redraw(int expanded=-1)
        {
            panel.Children.Clear();
            var outfits=new (string Key,string Name,string Origin)[]{
                ("bell","铃铛项圈","元咪"),("bow","银灰蝴蝶结","糯米团"),("earTag","红色耳饰","雪花酥"),
                ("visor","反光护目镜","狼咪"),("shades","圆墨镜","咖啡喵"),("scarf","黑色三角围巾","咖啡喵"),
                ("wrapPaw","前爪绷带","芝麻酥"),("wrapTail","尾巴绷带","芝麻酥"),("stars","尾巴星座","糯米团")};
            bool Worn(string key)=>form[key] is {} val?val.ToString()=="true":
                key=="bell"&&form["faceStyle"]?.ToString()=="yuan"||key=="stars"&&form["faceStyle"]?.ToString()=="nuomi";
            void Wear(string key,bool on)
            {
                if(on)
                {
                    if(key=="visor")form["shades"]=false;
                    if(key=="shades")form["visor"]=false;
                    if(key=="stars")form["wrapTail"]=false;
                    if(key=="wrapTail")form["stars"]=false;
                    if(key=="bell"&&Worn("scarf")||key=="scarf"&&Worn("bell"))Notice.Toast("围巾可能遮住部分铃铛");
                }
                form[key]=on;Redraw();update();
            }
            void Browse()
            {
                var dialog=EditorDialog("添加装扮",600,500);
                var section=new DockPanel{Margin=new Thickness(16)};
                var search=new TextBox();var field=Ui.Search(search,"搜索装扮或来源形象");
                DockPanel.SetDock(field,Dock.Top);section.Children.Add(field);
                var grid=new WrapPanel();section.Children.Add(new ScrollViewer{Content=grid,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
                dialog.Content=section;
                var pack=editor.Preview();
                var pose=pack.Modes.Values.OrderByDescending(m=>m.Id=="静坐").Select(m=>pack.CatAt(m.Frames[0])).FirstOrDefault(x=>x?.HasBody==true);
                void Draw()
                {
                    grid.Children.Clear();
                    foreach(var item in outfits.Where(o=>(o.Name+o.Origin).Contains(search.Text,StringComparison.OrdinalIgnoreCase)))
                    {
                        var card=Ui.Light("",()=>{Wear(item.Key,true);dialog.DialogResult=true;});
                        var details=new StackPanel{Width=132};
                        var trial=AppearanceLibrary.Snapshot(form);trial[item.Key]=true;
                        if(item.Key=="visor")trial["shades"]=false;
                        if(item.Key=="shades")trial["visor"]=false;
                        if(item.Key=="stars")trial["wrapTail"]=false;
                        if(pose!=null)details.Children.Add(new Image{Height=90,Source=DrawCat(pose,System.Text.Json.JsonSerializer.SerializeToElement(trial),pack,190)});
                        details.Children.Add(Ui.Caption(item.Name,Worn(item.Key)?"已佩戴":item.Origin));
                        card.Content=details;card.IsEnabled=!Worn(item.Key)&&!(item.Key=="bell"&&items.Any(i=>i?["kind"]?.ToString()=="bell"));
                        card.Margin=new Thickness(4);grid.Children.Add(card);
                    }
                }
                search.TextChanged+=(_,_)=>Draw();Draw();dialog.ShowDialog();
            }
            panel.Children.Add(Ui.Pair(Ui.Caption("当前佩戴"),Ui.Light("＋ 添加装扮",()=>Safe(Browse))));
            foreach(var item in outfits.Where(o=>Worn(o.Key)))
                panel.Children.Add(Ui.Pair(Ui.Caption(item.Name,item.Origin),Ui.Light("移除",()=>Wear(item.Key,false))));
            if(Worn("wrapTail")||Worn("wrapPaw"))
                panel.Children.Add(Ui.Light("调整绷带颜色",()=>{
                    uint.TryParse(form["wrapColor"]?.ToString()??"FFFFFF",NumberStyles.HexNumber,null,out var color);
                    if(NativeColorDialog.TryChoose(Window.GetWindow(panel),color,out var chosen)){form["wrapColor"]=(chosen&0xffffff).ToString("X6");update();}
                }));
            panel.Children.Add(Ui.Caption("自定义挂件","从图片页导入 PNG、GIF，或直接使用素材包里的动画。"));
            var list=new StackPanel();
            void Add(JsonObject item)
            {
                if(items.Count>=24){status.Text="最多可同时添加 24 个挂件。";return;}
                if(form["attachments"]!=items)form["attachments"]=items;
                items.Add(item);
                Redraw(items.Count-1);update();
            }
            var add=new WrapPanel();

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
