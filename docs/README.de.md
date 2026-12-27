# AmphetamineNet

[![Neueste Version](https://img.shields.io/github/v/release/RASLK/AmphetamineNet?label=Version)](https://github.com/RASLK/AmphetamineNet/releases/latest) [![CI auf main](https://img.shields.io/github/actions/workflow/status/RASLK/AmphetamineNet/ci.yml?branch=main&label=CI)](https://github.com/RASLK/AmphetamineNet/actions/workflows/ci.yml) [![Lizenz](https://img.shields.io/github/license/RASLK/AmphetamineNet?label=Lizenz)](../LICENSE) [![Dateidownloads](https://img.shields.io/github/downloads/RASLK/AmphetamineNet/total?label=Downloads)](https://github.com/RASLK/AmphetamineNet/releases)

[English](../README.md) · [Русский](README.ru.md) · **Deutsch** · [Français](README.fr.md) · [中文](README.zh.md) · [日本語](README.ja.md)

AmphetamineNet hält deinen Computer bei Downloads, Präsentationen und langen Berechnungen wach. Du entscheidest, ob auch der Bildschirm eingeschaltet bleibt.

**[Download auswählen](#installation)** · [Neueste Version](https://github.com/RASLK/AmphetamineNet/releases/latest) · [Alle Versionen](https://github.com/RASLK/AmphetamineNet/releases) · [Neu in 1.3.0 (Englisch)](guide.md#whats-new-in-130) · [Anleitung (Englisch)](guide.md)

![Demo auf dem Mac mit Designauswahl und dem Menüleistensymbol im Leerlauf, in einer unbegrenzten Sitzung, in der Pause und nach dem Fortsetzen. Der Stromwechsel ist simuliert.](media/showcase-de.gif)

## Installation

<!-- release-links:start -->

[v1.3.0 · Prüfsummen (`.sha256sum`)](https://github.com/RASLK/AmphetamineNet/releases/tag/v1.3.0) · Die .NET-Laufzeit ist enthalten.

- **macOS 14+** — [Apple Silicon (DMG)](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-macos-arm64.dmg) / [Intel (DMG)](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-macos-intel.dmg). Ziehe die App in den Ordner „Programme“. Die App hat keine Apple-Developer-ID-Signatur.
- **Windows x64** — [ZIP](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-win-x64.zip). Entpacke das gesamte Archiv und starte `AmphetamineNet.exe`.
- **Linux x64** — [TAR.GZ](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-linux-x64.tar.gz). Entpacke das Archiv und starte im App-Ordner `./AmphetamineNet`. Du brauchst systemd-logind.

<!-- release-links:end -->

<details>
<summary>Homebrew und erster Start auf dem Mac</summary>

```sh
brew install --cask raslk/tap/amphetaminenet
```

Für ein Update mit Homebrew führe `brew upgrade --cask amphetaminenet` aus.

Öffne AmphetamineNet im Ordner „Programme“. Kann macOS den Entwickler nicht überprüfen, [lies die Anleitung von Apple](https://support.apple.com/de-de/102445). Wähle **Datenschutz und Sicherheit → Dennoch öffnen** nur, wenn du der Quelle vertraust.

</details>

## Erste Sitzung

1. Klicke auf das Symbol in der Menüleiste des Mac oder im Windows-Infobereich. Unter Linux öffnet sich das Fenster beim Start.
2. Aktiviere für eine Präsentation **Bildschirm eingeschaltet lassen**. Für einen Download kannst du die Option ausgeschaltet lassen.
3. Wähle unter **Timer** eine Dauer oder **∞**. Mit **Sitzung beenden** hebst du deinen Schutz auf.

Beim Schließen des Popup-Menüs läuft die Sitzung weiter. Minimiere unter Linux das Hauptfenster, damit die Sitzung weiterläuft. Beim Schließen des Hauptfensters versucht die App, sich zu beenden.

Mit dem Stift änderst du die Endzeit. **Rückgängig** ist acht Sekunden lang verfügbar, sofern die vorherige Endzeit noch in der Zukunft liegt.

**Bis Uhrzeit** legt das Ende fest. **Prozess** hält den Computer wach, solange der gewählte Prozess läuft. **Profile** speichern Einstellungen für weitere Sitzungen. [Sitzungsmodi (Englisch)](guide.md#features)

<details>
<summary>Vorschau aller 18 Designs</summary>

![Galerie aller 18 illustrierten Designs](media/themes.webp)

Unter **Designs** kannst du die Vorschau ansehen und Favoriten speichern. [Designs und Vorschauen (Englisch)](guide.md#themes-and-previews)

</details>

## Plattformvergleich

| Funktion | macOS | Windows | Linux |
| --- | --- | --- | --- |
| Bedienfeld öffnen | Menüleiste | Infobereich | Fenster beim Start. Das Popup-Menü braucht eine Aktivierung aus dem Infobereich und X11-Zeigerkoordinaten. |
| Ruhezustand verhindern | IOKit-Anforderung gegen Ruhezustand bei Inaktivität | `SystemRequired`-Anforderung. [Modern Standby begrenzt sie im Akkubetrieb](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-powersetrequest#remarks). | Sperre über systemd-logind |
| Bildschirm eingeschaltet lassen | Optionale IOKit-Anforderung | Optionale `DisplayRequired`-Anforderung | Optional. Erfordert `DBUS_SESSION_BUS_ADDRESS` und `org.freedesktop.ScreenSaver`. |
| Wach bei geschlossenem Deckel | Ein erkannter Deckelsensor ist nötig. Eine Administratorfreigabe kann nötig sein. | Nicht verfügbar | Nicht verfügbar |
| Globale Tastenkürzel | ⌘⌥⇧ A / E | Ctrl+Alt+Shift+A / E | Das `GlobalShortcuts`-Portal ist erforderlich. Die Desktop-Umgebung legt die Tasten fest. |
| Bei der Anmeldung öffnen | LaunchAgent pro Benutzer für die installierte `.app` | Run-Eintrag in der Benutzerregistrierung | XDG Autostart |

[Schutz bei geschlossenem Deckel](guide.md#how-closed-lid-works) · [Tastenkürzel](guide.md#settings-and-quick-actions) · [Windows und Linux einrichten](guide.md#windows-and-linux) (Englisch)

<details>
<summary>Symbol auf dem Mac</summary>

Ein flaches Notebook zeigt an, dass **Wach bei geschlossenem Deckel** aktiv ist. Eine kontrastreiche Fläche bedeutet, dass der Bildschirm eingeschaltet bleibt. Der Blitz erscheint, wenn alle aktiven Sitzungen Netzstrom benötigen. Zwei Balken zeigen eine Pause an.

Die Animation zeigt einen simulierten Wechsel auf Akkubetrieb mit aktivierter Option **Nur am Netz**.

![Neujahrsdesign mit simuliertem Wechsel auf Akkubetrieb und zurück. Die Sitzung pausiert und wird fortgesetzt.](media/tray-power-v1.3.gif)

</details>

## KI-Agenten verbinden

Aktiviere **Einstellungen → Allgemein → Lokale Agenten (MCP)**. Jeder Chat kann eine eigene Sitzung anfordern. Wenn du deinen Timer beendest, bleiben die anderen Aufträge aktiv. Prüfe nach einem Verbindungsabbruch **KI-Aufgaben**.

Lass die App geöffnet. Wähle im MCP-Client `stdio` und gib den vollständigen Pfad zur selben Programmdatei mit dem Argument `--mcp` an. Bitte den Agenten, `awake_status` aufzurufen.

[MCP einrichten (Englisch)](guide.md#local-ai-agents-mcp)

---

[Aus dem Quellcode bauen (Englisch)](building.md) · [Problem melden](https://github.com/RASLK/AmphetamineNet/issues) · [MIT](../LICENSE)
