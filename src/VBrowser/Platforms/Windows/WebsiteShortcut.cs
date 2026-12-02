using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using VBrowser.Core;

namespace VBrowser.Platforms.Windows;

internal static class WebsiteShortcut
{
    internal static void Create(Uri origin)
    {
        origin = WebsiteShortcutPolicy.Origin(origin.AbsoluteUri);
        var executable = Environment.ProcessPath ?? throw new IOException("VBrowser's application path is unavailable.");
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (!Directory.Exists(desktop)) throw new IOException("Your desktop folder is unavailable.");
        var id = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(origin.AbsoluteUri)))[..8];
        var name = BrowserPolicy.FileName(origin.IdnHost) + " — VBrowser " + id + ".lnk";
        var path = Path.Combine(desktop, name);
        if (File.Exists(path)) throw new IOException("A shortcut for this website already exists on your desktop.");
        var temporary = Path.Combine(desktop, ".vbrowser-" + Guid.NewGuid().ToString("N") + ".lnk");
        var link = (IShellLinkW)new ShellLink();
        try
        {
            link.SetPath(executable);
            link.SetArguments("\"" + WebsiteShortcutPolicy.ArgumentPrefix + origin.AbsoluteUri + "\"");
            link.SetWorkingDirectory(Path.GetDirectoryName(executable)!);
            link.SetDescription("Open " + origin.AbsoluteUri + " in VBrowser");
            link.SetIconLocation(executable, 0);
            link.SetShowCmd(1);
            ((IPersistFile)link).Save(temporary, false);
            File.Move(temporary, path, false);
        }
        finally {
            Marshal.FinalReleaseComObject(link);
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    static bool Owns(string path,string id)
    {
        if(!File.Exists(path))return false;
        var link=(IShellLinkW)new ShellLink();
        try{((IPersistFile)link).Load(path,0);var arguments=new StringBuilder(1024);link.GetArguments(arguments,arguments.Capacity);return arguments.ToString()==Services.WebApps.ArgumentPrefix+id;}catch(Exception){return false;}finally{Marshal.FinalReleaseComObject(link);}
    }
    static string AppLink(WebAppInfo app,string folder)
    {
        var path=Path.Combine(folder,BrowserPolicy.FileName(app.Name)+".lnk");
        if(!File.Exists(path)||Owns(path,app.Id))return path;
        path=Path.Combine(folder,BrowserPolicy.FileName(app.Name)+" ("+BrowserPolicy.FileName(new Uri(app.StartUrl).IdnHost)+").lnk");
        return !File.Exists(path)||Owns(path,app.Id)?path:Path.Combine(folder,BrowserPolicy.FileName(app.Name)+" — "+app.Id[..8]+".lnk");
    }
    internal static void InstallApp(WebAppInfo app, string pngPath, string[]? folders=null)
    {
        var executable = Environment.ProcessPath ?? throw new IOException("Application path is unavailable.");
        var iconPath = executable;
        if (File.Exists(pngPath)) {
            iconPath = Path.ChangeExtension(pngPath, ".ico");
            var png = File.ReadAllBytes(pngPath);
            using var writer = new BinaryWriter(File.Create(iconPath));
            writer.Write((ushort)0); writer.Write((ushort)1); writer.Write((ushort)1);
            writer.Write((byte)128); writer.Write((byte)128); writer.Write((byte)0); writer.Write((byte)0);
            writer.Write((ushort)1); writer.Write((ushort)32); writer.Write(png.Length); writer.Write(22); writer.Write(png);
        }
        foreach (var folder in folders??new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "VBrowser Web Apps") }) {
            Directory.CreateDirectory(folder);
            var link = (IShellLinkW)new ShellLink();
            try {
                link.SetPath(executable); link.SetArguments(Services.WebApps.ArgumentPrefix + app.Id);
                link.SetWorkingDirectory(Path.GetDirectoryName(executable)!); link.SetDescription(app.Name + " · " + new Uri(app.StartUrl).IdnHost);
                link.SetIconLocation(iconPath, 0); link.SetShowCmd(1);
                ((IPersistFile)link).Save(AppLink(app, folder), false);
                var legacy=Path.Combine(folder,BrowserPolicy.FileName(app.Name)+" — "+app.Id[..8]+".lnk");
                if(legacy!=AppLink(app,folder)&&Owns(legacy,app.Id))File.Delete(legacy);
            } finally { Marshal.FinalReleaseComObject(link); }
        }
    }
    internal static void RemoveApp(WebAppInfo app,bool removeIcon=true)
    {
        foreach (var folder in new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "VBrowser Web Apps") })
            foreach(var path in new[]{AppLink(app,folder),Path.Combine(folder,BrowserPolicy.FileName(app.Name)+" — "+app.Id[..8]+".lnk")})if(Owns(path,app.Id))File.Delete(path);
        if(removeIcon)File.Delete(Path.ChangeExtension(Services.WebApps.IconPath(app.Id), ".ico"));
    }
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink { }
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, IntPtr data, uint flags);
        void GetIDList(out IntPtr idList);
        void SetIDList(IntPtr idList);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder description, int length);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder directory, int length);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int length);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int command);
        void SetShowCmd(int command);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr window, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
}
