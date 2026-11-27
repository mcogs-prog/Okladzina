[Setup]
AppName=OKŁADZINA
AppVersion=3.0.0
AppPublisher=OGŚ
DefaultDirName={autopf}\OKLADZINA
DefaultGroupName=OKŁADZINA
OutputDir=Installer
OutputBaseFilename=OKLADZINA_3.0.0_Setup
SetupIconFile=okladzina.ico
UninstallDisplayIcon={app}\Okladzina.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"

[Tasks]
Name: "desktopicon"; Description: "Utwórz ikonę na pulpicie"; GroupDescription: "Dodatkowe ikony:"

[Files]
Source: "bin\Release\net8.0-windows\win-x64\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\OKŁADZINA 3.0.0"; Filename: "{app}\Okladzina.exe"
Name: "{autodesktop}\OKŁADZINA 3.0.0"; Filename: "{app}\Okladzina.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Okladzina.exe"; Description: "Uruchom OKŁADZINA 3.0.0"; Flags: nowait postinstall skipifsilent
