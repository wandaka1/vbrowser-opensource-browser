using Microsoft.Web.WebView2.Core;
namespace VBrowser.Platforms.Windows;
internal static class NavigationFeedback
{
    internal static bool Failed(CoreWebView2NavigationCompletedEventArgs e)=>
        !e.IsSuccess && e.WebErrorStatus is not (CoreWebView2WebErrorStatus.OperationCanceled or
        CoreWebView2WebErrorStatus.ValidAuthenticationCredentialsRequired or CoreWebView2WebErrorStatus.ValidProxyAuthenticationRequired) &&
        !(e.WebErrorStatus==CoreWebView2WebErrorStatus.ConnectionAborted && e.HttpStatusCode is >=200 and <400);
}
