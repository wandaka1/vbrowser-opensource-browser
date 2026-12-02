namespace VBrowser.Services;

// Presentation only: reuse the existing Light/Dark/System setting unchanged.
internal static class BrowserTheme
{
    static ResourceDictionary? palette;
    static bool? appliedDark;
    internal static bool IsDark => Application.Current is { } app && (app.UserAppTheme == AppTheme.Dark || app.UserAppTheme == AppTheme.Unspecified && app.RequestedTheme == AppTheme.Dark);
    internal static Color Color(string key) => (Color)Application.Current!.Resources[key];
    internal static void Apply(Application app)
    {
        var dark = IsDark;
        if (appliedDark != dark || palette is null) {
            var next = dark ? (ResourceDictionary)new Resources.Styles.DarkPalette() : new Resources.Styles.LightPalette();
            if (palette is not null) app.Resources.MergedDictionaries.Remove(palette);
            app.Resources.MergedDictionaries.Add(next); palette = next; appliedDark = dark;
        }
        foreach (var window in app.Windows) ApplyWindow(window);
    }

    internal static void ApplyWindow(Window window)
    {
#if WINDOWS
        if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window native) return;
        if (native.Content is Microsoft.UI.Xaml.FrameworkElement content) {
            content.RequestedTheme = IsDark ? Microsoft.UI.Xaml.ElementTheme.Dark : Microsoft.UI.Xaml.ElementTheme.Light;

        }
        var resources = Microsoft.UI.Xaml.Application.Current.Resources;
        Microsoft.UI.Xaml.Media.SolidColorBrush Brush(string key) => new(ToNative(Color(key)));
        var dialogStyle = new Microsoft.UI.Xaml.Style(typeof(Microsoft.UI.Xaml.Controls.ContentDialog));
        dialogStyle.Setters.Add(new Microsoft.UI.Xaml.Setter(Microsoft.UI.Xaml.Controls.Control.BackgroundProperty, Brush("DialogBackground")));
        dialogStyle.Setters.Add(new Microsoft.UI.Xaml.Setter(Microsoft.UI.Xaml.Controls.Control.ForegroundProperty, Brush("TextPrimary")));
        dialogStyle.Setters.Add(new Microsoft.UI.Xaml.Setter(Microsoft.UI.Xaml.Controls.Control.BorderBrushProperty, Brush("ChromeBorder")));
        dialogStyle.Setters.Add(new Microsoft.UI.Xaml.Setter(Microsoft.UI.Xaml.Controls.Control.CornerRadiusProperty, new Microsoft.UI.Xaml.CornerRadius(8)));
        dialogStyle.Setters.Add(new Microsoft.UI.Xaml.Setter(Microsoft.UI.Xaml.FrameworkElement.HorizontalAlignmentProperty, Microsoft.UI.Xaml.HorizontalAlignment.Center));
        dialogStyle.Setters.Add(new Microsoft.UI.Xaml.Setter(Microsoft.UI.Xaml.FrameworkElement.VerticalAlignmentProperty, Microsoft.UI.Xaml.VerticalAlignment.Center));
        dialogStyle.Setters.Add(new Microsoft.UI.Xaml.Setter(Microsoft.UI.Xaml.FrameworkElement.MaxWidthProperty, 460d));
        dialogStyle.Setters.Add(new Microsoft.UI.Xaml.Setter(Microsoft.UI.Xaml.FrameworkElement.MaxHeightProperty, Math.Max(260, Math.Min(640, window.Height - 96))));
        resources[typeof(Microsoft.UI.Xaml.Controls.ContentDialog)] = dialogStyle;
        resources["ContentDialogBackground"] = Brush("DialogBackground"); resources["ContentDialogForeground"] = Brush("TextPrimary");
        resources["ContentDialogTitleForeground"] = Brush("TextPrimary"); resources["ContentDialogBorderBrush"] = Brush("ChromeBorder");
        if (!Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported()) return;
        var title = native.AppWindow.TitleBar;
        title.BackgroundColor = ToNative(Color("TabStripBackground")); title.ForegroundColor = ToNative(Color("TextPrimary"));
        title.InactiveBackgroundColor = ToNative(Color("TabStripBackground")); title.InactiveForegroundColor = ToNative(Color("TextSecondary"));
        title.ButtonBackgroundColor = title.ButtonInactiveBackgroundColor = ToNative(Color("TabStripBackground"));
        title.ButtonForegroundColor = ToNative(Color("TextPrimary")); title.ButtonInactiveForegroundColor = ToNative(Color("TextSecondary"));
        title.ButtonHoverBackgroundColor = ToNative(Color("HoverBackground")); title.ButtonHoverForegroundColor = ToNative(Color("TextPrimary"));
        title.ButtonPressedBackgroundColor = ToNative(Color("PressedBackground")); title.ButtonPressedForegroundColor = ToNative(Color("TextPrimary"));
#elif ANDROID
        if (Platform.CurrentActivity?.Window is not { } native) return;
        Platform.CurrentActivity.FindViewById<Android.Views.View>(Android.Resource.Id.Content)?.SetBackgroundColor(ToNative(Color("CanvasBackground")));
        var controller = AndroidX.Core.View.WindowCompat.GetInsetsController(native, native.DecorView);
        if (controller is not null) { controller.AppearanceLightStatusBars = !IsDark; controller.AppearanceLightNavigationBars = !IsDark; }
        if (!OperatingSystem.IsAndroidVersionAtLeast(35)) {
#pragma warning disable CA1422, CS0618
            native.SetStatusBarColor(ToNative(Color("TabStripBackground")));
            native.SetNavigationBarColor(ToNative(Color("ToolbarBackground")));
#pragma warning restore CA1422, CS0618
        }
#endif
    }

    internal static void StyleTabInteraction(Button button)
    {
#if WINDOWS
        if (button.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.Button native) return;
        var duration = new global::Windows.UI.ViewManagement.UISettings().AnimationsEnabled ? "0:0:0.14" : "0:0:0";
        // Own the pointer feedback in one native template. MAUI background setters
        // cannot introduce a second, darker Windows button rectangle underneath it.
        var resources = Microsoft.UI.Xaml.Application.Current.Resources;
        resources["TabFeedbackDuration"] = new Microsoft.UI.Xaml.Duration(new TimeSpan(0, 0, 0, 0, duration == "0:0:0.14" ? 140 : 0));
        native.Template = (Microsoft.UI.Xaml.Controls.ControlTemplate)resources["SubtleTabInteractionTemplate"];
        native.Padding = new Microsoft.UI.Xaml.Thickness(0);
        native.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
        native.UseSystemFocusVisuals = true;
#endif
    }

    internal static void StyleNewTab(Button button)
    {
#if WINDOWS
        if (button.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.Button native) return;
        // Do not mix MAUI hover setters with WinUI's animated title-bar button template.
        // The glyph and hit target remain constant in every pointer state. Native keyboard
        // focus visuals and Button click/keyboard/accessibility behavior are preserved.
        native.Template = (Microsoft.UI.Xaml.Controls.ControlTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load("""
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
              <Grid Background="Transparent">
                <ContentPresenter Content="{TemplateBinding Content}"
                  Foreground="{TemplateBinding Foreground}"
                  FontFamily="{TemplateBinding FontFamily}" FontSize="{TemplateBinding FontSize}"
                  HorizontalAlignment="Center" VerticalAlignment="Center" />
              </Grid>
            </ControlTemplate>
            """);
        native.Padding = new Microsoft.UI.Xaml.Thickness(0);
        native.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
        native.UseSystemFocusVisuals = true;
#endif
    }

    internal static void StyleAddress(Entry entry)
    {
#if WINDOWS
        if (entry.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.TextBox native) return;
        native.BorderThickness = new Microsoft.UI.Xaml.Thickness(0); native.Padding = new Microsoft.UI.Xaml.Thickness(0);
        native.MinHeight = 0; native.CornerRadius = new Microsoft.UI.Xaml.CornerRadius(0);
        var transparent = new Microsoft.UI.Xaml.Media.SolidColorBrush(global::Windows.UI.Color.FromArgb(0, 0, 0, 0));
        foreach (var key in new[] { "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused", "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused" }) native.Resources[key] = transparent;
        // A first mouse release can otherwise replace focus-time selection with a caret.
        // Subsequent clicks keep native caret, drag-selection and context-menu behavior.
        var selectOnRelease = false;
        native.GotFocus += (_, _) => selectOnRelease = native.FocusState == Microsoft.UI.Xaml.FocusState.Pointer;
        native.LostFocus += (_, _) => selectOnRelease = false;
        native.AddHandler(Microsoft.UI.Xaml.UIElement.PointerReleasedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => {
            if (!selectOnRelease) return;
            selectOnRelease = false;
            native.SelectAll();
        }), true);
#elif ANDROID
        if (entry.Handler?.PlatformView is Android.Widget.EditText native) {
            native.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
            native.SetPadding(0, 0, 0, 0);
            native.SetSelectAllOnFocus(true);
        }
#endif
    }
#if WINDOWS
    static global::Windows.UI.Color ToNative(Color color) => global::Windows.UI.Color.FromArgb((byte)(255 * color.Alpha), (byte)(255 * color.Red), (byte)(255 * color.Green), (byte)(255 * color.Blue));
#elif ANDROID
    static Android.Graphics.Color ToNative(Color color) => new((byte)(255 * color.Red), (byte)(255 * color.Green), (byte)(255 * color.Blue), (byte)(255 * color.Alpha));
#endif
}
