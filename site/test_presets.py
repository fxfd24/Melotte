"""Offline contract of the live examples, fallbacks and the downloadable preset kit."""
from collections import Counter
from copy import deepcopy
from html.parser import HTMLParser
import json
from pathlib import Path, PurePosixPath
import re
import tempfile
import unittest
import zipfile

from build import OUT, ROOT
import galaxy


class Markup(HTMLParser):
    def __init__(self, content):
        super().__init__()
        self.tags = []
        self.feed(content)

    def handle_starttag(self, name, attrs):
        self.tags.append((name, dict(attrs)))

    def values(self, name):
        return [attrs[name] for _, attrs in self.tags if name in attrs]


class PresetTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.data = galaxy.registry()
        cls.pages = OUT / "presets"
        cls.homepage = (OUT / "index.html").read_text("utf-8")
        cls.home = Markup(cls.homepage)

    def test_reject_ambiguous_or_invalid_registry_entries(self):
        for group, key, attr, value in [
            ("worlds", "iris", "tilt", 500),
            ("worlds", "cinder", "light", "blue"),
            ("worlds", "iris", "opening", 0),
            ("worlds", "glacier", "seed", -2),
            ("demos", "tour", "steps", [[0, "One"], [0, "Two"]]),
            ("demos", "tour", "steps", [[2, "Two"]]),
            ("demos", "tour", "poster", 90000),
            ("demos", "layout", "duration", 0),
            ("demos", "draft", "description", "")
        ]:
            with self.subTest(field=attr):
                data = deepcopy(self.data)
                data[group][key][attr] = value
                with self.assertRaises(ValueError):
                    galaxy.registry(json.dumps(data))
        with self.assertRaises(ValueError):
            galaxy.registry('{"version":1,"version":1,"worlds":{},"demos":{}}')
        data = deepcopy(self.data)
        data["worlds"]["../bad"] = data["worlds"].pop("iris")
        with self.assertRaises(ValueError):
            galaxy.registry(json.dumps(data))

    def test_live_home_and_preview_match_original_scenarios(self):
        self.assertNotIn("data-replay", self.homepage)
        self.assertNotIn(".gif", "".join(self.home.values("src")))
        self.assertIn("presets/" + galaxy.BUNDLE, self.home.values("href"))
        self.assertEqual(self.home.values("id").count("fold"), 1)
        self.assertNotIn('class="aylbi-face"', self.homepage.split('id="chat-intro"')[1].split('id="answer"')[0])
        self.assertEqual(set(self.home.values("data-ml-world")), set(self.data["worlds"]))
        for document in (self.home, Markup((self.pages / "index.html").read_text("utf-8"))):
            self.assertEqual(len(document.values("data-ml-motion")), 1)
            self.assertEqual(Counter(document.values("data-ml-demo")), Counter(self.data["demos"].keys()))
            self.assertEqual([json.loads(s) for s in document.values("data-clip")], list(self.data["demos"].values()))
            for _, attrs in document.tags:
                if "data-material" in attrs:
                    self.assertEqual(json.loads(attrs["data-material"]), self.data["worlds"][attrs["data-ml-world"]])
                    self.assertEqual(attrs.get("aria-hidden"), "true")
            for key, entry in self.data["demos"].items():
                markup = galaxy.demo(key, self.data)
                self.assertIn(entry["description"], markup)
                self.assertEqual(markup.count('class="ml-face"'), 1)
                self.assertIn('class="ml-buttons" hidden', markup)
                self.assertIn('type="range"', markup)
                self.assertNotRegex(markup, r"<(?:iframe|audio|video|a|form)\b")
                self.assertNotRegex(markup, r'@[A-Z_]{2,}@')
                for _, attrs in Markup(markup).tags:
                    self.assertFalse(any(name.startswith("on") for name in attrs))

    def test_archive_contains_only_self_contained_assets(self):
        with zipfile.ZipFile(self.pages / galaxy.BUNDLE) as kit:
            self.assertIsNone(kit.testzip())
            names = set(kit.namelist())
            self.assertEqual(len(names), len(kit.namelist()))
            self.assertLess((self.pages / galaxy.BUNDLE).stat().st_size, 2 * 1024**2)
            expected = {"index.html", "README.md", "AGENTS.md", "CLAUDE.md", "registry.json", "chat-sky.svg",
                        "stars.svg", "gallery.css", "planet.js", "surface.worker.js", *galaxy.CSS, *galaxy.SCRIPTS,
                        "fragments/head.html", "fragments/sky.html"}
            for key in self.data["worlds"]:
                expected.update((key + ".webp", f"fragments/{key}.html"))
                self.assertEqual(kit.read(f"fragments/{key}.html").decode(), galaxy.world(key, self.data, ""))
            for key in self.data["demos"]:
                expected.add(f"fragments/{key}.html")
                self.assertEqual(kit.read(f"fragments/{key}.html").decode(), galaxy.demo(key, self.data))
            self.assertEqual(expected, names)
            for name in names:
                self.assertNotIn("..", PurePosixPath(name).parts)
                self.assertFalse(PurePosixPath(name).is_absolute())
                raw = kit.read(name)
                if not name.startswith("fragments/"):
                    self.assertEqual(raw, (self.pages / name).read_bytes())
                if name.endswith(".html"):
                    document = Markup(raw.decode())
                    for link in document.values("src") + document.values("href"):
                        if not link.startswith("#"):
                            self.assertIn(link, names, name)
                if name.endswith(".css"):
                    for asset in re.findall(r"url\(([^)]+)\)", raw.decode()):
                        self.assertIn(asset.strip("'\""), names)
                if name.endswith(".js"):
                    self.assertNotRegex(raw.decode(), r'\b(fetch|sendBeacon|XMLHttpRequest|getUserMedia|eval|localStorage|WebSocket)\b')
            self.assertEqual(kit.read("CLAUDE.md").strip(), b"@AGENTS.md")
            self.assertEqual(json.loads(kit.read("registry.json")), self.data)
            self.assertEqual(kit.read("chat-sky.svg").decode(), (ROOT / "shared/chat-sky.svg").read_text("utf-8"))

    def test_repeatable_package(self):
        with tempfile.TemporaryDirectory() as folder:
            out = Path(folder)
            galaxy.package(out)
            self.assertEqual((out / "presets" / galaxy.BUNDLE).read_bytes(), (self.pages / galaxy.BUNDLE).read_bytes())


if __name__ == "__main__":
    unittest.main()
