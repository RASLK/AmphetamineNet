import hashlib
import shutil
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import sync_readmes as sync
from release_platforms import SUFFIXES


def fixture(version):
    assets = []
    checksums = {}
    for suffix in SUFFIXES:
        name = f"AmphetamineNet-{version}-{suffix}"
        url = f"{sync.BASE}/download/v{version}/{name}"
        digest = "a" * 64
        checksum = f"{digest}  {name}\n".encode()
        checksums[url + ".sha256sum"] = checksum
        assets.extend([
            dict(name=name, state="uploaded", size=100, browser_download_url=url, digest="sha256:" + digest),
            dict(name=name + ".sha256sum", state="uploaded", size=len(checksum), digest="sha256:" + hashlib.sha256(checksum).hexdigest(), browser_download_url=url + ".sha256sum"),
        ])
    return dict(tag_name="v" + version, draft=False, prerelease=False, assets=assets), checksums


class ReadmeTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        source = Path(__file__).resolve().parents[2]
        (self.root / "docs").mkdir()
        for path in [source / "README.md", *(source / "docs").glob("README.*.md")]:
            shutil.copyfile(path, self.root / path.relative_to(source))
        self.release, self.checksums = fixture("9999.10.0")

    def snapshot(self):
        return {p: p.read_bytes() for p in self.root.rglob("*.md")}

    def run_sync(self, check=False):
        sync.synchronize(self.root, sync.validate(self.release, self.checksums.__getitem__), check)

    def rejected(self):
        before = self.snapshot()
        with self.assertRaises(ValueError):
            self.run_sync()
        self.assertEqual(self.snapshot(), before)

    def test_update_and_repeat(self):
        before = self.snapshot()
        self.assertGreaterEqual(len(before), 6)
        with self.assertRaises(ValueError):
            self.run_sync(check=True)
        self.assertEqual(before, self.snapshot())
        self.run_sync()
        after = self.snapshot()
        for path, data in after.items():
            text = data.decode()
            for marker, index in [(sync.START, 0), (sync.END, 1)]:
                self.assertEqual(before[path].decode().split(marker)[index], text.split(marker)[index])
            for suffix in SUFFIXES:
                self.assertEqual(text.count(f"{sync.BASE}/download/v9999.10.0/AmphetamineNet-9999.10.0-{suffix}"), 1)
            self.assertIn(f"{sync.BASE}/tag/v9999.10.0)", text)
        self.run_sync(check=True)
        self.run_sync()
        self.assertEqual(after, self.snapshot())
        self.release, self.checksums = fixture("9999.9.9")
        self.rejected()

    def test_invalid_release(self):
        for key in ["draft", "prerelease"]:
            self.release[key] = True
            self.rejected()
            self.release[key] = False
        self.release["tag_name"] = "v9999.10.0-rc.1"
        self.rejected()

    def test_incomplete_or_corrupt_assets(self):
        assets = self.release["assets"]
        for key, value in [("size", 0), ("state", "new"), ("digest", "sha256:" + "b" * 64),
                           ("browser_download_url", "https://example.org/package")]:
            old = assets[0][key]
            assets[0][key] = value
            self.rejected()
            assets[0][key] = old
        assets.pop()
        self.rejected()
        assets.pop()
        self.rejected()

    def test_last_translation_invalid(self):
        path = self.root / "docs/README.zh.md"
        text = path.read_text()
        for value in [text.replace(sync.END, ""), text + sync.START, text.replace("win-x64.zip", "win-arm64.zip")]:
            path.write_text(value)
            self.rejected()
        path.unlink()
        self.rejected()

    def test_reject_swapped_mac_downloads(self):
        path = self.root / "README.md"
        text = path.read_text().replace("macos-arm64.dmg", "temp.dmg")
        path.write_text(text.replace("macos-intel.dmg", "macos-arm64.dmg").replace("temp.dmg", "macos-intel.dmg"))
        self.rejected()

    def test_missing_translation_content_fails_before_writes(self):
        path = self.root / "docs/README.fr.md"
        text = path.read_text()
        for marker in ["## Installation", "README.de.md", "Garder l’écran allumé", "Agents locaux (MCP)", "⌘⌥⇧ A / E", "macOS | Windows | Linux",
                       "themes.webp", "showcase-fr.gif", "tray-power-v1.3.gif", "awake_status",
                       "guide.md#settings-and-quick-actions", "brew install --cask"]:
            with self.subTest(marker=marker):
                self.assertIn(marker, text)
                path.write_text(text.replace(marker, ""))
                self.rejected()


    def test_tap_drift_stops_opt_in_publication_before_writing(self):
        with (patch.object(sync, "download", return_value=b"{}"),
              patch.object(sync, "validate", return_value="v1.3.0"),
              patch.object(sync, "fingerprint", return_value="same-release"),
              patch.object(sync, "verify_cask", side_effect=ValueError("stale tap")),
              patch.object(sync, "synchronize") as write):
            with self.assertRaisesRegex(ValueError, "stale tap"):
                sync.main(["--expected", "same-release"])
            write.assert_not_called()

    def test_reject_showcase_from_another_language(self):
        for page in sync.PAGES:
            path = self.root / page
            lang = "en" if page == "README.md" else page.split(".")[1]
            original = path.read_text()
            wrong = "en" if lang == "ru" else "ru"
            with self.subTest(page=page):
                path.write_text(original.replace(f"showcase-{lang}.gif", f"showcase-{wrong}.gif"))
                self.rejected()
                path.write_text(original)
