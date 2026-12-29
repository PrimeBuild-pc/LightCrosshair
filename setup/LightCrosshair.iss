; LightCrosshair Installer (requires .NET 10 Desktop Runtime installed)
#ifndef AppVersion
  #define AppVersion "2.2.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\releases\LightCrosshair-v2.2.0-win-x64"
#endif
[Setup]
AppId=LightCrosshair
AppName=LightCrosshair
AppVersion={#AppVersion}
; Installed per user, so neither setup nor in-app updates raise a UAC prompt.
; /ALLUSERS keeps the old machine-wide install (Chocolatey uses it).
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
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

const
  UninstallKey = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\LightCrosshair_is1';
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

// Up to 2.1.0 the app was installed for the whole PC. A per-user install replaces that copy,
// which takes one last UAC prompt; settings stay.
function RemoveMachineInstall: String;
var
  Command: String;
  Code, Waited: Integer;
begin
  Result := '';
  if IsAdminInstallMode or not IsWin64 then Exit;
  if not RegQueryStringValue(HKLM64, UninstallKey, 'UninstallString', Command) then Exit;
  // 2.1.0 cannot be asked to close, so the user has to.
  while CheckForMutexes('Local\LightCrosshair.Core') do
    if SuppressibleMsgBox('Exit LightCrosshair from the notification area, then choose Retry.', mbError, MB_RETRYCANCEL, IDCANCEL) <> IDRETRY then
    begin
      Result := 'LightCrosshair is still running.';
      Exit;
    end;
  if ShellExec('runas', RemoveQuotes(Command), '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE, ewWaitUntilTerminated, Code) then
  begin
    Waited := 0;
    while RegKeyExists(HKLM64, UninstallKey) and (Waited < 15000) do
    begin
      Sleep(250);
      Waited := Waited + 250;
    end;
  end;
  if RegKeyExists(HKLM64, UninstallKey) then
    Result := 'The previous version, installed for all users, could not be removed. Uninstall it from Windows Settings, then run this setup again.';
end;

// Start with Windows must point to the new folder.
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and RegValueExists(HKCU, RunKey, 'LightCrosshair') then
    RegWriteStringValue(HKCU, RunKey, 'LightCrosshair', '"' + ExpandConstant('{app}\LightCrosshair.exe') + '"');
end;

// Asks a running Core to close cleanly (it restores display colors and closes the UI).
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Quit: THandle;
  Waited: Integer;
begin
  Quit := OpenEvent($0002, False, 'Local\LightCrosshair.Core.Quit');
  if Quit <> 0 then
  begin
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
  Result := RemoveMachineInstall;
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
