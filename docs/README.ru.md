# AmphetamineNet

[![Последний релиз](https://img.shields.io/github/v/release/RASLK/AmphetamineNet?label=%D0%92%D0%B5%D1%80%D1%81%D0%B8%D1%8F)](https://github.com/RASLK/AmphetamineNet/releases/latest) [![Проверки main](https://img.shields.io/github/actions/workflow/status/RASLK/AmphetamineNet/ci.yml?branch=main&label=CI)](https://github.com/RASLK/AmphetamineNet/actions/workflows/ci.yml) [![Лицензия](https://img.shields.io/github/license/RASLK/AmphetamineNet?label=%D0%9B%D0%B8%D1%86%D0%B5%D0%BD%D0%B7%D0%B8%D1%8F)](../LICENSE) [![Скачивания файлов](https://img.shields.io/github/downloads/RASLK/AmphetamineNet/total?label=%D0%97%D0%B0%D0%B3%D1%80%D1%83%D0%B7%D0%BA%D0%B8)](https://github.com/RASLK/AmphetamineNet/releases)

[English](../README.md) · **Русский** · [Deutsch](README.de.md) · [Français](README.fr.md) · [中文](README.zh.md) · [日本語](README.ja.md)

AmphetamineNet не даёт компьютеру уснуть во время загрузки, сборки или презентации. Экран можно оставить включённым отдельно. Приложение работает на **macOS, Windows и Linux**.

**[Скачать для своей ОС](#установка)** · [Последний релиз](https://github.com/RASLK/AmphetamineNet/releases/latest) · [Все версии](https://github.com/RASLK/AmphetamineNet/releases) · [Что изменилось в 1.3.0](guide.ru.md#что-изменилось-в-130) · [Руководство](guide.ru.md)

![Демонстрация на Mac. Выбор темы и значок в строке меню в ожидании, во время бессрочного сеанса, на паузе и после возобновления. Смена питания имитируется.](media/showcase-ru.gif)

## Установка

<!-- release-links:start -->

[v1.3.0 · Контрольные суммы (`.sha256sum`)](https://github.com/RASLK/AmphetamineNet/releases/tag/v1.3.0) · Устанавливать .NET отдельно не нужно.

- **macOS 14+** — [Apple Silicon (DMG)](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-macos-arm64.dmg) / [Intel (DMG)](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-macos-intel.dmg). Перенесите приложение в «Программы». У приложения нет подписи Apple Developer ID.
- **Windows x64** — [ZIP](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-win-x64.zip). Распакуйте архив целиком и запустите `AmphetamineNet.exe`.
- **Linux x64** — [TAR.GZ](https://github.com/RASLK/AmphetamineNet/releases/download/v1.3.0/AmphetamineNet-1.3.0-linux-x64.tar.gz). Распакуйте архив и выполните `./AmphetamineNet` в папке приложения. Нужен systemd-logind.

<!-- release-links:end -->

<details>
<summary>Homebrew и первый запуск на Mac</summary>

```sh
brew install --cask raslk/tap/amphetaminenet
```

Для обновления через Homebrew выполните `brew upgrade --cask amphetaminenet`.

Запустите AmphetamineNet из «Программ». Если macOS не может проверить разработчика, [сверьтесь с инструкцией Apple](https://support.apple.com/ru-ru/102445). Подтверждайте запуск в разделе «Конфиденциальность и безопасность», только если доверяете источнику.

</details>

## Как запустить первый сеанс

1. На Mac нажмите значок в строке меню, на Windows — в трее. На Linux панель откроется при запуске.
2. Для презентации включите **Не гасить экран**. Для фоновой загрузки оставьте эту опцию выключенной.
3. Откройте **Таймер** и выберите длительность или **∞**. Чтобы завершить сеанс, нажмите **Остановить**.

Всплывающее меню можно закрыть, сеанс продолжится. На Linux сверните основное окно. Его закрытие запускает выход из приложения.

Нажмите на карандаш, чтобы изменить время окончания. Кнопка **Отменить** доступна восемь секунд, если прежний срок ещё не истёк.

**До времени** завершает сеанс в заданный час. **Процесс** держит компьютер включённым до выхода выбранного процесса. **Профили** сохраняют настройки для повторного запуска. [Режимы сеанса](guide.ru.md#возможности)

<details>
<summary>Посмотреть все 18 тем</summary>

![Галерея всех 18 тем с иллюстрациями](media/themes.webp)

Откройте **Темы**, чтобы посмотреть оформление и сохранить понравившиеся варианты. [Три страницы оформления](tray.ru.md#три-страницы-оформления)

</details>

## Сравнение платформ

| Возможность | macOS | Windows | Linux |
| --- | --- | --- | --- |
| Открытие панели | Строка меню | Область уведомлений | Окно при запуске. Для всплывающего меню нужны событие от трея и координаты указателя X11. |
| Защита от сна системы | Запрос IOKit, предотвращающий сон при простое | Запрос `SystemRequired`. [Modern Standby ограничивает его на батарее](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-powersetrequest#remarks). | Блокировка сна через systemd-logind |
| Защита от отключения экрана | Дополнительный запрос IOKit | Дополнительный запрос `DisplayRequired` | По выбору. Нужны `DBUS_SESSION_BUS_ADDRESS` и `org.freedesktop.ScreenSaver`. |
| Защита при закрытой крышке | Нужен обнаруженный датчик крышки. Могут потребоваться права администратора. | Недоступна | Недоступна |
| Глобальные горячие клавиши | ⌘⌥⇧ A / E | Ctrl+Alt+Shift+A / E | Нужен портал `GlobalShortcuts`. Сочетания назначает окружение рабочего стола. |
| Запуск при входе | Пользовательский LaunchAgent для установленного `.app` | Ключ Run в реестре пользователя | XDG Autostart |

[Закрытая крышка](guide.ru.md#как-работает-закрытая-крышка) · [Горячие клавиши](guide.ru.md#настройки-и-быстрые-действия) · [Настройка Windows и Linux](guide.ru.md#windows-и-linux)

<details>
<summary>Как прочитать значок на Mac</summary>

Низкий корпус показывает, что действует защита при закрытой крышке. Контрастная заливка означает, что экран останется включённым. Молния появляется, когда все активные сеансы требуют питания от сети. Две полоски означают паузу.

В ролике включено **Только от сети**. При имитации отключения зарядки сеанс встаёт на паузу, при подключении продолжается.

![Тема «Новый год» на Mac. Крышка закрывается, загорается подсветка. При имитации отключения зарядки сеанс приостанавливается, при подключении возобновляется.](media/tray-power-v1.3.gif)

</details>

## Как подключить ИИ

Включите **Настройки → Общие → Локальные агенты (MCP)**. У каждого чата свой запрос. Остановка личного таймера оставит другие задания активными. Если чат отключился, проверьте оставшиеся запросы в разделе **Задачи ИИ**.

Оставьте приложение открытым. В MCP-клиенте выберите `stdio` и укажите полный путь к тому же исполняемому файлу с аргументом `--mcp`. Попросите агента вызвать `awake_status`, чтобы проверить подключение.

[Подключить MCP](mcp.ru.md#подключение) · [Проверить два чата](mcp.ru.md#как-проверить-два-чата) · [Разобраться, почему таймеры отличаются](mcp.ru.md#как-читать-меню)

---

[Сборка](guide.ru.md#сборка-и-запуск) · [Проверки](verification.ru.md) · [Сообщить о проблеме](https://github.com/RASLK/AmphetamineNet/issues) · [MIT](../LICENSE)
