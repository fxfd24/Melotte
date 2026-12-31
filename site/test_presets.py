"""Offline contract of the live examples, fallbacks and the downloadable preset kit."""
from collections import Counter
from copy import deepcopy
from html.parser import HTMLParser
import json
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess
import tempfile
import unittest
from unittest.mock import patch
import zipfile

from build import BASE, OUT, ROOT, VERSION
import atlas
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
        cls.preview = (cls.pages / "atlas.html").read_text("utf-8")
        cls.gallery = Markup((cls.pages / "index.html").read_text("utf-8"))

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

    def test_atlas_registration(self):
        for changes in ({"version": 9}, {"routines": ["gaming"]}, {"mark": []},
                        {"intro": {}}, {"routes": {"other": []}}, {"palette": {"ink": "black"}}):
            data = deepcopy(self.data)
            data["atlas"].update(changes)
            with self.subTest(changes=changes), self.assertRaises(ValueError):
                galaxy.registry(json.dumps(data))
        for value in (None, {}, {"scene": "routines", "title": "Test", "state": "demo"}):
            data = deepcopy(self.data)
            data["atlas"]["routes"]["aylbi"][-1] = value
            with self.assertRaises(ValueError):
                galaxy.registry(json.dumps(data))
        self.assertEqual({key: len(rows) for key, rows in self.data["atlas"]["routes"].items()},
                         {"atleyra": 6, "aylbi": 5})

    def test_shared_links_use_current_cover_without_rewriting_archive(self):
        for route, cover in [("", atlas.SHARE_IMAGE), ("blog/", atlas.SHARE_IMAGE),
                             ("blog/developers/", atlas.SHARE_IMAGE), (f"blog/{VERSION}/", atlas.SHARE_IMAGE),
                             ("linux/", "ubuntu-23.png"), ("blog/2.5.0/", "hero-23.png")]:
            with self.subTest(route=route):
                doc = Markup((OUT / route / "index.html").read_text("utf-8"))
                cards = [a.get("content") for el, a in doc.tags if el == "meta" and a.get("property") == "og:image"]
                self.assertEqual(cards, [f"{BASE}assets/{cover}"])
                self.assertEqual((OUT / "assets" / cover).read_bytes(), (ROOT / "docs" / cover).read_bytes())
                if cover == atlas.SHARE_IMAGE:
                    self.assertNotEqual(cover, "hero-23.png")
                    self.assertIn("og:image:alt", doc.values("property"))
                    self.assertIn("summary_large_image", doc.values("content"))
        self.assertNotIn("og:image", self.preview)

    def test_single_site_and_header(self):
        self.assertFalse((OUT / "guide/index.html").exists())
        self.assertFalse((OUT / "assets/home.css").exists())
        for path in OUT.rglob("*.html"):
            self.assertNotIn("guide/", path.read_text("utf-8"), str(path))
        self.assertIn("presets/" + galaxy.BUNDLE, self.home.values("href"))
        for markup in (self.homepage, self.preview):
            self.assertNotRegex(markup, r'@[A-Z_]{2,}@')
            header = Markup(markup.split("<header", 1)[1].split("</header", 1)[0].strip().lstrip(">"))
            self.assertEqual([a.get("class") for el, a in header.tags if el == "button"],
                             ["logo", "names", "lang"])
            self.assertFalse(any(el in {"nav", "a"} for el, a in header.tags))
            doc = Markup(markup)
            for key in ("gate", "route"):
                self.assertEqual([a.get("data-way") for tag, a in doc.tags
                                  if tag == "button" and key in a.get("class", "").split()], ["0", "1"])
            self.assertEqual(doc.values("class").count("windows"), 1)
            self.assertEqual(doc.values("class").count("in-progress"), 2)
            self.assertNotIn("Остановить движение", markup)
            self.assertNotIn("Нажми на островок", markup)
            self.assertNotIn(".gif", "".join(doc.values("src")))
            self.assertFalse(any(tag in {"iframe", "audio", "video"} for tag, _ in doc.tags))

    def test_same_constellation_from_first_frame_to_header(self):
        badge = (self.pages / "melotte.svg").read_text("utf-8")
        self.assertEqual(badge, (OUT / "assets/melotte.svg").read_text("utf-8"))
        for markup in (self.homepage, self.preview):
            intro = markup.split('class="first-light"', 1)[1].split('</div>', 1)[0]
            self.assertIn('<canvas class="stellar"', intro)
            self.assertNotIn('<img', intro)
            self.assertNotRegex(intro, r'>\s*[^<\s]')
            mark = markup.split('id="mark"', 1)[1].split('</symbol>', 1)[0]
            for svg in (mark, badge):
                points = [[int(a[key]) for key in ("cx", "cy", "r")] for el, a in Markup(svg).tags if el == "circle"]
                self.assertEqual(points, self.data["atlas"]["mark"])
                self.assertIn("M4 35 10 11 22 26 34 8 41 35", svg)

    def test_next_stop_and_both_builds(self):
        entries = [a for name, a in self.home.tags if name == "a" and a.get("class") == "see-future"]
        self.assertEqual([a["href"] for a in entries], ["blog/"])
        self.assertNotIn("data-future", self.homepage)
        self.assertIn("data-future", self.preview)
        blog = Markup((OUT / "blog/index.html").read_text("utf-8"))
        self.assertIn("developers/", blog.values("href"))
        self.assertIn("smart-mode/", blog.values("href"))
        self.assertEqual(blog.values("class").count("blog-paths"), 1)
        self.assertEqual(blog.values("class").count("crew-teaser"), 1)
        team = (OUT / "blog/developers/index.html").read_text("utf-8")
        self.assertNotIn("Делаем Atleyra для Windows и Ubuntu", team)
        back = [a["href"] for el, a in Markup(team).tags if el == "a" and a.get("class") == "return-link"]
        self.assertEqual(back, ["../"])
        self.assertNotIn("Atleyra-Lite.exe", self.homepage)
        for lang in ("ru", "en"):
            chunk = self.homepage.split(f'<template id="get-{lang}">')[1].split("</template>")[0]
            links = Markup(chunk).values("href")
            self.assertIn("linux/", links)
            self.assertIn("install-help", chunk)
            for suffix in ("Atleyra-Setup.exe", "Atleyra.exe", "SHA256SUMS.txt",
                           "Atleyra-Linux-x86_64.tar.gz", "Atleyra-Linux-Lite-x86_64.tar.gz", "SHA256SUMS-Linux.txt"):
                self.assertIn("https://github.com/fxfd24/Melotte/releases/latest/download/" + suffix, links)

    def test_galaxy_textures(self):
        images = set()
        with zipfile.ZipFile(self.pages / "melotte-presets.zip") as kit:
            for route in atlas.CHAPTERS:
                name = f"{route}-galaxy.webp"
                image = (atlas.SOURCE / name).read_bytes()
                self.assertEqual((self.pages / name).read_bytes(), image)
                self.assertEqual(kit.read(name), image)
                images.add(image)
        self.assertEqual(len(images), len(atlas.CHAPTERS))
        with tempfile.TemporaryDirectory() as folder, patch.object(atlas, "SOURCE", Path(folder)):
            with self.assertRaisesRegex(ValueError, "Missing galaxy texture"):
                atlas.package(self.data["atlas"])
            (Path(folder) / "atleyra-galaxy.webp").write_bytes(b"invalid")
            with self.assertRaisesRegex(ValueError, "Unexpected galaxy texture"):
                atlas.package(self.data["atlas"])

    @unittest.skipUnless(shutil.which("node"), "requires Node for JS syntax checks")
    def test_atlas_scripts(self):
        for script in [self.pages / "atlas.js", *sorted(atlas.SOURCE.glob("*.js"))]:
            subprocess.run(["node", "--check", str(script)], check=True)

    @unittest.skipUnless(shutil.which("node"), "requires Node to exercise the tunnel")
    def test_tunnel_cycle_boundaries(self):
        subprocess.run(["node", str(Path(__file__).with_name("test_flight.cjs"))], check=True)

    def test_release_scene_matches_downloads(self):
        for html in (self.homepage, self.preview):
            self.assertIn(f"<b>{VERSION}</b>", html)
            self.assertNotIn("@VERSION@", html)
        script = (self.pages / "atlas.js").read_text(encoding="utf-8")
        for value in (f"blog/{VERSION}/", f"Атлейра {VERSION}", f"Atleyra {VERSION}"):
            self.assertIn(value, script)
        self.assertNotIn("@VERSION@", script)

    def test_gallery_matches_original_scenarios(self):
        self.assertIn("atlas.html", self.gallery.values("href"))
        self.assertEqual(set(self.gallery.values("data-ml-world")), set(self.data["worlds"]))
        document = self.gallery
        with self.subTest(page="gallery"):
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
                        "fragments/head.html", "fragments/sky.html", "melotte.svg", "atlas.html",
                        "atlas.css", "atlas.js", "aylbi.png", "alpine.png",
                        "atleyra-galaxy.webp", "aylbi-galaxy.webp", "optics.png",
                        "moons.webp", "drift.webp", "theme-strip.webp"}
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
