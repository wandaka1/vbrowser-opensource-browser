using System.Runtime.InteropServices;

namespace VBrowser.Platforms.Windows;

internal static class DownloadFolder
{
    // Called synchronously from the user's folder action on the STA UI thread.
    internal static void Open(string path)
    {
        path = Path.GetFullPath(path);
        var file = File.Exists(path);
        var folder = file ? Path.GetDirectoryName(path)! : path;
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("The download folder no longer exists.");
        nint pidl = 0;
        try {
            Marshal.ThrowExceptionForHR(SHParseDisplayName(file ? path : folder, 0, out pidl, 0, out _));
            // Grant only the Windows shell permission to foreground the requested folder.
            GetWindowThreadProcessId(GetShellWindow(), out var shellProcess);
            if (shellProcess != 0) AllowSetForegroundWindow(shellProcess);
            if (file) Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(pidl, 0, 0, 0));
            else {
                if (ShellExecute(0, "open", folder, null, null, 1) <= 32)
                    throw new IOException("Windows could not open the download folder.");
            }
        }
        finally { if (pidl != 0) Marshal.FreeCoTaskMem(pidl); }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHParseDisplayName(string name, nint bindContext, out nint pidl, uint attributes, out uint returnedAttributes);
    [DllImport("shell32.dll")]
    static extern int SHOpenFolderAndSelectItems(nint pidl, uint count, nint children, uint flags);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern nint ShellExecute(nint owner, string verb, string file, string? arguments, string? directory, int show);
    [DllImport("user32.dll")]
    static extern nint GetShellWindow();
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool AllowSetForegroundWindow(uint processId);
}
