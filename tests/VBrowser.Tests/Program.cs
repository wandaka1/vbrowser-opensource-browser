using VBrowser.Core;
var count = 0;
void Check(bool value, string name) { if (!value) throw new Exception("FAIL: " + name); count++; Console.WriteLine("PASS: " + name); }
void Block(string input) { try { BrowserPolicy.Resolve(input, "https://search.example/?q={query}"); throw new Exception("Unsafe input allowed: " + input); } catch (ArgumentException) { count++; } }
var cleanupRoot=Path.Combine(Path.GetTempPath(),"vbrowser-cleanup-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(cleanupRoot);
try{
    var lockFile=Path.Combine(cleanupRoot,"session.lock");var profile=Path.Combine(cleanupRoot,"private");Directory.CreateDirectory(profile);File.WriteAllText(Path.Combine(profile,"cookie"),"fixture");
    using(var active=new FileStream(lockFile,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
        PrivateSessionCleanup.Run(lockFile,profile);
        Check(File.Exists(Path.Combine(profile,"cookie")),"Background cleanup leaves the active private session untouched");
    }
    var stale=profile+".retired-"+Guid.NewGuid().ToString("N");Directory.CreateDirectory(stale);File.WriteAllText(Path.Combine(stale,"cache"),"fixture");
    var unrelated=profile+".retired-keep";Directory.CreateDirectory(unrelated);
    PrivateSessionCleanup.Run(lockFile,profile);
    Check(!Directory.Exists(profile)&&!Directory.Exists(stale),"Inactive private profile and retired crash leftovers are removed");
    Check(Directory.Exists(unrelated),"Cleanup ignores directories outside its exact retired-session naming scheme");
    Directory.CreateDirectory(profile);File.WriteAllText(Path.Combine(profile,"new-cookie"),"new fixture");
    using(var next=new FileStream(lockFile,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
        PrivateSessionCleanup.Run(lockFile,profile);
        Check(File.Exists(Path.Combine(profile,"new-cookie")),"A new private session is protected by the same cleanup lock");
    }
}finally{Directory.Delete(cleanupRoot,true);}
Check(DownloadPolicy.SiteAddress("https://example.org/auth?token=secret#fragment") == "example.org", "Address display omits paths and tokens");
Check(DownloadPolicy.SiteAddress("http://example.org:8080/path") == "Not secure · example.org:8080", "Address display retains HTTP warning and port");
var occupiedDownloads = new HashSet<string> { Path.Combine("downloads", "report.pdf"), Path.Combine("downloads", "report (1).pdf") };
Check(DownloadPolicy.AvailablePath("downloads", "report.pdf", occupiedDownloads.Contains) == Path.Combine("downloads", "report (2).pdf"), "Duplicate downloads preserve existing and reserved files");
Check(DownloadPolicy.AvailablePath("downloads", "../report.pdf", _ => false) == Path.Combine("downloads", "report.pdf"), "Download name cannot escape destination");
const string scriptObject="""
{"name":"Notes \"app\"","path":"C:\\apps\\notes","title":"日本語"}
""";
var nativeScriptString=System.Text.Json.JsonSerializer.Serialize(scriptObject);
foreach(var transport in new[]{scriptObject,nativeScriptString,nativeScriptString.Trim('"')}){
    using var parsed=ScriptJson.ParseObject(transport);
    Check(parsed.RootElement.GetProperty("name").GetString()=="Notes \"app\""&&parsed.RootElement.GetProperty("path").GetString()==@"C:\apps\notes"&&parsed.RootElement.GetProperty("title").GetString()=="日本語","App details preserve quotes, paths and Unicode across native and MAUI return formats");
}
foreach(var invalid in new string?[]{null,"","null","[]","broken JSON"}){
    try{using var ignored=ScriptJson.ParseObject(invalid);throw new Exception("Invalid script object accepted");}catch(System.Text.Json.JsonException){count++;}
}
const string pdfSource="https://lens.usercontent.google.com/banana?token=fixture";
Check(DownloadedPdfPolicy.SourceKey("https://www.google.com/url?url=https://lens.usercontent.google.com/banana?agsi%3DCpFixture%3D%3D&ved=ignored")==DownloadedPdfPolicy.SourceKey("https://lens.usercontent.google.com/banana?agsi=CpFixture=="),"Google nested encoded query and base64 padding identify the saved PDF");
var pdfRedirect="https://www.google.com/url?url="+Uri.EscapeDataString(pdfSource)+"&tracking=ignored";
Check(DownloadedPdfPolicy.SourceKey(pdfSource)==DownloadedPdfPolicy.SourceKey(pdfRedirect),"Google PDF redirect matches its exact download source");
Check(DownloadedPdfPolicy.SourceKey(pdfSource)!=DownloadedPdfPolicy.SourceKey(pdfSource+"different"),"Different signed download sources cannot reuse a local PDF");
Check(DownloadedPdfPolicy.SourceKey("https://evil.example/url?url="+Uri.EscapeDataString(pdfSource))!=DownloadedPdfPolicy.SourceKey(pdfSource),"Unrelated redirect domains cannot nominate a local download");
Check(DownloadedPdfPolicy.ZoneSourceKey("[ZoneTransfer]\nHostUrl="+pdfSource)==DownloadedPdfPolicy.SourceKey(pdfSource),"Windows download metadata verifies the PDF source");
Check(DownloadedPdfPolicy.ZoneSourceKey("[ZoneTransfer]\nReferrerUrl="+pdfSource)==null,"Referrer and filename are not download-source authority");
Check(DownloadedPdfPolicy.SourceKey("file:///C:/secret.pdf")==null&&DownloadedPdfPolicy.ZoneSourceKey("[Other]\nHostUrl="+pdfSource)==null,"Non-web and unrelated metadata cannot authorize a file");
const string manifest = """
{"name":"VPOS Notes","short_name":"Notes","start_url":"/index.php","display":"standalone","icons":[{"src":"/icons/icon-192.png","sizes":"192x192"}]}
""";
var notesApp = WebAppPolicy.Parse("https://notes.example/login?token=private", "https://notes.example/icons/site.webmanifest", manifest);
Check(notesApp.Name == "Notes" && notesApp.StartUrl == "https://notes.example/index.php" && notesApp.Scope == "https://notes.example/", "Notes manifest preserves declared app start URL and default scope");
Check(!notesApp.StartUrl.Contains("private") && WebAppPolicy.ValidId(notesApp.Id), "App identity excludes current login URL and uses a safe stable key");
Check(notesApp.Id == WebAppPolicy.Parse("https://notes.example/", "https://notes.example/icons/site.webmanifest", manifest).Id, "App identity is stable across pages");
Check(WebAppPolicy.Within("https://notes.example/index.php", notesApp.Scope) && !WebAppPolicy.Within("https://evil.example/", notesApp.Scope), "App scope keeps origin boundaries");
Check(!WebAppPolicy.ValidId("../app") && !WebAppPolicy.ValidId(new string('Z',64)), "Launcher ids cannot traverse the registry");
void RejectApp(string page, string source, string value) { try { WebAppPolicy.Parse(page,source,value); throw new Exception("Unsafe manifest accepted"); } catch (ArgumentException) { count++; } }
RejectApp("http://notes.example/", "http://notes.example/app.json", manifest);
RejectApp("https://notes.example/", "https://other.example/app.json", manifest);
RejectApp("https://notes.example/", "https://notes.example/app.json", manifest.Replace("/index.php", "https://evil.example/start"));
RejectApp("https://notes.example/", "https://notes.example/app.json", manifest.Replace("standalone", "browser"));
RejectApp("https://notes.example/", "https://notes.example/app.json", manifest.Replace("standalone", "standalone\",\"scope\":\"/elsewhere/"));
Check(AppPresentationPolicy.Name("http://192.0.2.10/","Example App","Sign in") == "Example App", "Application metadata replaces IP address labels");
Check(AppPresentationPolicy.Name("https://notes.example/","Notes","Welcome to MyNotes") == "Notes", "Explicit app name takes priority over page titles");
Check(AppPresentationPolicy.Name("http://192.0.2.10/",null,"Example App — Login") == "Example App", "Page title can supply a friendly app name");
Check(AppPresentationPolicy.Name("http://192.0.2.10/",null,"Sign in") == "192.0.2.10", "Missing app name retains the host fallback");
Check(AppPresentationPolicy.ExternalOrigin("https://other.example/","https://notes.example/"), "App origin details must appear on external navigation");
Check(!AppPresentationPolicy.ExternalOrigin("https://notes.example/dashboard","https://notes.example/"), "Normal app pages can keep details collapsed");
const string search = "https://search.example/?q={query}";
var httpApp = WebAppPolicy.Parse("http://example.org/login?token=private", "http://example.org/manifest.json", manifest,true);
Check(httpApp.AllowHttp && WebAppPolicy.Within(httpApp.StartUrl,httpApp.Scope,true), "HTTP manifest opt-in is retained for its own scope");
Check(WebAppPolicy.AllowsNavigation("http://example.org/dashboard",httpApp), "Approved HTTP app can open its original origin");
Check(!WebAppPolicy.AllowsNavigation("http://other.example/",httpApp) && !WebAppPolicy.AllowsNavigation("http://example.org:8080/",httpApp), "HTTP approval cannot spread to other hosts or ports");
Check(WebAppPolicy.AllowsNavigation("https://example.org/dashboard",httpApp), "HTTP app can upgrade to HTTPS");
Check(!WebAppPolicy.AllowsNavigation("http://notes.example/",notesApp), "HTTPS app cannot downgrade to HTTP");
var basicApp = WebAppPolicy.SiteApp("http://example.org/login.php?token=secret#private");
Check(basicApp.IsSiteApp && basicApp.AllowHttp && basicApp.StartUrl=="http://example.org/" && basicApp.ManifestUrl=="", "Basic website installation strips login paths, queries and fragments");
Check(WebAppPolicy.SiteApp("https://example.org/path").Id != basicApp.Id, "HTTP and HTTPS website apps have separate identities");
var oldApp = System.Text.Json.JsonSerializer.Deserialize<WebAppInfo>("{\"Id\":\"old\",\"Name\":\"Old\",\"StartUrl\":\"https://example.org/\",\"Scope\":\"https://example.org/\",\"ManifestUrl\":\"https://example.org/manifest.json\"}");
Check(oldApp is {AllowHttp:false,IsSiteApp:false}, "Existing installations do not acquire HTTP permission");
try { WebAppPolicy.SiteApp("https://user:secret@example.org/"); throw new Exception("Credentials allowed in website installation"); } catch(ArgumentException){count++;}
Check(WebAppPolicy.AllowsNavigation("https://notes.example/dashboard.php"), "Installed app allows secure navigation");
foreach (var blocked in new string?[] { null, "http://notes.example/dashboard.php", "javascript:alert(1)", "file:///private", "https://name:secret@example.com/" })
    Check(!WebAppPolicy.AllowsNavigation(blocked), "Installed app blocks insecure or privileged navigation");
Check(BrowserPolicy.Resolve("example.com/private?token=123", search).Host == "example.com", "Sensitive URL never becomes search");
Check(BrowserPolicy.Resolve("https://example.com/?x=123", search).Query == "?x=123", "Absolute URL retained");
Check(BrowserPolicy.Resolve("localhost:8080/report", search).Port == 8080, "Host port parsing");
Check(BrowserPolicy.Resolve("red shoes", search).Host == "search.example", "Search words");
foreach (var question in new[] { "how do these search symbols work, for example: punctuation?", "weather?", "what is C#?", "2+2=4", "what does @ mean?", "ring: what holds the weather?" }) {
    var resolved = BrowserPolicy.Resolve(question, search);
    Check(resolved.Host == "search.example" && resolved.Query == "?q=" + Uri.EscapeDataString(question), "Search punctuation encoded: " + question);
}
foreach (var value in new[] { "?token=secret", "#access_token=secret", "token=secret value" }) Block(value);
foreach (var value in new[] { "javascript: alert(1)", "file: /private/document.pdf", "data: text/plain,secret" }) Block(value);
foreach (var value in new[] { "javascript:alert(1)", "file:///c:/windows", "data:text/html,test", "intent:example", "https://user:password@example.com", "token=secret", "user@example.com secret" }) Block(value);
Check(BrowserPolicy.RestorationUrl("https://example.com/reset/private-token") == "https://example.com/", "Path tokens excluded");
foreach (var value in new[] { "http://example.com", "https://example.com/?a=1", "https://example.com/#token", "https://u:p@example.com/" }) Check(BrowserPolicy.RestorationUrl(value) == null, "Unsafe restoration rejected");
Check(BrowserPolicy.FileName("../../CON.txt") == "_CON.txt", "Reserved filename sanitized");
Check(BrowserPolicy.FileName("C:\\private\\invoice.pdf") == "invoice.pdf", "Filename traversal removed");
Check(!BrowserPolicy.FileName("a:b?c\u0000.pdf").Contains(':'), "Invalid filename characters removed");
Check(BrowserPolicy.PermissionEligible("https://example.com", "https://example.com/page"), "Same HTTPS origin eligible");
Check(!BrowserPolicy.PermissionEligible("https://example.com", "https://evil.example"), "Cross origin permission denied");
Check(!BrowserPolicy.PermissionEligible("http://example.com", "http://example.com"), "HTTP permission denied");
Check(!BrowserPolicy.PermissionEligible("https://example.com:444", "https://example.com"), "Port isolation");
var tabs = new TabRegistry(); var first = tabs.Add("https://example.com"); first.CanGoBack = true; var second = tabs.Add("https://example.org"); tabs.Select(first);
Check(tabs.Active == first && first.CanGoBack, "Tab switching preserves navigation state"); tabs.Close(first); Check(tabs.Active == second, "Closing active selects survivor"); tabs.Close(second); Check(tabs.Active == null, "Last tab closure");
for (int i = 0; i < TabRegistry.MaximumTabs; i++) tabs.Add("https://example.com");
try { tabs.Add("https://example.com"); throw new Exception("Tab limit ignored"); } catch (InvalidOperationException) { count++; }
var path = Path.Combine(Path.GetTempPath(), "vbrowser-test-" + Guid.NewGuid(), "settings.json"); var store = new SettingsStore(path);
try {
    var settings = store.Load(); Check(!settings.VposMode && !settings.RestoreTabs && settings.StartupUrl == "", "Blank initial startup");
    settings.AskDownloadLocation = true; settings.DownloadDirectory = "C:\\Downloads";
    settings.HomeUrl = "https://example.org/"; settings.Bookmarks.Add(new("Example", "https://example.org/")); store.Save(settings);
    Check(store.Load().Bookmarks.Count == 1 && store.Load().HomeUrl == settings.HomeUrl, "Settings persistence");
    Check(store.Load().AskDownloadLocation && store.Load().DownloadDirectory == settings.DownloadDirectory, "Download preferences persist");
    File.WriteAllText(path, "corrupted"); Check(store.Load().Theme == "System", "Corrupt settings fallback");
    File.WriteAllText(path, "{\"Bookmarks\":null,\"Shortcuts\":null,\"RestoredOrigins\":null,\"HomeUrl\":\"file:///private\"}");
    Check(store.Load().Bookmarks.Count == 0 && store.Load().HomeUrl == "", "Invalid settings normalized");
    File.WriteAllText(path, "{\"HomeUrl\":\"https://example.com/\"}");
    Check(store.Load().StartupUrl == "", "Former sample homepage migrated to blank");
    settings.HomeUrl = ""; store.Save(settings);
    Check(store.Load().StartupUrl == "", "Blank homepage persists");
    var pdfPath = Path.Combine(Path.GetDirectoryName(path)!, "test #1 %.pdf");
    File.WriteAllText(pdfPath, "%PDF-1.7\n%%EOF");
    var pdf = new LocalPdfFile(pdfPath);
    Check(pdf.Allows(pdf.Url) && pdf.Allows(pdf.Url + "#page=2"), "Selected PDF and page anchors allowed");
    Check(!pdf.Allows(new Uri(Path.Combine(Path.GetDirectoryName(path)!, "other.pdf")).AbsoluteUri), "Other local files blocked");
    Check(!pdf.Allows("https://example.com/test.pdf") && !pdf.Allows(pdf.Url + "?other=file"), "PDF capability restricted to exact file");
    Check(BrowserPolicy.RestorationUrl(pdf.Url) is null, "Local PDFs excluded from web session restoration");
    File.WriteAllText(pdfPath, "<html>not a PDF</html>");
    try { _ = new LocalPdfFile(pdfPath); throw new Exception("Invalid PDF accepted"); } catch (ArgumentException) { count++; }
    try { _ = new LocalPdfFile(path); throw new Exception("Non-PDF accepted"); } catch (ArgumentException) { count++; }
} finally { Directory.Delete(Path.GetDirectoryName(path)!, true); }
Check(ZoomPolicy.Next(1, -1) == 0.9 && ZoomPolicy.Next(1, 1) == 1.1, "Zoom steps around 100 percent");
Check(ZoomPolicy.Next(0.25, -1) == 0.25 && ZoomPolicy.Next(5, 1) == 5, "Zoom clamps at native range boundaries");
Check(ZoomPolicy.Origin("https://EXAMPLE.org/private?token=secret#fragment") == "https://example.org", "Zoom preference excludes paths and secrets");
Check(ZoomPolicy.Origin("https://example.org:444/") != ZoomPolicy.Origin("https://example.org/"), "Zoom origin isolates ports");
Check(ZoomPolicy.Origin("file:///private.pdf") is null, "Local file paths are not persisted as site zoom keys");
var zoomPath = Path.Combine(Path.GetTempPath(), "vbrowser-zoom-" + Guid.NewGuid(), "settings.json");
try {
    var zoomStore = new SettingsStore(zoomPath);
    var preferences = new BrowserSettings(); preferences.SiteZoom["https://example.org"] = 1.25; preferences.SiteZoom["https://other.org"] = 0.5;
    zoomStore.Save(preferences);
    var restored = zoomStore.Load(); Check(restored.SiteZoom["https://example.org"] == 1.25 && restored.SiteZoom["https://other.org"] == 0.5, "Per-origin zoom persists across restart");
    restored.SiteZoom.Remove("https://example.org"); zoomStore.Save(restored);
    Check(!zoomStore.Load().SiteZoom.ContainsKey("https://example.org") && zoomStore.Load().SiteZoom["https://other.org"] == 0.5, "Reset preserves other origins' zoom");
} finally { Directory.Delete(Path.GetDirectoryName(zoomPath)!, true); }
Console.WriteLine($"{count} checks passed.");
