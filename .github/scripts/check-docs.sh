#!/usr/bin/env bash
set -euo pipefail

# Pin the Linux x64 build and verify it before execution on the hosted runner.
tools=$(mktemp -d)
trap 'rm -rf "$tools"' EXIT
curl -fsSL --retry 2 --max-time 60 -o "$tools/lychee.tar.gz" \
  https://github.com/lycheeverse/lychee/releases/download/lychee-v0.24.2/lychee-x86_64-unknown-linux-gnu.tar.gz
echo "1f4e0ef7f6554a6ed33dd7ac144fb2e1bbed98598e7af973042fc5cd43951c9a  $tools/lychee.tar.gz" | sha256sum -c -
tar -xzf "$tools/lychee.tar.gz" -C "$tools" --strip-components=1 lychee-x86_64-unknown-linux-gnu/lychee

files=(README.md 'docs/**/*.md')
npx --yes --ignore-scripts markdownlint-cli2@0.25.0 "${files[@]}"
"$tools/lychee" --offline --include-fragments "${files[@]}"
if [[ ${1:-} == --external ]]; then
  "$tools/lychee" --exclude-all-private --method head --timeout 15 --max-retries 2 "${files[@]}"
fi
