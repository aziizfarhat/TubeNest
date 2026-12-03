; Optional Inno Setup installer for the Windows x64 portable build.
;
; This is a SECOND distribution method. The portable ZIP produced by scripts/publish.ps1
; remains the primary one and does not need Inno Setup.
;
; Build it with scripts/build-installer.ps1, which reads the version from
; Directory.Build.props and passes it as /DMyAppVersion. Do not hardcode the version here.

#ifndef MyAppVersion
  #error MyAppVersion is required. Build with scripts/build-installer.ps1.
#endif

#ifndef SourceDir
  #define SourceDir "..\..\artifacts\publish\win-x64"
#endif

#ifndef OutputDir
  #define OutputDir "..\..\artifacts\installer"
#endif

[Setup]
AppId={{7C6D2E75-0A55-4D5A-9A5E-0F5E2E6C9A11}
AppName=TubeNest
AppVersion={#MyAppVersion}
AppVerName=TubeNest {#MyAppVersion}
AppPublisher=TubeNest
AppPublisherURL=https://github.com/aziizfarhat/TubeNest
AppSupportURL=https://github.com/aziizfarhat/TubeNest/issues
AppUpdatesURL=https://github.com/aziizfarhat/TubeNest/releases
DefaultDirName={autopf}\TubeNest
DefaultGroupName=TubeNest
DisableProgramGroupPage=yes
OutputDir={#OutputDir}
OutputBaseFilename=TubeNest-{#MyAppVersion}-win-x64-setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\TubeNest.exe
SetupIconFile=..\..\src\TubeNest\Assets\logo.ico
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\TubeNest"; Filename: "{app}\TubeNest.exe"
Name: "{autodesktop}\TubeNest"; Filename: "{app}\TubeNest.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\TubeNest.exe"; Description: "{cm:LaunchProgram,TubeNest}"; Flags: nowait postinstall skipifsilent

; User data lives in %APPDATA%\TubeNest and is deliberately not removed by the uninstaller.
; The README and the About window tell the user where it is.
