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
