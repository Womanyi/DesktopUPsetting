# 第三方组件与参考声明

DesktopUPsetting 主程序为原创 C# 实现，**不包含、不链接任何第三方运行时代码或库**，运行时仅依赖 Windows 自带的 .NET Framework 4.x 与系统组件（Task Scheduler COM、WScript.Shell、sc.exe、ServiceController、GDI+ / WinForms）。因此主程序无需随附任何第三方运行库。

## 参考的开源项目与资料

以下项目仅作为功能设计与实现思路的参考，未复制其源代码：

| 项目 / 资料 | 用途 | 许可 |
|---|---|---|
| [richuff/StartupManager](https://github.com/richuff/StartupManager) | 32 位 / 64 位 Run 视图覆盖、与任务管理器 StartupApproved 状态对齐、隐藏即移出且可恢复的设计思路 | 遵守其仓库许可 |
| [longhai-lanxin/windows-startup-manager](https://github.com/longhai-lanxin/windows-startup-manager) | 「先备份再删除、失败不破坏原状」的可审计流程思路 | 遵守其仓库许可 |
| [Microsoft Learn · StartupApproved 相关讨论](https://learn.microsoft.com/) | Windows 原生启动项禁用标记（`StartupApproved\Run` / `Run32` / `StartupFolder`，首字节 02 启用 / 03 禁用）的格式说明 | 资料引用 |
| [The Old New Thing · Why does Task Manager tell me that I have a Startup program named Program?](https://devblogs.microsoft.com/oldnewthing/20210223-00/?p=104896) | 说明任务管理器启动页只列出注册在 Startup 文件夹或 Run 键中的程序——「任务管理器隐藏」转换到登录计划任务的依据 | Microsoft DevBlogs 文章引用 |
| [Microsoft Support · Configure startup applications in Windows](https://support.microsoft.com/en-gb/windows/change-which-apps-run-automatically-at-startup-in-windows-9115d841-735e-488d-e749-9ba301d441e6) | 任务管理器 / 设置启动应用列表与 Run、Startup 文件夹、Windows 启动任务的关系说明 | Microsoft 支持文档引用 |

## 构建期工具（不随程序分发）

| 工具 | 用途 | 许可 |
|---|---|---|
| Microsoft .NET Framework 4.x 自带 `csc.exe` | 编译 C# 源码 | Microsoft .NET Framework 许可 |
| [Inno Setup 6](https://jrsoftware.org/isinfo.php) | 生成安装包与卸载器 | Inno Setup License（允许免费分发其生成的安装程序） |
| [7-Zip](https://www.7-zip.org/) 26.04 | 生成 `.7z` 绿色压缩包 | GNU LGPL + unRAR 限制条款 |
| [GNU GPL v3.0 全文](https://www.gnu.org/licenses/gpl-3.0.txt) | 本项目许可文本 | Free Software Foundation |

## 图标与界面

应用图标（`assets/icon.ico`、`assets/icon-256.png`）与界面全部由本项目自绘生成，无外部素材；作者：ManYi（LuLu）。

## 许可

DesktopUPsetting 以 **GNU General Public License v3.0** 发布，详见根目录 [LICENSE](../LICENSE)。
