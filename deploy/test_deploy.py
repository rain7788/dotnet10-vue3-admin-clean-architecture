"""Exercise the release entry point with local stand-ins for Docker, SSH and K3s."""
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest


class ReleaseTests(unittest.TestCase):
    def run_release(self, target, **settings):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            config = root / ".config/hanghai/tencent-k3s-access.json"
            config.parent.mkdir(parents=True)
            config.write_text(json.dumps({"host": "127.0.0.1"}))
            commands = {
                "ssh": 'bash -c "${!#}"',
                "scp": "exit 0",
                "flock": "exit 0",
                "docker": 'cat >/dev/null; output=${@:$#-1:1}; touch "${output#*dest=}"',
                "sudo": """
case "$*" in
  *"get nodes"*) echo node/test ;;
  *"imagePullPolicy"*) echo IfNotPresent ;;
  *"get deploy"*) echo "${CURRENT:-old}" ;;
  *"inspecti"*) exit 0 ;;
  *"set image"*) echo "${!#}" >> "$HOME/changes" ;;
  *"rollout status"*)
    if [[ -n "${FAIL:-}" && "$*" == *"$FAIL"* && ! -e "$HOME/failed" ]]; then
      touch "$HOME/failed"
      exit 1
    fi ;;
  *) exit 2 ;;
esac
""",
            }
            for name, script in commands.items():
                path = root / name
                path.write_text("#!/bin/bash\n" + script + "\n")
                path.chmod(0o700)
            env = dict(os.environ, HOME=directory, PATH=directory + os.pathsep + os.environ["PATH"], **settings)
            result = subprocess.run([Path(__file__).with_name("deploy.sh").resolve(), target],
                                    env=env, capture_output=True, text=True)
            changes = root / "changes"
            return result, changes.read_text().splitlines() if changes.exists() else []

    def test_docs_only_and_repeat(self):
        result, changes = self.run_release("docs")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(len(changes), 1)
        self.assertTrue(changes[0].startswith("art-docs=beauty.local/art-docs:sha-"))
        result, changes = self.run_release("docs", CURRENT=changes[0].split("=")[1])
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(changes, [])

    def test_failed_second_rollout_restores_both_in_reverse_order(self):
        result, changes = self.run_release("all", FAIL="art-web-admin")
        self.assertNotEqual(result.returncode, 0)
        self.assertEqual(len(changes), 4, result.stderr)
        self.assertEqual(changes[2:], ["art-web-admin=old", "art-api=old"])

    def test_unknown_target(self):
        result, changes = self.run_release("hanghai")
        self.assertEqual(result.returncode, 2)
        self.assertEqual(changes, [])


if __name__ == "__main__":
    unittest.main()
