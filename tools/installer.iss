; The Windows installer of Beeline, made with Inno Setup 6 by publish.ps1 from a build of win-x64 or win-arm64:
;
;   ISCC.exe /DAppVersion=0.4.1 /DArch=x64 /DSourceDir=publish\win-x64 /DOutputDir=publish\release tools\installer.iss
;
; It installs the program and the files next to it (lang, the user manual, the licenses) for the user who runs it, or, when asked
; for, for all users (in Program Files, where the program folder cannot be written to: the data then goes to
; "Beeline/data" in the user's application data). A start menu entry, a desktop icon if wanted, and an uninstaller.
; The data folder that Beeline makes next to the program is left when Beeline is uninstalled: it holds the settings
; and lists of the user

#ifndef AppVersion
  #error Give the version: /DAppVersion=0.4.1
#endif
#ifndef Arch
  #error Give the architecture: /DArch=x64 or /DArch=arm64
#endif
#ifndef SourceDir
  #error Give the folder of the build: /DSourceDir=publish\win-x64
#endif
#ifndef OutputDir
  #define OutputDir "."
#endif

#if Arch == "x64"
  #define Architectures "x64compatible"
#elif Arch == "arm64"
  #define Architectures "arm64"
#else
  #error Arch is x64 or arm64
#endif

[Setup]
; (the same for every version and both architectures: a new version replaces the one installed)
AppId={{6F1C2B7E-4A0D-4E9B-9C3A-B2E15D7A0C41}
AppName=Beeline
AppVersion={#AppVersion}
AppVerName=Beeline {#AppVersion}
AppPublisher=Lars Brandt Stisen
AppPublisherURL=https://beeline-editor.com
AppSupportURL=https://github.com/artstisen/beeline-editor
AppUpdatesURL=https://github.com/artstisen/beeline-editor/releases
AppCopyright=Copyright (c) 2022-2026 Lars Brandt Stisen
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\Beeline
DefaultGroupName=Beeline
DisableProgramGroupPage=yes
; (for the user who runs it, without administrator rights; all users can be chosen in the first dialog)
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed={#Architectures}
ArchitecturesInstallIn64BitMode={#Architectures}
LicenseFile=..\LICENSE
SetupIconFile=..\Beeline\Beeline.ico
UninstallDisplayIcon={app}\Beeline.exe
UninstallDisplayName=Beeline
OutputDir={#OutputDir}
OutputBaseFilename=Beeline-{#AppVersion}-win-{#Arch}-setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=auto

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "da"; MessagesFile: "compiler:Languages\Danish.isl"
Name: "nb"; MessagesFile: "compiler:Languages\Norwegian.isl"
Name: "sv"; MessagesFile: "compiler:Languages\Swedish.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "nl"; MessagesFile: "compiler:Languages\Dutch.isl"
Name: "fi"; MessagesFile: "compiler:Languages\Finnish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; (the build as publish.ps1 made it: the program, the native libraries of the window, lang and the user manual; never
; a data folder)
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "data\*"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
; (started from the start menu or the desktop, Beeline starts in the Documents folder, unless the setting startdir
; names another)
Name: "{autoprograms}\Beeline"; Filename: "{app}\Beeline.exe"; WorkingDir: "{userdocs}"
Name: "{autodesktop}\Beeline"; Filename: "{app}\Beeline.exe"; WorkingDir: "{userdocs}"; Tasks: desktopicon

[Run]
Filename: "{app}\Beeline.exe"; WorkingDir: "{userdocs}"; Description: "{cm:LaunchProgram,Beeline}"; Flags: nowait postinstall skipifsilent
