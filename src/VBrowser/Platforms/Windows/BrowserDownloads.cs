using Microsoft.Web.WebView2.Core;

namespace VBrowser.Platforms.Windows;

internal static class BrowserDownloads
{
    sealed record Item(CoreWebView2DownloadOperation Operation, string Path);
    static readonly List<Item> items = [];
    internal static void ClearHistory(){items.RemoveAll(item=>item.Operation.State!=CoreWebView2DownloadState.InProgress);DownloadedPdfs.Clear();}
    static Microsoft.UI.Xaml.Controls.Primitives.FlyoutBase? activeFlyout;

    internal static void Attach(MainPage page, Microsoft.Maui.Controls.WebView view, Microsoft.UI.Xaml.Controls.WebView2 native, CoreWebView2 core)
    {
        core.IsDefaultDownloadDialogOpenChanged += (_, _) => {
            if (!core.IsDefaultDownloadDialogOpen) return;
            core.CloseDefaultDownloadDialog();
            if (page.Current == view) native.DispatcherQueue.TryEnqueue(() => _ = Show(page));
        };
    }

    internal static async Task Start(MainPage page, CoreWebView2DownloadStartingEventArgs args,Page? owner=null,WebView? sourceView=null)
    {
        var deferral = args.GetDeferral();
        args.Handled = true;
        try
        {
            var name = VBrowser.Core.BrowserPolicy.FileName(Path.GetFileName(args.ResultFilePath));
            string path;
            if (!page.Settings.AskDownloadLocation) {
                var folder = string.IsNullOrWhiteSpace(page.Settings.DownloadDirectory)
                    ? Path.GetDirectoryName(args.ResultFilePath)! : page.Settings.DownloadDirectory;
                Directory.CreateDirectory(folder);
                path = VBrowser.Core.DownloadPolicy.AvailablePath(folder, name, candidate => File.Exists(candidate) || Directory.Exists(candidate) || items.Any(item => string.Equals(item.Path, candidate, StringComparison.OrdinalIgnoreCase)));
            } else {
                var picker = new global::Windows.Storage.Pickers.FileSavePicker { SuggestedFileName = Path.GetFileNameWithoutExtension(name) };
                var extension = Path.GetExtension(name);
                picker.FileTypeChoices.Add("Download", [string.IsNullOrEmpty(extension) ? ".bin" : extension]);
                var native = (Microsoft.UI.Xaml.Window)(owner??page).Window.Handler!.PlatformView!;
                WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(native));
                var file = await picker.PickSaveFileAsync();
                if (file is null) { args.Cancel = true; return; }
                path = file.Path;
            }
            args.ResultFilePath = path;
            items.Insert(0, new(args.DownloadOperation, path));
            var operation=args.DownloadOperation;var work="download-"+Guid.NewGuid().ToString("N");
            var opened=false;
            void Report(){
                var done=operation.State!=CoreWebView2DownloadState.InProgress;
                if(operation.State==CoreWebView2DownloadState.Completed&&DownloadedPdfs.Remember(operation.Uri,path)&&!opened&&sourceView is not null&&page.ContainsView(sourceView)&&Services.NativeIntegration.IsDownloadPopup(sourceView)){
                    opened=true;page.Dispatcher.Dispatch(async()=>{await page.OpenPdf(path,activate:sourceView==page.Current);await page.CloseView(sourceView);});
                }
                Services.BrowserWork.Report(work,Path.GetFileName(path),State(operation),operation.TotalBytesToReceive>0?Math.Clamp((double)operation.BytesReceived/operation.TotalBytesToReceive,0,1):null,done,()=>operation.Cancel());
            }
            operation.BytesReceivedChanged+=(_,_)=>Report();operation.StateChanged+=(_,_)=>Report();Report();
            page.Feedback("Download started. Find it in Downloads.");
        }
        catch (Exception) { args.Cancel = true; page.Feedback("Download couldn’t start. Please try again."); }
        finally { deferral.Complete(); }
    }

    internal static async Task Show(MainPage page)
    {
        if (page.Current?.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.WebView2 anchor && anchor.CoreWebView2 is { } core) {
            ShowFlyout(page, anchor, core); return;
        }
        if (items.Count == 0) { await page.DisplayAlertAsync("Downloads", "No downloads in this session.", "OK"); return; }
        var snapshot = items.ToArray();
        var labels = snapshot.Select((item, i) => $"{i + 1}. {Path.GetFileName(item.Path)} — {State(item.Operation)}").ToArray();
        var choice = await page.DisplayActionSheetAsync("Downloads", "Close", null, labels);
        var index = Array.IndexOf(labels, choice);
        if (index < 0) return;
        var selected = snapshot[index];
        var complete = selected.Operation.State == CoreWebView2DownloadState.Completed;
        var actions = complete ? new[] { "Open file", "Open containing folder" }
            : selected.Operation.State == CoreWebView2DownloadState.InProgress ? new[] { "Open containing folder", "Cancel download" }
            : new[] { "Open containing folder" };
        var action = await page.DisplayActionSheetAsync(Path.GetFileName(selected.Path), "Close", null, actions);
        try
        {
            if (action == "Open containing folder") await Reveal(selected.Path);
            else if (action == "Open file") await OpenFile(page,selected.Path);
            else if (action == "Cancel download") selected.Operation.Cancel();
        }
        catch (Exception ex) { await page.DisplayAlertAsync("Downloads", ex.Message, "OK"); }
    }

    static string State(CoreWebView2DownloadOperation operation) => operation.State switch {
        CoreWebView2DownloadState.Completed => "Complete",
        CoreWebView2DownloadState.Interrupted => "Interrupted",
        _ => operation.TotalBytesToReceive > 0 ? $"{operation.BytesReceived * 100 / operation.TotalBytesToReceive}%" : $"{operation.BytesReceived / 1024} KB"
    };

    static Task Reveal(string path)
    {
        DownloadFolder.Open(File.Exists(path) ? path : Path.GetDirectoryName(path)!);
        return Task.CompletedTask;
    }
    internal static async Task OpenFile(MainPage page,string path)
    {
        if(Path.GetExtension(path).Equals(".pdf",StringComparison.OrdinalIgnoreCase)){await page.OpenPdf(path);return;}
        await global::Windows.System.Launcher.LaunchFileAsync(await global::Windows.Storage.StorageFile.GetFileFromPathAsync(path));
    }

    static void ShowFlyout(MainPage page, Microsoft.UI.Xaml.Controls.WebView2 anchor, CoreWebView2 core)
    {
        activeFlyout?.Hide();
        var flyout = new Microsoft.UI.Xaml.Controls.Flyout();
        activeFlyout = flyout;
        var body = new Microsoft.UI.Xaml.Controls.StackPanel { Width = 340, Spacing = 8 };
        var heading = new Microsoft.UI.Xaml.Controls.Grid();
        heading.ColumnDefinitions.Add(new() { Width = new Microsoft.UI.Xaml.GridLength(1, Microsoft.UI.Xaml.GridUnitType.Star) });
        heading.ColumnDefinitions.Add(new() { Width = Microsoft.UI.Xaml.GridLength.Auto });
        heading.ColumnDefinitions.Add(new() { Width = Microsoft.UI.Xaml.GridLength.Auto });
        heading.Children.Add(new Microsoft.UI.Xaml.Controls.TextBlock { Text = "Downloads", FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment.Center });
        Microsoft.UI.Xaml.Controls.Button Icon(string glyph, string title) {
            var button = new Microsoft.UI.Xaml.Controls.Button { Content = new Microsoft.UI.Xaml.Controls.FontIcon { Glyph = glyph, FontSize = 16 }, Padding = new(8), Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderThickness = new(0) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, title);
            Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(button, title);
            return button;
        }
        void OpenFolder(string path) {
            try { flyout.Hide(); DownloadFolder.Open(path); }
            catch (Exception) { page.Feedback("The folder couldn’t open. Check that it still exists."); }
        }
        var folder = Icon("\uE8B7", "Open downloads folder");
        folder.Click += (_, _) => OpenFolder(string.IsNullOrWhiteSpace(page.Settings.DownloadDirectory) ? core.Profile.DefaultDownloadFolderPath : page.Settings.DownloadDirectory);
        Microsoft.UI.Xaml.Controls.Grid.SetColumn(folder, 1); heading.Children.Add(folder);
        var close = Icon("\uE711", "Close downloads");
        close.Click += (_, _) => flyout.Hide();
        Microsoft.UI.Xaml.Controls.Grid.SetColumn(close, 2); heading.Children.Add(close);
        body.Children.Add(heading);
        var list = new Microsoft.UI.Xaml.Controls.StackPanel { Spacing = 8 };
        foreach (var item in items.ToArray()) {
            var row = new Microsoft.UI.Xaml.Controls.StackPanel { Spacing = 4 };
            row.Children.Add(new Microsoft.UI.Xaml.Controls.TextBlock { Text = Path.GetFileName(item.Path), TextTrimming = Microsoft.UI.Xaml.TextTrimming.CharacterEllipsis });
            var status=new Microsoft.UI.Xaml.Controls.TextBlock { Text = State(item.Operation), FontSize = 12, Opacity = .7 };row.Children.Add(status);
            var progress=new Microsoft.UI.Xaml.Controls.ProgressBar{Minimum=0,Maximum=100};row.Children.Add(progress);
            void Updated(CoreWebView2DownloadOperation operation,object args){status.Text=State(operation);progress.IsIndeterminate=operation.TotalBytesToReceive<=0;progress.Value=operation.TotalBytesToReceive>0?Math.Clamp((double)operation.BytesReceived*100/operation.TotalBytesToReceive,0,100):0;}
            Updated(item.Operation,new object());item.Operation.BytesReceivedChanged+=Updated;item.Operation.StateChanged+=Updated;
            flyout.Closed+=(_,_)=>{item.Operation.BytesReceivedChanged-=Updated;item.Operation.StateChanged-=Updated;};
            var actions = new Microsoft.UI.Xaml.Controls.StackPanel { Orientation = Microsoft.UI.Xaml.Controls.Orientation.Horizontal, Spacing = 8 };
            var reveal = new Microsoft.UI.Xaml.Controls.Button { Content = "Show in folder" };
            reveal.Click += (_, _) => OpenFolder(File.Exists(item.Path) ? item.Path : Path.GetDirectoryName(item.Path)!);
            actions.Children.Add(reveal);
            if (item.Operation.State == CoreWebView2DownloadState.Completed) {
                var open = new Microsoft.UI.Xaml.Controls.Button { Content = "Open file" };
                open.Click += async (_, _) => {
                    flyout.Hide();
                    try { await OpenFile(page,item.Path); }
                    catch (Exception) { page.Feedback("The file couldn’t open. Check that it still exists and has an app to open it."); }
                };
                actions.Children.Add(open);
            } else if (item.Operation.State == CoreWebView2DownloadState.InProgress) {
                var cancel = new Microsoft.UI.Xaml.Controls.Button { Content = "Cancel" };
                cancel.Click += (_, _) => { item.Operation.Cancel(); flyout.Hide(); };
                actions.Children.Add(cancel);
            }
            row.Children.Add(actions); list.Children.Add(row);
        }
        if (items.Count == 0) list.Children.Add(new Microsoft.UI.Xaml.Controls.TextBlock { Text = "No downloads in this session.", FontSize = 13 });
        body.Children.Add(new Microsoft.UI.Xaml.Controls.ScrollViewer { Content = list, MaxHeight = Math.Max(100, Math.Min(360, anchor.ActualHeight - 100)) });
        flyout.Content = body;
        flyout.Closed += (_, _) => { if (activeFlyout == flyout) activeFlyout = null; };
        flyout.ShowAt(anchor, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = new global::Windows.Foundation.Point(Math.Max(0, anchor.ActualWidth - 12), 0), Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight });
    }
}
