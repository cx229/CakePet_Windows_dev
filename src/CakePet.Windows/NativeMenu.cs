using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
namespace CakePet.Windows;

internal sealed class NativeMenu
{
    public sealed record Item(string? Label,Action? Run=null,bool Enabled=true,bool Checked=false,IReadOnlyList<Item>? Children=null,bool Heading=false,Func<IReadOnlyList<Item>>? Lazy=null);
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
                if(item.Label==null){AppendMenu(menu,0x800,0,null);continue;}
                uint flags=(item.Enabled&&item.Label!=null?0u:1u)|(item.Checked?8u:0u);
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
                if(font!=null)
                {
                    rows.Add(item);
                    var info=new MenuInfo{Size=(uint)Marshal.SizeOf<MenuInfo>(),Mask=0x120,Type=0x100,Data=(nuint)rows.Count};
                    SetMenuItemInfoW(menu,(uint)(GetMenuItemCount(menu)-1),true,ref info);
                }
            }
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
        (int)Math.Ceiling(Math.Clamp(textWidth+64*dpiScale,220*dpiScale,360*dpiScale));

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
                    using var canvas=Graphics.FromHwnd(0);
                    var label=rows[(int)size.Data-1].Label;
                    size.Width=(uint)MenuWidth(scale,canvas.MeasureString(label,font).Width);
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
            using var bg=new SolidBrush(dark?Color.FromArgb(38,39,44):Color.FromArgb(255,253,251));
            g.FillRectangle(bg,area);
            g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
            if(hover||row.Heading)
            {
                using var fill=new SolidBrush(dark?Color.FromArgb(65,58,77):Color.FromArgb(245,235,255));
                g.FillRectangle(fill,Rectangle.Inflate(area,-(int)(3*scale),-(int)(2*scale)));
            }
            using var ink=new SolidBrush(row.Heading?(dark?Color.Plum:Color.Indigo):
                !row.Enabled?(dark?Color.Gray:Color.DimGray):dark?Color.WhiteSmoke:Color.FromArgb(46,41,57));
            using var format=new StringFormat{LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
            g.DrawString(row.Label,font,ink,new RectangleF(area.Left+32*scale,area.Top,area.Width-58*scale,area.Height),format);
            if(row.Checked)
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using var pen=new Pen(ink,2*scale);
                float x=area.Left+10*scale,y=area.Top+area.Height/2;
                g.DrawLines(pen,new PointF[]{new(x,y),new(x+4*scale,y+4*scale),new(x+12*scale,y-5*scale)});
            }
            return true;
        }
        catch(Exception e){failed=true;IpcLog.Write("menu",null,"layout",0,e);return msg==0x2c;}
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
