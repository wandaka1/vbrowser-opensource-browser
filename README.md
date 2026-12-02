# VBrowser 1.1.0

VBrowser is an open-source browser for Windows and Android, built with .NET MAUI, Microsoft WebView2 on Windows and Android System WebView on Android.

You can edit the code, contribute changes and personalize VBrowser under Apache License 2.0. Preserve license and attribution notices and follow [the branding policy](BRANDING.md) when using the VBrowser name and logo. Modified builds must clearly identify themselves as modified.

Features include tabs, private browsing, downloads, bookmarks, website shortcuts and installed web apps. Private browsing separates session data; downloaded files remain on your device. Websites and network operators can still observe activity.

## Downloads

Get Windows x64 and Android ARM64 packages from [Releases](https://github.com/wandaka1/vbrowser-opensource-browser/releases). Verify downloads against the release's SHA256SUMS.txt.

The Windows installer is not Authenticode-signed. The public Android APK uses a dedicated release signing key; uninstall earlier test-signed builds before installing it (uninstalling removes app data). Subsequent public releases must retain that release identity to update in place.

## Build

Install the .NET SDK specified in global.json and the .NET MAUI Android and Windows workloads. Windows builds require Windows 10/11 and the Windows SDK. Android builds require Android SDK API 36 and a supported JDK (21).

Run the core policy tests:

```powershell
dotnet run --project tests/VBrowser.Tests/VBrowser.Tests.csproj
```

Build a Windows release:

```powershell
dotnet restore src/VBrowser/VBrowser.csproj -p:TargetFrameworks=net10.0-windows10.0.19041.0 -r win-x64 -p:SelfContained=true -p:WindowsAppSDKSelfContained=true
dotnet restore src/VBrowser.Core/VBrowser.Core.csproj
dotnet publish src/VBrowser/VBrowser.csproj --no-restore -c Release -f net10.0-windows10.0.19041.0 -p:TargetFrameworks=net10.0-windows10.0.19041.0 -r win-x64 --self-contained true -p:WindowsAppSDKSelfContained=true -p:WindowsPackageType=None -p:PublishDir="$PWD/artifacts/windows/installer-payload/"
```

For the installer, install Inno Setup 6 and place Microsoft's official Evergreen WebView2 bootstrapper at tools/webview2/MicrosoftEdgeWebview2Setup.exe, then compile installer/VBrowser.iss. Obtain the bootstrapper from [Microsoft](https://developer.microsoft.com/microsoft-edge/webview2/).

Build an Android APK using your local SDK and JDK locations:

```powershell
dotnet build src/VBrowser/VBrowser.csproj -c Release -f net10.0-android -r android-arm64 -p:RuntimeIdentifiers=android-arm64 -p:AndroidSdkDirectory="$env:ANDROID_HOME" -p:JavaSdkDirectory="$env:JAVA_HOME"
```

Local Android builds use the development signing identity unless you configure release signing. For distribution, use your own private release keystore and MSBuild's AndroidKeyStore, AndroidSigningKeyStore, AndroidSigningKeyAlias, AndroidSigningKeyPass and AndroidSigningStorePass properties. Keep keys and passwords outside Git; use secret environment/file providers supported by the Android SDK tooling. Do not commit signing credentials or upload them with release assets.

If signing an unsigned APK manually, first run Android Build Tools' `zipalign -f -P 16 4 unsigned.apk aligned.apk`, then sign aligned.apk using apksigner. Verify with `zipalign -c -P 16 4 final.apk` and `apksigner verify --verbose final.apk`.

## Contributions and security

Open an issue or pull request with a focused change and relevant verification. Keep platform behavior consistent where practical. Do not include browsing profiles, downloads, personal documents, credentials or signing keys.

For security reports, use the repository's private vulnerability reporting feature when available. Do not post secrets or exploitable details publicly. The code license is [Apache 2.0](LICENSE); branding is covered separately by [BRANDING.md](BRANDING.md). See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for dependencies.
