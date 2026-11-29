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
UninstallDisplayName={#AppName}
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

[Registry]
; "Open at login" is set by the app itself; uninstalling removes it.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "{#AppName}"; Flags: uninsdeletevalue dontcreatekey

[UninstallRun]
; The app keeps running in the notification area: stop it, so its files can be removed.
Filename: "{sys}\taskkill.exe"; Parameters: "/IM {#ExeName}.exe /F"; Flags: runhidden; RunOnceId: "StopApp"

[CustomMessages]
en.RemoveData=Also remove your settings, the Home Assistant sign-in and the downloaded sounds?
nl.RemoveData=Ook je instellingen, de aanmelding bij Home Assistant en de gedownloade geluiden verwijderen?
de.RemoveData=Auch deine Einstellungen, die Home-Assistant-Anmeldung und die heruntergeladenen Klänge entfernen?
fr.RemoveData=Supprimer aussi tes réglages, la connexion à Home Assistant et les sons téléchargés ?
es.RemoveData=¿Eliminar también tus ajustes, el inicio de sesión de Home Assistant y los sonidos descargados?
tr.RemoveData=Ayarların, Home Assistant oturumu ve indirilen sesler de kaldırılsın mı?
ja.RemoveData=設定、Home Assistant のサインイン、ダウンロードしたサウンドも削除しますか?
ar.RemoveData=هل تريد أيضًا إزالة إعداداتك وتسجيل الدخول إلى Home Assistant والأصوات التي تم تنزيلها؟

[Code]
// After uninstalling, ask whether the user's own data goes too; the default keeps it, and a silent uninstall
// (such as from a script) never removes it.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and not UninstallSilent then
    if MsgBox(CustomMessage('RemoveData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
    begin
      DelTree(ExpandConstant('{userappdata}\{#AppName}'), True, True, True);
      DelTree(ExpandConstant('{localappdata}\{#AppName}'), True, True, True);
    end;
end;
