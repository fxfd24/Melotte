"""Measure compact Atleyra on a private Xvfb server, with no user profile."""
import argparse
import os
from pathlib import Path
import subprocess
import sys
import time


def ticks(pid):
    # /proc wraps comm in parentheses and it may include spaces.
    fields = Path(f"/proc/{pid}/stat").read_text().rsplit(")", 1)[1].split()
    return int(fields[11]) + int(fields[12])


def rss(pid):
    pages = int(Path(f"/proc/{pid}/statm").read_text().split()[1])
    return pages * os.sysconf("SC_PAGE_SIZE")


def measure(binary, seconds, lite):
    assert os.environ["ORBIT_TEST_X11"] == "1"
    assert os.environ["ORBIT_TEST_HOME"] == os.environ["HOME"]
    args = [str(binary), "--tray"]
    if lite:
        args.append("--lite")
    proc = subprocess.Popen(args)
    try:
        time.sleep(3)
        subprocess.run(["xdotool", "search", "--onlyvisible", "--all", "--pid",
                        str(proc.pid), "--name", "^Atleyra$"], check=True,
                       stdout=subprocess.DEVNULL)
        start, cpu = time.monotonic(), ticks(proc.pid)
        samples = []
        for _ in range(seconds):
            time.sleep(1)
            if proc.poll() is not None:
                raise SystemExit("Atleyra exited during measurement")
            samples.append(rss(proc.pid))
        elapsed = time.monotonic() - start
        busy = (ticks(proc.pid) - cpu) / os.sysconf("SC_CLK_TCK")
        load, memory = busy / elapsed * 100, max(samples) / 2**20
        print(f"{binary.name}{' --lite' if lite else ''}, Xvfb, {elapsed:.1f} s, "
              f"CPU {load:.2f}% of one core, max sampled RSS {memory:.1f} MiB")
        if load > 40 or memory > 250:
            raise SystemExit("Above the Lite budget in ADR 0001")
    finally:
        if proc.poll() is None:
            proc.terminate()
        proc.wait(timeout=5)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("binary", nargs="?", type=Path, default=Path("target/debug/atleyra-linux"))
    parser.add_argument("--seconds", type=int, default=15)
    parser.add_argument("--lite", action="store_true")
    parser.add_argument("--lab", action="store_true", help=argparse.SUPPRESS)
    options = parser.parse_args()
    if options.seconds < 1:
        parser.error("--seconds must be positive")
    if options.lab:
        measure(options.binary.resolve(), options.seconds, options.lite)
    else:
        script = Path(__file__).resolve()
        print(next(line for line in Path("/proc/cpuinfo").read_text().splitlines()
                   if line.startswith("model name")), flush=True)
        cmd = [script.with_name("isolated.sh"), sys.executable, script, "--lab",
               options.binary.resolve(), "--seconds", str(options.seconds)]
        if options.lite:
            cmd.append("--lite")
        sys.exit(subprocess.run(cmd).returncode)
