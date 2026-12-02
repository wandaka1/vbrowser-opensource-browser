namespace VBrowser;
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder().UseMauiApp<App>();
#if WINDOWS
        builder.ConfigureMauiHandlers(handlers => {
            handlers.AddHandler<WebView, Microsoft.Maui.Handlers.WebViewHandler>();
            handlers.AddHandler<Platforms.Windows.PdfWebView, Microsoft.Maui.Handlers.WebViewHandler>();
        });
#endif
        builder.Services.AddSingleton<MainPage>();
        builder.Services.AddSingleton<Services.IPrintService, Services.NativeBrowserService>();
        return builder.Build();
    }
}
