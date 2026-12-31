#!/usr/bin/env python3
"""Dreck im Tuch der Werbebanner (nur numpy + Pillow, Vorlage ist Texturen/banden.jpg aus motocross-texturen.py).
banden_staub.jpg   ein Schleier am Saum und feine Spritzer: fast jedes Banner
banden_matsch.jpg  Schlammspritzer in weichen Fahnen, unten verkrustet. Die Schrift bleibt überall lesbar
pfuetze_saum.png   weicher, fransiger Fleck (nur Deckung): dunkler, nasser Rand um die Pfützen
Aufruf: python3 banden.py"""
import pathlib
import numpy as np
from PIL import Image, ImageFilter
T = pathlib.Path(__file__).resolve().parents[2] / 'GameCreationHub/Assets/Spiele/motocross/Texturen'
B, H = 2048, 512  # ein Motiv; vier liegen untereinander, je 3 × 0,85 m


def rausch(h, b, wx, wy, saat):
    """Weiches Rauschen mit wx × wy Wellen je Bild, Mittel 0, Streuung 1"""
    q = np.random.default_rng(saat)
    f, g = np.fft.fftfreq(h)[:, None] * h, np.fft.rfftfreq(b)[None] * b
    s = np.exp(-(g / wx) ** 2 - (f / wy) ** 2)
    s[0, 0] = 0
    a = np.fft.irfft2(np.fft.rfft2(q.standard_normal((h, b))) * s, (h, b))
    return a / a.std()


def stufe(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def spritzer(saat, n, hoch, gross):
    """Tropfen, die von unten schräg auf das Tuch schlagen: länglich, mit weichem Rand, unten dicht und oben vereinzelt"""
    q = np.random.default_rng(saat)
    o = np.zeros((H, B))
    franse = rausch(H, B, 260, 70, saat + 7) * .20 + rausch(H, B, 110, 30, saat + 8) * .16
    mitten = q.uniform(0, B, 9)  # jeder Wurf eines Hinterrads trifft als Fächer
    for _ in range(n):
        x = (q.choice(mitten) + q.normal(0, 190)) % B
        y = H * (1 - min(.98, q.exponential(hoch)))
        r = gross * (.30 + 1.9 * q.random() ** 9)
        w, lang = q.normal(.5 * np.sign(x - B / 2), .5), q.uniform(1, 1.9)
        m = int(r * lang * 1.6 + 3)
        x0, x1, y0, y1 = int(max(0, x - m)), int(min(B, x + m)), int(max(0, y - m)), int(min(H, y + m))
        if x1 <= x0 or y1 <= y0:
            continue
        Y, X = np.mgrid[y0:y1, x0:x1]
        a, b = (X - x) * np.sin(w) - (Y - y) * np.cos(w), (X - x) * np.cos(w) + (Y - y) * np.sin(w)
        d = np.hypot(a / (r * lang), b / r) + franse[y0:y1, x0:x1]
        feld = o[y0:y1, x0:x1]
        np.maximum(feld, stufe(1.1, .7, d) * q.uniform(.75, 1), out=feld)
    return o


def dreck(motiv, stark):
    hoch = np.linspace(1, 0, H)[:, None]  # 0 = Saum
    grob, fein = rausch(H, B, 9, 5, 11 + motiv), rausch(H, B, 90, 60, 21 + motiv)
    korn = rausch(H, B, 420, 200, 31 + motiv)
    # Schleier: getrocknetes Spritzwasser, läuft nach oben ohne Kante aus
    kante = (.13 + .30 * stark) * (1 + .45 * grob)
    m = (.35 + .40 * stark) * np.exp(-np.maximum(hoch, 0) / np.maximum(.03, kante)) * (1 + .22 * fein + .12 * korn)
    # Kruste nur dicht am Saum, ihr Rand löst sich in Körnern auf
    m = np.maximum(m, .88 * stark * stufe(-.35, .9, (.10 + .07 * grob - hoch) * 9 + .55 * fein + .35 * korn))
    s = spritzer(41 + motiv, int(400 + 3200 * stark), .10 + .17 * stark, 3 + 4 * stark)
    m = np.maximum(m, s * (.86 + .10 * korn))
    # In der Mitte, wo die Schrift steht, bleibt es dünner
    return np.clip(m * (1 - .35 * stufe(.30, .55, hoch)), 0, .93), fein, korn


def main():
    b = np.asarray(Image.open(T / 'banden.jpg').convert('RGB')).astype(float)
    for name, stark in (('banden_staub', .12), ('banden_matsch', .85)):
        o = b.copy()
        for k in range(4):
            m, fein, korn = dreck(k + (10 if stark > .5 else 0), stark)
            ton = np.array([112, 84, 60]) * (1 - .22 * m + .07 * fein + .08 * korn)[..., None]  # dick = dunkler
            f = o[k * H:(k + 1) * H]
            f[:] = f * (1 - m[..., None]) * (.97 - .05 * stark) + ton * m[..., None]
        Image.fromarray(o.clip(0, 255).astype(np.uint8)).save(T / f'{name}.jpg', quality=88)
    G = 512
    y, x = np.mgrid[0:G, 0:G] / (G / 2) - 1
    r = np.hypot(x, y) + .10 * rausch(G, G, 4, 4, 5) + .035 * rausch(G, G, 22, 22, 6)
    a = stufe(.95, .42, r) * stufe(1, .86, np.maximum(abs(x), abs(y)))
    Image.fromarray(np.dstack([np.full((G, G, 3), 255, np.uint8), (a * 255).astype(np.uint8)])).save(T / 'pfuetze_saum.png')


main()
