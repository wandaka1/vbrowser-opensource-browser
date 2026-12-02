using Microsoft.Web.WebView2.Core;
using NativeWindow=Microsoft.UI.Xaml.Window;
using Controls=Microsoft.UI.Xaml.Controls;
namespace VBrowser.Platforms.Windows;
internal static class IncognitoHost
{
    sealed class PrivateTab(Controls.WebView2 view)
    {
        internal Controls.WebView2 View=view;internal CoreWebView2? Core;internal Controls.Grid? Header;internal Controls.Button? Selector;internal Controls.TextBlock? Title;internal Controls.Image? Favicon;internal Controls.FontIcon? Fallback;internal int IconVersion;
        internal readonly TaskCompletionSource<bool> Ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal CoreWebView2ContextMenuItem? LinkCommand;
        internal bool Blank=true,Loading,Closed,Disposed;
    }
    static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VBrowser","PrivateSessions");
    static bool Delete(string path)
    {
        path=Path.GetFullPath(path);
        if(Path.GetDirectoryName(path)!=Path.GetFullPath(Root)||!Guid.TryParseExact(Path.GetFileName(path),"N",out _))return false;
        if(!Directory.Exists(path))return true;
        try{Directory.Delete(path,true);return true;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    internal static void Sweep()
    {
        Directory.CreateDirectory(Root);
        foreach(var path in Directory.EnumerateDirectories(Root)){
            if(!Guid.TryParseExact(Path.GetFileName(path),"N",out _))continue;
            try{using(var check=new FileStream(Path.Combine(path,"session.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){}Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    internal static async Task Run()
    {
        var path=Path.Combine(Root,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(path);
        using var sessionLock=new FileStream(Path.Combine(path,"session.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER",path);
        var window=new NativeWindow{Title="VBrowser"};PrivateDownloads? downloads=null;
        global::Windows.UI.Color Color(byte r,byte g,byte b)=>global::Windows.UI.Color.FromArgb(255,r,g,b);
        Microsoft.UI.Xaml.Media.SolidColorBrush Brush(byte r,byte g,byte b)=>new(Color(r,g,b));
        var background=Brush(17,21,30);var chrome=Brush(24,30,42);var foreground=Brush(232,238,249);
        var logoPath=Path.Combine(AppContext.BaseDirectory,"Assets","vbrowser.png");
        window.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory,"Assets","vbrowser.ico"));
        var web=new Controls.WebView2{DefaultBackgroundColor=Color(255,255,255)};
        var address=new Controls.TextBox{PlaceholderText="Address or search",MinWidth=80,MinHeight=34,FontSize=13,CornerRadius=new(8),BorderThickness=new(0),Padding=new(12,6,12,6),Background=Brush(34,42,57),Foreground=foreground};
        foreach(var key in new[]{"TextControlBackground","TextControlBackgroundPointerOver","TextControlBackgroundFocused"})address.Resources[key]=Brush(34,42,57);
        foreach(var key in new[]{"TextControlForeground","TextControlForegroundPointerOver","TextControlForegroundFocused"})address.Resources[key]=foreground;
        foreach(var key in new[]{"TextControlPlaceholderForeground","TextControlPlaceholderForegroundPointerOver","TextControlPlaceholderForegroundFocused"})address.Resources[key]=Brush(151,165,188);
        foreach(var key in new[]{"TextControlButtonForeground","TextControlButtonForegroundPointerOver","TextControlButtonForegroundPressed"})address.Resources[key]=foreground;
        var status=new Controls.TextBlock{FontSize=12,Margin=new(16,8,16,8),Foreground=Brush(187,201,225),TextWrapping=Microsoft.UI.Xaml.TextWrapping.Wrap,Visibility=Microsoft.UI.Xaml.Visibility.Collapsed};
        void Notice(string text){status.Text=text;status.Visibility=Microsoft.UI.Xaml.Visibility.Visible;}
        Controls.Button Icon(string glyph,string name){
            var button=new Controls.Button{Content=new Controls.FontIcon{Glyph=glyph,FontSize=14},Width=34,Height=34,MinWidth=0,MinHeight=0,Padding=new(0),CornerRadius=new(8),BorderThickness=new(0),Background=chrome,Foreground=foreground};
            Controls.ToolTipService.SetToolTip(button,name);Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button,name);return button;
        }
        var back=Icon("\uE72B","Back");var forward=Icon("\uE72A","Forward");var reload=Icon("\uE72C","Reload");
        var downloadButton=Icon("\uE896","Downloads (Ctrl+J)");downloadButton.Click+=(_,_)=>downloads?.Show(downloadButton);
        var privateBadge=Icon("\uE72E","Private session information");privateBadge.Background=Brush(39,49,69);privateBadge.Foreground=Brush(175,201,255);privateBadge.CornerRadius=new(17);
        privateBadge.Flyout=new Controls.Flyout{Content=new Controls.TextBlock{Text="Private session\n\nHistory, cookies and website data are discarded when the last private tab or this window closes.\n\nWebsites and your network can still see your activity. Downloaded files remain on your device. App installation is unavailable.",MaxWidth=300,TextWrapping=Microsoft.UI.Xaml.TextWrapping.Wrap}};
        var toolbar=new Controls.Grid{Padding=new(8,6,10,8),ColumnSpacing=4,Background=chrome};for(var i=0;i<6;i++)toolbar.ColumnDefinitions.Add(new(){Width=i==3?new Microsoft.UI.Xaml.GridLength(1,Microsoft.UI.Xaml.GridUnitType.Star):Microsoft.UI.Xaml.GridLength.Auto});
        toolbar.Children.Add(back);Controls.Grid.SetColumn(forward,1);toolbar.Children.Add(forward);Controls.Grid.SetColumn(reload,2);toolbar.Children.Add(reload);Controls.Grid.SetColumn(address,3);toolbar.Children.Add(address);Controls.Grid.SetColumn(downloadButton,4);toolbar.Children.Add(downloadButton);Controls.Grid.SetColumn(privateBadge,5);toolbar.Children.Add(privateBadge);
        var tabStrip=new Controls.StackPanel{Orientation=Controls.Orientation.Horizontal,Spacing=4};
        var tabViewport=new Controls.ScrollViewer{Content=tabStrip,HorizontalScrollBarVisibility=Controls.ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=Controls.ScrollBarVisibility.Disabled};
        var newTab=Icon("\uE710","New private tab (Ctrl+T)");newTab.Width=32;newTab.Height=30;newTab.IsEnabled=false;
        var dragArea=new Controls.Grid{Background=background};
        var titleRow=new Controls.Grid{Height=38,Background=background,Padding=new(8,0,148,0),ColumnSpacing=4};titleRow.ColumnDefinitions.Add(new(){Width=Microsoft.UI.Xaml.GridLength.Auto});titleRow.ColumnDefinitions.Add(new(){Width=Microsoft.UI.Xaml.GridLength.Auto});titleRow.ColumnDefinitions.Add(new(){Width=new(1,Microsoft.UI.Xaml.GridUnitType.Star)});
        titleRow.Children.Add(tabViewport);Controls.Grid.SetColumn(newTab,1);titleRow.Children.Add(newTab);Controls.Grid.SetColumn(dragArea,2);titleRow.Children.Add(dragArea);
        var browserArea=new Controls.Grid();browserArea.RowDefinitions.Add(new(){Height=Microsoft.UI.Xaml.GridLength.Auto});browserArea.RowDefinitions.Add(new(){Height=new(1,Microsoft.UI.Xaml.GridUnitType.Star)});browserArea.Children.Add(status);Controls.Grid.SetRow(web,1);browserArea.Children.Add(web);
        Controls.TextBlock Text(string text,int size,byte r=170,byte g=181,byte b=201)=>new(){Text=text,FontSize=size,Foreground=Brush(r,g,b),TextWrapping=Microsoft.UI.Xaml.TextWrapping.Wrap,TextAlignment=Microsoft.UI.Xaml.TextAlignment.Center};
        var welcomeContent=new Controls.StackPanel{MaxWidth=500,Spacing=16,Margin=new(24),HorizontalAlignment=Microsoft.UI.Xaml.HorizontalAlignment.Center,VerticalAlignment=Microsoft.UI.Xaml.VerticalAlignment.Center};
        welcomeContent.Children.Add(new Controls.Image{Source=new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(logoPath)),Width=64,Height=64,Margin=new(0,0,0,8)});
        welcomeContent.Children.Add(new Controls.Border{Child=Text("Private session",12,187,201,225),Padding=new(12,5,12,5),BorderBrush=Brush(57,66,84),BorderThickness=new(1),CornerRadius=new(20),HorizontalAlignment=Microsoft.UI.Xaml.HorizontalAlignment.Center});
        welcomeContent.Children.Add(Text("A fresh start, every time.",30,238,242,251));
        welcomeContent.Children.Add(Text("Search or enter a website in the address bar above.",14));
        var note=new Controls.StackPanel{Spacing=8};note.Children.Add(Text("Your browsing stays in this session.",14,228,234,247));note.Children.Add(Text("History, cookies and website data are discarded when you close the last private tab or this window. Your regular browsing stays separate.",14));
        welcomeContent.Children.Add(new Controls.Border{Child=note,Padding=new(24,20,24,20),Margin=new(0,8,0,0),CornerRadius=new(16),Background=chrome,BorderBrush=Brush(42,50,66),BorderThickness=new(1)});
        welcomeContent.Children.Add(Text("Websites and your network can still see your activity.\nDownloaded files remain on your device. App installation is unavailable here.",12,133,146,170));
        var welcome=new Controls.ScrollViewer{Content=welcomeContent,Background=background,HorizontalScrollBarVisibility=Controls.ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=Controls.ScrollBarVisibility.Auto,VerticalContentAlignment=Microsoft.UI.Xaml.VerticalAlignment.Center};Controls.Grid.SetRow(welcome,1);browserArea.Children.Add(welcome);
        var root=new Controls.Grid{RequestedTheme=Microsoft.UI.Xaml.ElementTheme.Dark,Background=background};root.RowDefinitions.Add(new(){Height=Microsoft.UI.Xaml.GridLength.Auto});root.RowDefinitions.Add(new(){Height=Microsoft.UI.Xaml.GridLength.Auto});root.RowDefinitions.Add(new(){Height=new(1,Microsoft.UI.Xaml.GridUnitType.Star)});
        root.Resources["ButtonBackgroundDisabled"]=chrome;root.Resources["ButtonForegroundDisabled"]=Brush(100,114,138);
        root.Children.Add(titleRow);Controls.Grid.SetRow(toolbar,1);root.Children.Add(toolbar);Controls.Grid.SetRow(browserArea,2);root.Children.Add(browserArea);window.Content=root;
        if(Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported()){
            window.ExtendsContentIntoTitleBar=true;window.SetTitleBar(dragArea);var title=window.AppWindow.TitleBar;
            title.BackgroundColor=title.InactiveBackgroundColor=Color(17,21,30);title.ForegroundColor=Color(232,238,249);
            title.ButtonBackgroundColor=title.ButtonInactiveBackgroundColor=Color(17,21,30);title.ButtonForegroundColor=Color(232,238,249);title.ButtonInactiveForegroundColor=Color(133,146,170);title.ButtonHoverBackgroundColor=Color(42,52,70);title.ButtonHoverForegroundColor=Color(255,255,255);title.ButtonPressedBackgroundColor=Color(52,65,85);title.ButtonPressedForegroundColor=Color(255,255,255);
        }
        downloads=new PrivateDownloads(window,Notice);
        var initialized=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);var finished=new TaskCompletionSource<bool>();var closing=false;var allowClose=false;var hiddenBeforeCleanup=false;long closeHideMs=-1;
        CoreWebView2Environment? environment=null;
        var first=new PrivateTab(web);var tabs=new List<PrivateTab>{first};var all=new List<PrivateTab>{first};var active=first;
        var sweep=Task.Run(Sweep);
        string CurrentAddress()=>active.Core?.Source is not (null or "about:blank")?active.Core.Source:"";
        void UpdateChrome(){
            if(closing)return;
            foreach(var item in all){
                // Do not collapse a controller until initialization has completed.
                item.View.Visibility=item.Core is null||item==active?Microsoft.UI.Xaml.Visibility.Visible:Microsoft.UI.Xaml.Visibility.Collapsed;
                item.View.Opacity=item==active?1:0;item.View.IsHitTestVisible=item==active&&!item.Closed;if(item.Selector is not null)item.Selector.Background=item==active?chrome:background;
            }
            welcome.Visibility=active.Blank?Microsoft.UI.Xaml.Visibility.Visible:Microsoft.UI.Xaml.Visibility.Collapsed;
            var ready=active.Core is not null&&!active.Closed;address.IsEnabled=reload.IsEnabled=ready;back.IsEnabled=ready&&active.Core!.CanGoBack;forward.IsEnabled=ready&&active.Core!.CanGoForward;
            address.PlaceholderText=ready?"Address or search":"Preparing private session…";
            if(address.FocusState==Microsoft.UI.Xaml.FocusState.Unfocused)address.Text=VBrowser.Core.DownloadPolicy.SiteAddress(CurrentAddress());
            reload.Content=new Controls.FontIcon{Glyph=active.Loading?"\uE711":"\uE72C",FontSize=14};Controls.ToolTipService.SetToolTip(reload,active.Loading?"Stop loading":"Reload");
            newTab.IsEnabled=environment is not null&&initialized.Task.IsCompleted&&tabs.Count<32;
        }
        void FocusBlankAddress(PrivateTab item){
            if(!item.Blank||item.Core is null)return;
            window.DispatcherQueue.TryEnqueue(()=>{
                if(closing||item.Closed||active!=item||!item.Blank||!window.AppWindow.IsVisible||!address.IsEnabled||address.FocusState!=Microsoft.UI.Xaml.FocusState.Unfocused)return;
                address.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);address.SelectAll();
            });
        }
        void Select(PrivateTab item){if(item.Closed||closing)return;active=item;address.Text=VBrowser.Core.DownloadPolicy.SiteAddress(CurrentAddress());status.Visibility=Microsoft.UI.Xaml.Visibility.Collapsed;UpdateChrome();tabViewport.ChangeView(Math.Max(0,(tabs.IndexOf(item)+1)*204-tabViewport.ActualWidth),null,null,true);FocusBlankAddress(item);}
        void DisposeTab(PrivateTab item){if(item.Disposed)return;item.Disposed=true;item.View.Close();browserArea.Children.Remove(item.View);}
        async Task Cleanup(){
            if(closing)return;closing=true;
            var hideClock=System.Diagnostics.Stopwatch.StartNew();window.AppWindow.Hide();root.IsHitTestVisible=false;
            hiddenBeforeCleanup=!window.AppWindow.IsVisible;closeHideMs=hideClock.ElapsedMilliseconds;
            await initialized.Task;await Task.WhenAll(all.Select(x=>x.Ready.Task).ToArray());
            foreach(var item in all)try{item.Core?.Stop();}catch(Exception){}
            var profile=all.FirstOrDefault(x=>!x.Disposed&&x.Core is not null)?.Core?.Profile;
            try{if(profile is not null)await profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.AllProfile).AsTask().WaitAsync(TimeSpan.FromSeconds(8));}catch(Exception){}
            var exited=new TaskCompletionSource<bool>();if(environment is not null)environment.BrowserProcessExited+=(_,_)=>exited.TrySetResult(true);
            foreach(var item in all.ToArray())DisposeTab(item);
            if(environment is not null){try{await exited.Task.WaitAsync(TimeSpan.FromSeconds(8));}catch(TimeoutException){}}
            await sweep;sessionLock.Dispose();var removed=await Task.Run(async()=>{for(var i=0;i<20;i++){if(Delete(path))return true;await Task.Delay(200);}return false;});
            allowClose=true;window.Close();finished.TrySetResult(removed);
        }
        async Task CloseTab(PrivateTab item){
            if(item.Closed||closing)return;if(tabs.Count==1){await Cleanup();return;}
            var index=tabs.IndexOf(item);item.Closed=true;tabs.Remove(item);if(item.Header is not null)tabStrip.Children.Remove(item.Header);
            if(active==item)Select(tabs[Math.Min(index,tabs.Count-1)]);else UpdateChrome();
            await item.Ready.Task;if(!downloads.Active(item.Core)){DisposeTab(item);all.Remove(item);}
        }
        void Header(PrivateTab item){
            var title=new Controls.TextBlock{Text="New tab",FontSize=12,MaxWidth=140,Foreground=foreground,VerticalAlignment=Microsoft.UI.Xaml.VerticalAlignment.Center,TextTrimming=Microsoft.UI.Xaml.TextTrimming.CharacterEllipsis};item.Title=title;
            item.Favicon=new Controls.Image{Width=16,Height=16,Visibility=Microsoft.UI.Xaml.Visibility.Collapsed};item.Fallback=new Controls.FontIcon{Glyph="\uE774",FontSize=14,Foreground=foreground};
            var content=new Controls.StackPanel{Orientation=Controls.Orientation.Horizontal,Spacing=8};content.Children.Add(new Controls.Grid{Width=16,Height=16,Children={item.Fallback,item.Favicon}});content.Children.Add(title);
            var selector=new Controls.Button{Content=content,Width=200,Height=38,MinHeight=0,Padding=new(12,0,32,0),BorderThickness=new(0),CornerRadius=new(8,8,0,0),HorizontalContentAlignment=Microsoft.UI.Xaml.HorizontalAlignment.Left,Background=chrome,Foreground=foreground};selector.Click+=(sender,e)=>Select(item);item.Selector=selector;
            var close=Icon("\uE711","Close private tab");close.Width=24;close.Height=24;close.HorizontalAlignment=Microsoft.UI.Xaml.HorizontalAlignment.Right;close.VerticalAlignment=Microsoft.UI.Xaml.VerticalAlignment.Center;close.Margin=new(0,0,4,0);close.Background=new Microsoft.UI.Xaml.Media.SolidColorBrush(global::Windows.UI.Color.FromArgb(0,0,0,0));close.Click+=async(sender,e)=>await CloseTab(item);
            var header=new Controls.Grid{Background=new Microsoft.UI.Xaml.Media.SolidColorBrush(global::Windows.UI.Color.FromArgb(0,0,0,0)),Children={selector,close}};
            header.AddHandler(Microsoft.UI.Xaml.UIElement.PointerPressedEvent,new Microsoft.UI.Xaml.Input.PointerEventHandler((_,args)=>{
                // The full top edge and rounded corners select the tab. Native buttons
                // retain Click handling, especially the independent close button.
                for(var source=args.OriginalSource as Microsoft.UI.Xaml.DependencyObject;source is not null&&source!=header;source=Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(source))
                    if(source is Controls.Button)return;
                var point=args.GetCurrentPoint(header);
                if(point.Properties.IsLeftButtonPressed&&point.Position.X<header.ActualWidth-28)Select(item);
            }),true);
            item.Header=header;tabStrip.Children.Insert(tabs.IndexOf(item),header);
        }
        async Task<PrivateTab?> AddTab(bool blank=true,bool select=true,PrivateTab? insertAfter=null){
            if(closing||environment is null)return null;if(tabs.Count>=32){Notice("Close a private tab before adding another.");return null;}
            var view=new Controls.WebView2{DefaultBackgroundColor=Color(255,255,255)};Controls.Grid.SetRow(view,1);browserArea.Children.Insert(0,view);
            var item=new PrivateTab(view){Blank=blank};var index=insertAfter is null?-1:tabs.IndexOf(insertAfter);tabs.Insert(index<0?tabs.Count:index+1,item);all.Add(item);Header(item);if(select)Select(item);else UpdateChrome();
            await InitializeTab(item);if(active==item&&!closing)Select(item);return item;
        }
        async Task InitializeTab(PrivateTab item){
            try{
                var options=environment!.CreateCoreWebView2ControllerOptions();options.ProfileName="Private";options.IsInPrivateModeEnabled=true;
                await item.View.EnsureCoreWebView2Async(environment,options);var core=item.View.CoreWebView2;item.Core=core;
                item.View.GotFocus+=(_,_)=>{if(active!=item&&!closing){if(active.Blank)address.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);else active.View.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);}};
                core.Profile.PreferredColorScheme=CoreWebView2PreferredColorScheme.Auto;
                core.Settings.IsPasswordAutosaveEnabled=false;core.Settings.IsGeneralAutofillEnabled=false;core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=true;core.Settings.AreBrowserAcceleratorKeysEnabled=false;core.Settings.AreHostObjectsAllowed=false;
                core.ContextMenuRequested+=(_,e)=>{
                    item.LinkCommand=null;
                    // Retain editing/navigation commands without exposing save/print actions.
                    var allowed=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"back","forward","reload","undo","redo","cut","copy","paste","pasteAndMatchStyle","selectAll","copyLinkLocation","copyImageLocation","saveLinkAs","saveImageAs"};
                    for(var i=e.MenuItems.Count-1;i>=0;i--)if(!allowed.Contains(e.MenuItems[i].Name))e.MenuItems.RemoveAt(i);
                    if(e.ContextMenuTarget.HasLinkUri&&Uri.TryCreate(e.ContextMenuTarget.LinkUri,UriKind.Absolute,out var link)&&VBrowser.Core.BrowserPolicy.IsWeb(link)){
                        var open=environment!.CreateContextMenuItem("Open link in new tab",null,CoreWebView2ContextMenuItemKind.Command);
                        // Retain the managed event owner through native menu selection,
                        // and create the controller after the menu callback has returned.
                        item.LinkCommand=open;
                        var destination=link.AbsoluteUri;
                        open.CustomItemSelected+=(_,_)=>{
                            window.DispatcherQueue.TryEnqueue(async()=>{
                                if(closing||item.Closed)return;
                                try{
                                    var child=await AddTab(false,select:false,insertAfter:item);
                                    if(child is null)return;
                                    if(closing||child.Closed)return;
                                    if(!await child.Ready.Task||child.Core is null){await CloseTab(child);Notice("The new tab couldn’t open. Please try again.");return;}
                                    child.Core.Navigate(destination);
                                    tabViewport.UpdateLayout();
                                    var left=tabs.IndexOf(child)*204d;var right=left+200;
                                    if(right>tabViewport.HorizontalOffset+tabViewport.ActualWidth)tabViewport.ChangeView(Math.Max(0,right-tabViewport.ActualWidth),null,null,true);
                                    else if(left<tabViewport.HorizontalOffset)tabViewport.ChangeView(left,null,null,true);
                                }catch(Exception){if(!closing)Notice("The link couldn’t open in a new tab. Please try again.");}
                            });
                        };
                        e.MenuItems.Insert(0,open);
                    }
                    if(e.MenuItems.Count==0)e.Handled=true;
                };
                core.PermissionRequested+=(_,e)=>{e.SavesInProfile=false;e.State=CoreWebView2PermissionState.Deny;};
                core.ServerCertificateErrorDetected+=(_,e)=>e.Action=CoreWebView2ServerCertificateErrorAction.Cancel;
                core.DownloadStarting+=async(_,e)=>await downloads.Start(core,e);
                core.LaunchingExternalUriScheme+=(_,e)=>e.Cancel=true;
                ulong latestNavigation=0;
                core.NavigationStarting+=(_,e)=>{
                    latestNavigation=e.NavigationId;
                    if(e.Uri=="about:blank")return;
                    if(!Uri.TryCreate(e.Uri,UriKind.Absolute,out var url)||!VBrowser.Core.BrowserPolicy.IsWeb(url)){e.Cancel=true;return;}
                    if(!e.IsRedirected){item.IconVersion++;item.Favicon!.Source=null;item.Favicon.Visibility=Microsoft.UI.Xaml.Visibility.Collapsed;item.Fallback!.Visibility=Microsoft.UI.Xaml.Visibility.Visible;}
                    item.Blank=false;item.Loading=true;if(active==item){status.Visibility=Microsoft.UI.Xaml.Visibility.Collapsed;UpdateChrome();}
                };
                core.SourceChanged+=(_,_)=>{if(active==item)UpdateChrome();};core.HistoryChanged+=(_,_)=>{if(active==item)UpdateChrome();};
                core.DocumentTitleChanged+=(_,_)=>{item.Title!.Text=string.IsNullOrWhiteSpace(core.DocumentTitle)?"New tab":core.DocumentTitle;Controls.ToolTipService.SetToolTip(item.Selector,core.DocumentTitle);Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(item.Selector,core.DocumentTitle);};
                core.NavigationCompleted+=(_,e)=>{if(e.NavigationId!=latestNavigation)return;item.Loading=false;if(active==item){UpdateChrome();if(NavigationFeedback.Failed(e))Notice("This page couldn’t load. Check the address or try again.");}};
                core.FaviconChanged+=async(_,_)=>{
                    var version=++item.IconVersion;
                    item.Favicon!.Source=null;item.Favicon.Visibility=Microsoft.UI.Xaml.Visibility.Collapsed;item.Fallback!.Visibility=Microsoft.UI.Xaml.Visibility.Visible;
                    if(string.IsNullOrEmpty(core.FaviconUri))return;
                    try{
                        using var stream=await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
                        var bitmap=new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();await bitmap.SetSourceAsync(stream);
                        if(closing||item.Closed||version!=item.IconVersion)return;
                        item.Favicon.Source=bitmap;item.Favicon.Visibility=Microsoft.UI.Xaml.Visibility.Visible;item.Fallback.Visibility=Microsoft.UI.Xaml.Visibility.Collapsed;
                    }catch(Exception){/* Keep the neutral fallback when a website has no usable favicon. */}
                };
                var linkIntent=new LinkIntent();await linkIntent.Attach(core);
                core.NewWindowRequested+=async(_,e)=>{
                    e.Handled=true;if(!e.IsUserInitiated||e.Uri!="about:blank"&&(!Uri.TryCreate(e.Uri,UriKind.Absolute,out var url)||!VBrowser.Core.BrowserPolicy.IsWeb(url)))return;
                    var deferral=e.GetDeferral();try{if(await AddTab(false,select:linkIntent.TakeForeground()) is{Core:{} child})e.NewWindow=child;}finally{deferral.Complete();}
                };
                item.Ready.TrySetResult(true);
            }catch(Exception){item.Ready.TrySetResult(false);if(active==item&&!closing)Notice("This private tab couldn’t start. Close it and try again.");}
            if(!closing)UpdateChrome();
        }
        Header(first);UpdateChrome();
        window.SizeChanged+=(_,_)=>tabViewport.MaxWidth=Math.Max(160,root.ActualWidth-236);
        window.AppWindow.Closing+=(sender,e)=>{if(allowClose)return;e.Cancel=true;_=Cleanup();};
        newTab.Click+=async(sender,e)=>{await AddTab();};
        address.GotFocus+=(_,_)=>{address.Text=CurrentAddress();address.SelectAll();};address.LostFocus+=(_,_)=>UpdateChrome();
        back.Click+=(_,_)=>{if(active.Core?.CanGoBack==true)active.Core.GoBack();};forward.Click+=(_,_)=>{if(active.Core?.CanGoForward==true)active.Core.GoForward();};
        reload.Click+=(_,_)=>{if(active.Loading)active.Core?.Stop();else if(active.Blank)address.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);else active.Core?.Reload();};
        address.KeyDown+=(_,e)=>{if(e.Key==global::Windows.System.VirtualKey.Enter&&active.Core is{} target){try{target.Navigate(VBrowser.Core.BrowserPolicy.Resolve(address.Text,"https://www.bing.com/search?q={query}").AbsoluteUri);active.View.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);}catch(ArgumentException){Notice("Enter a website address or search words.");}}};
        void Shortcut(global::Windows.System.VirtualKey key,global::Windows.System.VirtualKeyModifiers modifiers,Action action){var shortcut=new Microsoft.UI.Xaml.Input.KeyboardAccelerator{Key=key,Modifiers=modifiers};shortcut.Invoked+=(sender,e)=>{e.Handled=true;action();};root.KeyboardAccelerators.Add(shortcut);}
        Shortcut(global::Windows.System.VirtualKey.T,global::Windows.System.VirtualKeyModifiers.Control,()=>{_=AddTab();});
        Shortcut(global::Windows.System.VirtualKey.N,global::Windows.System.VirtualKeyModifiers.Control|global::Windows.System.VirtualKeyModifiers.Shift,()=>{_=AddTab();});
        Shortcut(global::Windows.System.VirtualKey.J,global::Windows.System.VirtualKeyModifiers.Control,()=>downloads.Show(downloadButton));
        Shortcut(global::Windows.System.VirtualKey.W,global::Windows.System.VirtualKeyModifiers.Control,()=>{_=CloseTab(active);});
        Shortcut(global::Windows.System.VirtualKey.L,global::Windows.System.VirtualKeyModifiers.Control,()=>address.Focus(Microsoft.UI.Xaml.FocusState.Programmatic));
        Shortcut(global::Windows.System.VirtualKey.Tab,global::Windows.System.VirtualKeyModifiers.Control,()=>Select(tabs[(tabs.IndexOf(active)+1)%tabs.Count]));
        Shortcut(global::Windows.System.VirtualKey.Tab,global::Windows.System.VirtualKeyModifiers.Control|global::Windows.System.VirtualKeyModifiers.Shift,()=>Select(tabs[(tabs.IndexOf(active)+tabs.Count-1)%tabs.Count]));
        window.Activate();
        try{environment=await CoreWebView2Environment.CreateWithOptionsAsync(null,path,null);await InitializeTab(first);}catch(Exception){first.Ready.TrySetResult(false);}
        initialized.TrySetResult(first.Core is not null);UpdateChrome();
        FocusBlankAddress(first);
        if(closing){await finished.Task;return;}
        if(first.Core is null){Notice("The private session couldn’t start. Close this window and try again.");await finished.Task;return;}
        await finished.Task;
    }
}
