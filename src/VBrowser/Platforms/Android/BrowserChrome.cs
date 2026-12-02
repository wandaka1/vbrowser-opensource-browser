using Android.Webkit;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using VBrowser.Core;
using NativeView = Android.Webkit.WebView;
namespace VBrowser.Platforms.Android;
public sealed class BrowserChrome(WebViewHandler handler, MainPage page, Microsoft.Maui.Controls.WebView mauiView, string printToken) : MauiWebChromeClient(handler)
{
    public override void OnReceivedTitle(NativeView? view, string? title)
    {
        if (!page.AndroidViewAvailable(mauiView)) return;
        base.OnReceivedTitle(view, title); page.SetTabTitle(mauiView, title);
    }
    public override void OnReceivedIcon(NativeView? view, global::Android.Graphics.Bitmap? icon)
    {
        if (!page.AndroidViewAvailable(mauiView)) return;
        base.OnReceivedIcon(view, icon); page.SetTabIcon(mauiView, icon);
    }
    public override bool OnShowFileChooser(NativeView? view, IValueCallback? filePathCallback, FileChooserParams? fileChooserParams)
    {
        if (filePathCallback is null) return false;
        if (view is null || fileChooserParams is null || !page.AndroidViewAvailable(mauiView) || mauiView != page.Current ||
            Microsoft.Maui.ApplicationModel.Platform.CurrentActivity is not MainActivity activity) {
            filePathCallback.OnReceiveValue(null); return true;
        }
        if (!WebsiteFilePicker.Open(activity, view, filePathCallback, fileChooserParams, () => mauiView == page.Current))
            page.Feedback("Unable to open the Android file picker. Check that the Files app is enabled.");
        return true;
    }

    public override bool OnJsPrompt(NativeView? view, string? url, string? message, string? defaultValue, JsPromptResult? result)
    {
        if (message != "vbrowser-print:" + printToken) return base.OnJsPrompt(view, url, message, defaultValue, result);
        result?.Cancel();
        if (mauiView == page.Current && BrowserPolicy.PermissionEligible(url ?? "", view?.Url)) _ = Print();
        return true;
        async Task Print() {
            if (await page.Ask("Print page", "This website requests the Android print preview.") && mauiView == page.Current && BrowserPolicy.PermissionEligible(url ?? "", view?.Url))
                await new Services.NativeBrowserService().PrintAsync(mauiView);
        }
    }
    public override async void OnPermissionRequest(PermissionRequest? request)
    {
        if (request is null) return;
        var origin = request.Origin?.ToString() ?? "";
        if (!page.AndroidViewAvailable(mauiView) || mauiView != page.Current || !BrowserPolicy.PermissionEligible(origin, handler.PlatformView.Url)) { request.Deny(); return; }
        try {
            var allowed = new List<string>();
            foreach (var resource in request.GetResources() ?? [])
            {
                if (resource != PermissionRequest.ResourceVideoCapture && resource != PermissionRequest.ResourceAudioCapture) continue;
                if (!await page.Ask("Website permission", $"{origin} requests {(resource == PermissionRequest.ResourceVideoCapture ? "camera" : "microphone")}.")) continue;
                var granted = resource == PermissionRequest.ResourceVideoCapture ? await Permissions.RequestAsync<Permissions.Camera>() : await Permissions.RequestAsync<Permissions.Microphone>();
                if (granted == PermissionStatus.Granted) allowed.Add(resource);
            }
            if (allowed.Count > 0 && mauiView == page.Current && BrowserPolicy.PermissionEligible(origin, handler.PlatformView.Url)) request.Grant(allowed.ToArray()); else request.Deny();
        } catch { request.Deny(); }
    }
    public override async void OnGeolocationPermissionsShowPrompt(string? origin, GeolocationPermissions.ICallback? callback)
    {
        bool allow = false;
        try { allow = mauiView == page.Current && BrowserPolicy.PermissionEligible(origin ?? "", handler.PlatformView.Url) && await page.Ask("Location", $"{origin} requests location.") && await Permissions.RequestAsync<Permissions.LocationWhenInUse>() == PermissionStatus.Granted && BrowserPolicy.PermissionEligible(origin ?? "", handler.PlatformView.Url); }
        finally { callback?.Invoke(origin, allow, false); }
    }
    public override bool OnCreateWindow(NativeView? view, bool isDialog, bool isUserGesture, global::Android.OS.Message? resultMsg)
    {
        if (!page.AndroidViewAvailable(mauiView)) return false;
        if (!isUserGesture || resultMsg?.Obj is not NativeView.WebViewTransport transport) { page.Feedback("Unrequested popup blocked."); return false; }
        _ = Create(); return true;
        async Task Create()
        {
            try {
                // Explicit long-press actions have their own background-tab path.
                var child = await page.NewTab("", false, activate: true);
                if (child?.Handler?.PlatformView is NativeView native) {
                    transport.WebView = native; resultMsg.SendToTarget();
                } else { resultMsg.SendToTarget(); page.Feedback("The popup could not open. Close a tab and try again."); }
            }
            catch (Exception) { resultMsg.SendToTarget(); page.Feedback("The sign-in window could not initialize. Please try again."); }
        }
    }
    public override void OnCloseWindow(NativeView? window) { if (window == handler.PlatformView) _ = page.CloseView(mauiView); }
}
public sealed class BrowserClient(WebViewHandler handler, MainPage page, Microsoft.Maui.Controls.WebView mauiView, string printToken) : MauiWebViewClient(handler)
{
    public override void DoUpdateVisitedHistory(NativeView? view, string? url, bool isReload)
    {
        base.DoUpdateVisitedHistory(view, url, isReload);
        if (page.AndroidViewAvailable(mauiView)) page.AndroidLocationChanged(mauiView, url);
    }
    public override bool OnRenderProcessGone(NativeView? view, RenderProcessGoneDetail? detail)
    {
        page.AndroidRendererGone(mauiView);
        return true;
    }
    public override void OnPageStarted(NativeView? view, string? url, global::Android.Graphics.Bitmap? favicon)
    {
        if (!page.AndroidViewAvailable(mauiView)) return;
        if (view is not null) WebsiteFilePicker.Cancel(view);
        page.InvalidateTabPreview(mauiView);
        base.OnPageStarted(view, url, favicon);
    }

    public override void OnPageFinished(NativeView? view, string? url)
    {
        if (!page.AndroidViewAvailable(mauiView)) return;
        base.OnPageFinished(view, url);
        view?.EvaluateJavascript(Services.LinkNavigation.SearchScript,null);
        page.SetTabTitle(mauiView, view?.Title);
        page.SetTabIcon(mauiView, view?.Favicon);
        // Only print is bridged, using an origin-checked prompt and explicit user approval.
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https")
            view?.EvaluateJavascript("window.print=function(){window.prompt('vbrowser-print:" + printToken + "','');};", null);
        CookieManager.Instance?.Flush();
    }
    public override void OnReceivedSslError(NativeView? view, SslErrorHandler? sslHandler, global::Android.Net.Http.SslError? error)
    { sslHandler?.Cancel(); page.Feedback("This website’s security certificate isn’t valid. The page was blocked."); }
    public override void OnFormResubmission(NativeView? view, global::Android.OS.Message? dontResend, global::Android.OS.Message? resend)
    { dontResend?.SendToTarget(); page.Feedback("To avoid repeating an action, the form wasn’t sent again. Check the website before retrying."); }
}
