; DesktopUPsetting 完整安装包脚本（Inno Setup 6）
#ifndef MyAppVersion
  #define MyAppVersion "1.1.0"
#endif
#define MyAppName "DesktopUPsetting"
#define MyAppPublisher "ManYi (LuLu)"
#define MyAppURL "https://github.com/Womanyi/DesktopUPsetting"
#define MyAppExeName "DesktopUPsetting.exe"

[Setup]
AppId={{7E4B2F3A-2C9D-4B7E-9F51-3A6C8D2E1B01}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=DesktopUPsetting 星启 · 开机自启动管家 安装程序
VersionInfoCopyright=Copyright (C) 2026 ManYi (LuLu). GPL-3.0
DefaultDirName={autopf}\DesktopUPsetting
DefaultGroupName=DesktopUPsetting
DisableProgramGroupPage=yes
AllowNoIcons=yes
OutputDir=..\dist
OutputBaseFilename=DesktopUPsetting-Setup-{#MyAppVersion}
SetupIconFile=..\assets\icon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName} {#MyAppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no
LicenseFile=..\LICENSE
InfoBeforeFile=..\docs\user-agreement.md

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务："; Flags: unchecked

[Files]
Source: "..\build\stage\DesktopUPsetting.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\stage\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\stage\CHANGELOG.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\stage\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\stage\docs\*"; DestDir: "{app}\docs"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Comment: "星启 · 开机自启动管家"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Comment: "星启 · 开机自启动管家"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "立即运行 DesktopUPsetting"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; 卸载前把「任务管理器隐藏」的项还原回原启动位置并删除临时登录任务
Filename: "{app}\{#MyAppExeName}"; Parameters: "--uninstall-restore"; Flags: runhidden waituntilterminated; RunOnceId: "RestoreStealthStartupItems"

[UninstallDelete]
Type: filesandordirs; Name: "{commonappdata}\DesktopUPsetting"
Type: filesandordirs; Name: "{localappdata}\DesktopUPsetting"
