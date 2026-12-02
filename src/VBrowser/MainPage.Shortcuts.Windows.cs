#if WINDOWS
using Microsoft.UI.Xaml.Input;
using VBrowser.Services;
using Windows.System;
namespace VBrowser;
public sealed partial class MainPage
{
    bool browserShortcutsInstalled;
    Platforms.Windows.WindowTabShortcut? windowTabShortcut;
    internal void InstallBrowserShortcuts()
    {
        if(browserShortcutsInstalled)return;
        var root=(Window?.Handler?.PlatformView as Microsoft.UI.Xaml.Window)?.Content as Microsoft.UI.Xaml.UIElement;
        root??=(Handler?.PlatformView as Microsoft.UI.Xaml.FrameworkElement)?.XamlRoot?.Content as Microsoft.UI.Xaml.UIElement;
        if(root is null)return;
        browserShortcutsInstalled = true;
        if(Window?.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativeWindow){
            windowTabShortcut=new(WinRT.Interop.WindowNative.GetWindowHandle(nativeWindow),
                ()=>Dispatcher.Dispatch(async()=>await NewTab()),()=>Navigation.ModalStack.Count==0);
            Window.Destroying+=(_,_)=>windowTabShortcut?.Dispose();
        }
        void Add(VirtualKey key, VirtualKeyModifiers modifiers)
        {
            var accelerator = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = key, Modifiers = modifiers };
            accelerator.Invoked += (_, args) => {
                args.Handled = true;
                Dispatcher.Dispatch(async () => await NativeIntegration.BrowserShortcut(this, key,
                    modifiers.HasFlag(VirtualKeyModifiers.Control), modifiers.HasFlag(VirtualKeyModifiers.Menu), modifiers.HasFlag(VirtualKeyModifiers.Shift)));
            };
            root.KeyboardAccelerators.Add(accelerator);
        }
        foreach (var key in new[] { VirtualKey.L, VirtualKey.T, VirtualKey.W, VirtualKey.R, VirtualKey.Tab }) Add(key, VirtualKeyModifiers.Control);
        Add(VirtualKey.Tab, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift);
        Add(VirtualKey.N, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift);
        Add(VirtualKey.D, VirtualKeyModifiers.Menu); Add(VirtualKey.Left, VirtualKeyModifiers.Menu); Add(VirtualKey.Right, VirtualKeyModifiers.Menu);
        Add(VirtualKey.F5, VirtualKeyModifiers.None);
        Add(VirtualKey.F6, VirtualKeyModifiers.None);
    }
}
#endif
