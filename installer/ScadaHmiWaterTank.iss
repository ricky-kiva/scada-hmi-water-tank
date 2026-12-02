; ScadaHmiWaterTank installer definition.
; Compiled by build/package.ps1, which passes AppVersion and SourceDir:
;   ISCC.exe /DAppVersion=1.0.0 /DSourceDir=...\artifacts\ScadaHmiWaterTank-1.0.0-win-x64 /O...\artifacts installer\ScadaHmiWaterTank.iss
; Installs per user (no elevation) and never writes to user data directories.

#define AppName "Simple SCADA HMI Water Tank"
#define AppExeName "ScadaHmiWaterTank.exe"
#define AppPublisher "Ricky Kiva"
#define AppId "{{1A8671A2-9294-4CE4-A961-A8B9A5DF7091}"

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

#ifndef SourceDir
  #define SourceDir "..\artifacts\ScadaHmiWaterTank-" + AppVersion + "-win-x64"
#endif

[Setup]
AppId={#AppId}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Programs\ScadaHmiWaterTank
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts
OutputBaseFilename=ScadaHmiWaterTank-{#AppVersion}-setup
SetupIconFile=..\Assets\app-icon.ico
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
