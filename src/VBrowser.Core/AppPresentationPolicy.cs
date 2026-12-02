using System.Text.RegularExpressions;
namespace VBrowser.Core;
public static class AppPresentationPolicy
{
    public static string Name(string url,string? applicationName,string? title)
    {
        string Clean(string? value) => Regex.Replace(new string((value??"").Where(c=>!char.IsControl(c)&&char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).ToArray()),@"\s+"," ").Trim();
        var application=Clean(applicationName);
        if(application.Length>0)return application[..Math.Min(application.Length,80)];
        var text=Regex.Replace(Clean(title),@"^(welcome to|welcome|sign in to|login to)\s+","",RegexOptions.IgnoreCase);
        var parts=Regex.Split(text,@"\s+(?:[|—–-]|·)\s+");
        var meaningful=parts.FirstOrDefault(part=>!Regex.IsMatch(part,@"^(login|log in|sign in|dashboard|home|welcome|new tab)$",RegexOptions.IgnoreCase));
        if(!string.IsNullOrWhiteSpace(meaningful)&&!Uri.TryCreate(meaningful,UriKind.Absolute,out _)&&!meaningful.Equals("about:blank",StringComparison.OrdinalIgnoreCase))return meaningful[..Math.Min(meaningful.Length,80)];
        return new Uri(url).IdnHost;
    }
    public static bool ExternalOrigin(string url,string start) => Uri.TryCreate(url,UriKind.Absolute,out var current)&&Uri.TryCreate(start,UriKind.Absolute,out var app)&&BrowserPolicy.IsWeb(current)&&current.GetLeftPart(UriPartial.Authority)!=app.GetLeftPart(UriPartial.Authority);
}
