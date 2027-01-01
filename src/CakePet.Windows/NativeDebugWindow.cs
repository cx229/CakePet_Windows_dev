using System.Runtime.InteropServices;
using CakePet.Core;
namespace CakePet.Windows;

// Native, draggable diagnostic window. The text stays readable and can be selected.
internal sealed class NativeDebugWindow
{
    private nint hwnd,edit;
    private static readonly Dictionary<nint,NativeDebugWindow> windows=new();
    private static readonly WndProc Procedure=Dispatch;
    private static readonly nint module=GetModuleHandle(null);
    private static bool registered;
    private readonly string title;
    public event EventHandler? Closed;
    public NativeDebugWindow(string name)
    {
        title=name+" · 实时调试";
        if(!registered)
        {
            var cls=new WindowClass{Size=(uint)Marshal.SizeOf<WindowClass>(),Procedure=Marshal.GetFunctionPointerForDelegate(Procedure),Instance=module,ClassName="CakePet.NativeDebug",Cursor=LoadCursor(0,(nint)32512),Background=(nint)6};
            if(RegisterClassEx(ref cls)==0)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            registered=true;
        }
        hwnd=CreateWindowEx(0x80|8,"CakePet.NativeDebug",title,0x00CF0000,100,100,530,590,0,0,module,0);
        if(hwnd==0)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        windows.Add(hwnd,this);
        edit=CreateWindowEx(0x200,"EDIT","",0x50000000|0x0004|0x0800|0x0040|0x00200000,0,0,500,550,hwnd,0,module,0);
        if(edit==0){Close();throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());}
        SendMessage(edit,0x30,GetStockObject(17),1);
        Resize();
    }
    private void Resize(){if(edit!=0&&GetClientRect(hwnd,out var r))MoveWindow(edit,0,0,r.Right,r.Bottom,true);}
    private static nint Dispatch(nint h,uint msg,nint w,nint l)
    {
        if(windows.TryGetValue(h,out var instance))
        {
            if(msg==5)instance.Resize();
            if(msg==0x10){instance.Close();return 0;}
            if(msg==2){windows.Remove(h);instance.hwnd=0;instance.Closed?.Invoke(instance,EventArgs.Empty);}
        }
        return DefWindowProc(h,msg,w,l);
    }
    public void Show(){if(hwnd!=0)ShowWindow(hwnd,5);}
    public void Close(){if(hwnd!=0)DestroyWindow(hwnd);}
    private string? displayedText;
    public void Refresh(PetDebugSnapshot snapshot)
    {
        var text=snapshot.ToText(includeSystemVariables:false).Replace("\n","\r\n");
        if(edit==0||text==displayedText)return;
        // Preserve scroll and selection while a user reads or copies changing values.
        int first=(int)SendMessage(edit,0x00CE,0,0);var selection=(long)SendMessage(edit,0x00B0,0,0);
        SetWindowText(edit,text);displayedText=text;
        SendMessage(edit,0x00B1,(nint)(selection&0xffff),(nint)((selection>>16)&0xffff));
        int now=(int)SendMessage(edit,0x00CE,0,0);SendMessage(edit,0x00B6,0,(nint)(first-now));
    }
    [StructLayout(LayoutKind.Sequential)]private struct Rect{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct WindowClass
    {public uint Size,Style;public nint Procedure;public int ClassExtra,WindowExtra;public nint Instance,Icon,Cursor,Background;[MarshalAs(UnmanagedType.LPWStr)]public string? MenuName;[MarshalAs(UnmanagedType.LPWStr)]public string ClassName;public nint SmallIcon;}
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]private delegate nint WndProc(nint h,uint msg,nint w,nint l);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern ushort RegisterClassEx(ref WindowClass cls);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern nint CreateWindowEx(uint ex,string cls,string title,uint style,int x,int y,int w,int h,nint parent,nint menu,nint module,nint param);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern nint DefWindowProc(nint h,uint msg,nint w,nint l);
    [DllImport("user32.dll",EntryPoint="LoadCursorW")]private static extern nint LoadCursor(nint h,nint id);
    [DllImport("user32.dll")]private static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll")]private static extern bool ShowWindow(nint h,int cmd);
    [DllImport("user32.dll")]private static extern bool GetClientRect(nint h,out Rect r);
    [DllImport("user32.dll")]private static extern bool MoveWindow(nint h,int x,int y,int w,int height,bool repaint);
    [DllImport("user32.dll",EntryPoint="SetWindowTextW",CharSet=CharSet.Unicode)]private static extern bool SetWindowText(nint h,string text);
    [DllImport("user32.dll",EntryPoint="SendMessageW")]private static extern nint SendMessage(nint h,uint msg,nint w,nint l);
    [DllImport("gdi32.dll")]private static extern nint GetStockObject(int id);
}
