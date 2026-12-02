using System.Text.Json;

namespace VBrowser.Core;
public sealed record Bookmark(string Label, string Url);
public sealed class BrowserSettings
{
    public string HomeUrl { get; set; } = "";
    public string SearchTemplate { get; set; } = "https://www.bing.com/search?q={query}";
    public string Theme { get; set; } = "System";
    public bool VposMode { get; set; }
    public string BusinessUrl { get; set; } = "";
    public bool Fullscreen { get; set; }
    public bool RestoreTabs { get; set; }
    public bool AskDownloadLocation { get; set; }
    public string DownloadDirectory { get; set; } = "";
    public bool AllowMoreThanEightTabs { get; set; }
    public bool WidePageLayout { get; set; } = true;
    public List<Bookmark> Bookmarks { get; set; } = [];
    public List<Bookmark> Shortcuts { get; set; } = [];
    public List<string> RestoredOrigins { get; set; } = [];
    public Dictionary<string, double> SiteZoom { get; set; } = [];
    public string StartupUrl => VposMode && Uri.TryCreate(BusinessUrl, UriKind.Absolute, out var u) && BrowserPolicy.IsWeb(u) ? BusinessUrl : HomeUrl;
}
public sealed class SettingsStore(string path)
{
    public BrowserSettings Load()
    {
        try {
            var settings = JsonSerializer.Deserialize<BrowserSettings>(File.ReadAllText(path)) ?? new();
            settings.Bookmarks ??= []; settings.Shortcuts ??= []; settings.RestoredOrigins ??= [];
            settings.SiteZoom ??= [];
            settings.SiteZoom = settings.SiteZoom.Where(pair => ZoomPolicy.Origin(pair.Key) == pair.Key && double.IsFinite(pair.Value) && pair.Value >= 0.25 && pair.Value <= 5).ToDictionary();
            settings.SearchTemplate ??= "https://www.bing.com/search?q={query}";
            settings.Theme ??= "System"; settings.BusinessUrl ??= "";
            // Remove the former sample homepage from existing installations too.
            if (string.IsNullOrWhiteSpace(settings.HomeUrl) || settings.HomeUrl.TrimEnd('/') == "https://example.com"
                || !Uri.TryCreate(settings.HomeUrl, UriKind.Absolute, out var home) || !BrowserPolicy.IsWeb(home)) settings.HomeUrl = "";
            return settings;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }
    public void Save(BrowserSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporary, path, true);
    }
}
public sealed class TabState
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Url { get; set; } = "";
    public string Title { get; set; } = "New tab";
    public bool CanGoBack { get; set; }
    public bool CanGoForward { get; set; }
    public bool Loading { get; set; }
    public bool IsMuted { get; set; }
}
public sealed class TabRegistry
{
    public const int MaximumTabs = 64;
    public List<TabState> Tabs { get; } = [];
    public TabState? Active { get; private set; }
    public TabState Add(string url)
    {
        if (Tabs.Count >= MaximumTabs) throw new InvalidOperationException($"Close a tab before opening another (limit: {MaximumTabs}).");
        var tab = new TabState { Url = url }; Tabs.Add(tab); Active = tab; return tab;
    }
    public void Select(TabState tab) { if (!Tabs.Contains(tab)) throw new ArgumentException("Unknown tab."); Active = tab; }
    public void Close(TabState tab)
    {
        var index = Tabs.IndexOf(tab); if (index < 0) return;
        Tabs.RemoveAt(index);
        if (Active == tab) Active = Tabs.Count == 0 ? null : Tabs[Math.Min(index, Tabs.Count - 1)];
    }
}
