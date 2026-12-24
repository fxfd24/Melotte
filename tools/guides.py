"""Check Orbit's local instructions offline. Optionally export standalone Git snapshots."""
import argparse
import re
import subprocess
from pathlib import Path
from urllib.parse import urlsplit

ROOT = Path(__file__).resolve().parents[1]
GUIDES = {
    "PRODUCT.md": ("Продукт", "Опиши задачу человека, границы Lite и наблюдаемый результат."),
    "DESIGN.md": ("Дизайн", "Покажи основной экран, ошибку и состояние без анимации."),
    "SECURITY.md": ("Безопасность", "Назови данные, необходимые разрешения и поведение при отказе."),
}
LINK = re.compile(r'\]\(([^)\s]+)\)|(?:href|src)="([^"]+)"')
REFERENCE = re.compile(
    r"`(?:(?:python -X utf8|node --check) )?(?:\.\\)?"
    r"((?:[\w.-]+[/\\])+[\w.-]+\.(?:cs|ps1|py|js|css|md|xml)|build\.ps1|RELEASING\.md)(?=[` ])"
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


def check():
    if read("CLAUDE.md").read_text("utf-8").strip() != "@AGENTS.md":
        raise ValueError("CLAUDE.md must import the shared AGENTS.md")
    images = {name: set() for name in GUIDES}
    for name in ("README.md", "AGENTS.md", *GUIDES):
        text = read(name).read_text("utf-8")
        if name != "README.md" and not (text.startswith("# ") and "\n## " in text):
            raise ValueError(f"Missing title or sections in {name}")
        links = {a or b for a, b in LINK.findall(text)}
        if name in ("README.md", "AGENTS.md"):
            required = set(GUIDES)
            if name == "README.md":
                required.add("AGENTS.md")
            if required - links:
                raise ValueError(f"{name} must link to {sorted(required - links)}")
        for link in links:
            url = urlsplit(link)
            if url.scheme or url.netloc or not url.path:
                continue
            path = read(url.path)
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
    return images


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT)


def export(folder, images):
    """Write committed bytes to a fresh directory. No cloning, signing or publishing."""
    inputs = ["tools/guides.py", "CLAUDE.md", *GUIDES, *sorted(set.union(*images.values()))]
    if git("status", "--porcelain", "--", *inputs):
        raise ValueError("Commit guide and artwork changes before exporting")
    folder.mkdir(parents=True, exist_ok=False)
    for name, (title, focus) in GUIDES.items():
        assets = [name, "CLAUDE.md", *sorted(images[name])]
        rev = git("log", "-1", "--format=%H", "--", "tools/guides.py", *assets).decode().strip()
        origin = "https://github.com/fxfd24/Orbit"
        instructions = f"{origin}/blob/{rev}/AGENTS.md"
        dest = folder / ("Orbit-" + Path(name).stem.title())
        for path in assets:
            target = dest / path
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(git("show", f"{rev}:{path}"))
        (dest / "README.md").write_text(
            f"# Orbit · {title}\n\n**[Открыть {name}]({name})**\n\n{focus}\n\n"
            f"Эта копия правил соответствует [коммиту {rev[:8]} в Orbit]({origin}/commit/{rev}). "
            "Пути к исходникам указаны от корня Orbit. Предложения можно обсуждать в отдельной ветке. "
            "Принятые изменения внеси в основной проект и обнови копию после проверки.\n\n"
            f"[Все правила для агентов]({instructions}) · [Актуальный Orbit]({origin})\n",
            encoding="utf-8", newline="\n")
        (dest / "AGENTS.md").write_text(
            f"# Orbit · {title}\n\nСначала прочитай [{name}]({name}). {focus} "
            f"Сверяй предложения с [инструкцией для разработки Orbit]({instructions}). "
            "Используй вымышленные данные. Не публикуй секреты, личные сведения и детали уязвимостей. "
            "Отделяй новые предложения от действующих требований.\n",
            encoding="utf-8", newline="\n")
        print(dest, rev)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--export", type=Path, metavar="NEW_DIRECTORY")
    args = parser.parse_args()
    try:
        assets = check()
        print("Orbit guides OK: instructions, links, source references and artwork")
        if args.export:
            export(args.export, assets)
    except (ValueError, OSError, subprocess.CalledProcessError) as error:
        raise SystemExit(str(error)) from error
