; LightCrosshair Installer (requires .NET 10 Desktop Runtime installed)
#ifndef AppVersion
  #define AppVersion "2.1.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\releases\LightCrosshair-v2.1.0-win-x64"
#endif
[Setup]
AppId=LightCrosshair
AppName=LightCrosshair
AppVersion={#AppVersion}
PrivilegesRequired=admin
DefaultDirName={autopf}\LightCrosshair
DefaultGroupName=LightCrosshair
OutputBaseFilename=LightCrosshair-Setup-{#AppVersion}
Compression=lzma
SolidCompression=yes
DisableDirPage=no
DisableProgramGroupPage=yes
ArchitecturesInstallIn64BitMode=x64compatible

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\LightCrosshair"; Filename: "{app}\LightCrosshair.exe"
Name: "{autodesktop}\LightCrosshair"; Filename: "{app}\LightCrosshair.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop icon"; GroupDescription: "Additional tasks:"
Name: "runtimelink"; Description: "Open .NET 10 Desktop Runtime download page (required if not installed)"; GroupDescription: "Additional tasks:"; Flags: unchecked

[Run]
Filename: "{app}\LightCrosshair.exe"; Description: "Launch LightCrosshair"; Flags: nowait postinstall skipifsilent runasoriginaluser
Filename: "{app}\LightCrosshair.exe"; Flags: nowait runasoriginaluser; Check: RelaunchRequested
Filename: "https://dotnet.microsoft.com/en-us/download/dotnet/10.0/runtime"; Description: "Open .NET 10 Desktop Runtime download page"; Flags: postinstall shellexec skipifsilent runasoriginaluser; Tasks: runtimelink

[Code]
function OpenEvent(Access: LongWord; Inherit: BOOL; Name: String): THandle;
  external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Event: THandle): BOOL;
  external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): BOOL;
  external 'CloseHandle@kernel32.dll stdcall';

// Asks a running Core to close cleanly (it restores display colors and closes the UI).
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Quit: THandle;
  Waited: Integer;
begin
  Result := '';
  Quit := OpenEvent($0002, False, 'Local\LightCrosshair.Core.Quit');
  if Quit = 0 then Exit;
  SetEvent(Quit);
  CloseHandle(Quit);
  Waited := 0;
  while CheckForMutexes('Local\LightCrosshair.Core') and (Waited < 15000) do
  begin
    Sleep(250);
    Waited := Waited + 250;
  end;
  Sleep(500);
end;

// The in-app update runs the installer silently and asks for the app back.
function RelaunchRequested: Boolean;
begin
  Result := ExpandConstant('{param:RELAUNCH|0}') = '1';
end;

function InitializeUninstall(): Boolean;
begin
  Result := True;
  if not UninstallSilent then
    Result := MsgBox('Continue uninstalling the program and keep saved data?' + #13#10 + #13#10 +
      'To remove saved data, choose No. Use "Remove LightCrosshair data and exit" from the LightCrosshair tray in your Windows account. ' +
      'Run uninstall again after cleanup finishes.', mbConfirmation, MB_YESNO) = IDYES;
end;
