using Android.App;
using Android.Content;
using Android.Webkit;
using NativeView = Android.Webkit.WebView;

namespace VBrowser.Platforms.Android;

// One system picker at a time; keep its callback tied to the requesting document.
internal static class WebsiteFilePicker
{
    static int nextRequest = 4200;
    static readonly HashSet<int> outstanding = [];
    static Pending? pending;
    sealed record Pending(int Code, NativeView View, string? Url, IValueCallback Callback, Func<bool> IsCurrent);

    internal static bool Open(Activity activity, NativeView view, IValueCallback callback,
        WebChromeClient.FileChooserParams parameters, Func<bool> isCurrent)
    {
        Complete(null);
        var code = nextRequest++;
        if (nextRequest > 60000) nextRequest = 4200;
        pending = new(code, view, view.Url, callback, isCurrent);
        try {
            // Android supplies MIME filters and the HTML input's multiple-selection mode.
            var intent = parameters.CreateIntent() ?? throw new InvalidOperationException("No file picker intent.");
            intent.AddCategory(Intent.CategoryOpenable);
            intent.AddFlags(ActivityFlags.GrantReadUriPermission);
            outstanding.Add(code);
            activity.StartActivityForResult(intent, code);
            return true;
        }
        catch (Exception) { outstanding.Remove(code); Complete(null); return false; }
    }

    internal static bool Receive(int requestCode, Result result, Intent? data)
    {
        if (!outstanding.Remove(requestCode)) return false;
        if (pending is not { } request || request.Code != requestCode) return true;
        try {
            if (result != Result.Ok || !request.IsCurrent() || request.View.Url != request.Url) {
                Complete(null); return true;
            }
            var context = global::Android.App.Application.Context;
            var selected = WebChromeClient.FileChooserParams.ParseResult((int)result, data);
            // A picker result is untrusted: never expose file:// paths or our own providers.
            var safe = selected?.Where(uri => {
                if (uri.Scheme != "content" || string.IsNullOrEmpty(uri.Authority)) return false;
                var provider = context.PackageManager?.ResolveContentProvider(uri.Authority, 0);
                if (provider?.ApplicationInfo?.Uid == context.ApplicationInfo?.Uid ||
                    uri.Authority.StartsWith(context.PackageName + ".", StringComparison.OrdinalIgnoreCase)) return false;
                // Provider discovery can be restricted by Android package visibility. The
                // temporary URI grant, not provider visibility, authorizes selected files.
                return context.CheckUriPermission(uri, global::Android.OS.Process.MyPid(),
                    global::Android.OS.Process.MyUid(), ActivityFlags.GrantReadUriPermission)
                    == global::Android.Content.PM.Permission.Granted;
            }).DistinctBy(uri => uri.ToString()).ToArray();
            Complete(safe is { Length: > 0 } ? safe : null);
        }
        catch (Exception) { Complete(null); }
        return true;
    }

    internal static void Cancel(NativeView view) { if (pending?.View == view) Complete(null); }
    internal static void Cancel() => Complete(null);
    static void Complete(global::Android.Net.Uri[]? uris)
    {
        var request = pending;
        pending = null;
        try { request?.Callback.OnReceiveValue(uris); }
        catch (Exception) { /* The requesting renderer may already have been destroyed. */ }
    }
}
