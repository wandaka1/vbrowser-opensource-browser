using Android.App;
using Android.Content.PM;
namespace VBrowser;
[Activity(Theme = "@style/Maui.SplashTheme", Icon = "@mipmap/appicon", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTop, WindowSoftInputMode = Android.Views.SoftInput.AdjustResize, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
[IntentFilter(new[] { Android.Content.Intent.ActionView }, Categories = new[] { Android.Content.Intent.CategoryDefault, Android.Content.Intent.CategoryBrowsable }, DataSchemes = new[] { "http", "https" })]
public class MainActivity : MauiAppCompatActivity
{
    public override bool OnKeyShortcut(Android.Views.Keycode keyCode,Android.Views.KeyEvent? e){
        if(keyCode==Android.Views.Keycode.N&&e?.IsCtrlPressed==true&&e.IsShiftPressed&&Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Page is MainPage page){_=Services.Incognito.Open(page);return true;}
        return base.OnKeyShortcut(keyCode,e);
    }
    protected override void OnActivityResult(int requestCode, Result resultCode, Android.Content.Intent? data)
    {
        if (Platforms.Android.DownloadDestination.Receive(requestCode, resultCode, data)) return;
        if (!Platforms.Android.WebsiteFilePicker.Receive(requestCode, resultCode, data))
            base.OnActivityResult(requestCode, resultCode, data);
    }
    protected override void OnDestroy()
    {
        Platforms.Android.DownloadDestination.Cancel();
        Platforms.Android.WebsiteFilePicker.Cancel();
        base.OnDestroy();
    }

    protected override void OnCreate(Android.OS.Bundle? savedInstanceState)
    {
        Platforms.Android.WebsiteShortcut.Receive(Intent);
        if ((savedInstanceState is null || Services.IncomingWebLinks.OpenLink is null) && Intent?.Action == Android.Content.Intent.ActionView)
            Services.IncomingWebLinks.Receive(Intent.DataString);
        base.OnCreate(savedInstanceState);
        if (Window is { } window) {
            AndroidX.Core.View.WindowCompat.SetDecorFitsSystemWindows(window, false);
            var content = FindViewById<global::Android.Views.View>(global::Android.Resource.Id.Content);
            if (content is not null) {
                AndroidX.Core.View.ViewCompat.SetOnApplyWindowInsetsListener(content, new SystemInsets());
                AndroidX.Core.View.ViewCompat.RequestApplyInsets(content);
            }
        }
        OnBackPressedDispatcher.AddCallback(this, new BrowserBack(this));
        if (Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault() is { } mauiWindow) Services.BrowserTheme.ApplyWindow(mauiWindow);
    }
    sealed class SystemInsets : Java.Lang.Object, AndroidX.Core.View.IOnApplyWindowInsetsListener
    {
        public AndroidX.Core.View.WindowInsetsCompat? OnApplyWindowInsets(global::Android.Views.View? view, AndroidX.Core.View.WindowInsetsCompat? insets)
        {
            if (view is null || insets is null) return insets;
            var bars = insets.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.SystemBars() | AndroidX.Core.View.WindowInsetsCompat.Type.DisplayCutout() | AndroidX.Core.View.WindowInsetsCompat.Type.Ime());
            if (bars is not null) view.SetPadding(bars.Left, bars.Top, bars.Right, bars.Bottom);
            return AndroidX.Core.View.WindowInsetsCompat.Consumed;
        }
    }
    protected override void OnResume()
    {
        base.OnResume();
        if (Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault() is { } window) Services.BrowserTheme.ApplyWindow(window);
    }
    sealed class BrowserBack(MainActivity activity) : AndroidX.Activity.OnBackPressedCallback(true)
    {
        public override void HandleOnBackPressed()
        {
            var page = Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Page;
            if (page?.Navigation.ModalStack.LastOrDefault() is { } modal) { modal.SendBackButtonPressed(); return; }
            if (page is MainPage browser) browser.HandleBrowserBack();
            else activity.MoveTaskToBack(true);
        }
    }
    protected override void OnNewIntent(Android.Content.Intent? intent)
    {
        base.OnNewIntent(intent);
        if (intent is not null) Intent = intent;
        Platforms.Android.WebsiteShortcut.Receive(intent);
        if (intent?.Action == Android.Content.Intent.ActionView) Services.IncomingWebLinks.Receive(intent.DataString);
    }
}
