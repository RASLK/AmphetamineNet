# AmphetamineNet

[![最新版本](https://img.shields.io/github/v/release/RASLK/AmphetamineNet?label=%E7%89%88%E6%9C%AC)](https://github.com/RASLK/AmphetamineNet/releases/latest) [![main 分支构建](https://img.shields.io/github/actions/workflow/status/RASLK/AmphetamineNet/ci.yml?branch=main&label=CI)](https://github.com/RASLK/AmphetamineNet/actions/workflows/ci.yml) [![许可证](https://img.shields.io/github/license/RASLK/AmphetamineNet?label=%E8%AE%B8%E5%8F%AF%E8%AF%81)](../LICENSE) [![文件下载次数](https://img.shields.io/github/downloads/RASLK/AmphetamineNet/total?label=%E4%B8%8B%E8%BD%BD%E9%87%8F)](https://github.com/RASLK/AmphetamineNet/releases)

[English](../README.md) · [Русский](README.ru.md) · [Deutsch](README.de.md) · [Français](README.fr.md) · **中文** · [日本語](README.ja.md)

AmphetamineNet 可防止电脑在下载、演示或长时间计算时自动休眠。你还可以单独选择是否让屏幕保持亮起。

**[按系统下载](#安装)** · [最新版本](https://github.com/RASLK/AmphetamineNet/releases/latest) · [所有版本](https://github.com/RASLK/AmphetamineNet/releases) · [1.3.0 更新内容（英文）](guide.md#whats-new-in-130) · [使用指南（英文）](guide.md)

![Mac 演示。选择主题，查看菜单栏图标在闲置、无限时会话、暂停和恢复时的变化。电源切换为模拟操作。](media/showcase-zh.gif)

## 安装

<!-- release-links:start -->

[v1.3.0 · 校验文件 (`.sha256sum`)](https://github.com/RASLK/AmphetamineNet/releases/tag/v1.3.0) · 安装包已包含 .NET 运行时。

- **macOS 14+** — [Apple Silicon (DMG)](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-macos-arm64.dmg) / [Intel (DMG)](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-macos-intel.dmg)。将应用拖入“应用程序”文件夹。此版本没有 Apple Developer ID 签名。
- **Windows x64** — [ZIP](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-win-x64.zip)。完整解压后运行 `AmphetamineNet.exe`。
- **Linux x64** — [TAR.GZ](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-linux-x64.tar.gz)。解压后在应用目录中运行 `./AmphetamineNet`。需要 systemd-logind。

<!-- release-links:end -->

<details>
<summary>Mac 上的 Homebrew 安装与首次启动</summary>

```sh
brew install --cask raslk/tap/amphetaminenet
```

要通过 Homebrew 更新，请运行 `brew upgrade --cask amphetaminenet`。

从“应用程序”启动 AmphetamineNet。如果 macOS 无法验证开发者，请[查看 Apple 的说明](https://support.apple.com/zh-cn/102445)。仅在信任下载来源时，才在“隐私与安全性”中选择“仍要打开”。

</details>

## 启动第一个会话

1. 点击 Mac 菜单栏或 Windows 通知区域中的图标。Linux 启动应用时会自动打开面板。
2. 演示时请开启 **保持屏幕亮起**。如果只需在后台下载，可以关闭此选项。
3. 在 **计时** 中选择时长，或选择 **∞** 让会话一直运行。要结束会话，请点击 **停止会话**。

关闭弹出面板后，会话仍会继续。在 Linux 上，要让会话继续，请最小化主窗口。关闭主窗口会触发应用退出流程。

点击铅笔图标可调整结束时间。原结束时间尚未到达时，可在八秒内点击 **撤销** 来恢复。

**截止时间** 可指定几点结束。**进程** 让电脑保持唤醒，直到选定的进程退出。**方案** 可保存设置，供下次使用。[会话模式（英文）](guide.md#features)

<details>
<summary>预览全部 18 种主题</summary>

![全部 18 种插画主题的图集](media/themes.webp)

打开 **主题** 即可预览和收藏喜欢的样式。[主题与预览（英文）](guide.md#themes-and-previews)

</details>

## 平台对比

| 功能 | macOS | Windows | Linux |
| --- | --- | --- | --- |
| 打开面板 | 菜单栏 | 通知区域 | 启动时打开窗口。弹出面板需要桌面环境转发托盘激活事件，并提供 X11 指针坐标。 |
| 防止系统休眠 | 通过 IOKit 防止空闲休眠 | `SystemRequired` 请求。[使用电池时受现代待机限制](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-powersetrequest#remarks)。 | 通过 systemd-logind 阻止休眠 |
| 保持屏幕亮起 | 可选的 IOKit 请求 | 可选的 `DisplayRequired` 请求 | 可选。需要 `DBUS_SESSION_BUS_ADDRESS` 和 `org.freedesktop.ScreenSaver`。 |
| 合盖时保持唤醒 | 系统须检测到合盖传感器。可能需要管理员授权。 | 不可用 | 不可用 |
| 全局快捷键 | ⌘⌥⇧ A / E | Ctrl+Alt+Shift+A / E | 需要 `GlobalShortcuts` 门户。由桌面环境分配按键。 |
| 登录时启动 | 通过当前用户的 LaunchAgent 启动已安装的 `.app` | 当前用户注册表的 Run 键 | XDG Autostart |

[合盖模式](guide.md#how-closed-lid-works) · [快捷键](guide.md#settings-and-quick-actions) · [Windows 和 Linux 设置](guide.md#windows-and-linux)（英文）

<details>
<summary>读懂 Mac 菜单栏图标</summary>

笔记本图标合上时，表示 **合盖时保持唤醒** 已生效。机身填充色与背景形成强烈对比时，表示屏幕将保持亮起。所有活动会话都需要外接电源时才会显示闪电。两条竖线表示暂停。

动画模拟开启 **仅在接通外接电源时** 后断开电源并重新接通的过程。

![新年主题下模拟断开电源，会话暂停。重新接通电源后，会话恢复。](media/tray-power-v1.3.gif)

</details>

## 连接 AI 智能体

开启 **设置 → 通用 → 本地智能体（MCP）**。每个聊天都可以发出独立请求。停止自己的计时器不会影响其他任务。连接断开后，请在 **AI 任务** 中查看剩余请求。

保持应用运行。在 MCP 客户端中选择 `stdio`，使用同一可执行文件的完整路径，参数为 `--mcp`。请智能体调用 `awake_status` 检查连接。

[配置 MCP（英文）](guide.md#local-ai-agents-mcp)

---

[构建与测试（英文）](building.md) · [报告问题](https://github.com/RASLK/AmphetamineNet/issues) · [MIT](../LICENSE)
