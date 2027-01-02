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
    private sealed record PairClip(PairMotion Motion,string Title,int Duration,int CoverTime,Int32Rect Crop);
    private static readonly Dictionary<string,PairClip> PairClips=new()
    {
        ["\0pair.scuffle"]=new(PairMotion.Scuffle,"打成一团",CatPose.ScuffleLength,4100,new(112,54,736,308)),
        ["\0pair.pawStrike"]=new(PairMotion.PawStrike,"猫猫拳",CatPose.PawStrikeLength,8000,new(176,90,608,232))
    };

    private static BitmapSource PairThumbnail(PairClip clip,JsonElement appearance,RolePackage pack)
    {
        const int w=CatSurface.PairWidth,h=CatSurface.PairHeight;
        var pixels=new byte[w*h*4];
        CatSurface.DrawPair(clip.Motion,appearance,clip.CoverTime,false,pack,pixels);
        var bitmap=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,pixels,w*4);
        var tile=new CroppedBitmap(bitmap,clip.Crop);
        tile.Freeze();
        return tile;
    }

    // Both instances share a snapshot of the draft. Never create desktop roles.
    private void PairPreview(PairClip clip,CatPlayer player,JsonElement appearance)
    {
        var dialog=EditorDialog(clip.Title+" · 双角色预览",1010,540);
        dialog.Compact=true;
        var panel=new DockPanel{Margin=new Thickness(16,0,16,16)};
        dialog.Content=panel;
        const int w=CatSurface.PairWidth,h=CatSurface.PairHeight;
        int duration=clip.Duration;
        var frame=new byte[w*h*4];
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
            CatSurface.DrawPair(clip.Motion,appearance,time,bones,player.Pack,frame);
            pixels.WritePixels(new Int32Rect(0,0,w,h),frame,w*4,0);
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
