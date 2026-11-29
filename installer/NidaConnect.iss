; Installer for one architecture. Every name and number comes from config.json, through the release workflow
; (.github/workflows/release.yml) or scripts/build-vm.sh:
;   ISCC /DAppName=... /DAppId=... /DExeName=... /DVersion=... /DArch=x64|arm64 /DSource=<publish dir> NidaConnect.iss
; Installs for the current user only, so no administrator rights are needed; WinSparkle runs it for updates.

#ifndef AppName
  #error AppName is missing: build through the release workflow or scripts/build-vm.sh
#endif

[Setup]
AppId={#AppId}
AppName={#AppName}
AppVersion={#Version}
AppPublisher={#AppName}
AppPublisherURL=https://github.com/{#Repository}
VersionInfoVersion={#Version}
DefaultDirName={localappdata}\Programs\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed={#Arch == "arm64" ? "arm64" : "x64compatible"}
ArchitecturesInstallIn64BitMode={#Arch == "arm64" ? "arm64" : "x64compatible"}
MinVersion=10.0.22000
OutputBaseFilename={#ExeName}-{#Version}-setup-{#Arch}
OutputDir={#OutputDir}
SetupIconFile={#IconFile}
UninstallDisplayIcon={app}\{#ExeName}.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "nl"; MessagesFile: "compiler:Languages\Dutch.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "ar"; MessagesFile: "compiler:Languages\Arabic.isl"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\{#AppName}"; Filename: "{app}\{#ExeName}.exe"

[Run]
Filename: "{app}\{#ExeName}.exe"; Flags: nowait postinstall skipifsilent
