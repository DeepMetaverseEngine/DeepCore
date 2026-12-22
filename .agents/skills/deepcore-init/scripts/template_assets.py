"""Manifest, safe paths and the reusable subset of the template sources."""
import json
from pathlib import Path
import shutil

ASSETS = Path(".agents/skills/deepcore-init/assets")


def load_plan(path):
    content = path.read_text(encoding="utf-8-sig")
    if content.startswith("version https://git-lfs.github.com/spec/"):
        raise ValueError(f"Materialize the Git LFS manifest: {path}")
    return json.loads(content)


def manifest_entries(plan):
    roots = plan["roots"]
    for group, files in plan["files"].items():
        for output, source in files.items():
            yield roots[group]["source"] + "/" + source, roots[group]["target"] + "/" + output
    solution = roots["solution"]
    for project, names in plan["projects"].items():
        for filename in names:
            source = f"{project}/{filename}"
            output = source[:-5] if source.endswith(".tmpl") else source
            yield solution["source"] + "/" + source, solution["target"] + "/" + output


def template_path(base, relative):
    path = Path(relative)
    if not path.parts or path.anchor or ".." in path.parts or ":" in relative:
        raise ValueError(f"Invalid path in assets/init.json: {relative}")
    aggregate = (path.parent.match("GameEditor/data")
                 and path.name.lower() in {"data.bytes", "data.gz.bytes", "data.bytes.xml"})
    if aggregate or relative.lower().endswith((".xml.bin", ".json.bin", ".xml.bin.meta", ".json.bin.meta")):
        raise ValueError(f"Generated editor cache is not a template input: {relative}")
    if any(part.lower() in {".git", ".vs", "obj", "bin", "generated_msg", "generated_ref", "generated_orm"}
           for part in path.parts) or path.suffix.lower() in {".user", ".pfx", ".key", ".pem", ".suo"}:
        raise ValueError(f"Private or generated template file: {relative}")
    result = base / path
    if base.resolve() not in result.resolve().parents:
        raise ValueError(f"Template path leaves {base}: {relative}")
    return result


def copy_assets(templates, destination, plan):
    sources = {"init.json", "AGENTS.md"}
    sources.update(source for source, _ in manifest_entries(plan))
    for relative in sorted(sources):
        source = template_path(templates, relative)
        target = template_path(destination, relative)
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source, target)

def install_battlehub(framework, unity):
    """Materialize only listed files from the installed revision, preserving asset GUIDs."""
    source = framework / "DeepMetaGame.UnityAssets/Assets"
    assets = unity / "Assets"
    inventory = unity / "BattleEditor/FrameworkAssets.txt"
    paths = inventory.read_text(encoding="utf-8-sig").splitlines()
    required = {
        "Battlehub/RTH/RTHTransformHandles.prefab", "Battlehub/RTH/Scripts/SimpleEdiorRoot.cs",
        "Battlehub/RTEditor/Runtime/Battlehub.RTEditor.asmdef",
        "Battlehub/RTEditor/Content/Runtime/RTHandles/Fonts/FontOpenSansBold.ttf",
        "Battlehub/RTEditorDemo/Runtime/RTHandles/DemoEditor.cs",
        "Battlehub/RTEditorDemo/Runtime/RTHandles/SimpleEditor.cs",
        "Plugins/DeepCore/Battle/BattleBootstrap.cs", "Plugins/DeepCore/Battle/BaseBattleRoot.cs",
    }
    missing = required.difference(paths)
    if missing:
        raise ValueError(f"Missing Battlehub inputs in {inventory}: {sorted(missing)}")
    for relative in paths:
        if not relative.startswith(("Battlehub/", "Plugins/DeepCore/Battle/")):
            raise ValueError(f"Unexpected Battlehub input: {relative}")
        src = template_path(source, relative)
        dest = template_path(assets, relative)
        if dest.exists():
            raise ValueError(f"Duplicate Unity asset: {dest}")
        with src.open("rb") as stream:
            header = stream.read(48)
        if not header or header.startswith(b"version https://git-lfs.github.com/spec/"):
            raise ValueError(f"Restore Battlehub Git LFS content: {src}")
        dest.parent.mkdir(parents=True, exist_ok=True)
        # Unity 6 offers these two API migrations in a blocking dialog on first import.
        if relative == "Battlehub/RTEditor/Runtime/RTCommon/RenderPipelineInfo.cs":
            code = src.read_bytes().replace(b"GraphicsSettings.renderPipelineAsset", b"GraphicsSettings.defaultRenderPipeline")
            dest.write_bytes(code.replace(b"SubsystemManager.GetInstances(", b"SubsystemManager.GetSubsystems("))
        elif relative == "Battlehub/RTH/RTHTransformHandles.prefab":
            # The original references msyhl.ttc, whose .meta alone ships in DeepCore.
            # Use the bundled Open Sans font for IMGUI without redistributing a system font.
            dest.write_bytes(src.read_bytes().replace(
                b"guid: 87c521ad5355f3c4bbee83d29d8fc2ce", b"guid: 64294437bfa54d745b7e36d10f12441b"))
        else:
            shutil.copyfile(src, dest)
    for relative in paths:
        path = assets / relative
        if path.suffix == ".meta":
            if not path.with_suffix("").exists():
                raise ValueError(f"Orphan Battlehub metadata: {path}")
            continue
        while path != assets:
            if not Path(str(path) + ".meta").is_file():
                raise ValueError(f"Missing Battlehub metadata: {path}.meta")
            path = path.parent
