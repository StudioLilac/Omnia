import json
import re
from pathlib import Path

packages = Path("Packages")
manifest = json.loads((packages / "manifest.json").read_text())["dependencies"]
locked = json.loads((packages / "packages-lock.json").read_text())["dependencies"]
exact_version = re.compile(r"\d+\.\d+\.\d+(?:[-+][\w.-]+)?")

issues = []
for name, requested in manifest.items():
    entry = locked.get(name, {})
    if entry.get("depth") != 0:
        issues.append(f"{name} is missing as a direct dependency in packages-lock.json")
    elif (exact_version.fullmatch(requested) or entry.get("source") == "git") and entry.get("version") != requested:
        issues.append(f"{name} requests {requested}; packages-lock.json has {entry.get('version')}")

for name, entry in locked.items():
    if entry.get("depth") == 0 and entry.get("source") != "embedded" and name not in manifest:
        issues.append(f"{name} is still a direct dependency in packages-lock.json")

if issues:
    raise SystemExit("\n".join(issues) + "\nResolve packages in Unity and include the updated lockfile.")
