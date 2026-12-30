#!/usr/bin/env python3
"""Malt die Listen aus „mxtest -- bilder <ordner>“ als PNG, gemischt in linearem Licht wie Unity (braucht pillow und numpy).
   python malen.py <ordner> <ziel> [--grund bild.jpg] name name …   ohne Namen alle, „*“ geht. Der Dateiname endet auf die Größe, z. B. -1920x1080"""
import argparse, fnmatch, math, pathlib
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ASSETS = pathlib.Path(__file__).resolve().parents[2] / 'GameCreationHub/Assets'
SCHRIFT = ASSETS / 'Basis/Kampf/Anzeige/Resources'
SPIEL = ASSETS / 'Spiele/motocross'
p = argparse.ArgumentParser()
p.add_argument('ordner'); p.add_argument('ziel'); p.add_argument('namen', nargs='*'); p.add_argument('--grund')
o = p.parse_args()
fonts, bilder = {}, {}

def linear(a): return np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)
def srgb(a): a = np.clip(a, 0, 1); return np.where(a <= .0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - .055)

def hol(name):
    """Bild von oben nach unten, RGBA"""
    if name not in bilder:
        if name.startswith('form-'):
            d = next(pathlib.Path(o.ordner).glob(name + '-*.roh')); b = int(d.stem.split('-')[2]); q = np.fromfile(d, 'uint8')
            im = Image.fromarray(q.reshape(len(q) // 4 // b, b, 4)[::-1].copy(), 'RGBA')
        elif name.startswith('Vorschau/'): im = Image.open(SPIEL / f'Resources/{name}.jpg').convert('RGBA')
        else: im = Image.open(SPIEL / f'Texturen/Resources/{name}.png').convert('RGBA')
        bilder[name] = im
    return bilder[name]

def male(datei):
    B, H = map(int, datei.stem.rsplit('-', 1)[1].split('x'))
    if o.grund:
        g = Image.open(o.grund).convert('RGB'); k = max(B / g.width, H / g.height)
        g = g.resize((math.ceil(g.width * k), math.ceil(g.height * k))); l, t = (g.width - B) // 2, (g.height - H) // 2
        bild = linear(np.asarray(g.crop((l, t, l + B, t + H))) / 255.)
    else: bild = np.full((H, B, 3), .16)
    def lege(x, y, farbe, a):
        """farbe linear (h, b, 3) oder ein Ton, a = Deckung (h, b)"""
        h, b = a.shape; x0, y0, x1, y1 = max(x, 0), max(y, 0), min(x + b, B), min(y + h, H)
        if x1 <= x0 or y1 <= y0: return
        a = a[y0 - y:y1 - y, x0 - x:x1 - x, None]
        if isinstance(farbe, np.ndarray): farbe = farbe[y0 - y:y1 - y, x0 - x:x1 - x]
        else: farbe = np.array(farbe)
        bild[y0:y1, x0:x1] = bild[y0:y1, x0:x1] * (1 - a) + farbe * a
    def schief(im, m, x, y):
        """im liegt mit der Ecke bei x, y und wird mit m verzerrt. Gibt Bild und Ort zurück"""
        ecken = [(m[0] * u + m[1] * v + m[2], m[3] * u + m[4] * v + m[5]) for u in (x, x + im.width) for v in (y, y + im.height)]
        ax, ay = math.floor(min(e[0] for e in ecken)), math.floor(min(e[1] for e in ecken))
        b, h = math.ceil(max(e[0] for e in ecken)) - ax + 1, math.ceil(max(e[1] for e in ecken)) - ay + 1
        d = m[0] * m[4] - m[1] * m[3]; i0, i1, i3, i4 = m[4] / d, -m[1] / d, -m[3] / d, m[0] / d
        ux, uy = ax - m[2], ay - m[5]
        return im.transform((b, h), Image.AFFINE, (i0, i1, i0 * ux + i1 * uy - x, i3, i4, i3 * ux + i4 * uy - y), Image.BICUBIC), ax, ay
    for zeile in datei.read_text().splitlines():
        f = zeile.split('\t')
        if f[0] == 'text':
            x, y, g = float(f[1]), float(f[2]), int(f[3]); c = [float(q) for q in f[5:9]]; rand, m, text = int(f[9]), [float(q) for q in f[10:16]], f[16]
            q = fonts.setdefault((g, f[4]), ImageFont.truetype(str(SCHRIFT / (f[4] + '.ttf')), g)); w = q.getlength(text)
            im = Image.new('L', (int(w) + 12, g * 2)); ImageDraw.Draw(im).text((6, g), text, 255, q, 'lm')
            x, y = round(x - (0, w / 2, w)[rand]) - 6, round(y) - g
            if m[1] or m[3]: im, x, y = schief(im, m, x, y)
            # Schriftfarben nimmt Unity, wie sie sind, Flächenfarben als Licht
            lege(x, y, [float(v) for v in linear(np.array(c[:3]))], np.asarray(im) / 255. * c[3]); continue
        name = f[1]; x, y, b, h, u, v, uw, vh = [float(q) for q in f[2:10]]; c = [float(q) for q in f[10:14]]; m = [float(q) for q in f[14:20]]
        x0, y0, x1, y1 = round(x), round(y), round(x + b), round(y + h); gerade = abs(m[1]) + abs(m[3]) < 1e-4
        if name == 'weiss' and gerade: lege(x0, y0, c[:3], np.full((max(0, y1 - y0), max(0, x1 - x0)), c[3])); continue
        if x1 <= x0 or y1 <= y0: x1, y1 = max(x1, x0 + 1), max(y1, y0 + 1)
        if name == 'weiss': im = Image.new('RGBA', (x1 - x0, y1 - y0), (255,) * 4)
        else:
            im = hol(name); W, G = im.size
            if uw < 0: im = im.transpose(Image.ROTATE_180); u, v, uw, vh = u + uw, v + vh, -uw, -vh
            im = im.resize((x1 - x0, y1 - y0), Image.LANCZOS if min(W * uw / (x1 - x0), G * vh / (y1 - y0)) > 1 else Image.BILINEAR, (u * W, (1 - v - vh) * G, (u + uw) * W, (1 - v) * G))
        if not gerade:
            rahmen = Image.new('RGBA', (im.width + 4, im.height + 4), (255, 255, 255, 0)); rahmen.paste(im, (2, 2)); im, x0, y0 = schief(rahmen, m, x0 - 2, y0 - 2)
        a = np.asarray(im) / 255.
        lege(x0, y0, linear(a[..., :3]) * np.array(c[:3]), a[..., 3] * c[3])
    ziel = pathlib.Path(o.ziel); ziel.mkdir(parents=True, exist_ok=True)
    Image.fromarray((srgb(bild) * 255 + .5).astype('uint8')).save(ziel / (datei.stem + '.png'))

for d in sorted(pathlib.Path(o.ordner).glob('*.txt')):
    if not o.namen or any(fnmatch.fnmatch(d.stem, n) for n in o.namen): male(d)
