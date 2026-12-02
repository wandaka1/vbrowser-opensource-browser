using Android.App;
using Android.Content;
using Android.OS;
using Android.Webkit;
using NativeWebView=Android.Webkit.WebView;
namespace VBrowser.Platforms.Android;
internal static class IncognitoStorage
{
    internal const string Suffix="incognito";
    internal static FileStream? ActiveLock;
    internal static FileStream Acquire(Context context)
    {
        for(var attempt=0;;attempt++)try{return new FileStream(Path.Combine(context.FilesDir!.AbsolutePath,"incognito.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
        catch(IOException) when(attempt<49){Thread.Sleep(10);}
    }
    internal static void RemoveIfIdle(Context context)
    {
        var data=context.ApplicationInfo?.DataDir;if(data is null)return;
        VBrowser.Core.PrivateSessionCleanup.Run(Path.Combine(context.FilesDir!.AbsolutePath,"incognito.lock"),
            Path.Combine(data,"app_webview_"+Suffix),Path.Combine(context.CacheDir!.AbsolutePath,"webview_"+Suffix),Path.Combine(context.CacheDir!.AbsolutePath,"incognito-downloads"));
    }
    internal static bool Running(Context context) => (context.GetSystemService(Context.ActivityService) as ActivityManager)?.RunningAppProcesses?.Any(x=>x.ProcessName==context.PackageName+":incognito")==true;
    internal static void Remove(Context context)
    {
        var data=context.ApplicationInfo?.DataDir;
        if(data is null)return;
        foreach(var target in new[]{Path.Combine(data,"app_webview_"+Suffix),Path.Combine(context.CacheDir!.AbsolutePath,"webview_"+Suffix),Path.Combine(context.CacheDir!.AbsolutePath,"incognito-downloads")}){
            var path=Path.GetFullPath(target);var root=Path.GetFullPath(data)+Path.DirectorySeparatorChar;
            if(!path.StartsWith(root,StringComparison.Ordinal)||Path.GetFileName(path) is not ("app_webview_incognito" or "webview_incognito" or "incognito-downloads"))throw new IOException("Invalid private storage directory.");
            try{if(Directory.Exists(path))Directory.Delete(path,true);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
[BroadcastReceiver(Exported=false)]
public sealed class IncognitoCleanupReceiver:BroadcastReceiver
{
    public override void OnReceive(Context? context,Intent? intent)
    {
        if(context is null)return;var pending=GoAsync();var app=context.ApplicationContext!;
        _=Task.Run(async()=>{try{for(var i=0;i<60&&IncognitoStorage.Running(app);i++)await Task.Delay(100);if(!IncognitoStorage.Running(app))IncognitoStorage.RemoveIfIdle(app);}finally{pending?.Finish();}});
    }
}
[Activity(Theme="@style/VBrowserPrivateTheme",Exported=false,Process=":incognito",TaskAffinity="com.vbrowser.lite.incognito",LaunchMode=global::Android.Content.PM.LaunchMode.SingleTask,ExcludeFromRecents=true,ConfigurationChanges=global::Android.Content.PM.ConfigChanges.Orientation|global::Android.Content.PM.ConfigChanges.ScreenSize)]
public sealed class IncognitoActivity:AndroidX.Activity.ComponentActivity
{
    sealed class PrivateTab(NativeWebView view){internal NativeWebView View=view;internal string Title="New tab";internal global::Android.Graphics.Bitmap? Favicon;internal bool Blank;}
    readonly List<PrivateTab> tabs=[];PrivateTab? active;
    NativeWebView? web;global::Android.Widget.EditText? address;global::Android.Widget.TextView? status;bool closing,disposed;
    global::Android.Widget.FrameLayout? pages;global::Android.Widget.Button? counter,addTab,backButton;AlertDialog? tabDialog;
    string startHtml="";
    global::Android.Widget.ProgressBar? downloadProgress;
    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(null);
        if(!OperatingSystem.IsAndroidVersionAtLeast(28)){Finish();return;}
        Window?.AddFlags(global::Android.Views.WindowManagerFlags.Secure);
        Title="VBrowser";
        var background=global::Android.Graphics.Color.Rgb(17,21,30);var chrome=global::Android.Graphics.Color.Rgb(24,30,42);var text=global::Android.Graphics.Color.Rgb(232,238,249);
        int Dp(int value)=>(int)(value*(Resources?.DisplayMetrics?.Density??1));
        global::Android.Graphics.Drawables.GradientDrawable Rounded(int radius,global::Android.Graphics.Color color){var shape=new global::Android.Graphics.Drawables.GradientDrawable();shape.SetColor(color);shape.SetCornerRadius(Dp(radius));return shape;}
        var layout=new global::Android.Widget.LinearLayout(this){Orientation=global::Android.Widget.Orientation.Vertical};layout.SetBackgroundColor(background);
        var branding=new global::Android.Widget.LinearLayout(this){Orientation=global::Android.Widget.Orientation.Horizontal};branding.SetGravity(global::Android.Views.GravityFlags.CenterVertical);branding.SetPadding(Dp(16),Dp(8),Dp(16),Dp(4));
        var logoId=Resources!.GetIdentifier("brand_mark","drawable",PackageName);var logo=new global::Android.Widget.ImageView(this);logo.SetImageResource(logoId);branding.AddView(logo,new global::Android.Widget.LinearLayout.LayoutParams(Dp(20),Dp(20)));
        var brand=new global::Android.Widget.TextView(this){Text="VBrowser",TextSize=13};brand.SetTextColor(text);brand.SetPadding(Dp(10),0,0,0);branding.AddView(brand,new global::Android.Widget.LinearLayout.LayoutParams(0,-2,1));
        var mode=new global::Android.Widget.TextView(this){Text="Private session",TextSize=11};mode.SetTextColor(global::Android.Graphics.Color.Rgb(175,201,255));counter=Icon("1","Private tabs");counter.Click+=(_,_)=>ShowTabs();branding.AddView(counter,new global::Android.Widget.LinearLayout.LayoutParams(Dp(44),Dp(40)));
        addTab=Icon("+","New private tab");addTab.Click+=(_,_)=>CreateTab();branding.AddView(addTab,new global::Android.Widget.LinearLayout.LayoutParams(Dp(44),Dp(40)));
        var downloadsButton=Icon("↓","Private downloads");downloadsButton.Click+=(_,_)=>BrowserDownloads.ShowPrivate(this);branding.AddView(downloadsButton,new global::Android.Widget.LinearLayout.LayoutParams(Dp(44),Dp(40)));
        branding.AddView(mode);layout.AddView(branding);
        var toolbar=new global::Android.Widget.LinearLayout(this){Orientation=global::Android.Widget.Orientation.Horizontal};toolbar.SetGravity(global::Android.Views.GravityFlags.CenterVertical);toolbar.SetBackgroundColor(chrome);toolbar.SetPadding(Dp(4),Dp(5),Dp(4),Dp(7));
        global::Android.Widget.Button Icon(string glyph,string name){var button=new global::Android.Widget.Button(this){Text=glyph,TextSize=20,ContentDescription=name,Background=Rounded(8,chrome)};button.SetTextColor(text);button.SetPadding(0,0,0,0);button.SetMinWidth(0);button.SetMinHeight(0);button.SetMinimumWidth(0);button.SetMinimumHeight(0);button.TooltipText=name;return button;}
        backButton=Icon("‹","Back");backButton.Click+=(_,_)=>{if(web?.CanGoBack()==true)web.GoBack();};toolbar.AddView(backButton,new global::Android.Widget.LinearLayout.LayoutParams(Dp(40),Dp(44)));
        address=new global::Android.Widget.EditText(this){Hint="Address or search",TextSize=14,ImeOptions=(global::Android.Views.InputMethods.ImeAction)((int)global::Android.Views.InputMethods.ImeAction.Go|0x01000000),InputType=global::Android.Text.InputTypes.ClassText|global::Android.Text.InputTypes.TextVariationUri|global::Android.Text.InputTypes.TextFlagNoSuggestions,Background=Rounded(10,global::Android.Graphics.Color.Rgb(34,42,57))};address.SetSingleLine(true);address.SetTextColor(text);address.SetHintTextColor(global::Android.Graphics.Color.Rgb(151,165,188));address.SetPadding(Dp(12),0,Dp(8),0);address.SetSelectAllOnFocus(true);address.ImportantForAutofill=global::Android.Views.ImportantForAutofill.NoExcludeDescendants;
        address.FocusChange+=(_,e)=>{if(address is not null)address.Text=e.HasFocus?(web?.Url=="about:blank"?"":web?.Url??""):VBrowser.Core.DownloadPolicy.SiteAddress(web?.Url??"");};
        status=new global::Android.Widget.TextView(this){TextSize=12,Visibility=global::Android.Views.ViewStates.Gone};status.SetTextColor(global::Android.Graphics.Color.Rgb(187,201,225));status.SetPadding(Dp(16),Dp(8),Dp(16),Dp(8));
        address.EditorAction+=(_,e)=>{if(e.ActionId==global::Android.Views.InputMethods.ImeAction.Go){try{web?.LoadUrl(VBrowser.Core.BrowserPolicy.Resolve(address.Text??"","https://www.bing.com/search?q={query}").AbsoluteUri);address.ClearFocus();web?.RequestFocus();(GetSystemService(InputMethodService) as global::Android.Views.InputMethods.InputMethodManager)?.HideSoftInputFromWindow(address.WindowToken,0);}catch(ArgumentException){Notice("Enter a website address or search words.");}e.Handled=true;}};
        toolbar.AddView(address,new global::Android.Widget.LinearLayout.LayoutParams(0,Dp(44),1));
        var reload=Icon("↻","Reload");reload.Click+=(_,_)=>web?.Reload();toolbar.AddView(reload,new global::Android.Widget.LinearLayout.LayoutParams(Dp(40),Dp(44)));
        var info=Icon("ⓘ","Private session information");info.SetTextColor(global::Android.Graphics.Color.Rgb(175,201,255));info.Click+=(_,_)=>new AlertDialog.Builder(this)?.SetTitle("Private session")?.SetMessage("History, cookies and website data are discarded when the last private tab closes.\n\nWebsites and your network can still see your activity. Downloaded files remain on your device. App installation is unavailable.\n\nUse + for a new private tab. The tab counter lets you switch or close tabs. Your phone’s Back gesture returns through pages, then closes the current tab.")?.SetPositiveButton("Got it",(_,_)=>{})?.Show();toolbar.AddView(info,new global::Android.Widget.LinearLayout.LayoutParams(Dp(40),Dp(44)));
        layout.AddView(toolbar);layout.AddView(status);
        downloadProgress=new global::Android.Widget.ProgressBar(this,null,global::Android.Resource.Attribute.ProgressBarStyleHorizontal){Max=100,Visibility=global::Android.Views.ViewStates.Gone};layout.AddView(downloadProgress,new global::Android.Widget.LinearLayout.LayoutParams(-1,Dp(4)));
        Services.BrowserWork.Changed+=DownloadChanged;
        pages=new global::Android.Widget.FrameLayout(this);pages.SetBackgroundColor(background);layout.AddView(pages,new global::Android.Widget.LinearLayout.LayoutParams(-1,0,1));SetContentView(layout);
        if(Window is{} window){AndroidX.Core.View.WindowCompat.SetDecorFitsSystemWindows(window,false);AndroidX.Core.View.ViewCompat.SetOnApplyWindowInsetsListener(layout,new Insets());var bars=AndroidX.Core.View.WindowCompat.GetInsetsController(window,window.DecorView);if(bars is not null){bars.AppearanceLightStatusBars=false;bars.AppearanceLightNavigationBars=false;}}
        OnBackPressedDispatcher.AddCallback(this,new Back(this));
        using var logoStream=Resources.OpenRawResource(logoId);using var bytes=new MemoryStream();logoStream!.CopyTo(bytes);
        startHtml=Services.PrivateStartPage.Html(bytes.ToArray());CreateTab();
    }
    void Notice(string message){if(status is null)return;status.Text=message;status.Visibility=global::Android.Views.ViewStates.Visible;}
    internal void DownloadFeedback(string text){if(!closing)RunOnUiThread(()=>{if(!closing)Notice(text);});}
    void DownloadChanged(){
        if(closing||downloadProgress is null)return;var item=Services.BrowserWork.All.FirstOrDefault();if(item is null)return;
        Notice(item.Title+" · "+item.Detail);downloadProgress.Visibility=item.Done?global::Android.Views.ViewStates.Gone:global::Android.Views.ViewStates.Visible;downloadProgress.Indeterminate=!item.Progress.HasValue;downloadProgress.Progress=(int)((item.Progress??0)*100);
    }
    protected override void OnActivityResult(int code,Result result,Intent? data){if(!DownloadDestination.Receive(code,result,data,this))base.OnActivityResult(code,result,data);}
    protected override void OnNewIntent(Intent? intent){base.OnNewIntent(intent);if(intent?.GetBooleanExtra("new_private_tab",false)==true)CreateTab();}
    public override bool OnKeyShortcut(global::Android.Views.Keycode keyCode,global::Android.Views.KeyEvent? e){if(keyCode==global::Android.Views.Keycode.N&&e?.IsCtrlPressed==true&&e.IsShiftPressed){CreateTab();return true;}return base.OnKeyShortcut(keyCode,e);}
    protected override void OnSaveInstanceState(Bundle state) { base.OnSaveInstanceState(state); state.Clear(); }
    void ClosePrivate()
    {
        if(closing)return;closing=true;
        foreach(var item in tabs)item.View.StopLoading();
        // Retain the last rendered frame until Android has completed its normal exit transition.
        FinishAndRemoveTask();
    }
    async void DisposePrivate(){
        if(disposed)return;disposed=true;closing=true;tabDialog?.Dismiss();pages?.RemoveAllViews();
        Services.BrowserWork.Changed-=DownloadChanged;DownloadDestination.Cancel();await BrowserDownloads.CancelPrivateAsync();
        foreach(var item in tabs){item.View.StopLoading();item.View.ClearCache(true);item.View.ClearHistory();item.View.Destroy();}tabs.Clear();web=null;
        SendBroadcast(new Intent(this,typeof(IncognitoCleanupReceiver)));
        global::Android.OS.Process.KillProcess(global::Android.OS.Process.MyPid());
    }
    protected override void OnStop(){base.OnStop();if(closing&&IsFinishing)DisposePrivate();}
    protected override void OnDestroy(){base.OnDestroy();if(!IsChangingConfigurations)DisposePrivate();}
    sealed class Back(IncognitoActivity activity):AndroidX.Activity.OnBackPressedCallback(true){public override void HandleOnBackPressed(){if(activity.web?.CanGoBack()==true)activity.web.GoBack();else if(activity.active is{} tab)activity.CloseTab(tab);}}
    sealed class PrivateWebView(Context context):NativeWebView(context)
    {
        public override global::Android.Views.InputMethods.IInputConnection? OnCreateInputConnection(global::Android.Views.InputMethods.EditorInfo? info)
        {
            var result=base.OnCreateInputConnection(info);if(info is not null)info.ImeOptions|=(global::Android.Views.InputMethods.ImeFlags)0x01000000;return result;
        }
    }
    PrivateTab? CreateTab(bool blank=true,bool select=true)
    {
        if(closing)return null;if(tabs.Count>=32){Notice("Close a private tab before adding another.");return null;}
        // Website color-scheme follows the device, independently of private chrome.
        var systemDark=(Resources!.Configuration!.UiMode&global::Android.Content.Res.UiMode.NightMask)==global::Android.Content.Res.UiMode.NightYes;
        var pageContext=new global::Android.Views.ContextThemeWrapper(this,systemDark?global::Android.Resource.Style.ThemeMaterialNoActionBar:global::Android.Resource.Style.ThemeMaterialLightNoActionBar);
        var view=new PrivateWebView(pageContext);var tab=new PrivateTab(view){Blank=blank};view.SetBackgroundColor(global::Android.Graphics.Color.White);
        if(OperatingSystem.IsAndroidVersionAtLeast(29))view.ForceDarkAllowed=false;
        view.Settings.JavaScriptEnabled=true;view.Settings.DomStorageEnabled=true;view.Settings.CacheMode=CacheModes.NoCache;view.Settings.AllowFileAccess=false;view.Settings.AllowContentAccess=false;view.Settings.MixedContentMode=MixedContentHandling.NeverAllow;view.Settings.SafeBrowsingEnabled=true;view.Settings.JavaScriptCanOpenWindowsAutomatically=false;view.Settings.SetSupportMultipleWindows(true);
        view.ImportantForAutofill=global::Android.Views.ImportantForAutofill.NoExcludeDescendants;
        LinkMenu.Attach(view,url=>{if(!closing&&tabs.Contains(tab))CreateTab(false,select:false)?.View.LoadUrl(url);return Task.CompletedTask;});
        view.SetWebViewClient(new PrivateClient(this,tab));view.SetWebChromeClient(new PrivateChrome(this,tab));view.SetDownloadListener(new BrowserDownloads(null,this));
        CookieManager.Instance?.SetAcceptCookie(true);CookieManager.Instance?.SetAcceptThirdPartyCookies(view,false);
        tabs.Add(tab);if(select)SelectTab(tab);else {if(counter is not null){counter.Text=tabs.Count.ToString();counter.ContentDescription="Private tabs, "+tabs.Count;}if(addTab is not null)addTab.Enabled=tabs.Count<32;}if(blank)view.LoadDataWithBaseURL(null,startHtml,"text/html","UTF-8",null);if(blank&&select)FocusBlankAddress(tab);return tab;
    }
    void FocusBlankAddress(PrivateTab tab)=>address?.Post(()=>{
        if(closing||active!=tab||!tab.Blank||address is null)return;
        if(!address.HasFocus){address.RequestFocus();address.SetSelection(address.Text?.Length??0);}
        (GetSystemService(InputMethodService) as global::Android.Views.InputMethods.InputMethodManager)?.ShowSoftInput(address,global::Android.Views.InputMethods.ShowFlags.Implicit);
    });
    public override void OnWindowFocusChanged(bool hasFocus){base.OnWindowFocusChanged(hasFocus);if(hasFocus&&active is{} tab&&tab.Blank)FocusBlankAddress(tab);}
    void SelectTab(PrivateTab tab)
    {
        if(closing||!tabs.Contains(tab))return;active=tab;web=tab.View;pages!.RemoveAllViews();pages.AddView(web,new global::Android.Widget.FrameLayout.LayoutParams(-1,-1));
        address?.ClearFocus();if(address is not null)address.Text=VBrowser.Core.DownloadPolicy.SiteAddress(web.Url??"");
        if(status is not null)status.Visibility=global::Android.Views.ViewStates.Gone;
        if(counter is not null){counter.Text=tabs.Count.ToString();counter.ContentDescription="Private tabs, "+tabs.Count;}
        if(addTab is not null)addTab.Enabled=tabs.Count<32;if(backButton is not null)backButton.Enabled=web.CanGoBack();
    }
    void CloseTab(PrivateTab tab)
    {
        if(closing||!tabs.Contains(tab))return;if(tabs.Count==1){tabDialog?.Dismiss();ClosePrivate();return;}
        var index=tabs.IndexOf(tab);tabs.Remove(tab);if(active==tab)SelectTab(tabs[Math.Min(index,tabs.Count-1)]);
        tab.View.StopLoading();tab.View.ClearHistory();tab.View.Destroy();
        if(counter is not null){counter.Text=tabs.Count.ToString();counter.ContentDescription="Private tabs, "+tabs.Count;}if(addTab is not null)addTab.Enabled=true;
    }
    void ShowTabs()
    {
        var list=new global::Android.Widget.LinearLayout(this){Orientation=global::Android.Widget.Orientation.Vertical};var scroll=new global::Android.Widget.ScrollView(this);scroll.AddView(list);
        void Populate(){
            list.RemoveAllViews();foreach(var item in tabs.ToArray()){
                var row=new global::Android.Widget.LinearLayout(this){Orientation=global::Android.Widget.Orientation.Horizontal};
                var select=new global::Android.Widget.Button(this){Text=(item==active?"●  ":"")+item.Title,TextSize=14};select.SetTextColor(global::Android.Graphics.Color.Rgb(232,238,249));select.Click+=(_,_)=>{SelectTab(item);tabDialog?.Dismiss();};
                var close=new global::Android.Widget.Button(this){Text="×",ContentDescription="Close "+item.Title};close.Click+=(_,_)=>{CloseTab(item);if(!closing)Populate();};
                var icon=new global::Android.Widget.ImageView(this);if(item.Favicon is{} bitmap)icon.SetImageBitmap(bitmap);else icon.SetImageResource(global::Android.Resource.Drawable.IcMenuView);
                var size=(int)(20*(Resources?.DisplayMetrics?.Density??1));row.AddView(icon,new global::Android.Widget.LinearLayout.LayoutParams(size,size){Gravity=global::Android.Views.GravityFlags.CenterVertical});
                row.AddView(select,new global::Android.Widget.LinearLayout.LayoutParams(0,-2,1));row.AddView(close);list.AddView(row);
            }
        }
        Populate();tabDialog=new AlertDialog.Builder(this).SetTitle("Private tabs")?.SetView(scroll)?.SetPositiveButton("+ New tab",(_,_)=>CreateTab())?.SetNegativeButton("Done",(_,_)=>{})?.Create();tabDialog?.Show();
    }
    sealed class PrivateClient(IncognitoActivity activity,PrivateTab tab):WebViewClient
    {
        public override bool ShouldOverrideUrlLoading(NativeWebView? view,IWebResourceRequest? request)=>!Uri.TryCreate(request?.Url?.ToString(),UriKind.Absolute,out var uri)||!VBrowser.Core.BrowserPolicy.IsWeb(uri);
        public override void OnPageStarted(NativeWebView? view,string? url,global::Android.Graphics.Bitmap? icon){if(Uri.TryCreate(url,UriKind.Absolute,out var uri)&&VBrowser.Core.BrowserPolicy.IsWeb(uri))tab.Blank=false;tab.Favicon=null;if(activity.active!=tab)return;if(activity.address is not null&&!activity.address.HasFocus)activity.address.Text=VBrowser.Core.DownloadPolicy.SiteAddress(url??"");if(activity.status is not null)activity.status.Visibility=global::Android.Views.ViewStates.Gone;}
        public override void OnPageFinished(NativeWebView? view,string? url){view?.EvaluateJavascript(Services.LinkNavigation.SearchScript,null);if(tab.Blank)activity.FocusBlankAddress(tab);if(activity.active==tab&&activity.backButton is not null)activity.backButton.Enabled=tab.View.CanGoBack();}
        public override void OnReceivedSslError(NativeWebView? view,SslErrorHandler? handler,global::Android.Net.Http.SslError? error)=>handler?.Cancel();
        public override void OnFormResubmission(NativeWebView? view,Message? dontResend,Message? resend)=>dontResend?.SendToTarget();
    }
    sealed class PrivateChrome(IncognitoActivity activity,PrivateTab tab):WebChromeClient
    {
        public override void OnReceivedIcon(NativeWebView? view,global::Android.Graphics.Bitmap? icon){tab.Favicon=icon;}
        public override void OnReceivedTitle(NativeWebView? view,string? title){tab.Title=string.IsNullOrWhiteSpace(title)?"New tab":title;}
        public override bool OnCreateWindow(NativeWebView? view,bool isDialog,bool isUserGesture,Message? resultMsg){
            if(!isUserGesture||resultMsg?.Obj is not NativeWebView.WebViewTransport transport)return false;
            if(activity.CreateTab(false,select:true) is not{} child)return false;transport.WebView=child.View;resultMsg.SendToTarget();return true;
        }
        public override void OnCloseWindow(NativeWebView? view){if(view==tab.View)activity.CloseTab(tab);}
    }
    sealed class Insets:Java.Lang.Object,AndroidX.Core.View.IOnApplyWindowInsetsListener
    {
        public AndroidX.Core.View.WindowInsetsCompat? OnApplyWindowInsets(global::Android.Views.View? view,AndroidX.Core.View.WindowInsetsCompat? insets){var bars=insets?.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.SystemBars()|AndroidX.Core.View.WindowInsetsCompat.Type.DisplayCutout()|AndroidX.Core.View.WindowInsetsCompat.Type.Ime());if(view is not null&&bars is not null)view.SetPadding(bars.Left,bars.Top,bars.Right,bars.Bottom);return AndroidX.Core.View.WindowInsetsCompat.Consumed;}
    }
}
