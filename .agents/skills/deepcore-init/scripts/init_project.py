"""Create a relocatable DeepCore workspace from a materialized source distribution."""
import argparse
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import uuid

SKILL = Path(__file__).resolve().parents[1]
TOKEN = "__Game__"
IGNORE = shutil.ignore_patterns(".git", ".vs", "bin", "obj", "__pycache__", "*.csproj.user", "*.suo")
CS_KEYWORDS = set("""
abstract as base bool break byte case catch char checked class const continue decimal default
delegate do double else enum event explicit extern false finally fixed float for foreach goto if
implicit in int interface internal is lock long namespace new null object operator out override
params private protected public readonly ref return sbyte sealed short sizeof stackalloc static
string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual
void volatile while
""".split())


def render_tree(source, destination, name):
    for template in sorted(source.rglob("*")):
        if template.is_file():
            relative = str(template.relative_to(source)).replace(TOKEN, name)
            if relative.endswith(".tmpl"):
                relative = relative[:-5]
            target = destination / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text(template.read_text(encoding="utf-8").replace(TOKEN, name), encoding="utf-8")


def generate(root, name, core):
    solution = root / f"{name}SLN" / name
    shutil.copytree(core, solution.parent / "DeepCore", ignore=IGNORE)
    render_tree(SKILL / "assets" / "workspace", root, name)
    render_tree(SKILL / "references" / "seven-day-sign-in", solution, name)

    for folder in ("Artist", "Data/Templates/excel", "Data/FGUIEditor/assets", "Docs",
                   f"{name}Unity/Assets/Plugins/Library"):
        directory = root / folder
        directory.mkdir(parents=True, exist_ok=True)
        (directory / ".gitkeep").touch()
    fairy_project = root / "Data/FGUIEditor" / f"{name}.fairy"
    fairy_project.write_text(
        f'<projectDescription id="{uuid.uuid4().hex}" type="Unity" version="5.0"/>\n', encoding="utf-8"
    )


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--name", required=True, help="Project prefix and C# namespace")
    parser.add_argument("--dest", required=True, type=Path, help="Empty or new project directory")
    parser.add_argument("--core", type=Path, default=SKILL.parents[2], help="DeepCore source root")
    parser.add_argument("--generate-only", action="store_true", help="Skip the initial build and checks")
    args = parser.parse_args()
    name = args.name
    if (not re.fullmatch(r"[A-Za-z][A-Za-z0-9_]*", name) or name in CS_KEYWORDS
            or name.lower() == "deepcore" or re.fullmatch(r"CON|NUL|AUX|PRN|COM[1-9]|LPT[1-9]", name, re.I)):
        parser.error("Choose a non-reserved C# project identifier, e.g. Aurora.")
    core, dest = args.core.resolve(), args.dest.resolve()
    if core == dest or core in dest.parents or dest in core.parents:
        parser.error("Keep the target and input directories separate.")
    for file in ("DeepCore/DeepCore.csproj", "DeepMetaGame.Host/DeepMetaGame.Host.csproj"):
        if not (core / file).is_file():
            parser.error(f"Missing source: {core / file}")
    for library in ("DeepGameEditor3D.Main", "DeepGameEditor3D.Plugin3D", "DeepEditor.Common", "DeepMetaGame.Win32"):
        file = core / ".outputs/net10.0-windows" / f"{library}.dll"
        with file.open("rb") as stream:
            materialized = stream.read(2) == b"MZ"
        if not materialized:
            parser.error(f"Missing editor binary or Git LFS pointer: {file}. Materialize DeepCore LFS files first.")
    dest.mkdir(parents=True, exist_ok=True)
    if any(dest.iterdir()):
        parser.error(f"Destination must be empty: {dest}")
    # Finish rendering before exposing source files. Use an exclusive directory for concurrent initializers.
    with tempfile.TemporaryDirectory(prefix=".deepcore-stage-", dir=dest.parent) as staging:
        stage = Path(staging)
        generate(stage, name, core)
        # Keep the lock during installation and roll back only entries installed by this run.
        lock = dest / ".deepcore-init.lock"
        lock.touch(exist_ok=False)
        installed = []
        try:
            if any(path != lock for path in dest.iterdir()):
                raise ValueError(f"Destination changed during initialization: {dest}")
            for item in stage.iterdir():
                installed.append(item.rename(dest / item.name))
        except BaseException:
            for item in reversed(installed):
                item.rename(stage / item.name)
            raise
        finally:
            lock.unlink()
    print(f"Generated {dest}. Rebuild with Build.ps1.", flush=True)
    if not args.generate_only:
        subprocess.run(["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                        str(dest / "Build.ps1"), "-Verify"], cwd=dest, check=True)


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        sys.exit(str(error))
