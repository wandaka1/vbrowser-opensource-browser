using VBrowser.Services;
namespace VBrowser;
public partial class App : Application
{
    MainPage page;
#if WINDOWS
    Window? browserWindow;
    bool browserWasCreated;
#endif
    public App(MainPage page) {
#if WINDOWS
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", Path.Combine(BrowserStorage.Directory, "WebView2"));
#endif
        InitializeComponent(); this.page = page;
#if WINDOWS
        WebApps.Bind(page);
#endif
        BrowserTheme.Apply(this);
        RequestedThemeChanged += (_, _) => { BrowserTheme.Apply(this); page.RefreshThemePresentation(); };
    }
    protected override Window CreateWindow(IActivationState? activationState)
    {
#if WINDOWS
        if(Platforms.Windows.PdfActivation.StartupFiles.Count==0&&WebApps.TakeStartupApp() is{} app){var appWindow=WebApps.CreateAppWindow(app,page);appWindow.Created+=(_,_)=>WebApps.Ready(page);return appWindow;}
#endif
        return CreateBrowserWindow();
    }
    Window CreateBrowserWindow()
    {
        var window = new Window(page) { Title = "VBrowser", Width = 1200, Height = 800 };
#if WINDOWS
        browserWindow=window;
        browserWasCreated=true;
        window.Destroying+=(_,_)=>{
            if(browserWindow==window){browserWindow=null;Platforms.Windows.PdfActivation.OpenFiles=null;IncomingWebLinks.OpenLink=null;WebsiteShortcuts.OpenSite=null;}
        };
        var display = DeviceDisplay.MainDisplayInfo;
        var density = Math.Max(1, display.Density);
        // MAUI can briefly report a zero-sized display after another window closes.
        window.Width = Math.Max(480,Math.Min(1200,(display.Width>0?display.Width/density:1280)-48));
        window.Height = Math.Max(360,Math.Min(800,(display.Height>0?display.Height/density:900)-80));
        window.X = 24; window.Y = 24;
        window.TitleBar = page.CreateTabTitleBar();
        page.SizeTabTitleBar(window.Width);
        window.SizeChanged += (_, _) => page.SizeTabTitleBar(window.Width);
#endif
        window.HandlerChanged += (_, _) => BrowserTheme.ApplyWindow(window);
        window.Created += (_, _) => {
            BrowserTheme.ApplyWindow(window);
#if WINDOWS
            page.InstallBrowserShortcuts();
#endif
        };
        window.Stopped += (_, _) => page.Save();
        window.Destroying += (_, _) => page.Save();
        return window;
    }
#if WINDOWS
    internal Window EnsureBrowserWindow()
    {
        if(browserWindow is null){
            if(browserWasCreated){page=new MainPage(new NativeBrowserService());WebApps.Bind(page);}
            OpenWindow(CreateBrowserWindow());
        }
        if(browserWindow!.Handler?.PlatformView is Microsoft.UI.Xaml.Window native){
            if(native.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)presenter.Restore();native.Activate();
        }
        return browserWindow;
    }
    internal async Task<WebView?> OpenBrowser(string url="",bool navigate=true)
    {
        EnsureBrowserWindow();await page.WaitForStartup();
        if(!navigate)return await page.NewTab("",false);
        if(!string.IsNullOrWhiteSpace(url))await page.OpenIncomingWebLink(url);
        return page.Current;
    }
#endif
}
