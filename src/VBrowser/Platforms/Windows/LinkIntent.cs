using Microsoft.Web.WebView2.Core;
namespace VBrowser.Platforms.Windows;
internal sealed class LinkIntent
{
    long at; bool foreground;
    internal async Task Attach(CoreWebView2 core)
    {
        void Record(CoreWebView2WebMessageReceivedEventArgs e){
            if(!Uri.TryCreate(e.Source,UriKind.Absolute,out var source)||!Core.BrowserPolicy.IsWeb(source))return;
            string value; try { value=e.TryGetWebMessageAsString(); } catch { return; }
            if(value is not ("vbrowser-link:foreground" or "vbrowser-link:background" or "vbrowser-link:reset"))return;
            foreground=value=="vbrowser-link:foreground";
            at=Environment.TickCount64;
        }
        core.WebMessageReceived += (_, e) => Record(e);
        void AttachFrame(CoreWebView2Frame frame){frame.WebMessageReceived+=(_,e)=>Record(e);}
        core.FrameCreated+=(_,e)=>AttachFrame(e.Frame);
        core.ContextMenuRequested+=(_,_)=>{foreground=false;at=Environment.TickCount64;};
        core.NavigationStarting += (_,_) => at=0;
        await core.AddScriptToExecuteOnDocumentCreatedAsync(Services.LinkNavigation.SearchScript + """
        ;(() => {
          const send=value=>chrome.webview.postMessage('vbrowser-link:'+value);
          const record=e=>{
            if(!e.isTrusted)return;
            const background=(e.button===1 || e.ctrlKey || e.metaKey) && !e.shiftKey;
            send(background?'background':'foreground');
          };
          document.addEventListener('click',record,true);
          document.addEventListener('pointerdown',record,true);
          document.addEventListener('auxclick',record,true);
          document.addEventListener('contextmenu',e=>{if(e.isTrusted)send('reset');},true);
        })();
        """);
    }
    // Unknown website gestures come forward; native context-menu actions and modified
    // clicks explicitly opt into the background. Messages affect selection only.
    internal bool TakeForeground()
    {
        var result=at==0 || Environment.TickCount64-at>=1000 || foreground;
        at=0;return result;
    }
}
