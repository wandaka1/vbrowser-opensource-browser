using Android.App;
using Android.Content;
using Android.Provider;
namespace VBrowser.Platforms.Android;
internal static class DownloadDestination
{
    const int RequestCode = 4101;
    static TaskCompletionSource<global::Android.Net.Uri?>? pending;
    internal static Task<global::Android.Net.Uri?> Pick(string name, string mime,Activity? owner=null)
    {
        if (pending is not null) throw new IOException("A save dialog is already open.");
        pending = new();
        try {
            var intent = new Intent(Intent.ActionCreateDocument);
            intent.AddCategory(Intent.CategoryOpenable); intent.SetType(mime);
            intent.PutExtra(Intent.ExtraTitle, name);
            (owner??Platform.CurrentActivity)!.StartActivityForResult(intent, RequestCode);
            return pending.Task;
        } catch { pending = null; throw; }
    }
    internal static bool Receive(int code, Result result, Intent? data,Activity? owner=null)
    {
        if (code != RequestCode) return false;
        if (owner is null && result == Result.Ok && data?.Data is { } uri) {
            try { (owner??Platform.CurrentActivity)!.ContentResolver!.TakePersistableUriPermission(uri, data.Flags & (ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission)); }
            catch (Java.Lang.SecurityException) { }
        }
        pending?.TrySetResult(result == Result.Ok ? data?.Data : null); pending = null; return true;
    }
    internal static void Cancel() { pending?.TrySetResult(null); pending = null; }
    internal static async Task<string?> Save(string path, string name, string mime, bool ask, CancellationToken cancellation,Activity? owner=null)
    {
        var resolver = global::Android.App.Application.Context.ContentResolver!;
        var automatic = !ask && OperatingSystem.IsAndroidVersionAtLeast(29);
        global::Android.Net.Uri? uri;
        if (!ask && OperatingSystem.IsAndroidVersionAtLeast(29)) {
            using var values = new ContentValues();
            values.Put("_display_name", name); values.Put("mime_type", mime);
            values.Put("relative_path", "Download/"); values.Put("is_pending", 1);
            uri = resolver.Insert(MediaStore.Downloads.ExternalContentUri!, values);
        } else uri = await Pick(name, mime,owner);
        if (uri is null) return null;
        try {
            await using (var output = resolver.OpenOutputStream(uri, "w") ?? throw new IOException("Cannot open download destination."))
            await using (var input = File.OpenRead(path)) await input.CopyToAsync(output, cancellation);
            if (automatic) { using var values = new ContentValues(); values.Put("is_pending", 0); resolver.Update(uri, values, null, null); }
            return uri.ToString();
        } catch { resolver.Delete(uri, null, null); throw; }
    }
    internal static void Open(string uri, bool share, string name,Activity? owner=null)
    {
        var context = owner??Platform.CurrentActivity!;
        var parsed = global::Android.Net.Uri.Parse(uri)!;
        var mime = context.ContentResolver?.GetType(parsed) ?? "application/octet-stream";
        var intent = new Intent(share ? Intent.ActionSend : Intent.ActionView);
        if (share) { intent.SetType(mime); intent.PutExtra(Intent.ExtraStream, parsed); intent.PutExtra(Intent.ExtraTitle, name); }
        else intent.SetDataAndType(parsed, mime);
        intent.AddFlags(ActivityFlags.GrantReadUriPermission);
        intent.ClipData = ClipData.NewRawUri(name, parsed);
        context.StartActivity(share ? Intent.CreateChooser(intent, "Share download") : intent);
    }
}
