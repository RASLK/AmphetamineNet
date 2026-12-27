import base64
import hashlib
import io
import json
import tempfile
import unittest
from pathlib import Path

from release_assets import BASE, TAP, fetch_package, fingerprint, verify_cask
from release_platforms import PLATFORMS, matrix
from test_sync_readmes import fixture


class ReleaseTests(unittest.TestCase):
    def test_build_matrix_matches_existing_public_names(self):
        packages = matrix(True)["include"] + matrix(False)["include"]
        expected = {"osx-arm64": "macos-arm64.dmg", "osx-x64": "macos-intel.dmg",
                    "win-x64": "win-x64.zip", "linux-x64": "linux-x64.tar.gz"}
        self.assertEqual(len(packages), 5)
        self.assertEqual({p["rid"]: p["suffix"] for p in packages if "rid" in p}, expected)
        self.assertEqual({p.brew for p in PLATFORMS if p.brew}, {"arm", "intel"})

    def test_download_rejects_truncation_overrun_and_wrong_digest(self):
        data = b"a" * (1024 * 1024 + 8)
        asset = dict(browser_download_url="unused", size=len(data), name="installer",
                     digest="sha256:" + hashlib.sha256(data).hexdigest())
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "installer"
            fetch_package(asset, path, lambda url, timeout: io.BytesIO(data))
            self.assertEqual(path.read_bytes(), data)
            for i, bad in enumerate([data[1:], data + b"x", data[:-1] + b"x"]):
                with self.assertRaises(ValueError):
                    fetch_package(asset, path.with_suffix(f".{i}"), lambda url, timeout: io.BytesIO(bad))

    def test_downloads_do_not_change_identity_but_replacements_do(self):
        release, _ = fixture("1.3.0")
        release["id"] = 1
        for index, item in enumerate(release["assets"]):
            item["id"] = index
        before = fingerprint(release)
        release["assets"].reverse()
        release["assets"][0]["download_count"] = 100
        self.assertEqual(before, fingerprint(release))
        release["assets"][0]["id"] = 1000
        self.assertNotEqual(before, fingerprint(release))

    def test_cask_and_tap_must_match_by_version_architecture_and_bytes(self):
        prefix = BASE + "/download/v1.3.0/AmphetamineNet-1.3.0-"
        cask = f'''version "1.3.0"
sha256 arm: "{"a"*64}", intel: "{"b"*64}"
on_arm do
  url "{prefix}macos-arm64.dmg"
end
on_intel do
  url "{prefix}macos-intel.dmg"
end
'''.encode()

        def run(data, tap):
            release, files = fixture("1.3.0")
            for item in release["assets"]:
                if item["name"].endswith("intel.dmg"):
                    item["digest"] = "sha256:" + "b" * 64
            url = prefix + "homebrew-cask.rb"
            release["assets"].append(dict(name=url.split("/")[-1], size=len(data), state="uploaded",
                                          browser_download_url=url, digest="sha256:" + hashlib.sha256(data).hexdigest()))
            files[url] = data
            files[TAP] = json.dumps(dict(encoding="base64", content=base64.b64encode(tap).decode()))
            verify_cask(release, files.__getitem__)

        run(cask, cask)
        run(b"  auto_updates true\n" + cask, cask)
        with self.assertRaisesRegex(ValueError, "tap"):
            run(cask, b'previous version')
        for wrong in [cask.replace(b"1.3.0", b"1.2.0", 1), cask.replace(b"arm64", b"intel"),
                      cask.replace(b"b" * 64, b"a" * 64)]:
            with self.assertRaises(ValueError):
                run(wrong, wrong)
