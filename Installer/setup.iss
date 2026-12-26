; <app>-Setup.exe (Inno Setup 6). Built by .github/workflows/build.yml:
;   ISCC.exe /DAppName=<name> /DAppVer=<version> Installer\setup.iss
; Always into Program Files: Start with Windows starts the app with administrator rights, so only administrators may change its files.
#ifndef AppName
  #error Give the name: /DAppName=
#endif
#ifndef AppVer
  #error Give the version: /DAppVer=
#endif

[Setup]
AppId={#AppName}
AppName={#AppName}
AppVersion={#AppVer}
AppPublisher=RileyRean
UninstallDisplayIcon={app}\{#AppName}.exe
DefaultDirName={commonpf64}\{#AppName}
DisableDirPage=yes
UsePreviousAppDir=no
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
AppMutex={#AppName}.One
SetupIconFile=..\Assets\app.ico
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
OutputDir=..
OutputBaseFilename={#AppName}-Setup

[InstallDelete]
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\*.json"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppName}.exe"

[Run]
Filename: "{app}\{#AppName}.exe"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent runascurrentuser

; Settings and log in %ProgramData% stay for a later installation; the logon task goes.
[UninstallRun]
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""{#AppName}"" /F"; Flags: runhidden; RunOnceId: "Task"
