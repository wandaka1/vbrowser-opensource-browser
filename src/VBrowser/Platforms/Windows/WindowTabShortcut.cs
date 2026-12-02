using System.Runtime.InteropServices;
namespace VBrowser.Platforms.Windows;

// WebView's focused native input host can consume Ctrl+T before XAML receives it.
// Observe only this UI thread and foreground browser window, never other apps.
internal sealed class WindowTabShortcut:IDisposable
{
    readonly nint window;readonly Action open;readonly Func<bool> enabled;readonly HookProc callback;nint hook;
    internal WindowTabShortcut(nint window,Action open,Func<bool> enabled){this.window=window;this.open=open;this.enabled=enabled;callback=Handle;hook=SetWindowsHookEx(3,callback,0,GetCurrentThreadId());}
    nint Handle(int code,nuint removed,nint pointer){
        if(code>=0&&removed==1&&pointer!=0&&GetAncestor(GetForegroundWindow(),2)==window){
            var message=Marshal.PtrToStructure<Message>(pointer);
            if(message.Id==0x100&&message.Key==0x54&&GetKeyState(0x11)<0&&GetKeyState(0x10)>=0&&GetKeyState(0x12)>=0&&enabled()){
                var repeat=(message.Flags.ToInt64()&(1L<<30))!=0;
                message.Id=0;Marshal.StructureToPtr(message,pointer,false);
                if(!repeat)open();
            }
        }
        return CallNextHookEx(hook,code,removed,pointer);
    }
    public void Dispose(){if(hook!=0){UnhookWindowsHookEx(hook);hook=0;}GC.KeepAlive(callback);}
    [StructLayout(LayoutKind.Sequential)]struct Message{public nint Window;public uint Id;public nuint Key;public nint Flags;public uint Time;public int X,Y;public uint Private;}
    delegate nint HookProc(int code,nuint removed,nint message);
    [DllImport("user32.dll",SetLastError=true)]static extern nint SetWindowsHookEx(int id,HookProc callback,nint module,uint thread);
    [DllImport("user32.dll")]static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")]static extern nint CallNextHookEx(nint hook,int code,nuint removed,nint message);
    [DllImport("user32.dll")]static extern short GetKeyState(int key);
    [DllImport("user32.dll")]static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]static extern nint GetAncestor(nint window,uint flags);
    [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
}
