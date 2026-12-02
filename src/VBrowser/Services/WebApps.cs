using System.Text.Json;
using VBrowser.Core;
namespace VBrowser.Services;
internal static class WebApps
{
    internal static Task<string> Evaluate(WebView view,string script)
    {
#if WINDOWS
        if(view.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.WebView2 native)return Evaluate(native,script);
#elif ANDROID
        if(view.Handler?.PlatformView is global::Android.Webkit.WebView native){
            var result=new TaskCompletionSource<string>();native.EvaluateJavascript(script,new ScriptResult(result));return result.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
#endif
        throw new InvalidOperationException("The website is not ready to provide app details.");
    }
#if WINDOWS
    internal static Task<string> Evaluate(Microsoft.UI.Xaml.Controls.WebView2 view,string script)=>view.ExecuteScriptAsync(script).AsTask();
#elif ANDROID
    sealed class ScriptResult(TaskCompletionSource<string> result):Java.Lang.Object,global::Android.Webkit.IValueCallback
    {
        public void OnReceiveValue(Java.Lang.Object? value)=>result.TrySetResult(value?.ToString()??"null");
    }
#endif
    internal const string ArgumentPrefix = "--web-app=";
    static string Folder => Path.Combine(BrowserStorage.Directory, "WebApps");
    static readonly Dictionary<string, DateTime> dismissed = [];
    internal static MainPage? Browser;
    static readonly List<string> pending = [];
#if WINDOWS
    static readonly Dictionary<string, Window> appWindows = [];
#endif
    const string ManifestCachePreference = "pwa-manifests";
    static Dictionary<string,string> ManifestCache()
    {
        if(BrowserStorage.IsolatedRoot is not null)return [];
        try { return JsonSerializer.Deserialize<Dictionary<string,string>>(Preferences.Default.Get(ManifestCachePreference,"{}")) ?? []; }
        catch (JsonException) { return []; }
    }
    internal static void ClearDiscoveryCache() => Preferences.Default.Remove(ManifestCachePreference);
    internal static string? KnownManifest(string url)
    {
        if (!Uri.TryCreate(url,UriKind.Absolute,out var page) || page.Scheme != "https" || !BrowserPolicy.IsWeb(page)) return null;
        var saved = ManifestCache().GetValueOrDefault(page.GetLeftPart(UriPartial.Authority)) ?? "";
        return Uri.TryCreate(saved,UriKind.Absolute,out var manifest) && manifest.Scheme == "https" && BrowserPolicy.IsWeb(manifest) && manifest.GetLeftPart(UriPartial.Authority) == page.GetLeftPart(UriPartial.Authority) ? saved : null;
    }
    internal static void RememberManifest(WebAppInfo app)
    {
        if(BrowserStorage.IsolatedRoot is not null)return;
        if (app.IsSiteApp || app.AllowHttp) return;
        var manifest = new Uri(app.ManifestUrl);
        if (manifest.Query.Length != 0 || manifest.Fragment.Length != 0) return;
        var cache = ManifestCache(); var origin = manifest.GetLeftPart(UriPartial.Authority);
        cache.Remove(origin); cache[origin] = app.ManifestUrl;
        while (cache.Count > 64) cache.Remove(cache.Keys.First());
        Preferences.Default.Set(ManifestCachePreference,JsonSerializer.Serialize(cache));
    }
    internal static string IconPath(string id) => Path.Combine(Folder, id + ".png");
    internal static WebAppInfo? Find(string id) => All().FirstOrDefault(app => app.Id == id);
    internal static WebAppInfo? FindInstalled(WebAppInfo app)=>All().FirstOrDefault(old=>old.Id==app.Id||old.IsSiteApp&&old.Scope==app.Scope);
    internal static WebAppInfo[] All()
    {
        if (!Directory.Exists(Folder)) return [];
        var result = new List<WebAppInfo>();
        foreach (var file in Directory.EnumerateFiles(Folder, "*.json")) {
            try { var app = JsonSerializer.Deserialize<WebAppInfo>(File.ReadAllText(file));
                if (app is not null && WebAppPolicy.ValidId(app.Id) && Path.GetFileNameWithoutExtension(file) == app.Id && !string.IsNullOrWhiteSpace(app.Name) && app.Name.Length <= 100 && WebAppPolicy.Within(app.StartUrl, app.Scope,app.AllowHttp)) result.Add(app);
            } catch (Exception) { }
        }
        return result.ToArray();
    }
    internal static bool Offer(WebAppInfo app) => !app.AllowHttp && !app.IsSiteApp && FindInstalled(app) is null && (!dismissed.TryGetValue(app.Id, out var until) || until <= DateTime.UtcNow)
        && Preferences.Default.Get("pwa-dismissed-" + app.Id, 0L) < DateTime.UtcNow.Ticks;
    internal static void Dismiss(WebAppInfo app) { dismissed[app.Id] = DateTime.UtcNow.AddDays(14); Preferences.Default.Set("pwa-dismissed-" + app.Id, dismissed[app.Id].Ticks); }
    internal static void Receive(string id)
    {
        if (!WebAppPolicy.ValidId(id)) return;
        if (Browser is null) pending.Add(id); else MainThread.BeginInvokeOnMainThread(() => Open(id));
    }
    internal static void Bind(MainPage browser)=>Browser=browser;
#if WINDOWS
    internal static WebAppInfo? TakeStartupApp()
    {
        while(pending.Count>0){var id=pending[0];pending.RemoveAt(0);if(Find(id) is{} app)return app;}
        return null;
    }
    internal static Window CreateAppWindow(WebAppInfo app,MainPage browser)
    {
        var window=new Window(new WebAppPage(app,browser)){Title=app.Name,Width=1050,Height=760};
        appWindows[app.Id]=window;
        window.Destroying+=(_,_)=>{if(appWindows.GetValueOrDefault(app.Id)==window)appWindows.Remove(app.Id);};
        window.Created+=(_,_)=>{
            BrowserTheme.ApplyWindow(window);var icon=Path.ChangeExtension(IconPath(app.Id),".ico");
            if(File.Exists(icon)&&window.Handler?.PlatformView is Microsoft.UI.Xaml.Window native)native.AppWindow.SetIcon(icon);
        };
        return window;
    }
#endif
    internal static void Ready(MainPage browser) { Browser = browser; foreach (var id in pending.ToArray()) Open(id); pending.Clear(); }
    internal static void Open(string id)
    {
        var app = Find(id); if (app is null || Browser is null) return;
#if WINDOWS
        if (appWindows.TryGetValue(id,out var existing)) {
            if (existing.Handler?.PlatformView is Microsoft.UI.Xaml.Window active) {
                if (active.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter) presenter.Restore();
                active.Activate();
            }
            return;
        }
        var window=CreateAppWindow(app,Browser);
        try { Application.Current!.OpenWindow(window); }
        catch { appWindows.Remove(id); throw; }
#elif ANDROID
        Platforms.Android.WebAppLauncher.Open(app);
#endif
    }
    internal static async Task Install(MainPage page, WebAppInfo app, byte[]? icon)
    {
        var sourceView = page.Current;
        var work=page.InstallationWorkId??"install-"+app.Id;
        BrowserWork.Report(work,app.Name,"Waiting for confirmation");
        if (app.AllowHttp && !await page.DisplayAlertAsync("Not secure", new Uri(app.StartUrl).GetLeftPart(UriPartial.Authority) + "\nThis website uses HTTP. Its connection is not encrypted, and information you enter could be read or changed in transit. Do you still want to proceed?", "Proceed", "Cancel")) return;
        if (page.Current != sourceView) return;
        var host = new Uri(app.StartUrl).IdnHost;
        var detail = app.IsSiteApp ? "\nNo compatible PWA manifest was found. Install a basic website app that opens this website's homepage. Offline and other PWA features may be unavailable." : "\nOpens in its own app view, powered by VBrowser.";
        if (!await page.DisplayAlertAsync("Install " + app.Name + "?", host + detail + "\nWebsite data and sign-ins are shared with this browser.", "Install", "Cancel")) return;
        if (page.Current != sourceView || page.CurrentUrl is not { } current || !WebAppPolicy.Within(current, new Uri(app.StartUrl).GetLeftPart(UriPartial.Authority) + "/",app.AllowHttp)) return;
        BrowserWork.Report(work,app.Name,"Saving app details",.5); await Task.Delay(16);
        Directory.CreateDirectory(Folder);
        if (icon is { Length: > 0 } && icon.Length < 1048576 && icon.Length > 24 && icon.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10})
            && System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(icon.AsSpan(16,4)) <= 512 && System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(icon.AsSpan(20,4)) <= 512)
            File.WriteAllBytes(IconPath(app.Id), icon);
        var record = Path.Combine(Folder, app.Id + ".json");
        File.WriteAllText(record, JsonSerializer.Serialize(app));
        BrowserWork.Report(work,app.Name,"Creating app launcher",.8); await Task.Delay(16);
        try {
#if WINDOWS
            Platforms.Windows.WebsiteShortcut.InstallApp(app, IconPath(app.Id));
            page.Feedback(app.Name + " installed. Find it on your desktop or Start menu.");
            BrowserWork.Report(work,app.Name,"Installed",1,true);
#elif ANDROID
            Platforms.Android.WebAppLauncher.Pin(app, IconPath(app.Id));
            page.Feedback("App saved in VBrowser. Confirm adding it to your home screen.");
            BrowserWork.Report(work,app.Name,"App saved · confirm the home-screen launcher",1,true);
#endif
        } catch {
#if WINDOWS
            try { Platforms.Windows.WebsiteShortcut.RemoveApp(app); } catch (Exception) { }
#endif
            File.Delete(record);
            if (File.Exists(IconPath(app.Id))) File.Delete(IconPath(app.Id));
            throw;
        }
    }
    internal static void Remove(WebAppInfo app)
    {
#if WINDOWS
        Platforms.Windows.WebsiteShortcut.RemoveApp(app);
#elif ANDROID
        Platforms.Android.WebAppLauncher.Remove(app);
#endif
        File.Delete(Path.Combine(Folder, app.Id + ".json"));
        if (File.Exists(IconPath(app.Id))) File.Delete(IconPath(app.Id));
    }
    internal sealed record Candidate(WebAppInfo App, byte[]? Icon);
    internal static async Task<Candidate> SiteDetails(Func<string,Task<string>> evaluate,string url)
    {
        var key="__vbSite"+Guid.NewGuid().ToString("N");
        var script="""
        (()=>{const key=KEY;window[key]=null;(async()=>{const result={name:document.querySelector('meta[name=application-name],meta[name=apple-mobile-web-app-title],meta[property="og:site_name"]')?.content||'',title:document.title,icon:null};try{
          const link=document.querySelector('link[rel=apple-touch-icon],link[rel~=icon]');if(link){const url=new URL(link.href,location.href);if(url.origin===location.origin&&['http:','https:'].includes(url.protocol)){
            const response=await fetch(url,{credentials:'same-origin',signal:AbortSignal.timeout(2000)});const blob=await response.blob();if(response.ok&&new URL(response.url).origin===location.origin&&blob.size<1048576){const image=await createImageBitmap(blob);if(image.width<=2048&&image.height<=2048){const canvas=document.createElement('canvas');canvas.width=canvas.height=128;canvas.getContext('2d').drawImage(image,0,0,128,128);result.icon=canvas.toDataURL('image/png').split(',')[1];}image.close();}
          }}
        }catch{}finally{window[key]=JSON.stringify(result);}})();return '';})()
        """;
        await evaluate(script.Replace("KEY",JsonSerializer.Serialize(key)));
        var raw="";
        try{for(var attempt=0;attempt<35;attempt++){raw=await evaluate("window["+JsonSerializer.Serialize(key)+"]");if(!string.IsNullOrEmpty(raw)&&raw is not ("null" or "undefined"))break;await Task.Delay(100);}}
        finally{try{await evaluate("delete window["+JsonSerializer.Serialize(key)+"]");}catch(Exception){}}
        using var value=ScriptJson.ParseObject(raw);
        var name=AppPresentationPolicy.Name(url,value.RootElement.GetProperty("name").GetString(),value.RootElement.GetProperty("title").GetString());
        var icon=value.RootElement.TryGetProperty("icon",out var image)&&image.ValueKind==JsonValueKind.String?Convert.FromBase64String(image.GetString()!):null;
        return new(WebAppPolicy.SiteApp(url) with{Name=name},icon);
    }
    internal static Task<Candidate> SiteDetails(WebView view,string url)=>SiteDetails(script=>Evaluate(view,script),url);
    internal static async Task<WebAppInfo> RefreshInstalled(WebAppInfo app,Func<string,Task<string>> evaluate,string url)
    {
        if(Find(app.Id) is null||!WebAppPolicy.Within(url,app.Scope,app.AllowHttp))return app;
        Candidate? details=null;
        try{details=await Detect(evaluate,url,KnownManifest(url),true);}catch(Exception){}
        if(details is null){try{details=await SiteDetails(evaluate,url);}catch(Exception){return app;}}
        if(details.App.IsSiteApp && app.Name!=new Uri(app.StartUrl).IdnHost)return app;
        var updated=app with{Name=details.App.Name};
        if(details.Icon is {Length:>0})File.WriteAllBytes(IconPath(app.Id),details.Icon);
        var changed=updated.Name!=app.Name||details.Icon is {Length:>0};
        if(!changed)return app;
#if WINDOWS
        Platforms.Windows.WebsiteShortcut.InstallApp(updated,IconPath(app.Id));
        if(BrowserPolicy.FileName(updated.Name)!=BrowserPolicy.FileName(app.Name))Platforms.Windows.WebsiteShortcut.RemoveApp(app,false);
#elif ANDROID
        Platforms.Android.WebAppLauncher.Update(updated,IconPath(app.Id));
#endif
        File.WriteAllText(Path.Combine(Folder,app.Id+".json"),JsonSerializer.Serialize(updated));
        return updated;
    }
    internal static Task<Candidate?> Detect(WebView view, string pageUrl, string? knownManifest = null, bool discoverHomepage = false) => Detect(script => Evaluate(view,script), pageUrl, knownManifest, discoverHomepage);
    internal static async Task<Candidate?> Detect(Func<string, Task<string>> evaluate, string pageUrl, string? knownManifest = null, bool discoverHomepage = false)
    {
        if (!Uri.TryCreate(pageUrl,UriKind.Absolute,out var page) || !BrowserPolicy.IsWeb(page)) return null;
        var allowHttp = discoverHomepage && page.Scheme == "http";
        if (page.Scheme != "https" && !allowHttp) return null;
        var key = "__vbManifest" + Guid.NewGuid().ToString("N");
        var script = """
        (()=>{const key=KEY;window[key]=null;(async()=>{try{
          const link=document.querySelector('link[rel~=manifest]');
          let manifestUrl=link?new URL(link.href,location.href):null;
          const known=KNOWN;
          if(!manifestUrl&&known)manifestUrl=new URL(known);
          if(!manifestUrl){
            if(!DISCOVER)throw 0;
            const home=await fetch(new URL('/',location.href),{credentials:'omit',signal:AbortSignal.timeout(4000)});
            if(!home.ok||new URL(home.url).origin!==location.origin)throw 0;
            const html=await home.text();if(html.length>1048576)throw 0;
            const doc=new DOMParser().parseFromString(html,'text/html');
            const homeLink=doc.querySelector('link[rel~=manifest]');if(!homeLink)throw 0;
            const base=doc.querySelector('base[href]');
            manifestUrl=new URL(homeLink.getAttribute('href'),base?new URL(base.getAttribute('href'),home.url):home.url);
          }
          if((manifestUrl.protocol!=='https:'&&!(ALLOWHTTP&&manifestUrl.protocol==='http:'))||manifestUrl.origin!==location.origin)throw 0;
          const response=await fetch(manifestUrl,{credentials:'same-origin',signal:AbortSignal.timeout(5000)});
          if(!response.ok||new URL(response.url).origin!==location.origin)throw 0;
          const json=await response.text();if(json.length>262144)throw 0;
          const manifest=JSON.parse(json);let icon=null;
          for(const item of (manifest.icons||[]).slice(0,8)) {try{
            const url=new URL(item.src,response.url);if(url.origin!==location.origin||(url.protocol!=='https:'&&!(ALLOWHTTP&&url.protocol==='http:')))continue;
            const imageResponse=await fetch(url,{credentials:'same-origin',signal:AbortSignal.timeout(3000)});
            if(!imageResponse.ok||new URL(imageResponse.url).origin!==location.origin)continue;
            const blob=await imageResponse.blob();if(blob.size>1048576)continue;
            const bitmap=await createImageBitmap(blob);if(bitmap.width>2048||bitmap.height>2048){bitmap.close();continue;}
            const canvas=document.createElement('canvas');canvas.width=128;canvas.height=128;
            canvas.getContext('2d').drawImage(bitmap,0,0,128,128);bitmap.close();icon=canvas.toDataURL('image/png').split(',')[1];break;
          }catch{}}
          window[key]=JSON.stringify({manifestUrl:response.url,json,icon});
        }catch{window[key]='';}})();return '';})()
        """;
        await evaluate(script.Replace("KEY", JsonSerializer.Serialize(key)).Replace("KNOWN", JsonSerializer.Serialize(knownManifest)).Replace("DISCOVER", discoverHomepage ? "true" : "false").Replace("ALLOWHTTP",allowHttp ? "true" : "false"));
        try {
            for (var attempt=0; attempt<60; attempt++) {
                await Task.Delay(200);
                var raw = await evaluate("window[" + JsonSerializer.Serialize(key) + "]");
                if (raw is null or "null" or "undefined") continue;
                if (raw.Length == 0 || raw == "\"\"") return null;
                using var result = ScriptJson.ParseObject(raw);
                var root=result.RootElement;
                var app=WebAppPolicy.Parse(pageUrl, root.GetProperty("manifestUrl").GetString()!, root.GetProperty("json").GetString()!,allowHttp);
                if (!WebAppPolicy.Within(pageUrl,app.Scope,allowHttp)) return null;
                var icon=root.TryGetProperty("icon",out var value) && value.ValueKind==JsonValueKind.String ? Convert.FromBase64String(value.GetString()!) : null;
                return new(app,icon);
            }
            return null;
        } finally { try { await evaluate("delete window[" + JsonSerializer.Serialize(key) + "]"); } catch (Exception) { } }
    }
}
