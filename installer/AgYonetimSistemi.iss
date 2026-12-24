; Ağ Yönetim Sistemi - Inno Setup kurulum betiği
; Derlemek için: installer\build-setup.ps1 (önce uygulamayı yayımlar, sonra setup.exe üretir)

#define AppName "Ağ Yönetim Sistemi"
#define AppVersion "1.1.0"
#define AppExe "AgYonetim.exe"
#define PublishDir "..\publish\win-x64"

[Setup]
AppId={{6B0E3C55-7A51-4C1B-9E1F-2D7A3C9B8A41}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Nurullah Günay
DefaultDirName={autopf}\AgYonetimSistemi
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; Yönetici yetkisi gerekmez; kullanıcı isterse tüm kullanıcılar için kurabilir.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=Output
OutputBaseFilename=AgYonetimSistemi_Setup_{#AppVersion}
SetupIconFile=..\src\AgYonetim.UI\app.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\src\AgYonetim.UI\appsettings.example.json"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[Code]
// Uygulama veritabanı olarak SQL Server LocalDB kullanır. Kurulu değilse kullanıcı uyarılır.
function LocalDbInstalled: Boolean;
var
  Names: TArrayOfString;
begin
  Result := RegGetSubkeyNames(HKLM64, 'SOFTWARE\Microsoft\Microsoft SQL Server Local DB\Installed Versions', Names)
            and (GetArrayLength(Names) > 0);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and (not LocalDbInstalled) and (not WizardSilent) then
    MsgBox('SQL Server Express LocalDB bu bilgisayarda bulunamadı.' + #13#10 +
           'Uygulamanın çalışması için LocalDB gereklidir. Microsoft''un sitesinden ' +
           '"SQL Server Express LocalDB" (SqlLocalDB.msi) kurulumunu yapın.', mbInformation, MB_OK);
end;
