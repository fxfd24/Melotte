"""Verify the public OSWorld-G fixtures. Only --fetch may contact GitHub."""
import argparse
import concurrent.futures
import hashlib
import json
from pathlib import Path
import re
import shutil
import struct
import time
import urllib.error
import urllib.request

REVISION = "daa6bd8e0e629f0917ad2984df930bf0bd967540"
TREE = "https://api.github.com/repos/xlang-ai/OSWorld-G/git/trees/" + REVISION + "?recursive=1"
RAW = "https://raw.githubusercontent.com/xlang-ai/OSWorld-G/" + REVISION + "/"
MANIFEST_DIGEST = "2ad3df388dafd1fcfd990aa41e4bc9ff7a46964773917be7fb40b282e5ba7bf2"
ROOT = Path(__file__).resolve().parents[1] / "build" / ".checks" / ("osworld-g-" + REVISION[:7])
ANN = "benchmark/OSWorld-G.json"


def download(url, limit):
    for attempt in range(3):
        try:
            request = urllib.request.Request(url, headers={"User-Agent": "Aylbi-OSWorld-G-lab"})
            with urllib.request.urlopen(request, timeout=30) as data:
                if data.geturl() != url:
                    raise ValueError("Unexpected dataset redirect")
                payload = data.read(limit + 1)
                if len(payload) > limit:
                    raise ValueError("File exceeds the expected size")
                return payload
        except (urllib.error.URLError, TimeoutError, ConnectionError):
            if attempt == 2:
                raise
            time.sleep(2 ** attempt)


def inventory(fetch):
    index = ROOT / "files.json"
    if index.is_file():
        catalog = json.loads(index.read_bytes())
    elif fetch:
        data = json.loads(download(TREE, 8_000_000))
        if data.get("sha") != REVISION or data.get("truncated"):
            raise ValueError("Incomplete tree")
        catalog = {i["path"]: [i["sha"], i["size"]] for i in data["tree"]
                   if re.fullmatch(r"benchmark/(images/[a-zA-Z0-9._-]+\.png|OSWorld-G\.json)", i["path"])}
    else:
        raise FileNotFoundError("Verified OSWorld-G data required. No network request made.")
    encoded = json.dumps(catalog, sort_keys=True, separators=(",", ":")).encode()
    if hashlib.sha256(encoded).hexdigest() != MANIFEST_DIGEST:
        raise ValueError("Wrong dataset inventory")
    if not index.exists():
        ROOT.mkdir(parents=True, exist_ok=True)
        with index.open("xb") as file:
            file.write(encoded)
    return catalog


def asset(name, catalog, fetch):
    oid, size = catalog[name]
    dest = ROOT / name
    if ROOT.resolve() not in dest.resolve().parents:
        raise ValueError("Unexpected fixture directory")
    existing = dest.is_file()
    if existing:
        if dest.stat().st_size != size:
            raise ValueError("Local fixture size has changed")
        content = dest.read_bytes()
    elif fetch:
        content = download(RAW + name, size)
    else:
        raise FileNotFoundError(name)
    # Check identity against Git's blob IDs in the pinned manifest.
    value = hashlib.sha1(("blob %d\0" % size).encode() + content).hexdigest()
    if len(content) != size or value != oid:
        raise ValueError("Changed fixture " + name)
    if not existing:
        dest.parent.mkdir(parents=True, exist_ok=True)
        with dest.open("xb") as file:
            file.write(content)
    return content


def verify(fetch=False):
    catalog = inventory(fetch)
    labels = json.loads(asset(ANN, catalog, fetch))
    images = {"benchmark/images/" + s["image_path"]: tuple(s["image_size"]) for s in labels}
    if len(labels) != 564 or len(images) != 251 or not images.keys() <= catalog.keys():
        raise ValueError("Unexpected annotation file")
    needed = sum(catalog[path][1] for path in images if not (ROOT / path).exists())
    if fetch and needed and shutil.disk_usage(ROOT).free < needed + 2 * 1024**3:
        raise OSError("Not enough space for fixtures and a 2 GiB reserve")

    def check(name):
        buf = asset(name, catalog, fetch)
        if buf[:8] != b"\x89PNG\r\n\x1a\n" or struct.unpack(">II", buf[16:24]) != images[name]:
            raise ValueError("Unexpected PNG header or resolution")
        return len(buf)

    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
        sizes = list(pool.map(check, sorted(images)))
    print("OSWorld-G", REVISION[:7], len(labels), "tasks,", len(images), "verified PNGs,",
          sum(sizes), "bytes. No predictions made.")
    return labels


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--fetch", action="store_true", help="Fetch missing official benchmark files only")
    verify(parser.parse_args().fetch)
