"""Synchronize only download targets and the release label in localized READMEs."""

import argparse
import json
import re
from pathlib import Path

from readme_layout import PAGES, check_page
from release_assets import BASE, LATEST, TAG, download, fingerprint, validate, verify_cask, verify_downloads
from release_platforms import PLATFORMS

START, END = "<!-- release-links:start -->", "<!-- release-links:end -->"


def render(text, tag):
    if text.count(START) != 1 or text.count(END) != 1:
        raise ValueError("Expected one release block")
    before, rest = text.split(START)
    block, after = rest.split(END)
    label = block.strip().split(" ", 1)[0]
    if not label.startswith("["):
        raise ValueError("Missing version label")
    old = label[1:]
    if not TAG.fullmatch(old) or tuple(map(int, old[1:].split("."))) > tuple(map(int, tag[1:].split("."))):
        raise ValueError("Invalid version or attempted downgrade")
    def targets(version):
        return [f"{BASE}/tag/{version}", *(
            f"{BASE}/download/{version}/{p.filename(version[1:])}" for p in PLATFORMS
        )]

    # Validate in display order. A swapped ARM/Intel pair contains the same set of links.
    previous = targets(old)
    if re.findall(r"\]\(([^)]+)\)", block) != previous:
        raise ValueError("Unexpected release link, package order or version")
    for source, destination in zip(previous, targets(tag)):
        block = block.replace(f"]({source})", f"]({destination})", 1)
    return before + START + block.replace(f"[{old} ", f"[{tag} ", 1) + END + after


def synchronize(root, tag, check=False):
    changes = {}
    for page in PAGES:
        path = root / page
        if not path.is_file() or path.is_symlink():
            raise ValueError(f"Missing or invalid README: {page}")
        original = path.read_bytes()
        try:
            updated = render(original.decode(), tag)
            check_page(page, updated)
            updated = updated.encode()
        except ValueError as error:
            raise ValueError(f"{path}: {error}") from error
        if original != updated:
            changes[path] = updated
    if check and changes:
        raise ValueError("Outdated links in " + ", ".join(map(str, changes)))
    for path, data in changes.items():
        path.write_bytes(data)
    print(f"{tag}: {len(PAGES)} READMEs checked, {len(changes)} updated")


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Fail on stale links without writing")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--verify-downloads", action="store_true", help="Download and inspect all installers")
    mode.add_argument("--expected", help="Require the exact release verified in the preview")
    parser.add_argument("--proof", type=Path, help="Output fingerprint of the verified release")
    args = parser.parse_args(argv)
    if args.proof and not args.verify_downloads:
        parser.error("--proof requires --verify-downloads")
    latest = json.loads(download(LATEST))
    tag = validate(latest)
    proof = fingerprint(latest)
    if args.expected and args.expected != proof:
        raise ValueError("The release changed after preview")
    if args.verify_downloads:
        verify_downloads(latest)

    # The tap is a separate repository. Recheck it even if the release fingerprint matches.
    verify_cask(latest)
    if fingerprint(json.loads(download(LATEST))) != proof:
        raise ValueError("Latest release changed during verification")
    synchronize(Path(__file__).resolve().parents[2], tag, args.check)
    if args.proof:
        args.proof.write_text(proof + "\n")


if __name__ == "__main__":
    main()
