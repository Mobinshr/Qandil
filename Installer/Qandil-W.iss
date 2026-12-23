#ifndef AppVersion
  #define AppVersion "2.0.1"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\publish"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts\installer"
#endif
#ifndef IconFile
  #define IconFile "..\src\QandilW.WinUI\Assets\Qandil-W.ico"
#endif
#ifndef VCRedistFile
  #define VCRedistFile "..\artifacts\prerequisites\vc_redist.x64.exe"
#endif

#define AppName "Qandil"
#define AppExeName "Qandil.exe"

[Setup]
AppId={{B1E2E94A-4C5A-4F60-92C5-0E6D3E5CF4A1}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=mobin
AppPublisherURL=https://github.com/Mobinshr/Qandil
AppSupportURL=https://github.com/Mobinshr/Qandil/issues
DefaultDirName={localappdata}\Programs\Qandil-W
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64
OutputDir={#OutputDir}
OutputBaseFilename=Qandil-v{#AppVersion}-win-x64-Setup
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

; Remove files from the previous WPF build when upgrading to WinUI 3.
; User data is stored in %APPDATA% and is intentionally not touched.
[InstallDelete]
; Remove the previous visible product shortcuts during the W-to-Qandil name migration.
Type: files; Name: "{autoprograms}\Qandil-W.lnk"
Type: files; Name: "{autodesktop}\Qandil-W.lnk"
Type: filesandordirs; Name: "{app}\*"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#VCRedistFile}"; DestDir: "{tmp}"; DestName: "vc_redist.x64.exe"; Flags: deleteafterinstall

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{tmp}\vc_redist.x64.exe"; Parameters: "/install /quiet /norestart"; StatusMsg: "Installing Microsoft Visual C++ Runtime..."; Flags: shellexec waituntilterminated; Verb: runas; Check: NeedsVCRedist
Filename: "{app}\{#AppExeName}"; Description: "Launch Qandil"; Flags: postinstall nowait skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\*.tmp"

[Code]
function NeedsVCRedist(): Boolean;
var
  Installed: Cardinal;
begin
  Result := not (
    RegQueryDWordValue(
      HKLM64,
      'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64',
      'Installed',
      Installed
    ) and (Installed = 1)
  );
end;

function InitializeSetup(): Boolean;
begin
  Result := IsWin64;
  if not Result then
    MsgBox('Qandil requires 64-bit Windows.', mbError, MB_OK);
end;
