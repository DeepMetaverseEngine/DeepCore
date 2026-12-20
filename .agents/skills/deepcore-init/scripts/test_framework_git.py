"""Run with python -B test_framework_git.py from a materialized DeepCore checkout."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

import framework_git
import init_project

ENTRY = Path(__file__).resolve().with_name("init_project.py")
CORE = ENTRY.parents[4]
MODULE = "TrialSLN/DeepCore"


class InitTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(prefix="dc-init-")
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name).resolve() / "New game"

    def generate(self, *options):
        args = [str(ENTRY), "--name", "Trial", "--dest", str(self.root), "--generate-only", *options]
        with patch.object(sys, "argv", args):
            init_project.main()
        self.assertTrue((self.root / "Checks/SampleChecks.csproj").is_file())
        self.assertIn("TrialSLN/Trial", (self.root / "Check.ps1").read_text(encoding="utf-8"))
        self.assertNotIn("deepcore-init", (self.root / "Check.ps1").read_text(encoding="utf-8"))
        self.assertNotIn("Checks/", (self.root / "TrialSLN/Trial/Trial.slnx").read_text(encoding="utf-8"))
        return json.loads((self.root / ".deepcore-init.json").read_text(encoding="utf-8"))

    def check_module(self, data):
        child = self.root / MODULE
        revision = framework_git.git(CORE, "rev-parse", "HEAD")
        self.assertEqual(data["framework"]["mode"], "submodule")
        self.assertEqual(data["framework"]["revision"], revision)
        self.assertEqual(framework_git.git(child, "rev-parse", "HEAD"), revision)
        self.assertEqual(framework_git.git(child, "remote", "get-url", "origin"),
                         framework_git.git(CORE, "remote", "get-url", "origin"))
        self.assertTrue((child / ".git").is_file())
        self.assertFalse((child / ".agents/deepcore-snapshot").exists())
        self.assertEqual(framework_git.git(child, "status", "--porcelain"), "")
        framework_git.verify(self.root, MODULE)
        framework_git.git(self.root, "submodule", "update", "--init", "--recursive")

    def test_new(self):
        self.check_module(self.generate())
        self.assertEqual(framework_git.git(self.root, "ls-files").splitlines(), [".gitmodules", MODULE])

    def test_missing_unity_skill_input_stops_install(self):
        render = init_project.render_game

        def incomplete(core, stage, *args):
            render(core, stage, *args)
            skills = stage / "TrialUnity/.agents/skills"
            (skills / "unity-cli/SKILL.md").unlink()
            (skills / "unity-client-debug/SKILL.md").write_text("broken", encoding="utf-8")
            with (skills / "using-unity/SKILL.md").open("a", encoding="utf-8") as guide:
                guide.write("[bad](missing.md)")

        with patch.object(init_project, "render_game", side_effect=incomplete):
            with self.assertRaises(subprocess.CalledProcessError):
                self.generate()
        self.assertEqual(list(self.root.iterdir()), [])

    def test_starter(self):
        self.root.mkdir(parents=True)
        framework_git.git(self.root, "init", "--quiet")
        attrs = self.root / ".gitattributes"
        attrs.write_bytes(b"* text=auto\n# custom\n")
        framework_git.git(self.root, "add", ".gitattributes")
        original = framework_git.git(self.root, "ls-files", "-s", "--", ".gitattributes")
        data = self.generate("--with-sign-in")
        self.check_module(data)
        self.assertEqual(data["features"], ["seven-day-sign-in"])
        self.assertEqual(attrs.read_bytes(), b"* text=auto\n# custom\n")
        self.assertEqual(framework_git.git(self.root, "ls-files", "-s", "--", ".gitattributes"), original)

    def test_rollback(self):
        self.root.mkdir(parents=True)
        framework_git.git(self.root, "init", "--quiet")
        with patch.object(framework_git, "verify", side_effect=ValueError("test failure")):
            with self.assertRaisesRegex(ValueError, "test failure"):
                self.generate()
        self.assertEqual([p.name for p in self.root.iterdir()], [".git"])
        self.assertEqual(framework_git.git(self.root, "ls-files"), "")
        self.assertNotIn("submodule.", framework_git.git(self.root, "config", "--local", "--list"))

    def test_protect_nonempty(self):
        self.root.mkdir(parents=True)
        (self.root / "keep.txt").write_bytes(b"existing")
        with self.assertRaisesRegex(ValueError, "empty directory"):
            self.generate()
        self.assertEqual((self.root / "keep.txt").read_bytes(), b"existing")

    def test_snapshot(self):
        data = self.generate("--snapshot", "--feature", "chat", "--feature", "mail")
        self.assertEqual(data["framework"]["mode"], "snapshot")
        self.assertFalse((self.root / ".gitmodules").exists())
        child = self.root / MODULE
        self.assertFalse((child / ".git").exists())
        index = (child / ".agents/deepcore-snapshot").read_text(encoding="utf-8")
        self.assertNotIn("deepcore-init/", index)
        self.assertIn("deepcore-fullstack/SKILL.md", index)
        editor = self.root / "Data/GameEditor"
        subprocess.run(["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                        str(child / "Export-GameEditorSkills.ps1"), "-EditorRoot", str(editor)], check=True)
        self.assertFalse((editor / ".agents/skills/deepcore-init").exists())
        self.assertTrue((editor / ".agents/skills/deepcore-fullstack/SKILL.md").is_file())
        self.assertEqual(data["features"], ["chat", "mail"])
        entry = child / ENTRY.relative_to(CORE)
        subprocess.run([sys.executable, "-B", str(entry), "--help"], stdout=subprocess.DEVNULL, check=True)
        with self.assertRaisesRegex(ValueError, "--snapshot"):
            framework_git.describe(child, MODULE)


if __name__ == "__main__":
    unittest.main(verbosity=2)
