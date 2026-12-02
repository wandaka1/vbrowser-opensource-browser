using System.Text.RegularExpressions;

namespace VBrowser.Core;

public static partial class BrowserPolicy
{
    public static bool IsWeb(Uri? uri) => uri is { IsAbsoluteUri: true } && uri.Scheme is "https" or "http" && string.IsNullOrEmpty(uri.UserInfo) && !uri.Host.Equals("appdir", StringComparison.OrdinalIgnoreCase);
    public static Uri Resolve(string text, string searchTemplate)
    {
        text = text.Trim();
        if (text.Length == 0) throw new ArgumentException("Enter an address or search term.");
        if (Uri.TryCreate(text, UriKind.Absolute, out var absolute) && text.Contains("://"))
            return IsWeb(absolute) ? absolute : throw new ArgumentException("Only HTTP and HTTPS addresses are allowed.");
        if ((Regex.IsMatch(text, @"^[a-zA-Z][a-zA-Z0-9+.-]*:\S") ||
             Regex.IsMatch(text, @"^(https?|javascript|vbscript|file|content|data|intent|about|blob):", RegexOptions.IgnoreCase)) &&
            !Regex.IsMatch(text, @"^[^\s/:]+:\d+([/?#]|$)"))
            throw new ArgumentException("This address scheme is blocked.");
        // Anything resembling an address stays local to the URL parser; never send tokens to search.
        if (!text.Any(char.IsWhiteSpace) && (text.Contains('.') || text.Contains('/') || text.Contains(':') || text == "localhost"))
        {
            if (Uri.TryCreate("https://" + text, UriKind.Absolute, out var inferred) && IsWeb(inferred)) return inferred;
            throw new ArgumentException("Invalid web address.");
        }
        // Ordinary questions and search punctuation are not private URL data.
        // Keep orphaned URL queries/credentials local rather than sending them to search.
        if (Regex.IsMatch(text, @"^[?#]|^[a-zA-Z_][a-zA-Z0-9_.-]*=|^[^\s@]+@[^\s@]+\s"))
            throw new ArgumentException("This input may contain private URL data. Enter its complete HTTPS address.");
        if (!searchTemplate.Contains("{query}") || !Uri.TryCreate(searchTemplate.Replace("{query}", "test"), UriKind.Absolute, out var search) || search.Scheme != "https" || !IsWeb(search))
            throw new ArgumentException("Configure an HTTPS search URL containing {query}.");
        return new Uri(searchTemplate.Replace("{query}", Uri.EscapeDataString(text)));
    }

    public static string? RestorationUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || !IsWeb(u) || u.Scheme != "https" || u.Query.Length != 0 || u.Fragment.Length != 0) return null;
        // Persist origin only: path segments can also contain signed links, orders or reset tokens.
        return u.GetLeftPart(UriPartial.Authority) + "/";
    }
    public static string FileName(string? name)
    {
        name = (name ?? "download").Replace('\\', '/').Split('/').Last();
        name = Regex.Replace(name, "[<>:\"/\\\\|?*\\x00-\\x1f]", "_").Trim(' ', '.');
        if (string.IsNullOrEmpty(name)) name = "download";
        if (Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)", RegexOptions.IgnoreCase)) name = "_" + name;
        return name[..Math.Min(name.Length, 150)];
    }
    public static bool PermissionEligible(string requestedOrigin, string? currentUrl) =>
        Uri.TryCreate(requestedOrigin, UriKind.Absolute, out var requested) &&
        Uri.TryCreate(currentUrl, UriKind.Absolute, out var current) &&
        requested.Scheme == "https" && IsWeb(requested) && IsWeb(current) &&
        requested.GetLeftPart(UriPartial.Authority) == current.GetLeftPart(UriPartial.Authority);
}
