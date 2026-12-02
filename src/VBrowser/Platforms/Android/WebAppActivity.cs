using Android.App;
using Android.Content;
using Android.OS;
using Android.Webkit;
using VBrowser.Core;
using NativeWebView=Android.Webkit.WebView;
namespace VBrowser.Platforms.Android;
[Activity(Theme="@android:style/Theme.Material.Light.NoActionBar",Exported=false,DocumentLaunchMode=global::Android.Content.PM.DocumentLaunchMode.IntoExisting,ConfigurationChanges=global::Android.Content.PM.ConfigChanges.Orientation|global::Android.Content.PM.ConfigChanges.ScreenSize)]
public sealed class WebAppActivity : AndroidX.Activity.ComponentActivity
{
    NativeWebView? web;
    global::Android.Widget.TextView? identity;
    WebAppInfo? app;
    global::Android.Widget.LinearLayout? details;global::Android.Widget.TextView? warning;global::Android.Widget.Button? disclosure;bool expanded;int refreshes;
    global::Android.Widget.LinearLayout? workLayout;global::Android.Widget.TextView? workLabel;global::Android.Widget.ProgressBar? workProgress;
    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        Platform.Init(this, state);
        var id=Intent?.GetStringExtra("app_id") ?? "";
        app=Services.WebApps.Find(id);if(app is null){Finish();return;}
        Title=app.Name;
#pragma warning disable CA1422
        using(var icon=File.Exists(Services.WebApps.IconPath(id))?global::Android.Graphics.BitmapFactory.DecodeFile(Services.WebApps.IconPath(id)):null)
            SetTaskDescription(new ActivityManager.TaskDescription(app.Name,icon,global::Android.Graphics.Color.White));
#pragma warning restore CA1422
        var layout=new global::Android.Widget.LinearLayout(this){Orientation=global::Android.Widget.Orientation.Vertical};layout.SetBackgroundColor(global::Android.Graphics.Color.White);
        var toolbar=new global::Android.Widget.LinearLayout(this){Orientation=global::Android.Widget.Orientation.Horizontal};
        var back=new global::Android.Widget.Button(this){Text="‹"};back.ContentDescription="Back";back.Click+=(_,_)=>GoBack();
        identity=new global::Android.Widget.TextView(this){Text=DownloadPolicy.SiteAddress(app.StartUrl),Gravity=global::Android.Views.GravityFlags.CenterVertical};identity.SetTextColor(global::Android.Graphics.Color.Black);
        var browser=new global::Android.Widget.Button(this){Text="Open in browser"};browser.Click+=(_,_)=>OpenBrowser(web?.Url??app.StartUrl);
        var targetSize=(int)(48*(Resources?.DisplayMetrics?.Density??1));
        toolbar.AddView(back,new global::Android.Widget.LinearLayout.LayoutParams(targetSize,global::Android.Views.ViewGroup.LayoutParams.MatchParent));
        toolbar.AddView(identity,new global::Android.Widget.LinearLayout.LayoutParams(0,global::Android.Views.ViewGroup.LayoutParams.MatchParent,1));toolbar.AddView(browser);
        details=toolbar;toolbar.Visibility=global::Android.Views.ViewStates.Gone;layout.AddView(toolbar);
        web=new NativeWebView(this);web.Settings.JavaScriptEnabled=true;web.Settings.DomStorageEnabled=true;web.Settings.AllowFileAccess=false;web.Settings.AllowContentAccess=true;
        web.Settings.MixedContentMode=MixedContentHandling.NeverAllow;web.Settings.SafeBrowsingEnabled=true;web.Settings.JavaScriptCanOpenWindowsAutomatically=false;
        CookieManager.Instance?.SetAcceptCookie(true);CookieManager.Instance?.SetAcceptThirdPartyCookies(web,false);
        web.SetWebViewClient(new AppClient(this));web.SetWebChromeClient(new AppChrome(this));
        if(Services.WebApps.Browser is { } owner)web.SetDownloadListener(new BrowserDownloads(owner));
        else web.SetDownloadListener(new AppDownloads(this));
        var frame=new global::Android.Widget.FrameLayout(this);frame.AddView(web,new global::Android.Widget.FrameLayout.LayoutParams(-1,-1));
        var chip=new global::Android.Widget.LinearLayout(this){Orientation=global::Android.Widget.Orientation.Horizontal};
        warning=new global::Android.Widget.TextView(this){Text="Not secure",Visibility=app.AllowHttp?global::Android.Views.ViewStates.Visible:global::Android.Views.ViewStates.Gone};warning.SetTextColor(global::Android.Graphics.Color.Black);
        disclosure=new global::Android.Widget.Button(this){Text="⌄",ContentDescription="Show app details"};disclosure.Click+=(_,_)=>{expanded=!expanded;RefreshDetails(web?.Url??app.StartUrl);};
        chip.AddView(warning);var size=(int)(36*(Resources?.DisplayMetrics?.Density??1));chip.AddView(disclosure,new global::Android.Widget.LinearLayout.LayoutParams(size,size));
        frame.AddView(chip,new global::Android.Widget.FrameLayout.LayoutParams(-2,-2,global::Android.Views.GravityFlags.Top|global::Android.Views.GravityFlags.Right));
        layout.AddView(frame,new global::Android.Widget.LinearLayout.LayoutParams(-1,0,1));
        workLayout=new global::Android.Widget.LinearLayout(this){Orientation=global::Android.Widget.Orientation.Vertical,Visibility=global::Android.Views.ViewStates.Gone};workLabel=new global::Android.Widget.TextView(this);workLabel.SetTextColor(global::Android.Graphics.Color.Black);workProgress=new global::Android.Widget.ProgressBar(this,null,global::Android.Resource.Attribute.ProgressBarStyleHorizontal){Max=100};workLayout.AddView(workLabel);workLayout.AddView(workProgress);layout.AddView(workLayout);Services.BrowserWork.Changed+=RefreshWork;
        SetContentView(layout);
        if(Window is { } window){AndroidX.Core.View.WindowCompat.SetDecorFitsSystemWindows(window,false);AndroidX.Core.View.ViewCompat.SetOnApplyWindowInsetsListener(layout,new Insets());
            var controller=AndroidX.Core.View.WindowCompat.GetInsetsController(window,window.DecorView);if(controller is not null){controller.AppearanceLightStatusBars=true;controller.AppearanceLightNavigationBars=true;}}
        OnBackPressedDispatcher.AddCallback(this,new Back(this));
        web.LoadUrl(app.StartUrl);
    }
    void RefreshWork(){var item=Services.BrowserWork.All.FirstOrDefault(x=>!x.Done);if(workLayout is null)return;workLayout.Visibility=item is null?global::Android.Views.ViewStates.Gone:global::Android.Views.ViewStates.Visible;if(item is null)return;workLabel!.Text=item.Title+" · "+item.Detail;workProgress!.Indeterminate=!item.Progress.HasValue;workProgress.Progress=(int)((item.Progress??0)*100);}
    void RefreshDetails(string url){if(app is null||details is null)return;var visible=expanded||AppPresentationPolicy.ExternalOrigin(url,app.StartUrl);details.Visibility=visible?global::Android.Views.ViewStates.Visible:global::Android.Views.ViewStates.Gone;if(disclosure is not null)disclosure.Text=visible?"⌃":"⌄";if(warning is not null)warning.Visibility=url.StartsWith("http://",StringComparison.OrdinalIgnoreCase)&&!visible?global::Android.Views.ViewStates.Visible:global::Android.Views.ViewStates.Gone;}
    async Task RefreshApp(NativeWebView view,string url)
    {
        if(app is null||refreshes>=3)return;refreshes++;
        try{app=await Services.WebApps.RefreshInstalled(app,script=>{var result=new TaskCompletionSource<string>();view.EvaluateJavascript(script,new JavascriptResult(result));return result.Task;},url);Title=app.Name;
#pragma warning disable CA1422
            using var icon=File.Exists(Services.WebApps.IconPath(app.Id))?global::Android.Graphics.BitmapFactory.DecodeFile(Services.WebApps.IconPath(app.Id)):null;
            SetTaskDescription(new ActivityManager.TaskDescription(app.Name,icon,global::Android.Graphics.Color.White));
#pragma warning restore CA1422
        }catch(Exception){}
    }
    sealed class JavascriptResult(TaskCompletionSource<string> result):Java.Lang.Object,IValueCallback{public void OnReceiveValue(Java.Lang.Object? value)=>result.TrySetResult(value?.ToString()??"null");}
    void OpenBrowser(string url)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||!BrowserPolicy.IsWeb(uri))return;
        var intent=new Intent(this,typeof(MainActivity)).SetAction(Intent.ActionView).SetData(global::Android.Net.Uri.Parse(url));intent.AddFlags(ActivityFlags.NewTask|ActivityFlags.SingleTop);StartActivity(intent);
    }
    void GoBack(){if(web?.CanGoBack()==true)web.GoBack();else Finish();}
    protected override void OnActivityResult(int requestCode,Result resultCode,Intent? data)
    {
        if(DownloadDestination.Receive(requestCode,resultCode,data)||WebsiteFilePicker.Receive(requestCode,resultCode,data))return;
        base.OnActivityResult(requestCode,resultCode,data);
    }
    protected override void OnDestroy(){Services.BrowserWork.Changed-=RefreshWork;if(web is not null){WebsiteFilePicker.Cancel(web);web.StopLoading();web.Destroy();web=null;}base.OnDestroy();}
    sealed class Back(WebAppActivity activity):AndroidX.Activity.OnBackPressedCallback(true){public override void HandleOnBackPressed()=>activity.GoBack();}
    sealed class Insets:Java.Lang.Object,AndroidX.Core.View.IOnApplyWindowInsetsListener
    {
        public AndroidX.Core.View.WindowInsetsCompat? OnApplyWindowInsets(global::Android.Views.View? view,AndroidX.Core.View.WindowInsetsCompat? insets){var bars=insets?.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.SystemBars()|AndroidX.Core.View.WindowInsetsCompat.Type.DisplayCutout()|AndroidX.Core.View.WindowInsetsCompat.Type.Ime());if(view is not null&&bars is not null)view.SetPadding(bars.Left,bars.Top,bars.Right,bars.Bottom);return AndroidX.Core.View.WindowInsetsCompat.Consumed;}
    }
    sealed class AppClient(WebAppActivity activity):WebViewClient
    {
        public override WebResourceResponse? ShouldInterceptRequest(NativeWebView? view,IWebResourceRequest? request)
        {
            if(request?.IsForMainFrame==true && !WebAppPolicy.AllowsNavigation(request.Url?.ToString(),activity.app)) {
                activity.RunOnUiThread(()=>{if(activity.identity is not null)activity.identity.Text="Blocked insecure link";});
                return new WebResourceResponse("text/plain","utf-8",new MemoryStream(System.Text.Encoding.UTF8.GetBytes("This address is outside the app's allowed HTTPS or approved HTTP navigation.")));
            }
            return base.ShouldInterceptRequest(view,request);
        }
        public override bool ShouldOverrideUrlLoading(NativeWebView? view,IWebResourceRequest? request)
        {
            var allowed=WebAppPolicy.AllowsNavigation(request?.Url?.ToString(),activity.app);
            if(!allowed && activity.identity is not null)activity.identity.Text="Blocked insecure link";
            return !allowed;
        }
        public override void OnPageStarted(NativeWebView? view,string? url,global::Android.Graphics.Bitmap? icon){base.OnPageStarted(view,url,icon);if(activity.identity is not null)activity.identity.Text=DownloadPolicy.SiteAddress(url??"");activity.RefreshDetails(url??"");}
        public override void DoUpdateVisitedHistory(NativeWebView? view,string? url,bool reload){base.DoUpdateVisitedHistory(view,url,reload);if(activity.identity is not null)activity.identity.Text=DownloadPolicy.SiteAddress(url??"");}
        public override async void OnPageFinished(NativeWebView? view,string? url){base.OnPageFinished(view,url);CookieManager.Instance?.Flush();if(view is not null&&url is not null)await activity.RefreshApp(view,url);}
        public override void OnReceivedSslError(NativeWebView? view,SslErrorHandler? handler,global::Android.Net.Http.SslError? error)=>handler?.Cancel();
        public override void OnFormResubmission(NativeWebView? view,Message? dontResend,Message? resend)=>dontResend?.SendToTarget();
    }
    sealed class AppDownloads(WebAppActivity activity) : Java.Lang.Object, IDownloadListener
    {
        public async void OnDownloadStart(string? url,string? userAgent,string? disposition,string? mime,long length)
        {
            if (url is not null && await activity.Ask("Download file", "Open this download in VBrowser?")) activity.OpenBrowser(url);
        }
    }
    Task<bool> Ask(string title, string message)
    {
        var result = new TaskCompletionSource<bool>();
        var dialog = new AlertDialog.Builder(this).SetTitle(title)!.SetMessage(message)!.SetPositiveButton("Allow once", (_,_)=>result.TrySetResult(true))!.SetNegativeButton("Cancel",(_,_)=>result.TrySetResult(false))!.Create()!;
        dialog.CancelEvent += (_,_)=>result.TrySetResult(false); dialog.Show(); return result.Task;
    }
    public override void OnRequestPermissionsResult(int code,string[] permissions,global::Android.Content.PM.Permission[] results)
    {
        Platform.OnRequestPermissionsResult(code,permissions,results); base.OnRequestPermissionsResult(code,permissions,results);
    }
    sealed class AppChrome(WebAppActivity activity):WebChromeClient
    {
        public override async void OnGeolocationPermissionsShowPrompt(string? origin,GeolocationPermissions.ICallback? callback)
        {
            var allow=false;
            try { allow=BrowserPolicy.PermissionEligible(origin??"",activity.web?.Url)&&await activity.Ask("Location",origin+" requests location.")&&await Permissions.RequestAsync<Permissions.LocationWhenInUse>()==PermissionStatus.Granted&&!activity.IsFinishing&&BrowserPolicy.PermissionEligible(origin??"",activity.web?.Url); }
            finally {callback?.Invoke(origin,allow,false);}
        }
        public override async void OnPermissionRequest(PermissionRequest? request)
        {
            if(request is null)return;
            var origin=request.Origin?.ToString()??"";
            if(!BrowserPolicy.PermissionEligible(origin,activity.web?.Url)){request.Deny();return;}
            try {
                var allowed=new List<string>();
                foreach(var resource in request.GetResources()??[]) {
                    if(resource!=PermissionRequest.ResourceVideoCapture&&resource!=PermissionRequest.ResourceAudioCapture)continue;
                    if(!await activity.Ask("Website permission",origin+" requests "+(resource==PermissionRequest.ResourceVideoCapture?"camera":"microphone")))continue;
                    var status=resource==PermissionRequest.ResourceVideoCapture?await Permissions.RequestAsync<Permissions.Camera>():await Permissions.RequestAsync<Permissions.Microphone>();
                    if(status==PermissionStatus.Granted)allowed.Add(resource);
                }
                if(allowed.Count>0&&!activity.IsFinishing&&BrowserPolicy.PermissionEligible(origin,activity.web?.Url))request.Grant(allowed.ToArray());else request.Deny();
            } catch(Exception){request.Deny();}
        }
        public override bool OnShowFileChooser(NativeWebView? view,IValueCallback? callback,FileChooserParams? parameters)
        {if(view is null||callback is null||parameters is null)return false;return WebsiteFilePicker.Open(activity,view,callback,parameters,()=>!activity.IsFinishing);}
    }
}
