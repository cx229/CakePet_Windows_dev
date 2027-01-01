using CakePet.Core;
using CakePet.Windows.CursorRig;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private JsonObject? eyeClipboard;
    private static readonly string[] eyeNames=["原动画","睁眼","半眯","闭眼","微笑","低落","用力","眩晕",
        "生气","疑惑","叉眼","装傻","含泪","豆豆眼","眨眼","爱心","星星","向上","向下","向左","向右"];

    private static BitmapSource DrawCat(CatPose pose,JsonElement form,RolePackage pack,int side)
    {
        var pixels=CatSurface.Draw(pose,form,side,1,false,pack);
        var image=BitmapSource.Create(side,side,96,96,PixelFormats.Pbgra32,null,pixels,side*4);
        image.Freeze();return image;
    }

    // The entire sub-editor works on a detached mode, including the timing points.
    private bool EditEyes(string id,JsonObject mode,int initial)
    {
        var work=mode.DeepClone().AsObject();
        if(work["keyframes"] is not JsonArray frames||frames.Count==0)return false;
        RolePackage Load()=>AnimationPreviewPack(id,work);
        var pack=Load();
        if(!pack.Modes.TryGetValue(id,out var clip)||pack.CatAt(clip.Frames[0]) is not {HasBody:true} first)
        {Notice.Show("该动画没有可编辑的猫形眼睛。");return false;}
        var d=EditorDialog("表情 · "+id,980,690);
        var root=new Grid{Margin=new Thickness(16,0,16,14)};
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(365)});
        var left=new DockPanel{Margin=new Thickness(0,0,16,0)};
        var bottom=new StackPanel();
        var stage=new Image{Stretch=Stretch.Uniform};
        DockPanel.SetDock(bottom,Dock.Bottom);left.Children.Add(bottom);left.Children.Add(stage);
        var panel=new StackPanel{Margin=new Thickness(3,3,10,8)};
        var scroller=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Grid.SetColumn(scroller,1);root.Children.Add(left);root.Children.Add(scroller);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,8,0,0)};
        var outer=new DockPanel();DockPanel.SetDock(actions,Dock.Bottom);outer.Children.Add(actions);outer.Children.Add(root);
        d.Content=outer;
        int index=Math.Clamp(initial,0,frames.Count-1),point=0;
        var chosen=new HashSet<int>();
        var thumbs=new Dictionary<string,BitmapSource>();
        var timeline=new WrapPanel();
        var caption=Ui.Text("",13,true);
        var scope=new ComboBox{ItemsSource=new[]{"当前帧","整个动作","选中的帧"},SelectedIndex=0,Width=132};
        var play=Ui.Light("播放",()=>{});
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(24)};
        long entered=0;
        var motion=new CatTransition();
        int delay=100;
        void Pause(){timer.Stop();play.Content="播放";}
        void Toggle()
        {
            if(timer.IsEnabled){Pause();Refresh();return;}
            point=0;pack=Load();clip=pack.Modes[id];motion=new();
            entered=Environment.TickCount64;delay=clip.Frames[index].Delay.Sample(Random.Shared);
            play.Content="暂停";timer.Start();
        }
        timer.Tick+=(_,_)=>{
            var now=Environment.TickCount64;
            if(now-entered>=delay){entered=now;index=(index+1)%frames.Count;delay=clip.Frames[index].Delay.Sample(Random.Shared);}
            var sample=motion.Sample(pack.CatAt(clip.Frames[index]),id,delay,now-entered,now);
            if(sample!=null)stage.Source=DrawCat(sample.Timed(id,now-entered),pack.Appearance,pack,420);
            caption.Text=$"第 {index+1} / {frames.Count} 帧";
        };
        JsonObject Key(int n)=>frames[n]!.AsObject();
        JsonObject? Point()=> (Key(index)["eyeCues"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x=>ReadInt(x["at"],0)==point);
        JsonObject Target()=>scope.SelectedIndex==1?work:point>0?Point()!:Key(index);
        JsonObject? Effective()=>Target()["eyes"] as JsonObject??(point>0?Key(index)["eyes"] as JsonObject:null)??work["eyes"] as JsonObject;
        void Draw()
        {
            var pose=pack.CatAt(clip.Frames[index])!;
            var settings=(point>0?Point()?["eyes"]:null)??Key(index)["eyes"]??work["eyes"];
            var eye=settings==null?null:EyeExpression.Read(JsonSerializer.SerializeToElement(settings));
            stage.Source=DrawCat(pose.WithEyes(eye).Timed(id,0),pack.Appearance,pack,480);
            caption.Text=$"第 {index+1} / {frames.Count} 帧   ·   {Key(index)["pose"]}   ·   {Key(index)["delay"]} ms";
        }
        void Go(int n)
        {
            Pause();index=(n+frames.Count)%frames.Count;point=0;Refresh();
        }
        void Write(JsonObject? eyes)
        {
            Pause();
            void Put(JsonObject holder)
            {
                if(eyes==null)holder.Remove("eyes");else holder["eyes"]=eyes.DeepClone();
            }
            if(scope.SelectedIndex==2)
            {
                if(chosen.Count==0){Notice.Toast("请勾选时间轴中的帧");return;}
                foreach(int i in chosen)Put(Key(i));
            }
            else Put(Target());
            Draw();
        }
        void Change(string key,JsonNode? value)
        {
            var data=Effective()?.DeepClone().AsObject()??new JsonObject();
            if(value==null)data.Remove(key);else data[key]=value;
            Write(data);
        }
        var tools=new WrapPanel{Children={Ui.Light("上一帧",()=>Go(index-1)),play,Ui.Light("下一帧",()=>Go(index+1))}};
        bottom.Children.Add(caption);bottom.Children.Add(tools);
        bottom.Children.Add(new ScrollViewer{MaxHeight=138,Content=timeline,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        play.Click+=(_,_)=>Toggle();
        foreach(var type in EyeExpression.Types)
        {
            var spec=EyeExpression.Read(JsonSerializer.SerializeToElement(new {left=type}));
            var source=DrawCat(first.WithEyes(spec),pack.Appearance,pack,180);
            thumbs[type]=source;
        }
        void Refresh()
        {
            timeline.Children.Clear();
            for(int i=0;i<frames.Count;i++)
            {
                int n=i;
                var button=Ui.Light((i+1)+(Key(i)["eyes"]!=null||Key(i)["eyeCues"]!=null?" •":""),()=>Go(n));
                button.Padding=new Thickness(6,3,6,3);button.MinWidth=36;button.ToolTip=Key(i)["pose"]?.ToString();
                if(n==index)button.Background=Ui.Brush("AccentSoft");
                var check=new CheckBox{IsChecked=chosen.Contains(n),VerticalAlignment=VerticalAlignment.Center,ToolTip="加入多帧选择"};
                check.Click+=(_,_)=>{if(check.IsChecked==true)chosen.Add(n);else chosen.Remove(n);scope.SelectedIndex=chosen.Count>0?2:0;};
                timeline.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Children={check,button}});
            }
            panel.Children.Clear();
            panel.Children.Add(Ui.Pair(Ui.Caption("作用范围"),scope));
            if(scope.SelectedIndex==1)panel.Children.Add(Ui.Text("单帧和帧内表情优先。",12,true));
            if(scope.SelectedIndex==0)
            {
                var points=new WrapPanel();
                void Pick(int at){point=at;Pause();Refresh();}
                var start=Ui.Light("起始",()=>Pick(0));points.Children.Add(start);
                if(point==0)start.Background=Ui.Brush("AccentSoft");
                if(Key(index)["eyeCues"] is JsonArray list)
                    foreach(var item in list.OfType<JsonObject>().OrderBy(x=>ReadInt(x["at"],0)))
                    {
                        int at=ReadInt(item["at"],0);
                        var b=Ui.Light(at+"%",()=>Pick(at));if(point==at)b.Background=Ui.Brush("AccentSoft");points.Children.Add(b);
                    }
                panel.Children.Add(points);
                var atBox=new TextBox{Width=44,Text="50",ToolTip="当前帧内的时间百分比（1～99）"};
                var row=new WrapPanel{Children={atBox,Ui.Text(" %  "),Ui.Light("＋ 表情点",()=>{
                    if(!int.TryParse(atBox.Text,out int at)||at<1||at>99){Notice.Toast("请输入 1～99");return;}
                    var parent=Key(index);var data=Effective()?.DeepClone()??new JsonObject();
                    var cues=(parent["eyeCues"]??=new JsonArray()).AsArray();
                    if(!cues.Any(x=>ReadInt(x?["at"],0)==at))cues.Add(new JsonObject{["at"]=at,["eyes"]=data});
                    Pick(at);
                })}};
                if(point>0)row.Children.Add(Ui.Light("移除点",()=>{
                    var list=Key(index)["eyeCues"]!.AsArray();list.Remove(Point());if(list.Count==0)Key(index).Remove("eyeCues");Pick(0);
                }));
                panel.Children.Add(row);
            }
            var settings=Effective()??new JsonObject();
            var split=Ui.Switch(settings["right"]!=null);
            panel.Children.Add(Ui.Pair(Ui.Caption("左右眼独立"),split));
            split.Click+=(_,_)=>{Change("right",split.IsChecked==true?settings["left"]?.ToString()??"auto":null);Refresh();};
            var grid=new WrapPanel();
            foreach(var type in EyeExpression.Types)
            {
                int n=Array.IndexOf(EyeExpression.Types,type);
                var tile=Ui.Light("",()=>{Change("left",type);Refresh();});
                tile.Width=73;tile.Padding=new Thickness(1);tile.Margin=new Thickness(2);
                if((settings["left"]?.ToString()??"auto")==type)tile.Background=Ui.Brush("AccentSoft");
                tile.Content=new StackPanel{Children={new Image{Source=thumbs[type],Height=58},Ui.Text(eyeNames[n],11)}};
                grid.Children.Add(tile);
            }
            if(split.IsChecked==true)panel.Children.Add(Ui.Text("左眼",12,true));
            panel.Children.Add(grid);
            void Choice(string key,string title,string[] values,string[] names)
            {
                var box=new ComboBox{Width=134,ItemsSource=names,SelectedIndex=Math.Max(0,Array.IndexOf(values,settings[key]?.ToString()))};
                box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0)Change(key,values[box.SelectedIndex]);};
                panel.Children.Add(Ui.Pair(Ui.Text(title),box));
            }
            if(split.IsChecked==true)Choice("right","右眼",EyeExpression.Types,eyeNames);
            Choice("transition","过渡",["auto","cut","smooth"],["自动","瞬间","平滑"]);
            var extra=new StackPanel();
            void SliderRow(string key,string label,int min,int max,int fallback)
            {
                var s=new Slider{Minimum=min,Maximum=max,Value=ReadInt(settings[key],fallback),Width=160,IsSnapToTickEnabled=true};
                var title=Ui.Text(label+"  "+s.Value,12);
                s.ValueChanged+=(_,_)=>{title.Text=label+"  "+s.Value;Change(key,(int)s.Value);};
                extra.Children.Add(Ui.Pair(title,s));
            }
            SliderRow("open","开合",0,100,100);SliderRow("width","宽度",60,125,100);SliderRow("height","高度",60,125,100);
            SliderRow("tilt","倾角",-24,24,0);SliderRow("curve","闭眼弧度",-6,6,0);SliderRow("pupil","瞳孔",20,140,100);
            SliderRow("x","瞳孔水平",-32,32,0);SliderRow("y","瞳孔垂直",-36,36,0);SliderRow("shine","高光",0,150,100);
            SliderRow("tears","泪水",0,100,100);
            panel.Children.Add(new Expander{Header="高级设置",Content=extra});
            Draw();
        }
        scope.SelectionChanged+=(_,_)=>{Pause();point=0;Refresh();};
        actions.Children.Add(Ui.Light("复制表情",()=>{eyeClipboard=Effective()?.DeepClone().AsObject()??new JsonObject();Notice.Toast("已复制表情");}));
        actions.Children.Add(Ui.Light("粘贴",()=>{if(eyeClipboard!=null){Write(eyeClipboard);Refresh();}else Notice.Toast("请先复制表情");}));
        actions.Children.Add(Ui.Light("恢复继承",()=>{Write(null);Refresh();}));
        actions.Children.Add(Ui.Light("取消",()=>d.DialogResult=false));
        actions.Children.Add(Ui.Button("应用表情",()=>d.DialogResult=true,true));
        Refresh();
        try{if(d.ShowDialog()!=true)return false;}finally{timer.Stop();}
        if(work["eyes"]==null)mode.Remove("eyes");else mode["eyes"]=work["eyes"]!.DeepClone();
        mode["keyframes"]=frames.DeepClone();thumbnailCache.Clear();return true;
    }
}
