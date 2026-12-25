"""Loopback-only Ollama fixture. Run solely in the test network namespace."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
from pathlib import Path
import time

assert os.readlink("/proc/self/ns/net") != os.environ["ORBIT_PARENT_NET"]
assert os.environ["ORBIT_TEST_HOME"] == os.environ["HOME"]
home = Path.home()


class API(BaseHTTPRequestHandler):
    def send_json(self, value):
        self.wfile.write(json.dumps(value, ensure_ascii=False).encode() + b"\n")
        self.wfile.flush()

    def do_GET(self):
        assert self.path == "/api/tags"
        self.send_response(200)
        self.end_headers()
        (home / "tags").touch()
        tag = {"name": "qwen3.5:4b"}
        if (home / "foreign").exists():
            tag["remote_host"] = "https://example.test"
        self.send_json({"models": [tag]})

    def do_POST(self):
        assert self.path == "/api/chat"
        request = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        assert request["model"] == "qwen3.5:4b"
        assert "tools" not in request
        self.send_response(200)
        self.send_header("Content-Type", "application/x-ndjson")
        self.end_headers()
        number = self.server.count = self.server.count + 1
        (home / f"request-{number}.json").write_text(json.dumps(request, ensure_ascii=False))
        if os.getenv("ORBIT_FIXTURE_PLAN"):
            self.plan(request, number)
            return
        assert request["stream"] is True
        if number == 1:
            parts = ["## Цвет неба\n\n", "- **Свет** рассеивается в воздухе.\n",
                     "- Синий виден лучше.\n\n", "```text\n",
                     "останови таймер\n```\n"]
            (home / "reply.txt").write_text("".join(parts).strip())
            for text in parts:
                self.send_json({"message": {"content": text}, "done": False})
                time.sleep(.16)
            self.send_json({"message": {"content": ""}, "done": True})
        else:
            # Keep streaming until Stop or a mode change closes the request.
            try:
                for n in range(160):
                    self.send_json({"message": {"content": f"Пример {n}. "}, "done": False})
                    time.sleep(.15)
            except (BrokenPipeError, ConnectionResetError):
                (home / f"cancel-{number}").touch()

    def plan(self, request, number):
        assert request["stream"] is False
        state = json.loads(request["messages"][-1]["content"])
        allowed = request["format"]["properties"]["choice"]["enum"]
        assert [code for code, _ in state["allowed"]] == allowed
        mode = os.environ["ORBIT_FIXTURE_PLAN"]
        key, value = "WAIT", ""
        if mode == "scan":
            key = "SCAN"
        elif mode == "ask":
            key, value = "ASK", "Какое поле выбрать?"
        elif mode == "unavailable":
            key = "CLICK999"
            assert key not in allowed
        elif mode == "wrong" or (mode == "type" and number == 2):
            key = next(x for x in allowed if x.startswith("TYPE"))
            value = "Радуга" if mode == "type" else "Другое слово"
        elif mode == "type" and number == 3:
            assert any(c["value"] == "Радуга" for c in state["elements"])
            key, value = "DONE", "Поле заполнено."
        content = json.dumps({"choice": key, "argument": value}, ensure_ascii=False)
        self.send_json({"message": {"content": content}, "done": True})


server = ThreadingHTTPServer(("127.0.0.1", 11434), API)
server.count = 0
(home / "listening").touch()
server.serve_forever()
