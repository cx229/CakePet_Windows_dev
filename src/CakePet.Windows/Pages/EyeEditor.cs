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
        var root=new DockPanel{Margin=new Thickness(3)};
        var top=new StackPanel();
        DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var list=new StackPanel();
        var scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        root.Children.Add(scroll);
        var pair=new ComboBox{ItemsSource=new[]{"左右眼相同","左右眼不同"},SelectedIndex=0,ToolTip="左右眼模式",MinWidth=112,FontSize=12,MinHeight=26,Padding=new Thickness(4,2,4,2)};
        var transition=new ComboBox{ItemsSource=new[]{"自动过渡","瞬间切换","平滑过渡"},Width=98,FontSize=12,MinHeight=26,Padding=new Thickness(4,2,4,2)};
        var note=Ui.Text("",11,true);
        top.Children.Add(note);
        Button remove=null!;
        var cues=new WrapPanel();
        var points=new Expander{Header="帧内表情点",FontSize=12,Margin=new Thickness(0,2,0,2)};
        list.Children.Add(points);
        var tiles=new Dictionary<string,Button>();
        var previews=new Dictionary<string,List<Image>>();
        string? previewKey=null;
        var sliders=new Dictionary<string,(Slider Slider,int Initial,TextBlock Text,string Label)>();
        string[] transitions=["auto","cut","smooth"];
        var shared=new StackPanel();
        var split=new Grid();
        var swaps=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center,Visibility=Visibility.Collapsed};
        var columns=new Dictionary<string,(Dictionary<string,Button> Tiles,StackPanel Advanced)>();
        var sharedRows=new Dictionary<string,Grid>();
        var rows=new List<(string Side,string Key,Slider Slider,TextBlock Text,StackPanel Row)>();
        bool separate=false;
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
        void Change(string field,JsonNode value,bool refresh=true,string? side=null)=>Write((holder,_)=>{
            AppearanceLayers.SetEye(AppearanceLayers.Ensure(holder,"eyes"),side!="right",side!="left",field,value);
            if(holder["defaultEyes"] is JsonObject original&&Difference(holder,"eyes")==null)holder["eyes"]=original.DeepClone();
        },refresh);
        Button ResetEye(string field,string label,string? side=null)
        {
            // A legacy left-only type also supplies the right type. Expand it
            // for comparison but retain its exact spelling after the last reset.
            static JsonNode? TypeOf(JsonObject? eyes,string which)=>
                eyes?[which]??(which=="right"&&eyes?["independent"]==null?eyes?["left"]:null);
            bool Restore(JsonObject holder,bool write)
            {
                var old=BeforeEdit(holder)?["eyes"] as JsonObject;
                var now=holder["eyes"] as JsonObject;
                bool differs=false;
                if(field=="transition")
                {
                    differs=DifferentField(now,old,field);
                    if(write&&differs)PutBack(now??=AppearanceLayers.Ensure(holder,"eyes"),old,field);
                }
                else foreach(string which in new[]{"left","right"})
                {
                    if(side!=null&&which!=side)continue;
                    string values=which+"Values";
                    bool type=field=="type";
                    if(type?JsonNode.DeepEquals(TypeOf(now,which),TypeOf(old,which)):
                        !DifferentField(now?[values] as JsonObject,old?[values] as JsonObject,field))continue;
                    differs=true;
                    if(!write)return true;
                    now??=AppearanceLayers.Ensure(holder,"eyes");
                    if(type)
                    {
                        if(now["right"]==null&&now["independent"]==null&&now["left"]!=null)
                            now["right"]=now["left"]!.DeepClone();
                        now["independent"]=true;
                        if(TypeOf(old,which) is {} value)now[which]=value.DeepClone();
                        else now.Remove(which);
                    }
                    else
                    {
                        var part=AppearanceLayers.Ensure(now,values);
                        PutBack(part,old?[values] as JsonObject,field);
                        if(part.Count==0&&old?[values]==null)now.Remove(values);
                    }
                }
                if(write&&differs&&now!=null&&JsonNode.DeepEquals(TypeOf(now,"left"),TypeOf(old,"left"))&&
                    JsonNode.DeepEquals(TypeOf(now,"right"),TypeOf(old,"right")))
                {
                    PutBack(now,old,"independent");PutBack(now,old,"right");
                    if(now.Count==0&&old==null)holder.Remove("eyes");
                }
                return differs;
            }
            bool Modified()=>frame>=0&&player.Scope.Expressions&&
                (Single()&&point>0?Cue() is {} c&&Restore(c,false):player.Targets().Any(t=>Restore(t,false)));
            return ItemReset(label,Modified,()=>Write((holder,_)=>Restore(holder,true)));
        }
        top.Children.Insert(0,Ui.Pair(pair,Beside(transition,ResetEye("transition","表情过渡"))));
        Button Small(string text,Action click)
        {
            var button=Ui.Light(text,click);button.Padding=new Thickness(7,4,7,4);button.Margin=new Thickness(2);
            button.Background=Ui.Brush("Sidebar");return button;
        }
        player.CanRestoreEyes=()=>frame>=0&&(point>0||player.Targets().Any(t=>Difference(t,"eyes")!=null));
        player.RestoreEyes=()=>Write((holder,_)=>{
            if(Single()&&holder==Cue()){RemovePoint();return;}
            if(holder["defaultEyes"] is JsonObject original)holder["eyes"]=original.DeepClone();
            else holder.Remove("eyes");
        });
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
        remove=Small("移除表情点",()=>Write((_,_)=>RemovePoint()));
        points.Content=new StackPanel{Children={cues,new WrapPanel{Children={atBox,Ui.Text(" % ",12),add,remove}}}};
        list.Children.Add(shared);list.Children.Add(split);
        void AddTiles(StackPanel parent,string? side,Dictionary<string,Button> buttons)
        {
            foreach(var (title,start,end) in new[]{("基础",0,4),("情绪与趣味",4,17),("视线",17,21)})
            {
                var label=Ui.Text(title,12,true);label.Margin=new Thickness(3,4,0,2);if(side==null&&start==0)parent.Children.Add(Ui.Pair(label,ResetEye("type","双眼表情")));
                else parent.Children.Add(label);
                var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=side==null?4:2};
                grid.SizeChanged+=(_,e)=>{
                    if(!e.WidthChanged||e.NewSize.Width<=0)return;
                    int count=Math.Clamp((int)(e.NewSize.Width/68),1,end-start);
                    if(grid.Columns!=count)grid.Columns=count;
                };
                parent.Children.Add(grid);
                for(int i=start;i<end;i++)
                {
                    string type=EyeExpression.Types[i];
                    var image=new Image{Height=32,IsHitTestVisible=false};
                    if(!previews.TryGetValue(type,out var targets))previews[type]=targets=new();
                    targets.Add(image);
                    string titleText=eyeNames[i];
                    var tile=Ui.PreviewTile(image,titleText,66,()=>Change("type",type,true,side));
                    tile.Width=double.NaN;tile.MinWidth=0;tile.HorizontalAlignment=HorizontalAlignment.Stretch;
                    tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    tile.Margin=new Thickness(1);tile.Padding=new Thickness(1,2,1,2);
                    ((StackPanel)tile.Content).Width=double.NaN;
                    if(side!=null)tile.ToolTip=(side=="left"?"左眼 · ":"右眼 · ")+titleText;
                    ChoiceMark(tile);
                    player.Preview(tile,tile.ToolTip?.ToString()??titleText,_=>{},pose=>{
                        var eyes=Effective(player.Index);
                        AppearanceLayers.SetEye(eyes,side!="right",side!="left","type",type);
                        return pose.WithEyes(EyeExpression.Read(AppearanceLayers.Freeze(eyes)));
                    });
                    buttons[type]=tile;grid.Children.Add(tile);
                }
            }
        }
        AddTiles(shared,null,tiles);
        foreach(string side in new[]{"left","right"})
        {
            string title=side=="left"?"左眼":"右眼";
            if(columns.Count==1){
                var line=new Border{Background=Ui.Brush("Line"),Width=1,Margin=new Thickness(5,4,5,4)};
                split.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
                Grid.SetColumn(line,1);split.Children.Add(line);
            }
            var column=new StackPanel{Margin=new Thickness(2,3,2,0)};
            Grid.SetColumn(column,split.ColumnDefinitions.Count);split.ColumnDefinitions.Add(new ColumnDefinition());split.Children.Add(column);
            column.Children.Add(new Border{Background=Ui.Brush("AccentSoft"),CornerRadius=new CornerRadius(8),
                Padding=new Thickness(4,1,4,1),Child=Beside(Ui.Text(title,12),ResetEye("type",title+"表情",side))});
            var buttons=new Dictionary<string,Button>();
            AddTiles(column,side,buttons);
            var advanced=new StackPanel();
            column.Children.Add(new Expander{Header="单眼微调",FontSize=12,Content=advanced,Margin=new Thickness(0,5,0,3)});
            columns[side]=(buttons,advanced);
        }
        JsonObject ResolveTarget(JsonObject owner)=>AppearanceLayers.Eyes(BaseEyes(),
            player.FrameEditing?Mode()["eyes"] as JsonObject:null,
            point>0?Key(frame)["eyes"] as JsonObject:null,owner["eyes"] as JsonObject);
        void Transfer(string? source)=>Write((owner,previous)=>{
            var original=previous??ResolveTarget(owner);
            if(!Different(original))return;
            var eyes=AppearanceLayers.Ensure(owner,"eyes");
            foreach(string side in new[]{"left","right"}){
                if(side==source)continue;
                string other=side=="left"?"right":"left";
                AppearanceLayers.SetEye(eyes,side=="left",side=="right","type",original[other]??"auto");
                foreach(var (key,control) in sliders){
                    if(original["leftValues"]?[key]==null&&original["rightValues"]?[key]==null)continue;
                    AppearanceLayers.SetEye(eyes,side=="left",side=="right",key,ReadInt(original[other+"Values"]?[key],control.Initial));
                }
            }
        });
        swaps.Children.Add(Small("左 → 右",()=>Transfer("left")));
        swaps.Children.Add(Small("交换双眼",()=>Transfer(null)));
        swaps.Children.Add(Small("右 → 左",()=>Transfer("right")));
        list.Children.Insert(list.Children.IndexOf(split),swaps);
        void LayoutEyes()
        {
            shared.Visibility=separate?Visibility.Collapsed:Visibility.Visible;
            swaps.Visibility=split.Visibility=separate?Visibility.Visible:Visibility.Collapsed;
        }
        var extra=new StackPanel();
        void SliderRow(string key,string label,int min,int max,int initial)
        {
            var s=new Slider{Minimum=min,Maximum=max,Value=initial,Width=154,IsSnapToTickEnabled=true,TickFrequency=1};

            var text=Ui.Text(label+"  "+initial,12);sliders[key]=(s,initial,text,label);
            s.ValueChanged+=(_,_)=>{text.Text=label+"  "+s.Value;Change(key,(int)s.Value,false);};
            sharedRows[key]=Ui.Pair(text,Beside(s,ResetEye(key,label)));
            sharedRows[key].MinHeight=27;
            extra.Children.Add(sharedRows[key]);
            foreach(var (side,column) in columns)
            {
                var slider=new Slider{Minimum=min,Maximum=max,Value=initial,IsSnapToTickEnabled=true,TickFrequency=1};
                var caption=Ui.Text(label,12);
                var row=new StackPanel{Margin=new Thickness(0,2,0,1),Children={Beside(caption,ResetEye(key,(side=="left"?"左眼":"右眼")+label,side)),slider}};
                column.Advanced.Children.Add(row);rows.Add((side,key,slider,caption,row));
                slider.ValueChanged+=(_,_)=>{if(!syncing){caption.Text=label+"  "+slider.Value;Change(key,(int)slider.Value,false,side);}};
            }
        }
        SliderRow("open","开合",0,100,100);SliderRow("width","宽度",60,125,100);SliderRow("height","高度",60,125,100);
        SliderRow("tilt","倾角",-24,24,0);SliderRow("curve","闭眼弧度",-6,6,0);SliderRow("pupil","瞳孔",20,140,100);
        SliderRow("x","瞳孔水平",-32,32,0);SliderRow("y","瞳孔垂直",-36,36,0);SliderRow("shine","高光",0,150,100);
        SliderRow("tears","含泪程度",0,100,100);
        var quick=new StackPanel();
        foreach(var key in new[]{"open","curve","tears"}){
            var row=sharedRows[key];extra.Children.Remove(row);quick.Children.Add(row);
        }
        shared.Children.Insert(0,quick);
        shared.Children.Add(new Expander{Header="眼型、瞳孔与高光",FontSize=12,Content=extra,Margin=new Thickness(0,5,0,3)});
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
                scroll.Visibility=supported?Visibility.Visible:Visibility.Collapsed;
                pair.IsEnabled=transition.IsEnabled=supported;
                if(!supported){frame=-1;player.HighlightEye(-1);note.Visibility=Visibility.Visible;note.Text="此帧无可编辑五官";return;}
                int active=Key(n)["eyeCues"] is JsonArray pts?
                    pts.OfType<JsonObject>().Select(x=>ReadInt(x["at"],0)).Where(at=>at>0&&at<100&&at*(long)player.Time.Length(n)<=player.Time.Age*100).DefaultIfEmpty().Max():0;
                int target=Single()?active:0;

                if(!force&&frame==n&&point==target)return;
                bool bulk=player.Scope.Kind==RangeKind.Multiple;
                bool empty=bulk&&player.Scope.Motions.Count==0;
                transition.IsEnabled=pair.IsEnabled=scroll.IsEnabled=!empty;
                note.Text=empty?"请勾选左侧动作":"";
                bool newTarget=newClip||frame!=n||point!=target;
                frame=n;point=target;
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
                transition.SelectedIndex=Math.Max(0,Array.IndexOf(transitions,settings["transition"]?.ToString()));
                IEnumerable<JsonObject> valuesByTarget=bulk&&!empty
                    ?player.Targets().Select(t=>AppearanceLayers.Eyes(BaseEyes(),t["eyes"] as JsonObject))
                    :player.FrameEditing&&player.Scope.Selected.Count>1?player.Scope.Selected.Select(Effective):new[]{settings};
                if(bulk)
                {
                    var transitionsInUse=valuesByTarget.Select(v=>v["transition"]?.ToString()??"auto").Distinct().ToArray();
                    transition.SelectedIndex=transitionsInUse.Length==1?Array.IndexOf(transitions,transitionsInUse[0]):-1;
                }
                var resolved=valuesByTarget.ToArray();
                if(newTarget||resolved.Any(Different))separate=resolved.Any(Different);
                pair.SelectedIndex=separate?1:0;LayoutEyes();
                foreach(var (side,column) in columns)
                {
                    var selected=resolved.Select(v=>v[side]?.ToString()??"auto").Distinct().ToArray();
                    foreach(var (id,tile) in column.Tiles)
                        Ui.SelectTile(tile,!empty&&selected.Length==1&&id==selected[0]);
                }
                var variants=resolved.SelectMany(v=>new[]{"left","right"}
                        .Select(s=>(Type:v[s]?.ToString()??"auto",Fields:v[s+"Values"] as JsonObject))).ToArray();
                var types=variants.Select(x=>x.Type).Distinct().ToArray();
                if(bulk&&!separate&&types.Length>1)note.Text="多种表情";
                note.Visibility=note.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
                foreach(var tile in tiles)Ui.SelectTile(tile.Value,!empty&&(!bulk||types.Length==1)&&types.Contains(tile.Key));
                player.HighlightEye(-1);
                var currentLook=player.LookAt(n);
                var style=currentLook.TryGetProperty("eyeStyle",out var st)?st.ToString():
                    currentLook.TryGetProperty("faceStyle",out st)?st.ToString():"";
                bool doubleRing=style==""&&currentLook.TryGetProperty("eyeFill",out var fill)&&fill.ToString()=="doubleRing";
                foreach(var (key,(s,initial,text,label)) in sliders)
                {
                    bool Supports(string type)
                    {
                    bool natural=type is "auto" or "normal" or "half" or "up" or "down" or "left" or "right" or "wink";
                    bool visible=key switch{
                        "open"=>natural,
                        "curve"=>type is "closed" or "smile" or "sad" or "wink" or "auto",
                        "pupil"=>natural&&style is not ("wolf" or "ring"),
                        "x" or "y"=>natural&&style!="ring",
                        "shine"=>natural&&(doubleRing||style is "nuomi" or "snow" or "wolf" or "coffee" or "firefly" or "yue" or "bicolor" or "song" or "ranger" or "crimson" or "marchStar" or "goldFlower" or "amber" or "stelle" or "caelus"),
                        "tears"=>type=="tears",_=>true};
                    return visible;
                    }
                    sharedRows[key].Visibility=types.Any(Supports)?Visibility.Visible:Visibility.Collapsed;
                    foreach(var row in rows.Where(row=>row.Key==key))
                    {
                        var numbers=resolved.Select(v=>ReadInt(v[row.Side+"Values"]?[key],initial)).Distinct().ToArray();
                        row.Row.Visibility=resolved.Any(v=>Supports(v[row.Side]?.ToString()??"auto"))?Visibility.Visible:Visibility.Collapsed;
                        row.Slider.Value=numbers[0];row.Text.Text=label+"  "+(numbers.Length==1?numbers[0].ToString():"不同");
                    }
                    var values=variants.Select(x=>ReadInt(x.Fields?[key],initial)).Distinct().ToArray();
                    s.Value=values[0];text.Text=label+"  "+(values.Length>1?"不同":values[0].ToString());
                }
            }
            finally{syncing=false;if(force||player.FrameEditing)refreshResets?.Invoke();}
        }
        bool Different(JsonObject look)=>!JsonNode.DeepEquals(look["left"],look["right"])||
            !JsonNode.DeepEquals(look["leftValues"],look["rightValues"]);
        pair.SelectionChanged+=(_,_)=>{
            if(syncing||frame<0)return;
            separate=pair.SelectedIndex==1;
            LayoutEyes();
            if(separate)return;
            if(!Different(Effective(frame))&&!player.Targets().Any(t=>Different(ResolveTarget(t))))return;
            var result=Notice.Show("选择“是”以左眼为准，选择“否”以右眼为准。每个选中动作或帧分别同步。","统一左右眼",MessageBoxButton.YesNoCancel);
            if(result==MessageBoxResult.Cancel){pair.SelectedIndex=1;return;}
            string source=result==MessageBoxResult.Yes?"left":"right";
            Write((owner,previous)=>{
                var current=previous??ResolveTarget(owner);
                if(!Different(current))return;
                var eyes=AppearanceLayers.Ensure(owner,"eyes");
                AppearanceLayers.SetEye(eyes,true,true,"type",current[source]!);
                foreach(var (key,control) in sliders)
                {
                    if(current["leftValues"]?[key]==null&&current["rightValues"]?[key]==null)continue;
                    AppearanceLayers.SetEye(eyes,true,true,key,ReadInt(current[source+"Values"]?[key],control.Initial));
                }
            });
        };
        player.ScopeChanged+=()=>Refresh(true);
        transition.SelectionChanged+=(_,_)=>{if(!syncing&&transition.SelectedIndex>=0)Change("transition",transitions[transition.SelectedIndex]);};
        player.PositionChanged+=()=>Refresh();
        root.IsVisibleChanged+=(_,_)=>{
            if(!root.IsVisible)
            {
                player.EyePicked=null;player.HighlightEye(-1);
                return;
            }
            player.SetPaused(true);
            player.EyePicked=index=>{
                if(frame<0)return;
                pair.SelectedIndex=1;
                var side=index==0?"left":"right";
                var options=columns[side].Tiles;
                var picked=options.GetValueOrDefault(Effective(frame)[side]?.ToString()??"auto")??options.Values.First();
                picked.BringIntoView();
                player.HighlightEye(index);
            };
            if(player.Id=="")return;
            Refresh(true);
            var pack=player.Pack;
            var pose=pack.Modes.Values.OrderByDescending(m=>m.Id=="静坐").SelectMany(m=>m.Frames).Select(pack.CatAt).FirstOrDefault(x=>x?.HasBody==true);
            if(pose==null)return;
            var face=JsonNode.Parse(player.LookAt(player.Index).GetRawText())!.AsObject();
            face["shades"]=false;face["visor"]=false;face.Remove("attachments");
            var form=JsonSerializer.SerializeToElement(face);
            string signature=form.GetRawText();
            if(signature==previewKey)return;
            previewKey=signature;
            foreach(var (type,images) in previews)
            {
                var spec=EyeExpression.Read(JsonSerializer.SerializeToElement(new {left=type}));
                var preview=EyeCloseup(pose.WithEyes(spec),form,pack);
                foreach(var image in images)image.Source=preview;
            }
        };
        return root;
    }
}
