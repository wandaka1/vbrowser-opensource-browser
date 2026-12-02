using VBrowser.Core;

namespace VBrowser.Services;

internal static class WebsiteShortcuts
{
    static readonly List<string> pending = [];
    internal static Func<string, Task>? OpenSite;
    internal static void Receive(string? url)
    {
        string origin;
        try { origin = WebsiteShortcutPolicy.Origin(url).AbsoluteUri; }
        catch (ArgumentException) { return; }
        if (OpenSite is null) { pending.Add(origin); return; }
        MainThread.BeginInvokeOnMainThread(async () => {
            if (OpenSite is { } open) await open(origin);
            else pending.Add(origin);
        });
    }
    internal static string[] TakePending()
    {
        var urls = pending.ToArray(); pending.Clear(); return urls;
    }

    internal static async Task Create(MainPage page)
    {
        var origin = WebsiteShortcutPolicy.Origin(page.CurrentUrl);
        if (!await page.DisplayAlertAsync("Create website shortcut", $"Add a shortcut to {origin.AbsoluteUri}? It opens in VBrowser. Your current page path, parameters and login details are not saved.", "Create", "Cancel")) return;
#if WINDOWS
        Platforms.Windows.WebsiteShortcut.Create(origin);
        page.Feedback("Website shortcut created on your desktop.");
#elif ANDROID
        Platforms.Android.WebsiteShortcut.Create(origin);
        page.Feedback("Confirm adding the shortcut in your Android launcher.");
#endif
    }
}
