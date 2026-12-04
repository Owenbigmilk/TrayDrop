[Setup]
AppId=Owenbigmilk.TrayDrop
AppName=TrayDrop
AppVersion={#AppVersion}
AppPublisher=Owen Junwei Wen
AppPublisherURL=https://github.com/Owenbigmilk/TrayDrop
AppUpdatesURL=https://github.com/Owenbigmilk/TrayDrop/releases/latest
DefaultDirName={localappdata}\Programs\TrayDrop
DefaultGroupName=TrayDrop
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
MinVersion=10.0.17763
#if AppArch == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#elif AppArch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x86compatible
#endif
OutputDir={#OutputPath}
OutputBaseFilename=TrayDrop-{#AppVersion}-windows-{#AppArch}-setup
SetupIconFile=..\Assets\FileTray.ico
UninstallDisplayIcon={app}\TrayDrop.exe
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=yes
CloseApplicationsFilter=TrayDrop.exe
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "{#PayloadPath}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\TrayDrop"; Filename: "{app}\TrayDrop.exe"

[Run]
Filename: "{app}\TrayDrop.exe"; Description: "{cm:LaunchProgram,TrayDrop}"; Flags: nowait postinstall skipifsilent
