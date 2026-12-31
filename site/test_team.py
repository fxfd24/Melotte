"""Offline checks for attribution, public links and the developer kit. Run after build.py."""
from copy import deepcopy
from html.parser import HTMLParser
import os
from pathlib import Path
import subprocess
import unittest
from urllib.parse import unquote, urlsplit
import zipfile
import xml.etree.ElementTree as ET

from build import OUT, ROOT, VERSION, number, read_post, stamp
from team import Team, PATH, entries, unique_keys

POSTS = sorted((read_post(p) for p in (ROOT / "releases").glob("*.json")),
               key=lambda p: number(p["version"]), reverse=True)


class Document(HTMLParser):
    def __init__(self, path):
        super().__init__()
        self.ids = set()
        self.links = []
        self.feed(path.read_text(encoding="utf-8"))

    def handle_starttag(self, tag, attrs):
        attrib = dict(attrs)
        if "id" in attrib:
            if attrib["id"] in self.ids:
                raise ValueError(f"Duplicate id {attrib['id']}")
            self.ids.add(attrib["id"])
        if tag == "a":
            self.links.append(attrib["href"])


class AuthorTest(unittest.TestCase):
    def setUp(self):
        self.data = entries()
        self.post = POSTS[0]
        self.first = self.data["releases"][self.post["version"]][0]

    def test_phone_instructions_point_to_the_wifi_release(self):
        previous = Document(OUT / "blog/2.6.0/index.html")
        wifi = Document(OUT / "blog/2.7.0/index.html")
        self.assertIn("../2.7.0/#wifi-27", previous.links)
        self.assertIn("wifi-27", wifi.ids)
        self.assertIn("https://github.com/fxfd24/Melotte/blob/v2.7.0/phone/README.md", wifi.links)

    def test_rename_keeps_feed_identity_and_active_downloads(self):
        old = "https://fxfd24.github.io/Orbit/"
        new = "https://fxfd24.github.io/Melotte/"
        atom = "{http://www.w3.org/2005/Atom}"
        feed = ET.parse(OUT / "feed.xml")
        self.assertEqual(feed.findtext(atom + "id"), old + "blog/")
        seen = set()
        for entry in feed.findall(atom + "entry"):
            href = entry.find(atom + "link").get("href")
            self.assertTrue(href.startswith(new))
            uid = entry.findtext(atom + "id")
            self.assertNotIn(uid, seen)
            seen.add(uid)
        for version in ("1.0.0", "2.2.1", "smart-mode"):
            self.assertIn(f"{old}blog/{version}/", seen)
        self.assertIn(f"{new}blog/2.3.0/", seen)
        self.assertIn(f"{new}blog/{VERSION}/", seen)
        for path in OUT.rglob("index.html"):
            for url in Document(path).links:
                if "/releases/latest/download/" in url:
                    self.assertTrue(url.startswith("https://github.com/fxfd24/Melotte/"), (path, url))
                    self.assertIn(url.rsplit("/", 1)[1], {"Atleyra.exe", "Atleyra-Setup.exe", "SHA256SUMS.txt",
                        "Atleyra-Linux-x86_64.tar.gz", "Atleyra-Linux-Lite-x86_64.tar.gz", "SHA256SUMS-Linux.txt"})
        self.assertEqual((OUT / PATH / "melotte-guides.zip").read_bytes(),
                         (OUT / PATH / "orbit-guides.zip").read_bytes())

    def test_ubuntu_downloads_and_credit(self):
        path = OUT / "linux" / "index.html"
        page = path.read_text(encoding="utf-8")
        links = Document(path).links
        self.assertIn("ubuntu-23.png", page)
        self.assertIn("MadeWithSlint-logo-whitebg.png", page)
        self.assertIn("../blog/developers/JohnSili/", links)
        self.assertFalse(any(link.lower().endswith(".exe") for link in links))
        release = "https://github.com/fxfd24/Melotte/releases/latest/download/"
        for suffix in ("", "-Lite"):
            self.assertIn(f"{release}Atleyra-Linux{suffix}-x86_64.tar.gz", links)
        self.assertIn(f"{release}SHA256SUMS-Linux.txt", links)
        john = (OUT / PATH / "JohnSili" / "index.html").read_text(encoding="utf-8")
        self.assertIn("ubuntu-23.png", john)
        for sha in ("f0039fa9ce4a4363b071f0cd7fe689459642ba08", "9f174abeba55f9d70bfba7a93daee0582e1cca7b"):
            self.assertIn("/commit/" + sha, john)

    def test_exact_coverage(self):
        team = Team(self.data, POSTS)
        self.assertEqual(len(team.credits), sum(len(p["highlights"]) + len(p["fixes"]) for p in POSTS))
        for post in POSTS:
            self.assertTrue(team.authors(post["version"]))

    def test_rejects_bad_links_duplicates_and_missing_credit(self):
        with self.assertRaises(ValueError):
            unique_keys([("a", 1), ("a", 2)])
        for name, value in [("by", []), ("by", ["not-a-team-member"]),
                            ("by", self.first["by"] * 2), ("kind", "upcoming"),
                            ("text", " "), ("parts", self.first["parts"] * 2),
                            ("parts", ["unpublished"]), ("parts", []),
                            ("commit", "../../"), ("pr", -2)]:
            data = deepcopy(self.data)
            data["releases"][self.post["version"]][0][name] = value
            with self.subTest(name=name), self.assertRaises(ValueError):
                Team(data, POSTS)
        for key, value in [("login", "../user"), ("login", "con"), ("id", True), ("id", -1),
                           ("login", "person/profile"), ("login", "a" * 40)]:
            data = deepcopy(self.data)
            data["people"][0][key] = value
            with self.subTest(key=key), self.assertRaises(ValueError):
                Team(data, POSTS)
        self.data["releases"][self.post["version"]].pop()
        with self.assertRaises(ValueError):
            Team(self.data, POSTS)

    def test_future_author_and_coauthors(self):
        person = {"login": "ExampleAuthor", "role": "Example", "bio": "<example>", "id": 90234567534}
        self.data["people"].append(person)
        team = Team(self.data, POSTS)
        self.assertEqual(list(team.history(person["login"])), [])
        page = team.profile(person["login"], stamp)
        self.assertIn("Планы разработки", page)
        self.assertIn("&lt;example&gt;", page)
        self.assertNotIn("data-release", page)
        self.first["by"].append(person["login"])
        self.first.pop("commit", None)
        self.first["pr"] = 15
        team = Team(self.data, POSTS)
        self.assertEqual(len(list(team.history(person["login"]))), 1)
        self.assertEqual(team.authors(self.post["version"], self.first["parts"][0]), self.first["by"])
        profile = team.profile(person["login"], stamp)
        self.assertIn("/pull/15", profile)
        self.assertEqual(profile.count("<li data-kind="), 1)
        self.assertIn(self.first["by"][0], profile)
        self.assertNotIn("Планы разработки", profile)
        self.data["people"].append(dict(person, login="exampleauthor", id=90234567535))
        with self.assertRaises(ValueError):
            Team(self.data, POSTS)

    def test_public_profiles_and_article_credits(self):
        team = Team(self.data, POSTS)
        front = Document(OUT / PATH / "index.html")
        for login in team.people:
            profile = OUT / PATH / login / "index.html"
            self.assertIn(f"{login}/", front.links)
            self.assertIn(f"https://github.com/{login}", Document(profile).links)
            self.assertEqual(profile.read_text(encoding="utf-8").count("data-release>"), len(list(team.history(login))))
        for post in POSTS:
            version = post["version"]
            article = Document(OUT / "blog" / version / "index.html")
            for login in team.people:
                self.assertEqual(f"../../{PATH}{login}/" in article.links, login in team.authors(version))

    def test_internal_fragments(self):
        pages = {p.resolve(): Document(p) for p in OUT.rglob("*.html")}
        # In the editor these two release links are serialized looks,
        # not element IDs. Also exercise both in tools/test-style.mjs.
        looks = {
            "v2-212000-11001-0123-0173-012-012",
            "v3-102000-00000-0123-0123-012-012-01413327001937",
        }
        seen_looks = set()
        for path, doc in pages.items():
            for href in doc.links:
                target = urlsplit(href)
                if target.scheme or not target.fragment:
                    continue
                page = (path.parent / unquote(target.path)).resolve() if target.path else path
                if page.is_dir():
                    page /= "index.html"
                self.assertIn(page, pages, (path, href))
                if page == (OUT / "style/index.html").resolve() and target.fragment in looks:
                    self.assertEqual(path, (OUT / "blog/2.6.0/index.html").resolve())
                    self.assertFalse(target.query)
                    seen_looks.add(target.fragment)
                    continue
                self.assertIn(unquote(target.fragment), pages[page].ids, (path, href))
        self.assertEqual(seen_looks, looks)

    def test_offline_handoff(self):
        with zipfile.ZipFile(OUT / PATH / "melotte-guides.zip") as kit:
            self.assertIsNone(kit.testzip())
            names = kit.namelist()
            self.assertEqual(names[0], "CONCEPT.md")
            self.assertEqual(len(names), len(set(names)))
            for required in ("AGENTS.md", "CLAUDE.md", "SECURITY.md", "DESIGN.md",
                             "PRODUCT.md", "CONTRIBUTING.md", "shared/scenarios.json",
                             "BRAND.md", ".agents/skills/melotte-design/SKILL.md",
                             ".agents/skills/melotte-design/agents/openai.yaml",
                             "linux/README.md", "linux/AGENTS.md", "linux/CLAUDE.md", "linux/PARITY.md",
                             "linux/docs/PR.md", "linux/docs/adr/0001-rust.md", "macos/README.md",
                             "MANUAL_REVIEW.md", "shared/CONTRACTS.md", "site/AGENTS.md", "site/CLAUDE.md",
                             "site/presets/AGENTS.md", "site/presets/registry.json"):
                self.assertIn(required, names)
            for name in names:
                self.assertFalse(Path(name).is_absolute())
                self.assertNotIn("..", Path(name).parts)
                if name.endswith(".yaml"):
                    self.assertEqual(name, ".agents/skills/melotte-design/agents/openai.yaml")
                else:
                    self.assertIn(Path(name).suffix, {".md", ".png", ".gif", ".json"})
                payload = (ROOT / name).read_bytes()
                if name.endswith((".md", ".json", ".yaml")):
                    payload = payload.replace(b"\r\n", b"\n")
                self.assertEqual(kit.read(name), payload, name)

    @unittest.skipUnless(os.environ.get("ORBIT_VERIFY_HISTORY") == "1", "requires full Git checkout with tags")
    def test_source_links_belong_to_release(self):
        def git(*args):
            return subprocess.run(["git", *args], cwd=ROOT, capture_output=True).returncode
        for version, changes in self.data["releases"].items():
            ref = f"refs/tags/v{version}^{{commit}}"
            if version == VERSION and git("rev-parse", "--verify", ref):
                ref = "HEAD"  # CI before the next release tag exists
            for change in changes:
                if "commit" in change:
                    self.assertEqual(git("merge-base", "--is-ancestor", change["commit"], ref), 0,
                                     (version, change["commit"]))


if __name__ == "__main__":
    unittest.main()
