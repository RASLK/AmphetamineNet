"""Public release validation. Never execute installers or evaluate Ruby from GitHub."""

import base64
import hashlib
import json
import re
import tempfile
from pathlib import Path
from urllib.request import urlopen

from package_versions import verify_package
from release_platforms import PLATFORMS

REPO = "RASLK/AmphetamineNet"
BASE = f"https://github.com/{REPO}/releases"
LATEST = f"https://api.github.com/repos/{REPO}/releases/latest"
TAP = "https://api.github.com/repos/RASLK/homebrew-tap/contents/Casks/amphetaminenet.rb"
TAG = re.compile(r"v(?:0|[1-9][0-9]*)(?:\.(?:0|[1-9][0-9]*)){2}")


def download(url):
    with urlopen(url, timeout=30) as response:
        data = response.read(1024 * 1024 + 1)
    if len(data) > 1024 * 1024:
        raise ValueError("Unexpectedly large release metadata")
    return data


def asset_index(release):
    tag = release["tag_name"]
    if not TAG.fullmatch(tag) or release["draft"] is not False or release["prerelease"] is not False:
        raise ValueError("Expected a published stable vX.Y.Z release")
    assets = {asset["name"]: asset for asset in release["assets"]}
    if len(assets) != len(release["assets"]):
        raise ValueError("Duplicate release asset")
    return assets


def require_asset(assets, tag, name):
    asset = assets.get(name)
    if (not asset or asset["state"] != "uploaded" or not 0 < asset["size"] <= 512 * 1024 * 1024
            or asset["browser_download_url"] != f"{BASE}/download/{tag}/{name}"
            or not re.fullmatch(r"sha256:[0-9a-f]{64}", asset["digest"] or "")):
        raise ValueError(f"Missing or invalid asset: {name}")
    return asset


def check_bytes(asset, size, digest):
    if size != asset["size"] or "sha256:" + digest != asset["digest"]:
        raise ValueError(f"Size or SHA-256 mismatch: {asset['name']}")


def fetch_small(asset, fetch):
    data = fetch(asset["browser_download_url"])
    check_bytes(asset, len(data), hashlib.sha256(data).hexdigest())
    return data


def validate(release, fetch=download):
    assets = asset_index(release)
    tag = release["tag_name"]
    for p in PLATFORMS:
        name = p.filename(tag[1:])
        installer = require_asset(assets, tag, name)
        checksum = fetch_small(require_asset(assets, tag, name + ".sha256sum"), fetch)
        if checksum.decode("ascii").split() != [installer["digest"][7:], name]:
            raise ValueError(f"Checksum mismatch: {name}")
    return tag


def verify_cask(release, fetch=download):
    assets = asset_index(release)
    tag = release["tag_name"]
    version = tag[1:]
    cask = require_asset(assets, tag, f"AmphetamineNet-{version}-homebrew-cask.rb")
    data = fetch_small(cask, fetch)
    lines = [line.strip() for line in data.decode().splitlines() if line.strip()]
    macs = [p for p in PLATFORMS if p.brew]
    digests = []
    for p in macs:
        dmg = require_asset(assets, tag, p.filename(version))
        digests.append(f'{p.brew}: "{dmg["digest"][7:]}"')
        index = lines.index(f"on_{p.brew} do")
        if lines[index + 1:index + 3] != [f'url "{dmg["browser_download_url"]}"', "end"]:
            raise ValueError(f"Wrong cask URL for {p.rid}")
    if ([s for s in lines if s.startswith("version ")] != [f'version "{version}"']
            or [s for s in lines if s.startswith("sha256 ")] != ["sha256 " + ", ".join(digests)]
            or sum(s.startswith("url ") for s in lines) != len(macs)):
        raise ValueError("Cask does not match the release version or DMG digests")
    tap = json.loads(fetch(TAP))
    # Mirror the one legacy normalization performed by release-publish.yml.
    expected = b"".join(line for line in data.splitlines(keepends=True) if line.strip() != b"auto_updates true")
    if tap["encoding"] != "base64" or base64.b64decode(tap["content"]) != expected:
        raise ValueError("Homebrew tap differs from the release cask. Check the tap job before retrying.")


def fetch_package(asset, path, opener=urlopen):
    size = 0
    digest = hashlib.sha256()
    with opener(asset["browser_download_url"], timeout=60) as response, path.open("xb") as output:
        while chunk := response.read(1024 * 1024):
            size += len(chunk)
            if size > asset["size"]:
                raise ValueError(f"Oversized download: {asset['name']}")
            digest.update(chunk)
            output.write(chunk)
    check_bytes(asset, size, digest.hexdigest())


def verify_downloads(release):

    assets = asset_index(release)
    tag = release["tag_name"]
    for p in PLATFORMS:
        name = p.filename(tag[1:])
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / name
            fetch_package(require_asset(assets, tag, name), path)
            verify_package(path, p.rid, tag[1:])
            print(f"{name}: size, SHA-256 and application version verified", flush=True)


def fingerprint(release):
    # Exclude mutable download counters. A replaced asset invalidates the preview.
    asset_index(release)
    identity = [(a["name"], a["id"], a["digest"], a["size"]) for a in release["assets"]]
    payload = (release["id"], release["tag_name"], sorted(identity))
    return hashlib.sha256(json.dumps(payload).encode()).hexdigest()
