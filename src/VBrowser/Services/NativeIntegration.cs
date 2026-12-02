using VBrowser.Core;
#if WINDOWS
using Microsoft.Web.WebView2.Core;
#endif

namespace VBrowser.Services;
internal static partial class NativeIntegration
{
    static readonly BindableProperty ZoomProperty = BindableProperty.CreateAttached("PageZoom", typeof(double), typeof(NativeIntegration), 1d);
    internal static double Zoom(WebView view) => (double)view.GetValue(ZoomProperty);
    internal static string Source(WebView view)
    {
#if WINDOWS
        return Core(view)?.Source ?? (view.Source as UrlWebViewSource)?.Url ?? "";
#else
        return (view.Source as UrlWebViewSource)?.Url ?? "";
#endif
    }
    internal static Task<double> ReadZoom(WebView view)
    {

        return Task.FromResult(Zoom(view));
    }
    internal static Task SetZoom(WebView view, double value)
    {
        var next = Math.Clamp(value, 0.25, 5);
#if WINDOWS
        if (view is Platforms.Windows.PdfWebView) return SetPdfZoom(view, next);
        throw new NotSupportedException("Use Ctrl+plus/minus, Ctrl+0 or Ctrl+mouse wheel for native website zoom.");
#elif ANDROID
        if (view.Handler?.PlatformView is Android.Webkit.WebView native) native.ZoomBy((float)(next / Zoom(view)));
        view.SetValue(ZoomProperty, next);
#endif
#if !WINDOWS
        return Task.CompletedTask;
#endif
    }
#if WINDOWS
    internal static Task ResetPdfZoom(WebView view, string documentUrl) => SetPdfZoom(view, 1);
    internal static CoreWebView2? Core(WebView? view) => view?.Handler?.PlatformView switch {
        Microsoft.UI.Xaml.Controls.WebView2 pdf => pdf.CoreWebView2,
        _ => null
    };
    static async Task SetPdfZoom(WebView view, double value)
    {
        var core = Core(view) ?? throw new InvalidOperationException("The PDF viewer is not ready yet.");
        var document = new LocalPdfFile(core.Source);
        var target = new UriBuilder(document.Url) { Fragment = "zoom=" + (value * 100).ToString("0", System.Globalization.CultureInfo.InvariantCulture) }.Uri.AbsoluteUri;
        var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reloading = false;
        void ReloadDocument() { if (!reloading) { reloading = true; core.Reload(); } }
        void SourceUpdated(CoreWebView2 sender, CoreWebView2SourceChangedEventArgs args) { if (core.Source == target) ReloadDocument(); }
        void Finished(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args) {
            if (!reloading || core.Source != target || args.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) return;
            if (args.IsSuccess) completed.TrySetResult(true); else completed.TrySetException(new InvalidOperationException("The PDF could not be loaded."));
        }
        core.SourceChanged += SourceUpdated; core.NavigationCompleted += Finished;
        try {
            if (core.Source == target) ReloadDocument(); else core.Navigate(target);
            await completed.Task.WaitAsync(TimeSpan.FromSeconds(30));
            view.SetValue(ZoomProperty, value);
        } finally { core.SourceChanged -= SourceUpdated; core.NavigationCompleted -= Finished; }
    }
#endif
    internal static async Task Attach(MainPage page, WebView view)
    {
#if WINDOWS
        if (view.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.WebView2 native) return;
        await native.EnsureCoreWebView2Async();
        var core = Core(view) ?? throw new InvalidOperationException("WebView2 initialization did not produce a browser.");
        _=Platforms.Windows.DownloadedPdfs.Scan(core.Profile.DefaultDownloadFolderPath);
        core.NavigationStarting+=(_,e)=>{
            var popup=popupDownloads.GetOrCreateValue(view);
            if(!popup.UserPopup||e.Uri=="about:blank")return;
            if(Uri.TryCreate(e.Uri,UriKind.Absolute,out var uri)&&BrowserPolicy.IsWeb(uri)){
                popup.DownloadLink|=uri.AbsolutePath.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)||(uri.AbsolutePath=="/url"&&(uri.IdnHost=="google.com"||uri.IdnHost.EndsWith(".google.com",StringComparison.OrdinalIgnoreCase)));
                if(Platforms.Windows.DownloadedPdfs.Find(e.Uri) is{} path){e.Cancel=true;popup.LocalRedirect=true;page.Dispatcher.Dispatch(async()=>{await page.OpenPdf(path,activate:view==page.Current);await page.CloseView(view);});}
            }
        };
        core.IsMuted = page.IsTabMuted(view);
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.Settings.IsGeneralAutofillEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.IsStatusBarEnabled = true;
        // Use one zoom path for menu, shortcut keys and Ctrl-wheel, instead of mixing
        // WebView's browser zoom with the separately controlled page scale.
        core.Settings.IsZoomControlEnabled = true;
        AttachStandardInteraction(page, view, native);
        ulong latestNavigation=0;
        core.NavigationStarting+=(_,e)=>{latestNavigation=e.NavigationId;page.NativeNavigationStarted(view);};
        core.NavigationCompleted+=(_,e)=>{
            if(e.NavigationId!=latestNavigation)return;
            page.NativeNavigationFinished(view,Platforms.Windows.NavigationFeedback.Failed(e));
        };
        var iconVersion=0;
        core.NavigationStarting+=(_,e)=>{if(!e.IsRedirected){iconVersion++;page.SetSiteIcon(view,null);}};
        core.FaviconChanged+=async(_,_)=>{
            var version=++iconVersion;page.SetSiteIcon(view,null);
            if(string.IsNullOrEmpty(core.FaviconUri))return;
            try{
                using var nativeStream=await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
                using var stream=nativeStream.AsStreamForRead();using var bytes=new MemoryStream();await stream.CopyToAsync(bytes);
                if(version==iconVersion&&page.ContainsView(view))page.SetSiteIcon(view,bytes.ToArray());
            }catch(Exception){/* No usable site icon: keep the neutral fallback. */}
        };
        core.Profile.PreferredColorScheme = page.Settings.Theme == "Dark" ? CoreWebView2PreferredColorScheme.Dark : page.Settings.Theme == "Light" ? CoreWebView2PreferredColorScheme.Light : CoreWebView2PreferredColorScheme.Auto;
        core.NavigationStarting += (_, e) => {
            core.ClearVirtualHostNameToFolderMapping("appdir");
            if (e.Uri != "about:blank" && !page.AllowsNavigation(view, e.Uri)) e.Cancel = true;
        };
        core.PermissionRequested += async (_, e) => {
            var deferral = e.GetDeferral();
            try {
                e.SavesInProfile = false;
                e.State = CoreWebView2PermissionState.Deny;
                if (view == page.Current && e.IsUserInitiated && BrowserPolicy.PermissionEligible(e.Uri, core.Source) &&
                    e.PermissionKind is CoreWebView2PermissionKind.Camera or CoreWebView2PermissionKind.Microphone or CoreWebView2PermissionKind.Geolocation &&
                    await page.Ask("Website permission", $"{new Uri(e.Uri).GetLeftPart(UriPartial.Authority)} requests {e.PermissionKind}."))
                    if (BrowserPolicy.PermissionEligible(e.Uri, core.Source) && view == page.Current) e.State = CoreWebView2PermissionState.Allow;
            } finally { deferral.Complete(); }
        };
        core.ServerCertificateErrorDetected += (_, e) => { e.Action = CoreWebView2ServerCertificateErrorAction.Cancel; page.Feedback("This website’s security certificate isn’t valid. The page was blocked."); };
        var linkIntent=new Platforms.Windows.LinkIntent();await linkIntent.Attach(core);
        core.NewWindowRequested += async (_, e) => {
            e.Handled = true;
            if (!e.IsUserInitiated) { page.Feedback("Unrequested popup blocked."); return; }
            var d = e.GetDeferral();
            try {
                if (e.Uri != "about:blank" && (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) || !BrowserPolicy.IsWeb(u))) return;
                var activate=linkIntent.TakeForeground();
                if(await Platforms.Windows.DownloadedPdfs.Open(page,e.Uri,core.Profile.DefaultDownloadFolderPath,activate:activate))return;
                var child = await page.NewTab("about:blank", false, activate:activate);
                if (child?.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.WebView2 childNative) { popupDownloads.GetOrCreateValue(child).UserPopup=true;await childNative.EnsureCoreWebView2Async(); e.NewWindow = childNative.CoreWebView2; }
            } finally { d.Complete(); }
        };
        // Keep WebView2's authenticated download stream; use the configured destination and
        // app-owned actions so opening a folder transfers foreground activation correctly.
        core.DownloadStarting += async (_, e) => await Platforms.Windows.BrowserDownloads.Start(page,e,sourceView:view);
        Platforms.Windows.BrowserDownloads.Attach(page, view, native, core);
#if DEBUG
#endif
#elif ANDROID
        if (view.Handler is not Microsoft.Maui.Handlers.WebViewHandler handler) return;
        var native = handler.PlatformView;
        native.FocusChange+=(_,args)=>{if(args.HasFocus)page.PageReceivedFocus(view);};
        Platforms.Android.LinkMenu.Attach(native,async url=>{if(page.AndroidViewAvailable(view))await page.NewTab(url,activate:false);});
        native.Settings.AllowFileAccess = false;
        native.Settings.AllowContentAccess = true; // Native picker content URIs for HTML file inputs.
        native.Settings.MixedContentMode = Android.Webkit.MixedContentHandling.NeverAllow;
        native.Settings.JavaScriptCanOpenWindowsAutomatically = false;
        native.Settings.SetSupportMultipleWindows(true);
        native.Settings.DomStorageEnabled = true;
        native.Settings.SafeBrowsingEnabled = true;
        native.Settings.SetSupportZoom(true);
        native.Settings.BuiltInZoomControls = true;
        native.Settings.DisplayZoomControls = false;
        Android.Webkit.CookieManager.Instance?.SetAcceptCookie(true);
        Android.Webkit.CookieManager.Instance?.SetAcceptThirdPartyCookies(native, false);
        var printToken = Guid.NewGuid().ToString("N");
        native.SetWebChromeClient(new Platforms.Android.BrowserChrome(handler, page, view, printToken));
        native.SetWebViewClient(new Platforms.Android.BrowserClient(handler, page, view, printToken));
        native.SetDownloadListener(new Platforms.Android.BrowserDownloads(page));
#endif
    }
    internal static async Task SetMuted(WebView view, bool muted)
    {
#if WINDOWS
        if (Core(view) is not { } core) throw new InvalidOperationException("This tab is not ready yet.");
        core.IsMuted = muted;
#else
        await Task.CompletedTask;
        throw new NotSupportedException("Per-tab audio muting is currently available on Windows.");
#endif
    }

    internal static void Stop(WebView view)
    {
#if WINDOWS
        Core(view)?.Stop();
#elif ANDROID
        (view.Handler?.PlatformView as Android.Webkit.WebView)?.StopLoading();
#endif
    }
    internal static void Dispose(WebView view)
    {
#if WINDOWS
        Stop(view);
        (view.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.WebView2)?.Close();
#elif ANDROID
        // MAUI 10.0.0 disconnects clients and calls StopLoading. Do this while the
        // native view is still alive, then destroy it exactly once.
        if (view.Handler?.PlatformView is Android.Webkit.WebView native) {
            Platforms.Android.WebsiteFilePicker.Cancel(native);
            try {
                if (native.Parent is Android.Views.ViewGroup parent) parent.RemoveView(native);
                native.SetDownloadListener(null);
                view.Handler?.DisconnectHandler();
            }
            catch (Exception) { /* A failed renderer can already be disconnecting. */ }
            finally { try { native.Destroy(); } catch (Exception) { } }
        }
#endif
    }
    internal static Task Downloads(MainPage page, WebView? view)
    {
#if WINDOWS
        return Platforms.Windows.BrowserDownloads.Show(page);
#elif ANDROID
        return Platforms.Android.BrowserDownloads.Show(page);
#else
        return Task.CompletedTask;
#endif
    }
    internal static async Task Clear(WebView view, string kind)
    {
#if WINDOWS
        if (Core(view) is { } core) {
            var kinds = kind switch { "Cookies" => CoreWebView2BrowsingDataKinds.Cookies, "Cache" => CoreWebView2BrowsingDataKinds.DiskCache, "Site storage" => CoreWebView2BrowsingDataKinds.AllDomStorage, _ => CoreWebView2BrowsingDataKinds.AllProfile };
            await core.Profile.ClearBrowsingDataAsync(kinds);
        }
#elif ANDROID
        if (kind is "All" or "Cookies" && Android.Webkit.CookieManager.Instance is { } cookies) {
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            cookies.RemoveAllCookies(new CookieRemoval(completion));
            await completion.Task;
            cookies.Flush();
        }
        if (kind is "All" or "Cache") (view.Handler?.PlatformView as Android.Webkit.WebView)?.ClearCache(true);
        if (kind is "All" or "Site storage") Android.Webkit.WebStorage.Instance?.DeleteAllData();
        if (kind == "All") Android.Webkit.GeolocationPermissions.Instance?.ClearAll();
        await Task.CompletedTask;
#endif
    }
#if ANDROID
    sealed class CookieRemoval(TaskCompletionSource<bool> completion) : Java.Lang.Object, Android.Webkit.IValueCallback
    {
        public void OnReceiveValue(Java.Lang.Object? value) => completion.TrySetResult(true);
    }
#endif
    internal static void Fullscreen(MainPage page, bool enabled)
    {
#if WINDOWS
        if (page.Window.Handler?.PlatformView is Microsoft.UI.Xaml.Window native) native.AppWindow.SetPresenter(enabled ? Microsoft.UI.Windowing.AppWindowPresenterKind.FullScreen : Microsoft.UI.Windowing.AppWindowPresenterKind.Default);
#elif ANDROID
        var window = Platform.CurrentActivity?.Window;
        if (window is not null) { if (enabled) window.AddFlags(Android.Views.WindowManagerFlags.Fullscreen); else window.ClearFlags(Android.Views.WindowManagerFlags.Fullscreen); }
#endif
    }
    internal static string Diagnostics(WebView? view)
    {
#if WINDOWS
        return "WebView2 " + Core(view)?.Environment.BrowserVersionString;
#elif ANDROID
        return "Android WebView " + Android.Webkit.WebView.CurrentWebViewPackage?.VersionName;
#else
        return "";
#endif
    }
}
