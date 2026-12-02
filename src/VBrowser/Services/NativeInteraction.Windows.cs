#if WINDOWS
using Microsoft.Web.WebView2.Core;
using Microsoft.UI.Xaml.Input;

using Windows.System;
using Windows.UI.Core;

namespace VBrowser.Services;
internal static partial class NativeIntegration
{
    sealed class PopupDownload {internal bool UserPopup,DownloadLink,LocalRedirect;}
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WebView,PopupDownload> popupDownloads=new();
    internal static bool ConsumeLocalPdfRedirect(WebView view){var state=popupDownloads.GetOrCreateValue(view);var redirected=state.LocalRedirect;state.LocalRedirect=false;return redirected;}
    internal static bool IsDownloadPopup(WebView view)=>popupDownloads.GetOrCreateValue(view) is {UserPopup:true,DownloadLink:true};

    static bool Down(VirtualKey key) => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
    sealed class InputState { internal bool Attached; }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WebView, InputState> inputStates = new();
    static void AttachStandardInteraction(MainPage page, WebView view, Microsoft.UI.Xaml.Controls.WebView2 native)
    {
        var state = inputStates.GetOrCreateValue(view);
        if (state.Attached) return;
        state.Attached = true;
        var core = native.CoreWebView2;
        native.GotFocus += (_, _) => page.PageReceivedFocus(view);
        native.AddHandler(Microsoft.UI.Xaml.UIElement.KeyDownEvent, new Microsoft.UI.Xaml.Input.KeyEventHandler((_, args) => {
            if (args.Handled) return;
            var ctrl = Down(VirtualKey.Control); var alt = Down(VirtualKey.Menu); var shift = Down(VirtualKey.Shift);
            if (!IsBrowserShortcut(args.Key, ctrl, alt,shift)) return;
            args.Handled = true;
            page.Dispatcher.Dispatch(async () => { if (view == page.Current) await BrowserShortcut(page, args.Key, ctrl, alt, shift); });
        }), true);
        page.InstallBrowserShortcuts();
    }
    internal static bool IsBrowserShortcut(VirtualKey key, bool ctrl, bool alt,bool shift=false) =>
        (ctrl&&shift&&key==VirtualKey.N)||
        key is VirtualKey.F5 or VirtualKey.F6 || (alt && key is VirtualKey.D or VirtualKey.Left or VirtualKey.Right) ||
        (ctrl && key is VirtualKey.L or VirtualKey.T or VirtualKey.W or VirtualKey.Tab or VirtualKey.R);
    internal static async Task BrowserShortcut(MainPage page, VirtualKey key, bool ctrl, bool alt, bool shift)
    {
        if(ctrl&&shift&&key==VirtualKey.N)await Incognito.Open(page);
        else if (ctrl && key == VirtualKey.T) await page.NewTab();
        else if (ctrl && key == VirtualKey.W) await page.CloseTab();
        else if (ctrl && key == VirtualKey.Tab) page.CycleTab(shift);
        else if (ctrl && key == VirtualKey.L || alt && key == VirtualKey.D || key == VirtualKey.F6) page.FocusAddress();
        else if (key == VirtualKey.F5 || ctrl && key == VirtualKey.R) await page.ReloadPage();
        else if (alt && key == VirtualKey.Left && page.Current?.CanGoBack == true) page.Current.GoBack();
        else if (alt && key == VirtualKey.Right && page.Current?.CanGoForward == true) page.Current.GoForward();
        else if (ctrl && key is VirtualKey.Number0 or VirtualKey.NumberPad0) await page.ChangeZoom(0, true);
        else if (ctrl && (key == VirtualKey.Add || (int)key == 187)) await page.ChangeZoom(1);
        else if (ctrl && (key == VirtualKey.Subtract || (int)key == 189)) await page.ChangeZoom(-1);
    }
}
#endif
