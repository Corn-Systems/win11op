; ─────────────────────────────────────────────────────────────────────────
; Win11Optimizer.iss — Corn Systems installer script (Inno Setup 7.x)
;
; Builds a proper Setup.exe alongside the existing portable single-file exe.
; Requires Inno Setup 7: https://jrsoftware.org/isinfo.php
;
; USAGE: run build-release.cmd in the repo root. It publishes the portable exe to
; publish\ (the .csproj already sets single-file / self-contained / win-x64), signs it when
; a certificate is configured, and then compiles this script. By hand, from this folder:
;   1. dotnet publish Win11Optimizer.csproj -c Release -o publish
;   2. ISCC.exe Win11Optimizer.iss
;   Output: installer_output\Win11Optimizer-Setup.exe
;
; SIGNING: build-release.cmd passes /DSIGN plus /Ssigntool=<signtool command> when a code-signing
; certificate is set up (see docs\SIGNING.md). Then Setup.exe and the uninstaller it writes are
; signed too. Without /DSIGN the script builds unsigned, exactly as before.
; ─────────────────────────────────────────────────────────────────────────

#define MyAppName "Win11 Optimizer"
#define MyAppPublisher "Corn Systems"
#define MyAppURL "https://github.com/Corn-Systems/win11op"
#define MyAppExeName "Win11Optimizer.exe"

; Version comes from the published exe (i.e. <Version> in Win11Optimizer.csproj), so the
; installer can't drift from the app — this used to be a second hard-coded copy to bump.
#define VerMajor
#define VerMinor
#define VerRev
#define VerBuild
#define VerFull GetVersionComponents("publish\" + MyAppExeName, VerMajor, VerMinor, VerRev, VerBuild)
#define MyAppVersion Str(VerMajor) + "." + Str(VerMinor) + "." + Str(VerRev)

[Setup]
; Fixed GUID — do not change between releases, it's how Windows tracks upgrades/uninstalls
AppId={{6EED7A04-CF3B-459F-A98E-4C2BF563C3AC}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\Corn Systems\Win11 Optimizer
DefaultGroupName=Corn Systems
DisableProgramGroupPage=yes
OutputDir=installer_output
OutputBaseFilename=Win11Optimizer-Setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; The Setup.exe itself needs admin to write to Program Files / register the uninstaller.
; The app's own App.manifest separately requests admin on every launch.
PrivilegesRequired=admin
; The app's single-instance mutex: Setup asks you to close a running copy instead of replacing it mid-run
AppMutex=Global\CornSystems.Win11Optimizer.SingleInstance
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\{#MyAppExeName}
#ifdef SIGN
SignTool=signtool
SignedUninstaller=yes
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "publish\Win11Optimizer.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
; runascurrentuser: postinstall normally starts the app un-elevated, and Windows refuses that for an
; exe whose manifest requires admin (CreateProcess error 740)
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent runascurrentuser

[Code]
// Uninstalling leaves the user's tweaks alone (they're Windows settings, and undoing them on
// uninstall would be surprising). It used to delete Data\ unconditionally, which threw away
// tweaks_backup.json — the only record of the original values — so a reinstalled copy could
// no longer undo anything. Now the user decides, and keeping it is the default. A silent
// uninstall (/SILENT, /VERYSILENT) always keeps it.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep <> usPostUninstall then Exit;
  DataDir := ExpandConstant('{app}\Data');
  if not DirExists(DataDir) then Exit;
  if UninstallSilent then Exit;
  if MsgBox('Keep Win11 Optimizer''s Undo backups and run history?' + #13#10#13#10 +
            'They hold the original value of every setting the app changed, so a copy you install later can still undo your tweaks. ' +
            'Your Windows settings are not changed either way.' + #13#10#13#10 +
            'Yes = keep them (recommended)    No = delete them',
            mbConfirmation, MB_YESNO or MB_DEFBUTTON1) = IDNO then
  begin
    DelTree(DataDir, True, True, True);
    RemoveDir(ExpandConstant('{app}'));
  end;
end;
