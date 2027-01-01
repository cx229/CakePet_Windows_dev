using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CakePet.Windows;

internal sealed partial class ResidentHost
{
    [DllImport("user32.dll")]private static extern bool AllowSetForegroundWindow(int pid);
    private SettingsSession? session;
    private WelcomeCard? welcome;
    private bool launching,exitRequested;
    private long nextCheck,exitDeadline,openedAt;
    private int greeting=-1;
    private void BeginWelcome()
    {
        welcome?.Dispose();welcome=null;
        launching=true;
        openedAt=clock.ElapsedMilliseconds;nextCheck=openedAt+180;
    }
    private void RequestExit()
    {
        if(exitRequested)return;
        if(settingsProcess is not {HasExited:false} client){loop.Stop();return;}
        if(session==null){tray.Notify("请先关闭设置窗口，再退出 CakePet");return;}
        AllowSetForegroundWindow(client.Id);
        session.Blocked.Reset();
        exitRequested=true;exitDeadline=clock.ElapsedMilliseconds+18000;nextCheck=0;
        session.Quit.Set();
    }
    private void CheckSettings(long now)
    {
        if(now<nextCheck||session==null)return;
        nextCheck=now+(launching?50:100);
        bool blocked=session.Blocked.WaitOne(0);
        if(blocked)exitRequested=false;
        bool exited=settingsProcess is not {HasExited:false};
        if(exited||exitRequested||session.Ready.WaitOne(0))
        {
            launching=false;welcome?.Dispose();welcome=null;
        }
        if(exited)
        {
            if(exitRequested)loop.Stop();
            return;
        }
        if(exitRequested&&session.Deciding.WaitOne(0))exitDeadline=now+18000;
        if(exitRequested&&now>=exitDeadline)
        {
            session.Quit.Reset();exitRequested=false;
            tray.Notify("设置窗口仍在处理操作，CakePet 已保持运行。请稍后重试。");
        }
        if(!launching)return;
        try
        {
            if(welcome==null)
            {
                greeting=WelcomeCard.Next(greeting);
                welcome=new WelcomeCard(greeting,()=>{session.CancelStartup.Set();launching=false;welcome?.Dispose();welcome=null;});
            }
            welcome.Paint(now-openedAt);
            if(now-openedAt>18000)
            {
                welcome.Dispose();welcome=null;launching=false;
                tray.Notify("设置启动较慢，请稍后从托盘再次打开。");
            }
        }
        catch(Exception e){launching=false;welcome?.Dispose();welcome=null;ReportError("welcome",e);}
    }
}

// Render in the resident process so even cold CLR startup has immediate feedback.
internal sealed class WelcomeCard:IDisposable
{
    private static readonly string[] messages=["正在抵达 Pet 星球…","正在唤醒桌面上的小伙伴…","正在准备小零食…","正在收集散落在桌面上的星星…","正在点名…"];
    internal static int Next(int previous)=>previous<0?Random.Shared.Next(messages.Length):(previous+Random.Shared.Next(1,messages.Length))%messages.Length;
    private readonly NativeLayer layer=new();
    private readonly int x,y,width,height;
    private readonly float scale;
    private readonly byte[] pixels;
    private readonly string message;
    private readonly bool dark=NativeMenu.Dark();
    public WelcomeCard(int choice,Action cancel)
    {
        message=messages[choice];
        var work=DesktopPlatform.Primary.Work;
        scale=(float)Math.Clamp(layer.Dpi,1,3);
        width=(int)(420*scale);height=(int)(218*scale);pixels=new byte[width*height*4];
        x=(int)(work.Left+work.Right-width)/2;y=(int)(work.Top+work.Bottom-height)/2;
        layer.Down+=()=>{
            var p=DesktopPlatform.Cursor();
            if((p.X-x)/scale is >=367 and <=406&&(p.Y-y)/scale is >=10 and <=47)cancel();
        };
    }
    public unsafe void Paint(long elapsed)
    {
        fixed(byte* data=pixels)
        {
            using var bitmap=new Bitmap(width,height,width*4,PixelFormat.Format32bppPArgb,(nint)data);
            using var g=Graphics.FromImage(bitmap);
            g.Clear(Color.Transparent);g.ScaleTransform(scale,scale);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var ink=new SolidBrush(dark?Color.WhiteSmoke:Color.FromArgb(32,54,91));
            using var blue=new SolidBrush(dark?Color.FromArgb(131,198,255):Color.FromArgb(49,104,201));
            using var gold=new SolidBrush(Color.FromArgb(255,167,66));
            using var paper=new LinearGradientBrush(new Rectangle(0,0,420,218),
                dark?Color.FromArgb(65,44,36):Color.FromArgb(255,233,199),
                dark?Color.FromArgb(30,52,83):Color.FromArgb(211,236,255),18f);
            using var shadow=new SolidBrush(Color.FromArgb(23,21,34,63));
            void Round(Brush b,float left,float top,float w,float h,float r)
            {
                using var shape=new GraphicsPath();float d=r*2;
                shape.AddArc(left,top,d,d,180,90);shape.AddArc(left+w-d,top,d,d,270,90);
                shape.AddArc(left+w-d,top+h-d,d,d,0,90);shape.AddArc(left,top+h-d,d,d,90,90);shape.CloseFigure();g.FillPath(b,shape);
            }
            Round(shadow,6,12,408,202,30);Round(shadow,8,11,404,199,28);Round(paper,9,7,402,199,27);
            using var close=new Pen(ink,1.6f);
            g.DrawLine(close,380,24,390,34);g.DrawLine(close,380,34,390,24);
            using var orbit=new Pen(blue,3);
            g.TranslateTransform(210,62);g.RotateTransform(-19);
            g.DrawEllipse(orbit,-51,-13,102,26);g.FillEllipse(gold,-31,-31,62,62);
            g.DrawArc(orbit,-51,-13,102,26,0,180);
            g.FillEllipse(Brushes.White,-12,-17,5,8);g.FillEllipse(Brushes.White,3,-17,5,8);
            g.RotateTransform(19);
            foreach(var (dx,dy) in new[]{(-95,-13),(75,-19),(98,9),(-65,21)})
            {
                g.DrawLine(orbit,dx-4,dy,dx+4,dy);g.DrawLine(orbit,dx,dy-4,dx,dy+4);
            }
            g.TranslateTransform(-210,-62);
            using var center=new StringFormat{Alignment=StringAlignment.Center};
            using var title=new Font("Segoe UI",23,FontStyle.Bold,GraphicsUnit.Pixel);
            using var line=new Font("Microsoft YaHei UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
            g.DrawString("CakePet",title,ink,210,99,center);
            g.DrawString(message,line,ink,210,135,center);
            Round(shadow,77,176,266,7,3.5f);
            Round(blue,77+97*(1-(float)Math.Cos(elapsed*.0038)),176,72,7,3.5f);
        }
        layer.Paint(pixels,width,height,x,y,1);layer.Show();
    }
    public void Dispose()=>layer.Dispose();
}
