using Android.Webkit;
using VBrowser.Core;
namespace VBrowser.Platforms.Android;
public sealed class BrowserDownloads(MainPage? page,IncognitoActivity? privatePage=null) : Java.Lang.Object, IDownloadListener
{
    sealed class Item(string name)
    {
        public string Name = name;
        public string WorkId="download-"+Guid.NewGuid().ToString("N");
        public string? Path;
        public string Status = "Starting";
        public CancellationTokenSource Cancel = new();
    }
    static readonly List<Item> items = [];
    static readonly HashSet<Task> privateTransfers=[];
    internal static async Task CancelPrivateAsync(){
        foreach(var item in items)item.Cancel.Cancel();Task[] transfers;lock(privateTransfers)transfers=privateTransfers.ToArray();
        try{await Task.WhenAll(transfers).WaitAsync(TimeSpan.FromSeconds(5));}catch(Exception){}
    }
    void Feedback(string message){if(page is not null)page.Feedback(message);else privatePage?.DownloadFeedback(message);}
    public async void OnDownloadStart(string? url,string? userAgent,string? contentDisposition,string? mimetype,long contentLength){
        var transfer=Download(url,userAgent,contentDisposition,mimetype,contentLength);
        if(privatePage is not null)lock(privateTransfers)privateTransfers.Add(transfer);
        try{await transfer;}finally{if(privatePage is not null)lock(privateTransfers)privateTransfers.Remove(transfer);}
    }
    async Task Download(string? url, string? userAgent, string? contentDisposition, string? mimetype, long contentLength)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var initial) || !BrowserPolicy.IsWeb(initial))
        {
            Feedback("This export cannot be downloaded through Android's URL callback (for example a blob). Use the website's server-generated download."); return;
        }

        if(privatePage is null)LoadCatalog();
        var item = new Item(BrowserPolicy.FileName(URLUtil.GuessFileName(url, contentDisposition, mimetype))); items.Add(item);
        Services.BrowserWork.Report(item.WorkId,item.Name,"Starting download",cancel:()=>item.Cancel.Cancel());
        string? partial = null, staged = null;
        try
        {
            using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
            using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            var destination = initial;
            for (var redirect = 0; redirect < 10; redirect++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, destination);
                request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
                // Never copy cookies or credentials to another origin, including redirects.
                if (destination.GetLeftPart(UriPartial.Authority) == initial.GetLeftPart(UriPartial.Authority))
                {
                    var cookie = CookieManager.Instance?.GetCookie(destination.AbsoluteUri);
                    if (!string.IsNullOrEmpty(cookie)) request.Headers.TryAddWithoutValidation("Cookie", cookie);
                }
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, item.Cancel.Token);
                if ((int)response.StatusCode is >= 300 and < 400)
                {
                    if (response.Headers.Location is null) throw new IOException("Redirect has no destination.");
                    var next = new Uri(destination, response.Headers.Location);
                    if (!BrowserPolicy.IsWeb(next) || (destination.Scheme == "https" && next.Scheme != "https")) throw new IOException("Unsafe download redirect blocked.");
                    destination = next; continue;
                }
                response.EnsureSuccessStatusCode();
                var serverName = response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
                item.Name = BrowserPolicy.FileName(serverName ?? item.Name);
                var directory = privatePage is null?System.IO.Path.Combine(FileSystem.AppDataDirectory,"Downloads"):System.IO.Path.Combine(privatePage.CacheDir!.AbsolutePath,"incognito-downloads"); Directory.CreateDirectory(directory);
                var path = System.IO.Path.Combine(directory, Guid.NewGuid().ToString("N") + "_" + item.Name); partial = path + ".partial";
                var expected=response.Content.Headers.ContentLength??contentLength;
                await using (var source = await response.Content.ReadAsStreamAsync(item.Cancel.Token))
                await using (var output = File.Create(partial))
                {
                    var buffer = new byte[65536]; long total = 0; int read;
                    while ((read = await source.ReadAsync(buffer, item.Cancel.Token)) != 0)
                    { await output.WriteAsync(buffer.AsMemory(0, read), item.Cancel.Token); total += read; item.Status = expected>0?$"{Math.Min(100,total*100/expected)}% · {total/1024:N0} / {expected/1024:N0} KB":$"{total/1024:N0} KB"; Services.BrowserWork.Report(item.WorkId,item.Name,item.Status,expected>0?Math.Min(1,(double)total/expected):null,cancel:()=>item.Cancel.Cancel()); }
                }
                File.Move(partial, path); partial = null; staged = path;
                var mime = response.Content.Headers.ContentType?.MediaType ?? mimetype ?? "application/octet-stream";
                Services.BrowserWork.Report(item.WorkId,item.Name,"Saving download",1);
                var ask=page?.Settings.AskDownloadLocation??new SettingsStore(System.IO.Path.Combine(privatePage!.FilesDir!.AbsolutePath,"settings.json")).Load().AskDownloadLocation;
                var saved = await DownloadDestination.Save(path, item.Name, mime, ask, item.Cancel.Token,privatePage);
                File.Delete(path); staged = null;
                if (saved is null) { item.Status = "Cancelled"; Services.BrowserWork.Report(item.WorkId,item.Name,item.Status,done:true); return; }
                item.Path = saved; item.Status = "Complete"; if(privatePage is null)Persist(); Services.BrowserWork.Report(item.WorkId,item.Name,"Download complete",1,true);
                Feedback("Downloaded " + item.Name); return;
            }
            throw new IOException("Too many redirects.");
        }
        catch (OperationCanceledException) { item.Status = "Cancelled"; Services.BrowserWork.Report(item.WorkId,item.Name,item.Status,done:true); }
        catch (Exception) { item.Status = "Download failed"; Services.BrowserWork.Report(item.WorkId,item.Name,item.Status,done:true); Feedback("Download failed. Check your connection and try again."); }
        finally { foreach (var temporary in new[] { partial, staged }) if (temporary is not null && File.Exists(temporary)) File.Delete(temporary); }
    }
    internal static void ShowPrivate(IncognitoActivity activity){
        var snapshot=items.ToArray();
        if(snapshot.Length==0){activity.DownloadFeedback("No downloads in this private session.");return;}
        new global::Android.App.AlertDialog.Builder(activity)?.SetTitle("Private downloads")?.SetItems(snapshot.Select(x=>x.Name+" — "+x.Status).ToArray(),(_,args)=>{
            var item=snapshot[args.Which];
            if(item.Path is null){if(item.Status is not ("Cancelled" or "Download failed"))item.Cancel.Cancel();return;}
            new global::Android.App.AlertDialog.Builder(activity)?.SetTitle(item.Name)?.SetItems(new[]{"Open file","Share"},(_,choice)=>{
                try{DownloadDestination.Open(item.Path,choice.Which==1,item.Name,activity);}catch(Exception){activity.DownloadFeedback("No app could open this file. Find it in Downloads.");}
            })?.SetNegativeButton("Close",(_,_)=>{})?.Show();
        })?.SetNegativeButton("Close",(_,_)=>{})?.Show();
    }
    static string Catalog => System.IO.Path.Combine(FileSystem.AppDataDirectory, "downloads.json");
    static void Persist() => File.WriteAllText(Catalog, System.Text.Json.JsonSerializer.Serialize(items.Where(x => x.Path is not null).Select(x => new Saved(x.Name, x.Path!))));
    sealed record Saved(string Name, string Path);
    static bool catalogLoaded;
    static void LoadCatalog()
    {
        if (catalogLoaded) return;
        catalogLoaded = true;
        try { foreach (var saved in System.Text.Json.JsonSerializer.Deserialize<Saved[]>(File.ReadAllText(Catalog)) ?? [])
            if (!items.Any(x => x.Path == saved.Path)) items.Add(new Item(saved.Name) { Path = saved.Path, Status = "Complete" }); }
        catch (Exception) { }
        try { if (!Preferences.Default.Get("legacy-downloads-imported", false)) {
            var folder = System.IO.Path.Combine(FileSystem.AppDataDirectory, "Downloads");
            if (Directory.Exists(folder)) foreach (var path in Directory.EnumerateFiles(folder).Where(x => !x.EndsWith(".partial")))
                if (!items.Any(x => x.Path == path)) items.Add(new Item(System.IO.Path.GetFileName(path).Length > 33 ? System.IO.Path.GetFileName(path)[33..] : System.IO.Path.GetFileName(path)) { Path = path, Status = "Complete" });
            Persist(); Preferences.Default.Set("legacy-downloads-imported", true);
        } } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    internal static void ClearHistory() { LoadCatalog(); items.RemoveAll(item => item.Path is not null); Persist(); }
    internal static async Task Show(MainPage page)
    {
        LoadCatalog();

        if (items.Count == 0) { await page.PermissionMessage("No downloads yet. Downloaded files are available in the Files app."); return; }
        var labels = items.Select((x, i) => $"{i + 1}. {x.Name} — {x.Status}").ToArray();
        var selected = await page.DisplayActionSheetAsync("Downloads", "Close", null, labels); var index = Array.IndexOf(labels, selected); if (index < 0) return;
        var item = items[index];
        if (item.Path is null) { item.Cancel.Cancel(); return; }
        var action = await page.DisplayActionSheetAsync(item.Name, "Cancel", null, "Open", "Share / Save a copy", "Delete");
        if (item.Path.StartsWith("content:")) {
            try {
                if (action == "Open" || action == "Share / Save a copy") DownloadDestination.Open(item.Path, action != "Open", item.Name);
                else if (action == "Delete") { global::Android.App.Application.Context.ContentResolver!.Delete(global::Android.Net.Uri.Parse(item.Path)!, null, null); items.Remove(item); Persist(); }
            } catch (Exception) { page.Feedback("The file may have been moved or deleted, or no app can open it."); }
            return;
        }
        if (action == "Open") await Launcher.OpenAsync(new OpenFileRequest { File = new ReadOnlyFile(item.Path) });
        else if (action == "Share / Save a copy") await Share.RequestAsync(new ShareFileRequest { Title = item.Name, File = new ShareFile(item.Path) });
        else if (action == "Delete") { File.Delete(item.Path); items.Remove(item); }
    }
}
