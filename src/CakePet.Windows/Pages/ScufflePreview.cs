using System.Text.Json;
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
    private static BitmapSource ScuffleThumbnail(JsonElement appearance,RolePackage pack)
    {
        const int w=CatSurface.PairWidth,h=CatSurface.PairHeight;
        var pixels=CatSurface.DrawScuffle(appearance,4100,pack:pack);
        var bitmap=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,pixels,w*4);
        var tile=new CroppedBitmap(bitmap,new Int32Rect(112,54,736,308));
        tile.Freeze();
        return tile;
    }

    // Both instances share a snapshot of the draft. Never create desktop roles.
    private void ScufflePreview(CatPlayer player,JsonElement appearance)
    {
        var dialog=EditorDialog("打成一团 · 双角色预览",1010,540);
        dialog.Compact=true;
        var panel=new DockPanel{Margin=new Thickness(16,0,16,16)};
        dialog.Content=panel;
        const int w=CatSurface.PairWidth,h=CatSurface.PairHeight,duration=CatPose.ScuffleLength;
        var pixels=new WriteableBitmap(w,h,96,96,PixelFormats.Pbgra32,null);
        var view=new Image{Source=pixels,Stretch=Stretch.Uniform,MaxHeight=h};
        if(player.Mirror)
        {
            view.RenderTransformOrigin=new System.Windows.Point(.5,.5);
            view.RenderTransform=new ScaleTransform(-1,1);
        }
        var timeline=new Slider{Minimum=0,Maximum=duration-1,IsMoveToPointEnabled=true,VerticalAlignment=VerticalAlignment.Center};
        var bar=new DockPanel{Margin=new Thickness(0,10,0,0)};
        DockPanel.SetDock(bar,Dock.Bottom);panel.Children.Add(bar);
        panel.Children.Add(new Border{Child=view,Background=Ui.Brush("Surface"),CornerRadius=new CornerRadius(16)});
        int time=0;
        bool running=true,updating=false,bones=player.Bones;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
        var stamp=Ui.Text("",12,true);stamp.MinWidth=105;stamp.VerticalAlignment=VerticalAlignment.Center;
        long last=Environment.TickCount64;
        var play=Ui.Light("暂停",()=>{});
        var rig=Ui.Light("骨架",()=>{});
        void Draw()
        {
            pixels.WritePixels(new Int32Rect(0,0,w,h),CatSurface.DrawScuffle(appearance,time,bones,player.Pack),w*4,0);
            updating=true;timeline.Value=time;updating=false;
            stamp.Text=$"  {time/1000.0:0.00} / {duration/1000.0:0.00} s";
            rig.Content=bones?"隐藏骨架":"骨架";
        }
        void Run(bool on)
        {
            running=on;last=Environment.TickCount64;
            play.Content=on?"暂停":"播放";
            if(on)timer.Start();else timer.Stop();
        }
        void Seek(int t){Run(false);time=Math.Clamp(t,0,duration-1);Draw();}
        play.Click+=(_,_)=>Run(!running);
        rig.Click+=(_,_)=>{bones=!bones;Draw();};
        foreach(var element in new FrameworkElement[]{play,Ui.Light("上一帧",()=>Seek(time-40)),Ui.Light("下一帧",()=>Seek(time+40)),rig,stamp})
            bar.Children.Add(element);
        bar.Children.Add(timeline);
        timeline.PreviewMouseLeftButtonDown+=(_,_)=>Run(false);
        timeline.ValueChanged+=(_,_)=>{if(!updating)Seek((int)timeline.Value);};
        timer.Tick+=(_,_)=>{
            long now=Environment.TickCount64;
            time=(int)((time+now-last)%duration);last=now;
            try{Draw();}catch(Exception e){Run(false);System.Diagnostics.Trace.TraceError(e.ToString());stamp.Text="预览失败";}
        };
        bool resume=!player.Paused;
        try
        {
            if(resume)player.SetPaused(true);
            Draw();Run(true);dialog.ShowDialog();
        }
        finally
        {
            timer.Stop();
            if(resume)player.SetPaused(false);
        }
    }
}
