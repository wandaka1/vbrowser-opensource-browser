using Android.Content;
using Android.Content.PM;
using Android.Graphics.Drawables;
using VBrowser.Core;

namespace VBrowser.Platforms.Android;

internal static class WebsiteShortcut
{
    const string Action = "com.vbrowser.lite.OPEN_WEBSITE_SHORTCUT";
    const string UrlExtra = "website_origin";
    internal static void Create(Uri origin)
    {
        origin = WebsiteShortcutPolicy.Origin(origin.AbsoluteUri);
        var activity = Platform.CurrentActivity ?? throw new InvalidOperationException("VBrowser is not active.");
        var manager = activity.GetSystemService(Context.ShortcutService) as ShortcutManager;
        if (manager?.IsRequestPinShortcutSupported != true) throw new NotSupportedException("Your launcher does not support adding website shortcuts.");
        var intent = new Intent(activity, typeof(MainActivity)).SetAction(Action);
        intent.PutExtra(UrlExtra, origin.AbsoluteUri);
        intent.SetFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop);
        var id = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(origin.AbsoluteUri)));
        var info = new ShortcutInfo.Builder(activity, "website-" + id)
            .SetShortLabel(origin.IdnHost)
            .SetLongLabel(origin.IdnHost + " — VBrowser")
            .SetIcon(Icon.CreateWithResource(activity, Resource.Mipmap.appicon))
            .SetIntent(intent)
            .Build();
        if (!manager.RequestPinShortcut(info, null)) throw new IOException("Your launcher could not accept the shortcut request.");
    }
    internal static void Receive(Intent? intent)
    {
        if (intent?.Action == Action) Services.WebsiteShortcuts.Receive(intent.GetStringExtra(UrlExtra));
    }
}
