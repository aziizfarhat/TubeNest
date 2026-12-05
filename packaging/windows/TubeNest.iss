; Optional Inno Setup installer for the Windows x64 portable build.
;
; This is a SECOND distribution method. The portable ZIP produced by scripts/publish.ps1
; remains the primary one and does not need Inno Setup.
;
; Build it with scripts/build-installer.ps1, which reads the version from
; Directory.Build.props and passes it as /DMyAppVersion. Do not hardcode the version here.
;
; The installer is per-user by default (PrivilegesRequired=lowest) and offers an elevation
; dialog. It never deletes %APPDATA%\TubeNest; the user's library survives an uninstall.

#ifndef MyAppVersion
  #error MyAppVersion is required. Build with scripts/build-installer.ps1.
#endif

#ifndef SourceDir
  #define SourceDir "..\..\artifacts\publish\win-x64"
#endif

#ifndef OutputDir
  #define OutputDir "..\..\artifacts\releases"
#endif

#ifndef LicenseFile
  #define LicenseFile "..\..\LICENSE"
#endif

#define MyAppName "TubeNest"
#define MyAppPublisher "TubeNest"
#define MyAppUrl "https://github.com/aziizfarhat/TubeNest"
#define MyAppExeName "TubeNest.exe"
#define MyAppId "{{7C6D2E75-0A55-4D5A-9A5E-0F5E2E6C9A11}"

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppUrl}
AppSupportURL={#MyAppUrl}/issues
AppUpdatesURL={#MyAppUrl}/releases
AppCopyright=Copyright (c) 2026 aziizfarhat
DefaultDirName={autopf}\TubeNest
DefaultGroupName=TubeNest
DisableProgramGroupPage=yes
LicenseFile={#LicenseFile}
OutputDir={#OutputDir}
OutputBaseFilename=TubeNest-{#MyAppVersion}-win-x64-setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
CloseApplications=yes
CloseApplicationsFilter=TubeNest.exe
RestartApplications=no
UninstallDisplayName={#MyAppName} {#MyAppVersion}
UninstallDisplayIcon={app}\{#MyAppExeName}
SetupIconFile=..\..\src\TubeNest\Assets\logo.ico
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppName} installer
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "ar"; MessagesFile: "compiler:Languages\Arabic.isl"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "uk"; MessagesFile: "compiler:Languages\Ukrainian.isl"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\TubeNest"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\TubeNest"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,TubeNest}"; Flags: nowait postinstall skipifsilent

; User data lives in %APPDATA%\TubeNest and is deliberately not removed by the uninstaller.
; There is intentionally no [UninstallDelete] entry for it. The README and the About window
; tell the user where it is.
