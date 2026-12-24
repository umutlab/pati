; Pati kurulum betiği. build.ps1 tarafından çağrılır; sürüm /DAppVersion ile gelir.
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{B7E0B6B4-6C0E-4B63-9C55-2F1B7C1B7A51}
AppName=Pati
AppVersion={#AppVersion}
AppVerName=Pati {#AppVersion}
AppPublisher=Pati
DefaultDirName={autopf}\Pati
DisableProgramGroupPage=yes
DisableDirPage=auto
; Yönetici izni istemez, yalnızca bu kullanıcıya kurulur.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
SetupIconFile=..\src\Pati.App\Assets\pati.ico
UninstallDisplayIcon={app}\Pati.exe
UninstallDisplayName=Pati
LicenseFile=..\LICENSE
OutputDir=..\artifacts\installer
OutputBaseFilename=Pati-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
tr.Autostart=Bilgisayar açılınca Pati de gelsin
en.Autostart=Start Pati when I sign in
tr.DesktopIcon=Masaüstüne kısayol ekle
en.DesktopIcon=Create a desktop shortcut
tr.RunNow=Pati'yi şimdi çağır
en.RunNow=Launch Pati now
tr.RemoveData=Pati'nin ayarları ve varsa kayıtlı API anahtarı da silinsin mi?
en.RemoveData=Also delete Pati's settings and any saved API key?
tr.StillRunning=Pati kapatılamadı. Saat yanındaki simgesinden Çıkış'ı seçip yeniden dene.
en.StillRunning=Pati could not be closed. Choose Exit from its tray icon and try again.

[Tasks]
; Güncellemede sorulmaz: kullanıcının uygulama içindeki tercihi korunur.
Name: "autostart"; Description: "{cm:Autostart}"; Check: IsFirstInstall
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; Flags: unchecked

[Files]
Source: "..\artifacts\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Pati"; Filename: "{app}\Pati.exe"
Name: "{autodesktop}\Pati"; Filename: "{app}\Pati.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Pati"; ValueData: """{app}\Pati.exe"" --autostart"; Tasks: autostart; Check: IsFirstInstall
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Pati"; Flags: deletevalue; Tasks: not autostart; Check: IsFirstInstall
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Pati"; Flags: dontcreatekey uninsdeletevalue

[Run]
Filename: "{app}\Pati.exe"; Description: "{cm:RunNow}"; Flags: nowait postinstall skipifsilent

[Code]
var
  FirstInstall: Boolean;

function InitializeSetup(): Boolean;
begin
  FirstInstall := not RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{B7E0B6B4-6C0E-4B63-9C55-2F1B7C1B7A51}_is1');
  Result := True;
end;

function IsFirstInstall(): Boolean;
begin
  Result := FirstInstall;
end;

{ Çalışan Pati'ye düzgünce kapanmasını söyler; kapanınca 0 döner. }
function QuitRunningPati(): Boolean;
var
  Code: Integer;
begin
  Result := True;
  if FileExists(ExpandConstant('{app}\Pati.exe')) then
    Result := Exec(ExpandConstant('{app}\Pati.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not QuitRunningPati() then
    Result := CustomMessage('StillRunning');
end;

function InitializeUninstall(): Boolean;
begin
  Result := QuitRunningPati();
  if not Result then
    SuppressibleMsgBox(CustomMessage('StillRunning'), mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    if DirExists(ExpandConstant('{userappdata}\Pati')) then
      if SuppressibleMsgBox(CustomMessage('RemoveData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
        DelTree(ExpandConstant('{userappdata}\Pati'), True, True, True);
end;
