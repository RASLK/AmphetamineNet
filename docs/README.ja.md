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
[![Platforms: macOS, Windows, Linux](https://img.shields.io/badge/platform-macOS%20%7C%20Windows%20%7C%20Linux-lightgrey.svg)](#動作環境)

AmphetamineNet は、指定した時間または無期限にコンピューターのスリープを抑止する **macOS、Windows、Linux** 向けのアプリです。[Amphetamine](https://apps.apple.com/app/amphetamine/id937984704) のオープンソースの代替として **Avalonia + .NET 10** で開発されています。

## スタック

| 層 | 技術 |
| --- | --- |
| UI | Avalonia 12, FluentTheme |
| Runtime | .NET 10 (LTS) |
| MVVM | CommunityToolkit.Mvvm（ソースジェネレーター） |
| 電源管理 | macOS は IOKit と任意の Power Protect、Windows は Power Requests、Linux は logind と ScreenSaver D-Bus |
| ネイティブ連携 | macOS のウィンドウのアクティブ化には `objc_msgSend`、Windows の Power Requests には Win32 |
| パッケージ | `hdiutil` で作成する macOS 用 DMG、Windows x64 用の自己完結型 ZIP、Linux x64 用の自己完結型 TAR.GZ |

## 機能

- トレイから開けるパネルには、セッションの状態、適用済みのオプション、残り時間、終了時刻が表示されます。Linux ではトレイがないデスクトップ環境でも、起動時にパネルが開きます。
- トレイメニューでセッションの開始と停止、タイマーの 15 分延長、警告の確認ができます。開始できる状態では 15 分、30 分、60 分のショートカットが表示されます。すべての時間設定はタイマーメニューにあります。 時間を選ぶとセッションが始まるか、タイマーが再設定されます。
- 無期限、5 / 15 / 30 分、1 / 2 / 5 / 8 時間を選べます。独自の時間は 1～1,440 分で指定でき、設定が保存されます。
- 月は待機中、時計はタイマー、∞ は無期限のセッションを表します。Mac では、閉じたノートパソコンの形はふたを閉じたときのスリープ防止を、背景と対照的な塗りつぶしは画面の常時点灯を示します。Windows と Linux ではモニターの枠が常時点灯を表します。一部の設定が適用されなかった場合は感嘆符が付きます。
- **ディスプレイをオンのまま**を選ぶと、ディスプレイのスリープ抑止を要求します。macOS では **フタを閉じても動作** も選べます。オプションを適用できなかった場合や、スリープ設定の復元を再試行できる場合は状態欄に表示されます。
- 言語と設定は次回の起動時にも引き継がれます。`AmphetamineNet/settings.json` はユーザーのアプリケーションデータディレクトリに保存されます。 言語はトレイメニューまたはパネルで切り替えられます。
- インターポーズ dylib により、macOS 26 における `Avalonia.Native` のレンダータイマーのクラッシュ（`CVDisplayLinkCreateWithActiveCGDisplays`、エラー `-6661`）を回避します。

## 「蓋を閉じる」の仕組み

**フタを閉じても動作**は既定で無効です。オプションを選んでセッションを開始すると、アプリは現在のスリープ設定を確認します。蓋の保護には IOKit と必要に応じて Power Protect を使用します。通常のセッションは IOKit を使用し、管理者権限の確認は不要です。

Power Protect が必要でルールが未設定の場合は、`/etc/sudoers.d/amphetamine-net` のインストール時に macOS が管理者権限を求めることがあります。ルールにより現在のユーザーは次の 2 コマンドだけをパスワードなしで実行できます。

```
/usr/bin/pmset -a disablesleep 1
/usr/bin/pmset -a disablesleep 0
```

セッション中は蓋を閉じた状態の保護を定期的に確認します。オプションの無効化やセッションの終了時に、アプリが変更したスリープ設定を戻します。復元を確認できない場合は、アプリから再試行できます。蓋を閉じたときの実際の動作は Mac の機種や電源の状態によって異なります。

## Windows と Linux

- **Windows** では `SystemRequired` と `DisplayRequired` の Power Request を個別に使用します。明示的にスリープすると Windows が要求を終了することがあります。バッテリー駆動時の Modern Standby では有効時間が制限されることがあります。
- **Linux** では systemd-logind のスリープ抑止を使用します。ディスプレイをオンに保つには `DBUS_SESSION_BUS_ADDRESS` と `org.freedesktop.ScreenSaver` が利用できるグラフィカルセッションが必要です。要求に失敗した場合やサービスが消失した場合は、その状態を表示します。
- 蓋を閉じた状態を許可するオプションは macOS で利用できます。

## 動作環境

- **macOS 12 以降、Windows、Linux** のグラフィカルセッション。Linux のスリープ抑止には systemd-logind が必要です。
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)（ソースからビルドする場合）
- Mac でネイティブライブラリをビルドするには Xcode Command Line Tools（`clang`）が必要です。

## ビルドと実行

```bash
git clone https://github.com/RASLK/AmphetamineNet.git
cd AmphetamineNet
dotnet restore
```

### macOS でソースから実行

`run-macos.sh` はアプリをビルドし、macOS 26 のレンダータイマーの問題を回避するための環境変数を設定して起動します。

```bash
./run-macos.sh          # Debug ビルド
./run-macos.sh Release  # Release ビルド
```

macOS のスクリプトはプロセス出力を `/tmp/amphetamine-net-run.log` に保存します。アプリの診断ログ `amphetamine-net.log` は各 OS で `Path.GetTempPath()` が返すディレクトリに書き込まれます。

### 通常の `dotnet run`

```bash
dotnet run -c Release
```

Windows と Linux ではソースディレクトリからこのコマンドを実行します。macOS でも実行でき、`BuildCvDisplayLinkFix` ターゲットがビルドした CVDisplayLink 修正用ライブラリを読み込む際に `DYLD_INSERT_LIBRARIES` を設定して再起動する場合があります。

### ローカルの自己完結型ビルド

プロジェクトの既定バージョンは `1.2.0` です。Mac でビルドすると、`AmphetamineNet.csproj` が指定した macOS の RID に合わせてネイティブライブラリをコンパイルします。

```bash
dotnet publish AmphetamineNet.csproj -c Release -r osx-arm64 --self-contained true -o publish/osx-arm64
dotnet publish AmphetamineNet.csproj -c Release -r osx-x64 --self-contained true -o publish/osx-x64
dotnet publish AmphetamineNet.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64
dotnet publish AmphetamineNet.csproj -c Release -r linux-x64 --self-contained true -o publish/linux-x64
```

対応する OS とアーキテクチャで、出力ディレクトリにある実行ファイルを起動します。Linux ではデスクトップ環境のシステムライブラリと電源管理サービスが引き続き必要です。

### DMG をローカルでビルド

```bash
version=1.2.0

dotnet publish AmphetamineNet.csproj -c Release -r osx-arm64 -o publish/osx-arm64 --self-contained true \
  -p:Version="$version" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

packaging/macos/create-app-dmg.sh \
  publish/osx-arm64/AmphetamineNet "$version" "dist/AmphetamineNet-${version}-macos-arm64.dmg" \
  Assets/tray.png publish/osx-arm64/libcvdisplaylink_fix.dylib
```

### GitHub Actions（CI）

| Workflow | 目的 |
| --- | --- |
| `ci.yml` | `main` への push、pull request、手動実行、`workflow_call` で、macOS、Windows、Ubuntu の Release ビルドとテストを行います。リリース時は、ファイル名にバージョンを含む Windows x64 用 ZIP と Linux x64 用 TAR.GZ も作成します。 |
| `macos-pack.yml` | Apple Silicon（`osx-arm64`）用と Intel（`osx-x64`）用の DMG をそれぞれ作成します。手動で実行するか、どちらかのリリース用ワークフローから呼び出します。 |
| `release.yml` | `vX.Y.Z` タグを 1 つ push すると、そのバージョンの CI とパッケージ作成を実行し、リリースを公開します。タグを使わずにバージョンを指定して手動実行すると、チェックとパッケージ作成を行い、公開は行いません。 |
| `release-branch.yml` | `release` ブランチに個別に push すると、最新の安定版タグ `vX.Y.Z` のパッチ番号を増やし、次のタグを作成してリリース処理を開始します。 |
| `release-publish.yml` | すべてのチェックとパッケージ作成が成功した後、4 つのパッケージと Homebrew Cask を含む GitHub Release を公開し、Homebrew Tap を更新します。 |

バージョンごとにリリース方法を 1 つ選びます。手動でバージョンを決める場合は GitHub 上のタグを確認し、対象のタグだけを push してください。パッチ番号を自動で更新する場合は `release` ブランチへの push を別途行います。

各パッケージには `.sha256sum` ファイルが付きます。たとえば、バージョン `1.2.0` のアーカイブは `AmphetamineNet-1.2.0-win-x64.zip` と `AmphetamineNet-1.2.0-linux-x64.tar.gz` です。それぞれ自己完結型アプリのフォルダーが入っています。展開したフォルダーから、Windows では `AmphetamineNet.exe` を、Linux では `./AmphetamineNet` を起動します。

**macOS に関する注意：** DMG は未署名です（Apple Developer ID なし）。初回起動時は、アプリを
右クリック → **開く** を選び、Gatekeeper の「不明な開発元」警告を回避してください。

ローカルのテストは次のコマンドで実行できます。

```bash
dotnet test Tests/AmphetamineNet.Tests.csproj -c Release
```

テストでは OS の応答を模擬してアプリの動作を確認します。実際のデスクトップ連携、スリープ、蓋の動作、バッテリー駆動は対象環境で確認する必要があります。

## アーキテクチャ

```
AmphetamineNet/
  App.axaml(.cs)          # Avalonia のライフサイクル、トレイアイコン + メニュー、ウィンドウのアクティベーションポリシー
  Program.cs               # エントリーポイント、macOS 26 の CVDisplayLink 再起動回避策
  Services/
    AppSettings.cs          # JSON で永続化されるユーザー設定
    AwakeSession.cs          # セッション管理、タイマー、復元
    IKeepAwakeProvider.cs    # プラットフォーム別プロバイダーのインターフェース
    MacKeepAwakeService.cs  # IOPM アサーション、蓋の状態、pmset のオーケストレーション
    WindowsKeepAwakeProvider.cs # Windows Power Requests
    LinuxKeepAwakeProvider.cs   # logind と D-Bus によるスリープ抑止
    PowerProtect.cs          # macOS の任意の pmset 許可と復元
  Native/
    IoKitNative.cs           # IOKit / CoreFoundation の P/Invoke 宣言
    MacAppActivation.cs      # NSApplication のアクティベーションポリシー Accessory ↔ Regular の切り替え
    cvdisplaylink_fix.c       # macOS 26 のレンダータイマークラッシュに対するインターポーズ dylib のソース
  ViewModels/               # MVVM のビューモデル（CommunityToolkit.Mvvm）
  Views/                    # パネル、トレイメニュー、時間入力のダイアログ
  Tests/                    # アプリとプロバイダーの分離テスト
```

## ライセンス

[MIT](../LICENSE) © Ruslan Khairulin
