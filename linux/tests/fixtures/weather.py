"""Delay two Open-Meteo connection failures on the lab's own loopback."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import itertools
import os
from pathlib import Path
import time

assert os.readlink("/proc/self/ns/net") != os.environ["ORBIT_PARENT_NET"]
assert os.environ["ORBIT_TEST_HOME"] == os.environ["HOME"]
home = Path.home()
sequence = itertools.count(1)


class Lookup(BaseHTTPRequestHandler):
    def do_CONNECT(self):
        if self.path != "geocoding-api.open-meteo.com:443":
            (home / "unexpected-request").touch()
            self.send_error(403)
            return
        index = next(sequence)
        (home / f"request-{index}").touch()
        until = time.monotonic() + 14
        while not (home / f"release-{index}").exists() and time.monotonic() < until:
            time.sleep(.05)
        # No tunnel or TLS peer. No city leaves the network namespace.
        try:
            self.send_error(503)
        except (BrokenPipeError, ConnectionResetError):
            pass
        (home / f"done-{index}").touch()

    def log_message(self, *args):
        pass


with ThreadingHTTPServer(("127.0.0.1", 0), Lookup) as server:
    (home / "weather-port").write_text(str(server.server_port))
    server.serve_forever()
