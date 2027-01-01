using CakePet.Core;
using CakePet.Windows.CursorRig;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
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

    private static BitmapSource EyeCloseup(CatPose pose,JsonElement look,RolePackage pack)
    {
        const int side=256;
        var centers=new List<(double X,double Y)>();
        var pixels=CatSurface.Draw(pose,look,side,1,pack:pack,geometry:(index,m,_,_)=>{
            if(index<0)centers.Add((m[4],m[5]));
        });
        var bitmap=BitmapSource.Create(side,side,96,96,PixelFormats.Pbgra32,null,pixels,side*4);
        bitmap.Freeze();
        if(centers.Count!=2)return bitmap;
        int width=Math.Clamp((int)Math.Abs(centers[1].X-centers[0].X)+52,82,side);
        int height=width*2/3;
        int x=Math.Clamp((int)centers.Average(v=>v.X)-width/2,0,side-width);
        int y=Math.Clamp((int)centers.Average(v=>v.Y)-height/2,0,side-height);
        var crop=new CroppedBitmap(bitmap,new Int32Rect(x,y,width,height));crop.Freeze();return crop;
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
        var chosen=new StackPanel{Orientation=Orientation.Horizontal};
        var rail=new ScrollViewer{Content=chosen,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        player.Filmstrip.Children.Add(rail);
        int anchor=0;
        var frameButtons=new List<Button>();
        var badges=new List<TextBlock>();
        var shots=new List<Image>();
        var selection=new WrapPanel();
        top.Children.Add(selection);
        var count=Ui.Text("",12,true);count.VerticalAlignment=VerticalAlignment.Center;
        Button inherit=null!;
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
            player.RefreshEyes(AnimationPreviewPack(player.Id,Mode()));
            changed();
            foreach(var shot in shots)shot.Source=null;
            DrawFrames();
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
                    if(!selected.Contains(frame))
                    {
                        frame=selected.Min();player.Seek(player.Time.At(frame));
                    }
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
        void ClipboardAction(bool paste)
        {
            if(frame<0)return;
            if(!paste){eyeClipboard=Effective(frame)?.DeepClone().AsObject()??new JsonObject();Notice.Toast("已复制表情");}
            else if(eyeClipboard!=null)Write((holder,_)=>holder["eyes"]=eyeClipboard.DeepClone());
            else Notice.Toast("请先复制表情");
        }
        tools.Children.Add(Small("复制",()=>ClipboardAction(false)));
        tools.Children.Add(Small("粘贴",()=>ClipboardAction(true)));
        inherit=Small("跟随动作",()=>Write((holder,_)=>{
            if(holder==Cue())RemovePoint();else holder.Remove("eyes");
        }));
        tools.Children.Add(inherit);
        tools.Children.Add(Ui.More(("清除本动作的单帧表情与表情点",()=>{
            if(frame<0||Notice.Show("清除本动作各帧的独立表情及表情点？","表情",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            player.SetPaused(true);
            foreach(var key in Frames().OfType<JsonObject>()){key.Remove("eyes");key.Remove("eyeCues");}
            point=0;Commit();Refresh(true);
        })));
        selection.Children.Add(count);
        selection.Children.Add(Small("全选",()=>{
            selected.UnionWith(Enumerable.Range(0,Frames().Count));Refresh(true);
        }));
        selection.Children.Add(Small("清空",()=>{selected.Clear();Refresh(true);}));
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
                var image=new Image{Height=42};previews[type]=image;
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
        SliderRow("tears","泪水",0,100,100);
        list.Children.Add(new Expander{Header="高级设置",Content=extra,Margin=new Thickness(0,10,0,5)});
        void DrawFrames()
        {
            if(!rail.IsVisible||player.Id==""||shots.Count!=player.Time.Count)return;
            int first=Math.Max(0,(int)(rail.HorizontalOffset/66)-1);
            int end=Math.Min(shots.Count,first+(int)Math.Ceiling(rail.ViewportWidth/66)+3);
            var pack=player.TrackSource;
            var look=JsonSerializer.SerializeToElement(editor.Document["appearance"]);
            for(int i=first;i<end;i++)
            {
                if(shots[i].Source!=null)continue;
                var pose=pack.CatAt(pack.Modes[player.Id].Frames[i]);
                if(pose!=null)shots[i].Source=DrawCat(pose.Timed(player.Id,player.Time.At(i)),look,player.Pack,108);
            }
        }
        rail.ScrollChanged+=(_,_)=>DrawFrames();
        rail.Loaded+=(_,_)=>DrawFrames();
        void BuildFrames()
        {
            frameButtons.Clear();badges.Clear();shots.Clear();chosen.Children.Clear();
            for(int i=0;i<Frames().Count;i++)
            {
                int k=i;
                var shot=new Image{Height=38};shots.Add(shot);
                var tile=Ui.PreviewTile(shot,(k+1).ToString(),60,()=>{
                    var mods=Keyboard.Modifiers;
                    bool shift=mods.HasFlag(ModifierKeys.Shift),ctrl=mods.HasFlag(ModifierKeys.Control);
                    if(shift||ctrl||scope.SelectedIndex==2)
                    {
                        if(scope.SelectedIndex!=2)
                        {
                            anchor=Math.Max(0,frame);selected.Clear();selected.Add(anchor);
                            scope.SelectedIndex=2;
                        }
                        if(shift)
                        {
                            if(!ctrl)selected.Clear();
                            selected.UnionWith(Enumerable.Range(Math.Min(anchor,k),Math.Abs(anchor-k)+1));
                        }
                        else {if(!selected.Add(k))selected.Remove(k);anchor=k;}
                    }
                    else anchor=k;
                    Go(scope.SelectedIndex==2&&selected.Count>0&&!selected.Contains(k)?selected.Min():k);
                });
                tile.ToolTip=$"第 {k+1} 帧 · {player.Time.Length(k)} ms · Ctrl 多选 / Shift 连选";
                var badge=Ui.Text("",10);badge.Foreground=Ui.Brush("Accent");badge.HorizontalAlignment=HorizontalAlignment.Right;
                badge.VerticalAlignment=VerticalAlignment.Top;
                var stack=(StackPanel)tile.Content;tile.Content=null;tile.Content=new Grid{Children={stack,badge}};
                badges.Add(badge);frameButtons.Add(tile);chosen.Children.Add(tile);
            }
            rail.Dispatcher.InvokeAsync(DrawFrames,System.Windows.Threading.DispatcherPriority.Loaded);
        }
        void Refresh(bool force=false)
        {
            if(writing||syncing||!root.IsVisible||player.Id=="")return;
            syncing=true;
            try
            {
                int n=player.Index;
                bool newClip=lastId!=player.Id;
                if(newClip)
                {
                    lastId=player.Id;selected.Clear();scope.SelectedIndex=0;frame=-1;anchor=0;
                }
                bool hasKeys=Mode()["keyframes"] is JsonArray a&&a.Count==player.Time.Count;
                bool supported=hasKeys&&player.Pose?.HasBody==true;
                if(force||frame!=n){heading.Text=player.Id+" · 第 "+(n+1)+" 帧";heading.ToolTip=player.Id;}
                scroll.Visibility=supported?Visibility.Visible:Visibility.Collapsed;
                tools.IsEnabled=pair.IsEnabled=transition.IsEnabled=scope.IsEnabled=supported;
                selection.Visibility=supported&&scope.SelectedIndex==2?Visibility.Visible:Visibility.Collapsed;
                player.Filmstrip.Visibility=hasKeys?Visibility.Visible:Visibility.Collapsed;
                if(hasKeys&&(newClip||frameButtons.Count!=Frames().Count))BuildFrames();
                if(!supported)
                {
                    frame=-1;player.HighlightEye(-1);note.Text="当前帧不支持表情编辑";
                    if(hasKeys)for(int i=0;i<frameButtons.Count;i++)Ui.SelectTile(frameButtons[i],i==n);
                    return;
                }
                int active=Key(n)["eyeCues"] is JsonArray pts?
                    pts.OfType<JsonObject>().Select(x=>ReadInt(x["at"],0)).Where(at=>at>0&&at<100&&at*(long)player.Time.Length(n)<=player.Time.Age*100).DefaultIfEmpty().Max():0;
                int target=scope.SelectedIndex==0?active:0;
                string origin=active>0?"表情点 "+active+"%":Key(n)["eyes"]!=null?"当前帧":Mode()["eyes"]!=null?"跟随动作":"原动画";
                note.Text="画面 · "+origin+(scope.SelectedIndex==1&&(active>0||Key(n)["eyes"]!=null)?"  当前帧优先":"");
                if(!force&&frame==n&&point==target)return;
                frame=n;point=target;
                selected.RemoveWhere(i=>i>=Frames().Count);
                count.Text=$"已选 {selected.Count} 帧";
                inherit.Content=scope.SelectedIndex==1?"恢复原动画":point>0?"移除表情点":"跟随动作";
                for(int i=0;i<frameButtons.Count;i++)
                {
                    var b=frameButtons[i];
                    Ui.SelectTile(b,scope.SelectedIndex==2?selected.Contains(i):i==n);
                    if(i==n)b.BorderBrush=Ui.Brush("Accent");
                    badges[i].Text=Key(i)["eyeCues"]!=null?"◆":Key(i)["eyes"]!=null?"●":"";
                }
                if(n*66<rail.HorizontalOffset||n*66+66>rail.HorizontalOffset+rail.ViewportWidth)
                    rail.ScrollToHorizontalOffset(Math.Max(0,n*66-rail.ViewportWidth/2));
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
                player.HighlightEye(independent?side.SelectedIndex:-1);
                bool natural=type is "auto" or "normal" or "half" or "up" or "down" or "left" or "right" or "wink";
                var style=(editor.Document["appearance"]?["eyeStyle"]??editor.Document["appearance"]?["faceStyle"])?.ToString();
                foreach(var (key,(s,initial)) in sliders)
                {
                    bool visible=key switch{
                        "open"=>natural,
                        "curve"=>type is "closed" or "smile" or "sad" or "wink" or "auto",
                        "pupil"=>natural&&style!="wolf",
                        "x" or "y"=>natural,
                        "shine"=>natural&&style is "nuomi" or "snow" or "wolf" or "coffee",
                        "tears"=>type=="tears",_=>true};
                    ((FrameworkElement)s.Parent).Visibility=visible?Visibility.Visible:Visibility.Collapsed;
                    s.Value=ReadInt(settings[key],initial);
                }
            }
            finally{syncing=false;}
        }
        scope.SelectionChanged+=(_,_)=>{
            if(syncing)return;
            if(scope.SelectedIndex!=2)selected.Clear();
            else if(frame>=0&&selected.Count==0)selected.Add(frame);
            anchor=Math.Max(0,frame);player.SetPaused(true);Refresh(true);
        };
        side.SelectionChanged+=(_,_)=>{if(!syncing){player.SetPaused(true);Refresh(true);}};
        split.Click+=(_,_)=>Change(split.IsChecked==true?"split":"right",null);
        transition.SelectionChanged+=(_,_)=>{if(!syncing&&transition.SelectedIndex>=0)Change("transition",transitions[transition.SelectedIndex]);};
        player.PositionChanged+=()=>Refresh();
        root.IsVisibleChanged+=(_,_)=>{
            if(!root.IsVisible)
            {
                player.CopyPaste=null;player.EyePicked=null;player.HighlightEye(-1);
                player.Filmstrip.Visibility=Visibility.Collapsed;return;
            }
            player.SetPaused(true);
            player.CopyPaste=ClipboardAction;
            player.EyePicked=index=>{
                if(frame<0)return;
                if(split.IsChecked!=true)Change("split",null);
                side.SelectedIndex=index;Refresh(true);
            };
            if(player.Id=="")return;
            foreach(var shot in shots)shot.Source=null;
            Refresh(true);DrawFrames();
            var pack=player.Pack;
            var pose=pack.Modes.Values.OrderByDescending(m=>m.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
            if(pose==null)return;
            var face=editor.Document["appearance"]?.DeepClone().AsObject()??new JsonObject();
            face["shades"]=false;face["visor"]=false;face.Remove("attachments");
            var form=JsonSerializer.SerializeToElement(face);
            foreach(var (type,image) in previews)
            {
                var spec=EyeExpression.Read(JsonSerializer.SerializeToElement(new {left=type}));
                image.Source=EyeCloseup(pose.WithEyes(spec),form,pack);
            }
        };
        return root;
    }
}
