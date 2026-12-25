"""Check release payloads on the publishing PC without executing or unpacking them."""
from __future__ import annotations

import hashlib
from pathlib import Path
import sys
import tarfile


def check(folder: Path, version: str) -> None:
    notices = (folder / "Atleyra-Linux-Notices.txt").read_bytes()
    if not 2000 < len(notices) < 20_000_000 or b"Slint UI" not in notices:
        raise ValueError("Missing or malformed third-party notices")
    for edition, suffix in (("full", ""), ("lite", "-Lite")):
        name = f"Atleyra-Linux{suffix}-x86_64"
        binary = (folder / name).read_bytes()
        if (not 0 < len(binary) <= 200 * 1024**2 or binary[:6] != b"\x7fELF\x02\x01"
                or binary[16:18] not in (b"\x02\x00", b"\x03\x00") or binary[18:20] != b">\x00"):
            raise ValueError(f"{name} must be an x86_64 ELF executable")
        if f"Atleyra/Linux/x86_64/{version}/{edition}\0".encode() not in binary:
            raise ValueError(f"Wrong release or edition marker for {name}")
        exe = f"Atleyra{suffix}"
        expected = {exe: binary, "NOTICES.txt": notices}
        root = Path(__file__).resolve().parents[1]
        readme = (root / "linux/docs/START.txt").read_text(encoding="utf-8").replace("@EXE@", exe)
        docs = {"README.txt": readme, "THIRD_PARTY.md": (root / "THIRD_PARTY.md").read_text(encoding="utf-8")}
        with tarfile.open(folder / (name + ".tar.gz"), "r|gz") as archive:
            seen = set()
            for item in archive:
                if (not item.isreg() or item.name in seen or item.name not in expected.keys() | docs.keys()
                        or item.mode & 0o7022 or not 0 < item.size <= 200 * 1024**2):
                    raise ValueError(f"Unexpected file or mode in {name}: {item.name!r} ({item.mode:o})")
                seen.add(item.name)
                if item.name == exe and not item.mode & 0o100:
                    raise ValueError("Archive is missing the executable flag")
                data = archive.extractfile(item).read()
                if item.name in expected:
                    if data != expected[item.name]:
                        raise ValueError(f"Unexpected {item.name} in {name}")
                elif data.decode("utf-8").replace("\r\n", "\n") != docs[item.name]:
                    raise ValueError(f"Wrong {item.name} in {name}")
            if seen != expected.keys() | docs.keys():
                raise ValueError(f"Incomplete archive for {name}")
        print(f"Verified {name} and archive, {version}, SHA-256 {hashlib.sha256(binary).hexdigest()}")


if __name__ == "__main__":
    check(Path(sys.argv[1]), sys.argv[2])
