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
[![Platforms: macOS, Windows, Linux](https://img.shields.io/badge/platform-macOS%20%7C%20Windows%20%7C%20Linux-lightgrey.svg)](#prérequis)

AmphetamineNet maintient l’ordinateur éveillé pour une durée définie ou indéfiniment sous **macOS, Windows et Linux**. C’est une alternative libre à [Amphetamine](https://apps.apple.com/app/amphetamine/id937984704), développée avec **Avalonia + .NET 10**.

## Stack

| Couche | Technologie |
| --- | --- |
| UI | Avalonia 12, FluentTheme |
| Runtime | .NET 10 (LTS) |
| MVVM | CommunityToolkit.Mvvm (générateurs de code source) |
| Gestion de l’énergie | IOKit et Power Protect en option sous macOS, Power Requests sous Windows, logind et ScreenSaver D-Bus sous Linux |
| Interopérabilité native | `objc_msgSend` pour l’activation des fenêtres macOS, Win32 pour les Power Requests |
| Paquetage | DMG macOS créés avec `hdiutil`, archives autonomes ZIP pour Windows x64 et TAR.GZ pour Linux x64 |

## Fonctionnalités

- Le panneau accessible depuis la zone de notification affiche l’état de la session, les options actives, le temps restant et l’heure de fin. Sous Linux, il s’ouvre au démarrage, y compris si l’environnement de bureau ne possède pas de zone de notification.
- Le menu permet de démarrer et d’arrêter une session, de prolonger une session minutée de 15 minutes et de consulter les avertissements. Des raccourcis de 15, 30 et 60 minutes apparaissent lorsque le démarrage est disponible. Toutes les durées sont accessibles depuis **Minuteur**. Le choix d’une durée démarre la session ou relance son minuteur.
- Les durées proposées sont **indéfiniment**, 5 / 15 / 30 minutes et 1 / 2 / 5 / 8 heures. Une durée personnalisée de 1 à 1 440 minutes est mémorisée.
- La lune indique le repos, l’horloge une minuterie et ∞ une session sans limite. Sur Mac, un ordinateur aplati en perspective indique la protection capot fermé. Le remplissage contrasté indique que l’écran reste allumé. Sous Windows et Linux, le cadre d’un moniteur indique cette option. Un point d’exclamation signale une protection partielle.
- **Garder l’écran allumé** demande le maintien de l’écran. **Autoriser le couvercle fermé** active l’option macOS. L’état indique si une option a échoué ou s’il faut retenter la restauration de la veille.
- La langue et les paramètres sont conservés. Le fichier `AmphetamineNet/settings.json` se trouve dans le répertoire des données d’application de l’utilisateur. La langue peut être changée depuis le menu ou le panneau.
- Une dylib d’interposition contourne le plantage du minuteur de rendu `Avalonia.Native` sous macOS 26 (`CVDisplayLinkCreateWithActiveCGDisplays`, erreur `-6661`).

## Comment fonctionne le « capot fermé »

**Autoriser le couvercle fermé** est désactivée par défaut. Lorsque vous démarrez une session avec cette option, l’application vérifie les réglages de veille existants. Elle utilise IOKit et, si nécessaire, Power Protect. Une session standard utilise IOKit sans demander de droits d’administration.

Si Power Protect est nécessaire et que la règle est absente, macOS peut demander une autorisation d’administration pour installer `/etc/sudoers.d/amphetamine-net`. La règle permet à l’utilisateur courant d’exécuter sans mot de passe uniquement les deux commandes suivantes.

```
/usr/bin/pmset -a disablesleep 1
/usr/bin/pmset -a disablesleep 0
```

Pendant la session, l’application vérifie périodiquement la protection lorsque le capot est fermé. Lorsque vous désactivez l’option ou arrêtez la session, elle rétablit le réglage de veille si elle l’a modifié. Si la restauration ne peut pas être confirmée, l’application permet de réessayer. Le comportement réel à la fermeture du capot dépend du Mac et de son alimentation.

## Windows et Linux

- **Windows** utilise deux Power Requests distinctes, `SystemRequired` et `DisplayRequired`. Windows peut les annuler lors d’une mise en veille demandée manuellement. Sur batterie, Modern Standby peut limiter leur durée.
- **Linux** utilise un inhibiteur de veille systemd-logind. Le maintien de l’écran exige une session graphique avec `DBUS_SESSION_BUS_ADDRESS` et `org.freedesktop.ScreenSaver`. L’application signale l’échec de la demande d’écran ou la disparition du service.
- L’option de capot fermé est disponible sous macOS.

## Prérequis

- Une session graphique sous **macOS 12+**, **Windows** ou **Linux**. L’inhibiteur système de Linux requiert systemd-logind.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (pour compiler depuis les sources)
- Xcode Command Line Tools (`clang`) pour compiler les bibliothèques natives sur Mac.

## Compilation et exécution

```bash
git clone https://github.com/RASLK/AmphetamineNet.git
cd AmphetamineNet
dotnet restore
```

### Exécuter depuis les sources sous macOS

`run-macos.sh` compile l’application et la lance avec les variables d’environnement qui contournent le problème de minuterie du rendu sous macOS 26.

```bash
./run-macos.sh          # Build Debug
./run-macos.sh Release  # Build Release
```

Le script macOS écrit la sortie du processus dans `/tmp/amphetamine-net-run.log`. L’application enregistre ses diagnostics dans `amphetamine-net.log`, dans le répertoire renvoyé par `Path.GetTempPath()` sur chaque plateforme.

### `dotnet run` simple

```bash
dotnet run -c Release
```

Exécutez cette commande depuis le répertoire des sources sous Windows ou Linux. Elle fonctionne aussi sous macOS, où l’application peut se relancer avec `DYLD_INSERT_LIBRARIES` pour charger le correctif CVDisplayLink compilé par la cible `BuildCvDisplayLinkFix`.

### Builds locaux autonomes

La version par défaut du projet est `1.3.0`. Sur Mac, `AmphetamineNet.csproj` compile les bibliothèques natives pour le RID macOS choisi.

```bash
dotnet publish AmphetamineNet.csproj -c Release -r osx-arm64 --self-contained true -o publish/osx-arm64
dotnet publish AmphetamineNet.csproj -c Release -r osx-x64 --self-contained true -o publish/osx-x64
dotnet publish AmphetamineNet.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64
dotnet publish AmphetamineNet.csproj -c Release -r linux-x64 --self-contained true -o publish/linux-x64
```

Lancez l’exécutable depuis son répertoire de sortie sur le système et l’architecture correspondants. Sous Linux, les bibliothèques système du bureau et les services de gestion de l’énergie restent nécessaires.

### Construire un DMG en local

```bash
version=1.3.0

dotnet publish AmphetamineNet.csproj -c Release -r osx-arm64 -o publish/osx-arm64 --self-contained true \
  -p:Version="$version" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

packaging/macos/create-app-dmg.sh \
  publish/osx-arm64/AmphetamineNet "$version" "dist/AmphetamineNet-${version}-macos-arm64.dmg" \
  Assets/tray.png publish/osx-arm64/libcvdisplaylink_fix.dylib
```

### GitHub Actions (CI)

| Workflow | Rôle |
| --- | --- |
| `ci.yml` | Compile et teste la configuration Release sous macOS, Windows et Ubuntu lors des push et pull requests vers `main`, des lancements manuels et des appels via `workflow_call`. Pour une release, il crée aussi le ZIP Windows x64 et le TAR.GZ Linux x64, avec la version dans leur nom. |
| `macos-pack.yml` | Crée deux DMG, l’un pour Apple Silicon (`osx-arm64`) et l’autre pour Intel (`osx-x64`). Se lance manuellement ou depuis l’un des deux workflows de release. |
| `release.yml` | Le push d’un seul tag `vX.Y.Z` déclenche le CI et construit les paquets pour cette version, puis publie la release. Un lancement manuel avec une version et sans tag effectue les vérifications et construit les paquets sans publication. |
| `release-branch.yml` | Un push distinct vers `release` incrémente le numéro de correctif du dernier tag stable `vX.Y.Z`, crée le tag suivant et lance la release. |
| `release-publish.yml` | Après la réussite de toutes les vérifications et de la création des paquets, publie la release GitHub avec les quatre paquets et un cask Homebrew, puis met à jour le tap Homebrew. |

Choisissez un seul mode de publication par version. Si vous choisissez la version manuellement, vérifiez les tags sur GitHub et poussez uniquement le tag voulu. L’incrément automatique du numéro de correctif passe par un push distinct vers `release`.

Chaque paquet est accompagné d’un fichier `.sha256sum`. Pour la version `1.3.0`, les archives sont par exemple `AmphetamineNet-1.3.0-win-x64.zip` et `AmphetamineNet-1.3.0-linux-x64.tar.gz`. Chacune contient un dossier avec une version autonome de l’application. Extrayez l’archive et lancez `AmphetamineNet.exe` sous Windows ou `./AmphetamineNet` sous Linux depuis ce dossier.

**Remarque macOS :** les DMG ne sont pas signés (pas d'Apple Developer ID). Au premier
lancement, effectuez un clic droit sur l'application → **Ouvrir** pour contourner l'avertissement
Gatekeeper concernant un développeur non identifié.

Cette commande exécute les tests localement.

```bash
dotnet test Tests/AmphetamineNet.Tests.csproj -c Release
```

Les tests vérifient le comportement de l’application avec des réponses simulées du système. L’intégration au bureau, la veille effective, le capot et le fonctionnement sur batterie doivent être vérifiés sur les systèmes cibles.

## Architecture

```
AmphetamineNet/
  App.axaml(.cs)          # cycle de vie Avalonia, icône de barre système + menu, politique d'activation des fenêtres
  Program.cs               # point d'entrée, contournement de relance CVDisplayLink pour macOS 26
  Services/
    AppSettings.cs          # réglages utilisateur persistés en JSON
    AwakeSession.cs          # cycle de session, minuterie et restauration
    IKeepAwakeProvider.cs    # interface des fournisseurs par plateforme
    MacKeepAwakeService.cs  # assertions IOPM, état du capot, orchestration de pmset
    WindowsKeepAwakeProvider.cs # Power Requests Windows
    LinuxKeepAwakeProvider.cs   # inhibition par logind et D-Bus
    PowerProtect.cs          # autorisation pmset facultative et restauration sous macOS
  Native/
    IoKitNative.cs           # déclarations P/Invoke pour IOKit / CoreFoundation
    MacAppActivation.cs      # bascule de la politique d'activation NSApplication Accessory ↔ Regular
    cvdisplaylink_fix.c       # source de la dylib d'interposition pour le plantage du timer de rendu sous macOS 26
  ViewModels/               # view models MVVM (CommunityToolkit.Mvvm)
  Views/                    # panneau, menu et dialogue de durée personnalisée
  Tests/                    # tests isolés de l’application et des fournisseurs
```

## Licence

[MIT](../LICENSE) © Ruslan Khairulin
