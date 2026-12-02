namespace VBrowser.Services;
internal static class BrowserStorage
{
    // Only the explicit native regression harness sets this process-local override.
    internal static string? IsolatedRoot {get;set;}
    internal static string Directory=>IsolatedRoot??FileSystem.AppDataDirectory;
}
