namespace VBrowser.Core;

public static class WebsiteShortcutPolicy
{
    public const string ArgumentPrefix = "--open-site=";

    public static Uri Origin(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || !BrowserPolicy.IsWeb(uri))
            throw new ArgumentException("Website shortcuts require an HTTPS website.");
        // Never persist a signed link, page token, credentials or fragment in a shortcut.
        return new Uri(uri.GetLeftPart(UriPartial.Authority) + "/");
    }

    public static string? FromArgument(string argument)
    {
        if (!argument.StartsWith(ArgumentPrefix, StringComparison.Ordinal)) return null;
        try { return Origin(argument[ArgumentPrefix.Length..]).AbsoluteUri; }
        catch (ArgumentException) { return null; }
    }
}
