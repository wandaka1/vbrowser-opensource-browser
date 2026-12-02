using VBrowser.Core;
using VBrowser.Services;

namespace VBrowser;

public sealed partial class MainPage
{
    (string Label, bool Enabled)[] TabContextItems(TabState tab)
    {
        var index = tabs.Tabs.IndexOf(tab);
        return [
            ("New tab to the right", index >= 0),
            ("Duplicate tab", index >= 0),
#if WINDOWS
            (tab.IsMuted ? "Unmute tab" : "Mute tab", index >= 0),
#endif
            ("Close tab", index >= 0),
            ("Close tabs to the right", index >= 0 && index < tabs.Tabs.Count - 1),
            ("Close tabs to the left", index > 0),
            ("Close other tabs", index >= 0 && tabs.Tabs.Count > 1),
            ("Close all tabs", tabs.Tabs.Count > 0)
        ];
    }

    async Task ShowTabActions(TabState tab)
    {
        var actions = TabContextItems(tab).Where(item => item.Enabled).Select(item => item.Label).ToArray();
        var action = await DisplayActionSheetAsync("Tab actions", "Cancel", null, actions);
        if (action is not null && action != "Cancel") await TabContextAction(tab, action);
    }

    async Task TabContextAction(TabState tab, string action)
    {
        if (!tabs.Tabs.Contains(tab)) return;
        try {
            var index = tabs.Tabs.IndexOf(tab);
            if (action == "New tab to the right") { await NewTab(insertAfter: tab); return; }
            if (action == "Duplicate tab") {
                localPdfs.TryGetValue(tab.Id, out var pdf);
                // Open the URL in a fresh view; never replay a submitted form or copy form data.
                await NewTab(tab.Url, pdf: pdf, insertAfter: tab, muted: tab.IsMuted);
                return;
            }
            if (action is "Mute tab" or "Unmute tab") {
                await NativeIntegration.SetMuted(views[tab.Id], !tab.IsMuted);
                tab.IsMuted = !tab.IsMuted; UpdateTabs(); return;
            }
            var closing = action switch {
                "Close tab" => new[] { tab },
                "Close tabs to the right" => tabs.Tabs.Skip(index + 1).ToArray(),
                "Close tabs to the left" => tabs.Tabs.Take(index).ToArray(),
                "Close other tabs" => tabs.Tabs.Where(candidate => candidate != tab).ToArray(),
                "Close all tabs" => tabs.Tabs.ToArray(),
                _ => Array.Empty<TabState>()
            };
            foreach (var candidate in closing) await CloseTab(candidate);
        }
        catch (Exception ex) { await DisplayAlertAsync("Tab action", ex.Message, "OK"); }
    }

    internal bool IsTabMuted(WebView view)
    {
        var match = views.FirstOrDefault(pair => pair.Value == view);
        return tabs.Tabs.FirstOrDefault(tab => tab.Id == match.Key)?.IsMuted == true;
    }
}
