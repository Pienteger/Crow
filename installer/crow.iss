#ifndef AppVersion
#define AppVersion "1.1.0"
#endif
#ifndef Runtime
#define Runtime "win-x64"
#endif
#ifndef SourceDir
#define SourceDir "..\artifacts\publish\win-x64"
#endif
#ifndef OutputDir
#define OutputDir "..\artifacts\installer"
#endif
#ifndef IconFile
#define IconFile "crow.ico"
#endif
#ifndef InstallerDir
#define InstallerDir "."
#endif

#define AppName "crow"
#define AppPublisher "Pienteger"
#define AppExeName "Crow.exe"

[Setup]
AppId={{6333164F-FF4D-41C3-A997-A3AA4AA9B5F4}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Pienteger\crow
DefaultGroupName=Pienteger\crow
DisableDirPage=no
DisableProgramGroupPage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=crowSetup-{#AppVersion}-{#Runtime}
SetupIconFile={#IconFile}
UninstallDisplayIcon={app}\crow.ico
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts and pins:"
Name: "startmenuicon"; Description: "Create a Start Menu shortcut"; GroupDescription: "Shortcuts and pins:"; Flags: checkedonce
Name: "pintostart"; Description: "Pin to Start (best effort)"; GroupDescription: "Shortcuts and pins:"; Flags: unchecked
Name: "pintotaskbar"; Description: "Pin to taskbar (best effort)"; GroupDescription: "Shortcuts and pins:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#IconFile}"; DestDir: "{app}"; DestName: "crow.ico"; Flags: ignoreversion
Source: "{#InstallerDir}\PinShortcut.ps1"; Flags: dontcopy

[Icons]
Name: "{autodesktop}\crow"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\crow.ico"; Tasks: desktopicon
Name: "{userprograms}\Pienteger\crow"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\crow.ico"; Tasks: startmenuicon or pintostart or pintotaskbar
Name: "{app}\crow"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\crow.ico"


[Code]
procedure TryPinShortcut(ShortcutPath: String; PinKind: String);
var
  ResultCode: Integer;
  PowerShellPath: String;
  Args: String;
begin
  ExtractTemporaryFile('PinShortcut.ps1');
  PowerShellPath := ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe');
  Args := '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{tmp}\PinShortcut.ps1') + '" -ShortcutPath "' + ShortcutPath + '" -PinKind "' + PinKind + '"';
  Exec(PowerShellPath, Args, '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  StartMenuShortcut: String;
begin
  if CurStep = ssPostInstall then
  begin
    StartMenuShortcut := ExpandConstant('{userprograms}\Pienteger\crow.lnk');

    if WizardIsTaskSelected('pintostart') then
      TryPinShortcut(StartMenuShortcut, 'Start');

    if WizardIsTaskSelected('pintotaskbar') then
      TryPinShortcut(StartMenuShortcut, 'Taskbar');
  end;
end;