# AmphetamineNet

[![Latest release](https://img.shields.io/github/v/release/RASLK/AmphetamineNet)](https://github.com/RASLK/AmphetamineNet/releases/latest) [![CI on main](https://img.shields.io/github/actions/workflow/status/RASLK/AmphetamineNet/ci.yml?branch=main&label=CI)](https://github.com/RASLK/AmphetamineNet/actions/workflows/ci.yml) [![License](https://img.shields.io/github/license/RASLK/AmphetamineNet)](LICENSE) [![Total asset downloads](https://img.shields.io/github/downloads/RASLK/AmphetamineNet/total)](https://github.com/RASLK/AmphetamineNet/releases)

**English** · [Русский](docs/README.ru.md) · [Deutsch](docs/README.de.md) · [Français](docs/README.fr.md) · [中文](docs/README.zh.md) · [日本語](docs/README.ja.md)

Keep your computer awake while a download, build or presentation runs. Let the display sleep or keep it on. AmphetamineNet runs on **macOS, Windows and Linux**.

**[Choose a download](#install)** · [Latest release](https://github.com/RASLK/AmphetamineNet/releases/latest) · [All releases](https://github.com/RASLK/AmphetamineNet/releases) · [What’s new in 1.3.0](docs/guide.md#whats-new-in-130) · [User guide](docs/guide.md)

![Mac demo of theme selection and the menu bar icon through idle, unlimited, paused and resumed states. Power changes are simulated.](docs/media/showcase-en.gif)

## Install

<!-- release-links:start -->

[v1.3.0 · Checksums (`.sha256sum`)](https://github.com/RASLK/AmphetamineNet/releases/tag/v1.3.0) · The .NET runtime is included.

- **macOS 14+** — [Apple Silicon (DMG)](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-macos-arm64.dmg) / [Intel (DMG)](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-macos-intel.dmg). Drag the app to Applications. The app has no Apple Developer ID signature.
- **Windows x64** — [ZIP](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-win-x64.zip). Extract the entire archive and run `AmphetamineNet.exe`.
- **Linux x64** — [TAR.GZ](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-linux-x64.tar.gz). Extract the archive and run `./AmphetamineNet` in the app folder. Requires systemd-logind.

<!-- release-links:end -->

<details>
<summary>Homebrew and first launch on Mac</summary>

```sh
brew install --cask raslk/tap/amphetaminenet
```

To update a Homebrew installation, run `brew upgrade --cask amphetaminenet`.

Open AmphetamineNet from Applications. If macOS cannot verify the developer, [review Apple’s instructions](https://support.apple.com/en-us/102445). Use **Privacy & Security → Open Anyway** only if you trust the download.

</details>

## Start a session

1. Click the menu bar icon on Mac or the tray icon on Windows. Linux opens the panel at startup.
2. For a presentation, turn on **Keep display awake**. For a background download, leave it off.
3. Choose **Timer** and a duration, or **∞** for no time limit. **Stop Session** ends your request.

Dismiss the flyout to keep the session running. On Linux, minimize the main window instead. Closing that window requests app exit.

Use the pencil to change the end time. **Undo** is available for eight seconds if the previous deadline has yet to pass.

**Until** ends the session at a set time. **Process** follows a running process. **Profiles** save settings for reuse. [Session modes](docs/guide.md#features)

<details>
<summary>Preview all 18 themes</summary>

![Gallery of all 18 illustrated themes](docs/media/themes.webp)

Open **Themes** to preview a theme and save your favorites. [Themes and previews](docs/guide.md#themes-and-previews)

</details>

## Platform comparison

| Feature | macOS | Windows | Linux |
| --- | --- | --- | --- |
| Open the panel | Menu bar | Notification area | Window at launch. A tray flyout requires desktop activation and X11 pointer coordinates. |
| System sleep | IOKit idle sleep assertion | `SystemRequired` Power Request. [Modern Standby limits it on battery](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-powersetrequest#remarks). | systemd-logind sleep inhibitor |
| Display sleep | Optional IOKit display assertion | Optional `DisplayRequired` Power Request | Optional. Requires `DBUS_SESSION_BUS_ADDRESS` and `org.freedesktop.ScreenSaver`. |
| Closed-lid protection | Requires a detected lid sensor. May need administrator approval. | Unavailable | Unavailable |
| Global shortcuts | ⌘⌥⇧ A / E | Ctrl+Alt+Shift+A / E | Requires the desktop’s `GlobalShortcuts` portal. The desktop assigns the keys. |
| Open at login | Per-user LaunchAgent for the installed `.app` | Per-user Run registry key | XDG Autostart |

[Closed-lid protection](docs/guide.md#how-closed-lid-works) · [Shortcuts](docs/guide.md#settings-and-quick-actions) · [Windows and Linux setup](docs/guide.md#windows-and-linux)

<details>
<summary>Read the Mac menu bar icon</summary>

A low laptop means closed-lid protection is active. A contrasting fill means the display stays on. A bolt means all active sessions require AC power. Two bars mean paused.

The animation simulates unplugging and reconnecting a Mac with **Only on AC power** enabled.

![New Year theme on Mac with simulated power changes. The lid closes, the display lights up, the session pauses on battery and resumes on AC.](docs/media/tray-power-v1.3.gif)

</details>

## Connect an AI agent

Enable **Settings → General → Local agents (MCP)**. Each chat can hold its own request. Stopping your timer leaves the other jobs running. Check **AI jobs** for requests that outlive a disconnected chat.

Keep the app open. Set the MCP client to `stdio` and use the full path to the same executable with `--mcp`. Ask the agent to call `awake_status` to check the connection.

[Set up MCP and check the connection](docs/guide.md#local-ai-agents-mcp)

---

[Build and test](docs/building.md) · [CI](https://github.com/RASLK/AmphetamineNet/actions/workflows/ci.yml) · [Report a problem](https://github.com/RASLK/AmphetamineNet/issues) · [MIT](LICENSE)
