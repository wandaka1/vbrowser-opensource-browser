using Android.Webkit;
namespace VBrowser.Platforms.Android;
internal static class LinkMenu
{
    internal static void Attach(global::Android.Webkit.WebView view,Func<string,Task> open)
    {
        view.LongClick+=(_,e)=>{
            var hit=view.GetHitTestResult();
            if(hit is null||(int)hit.Type is not (7 or 8)||!Uri.TryCreate(hit.Extra,UriKind.Absolute,out var uri)||!Core.BrowserPolicy.IsWeb(uri))return;
            e.Handled=true;
            new global::Android.App.AlertDialog.Builder(view.Context)?.SetTitle(uri.Host)?.SetItems(new[]{"Open in new tab"},(_,_)=>{_=open(uri.AbsoluteUri);})?.SetNegativeButton("Cancel",(_,_)=>{})?.Show();
        };
    }
}
