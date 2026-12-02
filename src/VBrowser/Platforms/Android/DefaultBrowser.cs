using Android.App.Roles;
using Android.Content;

namespace VBrowser.Platforms.Android;

internal static class DefaultBrowser
{
    internal static async Task Choose(MainPage page)
    {
        var activity = Platform.CurrentActivity ?? throw new InvalidOperationException("VBrowser is not active.");
        if (OperatingSystem.IsAndroidVersionAtLeast(29)
            && activity.GetSystemService(Context.RoleService) is RoleManager roles
            && roles.IsRoleAvailable(RoleManager.RoleBrowser)) {
            if (roles.IsRoleHeld(RoleManager.RoleBrowser)) {
                await page.DisplayAlertAsync("Default browser", "VBrowser is already your default browser.", "OK");
                return;
            }
#pragma warning disable CS0618
            activity.StartActivityForResult(roles.CreateRequestRoleIntent(RoleManager.RoleBrowser), 28407);
#pragma warning restore CS0618
        }
        else activity.StartActivity(new Intent(global::Android.Provider.Settings.ActionManageDefaultAppsSettings));
    }
}
