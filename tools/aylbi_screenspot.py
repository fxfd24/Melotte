"""ScreenSpot-v2. Labels and images stay in the local test folder. Requires Pillow."""
import argparse
import base64
import hashlib
from io import BytesIO
import json
import math
from pathlib import Path
import statistics
import subprocess
import sys
import time
import zipfile

from PIL import Image

BUILD = Path(__file__).resolve().parents[1] / "build"
CHECKS = BUILD / ".checks"
REVISION = "5efbb1f1b5463a575f2eb7bc30fe29e49c15f93c"
ROOT = CHECKS / ("screenspot-v2-" + REVISION[:7])
SPLITS = {
    "desktop": (334, "96f494e0b28eead9187c67794b02bde63350b9cb753acc5fc0384fa77c7182a4"),
    "mobile": (501, "fdd1595b64179e31407eed5929fa12e80adc6ba2ee372a3802d36da379ea1825"),
    "web": (437, "3e89e245d69f56a8e8f430917dc02f95b6fc36f8c8f2836c2cafe4dad10e823d"),
}
ARCHIVE = "750555b8b06e3898634c610cd904600feb7ec7ca530e625a00c1416a73d829ee"


def sha(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 ** 2), b""):
            digest.update(block)
    return digest.hexdigest()


def samples():
    archive = ROOT / "screenspotv2_image.zip"
    if sha(archive) != ARCHIVE:
        raise ValueError("Check the original OS-Copilot/ScreenSpot-v2 archive")
    with zipfile.ZipFile(archive) as source:
        for split, (count, digest) in SPLITS.items():
            path = ROOT / f"screenspot_{split}_v2.json"
            if sha(path) != digest:
                raise ValueError("Check the pinned " + split + " annotations")
            records = json.loads(path.read_bytes())
            if len(records) != count:
                raise ValueError("Incomplete split")
            for i, row in enumerate(records):
                # Read only referenced members, never extract the archive to disk.
                info = source.getinfo("screenspotv2_image/" + row["img_filename"])
                if info.file_size > 13310000:
                    raise ValueError("Unexpected image size")
                image = source.read(info)
                with Image.open(BytesIO(image)) as frame:
                    size = frame.size
                yield str(row.get("id", f"{path.stem}:{i}")), split, row, image, size


def score(point, row, size):
    if point is None:
        return False
    if len(point) != 2 or not all(isinstance(v, (int, float)) and 0 <= v <= 1 for v in point):
        raise ValueError("Invalid prediction")
    x, y = (v * n for v, n in zip(point, size))
    a, b, c, d = row["bbox"]
    if row.get("bbox_format", "xywh") == "xywh":
        c, d = a + c, b + d
    elif row["bbox_format"] != "xyxy":
        raise ValueError("Unknown format")
    return a <= x <= c and b <= y <= d


def run(output, vision):
    probe = BUILD / ("VisionLab.exe" if vision else "GroundLab.exe")
    if vision:
        from aylbi_vision_weights import verify
        verify()
    binary = sha(probe)
    with output.open("x", encoding="utf-8", newline="\n") as out:
        proc = subprocess.Popen([str(probe)], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                encoding="utf-8", creationflags=subprocess.CREATE_NO_WINDOW)
        try:
            def read():
                value = proc.stdout.readline()
                if not value:
                    raise RuntimeError("Probe stopped, the file is incomplete.")
                return json.loads(value)
            config = read()
            if config.get("protocol") != ("aylbi-picture-v8" if vision else None) or config.get("model") != "Qwen3.5-4B":
                raise RuntimeError("Unexpected probe")
            start = time.perf_counter()
            for index, (ident, split, row, image, size) in enumerate(samples(), 1):
                # No ground truth, filenames, platform, control type or IDs reach the probe.
                item = {"goal": row["instruction"], "png": base64.b64encode(image).decode("ascii")}
                proc.stdin.write(json.dumps(item, ensure_ascii=False) + "\n")
                proc.stdin.flush()
                pred = read()
                pred.pop("labels", None)
                pred.pop("options", None)
                record = dict(pred, id=ident, binary=binary, dataset=REVISION, **config)
                out.write(json.dumps(record, separators=(",", ":"), allow_nan=False) + "\n")
                out.flush()
                if index == 1 or index % 50 == 0 or index == 1272:
                    print(index, "/ 1272", split, round(time.perf_counter() - start, 1), "s", flush=True)
        finally:
            proc.stdin.close()
            proc.stdout.close()
            if proc.wait() and sys.exc_info()[0] is None:
                raise RuntimeError("Probe stopped unexpectedly.")


def report(before, after):
    from aylbi_vision_weights import SPEC
    paths = (before, after)
    records = [list(map(json.loads, p.read_bytes().splitlines())) for p in paths]
    total = sum(v[0] for v in SPLITS.values())
    if not all(len(rows) == total for rows in records):
        raise ValueError("Both runs must be complete")
    changes = [0, 0]
    totals = {}
    seen = set()
    for i, (ident, split, label, _, size) in enumerate(samples()):
        if ident in seen:
            raise ValueError("Duplicate record")
        seen.add(ident)
        hits = []
        for j, rows in enumerate(records):
            row = rows[i]
            if (row["id"] != ident or row["dataset"] != REVISION or row["model"] != "Qwen3.5-4B" or
                    row["binary"] != rows[0]["binary"] or row.get("protocol") != (None if not j else "aylbi-picture-v8") or
                    row.get("projector") != (SPEC["digest"] if j else None) or
                    (row["point"] is not None) != (row["kind"] == ("Point" if j else "Click"))):
                raise ValueError("Unexpected or mixed records")
            hits.append(int(score(row["point"], label, size)))
        changes[0] += hits[0] < hits[1]
        changes[1] += hits[0] > hits[1]
        for group in ("all", split, label["data_type"], split + "-" + label["data_type"]):
            line = totals.setdefault(group, [0, 0, 0])
            line[0] += 1
            line[1] += hits[0]
            line[2] += hits[1]
    result = dict(test="ScreenSpot-v2", dataset=REVISION, model=records[0][0]["model"],
                  projector=records[1][0]["projector"], totals=totals, gained=changes[0], lost=changes[1])
    for key, path, rows in zip(("labels", "vision"), paths, records):
        times = sorted(r["ocr_ms"] + r["call_ms"] for r in rows if r["call_ms"] > 0)
        if not times or not all(math.isfinite(t) and t > 0 for t in times):
            raise ValueError("Invalid timings")
        result[key] = dict(binary=rows[0]["binary"], traceHash=sha(path), calls=len(times),
                           blocked=sum(r["route"] == "blocked" for r in rows),
                           medianMs=round(statistics.median(times)), p95Ms=round(times[math.ceil(.95 * len(times))-1]))
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("trace", type=Path)
    opt = parser.add_mutually_exclusive_group()
    opt.add_argument("--vision", action="store_true", help="Use Qwen with the visual adapter")
    opt.add_argument("--compare", type=Path, help="Compare the first file with a vision trace")
    args = parser.parse_args()
    if args.compare:
        print(json.dumps(report(args.trace, args.compare), indent=2))
    elif args.trace.suffix != ".jsonl" or args.trace.resolve().parent != CHECKS.resolve():
        parser.error("Choose a new JSONL output directly under build/.checks")
    else:
        run(args.trace, args.vision)
