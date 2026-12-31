# DesktopUPsetting · 星启

> 开机自启动管家 —— 浏览 · 添加 · 编辑 · 隐藏 / 恢复 · 禁用 / 启用 · 删除 · 撤销

[![License: GPL-3.0](https://img.shields.io/badge/License-GPL--3.0-blueviolet.svg)](LICENSE)
![Platform](https://img.shields.io/badge/Windows-10%201809%20~%2011%2026H2-7ee4e8.svg)
![Runtime](https://img.shields.io/badge/.NET%20Framework-4.7.2%2B%20built--in-9b7cff.svg)
![Version](https://img.shields.io/badge/version-1.0.0-ffd27a.svg)

作者：**ManYi（LuLu）** · 邮箱：womanyi2023@outlook.com · 仓库：[github.com/Womanyi/DesktopUPsetting](https://github.com/Womanyi/DesktopUPsetting)

![DesktopUPsetting 主界面](docs/screenshots/main.png)

---

## 一、它能做什么

Windows 的自启动入口分散在注册表 Run、启动文件夹、任务计划程序、Windows 服务与 StartupApproved 标记里，任务管理器只能看到其中一部分。DesktopUPsetting 把这些入口汇总到一个界面：

| 能力 | 说明 |
|---|---|
| **查看** | 汇总 HKCU / HKLM Run、HKLM 32 位 Run（WOW6432Node）、当前用户与公共启动文件夹、登录 / 开机触发的计划任务、Win32 服务（可选显示），并读取 Windows 原生 StartupApproved 禁用状态，与任务管理器保持一致 |
| **隐藏 / 恢复** | 隐藏前先完整备份，再把启动项移出系统启动入口：系统不再加载它，任务管理器 / msconfig 中也看不到；在「已隐藏」页一键**原样恢复** |
| **禁用 / 启用** | Run 项写入 Windows 原生 StartupApproved 标记（与任务管理器「禁用」等效，系统仍可见但不启动）；计划任务设为禁用；服务停止并设为禁用 |
| **添加** | 支持当前用户 / 所有用户 Run（含 32 位）、当前用户 / 公共启动文件夹、3 种计划任务（普通登录、管理员提权登录、SYSTEM 静默开机）、Windows 服务 |
| **编辑** | 修改命令、参数、工作目录、说明；计划任务可切换触发方式与权限级别；服务可修改 ImagePath / 显示名 / 描述 |
| **删除** | 删除前自动备份；服务会停止并注销；所有删除均可在「操作记录」撤销 |
| **撤销** | 添加、隐藏、禁用、启用、编辑、删除均可逐步撤销（恢复隐藏项本身是一键还原，不再重复撤销） |
| **搜索** | 空格分隔多关键字（AND），匹配名称、命令、说明、发布者、位置、类型 |
| **可审计** | 运行日志 + 操作账本 + 操作前完整备份，统一保存在 `%ProgramData%\DesktopUPsetting` |

## 二、「隐藏」到底做了什么

| 类型 | 隐藏时 | 恢复时 |
|---|---|---|
| 注册表 Run（HKCU / HKLM / 32 位） | 备份原始值、值类型、StartupApproved 记录 → 删除 Run 值并清理 StartupApproved | 写回原值与原类型，按原样写回 / 清理 StartupApproved |
| 启动文件夹 `.lnk` | 备份快捷方式文件与 StartupApproved → 从启动文件夹删除 | 放回原路径，还原启用 / 禁用状态 |
| 计划任务（登录 / 开机触发） | 导出完整任务 XML → 注销任务（不在任务计划程序中显示） | 用原 XML 重新注册任务（保留禁用状态、触发方式与权限） |
| Windows 服务 | 记录 ImagePath、启动类型、延迟标志、显示名、描述、账户、依赖与运行状态 → 停止服务并设为「禁用」（保留注册表键） | 按备份还原启动类型与配置；若备份时正在运行则尝试重新启动 |

- 「禁用」与「隐藏」不同：**禁用**保留启动入口，只是不启动（对服务即停止并禁用）；**隐藏**会让入口从系统启动列表中消失并归入本工具的「已隐藏」页。
- 启动文件夹项没有系统原生禁用开关，请使用「隐藏」。
- 系统组件（发布者 / 路径位于 Windows 目录、`\Microsoft\` 计划任务、svchost 等）会带「系统组件」标记并在确认框中提示，但不会被禁止操作。

## 三、下载与安装

到 [Releases](https://github.com/Womanyi/DesktopUPsetting/releases) 下载（均需管理员权限运行）：

| 文件 | 说明 |
|---|---|
| `DesktopUPsetting-Setup-1.0.0.exe` | **完整安装包**：主程序、说明、许可、协议与声明文档，开始菜单快捷方式、可选桌面快捷方式、卸载器 |
| `DesktopUPsetting-Setup-Lite-1.0.0.exe` | **精简安装包**：仅主程序、开始菜单快捷方式与卸载器，不附文档、不建桌面快捷方式 |
| `DesktopUPsetting-Portable-1.0.0.7z` | **绿色压缩包**：解压即用（程序 + 文档），适合随身携带 |
| `SHA256SUMS.txt` | 三个产物的 SHA-256 校验值 |

- 系统要求：Windows 10（1809 及以上）到 Windows 11（26H2），32 / 64 位均可；仅依赖系统自带的 .NET Framework 4.7.2 及以上（Win10 1809 自带 4.7.2，1903+ 与 Win11 自带 4.8 / 4.8.1），**无需安装 .NET 8 或任何运行库**。
- 首次启动会弹出《用户协议与免责声明》，勾选「我已阅读并同意」后才能进入主界面。
- 卸载会清理安装目录、开始菜单 / 桌面快捷方式、卸载注册表项以及 `%ProgramData%\DesktopUPsetting` 数据目录（不可写时的 `%LocalAppData%\DesktopUPsetting`）。如需保留备份请先导出。
- 绿色版不会写入安装信息；所有操作数据仍然保存在 `%ProgramData%\DesktopUPsetting`（可用环境变量 `DESKTOPUPSETTING_DATA` 重定向，供测试或便携场景使用）。

## 四、使用速览

1. **扫描**：启动后自动扫描「全部启动项」。右上角可搜索；筛选栏可打开「触屏模式」「显示全部任务」「包含服务」。
2. **选中**：单击列表行查看右侧详情（类型、位置、发布者、版本、签名、文件状态、命令行等）。
3. **添加**：点击 `+ 添加启动项`，选择启动方式，填写名称与目标程序（可浏览选择 `.exe / .bat / .cmd / .lnk / .ps1 / .msi`），按需设置参数、工作目录、延迟启动（仅计划任务）与备注。
4. **隐藏 / 恢复**：选中后点「隐藏」；切到左侧「已隐藏」页选中后点「恢复」。
5. **禁用 / 启用**：选中已启用的项点「禁用」；在「全部启动项」或「已禁用」页选中已禁用的项点「启用」。
6. **编辑 / 删除**：选中后点「编辑」或「删除」。
7. **撤销**：工具栏「撤销上一步」撤销最近一条可撤销记录；在「操作记录」页可选中任意可撤销记录后「撤销所选」（或双击）。
8. **日志与数据**：左侧「运行日志」查看当日日志；工具栏「打开数据目录」打开 `%ProgramData%\DesktopUPsetting`。

### 快捷键

| 快捷键 | 作用 |
|---|---|
| `Ctrl + F` | 聚焦搜索框 |
| `Esc` | 清空搜索（搜索框内）/ 退出当前输入 |
| `F5` | 刷新当前视图 |
| `Ctrl + 1` … `Ctrl + 6` | 全部启动项 / 已隐藏 / 已禁用 / 操作记录 / 运行日志 / 关于 |
| `Tab` / `Shift+Tab`、`Space`、`Enter` | 在按钮、开关、对话框中键盘操作 |

## 五、数据目录与备份

```
%ProgramData%\DesktopUPsetting\
├─ settings.json         设置与协议同意版本
├─ ledger.jsonl          操作账本（每行一条 JSON 记录）
├─ hidden.json           隐藏记录（备份 ID、原位置、隐藏时间）
├─ backups\<备份ID>\
│  ├─ backup.json        操作前状态（注册表值 / StartupApproved / 服务配置等）
│  └─ link.lnk           启动文件夹快捷方式的原始文件（仅此类）
└─ logs\app-YYYYMMDD.log 运行日志
```

- 每次隐藏、删除、禁用、启用、编辑前都会先生成一份备份；撤销即用对应备份还原。
- 计划任务备份包含完整 XML；注册表 Run 备份包含值类型、原始数据与 StartupApproved；服务备份包含启动类型、延迟标志、显示名、描述、账户、依赖项与备份时的运行状态。

## 六、注意事项与已知限制

- 服务删除的撤销通过备份配置与 `sc.exe create` 重建；若原服务使用带密码的登录账户，需手动重新设置密码。计划任务若使用带密码 / S4U 登录方式、或系统策略阻止重新注册，撤销可能失败并给出原因。
- 写入 StartupApproved 时使用 `02` 表示启用、`03` 表示禁用，并附带 UTC FILETIME，与任务管理器行为一致；在其它工具中修改后重新点「刷新」即可同步。
- 启动项「添加」仅写入名称、命令行与（任务 / 服务的）工作目录 / 描述；注册表 Run 项本身没有工作目录与描述字段。
- 目标程序位于 `C:\Windows` 下或发布者为 Microsoft 的项会被标为「系统组件」，这是保守提示而非绝对判断。
- 仅支持 Windows 10 1809 及以上；界面按系统 DPI 与可用屏幕区域自适应缩放。
- 本软件不联网、不收集任何数据；「关于」页的 GitHub 按钮只会用默认浏览器打开仓库地址。

## 七、从源码构建

环境要求（均为构建期工具，不随程序分发）：

- Windows 10 / 11，管理员 PowerShell 7（`pwsh`）
- .NET Framework 4.x 自带编译器 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（系统自带）
- [Inno Setup 6](https://jrsoftware.org/isinfo.php)（默认路径 `C:\Program Files (x86)\Inno Setup 6\ISCC.exe`）
- [7-Zip](https://www.7-zip.org/)（优先使用 `D:\我的资料\deepseekWork\运行库和sdk\7zip-full\7z.exe`，找不到则回退到 PATH 中的 `7z`）

```powershell
# 一键构建：图标检查 → 编译主程序 → 完整 / 精简安装包 → 绿色 7z → SHA256
pwsh -NoProfile -ExecutionPolicy Bypass -File .\build\build.ps1

# 可选参数
#   -SkipInstaller   只编译主程序，不生成安装包 / 绿色包
```

产物输出到 `dist\`。编译直接调用系统 `csc.exe`（C# 5 语法，目标 .NET Framework 4.x），不依赖 Visual Studio、NuGet 或 .NET 8。

### 运行核心测试

```powershell
# 需管理员 PowerShell；测试会在本机创建带 DUT 前缀的临时 Run 项、快捷方式、计划任务与服务，
# 使用独立的临时数据目录，并在结束时清理。
pwsh -NoProfile -ExecutionPolicy Bypass -File .\build\test-core.ps1
```

测试覆盖：三种 Run 视图的添加 / 禁用 / 启用 / 隐藏 / 恢复 / 删除 / 撤销；用户与公共启动文件夹；三种计划任务方式（普通登录、管理员提权、SYSTEM 开机）；服务（添加、禁用、启用、隐藏、恢复、编辑、删除、撤销重建、撤销添加）；共 177 项断言。

## 八、项目结构

```
DesktopUPsetting/
├─ src/
│  ├─ Program.cs              入口、单实例、DPI 缩放、协议同意
│  ├─ AssemblyInfo.cs         程序集与版本信息（作者 ManYi / LuLu）
│  ├─ app.manifest            UAC requireAdministrator、DPI、longPathAware、Common-Controls v6
│  ├─ Core/
│  │  ├─ Models.cs            数据模型（StartupItem / NewItemSpec / LedgerRecord / HiddenRecord / AppSettings）
│  │  ├─ Util.cs              信息常量、数据目录、JSON、日志、注册表编码、命令行解析、进程调用
│  │  ├─ Windows.cs           StartupApproved、快捷方式 COM、计划任务 COM、服务管理
│  │  ├─ Backup.cs            ItemBackup 与备份捕获 / 读取
│  │  ├─ Scanner.cs           扫描注册表 Run、启动文件夹、任务、服务并补全文件信息
│  │  └─ Store.cs             添加 / 编辑 / 隐藏 / 恢复 / 禁用 / 启用 / 删除 / 撤销 / 账本
│  └─ UI/
│     ├─ Theme.cs             配色、字体（像素单位并随缩放）、绘图工具、图标提取、矢量 Logo
│     ├─ Controls.cs          StarButton、StarToggle（带无障碍角色）、StarListView 自绘列表
│     ├─ NavAndLedger.cs      SideNav 侧边导航、LedgerList 操作记录列表
│     ├─ DetailPanel.cs       右侧详情面板
│     ├─ AboutPanel.cs        关于页
│     ├─ ItemDialog.cs        添加 / 编辑对话框
│     ├─ Dialogs.cs           深色对话框基类、确认 / 提示、协议弹窗、长文本弹窗
│     ├─ LegalText.cs         用户协议、免责声明、更新日志（程序内）
│     └─ MainForm.cs          主窗口、工具栏、筛选、各视图与全部交互
├─ assets/
│  ├─ icon.ico                多尺寸应用图标（16–256，PNG 压缩条目）
│  └─ icon-256.png            图标预览
├─ tools/IconGen.cs           图标生成器源码
├─ tools/ScreenCap.cs         DPI 感知窗口截图小工具（生成 README 截图用）
├─ tests/TestRunner.cs        核心真机测试程序
├─ build/
│  ├─ build.ps1               一键构建脚本
│  ├─ test-core.ps1           编译并运行核心测试（自动清理）
│  ├─ installer.iss           Inno Setup 完整安装包脚本
│  └─ installer-lite.iss      Inno Setup 精简安装包脚本
├─ docs/
│  ├─ user-agreement.md       用户协议
│  ├─ disclaimer.md           免责声明
│  ├─ THIRD_PARTY_NOTICES.md  第三方声明与致谢
│  └─ screenshots/main.png
├─ dist/                      构建产物（不提交到 Git，随 Releases 发布）
├─ CHANGELOG.md               更新日志
├─ LICENSE                    GNU GPL v3.0 全文
└─ README.md
```

## 九、致谢与许可

- 感谢 **LuLu 自启动管理器** 的功能思路参考（浏览 / 添加 / 修改 / 删除 / 撤销、StartupApproved 对齐、计划任务承载提权等）；本项目的界面、代码与图标均为原创实现，不包含其任何二进制或源码。
- 参考的开源项目思路：[richuff/StartupManager](https://github.com/richuff/StartupManager)（多视图 Run 枚举、StartupApproved 状态对齐、移出式禁用并保留恢复能力）、[longhai-lanxin/windows-startup-manager](https://github.com/longhai-lanxin/windows-startup-manager)（先备份再删除的可审计流程）。未复制任何代码，详见 [docs/THIRD_PARTY_NOTICES.md](docs/THIRD_PARTY_NOTICES.md)。
- 运行时不依赖任何第三方库；构建期使用 Inno Setup 6 与 7-Zip，版权归各自作者所有，不随主程序分发其二进制。
- 本项目以 **GNU General Public License v3.0** 发布，全文见 [LICENSE](LICENSE)。

---

Copyright © 2026 ManYi（LuLu）· womanyi2023@outlook.com · GPL-3.0
