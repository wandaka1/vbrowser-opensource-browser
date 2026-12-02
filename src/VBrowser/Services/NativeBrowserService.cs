namespace VBrowser.Services;
public interface IPrintService { Task PrintAsync(WebView view); }
public sealed class NativeBrowserService : IPrintService
{
    public Task PrintAsync(WebView view)
    {
#if WINDOWS
        NativeIntegration.Core(view)?.ShowPrintUI(Microsoft.Web.WebView2.Core.CoreWebView2PrintDialogKind.Browser);
#elif ANDROID
        if (view.Handler?.PlatformView is Android.Webkit.WebView native)
        {
            var manager = (Android.Print.PrintManager?)Platform.CurrentActivity?.GetSystemService(Android.Content.Context.PrintService);
            manager?.Print("VBrowser", native.CreatePrintDocumentAdapter("VBrowser"), null);
        }
#endif
        return Task.CompletedTask;
    }
}
