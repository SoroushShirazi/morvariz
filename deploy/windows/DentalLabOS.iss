; Morvariz per-user installer (Inno Setup 6.7.3+).
; The application remains a per-user local web app: no Windows service, no admin.
; Upgrade is in-place; appsettings*.json and %LOCALAPPDATA%\DentalLabOS\data are preserved.

#ifndef MyAppVersion
  #define MyAppVersion "1.1.17"
#endif
#ifndef MyAppVersionQuad
  #define MyAppVersionQuad "1.1.17.0"
#endif
#ifndef StageDir
  #define StageDir "..\stage"
#endif
#ifndef InstallerDir
  #define InstallerDir "."
#endif
#ifndef ReleaseDir
  #define ReleaseDir "..\..\release"
#endif
#ifndef OutputDir
  #define OutputDir "..\..\artifacts\releases\1.1.17"
#endif

#ifdef TESTINSTALL
  #define MyAppId "{{D9A6C2E1-2E0E-4A11-9E1F-6D2B7A8C9F01}"
  #define MyDefaultDir "{localappdata}\Programs\DentalLabOS-Test"
  #define MyOutputBase "Morvariz-Setup-TEST"
#else
  #define MyAppId "{{8F4D6B2A-7C31-4E8B-9A52-3D6E1C0B7A44}"
  #define MyDefaultDir "{localappdata}\Programs\DentalLabOS"
  #ifndef MyOutputBase
    #define MyOutputBase "Morvariz-Setup-" + MyAppVersion
  #endif
#endif

[Setup]
AppId={#MyAppId}
AppName=Morvariz
AppVersion={#MyAppVersion}
AppVerName=Morvariz {#MyAppVersion}
AppPublisher=Sazmanyar
AppPublisherURL=https://morvariz.ir
AppSupportURL=https://morvariz.ir
AppUpdatesURL=https://morvariz.ir
DefaultDirName={#MyDefaultDir}
DefaultGroupName=Morvariz
DisableProgramGroupPage=yes
DisableDirPage=auto
UsePreviousAppDir=yes
UsePreviousGroup=yes
UsePreviousTasks=yes
DirExistsWarning=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename={#MyOutputBase}
SetupIconFile={#InstallerDir}\assets\dentallab.ico
UninstallDisplayIcon={app}\dentallab.ico
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes
CloseApplications=no
RestartApplications=no
AllowNoIcons=yes
VersionInfoVersion={#MyAppVersionQuad}
VersionInfoCompany=Sazmanyar
VersionInfoDescription=Morvariz per-user installer
VersionInfoProductName=Morvariz
VersionInfoProductVersion={#MyAppVersion}

[Files]
Source: "{#StageDir}\app\*"; DestDir: "{app}\app"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "appsettings*.json"
Source: "{#StageDir}\app\appsettings.json"; DestDir: "{app}\app"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "{#StageDir}\frontend\*"; DestDir: "{app}\frontend"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#InstallerDir}\Start-DentalLab.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#InstallerDir}\Start-DentalLab.cmd"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#InstallerDir}\assets\dentallab.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#InstallerDir}\assets\splash.html"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#InstallerDir}\tools\Stop-DentalLab.ps1"; DestDir: "{app}\tools"; Flags: ignoreversion
Source: "{#InstallerDir}\tools\Initialize-DentalLab.ps1"; DestDir: "{app}\tools"; Flags: ignoreversion
Source: "{#InstallerDir}\tools\Start-LocalAi.ps1"; DestDir: "{app}\tools"; Flags: ignoreversion
Source: "{#StageDir}\version-manifest.json"; DestDir: "{app}\app"; Flags: ignoreversion
Source: "{#ReleaseDir}\RELEASE-NOTES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\ROLLBACK-GUIDE.md"; DestDir: "{app}"; Flags: ignoreversion
; Used only by PrepareToInstall (ExtractTemporaryFile); not installed.
Source: "{#InstallerDir}\tools\Stop-DentalLab.ps1"; Flags: dontcopy

[Icons]
Name: "{group}\Morvariz"; Filename: "powershell.exe"; Parameters: "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File ""{app}\Start-DentalLab.ps1"""; WorkingDir: "{app}"; IconFilename: "{app}\dentallab.ico"
Name: "{group}\Stop Morvariz"; Filename: "powershell.exe"; Parameters: "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File ""{app}\tools\Stop-DentalLab.ps1"" -InstallDir ""{app}"""; WorkingDir: "{app}"; IconFilename: "{app}\dentallab.ico"
Name: "{autodesktop}\Morvariz"; Filename: "powershell.exe"; Parameters: "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File ""{app}\Start-DentalLab.ps1"""; WorkingDir: "{app}"; IconFilename: "{app}\dentallab.ico"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: checkedonce

[InstallDelete]
Type: files; Name: "{group}\DentalLab OS.lnk"
Type: files; Name: "{autodesktop}\DentalLab OS.lnk"

[Run]
#ifndef TESTINSTALL
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\tools\Initialize-DentalLab.ps1"" -InstallDir ""{app}"" -Mode PostInstall -Version ""{#MyAppVersion}"""; Flags: runhidden waituntilterminated; StatusMsg: "Applying migrations and starting Morvariz..."
Filename: "powershell.exe"; Parameters: "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File ""{app}\Start-DentalLab.ps1"""; Flags: runhidden nowait postinstall skipifsilent; Description: "Launch Morvariz"
#endif

[UninstallRun]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\tools\Stop-DentalLab.ps1"" -InstallDir ""{app}"""; Flags: runhidden waituntilterminated; RunOnceId: "StopDentalLab"

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
  ScriptPath: String;
  Params: String;
begin
  ScriptPath := ExpandConstant('{tmp}\Stop-DentalLab.ps1');
  ExtractTemporaryFile('Stop-DentalLab.ps1');
  Params := '-NoProfile -ExecutionPolicy Bypass -File "' + ScriptPath + '" -InstallDir "' + ExpandConstant('{app}') + '"';
  Exec('powershell.exe', Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := '';
end;
