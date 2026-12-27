# AmphetamineNet

[![最新リリース](https://img.shields.io/github/v/release/RASLK/AmphetamineNet?label=%E3%83%90%E3%83%BC%E3%82%B8%E3%83%A7%E3%83%B3)](https://github.com/RASLK/AmphetamineNet/releases/latest) [![main の CI](https://img.shields.io/github/actions/workflow/status/RASLK/AmphetamineNet/ci.yml?branch=main&label=CI)](https://github.com/RASLK/AmphetamineNet/actions/workflows/ci.yml) [![ライセンス](https://img.shields.io/github/license/RASLK/AmphetamineNet?label=%E3%83%A9%E3%82%A4%E3%82%BB%E3%83%B3%E3%82%B9)](../LICENSE) [![ファイルのダウンロード数](https://img.shields.io/github/downloads/RASLK/AmphetamineNet/total?label=%E3%83%80%E3%82%A6%E3%83%B3%E3%83%AD%E3%83%BC%E3%83%89)](https://github.com/RASLK/AmphetamineNet/releases)

[English](../README.md) · [Русский](README.ru.md) · [Deutsch](README.de.md) · [Français](README.fr.md) · [中文](README.zh.md) · **日本語**

AmphetamineNet は、ダウンロードやプレゼン、時間のかかる処理の途中でパソコンが自動的にスリープするのを防ぎます。画面を点灯したままにするかどうかも選べます。

**[OS 別ダウンロード](#インストール)** · [最新リリース](https://github.com/RASLK/AmphetamineNet/releases/latest) · [すべてのリリース](https://github.com/RASLK/AmphetamineNet/releases) · [1.3.0 の新機能（英語）](guide.md#whats-new-in-130) · [ガイド（英語）](guide.md)

![Mac でのテーマ選択とメニューバーアイコンのデモ。待機、無期限のセッション、一時停止、再開を表示します。電源の切り替えはシミュレーションです。](media/showcase-ja.gif)

## インストール

<!-- release-links:start -->

[v1.3.0 · チェックサム (`.sha256sum`)](https://github.com/RASLK/AmphetamineNet/releases/tag/v1.3.0) · .NET ランタイムは同梱されています。

- **macOS 14+** — [Apple Silicon (DMG)](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-macos-arm64.dmg) / [Intel (DMG)](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-macos-intel.dmg)。アプリを「アプリケーション」に移動します。Apple Developer ID による署名はありません。
- **Windows x64** — [ZIP](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-win-x64.zip)。すべて展開して `AmphetamineNet.exe` を実行します。
- **Linux x64** — [TAR.GZ](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-linux-x64.tar.gz)。展開後、アプリのフォルダーで `./AmphetamineNet` を実行します。systemd-logind が必要です。

<!-- release-links:end -->

<details>
<summary>Mac での Homebrew によるインストールと初回起動</summary>

```sh
brew install --cask raslk/tap/amphetaminenet
```

Homebrew で更新するには `brew upgrade --cask amphetaminenet` を実行します。

「アプリケーション」から AmphetamineNet を開きます。macOS が開発元を確認できない場合は [Apple の手順](https://support.apple.com/ja-jp/102445) を確認してください。入手元を信頼できる場合に限り、「プライバシーとセキュリティ」で「このまま開く」を選びます。

</details>

## 最初のセッション

1. Mac のメニューバーまたは Windows の通知領域でアイコンをクリックします。Linux では起動時にパネルが開きます。
2. プレゼン中は **ディスプレイを点灯したままにする** をオンにします。ダウンロード中はオフのままでも構いません。
3. **タイマー** で時間を選びます。無期限にするには **∞** を選びます。終了するには **セッションを停止** を押します。

ポップアップを閉じてもセッションは続きます。Linux でセッションを続けるにはメインウィンドウを最小化します。メインウィンドウを閉じると、アプリの終了処理が始まります。

鉛筆のアイコンで終了時刻を変更できます。元の終了時刻を過ぎていなければ、8 秒以内に **取り消す** で元に戻せます。

**時刻指定** で終了時刻を設定します。**プロセス** は選んだプロセスが終了するまでスリープを防ぎます。**プロファイル** では設定を保存して再利用できます。[セッションモード（英語）](guide.md#features)

<details>
<summary>18 種類のテーマをプレビュー</summary>

![イラスト付きの全 18 テーマのギャラリー](media/themes.webp)

**テーマ** でプレビューを表示し、お気に入りに登録できます。[テーマとプレビュー（英語）](guide.md#themes-and-previews)

</details>

## プラットフォーム別の違い

| 機能 | macOS | Windows | Linux |
| --- | --- | --- | --- |
| パネルを開く | メニューバー | 通知領域 | 起動時にウィンドウを表示します。ポップアップには、デスクトップからのトレイ操作の通知と X11 のポインター座標が必要です。 |
| システムのスリープを防ぐ | アイドル時のスリープを防ぐ IOKit アサーション | `SystemRequired` リクエスト。[バッテリー駆動時は Modern Standby による制限があります](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-powersetrequest#remarks)。 | systemd-logind でスリープを抑止 |
| 画面の点灯を維持 | オプションの IOKit アサーション | オプションの `DisplayRequired` リクエスト | オプション。`DBUS_SESSION_BUS_ADDRESS` と `org.freedesktop.ScreenSaver` が必要です。 |
| 蓋を閉じてもスリープしない | 蓋のセンサーが検出される必要があります。管理者の承認が必要な場合があります。 | 利用不可 | 利用不可 |
| グローバルショートカット | ⌘⌥⇧ A / E | Ctrl+Alt+Shift+A / E | `GlobalShortcuts` ポータルが必要です。キーの割り当てはデスクトップ環境が決めます。 |
| ログイン時に開く | インストール済みの `.app` に対するユーザーごとの LaunchAgent | ユーザーレジストリの Run キー | XDG Autostart |

[蓋を閉じたときの動作](guide.md#how-closed-lid-works) · [ショートカット](guide.md#settings-and-quick-actions) · [Windows と Linux の設定](guide.md#windows-and-linux)（英語）

<details>
<summary>Mac のアイコンの見方</summary>

ノートパソコンが閉じた形なら **蓋を閉じてもスリープしない** が有効です。画面の点灯を維持すると、本体の塗りが背景と強いコントラストを示します。稲妻はすべての有効なセッションに外部電源が必要なときに表示されます。縦線 2 本は一時停止を示します。

**電源接続時のみ** をオンにした状態で、電源を外して再接続する動作をシミュレートした例です。

![新年のテーマ。電源を外すと一時停止し、接続すると再開する動作をシミュレートした例。](media/tray-power-v1.3.gif)

</details>

## AI エージェントの接続

**設定 → 一般 → ローカルエージェント（MCP）** をオンにします。チャットごとに独立したリクエストを作成できます。自分のタイマーを停止しても他のジョブは続きます。接続が切れたら **AIジョブ** を確認してください。

アプリを起動したまま、MCP クライアントで `stdio` を選び、同じ実行ファイルの絶対パスと引数 `--mcp` を指定します。エージェントに `awake_status` の実行を依頼して接続を確認します。

[MCP の設定（英語）](guide.md#local-ai-agents-mcp)

---

[ビルドとテスト（英語）](building.md) · [問題を報告](https://github.com/RASLK/AmphetamineNet/issues) · [MIT](../LICENSE)
