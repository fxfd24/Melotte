"""Measure the compact prototype only. No desktop or input capture."""
import os
from pathlib import Path
import subprocess
import tempfile
import time


def ticks(pid):
    fields = Path(f"/proc/{pid}/stat").read_text().split()
    return int(fields[13]) + int(fields[14])


def rss(pid):
    return int(Path(f"/proc/{pid}/statm").read_text().split()[1]) * os.sysconf("SC_PAGE_SIZE")


if __name__ == "__main__":
    print(next(line for line in Path("/proc/cpuinfo").read_text().splitlines()
               if line.startswith("model name")))
    with tempfile.TemporaryDirectory() as profile:
        proc = subprocess.Popen(
            ["target/debug/atleyra-linux", "--tray"],
            env={**os.environ, "XDG_CONFIG_HOME": profile},
        )
        try:
            time.sleep(3)
            start, cpu = time.monotonic(), ticks(proc.pid)
            samples = []
            for _ in range(15):
                time.sleep(1)
                if proc.poll() is not None:
                    raise SystemExit("Atleyra exited during measurement")
                samples.append(rss(proc.pid))
            seconds = time.monotonic() - start
            busy = (ticks(proc.pid) - cpu) / os.sysconf("SC_CLK_TCK")
            print(f"{seconds:.1f} s, CPU {busy / seconds * 100:.2f}% of one core, "
                  f"max sampled RSS {max(samples) / 2**20:.1f} MiB")
        finally:
            proc.terminate()
            proc.wait()
