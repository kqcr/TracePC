#ifndef Arch
#define Arch "x64"
#endif
#ifndef SourceDir
#define SourceDir "..\dist\win-x64"
#endif
[Setup]
AppId={{669C3905-A89A-4524-A94C-EFE2F59CB450}
AppName=TracePC
AppVersion=0.1.0
DefaultDirName={localappdata}\Programs\TracePC
DefaultGroupName=TracePC
PrivilegesRequired=lowest
UninstallDisplayIcon={app}\TracePC.App.exe
OutputDir=..\dist
OutputBaseFilename=TracePC-{#Arch}-setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\TracePC"; Filename: "{app}\TracePC.App.exe"
Name: "{autoprograms}\TracePC"; Filename: "{app}\TracePC.App.exe"

[Run]
Filename: "{app}\TracePC.App.exe"; Description: "Launch TracePC"; Flags: nowait postinstall skipifsilent
