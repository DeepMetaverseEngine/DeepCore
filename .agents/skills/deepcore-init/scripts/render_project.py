"""Render the project layout, feature inputs and module registrations in one pass."""
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import uuid

from template_assets import ASSETS, copy_assets, load_plan, manifest_entries, template_path

IGNORE_BUILD = shutil.ignore_patterns(".git", ".vs", "bin", "obj", "__pycache__", "*.csproj.user",
                                      "*.suo", "_Template_", "*.pfx", "*.pem", "*.key", ".md5",
                                      "*.xml.bin", "*.json.bin", "*.xml.bin.meta", "*.json.bin.meta",
                                      "*.tmp", "*.log", "*.pdb", "*.dll.mdb", "*.nupkg", "*.snupkg",
                                      "generated_msg", "generated_ref", "generated_orm")


def feature_inputs(skill, plan, features):
    files, hooks = [], {"client": [], "logic": [], "ui": [], "orm": [], "orm-reference": [], "logic-reference": []}
    groups = {"SLN": "solution", "Unity": "unity", "Data": "data"}
    for feature in features:
        if feature not in plan["features"]:
            raise ValueError(f"Unknown feature {feature}. Available: {', '.join(plan['features'])}")
        config = template_path(skill / "references", plan["features"][feature])
        entry = load_plan(config)
        for name in entry["files"]:
            group, relative = name.split("/", 1)
            target = plan["roots"][groups[group]]["target"]
            if relative.endswith(".tmpl"):
                relative = relative[:-5]
            files.append((template_path(config.parent, name), target + "/" + relative))
        for key, code in entry["register"].items():
            hooks[key].append(code)
        if entry.get("orm") and not hooks["orm"]:
            hooks["orm"].append('mappings.Add(Input("__Game__.Server.Common"));')
            hooks["orm-reference"].append(
                '<ProjectReference Include="../__Game__.Server.Common/__Game__.Server.Common.csproj" />')
    return files, hooks


def copy_snapshot(core, framework, plan):
    # A maintenance checkout may also contain private experiments and local data.
    # Select paths from the index, then copy materialized files rather than LFS pointers.
    tracked = None
    if (core / ".git").exists():
        raw = subprocess.check_output(["git", "-C", str(core), "ls-files", "--cached", "-z"])
        tracked = set()
        for entry in raw.decode("utf-8").split("\0"):
            if entry:
                relative = Path(entry)
                tracked.add(relative)
                tracked.update(relative.parents)

    def ignore(directory, entries):
        skipped = IGNORE_BUILD(directory, entries)
        directory = Path(directory)
        parent = directory.relative_to(core)
        # DBLauncher ships mysql/bin as input. Only its packaged runtime belongs in a snapshot.
        if parent == Path("DeepTools.DBLauncher/mysql"):
            skipped.discard("bin")
            skipped.add("data")
        elif parent == Path("DeepTools.DBLauncher/mysql/bin"):
            skipped.update(item for item in entries if not item.lower().endswith((".exe", ".dll", ".pl")))
        elif parent == Path("DeepTools.DBLauncher/redis"):
            skipped.update(item for item in entries if item.lower().endswith((".rdb", ".aof")))
        elif parent == Path(".outputs"):
            skipped.update(set(entries) - {"net9.0-windows", "net10.0-windows"})
        elif parent.parent == Path(".outputs"):
            skipped.update(item for item in entries if not item.endswith((".dll", ".dll.config")))
        elif parent in (Path("DeepFrozen.Server.SSocket2"), Path("DeepFrozen.Server.SSocketProto")):
            skipped.add("appsettings.json")
        elif parent == Path("DeepCore.Template.SLua/lib"):
            skipped.update(("BytesHelper.dll", "slua-standalone.dll", "slua-generator.exe", "slua-generator.exe.config"))
        if tracked is not None:
            skipped.update(item for item in entries if parent / item not in tracked)
        if directory == core:
            skipped.update(("DeepCore.slnx", ".github"))
        if directory == core / ".agents":
            skipped.add(".gitignore")
        if directory == core / ASSETS.parent:
            skipped.add(ASSETS.name)
        return skipped

    shutil.copytree(core, framework, ignore=ignore)
    copy_assets(core / ASSETS, framework / ASSETS, plan)
    skills = framework / ".agents/skills"
    entries = sorted(file.relative_to(framework).as_posix() for file in skills.rglob("*")
                     if file.is_file() and file.relative_to(skills).parts[0] != "deepcore-init"
                     and file.relative_to(skills).parts[0].startswith(("deepcore-", "deepeditor-")))
    stamp = hashlib.sha256((framework / ASSETS / "init.json").read_bytes()).hexdigest()
    (framework / ".agents/deepcore-snapshot").write_text("\n".join([stamp] + entries) + "\n", encoding="utf-8")


def render_game(core, root, name, features, plan, dependency):
    rules = plan["transforms"]
    token, prefix = rules["token"], rules["sourcePrefix"]

    def path_name(value):
        return value.replace(prefix, token).replace(token, name)

    # Render only manifest inputs. Framework delivery is independent of game generation.
    assets = core / ASSETS
    inputs = [(template_path(assets, source), target) for source, target in manifest_entries(plan)]
    extra, hooks = feature_inputs(assets.parent, plan, features)
    outputs = set()
    for source, output in inputs + extra:
        target = template_path(root, path_name(output))
        if target in outputs or target.exists():
            raise ValueError(f"Duplicate template output: {target}")
        outputs.add(target)
        target.parent.mkdir(parents=True, exist_ok=True)
        with source.open("rb") as stream:
            header = stream.read(48)
        if header.startswith(b"version https://git-lfs.github.com/spec/"):
            raise ValueError(f"Restore Git LFS content for {source}")
        if target.suffix.lower() in rules["binary"]:
            if target.suffix == ".xlsx" and not header.startswith(b"PK"):
                raise ValueError(f"Invalid workbook: {source}")
            shutil.copyfile(source, target)
            continue
        text = source.read_text(encoding="utf-8-sig")
        if source.suffix == ".cs":
            text = re.sub(r"\b" + re.escape(prefix) + r"(?=[A-Z.])", token, text)
        for key, lines in hooks.items():
            marker = f"<features:{key}>"
            comment = f"<!-- {marker} -->" if key.endswith("-reference") else f"// {marker}"
            if comment in text:
                indent = text[:text.index(comment)].split("\n")[-1]
                text = text.replace(comment, ("\n" + indent).join(lines))
                hooks[key] = []
        text = text.replace("__FairyId__", uuid.uuid4().hex).replace(token, name)
        # Shell scripts must keep LF on Windows, including before the first Git checkout.
        if target.suffix == ".sh":
            target.write_bytes(text.encode("utf-8"))
        else:
            target.write_text(text, encoding="utf-8")
    if any(hooks.values()):
        raise ValueError("A selected feature did not find its registration point.")
    for group, paths in plan["directories"].items():
        for item in paths:
            folder = template_path(root, path_name(plan["roots"][group]["target"] + "/" + item))
            folder.mkdir(parents=True, exist_ok=True)
            (folder / ".gitkeep").touch()
    stamp = hashlib.sha256((assets / "init.json").read_bytes()).hexdigest()
    (root / ".deepcore-init.json").write_text(json.dumps({
        "game": name, "templateVersion": plan["version"], "manifestSha256": stamp,
        "framework": dependency,
        "features": features, "outputs": {k: path_name(v) for k, v in plan["outputs"].items()}
    }, indent=2) + "\n", encoding="utf-8")
