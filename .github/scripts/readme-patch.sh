#!/usr/bin/env bash
set -euo pipefail
git diff --no-color --no-ext-diff --unified=0 -- README.md 'docs/README.*.md' |
  grep -E '^[-+]' | sha256sum | cut -d' ' -f1
