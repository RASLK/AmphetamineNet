"""One catalog for build matrices, published filenames, the cask and README checks."""

import argparse
import json
from dataclasses import dataclass


@dataclass(frozen=True)
class Platform:
    rid: str
    runner: str
    label: str
    suffix: str
    brew: str = ""

    def filename(self, version):
        return f"AmphetamineNet-{version}-{self.suffix}"


PLATFORMS = (
    Platform("osx-arm64", "macos-26-intel", "macOS Apple Silicon", "macos-arm64.dmg", "arm"),
    Platform("osx-x64", "macos-26-intel", "macOS Intel", "macos-intel.dmg", "intel"),
    Platform("win-x64", "windows-latest", "Windows x64", "win-x64.zip"),
    Platform("linux-x64", "ubuntu-latest", "Linux x64", "linux-x64.tar.gz"),
)
SUFFIXES = tuple(p.suffix for p in PLATFORMS)


def matrix(macos):
    rows = []
    for p in PLATFORMS:
        if p.rid.startswith("osx-") == macos:
            rows.append(dict(os=p.runner, rid=p.rid, suffix=p.suffix, asset_stem=p.suffix.split(".")[0]))
    if not macos:
        # The native tests run once on the host architecture, not once per DMG.
        rows.insert(0, {"os": next(p.runner for p in PLATFORMS if p.rid.startswith("osx-"))})
    return {"include": rows}


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("target", choices=("ci", "macos", "release"))
    target = parser.parse_args().target
    if target == "release":
        print("PACKAGE_SUFFIXES=" + " ".join(SUFFIXES))
        for p in PLATFORMS:
            if p.brew:
                print(f"{p.brew.upper()}_SUFFIX={p.suffix}")
        print("DOWNLOAD_ROWS<<END_ROWS")
        for p in PLATFORMS:
            print(f"| {p.label} | `AmphetamineNet-*-{p.suffix}` |")
        print("END_ROWS")
    else:
        print("matrix=" + json.dumps(matrix(target == "macos")))
