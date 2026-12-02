using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace VBrowser.Core;
public sealed record WebAppInfo(string Id, string Name, string StartUrl, string Scope, string ManifestUrl, bool AllowHttp = false, bool IsSiteApp = false);
public static class WebAppPolicy
{
    public static WebAppInfo Parse(string pageUrl, string manifestUrl, string json, bool allowHttp = false)
    {
        var page = WebAddress(pageUrl,allowHttp); var manifest = WebAddress(manifestUrl,allowHttp);
        if (!SameOrigin(page, manifest) || json.Length > 262144) throw new ArgumentException("Invalid app manifest.");
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        string Read(string key) => root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
        var name = Read("short_name"); if (string.IsNullOrWhiteSpace(name)) name = Read("name");
        name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (name.Length == 0 || name.Length > 100 || Read("display") is not ("standalone" or "minimal-ui" or "fullscreen" or "window-controls-overlay")) throw new ArgumentException("This site does not declare an installable web app.");
        if (string.IsNullOrWhiteSpace(Read("start_url"))) throw new ArgumentException("The app needs a start URL.");
        var start = WebAddress(new Uri(manifest, Read("start_url")).AbsoluteUri,allowHttp);
        if (!SameOrigin(page, start)) throw new ArgumentException("The app must start on this website.");
        var scope = string.IsNullOrWhiteSpace(Read("scope")) ? new Uri(start, ".") : new Uri(manifest, Read("scope"));
        scope = WebAddress(new UriBuilder(scope) { Query = "", Fragment = "" }.Uri.AbsoluteUri,allowHttp);
        if (!SameOrigin(start, scope) || !Within(start.AbsoluteUri, scope.AbsoluteUri,allowHttp)) throw new ArgumentException("Invalid app scope.");
        var identity = string.IsNullOrWhiteSpace(Read("id")) ? start : WebAddress(new Uri(new Uri(start.GetLeftPart(UriPartial.Authority) + "/"), Read("id")).AbsoluteUri,allowHttp);
        if (!SameOrigin(start, identity)) throw new ArgumentException("Invalid app identity.");
        identity = new UriBuilder(identity) { Fragment = "" }.Uri;
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity.AbsoluteUri)));
        return new(id, name, start.AbsoluteUri, scope.AbsoluteUri, manifest.AbsoluteUri, start.Scheme == "http" && allowHttp);
    }
    public static WebAppInfo SiteApp(string url)
    {
        var uri = WebAddress(url,true);
        var origin = uri.GetLeftPart(UriPartial.Authority) + "/";
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("site:" + origin)));
        return new(id,uri.IdnHost,origin,origin,"",uri.Scheme == "http",true);
    }
    public static bool Within(string url, string scope, bool allowHttp = false) => Uri.TryCreate(url, UriKind.Absolute, out var target) && Uri.TryCreate(scope, UriKind.Absolute, out var boundary)
        && BrowserPolicy.IsWeb(target) && BrowserPolicy.IsWeb(boundary) && (target.Scheme == "https" || allowHttp && target.Scheme == "http") && SameOrigin(target, boundary) && target.AbsolutePath.StartsWith(boundary.AbsolutePath, StringComparison.Ordinal);
    public static bool ValidId(string? id) => id is { Length: 64 } && id.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F');
    public static bool AllowsNavigation(string? url, WebAppInfo? app = null) => Uri.TryCreate(url,UriKind.Absolute,out var uri) && BrowserPolicy.IsWeb(uri)
        && (uri.Scheme == "https" || app?.AllowHttp == true && uri.Scheme == "http" && Uri.TryCreate(app.StartUrl,UriKind.Absolute,out var start) && SameOrigin(uri,start));
    static Uri WebAddress(string url,bool allowHttp) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == "https" || allowHttp && uri.Scheme == "http") && BrowserPolicy.IsWeb(uri) ? uri : throw new ArgumentException("A supported HTTP or HTTPS website is required.");
    static bool SameOrigin(Uri left, Uri right) => left.GetLeftPart(UriPartial.Authority) == right.GetLeftPart(UriPartial.Authority);
}
