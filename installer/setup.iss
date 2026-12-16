; Inno Setup script. Called by installer/package.ps1 with the values below.
#define AppName "Timex Data Link"
[Setup]
AppId=DatalinkSync
AppName={#AppName}
AppVersion={#Version}
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
; Installs for the current user only, without administrator rights.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#Out}
OutputBaseFilename={#Name}
SetupIconFile=..\assets\app\app.ico
UninstallDisplayIcon={app}\TimexDataLink.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\TimexDataLink.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\TimexDataLink.exe"; Tasks: desktop
[Tasks]
Name: desktop; Description: "Create a desktop shortcut"
[Run]
Filename: "{app}\TimexDataLink.exe"; Description: "Start {#AppName}"; Flags: nowait postinstall skipifsilent
