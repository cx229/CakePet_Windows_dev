using CakePet.Core;
using CakePet.Windows.CursorRig;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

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

    // Keep the controls parented for the lifetime of the tab. Only values and
    // transient frame/point buttons change when the playhead moves.
    private FrameworkElement EyePanel(CatPlayer player,Action changed)
    {
        var root=new DockPanel{Margin=new Thickness(6)};
        var top=new StackPanel();
        DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var list=new StackPanel();
        var scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        root.Children.Add(scroll);
        var heading=Ui.CompactText("",13);
        var scope=new ComboBox{ItemsSource=new[]{"当前帧","整个动作","选中的帧"},SelectedIndex=0,Width=112};
        top.Children.Add(Ui.Pair(heading,scope));
        var split=Ui.Switch(false);
        var side=new ComboBox{ItemsSource=new[]{"左眼","右眼"},SelectedIndex=0,Width=72};
        var transition=new ComboBox{ItemsSource=new[]{"自动过渡","瞬间切换","平滑过渡"},Width=107};
        var pair=new StackPanel{Orientation=Orientation.Horizontal,Children={Ui.Text("分眼",12),split,side}};
        split.ToolTip="左右眼独立";split.Margin=new Thickness(6,0,6,0);
        top.Children.Add(Ui.Pair(pair,transition));
        var tools=new WrapPanel();top.Children.Add(tools);
        Button remove=null!;
        var selected=new HashSet<int>();
        var chosen=new WrapPanel();
        var selection=new ScrollViewer{MaxHeight=78,Content=chosen,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        top.Children.Add(selection);
        var note=Ui.Text("",12,true);top.Children.Add(note);
        var cues=new WrapPanel();
        var points=new Expander{Header="帧内表情点",Margin=new Thickness(0,5,0,5)};
        list.Children.Add(points);
        var tiles=new Dictionary<string,Button>();
        var previews=new Dictionary<string,Image>();
        var sliders=new Dictionary<string,(Slider Slider,int Initial)>();
        string[] transitions=["auto","cut","smooth"];
        int frame=-1,point=0;
        string lastId="";
        bool syncing=false,writing=false;
        JsonObject Mode()=>player.ModeData;
        JsonArray Frames()=>Mode()["keyframes"]!.AsArray();
        JsonObject Key(int n)=>Frames()[n]!.AsObject();
        JsonObject? Cue()=> (Key(frame)["eyeCues"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x=>ReadInt(x["at"],0)==point);
        JsonObject? Effective(int n)
        {
            if(scope.SelectedIndex==0&&point>0&&Cue()?["eyes"] is JsonObject data)return data;
            if(scope.SelectedIndex!=1&&Key(n)["eyes"] is JsonObject key)return key;
            return Mode()["eyes"] as JsonObject;
        }
        void Commit()
        {
            changed();
            player.RefreshEyes(AnimationPreviewPack(player.Id,Mode()));
        }
        void Write(Action<JsonObject,JsonObject?> put,bool refresh=true)
        {
            if(syncing||writing||frame<0)return;
            writing=true;
            try
            {
                player.SetPaused(true);
                if(scope.SelectedIndex==2)
                {
                    if(selected.Count==0){Notice.Toast("请先选择帧");return;}
                    foreach(int n in selected)put(Key(n),Effective(n));
                }
                else put(scope.SelectedIndex==1?Mode():Cue()??Key(frame),Effective(frame));
                Commit();
            }
            catch(Exception e){System.Diagnostics.Trace.TraceError(e.ToString());Notice.Toast("无法更新表情，请检查当前动作");}
            finally{writing=false;}
            if(refresh)Refresh(true);
        }
        void Change(string field,JsonNode? value,bool refresh=true)=>Write((holder,previous)=>{
            var data=previous?.DeepClone().AsObject()??new JsonObject();
            if(field=="right"&&value==null)data.Remove("right");
            else if(field=="split")data["right"]=data["left"]?.ToString()??"auto";
            else data[field]=value?.DeepClone();
            holder["eyes"]=data;
        },refresh);
        Button Small(string text,Action click)
        {
            var button=Ui.Light(text,click);button.Padding=new Thickness(7,4,7,4);button.Margin=new Thickness(2);
            button.Background=Ui.Brush("Sidebar");return button;
        }
        tools.Children.Add(Small("复制",()=>{eyeClipboard=Effective(frame)?.DeepClone().AsObject()??new JsonObject();Notice.Toast("已复制表情");}));
        tools.Children.Add(Small("粘贴",()=>{if(eyeClipboard!=null)Write((holder,_)=>holder["eyes"]=eyeClipboard.DeepClone());else Notice.Toast("请先复制表情");}));
        tools.Children.Add(Small("恢复继承",()=>Write((holder,_)=>{
            if(holder==Cue())RemovePoint();else holder.Remove("eyes");
        })));
        void RemovePoint()
        {
            if(point<1||Cue() is not {} cue)return;
            var key=Key(frame);var array=key["eyeCues"]!.AsArray();
            array.Remove(cue);if(array.Count==0)key.Remove("eyeCues");point=0;
        }
        void Go(int n,int percent=0)
        {
            player.Seek(player.Time.At(n,percent));
            Refresh(true);
        }
        var atBox=new TextBox{Text="50",Width=46,ToolTip="帧内位置（1～99%）"};
        var add=Small("添加表情点",()=>{
            if(!int.TryParse(atBox.Text,out int at)||at<1||at>99){Notice.Toast("请输入 1～99");return;}
            long offset=player.Time.At(frame,at)-player.Time.At(frame);
            if(offset*100<at*(long)player.Time.Length(frame))
            {Notice.Toast("该帧过短，请选择靠前的位置");return;}
            Write((_,previous)=>{
                var array=(Key(frame)["eyeCues"]??=new JsonArray()).AsArray();
                if(!array.Any(x=>ReadInt(x?["at"],0)==at))
                    array.Add(new JsonObject{["at"]=at,["eyes"]=previous?.DeepClone()??new JsonObject()});
            });
            Go(frame,at);
        });
        remove=Small("移除",()=>Write((_,_)=>RemovePoint()));
        points.Content=new StackPanel{Children={cues,new WrapPanel{Children={atBox,Ui.Text(" % ",12),add,remove}}}};
        foreach(var (title,start,end) in new[]{("基础",0,4),("情绪与趣味",4,17),("视线",17,21)})
        {
            var label=Ui.Text(title,12,true);label.Margin=new Thickness(3,9,0,4);list.Children.Add(label);
            var grid=new WrapPanel();list.Children.Add(grid);
            for(int i=start;i<end;i++)
            {
                string type=EyeExpression.Types[i];
                var image=new Image{Height=53};previews[type]=image;
                var tile=Ui.PreviewTile(image,eyeNames[i],66,()=>Change(split.IsChecked==true&&side.SelectedIndex==1?"right":"left",type));
                tiles[type]=tile;grid.Children.Add(tile);
            }
        }
        var extra=new StackPanel();
        void SliderRow(string key,string label,int min,int max,int initial)
        {
            var s=new Slider{Minimum=min,Maximum=max,Value=initial,Width=154,IsSnapToTickEnabled=true,TickFrequency=1};
            sliders[key]=(s,initial);
            var text=Ui.Text(label+"  "+initial,12);
            s.ValueChanged+=(_,_)=>{text.Text=label+"  "+s.Value;Change(key,(int)s.Value,false);};
            extra.Children.Add(Ui.Pair(text,s));
        }
        SliderRow("open","开合",0,100,100);SliderRow("width","宽度",60,125,100);SliderRow("height","高度",60,125,100);
        SliderRow("tilt","倾角",-24,24,0);SliderRow("curve","闭眼弧度",-6,6,0);SliderRow("pupil","瞳孔",20,140,100);
        SliderRow("x","瞳孔水平",-32,32,0);SliderRow("y","瞳孔垂直",-36,36,0);SliderRow("shine","高光",0,150,100);
        SliderRow("tears","含泪程度",0,100,100);
        list.Children.Add(new Expander{Header="高级设置",Content=extra,Margin=new Thickness(0,10,0,5)});
        void Refresh(bool force=false)
        {
            if(writing||syncing||!root.IsVisible||player.Id=="")return;
            syncing=true;
            try
            {
                int n=player.Index;
                if(lastId!=player.Id)
                {
                    lastId=player.Id;selected.Clear();scope.SelectedIndex=0;frame=-1;
                }
                bool supported=Mode()["keyframes"] is JsonArray a&&a.Count==player.Time.Count&&player.Pose?.HasBody==true;
                if(force||frame!=n){heading.Text=player.Id+" · 第 "+(n+1)+" 帧";heading.ToolTip=player.Id;}
                scroll.Visibility=supported?Visibility.Visible:Visibility.Collapsed;
                tools.IsEnabled=pair.IsEnabled=transition.IsEnabled=scope.IsEnabled=supported;
                selection.Visibility=supported&&scope.SelectedIndex==2?Visibility.Visible:Visibility.Collapsed;
                note.Text=!supported?"当前帧不支持表情编辑":scope.SelectedIndex==1?"单帧与帧内表情优先":"";
                note.Visibility=note.Text==""?Visibility.Collapsed:Visibility.Visible;
                if(!supported){frame=-1;return;}
                int active=scope.SelectedIndex==0&&Key(n)["eyeCues"] is JsonArray pts?
                    pts.OfType<JsonObject>().Select(x=>ReadInt(x["at"],0)).Where(at=>at>0&&at<100&&at*(long)player.Time.Length(n)<=player.Time.Age*100).DefaultIfEmpty().Max():0;
                if(!force&&frame==n&&point==active)return;
                frame=n;point=active;
                if(scope.SelectedIndex==2&&(force||chosen.Children.Count!=Frames().Count))
                {
                    selected.RemoveWhere(i=>i>=Frames().Count);
                    chosen.Children.Clear();
                    for(int i=0;i<Frames().Count;i++)
                    {
                        int k=i;
                        var check=new CheckBox{Content=(k+1).ToString(),IsChecked=selected.Contains(k),Margin=new Thickness(5),Foreground=Ui.Brush("Ink")};
                        check.Click+=(_,_)=>{if(check.IsChecked==true){selected.Add(k);Go(k);}else selected.Remove(k);};
                        chosen.Children.Add(check);
                    }
                }
                points.Visibility=scope.SelectedIndex==0?Visibility.Visible:Visibility.Collapsed;
                points.Header=point==0?"帧内表情点":"帧内表情点 · "+point+"%";
                remove.IsEnabled=point!=0;
                cues.Children.Clear();
                void Mark(int at)
                {
                    var b=Small(at==0?"起始":at+"%",()=>Go(frame,at));
                    if(at==point)b.Background=Ui.Brush("AccentSoft");
                    cues.Children.Add(b);
                }
                Mark(0);
                if(Key(n)["eyeCues"] is JsonArray array)
                    foreach(var at in array.OfType<JsonObject>().Select(x=>ReadInt(x["at"],0)).Where(x=>x>0&&x<100).Order())Mark(at);
                var settings=Effective(frame)??new JsonObject();
                bool independent=settings["right"]!=null;
                split.IsChecked=independent;side.Visibility=independent?Visibility.Visible:Visibility.Collapsed;
                if(!independent)side.SelectedIndex=0;
                transition.SelectedIndex=Math.Max(0,Array.IndexOf(transitions,settings["transition"]?.ToString()));
                var type=settings[side.SelectedIndex==1?"right":"left"]?.ToString()??"auto";
                foreach(var tile in tiles)Ui.SelectTile(tile.Value,tile.Key==type);
                foreach(var (key,(s,initial)) in sliders)s.Value=ReadInt(settings[key],initial);
            }
            finally{syncing=false;}
        }
        scope.SelectionChanged+=(_,_)=>{if(!syncing){player.SetPaused(true);Refresh(true);}};
        side.SelectionChanged+=(_,_)=>{if(!syncing){player.SetPaused(true);Refresh(true);}};
        split.Click+=(_,_)=>Change(split.IsChecked==true?"split":"right",null);
        transition.SelectionChanged+=(_,_)=>{if(!syncing&&transition.SelectedIndex>=0)Change("transition",transitions[transition.SelectedIndex]);};
        player.PositionChanged+=()=>Refresh();
        root.IsVisibleChanged+=(_,_)=>{
            if(!root.IsVisible||player.Id=="")return;
            Refresh(true);
            var pack=player.Pack;
            var pose=pack.Modes.Values.OrderByDescending(m=>m.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
            if(pose==null)return;
            var form=JsonSerializer.SerializeToElement(editor.Document["appearance"]);
            foreach(var (type,image) in previews)
            {
                var spec=EyeExpression.Read(JsonSerializer.SerializeToElement(new {left=type}));
                image.Source=DrawCat(pose.WithEyes(spec),form,pack,144);
            }
        };
        return root;
    }
}
