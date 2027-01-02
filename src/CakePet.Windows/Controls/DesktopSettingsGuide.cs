using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using CakePet.Core;
using P=System.Windows.Point;

namespace CakePet.Windows;

// Only the settings process owns these click-through, non-activating windows.
// Geometry is in physical desktop pixels, including negative monitor origins.
internal sealed class DesktopSettingsGuide
{
    private readonly List<(HwndSource Source,GuideView View,Bounds Screen)> windows=new();
    private long revision=-1;
    [DllImport("user32.dll")]private static extern bool ShowWindow(nint hwnd,int command);
    public void Show(RoleSettings settings,DesktopScreen monitor,string key)
    {
        try
        {
            var space=DesktopPlatform.ActivitySpace(monitor,settings);
            var original=DesktopPlatform.BaseActivitySpace(monitor,settings);
            var screens=DesktopPlatform.Screens.Where(s=>settings.ScreenConnect||s.Id==monitor.Id||space.Areas.Any(a=>a.Left<s.Full.Right&&a.Right>s.Full.Left&&a.Top<s.Full.Bottom&&a.Bottom>s.Full.Top)).Select(s=>s.Full).Distinct().ToArray();
            if(revision!=DesktopPlatform.ScreenRevision||!windows.Select(x=>x.Screen).SequenceEqual(screens))
            {
                Hide();revision=DesktopPlatform.ScreenRevision;
                foreach(var screen in screens)
                {
                    var args=new HwndSourceParameters("CakePet settings guide",(int)(screen.Right-screen.Left),(int)(screen.Bottom-screen.Top)){
                        PositionX=(int)screen.Left,PositionY=(int)screen.Top,WindowStyle=unchecked((int)0x80000000),
                        ExtendedWindowStyle=0x08000000|0x80|0x20|8,UsesPerPixelOpacity=true};
                    var source=new HwndSource(args);var view=new GuideView(screen);
                    windows.Add((source,view,screen));source.CompositionTarget.BackgroundColor=Colors.Transparent;source.RootVisual=view;
                }
            }
            var drawing=GuideView.CreateDrawing(original,space,settings,key);
            foreach(var (source,view,_) in windows){view.Drawing=drawing;view.InvalidateVisual();ShowWindow(source.Handle,4);}
        }
        catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);Hide();}
    }
    public void Hide(){foreach(var (source,_,_) in windows)source.Dispose();windows.Clear();revision=-1;}

    private sealed class GuideView:FrameworkElement
    {
        private readonly Bounds screen;
        public DrawingGroup? Drawing;
        public GuideView(Bounds screen){this.screen=screen;IsHitTestVisible=false;Focusable=false;}
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);if(Drawing==null||ActualWidth<=0||ActualHeight<=0)return;
            dc.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight)));
            dc.PushTransform(new ScaleTransform(ActualWidth/(screen.Right-screen.Left),ActualHeight/(screen.Bottom-screen.Top)));
            dc.PushTransform(new TranslateTransform(-screen.Left,-screen.Top));dc.DrawDrawing(Drawing);dc.Pop();dc.Pop();dc.Pop();
        }
        private static P Pt(CakePet.Core.Point p)=>new(p.X,p.Y);
        private static Geometry Area(DesktopSpace space)
        {
            var group=new GeometryGroup{FillRule=FillRule.Nonzero};
            foreach(var a in space.Areas)group.Children.Add(new RectangleGeometry(new Rect(a.Left,a.Top,a.Right-a.Left,a.Bottom-a.Top)));
            return group;
        }
        private static StreamGeometry Lines(IEnumerable<DesktopBoundary> edges)
        {
            var g=new StreamGeometry();using(var c=g.Open())foreach(var e in edges){c.BeginFigure(Pt(e.Start),false,false);c.LineTo(Pt(e.End),true,false);}g.Freeze();return g;
        }
        private static Pen Dashed(Brush brush,double width,double phase=0)
        {
            var p=new Pen(brush,width){DashStyle=new DashStyle(new[]{12/width,12/width},phase/width),DashCap=PenLineCap.Flat};return p;
        }
        private static void Alternating(DrawingContext dc,Geometry shape,Brush first,Brush second,double width)
        {dc.DrawGeometry(null,new Pen(second,width+2),shape);dc.DrawGeometry(null,Dashed(first,width),shape);dc.DrawGeometry(null,Dashed(second,width,12),shape);}
        public static DrawingGroup CreateDrawing(DesktopSpace original,DesktopSpace space,RoleSettings settings,string key)
        {
            var group=new DrawingGroup();using(var dc=group.Open())
            {
                var area=Area(space);var outline=Lines(space.Edges);
                if(key=="SnapDistance")
                {
                    var enabled=space.Edges.Where((e,i)=>settings.Snap&&settings.SnapEdges.HasFlag(e.Side)&&space.IsWalkable(i,settings.HorizontalWrap)).ToArray();
                    if(settings.SnapDistance!=0&&enabled.Length>0)
                    {
                        // Same finite boundary segments and Euclidean distance as DesktopSpace.Nearest.
                        var stroke=new Pen(Brushes.Black,2*Math.Abs(settings.SnapDistance)){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
                        Geometry? band=null;
                        foreach(var e in enabled){var g=Lines(new[]{e}).GetWidenedPathGeometry(stroke);band=band==null?g:Geometry.Combine(band,g,GeometryCombineMode.Union,null);}
                        if(band!=null)
                        {
                            var inside=settings.SnapDistance>0?Geometry.Combine(area,band,GeometryCombineMode.Intersect,null)
                                :Geometry.Combine(band,area,GeometryCombineMode.Exclude,null);
                            var fill=new SolidColorBrush(Color.FromArgb(42,30,220,110));
                            dc.DrawGeometry(fill,null,inside);
                            dc.PushClip(inside);
                            var bounds=inside.Bounds;
                            if(!bounds.IsEmpty)
                            {
                                var hatch=new Pen(new SolidColorBrush(Color.FromArgb(105,30,200,100)),1.5);
                                for(double x=bounds.Left-bounds.Height;x<bounds.Right;x+=32)dc.DrawLine(hatch,new P(x,bounds.Bottom),new P(x+bounds.Height,bounds.Top));
                            }
                            dc.Pop();Alternating(dc,inside,Brushes.LimeGreen,Brushes.OrangeRed,2);
                            if(settings.SnapDistance>0&&Geometry.Combine(area,band,GeometryCombineMode.Exclude,null).IsEmpty())Label(dc,space,"整个活动区域均可触发吸附",Edge.Bottom);
                        }
                    }
                    Alternating(dc,outline,Brushes.White,Brushes.Black,3);
                    Label(dc,space,"吸附距离  "+settings.SnapDistance.ToString("0.##",CultureInfo.InvariantCulture)+" px",Edge.Top);
                }
                else
                {
                    dc.DrawGeometry(null,Dashed(Brushes.Gray,2),Lines(original.Edges));
                    Alternating(dc,outline,Brushes.White,Brushes.Black,3);
                    var side=key switch{"OffsetLeft"=>Edge.Left,"OffsetRight"=>Edge.Right,"OffsetTop"=>Edge.Top,_=>Edge.Bottom};
                    Alternating(dc,Lines(space.Edges.Where(e=>e.Side==side)),Brushes.White,Brushes.Black,7);
                    var offset=side switch{Edge.Left=>settings.OffsetLeft,Edge.Right=>settings.OffsetRight,Edge.Top=>settings.OffsetTop,_=>settings.OffsetBottom};
                    Label(dc,space,(side switch{Edge.Left=>"左侧",Edge.Right=>"右侧",Edge.Top=>"顶部",_=>"底部"})+"  "+offset.ToString("+0.##;-0.##;0",CultureInfo.InvariantCulture)+" px",side);
                }
                if(space.OffsetsConstrained)Label(dc,original,"活动范围过小 · 已限制收缩",Edge.Bottom);
            }
            group.Freeze();return group;
        }
        private static void Label(DrawingContext dc,DesktopSpace space,string value,Edge side)
        {
            var edge=space.Edges.Where(e=>e.Side==side).OrderByDescending(e=>e.Length).FirstOrDefault();if(edge.Length<=0)return;
            var center=edge.At(edge.Length/2);
            var text=new FormattedText(value,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),18,Brushes.White,1);
            var screens=DesktopPlatform.Screens;var screen=DesktopGeometry.Nearest(screens,center).Full;
            double x=Math.Clamp(center.X-text.Width/2,screen.Left+8,Math.Max(screen.Left+8,screen.Right-text.Width-16));
            double y=Math.Clamp(center.Y+(side==Edge.Bottom?-text.Height-16:10),screen.Top+8,Math.Max(screen.Top+8,screen.Bottom-text.Height-16));
            if(side==Edge.Left)x=Math.Clamp(center.X+10,screen.Left+8,Math.Max(screen.Left+8,screen.Right-text.Width-16));
            if(side==Edge.Right)x=Math.Clamp(center.X-text.Width-16,screen.Left+8,Math.Max(screen.Left+8,screen.Right-text.Width-16));
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(220,24,24,24)),new Pen(Brushes.White,1),new Rect(x-6,y-4,text.Width+12,text.Height+8),4,4);dc.DrawText(text,new P(x,y));
        }
    }
}
