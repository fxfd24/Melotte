"""Editorial credits for the static blog. No GitHub token or API required at build time."""
from html import escape
import json
from pathlib import Path
import re

GIT = "https://github.com/fxfd24/Melotte"
PATH = "blog/developers/"
TYPES = {"feature": "Новое", "fix": "Исправления"}
LOGIN = re.compile(r"[A-Za-z0-9]+(?:-[A-Za-z0-9]+)*")
HASH = re.compile(r"[0-9a-f]{40}")


def unique_keys(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError(f"Duplicate key {key} in team.json")
        result[key] = value
    return result


def entries():
    return json.loads(Path(__file__).with_name("team.json").read_text("utf-8"), object_pairs_hook=unique_keys)


def field(obj, key, size):
    value = obj.get(key)
    if not isinstance(value, str) or not value.strip() or len(value) > size or not value.isprintable():
        raise ValueError(f"Invalid team field {key}")
    return value


def positive(value):
    return type(value) is int and 0 < value < 2**53


def change_ids(post):
    return [Path(p["media"]).stem for p in post["highlights"]] + [
        f"change-{n + 1}" for n in range(len(post["fixes"]))]


def product_name(version):
    """Preserve the historical product identity for releases before the rebrand."""
    return "Orbit" if tuple(map(int, version.split("."))) < (2, 3, 0) else "Atleyra"


def count(n, forms):
    form = 2 if n % 100 in (11, 12, 13, 14) else 0 if n % 10 == 1 else 1 if n % 10 in (2, 3, 4) else 2
    return f"{n} {forms[form]}"


class Team:
    def __init__(self, data, posts):
        self.people = {}
        ids = set()
        for person in data["people"]:
            login = field(person, "login", 39)
            if (not LOGIN.fullmatch(login) or login.upper() in {"AUX", "CON", "PRN", "NUL"} or
                    re.fullmatch(r"(?:COM|LPT)\d", login, re.I) or
                    login.lower() in {key.lower() for key in self.people}):
                raise ValueError(f"Unsafe or duplicate GitHub login {login}")
            if not positive(person["id"]) or person["id"] in ids:
                raise ValueError(f"Invalid or duplicate GitHub id for {login}")
            ids.add(person["id"])
            field(person, "role", 60)
            field(person, "bio", 220)
            if set(person) - {"login", "id", "role", "bio", "platforms"}:
                raise ValueError(f"Unexpected profile field for {login}")
            platforms = person.get("platforms", [])
            if (not isinstance(platforms, list) or set(platforms) - {"linux", "macos", "windows"} or
                    len(set(platforms)) != len(platforms)):
                raise ValueError(f"Invalid platform list for {login}")
            self.people[login] = person
        self.releases = data["releases"]
        self.posts = posts
        self.credits = {}
        if set(self.releases) != {p["version"] for p in posts}:
            raise ValueError("Credit exactly the published versions in site/team.json")
        for post in posts:
            v = post["version"]
            parts = change_ids(post)
            if len(set(parts)) != len(parts):
                raise ValueError(f"Ambiguous article anchors {v}")
            pending = set(parts)
            for row in self.releases[v]:
                if set(row) - {"by", "kind", "parts", "text", "commit", "pr"} or row["kind"] not in TYPES:
                    raise ValueError(f"Unknown change field or kind in {v}")
                field(row, "text", 240)
                by = row["by"]
                if (not isinstance(by, list) or not by or set(by) - self.people.keys() or
                        len(set(by)) != len(by)):
                    raise ValueError(f"Unknown or duplicate author in {v}")
                if ("commit" in row and ("pr" in row or not HASH.fullmatch(str(row["commit"])))) or (
                        "pr" in row and not positive(row["pr"])):
                    raise ValueError(f"Invalid source in {v}")
                if not isinstance(row["parts"], list) or not row["parts"]:
                    raise ValueError(f"Missing change targets in {v}")
                for part in row["parts"]:
                    if part not in pending:
                        raise ValueError(f"Unknown or repeated change in {v}: {part}")
                    self.credits[v, part] = by
                    pending.remove(part)
            if pending:
                raise ValueError(f"Missing credits for {v}: {sorted(pending)}")

    def authors(self, version, part=None):
        if part is not None:
            return self.credits[version, part]
        return list(dict.fromkeys(login for row in self.releases[version] for login in row["by"]))

    def history(self, login=None):
        for post in self.posts:
            rows = self.releases[post["version"]]
            selected = [r for r in rows if not login or login in r["by"]]
            if selected:
                yield post, selected

    def summary(self, login):
        history = list(self.history(login))
        if not history:
            return "Первый выпуск впереди"
        versions = count(len(history), ("выпуск", "выпуска", "выпусков"))
        changes = count(sum(len(changes) for _, changes in history), ("изменение", "изменения", "изменений"))
        return f"{versions} · {changes}"

    def avatar(self, login, size=48):
        account = self.people[login]["id"]
        return (f'<span class="portrait" aria-hidden="true"><span>{login[:2].upper()}</span>'
                f'<img src="https://avatars.githubusercontent.com/u/{account}?v=4&amp;s={size*2}" '
                f'width="{size}" height="{size}" alt="" referrerpolicy="no-referrer"></span>')

    def signatures(self, logins, base):
        return '<span class="credits">' + "".join(
            f'<a href="{base}{PATH}{user}/">{self.avatar(user, 26)}@{user}</a>' for user in logins) + '</span>'

    def section_credit(self, version, part, multiple):
        if not multiple:
            return ""
        return self.signatures(self.authors(version, part), "../../")

    def teaser(self):
        faces = "".join(self.avatar(user, 40) for user in list(self.people)[:4])
        return (f'<a class="crew-teaser" href="developers/"><div class="crew-stack">{faces}</div>'
                '<strong>Кто делает Мелотт</strong><span>Разработчики и история изменений ↗</span></a>')

    def card(self, login, solo=False):
        person = self.people[login]
        activity = self.summary(login)
        heading = "h1" if solo else "h2"
        name = f'@{login}' if solo else f'<a href="{login}/">@{login}</a>'
        more = "История изменений" if any(self.history(login)) else "Планы разработки"
        lower = "" if solo else f'<a class="work-link" href="{login}/">{more} <span aria-hidden="true">→</span></a>'
        colors = "ice" if login == "fxfd24" else "violet"
        return f'''<article class="maker {colors}">
          <div class="maker-top"><div class="maker-photo">{self.avatar(login, 112)}</div>
          <div class="maker-title"><p>{escape(person["role"])}</p><{heading}>{name}</{heading}></div></div>
          <p class="maker-bio">{escape(person["bio"])}</p>
          <div class="maker-data"><span>{activity}</span>
          <a class="git-profile" href="https://github.com/{login}" aria-label="Профиль {login} на GitHub">GitHub <span aria-hidden="true">↗</span></a></div>
          {lower}</article>'''

    def landing(self, stamp):
        people = "".join(self.card(login) for login in self.people)
        return f'''<div class="wrap crew-wrap">
          <div class="crew-intro">
            <div><a class="return-link" href="../">← Блог Мелотт</a>
            <h1>Кто делает <em>Мелотт</em></h1></div>
            <div class="orbit-art" aria-hidden="true"><img src="../../assets/aylbi-badge-23.png" width="360" height="245" alt=""></div>
          </div>
          <div class="makers">{people}</div>
          {self.timeline(stamp, "../../")}
          {handoff("../../")}</div>'''

    def profile(self, login, stamp):
        profile = self.card(login, True)
        timeline = self.timeline(stamp, "../../../", login)
        if not timeline:
            plans = {
                "linux": ("Linux · Ubuntu", "Островок без сети, чат в один клик и проверка на рабочем столе GNOME.", "linux/README.md"),
                "macos": ("macOS", "Окно рядом со строкой меню, управление с клавиатуры и проверка на Mac.", "macos/README.md"),
                "windows": ("Windows", "Островок, виджеты и локальный помощник для Windows 10 и 11.", "PRODUCT.md")}
            links = []
            for platform in self.people[login].get("platforms", []):
                title, line, file = plans[platform]
                links.append(f'<a href="{GIT}/blob/main/{file}"><strong>{title} ↗</strong><span>{line}</span></a>')
            timeline = f'''<section class="crew-plans"><h2>Планы разработки</h2>
                <p>Пока нет опубликованных изменений. После первого выпуска здесь появятся ссылки на конкретные функции и исправления.</p>
                <div>{"".join(links)}</div></section>'''
        return f'''<div class="wrap crew-wrap solo">
            <a class="return-link" href="../">← Все разработчики</a>
            {profile}{timeline}{handoff("../../../")}</div>'''

    def timeline(self, stamp, base, login=None):
        groups = []
        for post, rows in self.history(login):
            v = post["version"]
            article = f'{base}blog/{v}/'
            visible_parts = {part for row in rows for part in row["parts"]}
            first = next((card for card in post["highlights"] if Path(card["media"]).stem in visible_parts),
                         post["highlights"][0])
            thumb = first["media"] + (".png" if first["media"].endswith(".gif") else "")
            same = all(r["by"] == rows[0]["by"] for r in rows)
            signatures = self.signatures(rows[0]["by"], base) if same and (not login or len(rows[0]["by"])>1) else ""
            updates = []
            for row in rows:
                kind = row["kind"]
                people = "" if same else self.signatures(row["by"], base)
                anchor = f'{article}#{row["parts"][0]}'
                updates.append(f'''<li data-kind="{kind}">
                 <span class="change-icon">{mark(kind)}<span class="sr">{TYPES[kind]}</span></span>
                 <div><a class="change-body" href="{anchor}">{escape(row["text"])}</a>{people}</div>
                 {source(row, v)}</li>''')
            groups.append(f'''<article class="milestone" id="v{v.replace(".", "-")}" data-release>
              <div class="moment">
                <a class="moment-version" href="{article}">{product_name(v)} {v}</a>{stamp(post)}
                <a class="moment-thumb" href="{article}" aria-label="Посмотреть выпуск {product_name(v)} {v}">
                  <img src="{base}assets/{thumb}" loading="lazy" alt=""></a>
              </div>
              <div class="milestone-story"><div class="milestone-title">
                <h3><a href="{article}">{escape(post["title"])}</a></h3>{signatures}</div>
                <ul>{"".join(updates)}</ul></div></article>''')
        if not groups:
            return ""
        choices = {"all": "Все", **TYPES}
        buttons = "".join(f'<button type="button" aria-pressed="{str(key=="all").lower()}" data-kind-filter="{key}">'
                          f'{mark(key) if key in TYPES else ""}{text}</button>' for key, text in choices.items())
        return f'''<section class="journal" id="history">
          <div class="journal-head"><h2>История изменений</h2>
            <div class="journal-switch" role="group" aria-label="Тип изменений" hidden>{buttons}</div>
          </div>
          <p class="sr" role="status" data-result-count></p>
          <p class="nothing" hidden>Для этого фильтра пока нет изменений.</p>
          {"".join(groups)}</section>'''


def source(row, version):
    if "commit" in row:
        sha = row["commit"]
        path, text = f"commit/{sha}", sha[:7]
    elif "pr" in row:
        path, text = f'pull/{row["pr"]}', f'PR #{row["pr"]}'
    else:
        path, text = f"releases/tag/v{version}", f"v{version}"
    return (f'<a class="source" href="{GIT}/{path}" aria-label="Открыть на GitHub {text}">'
            f'{text}<span aria-hidden="true">↗</span></a>')


def mark(kind):
    path = ('<path d="M10 3v14M3 10h14"/>' if kind == "feature" else
            '<path d="M16.5 3.9a5 5 0 0 1-6.1 6.5l-5.8 5.8a1.7 1.7 0 0 1-2.4-2.4L8 8a5 5 0 0 1 6.5-6.1l-3.1 3.2.4 2.2 2.1.3z"/>')
    return ('<svg width="18" height="18" viewBox="0 0 20 20" fill="none" stroke="currentColor" '
            'stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' + path + '</svg>')


def handoff(base):
    return f'''<aside class="join-melotte"><div><h2>Разработка Мелотт</h2>
        <p>В архиве есть концепция, правила бренда, навык для ИИ, требования к безопасности и инструкции для каждой платформы.</p></div>
        <div class="kit-actions"><a class="kit" href="{base}{PATH}melotte-guides.zip" download>Скачать материалы <span>ZIP ↓</span></a>
        <a href="{base}presets/melotte-presets.zip" download>Пресеты и сцены ↓</a>
        <a href="{GIT}/blob/main/BRAND.md">Правила бренда ↗</a>
        <a href="{GIT}/blob/main/CONCEPT.md">Концепция на GitHub ↗</a></div></aside>'''
