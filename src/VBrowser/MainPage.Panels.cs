using VBrowser.Core;
using VBrowser.Services;

namespace VBrowser;

public sealed partial class MainPage
{
    static readonly (string Title, string[] Actions)[] MenuGroups = [
        ("Browse", ["Home", "Tabs", "Incognito", "Downloads", "Activity", "Bookmarks", "Business shortcuts"]),
        ("Apps", ["Install app", "Installed web apps"]),
        ("This page", ["Copy link", "Share link", "Create website shortcut", "Print", "Open externally"]),
        ("View", ["Zoom", "Page layout", "Fullscreen"]),
        ("Preferences", ["Settings", "Clear browsing data", "About"]),
        ("Tab", ["Close tab"])
    ];
    async Task<string?> ChooseAction(string title, string[] actions)
    {
#if WINDOWS
        if (menu.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Button anchor) {
            var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var flyout = new Microsoft.UI.Xaml.Controls.MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight };
            var style = new Microsoft.UI.Xaml.Style(typeof(Microsoft.UI.Xaml.Controls.MenuFlyoutPresenter));
            style.Setters.Add(new Microsoft.UI.Xaml.Setter(Microsoft.UI.Xaml.FrameworkElement.WidthProperty, 270d));
            style.Setters.Add(new Microsoft.UI.Xaml.Setter(Microsoft.UI.Xaml.FrameworkElement.MaxHeightProperty, Math.Max(180, Window.Height - 96)));
            style.Setters.Add(new Microsoft.UI.Xaml.Setter(Microsoft.UI.Xaml.FrameworkElement.RequestedThemeProperty, BrowserTheme.IsDark ? Microsoft.UI.Xaml.ElementTheme.Dark : Microsoft.UI.Xaml.ElementTheme.Light));
            flyout.MenuFlyoutPresenterStyle = style;
            Microsoft.UI.Xaml.Controls.MenuFlyoutItem Item(string action) {
                var item = new Microsoft.UI.Xaml.Controls.MenuFlyoutItem { Text = action == "Tabs" ? "Tab actions" : action, FontSize = 13, MinHeight = 32, Padding = new Microsoft.UI.Xaml.Thickness(10, 5, 10, 5) };
                var glyph = action switch { "Home" => "\uE80F", "Tabs" => "\uE8A5", "Downloads" => "\uE896", "Bookmarks" => "\uE734", "Settings" => "\uE713", "Clear browsing data" => "\uE74D", "About" => "\uE946", "Close tab" => "\uE711", _ => "\uE8A7" };
                item.Icon = new Microsoft.UI.Xaml.Controls.FontIcon { Glyph = glyph };
                if (action == "Close tab") item.KeyboardAcceleratorTextOverride = "Ctrl+W";
                item.Click += (_, _) => completion.TrySetResult(action);
                return item;
            }
            foreach (var group in MenuGroups) {
                var available = group.Actions.Where(actions.Contains).ToArray();
                if (available.Length == 0) continue;
                if (flyout.Items.Count > 0) flyout.Items.Add(new Microsoft.UI.Xaml.Controls.MenuFlyoutSeparator());
                if (group.Title is "This page" or "View") {
                    var submenu = new Microsoft.UI.Xaml.Controls.MenuFlyoutSubItem { Text = group.Title, Icon = new Microsoft.UI.Xaml.Controls.FontIcon { Glyph = group.Title == "View" ? "\uE890" : "\uE8A5" } };
                    foreach (var action in available) submenu.Items.Add(Item(action));
                    flyout.Items.Add(submenu);
                } else foreach (var action in available) flyout.Items.Add(Item(action));
            }
            flyout.Closed += (_, _) => completion.TrySetResult(null);
            flyout.ShowAt(anchor);
            return await completion.Task;
        }
#endif
        var result = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var panel = new BrowserPanel(title);
        var selected = false;
        panel.Disappearing += (_, _) => { if (!selected) result.TrySetResult(null); };
        foreach (var group in MenuGroups) {
          var available = group.Actions.Where(actions.Contains).ToArray();
          if (available.Length == 0) continue;
          panel.Body.Children.Add(BrowserPanel.Section(group.Title));
          foreach (var action in available) panel.Body.Children.Add(BrowserPanel.Row(action == "Tabs" ? "Tab actions" : action, null, async () => {
            if (selected) return;
            selected = true;
            await Navigation.PopModalAsync(false);
            result.TrySetResult(action);
        }));
        }
        await Navigation.PushModalAsync(panel, false);
        return await result.Task;
    }

    async Task ShowTabs()
    {
#if ANDROID
        await ShowAndroidTabs();
#else
        var panel = new BrowserPanel("Your tabs");
        void Populate()
        {
            panel.Body.Children.Clear();
            panel.Body.Children.Add(BrowserPanel.Row("+ New tab", $"{tabs.Tabs.Count} open · limit {TabLimit}", async () => { await Navigation.PopModalAsync(false); await NewTab(); }));
            foreach (var tab in tabs.Tabs.ToArray()) {
                var title = (tab == tabs.Active ? "● " : "") + tab.Title;
                var detail = tab.Url.Length == 0 ? "Search or enter an address" : Uri.TryCreate(tab.Url, UriKind.Absolute, out var uri) && BrowserPolicy.IsWeb(uri) ? uri.GetLeftPart(UriPartial.Authority) : "Local document";
                var row = BrowserPanel.Row(title, detail, async () => { Select(tab); await Navigation.PopModalAsync(false); });
                var close = new Button { Text = "×", FontSize = 22, WidthRequest = 44, MinimumHeightRequest = 52, Padding = 0 };
                SemanticProperties.SetDescription(close, "Close " + tab.Title);
                close.Clicked += async (_, _) => { await CloseTab(tab); Populate(); };
                var more = new Button { Text = "⋮", FontSize = 22, WidthRequest = 44, MinimumHeightRequest = 52, Padding = 0 };
                SemanticProperties.SetDescription(more, "Actions for " + tab.Title);
                more.Clicked += async (_, _) => { await Navigation.PopModalAsync(false); await ShowTabActions(tab); };
                var grid = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)), ColumnSpacing = 4 };
                grid.Add(row, 0); grid.Add(more, 1); grid.Add(close, 2); panel.Body.Children.Add(grid);
            }
            panel.Body.Children.Add(BrowserPanel.Row("Close all tabs", "Return to one fresh tab", async () => {
                if (!await panel.DisplayAlertAsync("Close all tabs?", "Pages with unfinished work will be closed.", "Close all", "Cancel")) return;
                foreach (var tab in tabs.Tabs.ToArray()) await CloseTab(tab);
                Populate();
            }));
        }
        Populate();
        await Navigation.PushModalAsync(panel, false);
#endif
    }

    async Task Configure()
    {
        var panel = new BrowserPanel("Settings");
        var body = panel.Body;
        body.Children.Add(BrowserPanel.Section("APPEARANCE"));
        var theme = SettingButton(Settings.Theme);
        theme.Clicked += async (_, _) => {
            var value = await SelectSetting(theme, "Theme", ["System", "Light", "Dark"]);
            if (value is not ("System" or "Light" or "Dark")) return;
            Settings.Theme = value; theme.Text = value + "  ▾"; ApplyTheme(); Save();
        };
        body.Children.Add(Field("Theme", theme));

        body.Children.Add(BrowserPanel.Section("SEARCH & START PAGE"));
        var engines = new Dictionary<string, string> { ["Bing"] = "https://www.bing.com/search?q={query}", ["Google"] = "https://www.google.com/search?q={query}", ["Brave"] = "https://search.brave.com/search?q={query}" };
        string EngineName() => engines.FirstOrDefault(pair => pair.Value == Settings.SearchTemplate).Key ?? "Custom";
        var search = SettingButton(EngineName());
        search.Clicked += async (_, _) => {
            var value = await SelectSetting(search, "Search engine", ["Bing", "Google", "Brave", "Custom"]);
            if (value is not null && engines.TryGetValue(value, out var template)) { Settings.SearchTemplate = template; Save(); }
            else if (value == "Custom") {
                var custom = await panel.DisplayPromptAsync("Custom search", "HTTPS address containing {query}", initialValue: Settings.SearchTemplate);
                if (custom is null) return;
                try { BrowserPolicy.Resolve("example query", custom); Settings.SearchTemplate = custom; Save(); }
                catch (ArgumentException ex) { await panel.DisplayAlertAsync("Search engine", ex.Message, "OK"); }
            }
            search.Text = EngineName() + "  ▾";
        };
        body.Children.Add(Field("Search engine", search));
#if ANDROID
        body.Children.Add(BrowserPanel.Row("Default browser", "Choose VBrowser to open web links from other apps", () => Platforms.Android.DefaultBrowser.Choose(this)));
#endif
        body.Children.Add(UrlField("Home address", "Leave empty for the new-tab screen", Settings.HomeUrl, value => Settings.HomeUrl = value, true));
        body.Children.Add(BrowserPanel.Toggle("Restore tabs", "Reopen website homepages from your last session.", Settings.RestoreTabs, value => { Settings.RestoreTabs = value; Save(); }));

        body.Children.Add(BrowserPanel.Section("DOWNLOADS"));
        body.Children.Add(BrowserPanel.Toggle("Ask where to save downloads", "Choose a location for each file.", Settings.AskDownloadLocation, value => { Settings.AskDownloadLocation = value; Save(); }));
#if WINDOWS
        body.Children.Add(BrowserPanel.Row("Download folder", string.IsNullOrWhiteSpace(Settings.DownloadDirectory) ? "Windows Downloads" : Settings.DownloadDirectory, async () => {
            var picker = new global::Windows.Storage.Pickers.FolderPicker();
            picker.FileTypeFilter.Add("*");
            var native = (Microsoft.UI.Xaml.Window)Window.Handler!.PlatformView!;
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(native));
            if (await picker.PickSingleFolderAsync() is { } folder) { Settings.DownloadDirectory = folder.Path; Save(); Feedback("Download folder updated."); }
        }));
#endif
        body.Children.Add(BrowserPanel.Section("TABS & PERFORMANCE"));
        body.Children.Add(BrowserPanel.Toggle("Allow more than 8 tabs", "Uses more memory and may slow the browser. Maximum 64 tabs.", Settings.AllowMoreThanEightTabs, value => { Settings.AllowMoreThanEightTabs = value; Save(); }));
        if (Desktop) body.Children.Add(BrowserPanel.Toggle("Wide pages", "Keep a desktop page width and scroll sideways in a narrow window.", Settings.WidePageLayout, value => { Settings.WidePageLayout = value; ResizePage(); Save(); }));

        body.Children.Add(BrowserPanel.Section("BUSINESS MODE"));
        body.Children.Add(UrlField("Business address", "Website opened by Laravel Mode", Settings.BusinessUrl, value => Settings.BusinessUrl = value, true));
        body.Children.Add(BrowserPanel.Toggle("Laravel Mode", "Open your configured business website on startup.", Settings.VposMode, value => { Settings.VposMode = value; Save(); }));
        body.Children.Add(BrowserPanel.Toggle("Fullscreen on business startup", "Use fullscreen when Laravel Mode starts.", Settings.Fullscreen, value => { Settings.Fullscreen = value; Save(); }));

        body.Children.Add(BrowserPanel.Section("PRIVACY & ABOUT"));
        body.Children.Add(BrowserPanel.Row("Website permissions", "Camera, microphone and location", () => panel.DisplayAlertAsync("Website permissions", "Permissions are requested per use for the active HTTPS website. There are no saved permanent website grants.", "OK")));
        body.Children.Add(BrowserPanel.Row("Clear browsing data", "Cookies, cache and website storage", ClearData));
        body.Children.Add(BrowserPanel.Row("About VBrowser", "Version " + AppInfo.VersionString, ShowAboutPanel));
        var sections = new Dictionary<string, List<View>> { ["General"] = [], ["Tabs"] = [], ["Business"] = [], ["Privacy"] = [] };
        var category = "General";
        foreach (var row in body.Children.OfType<View>().ToArray()) {
            if (row is Label label) category = label.Text switch { "TABS & PERFORMANCE" => "Tabs", "BUSINESS MODE" => "Business", "PRIVACY & ABOUT" => "Privacy", _ => "General" };
            sections[category].Add(row);
        }
        body.Children.Clear();
        var navigation = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Star), new(GridLength.Star), new(GridLength.Star)), ColumnSpacing = 4 };
        var sectionContent = new VerticalStackLayout { Spacing = 6 };
        var buttons = new Dictionary<string, Button>();
        void ShowSection(string name)
        {
            sectionContent.Children.Clear();
            foreach (var row in sections[name]) sectionContent.Children.Add(row);
            foreach (var pair in buttons) {
                pair.Value.SetDynamicResource(BackgroundColorProperty, pair.Key == name ? "ButtonBackground" : "CanvasBackground");
                pair.Value.FontAttributes = pair.Key == name ? FontAttributes.Bold : FontAttributes.None;
                SemanticProperties.SetHint(pair.Value, pair.Key == name ? "Selected category" : "Open category");
            }
        }
        foreach (var name in sections.Keys) {
            var button = new Button { Text = name, FontSize = 12, HeightRequest = Desktop ? 32 : 44, MinimumHeightRequest = 0, Padding = new Thickness(4, 0), CornerRadius = 6 };
            button.Clicked += (_, _) => ShowSection(name);
            navigation.Add(button, buttons.Count); buttons.Add(name, button);
        }
        body.Children.Add(navigation); body.Children.Add(sectionContent); ShowSection("General");
        await Navigation.PushModalAsync(panel, false);
    }

    static View Field(string title, View input)
    {
        if (input is Button) {
            var row = new Grid { Padding = new Thickness(12, 8), ColumnSpacing = 12, ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Auto)) };
            var label = new Label { Text = title, FontSize = 14, VerticalOptions = LayoutOptions.Center };
            row.Add(label, 0); row.Add(input, 1);
            var card = new Border { Content = row, StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 } };
            card.SetDynamicResource(BackgroundColorProperty, "DialogBackground");
            SemanticProperties.SetDescription(input, title);
            return card;
        }
        var stack = new VerticalStackLayout { Padding = new Thickness(10, 6), Spacing = 1, Children = { new Label { Text = title, FontSize = 12 }, input } };
        var border = new Border { Content = stack, StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 } };
        border.SetDynamicResource(BackgroundColorProperty, "DialogBackground");
        return border;
    }

    static Button SettingButton(string value) => new() { Text = value + "  ▾", FontSize = 13, WidthRequest = Desktop ? 160 : 140, HeightRequest = Desktop ? 34 : 44, MinimumHeightRequest = 0, Padding = new Thickness(10, 0), CornerRadius = 6 };

    async Task<string?> SelectSetting(Button anchor, string title, string[] values)
    {
#if WINDOWS
        if (anchor.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Button native) {
            var result = new TaskCompletionSource<string?>();
            var flyout = new Microsoft.UI.Xaml.Controls.MenuFlyout();
            foreach (var value in values) {
                var item = new Microsoft.UI.Xaml.Controls.MenuFlyoutItem { Text = value };
                item.Click += (_, _) => result.TrySetResult(value); flyout.Items.Add(item);
            }
            flyout.Closed += (_, _) => result.TrySetResult(null);
            flyout.ShowAt(native); return await result.Task;
        }
#endif
        var selected = await DisplayActionSheetAsync(title, "Cancel", null, values);
        return values.Contains(selected) ? selected : null;
    }

    View UrlField(string title, string hint, string current, Action<string> set, bool allowBlank)
    {
        var input = new Entry { Text = current, Placeholder = hint, Keyboard = Keyboard.Url, FontSize = 14, HeightRequest = Desktop ? 32 : 44, MinimumHeightRequest = 0, IsSpellCheckEnabled = false, IsTextPredictionEnabled = false, ClearButtonVisibility = ClearButtonVisibility.WhileEditing };
        var error = new Label { FontSize = 12, IsVisible = false };
        error.SetDynamicResource(Label.TextColorProperty, "Danger");
        void Commit()
        {
            var value = input.Text?.Trim() ?? "";
            var valid = value.Length == 0 && allowBlank || Uri.TryCreate(value, UriKind.Absolute, out var uri) && BrowserPolicy.IsWeb(uri);
            error.IsVisible = !valid;
            if (!valid) { error.Text = "Enter a complete HTTP or HTTPS address."; return; }
            set(value); Save();
        }
        input.Completed += (_, _) => Commit(); input.Unfocused += (_, _) => Commit();
        return Field(title, new VerticalStackLayout { Spacing = 3, Children = { input, error } });
    }

    async Task ShowAboutPanel()
    {
        var panel = new BrowserPanel("About VBrowser");
        panel.Body.Children.Add(new Label { Text = "VBrowser", FontSize = 27, FontAttributes = FontAttributes.Bold });
        panel.Body.Children.Add(new Label { Text = $"Version {AppInfo.VersionString}\n{DeviceInfo.Platform} {DeviceInfo.VersionString}\n{NativeIntegration.Diagnostics(Current)}", FontSize = 14, LineHeight = 1.5 });
        panel.Body.Children.Add(new Label { Text = "Native website sessions. No browsing-history database.", FontSize = 13 });
        await Navigation.PushModalAsync(panel, false);
    }
}
