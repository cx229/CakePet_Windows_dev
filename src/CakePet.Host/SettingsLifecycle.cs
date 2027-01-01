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
    private Guid? requestedRole;
    private bool requestedGlobal;
    private RuntimeGuide? guide,lastPainted;
    private CancellationTokenSource? download;
    private Task<int>? install;
    private RuntimeGuide? progress;

    private void ShowGuide(RuntimeGuide value)
    {
        guide=value;launching=true;nextCheck=0;lastPainted=null;
    }
    private void CloseWelcome()
    {
        if(guide==null)session?.CancelStartup.Set();
        if(download!=null)
        {
            download.Cancel();
            if(install!=null)_=install.ContinueWith(t=>{_ = t.Exception;},TaskScheduler.Default);
            download.Dispose();download=null;install=null;
        }
        launching=false;guide=lastPainted=null;welcome?.Dispose();welcome=null;
    }
    private void GuideLink(bool copy)
    {
        if(guide==null||install!=null)return;
        const string page="https://dotnet.microsoft.com/zh-cn/download/dotnet/10.0";
        try
        {
            if(copy)
            {
                welcome!.CopyLink(page);
                ShowGuide(guide with{Status="链接已复制。请选择「.NET 桌面运行时」下的 Windows x64。"});
            }
            else
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(page){UseShellExecute=true});
                ShowGuide(guide with{Status="安装完成后，点击「重新检测」即可继续。"});
            }
        }
        catch(Exception e)
        {
            ReportError("runtime-link",e);
            ShowGuide(guide with{Status=copy?"无法复制，请重试或打开官网。":"无法打开浏览器，请复制链接。"});
        }
    }
    private void GuideAction(bool retry)
    {
        if(guide==null||install!=null)return;
        if(retry||guide==RuntimeGuide.Incomplete||DesktopRuntime.Installed())
        {
            guide=null;OpenSettings(requestedRole,requestedGlobal);return;
        }
        var cancel=download=new CancellationTokenSource();
        var token=cancel.Token;
        progress=null;
        ShowGuide(new("正在连接微软下载站","正在查询 .NET 10 Desktop Runtime x64。","下载后会校验文件并打开微软安装向导。"));
        install=Task.Run(()=>DesktopRuntime.Install(value=>Volatile.Write(ref progress,value),token),token);
    }
    private void UpdateGuide()
    {
        if(install is {IsCompleted:true} task)
        {
            install=null;download?.Dispose();download=null;
            try
            {
                var code=task.GetAwaiter().GetResult();
                if(DesktopRuntime.Installed()){guide=null;OpenSettings(requestedRole,requestedGlobal);return;}
                ShowGuide(new("尚未检测到桌面运行时","请完成微软安装向导，或稍后重新检测。",
                    code==3010?"需要重启 Windows 后再试。":$"安装程序已退出（{code}）。","重新下载"));
            }
            catch(Exception e)
            {
                ReportError("desktop-runtime",e);
                ShowGuide(new("运行时安装未完成",e is InvalidDataException?"下载校验失败，未运行安装程序。":"请检查网络连接，或手动安装微软运行时。",
                    ".NET 10 Desktop Runtime · Windows x64","重试下载"));
            }
        }
        else if(install!=null&&Volatile.Read(ref progress) is {} state)guide=state;
    }
    private WelcomeCard Card()=>welcome??=new WelcomeCard(greeting=WelcomeCard.Next(greeting),CloseWelcome,GuideAction,GuideLink);
    private void BeginWelcome()
    {
        guide=lastPainted=null;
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
        if(now<nextCheck)return;
        if(guide!=null)
        {
            nextCheck=now+100;
            UpdateGuide();
            if(guide!=null&&lastPainted!=guide)
            {
                try{Card().Paint(now-openedAt,guide);lastPainted=guide;}
                catch(Exception e){ReportError("runtime guide",e);CloseWelcome();}
            }
            return;
        }
        if(session==null)return;
        nextCheck=now+(launching?50:100);
        bool blocked=session.Blocked.WaitOne(0);
        if(blocked)exitRequested=false;
        bool exited=settingsProcess is not {HasExited:false};
        if(exited&&launching&&!exitRequested&&settingsProcess is {} ended&&DesktopRuntime.MissingFramework(ended.ExitCode))
        {
            ShowGuide(RuntimeGuide.Missing);return;
        }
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
            Card().Paint(now-openedAt);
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
    private RuntimeGuide? state;
    [DllImport("user32.dll",SetLastError=true)] private static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")] private static extern bool EmptyClipboard();
    [DllImport("user32.dll")] private static extern nint SetClipboardData(uint format,nint memory);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("kernel32.dll")] private static extern nint GlobalAlloc(uint flags,nuint size);
    [DllImport("kernel32.dll")] private static extern nint GlobalLock(nint h);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(nint h);
    [DllImport("kernel32.dll")] private static extern nint GlobalFree(nint h);
    internal void CopyLink(string url)
    {
        var data=System.Text.Encoding.Unicode.GetBytes(url+"\0");
        if(!OpenClipboard(layer.Handle))throw new System.ComponentModel.Win32Exception();
        nint h=0;
        try
        {
            h=GlobalAlloc(2,(nuint)data.Length);
            var ptr=GlobalLock(h);
            if(ptr==0)throw new System.ComponentModel.Win32Exception();
            try{Marshal.Copy(data,0,ptr,data.Length);}finally{GlobalUnlock(h);}
            if(!EmptyClipboard()||SetClipboardData(13,h)==0)throw new System.ComponentModel.Win32Exception();
            h=0;
        }
        finally{if(h!=0)GlobalFree(h);CloseClipboard();}
    }
    public WelcomeCard(int choice,Action cancel,Action<bool> action,Action<bool> link)
    {
        message=messages[choice];
        var work=DesktopPlatform.Primary.Work;
        scale=(float)Math.Clamp(layer.Dpi,1,3);
        width=(int)(420*scale);height=(int)(218*scale);pixels=new byte[width*height*4];
        x=(int)(work.Left+work.Right-width)/2;y=(int)(work.Top+work.Bottom-height)/2;
        layer.Down+=()=>{
            var p=DesktopPlatform.Cursor();
            var dx=(p.X-x)/scale;var dy=(p.Y-y)/scale;
            if(dx is >=367 and <=406&&dy is >=10 and <=47){cancel();return;}
            if(state==null)return;
            bool options=state.Primary!=null&&state!=RuntimeGuide.Incomplete;
            if(options&&dy is >=106 and <=145)
            {
                if(dx is >=25 and <=155)link(false);
                else if(dx is >=160 and <=292)action(false);
                else if(dx is >=298 and <=395)link(true);
                return;
            }
            if(dy is <151 or >192)return;
            if(dx is >=25 and <=125)cancel();
            else if(state.Primary!=null)
            {
                if(dx is >=250 and <=395)action(true);
            }
        };
    }
    public unsafe void Paint(long elapsed,RuntimeGuide? content=null)
    {
        state=content;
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
            if(content!=null)
            {
                using var heading=new Font("Microsoft YaHei UI",18,FontStyle.Bold,GraphicsUnit.Pixel);
                using var note=new Font("Microsoft YaHei UI",13,FontStyle.Regular,GraphicsUnit.Pixel);
                using var centered=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
                g.DrawString(content.Title,heading,ink,28,22);
                g.DrawString(content.Detail,note,ink,28,60);
                g.DrawString(content.Status,note,ink,28,84);
                if(content.Primary==null)
                {
                    Round(shadow,30,121,358,6,3);
                    if(content.Progress>.02f)Round(blue,30,121,358*Math.Min(1,content.Progress),6,3);
                }
                void Button(string text,int left,int w,bool primary=false,int top=152)
                {
                    Round(primary?blue:shadow,left,top,w,38,15);
                    g.DrawString(text,note,primary?(dark?Brushes.Black:Brushes.White):ink,new RectangleF(left,top,w,38),centered);
                }
                Button(content.Primary!=null?"稍后再说":content.Progress>=1?"关闭":"取消下载",25,100);
                if(content.Primary!=null)
                {
                    if(content!=RuntimeGuide.Incomplete)
                    {
                        Button("前往微软官网下载 ↗",25,130,true,106);
                        Button("软件协助下载安装",160,132,false,106);
                        Button("复制链接",298,97,false,106);
                    }
                    Button("重新检测",250,144,content==RuntimeGuide.Incomplete);
                }
            }
            else
            {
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
        }
        layer.Paint(pixels,width,height,x,y,1);layer.Show();
    }
    public void Dispose()=>layer.Dispose();
}
