[Setup]
SetupArchitecture=x64
ArchitecturesInstallIn64BitMode=x64compatible
DisableWelcomePage=no
AppId=H-mobileEdite
AppName=H-mobileEdite
AppVersion=1.1.0
AppPublisher=Eng. Hayder Fuad
AppPublisherURL=https://github.com/asydalwr
AppSupportURL=mailto:asydalwr@gmail.com
AppCopyright=© Eng. Hayder Fuad - +967776797221 - asydalwr@gmail.com - https://github.com/asydalwr
DefaultDirName={localappdata}\Programs\H-mobileEdite
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
OutputDir=output
OutputBaseFilename=setup
Compression=zip
LicenseFile=..\LICENSE
UninstallDisplayIcon={app}\H-mobileEdite.exe
[Files]
Source: "publish\H-mobileEdite.exe"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{autoprograms}\H-mobileEdite"; Filename: "{app}\H-mobileEdite.exe"
[Messages]
WelcomeLabel2=H-mobileEdite 1.1.0%n%n© Eng. Hayder Fuad%n+967776797221%nasydalwr@gmail.com%nhttps://github.com/asydalwr
