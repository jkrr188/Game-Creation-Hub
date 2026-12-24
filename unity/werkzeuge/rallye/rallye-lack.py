#!/usr/bin/env python3
"""Zeichnet die Bilder zum Rallye-Auto nach Assets/Spiele/rallye/Texturen/: Lackierung (Bogen siehe LACK in rallye-auto.py),
Schmutzmaske dazu, Instrumente, Ziffern, Scheibenschmutz, Streckenschilder. Alle Namen sind erfunden."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ZIEL = Path(__file__).resolve().parents[2] / 'GameCreationHub/Assets/Spiele/rallye/Texturen'
SCHRIFT = '/usr/share/fonts/opentype/inter/Inter-%s.otf'
WEISS, BLAU, GOLD, ROT, SCHWARZ = (238, 236, 228), (20, 58, 158), (240, 168, 32), (206, 40, 24), (18, 20, 25)
G, F = 2048, 2  # Größe, Überabtastung


def schrift(groesse, art='ExtraBoldItalic'):
    return ImageFont.truetype(SCHRIFT % art, int(groesse))


class Feld:
    """Zeichnet in Metern: u nach rechts im Bild, v nach oben. spiegel = v läuft im Bogen nach unten (Dach)"""

    def __init__(self, bild, d, x0, y0, s, oben):
        self.b, self.d, self.x0, self.y0, self.s, self.oben = bild, d, x0 * G * F, y0 * G * F, s * G * F, oben

    def p(self, u, v):
        return self.x0 + u * self.s, self.y0 + ((self.oben - v) if self.oben else v) * self.s

    def poly(self, farbe, *q):
        self.d.polygon([self.p(*a) for a in q], fill=farbe)

    def text(self, t, u, v, h, farbe, art='ExtraBoldItalic', dreh=0, neig=0):
        f = schrift(h * self.s * 1.38, art)
        l, o, r, n = f.getbbox(t)
        m = Image.new('L', (r - l + 8, n - o + 8))
        ImageDraw.Draw(m).text((4 - l, 4 - o), t, font=f, fill=255)
        if dreh:
            m = m.rotate(dreh, expand=True, resample=Image.BICUBIC)
        x, y = self.p(u, v)
        self.b.paste(farbe, (int(x - m.width / 2), int(y - m.height / 2)), m)


def lack():
    sys.path.insert(0, str(Path(__file__).parent))
    LACK = __import__('rallye-auto').LACK
    b = Image.new('RGB', (G * F, G * F), WEISS)
    d = ImageDraw.Draw(b)
    for k in (0, 1):  # Seiten; u zählt in Leserichtung. a = Meter ab Fahrzeugnase
        f = Feld(b, d, *LACK[k])
        A = (lambda a: a) if k == 0 else (lambda a: 4.1 - a)

        def band(farbe, *q):
            f.poly(farbe, *[(A(a), v) for a, v in q])

        # Blau zieht vom Schweller vorn schräg nach hinten hoch, davor Gold und Rot
        band(BLAU, (0, .15), (0, .52), (1.30, .56), (2.30, .98), (2.62, 1.55), (4.1, 1.55), (4.1, .15))
        band(WEISS, (0, .52), (1.30, .56), (2.30, .98), (2.62, 1.55), (2.56, 1.55), (2.24, 1.01), (1.27, .60), (0, .56))
        band(GOLD, (0, .56), (1.27, .60), (2.24, 1.01), (2.56, 1.55), (2.46, 1.55), (2.15, 1.05), (1.23, .665), (0, .625))
        band(ROT, (0, .640), (1.22, .68), (2.12, 1.065), (2.42, 1.55), (2.36, 1.55), (2.07, 1.09), (1.20, .715), (0, .675))
        band(WEISS, (4.1, .60), (3.05, .60), (2.95, .66), (4.1, .66))
        band(GOLD, (4.1, .515), (3.17, .515), (3.07, .575), (4.1, .575))
        # Startnummer auf der Tür
        m = 2.12
        f.poly(SCHWARZ, *[(A(a), v) for a, v in ((m - .31, .475), (m + .31, .475), (m + .31, .925), (m - .31, .925))])
        f.poly((250, 250, 246), *[(A(a), v) for a, v in ((m - .30, .485), (m + .30, .485), (m + .30, .815), (m - .30, .815))])
        f.text('PASS 17 RALLYE', A(m), .868, .050, GOLD)
        f.text('17', A(m), .650, .235, SCHWARZ, 'ExtraBold')
        f.text('VUK SPORT', A(3.42), .752, .085, WEISS)
        f.text('BURA', A(.62), .770, .085, BLAU)
        f.text('reifen', A(.62), .700, .035, SCHWARZ, 'BoldItalic')
        f.text('KARST ÖL', A(2.12), .40, .055, WEISS)
        f.text('J. VUK', A(2.35), 1.345, .040, WEISS, 'BoldItalic')
    f = Feld(b, d, *LACK[2])  # oben: u = Meter ab Nase, v = von rechts (−x) nach links; die Haube liest man von vorn, das Dach von hinten
    f.poly(BLAU, (2.62, 0), (4.1, 0), (4.1, 1.9), (2.62, 1.9))
    for v0, v1, c in ((.60, .74, BLAU), (.76, .80, GOLD), (1.16, 1.30, BLAU), (1.10, 1.14, GOLD)):
        f.poly(c, (0, v0), (2.62, v0), (2.62, v1), (0, v1))
    f.poly(ROT, (2.44, 0), (2.50, 0), (2.50, 1.9), (2.44, 1.9))
    f.poly(GOLD, (2.53, 0), (2.62, 0), (2.62, 1.9), (2.53, 1.9))
    f.text('VUK', .84, .95, .15, SCHWARZ, dreh=-90)
    f.text('17', 2.98, .95, .42, WEISS, 'ExtraBold', dreh=90)
    f = Feld(b, d, *LACK[3])  # vorn
    f.poly(BLAU, (0, 0), (1.9, 0), (1.9, .47), (0, .47))
    f.poly(GOLD, (0, .49), (1.9, .49), (1.9, .525), (0, .525))
    f.text('VUK 17', .95, .435, .045, WEISS)
    f = Feld(b, d, *LACK[4])  # hinten
    f.poly(BLAU, (0, 0), (1.9, 0), (1.9, 1.21), (0, 1.21))
    f.poly(GOLD, (0, .545), (1.9, .545), (1.9, .575), (0, .575))
    f.text('VUK SPORT', .95, .867, .061, WEISS)
    f.text('17 · PASS 17 RALLYE', .95, .455, .050, WEISS)
    b = b.resize((G, G), Image.LANCZOS)
    b.save(ZIEL / 'lack.png', optimize=True)

    # Schmutz: unten und hinter den Rädern dicht, nach oben Spritzer. 255 = bei wenig Dreck schon da
    r = np.random.default_rng(17)
    fein = sum(rausch(r, G, n) * a for n, a in ((24, .35), (80, .3), (300, .35)))
    spritz = np.zeros((G, G), np.float32)
    for _ in range(9000):
        x, y, q = r.integers(0, G), r.integers(0, G), r.exponential(1.6) + .8
        q = min(q, 9)
        n = int(np.ceil(q))
        y0, y1, x0, x1 = max(0, y - n), min(G, y + n + 1), max(0, x - n), min(G, x + n + 1)
        Y, X = np.mgrid[y0:y1, x0:x1]
        spritz[y0:y1, x0:x1] = np.maximum(spritz[y0:y1, x0:x1], np.clip(q - np.hypot(X - x, Y - y) + .5, 0, 1))
    o = np.zeros((G, G), np.float32)
    Y, X = np.mgrid[0:G, 0:G] / G
    for k, (x0, y0, s, oben) in enumerate(LACK):
        u, v = (X - x0) / s, (oben - (Y - y0) / s) if oben else (Y - y0) / s
        if k < 2:
            m = (Y >= y0) & (Y < y0 + 672 / 2048)
            a = u if k == 0 else 4.1 - u
            w = np.exp(-((v - .15) / .42) ** 2)
            for rad in (.77, 3.33):  # Fahne hinter jedem Rad
                h = np.clip((a - rad) / .25, 0, 1) * np.exp(-np.clip(a - rad, 0, 9) / .75)
                w = np.maximum(w, h * np.exp(-((v - .25) / .55) ** 2) * 1.05)
            w = np.maximum(w, .75 * np.clip((a - 3.3) / .8, 0, 1) * np.exp(-((v - .4) / .6) ** 2))
        elif k == 2:
            m = (Y >= y0) & (X < 1400 / 2048)
            w = .16 + .3 * np.clip((u - 3.2) / .8, 0, 1) + .12 * np.exp(-(u / .5) ** 2)
        else:
            m = (Y >= y0) & (X >= x0) & (Y < y0 + 352 / 2048)
            w = np.exp(-((v - .1) / (.45 if k == 3 else .95)) ** 2)
        q = np.clip(w * 1.05 + (fein - .5) * .9 * (w + .15) + spritz * .35 * (w + .15), 0, 1)
        o[m] = q[m]
    Image.fromarray((o * 255).astype(np.uint8)).resize((1024, 1024), Image.LANCZOS).save(ZIEL / 'schmutz.png', optimize=True)


def rausch(r, g, n):
    a = Image.fromarray(r.random((n, n)).astype(np.float32)).resize((g, g), Image.BICUBIC)
    return np.clip(np.asarray(a), 0, 1)


def instrumente():
    n = 512
    b = Image.new('RGB', (n, n), (9, 10, 12))
    d = ImageDraw.Draw(b)
    for u in range(0, 81):  # 0 … 8000 1/min über 270°
        w = np.radians(225 - u / 80 * 270)
        rot, gross = u >= 68, u % 10 == 0
        r0 = 196 if gross else 214 if u % 5 == 0 else 222
        c = (255, 60, 40) if rot else (240, 242, 240)
        d.line([(256 + np.cos(w) * r0, 256 - np.sin(w) * r0), (256 + np.cos(w) * 236, 256 - np.sin(w) * 236)], fill=c, width=8 if gross else 4)
        if gross:
            f = schrift(46, 'Bold')
            d.text((256 + np.cos(w) * 160, 256 - np.sin(w) * 160), str(u // 10), font=f, fill=c, anchor='mm')
    d.text((256, 330), '1/min × 1000', font=schrift(24, 'Bold'), fill=(150, 156, 160), anchor='mm')
    d.text((256, 190), 'VUK SPORT', font=schrift(26), fill=(240, 168, 32), anchor='mm')
    b.save(ZIEL / 'zifferblatt.png', optimize=True)
    b = Image.new('RGB', (512, 304), (6, 12, 14))
    d = ImageDraw.Draw(b)
    d.rectangle((8, 8, 503, 295), outline=(40, 62, 70), width=3)
    d.text((150, 262), 'km/h', font=schrift(34, 'Bold'), fill=(120, 170, 180), anchor='mm')
    d.text((416, 262), 'GANG', font=schrift(34, 'Bold'), fill=(120, 170, 180), anchor='mm')
    d.line((318, 24, 318, 280), fill=(40, 62, 70), width=3)
    d.text((40, 36), 'ÖL 4,2', font=schrift(28, 'Bold'), fill=(90, 200, 120), anchor='lm')
    d.text((180, 36), '88 °C', font=schrift(28, 'Bold'), fill=(90, 200, 120), anchor='lm')
    b.save(ZIEL / 'display.png', optimize=True)
    # 16 Felder: 0–9, R, N, leer …
    b = Image.new('RGB', (1024, 112), (6, 12, 14))
    d = ImageDraw.Draw(b)
    for i, t in enumerate('0123456789RN'):
        d.text((i * 64 + 32, 57), t, font=schrift(98, 'Bold'), fill=(226, 246, 250) if i < 10 else (255, 190, 60), anchor='mm')
    b.save(ZIEL / 'ziffern.png', optimize=True)
    b = Image.new('RGB', (512, 136), (8, 18, 10))
    d = ImageDraw.Draw(b)
    f = ImageFont.truetype('/usr/share/fonts/truetype/jetbrains-mono/JetBrainsMono-Bold.ttf', 76)
    d.text((26, 76), '02.45', font=f, fill=(130, 255, 160), anchor='lm')
    d.text((300, 76), '17.08', font=f, fill=(130, 255, 160), anchor='lm')
    d.text((26, 20), 'TRIP', font=schrift(20, 'Bold'), fill=(70, 150, 90), anchor='lm')
    d.text((300, 20), 'WP', font=schrift(20, 'Bold'), fill=(70, 150, 90), anchor='lm')
    b.save(ZIEL / 'trip.png', optimize=True)


def scheibe():
    """Frontscheibe: Deckung des Schmutzes. Zwei Wischer halten ihre Bögen frei, am Rand sammelt sich Dreck; oben Blendstreifen"""
    b, h = 1024, 512
    r = np.random.default_rng(3)
    Y, X = np.mgrid[0:h, 0:b].astype(np.float32)
    u, v = (X / b - .5) * 1.52, (1 - Y / h) * .62  # Meter auf der Scheibe
    frei = np.zeros((h, b), np.float32)
    for mx in (.10, -.55):  # Drehpunkte unten; Fahrer sieht +x links, im Bild ist u gespiegelt (siehe UV)
        q = np.hypot(u - mx, v + .03)
        w = np.degrees(np.arctan2(v + .03, u - mx))
        frei = np.maximum(frei, np.clip((.60 - q) / .012, 0, 1) * np.clip((q - .09) / .02, 0, 1) * np.clip((w - 4) / 3, 0, 1) * np.clip((172 - w) / 3, 0, 1))
    fein = np.asarray(Image.fromarray(r.random((64, 128)).astype(np.float32)).resize((b, h), Image.BICUBIC))
    korn = np.asarray(Image.fromarray(r.random((256, 512)).astype(np.float32)).resize((b, h), Image.BICUBIC))
    rand = np.exp(-np.minimum.reduce([X / b * 1.52, (1 - X / b) * 1.52, v, .62 - v]) / .07)
    a = (.26 + .20 * fein + .16 * korn + .40 * rand) * (1 - frei)
    q = np.hypot(u - .10, v + .03)
    a += np.exp(-((q - .605) / .010) ** 2) * .30 * fein + frei * (.020 + .02 * korn)
    m = Image.new('L', (b, h))
    d = ImageDraw.Draw(m)
    for _ in range(420):  # Spritzer und ein paar Fliegen
        x, y, g = r.integers(0, b), r.integers(0, h), r.exponential(.9) + .7
        d.ellipse((x - g, y - g, x + g, y + g), fill=int(r.integers(60, 170)))
    a = np.maximum(a, np.asarray(m.filter(ImageFilter.GaussianBlur(.6))) / 255 * .8)
    o = np.zeros((h, b, 4), np.uint8)
    o[..., :3] = 255
    o[..., 3] = np.clip(a, 0, .85) * 255
    Image.fromarray(o).save(ZIEL / 'scheibenschmutz.png', optimize=True)


def schilder():
    """Bogen 1024²: 0 Pfeil rechts, 1 Pfeil links (je 1/4), Banner Start/Ziel, Banden, Zuschauer-Absperrung"""
    b = Image.new('RGB', (1024, 1024), WEISS)
    d = ImageDraw.Draw(b)
    for k in (0, 1):  # Kurvenschild 256²
        x0 = k * 256
        d.rectangle((x0, 0, x0 + 255, 255), fill=ROT)
        for i in range(2):
            a = 40 + i * 92
            q = [(a, 30), (a + 44, 30), (a + 104, 128), (a + 44, 226), (a, 226), (a + 60, 128)]
            d.polygon([(x0 + (x if k == 0 else 255 - x), y) for x, y in q], fill=WEISS)
    d.rectangle((512, 0, 767, 255), fill=GOLD)  # Zuschauertafel
    d.text((640, 92), '17', font=schrift(130, 'ExtraBold'), fill=SCHWARZ, anchor='mm')
    d.text((640, 200), 'SPORT', font=schrift(56), fill=SCHWARZ, anchor='mm')
    for i in range(8):  # Absperrband 256 × 64, vier Zeilen übereinander
        d.polygon([(768 + i * 32, 0), (784 + i * 32, 0), (784 + i * 32, 255), (768 + i * 32, 255)], fill=ROT)
    for k, (t, bg, fg) in enumerate((('PASS 17   ·   START', SCHWARZ, GOLD), ('PASS 17   ·   ZIEL', SCHWARZ, WEISS))):
        d.rectangle((0, 256 + k * 128, 1023, 383 + k * 128), fill=bg)
        d.text((512, 322 + k * 128), t, font=schrift(92), fill=fg, anchor='mm')
        for i in range(64):
            d.rectangle((i * 16, 256 + k * 128 + (0 if i % 2 else 8), i * 16 + 15, 256 + k * 128 + (7 if i % 2 else 15)), fill=WEISS)
    for k, (t, bg, fg) in enumerate((('VUK SPORT', BLAU, WEISS), ('BURA REIFEN', GOLD, SCHWARZ), ('KARST ÖL', WEISS, ROT), ('KOZJI PASS', SCHWARZ, GOLD))):
        d.rectangle((0, 512 + k * 128, 1023, 639 + k * 128), fill=bg)
        for i in range(2):
            d.text((256 + i * 512, 578 + k * 128), t, font=schrift(66), fill=fg, anchor='mm')
    b.save(ZIEL / 'schilder.png', optimize=True)


if __name__ == '__main__':
    ZIEL.mkdir(parents=True, exist_ok=True)
    lack(), instrumente(), scheibe(), schilder()
