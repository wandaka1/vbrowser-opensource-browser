using Microsoft.Win32;

namespace VBrowser.Platforms.Windows;

internal static class PdfRegistration
{
    internal static void Ensure()
    {
        var executable = Environment.ProcessPath;
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "pdf.ico");
        if (executable is null || !File.Exists(icon)) return;
        try
        {
            var iconValue = $"\"{icon}\",0";
            using var application = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\VBrowser.exe");
            using var appIcon = application.CreateSubKey("DefaultIcon");
            var changed = !string.Equals(appIcon.GetValue("") as string, iconValue, StringComparison.OrdinalIgnoreCase);
            appIcon.SetValue("", iconValue);
            using var types = application.CreateSubKey("SupportedTypes");
            types.SetValue(".pdf", "");
            using var command = application.CreateSubKey(@"shell\open\command");
            command.SetValue("", $"\"{executable}\" \"%1\"");
            using var pdf = Registry.CurrentUser.CreateSubKey(@"Software\Classes\VBrowser.Pdf");
            pdf.SetValue("", "VBrowser PDF document");
            using var pdfIcon = pdf.CreateSubKey("DefaultIcon");
            pdfIcon.SetValue("", iconValue);
            using var pdfCommand = pdf.CreateSubKey(@"shell\open\command");
            pdfCommand.SetValue("", $"\"{executable}\" \"%1\"");
            using var choices = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.pdf\OpenWithProgids");
            choices.SetValue("VBrowser.Pdf", Array.Empty<byte>(), RegistryValueKind.None);
            // Refresh icons; Windows' protected default-app choice is never changed.
            if (changed) SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        { System.Diagnostics.Debug.WriteLine("PDF icon registration unavailable: " + ex.Message); }
    }
    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);
}
