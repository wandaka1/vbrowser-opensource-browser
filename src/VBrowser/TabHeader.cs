using VBrowser.Core;

namespace VBrowser;

internal sealed class TabHeader : Border
{
    readonly Label title;
    readonly Image siteIcon=new(){WidthRequest=16,HeightRequest=16,InputTransparent=true};
    readonly Label fallback=new(){Text="◉",FontSize=14,WidthRequest=16,VerticalTextAlignment=TextAlignment.Center,InputTransparent=true};
    internal void SetSiteIcon(byte[]? bytes){siteIcon.Source=bytes is {Length:>0}?ImageSource.FromStream(()=>new MemoryStream(bytes)):null;siteIcon.IsVisible=bytes is {Length:>0};fallback.IsVisible=!siteIcon.IsVisible;}
    readonly Button selectControl;
    bool? selected;
    internal TabHeader(TabState tab, Action select, Func<Task> close, Func<(string Label, bool Enabled)[]> items, Func<string, Task> invoke)
    {
        StrokeThickness = 0;
        Padding = 0;
        HeightRequest = 32;
        VerticalOptions = LayoutOptions.Fill;
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 5 };
        var choose = new Button { Text = "", MinimumHeightRequest = 0, MinimumWidthRequest = 0, Padding = 0, VerticalOptions = LayoutOptions.Fill, HorizontalOptions = LayoutOptions.Fill };
        choose.SetDynamicResource(StyleProperty, "QuietTabButtonStyle");
        choose.HandlerChanged += (_, _) => Services.BrowserTheme.StyleTabInteraction(choose);
        selectControl = choose;
        choose.Clicked += (_, _) => select();
        SemanticProperties.SetDescription(choose, "Select " + tab.Title);
        title = new Label { Text = tab.Title, FontSize = 11, VerticalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.TailTruncation, InputTransparent = true, Margin = new Thickness(8, 0, 4, 0) };
        var closeButton = new Button { Text = "", WidthRequest = 24, MinimumHeightRequest = 0, MinimumWidthRequest = 0, Padding = 0, VerticalOptions = LayoutOptions.Fill };
        closeButton.SetDynamicResource(StyleProperty, "QuietTabButtonStyle");
        closeButton.HandlerChanged += (_, _) => Services.BrowserTheme.StyleTabInteraction(closeButton);
        closeButton.SetDynamicResource(Button.TextColorProperty, "TextSecondary");
        SemanticProperties.SetDescription(closeButton, "Close " + tab.Title);
        closeButton.Clicked += async (_, _) => await close();
#if WINDOWS
        void AttachContext(View control)
        {
            control.HandlerChanged += (_, _) => {
                if (control.Handler?.PlatformView is not Microsoft.UI.Xaml.FrameworkElement native) return;
                var flyout = new Microsoft.UI.Xaml.Controls.MenuFlyout();
                flyout.Opening += (_, _) => {
                    flyout.Items.Clear();
                    foreach (var item in items()) {
                        var command = new Microsoft.UI.Xaml.Controls.MenuFlyoutItem { Text = item.Label, IsEnabled = item.Enabled, FontSize = 13, MinHeight = 30, Padding = new Microsoft.UI.Xaml.Thickness(12, 5, 12, 5) };
                        command.Click += async (_, _) => await invoke(item.Label);
                        flyout.Items.Add(command);
                    }
                };
                native.ContextFlyout = flyout;
            };
        }
        AttachContext(choose); AttachContext(closeButton); AttachContext(this);
        HandlerChanged += (_, _) => {
            if (Handler?.PlatformView is not Microsoft.UI.Xaml.FrameworkElement surface) return;
            surface.AddHandler(Microsoft.UI.Xaml.UIElement.PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, args) => {
                // Native buttons already select/close on Click. Handle only the
                // uncovered border, preventing two selections from a single click.
                for (var source = args.OriginalSource as Microsoft.UI.Xaml.DependencyObject; source is not null && source != surface; source = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(source))
                    if (source is Microsoft.UI.Xaml.Controls.Button) return;
                var point = args.GetCurrentPoint(surface);
                // Include the visible border/top edge, leaving the close control
                // to its own handler. This uses the real surface, not an overlay.
                if (point.Properties.IsLeftButtonPressed && point.Position.X < surface.ActualWidth - 24) select();
            }), true);
        };
#endif
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Auto)), ColumnSpacing = 0 };
        var closeGlyph = new Label { Text = "×", FontSize = 13, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center, InputTransparent = true };
        closeGlyph.SetDynamicResource(Label.TextColorProperty, "TextSecondary");
        siteIcon.IsVisible=false;title.Margin=new Thickness(0,0,4,0);fallback.SetDynamicResource(Label.TextColorProperty,"TextSecondary");
        var label=new Grid{InputTransparent=true,ColumnDefinitions=new ColumnDefinitionCollection(new(GridLength.Auto),new(GridLength.Star)),ColumnSpacing=6,Margin=new Thickness(8,0,0,0)};
        label.Add(new Grid{Children={siteIcon,fallback}},0);label.Add(title,1);
        grid.Add(new Grid { Children = { choose, label } }, 0); grid.Add(new Grid { WidthRequest = 24, Children = { closeButton, closeGlyph } }, 1);
        Content = grid;
    }
    internal void ShowCreated()
    {
#if WINDOWS
        if (!new global::Windows.UI.ViewManagement.UISettings().AnimationsEnabled) return;
#endif
        void Begin(object? sender, EventArgs args)
        {
            Loaded -= Begin;
            var brush = new SolidColorBrush(Color.FromArgb("#25BFEF"));
            Stroke = brush; StrokeThickness = 1;
            new Animation(value => brush.Color = Color.FromRgba(0.145, 0.749, 0.937, value), 0.65, 0)
                .Commit(this, "CreatedTab", 16, 750, Easing.CubicOut, finished: (_, _) => StrokeThickness = 0);
        }
        if (IsLoaded) Begin(this, EventArgs.Empty); else Loaded += Begin;
        Unloaded += (_, _) => this.AbortAnimation("CreatedTab");
    }
    internal void Update(TabState tab, bool active)
    {
        var caption = tab.Title + (tab.IsMuted ? " · muted" : "");
        if (title.Text != caption) { title.Text = caption; SemanticProperties.SetDescription(selectControl, "Select " + caption); }
        if (selected == active) return;
        selected = active;
        SetDynamicResource(BackgroundColorProperty, active ? "TabActiveBackground" : "TabInactiveBackground");
        title.SetDynamicResource(Label.TextColorProperty, active ? "TextPrimary" : "TextSecondary");
    }
}
