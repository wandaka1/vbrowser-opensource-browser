using VBrowser.Core;
using VBrowser.Services;

namespace VBrowser;
public sealed partial class MainPage : ContentPage
{
    readonly SettingsStore store = new(Path.Combine(BrowserStorage.Directory, "settings.json"));
    internal BrowserSettings Settings { get; }
    readonly TabRegistry tabs = new();
    readonly Dictionary<Guid, WebView> views = [];
    readonly Dictionary<Guid, LocalPdfFile> localPdfs = [];
    readonly HashSet<Guid> brandedBlankTabs = [];
    readonly ContentView host = new();
    readonly Grid backgroundViews = new() { Opacity = 0, InputTransparent = true };
    readonly ScrollView pageViewport = new() { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Always, VerticalScrollBarVisibility = ScrollBarVisibility.Never };
    readonly Grid blankSurface;
    readonly Dictionary<Guid, TabHeader> tabHeaders = [];
    readonly Button tabCounter;
#if WINDOWS
    readonly Button zoomShortcut;
    readonly GraphicsView zoomGlyph = new() { Drawable = new ZoomGlyph(), WidthRequest = 16, HeightRequest = 16, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, InputTransparent = true };
#endif
    readonly SemaphoreSlim zoomGate = new(1, 1);
    static bool Desktop => DeviceInfo.Platform == DevicePlatform.WinUI;
    readonly Entry address = new() { Placeholder = "Address or search", FontSize = 12, ReturnType = ReturnType.Go, HeightRequest = Desktop ? 24 : 44, MinimumHeightRequest = 0, ClearButtonVisibility = ClearButtonVisibility.WhileEditing, IsSpellCheckEnabled = false, IsTextPredictionEnabled = false };
    readonly GraphicsView loadingRing = new() { Drawable = new LoadingRing(), WidthRequest = 24, HeightRequest = 24, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, InputTransparent = true, IsVisible = false };
    bool loadingAnimation;
    double desktopTabSpace = 960;
    readonly Grid tabStrip = new() { ColumnSpacing = 4, VerticalOptions = LayoutOptions.Fill };
    readonly ScrollView tabViewport = new() { HeightRequest = 32, VerticalOptions = LayoutOptions.Fill, Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never };
    readonly Grid tabRow = new() { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star)), ColumnSpacing = 2, Padding = new Thickness(4, 0, 4, 0) };
    readonly Label feedbackText = new() { FontSize = 12, LineBreakMode = LineBreakMode.WordWrap, MaxLines = 3, VerticalOptions = LayoutOptions.Center };
    readonly Border feedbackNotice = new() { IsVisible = false, MaximumWidthRequest = 480, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.End, Margin = 12, Padding = new Thickness(12, 8), ZIndex = 20, StrokeThickness = .5 };
    int feedbackVersion;
    readonly IPrintService printer;
    readonly Button back, forward, reload, menu, newTab, previousTabs, nextTabs;
    readonly List<(Button Button, string Foreground)> tabPresentationButtons = [];
    internal WebView? Current => tabs.Active is { } tab ? views.GetValueOrDefault(tab.Id) : null;
    internal string? CurrentUrl => tabs.Active?.Url;
    internal int OpenTabCount=>tabs.Tabs.Count;
    internal bool ContainsView(WebView view)=>views.ContainsValue(view);
    readonly TaskCompletionSource<bool> startupReady=new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task<bool> WaitForStartup()=>startupReady.Task.WaitAsync(TimeSpan.FromSeconds(40));
    int TabLimit => Settings.AllowMoreThanEightTabs ? TabRegistry.MaximumTabs : 8;
#if WINDOWS
    internal TitleBar CreateTabTitleBar()
    {
        var titleBar = new TitleBar { HeightRequest = 32, LeadingContent = tabRow };
        titleBar.SetDynamicResource(BackgroundColorProperty, "TabStripBackground");
        titleBar.SetDynamicResource(TitleBar.ForegroundColorProperty, "TextPrimary");
        // Only interactive regions pass through; unused space remains a window drag target.
        titleBar.PassthroughElements.Add(tabViewport);
        titleBar.PassthroughElements.Add(newTab);
        titleBar.PassthroughElements.Add(previousTabs);
        titleBar.PassthroughElements.Add(nextTabs);
        return titleBar;
    }
    internal void SizeTabTitleBar(double windowWidth)
    {
        // Reserve native caption buttons and a drag area even when tabs overflow.
        desktopTabSpace = Math.Max(64, windowWidth - 240);
        ResizeTabs();
    }
#endif
    public MainPage(IPrintService printer)
    {
        this.printer = printer; Settings = store.Load(); blankSurface = CreateNewTabSurface(); ApplyTheme();
        Title = "VBrowser";
        back = Make("‹", () => { if (Current?.CanGoBack == true) Current.GoBack(); });
        forward = Make("›", () => { if (Current?.CanGoForward == true) Current.GoForward(); });
        reload = Make("↻", ReloadPage);
        menu = Make("⋮", async () => await Menu());
        foreach (var button in new[] { back, forward, reload, menu }) CompactButton(button, Desktop ? 24 : 44, Desktop ? 26 : 44, Desktop ? 16 : 22);
        ToolTipProperties.SetText(back, "Back"); ToolTipProperties.SetText(forward, "Forward");
        ToolTipProperties.SetText(reload, "Reload / stop"); ToolTipProperties.SetText(menu, "Browser menu");
        var toolbar = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)), ColumnSpacing = 2, Padding = new Thickness(4, 0, 4, 0) };
        toolbar.SetDynamicResource(BackgroundColorProperty, "ToolbarBackground");
        var addressFrame = new Border { Content = address, Padding = new Thickness(8, 0), StrokeThickness = 0.5, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 4 } };
#if WINDOWS
        zoomShortcut = Make("", ZoomMenu);
        CompactButton(zoomShortcut, 28, 24, 14);
        zoomShortcut.SetDynamicResource(StyleProperty, "QuietTabButtonStyle");
        SemanticProperties.SetDescription(zoomShortcut, "Page zoom controls"); ToolTipProperties.SetText(zoomShortcut, "Page zoom");
        var addressContent = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Auto)), ColumnSpacing = 4 };
        addressContent.Add(address, 0); addressContent.Add(new Grid { Children = { zoomShortcut, zoomGlyph } }, 1);
        addressFrame.Content = addressContent;
#endif
        addressFrame.SetDynamicResource(BackgroundColorProperty, "AddressBackground");
        addressFrame.SetDynamicResource(Border.StrokeProperty, "ChromeBorderBrush");
        ToolTipProperties.SetText(address, "Address or search · Ctrl+L to select all");
        SemanticProperties.SetDescription(address, "Address or search. Select the address to replace it, or use the clear button.");
        address.Focused += (_, _) => {
            if (tabs.Active is { } tab) { AddressStateFor(tab).AddressFocus = true; if (!Desktop && AddressStateFor(tab).Draft is null) SetAddressText(tab.Url); }
            addressFrame.SetDynamicResource(Border.StrokeProperty, "AccentBrush");
            if (restoringAddressFocus) return;
            var focusedTab = tabs.Active;
            var focusedText = address.Text;
            Dispatcher.Dispatch(() => {
                if (address.IsFocused && tabs.Active == focusedTab && address.Text == focusedText) SelectAddressText();
            });
        };
        address.Unfocused += (_, _) => { if (tabs.Active is { } tab) { var state = AddressStateFor(tab); state.Cursor = address.CursorPosition; state.Selection = address.SelectionLength; if (!Desktop && state.Draft is null) SetAddressText(DisplayAddress(tab.Url)); } addressFrame.SetDynamicResource(Border.StrokeProperty, "ChromeBorderBrush"); };
        address.HandlerChanged += (_, _) => BrowserTheme.StyleAddress(address);
        var reloadArea = new Grid { Children = { reload, loadingRing } };
        ConfigureWebAppButton();
        toolbar.Add(back, 0); toolbar.Add(forward, 1); toolbar.Add(reloadArea, 2); toolbar.Add(addressFrame, 3); toolbar.Add(webAppControl, 4); toolbar.Add(menu, 5);
        tabCounter = Make("1", ShowTabs);
        CompactButton(tabCounter, 44, 44, 15);
        SemanticProperties.SetDescription(tabCounter, "Open tab overview");
        if (!Desktop) {
            toolbar.Children.Clear(); toolbar.ColumnDefinitions.Clear();
            toolbar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            toolbar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            toolbar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            toolbar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            toolbar.Padding = new Thickness(8, 4); toolbar.ColumnSpacing = 4;
            address.FontSize = 14; addressFrame.StrokeThickness = 0; addressFrame.Padding = new Thickness(12, 0);
            addressFrame.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 16 };
            toolbar.Add(addressFrame, 0); toolbar.Add(webAppControl, 1); toolbar.Add(tabCounter, 2); toolbar.Add(menu, 3);
        }
        address.TextChanged += (_, _) => { if (!syncingAddress && tabs.Active is { } tab) { var editing = AddressStateFor(tab); editing.Draft = address.Text; editing.AddressFocus = true; } };
        address.Completed += async (_, _) => await NavigateInput(address.Text ?? "");
        tabViewport.Content = tabStrip;
        newTab = Make("+", async () => await NewTab());
        CompactButton(newTab, Desktop ? 28 : 44, Desktop ? 32 : 44, 20);
        SemanticProperties.SetDescription(newTab, "New tab");
        if (Desktop) {
            newTab.SetDynamicResource(StyleProperty, "QuietTabButtonStyle");
            newTab.HandlerChanged += (_, _) => BrowserTheme.StyleNewTab(newTab);
        }
        else ToolTipProperties.SetText(newTab, "New tab");
        previousTabs = Make("‹", async () => await tabViewport.ScrollToAsync(Math.Max(0, tabViewport.ScrollX - 240), 0, true));
        nextTabs = Make("›", async () => await tabViewport.ScrollToAsync(Math.Min(Math.Max(0, tabStrip.Width - tabViewport.Width), tabViewport.ScrollX + 240), 0, true));
        foreach (var button in new[] { previousTabs, nextTabs }) { CompactButton(button, Desktop ? 20 : 44, Desktop ? 26 : 44, 16); button.IsVisible = false; }
        SemanticProperties.SetDescription(previousTabs, "Scroll tabs left"); SemanticProperties.SetDescription(nextTabs, "Scroll tabs right");
        ToolTipProperties.SetText(previousTabs, "Scroll tabs left"); ToolTipProperties.SetText(nextTabs, "Scroll tabs right");
        tabRow.Add(previousTabs, 0); tabRow.Add(tabViewport, 1); tabRow.Add(nextTabs, 2); tabRow.Add(newTab, 3);
#if WINDOWS
        tabViewport.HandlerChanged += (_, _) => {
            if (tabViewport.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.ScrollViewer native) return;
            native.AddHandler(Microsoft.UI.Xaml.UIElement.PointerWheelChangedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) => {
                var properties = args.GetCurrentPoint(native).Properties;
                if (properties.IsHorizontalMouseWheel) return;
                native.ChangeView(Math.Clamp(native.HorizontalOffset - properties.MouseWheelDelta, 0, native.ScrollableWidth), null, null, true);
                args.Handled = true;
            }), true);
        };
#endif
        tabRow.SizeChanged += (_, _) => ResizeTabs();
        tabStrip.SizeChanged += (_, _) => RevealSelectedTab();
        tabViewport.SizeChanged += (_, _) => RevealSelectedTab();
        tabRow.SetDynamicResource(BackgroundColorProperty, "TabStripBackground");
        feedbackNotice.SetDynamicResource(BackgroundColorProperty, "DialogBackground");
        feedbackNotice.SetDynamicResource(Border.StrokeProperty, "ChromeBorderBrush");
        feedbackNotice.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 };
        feedbackText.SetDynamicResource(Label.TextColorProperty, "TextPrimary");
        var dismissFeedback = Make("×", () => { feedbackVersion++; feedbackNotice.IsVisible = false; });
        CompactButton(dismissFeedback, 32, 32, 18);
        SemanticProperties.SetDescription(dismissFeedback, "Dismiss message");
        var feedbackContent = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Auto)), ColumnSpacing = 8 };
        feedbackContent.Add(feedbackText, 0); feedbackContent.Add(dismissFeedback, 1);
        feedbackNotice.Content = feedbackContent;
        host.SetDynamicResource(BackgroundColorProperty, "CanvasBackground");
        View pageContent = host;
        if (Desktop) {
            pageViewport.Content = host;
            pageViewport.SizeChanged += (_, _) => ResizePage();
            pageContent = pageViewport;
        }
        var canvas = new Grid { IsClippedToBounds = true, Children = { backgroundViews, pageContent, blankSurface } };
        canvas.SetDynamicResource(BackgroundColorProperty, "CanvasBackground");
        var layout = new Grid { RowDefinitions = new RowDefinitionCollection(new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)) };
        toolbar.ZIndex = 10; layout.Add(toolbar, 0, 0); layout.Add(CreateWebAppOffer(), 0, 1); layout.Add(canvas, 0, 2);
        layout.Add(feedbackNotice, 0, 2);
        layout.Add(new WorkStatusView(this),0,2);
        if (!Desktop) {
            tabRow.Children.Remove(newTab);
            var mobileNavigation = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Star), new(GridLength.Star), new(GridLength.Star), new(GridLength.Star)), Padding = new Thickness(8, 2), ZIndex = 10 };
            mobileNavigation.SetDynamicResource(BackgroundColorProperty, "ToolbarBackground");
            var home = Make("⌂", async () => await NewTab()); CompactButton(home, 44, 44, 24);
            SemanticProperties.SetDescription(home, "New tab home");
            mobileNavigation.Add(back, 0); mobileNavigation.Add(forward, 1); mobileNavigation.Add(home, 2); mobileNavigation.Add(reloadArea, 3); mobileNavigation.Add(newTab, 4);
            layout.Add(mobileNavigation, 0, 3);
        }
        Content = layout;
#if WINDOWS
        Loaded+=(_,_)=>InstallBrowserShortcuts();
        HandlerChanged+=(_,_)=>Dispatcher.Dispatch(InstallBrowserShortcuts);
#endif
        var startupInitialized = false;
        Appearing += async (_, _) => await InitializeTabs();
        Loaded += async (_, _) => await InitializeTabs();
        async Task InitializeTabs()
        {
            if (startupInitialized || Window is null) return;
            startupInitialized = true;
            try
            {
            ApplyTheme();
            IncomingWebLinks.OpenLink = OpenIncomingWebLink;
            foreach (var link in IncomingWebLinks.TakePending()) await OpenIncomingWebLink(link);
            WebApps.Ready(this);
            WebsiteShortcuts.OpenSite = OpenWebsiteShortcut;
            foreach (var site in WebsiteShortcuts.TakePending()) await OpenWebsiteShortcut(site);
#if WINDOWS
            var pdfFiles = Platforms.Windows.PdfActivation.StartupFiles.ToArray();
            Platforms.Windows.PdfActivation.StartupFiles.Clear();
            Platforms.Windows.PdfActivation.OpenFiles = async files => {
                foreach (var file in files) await OpenPdf(file);
                if (Window.Handler?.PlatformView is Microsoft.UI.Xaml.Window native) {
                    if (native.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter) presenter.Restore();
                    native.Activate();
                }
            };
            foreach (var file in pdfFiles) await OpenPdf(file);
            if (tabs.Tabs.Count != 0) return;
#endif
            if (tabs.Tabs.Count != 0) return;
#if DEBUG && WINDOWS
#endif
            var restore = Settings.RestoreTabs ? Settings.RestoredOrigins.Where(x => BrowserPolicy.RestorationUrl(x) == x).Take(TabLimit).ToList() : [];
#if ANDROID
            // Preserve the final selected tab, initializing other engines on selection.
            for(var i=0;i<restore.Count;i++)await NewTab(restore[i],activate:i==restore.Count-1,defer:i!=restore.Count-1);
#else
            foreach (var origin in restore) await NewTab(origin);
#endif
            if (tabs.Tabs.Count == 0) await NewTab(Settings.StartupUrl);
            if (Settings.VposMode && Settings.Fullscreen) NativeIntegration.Fullscreen(this, true);
            }
            catch (Exception) { startupInitialized = false; Feedback("VBrowser couldn’t open the page. Please try again."); }
            finally{startupReady.TrySetResult(true);}
        }
        Dispatcher.Dispatch(async () => await InitializeTabs());
        Connectivity.Current.ConnectivityChanged += (_, args) => MainThread.BeginInvokeOnMainThread(() => {
            if (args.NetworkAccess != NetworkAccess.Internet) Feedback("You’re offline. Your page is still open.");
        });
    }
    static Button Make(string text, Action action) { var b = new Button { Text = text }; b.Clicked += (_, _) => action(); return b; }
    internal async Task OpenIncomingWebLink(string url)
    {
        try {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !BrowserPolicy.IsWeb(uri)) return;
            while (Navigation.ModalStack.Count > 0) await Navigation.PopModalAsync(false);
            var existing = tabs.Tabs.FirstOrDefault(tab => string.Equals(tab.Url, uri.AbsoluteUri, StringComparison.Ordinal));
            if (existing is not null) Select(existing);
            else if (tabs.Active is { Url.Length: 0, Loading: false }) await NavigateInput(uri.AbsoluteUri);
            else await NewTab(uri.AbsoluteUri);
        }
        catch (Exception ex) { await DisplayAlertAsync("Could not open link", ex.Message, "OK"); }
    }
    async Task OpenWebsiteShortcut(string url)
    {
        try {
            var origin = WebsiteShortcutPolicy.Origin(url);
            var existing = tabs.Tabs.FirstOrDefault(tab => Uri.TryCreate(tab.Url, UriKind.Absolute, out var current)
                && current.Scheme == "https" && BrowserPolicy.IsWeb(current)
                && current.GetLeftPart(UriPartial.Authority).Equals(origin.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase));
            if (existing is not null) Select(existing);
            else await NewTab(origin.AbsoluteUri);
#if WINDOWS
            if (Window?.Handler?.PlatformView is Microsoft.UI.Xaml.Window shortcutWindow) {
                if (shortcutWindow.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter) presenter.Restore();
                shortcutWindow.Activate();
            }
#endif
        }
        catch (Exception ex) { await DisplayAlertAsync("Could not open website", ex.Message, "OK"); }
    }
    static Button Make(string text, Func<Task> action) { var b = new Button { Text = text }; b.Clicked += async (_, _) => { try { await action(); } catch (Exception ex) { await ShellError(b, ex); } }; return b; }
    static void CompactButton(Button button, double width, double height, double fontSize)
    {
        button.WidthRequest = width; button.MinimumWidthRequest = width;
        button.HeightRequest = height; button.MinimumHeightRequest = height;
        button.FontSize = fontSize; button.Padding = 0;
        button.SetDynamicResource(StyleProperty, "ChromeButtonStyle");
        button.SetDynamicResource(Button.TextColorProperty, "TextPrimary");
    }
    Grid CreateNewTabSurface()
    {
#if WINDOWS
            var logo = new Image { Aspect = Aspect.AspectFit, HorizontalOptions = LayoutOptions.Center, Opacity = 0.9 };
            logo.SetDynamicResource(Image.SourceProperty, "BrandImage");
            logo.SetDynamicResource(WidthRequestProperty, "BrandImageWidth"); logo.SetDynamicResource(HeightRequestProperty, "BrandImageHeight");
            var desktopSurface = new Grid { InputTransparent = true, RowDefinitions = new RowDefinitionCollection(new(new GridLength(2, GridUnitType.Star)), new(GridLength.Auto), new(new GridLength(3, GridUnitType.Star))) };
            desktopSurface.SetDynamicResource(BackgroundColorProperty, "CanvasBackground");
            var background = new BoxView { InputTransparent = true }; background.SetDynamicResource(BoxView.ColorProperty, "CanvasBackground");
            desktopSurface.Add(background); Grid.SetRowSpan(background, 3); desktopSurface.Add(logo, 0, 1);
            return desktopSurface;
#else
        var name = new FormattedString();
        name.Spans.Add(new Span { Text = "V", TextColor = Color.FromArgb("#2585EF"), FontAttributes = FontAttributes.Bold });
        name.Spans.Add(new Span { Text = "Browser", FontAttributes = FontAttributes.Bold });
        var caption = new Label { FormattedText = name, FontSize = Desktop ? 26 : 29, HorizontalTextAlignment = TextAlignment.Center };
        var hint = new Label { Text = "Where would you like to go?", FontSize = 14, HorizontalTextAlignment = TextAlignment.Center };
        hint.SetDynamicResource(Label.TextColorProperty, "TextSecondary");
        var search = new Entry { Placeholder = "Search or enter an address", FontSize = 15, HeightRequest = 50, ReturnType = ReturnType.Go, ClearButtonVisibility = ClearButtonVisibility.WhileEditing };
        search.Completed += async (_, _) => { var input = search.Text; if (string.IsNullOrWhiteSpace(input)) return; search.Unfocus(); await NavigateInput(input); search.Text = ""; };
        var searchFrame = new Border { Content = search, Padding = new Thickness(16, 2), StrokeThickness = 1, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 } };
        searchFrame.SetDynamicResource(BackgroundColorProperty, "AddressBackground"); searchFrame.SetDynamicResource(Border.StrokeProperty, "ChromeBorderBrush");
        var bookmarks = Make("Bookmarks", async () => await Links(false));
        var shortcuts = Make("Business shortcuts", async () => await Links(true));
        var quick = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Star)), ColumnSpacing = 10 };
        quick.Add(bookmarks, 0); quick.Add(shortcuts, 1);
        var branding = new VerticalStackLayout { Padding = new Thickness(24, 32), Margin = new Thickness(0, Desktop ? 96 : 40, 0, 0), Spacing = 18, MaximumWidthRequest = 520, HorizontalOptions = LayoutOptions.Fill, Children = { caption, hint, searchFrame, quick } };
        var surface = new Grid();
        surface.SetDynamicResource(BackgroundColorProperty, "CanvasBackground");
        // An opaque native child covers the empty engine surface; no website is recolored.
        var backdrop = new BoxView { InputTransparent = true };
        backdrop.SetDynamicResource(BoxView.ColorProperty, "CanvasBackground");
        surface.Add(backdrop); surface.Add(new ScrollView { Content = branding });
        SemanticProperties.SetDescription(surface, "VBrowser new tab. Enter an address in the toolbar.");
        return surface;
#endif
    }
    static Task ShellError(Element element, Exception ex) => Application.Current!.Windows[0].Page!.DisplayAlertAsync("VBrowser", ex.Message, "OK");
    internal async Task<WebView?> NewTab(string url = "", bool navigate = true, LocalPdfFile? pdf = null, bool activate = true, TabState? insertAfter = null, bool muted = false,bool defer=false)
    {
        var anchorIndex = insertAfter is null ? -1 : tabs.Tabs.IndexOf(insertAfter);
        var limit = TabLimit;
        if (tabs.Tabs.Count >= limit) {
            var replace = await DisplayAlertAsync("Tab limit reached", $"The limit is {limit} tabs. Close the first tab and open the new one?", "Close and open", "Cancel");
            if (!replace) return null;
            await CloseTab(tabs.Tabs[0]);
        }
        var previousActive = tabs.Active;
        var blank = string.IsNullOrWhiteSpace(url) || url == "about:blank";
        var tab = tabs.Add(blank ? "" : url);
        tab.IsMuted = muted;
        if (insertAfter is not null && anchorIndex >= 0) {
            tabs.Tabs.Remove(tab);
            var currentAnchor = tabs.Tabs.IndexOf(insertAfter);
            tabs.Tabs.Insert(currentAnchor >= 0 ? currentAnchor + 1 : Math.Min(anchorIndex, tabs.Tabs.Count), tab);
        }
        if (!activate && previousActive is not null) tabs.Select(previousActive);
        if (pdf is not null) { localPdfs.Add(tab.Id, pdf); tab.Title = pdf.Name; }
        if (blank && navigate) brandedBlankTabs.Add(tab.Id);
#if WINDOWS
        WebView view = pdf is not null ? new Platforms.Windows.PdfWebView() : new WebView();
#else
        WebView view = new WebView();
#endif
        view.HorizontalOptions = LayoutOptions.Fill; view.VerticalOptions = LayoutOptions.Fill; view.MinimumHeightRequest = 100;
        views.Add(tab.Id, view);
        var nativeReady = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        view.Navigating += (_, e) => {
            if ((blank || !navigate) && e.Url == "about:blank") return;
            if (!AllowsNavigation(view, e.Url)) { e.Cancel = true; Feedback("This type of link can’t be opened here."); return; }
#if ANDROID
            InvalidateTabPreview(view);
#endif
            InvalidateWebApp(view);
            brandedBlankTabs.Remove(tab.Id);
            tab.Loading = true; if (tabs.Active == tab) { UpdateAddressFromNavigation(tab, e.Url); UpdateLoadingIndicator(); blankSurface.IsVisible = false; }
            // Reveal the native surface when navigation starts. PDF loading must
            // not depend on a later completion callback to unhide a blank tab.
            UpdateTabs();
        };
        view.Navigated += (_, e) => {
#if WINDOWS
            if(e.Result!=WebNavigationResult.Success&&NativeIntegration.ConsumeLocalPdfRedirect(view))return;
            // MAUI collapses native cancellations and real failures into the same result.
            // Native completion uses navigation IDs/error codes and owns failure feedback.
            if(e.Result!=WebNavigationResult.Success)return;
#endif
            if (e.Url == "about:blank") {
                tab.Loading = false; tab.Url = ""; tab.Title = "New tab";
                if (tabs.Active == tab) UpdateAddressFromNavigation(tab, "");
                UpdateTabs(); return;
            }
            tab.Loading = false; tab.Url = e.Url; tab.CanGoBack = view.CanGoBack; tab.CanGoForward = view.CanGoForward;
            var isPdf = localPdfs.TryGetValue(tab.Id, out var document) && document.Allows(e.Url);
            if (isPdf) tab.Title = document!.Name;
            else if (Uri.TryCreate(e.Url, UriKind.Absolute, out var u)) tab.Title = u.Host;
#if ANDROID
            if (view.Handler?.PlatformView is global::Android.Webkit.WebView nativePage) SetTabTitle(view, nativePage.Title);
#endif
            if (tabs.Active == tab) { UpdateAddressFromNavigation(tab, e.Url);
#if !WINDOWS
                if (e.Result is WebNavigationResult.Failure or WebNavigationResult.Timeout) Feedback(PageLoadError);
#endif
            }
            UpdateTabs(); Save();
            if (e.Result == WebNavigationResult.Success) _ = DetectWebApp(view, e.Url);
        };
        view.HandlerChanged += async (_, _) => {
            if (view.Handler is null) return;
            try {
                await NativeIntegration.Attach(this, view);
#if ANDROID
                if(deferredAndroidLoads.Remove(view,out var pending))view.Source=pending;
#endif
                if (view == Current && !address.IsFocused) RestoreTabFocus(tab);
                nativeReady.TrySetResult(true);
            }
            catch (Exception) {
                Feedback("This tab couldn’t open. Please try a new tab.");
                nativeReady.TrySetResult(false);
            }
        };
#if ANDROID
        if(defer&&!activate&&!blank){deferredAndroidLoads[view]=url;tab.Title=new Uri(url).Host;UpdateTabs();return view;}
#endif
        if (!activate && previousActive is not null) { backgroundViews.Children.Add(view); UpdateTabs(); }
        else Select(tab);
        if ((navigate && !blank || !activate || !navigate) && !await nativeReady.Task.WaitAsync(TimeSpan.FromSeconds(30)))
            throw new InvalidOperationException("The native browser could not initialize this tab.");
        if (navigate && !blank) view.Source = url;
        if (blank && navigate && activate && Desktop) Dispatcher.Dispatch(FocusAddress);
        return view;
    }
    internal bool AllowsNavigation(WebView view, string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && BrowserPolicy.IsWeb(uri)) return true;
        var pair = views.FirstOrDefault(pair => pair.Value == view);
        return localPdfs.TryGetValue(pair.Key, out var pdf) && pdf.Allows(url);
    }
    internal async Task OpenPdf(string path,bool activate=true)
    {
        try {
            var pdf = new LocalPdfFile(path);
            while (Navigation.ModalStack.Count > 0) await Navigation.PopModalAsync();
            var existing = tabs.Tabs.FirstOrDefault(tab => localPdfs.TryGetValue(tab.Id, out var opened) && opened.Allows(pdf.Url));
            if (existing is not null){if(activate)Select(existing);}
            else await NewTab(pdf.Url, pdf: pdf,activate:activate);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or TimeoutException or InvalidOperationException)
        { await DisplayAlertAsync("Cannot open PDF", ex.Message, "OK"); }
    }
    void Select(TabState tab)
    {
        if (host.Content is WebView oldView && tabs.Tabs.FirstOrDefault(t => views.GetValueOrDefault(t.Id) == oldView) is { } previous && address.IsFocused) { var editing = AddressStateFor(previous); editing.Cursor = address.CursorPosition; editing.Selection = address.SelectionLength; }
        tabs.Select(tab); backgroundViews.Children.Remove(views[tab.Id]); host.Content = views[tab.Id];
        SetAddressText(AddressStateFor(tab).Draft ?? DisplayAddress(tab.Url));
        UpdateTabs(); ResizePage(); UpdateZoomIndicator(Current); RestoreTabFocus(tab);
    }
    void ResizePage()
    {
        if (!Desktop || pageViewport.Width <= 0) return;
        host.WidthRequest = Settings.WidePageLayout ? Math.Max(1024, pageViewport.Width) : pageViewport.Width;
        pageViewport.HorizontalScrollBarVisibility = Settings.WidePageLayout ? ScrollBarVisibility.Always : ScrollBarVisibility.Never;
    }
    const string PageLoadError="This page couldn’t load. Check your connection and try again.";
    internal bool PageLoadErrorVisible=>feedbackNotice.IsVisible&&feedbackText.Text==PageLoadError;
    internal void NativeNavigationStarted(WebView view)
    {
        if(view==Current&&PageLoadErrorVisible){feedbackVersion++;feedbackNotice.IsVisible=false;}
    }
    internal void NativeNavigationFinished(WebView view,bool failed)
    {
        var tab=tabs.Tabs.FirstOrDefault(tab=>views.GetValueOrDefault(tab.Id)==view);
        if(tab is null)return;tab.Loading=false;
        if(view==Current){UpdateLoadingIndicator();if(failed)Feedback(PageLoadError);else NativeNavigationStarted(view);}
    }
    internal void SetSiteIcon(WebView view,byte[]? bytes)
    {
        var tab=tabs.Tabs.FirstOrDefault(tab=>views.GetValueOrDefault(tab.Id)==view);
        if(tab is not null&&tabHeaders.TryGetValue(tab.Id,out var header))header.SetSiteIcon(bytes);
    }
    void UpdateTabs()
    {
        RefreshWebAppOffer();
        blankSurface.IsVisible = tabs.Active is { Url: "", Loading: false } activeBlank && brandedBlankTabs.Contains(activeBlank.Id);
#if WINDOWS
#endif
        tabCounter.Text = tabs.Tabs.Count.ToString();
        SemanticProperties.SetDescription(tabCounter, $"{tabs.Tabs.Count} open tabs. Open tab overview");
        if (!Desktop) { back.IsEnabled = Current?.CanGoBack == true; forward.IsEnabled = Current?.CanGoForward == true; UpdateLoadingIndicator(); return; }
        var live = tabs.Tabs.Select(tab => tab.Id).ToHashSet();
        foreach (var id in tabHeaders.Keys.Where(id => !live.Contains(id)).ToArray()) { tabStrip.Children.Remove(tabHeaders[id]); tabHeaders.Remove(id); }
        foreach (var tab in tabs.Tabs) {
            if (!tabHeaders.TryGetValue(tab.Id, out var header)) {
                header = new TabHeader(tab, () => Select(tab), () => CloseTab(tab), () => TabContextItems(tab), action => TabContextAction(tab, action));
                tabHeaders.Add(tab.Id, header); tabStrip.Children.Insert(tabs.Tabs.IndexOf(tab), header); header.ShowCreated();
            }
            Grid.SetColumn(header, tabs.Tabs.IndexOf(tab)); header.Update(tab, tab == tabs.Active);
        }
        if (tabStrip.ColumnDefinitions.Count != tabs.Tabs.Count) {
            tabStrip.ColumnDefinitions.Clear();
            foreach (var tab in tabs.Tabs) tabStrip.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }
        Border? selectedSurface = tabs.Active is { } selectedTab ? tabHeaders.GetValueOrDefault(selectedTab.Id) : null;
        tabPresentationButtons.Clear();
        back.IsEnabled = Current?.CanGoBack == true; forward.IsEnabled = Current?.CanGoForward == true; UpdateLoadingIndicator();
        ResizeTabs();
        RefreshThemePresentation();
        if (selectedSurface is { } selected) Dispatcher.Dispatch(async () => {
            if (selected.Parent == tabStrip) await tabViewport.ScrollToAsync(selected, ScrollToPosition.MakeVisible, false);
        });
    }
    void ResizeTabs()
    {
        var preferred = tabs.Tabs.Count * (Desktop ? 150 : 172) + Math.Max(0, tabs.Tabs.Count - 1) * tabStrip.ColumnSpacing;
        if (Desktop) tabRow.WidthRequest = Math.Min(desktopTabSpace, preferred + newTab.WidthRequest + 12);
        if (tabRow.Width <= 0 || tabs.Tabs.Count == 0) return;
        // Reserve the add button before sizing tabs, keeping it outside overflow content.
        var rowGaps = (tabRow.ColumnDefinitions.Count - 1) * tabRow.ColumnSpacing;
        var available = Math.Max(0, tabRow.Width - tabRow.Padding.HorizontalThickness - newTab.WidthRequest - rowGaps);
        var gaps = Math.Max(0, tabs.Tabs.Count - 1) * tabStrip.ColumnSpacing;
        var minimum = tabs.Tabs.Count * (Desktop ? 120 : 112) + gaps;
        var overflow = minimum > available;
        previousTabs.IsVisible = nextTabs.IsVisible = overflow;
        if (overflow) available = Math.Max(0, available - previousTabs.WidthRequest - nextTabs.WidthRequest);
        var viewportWidth = Math.Min(available, preferred);
        tabViewport.WidthRequest = viewportWidth;
        // Scroll only below the usable minimum; the + button remains visible even then.
        tabStrip.WidthRequest = Math.Max(viewportWidth, minimum);
    }
    void RevealSelectedTab()
    {
        Dispatcher.Dispatch(async () => {
            if (tabs.Active is { } active && tabHeaders.TryGetValue(active.Id, out var selected))
                await tabViewport.ScrollToAsync(selected, ScrollToPosition.MakeVisible, false);
        });
    }
    internal async Task CloseTab(TabState? tab = null)
    {
        tab ??= tabs.Active;
        if (tab is null || !tabs.Tabs.Contains(tab)) return;
        var wasActive = tabs.Active == tab;
        if (wasActive) host.Content = null;
        var view = views[tab.Id]; views.Remove(tab.Id); tabs.Close(tab);
        webApps.Remove(view); webAppChecks.Remove(view);
#if ANDROID
        tabPreviews.Remove(view);
        deferredAndroidLoads.Remove(view);
#endif
        backgroundViews.Children.Remove(view);
        brandedBlankTabs.Remove(tab.Id);
        NativeIntegration.Dispose(view);
#if !ANDROID
        view.Handler?.DisconnectHandler();
#endif
        localPdfs.Remove(tab.Id); addressStates.Remove(tab.Id);
        if (tabs.Active is null) await NewTab();
        else if (wasActive) Select(tabs.Active);
        else UpdateTabs();
        Save();
    }
    internal Task CloseView(WebView view) => tabs.Tabs.FirstOrDefault(tab => views.GetValueOrDefault(tab.Id) == view) is { } tab
        ? CloseTab(tab) : Task.CompletedTask;
    internal async Task NavigateInput(string text)
    {
#if WINDOWS
        var localInput = text.Trim().Trim('"');
        if (localInput.StartsWith("file:", StringComparison.OrdinalIgnoreCase) || Path.IsPathFullyQualified(localInput)) {
            await OpenPdf(localInput);
            return;
        }
#endif
        try { var uri = BrowserPolicy.Resolve(text, Settings.SearchTemplate); if (Current is { } view && tabs.Active is { } tab) { var editing = AddressStateFor(tab); editing.Draft = null; editing.AddressFocus = false; SetAddressText(uri.AbsoluteUri); view.Source = uri.AbsoluteUri; if (!Desktop) { address.Unfocus(); SetAddressText(DisplayAddress(uri.AbsoluteUri)); } FocusPage(view); } }
        catch (ArgumentException ex) { await DisplayAlertAsync("Address", ex.Message, "OK"); }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or TimeoutException) {
            Feedback("The page couldn’t open. Please try again.");
        }
    }
    internal async Task PermissionMessage(string message) => await DisplayAlertAsync("Website permission", message, "OK");
    internal Task<bool> Ask(string title, string message) => DisplayAlertAsync(title, message, "Allow once", "Deny");
    internal void Feedback(string text)
    {
        MainThread.BeginInvokeOnMainThread(() => {
            var version = ++feedbackVersion;
            feedbackText.Text = text;
            feedbackNotice.IsVisible = true;
            SemanticScreenReader.Default.Announce(text);
            Dispatcher.StartTimer(TimeSpan.FromSeconds(6), () => {
                if (version == feedbackVersion) feedbackNotice.IsVisible = false;
                return false;
            });
        });
    }
    internal void CycleTab() { if (tabs.Tabs.Count > 0) Select(tabs.Tabs[(tabs.Tabs.IndexOf(tabs.Active!) + 1) % tabs.Tabs.Count]); }
    void SelectAddressText() { address.CursorPosition = 0; address.SelectionLength = address.Text?.Length ?? 0; }
    internal void FocusAddress() { if (tabs.Active is { } tab) AddressStateFor(tab).AddressFocus = true; address.Focus(); SelectAddressText(); }
    internal async Task ReloadPage() {
        if (tabs.Active?.Loading == true) { NativeIntegration.Stop(Current!); tabs.Active.Loading = false; UpdateLoadingIndicator(); }
        else if (Current is not null && await DisplayAlertAsync("Reload page?", "Reloading a submitted form may repeat an action. Check the application before continuing.", "Reload", "Cancel")) Current.Reload();
    }
    void UpdateLoadingIndicator()
    {
        var loading = tabs.Active?.Loading == true;
        reload.Text = loading ? "×" : "↻";
        reload.FontSize = loading ? 13 : Desktop ? 16 : 22;
        ToolTipProperties.SetText(reload, loading ? "Stop loading" : "Reload page");
        SemanticProperties.SetDescription(reload, loading ? "Page loading. Stop loading" : "Reload page");
        loadingRing.IsVisible = loading;
        if (loadingAnimation == loading) return;
        loadingAnimation = loading;
        loadingRing.AbortAnimation("PageLoading");
        loadingRing.Rotation = 0;
        if (loading)
            new Animation(value => loadingRing.Rotation = value, 0, 360)
                .Commit(loadingRing, "PageLoading", 16, 1000, Easing.Linear, repeat: () => loadingAnimation);
    }
    protected override bool OnBackButtonPressed() { HandleBrowserBack(); return true; }
    internal void HandleBrowserBack()
    {
#if ANDROID
        if (address.IsFocused) { address.Unfocus(); if (tabs.Active is { } tab) { AddressStateFor(tab).Draft = null; AddressStateFor(tab).AddressFocus = false; SetAddressText(DisplayAddress(tab.Url)); } return; }
        if (Current?.Handler?.PlatformView is global::Android.Webkit.WebView native && native.CanGoBack()) { native.GoBack(); return; }
#endif
        if (Current?.CanGoBack == true) Current.GoBack(); else _ = ConfirmExit();
    }
    async Task ConfirmExit() { if (await DisplayAlertAsync("Close tab?", "You are at the beginning of this tab.", "Close tab", "Stay")) await CloseTab(); }
    public void Save()
    {
        Settings.RestoredOrigins = Settings.RestoreTabs ? tabs.Tabs.Select(x => BrowserPolicy.RestorationUrl(x.Url)).OfType<string>().Distinct().ToList() : [];
        store.Save(Settings);
    }
    async Task Menu()
    {
        var menuItems = new List<string> { "Home", "Tabs", "Incognito", "Activity", "Settings", "Zoom", "Page layout", "Downloads", "Bookmarks", "Business shortcuts", "Create website shortcut", "Install app", "Installed web apps", "Print", "Close tab", "Copy link", "Share link", "Open externally", "Fullscreen", "Clear browsing data", "About" };
        if (!Desktop) menuItems.Remove("Page layout");
        var choice = await ChooseAction("Browser menu", menuItems.ToArray());
        switch (choice)
        {
            case "Activity": await BrowserWork.Show(this); break;
            case "Incognito": await Incognito.Open(this); break;
            case "Home": if (string.IsNullOrWhiteSpace(Settings.HomeUrl)) await NewTab(); else await NavigateInput(Settings.HomeUrl); break;
            case "Close tab": await CloseTab(); break;
            case "Tabs": await TabActions(); break;
            case "Zoom": await ZoomMenu(); break;
            case "Page layout":
                var layout = await DisplayActionSheetAsync("Page layout", "Cancel", null, "Fit window", "Wide page — scroll sideways");
                if (layout is "Fit window" or "Wide page — scroll sideways") { Settings.WidePageLayout = layout != "Fit window"; ResizePage(); Save(); }
                break;
            case "Print": if (Current is { } view) await printer.PrintAsync(view); break;
            case "Downloads": await NativeIntegration.Downloads(this, Current); break;
            case "Bookmarks": await Links(false); break;
            case "Business shortcuts": await Links(true); break;
            case "Install app": await InstallCurrentWebApp(); break;
            case "Installed web apps": await ManageWebApps(); break;
            case "Create website shortcut": await WebsiteShortcuts.Create(this); break;
            case "Copy link": await Clipboard.SetTextAsync(CurrentUrl ?? ""); break;
            case "Share link": await Share.RequestAsync(new ShareTextRequest { Uri = CurrentUrl, Title = "Share link" }); break;
            case "Open externally": if (Uri.TryCreate(CurrentUrl, UriKind.Absolute, out var uri) && BrowserPolicy.IsWeb(uri) && await DisplayAlertAsync("Open external browser?", "The full URL will be shared with another app. Website cookies are not shared.", "Open", "Cancel")) await Launcher.OpenAsync(uri); break;
            case "Fullscreen": Settings.Fullscreen = !Settings.Fullscreen; NativeIntegration.Fullscreen(this, Settings.Fullscreen); break;
            case "Settings": await Configure(); break;
            case "Clear browsing data": await ClearData(); break;
            case "About": await ShowAboutPanel(); break;
        }
    }
    async Task TabActions()
    {
        if (tabs.Active is { } tab) await ShowTabActions(tab);
    }
    async Task ZoomMenu()
    {
        if (Current is not { } view) return;
#if WINDOWS
        if (view is not Platforms.Windows.PdfWebView) {
            await DisplayAlertAsync("Website zoom", "Use Ctrl+plus/minus, Ctrl+0 to reset, or Ctrl+mouse wheel. Native WebView2 zoom stays enabled.", "Done");
            return;
        }
#endif
        var zoom = await NativeIntegration.ReadZoom(view);
#if WINDOWS
        if (zoomShortcut.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Button anchor) {
            var flyout = new Microsoft.UI.Xaml.Controls.Flyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight };
            var popupStyle = new Microsoft.UI.Xaml.Style(typeof(Microsoft.UI.Xaml.Controls.FlyoutPresenter));
            popupStyle.Setters.Add(new Microsoft.UI.Xaml.Setter(Microsoft.UI.Xaml.FrameworkElement.RequestedThemeProperty, BrowserTheme.IsDark ? Microsoft.UI.Xaml.ElementTheme.Dark : Microsoft.UI.Xaml.ElementTheme.Light));
            flyout.FlyoutPresenterStyle = popupStyle;
            var row = new Microsoft.UI.Xaml.Controls.StackPanel { Orientation = Microsoft.UI.Xaml.Controls.Orientation.Horizontal, Spacing = 8, RequestedTheme = BrowserTheme.IsDark ? Microsoft.UI.Xaml.ElementTheme.Dark : Microsoft.UI.Xaml.ElementTheme.Light };
            var amount = new Microsoft.UI.Xaml.Controls.TextBlock { Text = zoom.ToString("P0"), Width = 52, VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment.Center, TextAlignment = Microsoft.UI.Xaml.TextAlignment.Center };
            var minus = new Microsoft.UI.Xaml.Controls.Button { Content = "−", Width = 32, MinWidth = 0 };
            var plus = new Microsoft.UI.Xaml.Controls.Button { Content = "+", Width = 32, MinWidth = 0 };
            var reset = new Microsoft.UI.Xaml.Controls.Button { Content = "Reset", MinWidth = 54 };
            async Task Apply(double delta, bool restore = false) {
                try {
                    await ChangeZoom(delta, restore);
                    if (view == Current) amount.Text = (await NativeIntegration.ReadZoom(view)).ToString("P0");
                } catch (Exception) { Feedback("Zoom controls aren’t ready. Please try again."); }
            }
            minus.Click += async (_, _) => await Apply(-0.1);
            plus.Click += async (_, _) => await Apply(0.1);
            reset.Click += async (_, _) => await Apply(0, true);
            row.Children.Add(minus); row.Children.Add(amount); row.Children.Add(plus); row.Children.Add(reset);
            flyout.Content = row; flyout.ShowAt(anchor); return;
        }
#endif
        var action = await DisplayActionSheetAsync($"Zoom — {zoom:P0}", "Cancel", null, "Zoom in", "Zoom out", "Reset (100%)");
        if (action == "Zoom in") await NativeIntegration.SetZoom(view, Math.Min(3, zoom + 0.1));
        else if (action == "Zoom out") await NativeIntegration.SetZoom(view, Math.Max(0.5, zoom - 0.1));
        else if (action == "Reset (100%)") await NativeIntegration.SetZoom(view, 1);
    }
    internal async Task ChangeZoom(double delta, bool reset = false)
    {
        if (Current is not { } view) return;
        await zoomGate.WaitAsync();
        try {
#if WINDOWS
            if (reset && tabs.Active is { } active && localPdfs.TryGetValue(active.Id, out var pdf) && pdf.Allows(active.Url)) {
                await NativeIntegration.ResetPdfZoom(view, pdf.Url);
                return;
            }
#endif
            var current = await NativeIntegration.ReadZoom(view);
            await NativeIntegration.SetZoom(view, reset ? 1 : ZoomPolicy.Next(current, delta));
#if WINDOWS
            RememberSiteZoom(view, NativeIntegration.Source(view), await NativeIntegration.ReadZoom(view));
#endif
        }
        catch (Exception) { Feedback("Zoom couldn’t be changed. Please try again."); }
        finally { zoomGate.Release(); }
    }
    async Task Links(bool business)
    {
        var list = business ? Settings.Shortcuts : Settings.Bookmarks;
        var action = await DisplayActionSheetAsync(business ? "Business shortcuts" : "Bookmarks", "Cancel", null, list.Select(x => x.Label).Concat(["Add", "Edit", "Delete"]).ToArray());
        if (action is "Add" or "Edit")
        {
            Bookmark? old = null;
            if (action == "Edit") { var selected = await DisplayActionSheetAsync("Edit", "Cancel", null, list.Select(x => x.Label).ToArray()); old = list.FirstOrDefault(x => x.Label == selected); if (old is null) return; }
            var label = await DisplayPromptAsync("Label", "Name", initialValue: old?.Label ?? ""); if (string.IsNullOrWhiteSpace(label)) return;
            var url = await DisplayPromptAsync("URL", "Complete HTTP(S) address. Avoid storing private links.", initialValue: old?.Url ?? CurrentUrl ?? "https://");
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !BrowserPolicy.IsWeb(uri)) return;
            if (old is not null) list.Remove(old); list.Add(new(label, uri.AbsoluteUri));
        }
        else if (action == "Delete") { var label = await DisplayActionSheetAsync("Delete", "Cancel", null, list.Select(x => x.Label).ToArray()); list.RemoveAll(x => x.Label == label); }
        else if (list.FirstOrDefault(x => x.Label == action) is { } link) await NavigateInput(link.Url);
        Save();
    }
    async Task ConfigureOption(string? option)
    {
        const string moreTabs = "Allow more than 8 tabs — reduces performance";
        switch (option)
        {
            case "Home URL": case "Business URL":
                var value = await DisplayPromptAsync(option, "Complete HTTP(S) address", initialValue: option == "Home URL" ? Settings.HomeUrl : Settings.BusinessUrl);
                if (Uri.TryCreate(value, UriKind.Absolute, out var u) && BrowserPolicy.IsWeb(u)) { if (option == "Home URL") Settings.HomeUrl = value; else Settings.BusinessUrl = value; } break;
            case "Search engine":
                var engine = await DisplayActionSheetAsync("Search engine", "Cancel", null, "Bing", "Google", "Brave", "Custom");
                if (engine == "Bing") Settings.SearchTemplate = "https://www.bing.com/search?q={query}";
                else if (engine == "Google") Settings.SearchTemplate = "https://www.google.com/search?q={query}";
                else if (engine == "Brave") Settings.SearchTemplate = "https://search.brave.com/search?q={query}";
                else if (engine == "Custom") { var template = await DisplayPromptAsync("Search", "HTTPS URL containing {query}", initialValue: Settings.SearchTemplate); if (template is not null) { try { BrowserPolicy.Resolve("example query", template); Settings.SearchTemplate = template; } catch (ArgumentException ex) { await DisplayAlertAsync("Search", ex.Message, "OK"); } } }
                break;
            case moreTabs:
                Settings.AllowMoreThanEightTabs = await DisplayAlertAsync(moreTabs, $"Currently {(Settings.AllowMoreThanEightTabs ? "enabled" : "disabled")}. Enable up to {TabRegistry.MaximumTabs} tabs on this Windows/Android user installation? More live tabs use additional memory and reduce performance. Disabling keeps existing tabs open but limits new tabs to eight.", "Enable", "Disable");
                break;
            case "Theme": var theme = await DisplayActionSheetAsync("Theme", "Cancel", null, "System", "Light", "Dark"); if (theme is "System" or "Light" or "Dark") Settings.Theme = theme; ApplyTheme(); break;
            case "Laravel Mode": Settings.VposMode = await DisplayAlertAsync("Laravel Mode", "Use the configured business URL on startup? Website authentication and permissions remain controlled by the website and OS.", "Enable", "Disable"); break;
            case "Restore tabs": Settings.RestoreTabs = await DisplayAlertAsync("Restore tabs", "Reopen eligible HTTPS origins only. Paths, query strings, fragments and form submissions are never restored.", "Enable", "Disable"); break;
            case "Fullscreen on Laravel Mode startup": Settings.Fullscreen = !Settings.Fullscreen; break;
            case "Site permissions": await DisplayAlertAsync("Permissions", "Permissions are allowed once per request and verified against the active HTTPS origin. No permanent website grants are saved. Unsupported capabilities are denied.", "OK"); break;
        }
        Save();
    }
    void ApplyTheme() { if (Application.Current is { } app) { app.UserAppTheme = Settings.Theme == "Dark" ? AppTheme.Dark : Settings.Theme == "Light" ? AppTheme.Light : AppTheme.Unspecified; BrowserTheme.Apply(app); RefreshThemePresentation(); } }
    internal void RefreshThemePresentation()
    {
        if (Application.Current is null) return;
        foreach (var backdrop in blankSurface.Children.OfType<BoxView>()) backdrop.Color = BrowserTheme.Color("CanvasBackground");
        foreach (var button in new[] { back, forward, reload, menu, previousTabs, nextTabs }) if (button is not null) button.TextColor = BrowserTheme.Color(button.IsEnabled ? "TextPrimary" : "TextDisabled");
        foreach (var (button, foreground) in tabPresentationButtons) button.TextColor = BrowserTheme.Color(foreground);
        webAppIcon.Invalidate();
#if WINDOWS
        zoomGlyph.Invalidate();
#endif
    }
    async Task ShowAbout()
    {
        var logo = new Image { Aspect = Aspect.AspectFit, HorizontalOptions = LayoutOptions.Center };
        logo.SetDynamicResource(Image.SourceProperty, "BrandImage"); logo.SetDynamicResource(WidthRequestProperty, "BrandImageWidth"); logo.SetDynamicResource(HeightRequestProperty, "BrandImageHeight");
        var name = new Label { Text = "VBrowser", FontSize = 22, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center };
        name.SetDynamicResource(IsVisibleProperty, "ShowBrandCaption");
        var details = new Label { Text = $"Version {AppInfo.VersionString}\n{DeviceInfo.Platform} {DeviceInfo.VersionString}\n{NativeIntegration.Diagnostics(Current)}", FontSize = 12, LineHeight = 1.4, HorizontalTextAlignment = TextAlignment.Center };
        details.SetDynamicResource(Label.TextColorProperty, "TextSecondary");
        var note = new Label { Text = "Native website sessions\nNo browsing history database", FontSize = 12, HorizontalTextAlignment = TextAlignment.Center };
        note.SetDynamicResource(Label.TextColorProperty, "TextSecondary");
        var separator = new BoxView { HeightRequest = 1 }; separator.SetDynamicResource(BoxView.ColorProperty, "ChromeBorder");
        var content = new VerticalStackLayout { Padding = 24, Spacing = 16, Children = { logo, name, details, separator, note, Make("Close", async () => await Navigation.PopModalAsync()) } };
        var card = new Border { Content = content, MaximumWidthRequest = 420, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 } };
        card.SetDynamicResource(BackgroundColorProperty, "DialogBackground"); card.SetDynamicResource(Border.StrokeProperty, "ChromeBorderBrush");
        await Navigation.PushModalAsync(new ContentPage { Content = new Grid { Padding = 20, Children = { card } } });
    }
    async Task ClearData()
    {
        if (Current is null) return;
        var panel = new BrowserPanel("Clear browsing data", 460, 440, "Cancel");
        panel.Body.Children.Add(new Label { Text = "Choose what to remove from all websites. Clear all also removes browsing and download history. Downloaded files, bookmarks and settings are kept. Open pages stay open.", FontSize = 13, Margin = new Thickness(4, 2, 4, 8) });
        var clear = new Button { Text = "Clear selected data", HeightRequest = Desktop ? 36 : 44, FontSize = 13 };
        var choices = new List<(string Kind, CheckBox Check)>();
        foreach (var option in new[] { ("Cache", "Cached files", "Saved images and files. Websites may load more slowly at first."), ("Cookies", "Cookies and sign-ins", "Signs you out of websites."), ("Site storage", "Website storage", "Removes saved website data and may sign you out.") }) {
            var check = new CheckBox { IsChecked = option.Item1 == "Cache", VerticalOptions = LayoutOptions.Center };
            SemanticProperties.SetDescription(check, option.Item2);
            check.CheckedChanged += (_, _) => clear.IsEnabled = choices.Any(choice => choice.Check.IsChecked);
            var detail = new Label { Text = option.Item3, FontSize = 12 }; detail.SetDynamicResource(Label.TextColorProperty, "TextSecondary");
            var row = new Grid { Padding = 8, ColumnSpacing = 8, ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Auto), new(GridLength.Star)) };
            row.Add(check, 0); row.Add(new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center, Children = { new Label { Text = option.Item2, FontSize = 14, FontAttributes = FontAttributes.Bold }, detail } }, 1);
            var card = new Border { Content = row, StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 } }; card.SetDynamicResource(BackgroundColorProperty, "DialogBackground");
            panel.Body.Children.Add(card); choices.Add((option.Item1, check));
        }
        var clearAll = new Button { Text = "Clear all", HeightRequest = Desktop ? 36 : 44, FontSize = 13 };
        async Task RemoveData(bool all) {
            var selected = choices.Where(choice => all || choice.Check.IsChecked).Select(choice => choice.Kind).ToArray();
            if (selected.Length == 0 || Current is not { } view) return;
            clearAll.IsEnabled = false; clear.IsEnabled = false; clear.Text = "Clearing…";
            foreach (var choice in choices) choice.Check.IsEnabled = false;
            try {
                if (selected.Length == 3) await NativeIntegration.Clear(view, "All");
                else foreach (var kind in selected) await NativeIntegration.Clear(view, kind);
                if(all)BrowserWork.ClearCompleted();
                if (all || selected.Contains("Cache")) { WebApps.ClearDiscoveryCache(); webApps.Clear(); RefreshWebAppOffer(); }
#if ANDROID
                tabPreviews.Clear();
                if (all) foreach (var open in views.Values) {
                    if (open.Handler?.PlatformView is global::Android.Webkit.WebView native) native.ClearHistory();
                }
                if (all) Platforms.Android.BrowserDownloads.ClearHistory();
#elif WINDOWS
                if (all) Platforms.Windows.BrowserDownloads.ClearHistory();
#endif
                if (Navigation.ModalStack.LastOrDefault() == panel) await Navigation.PopModalAsync(false);
                Feedback(selected.Length == 1 && selected[0] == "Cache" ? "Cache cleared." : "Browsing data cleared. You may need to sign in again.");
            }
            catch (Exception) { await panel.DisplayAlertAsync("Clear browsing data", "The selected data couldn’t be cleared. Please try again.", "OK"); }
            finally { clearAll.IsEnabled = true; clear.Text = "Clear selected data"; clear.IsEnabled = choices.Any(choice => choice.Check.IsChecked); foreach (var choice in choices) choice.Check.IsEnabled = true; }
        }
        clear.Clicked += async (_, _) => await RemoveData(false);
        clearAll.Clicked += async (_, _) => await RemoveData(true);
        panel.Footer.Children.Add(clear); panel.Footer.Children.Add(clearAll); panel.Footer.IsVisible = true;
        await Navigation.PushModalAsync(panel, false);
    }
}
