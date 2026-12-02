using VBrowser.Core;
namespace VBrowser.Platforms.Windows;
internal static class DownloadedPdfs
{
    static readonly Dictionary<string,string> completed=[];
    static readonly HashSet<string> scanned=new(StringComparer.OrdinalIgnoreCase);
    internal static void Clear(){lock(completed){completed.Clear();scanned.Clear();}}
    internal static bool Remember(string source,string path)
    {
        if(DownloadedPdfPolicy.SourceKey(source) is not{} key||!Valid(path))return false;
        lock(completed){completed[key]=path;while(completed.Count>200)completed.Remove(completed.Keys.First());}
        return true;
    }
    static bool Valid(string path){try{_=new LocalPdfFile(path);return true;}catch(Exception error)when(error is IOException or ArgumentException or UnauthorizedAccessException or NotSupportedException){return false;}}
    internal static string? Find(string source)
    {
        if(DownloadedPdfPolicy.SourceKey(source) is not{} key)return null;
        string? path;lock(completed)path=completed.GetValueOrDefault(key);
        if(path is not null&&Valid(path))return path;
        return null;
    }
    internal static Task Scan(string directory)=>Task.Run(()=>{
        if(string.IsNullOrWhiteSpace(directory)||!Directory.Exists(directory))return;
        lock(completed)if(!scanned.Add(directory))return;
        try{
            foreach(var path in Directory.EnumerateFiles(directory,"*.pdf").Take(200)){
                try{
                    if(File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))continue;
                    using var stream=File.OpenRead(path+":Zone.Identifier");if(stream.Length>16384)continue;
                    using var reader=new StreamReader(stream);
                    if(DownloadedPdfPolicy.ZoneSourceKey(reader.ReadToEnd()) is{} key&&Valid(path))lock(completed)completed.TryAdd(key,path);
                }catch(Exception error)when(error is IOException or UnauthorizedAccessException or ArgumentException){}
            }
        }catch(Exception error)when(error is IOException or UnauthorizedAccessException or ArgumentException){}
    });
    internal static async Task<bool> Open(MainPage page,string source,string folder,bool activate=true)
    {
        var path=Find(source);
        if(path is null){await Scan(folder);if(!string.IsNullOrWhiteSpace(page.Settings.DownloadDirectory))await Scan(page.Settings.DownloadDirectory);path=Find(source);}
        if(path is null)return false;
        await page.OpenPdf(path,activate);return true;
    }
}
