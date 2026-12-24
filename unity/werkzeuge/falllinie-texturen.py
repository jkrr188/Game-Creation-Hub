#!/usr/bin/env python3
"""Texturen für die Falllinie: Trikot, Ärmel, Hose, umgefärbter Helm (CC-BY-Modell aus Motocross), Torfahne, Holz mit Moos, Laub.
Aufruf: python3 unity/werkzeuge/falllinie-texturen.py"""
import pathlib
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

SPIELE = pathlib.Path(__file__).resolve().parents[2] / 'unity/GameCreationHub/Assets/Spiele'
M, T = SPIELE / 'motocross/Texturen', SPIELE / 'falllinie/Texturen'
T.mkdir(parents=True, exist_ok=True)
ORANGE, PETROL, HELL, DUNKEL, SAND = (222, 74, 24), (14, 104, 100), (226, 221, 207), (24, 26, 31), (196, 164, 108)


def schrift(g):
    for p in ('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', '/usr/share/fonts/truetype/ubuntu/UbuntuSans-Italic[wdth,wght].ttf'):
        if pathlib.Path(p).exists():
            return ImageFont.truetype(p, g)
    return ImageFont.load_default(g)


def rausch(h, w, wx, wy, saat):
    """kachelndes Rauschen mit wx × wy Wellen je Bild, Mittel 0, Streuung 1"""
    q = np.random.default_rng(saat)
    f, g = np.fft.fftfreq(h)[:, None] * h, np.fft.rfftfreq(w)[None] * w
    s = np.exp(-(g / wx) ** 2 - (f / wy) ** 2)
    s[0, 0] = 0
    a = np.fft.irfft2(np.fft.rfft2(q.standard_normal((h, w))) * s, (h, w))
    return a / a.std()


def stufe(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def stoff(bild, name, dreck):
    """Gewebe, matte Schwankung und Dreckspritzer über ein flaches Motiv legen"""
    a = np.asarray(bild.resize((1024, 1024), Image.LANCZOS)).astype(float)
    a *= (1 + .035 * rausch(1024, 1024, 9, 9, 2) + .03 * rausch(1024, 1024, 300, 300, 3))[..., None]
    fl = rausch(1024, 1024, 24, 24, 5) * .6 + rausch(1024, 1024, 120, 120, 6) * .6
    hoehe = np.linspace(-.25, .35, 1024)[:, None]
    m = stufe(dreck, dreck + .7, fl + hoehe)[..., None] * .75
    a = a * (1 - m) + np.array([84, 62, 42]) * m
    Image.fromarray(a.clip(0, 255).astype(np.uint8)).save(T / f'{name}.jpg', quality=91)


def kleidung():
    # Trikot: u = Winkel (0,25 vorn, 0,75 hinten), v = Höhe (oben im Bild = Hals)
    G = 1024
    i = Image.new('RGB', (G, G), ORANGE)
    d = ImageDraw.Draw(i)
    for m in (0, 512, 1024):  # dunkle Seitenflächen
        d.polygon([(m - 130, G), (m - 60, 420), (m - 100, 0), (m + 100, 0), (m + 60, 420), (m + 130, G)], fill=DUNKEL)
    for m in (256, 768):  # schräge Streifen, wie eine Falllinie
        for k, f in enumerate((HELL, PETROL, DUNKEL)):
            y = 600 + k * 92
            d.polygon([(m - 205, y + 90), (m + 205, y - 70), (m + 205, y - 22), (m - 205, y + 138)], fill=f)
    d.rectangle([0, 0, G, 34], fill=DUNKEL)
    q = Image.new('L', (G, G))
    e = ImageDraw.Draw(q)
    e.text((768, 330), '17', font=schrift(250), fill=255, anchor='mm')
    e.text((256, 420), 'FALLLINIE', font=schrift(58), fill=255, anchor='mm')
    i.paste(Image.new('RGB', (G, G), DUNKEL), (0, 0), q.filter(ImageFilter.MaxFilter(13)))
    i.paste(Image.new('RGB', (G, G), HELL), (0, 0), q)
    stoff(i, 'trikot', 2.1)
    # Ärmel: oben im Bild = Schulter
    i = Image.new('RGB', (512, 512), ORANGE)
    d = ImageDraw.Draw(i)
    for k, f in enumerate((HELL, PETROL, DUNKEL)):
        d.polygon([(0, 214 + k * 34), (512, 150 + k * 34), (512, 172 + k * 34), (0, 236 + k * 34)], fill=f)
    d.rectangle([0, 385, 512, 512], fill=DUNKEL)
    d.rectangle([0, 372, 512, 385], fill=HELL)
    stoff(i, 'aermel', 1.9)
    i = Image.new('RGB', (512, 512), DUNKEL)
    d = ImageDraw.Draw(i)
    for m in (0, 256, 512):
        d.polygon([(m - 34, 0), (m + 34, 0), (m + 22, 512), (m - 22, 512)], fill=(38, 42, 48))
        d.line([(m - 34, 0), (m - 22, 512)], fill=ORANGE, width=6)
    stoff(i, 'hose', 1.5)


def helm():
    a = np.asarray(Image.open(M / 'helm_farbe.jpg').convert('RGB')).astype(float)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    hell = a.max(-1)
    gelb, blau = (g > 90) & (g > b * 1.8), (b > r * 1.35) & (b > 45)
    o = a.copy()
    o[gelb] = np.array(ORANGE) * (hell[gelb, None] / 235).clip(.35, 1.1)
    o[blau] = np.array(HELL) * (.55 + (hell[blau, None] - 45) / 260).clip(.4, 1.05)
    Image.fromarray(o.clip(0, 255).astype(np.uint8)).save(T / 'helm_farbe.jpg', quality=92)


def fahne():
    """Vier Felder untereinander: Startbanner, Zielbanner, Torfahne, Absperrband"""
    i = Image.new('RGB', (2048, 1024), ORANGE)
    d = ImageDraw.Draw(i)
    for k, (t, f, s) in enumerate((('START', PETROL, HELL), ('ZIEL', DUNKEL, HELL))):
        y = k * 256
        d.rectangle([0, y, 2048, y + 256], fill=f)
        d.rectangle([0, y, 2048, y + 16], fill=ORANGE)
        d.rectangle([0, y + 240, 2048, y + 256], fill=ORANGE)
        d.text((1024, y + 128), f'FALLLINIE  ·  {t}', font=schrift(136), fill=s, anchor='mm')
        if k:
            for x in (0, 1):
                for a in range(8):
                    for b in range(7):
                        d.rectangle([x * 1792 + a * 32, y + 16 + b * 32, x * 1792 + a * 32 + 32, y + 48 + b * 32], fill=HELL if (a + b) % 2 else DUNKEL)
    d.rectangle([0, 512, 2048, 768], fill=ORANGE)
    d.polygon([(0, 768), (0, 660), (2048, 560), (2048, 668)], fill=HELL)
    d.rectangle([0, 768, 2048, 1024], fill=HELL)  # Band rot-weiß
    for a in range(-1, 17):
        d.polygon([(a * 128, 1024), (a * 128 + 64, 1024), (a * 128 + 128, 768), (a * 128 + 64, 768)], fill=(196, 34, 24))
    i.save(T / 'fahne.jpg', quality=92)


def laub():
    """4 × 1 Blätter mit Deckung für die Partikel"""
    G = 128
    o = Image.new('RGBA', (4 * G, G), (0, 0, 0, 0))
    z = np.random.default_rng(3)
    for k, f in enumerate(((122, 82, 34), (150, 104, 38), (92, 74, 34), (112, 58, 26))):
        i = Image.new('RGBA', (G * 4, G * 4), (*f, 0))
        d = ImageDraw.Draw(i)
        pts = []
        for w in np.linspace(0, 2 * np.pi, 60, endpoint=False):
            r = (150 + 26 * np.sin(w * (5 + k)) + z.uniform(-6, 6)) * (.62 + .38 * abs(np.cos(w)))
            pts.append((256 + np.cos(w) * r * 1.25, 256 + np.sin(w) * r))
        d.polygon(pts, fill=(*f, 255))
        d.line([(60, 256), (450, 256)], fill=(int(f[0] * .6), int(f[1] * .6), int(f[2] * .6), 255), width=9)
        for q in range(120, 420, 44):
            for s in (-1, 1):
                d.line([(q, 256), (q + 46, 256 + s * 84)], fill=(int(f[0] * .75), int(f[1] * .75), int(f[2] * .75), 255), width=5)
        maske = Image.new('L', i.size)
        ImageDraw.Draw(maske).polygon(pts, fill=255)
        i.putalpha(maske)
        o.paste(i.resize((G, G), Image.LANCZOS), (k * G, 0))
    o.save(T / 'laub.png')


kleidung()
helm()
fahne()
laub()
print('fertig:', *sorted(p.name for p in T.glob('*.*g')))
