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
    private static readonly string[] eyeNames=["自动","睁眼","半眯","闭眼","微笑","低落","用力","眩晕",
        "生气","疑惑","叉眼","装傻","含泪","豆豆眼","眨眼","爱心","星星","向上","向下","向左","向右"];

    private static BitmapSource DrawCat(CatPose pose,JsonElement form,RolePackage pack,int side)
    {
        var pixels=CatSurface.Draw(pose,form,side,1,false,pack,useTrack:false);
        var image=BitmapSource.Create(side,side,96,96,PixelFormats.Pbgra32,null,pixels,side*4);
        image.Freeze();return image;
    }

    private static BitmapSource EyeCloseup(CatPose pose,JsonElement look,RolePackage pack)
    {
        const int side=256;
        var centers=new List<(double X,double Y)>();
        var pixels=CatSurface.Draw(pose,look,side,1,pack:pack,useTrack:false,geometry:(index,m,_,_)=>{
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

        var transition=new ComboBox{ItemsSource=new[]{"自动过渡","瞬间切换","平滑过渡"},Width=107};
        top.Children.Add(Ui.Pair(heading,transition));
        var left=Small("左眼",()=>{});
        var right=Small("右眼",()=>{});
        var pair=new StackPanel{Orientation=Orientation.Horizontal,Children={left,right}};
        var note=Ui.Text("",11,true);
        top.Children.Add(Ui.Pair(pair,note));
        var tools=new WrapPanel();top.Children.Add(tools);
        Button remove=null!,inherit=null!;
        var cues=new WrapPanel();
        var points=new Expander{Header="帧内表情点",Margin=new Thickness(0,5,0,5)};
        list.Children.Add(points);
        var tiles=new Dictionary<string,Button>();
        var previews=new Dictionary<string,Image>();
        var sliders=new Dictionary<string,(Slider Slider,int Initial,TextBlock Text,string Label)>();
        string[] transitions=["auto","cut","smooth"];
        int frame=-1,point=0;
        string lastId="";
        bool syncing=false,writing=false;
        JsonObject Mode()=>player.ModeData;
        JsonArray Frames()=>player.Keys!;
        JsonObject Key(int n)=>Frames()[n]!.AsObject();
        JsonObject? Cue()=> (Key(frame)["eyeCues"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x=>ReadInt(x["at"],0)==point);
        JsonObject? BaseEyes()=>editor.Document["appearance"]?["eyes"] as JsonObject;
        bool Single()=>player.FrameEditing&&player.Scope.Selected.Count<2;
        JsonObject Effective(int n)=>AppearanceLayers.Eyes(BaseEyes(),
            player.Scope.Kind!=RangeKind.Whole?Mode()["eyes"] as JsonObject:null,
            player.FrameEditing?Key(n)["eyes"] as JsonObject:null,
            Single()&&point>0?Cue()?["eyes"] as JsonObject:null);
        void Commit()
        {
            player.RefreshEyes(AnimationPreviewPack(player.Id,Mode()));
            changed();
        }
        void Write(Action<JsonObject,JsonObject?> put,bool refresh=true)
        {
            if(syncing||writing||frame<0)return;
            if(player.Scope.Kind==RangeKind.Multiple&&player.Scope.Motions.Count==0){Notice.Toast("请先勾选动作");return;}
            player.SetPaused(true);
            writing=true;
            try
            {
                if(Single()&&point>0&&Cue() is {} cue)put(cue,Effective(frame));
                else foreach(var target in player.Targets())put(target,null);
                Commit();
            }
            catch(Exception e){System.Diagnostics.Trace.TraceError(e.ToString());Notice.Toast("无法更新表情，请检查当前动作");}
            finally{writing=false;}
            if(refresh)Refresh(true);
        }
        void Change(string field,JsonNode value,bool refresh=true)=>Write((holder,_)=>{
            AppearanceLayers.SetEye(AppearanceLayers.Ensure(holder,"eyes"),player.Scope.Left,player.Scope.Right,field,value);
            if(holder["defaultEyes"] is JsonObject original&&Difference(holder,"eyes")==null)holder["eyes"]=original.DeepClone();
        },refresh);
        void PickEye(int index,bool direct)
        {
            bool only=index==0?player.Scope.Left&&!player.Scope.Right:player.Scope.Right&&!player.Scope.Left;
            if(direct)
            {
                player.Scope.Left=index==0||only;player.Scope.Right=index==1||only;
            }
            else if(index==0){player.Scope.Left=!player.Scope.Left;if(!player.Scope.Left)player.Scope.Right=true;}
            else{player.Scope.Right=!player.Scope.Right;if(!player.Scope.Right)player.Scope.Left=true;}
            Refresh(true);
        }
        Button Small(string text,Action click)
        {
            var button=Ui.Light(text,click);button.Padding=new Thickness(7,4,7,4);button.Margin=new Thickness(2);
            button.Background=Ui.Brush("Sidebar");return button;
        }
        void ClipboardAction(bool paste)
        {
            if(frame<0)return;
            if(!paste)
            {
                eyeClipboard=Effective(frame);
                if(!player.Scope.Left||!player.Scope.Right)
                {
                    var side=player.Scope.Left?"left":"right";
                    eyeClipboard["single"]=side;
                }
                Notice.Toast("已复制表情");
            }
            else if(eyeClipboard is {} source)Write((holder,_)=>{
                var data=AppearanceLayers.Ensure(holder,"eyes");
                AppearanceLayers.ClearEye(data,player.Scope.Left,player.Scope.Right);
                foreach(var side in new[]{"left","right"})
                {
                    if(side=="left"?!player.Scope.Left:!player.Scope.Right)continue;
                    var from=source["single"]?.ToString()??side;
                    AppearanceLayers.SetEye(data,side=="left",side=="right","type",source[from]!);
                    if(source[from+"Values"] is JsonObject values)data[side+"Values"]=values.DeepClone();
                }
                if(player.Scope.Left&&player.Scope.Right&&source["transition"]!=null)data["transition"]=source["transition"]!.DeepClone();
            });
            else Notice.Toast("请先复制表情");
        }
        tools.Children.Add(Small("复制",()=>ClipboardAction(false)));
        tools.Children.Add(Small("粘贴",()=>ClipboardAction(true)));
        inherit=Small("恢复动作表情",()=>Write((holder,_)=>{
            if(Single()&&holder==Cue()&&player.Scope.Left&&player.Scope.Right){RemovePoint();return;}
            if(holder["eyes"] is not JsonObject current)return;
            AppearanceLayers.ClearEye(current,player.Scope.Left,player.Scope.Right);
            if(holder["defaultEyes"] is JsonObject original)
            {
                if(player.Scope.Left&&player.Scope.Right||current.Count==0){holder["eyes"]=original.DeepClone();return;}
                var fallback=AppearanceLayers.Eyes(original);
                var side=player.Scope.Left?"left":"right";
                current[side]=fallback[side]!.DeepClone();
                if(fallback[side+"Values"]!=null)current[side+"Values"]=fallback[side+"Values"]!.DeepClone();
                if(JsonNode.DeepEquals(AppearanceLayers.Eyes(current),fallback))holder["eyes"]=original.DeepClone();
            }
            else if(current.Count==0)holder.Remove("eyes");
        }));
        tools.Children.Add(inherit);
        tools.Children.Add(Ui.More(("清除本动作的单帧表情与表情点",()=>{
            if(frame<0||Notice.Show("清除本动作各帧的独立表情及表情点？","表情",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            player.SetPaused(true);
            foreach(var key in Frames().OfType<JsonObject>()){if(key["defaultEyes"] is {} preset)key["eyes"]=preset.DeepClone();else key.Remove("eyes");key.Remove("eyeCues");}
            point=0;Commit();Refresh(true);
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
                    array.Add(new JsonObject{["at"]=at,["eyes"]=new JsonObject()});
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
                var tile=Ui.PreviewTile(image,eyeNames[i],66,()=>Change("type",type));
                tiles[type]=tile;grid.Children.Add(tile);
            }
        }
        var extra=new StackPanel();
        void SliderRow(string key,string label,int min,int max,int initial)
        {
            var s=new Slider{Minimum=min,Maximum=max,Value=initial,Width=154,IsSnapToTickEnabled=true,TickFrequency=1};

            var text=Ui.Text(label+"  "+initial,12);sliders[key]=(s,initial,text,label);
            s.ValueChanged+=(_,_)=>{text.Text=label+"  "+s.Value;Change(key,(int)s.Value,false);};
            extra.Children.Add(Ui.Pair(text,Ui.ResetSlider(s,initial)));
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
                bool newClip=lastId!=player.Id;
                if(newClip){lastId=player.Id;frame=-1;}
                bool supported=player.Keys is JsonArray a&&a.Count==player.Time.Count&&player.Pose?.HasBody==true;
                heading.Text=player.Id+" · 第 "+(n+1)+" 帧";heading.ToolTip=player.Id;
                scroll.Visibility=supported?Visibility.Visible:Visibility.Collapsed;
                tools.IsEnabled=pair.IsEnabled=transition.IsEnabled=supported;
                if(!supported){frame=-1;player.HighlightEye(-1);note.Text="此帧无可编辑五官";return;}
                int active=Key(n)["eyeCues"] is JsonArray pts?
                    pts.OfType<JsonObject>().Select(x=>ReadInt(x["at"],0)).Where(at=>at>0&&at<100&&at*(long)player.Time.Length(n)<=player.Time.Age*100).DefaultIfEmpty().Max():0;
                int target=Single()?active:0;

                if(!force&&frame==n&&point==target)return;
                bool bulk=player.Scope.Kind==RangeKind.Multiple;
                bool empty=bulk&&player.Scope.Motions.Count==0;
                tools.IsEnabled=transition.IsEnabled=pair.IsEnabled=scroll.IsEnabled=!empty;
                note.Text=empty?"请勾选左侧动作":bulk?$"已选 {player.Scope.Motions.Count} 个动作":player.Scope.Kind==RangeKind.Whole?"全部动作":player.FrameEditing?$"第 {n+1} 帧":"当前动作";
                frame=n;point=target;
                inherit.Content=player.Scope.Kind switch
                {
                    RangeKind.Whole or RangeKind.Action or RangeKind.Multiple=>"恢复默认",
                    _=>point>0&&player.Scope.Left&&player.Scope.Right?"移除表情点":"恢复默认"
                };
                inherit.IsEnabled=point>0||player.Targets().Any(t=>t["eyes"]!=null&&!JsonNode.DeepEquals(t["eyes"],t["defaultEyes"]));
                points.Visibility=Single()?Visibility.Visible:Visibility.Collapsed;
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
                var settings=Effective(frame);
                foreach(var (b,enabled) in new[]{(left,player.Scope.Left),(right,player.Scope.Right)})
                {
                    b.Background=Ui.Brush(enabled?"Primary":"Control");
                    b.Foreground=Ui.Brush(enabled?"OnPrimary":"Muted");
                    System.Windows.Automation.AutomationProperties.SetName(b,b.Content+(enabled?"，已选":"，未选"));
                }
                transition.SelectedIndex=Math.Max(0,Array.IndexOf(transitions,settings["transition"]?.ToString()));
                IEnumerable<JsonObject> valuesByTarget=bulk&&!empty
                    ?player.Targets().Select(t=>AppearanceLayers.Eyes(BaseEyes(),t["eyes"] as JsonObject))
                    :player.FrameEditing&&player.Scope.Selected.Count>1?player.Scope.Selected.Select(Effective):new[]{settings};
                if(bulk)
                {
                    var transitionsInUse=valuesByTarget.Select(v=>v["transition"]?.ToString()??"auto").Distinct().ToArray();
                    transition.SelectedIndex=transitionsInUse.Length==1?Array.IndexOf(transitions,transitionsInUse[0]):-1;
                }
                var variants=valuesByTarget
                    .SelectMany(v=>new[]{"left","right"}.Where(s=>s=="left"?player.Scope.Left:player.Scope.Right)
                        .Select(s=>(Type:v[s]?.ToString()??"auto",Fields:v[s+"Values"] as JsonObject))).ToArray();
                var types=variants.Select(x=>x.Type).Distinct().ToArray();
                if(bulk&&types.Length>1)note.Text="多种表情";
                foreach(var tile in tiles)Ui.SelectTile(tile.Value,!empty&&(!bulk||types.Length==1)&&types.Contains(tile.Key));
                player.HighlightEye(player.Scope.Left&&player.Scope.Right?-1:player.Scope.Left?0:1);
                var style=player.LookAt(n).TryGetProperty("eyeStyle",out var st)?st.ToString():
                    player.LookAt(n).TryGetProperty("faceStyle",out st)?st.ToString():"";
                foreach(var (key,(s,initial,text,label)) in sliders)
                {
                    bool Supports(string type)
                    {
                    bool natural=type is "auto" or "normal" or "half" or "up" or "down" or "left" or "right" or "wink";
                    bool visible=key switch{
                        "open"=>natural,
                        "curve"=>type is "closed" or "smile" or "sad" or "wink" or "auto",
                        "pupil"=>natural&&style!="wolf",
                        "x" or "y"=>natural,
                        "shine"=>natural&&style is "nuomi" or "snow" or "wolf" or "coffee" or "firefly" or "yue",
                        "tears"=>type=="tears",_=>true};
                    return visible;
                    }
                    ((FrameworkElement)((FrameworkElement)((FrameworkElement)s.Parent).Parent).Parent).Visibility=types.Any(Supports)?Visibility.Visible:Visibility.Collapsed;
                    var values=variants.Select(x=>ReadInt(x.Fields?[key],initial)).Distinct().ToArray();
                    s.Value=values[0];text.Text=label+"  "+(values.Length>1?"不同":values[0].ToString());
                }
            }
            finally{syncing=false;}
        }
        left.Click+=(_,_)=>PickEye(0,false);right.Click+=(_,_)=>PickEye(1,false);
        player.ScopeChanged+=()=>Refresh(true);
        transition.SelectionChanged+=(_,_)=>{if(!syncing&&transition.SelectedIndex>=0)Change("transition",transitions[transition.SelectedIndex]);};
        player.PositionChanged+=()=>Refresh();
        root.IsVisibleChanged+=(_,_)=>{
            if(!root.IsVisible)
            {
                player.CopyPaste=null;player.EyePicked=null;player.HighlightEye(-1);
                return;
            }
            player.SetPaused(true);
            player.CopyPaste=ClipboardAction;
            player.EyePicked=index=>{if(frame>=0)PickEye(index,true);};
            if(player.Id=="")return;
            Refresh(true);
            var pack=player.Pack;
            var pose=pack.Modes.Values.OrderByDescending(m=>m.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
            if(pose==null)return;
            var face=JsonNode.Parse(player.LookAt(player.Index).GetRawText())!.AsObject();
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
