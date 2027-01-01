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
        var actions=new List<Action?>();
        nint Build(IReadOnlyList<Item> list)
        {
            var menu=CreatePopupMenu();
            if(menu==0)throw new System.ComponentModel.Win32Exception();
            try
            {
            foreach(var item in list)
            {
                if(item.Label==null){AppendMenu(menu,0x800,0,null);continue;}
                uint flags=(item.Enabled&&item.Label!=null?0u:1u)|(item.Checked?8u:0u);
                nuint value;
                if(item.Children!=null){value=(nuint)Build(item.Children);flags|=0x10;}
                else{actions.Add(item.Run);value=(nuint)actions.Count;}
                // Keep native item strings for keyboard lookup and assistive technology.
                if(!AppendMenu(menu,flags,value,item.Label.Replace("&","&&")))
                {
                    if(item.Children!=null)DestroyMenu((nint)value);
                    throw new System.ComponentModel.Win32Exception();
                }
            }
            return menu;
            }
            catch{DestroyMenu(menu);throw;}
        }
        nint root=0;uint chosen=0;
        try
        {
            root=Build(items);SetForegroundWindow(owner);Interlocked.Exchange(ref activeOwner,owner);
            chosen=TrackPopupMenu(root,0x100|2,p.X,p.Y,0,owner,0);PostMessage(owner,0,0,0);
        }
        catch(Exception e){IpcLog.Write("menu",null,"open",0,e);}
        finally{Interlocked.Exchange(ref activeOwner,0);if(root!=0)DestroyMenu(root);}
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
    [StructLayout(LayoutKind.Sequential)]private struct Point{public int X,Y;}
    [DllImport("user32.dll")]private static extern nint CreatePopupMenu();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern bool AppendMenu(nint menu,uint flags,nuint id,string? label);
    [DllImport("user32.dll")]private static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")]private static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")]private static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")]private static extern uint TrackPopupMenu(nint menu,uint flags,int x,int y,int reserved,nint h,nint rect);
    [DllImport("user32.dll",EntryPoint="PostMessageW")]private static extern bool PostMessage(nint h,uint msg,nint w,nint l);
}
