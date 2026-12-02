using VBrowser.Core;
using VBrowser.Services;
namespace VBrowser;
public sealed partial class MainPage
{
    readonly Dictionary<WebView, WebApps.Candidate> webApps = [];
    readonly Dictionary<WebView, int> webAppChecks = [];
    readonly Border installOffer = new() { IsVisible = false, StrokeThickness = 0, Padding = new Thickness(12, 6) };
    readonly Label installName = new() { FontSize = 13, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation };
    readonly Image installIcon = new() { WidthRequest = 28, HeightRequest = 28, Aspect = Aspect.AspectFit, VerticalOptions = LayoutOptions.Center };
    readonly Button webAppButton = new() { Text = "", Padding = 0, MinimumHeightRequest = 0, MinimumWidthRequest = 0 };
    readonly InstallAppGlyph webAppGlyph = new();
    readonly GraphicsView webAppIcon = new() { WidthRequest = 20, HeightRequest = 20, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, InputTransparent = true };
    readonly Grid webAppControl = new();
    string webAppActionLabel = "Install app";
    bool installingWebApp;
    internal string? InstallationWorkId;
    void ConfigureWebAppButton()
    {
        webAppControl.WidthRequest = webAppButton.WidthRequest = Desktop ? 30 : 44;
        webAppControl.HeightRequest = webAppButton.HeightRequest = Desktop ? 26 : 44;
        webAppIcon.Drawable = webAppGlyph;
        webAppControl.Children.Add(webAppButton); webAppControl.Children.Add(webAppIcon);
        webAppButton.HandlerChanged += (_,_) => UpdateWebAppLabel();
        UpdateWebAppLabel();
        webAppButton.Clicked += async (_,_) => await InstallCurrentWebApp();
    }
    void UpdateWebAppLabel()
    {
        SemanticProperties.SetDescription(webAppButton, webAppActionLabel);
        ToolTipProperties.SetText(webAppButton, webAppActionLabel);
#if ANDROID
        if (webAppButton.Handler?.PlatformView is global::Android.Views.View native) {
            native.TooltipText = webAppActionLabel;
            native.ContentDescription = webAppActionLabel;
        }
#endif
    }
    View CreateWebAppOffer()
    {
        installOffer.SetDynamicResource(BackgroundColorProperty, "DialogBackground");
        var install = new Button { Text = "Install", HeightRequest = 40, Padding = new Thickness(12,0), FontSize = 13 };
        install.Clicked += async (_,_) => await InstallCurrentWebApp();
        var dismiss = new Button { Text = "×", WidthRequest = 40, HeightRequest = 40, Padding = 0 };
        SemanticProperties.SetDescription(dismiss,"Dismiss app installation offer");
        dismiss.Clicked += (_,_) => { if (Current is { } view && webApps.TryGetValue(view,out var candidate)) WebApps.Dismiss(candidate.App); RefreshWebAppOffer(); };
        var content = new Grid { ColumnSpacing = 8, ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Auto),new(GridLength.Star),new(GridLength.Auto),new(GridLength.Auto)) };
        content.Add(installIcon,0);content.Add(installName,1);content.Add(install,2);content.Add(dismiss,3);installOffer.Content=content;return installOffer;
    }
    void RefreshWebAppOffer()
    {
        var secure = Uri.TryCreate(CurrentUrl,UriKind.Absolute,out var uri) && BrowserPolicy.IsWeb(uri);
        var installed = Current is { } active && webApps.TryGetValue(active,out var available) && WebApps.FindInstalled(available.App) is not null;
        webAppActionLabel = installingWebApp ? "Checking app…" : installed ? "Open app" : "Install app";
        webAppGlyph.OpenApp = installed; webAppGlyph.Busy = installingWebApp;
        UpdateWebAppLabel();
        webAppButton.IsEnabled = secure && tabs.Active?.Loading != true && !installingWebApp;
        webAppIcon.Opacity = webAppButton.IsEnabled ? 1 : .4;
        webAppIcon.Invalidate();
        var show = Current is { } view && webApps.TryGetValue(view,out var candidate) && candidate.Icon is { Length: > 0 } && WebApps.Offer(candidate.App);
        installOffer.IsVisible = show;
        if (show && Current is { } current && webApps.TryGetValue(current,out var info)) {
            installName.Text = "Install " + info.App.Name + " · " + new Uri(info.App.StartUrl).IdnHost;
            installIcon.Source = ImageSource.FromStream(() => new MemoryStream(info.Icon!, false));
        }
    }
    void InvalidateWebApp(WebView view)
    {
        webAppChecks[view] = webAppChecks.GetValueOrDefault(view)+1; webApps.Remove(view); RefreshWebAppOffer();
    }
    async Task DetectWebApp(WebView view, string url, bool discoverHomepage = false)
    {
        var check=webAppChecks.GetValueOrDefault(view);
        try {
            var candidate=await WebApps.Detect(view,url,WebApps.KnownManifest(url),discoverHomepage);
            if (!views.ContainsValue(view) || check!=webAppChecks.GetValueOrDefault(view) || candidate is null) return;
            webApps[view]=candidate; WebApps.RememberManifest(candidate.App); RefreshWebAppOffer();
        } catch (Exception) { /* Sites without a valid manifest remain ordinary browser tabs. */ }
    }
    async Task InstallCurrentWebApp()
    {
        if (installingWebApp || Current is not { } view || CurrentUrl is not { } url) return;
        if (!Uri.TryCreate(url,UriKind.Absolute,out var site) || !BrowserPolicy.IsWeb(site)) { await DisplayAlertAsync("Install app","Open an HTTP or HTTPS website first, then choose Install app.","OK"); return; }
        installingWebApp = true; InstallationWorkId="install-"+Guid.NewGuid().ToString("N"); BrowserWork.Report(InstallationWorkId,"Install app","Reading website details"); RefreshWebAppOffer();
        try {
            if (!webApps.TryGetValue(view,out var candidate)) {
                await DetectWebApp(view,url,true);
                if (view != Current) return;
                if (!webApps.TryGetValue(view,out candidate)) { candidate = await WebApps.SiteDetails(view,url); webApps[view] = candidate; }
            }
            if (view!=Current) return;
            if (WebApps.FindInstalled(candidate.App) is {} existing) { WebApps.Open(existing.Id); BrowserWork.Report(InstallationWorkId!,candidate.App.Name,"Opened",1,true); }
            else await WebApps.Install(this,candidate.App,candidate.Icon);
            RefreshWebAppOffer();
        } catch (Exception error) {
            var message=error switch {
                System.Text.Json.JsonException or TimeoutException => "The website’s app details could not be read. Reload the page and try again.",
                UnauthorizedAccessException => "VBrowser could not save the app files or shortcuts. Check your folder permissions and try again.",
                IOException => "The app files or shortcuts could not be saved. Check available disk space and folder access, then try again.",
                System.Runtime.InteropServices.COMException => "Windows could not create the app shortcut. Restart VBrowser and try again.",
                _ => "Installation could not finish. Reload the website and try again."
            };
            if(InstallationWorkId is{} failed)BrowserWork.Report(failed,"Install app",message,done:true);
            await DisplayAlertAsync("Install app",message,"OK");
        }
        finally { if(InstallationWorkId is{} work && BrowserWork.All.FirstOrDefault(x=>x.Id==work) is {Done:false})BrowserWork.Report(work,"Install app","Cancelled",done:true); InstallationWorkId=null; installingWebApp = false; RefreshWebAppOffer(); }
    }
    async Task ManageWebApps()
    {
        var panel = new BrowserPanel("Installed web apps");
        void Populate() {
            panel.Body.Children.Clear();
            panel.Body.Children.Add(BrowserPanel.Row("Install current website", "Add the website open in your current tab", async()=> { await Navigation.PopModalAsync(false); await InstallCurrentWebApp(); }));
            foreach(var app in WebApps.All()) panel.Body.Children.Add(BrowserPanel.Row(app.Name,DownloadPolicy.SiteAddress(app.StartUrl),async()=> {
                var action=await panel.DisplayActionSheetAsync(app.Name,"Cancel",null,"Open app","Remove app");
                if(action=="Open app") WebApps.Open(app.Id);
                else if(action=="Remove app" && await panel.DisplayAlertAsync("Remove " + app.Name + "?","Removes its VBrowser installation and launchers. Website data is kept.","Remove","Cancel")) {
                    try { WebApps.Remove(app); Populate(); RefreshWebAppOffer(); } catch(Exception) { await panel.DisplayAlertAsync("Web apps","The app could not be removed. Please try again.","OK"); }
                }
            }));
            if(panel.Body.Children.Count==1) panel.Body.Children.Add(new Label {Text="No web apps installed."});
        }
        Populate();await Navigation.PushModalAsync(panel,false);
    }
}
