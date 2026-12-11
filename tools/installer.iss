; The Windows installer of Beeline, made with Inno Setup 6 by publish.ps1 from a build of win-x64 or win-arm64:
;
;   ISCC.exe /DAppVersion=0.4.9 /DArch=x64 /DSourceDir=publish\win-x64 /DOutputDir=publish\release tools\installer.iss
;
; It installs the program and the files next to it (lang, the user manual, the licenses) for the user who runs it, or, when asked
; for, for all users (in Program Files, where the program folder cannot be written to: the data then goes to
; "Beeline/data" in the user's application data). A start menu entry, a desktop icon if wanted, and an uninstaller.
; Also, if wanted (both are ticked): the program folder on the PATH (of the user, or of all users), so "Beeline notes.md"
; works in a terminal, and Beeline in "Open with" for text and Markdown files, without taking them over (the program
; Windows opens them with stays as it is). The uninstaller takes both away again
; The data folder that Beeline makes next to the program is left when Beeline is uninstalled: it holds the settings
; and lists of the user

#ifndef AppVersion
  #error Give the version: /DAppVersion=0.4.9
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
; (the PATH and "Open with" are told to Windows at once: a terminal opened after it, and Explorer, have them)
ChangesEnvironment=yes
ChangesAssociations=yes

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
; (English in all languages of the installer, as the names of the program and the files)
Name: "addtopath"; Description: "Add Beeline to the PATH (Beeline notes.md in a terminal)"; GroupDescription: "Beeline:"
Name: "openwith"; Description: "Add Beeline to ""Open with"" for text and Markdown files"; GroupDescription: "Beeline:"

[Registry]
; "Open with": Beeline as a program for files (Applications\Beeline.exe: also the key Windows makes when Beeline.exe of
; a zip is chosen in "Choose an app on your PC", so uninstalling takes that away too), and a kind of file of Beeline's own (Beeline.Text)
; offered for .md, .markdown and .txt. HKA: the user's part of the registry, or that of all users. Windows still opens the
; files with the program chosen for them, until Beeline is chosen there
Root: HKA; Subkey: "Software\Classes\Applications\Beeline.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Beeline"; Flags: uninsdeletekey; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\Beeline.exe\DefaultIcon"; ValueType: string; ValueData: "{app}\Beeline.exe,0"; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\Beeline.exe\shell\open\command"; ValueType: string; ValueData: """{app}\Beeline.exe"" ""%1"""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\Beeline.exe\SupportedTypes"; ValueType: string; ValueName: ".md"; ValueData: ""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\Beeline.exe\SupportedTypes"; ValueType: string; ValueName: ".markdown"; ValueData: ""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\Beeline.exe\SupportedTypes"; ValueType: string; ValueName: ".txt"; ValueData: ""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Beeline.Text"; ValueType: string; ValueData: "Text file (Beeline)"; Flags: uninsdeletekey; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Beeline.Text\DefaultIcon"; ValueType: string; ValueData: "{app}\Beeline.exe,0"; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Beeline.Text\shell\open\command"; ValueType: string; ValueData: """{app}\Beeline.exe"" ""%1"""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\.md\OpenWithProgids"; ValueType: string; ValueName: "Beeline.Text"; ValueData: ""; Flags: uninsdeletevalue; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\.markdown\OpenWithProgids"; ValueType: string; ValueName: "Beeline.Text"; ValueData: ""; Flags: uninsdeletevalue; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\.txt\OpenWithProgids"; ValueType: string; ValueName: "Beeline.Text"; ValueData: ""; Flags: uninsdeletevalue; Tasks: openwith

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

[Code]
// The PATH Beeline's folder is added to: the user's, or that of all users (installed for all users)
function PathKey(var Root: Integer): String;
begin
  if IsAdminInstallMode then
  begin
    Root := HKEY_LOCAL_MACHINE;
    Result := 'SYSTEM\CurrentControlSet\Control\Session Manager\Environment';
  end
  else
  begin
    Root := HKEY_CURRENT_USER;
    Result := 'Environment';
  end;
end;

// A part of the PATH is the folder: letter case alike, with or without a "\" at the end, and in quotes or not
function IsFolder(Part, Folder: String): Boolean;
begin
  Part := Trim(Part);
  if (Length(Part) >= 2) and (Part[1] = '"') and (Part[Length(Part)] = '"') then Part := Copy(Part, 2, Length(Part) - 2);
  Result := (Part <> '') and (CompareText(RemoveBackslashUnlessRoot(Part), RemoveBackslashUnlessRoot(Folder)) = 0);
end;

// The PATH has the folder as one of its parts
function HasFolder(Path, Folder: String): Boolean;
var
  I, Start: Integer;
begin
  Result := False;
  Start := 1;
  for I := 1 to Length(Path) + 1 do
  begin
    if (I > Length(Path)) or (Path[I] = ';') then
    begin
      if IsFolder(Copy(Path, Start, I - Start), Folder) then
      begin
        Result := True;
        exit;
      end;
      Start := I + 1;
    end;
  end;
end;

// The PATH without a folder in it (as a whole part, see IsFolder)
function WithoutFolder(Path, Folder: String): String;
var
  Part, Kept: String;
  I, Start: Integer;
begin
  Kept := '';
  Start := 1;
  for I := 1 to Length(Path) + 1 do
  begin
    if (I > Length(Path)) or (Path[I] = ';') then
    begin
      Part := Trim(Copy(Path, Start, I - Start));
      Start := I + 1;
      if (Part <> '') and not IsFolder(Part, Folder) then
      begin
        if Kept <> '' then Kept := Kept + ';';
        Kept := Kept + Part;
      end;
    end;
  end;
  Result := Kept;
end;

// A folder taken out of the PATH, when it is there; the PATH is written only then (the rest of it as it is)
procedure RemoveFolder(Folder: String);
var
  Root: Integer;
  Key, Path: String;
begin
  Key := PathKey(Root);
  if RegQueryStringValue(Root, Key, 'Path', Path) and HasFolder(Path, Folder) then
    RegWriteExpandStringValue(Root, Key, 'Path', WithoutFolder(Path, Folder));
end;

// The folder of the program put at the end of the PATH, when it is not there (an installation again does not add it
// twice); the folder of an installation before, in another place, taken out
procedure AddToPath(Before: String);
var
  Root: Integer;
  Key, Path, Folder: String;
begin
  Folder := ExpandConstant('{app}');
  if (Before <> '') and (CompareText(RemoveBackslashUnlessRoot(Before), RemoveBackslashUnlessRoot(Folder)) <> 0) then
    RemoveFolder(Before);
  Key := PathKey(Root);
  if not RegQueryStringValue(Root, Key, 'Path', Path) then Path := '';
  if HasFolder(Path, Folder) then exit;
  if (Path <> '') and (Path[Length(Path)] <> ';') then Path := Path + ';';
  RegWriteExpandStringValue(Root, Key, 'Path', Path + Folder);
end;

// The folder Beeline was installed in before (empty: none), read before this installation writes its own
var
  Before: String;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Root: Integer;
begin
  if CurStep = ssInstall then
  begin
    if IsAdminInstallMode then Root := HKEY_LOCAL_MACHINE else Root := HKEY_CURRENT_USER;
    if not RegQueryStringValue(Root, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6F1C2B7E-4A0D-4E9B-9C3A-B2E15D7A0C41}_is1',
      'Inno Setup: App Path', Before) then Before := '';
  end;
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('addtopath') then AddToPath(Before);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then RemoveFolder(ExpandConstant('{app}'));
end;
