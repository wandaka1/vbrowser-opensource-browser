using VBrowser.Core;
using VBrowser.Services;
namespace VBrowser;
public sealed partial class MainPage
{
    sealed class AddressState
    {
        public string? Draft;
        public bool AddressFocus;
        public int Cursor, Selection;
    }
    readonly Dictionary<Guid, AddressState> addressStates = [];
    bool syncingAddress;
    bool restoringAddressFocus;


    AddressState AddressStateFor(TabState tab)
    {
        if (!addressStates.TryGetValue(tab.Id, out var state)) addressStates[tab.Id] = state = new();
        return state;
    }
    void SetAddressText(string text)
    {
        syncingAddress = true;
        try { address.Text = text; } finally { syncingAddress = false; }
    }
    void UpdateAddressFromNavigation(TabState tab, string text)
    {
        if (tabs.Active == tab && AddressStateFor(tab).Draft is null) SetAddressText(DisplayAddress(text));
    }
    string DisplayAddress(string url)
    {
        if (Desktop || address.IsFocused) return url;
        return DownloadPolicy.SiteAddress(url);
    }
    void RestoreTabFocus(TabState tab)
    {
        var state = AddressStateFor(tab);
        Dispatcher.Dispatch(() => {
            if (tabs.Active != tab || Navigation.ModalStack.Count > 0) return;
            if (state.AddressFocus || tab.Url.Length == 0) {
                restoringAddressFocus = true;
                try {
                    address.Focus();
                    address.CursorPosition = Math.Min(state.Cursor, address.Text?.Length ?? 0);
                    address.SelectionLength = Math.Min(state.Selection, (address.Text?.Length ?? 0) - address.CursorPosition);
                } finally { restoringAddressFocus = false; }
            }
            else FocusPage(views[tab.Id]);
        });
    }
    internal void PageReceivedFocus(WebView view)
    {
        if(tabs.Active is not{} tab)return;
        if(view!=Current){RestoreTabFocus(tab);return;}
        AddressStateFor(tab).AddressFocus = false;
    }
    void FocusPage(WebView view)
    {
        if (view != Current) return;
#if WINDOWS
        if (view.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.WebView2 pdf) pdf.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
#else
        view.Focus();
#endif
    }
    internal void RememberSiteZoom(WebView view, string url, double value) => UpdateZoomIndicator(view);
    internal void UpdateZoomIndicator(WebView? view)
    {
#if WINDOWS
        if (view != Current || view is null) return;
        var pdfTab = view is Platforms.Windows.PdfWebView;
        zoomShortcut.IsVisible = pdfTab; zoomGlyph.IsVisible = pdfTab;
        if (!pdfTab) return;
        var value = NativeIntegration.Zoom(view);
        var custom = Math.Abs(value - 1) > 0.005;
        zoomShortcut.Text = custom ? value.ToString("P0") : "";
        zoomShortcut.WidthRequest = custom ? 48 : 28;
        zoomGlyph.IsVisible = !custom;
        ToolTipProperties.SetText(zoomShortcut, "Zoom " + value.ToString("P0"));
#endif
    }
    internal void CycleTab(bool backwards)
    {
        if (tabs.Tabs.Count > 0) Select(tabs.Tabs[(tabs.Tabs.IndexOf(tabs.Active!) + (backwards ? tabs.Tabs.Count - 1 : 1)) % tabs.Tabs.Count]);
    }
}
