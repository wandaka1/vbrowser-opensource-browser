using Android.Content;
using Android.Content.PM;
using Android.Graphics.Drawables;
using VBrowser.Core;
namespace VBrowser.Platforms.Android;
internal static class WebAppLauncher
{
    internal static Intent IntentFor(Context context, WebAppInfo app) => new Intent(context, typeof(WebAppActivity)).SetAction(Intent.ActionView).SetData(global::Android.Net.Uri.Parse("vbrowser-webapp://" + app.Id)).PutExtra("app_id",app.Id).AddFlags(ActivityFlags.NewTask | ActivityFlags.NewDocument);
    internal static void Open(WebAppInfo app) => (Platform.CurrentActivity ?? global::Android.App.Application.Context).StartActivity(IntentFor(Platform.CurrentActivity ?? global::Android.App.Application.Context,app));
    internal static void Pin(WebAppInfo app, string iconPath)
    {
        var activity=Platform.CurrentActivity ?? throw new InvalidOperationException("VBrowser is not active.");
        var manager=activity.GetSystemService(Context.ShortcutService) as ShortcutManager;
        if(manager?.IsRequestPinShortcutSupported!=true)throw new NotSupportedException("This launcher cannot pin apps.");
        var builder=new ShortcutInfo.Builder(activity,"webapp-"+app.Id).SetShortLabel(app.Name).SetLongLabel(app.Name+" · "+new Uri(app.StartUrl).IdnHost).SetIntent(IntentFor(activity,app));
        using var bitmap=File.Exists(iconPath)?global::Android.Graphics.BitmapFactory.DecodeFile(iconPath):null;
        builder.SetIcon(bitmap is not null?Icon.CreateWithBitmap(bitmap):Icon.CreateWithResource(activity,Resource.Mipmap.appicon));
        manager.EnableShortcuts(new[]{"webapp-"+app.Id});
        if(!manager.RequestPinShortcut(builder.Build(),null))throw new IOException("The launcher rejected the request.");
    }
    internal static void Update(WebAppInfo app,string iconPath)
    {
        var context=global::Android.App.Application.Context;
        var manager=context.GetSystemService(Context.ShortcutService) as ShortcutManager;
        using var bitmap=File.Exists(iconPath)?global::Android.Graphics.BitmapFactory.DecodeFile(iconPath):null;
        var builder=new ShortcutInfo.Builder(context,"webapp-"+app.Id).SetShortLabel(app.Name).SetLongLabel(app.Name+" · "+new Uri(app.StartUrl).IdnHost).SetIntent(IntentFor(context,app));
        builder.SetIcon(bitmap is not null?Icon.CreateWithBitmap(bitmap):Icon.CreateWithResource(context,Resource.Mipmap.appicon));manager?.UpdateShortcuts(new[]{builder.Build()});
    }
    internal static void Remove(WebAppInfo app)
    {
        var manager=global::Android.App.Application.Context.GetSystemService(Context.ShortcutService) as ShortcutManager;
        manager?.DisableShortcuts(new[]{"webapp-"+app.Id},"This web app was removed from VBrowser.");
    }
}
