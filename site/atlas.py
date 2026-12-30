"""Build the same two journeys for GitHub Pages and the offline preset library."""
import json
from pathlib import Path
import re

SITE = Path(__file__).resolve().parent
PROJECT = SITE.parent
SOURCE = SITE / "presets" / "atlas"
STYLE = ("map", "examples", "names", "routines", "widgets", "layout", "wide")
SCRIPT = ("sky", "journey", "looks", "island", "assistant", "routines", "constellation", "language")
CHAPTERS = {
    "atleyra": ("desktop", "player", "appearance", "tools", "compact", "release"),
    "aylbi": ("actions", "voice", "models", "offline", "routines"),
}
ILLUSTRATIONS = {"aylbi.png": PROJECT / "docs/aylbi-badge-23.png", "alpine.png": SITE / "static/alpine.png",
                 "optics.png": PROJECT / "shared/optics.png"}
TEXTURES = ("atleyra-galaxy.webp", "aylbi-galaxy.webp", "moons.webp", "drift.webp", "theme-strip.webp")
SHARE_IMAGE = "hero-26.jpg"


def share_card(base, image=SHARE_IMAGE):
    preview = f'<meta property="og:image" content="{base}assets/{image}">'
    if image != SHARE_IMAGE:
        return preview
    return preview + '''
<meta property="og:image:type" content="image/jpeg">
<meta property="og:image:width" content="1920">
<meta property="og:image:height" content="954">
<meta property="og:image:alt" content="Атлейра для Windows. Чат с Айлби на фоне северного сияния.">
<meta name="twitter:card" content="summary_large_image">'''


def validate(atlas):
    if not isinstance(atlas, dict) or set(atlas) != {"version", "routes", "intro", "routines", "palette", "mark"}:
        raise ValueError("Invalid map metadata")
    if atlas["version"] != 1 or atlas["mark"] != [[4, 35, 4], [10, 11, 5], [22, 26, 4], [34, 8, 5],
                                                   [41, 35, 4], [20, 40, 2], [21, 7, 2]]:
        raise ValueError("Unrecognised Melotte mark")
    intro = atlas["intro"]
    if intro != {"directions": 8, "durationMs": 2780, "title": "Семь звёзд Мелотт"}:
        raise ValueError("Check opening timing and direction bag")
    colors = atlas["palette"]
    if (not isinstance(colors, dict) or set(colors) != {"ink", "paper", "night", "ice", "violet", "focus"}
            or any(not isinstance(color, str) or not re.fullmatch(r"#[a-fA-F0-9]{6}", color) for color in colors.values())):
        raise ValueError("Invalid palette")
    if not isinstance(atlas["routes"], dict) or set(atlas["routes"]) != set(CHAPTERS):
        raise ValueError("The home map needs exactly two routes")
    for route, keys in CHAPTERS.items():
        chapters = atlas["routes"][route]
        if (not isinstance(chapters, list) or len(chapters) != len(keys)
                or any(not isinstance(x, dict) for x in chapters)
                or [x.get("scene") for x in chapters] != list(keys)):
            raise ValueError("Unknown or reordered chapter")
        for chapter in chapters:
            if (set(chapter) != {"title", "scene", "state"} or not isinstance(chapter["title"], str)
                    or not chapter["title"].strip()
                    or chapter["state"] != ("planned" if chapter["scene"] == "routines" else "demo")):
                raise ValueError("Check chapter title and availability")
    if atlas["routines"] != ["coding", "gaming"]:
        raise ValueError("Both routines share the same chapter")


def read(path):
    if path.is_symlink() or not path.is_file():
        raise ValueError("Missing or linked preset file " + path.name)
    return path.read_text(encoding="utf-8-sig")


def symbol(name):
    return f'<svg aria-hidden="true"><use href="#{name}"/></svg>'


def menu(lang, links):
    def tr(ru, en):
        return ru if lang == "ru" else en

    if not links:
        return '<p>' + tr("Это автономный пример. Для загрузки открой сайт Мелотт.",
                         "This preview works offline. Visit the Melotte website for downloads.") + '</p>'
    version = links["version"]

    def link(key, label, style=""):
        return f'<a class="{style}" href="{links[key]}">{symbol("dwn")}{label}</a>'

    full = tr("Установить для Windows", "Windows installer")
    portable = tr("Без установки", "Portable")
    lite = tr("Lite для слабых ПК", "Lite for older PCs")
    latest = tr("Что нового", "Release notes")
    preview = tr("Предварительная", "Preview")
    start = tr("Открыть инструкцию", "Install guide")
    note = tr("Для чата с Qwen выбери обычную версию. В Lite доступны встроенные команды.",
              "Choose the standard edition to chat with Qwen. Lite includes built-in commands.")
    help_text = tr("Как установить на Windows", "Install on Windows")
    install = tr("Открой Atleyra-Setup.exe и нажми «Установить Atleyra». После запуска "
                 "нажми на Айлби или используй Ctrl + Alt + O. Для переносной версии запусти "
                 "Atleyra.exe. Закрой предыдущую копию приложения перед запуском другой версии.",
                 "Open Atleyra-Setup.exe and select Install Atleyra. Click Aylbi or press Ctrl + Alt + O. "
                 "For the portable version, run Atleyra.exe. Close the other copy before switching versions.")
    return f'''<div class="version-menu">
      <section class="builds">
        <h3>{symbol("win")} Windows 10 / 11 <small>x64 · {version}</small></h3>
        <div class="downloads">{link("setup", full, "main-get")}{link("exe", portable)}{link("lite", lite)}</div>
      </section>
      <section class="builds">
        <h3>{symbol("linux")} Ubuntu 24.04 <small>x86_64</small><em>{preview}</em></h3>
        <div class="downloads">{link("ubuntu", "Atleyra · tar.gz")}{link("small", "Lite · tar.gz")}</div>
        <div class="build-help"><a href="linux/">{start} {symbol("arrow")}</a>
        <a href="{links['sums']}">SHA-256</a></div>
      </section>
      <p class="download-info">{note}</p>
      <details class="install-help"><summary>{help_text}</summary><p>{install}</p></details>
      <div class="build-help">
        <a href="{links['blog']}">{latest}</a><a href="{links['windows_sums']}">SHA-256 · Windows</a></div>
    </div>'''


def elements(links):
    """Navigation in the ZIP must also work from disk with no network."""
    if not links:
        return {
            "HEAD": '<title>Мелотт · Карта экосистемы</title><link rel="icon" href="melotte.svg">',
            "PORTS": "", "ROADMAP": "",
            "NEXTSTOP": f'<button class="see-future" data-future>Будущие станции {symbol("dwn")}</button>',
            "BOTTOMLINKS": '<nav class="site-links"><a href="index.html">К библиотеке</a></nav>',
            "BASIC": f'<section class="still">{symbol("mark")}<h2>Мелотт</h2><p>Экосистема приложений</p>'
                     '<img src="pleiades.webp" alt=""><a href="index.html">К библиотеке</a></section>',
        }
    base = links["url"]
    git = links["git"]
    title = "Мелотт — Атлейра и Айлби для Windows и Ubuntu"
    summary = ("Динамический островок для компьютера и личный ИИ-помощник. "
               "Посмотри, как это работает, и выбери версию для своего ПК.")
    return {
        "HEAD": f'''<title>{title}</title>
        <meta name="description" content="{summary}">
        <meta name="theme-color" content="#f6faff">
        <link rel="canonical" href="{base}">
        <link rel="icon" type="image/svg+xml" href="assets/melotte.svg">
        <link rel="alternate" type="application/atom+xml" title="Блог Мелотт" href="feed.xml">
        <meta property="og:type" content="website"><meta property="og:url" content="{base}">
        <meta property="og:title" content="{title}"><meta property="og:description" content="{summary}">
        {share_card(base)}
        <meta property="og:site_name" content="Melotte">''',
        "BASIC": f'''<button class="skip-flight" data-sheet="download">Скачать Атлейру</button>
        <section class="still">
          {symbol("mark")}<h2>Мелотт</h2>
          <p>Атлейра — динамический островок для Windows и Ubuntu. Внутри живёт Айлби, твой личный ИИ-помощник.</p>
          <img width="580" src="presets/pleiades.webp" alt="">
          <a class="lead-link" href="{links['setup']}">Скачать для Windows</a>
          <nav><a href="{links['exe']}">Без установки</a><a href="{links['lite']}">Windows Lite</a>
          <a href="linux/">Ubuntu</a>
          <a href="blog/">Блог</a><a href="blog/developers/">Команда</a></nav>
        </section>''',
        "NEXTSTOP": f'<a class="see-future" href="blog/">Будущие станции {symbol("arrow")}</a>',
        "ROADMAP": '<a href="blog/smart-mode/">Читать про идею ↗</a>',
        "PORTS": f'''<nav class="ports" aria-label="Узнать больше">
           <a href="blog/"><span>Блог {symbol("arrow")}</span><small>Новости и релизы</small></a>
           <a href="blog/developers/"><span>Команда {symbol("arrow")}</span><small>Разработчики</small></a>
         </nav>''',
        "BOTTOMLINKS": f'''<nav class="site-links" aria-label="Быстрые ссылки">
          <a href="?scene=desktop">Атлейра</a><a href="?scene=actions">Айлби</a><a href="linux/">Ubuntu</a>
          <a href="presets/">Библиотека</a><a href="presets/melotte-presets.zip" download>Скачать пресеты</a>
          <a href="blog/developers/melotte-guides.zip" download>Руководства</a>
          <a href="{git}">GitHub {symbol("arrow")}</a></nav>''',
    }


def release_version():
    version = read(PROJECT / "VERSION").strip()
    if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", version):
        raise ValueError("Invalid version for the release scene")
    return version


def render(links=None):
    template = read(SOURCE / "atlas.html").replace("@VERSION@", release_version())
    parts = elements(links)
    parts["THEME"] = '<a href="style/" class="try-look"></a>' if links else '<strong class="try-look"></strong>'
    parts["INSTALL"] = "".join(
        f'<template id="get-{lang}">{menu(lang, links)}</template>' for lang in ("ru", "en")
    )
    for key, value in parts.items():
        template = template.replace(f"<!--@{key}@-->", value)
    return template.replace("@BASE@", "presets/" if links else "").replace("@EDITION@", "site" if links else "kit")


def package(data):
    validate(data)
    compiled = {"melotte.svg": read(SITE / "static/melotte.svg").encode()}
    for name, path in ILLUSTRATIONS.items():
        if path.is_symlink() or not path.is_file():
            raise ValueError("Missing artwork " + name)
        image = path.read_bytes()
        if not image.startswith(b"\x89PNG\r\n\x1a\n") or len(image) > 400 * 1024:
            raise ValueError("Unexpected artwork " + name)
        compiled[name] = image
    for name in TEXTURES:
        path = SOURCE / name
        if path.is_symlink() or not path.is_file():
            raise ValueError("Missing galaxy texture " + name)
        image = path.read_bytes()
        if image[:4] != b"RIFF" or image[8:12] != b"WEBP" or len(image) > 256 * 1024:
            raise ValueError("Unexpected galaxy texture " + name)
        compiled[name] = image
    count = len(json.loads(read(PROJECT / "models/catalog.json")))
    for ext, group in (("css", STYLE), ("js", SCRIPT)):
        body = "\n".join(f"/* {key}.{ext} */\n{read(SOURCE / (key + '.' + ext))}" for key in group)
        if ext == "js":
            body = body.replace("@COUNT@", str(count)).replace("@VERSION@", release_version())
            body = "(() => {\n'use strict';\n" + body + "\n})();\n"
        compiled["atlas." + ext] = body.encode()
    compiled["atlas.html"] = render().encode()
    return compiled
