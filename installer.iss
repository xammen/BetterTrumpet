; Architecture selection. Pass /DArch=x86|x64|arm64 to ISCC to build a specific
; architecture. Defaults to x86, which compiles to the same setup as before.
#ifndef Arch
  #define Arch "x86"
#endif

#if Arch == "x86"
  #define BuildDir "Build\Release"
  #define ArchAllowed "x86compatible"
  #define ArchSuffix ""
#elif Arch == "x64"
  #define BuildDir "Build\Release-x64"
  #define ArchAllowed "x64compatible"
  #define ArchIn64BitMode "x64compatible"
  #define ArchSuffix "-x64"
#elif Arch == "arm64"
  #define BuildDir "Build\Release-arm64"
  #define ArchAllowed "arm64"
  #define ArchIn64BitMode "arm64"
  #define ArchSuffix "-arm64"
#else
  #error Unknown Arch value. Use x86, x64, or arm64.
#endif

[Setup]
; One AppId for all three architectures, the value Inno derived from AppName before it was
; set explicitly, so existing installs keep their uninstall entry (BetterTrumpet_is1).
; x64 and arm64 both install in 64-bit mode and upgrade each other in place. Between x86
; (32-bit mode) and them there is no in-place upgrade: Inno keeps 32-bit and 64-bit uninstall
; logs apart, and all-users uninstall keys live in different registry views. PrepareToInstall
; refuses that case (OtherModeInstallExists) instead of leaving two uninstallers behind.
AppId=BetterTrumpet
AppName=BetterTrumpet
AppVersion=3.6.0
AppVerName=BetterTrumpet 3.6.0
AppPublisher=xammen
AppPublisherURL=https://bettertrumpet.hiii.boo
AppSupportURL=https://github.com/xammen/BetterTrumpet/issues
AppUpdatesURL=https://github.com/xammen/BetterTrumpet/releases
DefaultDirName={autopf}\BetterTrumpet
DefaultGroupName=BetterTrumpet
UninstallDisplayIcon={app}\BetterTrumpet.exe
OutputDir=dist
OutputBaseFilename=BetterTrumpet-3.6.0-setup{#ArchSuffix}
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesAllowed={#ArchAllowed}
; Without this, {autopf} resolves through {commonpf32}, so a native x64/arm64 build would install
; into "Program Files (x86)" with its registry writes redirected into Wow6432Node.
; x86 omits the directive entirely: blank is both its default and the value it wants.
#ifdef ArchIn64BitMode
ArchitecturesInstallIn64BitMode={#ArchIn64BitMode}
#endif
SetupIconFile=EarTrumpet\Assets\BetterTrumpet.ico
WizardStyle=modern
WizardSizePercent=110,110
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
LicenseFile=LICENSE
VersionInfoVersion=3.6.0.0
VersionInfoCompany=BetterTrumpet
VersionInfoDescription=BetterTrumpet - Windows Volume Control
VersionInfoProductName=BetterTrumpet
VersionInfoProductVersion=3.6.0
MinVersion=10.0.17134

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "startup"; Description: "{cm:StartupTask}"; GroupDescription: "{cm:OptionsGroup}"
Name: "addtopath"; Description: "{cm:AddToPathTask}"; GroupDescription: "{cm:OptionsGroup}"; Flags: checkedonce

[CustomMessages]
english.StartupTask=Launch BetterTrumpet at Windows startup
french.StartupTask=Lancer BetterTrumpet au demarrage de Windows
english.AddToPathTask=Add the "bt" command-line tool to PATH (control volume, devices and presets from any terminal, e.g. "bt help" - see docs/CLI.md on GitHub)
french.AddToPathTask=Ajouter l'outil en ligne de commande "bt" au PATH (controler volume, peripheriques et presets depuis n'importe quel terminal, ex. "bt help" - voir docs/CLI.md sur GitHub)
english.AddToPathAlreadyTask=Already added to PATH by a previous install ("bt" command-line tool) - uncheck to remove it
french.AddToPathAlreadyTask=Deja ajoute au PATH par une installation precedente (outil "bt" en ligne de commande) - decochez pour le retirer
english.OptionsGroup=Options:
french.OptionsGroup=Options :
english.LaunchAfterInstall=Launch BetterTrumpet
french.LaunchAfterInstall=Lancer BetterTrumpet
english.PrivacyTitle=Privacy
french.PrivacyTitle=Confidentialite
english.PrivacySubtitle=What BetterTrumpet sends over the internet, and how to turn it off.
french.PrivacySubtitle=Ce que BetterTrumpet envoie sur Internet, et comment le desactiver.
english.PrivacySummary=Anonymous usage ping: each time BetterTrumpet starts, it sends a random install ID, the app version, the Windows version, the time and the event name "app_start" to bettertrumpet.com (hosted on Cloudflare). It only counts active installs and says nothing about you, your devices or your apps.%n%nUpdate checks: every 6 hours BetterTrumpet asks GitHub for the latest release. An update downloads from GitHub only when you click Install.%n%nNothing else is sent. You can change both choices later in Settings.
french.PrivacySummary=Ping d'utilisation anonyme : a chaque demarrage, BetterTrumpet envoie un identifiant d'installation aleatoire, la version de l'app, la version de Windows, l'heure et le nom d'evenement "app_start" a bettertrumpet.com (heberge chez Cloudflare). Il sert seulement a compter les installations actives et ne dit rien de vous, de vos peripheriques ou de vos applications.%n%nMises a jour : toutes les 6 heures, BetterTrumpet demande a GitHub la derniere version. Une mise a jour n'est telechargee depuis GitHub que si vous cliquez sur Installer.%n%nRien d'autre n'est envoye. Vous pourrez changer ces deux choix dans les Parametres.
english.PrivacyPolicyLink=Read the full privacy policy
french.PrivacyPolicyLink=Lire la politique de confidentialite complete
english.PrivacySendPing=Send the anonymous usage ping
french.PrivacySendPing=Envoyer le ping d'utilisation anonyme
english.PrivacyAutoCheckUpdates=Check for updates automatically
french.PrivacyAutoCheckUpdates=Verifier automatiquement les mises a jour
#ifdef ArchIn64BitMode
english.CrossArchInstalled=BetterTrumpet is already installed as the 32-bit (x86) build, which this 64-bit setup cannot upgrade in place.%n%nTo keep updating it, use the x86 setup (BetterTrumpet-version-setup.exe). To switch to the 64-bit build, uninstall BetterTrumpet first (this resets its settings), then run this setup again.
french.CrossArchInstalled=BetterTrumpet est deja installe en version 32 bits (x86), que cette installation 64 bits ne peut pas mettre a jour.%n%nPour continuer a le mettre a jour, utilisez l'installation x86 (BetterTrumpet-version-setup.exe). Pour passer a la version 64 bits, desinstallez d'abord BetterTrumpet (ses parametres seront reinitialises), puis relancez cette installation.
#else
english.CrossArchInstalled=BetterTrumpet is already installed for all users as a 64-bit build, which this 32-bit (x86) setup cannot upgrade.%n%nTo update it, use the 64-bit setup (BetterTrumpet-version-setup-x64.exe or -arm64.exe). To switch to the x86 build, uninstall BetterTrumpet first, then run this setup again.
french.CrossArchInstalled=BetterTrumpet est deja installe pour tous les utilisateurs en version 64 bits, que cette installation 32 bits (x86) ne peut pas mettre a jour.%n%nPour le mettre a jour, utilisez l'installation 64 bits (BetterTrumpet-version-setup-x64.exe ou -arm64.exe). Pour passer a la version x86, desinstallez d'abord BetterTrumpet, puis relancez cette installation.
#endif

[Files]
Source: "{#BuildDir}\BetterTrumpet.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDir}\*.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDir}\*.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "bt.cmd"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDir}\af-ZA\*"; DestDir: "{app}\af-ZA"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\ar-SA\*"; DestDir: "{app}\ar-SA"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\bs-latn-ba\*"; DestDir: "{app}\bs-latn-ba"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\ca-ES\*"; DestDir: "{app}\ca-ES"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\cs-CZ\*"; DestDir: "{app}\cs-CZ"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\da-DK\*"; DestDir: "{app}\da-DK"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\de-DE\*"; DestDir: "{app}\de-DE"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\el-GR\*"; DestDir: "{app}\el-GR"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\es-ES\*"; DestDir: "{app}\es-ES"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\fi-FI\*"; DestDir: "{app}\fi-FI"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\fr-FR\*"; DestDir: "{app}\fr-FR"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\he-IL\*"; DestDir: "{app}\he-IL"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\hr-HR\*"; DestDir: "{app}\hr-HR"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\hu-HU\*"; DestDir: "{app}\hu-HU"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\it-IT\*"; DestDir: "{app}\it-IT"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\ja-JP\*"; DestDir: "{app}\ja-JP"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\ko-KR\*"; DestDir: "{app}\ko-KR"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\nl-NL\*"; DestDir: "{app}\nl-NL"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\no-NO\*"; DestDir: "{app}\no-NO"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\pl-PL\*"; DestDir: "{app}\pl-PL"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\pt-BR\*"; DestDir: "{app}\pt-BR"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\pt-PT\*"; DestDir: "{app}\pt-PT"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\ro-RO\*"; DestDir: "{app}\ro-RO"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\ru-RU\*"; DestDir: "{app}\ru-RU"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\sl-SI\*"; DestDir: "{app}\sl-SI"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\sv-SE\*"; DestDir: "{app}\sv-SE"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\ta-IN\*"; DestDir: "{app}\ta-IN"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\th-TH\*"; DestDir: "{app}\th-TH"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\tr-TR\*"; DestDir: "{app}\tr-TR"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\uk-UA\*"; DestDir: "{app}\uk-UA"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\vi-VN\*"; DestDir: "{app}\vi-VN"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\zh-CN\*"; DestDir: "{app}\zh-CN"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\zh-TW\*"; DestDir: "{app}\zh-TW"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\SettingsWeb\*"; DestDir: "{app}\SettingsWeb"; Flags: ignoreversion recursesubdirs
Source: "{#BuildDir}\runtimes\*"; DestDir: "{app}\runtimes"; Flags: ignoreversion recursesubdirs

[InstallDelete]
; Left by 3.5.2 and earlier: the removed What's new page.
Type: filesandordirs; Name: "{app}\AnnouncementsWeb"

[Icons]
Name: "{group}\BetterTrumpet"; Filename: "{app}\BetterTrumpet.exe"
Name: "{group}\Uninstall BetterTrumpet"; Filename: "{uninstallexe}"
Name: "{autodesktop}\BetterTrumpet"; Filename: "{app}\BetterTrumpet.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "BetterTrumpet"; ValueData: """{app}\BetterTrumpet.exe"""; Flags: uninsdeletevalue; Tasks: startup
; Add install dir to user PATH so "bt" and "bettertrumpet" work from any terminal
Root: HKCU; Subkey: "Environment"; ValueType: expandsz; ValueName: "Path"; ValueData: "{olddata};{app}"; Check: NeedsAddPath(ExpandConstant('{app}')); Tasks: addtopath

[Run]
; After normal install: checkbox "Launch BetterTrumpet" (skipped in silent mode)
Filename: "{app}\BetterTrumpet.exe"; Description: "{cm:LaunchAfterInstall}"; Flags: nowait postinstall skipifsilent
; After silent/verysilent install: always relaunch (no checkbox)
Filename: "{app}\BetterTrumpet.exe"; Flags: nowait postinstall skipifnotsilent

[UninstallRun]
Filename: "taskkill"; Parameters: "/F /IM BetterTrumpet.exe"; Flags: runhidden; RunOnceId: "KillApp"

[Code]
const
  SettingsKey = 'Software\EarTrumpet';
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\BetterTrumpet_is1';
  PrivacyPolicyUrl = 'https://github.com/xammen/BetterTrumpet/blob/master/PRIVACY.md';
  // Same list as AppSettings.IsTelemetryEnabledByDefault: the ping starts off in these regions.
  PingOffRegions = ',AT,BE,BG,HR,CY,CZ,DK,EE,FI,FR,DE,GR,HU,IE,IT,LV,LT,LU,MT,NL,PL,PT,RO,SK,SI,ES,SE,GB,GF,GP,MQ,ME,YT,RE,MF,GI,AX,PM,GL,BL,SX,AW,CW,WF,PF,NC,TF,AI,BM,IO,VG,KY,FK,MS,PN,SH,GS,TC,AD,LI,MC,SM,VA,JE,GG,';
  GEOCLASS_NATION = 16;
  GEO_ISO2 = 4;

function GetUserGeoID(GeoClass: LongInt): LongInt;
  external 'GetUserGeoID@kernel32.dll stdcall';
function GetGeoInfo(Location: LongInt; GeoType: LongInt; Data: String; DataLength: Integer; LangId: Word): Integer;
  external 'GetGeoInfoW@kernel32.dll stdcall';

// Two-letter code of the Windows "Country or region" setting, which the app reads through
// Windows.Globalization.GeographicRegion. Empty when Windows has no region set.
function UserRegionCode: String;
var
  Buffer: String;
  CharCount: Integer;
begin
  Buffer := StringOfChar(#0, 16);
  CharCount := GetGeoInfo(GetUserGeoID(GEOCLASS_NATION), GEO_ISO2, Buffer, 16, 0);
  if CharCount > 1 then
    Result := Uppercase(Copy(Buffer, 1, CharCount - 1))
  else
    Result := '';
end;

function PingOnByDefaultIn(Region: String): Boolean;
begin
  Result := Pos(',' + Region + ',', PingOffRegions) = 0;
end;

// The values RegistrySettingsBag reads: bool settings are REG_SZ holding XmlSerializer output.
function SerializedBool(Value: Boolean): String;
begin
  if Value then
    Result := '<?xml version="1.0" encoding="utf-16"?><boolean>true</boolean>'
  else
    Result := '<?xml version="1.0" encoding="utf-16"?><boolean>false</boolean>';
end;

#ifdef ArchIn64BitMode
// PE machine type of an exe (0x014C for x86), or 0 when it cannot be read.
function ExeMachine(Path: String): Integer;
var
  Stream: TFileStream;
  Buf: AnsiString;
  PeOffset: Integer;
begin
  Result := 0;
  if not FileExists(Path) then
    exit;
  try
    Stream := TFileStream.Create(Path, fmOpenRead or fmShareDenyNone);
    try
      SetLength(Buf, 4);
      Stream.Seek($3C, soFromBeginning);
      Stream.ReadBuffer(Buf, 4);
      PeOffset := Ord(Buf[1]) or (Ord(Buf[2]) shl 8) or (Ord(Buf[3]) shl 16);
      Stream.Seek(PeOffset + 4, soFromBeginning);
      SetLength(Buf, 2);
      Stream.ReadBuffer(Buf, 2);
      Result := Ord(Buf[1]) or (Ord(Buf[2]) shl 8);
    finally
      Stream.Free;
    end;
  except
    Result := 0;
  end;
end;
#endif

// True when BetterTrumpet is installed in the other install mode (32-bit x86 vs 64-bit x64/arm64).
// Inno keeps 32-bit and 64-bit uninstall logs apart, so installing over it would leave a second
// uninstall entry (all-users: the uninstall keys sit in different registry views) or, per user,
// an orphaned uninstaller and files the new uninstaller does not know about.
function OtherModeInstallExists: Boolean;
begin
  Result := False;
  if not IsWin64 then
    exit;
  if Is64BitInstallMode then
    Result := RegKeyExists(HKLM32, UninstallKey)
  else
    Result := RegKeyExists(HKLM64, UninstallKey);
#ifdef ArchIn64BitMode
  // Per-user installs share one HKCU uninstall key across modes: look at the installed exe.
  Result := Result or (ExeMachine(ExpandConstant('{app}\BetterTrumpet.exe')) = $014C);
#endif
end;

var
  PrivacyPage: TWizardPage;
  SendUsagePingCheck: TNewCheckBox;
  AutoCheckUpdatesCheck: TNewCheckBox;
  ShowPrivacyPage: Boolean;
  PrivacyPageShown: Boolean;

procedure PrivacyPolicyLinkClick(Sender: TObject; const Link: string; LinkType: TSysLinkType);
var
  ErrorCode: Integer;
begin
  ShellExecAsOriginalUser('open', Link, '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
end;

procedure InitializeWizard;
var
  Summary: TNewStaticText;
  PolicyLink: TNewLinkLabel;
begin
  // Fresh installs only: an upgrade or an existing choice keeps what the app already uses.
  // /PRIVACY=1 shows the page anyway, to test it on a machine that already has BetterTrumpet.
  ShowPrivacyPage :=
    (ExpandConstant('{param:PRIVACY|0}') = '1') or
    (not RegValueExists(HKEY_CURRENT_USER, SettingsKey, 'IsTelemetryEnabled') and
     not RegValueExists(HKEY_CURRENT_USER, SettingsKey, 'AutoCheckForUpdates') and
     not RegKeyExists(HKEY_CURRENT_USER, UninstallKey) and
     not RegKeyExists(HKEY_LOCAL_MACHINE, UninstallKey));

  PrivacyPage := CreateCustomPage(wpSelectTasks, CustomMessage('PrivacyTitle'), CustomMessage('PrivacySubtitle'));

  Summary := TNewStaticText.Create(PrivacyPage);
  Summary.AutoSize := False;
  Summary.WordWrap := True;
  Summary.Width := PrivacyPage.SurfaceWidth;
  Summary.Caption := CustomMessage('PrivacySummary');
  Summary.Parent := PrivacyPage.Surface;
  Summary.AdjustHeight;

  PolicyLink := TNewLinkLabel.Create(PrivacyPage);
  PolicyLink.Top := Summary.Top + Summary.Height + ScaleY(8);
  PolicyLink.Caption := '<a href="' + PrivacyPolicyUrl + '">' + CustomMessage('PrivacyPolicyLink') + '</a>';
  PolicyLink.UseVisualStyle := True;
  PolicyLink.OnLinkClick := @PrivacyPolicyLinkClick;
  PolicyLink.Parent := PrivacyPage.Surface;

  SendUsagePingCheck := TNewCheckBox.Create(PrivacyPage);
  SendUsagePingCheck.Top := PolicyLink.Top + PolicyLink.Height + ScaleY(12);
  SendUsagePingCheck.Width := PrivacyPage.SurfaceWidth;
  SendUsagePingCheck.Caption := CustomMessage('PrivacySendPing');
  SendUsagePingCheck.Checked := PingOnByDefaultIn(UserRegionCode);
  SendUsagePingCheck.Parent := PrivacyPage.Surface;

  AutoCheckUpdatesCheck := TNewCheckBox.Create(PrivacyPage);
  AutoCheckUpdatesCheck.Top := SendUsagePingCheck.Top + SendUsagePingCheck.Height + ScaleY(4);
  AutoCheckUpdatesCheck.Width := PrivacyPage.SurfaceWidth;
  AutoCheckUpdatesCheck.Caption := CustomMessage('PrivacyAutoCheckUpdates');
  AutoCheckUpdatesCheck.Checked := True;
  AutoCheckUpdatesCheck.Parent := PrivacyPage.Surface;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = PrivacyPage.ID) and not ShowPrivacyPage;
end;

// Kill running instance before install
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  if OtherModeInstallExists then
  begin
    Result := CustomMessage('CrossArchInstalled');
    exit;
  end;
  Exec('taskkill', '/F /IM BetterTrumpet.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := '';
end;

// Check if a directory is already in the user PATH
function NeedsAddPath(Param: string): boolean;
var
  OrigPath: string;
begin
  if not RegQueryStringValue(HKEY_CURRENT_USER, 'Environment', 'Path', OrigPath) then
  begin
    Result := True;
    exit;
  end;
  // Look for the path with leading and trailing semicolons
  Result := Pos(';' + Uppercase(Param) + ';', ';' + Uppercase(OrigPath) + ';') = 0;
end;

// Remove a directory from the user PATH (keeps the REG_EXPAND_SZ type). Returns True if it was there.
function RemoveDirFromPath(Dir: string): Boolean;
var
  OrigPath: string;
  P: Integer;
begin
  Result := False;
  if not RegQueryStringValue(HKEY_CURRENT_USER, 'Environment', 'Path', OrigPath) then
    exit;
  // Wrap in semicolons so the first/last entries match like any other.
  OrigPath := ';' + OrigPath + ';';
  P := Pos(';' + Uppercase(Dir) + ';', Uppercase(OrigPath));
  if P = 0 then
    exit;
  Delete(OrigPath, P, Length(Dir) + 1);
  Delete(OrigPath, 1, 1);
  if (Length(OrigPath) > 0) and (OrigPath[Length(OrigPath)] = ';') then
    Delete(OrigPath, Length(OrigPath), 1);
  RegWriteExpandStringValue(HKEY_CURRENT_USER, 'Environment', 'Path', OrigPath);
  Result := True;
end;

var
  PathTaskInitialised: Boolean;
  PathWasAlreadyPresent: Boolean;

// "Add to PATH" task: when the folder is already in PATH, show it checked with an explanation
// instead of greying it out. Unchecking it removes the entry (see CurStepChanged).
procedure CurPageChanged(CurPageID: Integer);
var
  I: Integer;
  TaskCaption: string;
  ItemCaption: string;
begin
  if CurPageID = PrivacyPage.ID then
    PrivacyPageShown := True;

  if (CurPageID = wpSelectTasks) and not PathTaskInitialised then
  begin
    PathTaskInitialised := True;
    if not NeedsAddPath(ExpandConstant('{app}')) then
    begin
      TaskCaption := CustomMessage('AddToPathTask');
      I := 0;
      while True do
      begin
        try
          ItemCaption := WizardForm.TasksList.ItemCaption[I];
        except
          break;
        end;
        if Pos(TaskCaption, ItemCaption) > 0 then
        begin
          PathWasAlreadyPresent := True;
          WizardForm.TasksList.ItemCaption[I] := CustomMessage('AddToPathAlreadyTask');
          WizardForm.TasksList.CheckItem(I, coCheck);
          break;
        end;
        I := I + 1;
      end;
    end;
  end;
end;

// Only act on what the user saw: silent installs (winget, Chocolatey, auto-update) never
// show these pages, so they leave PATH and the privacy settings alone.
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then
    exit;

  if PathWasAlreadyPresent and not WizardIsTaskSelected('addtopath') then
    RemoveDirFromPath(ExpandConstant('{app}'));

  if PrivacyPageShown and not WizardSilent then
  begin
    RegWriteStringValue(HKEY_CURRENT_USER, SettingsKey, 'IsTelemetryEnabled', SerializedBool(SendUsagePingCheck.Checked));
    RegWriteStringValue(HKEY_CURRENT_USER, SettingsKey, 'AutoCheckForUpdates', SerializedBool(AutoCheckUpdatesCheck.Checked));
  end;
end;

// Remove from PATH + clean BetterTrumpet registry on uninstall
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    RemoveDirFromPath(ExpandConstant('{app}'));

    // Clean all BetterTrumpet settings (so reinstall triggers onboarding)
    RegDeleteKeyIncludingSubkeys(HKEY_CURRENT_USER, SettingsKey);
  end;
end;
