# Use AmphetamineNet

[Install](../README.md) · [Session controls](#session-controls) · [Tray icon](#reading-the-tray-icon) · [Shortcuts](#settings-and-quick-actions) · [Connect an AI agent](#local-ai-agents-mcp)

## What’s new in 1.3.0

- **Edit a running session.** Use the pencil to change the end time while protection stays active. Undo for up to eight seconds if the previous end time is still in the future.
- **See who is keeping the computer awake.** The tray and header combine your protection with AI jobs. Your own timer stays next to your controls.
- **Personalize the panel.** Preview all 18 themes, save favorites, adjust intensity or follow a daily schedule. On short displays, smaller artwork and tighter gaps leave more room for controls.
- **Launch and controls.** The Mac app prepares the flyout before the first click. The app includes 30 language catalogs and optional haptic feedback on compatible Mac trackpads.

[Changes since v1.2.0](https://github.com/RASLK/AmphetamineNet/compare/v1.2.0...v1.3.0) · [Verification notes in Russian](verification.ru.md)

## Features

- On macOS, click the menu bar icon to open the controls below it. Click again or switch windows to dismiss without stopping the session. If the menu bar is still being laid out, the flyout uses the click location. Without a usable position, it opens at the top right of the primary work area after three short checks. **Appearance** lets you hide the countdown next to the icon. Windows uses the primary click for the flyout and the secondary click for the native menu. Linux keeps the startup window and can open a flyout when the desktop forwards activation and X11 supplies a pointer location.
- **Until** takes a local time today or tomorrow. **Process** follows an already running process by PID and start time. Losing access or exiting ends the session. Stopping a session never terminates the selected process.

### Power and profiles

- Set **Only on AC power** before starting or change it for the current personal timer, deadline or unlimited session. An in-session change lasts for this session only. On battery or unknown power, only sessions that require AC pause. A duration resumes with its remaining time. Absolute deadlines and process exits still apply during the pause.
- Use **Profiles** to save named combinations of duration, display, lid and power options. A profile starts one session without changing the usual quick-start preferences.

### Appearance

- Choose **Themes** at the bottom of the panel. Keep **System** (default) or select one of 18 illustrated themes. The panel and custom timer use the same palette. Changing themes keeps the current session and its deadline.
- **Animations** controls the tray icon, flyout transitions and landscape. The landscape pauses when you minimize or close the panel or switch to the mini panel. The native macOS tray also respects **Reduce Motion** without changing the saved preference. With animations off, the scene still shows how far the timer has progressed.

### Session controls

- Open the panel from the tray to see the session status, applied options, remaining time and end time. On Linux the panel opens at startup, including on desktops without a tray. Minimize the main window to keep the session running. Closing it requests app exit. Active AI jobs must finish or be released first.
- The tray menu shows status and warnings, offers start and stop, and lets you extend a timed session by 15 minutes. Quick starts for 15, 30 and 60 minutes appear when available. Choose the full set of durations from **Timer**. Selecting a duration starts a session or restarts its timer.
- Use the pencil to edit a personal timer, deadline or unlimited session. Profiles, processes and AI jobs keep their own conditions. When there are no AI jobs you can also click the countdown. **+15 min** extends the existing timer. A new duration starts counting from now. **Until** lets you change the date and time. **Undo** restores the previous end for up to eight seconds if it has not expired. Editing the time keeps protection in place and leaves AI jobs untouched. Esc discards a draft. The custom timer dialog closes if the original timer expires, changes or is replaced. During an option update it keeps your input until you can confirm it.
- In the flyout, use **∞** to switch from a regular timer to an unlimited session. The same button now starts a fresh timer for your last duration, or one hour if you have yet to choose one. Click anywhere on an option row to toggle it.
- Presets are **Indefinitely**, 5 / 15 / 30 minutes and 1 / 2 / 5 / 8 hours. A custom duration accepts 1–1,440 minutes and is remembered.
- Choose **Mini panel · always on top** for a live countdown with extend and stop controls. Expand it with Esc. Both the mini panel and the editor show which AI protection will remain when you stop your session. While power is being checked, **Stop** ends your personal session. Esc leaves it running. On Linux, the tray shows the deadline and the panel shows seconds. During a session the switches show the options accepted by the OS. After a partial failure, retry or save the working mode.
- **Keep display awake** requests that the display stay on. **Allow closed lid** enables the optional macOS feature described below. The status shows when a requested feature could not be applied or when restoring sleep needs a retry.

### Language and compatibility

- All 30 interface languages have complete embedded catalogs. Language and settings persist between launches. Settings are stored in `AmphetamineNet/settings.json` under the user application-data directory. Change the language from the tray or the panel.
- A small interpose dylib provides a workaround for the `Avalonia.Native` render-timer crash on macOS 26 (`CVDisplayLinkCreateWithActiveCGDisplays`, error `-6661`).

## Reading the tray icon

The tray shows **combined protection across all active sessions**. If your timer has 10 minutes left and an AI job needs the computer and display for another 35, the tray and header show **35:00**. Your controls show **10:00**. Stopping your timer leaves the AI job running. Expand **AI jobs** to check each deadline.

### Display, lid and power on Mac

Read the shape first, then the fill. The table shows a dark menu bar. On a light menu bar the fills reverse. The lid represents the request macOS accepted, regardless of the physical lid position.

| Active protection | Shape | Fill |
| --- | --- | --- |
| Computer only | Open laptop | Dark display |
| Computer and display | Open laptop | Bright display |
| Closed-lid operation | Low profile | Dark cover |
| Display and closed-lid operation | Low profile | Bright cover |

![Version 1.3.0 starts an unlimited session with both options, pauses on battery, resumes on AC and stops](media/tray-power-v1.3.gif)

*Enlarged frames from the v1.3.0 macOS icon in New Year. Power changes are simulated.*

- A **lightning bolt on the left** appears when every active session requires AC power. If one job can continue on battery, the combined icon has no bolt.
- **∞** means unlimited protection. When you start with both options enabled, the lid closes first and the cover lights up next.
- **Two bars** mean paused. When AC power drops, the cover dims and the lid opens. After power returns, the icon moves back to the confirmed mode. The transition never delays the timer.
- A **clock** means timed, a **triangle** means tied to a process and a **crescent** means idle. A process or unlimited job leaves the combined end time open.

Turn off **Themes → Show time left in the menu bar** for the full landscape. The button stays 80 points wide, even when the timer changes from `1:00:00` to `59:59`.

### Themes and previews

Hover over the icon to see it respond or click to open the flyout. In **Appearance**, use the arrows or **Page Up** and **Page Down** to browse six previews at a time. Hover or focus a tile with **Tab** for 300 ms to preview the entire panel. Moving between tiles keeps the last preview visible until the next one is ready. On a page change the preview follows the newly focused tile. Hover takes priority until the pointer leaves, then keyboard focus takes over. Click to apply the theme. Click the star or press **F** to toggle a favorite. **System** is available on all three pages. The gallery reopens on the page with your current theme.

Under **Themes → Settings**, choose Calm, Standard or Vivid intensity. Automatic themes use local time. Sakura starts at 06:00, Forest at 10:00, Sunset at 17:00 and Cosmos at 21:00. Turning the schedule off brings back the last manual choice. Picking a theme applies it and turns the schedule off.

<details>
<summary>Earlier examples from v1.1.0 · countdown, switches and all 18 themes</summary>

The menu, switches and power indicator changed in v1.3.0. See the current icon above.

![Browsing all three pages and applying the new themes during an unlimited session](media/tray-gallery.gif)

![Opening the flyout, visiting Until and Profiles, and selecting New Year](media/tray-modes.gif)

**Appearance → Show time left in the menu bar** controls the digits beside the laptop on macOS. Turn it off for a full-size laptop and landscape. The timer keeps running and the flyout still shows the exact time. In both layouts the line along the base shortens in 16 steps. Below an hour the digits grow slightly. The menu bar button stays 80 points wide.

![The countdown changes from 1:00:00 to 59:59, responds to hover, then shows two later points in the session](media/tray-timer.gif)

**Check the silhouette.** When macOS accepts the closed-lid request, the display pivots on its hinge. The keyboard and trackpad appear briefly before the outer cover settles over them. The session symbol is visible on the cover. The icon does not track the physical lid position. Display protection changes the entire visible surface. It turns bright on a dark menu bar and dark on a light one. With both options enabled, the cover carries the same contrast. Windows and Linux use a monitor outline for display protection and two pins for AC power. An orange exclamation mark indicates partial protection.

![Unlimited sessions, display protection, showing and hiding the countdown, and closed-lid mode in New Year](media/tray-options.gif)

**Hover anywhere on an option row.** In New Year, snow swirls inside the globe, a sleigh flies above the closed laptop and a light travels along the power cable. Click the artwork, label or switch to change the option. [Compare the three animated controls in all 18 themes](media/tray-illustrations-ru.gif) (Russian captions).

![Animated snow globe, sleigh and power cable](media/tray-snow.gif)

These GIFs pair frames from the AppKit button and the Avalonia flyout on a plain background. The test session simulates power responses and pointer events. The timer example skips ahead to 30:00 and 9:59.

### Watch the landscape change

The theme flows across the header, paper, margins, controls and option artwork. Liquid Glass uses painted reflections in the panel. On macOS 26 and later, builds with the corresponding SDK use an AppKit glass backing under the active menu bar icon. Reduce Transparency and Increase Contrast select the opaque fallback.

![All 18 flyout themes with animated borders and option artwork](media/tray-seasons.gif)

Snow builds up on the roof and the fir tree in **New Year**. The sun sets behind the ridge in **Sunset**, the moon rises in **Midnight** and the sun rises in **Daylight**. In **Forest**, fireflies light up the clearing. Reflections move across the surface in **Liquid Glass**.

The second page adds **Aurora**, **Ocean**, **Sakura**, **Dunes**, **Cosmos** and **Metropolis**. As the timer runs down, the northern lights rise, a sailboat moves, blossoms open, the sun dips, a ringed planet travels across the sky and city windows light up. Turning off animation preserves these progress cues.

The third page features **Rain**, **Koi**, **Vinyl**, **Express**, **Balloon** and **Ink**. Watch the record spin as the stylus moves inwards, follow the engine across a viaduct or see a crane rise above the mist.

A moon means idle, a clock means a timed session, ∞ means unlimited and a triangle means the session ends with a process. Two bars indicate a pause. Three dots indicate an operation in progress. A cross means a failure and the return arrow means sleep settings need to be restored.

</details>

## How "closed lid" works

**Allow closed lid** is off by default. It requires a Mac whose lid sensor is detected by macOS. A desktop Mac still supports keeping the computer and display awake. When you select it and start a session, the app checks existing sleep settings. It uses IOKit and, when needed, Power Protect. The default keep-awake session uses IOKit and needs no administrator prompt.

If Power Protect is needed and the rule is missing, macOS may prompt for administrator authorization to install `/etc/sudoers.d/amphetamine-net`. The rule grants the current user passwordless access to these two commands only.

```sh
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

**On Mac, a plain left-click always opens or closes the menu.** Choose **Settings → Controls → Tray icon action → Start / Stop** or **+15 min** for a quick action. Hold ⌥ Option or Control and left-click the menu bar icon, or just right-click it. All three gestures run the same action, even with global shortcuts turned off. The default **Menu** setting makes all three open the menu. If an action cannot run, the panel opens.

Global shortcuts are off by default. On Mac the keys use the physical US positions. Toggle controls your manual session. Extend adds 15 minutes to a running duration timer. The panel explains unavailable actions. A conflicting key is identified in Settings. Both keys stay unregistered until you retry. On battery the icon refreshes less often while idle. Transitions, hover and the visible preview retain their normal timing.

**Status** shows the session, current power source and installed version. When motion is off, the power source stays visible alongside that setting. **Check for updates** requests the latest stable release from GitHub only on demand. A newer release opens in the browser on a separate click. Installation is manual.

## Local AI agents (MCP)

Ask an agent to keep the computer awake while it builds a project. A second chat can request the display for an export. When the export finishes, the display can dim again while the build keeps running. Stopping your manual timer leaves both agents’ jobs alone. Expand **AI jobs** to review each job’s deadline and limitations. **Remove protection** releases only the selected request. Its process keeps running.

### Connect once

1. Open **Settings → General → Local agents (MCP)** in v1.3.0 or **Settings → Local agents (MCP)** in v1.2.0. Enable access and keep the app running. Access is off by default.
2. On the same computer, under the same user account, configure a local `stdio` server in your MCP client. Set the command to the absolute path of the same executable and pass `--mcp` as its only argument. For Codex on a Mac with the app installed in Applications from the DMG or Homebrew, run the following command.

   ```sh
   codex mcp add amphetaminenet -- /Applications/AmphetamineNet.app/Contents/MacOS/AmphetamineNet --mcp
   ```

   If you are running a local Release build instead, use this command from the project root.

   ```sh
   codex mcp add amphetaminenet -- "$PWD/bin/Release/net10.0/AmphetamineNet" --mcp
   ```

3. In a new chat, ask **“Call `awake_status` without arguments and report the active jobs. Don’t start a session.”** A response with `activeJobs`, `pendingJobs` and `manualActive` confirms the desktop app is reachable. Listing the tools alone only tests the bridge.

### Use it in a chat

> Keep my Mac awake while you run the tests. Let the display sleep. Create a separate job for this chat, confirm it is active and release only that job on completion or error.

Each task gets a fresh `requestId` and its own `leaseId` from `awake_acquire`. Use the same connection and lease to check, change or release that job. The app combines active requests and releases its last hold when they all finish. The OS decides when to sleep.

**If the agent disconnects**, a timed job still expires. An indefinite job stays active until you expand **AI jobs**, select it with the arrows and choose **Remove protection**. Disabling MCP blocks further commands and preserves existing jobs.

[Подключение на русском, примеры для двух чатов и описание инструментов](mcp.ru.md)

## Windows and Linux

- **Windows** uses separate `SystemRequired` and `DisplayRequired` Power Requests. After a wake notification the app rechecks the deadline and conditions before renewing the requests. Modern Standby on battery can limit their duration.
- **Linux** uses a systemd-logind sleep inhibitor. Keeping the display on requires a graphical session with `DBUS_SESSION_BUS_ADDRESS` and `org.freedesktop.ScreenSaver`. If the display request fails or its service disappears, the app reports the missing display protection.
- For **Linux shortcuts**, run `./install-desktop.sh` inside the extracted application folder if your desktop requires an application ID. Then enable shortcuts in Settings and accept the desktop dialog. The [GlobalShortcuts portal](https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.GlobalShortcuts.html) decides which keys are available. If it returns no saved bindings after a restart, enable them again in Settings. Run `./install-desktop.sh --uninstall` before moving or removing the folder.
- The closed-lid option requires a Mac with a detected lid sensor.
