namespace VBrowser.Services;
internal static class Incognito
{
    static bool opening;
    internal static async Task Open(MainPage page)
    {
        if(opening)return;opening=true;
        try{
#if WINDOWS
        var start=new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!,"--incognito"){UseShellExecute=false};
        start.Environment.Remove("WEBVIEW2_USER_DATA_FOLDER");
        using var process=System.Diagnostics.Process.Start(start);
        if(process is not null)for(var attempt=0;attempt<100;attempt++){
            if(process.HasExited)break;process.Refresh();if(process.MainWindowHandle!=IntPtr.Zero)break;
            await Task.Delay(100);
        }
#elif ANDROID
        if(!OperatingSystem.IsAndroidVersionAtLeast(28)){await page.DisplayAlertAsync("Incognito","Isolated incognito browsing requires Android 9 or newer on this device.","OK");return;}
        var context=Platform.CurrentActivity!;context.StartActivity(new global::Android.Content.Intent(context,typeof(Platforms.Android.IncognitoActivity)).PutExtra("new_private_tab",true).AddFlags(global::Android.Content.ActivityFlags.NewTask));
        var began=DateTime.UtcNow;var observed=false;page.Dispatcher.StartTimer(TimeSpan.FromSeconds(1),()=>{if(Platforms.Android.IncognitoStorage.Running(context)){observed=true;return true;}if(!observed&&DateTime.UtcNow-began<TimeSpan.FromSeconds(5))return true;_=Task.Run(()=>Platforms.Android.IncognitoStorage.RemoveIfIdle(context.ApplicationContext!));return false;});
        await Task.Delay(500);
#endif
        }catch(Exception){await page.DisplayAlertAsync("Private browsing","The private window couldn’t open. Please try again.","OK");}
        finally{opening=false;}
    }
}
