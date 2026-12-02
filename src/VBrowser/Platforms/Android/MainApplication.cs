using Android.App;
using Android.Runtime;
namespace VBrowser;
[Application]
public class MainApplication(nint handle, JniHandleOwnership ownership) : MauiApplication(handle, ownership)
{
    public override void OnCreate()
    {
        if(OperatingSystem.IsAndroidVersionAtLeast(28)&&global::Android.App.Application.ProcessName?.EndsWith(":incognito",StringComparison.Ordinal)==true){
            Platforms.Android.IncognitoStorage.ActiveLock=Platforms.Android.IncognitoStorage.Acquire(this);
            Platforms.Android.IncognitoStorage.Remove(this);
            global::Android.Webkit.WebView.SetDataDirectorySuffix(Platforms.Android.IncognitoStorage.Suffix);
            return; // The private process must not construct the normal MAUI application or settings store.
        }
        base.OnCreate();
        // Cold-start rendering must not wait for deletion of a previous private cache.
        _=Task.Run(()=>Platforms.Android.IncognitoStorage.RemoveIfIdle(this));
    }
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
