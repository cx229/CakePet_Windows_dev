using CakePet.Core;
using System.Runtime.InteropServices;

namespace CakePet.Windows;

// One optional raw mouse sink for the entire resident host. No hook, input
// interception, pointer history or per-pet subscription. Coalesce within a tick.
internal sealed class MouseInput:IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Device { public ushort Page,Usage; public uint Flags; public nint Target; }
    [DllImport("user32.dll",SetLastError=true)]
    private static extern bool RegisterRawInputDevices(ref Device device,uint count,uint size);
    [DllImport("user32.dll")]
    private static extern unsafe uint GetRawInputData(nint input,uint command,byte* data,ref uint size,uint headerSize);
    private NativeLayer? source;
    private bool requested;
    private MouseCue pending;
    private Action<Point>? captured;
    public void Capture(Action<Point>? receiver)
    {
        captured=receiver;
        if(receiver!=null)Enable(true);
    }

    public void Enable(bool enabled)
    {
        enabled|=captured!=null;
        if(enabled==requested)return;
        if(!enabled){Dispose();return;}
        requested=true;
        var candidate=new NativeLayer();
        var device=new Device{Page=1,Usage=2,Flags=0x100,Target=candidate.Handle};
        if(!RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf<Device>()))
        {
            var error=Marshal.GetLastWin32Error();
            candidate.Dispose();
            IpcLog.Write("host",null,"mouse-input",0,new System.ComponentModel.Win32Exception(error));
            return; // Following via GetCursorPos still works.
        }
        source=candidate;
        source.RawInput+=Read;
    }

    private unsafe void Read(nint input)
    {
        int header=8+2*IntPtr.Size;
        byte* data=stackalloc byte[64];
        uint bytes=64;
        var n=GetRawInputData(input,0x10000003,data,ref bytes,(uint)header);
        if(n==uint.MaxValue||n<header+8||*(uint*)data!=0)return;
        // RAWMOUSE.lLastX/Y are relative device counts, not desktop pixels.
        // Forward only during an active grab. Absolute tablets use normal movement.
        if(captured!=null&&n>=header+20&&(*(ushort*)(data+header)&1)==0){
            int x=*(int*)(data+header+12),y=*(int*)(data+header+16);
            if(x!=0||y!=0)captured(new Point(x,y));
        }
        ushort buttons=*(ushort*)(data+header+4);
        if((buttons&1)!=0)pending=MouseCue.Left;
        else if((buttons&4)!=0)pending=MouseCue.Right;
        else if((buttons&0x400)!=0&&pending==MouseCue.None)
            pending=*(short*)(data+header+6)>0?MouseCue.WheelUp:MouseCue.WheelDown;
    }

    public MouseCue Take(){var cue=pending;pending=MouseCue.None;return cue;}
    public void Dispose()
    {
        captured=null;
        requested=false;
        pending=MouseCue.None;
        if(source==null)return;
        var device=new Device{Page=1,Usage=2,Flags=1};
        RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf<Device>());
        source.RawInput-=Read;
        source.Dispose();
        source=null;
    }
}
