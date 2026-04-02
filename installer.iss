[Setup]
AppId={{F2A8A08B-3B10-4D95-9D5F-E5DA5A8D13CE}
AppName=File Encryptor Dashboard
AppVersion=1.0.0
AppVerName=File Encryptor Dashboard 1.0.0
AppPublisher=Your Company
AppPublisherURL=https://example.com
AppSupportURL=https://example.com/support
AppUpdatesURL=https://example.com/downloads
LicenseFile=LICENSE.txt
UninstallDisplayIcon={app}\file-encryptor.exe
DefaultDirName={autopf}\File Encryptor Dashboard
DefaultGroupName=File Encryptor Dashboard
DisableProgramGroupPage=yes
OutputDir=installer-dist
OutputBaseFilename=FileEncryptorSetup
Compression=lzma
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
CloseApplications=yes
DisableDirPage=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "dist\file-encryptor.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\File Encryptor Dashboard"; Filename: "{app}\file-encryptor.exe"
Name: "{autodesktop}\File Encryptor Dashboard"; Filename: "{app}\file-encryptor.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop icon"; GroupDescription: "Additional icons:"

[Run]
Filename: "{app}\file-encryptor.exe"; Description: "Launch File Encryptor Dashboard"; Flags: nowait postinstall skipifsilent
