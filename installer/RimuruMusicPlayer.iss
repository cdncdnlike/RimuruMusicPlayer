#ifndef AppVersion
  #error AppVersion must be supplied from RimuruMusicPlayer.csproj by build-installer.ps1.
#endif
#ifndef PublishDir
  #error PublishDir must be supplied by build-installer.ps1.
#endif

#define AppName "RimuruMusicPlayer"
#define AppExeName "RimuruMusicPlayer.exe"

[Setup]
AppId={{A93DE447-87C4-4B84-A7A6-FCEBD4C22791}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=cdncdnlike
DefaultDirName={localappdata}\Programs\RimuruMusicPlayer
DefaultGroupName=RimuruMusicPlayer
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputBaseFilename=RimuruMusicPlayer-Setup-{#AppVersion}-win-x64
SetupIconFile=..\RimuruMusicPlayer\Assets\AppIcon\Icon.ico
UninstallDisplayIcon={app}\{#AppExeName}
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes
VersionInfoVersion={#AppVersion}
VersionInfoProductName=RimuruMusicPlayer
VersionInfoProductVersion={#AppVersion}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\RimuruMusicPlayer"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\RimuruMusicPlayer"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Launch RimuruMusicPlayer"; Flags: postinstall nowait skipifsilent
