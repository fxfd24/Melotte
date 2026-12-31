"""Check the native prompt sequence and the published-to-disk reference.

Run on the same Windows machine as capture.ps1. No browser or desktop input.
"""
import base64
import json
import re
import sys
import zipfile

from PIL import Image
from pypdf import PdfReader

from catalog import hints, scenes, sections, spreads
from generate import FILM, ISLAND, HERE, OUT, ROOT, data, shot
from routes import home, hint_links


def check_rotation(db):
    keys = db['rotation']
    assert keys[0] == 'chat-home'
    expected = {'hint-' + tag for tag in hints}
    seen = set()
    screens = []
    for key in keys:
        frame = db['frames'][key]
        assert (frame['w'], frame['h']) == (394, 604), key
        labels = {link[1] for link in frame['links']}
        assert {'Другие подсказки', 'Новый чат'} <= labels, key
        rows = [dest for dest, name, *_ in frame['links'] if name in hint_links]
        assert len(rows) == len(set(rows)) == 3, (key, rows)
        seen.update(rows)
        screens.append(rows)
    assert seen == expected
    for i, current in enumerate(screens):
        # Auto-advance replaces one card. Manual refresh replaces all three.
        n = len(set(current) - set(screens[i - 1]))
        assert n == 1, keys[i]
        assert sum(a != b for a, b in zip(current, screens[i - 1])) == 1
        assert not set(current).intersection(screens[i - 3]), keys[i]
        assert all(v in expected for v in current)
    sequence = [*screens[0]]
    for before, after in zip(screens, screens[1:]):
        sequence += [name for name in after if name not in before]
    assert len(set(sequence[:len(expected)])) == len(expected)
    print(f"{keys[0]}: {len(expected)} commands, {len(screens)} native frames, cyclic")


def check_viewer():
    html = (OUT / 'index.html').read_text(encoding='utf-8')
    assert "connect-src 'none'" in html and "object-src 'none'" in html
    assert not re.search(r'(?:src|href)\s*=\s*["\'](?:https?:)?//', html, re.I)
    assert not re.search(r'__(?:STYLE|CODE|MARK|DATA|LOGO)__', html)
    for name in ('map.css', 'map.js'):
        assert (HERE / name).read_text(encoding='utf-8').rstrip() in html
    encoded = html.split('<script id="data" type="application/json">', 1)[1].split('</script>', 1)[0]
    db = json.loads(encoded)
    assert db == data(), 'Build the viewer again from the current capture'
    assert list(scenes) == [k for g in sections for k in g['ids']]
    assert list(scenes) == [k for s in spreads for k in s['ids']]
    assert set(scenes) == set(db['scenes'])
    assert set(db['frames']) == set(scenes) | set(db['rotation'])
    assert all(s['note'] and s['back'] and s['path'] for s in scenes.values())
    check_rotation(db)
    required = {
        'alone': ('chat-home',),
        'chat-home': ('chat-menu', 'recent', 'tour-1', 'chat-home', 'chat-refresh'),
        'chat-menu': ('pref-Home', 'player-live'),
        'pref-Home': (*home.values(), 'chat-home'),
        'pref-Appearance': ('pref-Home', 'pref-classic', 'pref-Weather', 'pref-scale'),
        'pref-Chat': ('pref-Home', 'history-confirm'),
        'pref-Phone': ('wifi-code',),
        'wifi-code': ('wifi-compare', 'pref-Phone'),
        'wifi-compare': ('wifi-linked', 'pref-Phone'),
        'wifi-linked': ('wifi-player', 'pref-Phone'),
        'wifi-player': ('wifi-linked', 'wifi-playback'),
        'wifi-playback': ('pref-Phone',),
        'wifi-missing': ('wifi-code', 'pref-Phone'),
        'history-confirm': ('pref-Chat',),
        'player-live': ('player-pause', 'system', 'files', 'time-dial', 'sound-header'),
        'sound-header': ('player-live',),
        'track-controls': ('track-pause', 'track-swap'),
        'time-dial': ('count-running',),
        'count-running': ('count-paused',),
        'task-proposal': ('goal', 'chat-home'),
        'goal': ('window-access',),
        'window-access': ('looking', 'stopped'),
        'looking': ('stopped',),
        'model-welcome': ('model-catalog-first','player-live'),
    }
    for i in range(1, 7):
        required['tour-' + str(i)] = ('tour-' + str(i + 1) if i < 6 else 'chat-home',)
    for key, values in required.items():
        targets = {link[0] for link in db['frames'][key]['links']}
        assert not set(values) - targets, (key, set(values) - targets)
    count = 0
    for k, f in db['frames'].items():
        with Image.open(shot(k)) as img:
            assert img.size == (f['w'] * 2, f['h'] * 2), k
            img.verify()
        for i, (dest, name, x, y, w, h) in enumerate(f['links']):
            assert dest in scenes and name.strip(), (k, dest, name)
            assert x >= 0 and y >= 0 and w > 0 and h > 0 and x+w <= 100.002 and y+h <= 100.002, k
            # A later link would swallow a click at the center of this one.
            for other, _, left, top, width, height in f['links'][i+1:]:
                assert not (left <= x+w/2 <= left+width and top <= y+h/2 <= top+height), (k, dest, other)
            count += 1
    if db['movie']:
        assert base64.b64decode(db['movie'], validate=True) == (OUT / ISLAND.name).read_bytes()
    if db['hintsMovie']:
        assert base64.b64decode(db['hintsMovie'], validate=True) == (OUT / FILM.name).read_bytes()
    print(f"Viewer: {len(scenes)} states, {len(sections)} sections, {count} local transitions")


def check_pdf():
    doc = PdfReader(str(OUT / 'pdf' / 'Atleyra.pdf'))
    pages = list(doc.pages)
    assert len(pages) == len(spreads) + 2
    refs = [p.indirect_reference for p in pages]
    def page_of(key):
        return scenes[key]['spread'] + 2
    linked = 0
    for n, page in enumerate(pages):
        text = page.extract_text()
        assert text.strip() and '\ufffd' not in text and '\0' not in text, n
        if n == 0:
            targets = [page_of(k) for k in ('alone', 'chat-home', 'pref-Home')] + [1]
        elif n == 1:
            targets = [page_of(g['ids'][0]) for g in sections] + [0]
        else:
            assert spreads[n-2]['title'] in text, n
            targets = [n-1, 1, n+1 if n+1 < len(pages) else 0]
        links = [annotation.get_object() for annotation in page.get('/Annots', [])]
        assert [refs.index(a['/Dest'][0]) for a in links] == targets, n
        for a in links:
            assert '/A' not in a and a['/Subtype'] == '/Link'
            left, bottom, right, top = a['/Rect']
            assert 0 <= left < right <= page.mediabox.width
            assert 0 <= bottom < top <= page.mediabox.height
        linked += len(links)
    outline = doc.outline
    assert len(outline) == 2 + len(sections) * 2
    for i, group in enumerate(sections):
        chapter, sub = outline[2 + 2*i:4 + 2*i]
        assert chapter.title == group['title']
        assert doc.get_destination_page_number(chapter) == page_of(group['ids'][0])
        assert [item.title for item in sub] == [s['title'] for s in spreads if s['group'] == group['key']]
    with Image.open(OUT / 'Atleyra.png') as image:
        assert image.width > 1800 and image.height > 1100
        image.verify()
    print(f"PDF: {len(pages)} pages, {linked} internal links, all chapter titles and destinations")


def pack():
    names = ('index.html', 'Atleyra.png', 'pdf/Atleyra.pdf')
    target = OUT / 'Atleyra-reference.zip'
    tmp = target.with_suffix('.partial')
    with zipfile.ZipFile(tmp, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=5) as z:
        for name in names:
            z.write(OUT / name, name)
    with zipfile.ZipFile(tmp, 'r') as z:
        assert tuple(z.namelist()) == names
        assert z.testzip() is None
        for name in names:
            assert z.read(name) == (OUT / name).read_bytes()
    tmp.replace(target)
    print(f"Archive: {target.stat().st_size/1e6:.1f} MB, verified all three files")


if __name__ == '__main__':
    if not __debug__:
        raise RuntimeError('Run without -O so validation is enabled')
    check_viewer()
    check_pdf()
    if '--pack' in sys.argv:
        pack()
