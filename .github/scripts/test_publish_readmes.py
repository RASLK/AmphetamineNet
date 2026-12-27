"""Exercise the actual retry loop with no Git repository, credentials or network."""

import os
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path


class PublishTests(unittest.TestCase):
    def simulate(self, scenario, expected_exit, pushes):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            scripts = root / ".github/scripts"
            scripts.mkdir(parents=True)
            shutil.copyfile(Path(__file__).with_name("publish-readmes.sh"), scripts / "publish-readmes.sh")
            (scripts / "readme-patch.sh").write_text('echo "$PATCH"\n')
            # Isolate all Git and release API calls. Only bash, cut and grep are needed.
            for tool in ("bash", "cut", "grep"):
                (root / tool).symlink_to(shutil.which(tool))
            result = subprocess.run(["bash", "-c", STUBS], cwd=root, env={
                "PATH": str(root), "SCENARIO": scenario, "EXPECTED_PATCH": "good", "EXPECTED_RELEASE": "latest",
                "PATCH": "unexpected" if scenario == "conflict" else "good",
            }, capture_output=True, timeout=5)
            self.assertEqual(result.returncode, expected_exit, result.stderr)
            self.assertEqual(result.stdout.count(b"push attempted"), pushes)

    def test_retry_only_on_concurrent_main_update(self):
        for case in (("fast-forward", 0, 1), ("race", 0, 2), ("busy", 1, 3), ("denied", 1, 1),
                     ("lost-response", 0, 1), ("conflict", 1, 0), ("already-current", 0, 0),
                     ("new-release", 1, 0), ("changed-tools", 1, 0)):
            with self.subTest(case=case):
                self.simulate(*case)


STUBS = """
python3() {
  [[ "$*" == *"--expected latest" && "$SCENARIO" != new-release ]]
}
git() {
  if [[ "$1" == -c ]]; then shift 2; fi
  case "$1" in
    status|config|fetch|switch|add|commit) return 0 ;;
    rev-parse) if [[ "$2" == FETCH_HEAD ]]; then echo "base$attempt"; else echo local; fi ;;
    diff)
      if [[ "$2" == --check ]]; then return 0; fi
      if [[ "$*" == *" -- .github" ]]; then [[ "$SCENARIO" != changed-tools ]];
      else [[ "$SCENARIO" == already-current ]]; fi ;;
    log) echo "Co-Authored-By: GPT-6.2-Sol" ;;
    push)
      [[ "$*" == "push origin HEAD:main" ]] || exit 99
      echo "push attempted"
      [[ "$SCENARIO" == fast-forward || ( "$SCENARIO" == race && "$attempt" == 2 ) ]] ;;
    ls-remote)
      case "$SCENARIO" in
        denied) echo "base$attempt" ;;
        lost-response) echo local ;;
        *) echo "base$((attempt + 1))" ;;
      esac ;;
    *) exit 98 ;;
  esac
}
source .github/scripts/publish-readmes.sh
"""
