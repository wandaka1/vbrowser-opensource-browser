namespace VBrowser;

// A fixed close affordance stays outside scrolling content on every screen size.
internal sealed class BrowserPanel : ContentPage
{
    static bool Desktop => DeviceInfo.Platform == DevicePlatform.WinUI;
    internal VerticalStackLayout Body { get; } = new() { Padding = 12, Spacing = 6, MaximumWidthRequest = 600, HorizontalOptions = LayoutOptions.Fill };
    internal Grid Header { get; }
    internal VerticalStackLayout Footer { get; } = new() { Padding = new Thickness(16, 10), Spacing = 6, IsVisible = false };
    internal BrowserPanel(string title, double width = 620, double height = 560, string closeText = "Done")
    {
        SetDynamicResource(BackgroundColorProperty, "CanvasBackground");
        var close = new Button { Text = closeText, HeightRequest = Desktop ? 32 : 44, MinimumHeightRequest = 0, MinimumWidthRequest = 60, Padding = new Thickness(10, 0), FontSize = 13 };
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();
        SemanticProperties.SetDescription(close, "Close " + title);
        var heading = new Label { Text = title, FontSize = 17, FontAttributes = FontAttributes.Bold, VerticalTextAlignment = TextAlignment.Center };
        Header = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Auto)), Padding = new Thickness(12, 6), ColumnSpacing = 8 };
        Header.SetDynamicResource(BackgroundColorProperty, "ToolbarBackground");
        Header.Add(heading, 0); Header.Add(close, 1);
        var layout = new Grid { RowDefinitions = new RowDefinitionCollection(new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)) };
        layout.Add(Header, 0, 0);
        layout.Add(new ScrollView { Content = Body, VerticalScrollBarVisibility = ScrollBarVisibility.Default }, 0, 1);
        layout.Add(Footer, 0, 2);
        if (Desktop) {
            BackgroundColor = Colors.Transparent;
            var card = new Border { Content = layout, StrokeThickness = 1, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 } };
            card.SetDynamicResource(BackgroundColorProperty, "CanvasBackground"); card.SetDynamicResource(Border.StrokeProperty, "ChromeBorderBrush");
            var backdrop = new Grid { BackgroundColor = Color.FromArgb("#26000000"), Children = { card } };
            SizeChanged += (_, _) => { card.WidthRequest = Math.Max(220, Math.Min(width, Width - 32)); card.HeightRequest = Math.Max(160, Math.Min(height, Height - 32)); };
            Content = backdrop;
        }
        else Content = layout;
    }
    protected override bool OnBackButtonPressed() { _ = Navigation.PopModalAsync(); return true; }
    internal static Label Section(string text)
    {
        var label = new Label { Text = text, FontSize = 11, FontAttributes = FontAttributes.Bold, Margin = new Thickness(4, 8, 0, 0) };
        label.SetDynamicResource(Label.TextColorProperty, "TextSecondary");
        return label;
    }
    internal static View Row(string title, string? detail, Func<Task> action)
    {
        var text = new VerticalStackLayout { Padding = new Thickness(10, Desktop ? 8 : 10), Spacing = 2, InputTransparent = true };
        text.Children.Add(new Label { Text = title, FontSize = 14 });
        if (!string.IsNullOrEmpty(detail)) {
            var description = new Label { Text = detail, FontSize = 12, LineBreakMode = LineBreakMode.WordWrap };
            description.SetDynamicResource(Label.TextColorProperty, "TextSecondary"); text.Children.Add(description);
        }
        var tap = new Button { Text = "", MinimumHeightRequest = Desktop ? 34 : 44, Padding = 0, BackgroundColor = Colors.Transparent, BorderWidth = 0 };
        tap.SetDynamicResource(StyleProperty, "ChromeButtonStyle");
        SemanticProperties.SetDescription(tap, title + ". " + detail);
        tap.Clicked += async (_, _) => await action();
        var border = new Border { Content = new Grid { Children = { tap, text } }, StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 } };
        border.SetDynamicResource(BackgroundColorProperty, "DialogBackground");
        return border;
    }
    internal static View Toggle(string title, string detail, bool value, Action<bool> changed)
    {
        var toggle = new Switch { IsToggled = value, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.End, WidthRequest = Desktop ? 44 : 52 };
#if WINDOWS
        toggle.HandlerChanged += (_, _) => {
            if (toggle.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.ToggleSwitch native) {
                native.OnContent = ""; native.OffContent = ""; native.MinWidth = 0; native.Width = 44;
            }
        };
#endif
        toggle.SetDynamicResource(Switch.OnColorProperty, "Accent");
        SemanticProperties.SetDescription(toggle, title);
        toggle.Toggled += (_, args) => changed(args.Value);
        var description = new Label { Text = detail, FontSize = 12 };
        description.SetDynamicResource(Label.TextColorProperty, "TextSecondary");
        var text = new VerticalStackLayout { Spacing = 2, Children = { new Label { Text = title, FontSize = 14 }, description } };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Auto)), ColumnSpacing = 10, Padding = 10 };
        grid.Add(text, 0); grid.Add(toggle, 1);
        var border = new Border { Content = grid, StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 } };
        border.SetDynamicResource(BackgroundColorProperty, "DialogBackground");
        return border;
    }
}
