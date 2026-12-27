"""Structural checks for the six human-edited translations. No network required."""

import os
import re
from pathlib import Path

from release_assets import BASE

PAGES = {
    "README.md": "Platform comparison",
    "docs/README.ru.md": "Сравнение платформ",
    "docs/README.de.md": "Plattformvergleich",
    "docs/README.fr.md": "Comparatif des plateformes",
    "docs/README.ja.md": "プラットフォーム別の違い",
    "docs/README.zh.md": "平台对比",
}


def require(text, *items):
    for item in items:
        if item not in text:
            raise ValueError(f"Missing content: {item}")


def check_page(page, text):
    # A GitHub README is also a landing page. Keep all essential actions in each locale.
    sections = re.split(r"^## ", text, flags=re.MULTILINE)
    if len(sections) != 5:
        raise ValueError("Expected installation, first session, platforms and MCP sections")
    intro, install, session, platforms, agents = sections
    folder = Path(page).parent
    for other in PAGES:
        if other != page:
            require(intro, f"]({Path(os.path.relpath(other, folder)).as_posix()})")
    require(intro, f"]({BASE}/latest)", f"]({BASE})")
    require(install, "<!-- release-links:start -->", "brew install --cask raslk/tap/amphetaminenet",
            "brew upgrade --cask amphetaminenet", "https://support.apple.com/")
    # Match the panel controls in this language, including the Chinese duration
    # label which differs from the native context-menu timer.
    locale = "en" if page == "README.md" else page.split(".")[1]
    catalog = Path(__file__).resolve().parents[2] / "Services/Locales" / (
        "zh-Hans.txt" if locale == "zh" else f"{locale}.txt"
    )
    labels = dict(line.split("=", 1) for line in catalog.read_text(encoding="utf-8").splitlines() if "=" in line)
    steps = re.findall(r"^([0-9]+)\. (.+)$", session, re.MULTILINE)
    if [n for n, _ in steps] != ["1", "2", "3"]:
        raise ValueError("Expected three quick-start steps")
    require(steps[0][1], "Mac", "Windows", "Linux")
    require(steps[1][1], labels["mod.display"])
    require(steps[2][1], labels["mode.duration"], "∞", labels["menu.stop"])
    require(session, labels["mode.undo"])
    require(platforms, labels["profile.only_mains"])
    require(agents, " → ".join(labels[key] for key in ("prefs.title", "prefs.general", "prefs.mcp")),
            labels["agents.more"])
    for section, image in [(intro, f"showcase-{locale}.gif"), (session, "themes.webp"), (platforms, "tray-power-v1.3.gif")]:
        target = ("docs/" if page == "README.md" else "") + "media/" + image
        if not re.search(r"!\[[^\]\n]+\]\(" + re.escape(target) + r"\)", section):
            raise ValueError(f"Missing image or alt text: {image}")

    rows = [[cell.strip() for cell in line.split("|")[1:-1]]
            for line in platforms.splitlines() if line.startswith("|")]
    if (platforms.splitlines()[0] != PAGES[page] or len(rows) != 8
            or rows[0][1:] != ["macOS", "Windows", "Linux"]
            or any(len(row) != 4 or not all(row) for row in rows)
            or len({row[0] for row in rows[2:]}) != 6):
        raise ValueError("Expected a localized comparison with six distinct features on three platforms")
    require(agents, "stdio", "--mcp", "awake_status", "https://github.com/RASLK/AmphetamineNet/issues)")
    if page.endswith(".ru.md"):
        require(session, "guide.ru.md#возможности)", "tray.ru.md#три-страницы-оформления)")
        require(platforms, "guide.ru.md#как-работает-закрытая-крышка)", "guide.ru.md#настройки-и-быстрые-действия)",
                "guide.ru.md#windows-и-linux)")
        require(agents, "mcp.ru.md#подключение)", "guide.ru.md#сборка-и-запуск)")
    else:
        require(session, "guide.md#features)", "guide.md#themes-and-previews)")
        require(platforms, "guide.md#how-closed-lid-works)", "guide.md#settings-and-quick-actions)",
                "guide.md#windows-and-linux)")
        require(agents, "guide.md#local-ai-agents-mcp)", "building.md)")
