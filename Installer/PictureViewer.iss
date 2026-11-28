#define AppName "Picture Viewer"
#define AppVersion "1.0.0"
#define AppExeName "PictureViewer.exe"
#define PublishDir "..\bin\Release\net10.0-windows10.0.26100.0\win-x64\publish"

[Setup]
AppId={{93432C05-BB9B-4F3E-BA09-B2BF6788A82A}}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Picture Viewer
DefaultDirName={localappdata}\Programs\Picture Viewer
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=Output
OutputBaseFilename=PictureViewer-v{#AppVersion}-Setup-win-x64
SetupIconFile=..\Assets\AppIcon.ico
Compression=lzma2
SolidCompression=yes
UninstallDisplayIcon={app}\{#AppExeName}

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{commondesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"

[Tasks]
Name: "desktopicon"; Description: "Desktop-Verknüpfung erstellen"; GroupDescription: "Zusätzliche Symbole:"

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{#AppName} jetzt starten"; Flags: nowait postinstall skipifsilent
