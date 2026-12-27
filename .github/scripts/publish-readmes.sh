#!/usr/bin/env bash
# Run only in a clean, disposable Actions checkout of the preview commit.
set -euo pipefail

: "${EXPECTED_PATCH:?missing validated patch}" "${EXPECTED_RELEASE:?missing verified release}"
test -z "$(git status --porcelain --untracked-files=no)"
base=$(git rev-parse HEAD)
git config user.name "github-actions[bot]"
git config user.email "github-actions[bot]@users.noreply.github.com"
remote_git() {
  git -c credential.helper='!gh auth git-credential' "$@"
}

for attempt in 1 2 3; do
  remote_git fetch --no-tags --depth=1 origin refs/heads/main
  target=$(git rev-parse FETCH_HEAD)
  # Do not execute different automation with the publish token.
  git diff --quiet "$base" "$target" -- .github || {
    echo 'Automation changed. Start a fresh preview.' >&2
    exit 1
  }
  git switch --detach "$target"
  python3 -B .github/scripts/sync_readmes.py --expected "$EXPECTED_RELEASE"
  if git diff --quiet -- README.md 'docs/README.*.md'; then
    echo 'Already synchronized.'
    exit 0
  fi
  # Only the reviewed lines may change. Ignore shifts in line numbers and unrelated edits.
  test "$(bash .github/scripts/readme-patch.sh)" = "$EXPECTED_PATCH" || {
    echo 'Release links changed concurrently. Start a fresh preview.' >&2
    exit 1
  }
  git diff --check
  git add -- README.md 'docs/README.*.md'
  git commit -m 'docs: sync stable release downloads' -m 'Co-Authored-By: GPT-6.2-Sol'
  test "$(git log -1 --format=%B | grep -Fxc 'Co-Authored-By: GPT-6.2-Sol')" = 1
  if remote_git push origin HEAD:main; then
    exit 0
  fi
  # A lost response is not evidence that the remote rejected the update.
  tip=$(remote_git ls-remote --exit-code origin refs/heads/main | cut -f1)
  if [[ "$tip" == "$(git rev-parse HEAD)" ]]; then exit 0; fi
  if [[ "$tip" == "$target" || "$attempt" == 3 ]]; then exit 1; fi
done
