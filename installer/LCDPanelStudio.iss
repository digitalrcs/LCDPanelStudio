#ifndef AppVersion
  #define AppVersion "0.4.0"
#endif
[Setup]
AppId={{AE43EA8E-C99B-4C25-B107-1529599DC18E}
AppName=LCD Panel Studio
AppMutex=DigitalRCS.LCDPanelStudio
AppVersion={#AppVersion}
AppPublisher=DigitalRCS.com
AppPublisherURL=https://digitalrcs.com
DefaultDirName={localappdata}\Programs\DigitalRCS\LCD Panel Studio
DefaultGroupName=DigitalRCS
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
WizardStyle=modern
SetupIconFile=..\src\Panel.Desktop\Assets\DigitalRCS.ico
UninstallDisplayIcon={app}\LCDPanelStudio.exe
OutputDir=..\artifacts
OutputBaseFilename=LCDPanelStudio-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
DisableProgramGroupPage=yes

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
Source: "..\artifacts\LCDPanelStudio-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\DigitalRCS\LCD Panel Studio"; Filename: "{app}\LCDPanelStudio.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\LCD Panel Studio"; Filename: "{app}\LCDPanelStudio.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\LCDPanelStudio.exe"; Description: "Open LCD Panel Studio"; Flags: nowait postinstall skipifsilent; Check: not IsAppUpdate

Filename: "{app}\LCDPanelStudio.exe"; Parameters: "--resume-update"; Flags: nowait; Check: IsAppUpdate

[Code]
function IsAppUpdate: Boolean;
begin
  Result := ExpandConstant('{param:RESTARTAPP|0}') = '1';
end;
