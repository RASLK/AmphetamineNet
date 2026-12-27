#!/usr/bin/env bash
# Ubuntu x64. Older p7zip builds may not understand the APFS volume inside a DMG.
set -euo pipefail
command -v pwsh
tools=$(mktemp -d "$RUNNER_TEMP/7zip.XXXXXX")
curl -fsSL --retry 2 --max-time 60 -o "$tools/7z.tar.xz" \
  https://github.com/ip7z/7zip/releases/download/26.06/7z2606-linux-x64.tar.xz
echo "2b539cf067b2ad48e1baa5093dbaa8818b73542d1222a0ffde9dc5f2922ea62e  $tools/7z.tar.xz" | sha256sum -c -
tar -xJf "$tools/7z.tar.xz" -C "$tools" 7zzs
mv "$tools/7zzs" "$tools/7zz"
echo "$tools" >> "$GITHUB_PATH"
