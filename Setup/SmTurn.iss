; =====================================================================
;  SmTurn kurulum betiği  (Inno Setup 6.3 veya üstü)
;  Önce build.bat ile ..\publish klasörü oluşturulmalı.
; =====================================================================

#define MyAppName      "SmTurn"
#define MyAppExe       "SmTurn.exe"
#define MyAppPublisher "SmTurn"
#define MyAppURL       "https://github.com/selimodabasi/SmTurn"
#define PublishDir     "..\publish"
#define MyAppVersion   GetVersionNumbersString(PublishDir + "\" + MyAppExe)

[Setup]
; AppId kurulumun kimliğidir. BİR KEZ üret ve bir daha DEĞİŞTİRME
; (Inno Setup: Tools > Generate GUID). Değişirse güncelleme yerine ikinci kurulum olur.
AppId={{67CF4B04-EF52-4676-81B0-8832A74DE6CE}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
VersionInfoVersion={#MyAppVersion}

DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin

ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0

OutputDir=Output
OutputBaseFilename=SmTurn-Setup-{#MyAppVersion}
SetupIconFile=..\Images\smturn.ico
UninstallDisplayIcon={app}\{#MyAppExe}
UninstallDisplayName={#MyAppName}

Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

; Program açıksa kurulum/kaldırma sırasında kapatmayı teklif et
CloseApplications=yes
RestartApplications=no

; .smt dosya ilişkilendirmesi değiştiği için Gezgin'i bilgilendir
ChangesAssociations=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "desktopicon"; Description: "Masaüstüne kısayol oluştur"; GroupDescription: "Ek simgeler:"
Name: "assoc"; Description: ".smt proje dosyalarını SmTurn ile aç"; GroupDescription: "Dosya ilişkilendirme:"

[Files]
; publish klasörünün tamamı (exe, ikon, Defaults\...)
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"
Name: "{group}\{#MyAppName} Ayar Klasörü"; Filename: "{win}\explorer.exe"; Parameters: """{userappdata}\SmTurn"""

Name: "{group}\{#MyAppName} Kaldır"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; Tasks: desktopicon

[Registry]
; .smt -> SmTurn.Project
Root: HKA; Subkey: "Software\Classes\.smt"; ValueType: string; ValueName: ""; ValueData: "SmTurn.Project"; Flags: uninsdeletevalue; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\.smt\OpenWithProgids"; ValueType: string; ValueName: "SmTurn.Project"; ValueData: ""; Flags: uninsdeletevalue; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\SmTurn.Project"; ValueType: string; ValueName: ""; ValueData: "SmTurn Projesi"; Flags: uninsdeletekey; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\SmTurn.Project\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\smturn-doc.ico"; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\SmTurn.Project\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExe}"" ""%1"""; Tasks: assoc

[Run]
; runasoriginaluser: ilk açılış kurulumu yapan kullanıcının hesabıyla olsun,
; böylece Defaults doğru kullanıcının %AppData%\SmTurn klasörüne kopyalanır.
Filename: "{app}\{#MyAppExe}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent runasoriginaluser
Filename: "{app}\SmTurn.exe"; Flags: nowait; Check: WizardSilent

[UninstallDelete]
; Program klasöründe sonradan oluşmuş artıklar
Type: filesandordirs; Name: "{app}"

[Code]
// Kaldırma sonunda kullanıcı verilerini (ayarlar, takım kütüphanesi, postlar) silmeyi sor.
// Varsayılan cevap "Hayır": yeniden kurulumda veriler korunur.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep <> usPostUninstall then Exit;

  DataDir := ExpandConstant('{userappdata}\SmTurn');
  if not DirExists(DataDir) then Exit;
  if UninstallSilent then Exit;

  if MsgBox('SmTurn kullanıcı verileri de silinsin mi?' + #13#10 + #13#10 +
            'Makine ayarları, takım kütüphanesi ve post dosyaları:' + #13#10 +
            DataDir + #13#10 + #13#10 +
            'Programı tekrar kuracaksanız "Hayır" seçin.',
            mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
  begin
    DelTree(DataDir, True, True, True);
  end;
end;