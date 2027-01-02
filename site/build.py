"""Produce a static GitHub Pages site, an Atom feed and GitHub release notes from one catalog."""
import datetime as dt
import html
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys
import xml.etree.ElementTree as ET
from html.parser import HTMLParser
from urllib.parse import urlparse

import atlas
import galaxy
import vision
from team import product_name, Team, PATH as TEAM_PATH, entries

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "site" / "dist"
ASSETS = OUT / "assets"
BASE = "https://fxfd24.github.io/Melotte/"
# An Atom ID is permanent. Keep existing items from reappearing as new after the move.
ORIGINAL = "https://fxfd24.github.io/Orbit/"
GIT = "https://github.com/fxfd24/Melotte"
SETUP = GIT + "/releases/latest/download/Atleyra-Setup.exe"
EXE = GIT + "/releases/latest/download/Atleyra.exe"
VERSION = (ROOT / "VERSION").read_text(encoding="utf-8").strip()
MONTHS = "января февраля марта апреля мая июня июля августа сентября октября ноября декабря".split()
escape = html.escape


def number(version):
    if not re.fullmatch(r"(?:0|[1-9][0-9]{0,4})(?:\.(?:0|[1-9][0-9]{0,4})){2}", version):
        raise ValueError(f"Bad version {version}")
    parts = tuple(map(int, version.split(".")))
    if max(parts) >= 65535:
        raise ValueError("Version out of range")
    return parts


def validate(item, sizes):
    for field, size in sizes.items():
        value = item[field]
        if (not isinstance(value, str) or not value.strip() or len(value) > size
                or any(ord(char) < 32 for char in value)):
            raise ValueError(f"Bad release field {field}")


def read_post(path):
    # A short archive entry can retire a removed feature without rewriting
    # a signed release record. GitHub retains the original release and tag.
    archive = ROOT / "site" / ("archive-" + path.stem + ".json")
    source = archive if archive.is_file() and path.stem != VERSION else path
    post = json.loads(source.read_text(encoding="utf-8-sig"))
    assert path.stem == post["version"]
    number(path.stem)
    dt.date.fromisoformat(post["date"])
    validate(post, {"title": 96, "summary": 340})
    assert 1 <= len(post["highlights"]) <= 10
    for part in post["highlights"]:
        validate(part, {"title": 75, "body": 520, "example": 300, "alt": 150, "media": 80})
        if not re.fullmatch(r"[a-z0-9._-]+\.(png|gif)", part["media"]):
            raise ValueError("Invalid media filename")
        image = ROOT / "docs" / part["media"]
        if not image.is_file() or image.stat().st_size > 8 * 1024**2:
            raise ValueError(f"Missing or oversized media {image.name}")
    assert len(post["fixes"]) <= 20
    for fix in post["fixes"]:
        validate({"fix": fix}, {"fix": 340})
    return post


def stamp(post):
    d = dt.date.fromisoformat(post["date"])
    return f'<time datetime="{d}">{d.day} {MONTHS[d.month-1]} {d.year}</time>'


def article(post):
    return "blog/" + post["version"] + "/"


def picture(part, base=""):
    asset = base + "assets/" + part["media"]
    alt = escape(part["alt"])
    still = (ASSETS / (part["media"] + ".png")).is_file()
    if still:
        return (f'<picture><source media="(prefers-reduced-motion: reduce)" srcset="{asset}.png">'
                f'<img src="{asset}" alt="{alt}" loading="lazy"></picture>')
    return f'<img src="{asset}" alt="{alt}" loading="lazy">'


def post_links(posts, base):
    return "".join(f'''<a class="post" href="{base}{article(post)}">
        <div class="post-image">{picture(post["highlights"][0], base)}</div>
        <div><div class="meta">{product_name(post["version"])} {post["version"]} <i></i> {stamp(post)}</div>
        <h3>{escape(post["title"])}</h3><p>{escape(post["summary"])}</p></div></a>''' for post in posts)


def download(label="Скачать для Windows"):
    return f'''<a class="download" href="{SETUP}"><svg width="20" height="20" viewBox="0 0 20 20" fill="currentColor" aria-hidden="true">
        <path d="M1 1h8.4v8.4H1zM10.6 1H19v8.4h-8.4zM1 10.6h8.4V19H1zM10.6 10.6H19V19h-8.4z"/></svg>{label}</a>'''


def write(url, title, description, main, page_class="", share_image=atlas.SHARE_IMAGE):
    base = "../" * url.count("/") or "./"
    target = (GIT + "/releases/latest/download/Atleyra-Linux-x86_64.tar.gz"
              if url == "linux/" else base + "?scene=download")
    name = OUT / url / "index.html"
    name.parent.mkdir(parents=True, exist_ok=True)
    brand = f'<a class="brand" href="{base}"><img width="42" height="42" src="{base}assets/melotte.svg" alt="">Мелотт</a>'
    editorial = url == vision.PATH
    journal_css = f'<link rel="stylesheet" href="{base}assets/vision.css">' if editorial or url == "blog/" else ""
    nav_link = '<a class="small-cta" href="../">← Блог</a>' if editorial else f'<a class="small-cta" href="{target}">Скачать</a>'
    content = f'''<!doctype html>
<html lang="ru"><head>
<meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>{escape(title)}</title>
<meta name="description" content="{escape(description)}">
<meta name="theme-color" content="#060a16">
<link rel="canonical" href="{BASE}{url}">
<meta property="og:type" content="{"article" if page_class=="story" else "website"}">
<meta property="og:url" content="{BASE}{url}">
<meta property="og:title" content="{escape(title)}"><meta property="og:description" content="{escape(description)}">
{atlas.share_card(BASE, "ubuntu-23.png" if url == "linux/" else share_image)}
<meta property="og:site_name" content="Melotte">
<link rel="icon" type="image/svg+xml" href="{base}assets/melotte.svg">
<link rel="alternate" type="application/atom+xml" title="Блог Мелотт" href="{base}feed.xml">
<link rel="stylesheet" href="{base}assets/site.css">
<link rel="stylesheet" href="{base}assets/team.css">
<link rel="stylesheet" href="{base}assets/brand.css">
{journal_css}
<script src="{base}assets/site.js" defer></script>
</head><body class="{page_class}">
<a href="#main" class="skip">Перейти к содержанию</a>
<header><nav class="wrap">{brand}
{nav_link}</nav></header>
<main id="main">{main}</main>
<footer class="wrap">{brand}<span>Windows и Ubuntu · x64</span><div class="links">
<a href="{base}?scene=desktop">Атлейра</a><a href="{base}?scene=actions">Айлби</a><a href="{base}linux/">Ubuntu</a><a href="{base}blog/">Обновления</a><a href="{base}{TEAM_PATH}">Разработчики</a><a href="{base}feed.xml">Atom</a><a href="{GIT}/blob/main/THIRD_PARTY.md">Лицензии</a><a href="{GIT}/issues">Помощь</a><a href="{GIT}">GitHub</a></div></footer>
</body></html>'''
    name.write_text(content, encoding="utf-8")


def homepage(posts):
    files = f"{GIT}/releases/latest/download/"
    links = {"git": GIT, "url": BASE, "version": VERSION, "setup": SETUP, "exe": EXE,
             "ubuntu": files + "Atleyra-Linux-x86_64.tar.gz", "small": files + "Atleyra-Linux-Lite-x86_64.tar.gz",
             "sums": files + "SHA256SUMS-Linux.txt", "windows_sums": files + "SHA256SUMS.txt",
             "blog": article(posts[0])}
    (OUT / "index.html").write_text(atlas.render(links), encoding="utf-8")


def ubuntu():
    template = (ROOT / "site" / "linux.html").read_text(encoding="utf-8")
    files = f"{GIT}/releases/latest/download/"
    page = (template.replace("@FULL@", files + "Atleyra-Linux-x86_64.tar.gz")
            .replace("@SMALL@", files + "Atleyra-Linux-Lite-x86_64.tar.gz")
            .replace("@SUMS@", files + "SHA256SUMS-Linux.txt")
            .replace("@GIT@", GIT).replace("@VERSION@", VERSION))
    write("linux/", "Атлейра для Ubuntu · Мелотт",
          "Скачать предварительную версию Atleyra для Ubuntu 24.04 x86_64. Чат с Айлби, виджеты и Lite.",
          page, "linux")


def developers(team):
    write(TEAM_PATH, "Кто делает Мелотт — команда и история изменений",
          "Разработчики Atleyra, их профили на GitHub и вклад в каждую версию. Версии для Windows и Ubuntu, планы для macOS.",
          team.landing(stamp), "blog crew")
    for login, person in team.people.items():
        write(f"{TEAM_PATH}{login}/", f'@{login} — {person["role"]} · Atleyra', person["bio"],
              team.profile(login, stamp), "blog crew")
    subprocess.run([sys.executable, "-X", "utf8", ROOT / "tools/guides.py", "--bundle",
                    OUT / TEAM_PATH / "melotte-guides.zip"], check=True)
    # Preserve bookmarks to the developer kit without maintaining a second edition.
    shutil.copyfile(OUT / TEAM_PATH / "melotte-guides.zip", OUT / TEAM_PATH / "orbit-guides.zip")


def blog(posts, team):
    title = "Блог Мелотт"
    evidence = vision.evidence()
    write(vision.PATH, vision.TITLE + " — Блог Мелотт", vision.INTRO, vision.article(evidence), "story")
    roadmap = (ROOT / "site" / "roadmap.html").read_text(encoding="utf-8")
    write("blog/smart-mode/", "Вечерние подсказки — в планах Atleyra",
          "Как Айлби сможет предлагать навыки для повторяющихся действий. Это идея для будущего релиза.", roadmap, "story")
    write("blog/", title + " — новости и планы команды", "Обновления приложений Мелотт, примеры и планы команды.",
          f'''<div class="wrap reading"><div class="eyebrow">Журнал обновлений</div><h1>Блог <em>Мелотт</em></h1>
          <p class="lead">Что мы уже выпустили и над чем работаем.</p>
          <div class="blog-paths">{team.teaser()}
          <a class="roadmap" href="smart-mode/"><span>В планах · Будущий релиз</span><strong>Что Айлби предложит в конце дня →</strong></a></div>
        {vision.teaser(evidence)}
        <div class="posts">{post_links(posts, "../")}</div></div>''', "blog")
    for idx, post in enumerate(posts):
        version = post["version"]
        authors = team.authors(version)
        multiple = len(authors) > 1
        story = f'''<article class="wrap reading">
        <div class="meta"><a href="../">Блог</a><i></i>{product_name(post["version"])} {post["version"]}<i></i>{stamp(post)}</div>
        <h1>{escape(post["title"])}</h1><p class="lead">{escape(post["summary"])}</p>
        <div class="article-makers"><a href="../developers/">Разработка</a>{team.signatures(authors, "../../")}</div>'''
        if product_name(version) == "Orbit":
            story += ('<p class="archive-note">Архив выпуска. Теперь островок называется Atleyra, а помощник — Айлби. '
                      '<a class="underline" href="../2.3.0/">Как перейти на новую версию</a></p>')
        related_links = {
            "themes-26.png": ('../../style/#v2-212000-11001-0123-0173-012-012', "Примерить «Сияние» в браузере"),
            "paint-26.png": ('../../style/#v3-102000-00000-0123-0123-012-012-01413327001937', "Открыть пример своего фона"),
            "phone-26.png": ('../2.7.0/#wifi-27', "С версии 2.7.0 телефон подключается только по Wi-Fi. Открыть инструкцию"),
        } if version == "2.6.0" else {}
        if version == "2.7.0":
            related_links["wifi-27.png"] = (f'{GIT}/blob/v2.7.0/phone/README.md', "Как подключить телефон и что проверить, если QR не открывается")
        for feature in post["highlights"]:
            link = ""
            if feature["media"] in related_links:
                destination, label = related_links[feature["media"]]
                link = f'<p><a class="underline" href="{destination}">{label} ↗</a></p>'
            story += f'''<section class="feature" id="{Path(feature["media"]).stem}"><div class="post-image"><a href="../../assets/{feature["media"]}" aria-label="Увеличить изображение">{picture(feature, "../../")}</a></div>
            <div><h2>{escape(feature["title"])}</h2><p>{escape(feature["body"])}</p>
            <blockquote>{escape(feature["example"])}</blockquote>{link}
            {team.section_credit(version, Path(feature["media"]).stem, multiple)}</div></section>'''
        if post["fixes"]:
            story += '<section class="fixes"><h2>Ещё в этом выпуске</h2><ul>' + "".join(
                f'<li id="change-{n}">{escape(text)}{team.section_credit(version, f"change-{n}", multiple)}</li>'
                for n, text in enumerate(post["fixes"], 1)) + "</ul></section>"
        story += f'''<div class="byline">{download("Скачать последнюю версию")}
            <a href="{EXE}">Без установки</a><a href="../../linux/">Ubuntu</a>
            <a href="{GIT}/releases/tag/v{post["version"]}">Файлы версии {post["version"]}</a></div></article>'''
        related = posts[idx+1:idx+2] or posts[:1]
        if related and related[0] != post:
            story += f'<aside class="wrap reading"><h2>Ещё из блога</h2>{post_links(related, "../../")}</aside>'
        cover = "hero-23.png" if number(version) < (2, 6, 0) else atlas.SHARE_IMAGE
        write(article(post), f'{post["title"]} — {product_name(version)} {version}', post["summary"], story, "story", cover)


def feed(posts, team):
    atom = ET.Element("feed", xmlns="http://www.w3.org/2005/Atom")
    ET.SubElement(atom, "title").text = "Блог Мелотт"
    ET.SubElement(atom, "id").text = ORIGINAL + "blog/"
    ET.SubElement(atom, "link", href=BASE + "feed.xml", rel="self")
    ET.SubElement(atom, "link", href=BASE + "blog/")
    ET.SubElement(ET.SubElement(atom, "author"), "name").text = "Melotte"
    ET.SubElement(atom, "updated").text = max(posts[0]["date"], vision.DATE) + "T00:00:00Z"
    research = ET.SubElement(atom, "entry")
    ET.SubElement(research, "title").text = vision.TITLE
    ET.SubElement(research, "id").text = BASE + vision.PATH
    ET.SubElement(research, "link", href=BASE + vision.PATH)
    ET.SubElement(research, "updated").text = vision.DATE + "T00:00:00Z"
    ET.SubElement(research, "summary").text = vision.INTRO
    author = ET.SubElement(research, "author")
    ET.SubElement(author, "name").text = "@fxfd24"
    ET.SubElement(author, "uri").text = BASE + TEAM_PATH + "fxfd24/"
    idea = ET.SubElement(atom, "entry")
    ET.SubElement(idea, "title").text = "В планах · Что Айлби предложит в конце дня"
    ET.SubElement(idea, "id").text = ORIGINAL + "blog/smart-mode/"
    ET.SubElement(idea, "link", href=BASE + "blog/smart-mode/")
    ET.SubElement(idea, "updated").text = "2026-12-24T00:00:00Z"
    ET.SubElement(idea, "summary").text = "Вечерние предложения пока в планах."
    for post in posts:
        entry = ET.SubElement(atom, "entry")
        ET.SubElement(entry, "title").text = product_name(post["version"]) + " " + post["version"] + ". " + post["title"]
        identity = ORIGINAL if product_name(post["version"]) == "Orbit" else BASE
        ET.SubElement(entry, "id").text = identity + article(post)
        ET.SubElement(entry, "link", href=BASE + article(post))
        ET.SubElement(entry, "updated").text = post["date"] + "T00:00:00Z"
        ET.SubElement(entry, "summary").text = post["summary"]
        for login in team.authors(post["version"]):
            contributor = ET.SubElement(entry, "contributor")
            ET.SubElement(contributor, "name").text = login
            ET.SubElement(contributor, "uri").text = BASE + TEAM_PATH + login + "/"
    ET.ElementTree(atom).write(OUT / "feed.xml", encoding="utf-8", xml_declaration=True)


def markdown(post):
    url = f'{GIT}/releases/download/v{post["version"]}'
    lite = f' · [Lite для слабых ПК]({url}/Atleyra-Lite.exe)' if (1, 2, 0) <= number(post["version"]) <= (2, 6, 0) else ''
    body = [f'## {post["title"]}', post["summary"],
            f'[Скачать для Windows x64]({url}/Atleyra-Setup.exe){lite} · [Без установки]({url}/Atleyra.exe) · [Подробности в блоге]({BASE}{article(post)})']
    body.append(f'[Ubuntu x86_64 · предварительная версия]({BASE}linux/) · [Обычная]({url}/Atleyra-Linux-x86_64.tar.gz) · [Lite]({url}/Atleyra-Linux-Lite-x86_64.tar.gz) · [SHA-256 для Linux]({url}/SHA256SUMS-Linux.txt)')
    body.append(f'Порт для Ubuntu подготовил [@JohnSili](https://github.com/JohnSili). [![Made with Slint]({BASE}assets/MadeWithSlint-logo-whitebg.png)](https://slint.dev/)')
    for part in post["highlights"]:
        src = f'https://raw.githubusercontent.com/fxfd24/Melotte/v{post["version"]}/docs/{part["media"]}'
        body.extend([f'### {part["title"]}', part["body"], '> ' + part["example"],
                     f'<img src="{src}" alt="{escape(part["alt"])}" width="650">'])
    if post["fixes"]:
        body.append("### Ещё в этом выпуске\n\n" + "\n".join("- " + s for s in post["fixes"]))
    body.append(f'[Контрольные суммы]({url}/SHA256SUMS.txt) · [Сообщить о проблеме]({GIT}/issues)')
    target = ROOT / "build" / "notes.md"
    target.parent.mkdir(exist_ok=True)
    target.write_text("\n\n".join(body) + "\n", encoding="utf-8")


class CheckLinks(HTMLParser):
    def __init__(self, path):
        super().__init__()
        self.path = path

    def handle_starttag(self, tag, attrs):
        for key, value in attrs:
            if key not in ("href", "src", "srcset"):
                continue
            url = urlparse(value)
            if url.scheme:
                assert url.scheme == "https"
                continue
            if not url.path:
                continue
            item = (self.path.parent / url.path).resolve()
            assert OUT.resolve() in item.parents or item == OUT.resolve(), value
            if item.is_dir():
                item = item / "index.html"
            assert item.is_file(), (self.path, value)


def build():
    posts = sorted((read_post(p) for p in (ROOT / "releases").glob("*.json")), key=lambda p: number(p["version"]), reverse=True)
    if not posts or posts[0]["version"] != VERSION:
        raise ValueError("VERSION must match the newest release article")
    OUT.mkdir(exist_ok=True)
    ASSETS.mkdir(exist_ok=True)
    team = Team(entries(), posts)
    published_assets = {"hero-23.png", "aylbi-gaze-23.png", "aylbi-badge-23.png"}
    for post in posts:
        for part in post["highlights"]:
            published_assets.update([part["media"], part["media"] + ".png"])
    published_assets.add("ubuntu-23.png")
    for folder in (ROOT / "site" / "static", ROOT / "docs"):
        for path in folder.iterdir():
            if folder.name == "static" and path.suffix not in {".js", ".css", ".svg"} and path.name not in {"MadeWithSlint-logo-whitebg.png", "melotte.webp"}:
                continue
            if folder.name == "docs" and path.name not in published_assets:
                continue
            if path.suffix in {".png", ".gif", ".webp", ".svg", ".js", ".css"}:
                shutil.copyfile(path, ASSETS / path.name)
    shutil.copyfile(ROOT / "docs" / atlas.SHARE_IMAGE, ASSETS / atlas.SHARE_IMAGE)
    for sky_id in range(15):
        artwork = ROOT / "themes" / f"sky-{sky_id}.jpg"
        shutil.copyfile(artwork, ASSETS / artwork.name)
    shutil.copyfile(ROOT / "themes/mark.js", ASSETS / "mark.js")
    shutil.copyfile(ROOT / "site/presets/atlas/looks.js", ASSETS / "looks.js")
    galaxy.package(OUT)
    homepage(posts)
    (OUT / "style").mkdir(exist_ok=True)
    shutil.copyfile(ROOT / "site" / "style.html", OUT / "style" / "index.html")
    ubuntu()
    blog(posts, team)
    developers(team)
    feed(posts, team)
    markdown(posts[0])
    (OUT / ".nojekyll").write_text("", encoding="ascii")
    for path in OUT.rglob("*.html"):
        rendered = path.read_text(encoding="utf-8")
        if re.search(r"@[A-Z_]{2,}@", rendered):
            raise ValueError(f"Unresolved template placeholder in {path}")
        CheckLinks(path).feed(rendered)
    ET.parse(OUT / "feed.xml")
    print(f"Atleyra {VERSION} · {len(posts)} articles · links OK")


if __name__ == "__main__":
    build()
