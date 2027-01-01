using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    private sealed partial class CatPlayer
    {
        private sealed record Hit(int Index,Matrix Matrix,double Width,double Height)
        {
            public Point Center=>Matrix.Transform(new Point());
            public Point Handle=>Matrix.Transform(new Point(Width/2,-Height/2));
            public bool Contains(Point pixel)
            {
                var inv=Matrix;if(!inv.HasInverse)return false;
                inv.Invert();var p=inv.Transform(pixel);
                return Math.Abs(p.X)<=Width/2&&Math.Abs(p.Y)<=Height/2;
            }
        }
        private readonly List<Hit> hits=[];
        private readonly Canvas world=new(){Width=400,Height=400};
        private readonly Canvas outlines=new(){Width=400,Height=400,IsHitTestVisible=false};
        private readonly Viewbox zoomBox=new(){Stretch=Stretch.Uniform,RenderTransformOrigin=new Point(.5,.5)};
        private readonly Button fit=Ui.Light("100%",()=>{});
        private double zoom=1,panX,panY;
        public (double,double,double) View=>(zoom,panX,panY);
        public Action<int>? EyePicked;
        public Action<int>? SelectAccessory;
        public Action<int,string,int>? MoveAccessory;
        private int selectedItem=-99,eyeIndex=-99;
        public void HighlightItem(int item){selectedItem=item<0?-99:item;DrawSelection();}
        public void HighlightEye(int index){eyeIndex=index<0?-99:index-2;DrawSelection();}
        private void TrackGeometry(int index,float[] m,float width,float height)
            =>hits.Add(new(index,new Matrix(m[0],m[1],m[2],m[3],m[4],m[5]),width,height));
        public bool TransportKey(Key key)
        {
            if(Id==""||fixedPreview||(Time.Count==1&&key!=Key.Space))return false;
            if(key==Key.Space)SetPaused(!Paused);
            else if(key==Key.Left)Seek(Time.At((Index+Time.Count-1)%Time.Count));
            else if(key==Key.Right)Seek(Time.At((Index+1)%Time.Count));
            else if(key==Key.Home)Seek(0);
            else if(key==Key.End)Seek(Time.At(Time.Count-1));
            else return false;
            return true;
        }
        public void SetView(double scale,double x,double y)
        {
            zoom=Math.Clamp(scale,1,6);
            double size=Math.Min(zoomBox.ActualWidth,zoomBox.ActualHeight);
            var limit=size>0?(zoom-1)*size/2:double.PositiveInfinity;
            panX=Math.Clamp(x,-limit,limit);panY=Math.Clamp(y,-limit,limit);
            zoomBox.RenderTransform=new MatrixTransform(zoom,0,0,zoom,panX,panY);
            fit.Content=zoom.ToString("P0");
        }
        private void DrawSelection()
        {
            outlines.Children.Clear();
            int index=SelectAccessory!=null?selectedItem:EyePicked!=null?eyeIndex:-99;
            var hit=hits.FirstOrDefault(h=>h.Index==index);
            if(hit==null)return;
            var outline=new Rectangle{Width=hit.Width,Height=hit.Height,Stroke=Ui.Brush("Accent"),StrokeThickness=4,
                RadiusX=index<0?60:5,RadiusY=index<0?60:5,StrokeDashArray=new DoubleCollection{3,2}};
            var m=hit.Matrix;
            m.TranslatePrepend(-hit.Width/2,-hit.Height/2);
            outline.RenderTransform=new MatrixTransform(m);outlines.Children.Add(outline);
            if(index<0)return;
            var knob=new Ellipse{Width=14,Height=14,Stroke=Ui.Brush("Surface"),StrokeThickness=2,Fill=Ui.Brush("Accent")};
            Canvas.SetLeft(knob,hit.Handle.X-7);Canvas.SetTop(knob,hit.Handle.Y-7);outlines.Children.Add(knob);
        }
        private void BuildViewport(Grid stage)
        {
            frameView.Source=bitmap;world.Children.Add(frameView);
            world.Children.Add(outlines);zoomBox.Child=world;
            var surface=new Grid{Background=Brushes.Transparent,ClipToBounds=true,Children={zoomBox}};
            void UpdateCursor()
            {
                surface.Cursor=surface.IsMouseCaptured?Cursors.SizeAll:zoom>1?Cursors.Hand:Cursors.Arrow;
            }
            surface.MouseEnter+=(_,_)=>UpdateCursor();
            stage.Children.Add(surface);
            var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Left};
            stage.Children.Add(controls);
            foreach(var b in new[]{Ui.Light("−",()=>SetView(zoom/1.25,panX,panY)),fit,Ui.Light("＋",()=>SetView(zoom*1.25,panX,panY))})
            {
                b.Padding=new Thickness(5,4,5,4);b.Margin=new Thickness(1);b.Background=Ui.Brush("Surface");
                b.ToolTip=b==fit?"还原视图 · 双击画面":controls.Children.Count==0?"缩小":"放大";
                controls.Children.Add(b);
            }
            fit.Click+=(_,_)=>SetView(1,0,0);
            zoomBox.SizeChanged+=(_,_)=>SetView(zoom,panX,panY);
            surface.MouseWheel+=(_,e)=>{
                double next=Math.Clamp(zoom*(e.Delta>0?1.2:1/1.2),1,6);
                var delta=e.GetPosition(surface)-new Point(surface.ActualWidth/2,surface.ActualHeight/2);
                SetView(next,delta.X-(delta.X-panX)*next/zoom,delta.Y-(delta.Y-panY)*next/zoom);UpdateCursor();e.Handled=true;
            };
            Hit? drag=null;
            Point start=default,local=default;
            double px=0,py=0;
            int initialX=0,initialY=0,angle=0;
            bool handle=false;
            surface.MouseLeftButtonDown+=(_,e)=>{
                e.Handled=true;
                if(e.ClickCount==2){SetView(1,0,0);return;}
                local=e.GetPosition(world);
                if(EyePicked!=null&&hits.LastOrDefault(h=>h.Index<0&&h.Contains(local)) is {} eye)
                {
                    SetPaused(true);EyePicked(eye.Index+2);return;
                }
                drag=null;
                if(SelectAccessory!=null)
                {
                    var chosen=hits.FirstOrDefault(h=>h.Index==selectedItem);
                    handle=chosen!=null&&(chosen.Handle-local).Length<=11;
                    drag=handle||chosen?.Contains(local)==true?chosen:null;
                    if(drag!=null)
                    {
                        SetPaused(true);
                        var item=System.Text.Json.Nodes.JsonNode.Parse(LookAt(Index).GetRawText())!["attachments"]![drag.Index]!;
                        initialX=ReadInt(item["x"],0);initialY=ReadInt(item["y"],0);angle=ReadInt(item["angle"],0);
                        SelectAccessory(drag.Index);
                    }
                }
                start=e.GetPosition(surface);px=panX;py=panY;surface.CaptureMouse();UpdateCursor();
            };
            surface.MouseMove+=(_,e)=>{
                if(!surface.IsMouseCaptured)return;
                var delta=e.GetPosition(surface)-start;
                if(drag==null){SetView(zoom,px+delta.X,py+delta.Y);return;}
                var now=e.GetPosition(world);
                if(handle)
                {
                    var a=local-drag.Center;var b=now-drag.Center;
                    if(a.Length<.01)return;
                    MoveAccessory?.Invoke(drag.Index,"width",(int)Math.Round(drag.Width*b.Length/a.Length));
                    double degrees=angle+Vector.AngleBetween(a,b)*Math.Sign(drag.Matrix.Determinant);
                    MoveAccessory?.Invoke(drag.Index,"angle",(int)Math.Round((degrees+540)%360-180));
                }
                else
                {
                    var matrix=drag.Matrix;matrix.RotatePrepend(-angle);
                    if(!matrix.HasInverse)return;
                    matrix.Invert();
                    var offset=matrix.Transform(now-local);
                    MoveAccessory?.Invoke(drag.Index,"x",initialX+(int)Math.Round(offset.X));
                    MoveAccessory?.Invoke(drag.Index,"y",initialY+(int)Math.Round(offset.Y));
                }
            };
            surface.MouseLeftButtonUp+=(_,_)=>surface.ReleaseMouseCapture();
            surface.LostMouseCapture+=(_,_)=>{drag=null;UpdateCursor();};
        }
    }
}
