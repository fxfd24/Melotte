"""An editorial comparison backed by verified, aggregate measurements only."""
from hashlib import sha256
from decimal import Decimal, ROUND_HALF_UP
import json
from pathlib import Path


FOLDER = Path(__file__).resolve().parent
PATH = "blog/aylbi-vision/"
TITLE = "Как Айлби видит экран"
DATE = "2027-01-02"
INTRO = "Сравнили поиск по подписям и по изображению окна на 564 заданиях. Показываем, где Айлби стал точнее и когда ему лучше остановиться."


def number(value, digits=1):
    rounded = Decimal(str(value)).quantize(Decimal(1).scaleb(-digits), rounding=ROUND_HALF_UP)
    return str(rounded).replace(".", ",")


def require(ok):
    if not ok:
        raise ValueError("Check the verified evidence for the vision article")


def evidence():
    data = json.loads((FOLDER.parent / "docs/aylbi-vision-results.json").read_text(encoding="utf-8"))
    require(data["schema"] == 1 and data["test"] == "OSWorld-G" and data["model"] == "Qwen3.5-4B")
    require(data["art"] == sha256((FOLDER / "static/vision-window.svg").read_bytes()).hexdigest())
    require([data[k] for k in ("total", "images", "visible", "icons", "absent")] == [564, 251, 510, 230, 54])
    for key, protocol in (("before", "labels"), ("first", "aylbi-picture-v1"),
                          ("cautious", "aylbi-picture-v2"), ("after", "aylbi-picture-v8")):
        run = data[key]
        require(run["protocol"] == protocol)
        require(run["calls"] + run["protected"] + run["blocked"] + run["stoppedLocally"] == data["total"])
        require(0 <= run["icons"] <= min(230, run["visible"]) and run["visible"] <= 510)
        require(0 <= run["refusals"] <= 54 and 0 <= run["falseTargets"] <= 54 - run["refusals"])
        require(run["visible"] + run["refusals"] == run["correct"])
        require(0 < run["medianMs"] <= run["p95Ms"])
    counts = data["transitions"]
    require(sum(counts.values()) == 564 and all(type(n) is int and n >= 0 for n in counts.values()))
    require(counts["both"] + counts["lost"] == data["before"]["correct"])
    require(counts["both"] + counts["improved"] == data["after"]["correct"])
    for item in ("search", "absent"):
        for pt in data["demo"][item].values():
            require(pt is None or len(pt) == 2 and all(0 <= v < 1 for v in pt))
    return data


def marker(data, case, mode):
    x, y = data["demo"][case][mode]
    return f'<span aria-hidden="true" class="v-point v-{case}-{mode}" style="--x:{x*100:.2f}%;--y:{y*100:.2f}%"></span>'


def comparison(data):
    before, after = data["before"], data["after"]
    rows = []
    for key, name, maximum in (("visible", "Цель видна", 510), ("icons", "Из них задания со значками", 230),
                                ("refusals", "Цели нет, Айлби это заметил", 54)):
        old, new = before[key], after[key]
        rows.append(f'''<div class="v-row">
        <h3>{name} <span>из {maximum}</span></h3>
        <div class="v-scale"><span>До</span><i style="--w:{old*100/maximum:.3f}%"></i><b>{old}</b></div>
        <div class="v-scale"><span>После</span><i style="--w:{new*100/maximum:.3f}%"></i><b>{new}</b></div>
        </div>''')
    return "".join(rows)


def sky(data):
    parts, legend = [], []
    pos = 0
    for key, label in (("improved", "Исправлено"), ("both", "Верно в обеих версиях"), ("lost", "Стало хуже"), ("neither", "Обе версии ошиблись")):
        n = data["transitions"][key]
        parts.append(f'<g class="v-{key}">')
        for _ in range(n):
            x, y = (pos % 47)*12+6, (pos//47)*12+6
            parts.append(f'<circle cx="{x}" cy="{y}" r="3.3"/>')
            pos += 1
        parts.append('</g>')
        legend.append(f'<li class="v-{key}"><strong>{n}</strong> {label}</li>')
    return '<svg class="v-sky" viewBox="0 0 564 144" aria-hidden="true">' + "".join(parts) + '</svg><ul class="v-key">' + "".join(legend) + '</ul>'


def teaser(data):
    old, new = data["before"]["icons"], data["after"]["icons"]
    return f'''<a href="aylbi-vision/" class="vision-teaser">
      <span class="v-teaser-text"><span class="v-tag">Из лаборатории · Windows</span><strong>{TITLE}</strong>
      <span>Раньше находил {old} значков из 230. Теперь — {new}. Сравни оба варианта на примере.</span></span>
      <span class="v-teaser-orbit" aria-hidden="true"><img src="../assets/aylbi-badge-23.png" alt="" width="360" height="264"></span>
      <span class="v-teaser-arrow" aria-hidden="true">↗</span></a>'''


def article(data):
    old, first, new = data["before"], data["first"], data["after"]
    strict = data["cautious"]
    fields = {
        "STRICT_HITS": strict["visible"], "STRICT_REFUSALS": strict["refusals"], "STRICT_FALSE": strict["falseTargets"],
        "STRICT_SCORE": strict["correct"], "STRICT_TIME": number(strict["medianMs"]/1000, 2),
        "HITS": new["visible"], "PRIVACY": new["protected"], "REQUESTS": new["blocked"],
        "OLD": old["correct"], "NEW": new["correct"], "BEFORE_ICONS": old["icons"], "AFTER_ICONS": new["icons"],
        "OLD_PCT": number(old["correct"]*100/564), "NEW_PCT": number(new["correct"]*100/564),
        "MISSING": new["falseTargets"], "MISSED": 54-new["falseTargets"]-new["refusals"],
        "REFUSALS": new["refusals"], "EARLY": first["correct"], "EARLY_MISSING": first["falseTargets"],
        "BLOCKS": new["protected"]+new["blocked"], "WRONG": new["incorrectPoints"],
        "TIME_BEFORE": number(old["medianMs"]/1000, 2), "TIME_AFTER": number(new["medianMs"]/1000, 2),
        "P95": number(new["p95Ms"]/1000, 2), "START": number(new["firstMs"]/1000, 1),
        "READ": new["readMs"], "SKY": sky(data), "COMPARISON": comparison(data),
        "SEARCH": marker(data, "search", "after"), "ABSENT": marker(data, "absent", "before")
    }
    text = (FOLDER / "vision.html").read_text(encoding="utf-8")
    for key, value in fields.items():
        text = text.replace(f"@{key}@", str(value))
    return text
