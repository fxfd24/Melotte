"""Verify the optional Qwen visual component under build/.checks. No network by default."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import urllib.parse
import urllib.request

BASE = Path(__file__).resolve().parents[1]
SPEC = json.loads((BASE / "models/vision.json").read_bytes())
TARGET = BASE / "build" / ".checks" / "vision" / "mmproj-F16.gguf"


def check(path):
    if path.stat().st_size != SPEC["size"]:
        raise ValueError("Unexpected projector size")
    value = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            value.update(chunk)
    if value.hexdigest() != SPEC["digest"]:
        raise ValueError("Projector verification failed")


def verify(fetch=False):
    if (SPEC["repository"] != "unsloth/Qwen3.5-4B-GGUF" or SPEC["model"] != "Qwen3.5-4B" or
            not re.fullmatch("[a-f0-9]{40}", SPEC["revision"]) or SPEC["filename"] != TARGET.name or
            not 0 < SPEC["size"] < 1024 ** 3):
        raise ValueError("Invalid projector metadata")
    if TARGET.is_file():
        check(TARGET)
        return TARGET
    if not fetch:
        raise FileNotFoundError("Vision test fixture missing. Use --fetch to opt in.")
    TARGET.parent.mkdir(exist_ok=True, parents=True)
    if TARGET.resolve().parent != TARGET.parent or TARGET.parent.resolve() != TARGET.parent:
        raise ValueError("Unexpected projector folder")
    part = TARGET.with_suffix(".gguf.part")
    start = part.stat().st_size if part.is_file() else 0
    if part.is_symlink() or part.resolve().parent != TARGET.parent or start > SPEC["size"]:
        raise ValueError("Unexpected temporary file")
    if shutil.disk_usage(TARGET.parent).free < SPEC["size"] - start + 2 * 1024 ** 3:
        raise OSError("Keep at least 2 GiB free")
    url = "https://huggingface.co/{repository}/resolve/{revision}/{filename}".format(**SPEC)
    if start < SPEC["size"]:
        req = urllib.request.Request(url, headers={"Range": f"bytes={start}-"} if start else {})
        with urllib.request.urlopen(req, timeout=90) as response:
            end = urllib.parse.urlsplit(response.geturl())
            if end.scheme != "https" or not end.hostname or not (
                    end.hostname == "huggingface.co" or end.hostname.endswith((".huggingface.co", ".hf.co"))):
                raise ValueError("Unexpected distribution host")
            if start and (response.status != 206 or not response.headers.get("Content-Range", "").startswith(f"bytes {start}-")):
                raise ValueError("Server did not resume the requested file")
            with part.open("ab" if start else "xb") as out:
                while chunk := response.read(1024 * 1024):
                    if out.tell() + len(chunk) > SPEC["size"]:
                        raise ValueError("Unexpected response length")
                    out.write(chunk)
    check(part)
    part.rename(TARGET)
    return TARGET


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--fetch", action="store_true", help="Download 641 MiB of weights from Hugging Face")
    args = parser.parse_args()
    print("Verified", verify(args.fetch).name, SPEC["size"], "bytes")
