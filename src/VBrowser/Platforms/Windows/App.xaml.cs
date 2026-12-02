namespace VBrowser.WinUI;
public partial class App : MauiWinUIApplication
{
    Microsoft.Windows.AppLifecycle.AppInstance? primaryInstance;
    public App() { InitializeComponent(); }
    protected override async void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        if(Environment.GetCommandLineArgs().Contains("--incognito")){await Platforms.Windows.IncognitoHost.Run();Exit();return;}
        Platforms.Windows.IncognitoHost.Sweep();
        var activation = Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().GetActivatedEventArgs();
        var instance = Microsoft.Windows.AppLifecycle.AppInstance.FindOrRegisterForKey("VBrowser.Lite.Main");
        if (!instance.IsCurrent)
        {
            await instance.RedirectActivationToAsync(activation);
            Exit();
            return;
        }
        primaryInstance = instance;
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        instance.Activated += (_, redirected) => dispatcher.TryEnqueue(() => Platforms.Windows.PdfActivation.Deliver(redirected));
        Platforms.Windows.PdfActivation.Capture(activation);
        Platforms.Windows.PdfRegistration.Ensure();
        base.OnLaunched(args);
    }
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
