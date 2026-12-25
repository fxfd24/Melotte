"""Package the same offline presets used on the Melotte home page."""
import atlas
import json
import re
import zipfile
from html import escape
from pathlib import Path

HERE = Path(__file__).resolve().parent
SOURCE = HERE / "presets"
REGISTRY = SOURCE / "registry.json"
CSS = ("space.css", "demos.css")
SCRIPTS = ("motion.js", "flight.js", "demos.js")
BUNDLE = "melotte-presets.zip"
WORLD_FIELDS = {"title", "terrain", "shadow", "middle", "light", "accent", "tilt", "opening", "rings", "seed"}
DEMO_FIELDS = {"title", "duration", "poster", "steps", "description"}


def read(path):
    if path.is_symlink() or not path.is_file():
        raise ValueError(f"Missing regular file {path.name}")
    return path.read_text(encoding="utf-8-sig")


def unique(pairs):
    if len(dict(pairs)) != len(pairs):
        raise ValueError("Duplicate key in preset registry")
    return dict(pairs)


def registry(text=None):
    data = json.loads(read(REGISTRY) if text is None else text, object_pairs_hook=unique)
    if set(data) != {"version", "worlds", "demos", "atlas"} or data["version"] != 1:
        raise ValueError("Unknown version of the preset registry")
    atlas.validate(data["atlas"])
    if set(data["worlds"]) & set(data["demos"]):
        raise ValueError("Each preset needs its own identifier")
    for key, entry in {**data["worlds"], **data["demos"]}.items():
        if not re.fullmatch(r"[a-z][a-z0-9-]{0,40}", key) or not isinstance(entry, dict):
            raise ValueError(f"Invalid preset identifier or metadata for {key}")
        if not isinstance(entry.get("title"), str) or not entry["title"].strip():
            raise ValueError(f"Missing title for {key}")
    for key, world in data["worlds"].items():
        if (set(world) != WORLD_FIELDS or world["terrain"] not in ("gas", "rock", "ice", "eclipse")
                or type(world["seed"]) is not int or not 0 <= world["seed"] < 2**32
                or any(not re.fullmatch("#[0-9a-fA-F]{6}", world[k]) for k in ("shadow", "middle", "light", "accent"))
                or any(type(world[k]) not in (int, float) or not low <= world[k] <= high
                       for k, low, high in (("tilt", -180, 180), ("opening", .1, .9), ("rings", 0, 1)))):
            raise ValueError(f"Invalid material {key}")
    for key, clip in data["demos"].items():
        if (set(clip) != DEMO_FIELDS or not isinstance(clip["description"], str) or not clip["description"].strip()
                or type(clip["duration"]) is not int or type(clip["poster"]) is not int
                or not 0 < clip["poster"] < clip["duration"] <= 60000
                or clip["duration"] % 50 or clip["poster"] % 50 or not isinstance(clip["steps"], list)
                or not clip["steps"]):
            raise ValueError(f"Invalid storyboard {key}")
        last = -1
        for step in clip["steps"]:
            if (not isinstance(step, list) or len(step) != 2 or type(step[0]) is not int
                    or not last < step[0] < clip["duration"] or (last == -1 and step[0] != 0)
                    or not isinstance(step[1], str) or not step[1].strip()):
                raise ValueError(f"Invalid timeline in {key}")
            last = step[0]
    return data


def head(base="presets/"):
    styles = "".join(f'<link rel="stylesheet" href="{base}{name}">\n' for name in CSS)
    scripts = "".join(f'<script defer src="{base}{name}"></script>\n' for name in SCRIPTS)
    return styles + scripts


SKY = '''<div class="ml-sky" aria-hidden="true"><i></i><i></i><i></i></div>
<button type="button" class="ml-motion" data-ml-motion hidden>
  <svg aria-hidden="true" viewBox="0 0 24 24"><path class="ml-pause" d="M5 4h5v16H5zm9 0h5v16h-5z"/><path class="ml-resume" d="M6 4l14 8-14 8z"/></svg>
  <span>Пауза</span>
</button>'''


def encoded(value):
    return escape(json.dumps(value, ensure_ascii=False, separators=(",", ":")))


def world(key, data, base="presets/", mode=""):
    material = data["worlds"][key]
    extra = ' data-ml-origin' if mode == "origin" else ' data-quality="poster"' if mode == "poster" else ""
    priority = 'fetchpriority="high"' if mode == "origin" else 'loading="lazy" decoding="async"'
    moons = '<div class="ml-orbits"></div><div class="ml-moon"></div>' if material["rings"] else ""
    return f'''<div class="ml-world" data-ml-world="{key}" data-material="{encoded(material)}"{extra}
    aria-hidden="true" style="--world-color:{material['middle']}">
  <div class="ml-body">
    {moons}
    <div class="ml-surface"><img src="{base}{key}.webp" width="1536" height="960" {priority} alt=""></div>
  </div>
</div>'''


def demo(key, data):
    clip = data["demos"][key]
    scene = read(SOURCE / "templates" / f"{key}.html")
    template = read(SOURCE / "templates" / "clip.html")
    step = next(s[1] for s in reversed(clip["steps"]) if s[0] <= clip["poster"])
    tags = {"ID": key, "CLIP": encoded(clip), "TITLE": escape(clip["title"]),
            "STEP": escape(step), "DURATION": str(clip["duration"]), "POSTER": str(clip["poster"]),
            "DESCRIPTION": escape(clip["description"]), "SCENE": scene}
    return re.sub("@([A-Z]+)@", lambda m: tags[m[1]], template)


def fill(template, data):
    def insert(match):
        if match[1] == "DEMO":
            return demo(match[2], data)
        return world(match[2], data, mode=match[3])
    return re.sub(r"@(WORLD|DEMO):([a-z0-9-]+)(?::(origin|poster))?@", insert, template.replace("@SKY@", SKY))


def gallery(data):
    planets = "".join(f'''<section class="kit-world">
      {world(key, data, "")}
      <div><h2>{escape(value["title"])}</h2><code>{key}</code></div>
    </section>''' for key, value in data["worlds"].items())
    clips = "".join(f'''<section class="kit-clip"><div><code>{key}</code><h2>{escape(value["title"])}</h2>
      <p>{escape(value["description"])}</p></div>{demo(key, data)}</section>''' for key, value in data["demos"].items())
    return f'''<!doctype html>
<html lang="ru"><head>
<meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Пресеты Мелотт · планеты и примеры Атлейры</title>
<link rel="icon" type="image/svg+xml" href="melotte.svg">
<meta name="color-scheme" content="dark">
{head("")}<link rel="stylesheet" href="gallery.css">
</head><body>{SKY}
<main>
  <div class="kit-intro">
    <a class="kit-mark" href="atlas.html"><img src="melotte.svg" alt="" width="40" height="38">Мелотт</a>
    <h1>Библиотека сцен</h1>
    <p>Две галактики, пять планет и живые примеры. В архиве карта открывается без сети. Отдельные сцены лежат в папке <code>fragments</code>.</p>
    <div class="kit-links"><a href="atlas.html">Открыть карту ↗</a><a href="#clips">Примеры Атлейры ↓</a></div>
  </div>
  {planets}
  <div id="clips">{clips}</div>
</main></body></html>'''


def package(out):
    data = registry()
    dest = out / "presets"
    dest.mkdir(parents=True, exist_ok=True)
    contents = atlas.package(data["atlas"])
    for name in (*CSS, *SCRIPTS, "planet.js", "surface.worker.js", "gallery.css", "stars.svg", "registry.json", "README.md", "AGENTS.md", "CLAUDE.md"):
        contents[name] = read(SOURCE / name).encode()
    contents["chat-sky.svg"] = read(HERE.parent / "shared" / "chat-sky.svg").encode()
    for key in data["worlds"]:
        image = SOURCE / f"{key}.webp"
        if image.is_symlink() or not image.is_file():
            raise ValueError(f"Missing poster for {key}")
        src = image.read_bytes()
        if src[:4] != b"RIFF" or src[8:12] != b"WEBP" or len(src) > 512 * 1024:
            raise ValueError(f"Invalid poster for {key}")
        contents[image.name] = src
    contents["index.html"] = gallery(data).encode()
    for name, blob in contents.items():
        (dest / name).write_bytes(blob)
    contents["fragments/head.html"] = head("").encode()
    contents["fragments/sky.html"] = SKY.encode()
    for key in data["worlds"]:
        contents[f"fragments/{key}.html"] = world(key, data, "").encode()
    for key in data["demos"]:
        contents[f"fragments/{key}.html"] = demo(key, data).encode()
    with zipfile.ZipFile(dest / BUNDLE, "w") as archive:
        for name, blob in sorted(contents.items()):
            info = zipfile.ZipInfo(name)
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            info.compress_type = zipfile.ZIP_STORED if name.endswith(".webp") else zipfile.ZIP_DEFLATED
            archive.writestr(info, blob)
    return data
