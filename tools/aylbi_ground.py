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
    parser.add_argument("--reference", action="store_true", help="Use a separately built 2.7.0 reference probe")
    args = parser.parse_args()
    folder = Path(__file__).resolve().parents[1] / "build"
    dest = args.output.resolve()
    if dest.suffix != ".jsonl" or dest.parent != (folder / ".checks").resolve():
        parser.error("Choose a new JSONL file directly under build/.checks")
    probe = folder / ("GroundLab-reference.exe" if args.reference else "GroundLab.exe")
    if not probe.is_file():
        parser.error("Build the corresponding GroundLab probe first.")
    binary = hashlib.sha256(probe.read_bytes()).hexdigest()
    labels = verify()
    with dest.open("x", encoding="utf-8", newline="\n") as out:
        proc = subprocess.Popen([str(probe)], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                encoding="utf-8", creationflags=subprocess.CREATE_NO_WINDOW)
        try:
            def read():
                value = proc.stdout.readline()
                if not value:
                    raise RuntimeError("Probe stopped, the file is incomplete.")
                return json.loads(value)

            config = read()
            start = time.perf_counter()
            for index, row in enumerate(labels, 1):
                # The child receives neither the ID nor the ground-truth region or type.
                png = (ROOT / "benchmark" / "images" / row["image_path"]).read_bytes()
                request = {"goal": row["instruction"], "png": base64.b64encode(png).decode("ascii")}
                proc.stdin.write(json.dumps(request, ensure_ascii=False) + "\n")
                proc.stdin.flush()
                pred = read()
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
                raise RuntimeError("GroundLab stopped unexpectedly.")


if __name__ == "__main__":
    main()
