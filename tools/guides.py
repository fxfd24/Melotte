"""Check Melotte's local instructions offline. Optionally export standalone Git snapshots."""
import argparse
import json
import posixpath
import re
import zipfile
import subprocess
from pathlib import Path
from urllib.parse import urlsplit

ROOT = Path(__file__).resolve().parents[1]
GUIDES = {
    "PRODUCT.md": ("Продукт", "Опиши задачу человека, возможности без модели и наблюдаемый результат."),
    "DESIGN.md": ("Дизайн", "Покажи основной экран, ошибку и состояние без анимации."),
    "SECURITY.md": ("Безопасность", "Назови данные, необходимые разрешения и поведение при отказе."),
}
DESIGN_SKILL = ".agents/skills/melotte-design/SKILL.md"
DESIGN_INTERFACE = ".agents/skills/melotte-design/agents/openai.yaml"
HANDOFF = ("CONCEPT.md", "AGENTS.md", "CLAUDE.md", *GUIDES, "BRAND.md", DESIGN_SKILL,
           DESIGN_INTERFACE, "CONTRIBUTING.md",
           "MANUAL_REVIEW.md", "shared/CONTRACTS.md",
           "linux/README.md", "linux/AGENTS.md", "linux/CLAUDE.md", "linux/PARITY.md",
           "linux/docs/PR.md", "linux/docs/adr/0001-rust.md", "macos/README.md", "shared/README.md", "shared/scenarios.json",
           "phone/README.md", "store/README.md", "store/Privacy.md", "promo/README.md", "themes/ARTWORK.md", "docs/review-26.md",
           "docs/review-one-island.md", "docs/windows/player-live.png", "docs/windows/sound-header.png",
           "docs/windows/pref-home.png", "docs/windows/model-welcome.png", "docs/windows/pref-chat.png",
           "RELEASING.md", "THIRD_PARTY.md", "models/README.md", "models/catalog.json", "docs/aylbi-windows-25.md",
           "docs/aylbi-now.md", "docs/aylbi-next.md", "docs/aylbi-evaluation.md",
           "models/vision.json", "docs/aylbi-vision.md", "docs/aylbi-vision-results.json",
           "models/runtimes.json", "site/team.json", "site/AGENTS.md", "site/CLAUDE.md",
           "site/presets/AGENTS.md", "site/presets/CLAUDE.md", "site/presets/README.md",
           "site/presets/registry.json")
LINK = re.compile(r'\]\(([^)\s]+)\)|(?:href|src)="([^"]+)"')
REFERENCE = re.compile(
    r"`(?:(?:python -X utf8|node --check) )?(?:\.\\)?"
    r"((?:[\w.-]+[/\\])+[\w.-]+\.(?:cs|ps1|py|js|mjs|css|md|xml)|build\.ps1|RELEASING\.md)(?=[` ])"
)


def read(name):
    """Match case even on Windows, so a link also works on GitHub."""
    path = ROOT
    for part in name.split("/"):
        if part in ("", ".", "..") or not path.is_dir() or part not in {p.name for p in path.iterdir()}:
            raise ValueError(f"Missing file or wrong case: {name}")
        path /= part
        if path.is_symlink():
            raise ValueError(f"Expected a local file: {name}")
    if not path.is_file() or not path.stat().st_size:
        raise ValueError(f"Expected a non-empty file: {name}")
    return path


def scenarios():
    data = json.loads(read("shared/scenarios.json").read_text("utf-8"))
    rows = data.get("scenarios")
    if data.get("schema") != 1 or not isinstance(rows, list) or not rows:
        raise ValueError("Missing or unsupported cross-platform scenarios")
    seen = set()
    for row in rows:
        name = row["id"]
        if not re.fullmatch(r"[a-z][a-z0-9-]+", name) or name in seen:
            raise ValueError(f"Bad or repeated scenario {name}")
        seen.add(name)
        if not isinstance(row["expect"], list) or not row["expect"]:
            raise ValueError(f"Missing expectations for {name}")
        for value in (row["given"], row["action"], row["cancel"], *row["expect"]):
            if not isinstance(value, str) or not value.strip():
                raise ValueError(f"Bad scenario description in {name}")
    return len(seen)


def bundle(target, images):
    """Only distribute the explicitly listed guides and verified local illustrations."""
    if target.suffix != ".zip" or target.is_symlink():
        raise ValueError("Expected a regular ZIP destination")
    files = [*HANDOFF, *sorted(set.union(*images.values()))]
    target.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(target, "w") as archive:
        for name in files:
            payload = read(name).read_bytes()
            # Stable entries across Linux and Windows checkouts, no local paths or timestamps.
            info = zipfile.ZipInfo(name)
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            if name.endswith((".md", ".json", ".yaml")):
                payload = payload.replace(b"\r\n", b"\n")
                info.compress_type = zipfile.ZIP_DEFLATED
            archive.writestr(info, payload)
    print(f"Melotte handoff: {len(files)} documents, data files and illustrations")


def check():
    if any(read(p).read_text("utf-8").strip() != "@AGENTS.md" for p in HANDOFF if Path(p).name == "CLAUDE.md"):
        raise ValueError("CLAUDE.md must import the shared AGENTS.md")
    interface = read(DESIGN_INTERFACE).read_text("utf-8").splitlines()
    fields = ("display_name", "short_description", "brand_color", "default_prompt")
    if (len(interface) != 5 or interface[0] != "interface:" or "$melotte-design" not in interface[-1]
            or any(not re.fullmatch(r'  ' + field + r': "[^"]+"', line)
                   for field, line in zip(fields, interface[1:]))):
        raise ValueError("The design skill must have a standalone interface without dependencies")
    images = {name: set() for name in GUIDES}
    local_links = set()
    for name in ("README.md", *(p for p in HANDOFF if p.endswith(".md") and Path(p).name != "CLAUDE.md")):
        text = read(name).read_text("utf-8")
        if name == DESIGN_SKILL:
            front, separator, body = text.partition("\n---\n")
            if (not separator or not front.startswith("---\nname: melotte-design\ndescription: ")
                    or "TODO" in text or not front.split("description: ", 1)[1].strip()):
                raise ValueError("Check melotte-design skill description")
            text = body.lstrip()
        if name not in ("README.md", "models/README.md") and not (text.startswith("# ") and "\n## " in text):
            raise ValueError(f"Missing title or sections in {name}")
        links = {a or b for a, b in LINK.findall(text)}
        if name in ("README.md", "AGENTS.md", "CONCEPT.md"):
            required = set(GUIDES) | {"CONTRIBUTING.md", "linux/README.md", "macos/README.md", "shared/README.md"}
            if name in ("AGENTS.md", "CONCEPT.md"):
                required.update({"MANUAL_REVIEW.md", "shared/CONTRACTS.md"})
            if name != "CONCEPT.md":
                required.add("CONCEPT.md")
            if name == "README.md":
                required.add("AGENTS.md")
            if name in ("README.md", "AGENTS.md"):
                required.update({"BRAND.md", DESIGN_SKILL})
            if required - links:
                raise ValueError(f"{name} must link to {sorted(required - links)}")
        for link in links:
            url = urlsplit(link)
            if url.scheme or url.netloc or not url.path:
                continue
            rel = posixpath.normpath(posixpath.join(posixpath.dirname(name), url.path))
            path = read(rel)
            if name != "README.md":
                local_links.add(rel)
            if name in GUIDES:
                if not re.fullmatch(r"docs/[\w.-]+\.(png|gif)", url.path):
                    raise ValueError(f"Unsupported standalone guide asset: {url.path}")
                images[name].add(url.path)
            if url.fragment and path.suffix == ".md":
                headings = re.findall(r"^#+ (.+)$", path.read_text("utf-8"), re.MULTILINE)
                if url.fragment not in {h.lower().replace(" ", "-") for h in headings}:
                    raise ValueError(f"Missing heading: {link}")
        if name != "README.md":
            for ref in REFERENCE.findall(text):
                read(ref.replace("\\", "/"))
    if not images["DESIGN.md"]:
        raise ValueError("DESIGN.md needs an illustration of the actual UI")
    unbundled = local_links - set(HANDOFF) - set.union(*images.values())
    if unbundled:
        raise ValueError(f"Handoff missing offline references: {sorted(unbundled)}")
    for item in HANDOFF:
        read(item)
    return images


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT)


def export(folder, images):
    """Write committed bytes to a fresh directory. No cloning, signing or publishing."""
    inputs = ["tools/guides.py", "CLAUDE.md", "AGENTS.md", "BRAND.md", DESIGN_SKILL, DESIGN_INTERFACE,
              *GUIDES, *sorted(set.union(*images.values()))]
    if git("status", "--porcelain", "--", *inputs):
        raise ValueError("Commit guide and artwork changes before exporting")
    folder.mkdir(parents=True, exist_ok=False)
    for name, (title, focus) in GUIDES.items():
        assets = [name, "CLAUDE.md", *sorted(images[name])]
        sources = [*assets, "tools/guides.py", "AGENTS.md", "BRAND.md", DESIGN_SKILL, DESIGN_INTERFACE]
        rev = git("log", "-1", "--format=%H", "--", *sources).decode().strip()
        origin = "https://github.com/fxfd24/Melotte"
        instructions = f"{origin}/blob/{rev}/AGENTS.md"
        dest = folder / ("Melotte-" + Path(name).stem.title())
        for path in assets:
            target = dest / path
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(git("show", f"{rev}:{path}"))
        (dest / "README.md").write_text(
            f"# Melotte · {title}\n\n**[Открыть {name}]({name})**\n\n{focus}\n\n"
            f"Эта копия правил соответствует [коммиту {rev[:8]} в Melotte]({origin}/commit/{rev}). "
            "Пути к исходникам указаны от корня Melotte. Предложения можно обсуждать в отдельной ветке. "
            "Принятые изменения внеси в основной проект и обнови копию после проверки.\n\n"
            f"[Бренд]({origin}/blob/{rev}/BRAND.md) · [Навык для ИИ]({origin}/blob/{rev}/{DESIGN_SKILL}) · "
            f"[Все правила для агентов]({instructions}) · [Проект Melotte]({origin})\n",
            encoding="utf-8", newline="\n")
        (dest / "AGENTS.md").write_text(
            f"# Melotte · {title}\n\nСначала прочитай [{name}]({name}). {focus} "
            f"Сверяй предложения с [инструкцией для разработки Melotte]({instructions}). "
            "Используй вымышленные данные. Не публикуй секреты, личные сведения и детали уязвимостей. "
            "Отделяй новые предложения от действующих требований. "
            f"После каждого изменения сам проверь результат и отмену, затем запиши итог и ограничения "
            f"по [правилам проверки]({origin}/blob/{rev}/MANUAL_REVIEW.md).\n",
            encoding="utf-8", newline="\n")
        print(dest, rev)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--export", type=Path, metavar="NEW_DIRECTORY")
    parser.add_argument("--bundle", type=Path, metavar="GUIDES.zip")
    args = parser.parse_args()
    try:
        assets = check()
        print(f"Melotte guides OK: instructions, links, artwork, {scenarios()} shared scenarios")
        if args.bundle:
            bundle(args.bundle, assets)
        if args.export:
            export(args.export, assets)
    except (ValueError, OSError, subprocess.CalledProcessError) as error:
        raise SystemExit(str(error)) from error
