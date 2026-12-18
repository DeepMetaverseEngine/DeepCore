"""Build the skill's acceptance tool outside the game tree."""
import os
from pathlib import Path
import subprocess
import tempfile


def check_samples(root, name, with_sign_in, live=False):
    projects = root / f"{name}SLN" / name
    for folder, assembly, framework in (("Client", "Client", "netstandard2.1"),
                                        ("Server", "Server", "netstandard2.1"),
                                        ("Server.Main", "ServerMain", "net10.0")):
        dll = projects / f"{name}.{folder}" / "bin" / "Release" / framework / f"{name}.{assembly}.dll"
        if not dll.is_file():
            raise FileNotFoundError(f"Missing {dll}. Run Build.ps1 -Verify from {root} first.")

    if (projects / f"{name}.Client" / "Modules" / "ClientSignInModule.cs").exists():
        with_sign_in = True
    # The game never references the verifier. Only the skill renders its templates.
    with tempfile.TemporaryDirectory(prefix="deepcore-sample-checks-") as scratch:
        source = Path(__file__).resolve().parents[1] / "references/sample-checks"
        for file in source.rglob("*.tmpl"):
            target = Path(scratch) / file.relative_to(source).with_suffix("")
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text(file.read_text(encoding="utf-8-sig").replace("__Game__", name), encoding="utf-8")
        subprocess.run(["dotnet", "run", "--project", "SampleChecks.csproj", "-c", "Release",
                        "--no-launch-profile"], cwd=scratch, check=True,
                       env=dict(os.environ, DeepCoreSampleProjects=str(projects), DeepCoreSampleEditor=str(root / "Data/GameEditor"),
                                DeepCoreCheckGate=str(live).lower(), DeepCoreCheckSignIn=str(with_sign_in).lower()))
