"""Offline diagnostic only. Locate compact contours, never choose or click one.

The detector receives RGB pixels alone. The evaluator is separate in
aylbi-report.mjs. No annotations, text, application names or coordinates are
used to generate proposals. Blocked frames do not reach the detector.
"""
import argparse
import json
import math
from pathlib import Path
import time

import numpy as np
from PIL import Image, ImageDraw

from aylbi_ground_data import REVISION, ROOT, verify


def components(mask):
    """Eight-connected components of runs of adjacent edge pixels."""
    y, x = np.nonzero(np.diff(np.pad(mask, ((0, 0), (1, 1))), axis=1))
    parents = []
    runs = []
    previous, current, row = [], [], -2

    def root(i):
        while i != parents[i]:
            parents[i] = parents[parents[i]]
            i = parents[i]
        return i

    offset = 0
    for v, left, right in zip(y[::2].tolist(), x[::2].tolist(), x[1::2].tolist()):
        if v != row:
            previous, current = current if v == row + 1 else [], []
            offset, row = 0, v
        i = len(runs)
        runs.append((left, v, right, v + 1))
        parents.append(i)
        current.append(i)
        # Runs use exclusive right bounds, so equality means a diagonal.
        while offset < len(previous) and runs[previous[offset]][2] < left:
            offset += 1
        for j in range(offset, len(previous)):
            other = previous[j]
            if runs[other][0] > right:
                break
            parents[root(other)] = root(i)

    bounds = {}
    for i, (x0, y0, x1, y1) in enumerate(runs):
        group = root(i)
        if group not in bounds:
            bounds[group] = [x0, y0, x1, y1]
        else:
            box = bounds[group]
            box[0] = min(box[0], x0)
            box[2] = max(box[2], x1)
            box[3] = y1
    return bounds.values()


def propose(image):
    """Return up to 46 centers in reading order within each score band."""
    w, h = image.size
    scale = max(1, round(min(w, h) / 720))
    intensity = np.asarray(image.convert("L"), dtype=np.int16)
    edges = np.zeros((h, w), dtype=bool)
    # Subsample edges, not the original image, to retain thin strokes.
    edges[1:] |= np.abs(np.diff(intensity, axis=0)) >= 32
    edges[:, 1:] |= np.abs(np.diff(intensity, axis=1)) >= 32
    if scale > 1:
        edges = np.pad(edges, ((0, -h % scale), (0, -w % scale)))
        edges = edges.reshape(edges.shape[0] // scale, scale, -1, scale).any(axis=(1, 3))
    ranked = []
    for left, top, right, bottom in components(edges):
        dx, dy = right - left, bottom - top
        if min(dx, dy) < 6 or max(dx, dy) > 72 or max(dx, dy) > 2 * min(dx, dy):
            continue
        penalty = abs(math.log(dx / dy)) + abs(math.log(math.sqrt(dx * dy) / 18))
        center = [(left + right) * scale / (2 * w), (top + bottom) * scale / (2 * h)]
        ranked.append((penalty, top, left, center))
    return [item[-1] for item in sorted(ranked)[:46]]


def check():
    image = Image.new("RGB", (480, 360), "black")
    assert not propose(image)
    draw = ImageDraw.Draw(image)
    draw.rectangle((30, 70, 49, 89), outline="white")
    draw.ellipse((227, 158, 252, 183), fill="cyan")
    draw.line((0, 20, 479, 20), fill="white", width=2)
    points = propose(image)
    assert len(points) == 2 and points == propose(image)
    for x, y in ((40, 80), (240, 171)):
        assert any(abs(u * 480 - x) <= 2 and abs(v * 360 - y) <= 2 for u, v in points)
    assert len(components(np.eye(8, dtype=bool))) == 1
    assert len(components(np.array([[1], [0], [1]], dtype=bool))) == 2


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("run", type=Path, help="Local GroundLab JSONL")
    parser.add_argument("output", type=Path, help="New diagnostic JSONL under build/.checks")
    args = parser.parse_args()
    check()
    dest = args.output.resolve()
    if dest.suffix != ".jsonl" or dest.parent != ROOT.parent.resolve():
        parser.error("Choose a new JSONL directly under build/.checks")
    labels = verify()
    rows = [json.loads(line) for line in args.run.read_text("utf-8").splitlines()]
    if [r["id"] for r in rows] != [s["id"] for s in labels] or any(
            r["dataset"] != REVISION or r["binary"] != rows[0]["binary"] or
            r["route"] not in {"local", "rule", "blocked"} or
            (r["route"] == "blocked") != (r["kind"] == "Protected") for r in rows):
        parser.error("Expected one complete local run on the pinned dataset")
    cached = {}
    with dest.open("x", encoding="utf-8", newline="\n") as out:
        for label, row in zip(labels, rows):
            path = ROOT / "benchmark" / "images" / label["image_path"]
            points, elapsed = [], None
            if row["route"] != "blocked":
                if path not in cached:
                    start = time.perf_counter()
                    with Image.open(path) as image:
                        cached[path] = propose(image)
                    elapsed = (time.perf_counter() - start) * 1000
                points = cached[path]
            record = dict(id=row["id"], binary=row["binary"], regions=points, elapsed_ms=elapsed)
            out.write(json.dumps(record, separators=(",", ":"), allow_nan=False) + "\n")
    print("Inspected", len(cached), "distinct permitted images. No predictions made.")


if __name__ == "__main__":
    main()
