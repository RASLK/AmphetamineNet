## Language / Язык / Sprache / Langue / 语言 / 言語

| | |
| --- | --- |
| English (default) | [../README.md](../README.md) |
| Русский | [README.ru.md](./README.ru.md) |
| Deutsch | [README.de.md](./README.de.md) |
| Français | [README.fr.md](./README.fr.md) |
| 中文 | [README.zh.md](./README.zh.md) |
| 日本語 | [README.ja.md](./README.ja.md) |

---

# AmphetamineNet

[![CI](https://github.com/RASLK/AmphetamineNet/actions/workflows/ci.yml/badge.svg)](https://github.com/RASLK/AmphetamineNet/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](../LICENSE)
[![Platforms: macOS, Windows, Linux](https://img.shields.io/badge/platform-macOS%20%7C%20Windows%20%7C%20Linux-lightgrey.svg)](#系统要求)

AmphetamineNet 可以在设定的时间内或无限期地让计算机保持唤醒，支持 **macOS、Windows 和 Linux**。它是 [Amphetamine](https://apps.apple.com/app/amphetamine/id937984704) 的开源替代品，使用 **Avalonia + .NET 10** 开发。

## 技术栈

| 层 | 技术 |
| --- | --- |
| UI | Avalonia 12, FluentTheme |
| Runtime | .NET 10 (LTS) |
| MVVM | CommunityToolkit.Mvvm（源代码生成器） |
| 电源管理 | macOS 使用 IOKit 和可选的 Power Protect，Windows 使用 Power Requests，Linux 使用 logind 和 ScreenSaver D-Bus |
| 原生交互 | macOS 通过 `objc_msgSend` 激活窗口，Windows 的 Power Requests 通过 Win32 调用 |
| 打包 | 使用 `hdiutil` 构建 macOS DMG，为 Windows x64 提供自包含 ZIP，为 Linux x64 提供自包含 TAR.GZ |

## 功能

- 从托盘打开控制面板，可以查看会话状态、已生效的选项、剩余时间和结束时刻。Linux 启动时会打开控制面板，即使桌面环境没有托盘。
- 托盘菜单可以启动和停止会话、将定时会话延长 15 分钟并查看警告。可启动会话时，菜单提供 15、30 和 60 分钟的快捷操作。完整的时长列表位于计时器菜单。 选择时长即可启动会话或重新开始计时。
- 预设时长包括无限期、5 / 15 / 30 分钟和 1 / 2 / 5 / 8 小时。自定义时长可设为 1 至 1440 分钟，并会保存。
- 月亮表示空闲，时钟表示定时会话，∞ 表示无限期会话。在 Mac 上，扁平的梯形笔记本表示合盖防休眠已生效，高对比度填充表示屏幕常亮。在 Windows 和 Linux 上，显示器边框表示屏幕常亮。感叹号表示部分选项未能应用。
- **保持屏幕常亮**用于请求屏幕保持开启。**允许合盖**用于启用 macOS 的可选功能。选项未能生效或需要重试恢复睡眠设置时，应用会显示相应状态。
- 语言与设置会保留到下次启动。`AmphetamineNet/settings.json` 位于当前用户的应用数据目录下。 可以在托盘菜单或控制面板中切换语言。
- 通过 interpose dylib 规避 macOS 26 中的 `Avalonia.Native` 渲染定时器崩溃（`CVDisplayLinkCreateWithActiveCGDisplays`，错误码 `-6661`）。

## 「合盖」的工作原理

**允许合盖**默认关闭。启用该选项并启动会话时，应用会检查当前的睡眠设置。合盖保护使用 IOKit，并在需要时使用 Power Protect。普通会话使用 IOKit，无需管理员授权。

如果需要 Power Protect 且相应规则尚未安装，macOS 可能会请求管理员权限以安装 `/etc/sudoers.d/amphetamine-net`。该规则只允许当前用户免密码执行以下两条命令。

```
/usr/bin/pmset -a disablesleep 1
/usr/bin/pmset -a disablesleep 0
```

应用会在会话期间定期检查合盖保护。关闭选项或结束会话时，如果应用修改过睡眠设置，就会还原该设置。无法确认还原成功时，可以在应用中重试。合盖后的实际行为取决于 Mac 型号和供电状态。

## Windows 和 Linux

- **Windows** 分别使用 `SystemRequired` 和 `DisplayRequired` 两种 Power Request。手动让计算机进入睡眠时，Windows 可能会终止这些请求。在电池供电且使用 Modern Standby 时，请求的有效时间可能受限。
- **Linux** 通过 systemd-logind 抑制系统睡眠。要保持屏幕开启，图形会话必须提供 `DBUS_SESSION_BUS_ADDRESS` 和 `org.freedesktop.ScreenSaver`。如果屏幕请求失败或对应服务消失，应用会显示屏幕保护不可用。
- 合盖选项仅适用于 macOS。

## 系统要求

- **macOS 12+、Windows 或 Linux** 的图形桌面会话。Linux 的系统睡眠抑制需要 systemd-logind。
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)（用于从源码构建）
- 在 Mac 上构建原生库需要 Xcode Command Line Tools（`clang`）。

## 构建与运行

```bash
git clone https://github.com/RASLK/AmphetamineNet.git
cd AmphetamineNet
dotnet restore
```

### 在 macOS 上从源码运行

`run-macos.sh` 会构建并启动应用，同时设置环境变量以规避 macOS 26 的渲染计时器问题。

```bash
./run-macos.sh          # Debug 构建
./run-macos.sh Release  # Release 构建
```

macOS 脚本会将进程输出写入 `/tmp/amphetamine-net-run.log`。应用诊断日志 `amphetamine-net.log` 位于当前系统上 `Path.GetTempPath()` 返回的目录。

### 直接使用 `dotnet run`

```bash
dotnet run -c Release
```

在 Windows 或 Linux 上，从源码目录运行该命令。macOS 也支持该命令。为加载由 `BuildCvDisplayLinkFix` 构建的 CVDisplayLink 修复库，macOS 上的应用可能会设置 `DYLD_INSERT_LIBRARIES` 后重启。

### 本地自包含构建

项目的默认版本为 `1.3.0`。在 Mac 上构建时，`AmphetamineNet.csproj` 会根据指定的 macOS RID 编译原生库。

```bash
dotnet publish AmphetamineNet.csproj -c Release -r osx-arm64 --self-contained true -o publish/osx-arm64
dotnet publish AmphetamineNet.csproj -c Release -r osx-x64 --self-contained true -o publish/osx-x64
dotnet publish AmphetamineNet.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64
dotnet publish AmphetamineNet.csproj -c Release -r linux-x64 --self-contained true -o publish/linux-x64
```

请在匹配的操作系统和架构上，从输出目录启动可执行文件。Linux 仍需图形桌面的系统库和相应的电源管理服务。

### 本地构建 DMG

```bash
version=1.3.0

dotnet publish AmphetamineNet.csproj -c Release -r osx-arm64 -o publish/osx-arm64 --self-contained true \
  -p:Version="$version" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

packaging/macos/create-app-dmg.sh \
  publish/osx-arm64/AmphetamineNet "$version" "dist/AmphetamineNet-${version}-macos-arm64.dmg" \
  Assets/tray.png publish/osx-arm64/libcvdisplaylink_fix.dylib
```

### GitHub Actions（CI）

| Workflow | 作用 |
| --- | --- |
| `ci.yml` | 在向 `main` 推送代码、提交拉取请求、手动运行或通过 `workflow_call` 调用时，在 macOS、Windows 和 Ubuntu 上构建并测试 Release 配置。发布流程还会生成文件名含版本号的 Windows x64 ZIP 和 Linux x64 TAR.GZ。 |
| `macos-pack.yml` | 分别为 Apple Silicon（`osx-arm64`）和 Intel（`osx-x64`）构建 DMG。可手动运行，也可由任一发布工作流调用。 |
| `release.yml` | 推送单个 `vX.Y.Z` 标签后，运行 CI 并为该版本打包，然后发布。手动运行时输入版本号且不使用标签，则仅执行检查并生成构建产物。 |
| `release-branch.yml` | 单独向 `release` 分支推送时，递增最新稳定版标签 `vX.Y.Z` 的补丁版本号，创建下一个标签并启动发布流程。 |
| `release-publish.yml` | 所有检查和打包任务成功后，创建 GitHub Release，附上四个安装包和一个 Homebrew Cask，然后更新 Homebrew Tap。 |

每个版本只选择一种发布方式。手动指定版本时，先核对 GitHub 上的标签，再仅推送所需标签。自动递增补丁版本号需要单独向 `release` 分支推送。

每个包都有对应的 `.sha256sum` 文件。例如，`1.3.0` 版本的归档文件名为 `AmphetamineNet-1.3.0-win-x64.zip` 和 `AmphetamineNet-1.3.0-linux-x64.tar.gz`。归档文件内包含一个自包含的应用文件夹。解压后，从该文件夹运行 Windows 上的 `AmphetamineNet.exe` 或 Linux 上的 `./AmphetamineNet`。

**macOS 提示：** DMG 未经签名（没有 Apple Developer ID）。首次启动时，请右键点击应用 →
选择**打开**，以绕过 Gatekeeper 关于未知开发者的警告。

可用以下命令在本地运行测试。

```bash
dotnet test Tests/AmphetamineNet.Tests.csproj -c Release
```

测试使用模拟的操作系统响应验证应用行为。真实桌面集成、硬件睡眠、合盖和电池供电仍需在目标系统上验证。

## 架构

```
AmphetamineNet/
  App.axaml(.cs)          # Avalonia 生命周期、托盘图标 + 菜单、窗口激活策略
  Program.cs               # 入口点，macOS 26 CVDisplayLink 重启规避方案
  Services/
    AppSettings.cs          # 以 JSON 持久化的用户设置
    AwakeSession.cs          # 会话生命周期、计时和恢复
    IKeepAwakeProvider.cs    # 各平台电源管理接口
    MacKeepAwakeService.cs  # IOPM 断言、合盖状态、pmset 编排
    WindowsKeepAwakeProvider.cs # Windows Power Requests
    LinuxKeepAwakeProvider.cs   # logind 和 D-Bus 睡眠抑制
    PowerProtect.cs          # macOS 的可选 pmset 授权与恢复
  Native/
    IoKitNative.cs           # IOKit / CoreFoundation 的 P/Invoke 声明
    MacAppActivation.cs      # NSApplication 激活策略 Accessory ↔ Regular 之间的切换
    cvdisplaylink_fix.c       # 针对 macOS 26 渲染定时器崩溃问题的 interpose dylib 源码
  ViewModels/               # MVVM 视图模型（CommunityToolkit.Mvvm）
  Views/                    # 控制面板、托盘菜单和自定义时长对话框
  Tests/                    # 应用和平台实现的隔离测试
```

## 许可证

[MIT](../LICENSE) © Ruslan Khairulin
