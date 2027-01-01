using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
namespace CakePet.Windows;

internal sealed partial class NativeMenu
{
    internal enum Symbol { None,Pet,Pat,Fish,Play,Camera,Home,Size,Switch,Clean,Gear,Moon,Sun,Pointer,Exit }
    public sealed record Item(string? Label,Action? Run=null,bool Enabled=true,bool Checked=false,IReadOnlyList<Item>? Children=null,bool Heading=false,Func<IReadOnlyList<Item>>? Lazy=null,Symbol Icon=Symbol.None,(byte[]? Pixels,int Size) Portrait=default);
    private static nint activeOwner;
    internal static bool IsOpen=>Interlocked.CompareExchange(ref activeOwner,0,0)!=0;
    internal static void CancelForRequest(){var owner=Interlocked.CompareExchange(ref activeOwner,0,0);if(owner!=0)PostMessage(owner,0x001F,0,0);}
    public static void Show(nint owner,IReadOnlyList<Item> items,Action<Action>? dispatch=null)
    {
        if(IsOpen)return;
        GetCursorPos(out var p);
        var actions=new List<Action?>();
        nint Build(IReadOnlyList<Item> list)
        {
            var menu=CreatePopupMenu();
            if(menu==0)throw new System.ComponentModel.Win32Exception();
            try
            {
                Fill(menu,list);
                return menu;
            }
            catch{DestroyMenu(menu);throw;}
        }
        void Fill(nint menu,IReadOnlyList<Item> list)
        {
            foreach(var item in list)
            {
                if(item.Label==null)
                {
                    if(AppendMenu(menu,0x800,0,null)&&font!=null)StyleLastItem(menu,item,0x800);
                    continue;
                }
                uint flags=(item.Enabled?0u:1u)|(item.Checked?8u:0u);
                nuint value;
                if(item.Lazy is {} lazy)
                {
                    var child=Build([new("正在读取…",Enabled:false)]);
                    value=(nuint)child;flags|=0x10;
                    pending[child]=()=>{
                        var next=lazy();
                        DeleteMenu(child,0,0x400);
                        Fill(child,next.Count==0?[new("暂无操作",Enabled:false)]:next);
                    };
                }
                else if(item.Children!=null){value=(nuint)Build(item.Children);flags|=0x10;}
                else{actions.Add(item.Run);value=(nuint)actions.Count;}
                // Keep native item strings for keyboard lookup and assistive technology.
                if(!AppendMenu(menu,flags,value,item.Label.Replace("&","&&")))
                {
                    if((flags&0x10)!=0)DestroyMenu((nint)value);
                    throw new System.ComponentModel.Win32Exception();
                }
                if(font!=null)StyleLastItem(menu,item,0);
            }
        }
        static void StyleLastItem(nint menu,Item item,uint type)
        {
            // Keep the native separator flag and native text. If the owner-draw
            // request fails Windows can still measure and draw the original row.
            var info=new MenuInfo{Size=(uint)Marshal.SizeOf<MenuInfo>(),Mask=0x120,Type=type|0x100,Data=(nuint)(rows.Count+1)};
            if(SetMenuItemInfoW(menu,(uint)(GetMenuItemCount(menu)-1),true,ref info))rows.Add(item);
        }
        nint root=0;uint chosen=0;
        try
        {
            Prepare(p);
            root=Build(items);SetForegroundWindow(owner);Interlocked.Exchange(ref activeOwner,owner);
            chosen=TrackPopupMenu(root,0x100|2,p.X,p.Y,0,owner,0);PostMessage(owner,0,0,0);
        }
        catch(Exception e){IpcLog.Write("menu",null,"open",0,e);}
        finally{Interlocked.Exchange(ref activeOwner,0);if(root!=0)DestroyMenu(root);font?.Dispose();font=null;pending.Clear();rows.Clear();}
        if(chosen>0&&chosen<=(uint)actions.Count&&actions[(int)chosen-1] is Action run){if(dispatch==null)run();else dispatch(run);}
    }

    private static readonly Dictionary<nint,Action> pending=[];
    private static readonly List<Item> rows=[];
    private static Font? font;
    private static float scale;
    private static bool dark,failed;
    private static void Prepare(Point cursor)
    {
        if(failed)return;
        try
        {
            var contrast=new Contrast{Size=(uint)Marshal.SizeOf<Contrast>()};
            if(SystemParametersInfoW(0x42,contrast.Size,ref contrast,0)&&(contrast.Flags&1)!=0)return;
            scale=GetDpiForMonitor(MonitorFromPoint(cursor,2),0,out uint dpi,out _)==0?Math.Clamp(dpi/96f,1,5):1;
            dark=Dark();
            font=new Font("Microsoft YaHei UI",14*scale,FontStyle.Regular,GraphicsUnit.Pixel);
        }
        catch{failed=true;}
    }
    internal static int MenuWidth(float dpiScale,float textWidth)=>
        (int)Math.Ceiling(Math.Clamp(textWidth+76*dpiScale,220*dpiScale,360*dpiScale));

    // Both the tray window and every pet window own popup menus. Windows
    // sends measurement to the owner, including during submenu expansion.
    internal static bool Handle(nint owner,uint msg,nint w,nint l)
    {
        if(msg is not (0x117 or 0x2b or 0x2c)||owner!=activeOwner)return false;
        try
        {
            if(msg==0x117)
            {
                if(pending.Remove(w,out var fill))fill();
                return false;
            }
            if(w!=0||l==0||font==null||Marshal.ReadInt32(l)!=1)return false;
            if(msg==0x2c)
            {
                var size=Marshal.PtrToStructure<Measure>(l);
                // Always write a usable minimum before doing any font work.
                size.Width=(uint)MenuWidth(scale,0);size.Height=(uint)Math.Ceiling(37*scale);
                Marshal.StructureToPtr(size,l,false);
                if(size.Data>0&&size.Data<=(nuint)rows.Count)
                {
                    var entry=rows[(int)size.Data-1];
                    if(entry.Label==null)size.Height=(uint)Math.Ceiling(9*scale);
                    else
                    {
                        using var canvas=Graphics.FromHwnd(0);
                        size.Width=(uint)MenuWidth(scale,canvas.MeasureString(entry.Label,font).Width);
                        if(entry.Heading)size.Height=(uint)Math.Ceiling(48*scale);
                    }
                    Marshal.StructureToPtr(size,l,false);
                }
                return true;
            }
            var draw=Marshal.PtrToStructure<Draw>(l);
            if(draw.Data==0||draw.Data>(nuint)rows.Count)return false;
            var row=rows[(int)draw.Data-1];
            bool hover=(draw.State&1)!=0&&row.Enabled;
            using var g=Graphics.FromHdc(draw.DC);
            var area=Rectangle.FromLTRB(draw.Left,draw.Top,draw.Right,draw.Bottom);
            PaintRow(g,area,row,hover,scale,dark,font);
            return true;
        }
        catch(Exception e){failed=true;IpcLog.Write("menu",null,"layout",0,e);return msg==0x2c;}
    }
    private static GraphicsPath Rounded(RectangleF r,float radius)
    {
        float d=2*radius;
        var path=new GraphicsPath();
        path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }

    internal static void PaintRow(Graphics g,Rectangle area,Item row,bool hover,float zoom,bool night,Font face)
    {
        var paper=night?Color.FromArgb(36,35,44):Color.FromArgb(255,253,251);
        var tint=row.Icon switch
        {
            Symbol.Pat=>Color.FromArgb(199,63,121),
            Symbol.Moon or Symbol.Fish or Symbol.Sun=>Color.FromArgb(195,97,24),
            Symbol.Home or Symbol.Pointer=>Color.FromArgb(13,135,107),
            Symbol.Camera or Symbol.Gear or Symbol.Size=>Color.FromArgb(51,110,193),
            Symbol.Clean=>Color.FromArgb(97,106,130),
            Symbol.Exit=>Color.FromArgb(200,50,65),
            _=>Color.FromArgb(119,79,196)
        };
        if(night)tint=Color.FromArgb(115+tint.R/2,115+tint.G/2,115+tint.B/2);
        if(!row.Enabled&&!row.Heading)tint=night?Color.Gray:Color.DarkGray;
        using var bg=new SolidBrush(paper);
        g.FillRectangle(bg,area);
        if(row.Label==null)
        {
            using var rule=new Pen(night?Color.FromArgb(69,67,80):Color.FromArgb(235,231,237),Math.Max(1,zoom));
            float y=area.Top+area.Height/2;
            g.DrawLine(rule,area.Left+14*zoom,y,area.Right-14*zoom,y);
            return;
        }
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
        if(hover||row.Heading)
        {
            var box=new RectangleF(area.X+4*zoom,area.Y+2*zoom,area.Width-8*zoom,area.Height-4*zoom);
            using var shape=Rounded(box,8*zoom);
            using var fill=new LinearGradientBrush(box,Color.FromArgb(night?52:34,tint),
                row.Heading?Color.FromArgb(34,246,142,177):Color.FromArgb(night?38:21,tint),0f);
            g.FillPath(fill,shape);
        }
        float cy=area.Top+area.Height*.5f,cx=area.Left+23*zoom;
        if(row.Icon!=Symbol.None||row.Checked)
        {
            float radius=(row.Heading?17:12)*zoom;
            var iconBox=new RectangleF(cx-radius,cy-radius,2*radius,2*radius);
            using var tile=Rounded(iconBox,8*zoom);
            using var shade=new SolidBrush(row.Heading?Color.FromArgb(205,255,255,255):Color.FromArgb(night?42:29,tint));
            g.FillPath(shade,tile);
            if(!row.Heading||!DrawPortrait(g,row,iconBox))
            {
                var old=g.Save();
                g.TranslateTransform(cx-10*zoom,cy-10*zoom);g.ScaleTransform(zoom,zoom);
                using var pen=new Pen(tint,1.65f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
                DrawSymbol(g,pen,row.Icon,row.Checked);
                g.Restore(old);
            }
        }
        using var ink=new SolidBrush(row.Heading||row.Icon==Symbol.Exit?tint:
            !row.Enabled?(night?Color.Gray:Color.DimGray):night?Color.WhiteSmoke:Color.FromArgb(46,41,57));
        using var format=new StringFormat{LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
        g.DrawString(row.Label,face,ink,new RectangleF(area.Left+46*zoom,area.Top,Math.Max(1,area.Width-70*zoom),area.Height),format);
    }

    private static unsafe bool DrawPortrait(Graphics g,Item item,RectangleF bounds)
    {
        var (pixels,n)=item.Portrait;
        if(pixels==null||n<=0||pixels.Length!=4L*n*n)return false;
        // Use the already rendered instance, pinned only for this paint call.
        fixed(byte* p=pixels)
        {
            using var image=new Bitmap(n,n,n*4,System.Drawing.Imaging.PixelFormat.Format32bppPArgb,(nint)p);
            g.DrawImage(image,bounds);
        }
        return true;
    }

    private static void DrawSymbol(Graphics g,Pen p,Symbol icon,bool check)
    {
        void Line(params PointF[] points)=>g.DrawLines(p,points);
        if(check){Line(new(4,10),new(8,14),new(16,6));return;}
        switch(icon)
        {
            case Symbol.Pet:
                Line(new(3,10),new(3,3),new(7,6),new(13,6),new(17,3),new(17,10));
                g.DrawArc(p,3,5,14,12,0,180);g.DrawLine(p,7,10,7,11);g.DrawLine(p,13,10,13,11);break;
            case Symbol.Pat:
                g.DrawBezier(p,4,10,0,15,5,18,10,14);g.DrawBezier(p,10,14,15,18,20,15,16,10);
                g.DrawBezier(p,4,10,8,5,12,5,16,10);
                foreach(var x in new[]{3,8,13,18})g.DrawLine(p,x,x is 3 or 18?6:3,x,x is 3 or 18?7:4);break;
            case Symbol.Fish:
                g.DrawEllipse(p,2,5,12,10);Line(new(14,9),new(18,6),new(18,14),new(14,11));g.DrawLine(p,6,9,6,9.5f);break;
            case Symbol.Play:Line(new(5,3),new(16,10),new(5,17),new(5,3));break;
            case Symbol.Camera:
                Line(new(2,7),new(6,7),new(8,4),new(12,4),new(14,7),new(18,7),new(18,16),new(2,16),new(2,7));g.DrawEllipse(p,7,8,6,6);break;
            case Symbol.Home:
                Line(new(2,9),new(10,2),new(18,9));Line(new(4,8),new(4,17),new(8,17),new(8,12),new(12,12),new(12,17),new(16,17),new(16,8));break;
            case Symbol.Size:
                Line(new(4,10),new(4,16),new(10,16));Line(new(10,4),new(16,4),new(16,10));g.DrawLine(p,5,15,15,5);break;
            case Symbol.Switch:
                g.DrawLine(p,3,6,17,6);g.DrawLine(p,3,14,17,14);g.DrawLine(p,7,4,7,8);g.DrawLine(p,13,12,13,16);break;
            case Symbol.Clean:
                Line(new(2,15),new(7,9),new(13,12),new(11,17),new(2,15));g.DrawLine(p,10,10,16,3);break;
            case Symbol.Gear:case Symbol.Sun:
                g.DrawEllipse(p,5,5,10,10);
                if(icon==Symbol.Gear)g.DrawEllipse(p,8,8,4,4);
                for(int i=0;i<8;i++)
                {
                    float a=i*MathF.PI/4,x=MathF.Cos(a),y=MathF.Sin(a),r=icon==Symbol.Sun?7:5;
                    g.DrawLine(p,10+r*x,10+r*y,10+8*x,10+8*y);
                }
                break;
            case Symbol.Moon:
                g.DrawBezier(p,8,3,-2,7,5,23,17,12);g.DrawBezier(p,17,12,10,14,6,8,8,3);break;
            case Symbol.Pointer:Line(new(3,3),new(7,17),new(10,11),new(17,9),new(3,3));g.DrawLine(p,11,12,16,17);break;
            case Symbol.Exit:g.DrawArc(p,3,3,14,14,-55,290);g.DrawLine(p,10,2,10,9);break;
        }
    }

    [StructLayout(LayoutKind.Sequential)]private struct MenuInfo
    {
        public uint Size,Mask,Type,State,Id;
        public nint Submenu,Checked,Unchecked;
        public nuint Data;
        public nint Text;
        public uint Length;
        public nint Bitmap;
    }
    [StructLayout(LayoutKind.Sequential)]private struct Measure{public uint Type,Id,Item,Width,Height;public nuint Data;}
    [StructLayout(LayoutKind.Sequential)]private struct Draw
    {
        public uint Type,Id,Item,Action,State;
        public nint Window,DC;
        public int Left,Top,Right,Bottom;
        public nuint Data;
    }
    [StructLayout(LayoutKind.Sequential)]private struct Contrast{public uint Size,Flags;public nint Scheme;}
    [DllImport("user32.dll")]private static extern bool SystemParametersInfoW(uint action,uint size,ref Contrast value,uint flags);
    [DllImport("user32.dll")]private static extern nint MonitorFromPoint(Point p,uint flags);
    [DllImport("shcore.dll")]private static extern int GetDpiForMonitor(nint monitor,int kind,out uint x,out uint y);
    [DllImport("user32.dll")]private static extern bool SetMenuItemInfoW(nint menu,uint item,bool byPosition,ref MenuInfo info);
    [DllImport("user32.dll")]private static extern int GetMenuItemCount(nint menu);
    [DllImport("user32.dll")]private static extern bool DeleteMenu(nint menu,uint item,uint flags);

    internal static bool Dark()
    {
        try
        {
            int mode=(int?)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\CakePet","ThemeMode",0)??0;
            return mode==2||mode==0&&Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0;
        }
        catch{return false;}
    }
    [StructLayout(LayoutKind.Sequential)]private struct Point{public int X,Y;}
    [DllImport("user32.dll")]private static extern nint CreatePopupMenu();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern bool AppendMenu(nint menu,uint flags,nuint id,string? label);
    [DllImport("user32.dll")]private static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")]private static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")]private static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")]private static extern uint TrackPopupMenu(nint menu,uint flags,int x,int y,int reserved,nint h,nint rect);
    [DllImport("user32.dll",EntryPoint="PostMessageW")]private static extern bool PostMessage(nint h,uint msg,nint w,nint l);
}
