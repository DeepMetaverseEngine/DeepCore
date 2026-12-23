"""Run with python -B test_framework_git.py from a materialized DeepCore checkout."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from unittest.mock import patch

import framework_git
import init_project

ENTRY = Path(__file__).resolve().with_name("init_project.py")
CORE = ENTRY.parents[4]
MODULE = "TrialSLN/DeepCore"
ROOT_CHECK = ".agents/skills/check-git-lfs/scripts/check_skills.py"
STATUS = ".agents/skills/local-debug/scripts/status.ps1"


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
        data = json.loads((self.root / ".deepcore-init.json").read_text(encoding="utf-8"))
        self.check_editor_tools(data)
        assets = self.root / "TrialUnity/Assets"
        for key in ("yooSettings", "yooBuild", "yooRuntime"):
            self.assertTrue((self.root / data["outputs"][key]).is_file(), key)
        settings = (self.root / data["outputs"]["yooSettings"]).read_text(encoding="utf-8")
        self.assertIn("PackageName: BasePackage", settings)
        self.assertIn("PackageName: MPQFiles", settings)
        self.assertIn("Trial/资源打包/构建资源包", (self.root / data["outputs"]["yooBuild"]).read_text(encoding="utf-8"))
        self.assertNotIn("Data/GameEditor", (assets / "Scripts/Bootstrap/Startup.cs").read_text(encoding="utf-8"))
        player = self.root / data["outputs"]["unityPreview"]
        prefab = self.root / data["outputs"]["battlehub"]
        self.assertEqual(prefab, assets / "Battlehub/RTH/RTHTransformHandles.prefab")
        self.assertTrue(prefab.read_bytes().startswith(b"%YAML"))
        self.assertIn("TrialPreview.exe", player.read_text(encoding="utf-8"))
        self.assertNotIn("DeepMetaGame.UnityAssets", player.read_text(encoding="utf-8"))
        self.assertTrue((assets / "Editor/BattlehubCheck.cs").is_file())
        self.assertIn("com.unity.ugui", json.loads((assets.parent / "Packages/manifest.json")
                                                   .read_text(encoding="utf-8"))["dependencies"])
        for name in ("RTH/Scripts/SimpleEditorRTH.cs", "RTH/Scripts/SimpleEdiorRoot.cs",
                     "RTEditor/Content/Runtime/RTHandles/Fonts/FontOpenSansBold.ttf",
                     "RTEditorDemo/Runtime/RTHandles/DemoEditor.cs",
                     "RTEditorDemo/Content/Runtime/RTHandles/Resources/RTH_Move.png"):
            path = assets / "Battlehub" / name
            self.assertTrue(path.is_file(), path)
            meta = Path(str(path) + ".meta")
            guid = next(line for line in meta.read_text(encoding="utf-8").splitlines() if line.startswith("guid: "))
            self.assertIn(guid, prefab.read_text(encoding="utf-8"))
        self.assertEqual(data["outputs"]["rootGuide"], "AGENTS.md")
        self.assertEqual(data["outputs"]["skillCheck"], ROOT_CHECK)
        guide = (self.root / data["outputs"]["rootGuide"]).read_text(encoding="utf-8")
        self.assertEqual([line for line in guide.splitlines() if line.startswith("#")], [
            "# Trial 全仓工作规则", "## 关卡、场景与战斗配置", "## 在原工程开发、构建和验证", "## 模块入口",
        ])
        self.assertIn("| 工作目录 | 职责 |", guide)
        for obsolete in ("| 任务 |", "~~~powershell", "```powershell", "KingMod", "TemplateMMO"):
            self.assertNotIn(obsolete, guide)
        skills = self.root / data["outputs"]["rootSkills"]
        self.assertIn("git -C TrialSLN/DeepCore lfs pull", (skills / "project-build/SKILL.md").read_text(encoding="utf-8"))
        self.assertIn("Trial_MYSQL_GATE", (skills / "local-debug/SKILL.md").read_text(encoding="utf-8"))
        self.assertEqual({p.parent.name for p in skills.glob("*/SKILL.md")},
                         {"project-build", "local-debug", "battle-integration", "check-git-lfs"})
        for path in [self.root / "AGENTS.md", self.root / "Checks/AGENTS.md", *skills.rglob("*")]:
            if path.is_file():
                text = path.read_text(encoding="utf-8")
                self.assertNotIn("__Game__", text)
                self.assertNotIn("Rogue", text)
        return data

    def check_editor_tools(self, data):
        solution = self.root / data["outputs"]["solution"]
        projects = [node.attrib["Path"] for node in ET.parse(solution).findall(".//Project")]
        self.assertEqual(len(set(projects)), 67)
        self.assertEqual(sum(not path.startswith("../") for path in projects), 17)
        for name in ("DeepEditor.Contracts", "DeepEditor.McpServer"):
            path = f"../DeepCore/{name}/{name}.csproj"
            self.assertIn(path, projects)
            self.assertTrue((solution.parent / path).is_file())
        self.assertIn("Trial.EditorWorker/Trial.EditorWorker.csproj", projects)
        worker = (solution.parent / "Trial.EditorWorker/Program.cs").read_text(encoding="utf-8")
        self.assertIn('WorkerHost.RunAsync(args, "Trial"', worker)
        self.assertIn("tools/tables/Trial.Tools.dll", worker)
        self.assertTrue((self.root / "Checks/Editor/McpCheck.cs").is_file())
        self.assertTrue((self.root / MODULE / ".agents/skills/deepeditor-mcp/SKILL.md").is_file())
        for key, path in {
                "mcpServer": "mcp/DeepEditor.McpServer.exe", "mcpCatalog": "mcp/desktop-tools.json",
                "editorWorker": "worker/Trial.EditorWorker.exe", "tableExporter": "tables/Trial.Tools.dll",
        }.items():
            self.assertEqual(data["outputs"][key], "Data/GameEditor/tools/" + path)
            self.assertFalse((self.root / data["outputs"][key]).exists(), "Unexpected prebuilt editor output")

    def check_routes(self, *args, error=None):
        result = subprocess.run([sys.executable, "-B", str(self.root / ROOT_CHECK), *args],
                                cwd=self.root, capture_output=True)
        if error:
            self.assertNotEqual(result.returncode, 0)
            self.assertIn(error.encode(), result.stderr)
        else:
            self.assertEqual(result.returncode, 0, result.stderr)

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
        data = self.generate()
        self.check_module(data)
        self.assertEqual(framework_git.git(self.root, "ls-files").splitlines(), [".gitmodules", MODULE])

        # This disposable repository has no files from the developer.
        git = framework_git.git
        self.assertEqual(git(self.root, "check-ignore", ".output/test.txt"), ".output/test.txt")
        for key in ("mcpServer", "mcpCatalog", "editorWorker", "tableExporter"):
            path = data["outputs"][key]
            self.assertEqual(git(self.root, "check-ignore", path), path)
        git(self.root, "-c", "core.autocrlf=false", "add", "--", ".")
        tree = git(self.root, "write-tree")
        self.check_routes("--index")
        git(self.root, "rm", "--cached", "--", STATUS)
        self.check_routes("--index", error="status.ps1")
        self.check_routes("--worktree")
        guide = self.root / "AGENTS.md"
        text = guide.read_text(encoding="utf-8")
        for task in ("查询本机服状态", "审查工程规则"):
            line = next(row for row in text.splitlines() if task in row)
            guide.write_text(text.replace(line, line.replace("只读", "")), encoding="utf-8")
            self.check_routes("--worktree", error="read-only")
        guide.write_text(text.replace("首次接手与构建", "构建"), encoding="utf-8")
        self.check_routes("--worktree", error="expected one route")
        guide.write_text(text + "[broken](missing.md)\n", encoding="utf-8")
        self.check_routes("--worktree", error="missing.md")
        guide.unlink()
        self.check_routes("--worktree", error="AGENTS.md")
        self.check_routes("--ref", tree)

    def test_missing_root_skill_stops_install(self):
        render = init_project.render_game

        def incomplete(core, stage, *args):
            render(core, stage, *args)
            (stage / ".agents/skills/project-build/SKILL.md").unlink()

        with patch.object(init_project, "render_game", side_effect=incomplete):
            with self.assertRaises(subprocess.CalledProcessError) as failure:
                self.generate("--snapshot")
        self.assertTrue(any(str(p).endswith("check_skills.py") for p in failure.exception.cmd))
        self.assertEqual(list(self.root.iterdir()), [])

    def test_missing_battlehub_stops_install(self):
        render = init_project.render_game

        def incomplete(core, stage, *args):
            render(core, stage, *args)
            (stage / "TrialUnity/Assets/Battlehub.meta").unlink()

        with patch.object(init_project, "render_game", side_effect=incomplete):
            with self.assertRaisesRegex(ValueError, "Battlehub.meta"):
                self.generate()
        self.assertEqual(list(self.root.iterdir()), [])

    def test_missing_yooasset_stops_install(self):
        render = init_project.render_game

        def incomplete(core, stage, *args):
            render(core, stage, *args)
            # Keep documentation links valid so the YooAsset guard must catch the missing package.
            settings = stage / "TrialUnity/Assets/YooAssetSettings.asset"
            base_only = settings.read_text(encoding="utf-8").split("  - PackageName: MPQFiles")[0]
            settings.write_text(base_only, encoding="utf-8")

        with patch.object(init_project, "render_game", side_effect=incomplete):
            with self.assertRaises(subprocess.CalledProcessError) as error:
                self.generate()
            self.assertIn("check_yooasset.py", str(error.exception))
        self.assertEqual(list(self.root.iterdir()), [])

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
        self.assertIn("deepeditor-mcp/SKILL.md", index)
        editor = self.root / "Data/GameEditor"
        subprocess.run(["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                        str(child / "Export-GameEditorSkills.ps1"), "-EditorRoot", str(editor)], check=True)
        self.assertFalse((editor / ".agents/skills/deepcore-init").exists())
        self.assertTrue((editor / ".agents/skills/deepcore-fullstack/SKILL.md").is_file())
        self.assertTrue((editor / ".agents/skills/deepeditor-mcp/SKILL.md").is_file())
        self.assertEqual(data["features"], ["chat", "mail"])
        entry = child / ENTRY.relative_to(CORE)
        # The offline distribution must carry the template inputs for the next game too.
        other = self.root.parent / "Second game"
        subprocess.run([sys.executable, "-B", str(entry), "--name", "Demo_2", "--dest", str(other),
                        "--snapshot", "--generate-only"], cwd=child, check=True)
        guide = (other / "AGENTS.md").read_text(encoding="utf-8")
        self.assertTrue(guide.startswith("# Demo_2 全仓工作规则\n"))
        self.assertIn("Demo_2SLN/Demo_2/Demo_2.slnx", guide)
        worker = (other / "Demo_2SLN/Demo_2/Demo_2.EditorWorker/Program.cs").read_text(encoding="utf-8")
        self.assertIn('WorkerHost.RunAsync(args, "Demo_2"', worker)
        self.assertNotIn("Trial", worker)
        self.assertNotIn("Trial", guide)
        self.assertTrue((other / "Demo_2Unity/Assets/Battlehub/RTH/RTHTransformHandles.prefab").is_file())
        self.assertTrue((other / ROOT_CHECK).is_file())
        self.assertTrue((other / STATUS).is_file())
        with self.assertRaisesRegex(ValueError, "--snapshot"):
            framework_git.describe(child, MODULE)


if __name__ == "__main__":
    unittest.main(verbosity=2)
