; Inno Setup 6 Installer Script for Tamas Lounge
[Setup]
AppId={{C18858A9-6235-4B82-9BF2-DE750CD8C380}
AppName=Tamas Lounge
AppVersion=2.3.2
AppPublisher=imax Digital Fusion - 2348033697365
AppPublisherURL=https://tamaspalacespot.com
DefaultDirName={autopf}\TamasLounge
DefaultGroupName=Tamas Lounge
AllowNoIcons=yes
OutputDir=dist
OutputBaseFilename=TamasLounge_Setup_v2.3.2
SetupIconFile=app.ico
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Main executable and dependencies
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

; Complete Default Brand Assets & Product Catalog Images (all 56+ product images, catalog_items.json, hero, and logo)
Source: "Resources\*"; DestDir: "{app}\Resources"; Flags: ignoreversion recursesubdirs createallsubdirs

; Default Seed Database & Desktop Icon
Source: "default_restaurant.db"; DestDir: "{app}"; Flags: ignoreversion
Source: "app.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Tamas Lounge"; Filename: "{app}\TamasLounge.exe"; IconFilename: "{app}\app.ico"
Name: "{autodesktop}\Tamas Lounge"; Filename: "{app}\TamasLounge.exe"; IconFilename: "{app}\app.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\TamasLounge.exe"; Description: "{cm:LaunchProgram,Tamas Lounge}"; Flags: nowait postinstall skipifsilent
