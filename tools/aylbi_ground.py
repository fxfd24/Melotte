"""Run one local Aylbi decision per official OSWorld-G image/instruction pair."""
import argparse
import base64
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import time

from aylbi_ground_data import verify, REVISION, ROOT


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="New JSONL in build/.checks")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--reference", action="store_true", help="Use a separately built 2.7.0 reference probe")
    mode.add_argument("--vision", action="store_true", help="Send public frames to the local Qwen vision probe")
    mode.add_argument("--hint", type=Path, help="Replay a completed vision trace through the pointer refinement only")
    mode.add_argument("--raster", type=int, choices=[768, 1024, 1536, 2048],
                      help="Measure the same guide with a different pixel budget in Ki-pixels")
    parser.add_argument("--sample", action="store_true", help="Run every fifth case for a paired development comparison")
    variants = {"first": 1, "cautious": 2, "direct": 3, "functional": 4, "visible": 5, "match": 6,
                "purpose": 7, "grounded": 8, "exact": 9}
    for label, version in variants.items():
        mode.add_argument("--" + label, action="store_true", help=f"Reproduce vision development protocol {version}")
    args = parser.parse_args()
    experiment = [flag for flag in variants if getattr(args, flag)]
    if args.raster:
        experiment = [f"raster-{args.raster}"]
    if args.sample and not args.raster:
        parser.error("--sample requires --raster")
    if args.hint:
        experiment = ["hint"]
    args.vision = args.vision or bool(experiment)
    folder = Path(__file__).resolve().parents[1] / "build"
    dest = args.output.resolve()
    if dest.suffix != ".jsonl" or dest.parent != (folder / ".checks").resolve():
        parser.error("Choose a new JSONL file directly under build/.checks")
    if args.vision and not args.hint:
        from aylbi_vision_weights import verify as verify_picture
        verify_picture()
    probe = folder / ("VisionLab.exe" if args.vision else "GroundLab-reference.exe" if args.reference else "GroundLab.exe")
    if not probe.is_file():
        parser.error(f"Build {probe.name} first.")
    binary = hashlib.sha256(probe.read_bytes()).hexdigest()
    labels = verify()
    if args.sample:
        labels = labels[::5]
    if args.hint:
        trace = list(map(json.loads, args.hint.read_bytes().splitlines()))
        if len(trace) != len(labels) or not all(p["dataset"] == REVISION and p["id"] == row["id"] and
                                                p["protocol"] == "aylbi-picture-v8" for p, row in zip(trace, labels)):
            raise RuntimeError("Expected complete, aligned vision trace")
    with dest.open("x", encoding="utf-8", newline="\n") as out:
        proc = subprocess.Popen([str(probe)] + ["--" + flag for flag in experiment], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                encoding="utf-8", creationflags=subprocess.CREATE_NO_WINDOW)
        try:
            def read():
                value = proc.stdout.readline()
                if not value:
                    raise RuntimeError("Probe stopped, the file is incomplete.")
                return json.loads(value)

            config = {} if args.hint else read()
            variant = variants[experiment[0]] if experiment and not args.hint and not args.raster else 8
            if args.raster and config.get("raster") != args.raster:
                raise RuntimeError("Unexpected vision raster budget")
            expected = f"aylbi-picture-v{variant}" if args.vision else None
            if not args.hint and config.get("protocol") != expected:
                raise RuntimeError("Unexpected probe protocol")
            start = time.perf_counter()
            for index, row in enumerate(labels, 1):
                # The child receives neither the ID nor the ground-truth region or type.
                png = (ROOT / "benchmark" / "images" / row["image_path"]).read_bytes()
                request = {"goal": row["instruction"], "png": base64.b64encode(png).decode("ascii")}
                if args.hint:
                    record = dict(trace[index - 1], pointerBinary=binary, align_ms=0)
                    request = {"png": request["png"], "point": record["point"]}
                if not args.hint or request["point"] is not None:
                    proc.stdin.write(json.dumps(request, ensure_ascii=False) + "\n")
                    proc.stdin.flush()
                    pred = read()
                    if args.hint:
                        record.update(pred)
                    else:
                        record = dict(pred, id=row["id"], binary=binary, dataset=REVISION, **config)
                out.write(json.dumps(record, separators=(",", ":"), allow_nan=False) + "\n")
                out.flush()
                if index == 1 or index % 50 == 0 or index == len(labels):
                    print(index, "/", len(labels), "predictions. Elapsed", round(time.perf_counter() - start, 1), "s",
                          flush=True)
        finally:
            # Close the pipe to dispose the local runtime, even after cancellation.
            proc.stdin.close()
            proc.stdout.close()
            if proc.wait() and sys.exc_info()[0] is None:
                raise RuntimeError("Probe stopped unexpectedly.")


if __name__ == "__main__":
    main()
