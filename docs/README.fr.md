# AmphetamineNet

[![Dernière version](https://img.shields.io/github/v/release/RASLK/AmphetamineNet?label=Version)](https://github.com/RASLK/AmphetamineNet/releases/latest) [![CI sur main](https://img.shields.io/github/actions/workflow/status/RASLK/AmphetamineNet/ci.yml?branch=main&label=CI)](https://github.com/RASLK/AmphetamineNet/actions/workflows/ci.yml) [![Licence](https://img.shields.io/github/license/RASLK/AmphetamineNet?label=Licence)](../LICENSE) [![Téléchargements de fichiers](https://img.shields.io/github/downloads/RASLK/AmphetamineNet/total?label=T%C3%A9l%C3%A9chargements)](https://github.com/RASLK/AmphetamineNet/releases)

[English](../README.md) · [Русский](README.ru.md) · [Deutsch](README.de.md) · **Français** · [中文](README.zh.md) · [日本語](README.ja.md)

AmphetamineNet empêche la mise en veille de votre ordinateur pendant un téléchargement, une présentation ou un calcul. Vous pouvez aussi garder l’écran allumé.

**[Choisir un téléchargement](#installation)** · [Dernière version](https://github.com/RASLK/AmphetamineNet/releases/latest) · [Toutes les versions](https://github.com/RASLK/AmphetamineNet/releases) · [Nouveautés de la version 1.3.0 (en anglais)](guide.md#whats-new-in-130) · [Guide (en anglais)](guide.md)

![Démonstration sur Mac avec choix d’un thème et icône de la barre des menus au repos, en session illimitée, en pause puis à la reprise. Les changements d’alimentation sont simulés.](media/showcase-fr.gif)

## Installation

<!-- release-links:start -->

[v1.3.0 · Sommes de contrôle (`.sha256sum`)](https://github.com/RASLK/AmphetamineNet/releases/tag/v1.3.0) · Le runtime .NET est inclus.

- **macOS 14+** — [Apple Silicon (DMG)](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-macos-arm64.dmg) / [Intel (DMG)](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-macos-intel.dmg). Glissez l’app dans Applications. L’app ne porte pas de signature Apple Developer ID.
- **Windows x64** — [ZIP](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-win-x64.zip). Décompressez toute l’archive et lancez `AmphetamineNet.exe`.
- **Linux x64** — [TAR.GZ](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-linux-x64.tar.gz). Extrayez l’archive et exécutez `./AmphetamineNet` dans le dossier de l’application. Le service systemd-logind est requis.

<!-- release-links:end -->

<details>
<summary>Homebrew et premier lancement sur Mac</summary>

```sh
brew install --cask raslk/tap/amphetaminenet
```

Pour mettre l’application à jour avec Homebrew, lancez `brew upgrade --cask amphetaminenet`.

Ouvrez AmphetamineNet depuis Applications. Si macOS ne peut pas vérifier le développeur, [consultez les instructions d’Apple](https://support.apple.com/fr-fr/102445). Choisissez **Confidentialité et sécurité → Ouvrir quand même** uniquement si vous faites confiance à la source.

</details>

## Première session

1. Cliquez sur l’icône dans la barre des menus du Mac ou la zone de notification de Windows. Sous Linux, le panneau s’ouvre au démarrage.
2. Pour une présentation, activez **Garder l’écran allumé**. Pour un téléchargement, laissez cette option désactivée.
3. Dans **Minuteur**, choisissez une durée ou **∞**. Pour y mettre fin, cliquez sur **Arrêter la session**.

Fermer le panneau du menu laisse la session active. Sous Linux, réduisez la fenêtre principale pour laisser la session tourner. Fermer cette fenêtre lance la procédure de sortie de l’application.

Le crayon permet de modifier l’heure de fin. **Annuler** reste disponible pendant huit secondes si l’ancienne échéance est encore à venir.

**Jusqu’à** fixe une heure de fin. **Processus** maintient l’ordinateur éveillé tant que le processus choisi fonctionne. **Profils** enregistre des réglages pour les réutiliser. [Modes de session (en anglais)](guide.md#features)

<details>
<summary>Aperçu des 18 thèmes</summary>

![Galerie des 18 thèmes illustrés](media/themes.webp)

Ouvrez **Thèmes** pour voir les aperçus et enregistrer vos favoris. [Thèmes et aperçus (en anglais)](guide.md#themes-and-previews)

</details>

## Comparatif des plateformes

| Fonction | macOS | Windows | Linux |
| --- | --- | --- | --- |
| Ouvrir le panneau | Barre des menus | Zone de notification | Fenêtre au lancement. Le panneau depuis la zone de notification dépend de l’activation par le bureau et des coordonnées du pointeur X11. |
| Veille du système | Assertion IOKit contre la veille après inactivité | Requête `SystemRequired`. [Modern Standby la limite sur batterie](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-powersetrequest#remarks). | Blocage de la veille via systemd-logind |
| Écran maintenu allumé | Assertion IOKit facultative | Requête `DisplayRequired` facultative | Facultatif. Requiert `DBUS_SESSION_BUS_ADDRESS` et `org.freedesktop.ScreenSaver`. |
| Maintien éveillé capot fermé | Le capteur du capot doit être détecté. Une autorisation administrateur peut être nécessaire. | Indisponible | Indisponible |
| Raccourcis globaux | ⌘⌥⇧ A / E | Ctrl+Alt+Shift+A / E | Requiert le portail `GlobalShortcuts`. L’environnement de bureau attribue les touches. |
| Ouvrir à la connexion | LaunchAgent de l’utilisateur pour le `.app` installé | Entrée Run du registre de l’utilisateur | XDG Autostart |

[Capot fermé](guide.md#how-closed-lid-works) · [Raccourcis](guide.md#settings-and-quick-actions) · [Configuration sous Windows et Linux](guide.md#windows-and-linux) (en anglais)

<details>
<summary>Icône sur Mac</summary>

Un ordinateur fermé indique que **Rester éveillé capot fermé** est actif. Une surface contrastée indique que l’écran reste allumé. L’éclair apparaît si toutes les sessions actives nécessitent le secteur. Deux barres signalent une pause.

L’animation simule le passage sur batterie avec l’option **Sur secteur uniquement** activée.

![Thème du Nouvel An. Une coupure simulée du secteur met la session en pause. La session reprend au retour du courant.](media/tray-power-v1.3.gif)

</details>

## Connecter des agents IA

Activez **Réglages → Général → Agents locaux (MCP)**. Chaque conversation peut avoir sa propre demande. Arrêter votre minuteur laisse les autres tâches actives. En cas de déconnexion, consultez **Tâches IA**.

Gardez l’application ouverte. Dans votre client MCP, sélectionnez `stdio` et indiquez le chemin complet du même exécutable avec l’argument `--mcp`. Demandez à l’agent d’appeler `awake_status`.

[Configurer MCP (en anglais)](guide.md#local-ai-agents-mcp)

---

[Compiler et tester (en anglais)](building.md) · [Signaler un problème](https://github.com/RASLK/AmphetamineNet/issues) · [MIT](../LICENSE)
