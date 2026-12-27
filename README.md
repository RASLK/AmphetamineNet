## Language / Язык / Sprache / Langue / 语言 / 言語

| | |
| --- | --- |
| English (default) | [README.md](./README.md) |
| Русский | [docs/README.ru.md](./docs/README.ru.md) |
| Deutsch | [docs/README.de.md](./docs/README.de.md) |
| Français | [docs/README.fr.md](./docs/README.fr.md) |
| 中文 | [docs/README.zh.md](./docs/README.zh.md) |
| 日本語 | [docs/README.ja.md](./docs/README.ja.md) |

---

# AmphetamineNet

[![CI](https://github.com/RASLK/AmphetamineNet/actions/workflows/ci.yml/badge.svg)](https://github.com/RASLK/AmphetamineNet/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](./LICENSE)
[![Platforms: macOS, Windows, Linux](https://img.shields.io/badge/platform-macOS%20%7C%20Windows%20%7C%20Linux-lightgrey.svg)](#requirements)

AmphetamineNet keeps the computer awake for a set time or indefinitely on **macOS, Windows and Linux**. It is an open-source alternative to [Amphetamine](https://apps.apple.com/app/amphetamine/id937984704), built with **Avalonia + .NET 10**.

## Stack

| Layer | Technology |
| --- | --- |
| UI | Avalonia 12, FluentTheme |
| Runtime | .NET 10 (LTS) |
| MVVM | CommunityToolkit.Mvvm (source generators) |
| Power management | IOKit and optional Power Protect on macOS, Power Requests on Windows, logind and ScreenSaver D-Bus on Linux |
| Native interop | `objc_msgSend` for macOS window activation, Win32 for Windows Power Requests |
| Packaging | macOS DMGs built with `hdiutil`, self-contained ZIP for Windows x64 and TAR.GZ for Linux x64 |

## Features

- On macOS, click the menu bar icon to open the controls below it. Click again or switch windows to dismiss without stopping the session. If the menu bar is still being laid out, the flyout uses the click location. Without a usable position, it opens at the top right of the primary work area after three short checks. **Appearance** lets you hide the countdown next to the icon. Windows uses the primary click for the flyout and the secondary click for the native menu. Linux keeps the startup window and can open a flyout when the desktop forwards activation and X11 supplies a pointer location.
- **Until** takes a local time today or tomorrow. **Process** follows an already running process by PID and start time. Losing access or exiting ends the session. Stopping a session never terminates the selected process.
- Set **Only on AC power** before starting or change it for the current personal timer, deadline or unlimited session. An in-session change lasts for this session only. On battery or unknown power the app releases its requests. A duration resumes with its remaining time. Absolute deadlines and process exits still apply during the pause.
- **Profiles** saves named combinations of duration, display, lid and power options. A profile starts one session without changing the usual quick-start preferences.
- Choose **Themes** at the bottom of the panel. Keep **System** (default) or select one of 18 illustrated themes. The panel and custom timer use the same palette. Changing themes keeps the current session and its deadline.
- **Animations** controls the tray icon, flyout transitions and landscape. The landscape pauses when you minimize or close the panel or switch to the mini panel. The native macOS tray also respects **Reduce Motion** without changing the saved preference. With animations off, the scene still shows how far the timer has progressed.
- Open the panel from the tray to see the session status, applied options, remaining time and end time. On Linux the panel opens at startup, including on desktops without a tray.
- The tray menu shows status and warnings, offers start and stop, and lets you extend a timed session by 15 minutes. Quick starts for 15, 30 and 60 minutes appear when available. Choose the full set of durations from **Timer**. Selecting a duration starts a session or restarts its timer.
- Use the pencil to change your own session time. When there are no AI jobs you can also click the countdown. **+15 min** extends the existing timer. A new duration starts counting from now. **Until** lets you change the date and time. **Undo** restores the previous end for up to eight seconds if it has not expired. Editing the time keeps protection in place and leaves AI jobs untouched. Esc discards a draft. The custom timer dialog closes if the original timer expires, changes or is replaced. During an option update it keeps your input until you can confirm it.
- In the flyout, use **∞** to switch from a regular timer to an unlimited session. The same button now starts a fresh timer for your last duration, or one hour if you have yet to choose one. Click anywhere on an option row to toggle it.
- Presets are **Indefinitely**, 5 / 15 / 30 minutes and 1 / 2 / 5 / 8 hours. A custom duration accepts 1–1,440 minutes and is remembered.
- Choose **Mini panel · always on top** for a live countdown with extend and stop controls. Expand it with Esc. Both the mini panel and the editor show which AI protection will remain when you stop your session. While power is being checked, **Stop** ends your personal session. Esc leaves it running. On Linux, the tray shows the deadline and the panel shows seconds. During a session the switches show the options accepted by the OS. After a partial failure, retry or save the working mode.
- **Keep display awake** requests that the display stay on. **Allow closed lid** enables the optional macOS feature described below. The status shows when a requested feature could not be applied or when restoring sleep needs a retry.
- All 30 interface languages have complete embedded catalogs. Language and settings persist between launches. Settings are stored in `AmphetamineNet/settings.json` under the user application-data directory. Change the language from the tray or the panel.
- A small interpose dylib provides a workaround for the `Avalonia.Native` render-timer crash on macOS 26 (`CVDisplayLinkCreateWithActiveCGDisplays`, error `-6661`).

## Reading the tray icon

**In the macOS menu bar**, a crescent means idle and ∞ means the session has no time limit. The theme extends around the laptop. Snow falls over the banks in New Year, fireflies move among the trees in Forest, and the sun dips towards the water in Sunset. When the countdown appears, the scene fits inside the laptop so the button keeps its width.

Hover over the icon to see it respond or click to open the flyout. In **Appearance**, use the arrows or **Page Up** and **Page Down** to browse six previews at a time. Hover or focus a tile with **Tab** for 300 ms to preview the entire panel. Moving between tiles keeps the last preview visible until the next one is ready. On a page change the preview follows the newly focused tile. Hover takes priority until the pointer leaves, then keyboard focus takes over. Click to apply the theme. Click the star or press **F** to toggle a favorite. **System** is available on all three pages. The gallery reopens on the page with your current theme.

Under **Themes → Settings**, choose Calm, Standard or Vivid intensity. Automatic themes use local time. Sakura starts at 06:00, Forest at 10:00, Sunset at 17:00 and Cosmos at 21:00. Turning the schedule off brings back the last manual choice. Picking a theme applies it and turns the schedule off.

![Browsing all three pages and applying the new themes during an unlimited session](docs/media/tray-gallery.gif)

![Opening the flyout, visiting Until and Profiles, and selecting New Year](docs/media/tray-modes.gif)

**Appearance → Show time left in the menu bar** controls the digits beside the laptop on macOS. Turn it off for a full-size laptop and landscape. The timer keeps running and the flyout still shows the exact time. In both layouts the line along the base shortens in 16 steps. Below an hour the digits grow slightly. The menu bar button stays 80 points wide.

![The countdown changes from 1:00:00 to 59:59, responds to hover, then shows two later points in the session](docs/media/tray-timer.gif)

**Check the silhouette.** When macOS accepts the closed-lid request, the display pivots on its hinge. The keyboard and trackpad appear briefly before the outer cover settles over them. The session symbol is visible on the cover. The icon does not track the physical lid position. Display protection changes the entire visible surface. It turns bright on a dark menu bar and dark on a light one. With both options enabled, the cover carries the same contrast. A small zigzag on the front edge means AC power is required. Windows and Linux use a monitor outline for display protection and two pins for AC power. An orange exclamation mark indicates partial protection.

![Unlimited sessions, display protection, showing and hiding the countdown, and closed-lid mode in New Year](docs/media/tray-options.gif)

**Hover anywhere on an option row.** In New Year, snow swirls inside the globe, a sleigh flies above the closed laptop and a light travels along the power cable. Click the artwork, label or switch to change the option. [Compare the three animated controls in all 18 themes](docs/media/tray-illustrations-ru.gif) (Russian captions).

![Animated snow globe, sleigh and power cable](docs/media/tray-snow.gif)

These GIFs pair frames from the AppKit button and the Avalonia flyout on a plain background. The test session simulates power responses and pointer events. The timer example skips ahead to 30:00 and 9:59.

### Watch the landscape change

The theme flows across the header, paper, margins, controls and option artwork. Liquid Glass uses painted reflections in the panel. On macOS 26 and later, builds with the corresponding SDK use an AppKit glass backing under the active menu bar icon. Reduce Transparency and Increase Contrast select the opaque fallback.

![All 18 flyout themes with animated borders and option artwork](docs/media/tray-seasons.gif)

Snow builds up on the roof and the fir tree in **New Year**. The sun sets behind the ridge in **Sunset**, the moon rises in **Midnight** and the sun rises in **Daylight**. In **Forest**, fireflies light up the clearing. Reflections move across the surface in **Liquid Glass**.

The second page adds **Aurora**, **Ocean**, **Sakura**, **Dunes**, **Cosmos** and **Metropolis**. As the timer runs down, the northern lights rise, a sailboat moves, blossoms open, the sun dips, a ringed planet travels across the sky and city windows light up. Turning off animation preserves these progress cues.

The third page features **Rain**, **Koi**, **Vinyl**, **Express**, **Balloon** and **Ink**. Watch the record spin as the stylus moves inwards, follow the engine across a viaduct or see a crane rise above the mist.

A moon means idle, a clock means a timed session, ∞ means unlimited and a triangle means the session ends with a process. Two bars indicate a pause. Three dots indicate an operation in progress. A cross means a failure and the return arrow means sleep settings need to be restored.

## How "closed lid" works

**Allow closed lid** is off by default. It requires a Mac whose lid sensor is detected by macOS. A desktop Mac still supports keeping the computer and display awake. When you select it and start a session, the app checks existing sleep settings. It uses IOKit and, when needed, Power Protect. The default keep-awake session uses IOKit and needs no administrator prompt.

If Power Protect is needed and the rule is missing, macOS may prompt for administrator authorization to install `/etc/sudoers.d/amphetamine-net`. The rule grants the current user passwordless access to these two commands only.

```
/usr/bin/pmset -a disablesleep 1
/usr/bin/pmset -a disablesleep 0
```

The app periodically checks clamshell protection during the session. When you disable the option or end the session, it restores the sleep setting if it changed that setting. If the app cannot confirm restoration, use **Restore sleep settings** to retry. Physical closed-lid behavior depends on the Mac and its power state.

If the Mac app stops unexpectedly, the next launch checks its local recovery record before starting a session. Choose **Restore sleep** only if you want to undo the global setting. **Leave unchanged** dismisses the reminder without changing macOS. If the last command may still be running, recheck the current state. Closing the panel keeps the reminder for later.

## Settings and quick actions

Choose **Settings** next to **Themes** at the bottom of the panel. **General** covers startup, language and MCP. **Controls** covers tray actions, shortcuts and optional haptic feedback on compatible Mac trackpads. Feedback confirms the switch you just changed, even if a different option still needs a retry. **Status** shows power and app status. Use the arrow keys, Home and End to move between choices and Enter or Space to select one.

Opening at login and starting a session when the app opens are separate, opt-in settings. A second launch cannot create another session owner. On macOS, move the app out of the disk image before enabling login. Login registration is per user through a LaunchAgent on macOS, Run on Windows or XDG Autostart on Linux.

| Action | macOS | Windows | Linux |
| --- | --- | --- | --- |
| Start or stop | ⌘⌥⇧ A | Ctrl+Alt+Shift+A | Desktop shortcut shown in Settings |
| Add 15 minutes | ⌘⌥⇧ E | Ctrl+Alt+Shift+E | Desktop shortcut shown in Settings |
| Configurable tray action | Right-click, ⌥ Option + left-click or Control + left-click | Primary click | Primary activation, if forwarded |

**On Mac, a plain left-click always opens or closes the menu.** Choose **Settings → Tray icon action → Start / Stop** or **+15 min** for a quick action. Hold ⌥ Option or Control and left-click the menu bar icon, or just right-click it. All three gestures run the same action, even with global shortcuts turned off. The default **Menu** setting makes all three open the menu. If an action cannot run, the panel opens.

Global shortcuts are off by default. On Mac the keys use the physical US positions. Toggle controls your manual session. Extend adds 15 minutes to a running duration timer. The panel explains unavailable actions. A conflicting key is identified in Settings. Both keys stay unregistered until you retry. On battery the icon refreshes less often while idle. Transitions, hover and the visible preview retain their normal timing.

**Status** shows the session, current power source and installed version. When motion is off, the power source stays visible alongside that setting. **Check for updates** requests the latest stable release from GitHub only on demand. A newer release opens in the browser on a separate click. Installation is manual.

## Local AI agents (MCP)

Ask an agent to keep the computer awake while it builds a project. A second chat can request the display for an export. When the export finishes, the display can dim again while the build keeps running. Stopping your manual timer leaves both agents’ jobs alone. Expand **AI jobs** to review each job’s deadline and limitations. **Remove protection** releases only the selected request. Its process keeps running.

### Connect once

1. Run AmphetamineNet 1.2.0 or later. Turn on **Settings → General → Local agents (MCP)** and keep the app running. Access is off by default.
2. Configure a local `stdio` server in your MCP client. Set the command to the absolute path of the same executable and pass `--mcp` as its only argument. For a local Release build on macOS, run this from the project root in a second terminal.

   ```sh
   codex mcp add amphetaminenet -- "$PWD/bin/Release/net10.0/AmphetamineNet" --mcp
   ```

3. In a new chat, ask **“Call `awake_status` without arguments and report the active jobs. Don’t start a session.”** A response with `activeJobs`, `pendingJobs` and `manualActive` confirms the desktop app is reachable. Listing the tools alone only tests the bridge.

### Use it in a chat

> Keep my Mac awake while you run the tests. Let the display sleep. Create a separate job for this chat, confirm it is active and release only that job on completion or error.

Each task gets a fresh `requestId` and its own `leaseId` from `awake_acquire`. Use the same connection and lease to check, change or release that job. The app combines active requests and releases its last hold when they all finish. The OS decides when to sleep.

**If the agent disconnects**, a timed job still expires. An indefinite job stays active until you expand **AI jobs**, select it with the arrows and choose **Remove protection**. Disabling MCP blocks further commands and preserves existing jobs.

[Подключение на русском, примеры для двух чатов и описание инструментов](docs/mcp.ru.md)

## Windows and Linux

- **Windows** uses separate `SystemRequired` and `DisplayRequired` Power Requests. After a wake notification the app rechecks the deadline and conditions before renewing the requests. Modern Standby on battery can limit their duration.
- **Linux** uses a systemd-logind sleep inhibitor. Keeping the display on requires a graphical session with `DBUS_SESSION_BUS_ADDRESS` and `org.freedesktop.ScreenSaver`. If the display request fails or its service disappears, the app reports the missing display protection.
- For **Linux shortcuts**, run `./install-desktop.sh` inside the extracted application folder if your desktop requires an application ID. Then enable shortcuts in Settings and accept the desktop dialog. The [GlobalShortcuts portal](https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.GlobalShortcuts.html) decides which keys are available. If it returns no saved bindings after a restart, enable them again in Settings. Run `./install-desktop.sh --uninstall` before moving or removing the folder.
- The closed-lid option requires a Mac with a detected lid sensor.

## Requirements

- Desktop session on **[macOS 14+ for .NET 10](https://learn.microsoft.com/en-us/dotnet/core/install/macos)** (the package deployment target is 12.0), **Windows** or **Linux**. Linux requires systemd-logind for the system inhibitor.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (for building from source)
- Xcode Command Line Tools (`clang`) for building the native libraries on a Mac.

## Build & run

```bash
git clone https://github.com/RASLK/AmphetamineNet.git
cd AmphetamineNet
dotnet restore
```

### Run from source on macOS

`run-macos.sh` builds the app and runs it with the environment variables for the macOS 26 render-timer workaround.

```bash
./run-macos.sh          # Debug build
./run-macos.sh Release  # Release build
```

The macOS script writes process output to `/tmp/amphetamine-net-run.log`. The app writes diagnostics to `amphetamine-net.log` in the directory returned by `Path.GetTempPath()` on each platform.

### Plain `dotnet run`

```bash
dotnet run -c Release
```

On macOS, the standard .NET 10 apphost launch loads the CVDisplayLink fix directly. The first click reuses a hidden, premeasured flyout. Launching the executable directly can still use the relaunch fallback. Windows and Linux use their standard launch commands.

### Local self-contained builds

The project defaults to version `1.3.0`. When building on a Mac, `AmphetamineNet.csproj` compiles the native libraries for the selected macOS RID.

```bash
dotnet publish AmphetamineNet.csproj -c Release -r osx-arm64 --self-contained true -o publish/osx-arm64
dotnet publish AmphetamineNet.csproj -c Release -r osx-x64 --self-contained true -o publish/osx-x64
dotnet publish AmphetamineNet.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64
dotnet publish AmphetamineNet.csproj -c Release -r linux-x64 --self-contained true -o publish/linux-x64
```

Run the executable from its output directory on the matching OS and architecture. Linux still requires the desktop system libraries and the services used by its power requests.

### Build a DMG locally

The macOS Release single-file build precompiles assemblies individually with ReadyToRun. The DMG handles compression. This trades installation size for a faster first menu frame. Plain `dotnet run` still uses the development build path. To measure startup, build once and launch the published executable on the matching Mac.

```bash
version=1.3.0

dotnet publish AmphetamineNet.csproj -c Release -r osx-arm64 -o publish/osx-arm64 --self-contained true \
  -p:Version="$version" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

packaging/macos/create-app-dmg.sh \
  publish/osx-arm64/AmphetamineNet "$version" "dist/AmphetamineNet-${version}-macos-arm64.dmg" \
  Assets/tray.png publish/osx-arm64/libcvdisplaylink_fix.dylib
```

### GitHub Actions (CI)

| Workflow | Purpose |
| --- | --- |
| `ci.yml` | Builds and tests in Release on macOS, Windows and Ubuntu on pushes and pull requests to `main`, manual runs and calls via `workflow_call`. Release calls also build the versioned Windows x64 ZIP and Linux x64 TAR.GZ. |
| `macos-pack.yml` | Builds separate DMGs for Apple Silicon (`osx-arm64`) and Intel (`osx-x64`). Runs manually or from either release workflow. |
| `release.yml` | Pushing a single `vX.Y.Z` tag runs CI and packaging with that version, then publishes the release. A manual run with a version and no tag runs checks and builds packages without publishing. |
| `release-branch.yml` | A separate push to `release` increments the patch of the latest stable `vX.Y.Z` tag, creates the next tag and runs the release jobs. A retry reuses the stable tag already on that commit. |
| `release-publish.yml` | Checks the tag commit and the four packages before publishing a draft. A separate job updates the Homebrew tap for a newer stable version. A retry preserves an already published release. |

Use one release path per version. For a manually chosen version, check the tags on GitHub and push only the intended tag. The automatic patch release uses a separate push to `release`.

Each package has a corresponding `.sha256sum` file. For example, version `1.3.0` uses `AmphetamineNet-1.3.0-win-x64.zip` and `AmphetamineNet-1.3.0-linux-x64.tar.gz`. These self-contained archives hold an application folder. Extract the archive and run `AmphetamineNet.exe` on Windows or `./AmphetamineNet` on Linux from that folder.

**macOS note:** DMGs are unsigned (no Apple Developer ID). On first launch, right-click the app
→ **Open** to bypass Gatekeeper's unidentified-developer warning.

Run the tests locally with the following command.

```bash
dotnet test Tests/AmphetamineNet.Tests.csproj -c Release
```

The tests verify application behavior with simulated responses from the OS. Real desktop, hardware sleep, lid and battery behavior require testing on the target systems.

## Architecture

```
AmphetamineNet/
  App.axaml(.cs)          # Avalonia lifecycle, tray icon + menu, window activation policy
  Program.cs               # entry point, macOS 26 CVDisplayLink relaunch workaround
  Services/
    AppSettings.cs          # JSON-persisted user settings
    Localization.cs         # tray UI strings for major languages
    TrayIconPainter.cs      # mode and option glyphs for tray and panel (SkiaSharp)
    AwakeSession.cs          # session lifecycle, timing and recovery
    SharedPowerRequests.cs  # combines independent sessions into one OS request
    AgentSessions.cs        # per-job options, lifetime and ownership
    McpProtocol.cs          # stdio and tool descriptions
    McpPipe.cs              # local desktop transport
    IKeepAwakeProvider.cs    # platform provider contract
    MacKeepAwakeService.cs  # IOPM assertions, clamshell state, pmset orchestration
    WindowsKeepAwakeProvider.cs # Windows Power Requests
    LinuxKeepAwakeProvider.cs   # logind and D-Bus screen inhibition
    PowerProtect.cs          # opt-in macOS pmset authorization and recovery
  Native/
    IoKitNative.cs           # IOKit / CoreFoundation P/Invoke declarations
    MacAppActivation.cs      # Accessory ↔ Regular NSApplication activation policy switching
    cvdisplaylink_fix.c       # interpose dylib source for the macOS 26 render-timer crash
  ViewModels/               # MVVM view models (CommunityToolkit.Mvvm)
  Views/                    # session panel, tray menu and custom duration dialog
  Tests/                    # isolated app and provider tests
```

## License

[MIT](./LICENSE) © Ruslan Khairulin
