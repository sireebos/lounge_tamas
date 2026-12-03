; Inno Setup 6 Installer Script for Tamas Lounge
[Setup]
AppId={{C18858A9-6235-4B82-9BF2-DE750CD8C380}
AppName=Tamas Lounge POS
AppVersion=2.3.3
AppVerName=Tamas Lounge POS 2.3.3
AppPublisher=imax Digital Fusion
AppPublisherURL=https://tamaspalacespot.com
AppSupportURL=https://tamaspalacespot.com
AppUpdatesURL=https://tamaspalacespot.com
AppCopyright=Copyright (C) 2026 imax Digital Fusion
VersionInfoVersion=2.3.3.0
VersionInfoCompany=imax Digital Fusion
VersionInfoDescription=Tamas Lounge POS Setup Wizard
VersionInfoTextVersion=2.3.3
VersionInfoCopyright=Copyright (C) 2026 imax Digital Fusion
VersionInfoProductName=Tamas Lounge POS
VersionInfoProductVersion=2.3.3
UninstallDisplayName=Tamas Lounge POS
UninstallDisplayIcon={app}\TamasLounge.exe
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=force
DefaultDirName={autopf}\TamasLounge
DefaultGroupName=Tamas Lounge
AllowNoIcons=yes
OutputDir=dist
OutputBaseFilename=TamasLounge_Setup_v2.3.3
SetupIconFile=app.ico
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Main executable and dependencies
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

; Complete Default Brand Assets & Product Catalog Images (all 56+ product images, catalog_items.json, hero, and logo)
Source: "Resources\*"; DestDir: "{app}\Resources"; Flags: ignoreversion recursesubdirs createallsubdirs

; Publisher certificate & trust helper for local/LAN installations
Source: "certs\imaxDigitalFusion_CodeSigning.cer"; DestDir: "{app}\certs"; Flags: ignoreversion
Source: "scripts\Install-TrustedCertificate.ps1"; DestDir: "{app}\certs"; Flags: ignoreversion

; Default Seed Database & Desktop Icon
Source: "default_restaurant.db"; DestDir: "{app}"; Flags: ignoreversion
Source: "app.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Tamas Lounge"; Filename: "{app}\TamasLounge.exe"; IconFilename: "{app}\app.ico"
Name: "{autodesktop}\Tamas Lounge"; Filename: "{app}\TamasLounge.exe"; IconFilename: "{app}\app.ico"; Tasks: desktopicon

[Run]
Filename: "{sys}\certutil.exe"; Parameters: "-addstore -f ""Root"" ""{app}\certs\imaxDigitalFusion_CodeSigning.cer"""; Flags: runhidden waituntilterminated; StatusMsg: "Registering publisher certificate..."
Filename: "{sys}\certutil.exe"; Parameters: "-addstore -f ""TrustedPublisher"" ""{app}\certs\imaxDigitalFusion_CodeSigning.cer"""; Flags: runhidden waituntilterminated; StatusMsg: "Registering trusted publisher..."
Filename: "{app}\TamasLounge.exe"; Description: "{cm:LaunchProgram,Tamas Lounge POS}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
function InitializeSetup(): Boolean;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM TamasLounge.exe /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM RestaurantManager.exe /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := True;
end;
