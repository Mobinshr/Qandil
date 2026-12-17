#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\src\QandilW\bin\x64\Release"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts\installer"
#endif

#ifndef IconFile
  #define IconFile "..\src\QandilW\Assets\Qandil-W.ico"
#endif

#define AppName "Qandil-W"
#define AppExeName "Qandil-W.exe"

[Setup]
AppId={{B1E2E94A-4C5A-4F60-92C5-0E6D3E5CF4A1}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=mobin
AppPublisherURL=https://github.com/Mobinshr/Qandil-W
AppSupportURL=https://github.com/Mobinshr/Qandil-W/issues
DefaultDirName={localappdata}\Programs\Qandil-W
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64
OutputDir={#OutputDir}
OutputBaseFilename=Qandil-W-v{#AppVersion}-win-x64-Setup
SetupIconFile={#IconFile}
UninstallDisplayIcon={app}\{#AppExeName}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoCompany=mobin
VersionInfoDescription=Qandil Weather for Windows

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Launch Qandil-W"; Flags: postinstall nowait skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\*.tmp"

[Code]
function InitializeSetup(): Boolean;
begin
  Result := IsWin64;
  if not Result then
    MsgBox('Qandil-W requires 64-bit Windows.', mbError, MB_OK);
end;
