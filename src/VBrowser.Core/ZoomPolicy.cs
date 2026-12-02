namespace VBrowser.Core;
public static class ZoomPolicy
{
    public static double Next(double current, double direction) => direction > 0
        ? Steps.FirstOrDefault(step => step > current + 0.005, Steps[^1])
        : Steps.LastOrDefault(step => step < current - 0.005, Steps[0]);
    public static readonly double[] Steps = [0.25, 0.33, 0.5, 0.67, 0.75, 0.8, 0.9, 1, 1.1, 1.25, 1.5, 1.75, 2, 2.5, 3, 4, 5];
    public static double Step(double current, bool increase) => increase
        ? Steps.FirstOrDefault(value => value > current + 0.005, Steps[^1])
        : Steps.LastOrDefault(value => value < current - 0.005, Steps[0]);
    public static string? Origin(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && BrowserPolicy.IsWeb(uri)
        ? uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant() : null;
}
