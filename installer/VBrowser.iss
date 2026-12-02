#define AppVersion RemoveFileExt(GetFileVersion("..\artifacts\windows\installer-payload\VBrowser.exe"))

[Setup]
AppId={{83187C76-6FA7-493D-BE51-A050BE293F45}
AppName=VBrowser
AppVersion={#AppVersion}
AppPublisher=VBrowser
DefaultDirName={localappdata}\Programs\VBrowser
DefaultGroupName=VBrowser
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\artifacts\windows
OutputBaseFilename=VBrowser-Setup-{#AppVersion}-x64
SetupIconFile=..\src\VBrowser\Resources\AppIcon\vbrowser.ico
UninstallDisplayIcon={app}\VBrowser.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
InfoBeforeFile=windows-setup-notes.txt

[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "..\artifacts\windows\installer-payload\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\tools\webview2\MicrosoftEdgeWebview2Setup.exe"; Flags: dontcopy

[Icons]
Name: "{userprograms}\VBrowser"; Filename: "{app}\VBrowser.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\VBrowser"; Filename: "{app}\VBrowser.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Code]
function RuntimeAt(Root: Integer; Key: String): Boolean;
var Version: String;
begin
  Result := RegQueryStringValue(Root, Key, 'pv', Version) and
    (Version <> '') and (Version <> '0.0.0.0');
end;

function HasWebView2: Boolean;
begin
  Result := RuntimeAt(HKLM32, 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}') or
    RuntimeAt(HKCU, 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var ExitCode: Integer;
begin
  Result := '';
  if not HasWebView2 then begin
    WizardForm.StatusLabel.Caption := 'Installing Microsoft Edge WebView2 Runtime...';
    ExtractTemporaryFile('MicrosoftEdgeWebview2Setup.exe');
    if not Exec(ExpandConstant('{tmp}\MicrosoftEdgeWebview2Setup.exe'), '/silent /install', '', SW_HIDE, ewWaitUntilTerminated, ExitCode) then
      Result := 'Microsoft WebView2 setup could not start. Install the WebView2 Evergreen Runtime from Microsoft, then run VBrowser Setup again.'
    else if not HasWebView2 then
      Result := 'Microsoft WebView2 Runtime could not be installed (exit code ' + IntToStr(ExitCode) + '). Check your internet connection or contact your administrator, then run setup again.';
  end;
end;
