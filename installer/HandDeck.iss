; Instalator HandDeck (Inno Setup 6). Budowanie: powershell -File scripts\build-installer.ps1
; Instalacja w Program Files (plik EXE nie jest zapisywalny dla zwykłego użytkownika), skrót w menu Start,
; autostart włącza się w Ustawieniach aplikacji (wpis per użytkownik – instalator działa jako administrator, więc go nie zapisuje).
#define AppName "HandDeck"
#ifndef AppVersion
  #define AppVersion "0.8.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\publish"
#endif

[Setup]
AppId={{A8C2E914-7B3D-4F61-9E05-2C8A1D6B4F70}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=HandDeck Open Source
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputDir=..\dist\windows
OutputBaseFilename=HandDeck-Setup-{#AppVersion}
SetupIconFile=..\windows\src\HandDeck.App\Assets\handdeck.ico
UninstallDisplayIcon={app}\HandDeck.exe
Compression=lzma2/ultra
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
PrivilegesRequired=admin
CloseApplications=yes
RestartApplications=no
WizardStyle=modern

[Languages]
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "autostart"; Description: "Uruchamiaj HandDeck po zalogowaniu (w zasobniku)"; GroupDescription: "Opcje:"; Flags: unchecked
Name: "desktopicon"; Description: "Utwórz skrót na pulpicie"; GroupDescription: "Opcje:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\HandDeck.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\HandDeck.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\HandDeck.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\HandDeck.exe"; Description: "Uruchom HandDeck"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; reguły zapory utworzone przez aplikację (jeśli istnieją)
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""HandDeck"""; Flags: runhidden; RunOnceId: "DelFirewallRule"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""HandDeck USB"""; Flags: runhidden; RunOnceId: "DelFirewallRuleUsb"

[UninstallDelete]
; dane użytkownika (%LOCALAPPDATA%\HandDeck: sparowane urządzenia, makra, logi) NIE są usuwane automatycznie
Type: filesandordirs; Name: "{app}"