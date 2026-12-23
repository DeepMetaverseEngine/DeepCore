"""Create a relocatable DeepCore workspace from a materialized source distribution."""
import argparse
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import time

import framework_git
from template_assets import ASSETS, install_battlehub, load_plan, template_path
from render_project import copy_snapshot, render_game

SKILL = Path(__file__).resolve().parents[1]
CS_KEYWORDS = set("""
abstract as base bool break byte case catch char checked class const continue decimal default
delegate do double else enum event explicit extern false finally fixed float for foreach goto if
implicit in int interface internal is lock long namespace new null object operator out override
params private protected public readonly ref return sbyte sealed short sizeof stackalloc static
string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual
void volatile while
""".split())


def install_entry(source, target):
    # A new directory can be held briefly by Windows file indexing during generation.
    for delay in (0.1, 0.25, 0.5, 1.0):
        try:
            return source.rename(target)
        except PermissionError:
            if target.exists():
                raise
            time.sleep(delay)
    return source.rename(target)


def check_destination(dest, lock=None):
    entries = [entry for entry in dest.iterdir() if entry != lock]
    if not entries:
        return
    # Keep existing repository metadata and a starter LFS policy intact.
    names = {entry.name for entry in entries}
    if ".git" in names and names <= {".git", ".gitattributes"}:
        git = ["git", "-C", str(dest)]
        root = subprocess.check_output(git + ["rev-parse", "--show-toplevel"]).decode("utf-8").strip()
        tracked = subprocess.check_output(git + ["ls-files", "--cached", "-z"])
        attrs = dest / ".gitattributes"
        if ".gitattributes" in names and (not attrs.is_file() or attrs.is_symlink()):
            raise ValueError(f"Invalid attributes file: {attrs}")
        if Path(root).resolve() == dest and (not tracked or (attrs.is_file() and tracked == b".gitattributes\0")):
            return
    raise ValueError(f"Expected an empty directory or a Git repository with at most .gitattributes: {dest}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--name", required=True, help="Project prefix and C# namespace")
    parser.add_argument("--dest", required=True, type=Path, help="New directory or starter Git checkout")
    parser.add_argument("--snapshot", action="store_true", help="Copy an offline framework snapshot instead of a Git submodule")
    parser.add_argument("--core", type=Path, default=SKILL.parents[2], help="DeepCore source root")
    parser.add_argument("--with-sign-in", action="store_true", help="Include the optional seven-day sign-in modules and checks")
    parser.add_argument("--feature", action="append", default=[], help="Optional feature ID, repeatable")
    parser.add_argument("--generate-only", action="store_true", help="Skip build and runtime checks, still validate root and Unity skills")
    args = parser.parse_args()
    name = args.name
    if (not re.fullmatch(r"[A-Za-z][A-Za-z0-9_]*", name) or name in CS_KEYWORDS
            or name.lower() in {"deepcore", "deepcrystal", "deepfrozen", "deepmetagame", "gate", "mmo", "system"}
            or re.fullmatch(r"CON|NUL|AUX|PRN|COM[1-9]|LPT[1-9]", name, re.I)):
        parser.error("Choose a non-reserved C# project identifier, e.g. Aurora.")
    core, dest = args.core.resolve(), args.dest.resolve()
    # All templates, hooks and checks must come from the selected framework version.
    entry = core / ASSETS.parent / "scripts/init_project.py"
    if entry != Path(__file__).resolve():
        if not entry.is_file():
            parser.error(f"Missing matching initializer: {entry}")
        raise SystemExit(subprocess.call([sys.executable, "-B", str(entry), *sys.argv[1:]]))
    plan = load_plan(core / ASSETS / "init.json")
    if plan["version"] != 2:
        parser.error("Unsupported template manifest version")
    features = list(dict.fromkeys(args.feature + (["seven-day-sign-in"] if args.with_sign_in else [])))
    if core == dest or core in dest.parents or dest in core.parents:
        parser.error("Keep the target and input directories separate.")
    for file in ("DeepCore/DeepCore.csproj", "DeepMetaGame.Host/DeepMetaGame.Host.csproj", ASSETS / "init.json"):
        if not (core / file).is_file():
            parser.error(f"Missing source: {core / file}")
    for library in ("DeepGameEditor3D.Main", "DeepGameEditor3D.Plugin3D", "DeepEditor.Common", "DeepMetaGame.Win32"):
        file = core / ".outputs/net10.0-windows" / f"{library}.dll"
        with file.open("rb") as stream:
            materialized = stream.read(2) == b"MZ"
        if not materialized:
            parser.error(f"Missing editor binary or Git LFS pointer: {file}. Materialize DeepCore LFS files first.")
    dest.mkdir(parents=True, exist_ok=True)
    check_destination(dest)
    path = f"{name}SLN/DeepCore"
    dependency = {"mode": "snapshot", "path": path} if args.snapshot else framework_git.describe(core, path)
    # Finish rendering before exposing source files. Use an exclusive directory for concurrent initializers.
    with tempfile.TemporaryDirectory(prefix=".deepcore-stage-", dir=dest.parent) as staging:
        stage = Path(staging)
        render_game(core, stage, name, features, plan, dependency)
        if args.snapshot:
            copy_snapshot(core, template_path(stage, path), plan)
        else:
            framework_git.checkout(core, stage, dependency)
        # Validate the materialized framework and Unity assets before installing even --generate-only.
        framework = template_path(stage, path)
        for component in ("DeepEditor.Contracts", "DeepEditor.McpServer"):
            project = framework / component / f"{component}.csproj"
            if not project.is_file():
                raise ValueError(f"Missing editor project in the selected framework revision: {project}")
        unity = stage / f"{name}Unity"
        install_battlehub(framework, unity)
        for script in ("using-unity/scripts/check_index.py", "unity-build-verification/scripts/check_yooasset.py"):
            checker = unity / ".agents/skills" / script
            subprocess.run([sys.executable, "-B", str(checker)], cwd=stage, check=True)
        # The root guide also links to the just-installed framework.
        checker = template_path(stage, plan["outputs"]["skillCheck"])
        subprocess.run([sys.executable, "-B", str(checker), "--worktree"], cwd=stage, check=True)
        # Keep the lock during installation and roll back only entries installed by this run.
        lock = dest / ".deepcore-init.lock"
        lock.touch(exist_ok=False)
        installed = []
        try:
            check_destination(dest, lock)
            existing = (dest / ".git").exists()
            # Register in staging when possible. Never transplant an existing parent's .git.
            if not args.snapshot and not existing:
                framework_git.git(stage, "init", "--quiet")
                framework_git.register(stage, dependency)
            for item in stage.iterdir():
                if item.name == ".gitattributes" and (dest / item.name).is_file():
                    continue
                installed.append(install_entry(item, dest / item.name))
            if not args.snapshot and existing:
                framework_git.register(dest, dependency)
        except BaseException:
            for item in reversed(installed):
                item.rename(stage / item.name)
            raise
        finally:
            lock.unlink()
    print(f"Generated {dest} ({dependency['mode']}). Rebuild with Build.ps1.", flush=True)
    if not args.generate_only:
        for key, flags in (("build", ["-PublishSkills", "-Verify"]), ("checks", [])):
            subprocess.run(["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                            str(dest / plan["outputs"][key]), *flags], cwd=dest, check=True)


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, KeyError, subprocess.CalledProcessError) as error:
        sys.exit(str(error))
