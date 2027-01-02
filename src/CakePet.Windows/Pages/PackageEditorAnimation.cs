using System.Globalization;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using CakePet.Core;
using Frame=CakePet.Core.Frame;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    // Parse only the chain being previewed, never the entire material pack.
    private RolePackage AnimationPreviewPack(string id,JsonObject mode)
    {
        var modes=new JsonObject();var seen=new HashSet<string>();string? next=id;
        while(!string.IsNullOrEmpty(next)&&seen.Add(next))
        {
            var m=next==id?mode:editor.Modes[next] as JsonObject;if(m==null)break;
            modes[next]=m.DeepClone();if(PlaybackKind(m)=="infinite")break;next=m["nextMode"]?.ToString();
        }
        var doc=new JsonObject{["id"]="preview",["anchorRes"]=editor.Document["anchorRes"]?.DeepClone()??JsonValue.Create(128),["decodeTarget"]=Math.Max(512,ReadInt(editor.Document["decodeTarget"],256)),["modes"]=modes,["functions"]=new JsonObject()};
        doc["appearance"]=editor.Document["appearance"]?.DeepClone();
        doc["wardrobe"]=editor.Document["wardrobe"]?.DeepClone();
        if(id=="外出"&&mode["frames"]!=null&&!modes.ContainsKey("静坐")&&editor.Modes["静坐"] is JsonObject idle)
            modes["静坐"]=idle.DeepClone();
        foreach(var extras in new[]{doc["appearance"]?["attachments"],doc["wardrobe"]}.OfType<JsonArray>())
            foreach(var item in extras.OfType<JsonObject>())
                if(item["clip"]?.ToString() is string clip && !modes.ContainsKey(clip) && editor.Modes[clip] is JsonObject child)
                    modes[clip]=child.DeepClone();
        return RolePackage.FromDraft(editor.Root,doc.ToJsonString(),File.Exists);
    }
    private AnimationPreviewPanel AnimationLivePreview(string id,Func<JsonObject> mode,Action<string> open)=>new(this,id,mode,open);
    private sealed class AnimationPreviewPanel:StackPanel
    {
        private readonly PackageEditorPage owner;private readonly string id;private readonly Func<JsonObject> read;private readonly Action<string> open;
        private readonly Canvas viewport=new(){Width=420,Height=210,ClipToBounds=true};
        private readonly Rectangle canvasGuide=new(){Stroke=Brushes.Gray,StrokeThickness=2,StrokeDashArray=new DoubleCollection{4,3}};
        private readonly Rectangle pictureGuide=new(){Stroke=Brushes.CornflowerBlue,StrokeThickness=1.3};
        private readonly Image image=new(){Stretch=Stretch.Fill};
        private readonly Line h=new(){Stroke=Brushes.IndianRed,StrokeThickness=1.8},v=new(){Stroke=Brushes.IndianRed,StrokeThickness=1.8};
        private readonly TextBlock coordinates=Ui.Text("",10,true),info=Ui.Text("",11,true),state=Ui.Text("",11,true);
        private readonly WrapPanel links=new(){VerticalAlignment=VerticalAlignment.Center};
        private readonly ProgressBar primary=new(){Minimum=0,Maximum=1,Height=5,Margin=new Thickness(0,4,0,2)},secondary=new(){Minimum=0,Maximum=1,Height=3,Foreground=Brushes.Goldenrod};
        private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(50)};
        private readonly Dictionary<string,Button> chainButtons=new();
        private readonly Dictionary<string,(int Width,int Height)> sourceSizes=new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Frame,FrameGeometry> geometryCache=new();
        private Window? previewWindow;
        private CatTransition track=new();
        private CatPose? shown;
        private AnimationCursor? cursor;private RolePackage? pack;private WpfImageCache? cache;private Frame? displayed;
        private double dx,dy;private long last;private int refX,refY;private bool reference,completedCycle,started;private string? highlighted;
        public AnimationPreviewPanel(PackageEditorPage owner,string id,Func<JsonObject> read,Action<string> open)
        {
            this.owner=owner;this.id=id;this.read=read;this.open=open;
            viewport.Background=Ui.Brush("Canvas");viewport.Children.Add(canvasGuide);viewport.Children.Add(image);viewport.Children.Add(pictureGuide);viewport.Children.Add(h);viewport.Children.Add(v);
            var art=new StackPanel();art.Children.Add(new Viewbox{Child=viewport,Stretch=Stretch.Uniform,MaxHeight=230});art.Children.Add(Ui.Text("灰色虚线：比例参考　蓝框：图片　红色：锚点",10,true));art.Children.Add(coordinates);
            var header=new DockPanel();var replay=Ui.Light("↻",Replay);replay.ToolTip="重新播放";DockPanel.SetDock(replay,Dock.Right);header.Children.Add(replay);DockPanel.SetDock(state,Dock.Right);header.Children.Add(state);header.Children.Add(links);art.Children.Add(header);art.Children.Add(info);art.Children.Add(primary);art.Children.Add(secondary);
            var card=Ui.Card(art);card.Padding=new Thickness(8);Children.Add(card);
            timer.Tick+=(_,_)=>Tick();
            Loaded+=(_,_)=>{previewWindow=Window.GetWindow(this);if(previewWindow!=null)previewWindow.StateChanged+=WindowStateChanged;if(!started){started=true;Replay();}else Resume();};
            Unloaded+=(_,_)=>{timer.Stop();if(previewWindow!=null)previewWindow.StateChanged-=WindowStateChanged;previewWindow=null;};
            IsVisibleChanged+=(_,_)=>Resume();IsEnabledChanged+=(_,_)=>Resume();
        }
        public void Reload(){timer.Stop();cache?.Clear();cache=null;pack=null;geometryCache.Clear();Replay();}
        private void WindowStateChanged(object? sender,EventArgs e)=>Resume();
        private void Resume(){if(!IsLoaded||!IsVisible||!IsEnabled||previewWindow?.WindowState==WindowState.Minimized||cursor==null||cursor.Ended)timer.Stop();else{last=Environment.TickCount64;timer.Start();}}
        private void Replay()
        {
            timer.Stop();try
            {
                if(pack==null){pack=owner.AnimationPreviewPack(id,read());cache??=new WpfImageCache(pack);DrawChain();}
                var isStride = read()["motion"]!=null;
                track=new();shown=null;
                timer.Interval=TimeSpan.FromMilliseconds(isStride||read()["type"]?.ToString()=="skeletal" ? 16 : 50);
                cursor=new AnimationCursor(pack,id,new Random());dx=cursor.Current.InstantMove?cursor.Current.Dx:0;dy=cursor.Current.InstantMove?cursor.Current.Dy:0;reference=false;displayed=null;completedCycle=false;
                var oldMode=cursor.Mode.Id;
                cursor.MotionAdvanced+=(f,t)=>{dx+=f.Dx*t;dy+=f.Dy*t;};
                cursor.FrameEntered+=f=>{if(f.InstantMove){dx+=f.Dx;dy+=f.Dy;}if(oldMode==cursor.Mode.Id&&cursor.FrameIndex==0)completedCycle=true;else if(oldMode!=cursor.Mode.Id)completedCycle=false;oldMode=cursor.Mode.Id;};
                Render();Resume();
            }
            catch(Exception){cursor=null;image.Source=null;state.Text="无法播放";info.Text="当前动画没有可播放的图片";primary.Value=secondary.Value=0;}
        }
        private void DrawChain()
        {
            links.Children.Clear();chainButtons.Clear();var names=owner.ModeChainNames(id,new JsonObject{[id]=read().DeepClone()});
            for(int i=0;i<names.Length;i++){var name=names[i];if(i>0)links.Children.Add(Ui.Text(" > ",11,true));if(name is "◎" or "∞"||!owner.editor.Modes.ContainsKey(name)){links.Children.Add(Ui.Text(name,11,true));continue;}var button=Ui.Light(name,()=>{if(name!=id)open(name);});button.FontSize=11;button.MinWidth=0;button.Padding=new Thickness(3,1,3,1);button.Margin=new Thickness(0);links.Children.Add(button);chainButtons[name]=button;}
            highlighted=null;
        }
        private void Tick()
        {
            if(cursor==null){timer.Stop();return;}
            try{var now=Environment.TickCount64;cursor.Advance(Math.Clamp(now-last,0,150));last=now;Render();if(cursor.Ended)timer.Stop();}
            catch(Exception){timer.Stop();state.Text="无法播放";}
        }
        // Android preview uses a pack-wide sourceRes ratio, not "fit each
        // image to its own longest edge". Metadata stays cached across replay.
        private FrameGeometry Geometry(Frame frame)
        {
            if(geometryCache.TryGetValue(frame,out var result))return result;
            if(SkeletalRigAsset.IsAsset(owner.editor.ResourcePath(frame.Resource)))return geometryCache[frame]=cache!.Geometry(frame);
            if(!sourceSizes.TryGetValue(frame.Resource,out var size))
            {
                using var input=File.OpenRead(owner.editor.ResourcePath(frame.Resource));var bitmap=BitmapDecoder.Create(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.OnDemand).Frames[0];
                size=(bitmap.PixelWidth,bitmap.PixelHeight);sourceSizes[frame.Resource]=size;
            }
            var ratio=(double)pack!.AnchorRes/Math.Max(1,ReadInt(owner.editor.Document["sourceRes"],1000));
            int Scale(int n)=>(int)Math.Floor(n*ratio+.5);
            var w=Math.Max(1,Scale(size.Width));var h=Math.Max(1,Scale(size.Height));if(frame.Transform is "rotate90" or "rotate270")(w,h)=(h,w);
            return geometryCache[frame]=new FrameGeometry(0,0,w,h,frame.AnchorX<0?w/2:Scale(frame.AnchorX),h-Scale(frame.AnchorY??0));
        }
        private void Render()
        {
            if(cursor==null||cache==null||pack==null)return;
            var frame=cursor.Current;var geometry=Geometry(frame);if(!reference){refX=geometry.AnchorX;refY=geometry.AnchorY;reference=true;}
            const double side=155;var scale=side/pack.AnchorRes;var left=(420-side)/2+dx*scale;var top=(210-side)/2+dy*scale;
            var px=(refX-geometry.AnchorX)*scale;var py=(refY-geometry.AnchorY)*scale;
            var sample=track.Sample(pack,cursor,Environment.TickCount64);
            if(displayed!=frame||sample!=shown){shown=sample;image.Source=cache.Get(frame,sample);image.Width=pictureGuide.Width=geometry.Width*scale;image.Height=pictureGuide.Height=geometry.Height*scale;displayed=frame;}
            canvasGuide.Width=canvasGuide.Height=side;Canvas.SetLeft(canvasGuide,left);Canvas.SetTop(canvasGuide,top);
            Canvas.SetLeft(image,left+px);Canvas.SetTop(image,top+py);
            Canvas.SetLeft(pictureGuide,left+px);Canvas.SetTop(pictureGuide,top+py);
            var x=left+refX*scale;var y=top+refY*scale;h.X1=x-8;h.X2=x+8;h.Y1=h.Y2=y;v.X1=v.X2=x;v.Y1=y-8;v.Y2=y+8;
            coordinates.Text="锚点：("+geometry.AnchorX+", "+geometry.AnchorY+")　位移：("+dx.ToString("0.##")+", "+dy.ToString("0.##")+")";
            var current=cursor.Mode.Id;if(highlighted!=current){foreach(var pair in chainButtons)pair.Value.Background=Ui.Brush(pair.Key==current?"AccentSoft":"Surface");highlighted=current;}
            var loop=cursor.Mode.Loop switch{LoopKind.Infinite=>"无限循环",LoopKind.Timed=>"定时循环",_=>"播放一次"};
            if(cursor.Mode.Duration is Interval range&&cursor.Mode.Loop==LoopKind.Timed)loop+="（"+range.Min+"–"+range.Max+"ms）";
            state.Text=cursor.Ended?"● 已结束":"● 播放中";info.Text=current+" · 第"+(cursor.FrameIndex+1)+"/"+cursor.Mode.Frames.Count+"帧 · "+loop;
            primary.Value=cursor.Ended?1:cursor.TargetDuration is long target?Math.Clamp((double)cursor.ModeElapsed/Math.Max(1,target),0,1):completedCycle?1:.5;
            secondary.Value=(cursor.FrameIndex+1d)/cursor.Mode.Frames.Count;
        }
    }
    private Image AnimationThumbnail(JsonObject frame,int size)
    {
        var res=frame["res"]?.ToString()??"";var image=Thumbnail(editor,res,size,frame["pose"]?.ToString());var transform=frame["transform"]?.ToString();
        if(image.Source is BitmapSource source&&transform is not null and not "none")
        {
            var key="frame|"+editor.ResourcePath(res)+"|"+transform+"|"+FileStamp(res);
            if(!thumbnailCache.TryGetValue(key,out var bitmap))
            {
                Transform? t=transform switch{"flipX"=>new ScaleTransform(-1,1),"flipY"=>new ScaleTransform(1,-1),"rotate90"=>new RotateTransform(90),"rotate180"=>new RotateTransform(180),"rotate270"=>new RotateTransform(270),_=>null};
                if(t!=null){var changed=new TransformedBitmap(source,t);changed.Freeze();bitmap=changed;if(thumbnailCache.Count>=512)thumbnailCache.Clear();thumbnailCache[key]=bitmap;}
            }
            if(bitmap!=null)image.Source=bitmap;
        }
        return image;
    }
    private long FileStamp(string res){try{return File.GetLastWriteTimeUtc(editor.ResourcePath(res)).Ticks;}catch{return 0;}}
    private int AnimationFrameDelay(string res)
    {
        try{var path=editor.ResourcePath(res);var metadata=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!,"frames.json");if(File.Exists(metadata)&&JsonNode.Parse(File.ReadAllText(metadata))?["frames"] is JsonArray frames)foreach(var entry in frames.OfType<JsonObject>())if(entry["file"]?.ToString()==System.IO.Path.GetFileName(path))return Math.Max(20,ReadInt(entry["delay"],120));}catch{}
        return 120;
    }
    private JsonObject NewAnimationFrame(string res)=>new(){["res"]=res,["delay"]=AnimationFrameDelay(res)};
    private static string AnimationTransformLabel(string? transform)=>transform switch{"flipX"=>"左右镜像","flipY"=>"上下镜像","rotate90"=>"顺时针旋转 90°","rotate180"=>"旋转 180°","rotate270"=>"顺时针旋转 270°",_=>"关闭"};
    private static string AnimationFrameNote(JsonObject f)
    {
        var (lo,hi)=FrameDelay(f);var delay=lo==hi?lo+"ms":lo+"–"+hi+"ms";var transform=AnimationTransformLabel(f["transform"]?.ToString());if(transform!="关闭")delay+=" · "+transform;
        foreach(var (x,y,label) in new[]{("anchorX","anchorY","锚点"),("dx","dy","位移")})if(f[x]!=null||f[y]!=null)delay+=" · "+label+"("+(f[x]?.ToString()??"-")+","+(f[y]?.ToString()??"-")+")";
        return delay;
    }
    // Data items, not preconstructed UI elements. WPF realizes only visible rows.
    private sealed record AnimationFrameRow(JsonObject Frame,int Index);
    private sealed class FrameRowConverter(Func<AnimationFrameRow,FrameworkElement> create):IValueConverter
    {
        public object Convert(object value,Type targetType,object parameter,CultureInfo culture)=>value is AnimationFrameRow row?create(row):DependencyProperty.UnsetValue;
        public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>Binding.DoNothing;
    }
    private void EditSkeletalAnimation(string id)
    {
        var original=editor.Mode(id).DeepClone().AsObject();
        var rig=original["rig"]?.ToString();
        if(string.IsNullOrWhiteSpace(rig)||!File.Exists(editor.ResourcePath(rig)))
        {
            var picker=new OpenFileDialog{Title="选择骨骼模型",Filter="CakePet 骨骼模型 (*.cp3d.json)|*.cp3d.json"};
            if(picker.ShowDialog()!=true)return;
            rig=editor.CopySkeletalFile(picker.FileName);
        }
        var sourcePath=editor.ResourcePath(rig);
        var tempRel="skeletal/.editor-"+Guid.NewGuid().ToString("N")+SkeletalRigAsset.Extension;
        var tempPath=editor.ResourcePath(tempRel);Directory.CreateDirectory(System.IO.Path.GetDirectoryName(tempPath)!);
        var rigDoc=JsonNode.Parse(SkeletalRigAsset.Model(sourcePath).GetRawText())!.AsObject();File.WriteAllText(tempPath,rigDoc.ToJsonString());
        bool planar=rigDoc["renderer"]?.ToString() is "baisu/1" or "baisu/2";bool jointChanged=false;
        var poses=rigDoc["poses"]!.AsObject();var poseNames=poses.Select(x=>x.Key).ToArray();
        var keys=original["keyframes"]?.DeepClone() as JsonArray??new JsonArray(new JsonObject{["pose"]=poseNames.FirstOrDefault()??"idle",["delay"]=120});
        var draft=(JsonObject)original.DeepClone();draft["type"]="skeletal";draft["rig"]=tempRel;draft["keyframes"]=keys.DeepClone();draft.Remove("frames");
        var dialog=EditorDialog("骨骼动画编辑器 · "+id,980,720);
        var root=new Grid{Margin=new Thickness(14)};root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.2,GridUnitType.Star)});root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});dialog.Content=root;
        var preview=AnimationLivePreview(id,()=>draft,_=>{});preview.Margin=new Thickness(0,0,12,0);
        var left=new ContentControl{Content=preview,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
        root.Children.Add(left);
        var side=new StackPanel();
        var sections=new TabControl{Background=Ui.Brush("Sidebar"),BorderBrush=Ui.Brush("Line")};
        Grid.SetColumn(sections,1);root.Children.Add(sections);
        sections.Items.Add(new TabItem{Header="姿态",Content=new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}});
        side.Children.Add(Ui.Caption("骨骼动画", "在这里编辑骨骼姿态、动画关键姿态与播放顺序。"));
        var poseBox=new ComboBox{ItemsSource=poseNames,MinWidth=160,SelectedIndex=Array.IndexOf(poseNames,"idle") is var pi&&pi>=0?pi:0};
        var keyIndex=new ComboBox{MinWidth=100};
        var jointBox=new ComboBox{MinWidth=160};
        var xBox=new TextBox{Width=70};var yBox=new TextBox{Width=70};var zBox=new TextBox{Width=70};
        var keysPanel=new StackPanel();
        var status=Ui.Text("",11,true);
        var comics=new TabItem{Header="漫画特效",Content=ComicControls(draft,preview.Reload)};
        TabItem eyes=null!;
        var rigLabel=Ui.Text(rig,11,true);side.Children.Add(Ui.Pair(Ui.Caption("骨骼模型"),Ui.Light("更换模型",()=>{
            var picker=new OpenFileDialog{Title="选择骨骼模型",Filter="CakePet 骨骼模型 (*.cp3d.json)|*.cp3d.json"};
            if(picker.ShowDialog()!=true)return;try{rig=editor.CopySkeletalFile(picker.FileName);sourcePath=editor.ResourcePath(rig);rigDoc=JsonNode.Parse(SkeletalRigAsset.Model(sourcePath).GetRawText())!.AsObject();planar=rigDoc["renderer"]?.ToString() is "baisu/1" or "baisu/2";jointChanged=false;poses=rigDoc["poses"]!.AsObject();poseNames=poses.Select(x=>x.Key).ToArray();poseBox.ItemsSource=poseNames;poseBox.SelectedIndex=Array.IndexOf(poseNames,"idle") is var i&&i>=0?i:0;rigLabel.Text=rig;WriteTemp();RefreshKeyframes();}catch(Exception ex){Notice.Show(ex.Message,"导入骨骼模型");}
        })));
        side.Children.Add(rigLabel);
        void WriteTemp(){File.WriteAllText(tempPath,rigDoc.ToJsonString(new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));SkeletalRigRenderer.Invalidate(tempPath);preview.Reload();}
        void RefreshKeyframes()
        {
            comics.IsEnabled=eyes.IsEnabled=keys.Count>0&&rigDoc["renderer"]?.ToString()==CatPose.Renderer;
            int previous=keyIndex.SelectedIndex;keyIndex.ItemsSource=null;keyIndex.ItemsSource=Enumerable.Range(1,keys.Count).Select(n=>"关键姿态 "+n).ToArray();
            if(keys.Count>0)keyIndex.SelectedIndex=Math.Clamp(previous,0,keys.Count-1);
            keysPanel.Children.Clear();for(int i=0;i<keys.Count;i++){var ix=i;var k=(JsonObject)keys[i]!;keysPanel.Children.Add(Ui.Pair(Ui.Text((i+1)+". "+(k["pose"]?.ToString()??"idle")+" · "+(k["delay"]?.ToString()??"120")+" ms",12),Ui.Light("移除",()=>{keys.RemoveAt(ix);RefreshKeyframes();WriteTemp();})));}
            draft["keyframes"]=keys.DeepClone();
        }
        void LoadJoint()
        {
            if(poseBox.SelectedItem is not string pose||jointBox.SelectedItem is not string joint)return;
            var baseJoints=rigDoc["joints"]!.AsObject();var point=(poses[pose]?["joints"] as JsonObject)?[joint] as JsonArray??baseJoints[joint] as JsonArray;
            if(point==null)return;xBox.Text=point[0]?.ToString()??"0";yBox.Text=point[1]?.ToString()??"0";zBox.Text=point[2]?.ToString()??"0";
        }
        void SelectPose()
        {
            bool scene=poseBox.SelectedItem is string id&&poses[id]?["scene"]?.ToString()=="true";
            jointBox.ItemsSource=scene?Array.Empty<string>():rigDoc["joints"]!.AsObject().Select(j=>j.Key).ToArray();
            jointBox.IsEnabled=xBox.IsEnabled=yBox.IsEnabled=zBox.IsEnabled=!scene;
            if(scene){xBox.Text=yBox.Text=zBox.Text="";status.Text="独立特效，无角色关节。";return;}
            status.Text="";
            if(jointBox.Items.Count>0)jointBox.SelectedIndex=0;
            LoadJoint();
        }
        poseBox.SelectionChanged+=(_,_)=>SelectPose();
        jointBox.SelectionChanged+=(_,_)=>LoadJoint();
        keyIndex.SelectionChanged+=(_,_)=>{if(keyIndex.SelectedIndex>=0&&keyIndex.SelectedIndex<keys.Count){var pose=keys[keyIndex.SelectedIndex]?["pose"]?.ToString();if(pose!=null)poseBox.SelectedItem=pose;}};
        SelectPose();
        side.Children.Add(Ui.Pair(Ui.Caption("姿态"),poseBox));
        side.Children.Add(Ui.Pair(Ui.Caption("关键姿态"),keyIndex));
        var player=new CatPlayer(()=>editor.Document["appearance"] as JsonObject??new JsonObject(),true){Margin=new Thickness(0,0,12,0)};
        player.FrameForm=i=>player.ScopedForm(editor.Document["appearance"] as JsonObject??new JsonObject(),editor.Document["wardrobe"] as JsonArray,i,true);
        Timeline(player,false);
        eyes=new TabItem{Header="表情",Content=EyePanel(player,()=>{
            keys=draft["keyframes"]!.DeepClone().AsArray();
            thumbnailCache.Clear();
        })};
        sections.Items.Add(eyes);sections.Items.Add(comics);
        sections.SelectionChanged+=(_,e)=>{
            if(e.Source!=sections)return;
            if(sections.SelectedItem==eyes)
            {
                try
                {
                    draft["keyframes"]=keys.DeepClone();
                    var pack=AnimationPreviewPack(id,draft);
                    player.SetPaused(true);player.LoadClip(pack,id,draft);
                    player.Seek(player.Time.At(Math.Clamp(keyIndex.SelectedIndex,0,player.Time.Count-1)));
                    left.Content=player;
                }
                catch(Exception ex){System.Diagnostics.Trace.TraceError(ex.ToString());sections.SelectedIndex=0;Notice.Toast("当前动作无法预览");}
            }
            else if(left.Content==player)
            {
                keyIndex.SelectedIndex=player.Index;
                left.Content=preview;preview.Reload();
            }
        };
        var keyActions=new WrapPanel();keyActions.Children.Add(Ui.Light("添加当前姿态",()=>{keys.Add(new JsonObject{["pose"]=poseBox.SelectedItem?.ToString()??"idle",["delay"]=120});RefreshKeyframes();WriteTemp();}));
        keyActions.Children.Add(Ui.Light("上移",()=>{var i=keyIndex.SelectedIndex;if(i>0){var moving=keys[i];keys.RemoveAt(i);keys.Insert(i-1,moving);RefreshKeyframes();keyIndex.SelectedIndex=i-1;WriteTemp();}}));
        keyActions.Children.Add(Ui.Light("下移",()=>{var i=keyIndex.SelectedIndex;if(i>=0&&i<keys.Count-1){var moving=keys[i];keys.RemoveAt(i);keys.Insert(i+1,moving);RefreshKeyframes();keyIndex.SelectedIndex=i+1;WriteTemp();}}));
        keyActions.Children.Add(Ui.Light("复制姿态",()=>{
            int i=keyIndex.SelectedIndex;if(i<0)return;
            keys.Insert(i+1,keys[i]!.DeepClone());RefreshKeyframes();keyIndex.SelectedIndex=i+1;WriteTemp();
        }));
        keyActions.Children.Add(Ui.Light("替换为当前姿态",()=>{
            int i=keyIndex.SelectedIndex;if(i<0||poseBox.SelectedItem is not string pose)return;
            keys[i]!["pose"]=pose;RefreshKeyframes();keyIndex.SelectedIndex=i;WriteTemp();
        }));
        var durationBox=new TextBox{Width=75,Text="120",ToolTip="选中帧的时长（毫秒）"};
        keyIndex.SelectionChanged+=(_,_)=>{
            int i=keyIndex.SelectedIndex;if(i>=0&&i<keys.Count)durationBox.Text=keys[i]?["delay"]?.ToString()??"120";
        };
        side.Children.Add(keyActions);
        side.Children.Add(Ui.Pair(Ui.Caption("时长（毫秒）"),new WrapPanel{Children={durationBox,Ui.Light("应用",()=>{
            int i=keyIndex.SelectedIndex;if(i<0)return;
            if(!int.TryParse(durationBox.Text,out int duration)||duration<1){Notice.Toast("请输入正整数");return;}
            keys[i]!["delay"]=duration;RefreshKeyframes();keyIndex.SelectedIndex=i;WriteTemp();
        })}}));
        side.Children.Add(keysPanel);
        side.Children.Add(Ui.Caption("调整骨骼关节", planar?"坐标相对于父关节，旋转角度以度为单位。使用这一姿态的动作会同步变化。":"选择关节并编辑三维坐标。"));
        side.Children.Add(Ui.Pair(Ui.Caption("关节"),jointBox));
        side.Children.Add(Ui.Pair(Ui.Caption(planar?"X / Y / 旋转角度":"X / Y / Z"),new WrapPanel{Children={xBox,yBox,zBox}}));
        side.Children.Add(Ui.Light("应用关节坐标",()=>{
            if(poseBox.SelectedItem is not string pose||jointBox.SelectedItem is not string joint||!float.TryParse(xBox.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var x)||!float.TryParse(yBox.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var y)||!float.TryParse(zBox.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var z)||!float.IsFinite(x)||!float.IsFinite(y)||!float.IsFinite(z)){status.Text="请输入有效数值。";return;}
            var poseJoints=poses[pose]!["joints"] as JsonObject??new JsonObject();if(poses[pose]!["joints"]==null)poses[pose]!["joints"]=poseJoints;jointChanged=true;poseJoints[joint]=new JsonArray(x,y,z);status.Text="姿态已更新。";WriteTemp();
        }));
        side.Children.Add(status);RefreshKeyframes();
        poseBox.SelectedIndex=poseBox.SelectedIndex<0?0:poseBox.SelectedIndex;
        var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};Grid.SetRow(footer,1);Grid.SetColumnSpan(footer,2);root.Children.Add(footer);
        footer.Children.Add(Ui.Button("取消",()=>dialog.DialogResult=false));
        footer.Children.Add(Ui.Button("保存骨骼动画",()=>{
            try
            {
                if(keys.Count==0){Notice.Show("至少添加一个关键姿态。");return;}
                if(!SkeletalRigAsset.IsReadable(tempPath)){Notice.Show("关节位置或形变参数超出范围。");return;}
                if(keys.Any(k=>!poses.ContainsKey(k?["pose"]?.ToString()??"idle"))){Notice.Show("模型缺少所选姿态。");return;}
                var targetRel=planar?rig:"skeletal/"+System.IO.Path.GetFileNameWithoutExtension(System.IO.Path.GetFileNameWithoutExtension(id))+".cp3d.json";
                if(!planar||jointChanged)
                {
                    var target=editor.ResourcePath(targetRel);
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
                    File.Copy(tempPath,target,true);
                    SkeletalRigRenderer.Invalidate(target);
                    thumbnailCache.Clear();
                }
                draft["rig"]=targetRel;draft["type"]="skeletal";draft["keyframes"]=keys.DeepClone();editor.Modes[id]=draft.DeepClone();Changed();dialog.DialogResult=true;
            }
            catch(Exception ex){Notice.Show(ex.Message,"保存骨骼动画");}
        },true));
        var result=dialog.ShowDialog();
        try{File.Delete(tempPath);}catch(IOException){}catch(UnauthorizedAccessException){}
        if(result==true){refreshAnimationList?.Invoke();if(animationDetail!=null){animationDetail.Content=null;OpenAnimation(id);}}
    }
    private void EditAnimationFrames(string id,bool mix=false)
    {
        if(editor.Mode(id)["motion"]!=null)
        {
            if(EditMotion(id,null))refreshAnimationList?.Invoke();
            return;
        }
        if(!mix&&editor.Mode(id)["type"]?.ToString()=="skeletal"){EditSkeletalAnimation(id);return;}
        if(!editor.Modes.ContainsKey(id))return;var draft=editor.Mode(id).DeepClone().AsObject();var frames=draft["frames"] as JsonArray??new JsonArray();if(draft["frames"]==null)draft["frames"]=frames;
        if(mix&&draft["keyframes"] is JsonArray originalKeys)
        {
            foreach(var key in originalKeys.OfType<JsonObject>())
            {
                var clone=key.DeepClone().AsObject();
                clone["res"]=draft["rig"]!.DeepClone();frames.Add(clone);
            }
            draft.Remove("rig");draft.Remove("keyframes");draft["type"]="frames";
        }
        var files=SnapshotImages();var dialog=EditorDialog("编辑动画 · "+id,860,720);var root=new DockPanel{Margin=new Thickness(12)};var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        footer.Children.Add(Ui.Button("取消",()=>dialog.DialogResult=false));footer.Children.Add(Ui.Button("确定",()=>{if(frames.Count==0){Notice.Show("至少保留一帧。");return;}var output=draft.DeepClone().AsObject();
            if(MotionType(output)=="骨骼动画"&&frames.Select(f=>f?["res"]?.ToString()).Distinct().Count()==1)
            {
                output["rig"]=frames[0]!["res"]!.DeepClone();output["type"]="skeletal";
                var keys=output["frames"]!.DeepClone().AsArray();
                foreach(var frame in keys.OfType<JsonObject>())frame.Remove("res");
                output["keyframes"]=keys;output.Remove("frames");
            }
            editor.Modes[id]=output;Changed();dialog.DialogResult=true;},true));
        var layout=new Grid();layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(300),MinWidth=0});layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        var previewAndSettings=new StackPanel{Margin=new Thickness(0,0,10,0)};var leftScroll=new ScrollViewer{Content=previewAndSettings,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetRowSpan(leftScroll,2);layout.Children.Add(leftScroll);
        var config=new StackPanel();AnimationPreviewPanel? preview=null;
        preview=AnimationLivePreview(id,()=>draft,target=>{var revision=editorRevision;OpenAnimationDetails(target);if(revision!=editorRevision){DrawConfig();preview?.Reload();}});previewAndSettings.Children.Add(preview);previewAndSettings.Children.Add(config);
        var right=new DockPanel();Grid.SetColumn(right,1);Grid.SetRowSpan(right,2);layout.Children.Add(right);var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);right.Children.Add(top);
        void DrawConfig(){config.Children.Clear();config.Children.Add(AnimationSetting("播放循环",PlaybackSummary(draft),()=>{if(EditPlayback(id,draft)){DrawConfig();preview.Reload();}}));if(PlaybackKind(draft)!="infinite")config.Children.Add(AnimationSetting("后续动画",SuccessorSummary(draft),()=>{var next=PickResources("动画",new[]{draft["nextMode"]?.ToString()??""},false);if(next==null)return;if(next.Count==0)draft.Remove("nextMode");else draft["nextMode"]=next[0];DrawConfig();preview.Reload();}));config.Children.Add(AnimationSetting("绑定功能",BoundFunctions(id),()=>{if(EditFunctionBindings(id))DrawConfig();}));config.Children.Add(AnimationSetting("碎碎念配置",AnimationThinkingSummary(draft),()=>{if(EditAnimationThinking(id,draft))DrawConfig();}));}DrawConfig();
        var count=Ui.Text("",16);top.Children.Add(Ui.Pair(count,Ui.Text("拖动排序",11,true)));
        var actions=new StackPanel{Orientation=Orientation.Horizontal};top.Children.Add(actions);
        var bulk=new DockPanel{Margin=new Thickness(0,4,0,4)};DockPanel.SetDock(bulk,Dock.Bottom);right.Children.Add(bulk);
        var bulkCount=Ui.Text("",12);var bulkActions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(bulkActions,Dock.Right);bulk.Children.Add(bulkActions);bulk.Children.Add(bulkCount);
        var list=new ListBox{SelectionMode=SelectionMode.Extended,HorizontalContentAlignment=HorizontalAlignment.Stretch,BorderThickness=new Thickness(0),Background=Brushes.Transparent};
        VirtualizingPanel.SetIsVirtualizing(list,true);VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);ScrollViewer.SetCanContentScroll(list,true);ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);
        var factory=new FrameworkElementFactory(typeof(VirtualizingStackPanel));list.ItemsPanel=new ItemsPanelTemplate(factory);
        var selected=new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);var rows=new ObservableCollection<AnimationFrameRow>();list.ItemsSource=rows;bool refreshing=false;
        void UpdateBulk(){bulkCount.Text="已选择 "+selected.Count+" 帧";bulk.Visibility=selected.Count>0?Visibility.Visible:Visibility.Collapsed;}
        void Refresh(bool playback=true,HashSet<JsonObject>? changedFrames=null)
        {
            refreshing=true;var next=frames.OfType<JsonObject>().Select((f,i)=>new AnimationFrameRow(f,i)).ToArray();var present=next.Select(x=>x.Frame).ToHashSet(ReferenceEqualityComparer.Instance);selected.RemoveWhere(x=>!present.Contains(x));
            // Only realized rows rebuild. Keep the original collection and scroll host.
            for(int i=0;i<next.Length;i++){if(i>=rows.Count)rows.Add(next[i]);else if(!ReferenceEquals(rows[i].Frame,next[i].Frame)||rows[i].Index!=i||changedFrames?.Contains(next[i].Frame)==true)rows[i]=next[i];}
            while(rows.Count>next.Length)rows.RemoveAt(rows.Count-1);
            foreach(var r in list.SelectedItems.OfType<AnimationFrameRow>().ToArray())if(!selected.Contains(r.Frame)||!rows.Contains(r))list.SelectedItems.Remove(r);foreach(var r in rows)if(selected.Contains(r.Frame)&&!list.SelectedItems.Contains(r))list.SelectedItems.Add(r);
            refreshing=false;count.Text="逐帧编辑 · "+frames.Count+" 帧";UpdateBulk();if(playback)preview.Reload();
        }
        list.SelectionChanged+=(_,_)=>{if(refreshing)return;selected.Clear();foreach(var item in list.SelectedItems.OfType<AnimationFrameRow>())selected.Add(item.Frame);UpdateBulk();};
        void Insert(int index){var picked=PickResources("图片",Array.Empty<string>(),true);if(picked==null||picked.Count==0)return;foreach(var res in picked)frames.Insert(index++,NewAnimationFrame(res));Refresh();}
        void Replace(JsonObject[] targets){var picked=PickResources("图片",Array.Empty<string>(),targets.Length>1);if(picked==null||picked.Count==0)return;if(picked.Count!=1&&picked.Count!=targets.Length){Notice.Show("请选择一张图片，或选择与帧数相同的图片。");return;}for(int i=0;i<targets.Length;i++)targets[i]["res"]=picked[picked.Count==1?0:i];Refresh(changedFrames:new HashSet<JsonObject>(targets,ReferenceEqualityComparer.Instance));}
        void Delete(JsonObject[] targets){if(targets.Length==0)return;if(frames.Count-targets.Length<1){Notice.Show("至少保留一帧。");return;}if(Notice.Show("确认删除选中的 "+targets.Length+" 帧？","删除帧",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;foreach(var frame in targets)frames.Remove(frame);selected.Clear();Refresh();}
        JsonObject[] Selected()=>frames.OfType<JsonObject>().Where(selected.Contains).ToArray();
        void Toggle(AnimationFrameRow row,bool value){if(value)list.SelectedItems.Add(row);else list.SelectedItems.Remove(row);}
        FrameworkElement DrawRow(AnimationFrameRow row)
        {
            var f=row.Frame;var index=row.Index;var thumb=AnimationThumbnail(f,54);var labels=Ui.Caption((SkeletalRigAsset.IsAsset(f["res"]?.ToString()??"")?"骨骼帧 ":"图片帧 ")+(index+1)+" · "+AnimationFrameNote(f),f["res"]?.ToString()??"");var center=new DockPanel();DockPanel.SetDock(thumb,Dock.Left);center.Children.Add(thumb);center.Children.Add(labels);
            var menu=Ui.More(("复制帧",()=>{frames.Insert(frames.IndexOf(f)+1,f.DeepClone());Refresh();}),("编辑",()=>{if(EditAnimationFrameProperties(new[]{f}))Refresh(changedFrames:new HashSet<JsonObject>(new[]{f},ReferenceEqualityComparer.Instance));}),("替换",()=>Replace(new[]{f})),("在上方插入",()=>Insert(frames.IndexOf(f))),("在下方插入",()=>Insert(frames.IndexOf(f)+1)),("删除",()=>Delete(new[]{f})));
            var check=ResourceCheck(selected.Contains(f));check.VerticalAlignment=VerticalAlignment.Center;check.Click+=(_,_)=>Toggle(row,check.IsChecked==true);
            var grip=Ui.Light("⋮⋮",()=>{});grip.ToolTip="拖动排序";grip.PreviewMouseLeftButtonDown+=(_,e)=>{if(selected.Count>0)return;DragDrop.DoDragDrop(grip,new DataObject("CakePetFrame",f),DragDropEffects.Move);e.Handled=true;};
            var dock=new DockPanel();DockPanel.SetDock(check,Dock.Left);dock.Children.Add(check);DockPanel.SetDock(grip,Dock.Left);dock.Children.Add(grip);DockPanel.SetDock(menu,Dock.Right);dock.Children.Add(menu);dock.Children.Add(ClickableEditorBody(center,()=>{if(selected.Count>0)Toggle(row,!selected.Contains(f));else{menu.ContextMenu!.PlacementTarget=menu;menu.ContextMenu.IsOpen=true;}}));
            var card=Ui.Card(dock);card.Padding=new Thickness(4);card.Margin=new Thickness(0,2,0,2);card.AllowDrop=true;card.Drop+=(_,e)=>{if(selected.Count>0||e.Data.GetData("CakePetFrame") is not JsonObject from||ReferenceEquals(from,f))return;var to=frames.IndexOf(f);if(frames.IndexOf(from)<0||to<0)return;frames.Remove(from);frames.Insert(to,from);Refresh();e.Handled=true;};
            // Keep recycled rows' selection marks synchronized without rebuilding the list.
            check.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,new Binding("IsSelected"){RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(ListBoxItem),1),Mode=BindingMode.OneWay});
            return card;
        }
        var template=new DataTemplate(typeof(AnimationFrameRow));var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetBinding(ContentPresenter.ContentProperty,new Binding{Converter=new FrameRowConverter(DrawRow)});template.VisualTree=presenter;list.ItemTemplate=template;right.Children.Add(list);root.Children.Add(layout);
        void Arrange(){var narrow=layout.ActualWidth>0&&layout.ActualWidth<650;layout.ColumnDefinitions[0].Width=narrow?new GridLength(1,GridUnitType.Star):new GridLength(300);layout.ColumnDefinitions[1].Width=narrow?new GridLength(0):new GridLength(1,GridUnitType.Star);layout.RowDefinitions[0].Height=narrow?new GridLength(180):GridLength.Auto;Grid.SetRowSpan(leftScroll,narrow?1:2);Grid.SetColumn(right,narrow?0:1);Grid.SetRow(right,narrow?1:0);Grid.SetRowSpan(right,narrow?1:2);leftScroll.Margin=narrow?new Thickness(0,0,0,6):new Thickness(0);}
        layout.SizeChanged+=(_,_)=>Arrange();
        int Here()=>list.SelectedIndex<0?frames.Count:list.SelectedIndex+1;
        actions.Children.Add(Ui.Button("＋ 图片帧",()=>Insert(Here()),true));
        actions.Children.Add(Ui.Light("＋ 骨骼帧",()=>Safe(()=>{
            var rigs=editor.Modes.Select(m=>m.Value?["rig"]?.ToString())
                .Concat(frames.Select(f=>f?["res"]?.ToString()))
                .Where(r=>r!=null&&SkeletalRigAsset.IsAsset(r)).Distinct().OfType<string>().ToList();
            if(rigs.Count==0)
            {
                var file=new OpenFileDialog{Title="选择骨骼模型",Filter="CakePet 骨骼模型|*.cp3d.json"};
                if(file.ShowDialog()!=true)return;
                rigs.Add(editor.CopySkeletalFile(file.FileName));
            }
            var choose=EditorDialog("插入骨骼姿势",470,460);choose.Compact=true;
            var fields=new StackPanel();
            var model=new ComboBox{ItemsSource=rigs,SelectedIndex=0};
            var pose=new ComboBox{IsEditable=true,IsTextSearchEnabled=true};
            void Load()
            {
                pose.ItemsSource=SkeletalRigAsset.Model(editor.ResourcePath(rigs[model.SelectedIndex])).GetProperty("poses")
                    .EnumerateObject().Select(pair=>pair.Name).ToArray();pose.SelectedIndex=0;
            }
            model.SelectionChanged+=(_,_)=>Load();Load();
            fields.Children.Add(Ui.Pair(Ui.Caption("模型"),model));fields.Children.Add(Ui.Pair(Ui.Caption("姿势"),pose));
            DialogBody(choose,fields,()=>{
                if(!pose.Items.Contains(pose.Text)){Notice.Toast("请选择有效姿势");return;}
                frames.Insert(Here(),new JsonObject{["res"]=rigs[model.SelectedIndex],["pose"]=pose.Text,["delay"]=120});
                choose.DialogResult=true;Refresh();
            });choose.ShowDialog();
        })));
        actions.Children.Add(Ui.Button("GIF 覆盖",()=>{if(Notice.Show("使用 GIF 全部帧替换现有帧？原有帧属性会被替换，GIF 延迟保留。","GIF 覆盖",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;Safe(()=>{var gif=ReadGifFrames(id);if(gif==null||gif.Count==0)return;frames.Clear();foreach(var frame in gif)frames.Add(frame);selected.Clear();Refresh();});}));
        bulkActions.Children.Add(Ui.Light("全选",()=>list.SelectAll()));bulkActions.Children.Add(Ui.Light("清空",()=>list.UnselectAll()));bulkActions.Children.Add(Ui.Button("编辑属性",()=>{var targets=Selected();if(EditAnimationFrameProperties(targets))Refresh(changedFrames:new HashSet<JsonObject>(targets,ReferenceEqualityComparer.Instance));}));bulkActions.Children.Add(Ui.Button("替换",()=>Replace(Selected())));bulkActions.Children.Add(Ui.Button("删除",()=>Delete(Selected())));
        Refresh(false);dialog.Content=root;var result=dialog.ShowDialog();if(result!=true)RemoveNewImages(files);refreshAnimationList?.Invoke();
    }
    private bool EditAnimationFrameProperties(JsonObject[] targets)
    {
        if(targets.Length==0)return false;var first=targets[0];var batch=targets.Length>1;var dialog=EditorDialog(batch?"批量编辑帧属性":"编辑帧",560,560);var panel=new StackPanel();var touched=new HashSet<string>();var inputs=new Dictionary<string,TextBox>();
        StackPanel Section(string title,string note){var p=new StackPanel();p.Children.Add(Ui.Caption(title,note));panel.Children.Add(Ui.Card(p));return p;}
        void PairInputs(StackPanel parent,string a,string aLabel,string aValue,string aHint,string b,string bLabel,string bValue,string bHint)
        {
            var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            void Add(string key,string label,string value,string hint,int column){var p=new StackPanel{Margin=new Thickness(0,3,8,0)};p.Children.Add(Ui.Text(label,12,true));var input=Input(value);input.MinWidth=0;input.ToolTip=hint;input.TextChanged+=(_,_)=>touched.Add(key);p.Children.Add(input);if(hint.Length>0)p.Children.Add(Ui.Text(hint,10,true));inputs[key]=input;Grid.SetColumn(p,column);grid.Children.Add(p);}
            Add(a,aLabel,aValue,aHint,0);Add(b,bLabel,bValue,bHint,1);parent.Children.Add(grid);
        }
        var (lo,hi)=FrameDelay(first);var time=Section("播放时间","每帧播放的时间，单位毫秒；最短到最长为随机范围。");PairInputs(time,"min","最短时间",lo.ToString(),"","max","最长时间",hi.ToString(),"");
        var move=Section("帧位移","逻辑单位：水平正数向右，垂直正数向下。");PairInputs(move,"dx","水平 X",first["dx"]?.ToString()??"","0","dy","垂直 Y",first["dy"]?.ToString()??"","0");
        var motionStyle=MovementPicker(first);motionStyle.SelectionChanged+=(_,_)=>touched.Add("movement");
        FieldRow(move,"位移方式",motionStyle);
        var anchor=Section("锚点位置","原图像素：水平距变换后图片左侧，垂直距底部。");PairInputs(anchor,"anchorX","水平 X（原图像素）",first["anchorX"]?.ToString()??"","自动居中","anchorY","垂直 Y（原图像素）",first["anchorY"]?.ToString()??"","图片底边");
        var image=Section("图片处理","");var transform=LabeledChoice(new[]{"none","flipX","flipY","rotate90","rotate180","rotate270"},AnimationTransformLabel,first["transform"]?.ToString()??"none");transform.SelectionChanged+=(_,_)=>touched.Add("transform");FieldRow(image,"图片变换",transform);
        if(batch)panel.Children.Add(Ui.Text("仅修改本次编辑过的属性，其他属性保留。",12,true));
        DialogBody(dialog,panel,()=>{
            var numbers=new Dictionary<string,int?>();foreach(var key in new[]{"dx","dy","anchorX","anchorY"}){if(batch&&!touched.Contains(key))continue;var raw=inputs[key].Text.Trim();if(raw.Length==0)numbers[key]=null;else if(int.TryParse(raw,out var n))numbers[key]=n;else{Notice.Show("位移与锚点必须为整数。");return;}}
            var delays=new List<(JsonObject Frame,int Lo,int Hi)>();foreach(var frame in targets){var old=FrameDelay(frame);int a=old.Min,b=old.Max;if(!batch||touched.Contains("min")){if(!int.TryParse(inputs["min"].Text,out a)||a<=0){Notice.Show("播放时间必须为正整数。");return;}}if(!batch||touched.Contains("max")){if(!int.TryParse(inputs["max"].Text,out b)||b<a){Notice.Show("最长时间不能小于最短时间。");return;}}if(b<a){Notice.Show("最长时间不能小于最短时间。");return;}delays.Add((frame,a,b));}
            foreach(var entry in delays){var f=entry.Frame;if(!batch||touched.Contains("min")||touched.Contains("max"))f["delay"]=entry.Lo==entry.Hi?JsonValue.Create(entry.Lo):new JsonArray(JsonValue.Create(entry.Lo),JsonValue.Create(entry.Hi));foreach(var pair in numbers){if(pair.Value is int n)f[pair.Key]=n;else f.Remove(pair.Key);}if(!batch||touched.Contains("transform"))f["transform"]=ChoiceValue(transform);if(touched.Contains("movement"))WriteMovement(f,ChoiceValue(motionStyle));}
            dialog.DialogResult=true;
        });return dialog.ShowDialog()==true;
    }
    private static string MovementLabel(string id)=>id switch{"instant"=>"瞬时位移","smooth"=>"平滑移动",_=>"跟随动作"};
    private static ComboBox MovementPicker(JsonObject frame)=>LabeledChoice(new[]{"","smooth","instant"},MovementLabel,frame["movement"]?.ToString()??"");
    private static void WriteMovement(JsonObject frame,string value){if(value=="")frame.Remove("movement");else frame["movement"]=value;}
    // Decode GIF frame rectangles onto the logical screen; honor transparency,
    // disposal-to-background and restore-previous before extracting each PNG.
    private List<JsonObject>? ReadGifFrames(string id)
    {
        var picker=new OpenFileDialog{Filter="GIF 动画|*.gif"};if(picker.ShowDialog()!=true)return null;
        using var stream=File.OpenRead(picker.FileName);var header=new byte[10];stream.ReadExactly(header);int screenWidth=header[6]|header[7]<<8,screenHeight=header[8]|header[9]<<8;stream.Position=0;var decoder=new GifBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);if(decoder.Frames.Count==0)return null;
        static int Meta(BitmapMetadata? metadata,string query,int fallback){try{return System.Convert.ToInt32(metadata?.GetQuery(query)??fallback,CultureInfo.InvariantCulture);}catch{return fallback;}}
        var width=screenWidth;var height=screenHeight;if(width<=0||height<=0||((long)width*height)>16000000)throw new InvalidDataException("GIF 尺寸无效或过大。");
        var directory=System.IO.Path.Combine(editor.Root,"gif_"+Guid.NewGuid().ToString("N")[..10]);Directory.CreateDirectory(directory);var list=new List<JsonObject>();var data=new byte[checked(width*height*4)];
        try
        {
            for(int i=0;i<decoder.Frames.Count;i++)
            {
                var frame=decoder.Frames[i];var meta=frame.Metadata as BitmapMetadata;int left=Meta(meta,"/imgdesc/Left",0),top=Meta(meta,"/imgdesc/Top",0),disposal=Meta(meta,"/grctlext/Disposal",0);var before=disposal==3?(byte[])data.Clone():null;
                var source=new FormatConvertedBitmap(frame,PixelFormats.Pbgra32,null,0);int sw=source.PixelWidth,sh=source.PixelHeight;var pixels=new byte[checked(sw*sh*4)];source.CopyPixels(pixels,sw*4,0);
                if(sw==width&&sh==height){left=0;top=0;}
                for(int y=0;y<sh;y++)for(int x=0;x<sw;x++){int tx=x+left,ty=y+top;if(tx<0||tx>=width||ty<0||ty>=height)continue;int src=(y*sw+x)*4,dst=(ty*width+tx)*4;int alpha=pixels[src+3];if(alpha==0)continue;for(int c=0;c<4;c++)data[dst+c]=(byte)Math.Min(255,pixels[src+c]+data[dst+c]*(255-alpha)/255);}
                var bitmap=BitmapSource.Create(width,height,96,96,PixelFormats.Pbgra32,null,data,width*4);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));var file=System.IO.Path.Combine(directory,$"{i+1:D5}.png");using(var output=File.Create(file))encoder.Save(output);
                int delay=Math.Max(20,Meta(meta,"/grctlext/Delay",12)*10);list.Add(new JsonObject{["res"]=System.IO.Path.GetRelativePath(editor.Root,file).Replace('\\','/'),["delay"]=delay});
                if(disposal==3&&before!=null)data=before;
                else if(disposal==2)for(int y=Math.Max(0,top);y<Math.Min(height,top+sh);y++){var x=Math.Max(0,left);var count=Math.Min(width,left+sw)-x;if(count>0)Array.Clear(data,(y*width+x)*4,count*4);}
            }
            File.WriteAllText(System.IO.Path.Combine(directory,"frames.json"),new JsonObject{["frames"]=new JsonArray(list.Select(x=>(JsonNode?)new JsonObject{["file"]=System.IO.Path.GetFileName(x["res"]!.ToString()),["delay"]=x["delay"]!.DeepClone()}).ToArray())}.ToJsonString());return list;
        }
        catch{Directory.Delete(directory,true);throw;}
    }
}
