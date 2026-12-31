; DesktopUPsetting 精简安装包脚本（Inno Setup 6）—— 仅主程序、开始菜单快捷方式与卸载器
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
AppVerName={#MyAppName} {#MyAppVersion} Lite
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=DesktopUPsetting 星启 · 开机自启动管家 精简安装程序
VersionInfoCopyright=Copyright (C) 2026 ManYi (LuLu). GPL-3.0
DefaultDirName={autopf}\DesktopUPsetting
DefaultGroupName=DesktopUPsetting
DisableProgramGroupPage=yes
AllowNoIcons=yes
OutputDir=..\dist
OutputBaseFilename=DesktopUPsetting-Setup-Lite-{#MyAppVersion}
SetupIconFile=..\assets\icon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName} {#MyAppVersion} Lite
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Files]
Source: "..\build\stage\DesktopUPsetting.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Comment: "星启 · 开机自启动管家"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "立即运行 DesktopUPsetting"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; 卸载前把「任务管理器隐藏」的项还原回原启动位置并删除临时登录任务
Filename: "{app}\{#MyAppExeName}"; Parameters: "--uninstall-restore"; Flags: runhidden waituntilterminated; RunOnceId: "RestoreStealthStartupItems"

[UninstallDelete]
Type: filesandordirs; Name: "{commonappdata}\DesktopUPsetting"
Type: filesandordirs; Name: "{localappdata}\DesktopUPsetting"
