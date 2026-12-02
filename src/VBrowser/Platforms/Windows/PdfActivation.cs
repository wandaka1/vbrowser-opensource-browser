namespace VBrowser.Platforms.Windows;

internal static class PdfActivation
{
    internal static List<string> StartupFiles { get; } = [];
    internal static Action<IReadOnlyList<string>>? OpenFiles;

    internal static void Capture(Microsoft.Windows.AppLifecycle.AppActivationArguments activation)
    {
        StartupFiles.AddRange(Paths(activation, true));
        foreach (var argument in Environment.GetCommandLineArgs().Skip(1))
            { if (argument.StartsWith(Services.WebApps.ArgumentPrefix)) Services.WebApps.Receive(argument[Services.WebApps.ArgumentPrefix.Length..]);
              if (VBrowser.Core.WebsiteShortcutPolicy.FromArgument(argument) is { } site) Services.WebsiteShortcuts.Receive(site); }
    }

    internal static void Deliver(Microsoft.Windows.AppLifecycle.AppActivationArguments activation)
    {
        var paths = Paths(activation, false).ToArray();
        var arguments=activation.Data is global::Windows.ApplicationModel.Activation.ILaunchActivatedEventArgs launch?SplitCommandLine(launch.Arguments):[];
        var apps=arguments.Where(x=>x.StartsWith(Services.WebApps.ArgumentPrefix)).Select(x=>x[Services.WebApps.ArgumentPrefix.Length..]).Where(VBrowser.Core.WebAppPolicy.ValidId).ToArray();
        var sites=arguments.Select(VBrowser.Core.WebsiteShortcutPolicy.FromArgument).OfType<string>().ToArray();
        var fileHandler=OpenFiles;
        // Queue before creating the browser: Loaded can initialize tabs synchronously.
        if(paths.Length>0&&fileHandler is null)StartupFiles.AddRange(paths);
        foreach(var site in sites)Services.WebsiteShortcuts.Receive(site);
        if(paths.Length>0 || sites.Length>0 || apps.Length==0)((VBrowser.App)Application.Current!).EnsureBrowserWindow();
        if(paths.Length>0&&fileHandler is not null)fileHandler(paths);
        foreach(var id in apps)Services.WebApps.Receive(id);
    }

    static IEnumerable<string> Paths(Microsoft.Windows.AppLifecycle.AppActivationArguments activation, bool initial)
    {
        if (activation.Kind == Microsoft.Windows.AppLifecycle.ExtendedActivationKind.File
            && activation.Data is global::Windows.ApplicationModel.Activation.IFileActivatedEventArgs files)
            return files.Files.Select(file => file.Path);
        if (initial) return Environment.GetCommandLineArgs().Skip(1).Where(arg => !arg.StartsWith("-"));
        if (activation.Data is global::Windows.ApplicationModel.Activation.ILaunchActivatedEventArgs launch)
            return SplitCommandLine(launch.Arguments).Where(IsPdfArgument);
        return [];
    }

    static bool IsPdfArgument(string argument)
    {
        if (argument.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            return Uri.TryCreate(argument, UriKind.Absolute, out var uri) && uri.IsFile && !uri.IsUnc && uri.Query.Length == 0
                && Path.GetExtension(uri.LocalPath).Equals(".pdf", StringComparison.OrdinalIgnoreCase);
        return Path.GetExtension(argument).Equals(".pdf", StringComparison.OrdinalIgnoreCase);
    }

    static string[] SplitCommandLine(string commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine)) return [];
        var argv = CommandLineToArgvW(commandLine, out var count);
        if (argv == IntPtr.Zero) return [];
        try { return Enumerable.Range(0, count).Select(i => System.Runtime.InteropServices.Marshal.PtrToStringUni(System.Runtime.InteropServices.Marshal.ReadIntPtr(argv, i * IntPtr.Size)) ?? "").ToArray(); }
        finally { LocalFree(argv); }
    }
    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr CommandLineToArgvW(string commandLine, out int count);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr memory);
}
