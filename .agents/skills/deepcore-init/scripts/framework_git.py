"""Create and check a pinned, independently usable DeepCore submodule."""
import os
from pathlib import Path
import re
import subprocess
from urllib.parse import urlsplit


def git(root, *args):
    return subprocess.check_output(["git", "-C", str(root), *args], encoding="utf-8").strip()


def describe(core, path):
    if not (core / ".git").exists() or Path(git(core, "rev-parse", "--show-toplevel")).resolve() != core:
        raise ValueError("Default installation requires a DeepCore Git checkout. Use --snapshot for offline sources.")
    try:
        url = git(core, "config", "--get", "remote.origin.url")
    except subprocess.CalledProcessError as error:
        raise ValueError("DeepCore needs an origin remote. Configure it or use --snapshot.") from error
    # Never propagate local checkout paths or credentials to a shared .gitmodules.
    parts = urlsplit(url) if "://" in url else None
    if parts:
        valid = (parts.scheme in {"ssh", "https", "http", "git"} and parts.hostname and parts.password is None
                 and (not parts.username or parts.scheme == "ssh") and not parts.query and not parts.fragment)
    else:
        valid = re.fullmatch(r"(?:[\w.-]+@)?[\w.-]+:[^:\\\s]+", url) and not os.path.isabs(url)
    if not valid or url.startswith("-") or any(c.isspace() for c in url) or re.match(r"^[A-Za-z]:", url):
        raise ValueError("Configure a portable, credential-free origin on DeepCore or use --snapshot.")
    return {"mode": "submodule", "path": path, "revision": git(core, "rev-parse", "--verify", "HEAD"), "url": url}


def checkout(core, stage, dep):
    # Seed both Git and LFS from the selected checkout. Only the permanent origin is published.
    path, revision = dep["path"], dep["revision"]
    child = stage / path
    git(stage, "clone", "--quiet", "--no-checkout", "--no-hardlinks", str(core), path)
    if os.name == "nt":
        # Staging can push the nested Unity sources past Git for Windows' MAX_PATH.
        git(child, "config", "--local", "core.longpaths", "true")
    git(child, "lfs", "fetch", "--include=", "--exclude=", "origin", revision)
    git(child, "remote", "set-url", "origin", dep["url"])
    git(child, "checkout", "--quiet", "--detach", revision)
    git(child, "lfs", "checkout")
    git(child, "lfs", "fsck", "--objects", revision)
    if re.search(r"^[0-9a-f]+ - ", git(child, "lfs", "ls-files"), re.M):
        raise ValueError("DeepCore still contains LFS pointers. Run git lfs pull in the source checkout.")
    if git(child, "status", "--porcelain", "--untracked-files=no"):
        raise ValueError("Incomplete DeepCore checkout. Check path lengths and Git filters.")


def verify(root, path):
    child = root / path
    if not (child / ".git").exists() or Path(git(child, "rev-parse", "--show-toplevel")).resolve() != child:
        raise ValueError(f"Initialize {path} with git submodule update --init --recursive.")
    revision = git(child, "rev-parse", "HEAD")
    if git(root, "ls-files", "--stage", "--", path) != f"160000 {revision} 0\t{path}":
        raise ValueError(f"Expected a single gitlink matching {path} HEAD.")
    for key, expected in (("path", path), ("url", git(child, "config", "--get", "remote.origin.url"))):
        if git(root, "config", "-f", ".gitmodules", "--get", f"submodule.{path}.{key}") != expected:
            raise ValueError(f"Unexpected submodule {key} for {path}")
    print(f"PASS: submodule {path} at {revision}", flush=True)


def register(root, dep):
    path = dep["path"]
    # The destination check has already excluded other indexed files and .gitmodules.
    if Path(git(root, "rev-parse", "--absolute-git-dir"), "modules", path).exists():
        raise ValueError(f"Existing submodule metadata for {path}")
    section = f"submodule.{path}"
    if any(k.startswith(section + ".") for k in git(root, "config", "--local", "--name-only", "--list").splitlines()):
        raise ValueError(f"Existing submodule configuration for {path}")
    try:
        git(root, "submodule", "add", "--", dep["url"], path)
        verify(root, path)
        git(root, "submodule", "absorbgitdirs", "--", path)
    except BaseException:
        git(root, "update-index", "--force-remove", "--", ".gitmodules", path)
        subprocess.run(["git", "-C", str(root), "config", "--local", "--remove-section", section],
                       stderr=subprocess.DEVNULL)
        (root / ".gitmodules").unlink(missing_ok=True)
        raise
