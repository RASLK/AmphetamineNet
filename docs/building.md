# Build, test and release AmphetamineNet

[Quick start](../README.md) · [Run locally](#build-and-run) · [Tests](#tests) · [Release workflows](#release-workflows) · [Architecture](#architecture)

Run commands from the repository root unless you are cloning it. Installing a published package requires no SDK.

## Requirements

- Desktop session on **[macOS 14+ for .NET 10](https://learn.microsoft.com/en-us/dotnet/core/install/macos)** (the package deployment target is 12.0), **Windows** or **Linux**. Linux requires systemd-logind for the system inhibitor.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (for building from source)
- Xcode Command Line Tools (`clang`) for building the native libraries on a Mac.

## Build and run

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

### Run with the .NET CLI

```bash
dotnet run -c Release
```

On macOS, the standard .NET 10 apphost launch loads the CVDisplayLink fix directly. The first click reuses a hidden, premeasured flyout. Launching the executable directly can still use the relaunch fallback. Windows and Linux use their standard launch commands.

### Publish a self-contained build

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

## Release workflows

| Workflow | Purpose |
| --- | --- |
| `ci.yml` | Builds and tests in Release on macOS, Windows and Ubuntu on pushes and pull requests to `main`, manual runs and calls via `workflow_call`. Release calls also build the versioned Windows x64 ZIP and Linux x64 TAR.GZ. |
| `macos-pack.yml` | Builds separate DMGs for Apple Silicon (`osx-arm64`) and Intel (`osx-x64`). Runs manually or from either release workflow. |
| `release.yml` | Pushing a single `vX.Y.Z` tag runs CI and packaging with that version, then publishes the release. A manual run with a version and no tag runs checks and builds packages without publishing. |
| `release-branch.yml` | A separate push to `release` increments the patch of the latest stable `vX.Y.Z` tag, creates the next tag and runs the release jobs. A retry reuses the stable tag already on that commit. |
| `release-publish.yml` | Checks the tag, hashes and application versions before creating a draft. The publication queue includes the Homebrew update for stable releases. A retry preserves an already published release. |
| `sync-readmes.yml` | Previews the latest stable download links on `main` when either release workflow completes, a release is published, or a maintainer starts it manually. A weekly run checks the downloads again. |
| `docs.yml` | Checks Markdown, local links, anchors, images and synchronization tests. Pushes to main, weekly checks and manual runs also check external links. |

Use one release path per version. For a manually chosen version, check the tags on GitHub and push only the intended tag. The automatic patch release uses a separate push to `release`.

## Keep downloads current

Run from the repository root with Python 3.10 or later. The first command uses fixtures only. The second reads public release metadata, the four checksum files, the release cask and the public Homebrew tap. Both leave the working tree unchanged.

```sh
python3 -B -m unittest discover -s .github/scripts
python3 -B .github/scripts/sync_readmes.py --check
```

For a full check, install PowerShell 7 (`pwsh`) and 7-Zip with APFS support (`7zz` or `7z`). On macOS or Linux, run the following command. If a standalone Python on Mac lacks its own CA bundle, use the system bundle by setting `SSL_CERT_FILE=/etc/ssl/cert.pem` for that command.

```sh
python3 -B .github/scripts/sync_readmes.py --verify-downloads --check
```

It downloads one package at a time into a temporary directory, checks its size and SHA-256 against GitHub and the checksum file, then reads the packaged metadata. Windows and Linux checks cover the launcher and the assembly and product versions in the DLL. Mac checks cover both version fields in the app’s `Info.plist` and the Mach-O CPU type. The check never launches the app. It cannot confirm OS permissions, hardware behavior or actual startup.

Omit `--check` to update the local files. Read the resulting diff before publishing.

### What changes automatically

- [Platform catalog](../.github/scripts/release_platforms.py) supplies build matrices, filenames, release rows and cask suffixes. When adding a target, also implement its packaging and version reader and add its link in catalog order to each language.
- Each [registered README](../.github/scripts/readme_layout.py) has one pair of `release-links:start` and `release-links:end` comments. Only the version label, the release URL and the four download URLs change. Historical notes keep their original versions.
- The checks compare key instructions with the app’s language catalogs. Review the wording, platform limitations and image captions by hand when behavior changes.
- The tap must match the release cask, allowing the same legacy `auto_updates true` removal as the publishing workflow. A failed tap update blocks synchronization. Check **Update Homebrew Tap** and rerun it before starting **Sync release links** again.

### Safe publication

The default is a read-only preview in the Actions log. Only the repository variable `AUTO_SYNC_READMES=true` enables a separate job with write access to `main`. This applies to every sync trigger. Remove the variable to restore preview mode.

The write job checks the release identity and Homebrew again. It retries an unrelated concurrent edit up to three total attempts, without a force push. A new release, a different patch, changed automation or a rejected permission check stops publication. Inspect the diff and rerun **Sync release links** from `main` for a fresh preview.

## Tests

Run the tests locally with the following command.

```bash
dotnet test Tests/AmphetamineNet.Tests.csproj -c Release
```

The tests verify application behavior with simulated responses from the OS. Real desktop, hardware sleep, lid and battery behavior require testing on the target systems.

CI runs the Mac tests and packages both DMGs on `macos-26-intel`. Each build checks the target architecture with `lipo` and verifies the disk image with `hdiutil verify`.

## Stack

AmphetamineNet is an open-source alternative to [Amphetamine](https://apps.apple.com/app/amphetamine/id937984704).

| Layer | Technology |
| --- | --- |
| UI | Avalonia 12, FluentTheme |
| Runtime | .NET 10 (LTS) |
| MVVM | CommunityToolkit.Mvvm (source generators) |
| Power management | IOKit and optional Power Protect on macOS, Power Requests on Windows, logind and ScreenSaver D-Bus on Linux |
| Native interop | `objc_msgSend` for macOS window activation, Win32 for Windows Power Requests |
| Packaging | macOS DMGs built with `hdiutil`, self-contained ZIP for Windows x64 and TAR.GZ for Linux x64 |

## Architecture

```text
AmphetamineNet/
  App.axaml(.cs)          # Avalonia lifecycle, tray icon + menu, window activation policy
  Program.cs               # entry point, macOS 26 CVDisplayLink relaunch workaround
  Services/
    Locales/                # 30 embedded language catalogs
    AwakeSession.Editing.cs # personal session time changes
    AppSettings.cs          # JSON-persisted user settings
    Localization.cs         # resource lookup and language selection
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
    FoldArtwork.h            # macOS menu bar artwork
    mac_status_item.m        # AppKit status item and input
    IoKitNative.cs           # IOKit / CoreFoundation P/Invoke declarations
    MacAppActivation.cs      # Accessory ↔ Regular NSApplication activation policy switching
    cvdisplaylink_fix.c       # interpose dylib source for the macOS 26 render-timer crash
  ViewModels/               # MVVM view models (CommunityToolkit.Mvvm)
  Views/                    # session panel, tray menu and custom duration dialog
  Tests/                    # isolated app and provider tests
```
