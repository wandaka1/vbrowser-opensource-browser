namespace VBrowser.Core;
public static class DownloadPolicy
{
    public static string AvailablePath(string folder, string name, Func<string, bool> occupied)
    {
        name = BrowserPolicy.FileName(name);
        var candidate = Path.Combine(folder, name);
        for (var suffix = 1; occupied(candidate); suffix++)
            candidate = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(name)} ({suffix}){Path.GetExtension(name)}");
        return candidate;
    }
    public static string SiteAddress(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && BrowserPolicy.IsWeb(uri)
            ? (uri.Scheme == "http" ? "Not secure · " : "") + uri.IdnHost + (uri.IsDefaultPort ? "" : ":" + uri.Port) : url;
    }
}
