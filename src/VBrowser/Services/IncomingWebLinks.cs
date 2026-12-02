using VBrowser.Core;

namespace VBrowser.Services;

// OS web-link activation is separate from homepage-only website shortcuts.
internal static class IncomingWebLinks
{
    static readonly List<string> pending = [];
    internal static Func<string, Task>? OpenLink;
    internal static void Receive(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !BrowserPolicy.IsWeb(uri)) return;
        var url = uri.AbsoluteUri;
        if (OpenLink is null) { pending.Add(url); return; }
        MainThread.BeginInvokeOnMainThread(async () => {
            if (OpenLink is { } open) await open(url);
            else pending.Add(url);
        });
    }
    internal static string[] TakePending()
    {
        var urls = pending.ToArray(); pending.Clear(); return urls;
    }
}
