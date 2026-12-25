"""Inventory the exact Linux runtime dependencies and include their packaged notices."""
import json
from pathlib import Path
import subprocess
import sys


def cargo(*args):
    return subprocess.check_output(["cargo", *args], text=True, encoding="utf-8")


target = "x86_64-unknown-linux-gnu"
tree = cargo(
    "tree", "--locked", "--target", target, "--edges", "normal", "--prefix", "none", "--format", "{p}")
selected = {tuple(line.split()[:2]) for line in tree.splitlines()}
meta = json.loads(cargo("metadata", "--locked", "--filter-platform", target, "--format-version", "1"))
groups = {}
index = []
for pkg in sorted(meta["packages"], key=lambda item: (item["name"], item["version"])):
    name = pkg["name"]
    ver = pkg["version"]
    if (name, "v" + ver) not in selected or not pkg["source"]:
        continue
    root = Path(pkg["manifest_path"]).parent
    key = f"{name} {ver}"
    license_id = pkg["license"] or "See package notice"
    index.append(f"{key} | {license_id} | https://crates.io/crates/{name}/{ver}")
    files = [p for p in root.iterdir()
             if p.name.lower().startswith(("licen", "copying", "notice", "copyright", "unlicense"))]
    for folder in ("licenses", "LICENSES"):
        directory = root / folder
        if directory.is_dir():
            files.extend(directory.iterdir())
    if pkg["license_file"]:
        files.append(root / pkg["license_file"])
    for notice in sorted(set(files)):
        if (not notice.is_file() or notice.is_symlink() or not notice.resolve().is_relative_to(root.resolve())
                or notice.stat().st_size > 1024 * 1024):
            continue
        content = notice.read_text("utf-8", errors="replace").strip()
        if content and "\x00" not in content:
            groups.setdefault(content, []).append(f"{key} / {notice.name}")

if not any(line.startswith("slint 1.15.1 ") for line in index) or len(index) < 20:
    raise RuntimeError("Incomplete Linux dependency metadata")
with Path(sys.argv[1]).open("w", encoding="utf-8", newline="\n") as out:
    out.write("Melotte · Atleyra for Linux\n")
    out.write("Ubuntu port by JohnSili. Windows client and releases by fxfd24.\n")
    out.write("https://github.com/fxfd24/Melotte/blob/main/THIRD_PARTY.md\n")
    out.write("Slint UI · https://slint.dev/legal/royalty-free/2.0/\n\n")
    out.write("Runtime dependency declarations as supplied by each package\n\n")
    out.write("\n".join(index))
    for content, packages in groups.items():
        out.write("\n\n" + "=" * 70 + "\n" + "\n".join(packages) + "\n\n" + content + "\n")
print(f"Linux runtime dependencies: {len(index)} packages, {len(groups)} distinct notice texts.")
