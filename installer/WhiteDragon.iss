#define Product "白龙娘 WhiteDragon"
#define Home "https://github.com/InnovationLou/WhiteDragon"
#define AppExe "WhiteDragon.exe"

[Setup]
AppId={{271FB899-E6DC-4CB3-9278-F7E86838D532}
AppName={#Product}
AppVersion={#AppVersion}
AppPublisher=InnovationLouke
AppPublisherURL={#Home}
AppSupportURL={#Home}/issues
AppUpdatesURL={#Home}/releases
VersionInfoVersion={#AppVersion}.0
VersionInfoDescription={#Product} 安装程序
SetupArchitecture=x64
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\WhiteDragon
DefaultGroupName={#Product}
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableDirPage=auto
UninstallDisplayName={#Product}
UninstallDisplayIcon={app}\{#AppExe}
SetupIconFile=..\src\WhiteDragon\Assets\WhiteDragon.ico
WizardStyle=modern dynamic
WizardImageFile={#Stage}\panel.png
WizardSmallImageFile={#Stage}\logo.png
SetupLogging=no
Compression=zip
SolidCompression=no
RestartApplications=no
CloseApplications=no
OutputDir={#Stage}
OutputBaseFilename=WhiteDragon-{#AppVersion}-win-x64-Setup
#ifdef SignedBuild
SignTool=wd
SignedUninstaller=yes
#endif

[Languages]
Name: "zh"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Messages]
WelcomeLabel2=即将在这台电脑上为当前用户安装 [name/ver]。%n%n请先从系统托盘退出正在运行的桌宠。安装将保留已有角色和设置。%n%n单击“下一步”继续。
FinishedLabel=白龙娘已安装到你的电脑上。%n%n右键桌宠或系统托盘图标，选择“角色与设置”即可导入角色或调整互动方式。

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#Stage}\bundle\*"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#Product}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
Name: "{group}\角色与设置"; Filename: "{app}\{#AppExe}"; Parameters: "--settings"; WorkingDir: "{app}"
Name: "{userdesktop}\{#Product}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "启动{#Product}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  RunName = 'WhiteDragon';

function OpenEvent(Access: Cardinal; Inherit: Boolean; Name: String): THandle;
  external 'OpenEventW@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function PetIsRunning: Boolean;
var
  Handle: THandle;
begin
  Handle := OpenEvent($00100000, False, 'Local\WhiteDragon_Studio_3b03e9e0');
  Result := Handle <> 0;
  if Result then CloseHandle(Handle);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if PetIsRunning then
    Result := '请先保存正在制作的角色，右键系统托盘里的白龙娘图标，选择“退出桌宠”，然后重试。'
  else
    Result := '';
end;

function InitializeUninstall: Boolean;
begin
  Result := not PetIsRunning;
  if not Result then
    SuppressibleMsgBox('请先从系统托盘退出白龙娘，再重新卸载。已导入的角色和设置会保留。', mbInformation, MB_OK, IDOK);
end;

function InstalledCommand: String;
begin
  Result := '"' + ExpandConstant('{app}\{#AppExe}') + '"';
end;

// Migrate only the exact quoted command format written by WhiteDragon.
// A fresh installation must never opt the user into starting at login.
procedure CurStepChanged(CurStep: TSetupStep);
var
  Value, Previous, Base: String;
begin
  if CurStep <> ssPostInstall then Exit;
  if not RegQueryStringValue(HKCU, RunKey, RunName, Value) then Exit;
  Previous := RemoveQuotes(Value);
  Base := ExtractFileName(Previous);
  if (Value = '"' + Previous + '"') and (Pos('"', Previous) = 0) and
    ((CompareText(Base, '{#AppExe}') = 0) or (CompareText(Base, 'ChatGPT 白龙娘.exe') = 0)) and
    (CompareText(Value, InstalledCommand) <> 0) then
    RegWriteStringValue(HKCU, RunKey, RunName, InstalledCommand);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value: String;
begin
  if CurUninstallStep <> usPostUninstall then Exit;
  if RegQueryStringValue(HKCU, RunKey, RunName, Value) and
    (CompareText(Value, InstalledCommand) = 0) then
    RegDeleteValue(HKCU, RunKey, RunName);
end;
