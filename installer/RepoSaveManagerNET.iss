#ifndef AppVersion
  #error AppVersion is required
#endif
#ifndef PayloadDir
  #error PayloadDir is required
#endif

[Setup]
AppId={{34219220-267B-4E6B-9059-1958265298E2}
AppName=RepoSaveManagerNET
AppVersion={#AppVersion}
AppPublisher=Marco Antonio Guerrero Lopez (KunLibertad)
AppPublisherURL=https://github.com/KunLibertad/RepoSaveManagerNET
DefaultDirName={localappdata}\Programs\RepoSaveManagerNET
DefaultGroupName=RepoSaveManagerNET
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
UninstallDisplayIcon={app}\RepoSaveManagerNET.exe
SetupIconFile=..\RepoSaveManagerNET\windows.ico
LicenseFile=..\LICENSE
OutputBaseFilename=RepoSaveManagerNET-{#AppVersion}-win-x64-Setup
VersionInfoVersion={#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\RepoSaveManagerNET"; Filename: "{app}\RepoSaveManagerNET.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\RepoSaveManagerNET.exe"; Description: "{cm:LaunchProgram,RepoSaveManagerNET}"; Flags: nowait postinstall skipifsilent
