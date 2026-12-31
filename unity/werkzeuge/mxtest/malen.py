#!/usr/bin/env python3
"""Malt die Listen aus „mxtest -- bilder <ordner>“ als PNG, gemischt in linearen Farben wie Unity (braucht pillow und numpy).
   python malen.py <ordner> <ziel> [--grund bild.jpg] [--hoch 1080] name name …   ohne Namen alle"""
import argparse, math, pathlib
import numpy as np
from PIL import Image, ImageDraw, ImageFont

SCHRIFT = pathlib.Path(__file__).resolve().parents[2] / 'GameCreationHub/Assets/Basis/Kampf/Anzeige/Resources/Schrift'
FOTOS = SCHRIFT.parents[4] / 'Spiele/motocross/Resources/Vorschau'
NAMEN = ['Aileron-Regular.ttf', 'Aileron-SemiBold.ttf', 'Aileron-Heavy.ttf']
p = argparse.ArgumentParser()
p.add_argument('ordner'); p.add_argument('ziel'); p.add_argument('namen', nargs='*')
p.add_argument('--grund'); p.add_argument('--hoch', type=int, default=1080)
o = p.parse_args()
S = o.hoch / 1080
fonts = {}

def linear(a): return np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)
def srgb(a): a = np.clip(a, 0, 1); return np.where(a <= .0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - .055)

def form(name, b, h):
    u, v = np.meshgrid((np.arange(b) + .5) / b, 1 - (np.arange(h) + .5) / h)
    x, y, r = u * 2 - 1, v * 2 - 1, np.hypot(u * 2 - 1, v * 2 - 1)
    def strecke(ax, ay, bx, by):
        dx, dy = bx - ax, by - ay
        t = np.clip(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy), 0, 1)
        return np.hypot(x - ax - dx * t, y - ay - dy * t)
    if name == 'links': k = 1 - u; return k * k * (3 - 2 * k)
    if name in ('rechts', 'oben'): k = u if name == 'rechts' else v; return k * k * (3 - 2 * k)
    if name == 'schild': k = .16 * h / b; return ((u > k * v) & (u < 1 - k * (1 - v))) * 1.
    if name == 'tafel': return (abs(x) < np.where(y > -.1, .96, .96 - .30 * (-.1 - y) / .9)) * 1.
    if name == 'unten': k = 1 - v; return k * k * (3 - 2 * k)
    if name == 'kreis': return (r < .96) * 1.
    if name == 'haken': return (np.minimum(strecke(-.68, .02, -.2, -.5), strecke(-.2, -.5, .72, .52)) < .15) * 1.
    if name == 'raute-voll': return (abs(x) + abs(y) < .96) * 1.
    if name == 'stern':
        w = np.mod(np.arctan2(x, y) + math.pi / 5, 2 * math.pi / 5) - math.pi / 5
        ax, ay, i = r * np.cos(w), abs(r * np.sin(w)), .43
        return ((i * math.cos(math.pi / 5) - .96) * ay - i * math.sin(math.pi / 5) * (ax - .96) > 0) * 1.
    return np.ones((h, b))

def male(datei):
    breit = int(datei.stem.rsplit('-', 1)[1])
    B, H = round(breit * S), o.hoch
    if o.grund:
        g = Image.open(o.grund).convert('RGB'); k = max(B / g.width, H / g.height)
        g = g.resize((math.ceil(g.width * k), math.ceil(g.height * k))); l = (g.width - B) // 2
        bild = linear(np.asarray(g.crop((l, 0, l + B, H))) / 255.)
    else: bild = np.full((H, B, 3), .16)
    def lege(x, y, maske, c):
        h, b = maske.shape; x0, y0, x1, y1 = max(x, 0), max(y, 0), min(x + b, B), min(y + h, H)
        if x1 <= x0 or y1 <= y0: return
        a = (maske[y0 - y:y1 - y, x0 - x:x1 - x] * c[3])[..., None]
        bild[y0:y1, x0:x1] = bild[y0:y1, x0:x1] * (1 - a) + np.array(c[:3]) * a
    for zeile in datei.read_text().splitlines():
        f = zeile.split('\t')
        if f[0] == 'text':
            x, y, g, s = float(f[1]), float(f[2]), float(f[3]), int(f[4])
            c, rand, text = [float(q) for q in f[5:9]], int(f[9]), f[10]
            q = fonts.setdefault((g, s), ImageFont.truetype(str(SCHRIFT / NAMEN[s]), max(6, round(g * S))))
            m = Image.new('L', (int(q.getlength(text)) + 8, int(g * S * 2) + 2)); w = q.getlength(text)
            ImageDraw.Draw(m).text((4, m.height / 2), text, 255, q, 'lm')
            lege(round(x * S - (0, w / 2, w)[rand]) - 4, round(y * S - m.height / 2), np.asarray(m) / 255., c)
            continue
        x, y, b, h = [float(q) * S for q in f[1:5]]; c = [float(q) for q in f[5:9]]
        x0, y0, x1, y1 = round(x), round(y), round(x + b), round(y + h)
        if f[0].startswith('foto:'):
            g = Image.open(FOTOS / f'mx-{f[0][5:]}.jpg').convert('RGB'); k = max((x1 - x0) / g.width, (y1 - y0) / g.height)
            g = g.resize((math.ceil(g.width * k), math.ceil(g.height * k))); l, t = (g.width - x1 + x0) // 2, (g.height - y1 + y0) // 2
            bild[y0:y1, x0:x1] = bild[y0:y1, x0:x1] * (1 - c[3]) + linear(np.asarray(g.crop((l, t, l + x1 - x0, t + y1 - y0))) / 255.) * c[3]
            continue
        if f[0] == 'flaeche' and (x1 <= x0 or y1 <= y0): continue
        bb, hh = max(1, x1 - x0), max(1, y1 - y0)
        lege(x0, y0, np.ones((hh, bb)) if f[0] == 'flaeche' else form(f[0], bb * 3, hh * 3).reshape(hh, 3, bb, 3).mean((1, 3)), c)
    ziel = pathlib.Path(o.ziel); ziel.mkdir(parents=True, exist_ok=True)
    Image.fromarray((srgb(bild) * 255 + .5).astype('uint8')).save(ziel / (datei.stem + '.png'))

for d in sorted(pathlib.Path(o.ordner).glob('*.txt')):
    if not o.namen or d.stem in o.namen: male(d)
