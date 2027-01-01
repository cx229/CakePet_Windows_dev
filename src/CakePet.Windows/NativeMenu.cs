using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
namespace CakePet.Windows;

internal sealed class NativeMenu
{
    public sealed record Item(string? Label,Action? Run=null,bool Enabled=true,bool Checked=false,IReadOnlyList<Item>? Children=null,bool Heading=false);
    private static nint activeOwner;
    internal static bool IsOpen=>Interlocked.CompareExchange(ref activeOwner,0,0)!=0;
    internal static void CancelForRequest(){var owner=Interlocked.CompareExchange(ref activeOwner,0,0);if(owner!=0)PostMessage(owner,0x001F,0,0);}
    public static void Show(nint owner,IReadOnlyList<Item> items,Action<Action>? dispatch=null)
    {
        if(IsOpen)return;
        GetCursorPos(out var p);
        bool contrast=HighContrastEnabled();
        using var theme=contrast?null:new MenuTheme(owner,p);
        var actions=new List<Action?>();
        nint Build(IReadOnlyList<Item> list)
        {
            var menu=CreatePopupMenu();
            if(theme!=null)theme.Prepare(menu);
            foreach(var item in list)
            {
                if(item.Label==null&&theme==null){AppendMenu(menu,0x800,0,null);continue;}
                uint flags=(item.Enabled&&item.Label!=null?0u:1u)|(item.Checked?8u:0u);
                nuint value;
                if(item.Children!=null){value=(nuint)Build(item.Children);flags|=0x10;}
                else{actions.Add(item.Run);value=(nuint)actions.Count;}
                // Keep native item strings for keyboard lookup and assistive technology.
                AppendMenu(menu,flags,value,item.Label??"");
                theme?.Decorate(menu,item);
            }
            return menu;
        }
        current=theme;
        var root=Build(items);uint chosen=0;
        try
        {
            SetForegroundWindow(owner);Interlocked.Exchange(ref activeOwner,owner);
            chosen=TrackPopupMenu(root,0x100|2,p.X,p.Y,0,owner,0);PostMessage(owner,0,0,0);
        }
        finally{Interlocked.Exchange(ref activeOwner,0);DestroyMenu(root);current=null;}
        if(chosen>0&&chosen<=(uint)actions.Count&&actions[(int)chosen-1] is Action run){if(dispatch==null)run();else dispatch(run);}
    }

    internal static bool Dark()
    {
        try
        {
            int mode=(int?)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\CakePet","ThemeMode",0)??0;
            return mode==2||mode==0&&Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0;
        }
        catch{return false;}
    }
    private static MenuTheme? current;
    internal static bool Dispatch(uint message,nint w,nint l)
    {
        if(current==null||l==0)return false;
        try
        {
            if(message==0x121&&w==2)current.RoundWindow(l);
            if(w==0&&message==0x2C)return current.Measure(l);
            if(w==0&&message==0x2B)return current.Draw(l);
        }
        catch(Exception ex){IpcLog.Write("menu",null,"paint",0,ex);}
        return false;
    }
    private sealed class MenuTheme:IDisposable
    {
        private readonly List<Item> rows=[];
        private readonly HashSet<nint> menus=[];
        private readonly bool night=Dark();
        private readonly float scale;
        private readonly Font font,icon;
        private readonly nint brush;
        private Color Paper=>night?Color.FromArgb(36,47,66):Color.FromArgb(254,253,250);
        public MenuTheme(nint owner,Point cursor)
        {
            uint dpi=GetDpiForWindow(owner);
            try{if(GetDpiForMonitor(MonitorFromPoint(cursor,2),0,out uint d,out _)==0)dpi=d;}catch(EntryPointNotFoundException){}
            scale=Math.Clamp(dpi/96f,1,4);
            font=new Font("Microsoft YaHei UI",13*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            icon=new Font("Segoe MDL2 Assets",15*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            brush=CreateSolidBrush((uint)ColorTranslator.ToWin32(Paper));
        }
        public void Prepare(nint menu)
        {
            var info=new MenuInfo{Size=(uint)Marshal.SizeOf<MenuInfo>(),Mask=0x12,Style=0x80000000,Background=brush};
            SetMenuInfo(menu,ref info);
        }
        public void Decorate(nint menu,Item item)
        {
            rows.Add(item);
            var info=new RowInfo{Size=(uint)Marshal.SizeOf<RowInfo>(),Mask=0x120,Type=0x100,Data=(nuint)rows.Count};
            SetMenuItemInfo(menu,(uint)(GetMenuItemCount(menu)-1),true,ref info);
        }
        public void RoundWindow(nint hwnd)
        {
            if(!menus.Add(hwnd)||!GetWindowRect(hwnd,out var r))return;
            int radius=(int)(26*scale);
            var region=CreateRoundRectRgn(0,0,r.Right-r.Left+1,r.Bottom-r.Top+1,radius,radius);
            if(region!=0&&SetWindowRgn(hwnd,region,true)==0)DeleteObject(region);
        }
        public bool Measure(nint ptr)
        {
            var data=Marshal.PtrToStructure<MeasureRow>(ptr);
            if(data.Kind!=1||data.Data==0||data.Data>(nuint)rows.Count)return false;
            var item=rows[(int)data.Data-1];
            using var g=Graphics.FromHwnd(0);
            data.Width=(uint)Math.Clamp(Math.Ceiling(g.MeasureString(item.Label??"",font).Width+62*scale),158*scale,395*scale);
            data.Height=(uint)((item.Label==null?10:item.Heading?42:35)*scale);
            Marshal.StructureToPtr(data,ptr,false);return true;
        }
        public bool Draw(nint ptr)
        {
            var d=Marshal.PtrToStructure<DrawRow>(ptr);
            if(d.Kind!=1||d.Data==0||d.Data>(nuint)rows.Count)return false;
            var item=rows[(int)d.Data-1];
            using var g=Graphics.FromHdc(d.Dc);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
            var r=d.Bounds;float width=(r.Right-r.Left)/scale,h=(r.Bottom-r.Top)/scale;
            g.TranslateTransform(r.Left,r.Top);g.ScaleTransform(scale,scale);
            using var paper=new SolidBrush(Paper);g.FillRectangle(paper,0,0,width,h);
            if(item.Label==null)
            {
                using var rule=new Pen(night?Color.FromArgb(65,79,102):Color.FromArgb(225,230,239),1);
                g.DrawLine(rule,14,h/2,width-14,h/2);return true;
            }
            bool danger=item.Label=="退出 CakePet";
            Color accent=night?Color.FromArgb(145,198,255):Color.FromArgb(35,92,186);
            Color text=night?Color.WhiteSmoke:Color.FromArgb(34,51,78);
            if(item.Heading||item.Enabled&&(d.State&1)!=0)
            {
                using var shape=new GraphicsPath();float diameter=17;
                shape.AddArc(5,2,diameter,diameter,180,90);shape.AddArc(width-22,2,diameter,diameter,270,90);
                shape.AddArc(width-22,h-19,diameter,diameter,0,90);shape.AddArc(5,h-19,diameter,diameter,90,90);shape.CloseFigure();
                using var fill=new SolidBrush(danger?(night?Color.FromArgb(90,42,61):Color.MistyRose):
                    item.Heading?(night?Color.FromArgb(85,58,40):Color.FromArgb(255,231,196)):
                    night?Color.FromArgb(52,78,116):Color.FromArgb(221,239,255));
                g.FillPath(fill,shape);
            }
            if(!item.Enabled&&!item.Heading)text=night?Color.FromArgb(155,171,194):Color.FromArgb(128,138,157);
            if(danger)text=night?Color.LightPink:Color.FromArgb(182,37,74);
            using var ink=new SolidBrush(text);
            using var symbol=new SolidBrush(!item.Enabled||danger?text:accent);
            using var fmt=new StringFormat{LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
            string glyph=item.Checked?"\uE73E":item.Heading?"\uE77B":item.Label switch{
                "打开 CakePet" or "归位" or "归位全部"=>"\uE80F","角色设置" or "全局设置"=>"\uE713","角色"=>"\uE716",
                "退出 CakePet"=>"\uE7E8","清理桌面"=>"\uE74D","功能总开关"=>"\uE9E9","恢复大小"=>"\uE740",
                "召回" or "召回全部"=>"\uE8BB","召唤" or "召唤全部"=>"\uE710","摸摸头"=>"\uEB52",_=>""};
            // Fonts are already in physical pixels. Restore the scale before drawing text.
            g.ResetTransform();
            g.DrawString(glyph,icon,symbol,new RectangleF(r.Left+14*scale,r.Top,23*scale,h*scale),fmt);
            g.DrawString(item.Label.Replace("&&","&"),font,ink,new RectangleF(r.Left+39*scale,r.Top,(width-58)*scale,h*scale),fmt);
            return true;
        }
        public void Dispose(){font.Dispose();icon.Dispose();DeleteObject(brush);}
    }
    private static bool HighContrastEnabled()
    {
        var info=new Contrast{Size=(uint)Marshal.SizeOf<Contrast>()};
        return SystemParametersInfo(0x42,info.Size,ref info,0)&&(info.Flags&1)!=0;
    }
    [StructLayout(LayoutKind.Sequential)]private struct Contrast{public uint Size,Flags;public nint Scheme;}
    [StructLayout(LayoutKind.Sequential)]private struct Rect{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)]private struct MenuInfo{public uint Size,Mask,Style,MaxHeight;public nint Background;public uint Help;public nuint Data;}
    [StructLayout(LayoutKind.Sequential)]private struct RowInfo{public uint Size,Mask,Type,State,Id;public nint Sub,On,Off;public nuint Data;public nint Text;public uint Count;public nint Bitmap;}
    [StructLayout(LayoutKind.Sequential)]private struct MeasureRow{public uint Kind,Id,Width,Height;public nuint Data;}
    [StructLayout(LayoutKind.Sequential)]private struct DrawRow{public uint Kind,Id,Item,Action,State;public nint Window,Dc;public Rect Bounds;public nuint Data;}
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]private static extern bool SystemParametersInfo(uint action,uint size,ref Contrast info,uint flags);
    [DllImport("user32.dll")]private static extern bool SetMenuInfo(nint h,ref MenuInfo info);
    [DllImport("user32.dll",EntryPoint="SetMenuItemInfoW")]private static extern bool SetMenuItemInfo(nint h,uint position,bool byPosition,ref RowInfo info);
    [DllImport("user32.dll")]private static extern int GetMenuItemCount(nint h);
    [DllImport("user32.dll")]private static extern bool GetWindowRect(nint h,out Rect r);
    [DllImport("user32.dll")]private static extern int SetWindowRgn(nint h,nint region,bool redraw);
    [DllImport("gdi32.dll")]private static extern nint CreateRoundRectRgn(int x,int y,int right,int bottom,int w,int h);
    [DllImport("gdi32.dll")]private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")]private static extern nint CreateSolidBrush(uint color);
    [DllImport("user32.dll")]private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")]private static extern nint MonitorFromPoint(Point point,uint flags);
    [DllImport("shcore.dll")]private static extern int GetDpiForMonitor(nint monitor,int type,out uint x,out uint y);
    [StructLayout(LayoutKind.Sequential)]private struct Point{public int X,Y;}
    [DllImport("user32.dll")]private static extern nint CreatePopupMenu();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern bool AppendMenu(nint menu,uint flags,nuint id,string? label);
    [DllImport("user32.dll")]private static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")]private static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")]private static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")]private static extern uint TrackPopupMenu(nint menu,uint flags,int x,int y,int reserved,nint h,nint rect);
    [DllImport("user32.dll",EntryPoint="PostMessageW")]private static extern bool PostMessage(nint h,uint msg,nint w,nint l);
}
