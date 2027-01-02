using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CakePet.Core;
using CakePet.Windows.CursorRig;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    // Both editors use this playhead. Tab changes never recreate the clock or the pose.
    private sealed partial class CatPlayer : Grid
    {
        private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(20)};
        private readonly byte[] framePixels=new byte[400*400*4];
        private readonly WriteableBitmap bitmap=new(400,400,96,96,PixelFormats.Pbgra32,null);
        private readonly Image frameView=new(){Width=400,Height=400,Stretch=Stretch.Uniform,RenderTransformOrigin=new System.Windows.Point(.5,.5)};
        private WpfImageCache? stills;
        public BitmapSource Still(CakePet.Core.Frame frame)=>(stills??=new WpfImageCache(Pack)).Get(frame);
        private readonly TextBlock counter=Ui.Text("",12,true);
        private readonly Slider progress=new(){Minimum=0,IsMoveToPointEnabled=true,Height=22,Tag="Timeline"};
        private readonly Canvas marks=new(){Height=7,Margin=new Thickness(7,0,7,0),IsHitTestVisible=false};
        private readonly Button play,previous,nextFrame,repeat,rate;
        private readonly DockPanel bar=new(){Margin=new Thickness(2,4,2,1)};
        private bool fixedPreview;
        private readonly TextBlock error=Ui.Text("",13,true);
        private readonly Func<JsonObject> form;
        private readonly Dictionary<string,int[]> lengths;
        public readonly StackPanel Filmstrip=new(){Visibility=Visibility.Collapsed};
        private long last,elapsed,hoverElapsed;
        private double speed=1,remainder;
        private bool updating,loop=true;
        private CatTransition track=new();
        private RolePackage? editedTrack;
        private JsonElement appearance;
        public bool Paused {get;private set;}
        public bool Mirror {get;private set;}
        public bool Bones {get;private set;}
        public readonly ContentControl References=new(){VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Right};
        public readonly StackPanel ActionTools=new(){Orientation=Orientation.Horizontal};
        public readonly StackPanel Corner=new(){Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left};
        public PreviewTimeline Time {get;private set;}=new([1]);
        public RolePackage Pack {get;private set;}=null!;
        public string Id {get;private set;}="";
        public JsonObject ModeData {get;private set;}=new();
        public int Index=>Time.Index;
        public RolePackage TrackSource=>editedTrack??Pack;
        public CatPose? Pose
        {
            get
            {
                var source=editedTrack??Pack;
                return source.CatAt(source.Modes[Id].Frames[Index]);
            }
        }
        public event Action? PositionChanged;
        public CatPlayer(Func<JsonObject> form,bool paused=false,bool mirror=false,bool bones=false,Dictionary<string,int[]>? durations=null)
        {
            lengths=durations??new();this.form=form;Paused=paused;Mirror=mirror;Bones=bones;
            RowDefinitions.Add(new());
            RowDefinitions.Add(new(){Height=GridLength.Auto});
            var stage=new Grid{ClipToBounds=true};
            var stars=CakeArt.Sparkles();stage.Children.Add(stars);
            BuildViewport(stage);
            RowDefinitions.Add(new(){Height=GridLength.Auto});
            Grid.SetRow(Filmstrip,2);Children.Add(Filmstrip);
            var header=new DockPanel{VerticalAlignment=VerticalAlignment.Top};
            DockPanel.SetDock(References,Dock.Right);header.Children.Add(References);
            header.Children.Add(Corner);stage.Children.Add(header);
            var tools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Right};
            stage.Children.Add(tools);
            var wash=CakeArt.Wash("StageStart","StageEnd");
            var canvas=new Border{Child=stage,CornerRadius=new CornerRadius(21),Padding=new Thickness(6),Background=wash};
            Children.Add(canvas);
            var paper=Ui.IconButton("M10 2 A8 8 0 1 0 10 18 A8 8 0 1 0 10 2 M10 2 V18 M13 4 V16 M16 6 V14","切换素色背景",()=>{});
            paper.Margin=new Thickness(2);paper.Background=Ui.Brush("Surface");
            paper.Click+=(_,_)=>{
                bool plain=stars.Visibility==Visibility.Visible;
                stars.Visibility=plain?Visibility.Collapsed:Visibility.Visible;
                canvas.Background=plain?Ui.Brush("Surface"):wash;
                paper.ToolTip=plain?"切换彩色背景":"切换素色背景";
            };
            tools.Children.Add(ActionTools);tools.Children.Add(paper);
            error.HorizontalAlignment=HorizontalAlignment.Center;error.VerticalAlignment=VerticalAlignment.Center;stage.Children.Add(error);
            void Toggle(string label,string tip,Func<bool> get,Action<bool> set)
            {
                var b=Ui.Light(label,()=>{});b.ToolTip=tip;b.Padding=new Thickness(9,5,9,5);b.Margin=new Thickness(2);
                void Paint()
                {
                    b.Background=Ui.Brush(get()?"Primary":"Surface");
                    b.Foreground=Ui.Brush(get()?"OnPrimary":"Ink");
                }
                b.Click+=(_,_)=>{set(!get());Paint();Render();};Paint();tools.Children.Add(b);
            }
            Toggle("镜像","水平翻转预览",()=>Mirror,v=>Mirror=v);
            Toggle("骨架","显示骨骼辅助线",()=>Bones,v=>Bones=v);
            var transportCard=new Border{Background=Ui.Brush("Surface"),CornerRadius=new CornerRadius(15),
                Margin=new Thickness(0,4,0,2),Padding=new Thickness(4,0,4,1),Child=bar};
            Grid.SetRow(transportCard,1);Children.Add(transportCard);
            var transport=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(transport,Dock.Left);bar.Children.Add(transport);
            Button Tool(string label,string tip,Action click)
            {
                var b=Ui.Light(label,click);b.Margin=new Thickness(1);b.Padding=new Thickness(5,4,5,4);b.ToolTip=tip;
                b.MinWidth=29;b.Height=30;transport.Children.Add(b);return b;
            }
            void Step(int direction)=>Seek(Time.At((Index+Time.Count+direction)%Time.Count));
            previous=Tool("","上一帧",()=>Step(-1));previous.Content=Ui.Glyph("M4,4 L4,16 M16,4 L7,10 L16,16 Z",13);
            play=Tool("","播放",()=>SetPaused(!Paused));
            play.Background=Ui.Brush("Primary");play.Width=33;
            nextFrame=Tool("","下一帧",()=>Step(1));nextFrame.Content=Ui.Glyph("M16,4 L16,16 M4,4 L13,10 L4,16 Z",13);
            rate=Tool("1×","播放速度",()=>{});
            var menu=new ContextMenu{PlacementTarget=rate};
            foreach(double value in new[]{.25,.5,1,1.5,2})
            {
                var item=new MenuItem{Header=value+"×"};
                item.Click+=(_,_)=>{speed=value;rate.Content=item.Header;};menu.Items.Add(item);
            }
            rate.Click+=(_,_)=>menu.IsOpen=true;
            repeat=Tool("↻","循环播放",()=>{});repeat.FontSize=17;repeat.Background=Ui.Brush("Mint");repeat.Foreground=Ui.Brush("MintInk");
            repeat.Click+=(_,_)=>{loop=!loop;repeat.Background=loop?Ui.Brush("Mint"):Brushes.Transparent;repeat.Foreground=Ui.Brush(loop?"MintInk":"Muted");};
            counter.VerticalAlignment=VerticalAlignment.Center;counter.Margin=new Thickness(6,0,2,0);
            DockPanel.SetDock(counter,Dock.Right);bar.Children.Add(counter);
            var lane=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,0,0)};
            lane.Children.Add(progress);lane.Children.Add(marks);bar.Children.Add(lane);
            marks.SizeChanged+=(_,_)=>Markers();
            progress.PreviewMouseLeftButtonDown+=(_,_)=>SetPaused(true);
            progress.ValueChanged+=(_,_)=>{if(!updating)Seek((long)Math.Round(progress.Value));};
            timer.Tick+=(_,_)=>{
                long now=Environment.TickCount64;
                double delta=(now-last)*speed+remainder;last=now;remainder=delta-(long)delta;
                if(fixedPreview){
                    if(!largeNeedsClock||Paused||displayedPose==null){timer.Stop();return;}
                    hoverElapsed+=(long)delta;
                    paintLarge?.Invoke();
                    return;
                }
                elapsed+=(long)delta;
                int old=Index;
                if(!Time.Advance((long)delta,loop)){SetPaused(true);return;}
                // Keep the scrubber moving without redrawing an idle 400px bitmap.
                if(old!=Index||track.Moving||CatTemplates.NeedsClock(LookAt(Index),Id))Render();
                else{
                    UpdateProgress();
                    if(largeNeedsClock&&displayedPose!=null){
                        displayedPose=displayedPose.Timed(Id,Time.Position);
                        paintLarge?.Invoke();
                    }
                }
            };
            Loaded+=(_,_)=>{Render();Sync();};Unloaded+=(_,_)=>{timer.Stop();HideLarge();};
            IsVisibleChanged+=(_,_)=>Sync();IsEnabledChanged+=(_,_)=>Sync();
            Sync();
        }
        private void Sync()
        {
            timer.Stop();last=Environment.TickCount64;
            if(!fixedPreview&&!Paused&&IsLoaded&&IsVisible&&IsEnabled&&Id!="")timer.Start();
            previous.IsEnabled=nextFrame.IsEnabled=Time.Count>1;
            progress.IsEnabled=Time.Count>1||(!fixedPreview&&Id!="");
            rate.IsEnabled=repeat.IsEnabled=play.IsEnabled=!fixedPreview;
            play.Content=Ui.Glyph((Paused||fixedPreview)?"M5,3 L16,10 L5,17 Z":"M6,4 L6,16 M14,4 L14,16",14);
            ((System.Windows.Shapes.Path)play.Content).Stroke=Ui.Brush("OnPrimary");
            play.ToolTip=fixedPreview?"单帧预览":Paused?"播放":"暂停";
        }
        public void SetPaused(bool pause)
        {
            if(Paused==pause)return;
            Paused=pause;
            if(!pause&&Time.Position==Time.Total-1){Time.Seek(0);track=new();elapsed=0;}
            Sync();Render();
        }
        public void Seek(long ms)
        {
            Paused=true;Sync();Time.Seek(ms);elapsed=Time.Position;track=new();Render();
        }
        public void LoadClip(RolePackage pack,string id,JsonObject mode,long position=0)
        {
            stills?.Clear();stills=null;Pack=pack;editedTrack=null;ModeData=mode;Id=id;
            var frames=pack.Modes[id].Frames;
            var signature=id+"|"+string.Join(",",frames.Select(f=>f.Delay.Min+"-"+f.Delay.Max));
            if(!lengths.TryGetValue(signature,out var values))
                lengths[signature]=values=frames.Select(f=>Math.Max(20,f.Delay.Sample(Random.Shared))).ToArray();
            Time=new(values);
            Time.Seek(pack.FixedPreview(id)?0:position);elapsed=Time.Position;track=new();remainder=0;
            updating=true;progress.Maximum=Time.Total-1;updating=false;
            progress.ToolTip=id;Markers();RefreshForm();Sync();
        }
        public void RefreshForm()
        {
            effective.Clear();appearance=JsonSerializer.SerializeToElement(form());
            if(Id!="")
            {
                bool still=Time.Count==1&&TrackSource.FixedPreview(Id)&&
                    (Pose?.Has("outing")==true||!CatTemplates.NeedsClock(LookAt(Index),Id));
                if(fixedPreview!=still){fixedPreview=still;Sync();}
            }
            Render();InvalidateStrip?.Invoke();
        }
        public void RefreshEyes(RolePackage pack)
        {
            // Keep the full package available for accessory clips and companion poses.
            if(!pack.Modes.TryGetValue(Id,out var mode)||mode.Frames.Count!=Time.Count)
                throw new InvalidOperationException("表情帧与动作不匹配");
            editedTrack=pack;track=new();Markers();RefreshForm();
        }
        public Func<int,Badge>? FrameBadge;
        public void Markers()
        {
            marks.Children.Clear();
            if(Keys is not JsonArray frames||marks.ActualWidth<=0)return;
            for(int i=0;i<Math.Min(frames.Count,Time.Count);i++)
            {
                var state=FrameBadge?.Invoke(i)??Badge.None;
                bool mark=state!=Badge.None;
                var ink=Ui.Brush(state==Badge.Pending?"ApricotInk":state==Badge.Saved?"SkyInk":"Line");
                var dot=new Border{Width=mark?6:1,Height=6,CornerRadius=new CornerRadius(mark?3:0),
                    BorderBrush=ink,BorderThickness=new Thickness(state==Badge.Saved?1.5:0),
                    Background=state==Badge.Saved?Ui.Brush("Surface"):ink};
                Canvas.SetLeft(dot,marks.ActualWidth*Time.At(i)/Time.Total);marks.Children.Add(dot);
            }
        }
        private void UpdateProgress()
        {
            updating=true;progress.Value=fixedPreview?progress.Maximum:Time.Position;updating=false;
        }
        private void Render()
        {
            if(Id=="")return;
            displayedPose=null;
            UpdateProgress();
            counter.Text=$"{Index+1} / {Time.Count}";
            try
            {
                var frame=Pack.Modes[Id].Frames[Index];
                if(!SkeletalRigAsset.IsAsset(frame.Resource))
                {
                    hits.Clear();track=new();
                    frameView.Source=Still(frame);
                    frameView.RenderTransform=Mirror?new ScaleTransform(-1,1):Transform.Identity;
                }
                else
                {
                    frameView.Source=bitmap;frameView.RenderTransform=Transform.Identity;
                    var sample=track.Sample(Pose,Id,Time.Length(Index),Time.Age,elapsed,CatTemplates.NeedsClock(LookAt(Index),Id),
                        TrackSource.Modes[Id].Loop==LoopKind.Off?Time.Position:elapsed);
                    byte[] pixels;hits.Clear();
                    if(sample!=null)
                    {
                        if(Paused)sample=sample.WithEyes(sample.Eyes);
                        if(sample.Mode!=Id||sample.Elapsed!=Time.Position)sample=sample.Timed(Id,Time.Position);
                        displayedPose=sample;
                        pixels=CatSurface.Draw(sample,LookAt(Index),400,Mirror?-1:1,Bones,Pack,geometry:TrackGeometry,useTrack:FrameForm==null,destination:framePixels);
                    }
                    else
                    {
                        var model=SkeletalRigAsset.Model(Pack.ResolveAsset(frame.Resource));
                        var pose=model.GetProperty("poses").GetProperty(frame.Pose??"idle");
                        pixels=BaiSuSkin.Draw(model,pose,LookAt(Index),400,Mirror?-1:1,Bones);
                    }
                    bitmap.WritePixels(new Int32Rect(0,0,400,400),pixels,1600,0);
                }
                DrawSelection();error.Text="";
            }
            catch(Exception e){System.Diagnostics.Trace.TraceError(e.ToString());timer.Stop();error.Text="当前帧无法预览";}
            paintLarge?.Invoke();
            PositionChanged?.Invoke();
        }
    }
}
