#if WINDOWS
using VBrowser.Core;
using VBrowser.Services;
namespace VBrowser;
internal sealed class WebAppPage : ContentPage
{
    readonly WebView view = new();
    internal WebAppPage(WebAppInfo app, MainPage browser)
    {
        Title = app.Name; SetDynamicResource(BackgroundColorProperty, "CanvasBackground");
        var identity = new Label { Text = DownloadPolicy.SiteAddress(app.StartUrl), FontSize = 13, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation };
        var back = new Button { Text = "‹", WidthRequest = 44, HeightRequest = 44 };
        back.Clicked += (_, _) => { if (view.CanGoBack) view.GoBack(); };
        var open = new Button { Text = "Open in browser", FontSize = 12, HeightRequest = 44 };
        open.Clicked += async (_, _) => { if (view.Source is UrlWebViewSource source && Uri.TryCreate(source.Url, UriKind.Absolute, out var url) && BrowserPolicy.IsWeb(url)) await ((App)Application.Current!).OpenBrowser(url.AbsoluteUri); };
        var toolbar = new Grid { Padding = new Thickness(8, 0), ColumnSpacing = 8, ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)) };
        toolbar.SetDynamicResource(BackgroundColorProperty, "ToolbarBackground"); toolbar.Add(back, 0); toolbar.Add(identity, 1); toolbar.Add(open, 2);
        toolbar.IsVisible=false;var expanded=false;
        var toggle=new Button{Text="⌄",WidthRequest=30,HeightRequest=28,Padding=0,FontSize=16};
        SemanticProperties.SetDescription(toggle,"Show app details");ToolTipProperties.SetText(toggle,"Show app details");
        var warning=new Label{Text="Not secure",FontSize=11,VerticalOptions=LayoutOptions.Center,IsVisible=app.AllowHttp};
        var chip=new HorizontalStackLayout{HorizontalOptions=LayoutOptions.End,VerticalOptions=LayoutOptions.Start,Margin=6,Spacing=4,ZIndex=40,Children={warning,toggle}};
        var canvas=new Grid{Children={view,new WorkStatusView(this),chip}};
        void Details(string url){toolbar.IsVisible=expanded||AppPresentationPolicy.ExternalOrigin(url,app.StartUrl);toggle.Text=toolbar.IsVisible?"⌃":"⌄";warning.IsVisible=url.StartsWith("http://",StringComparison.OrdinalIgnoreCase)&&!toolbar.IsVisible;}
        toggle.Clicked+=(_,_)=>{expanded=!expanded;Details((view.Source as UrlWebViewSource)?.Url??app.StartUrl);};
        var layout = new Grid { RowDefinitions = new RowDefinitionCollection(new(GridLength.Auto), new(GridLength.Star)) };
        layout.Add(toolbar, 0, 0); layout.Add(canvas, 0, 1); Content = layout;
        view.Navigating += (_, e) => {
            if (e.Url == "about:blank") return;
            if (!WebAppPolicy.AllowsNavigation(e.Url,app)) { e.Cancel = true; identity.Text = "Blocked insecure link · Open in browser to leave this app"; return; }
            identity.Text = DownloadPolicy.SiteAddress(e.Url); Details(e.Url);
        };
        var refreshes=0;
        view.Navigated += async (_, e) => {
            back.IsEnabled=view.CanGoBack;
            if(e.Result!=WebNavigationResult.Success||refreshes>=3)return;refreshes++;
            try{app=await WebApps.RefreshInstalled(app,script=>WebApps.Evaluate(view,script),e.Url);if(Window is{} window){window.Title=app.Name;var icon=Path.ChangeExtension(WebApps.IconPath(app.Id),".ico");if(File.Exists(icon)&&window.Handler?.PlatformView is Microsoft.UI.Xaml.Window native)native.AppWindow.SetIcon(icon);}}catch(Exception){}
        };
        view.HandlerChanged += async (_, _) => {
            if (view.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.WebView2 native) return;
            try {
                await native.EnsureCoreWebView2Async(); var core = native.CoreWebView2;
                core.Settings.AreHostObjectsAllowed = false; core.Settings.IsPasswordAutosaveEnabled = false; core.Settings.IsGeneralAutofillEnabled = false;
                core.PermissionRequested += async (_, e) => {
                    var deferral = e.GetDeferral();
                    try {
                        e.SavesInProfile = false; e.State = Microsoft.Web.WebView2.Core.CoreWebView2PermissionState.Deny;
                        if (e.IsUserInitiated && BrowserPolicy.PermissionEligible(e.Uri, core.Source) &&
                            e.PermissionKind is Microsoft.Web.WebView2.Core.CoreWebView2PermissionKind.Camera or Microsoft.Web.WebView2.Core.CoreWebView2PermissionKind.Microphone or Microsoft.Web.WebView2.Core.CoreWebView2PermissionKind.Geolocation &&
                            await DisplayAlertAsync("Website permission", new Uri(e.Uri).IdnHost + " requests " + e.PermissionKind, "Allow once", "Deny") && BrowserPolicy.PermissionEligible(e.Uri, core.Source))
                            e.State = Microsoft.Web.WebView2.Core.CoreWebView2PermissionState.Allow;
                    } finally { deferral.Complete(); }
                };
                core.ServerCertificateErrorDetected += (_, e) => e.Action = Microsoft.Web.WebView2.Core.CoreWebView2ServerCertificateErrorAction.Cancel;
                core.NewWindowRequested += async (_, e) => {
                    e.Handled = true;
                    if (!e.IsUserInitiated || e.Uri != "about:blank" && (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) || !BrowserPolicy.IsWeb(uri))) return;
                    var deferral = e.GetDeferral();
                    try { if ((await ((App)Application.Current!).OpenBrowser("",false))?.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.WebView2 popup) { await popup.EnsureCoreWebView2Async(); e.NewWindow = popup.CoreWebView2; } }
                    finally { deferral.Complete(); }
                };
                core.DownloadStarting += async (_, e) => await Platforms.Windows.BrowserDownloads.Start(WebApps.Browser??browser,e,this);
                core.NavigationStarting += (_, e) => { if (e.Uri != "about:blank" && !WebAppPolicy.AllowsNavigation(e.Uri,app)) e.Cancel = true; };
                view.Source = app.StartUrl;
            } catch (Exception) { identity.Text = "The app could not load. Open it in VBrowser to try again."; }
        };
        Unloaded += (_, _) => { if (view.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.WebView2 native) native.Close(); };
    }
}
#endif
