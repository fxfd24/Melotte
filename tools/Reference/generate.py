"""Reproducible, offline visual reference from the native Atleyra test harness."""
from pathlib import Path
from functools import lru_cache
import random
import os
import sys
import base64
import json
from reportlab.pdfgen import canvas
from reportlab.lib.colors import HexColor
from reportlab.lib.utils import ImageReader
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
OUT = ROOT / 'output'
SCREEN = ROOT / 'build' / 'screens'
FILM = SCREEN / 'film' / 'Atleyra-hints.mp4'
TMP = ROOT / 'tmp' / 'pdfs'
for folder in [OUT / 'pdf', TMP]:
    folder.mkdir(exist_ok=True, parents=True)

W, H = 1488, 934
NORMAL, SEMI, BOLD = 'Segoe', 'SegoeSemibold', 'SegoeBold'
FONTS = Path(os.environ['WINDIR']) / 'Fonts'
for face, filename in [(NORMAL,'segoeui'), (SEMI,'seguisb'), (BOLD,'segoeuib')]:
    pdfmetrics.registerFont(TTFont(face, str(FONTS / (filename+'.ttf'))))
INK, SUB, DIM, LINE = '#f6f9ff', '#c4cee4', '#a8b7d5', '#354361'
AQUA, LILAC, AZURE, MINT, PEACH = '#7cebf0','#c3acff','#8ebeff','#83ebc7','#ffc391'
NIGHT = '#0b1020'

def shot(key):
    path = SCREEN / ('lite' if key.startswith('lite-') else 'windows') / (key+'.png')
    if not path.exists():
        raise FileNotFoundError(path)
    return path

@lru_cache(None)
def natural(key):
    w, h = ImageReader(str(shot(key))).getSize()
    return w/2, h/2

def txt(c, value, x, y, size=20, color=INK, font=NORMAL, align='left', limit=None):
    if limit is not None and pdfmetrics.stringWidth(value, font, size) > limit+.5:
        raise ValueError(f'Text wider than {limit}: {value!r} ({pdfmetrics.stringWidth(value,font,size):.1f})')
    c.setFillColor(HexColor(color))
    c.setFont(font,size)
    {'left': c.drawString, 'center': c.drawCentredString, 'right': c.drawRightString}[align](x, H-y, value)

def rule(c, x1, y1, x2, y2, color=LINE, width=1):
    c.setStrokeColor(HexColor(color))
    c.setLineWidth(width)
    c.line(x1,H-y1,x2,H-y2)

def star(c, x, y, r, color):
    c.setFillColor(HexColor(color))
    p = c.beginPath()
    p.moveTo(x,H-y+r)
    for a,b,u,v in [(0,1,1,0),(1,0,0,-1),(0,-1,-1,0),(-1,0,0,1)]:
        p.curveTo(x+r*.26*a,H-y+r*.26*b,x+r*.26*u,H-y+r*.26*v,x+r*u,H-y+r*v)
    p.close()
    c.drawPath(p,fill=1,stroke=0)

def logo(c, x, y, scale=1, color=AQUA):
    pts = [(4,35,4),(10,11,5),(22,26,4),(34,8,5),(41,35,4),(20,40,2),(21,7,2)]
    c.saveState()
    c.translate(x,H-y)
    c.scale(scale,scale)
    c.setStrokeColor(HexColor(color))
    c.setFillColor(HexColor(color))
    c.setLineWidth(4)
    c.setLineJoin(1)
    c.setLineCap(1)
    c.lines([(a,-b,d,-e) for (a,b,_),(d,e,_) in zip(pts[:4],pts[1:5])])
    for a,b,r in pts:
        c.circle(a,-b,r,stroke=0,fill=1)
    c.restoreState()

def glow(c,x,y,rx,ry,color,strength=.018):
    c.saveState()
    c.setFillColor(HexColor(color))
    for n in range(40,0,-1):
        c.setFillAlpha(strength*(1-n/42)**.85)
        c.ellipse(x-rx*n/40,H-y-ry*n/40,x+rx*n/40,H-y+ry*n/40,stroke=0,fill=1)
    c.restoreState()

def sky(c, hero=False):
    c.linearGradient(0,H,W,0,[HexColor('#0d1a31'),HexColor(NIGHT),HexColor('#15142e')],[0,.5,1],extend=True)
    if hero:
        glow(c,310,363,580,640,'#2465ae')
        glow(c,1230,470,610,645,'#6751ae')
        glow(c,720,450,400,560,'#20698b')
    rng = random.Random(574)
    for _ in range(290 if hero else 95):
        x,y = rng.uniform(0,W),rng.uniform(0,H)
        if not (112 < y < H-90):
            continue
        r = rng.choice([.38,.6,.77,.94,1.15])
        c.setFillColor(HexColor(rng.choice(['#536892','#394f74','#455375','#334166'])))
        c.circle(x,H-y,r,fill=1,stroke=0)

def display(c, key, cx, cy, width, height, cap=2):
    w,h = natural(key)
    s = min(width/w,height/h,cap)
    c.drawImage(str(shot(key)),cx-w*s/2,H-cy-h*s/2,w*s,h*s,mask='auto')

def link(c, target, x, y, w, h):
    c.linkRect('',target,(x,H-y-h,x+w,H-y),relative=0,thickness=0)

def masthead(c):
    logo(c,58,32,.92)
    txt(c,'Мелотт',110,64,26,INK,BOLD)
    rule(c,234,41,234,66)
    txt(c,'Атлейра',260,64,26,INK,SEMI)
    txt(c,'Windows   /   Локальная сборка',W-58,63,20,SUB,SEMI,'right')
    rule(c,58,99,W-58,99)

def cover(c, links):
    sky(c,True)
    masthead(c)
    cols=[(276,'Островок','Нажми на Айлби, чтобы открыть чат.','alone',AQUA),
          (751,'Чат с Айлби','Открой «…» и выбери «Настройки».','chat-home',AZURE),
          (1221,'Настройки','Esc вернёт тебя к черновику.','pref-Home',LILAC)]
    for i,(x,name,desc,key,color) in enumerate(cols):
        txt(c,'0'+str(i+1),x-197,157,23,color,SEMI)
        txt(c,name,x-148,158,31,INK,BOLD)
        txt(c,desc,x-196,195,20,SUB,NORMAL,limit=416)
        if links:
            link(c,key,x-207,118,422,728)
    display(c,'clock-face',181,282,191,70)
    display(c,'weather-sun',383,282,194,71)
    display(c,'track-controls',276,393,394,90)
    display(c,'player-live',276,658,394,334)
    display(c,'chat-home',751,523,394,604)
    display(c,'pref-Home',1221,523,394,604)
    star(c,62,343,6,'#7cbfea')
    star(c,503,737,5,'#8bd3ed')
    star(c,991,303,7,'#b3bcff')
    star(c,1448,645,5,'#dfceff')
    rule(c,58,863,W-58,863)
    txt(c,'Карта интерфейса',58,904,21,INK,SEMI)
    txt(c,'Примеры на тестовых данных',W-58,904,19,DIM,NORMAL,'right')
    if links:
        txt(c,'Содержание    ›',W/2,904,20,AQUA,SEMI,'center')
        link(c,'contents',W/2-160,873,320,53)
    c.showPage()

def doc(out):
    c=canvas.Canvas(str(out),pagesize=(W,H),pageCompression=1,initialFontName=NORMAL,initialFontSize=18)
    c.setTitle('Атлейра. Карта интерфейса для Windows')
    c.setAuthor('Мелотт')
    c.setCreator('Атлейра для Windows')
    c.setSubject('Островок, чат с Айлби и встроенные настройки')
    return c

def poster():
    c=doc(TMP/'poster.pdf')
    cover(c,False)
    c.save()

from catalog import sections, spreads, scenes, hints
from textwrap import dedent
from collections import Counter
import csv

colors=[AQUA,LILAC,AZURE,MINT,PEACH]
pages=len(spreads)+2

def plural(n,one,two,many):
    return many if n%100 in (11,12,13,14) else one if n%10==1 else two if n%10 in (2,3,4) else many

def lines(s,width,size,font=NORMAL):
    result=[]
    for word in s.split():
        if not result or pdfmetrics.stringWidth(result[-1]+' '+word,font,size)>width:
            result.append(word)
        else:
            result[-1]+=' '+word
    return result

def paragraph(c,value,x,y,width,size=19,leading=24,maxrows=4,align='left',color=SUB):
    rows=lines(value,width,size)
    if len(rows)>maxrows:
        raise ValueError(f'Too many lines for {value}: {len(rows)}')
    for i,line in enumerate(rows):
        txt(c,line,x,y+leading*i,size,color,NORMAL,align,limit=width)

def contents(c):
    c.bookmarkPage('contents')
    c.addOutlineEntry('Содержание','contents',level=0)
    sky(c,True)
    logo(c,58,32,.92)
    txt(c,'Содержание',118,68,41,INK,BOLD)
    count=len(scenes)
    txt(c,f'{count} '+plural(count,'состояние','состояния','состояний')+'    /    Windows и Lite',W-58,63,21,SUB,SEMI,'right')
    for i,group in enumerate(sections):
        col=i//7
        first=group['ids'][0]
        last=group['ids'][-1]
        a,b=[scenes[key]['spread']+3 for key in (first,last)]
        x=58+col*716
        y=105+i%7*108
        rule(c,x,y,x+655,y)
        color=colors[i%len(colors)]
        txt(c,'%02d'%(i+1),x+2,y+36,23,color,SEMI)
        txt(c,group['title'],x+57,y+36,25,INK,BOLD,limit=475)
        txt(c,f'{a}' if a==b else f'{a} - {b}',x+645,y+36,20,color,SEMI,'right')
        paragraph(c,group['intro'],x+57,y+65,577,17.6,22,2)
        link(c,first,x,y,655,108)
    rule(c,58,862,W-58,862)
    txt(c,'Открой раздел по названию. Чтобы вернуться, нажми «Содержание» внизу страницы.',58,903,19,SUB)
    txt(c,'К обложке   ›',W-58,903,20,AQUA,SEMI,'right')
    link(c,'cover',W-220,874,164,50)
    c.showPage()

def spread(c,number,s):
    group=next(g for g in sections if g['key']==s['group'])
    idx=sections.index(group)
    color=colors[idx%len(colors)]
    cards=[scenes[k] for k in s['ids']]
    for key in s['ids']:
        c.bookmarkPage(key)
    if group['ids'][0]==cards[0]['key']:
        c.bookmarkPage('group-'+group['key'])
        c.addOutlineEntry(group['title'],'group-'+group['key'],level=0)
    c.addOutlineEntry(s['title'],s['ids'][0],level=1)
    sky(c)
    logo(c,58,23,.68,color)
    txt(c,'Атлейра',100,48,21,INK,SEMI)
    rule(c,211,29,211,51)
    txt(c,'%02d   %s'%(idx+1,group['title']),232,48,20,color,SEMI)
    txt(c,f'{number:02}   /   {pages}',W-58,48,19,DIM,SEMI,'right')
    txt(c,s['title'],58,112,39,INK,BOLD,limit=750)
    txt(c,s['path'],W-58,108,19,SUB,SEMI,'right',limit=640)
    rule(c,58,143,W-58,143)
    n=len(cards)
    if all(natural(card['key'])[1]<185 for card in cards):
        row=704/n
        for i,card in enumerate(cards):
            y=146+row*(i+.5)
            if i:
                rule(c,60,y-row/2,1428,y-row/2,'#27354f')
            txt(c,f'{i+1:02}',66,y-14,18,color,SEMI)
            txt(c,card['title'],116,y-12,27,INK,SEMI,limit=595)
            paragraph(c,card['note'],116,y+18,633,19,24,3)
            display(c,card['key'],1097,y,629,row-24,2.0)
    else:
        step=(W-86)/n
        for i,card in enumerate(cards):
            key=card['key']
            cx=43+step*(i+.5)
            cap=1.38
            if key=='pref-lilac':
                cap=(545/604)*.85/1.15
            display(c,key,cx,432,step-36,545,cap)
            txt(c,card['title'],cx,744,23.5,color,SEMI,'center',limit=step-30)
            paragraph(c,card['note'],cx,777,step-49,19,24.5,4,'center')
    rule(c,58,872,W-58,872)
    txt(c,'‹   Назад',58,912,20,SUB,SEMI)
    txt(c,'Содержание',W/2,912,20,color,SEMI,'center')
    last=number==pages
    txt(c,'К обложке   ›' if last else 'Дальше   ›',W-58,912,20,SUB,SEMI,'right')
    link(c,'contents' if number==3 else spreads[number-4]['ids'][0],56,878,187,52)
    link(c,'contents',W/2-115,878,230,52)
    link(c,'cover' if last else spreads[number-2]['ids'][0],W-245,878,189,52)
    c.showPage()

def pdf():
    path=OUT/'pdf'/'Atleyra.pdf'
    c=doc(path)
    c.bookmarkPage('cover')
    c.addOutlineEntry('Атлейра. Карта интерфейса','cover',level=0)
    cover(c,True)
    contents(c)
    for i,s in enumerate(spreads,3):
        spread(c,i,s)
    c.save()
    print(f'{len(scenes)} native scenes, {pages} pages. PDF {path.stat().st_size/1e6:.1f} MB')

from routes import hotspots, hint_links
def encoded(path):
    return base64.b64encode(path.read_bytes()).decode('ascii')

def data():
    def cycle(edition):
        return (SCREEN/edition/'rotation.txt').read_text(encoding='utf-8-sig').splitlines()
    full,lite=cycle('windows'),cycle('lite')
    keys=dict.fromkeys([*scenes,*full,*lite])
    frames={}
    for k in keys:
        w,h=natural(k)
        path=shot(k)
        frames[k]=dict(w=w,h=h,src=encoded(path),
                       links=hotspots(k,path.with_suffix('.tsv'),w,h))
    return dict(frames=frames,scenes=scenes,groups=sections,spreads=spreads,
                movie=encoded(ROOT/'docs'/'atleyra-settings.mp4'),
                hintsMovie=encoded(FILM) if FILM.is_file() else None,
                suggestions=list(hint_links),rotation=full,liteRotation=lite)

def viewer():
    payload=data()
    if FILM.is_file():
        (OUT / FILM.name).write_bytes(FILM.read_bytes())
    logo=ROOT/'site'/'static'/'melotte.svg'
    mark=logo.read_text(encoding='utf-8')
    markup=(HERE/'index.html').read_text(encoding='utf-8')
    for key,value in [
        ('__LOGO__',encoded(logo)),
        ('__MARK__',mark[mark.index('<path'):mark.index('</svg>')]),
        ('__CODE__',(HERE/'map.js').read_text(encoding='utf-8')),
        ('__STYLE__',(HERE/'map.css').read_text(encoding='utf-8')),
        ('__DATA__',json.dumps(payload,separators=(',',':'),ensure_ascii=False).replace('<',r'\u003c'))]:
        assert markup.count(key)==1
        markup=markup.replace(key,value)
    path=OUT/'index.html'
    path.write_text(markup,encoding='utf-8')
    print(f'Offline viewer: {path.stat().st_size/1e6:.1f} MB')

if __name__=='__main__':
    if '--html-only' not in sys.argv:
        poster()
        pdf()
    viewer()
