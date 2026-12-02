#if ANDROID
using VBrowser.Core;
using VBrowser.Platforms.Android;

namespace VBrowser;

public sealed partial class MainPage
{
    readonly Dictionary<WebView,string> deferredAndroidLoads=[];
    readonly HashSet<WebView> failedRendererViews = [];
    bool rendererCleanupScheduled;
    internal bool AndroidViewAvailable(WebView view) => views.ContainsValue(view) && !failedRendererViews.Contains(view);
    internal void AndroidRendererGone(WebView view)
    {
        if (!views.ContainsValue(view) || !failedRendererViews.Add(view)) return;
        tabPreviews.Remove(view);
        // A dead renderer must be detached and never used for page interaction.
        try {
            if (host.Content == view) host.Content = null;
            backgroundViews.Children.Remove(view);
        } catch (Exception) { /* Native detachment is also enforced by Dispose. */ }
        if (rendererCleanupScheduled) return;
        rendererCleanupScheduled = true;
        // One renderer can serve several tabs. Collect their exit notifications
        // before selecting another view, which might also belong to that renderer.
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(100), async () => {
            rendererCleanupScheduled = false;
            var failed = failedRendererViews.ToArray(); failedRendererViews.Clear();
            var activeLost = tabs.Active is { } active && failed.Contains(views.GetValueOrDefault(active.Id));
            try {
                foreach (var failedView in failed) {
                    var tab = tabs.Tabs.FirstOrDefault(tab => views.GetValueOrDefault(tab.Id) == failedView);
                    if (tab is null) continue;
                    views.Remove(tab.Id); tabs.Close(tab);
                    webApps.Remove(failedView); webAppChecks.Remove(failedView);
                    brandedBlankTabs.Remove(tab.Id); localPdfs.Remove(tab.Id); addressStates.Remove(tab.Id);
                    Services.NativeIntegration.Dispose(failedView);
                }
                Save();
                if (activeLost || tabs.Active is null) await NewTab();
                else UpdateTabs();
                Feedback("A page stopped responding, so its tab was closed. You can open it again when you’re ready.");
            }
            catch (Exception) { Feedback("A page stopped responding. Please open a new tab to continue."); }
        });
    }
    readonly TabPreviewCache tabPreviews = new();
    internal void AndroidLocationChanged(WebView view, string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !BrowserPolicy.IsWeb(uri)) return;
        var tab = tabs.Tabs.FirstOrDefault(tab => views.GetValueOrDefault(tab.Id) == view);
        if (tab is null) return;
        tab.Url = url!;
        if (tab.Title == "New tab") tab.Title = uri.Host;
        UpdateAddressFromNavigation(tab, url!);
        UpdateTabs();
    }
    internal void SetTabTitle(WebView view, string? title)
    {
        if (!AndroidViewAvailable(view)) return;
        var tab = tabs.Tabs.FirstOrDefault(tab => views.GetValueOrDefault(tab.Id) == view);
        if (tab is not null && !string.IsNullOrWhiteSpace(title) && title != "about:blank")
            tab.Title = title.Trim()[..Math.Min(title.Trim().Length, 200)];
    }
    internal void SetTabIcon(WebView view, global::Android.Graphics.Bitmap? icon)
    {
        if (AndroidViewAvailable(view)) tabPreviews.SetIcon(view, icon);
    }
    internal void InvalidateTabPreview(WebView view) => tabPreviews.Remove(view);
    async Task ShowAndroidTabs()
    {
        var overview = new TabOverview(
            () => tabs.Tabs.Select(tab => new TabOverview.Card(tab, tab == tabs.Active, views.TryGetValue(tab.Id, out var view) ? tabPreviews.Get(view) : null)).ToArray(),
            tab => { if (tabs.Tabs.Contains(tab)) Select(tab); },
            async tab => await CloseTab(tab),
            async (tab, panel) => {
                if (!tabs.Tabs.Contains(tab)) return;
                var options = TabContextItems(tab).Where(item => item.Enabled).Select(item => item.Label).ToArray();
                var choice = await panel.DisplayActionSheetAsync("Tab actions", "Cancel", null, options);
                if (choice is not null && options.Contains(choice)) await TabContextAction(tab, choice);
            },
            async () => await NewTab(),
            async () => { foreach (var tab in tabs.Tabs.ToArray()) await CloseTab(tab); });
        await Navigation.PushModalAsync(overview, false);
    }
}
#endif
