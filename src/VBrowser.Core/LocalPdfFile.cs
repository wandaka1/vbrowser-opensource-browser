namespace VBrowser.Core;

public sealed class LocalPdfFile
{
    public string FullPath { get; }
    public string Url { get; }
    public string Name => Path.GetFileName(FullPath);

    public LocalPdfFile(string path)
    {
        path = path.Trim().Trim('"');
        if (path.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) {
            if (!Uri.TryCreate(path, UriKind.Absolute, out var file) || !file.IsFile || file.IsUnc || file.Query.Length != 0)
                throw new ArgumentException("Only local PDF files can be opened.");
            path = file.LocalPath;
        }
        FullPath = Path.GetFullPath(path);
        var uri = new Uri(FullPath);
        if (!uri.IsFile || uri.IsUnc || !Path.GetExtension(FullPath).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Only local PDF files can be opened.");
        using var stream = File.OpenRead(FullPath);
        Span<byte> header = stackalloc byte[5];
        if (stream.Read(header) != 5 || !header.SequenceEqual("%PDF-"u8))
            throw new ArgumentException("This file does not contain a valid PDF header.");
        Url = uri.AbsoluteUri;
    }

    public bool Allows(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.IsFile && !uri.IsUnc && uri.Query.Length == 0
        && string.Equals(uri.GetLeftPart(UriPartial.Path), Url, StringComparison.OrdinalIgnoreCase);
}
