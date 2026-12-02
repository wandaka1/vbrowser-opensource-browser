using Microsoft.Web.WebView2.Core;
using Controls=Microsoft.UI.Xaml.Controls;
namespace VBrowser.Platforms.Windows;
internal sealed class PrivateDownloads(Microsoft.UI.Xaml.Window window,Action<string> notice)
{
    sealed record Item(CoreWebView2 Core,CoreWebView2DownloadOperation Operation,string Path);
    readonly List<Item> items=[];
    event Action? Changed;
    internal bool Active(CoreWebView2? core)=>items.Any(x=>x.Core==core&&x.Operation.State==CoreWebView2DownloadState.InProgress);
    internal async Task Start(CoreWebView2 core,CoreWebView2DownloadStartingEventArgs e)
    {
        var deferral=e.GetDeferral();e.Handled=true;
        try{
            var settings=new VBrowser.Core.SettingsStore(Path.Combine(Services.BrowserStorage.Directory,"settings.json")).Load();
            var name=VBrowser.Core.BrowserPolicy.FileName(Path.GetFileName(e.ResultFilePath));string path;
            if(settings.AskDownloadLocation){
                var picker=new global::Windows.Storage.Pickers.FileSavePicker{SuggestedFileName=Path.GetFileNameWithoutExtension(name)};
                var extension=Path.GetExtension(name);picker.FileTypeChoices.Add("Download",[string.IsNullOrEmpty(extension)?".bin":extension]);
                WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(window));
                var file=await picker.PickSaveFileAsync();if(file is null){e.Cancel=true;return;}path=file.Path;
            }else{
                var folder=(string.IsNullOrWhiteSpace(settings.DownloadDirectory)?Path.GetDirectoryName(e.ResultFilePath)!:settings.DownloadDirectory);
                Directory.CreateDirectory(folder);path=VBrowser.Core.DownloadPolicy.AvailablePath(folder,name,p=>File.Exists(p)||Directory.Exists(p)||items.Any(x=>string.Equals(x.Path,p,StringComparison.OrdinalIgnoreCase)));
            }
            e.ResultFilePath=path;var item=new Item(core,e.DownloadOperation,path);items.Insert(0,item);
            item.Operation.BytesReceivedChanged+=(_,_)=>Changed?.Invoke();item.Operation.StateChanged+=(_,_)=>{Changed?.Invoke();if(item.Operation.State==CoreWebView2DownloadState.Completed)notice("Downloaded "+Path.GetFileName(path));};
            Changed?.Invoke();notice("Download started. Files remain after private browsing closes.");
        }catch(Exception){e.Cancel=true;notice("Download couldn’t start. Check the download folder and try again.");}
        finally{deferral.Complete();}
    }
    internal void Show(Microsoft.UI.Xaml.FrameworkElement anchor)
    {
        var body=new Controls.StackPanel{Width=340,Spacing=12};var flyout=new Controls.Flyout{Content=new Controls.ScrollViewer{Content=body,MaxHeight=420}};
        async Task Open(string path){try{await global::Windows.System.Launcher.LaunchFileAsync(await global::Windows.Storage.StorageFile.GetFileFromPathAsync(path));}catch(Exception){notice("The file could not be opened. Check Downloads.");}}
        void Refresh(){
            body.Children.Clear();body.Children.Add(new Controls.TextBlock{Text="Private downloads",FontSize=16});
            if(items.Count==0)body.Children.Add(new Controls.TextBlock{Text="No downloads in this session."});
            foreach(var item in items.ToArray()){
                var op=item.Operation;var done=op.State==CoreWebView2DownloadState.Completed;var running=op.State==CoreWebView2DownloadState.InProgress;
                var row=new Controls.StackPanel{Spacing=4};row.Children.Add(new Controls.TextBlock{Text=Path.GetFileName(item.Path),TextTrimming=Microsoft.UI.Xaml.TextTrimming.CharacterEllipsis});
                row.Children.Add(new Controls.TextBlock{Text=done?"Complete":running?(op.TotalBytesToReceive>0?$"{op.BytesReceived*100/op.TotalBytesToReceive}%":$"{op.BytesReceived/1024:N0} KB"):"Interrupted",FontSize=12});
                if(running){row.Children.Add(new Controls.ProgressBar{IsIndeterminate=op.TotalBytesToReceive<=0,Value=op.TotalBytesToReceive>0?(double)op.BytesReceived/op.TotalBytesToReceive*100:0});var cancel=new Controls.Button{Content="Cancel"};cancel.Click+=(_,_)=>op.Cancel();row.Children.Add(cancel);}
                if(done){var open=new Controls.Button{Content="Open file"};open.Click+=async(_,_)=>await Open(item.Path);row.Children.Add(open);}
                var folder=new Controls.Button{Content="Open containing folder"};folder.Click+=(_,_)=>{try{DownloadFolder.Open(File.Exists(item.Path)?item.Path:Path.GetDirectoryName(item.Path)!);}catch(Exception){notice("The download folder could not be opened.");}};row.Children.Add(folder);
                body.Children.Add(row);
            }
        }
        Changed+=Refresh;flyout.Closed+=(_,_)=>Changed-=Refresh;Refresh();flyout.ShowAt(anchor);
    }
}
