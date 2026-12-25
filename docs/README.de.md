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
[![Platforms: macOS, Windows, Linux](https://img.shields.io/badge/platform-macOS%20%7C%20Windows%20%7C%20Linux-lightgrey.svg)](#voraussetzungen)

AmphetamineNet hält den Computer für eine festgelegte Zeit oder unbegrenzt wach und läuft unter **macOS, Windows und Linux**. Es ist eine quelloffene Alternative zu [Amphetamine](https://apps.apple.com/app/amphetamine/id937984704) auf Basis von **Avalonia + .NET 10**.

## Stack

| Schicht | Technologie |
| --- | --- |
| UI | Avalonia 12, FluentTheme |
| Runtime | .NET 10 (LTS) |
| MVVM | CommunityToolkit.Mvvm (Source-Generatoren) |
| Energieverwaltung | IOKit und optionales Power Protect unter macOS, Power Requests unter Windows, logind und ScreenSaver-D-Bus unter Linux |
| Native Schnittstellen | `objc_msgSend` zur Fensteraktivierung unter macOS, Win32 für die Power Requests |
| Paketierung | macOS-DMGs mit `hdiutil`, eigenständige ZIP-Archive für Windows x64 und TAR.GZ-Archive für Linux x64 |

## Funktionen

- Das über das Tray erreichbare Bedienfenster zeigt den Sitzungsstatus, die aktiven Optionen, die verbleibende Zeit und das Sitzungsende. Unter Linux öffnet es sich beim Start auch auf Desktops ohne Tray.
- Über das Tray-Menü lassen sich Sitzungen starten, stoppen und bei laufendem Timer um 15 Minuten verlängern. Das Menü zeigt Warnungen und bietet bei verfügbarem Start Schnellzugriffe für 15, 30 und 60 Minuten. Unter **Timer** stehen alle Laufzeiten zur Auswahl. Die Wahl einer Laufzeit startet eine Sitzung oder startet den Timer neu.
- Zur Auswahl stehen **unbegrenzt**, 5 / 15 / 30 Minuten und 1 / 2 / 5 / 8 Stunden. Eine eigene Laufzeit von 1 bis 1.440 Minuten wird gespeichert.
- Mond, Uhr und ∞ stehen für Ruhe, Timer und unbegrenzte Laufzeit. Auf dem Mac zeigt ein flaches, trapezförmiges Notebook den Schutz bei geschlossenem Deckel an. Die kontrastreiche Füllung bedeutet, dass der Bildschirm eingeschaltet bleibt. Unter Windows und Linux zeigt ein Monitorrahmen diese Option an. Ein Ausrufezeichen weist auf eine nicht angewendete Option hin.
- **Display wach halten** fordert an, das Display eingeschaltet zu lassen. **Geschlossenen Deckel erlauben** aktiviert die optionale macOS-Funktion. Der Status meldet fehlende Optionen und eine erforderliche Wiederholung der Wiederherstellung.
- Sprache und Einstellungen bleiben gespeichert. `AmphetamineNet/settings.json` liegt unter dem Anwendungsdatenverzeichnis des Benutzers. Die Sprache lässt sich im Tray-Menü oder im Bedienfenster ändern.
- Eine Interpose-Dylib umgeht den `Avalonia.Native`-Render-Timer-Absturz unter macOS 26 (`CVDisplayLinkCreateWithActiveCGDisplays`, Fehler `-6661`).

## Wie „geschlossener Deckel“ funktioniert

**Geschlossenen Deckel erlauben** ist standardmäßig deaktiviert. Wenn beim Start einer Sitzung diese Option ausgewählt ist, prüft die App die bestehenden Ruhezustandseinstellungen. Für den geschlossenen Deckel verwendet sie IOKit und bei Bedarf Power Protect. Eine normale Sitzung verwendet IOKit und erfordert keine Administratorfreigabe.

Falls Power Protect erforderlich ist und die Regel fehlt, kann macOS die Freigabe zur Installation von `/etc/sudoers.d/amphetamine-net` anfordern. Die Regel erlaubt dem aktuellen Benutzer ausschließlich die beiden folgenden Befehle ohne Passwort.

```
/usr/bin/pmset -a disablesleep 1
/usr/bin/pmset -a disablesleep 0
```

Während der Sitzung prüft die App regelmäßig den Schutz bei geschlossenem Deckel. Beim Deaktivieren der Option oder beim Beenden der Sitzung stellt sie die Ruhezustandseinstellung wieder her, sofern sie diese geändert hat. Lässt sich die Wiederherstellung nicht bestätigen, bietet die App einen erneuten Versuch an. Das tatsächliche Verhalten beim Schließen des Deckels hängt vom Mac und seiner Stromversorgung ab.

## Windows und Linux

- **Windows** verwendet getrennte Power Requests vom Typ `SystemRequired` und `DisplayRequired`. Windows kann die Anforderungen beim manuellen Wechsel in den Ruhezustand beenden. Im Akkubetrieb kann Modern Standby ihre Dauer begrenzen.
- **Linux** verwendet einen systemd-logind-Inhibitor für den Ruhezustand. Zum Wachhalten des Displays sind eine grafische Sitzung mit `DBUS_SESSION_BUS_ADDRESS` und `org.freedesktop.ScreenSaver` erforderlich. Die App meldet, wenn die Display-Anforderung fehlschlägt oder der Dienst ausfällt.
- Die Deckeloption steht unter macOS zur Verfügung.

## Voraussetzungen

- Grafische Sitzung unter **macOS 12+**, **Windows** oder **Linux**. Der Linux-Inhibitor benötigt systemd-logind.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (zum Bauen aus dem Quellcode)
- Xcode Command Line Tools (`clang`) zum Bauen der nativen Bibliotheken auf einem Mac.

## Bauen & starten

```bash
git clone https://github.com/RASLK/AmphetamineNet.git
cd AmphetamineNet
dotnet restore
```

### Unter macOS aus dem Quellcode starten

`run-macos.sh` baut die App und startet sie mit den Umgebungsvariablen, die das Problem mit dem Render-Timer unter macOS 26 umgehen.

```bash
./run-macos.sh          # Debug-Build
./run-macos.sh Release  # Release-Build
```

Das macOS-Skript schreibt die Prozessausgabe nach `/tmp/amphetamine-net-run.log`. Die App schreibt ihre Diagnose in `amphetamine-net.log` im Verzeichnis, das `Path.GetTempPath()` auf der jeweiligen Plattform liefert.

### Einfaches `dotnet run`

```bash
dotnet run -c Release
```

Diesen Befehl kannst du unter Windows oder Linux im Quellcodeverzeichnis ausführen. Er funktioniert auch unter macOS. Dort kann die App mit `DYLD_INSERT_LIBRARIES` neu starten, um den vom Ziel `BuildCvDisplayLinkFix` erstellten CVDisplayLink-Fix zu laden.

### Lokale eigenständige Builds

Die Standardversion des Projekts ist `1.1.0`. Auf einem Mac baut `AmphetamineNet.csproj` die nativen Bibliotheken für den gewählten macOS-RID.

```bash
dotnet publish AmphetamineNet.csproj -c Release -r osx-arm64 --self-contained true -o publish/osx-arm64
dotnet publish AmphetamineNet.csproj -c Release -r osx-x64 --self-contained true -o publish/osx-x64
dotnet publish AmphetamineNet.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64
dotnet publish AmphetamineNet.csproj -c Release -r linux-x64 --self-contained true -o publish/linux-x64
```

Starte das Programm aus dem Ausgabeverzeichnis auf dem passenden Betriebssystem und der Zielarchitektur. Unter Linux bleiben die Systembibliotheken der grafischen Umgebung und die für die Energieverwaltung verwendeten Dienste erforderlich.

### DMG lokal bauen

```bash
version=1.1.0

dotnet publish AmphetamineNet.csproj -c Release -r osx-arm64 -o publish/osx-arm64 --self-contained true \
  -p:Version="$version" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

packaging/macos/create-app-dmg.sh \
  publish/osx-arm64/AmphetamineNet "$version" "dist/AmphetamineNet-${version}-macos-arm64.dmg" \
  Assets/tray.png publish/osx-arm64/libcvdisplaylink_fix.dylib
```

### GitHub Actions (CI)

| Workflow | Zweck |
| --- | --- |
| `ci.yml` | Erstellt und testet die Release-Builds unter macOS, Windows und Ubuntu bei Pushes und Pull Requests für `main`, bei manueller Ausführung und bei Aufrufen über `workflow_call`. Für eine Veröffentlichung erstellt CI zusätzlich ein ZIP für Windows x64 und ein TAR.GZ für Linux x64 mit der Version im Namen. |
| `macos-pack.yml` | Erstellt je ein DMG für Apple Silicon (`osx-arm64`) und Intel (`osx-x64`). Läuft manuell oder als Teil eines der beiden Release-Workflows. |
| `release.yml` | Der Push eines einzelnen Tags `vX.Y.Z` startet CI und erstellt die Pakete für diese Version. Anschließend wird das Release veröffentlicht. Ein manueller Lauf mit Version ohne Tag führt die Prüfungen aus und erstellt die Pakete ohne Veröffentlichung. |
| `release-branch.yml` | Ein separater Push auf `release` erhöht die Patchnummer des neuesten stabilen Tags `vX.Y.Z`, legt den nächsten Tag an und startet die Veröffentlichung. |
| `release-publish.yml` | Veröffentlicht das GitHub-Release mit allen vier Paketen und einem Homebrew-Cask, sobald alle Prüfungen und Paket-Builds erfolgreich waren. Danach aktualisiert der Workflow den Homebrew-Tap. |

Wähle für jede Version einen einzigen Weg zur Veröffentlichung. Wenn du die Version selbst festlegst, prüfe die Tags auf GitHub und pushe nur den vorgesehenen Tag. Die automatische Erhöhung der Patchnummer erfolgt über einen separaten Push auf `release`.

Zu jedem Paket gehört eine `.sha256sum`-Datei. Für Version `1.1.0` heißen die Archive zum Beispiel `AmphetamineNet-1.1.0-win-x64.zip` und `AmphetamineNet-1.1.0-linux-x64.tar.gz`. Jedes enthält einen Ordner mit der eigenständigen Anwendung. Entpacke das Archiv und starte aus diesem Ordner `AmphetamineNet.exe` unter Windows oder `./AmphetamineNet` unter Linux.

**Hinweis zu macOS:** Die DMGs sind unsigniert (keine Apple Developer ID). Beim ersten Start
Rechtsklick auf die App → **Öffnen**, um Gatekeepers Warnung vor nicht identifizierten
Entwicklern zu umgehen.

Dieser Befehl führt die Tests lokal aus.

```bash
dotnet test Tests/AmphetamineNet.Tests.csproj -c Release
```

Die Tests prüfen das Verhalten der App mit simulierten Antworten des Betriebssystems. Desktop-Integration, tatsächlicher Ruhezustand, Deckel und Akkubetrieb müssen auf den Zielsystemen geprüft werden.

## Architektur

```
AmphetamineNet/
  App.axaml(.cs)          # Avalonia-Lebenszyklus, Tray-Symbol + Menü, Fensteraktivierungsrichtlinie
  Program.cs               # Einstiegspunkt, Neustart-Umgehung für CVDisplayLink unter macOS 26
  Services/
    AppSettings.cs          # JSON-persistierte Benutzereinstellungen
    AwakeSession.cs          # Sitzungsablauf, Timer und Wiederherstellung
    IKeepAwakeProvider.cs    # Schnittstelle für die Plattformanbieter
    MacKeepAwakeService.cs  # IOPM-Assertions, Deckelzustand, pmset-Orchestrierung
    WindowsKeepAwakeProvider.cs # Windows Power Requests
    LinuxKeepAwakeProvider.cs   # logind und D-Bus für Ruhezustand und Display
    PowerProtect.cs          # optionale pmset-Freigabe und Wiederherstellung unter macOS
  Native/
    IoKitNative.cs           # P/Invoke-Deklarationen für IOKit / CoreFoundation
    MacAppActivation.cs      # Umschalten der NSApplication-Aktivierungsrichtlinie Accessory ↔ Regular
    cvdisplaylink_fix.c       # Quelle der Interpose-Dylib für den Render-Timer-Absturz unter macOS 26
  ViewModels/               # MVVM-View-Modelle (CommunityToolkit.Mvvm)
  Views/                    # Bedienfenster, Tray-Menü und Dialog für eigene Laufzeiten
  Tests/                    # isolierte Tests für App und Plattformanbieter
```

## Lizenz

[MIT](../LICENSE) © Ruslan Khairulin
