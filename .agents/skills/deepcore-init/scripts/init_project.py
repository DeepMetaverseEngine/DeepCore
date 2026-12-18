"""Create a relocatable DeepCore workspace from a materialized source distribution."""
import argparse
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import time

from template_assets import ASSETS, load_plan
from render_project import render_game
from verify_project import check_samples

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
    # A newly cloned, empty repository may contain only its Git metadata.
    if len(entries) == 1 and entries[0].name == ".git":
        git = ["git", "-C", str(dest)]
        root = subprocess.check_output(git + ["rev-parse", "--show-toplevel"]).decode("utf-8").strip()
        if Path(root).resolve() == dest and not subprocess.check_output(git + ["ls-files", "--cached", "-z"]):
            return
    raise ValueError(f"Expected an empty directory or an empty Git repository: {dest}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--name", required=True, help="Project prefix and C# namespace")
    parser.add_argument("--dest", required=True, type=Path, help="New directory, empty Git checkout, or existing game for checks")
    parser.add_argument("--core", type=Path, default=SKILL.parents[2], help="DeepCore source root")
    parser.add_argument("--with-sign-in", action="store_true", help="Include the optional seven-day sign-in modules and checks")
    parser.add_argument("--feature", action="append", default=[], help="Optional feature ID, repeatable")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--generate-only", action="store_true", help="Skip the initial build and checks")
    mode.add_argument("--check-samples", action="store_true", help="Only check an existing game's Release DLLs")
    mode.add_argument("--check-gate", action="store_true", help="Check an existing game against its running development Gate")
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
    if args.check_samples or args.check_gate:
        check_samples(dest, name, "seven-day-sign-in" in features, live=args.check_gate)
        return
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
    # Finish rendering before exposing source files. Use an exclusive directory for concurrent initializers.
    with tempfile.TemporaryDirectory(prefix=".deepcore-stage-", dir=dest.parent) as staging:
        stage = Path(staging)
        render_game(core, stage, name, features, plan)
        # Keep the lock during installation and roll back only entries installed by this run.
        lock = dest / ".deepcore-init.lock"
        lock.touch(exist_ok=False)
        installed = []
        try:
            check_destination(dest, lock)
            for item in stage.iterdir():
                installed.append(install_entry(item, dest / item.name))
        except BaseException:
            for item in reversed(installed):
                item.rename(stage / item.name)
            raise
        finally:
            lock.unlink()
    print(f"Generated {dest}. Rebuild with Build.ps1.", flush=True)
    if not args.generate_only:
        subprocess.run(["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                        str(dest / plan["outputs"]["build"]), "-PublishSkills", "-Verify"], cwd=dest, check=True)
        check_samples(dest, name, "seven-day-sign-in" in features)


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, KeyError, subprocess.CalledProcessError) as error:
        sys.exit(str(error))
