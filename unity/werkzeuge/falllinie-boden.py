#!/usr/bin/env python3
"""Aufkleber für den Waldweg der Falllinie, alles gerechnet (CC0): Reifenspuren, ausgefahrene Kehren, Nadelstreu.
Aufruf: python3 unity/werkzeuge/falllinie-boden.py   (braucht numpy, scipy, Pillow; rund 1,5 min)
spur_* und kehre_*: 4 × 4 m, 512 Bildpunkte je Meter, längs (u) nahtlos. Oben im Bild = v 1 = rechts vom Weg bzw. Kurvenaußenseite."""
import os
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter, zoom

ZIEL = os.path.join(os.path.dirname(__file__), '../GameCreationHub/Assets/Spiele/falllinie/Texturen')
N, METER = 2048, 4.0
JE = N / METER
rng = np.random.default_rng(512)
u = (np.arange(N) + .5) / N * METER                  # längs in m
quer = METER / 2 - (np.arange(N) + .5) / N * METER   # quer in m, oberste Zeile = +2
U, Q = np.meshgrid(u, quer)


def rausch(felder, saat, quer_felder=None):
    """Weiches Rauschen 0…1, längs nahtlos"""
    r = np.random.default_rng(saat)
    b = quer_felder or felder
    g = r.random((b + 3, felder))
    g = np.concatenate([g[:, -2:], g, g[:, :3]], 1)
    z = zoom(g, (N / b, N / felder), order=3)
    x = int(2 * N / felder)
    return np.clip(z[:N, x:x + N], 0, 1)


def weich(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def glocke(x, breit):
    return np.exp(-(x / breit) ** 2)


def bahn(mitte, wellen):
    """Seitlicher Verlauf einer Spur, nach 4 m wieder am Anfang"""
    y = np.full(N, mitte)
    for k, a, p in wellen:
        y += a * np.sin(2 * np.pi * k * u / METER + p)
    return y


def reifen(mitte, versatz, tief=1.0):
    """Abdruck eines 58 mm breiten Stollenreifens: (Höhe in m, Deckung 0…1)"""
    q = Q - mitte[None, :]
    lauf = METER / round(METER / .030)               # Stollen alle 3 cm, geht in 4 m glatt auf
    p = (U / lauf + versatz) % 1
    p2 = (p + .5) % 1
    mitte_st = (np.abs(np.abs(q) - .0085) < .0062) & (np.abs(p - .5) < .30)
    seite_st = (np.abs(np.abs(q) - .0245) < .0050) & (np.abs(p2 - .5) < .33)
    st = gaussian_filter((mitte_st | seite_st).astype(np.float32), 1.0, mode='wrap')
    bett = glocke(q, .033)
    rand = glocke(np.abs(q) - .040, .009)
    return tief * (-.0035 * bett - .0055 * st + .0028 * rand), np.clip(.35 * bett + .75 * st + .22 * rand, 0, 1), st


def normal(h, staerke=1.0):
    """Höhe in Metern → Normalenbild (OpenGL: Grün zeigt nach oben im Bild)"""
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2 * JE * staerke
    dy = np.gradient(h, axis=0) * JE * staerke
    n = np.dstack([-dx, dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return Image.fromarray(((n * .5 + .5) * 255 + .5).astype(np.uint8))


def farbbild(lin, alpha, stufen=3):
    """lineare Farbe → sRGB mit Deckung, leicht gerastert, damit das PNG klein bleibt"""
    s = np.where(lin <= .0031308, lin * 12.92, 1.055 * np.clip(lin, 1e-6, 1) ** (1 / 2.4) - .055)
    c = np.round(np.clip(s, 0, 1) * 255 / stufen) * stufen
    a = np.round(np.clip(alpha, 0, 1) * 255 / 4) * 4
    return Image.fromarray(np.dstack([np.clip(c, 0, 255), np.clip(a, 0, 255)]).astype(np.uint8), 'RGBA')


def ablegen(name, lin, alpha, h):
    farbbild(lin, alpha).save(f'{ZIEL}/{name}_farbe.png', optimize=True)
    normal(h).save(f'{ZIEL}/{name}_normal.jpg', quality=90)


ERDE = np.array([.100, .055, .0265])
korn = gaussian_filter(rng.random((N, N)), .9, mode='wrap')
korn = (korn - korn.mean()) / korn.std()
fleck = rausch(10, 3)


def spur():
    h = np.zeros((N, N))
    a = np.zeros((N, N))
    dunkel = np.zeros((N, N))
    # glatt gefahrene Mitte: wenig Deckung, damit der Boden darunter scharf bleibt
    linie = weich(1.05, .25, np.abs(Q + .10 * np.sin(2 * np.pi * U / METER)))
    a += .16 * linie * (.6 + .8 * fleck)
    spuren = [(.05, 1, .10, .3), (-.22, 1, .12, 2.1), (.31, 2, .06, 1.0), (-.52, 1, .15, 4.0), (.70, 1, .13, 5.2), (-.05, 2, .09, 3.3), (1.05, 1, .16, .9), (-.98, 1, .14, 2.7)]
    for i, (m, k, w, p) in enumerate(spuren):
        y = bahn(m, [(k, w, p), (k + 2, w * .15, p * 2)])
        dh, da, st = reifen(y, i * .37)
        da_sein = weich(.28, .55, rausch(5, 40 + i, 3)) * (1 if i < 4 else .7)
        h += dh * da_sein
        a = np.maximum(a, da * da_sein)
        dunkel = np.maximum(dunkel, st * da_sein)
    rand = weich(1.95, 1.45, np.abs(Q) + .22 * (rausch(16, 8) - .5))
    hell = (1 + .10 * korn) * (.90 + .30 * fleck) * (1 - .62 * dunkel)
    ablegen('wegspur', ERDE * hell[..., None], a * rand, h + korn * .0003 * linie)


def kehre():
    h = np.zeros((N, N))
    a = np.zeros((N, N))
    # Rinnen: innen eine flache, in der Mitte zwei tiefe, außen am Anlieger eine breite
    rinnen = [(-.88, .11, .012, 1, .030, .4), (-.16, .10, .034, 1, .035, 1.7), (.27, .075, .024, 1, .045, 2.2), (.92, .17, .022, 1, .030, 3.5)]
    grund = np.zeros((N, N))
    for i, (m, breit, tief, k, w, p) in enumerate(rinnen):
        y = bahn(m, [(k, w, p), (3, .008, p * 3)])
        q = Q - y[None, :]
        st = .30 + .70 * weich(.25, .65, rausch(5, 60 + i, 3)) * (.75 + .5 * rausch(24, 90 + i))
        h += st * (-tief * glocke(q, breit) + tief * .32 * glocke(np.abs(q) - breit * 1.8, breit * .75))
        grund = np.maximum(grund, st * glocke(q, breit * 1.1))
        a = np.maximum(a, st * (.62 * glocke(q, breit * 1.5) + .20 * glocke(np.abs(q) - breit * 1.8, breit * .7) * (.4 + 1.2 * rausch(40, 70 + i))))
    # Bremswellen: flache Querbuckel in der inneren Hälfte
    wellen = np.sin(2 * np.pi * 5 * U / METER + .8 * np.sin(Q * 2.1)) * weich(.2, -.4, Q) * weich(-1.7, -1.1, Q)
    h += .007 * wellen
    a = np.maximum(a, .22 * weich(1.5, .5, np.abs(Q)))
    for i, (m, w, p) in enumerate([(-.45, .16, .2), (.10, .13, 1.1), (.52, .17, 2.6), (.98, .12, 4.4)]):
        dh, da, st = reifen(bahn(m, [(1, w, p)]), i * .29, .8)
        sein = weich(.38, .62, rausch(5, 80 + i, 3))
        h += dh * sein
        a = np.maximum(a, da * sein * .7)
    # herausgeworfene Krümel zwischen den Rinnen
    k = np.zeros((N, N))
    bild = Image.new('L', (N, N))
    z = ImageDraw.Draw(bild)
    for _ in range(5200):
        x, y = rng.random() * N, N / 2 - (rng.normal(.25, .75)) * JE
        r = 1.2 + 4.5 * rng.random() ** 4
        z.ellipse([x - r, y - r * .8, x + r, y + r * .8], fill=int(110 + 145 * rng.random()))
    k = np.asarray(bild, float) / 255 * (1 - grund)
    kw = gaussian_filter(k, .8, mode='wrap')
    h += .006 * kw
    a = np.maximum(a, .75 * (kw > .25))
    rand = weich(1.95, 1.5, np.abs(Q) + .25 * (rausch(14, 9) - .5))
    # trockener Staub auf den Rändern: hell, damit die Kehre auch im Baumschatten lesbar bleibt
    staub = np.clip(weich(-.004, .012, h) + .5 * kw, 0, 1)
    hell = (1 + .10 * korn) * (.92 + .22 * fleck) * (1.10 + .42 * staub - .38 * grund)
    ablegen('kehre', ERDE * hell[..., None], a * rand, h)


def streu():
    """1,6 × 1,6 m: Fichtennadeln, kleine Zweige, Zapfenschuppen und Steinchen, nach außen lichter"""
    n, gross = 1024, 2
    m = n * gross
    je = m / 1.6
    farbe = Image.new('RGB', (m, m), (96, 66, 38))
    deck = Image.new('L', (m, m))
    hoch = Image.new('L', (m, m))
    f, d, o = ImageDraw.Draw(farbe), ImageDraw.Draw(deck), ImageDraw.Draw(hoch)
    r = np.random.default_rng(77)

    def ort():
        w, a = r.random() * 6.283, abs(r.normal(0, .45))
        return m / 2 + np.cos(w) * min(a, .72) * je, m / 2 + np.sin(w) * min(a, .72) * je

    def strich(x, y, w, lang, dick, c, hoehe, knick=.12):
        p, wi = [(x, y)], w
        for _ in range(4):
            wi += r.normal(0, knick)
            p.append((p[-1][0] + np.cos(wi) * lang * je / 4, p[-1][1] + np.sin(wi) * lang * je / 4))
        b = max(1, round(dick * je))
        for z, q in ((f, c), (d, 255), (o, hoehe)):
            z.line(p, fill=q, width=b, joint='curve')

    for _ in range(3400):
        t = r.random()
        c = tuple(int(v) for v in np.array([122, 78, 40]) * (.65 + .6 * t) + np.array([18, 26, 10]) * (r.random() < .12) * 2)
        strich(*ort(), r.random() * 6.283, .012 + .010 * r.random(), .0014, c, 110, .08)
    for _ in range(26):
        x, y, w, lang = *ort(), r.random() * 6.283, .05 + .13 * r.random()
        t = .7 + .5 * r.random()
        strich(x, y, w, lang, .004 + .004 * r.random(), (int(98 * t), int(76 * t), int(56 * t)), 230)
        strich(x + np.cos(w) * lang * je * .4, y + np.sin(w) * lang * je * .4, w + r.choice([-.7, .7]), lang * .4, .003, (int(92 * t), int(70 * t), int(50 * t)), 200)
    for _ in range(150):
        x, y = ort()
        a, t = (.003 + .006 * r.random()) * je, .7 + .7 * r.random()
        c = tuple(int(v * t) for v in ((120, 74, 44) if r.random() < .6 else (112, 106, 98)))
        for z, q in ((f, c), (d, 255), (o, 200)):
            z.ellipse([x - a, y - a * .7, x + a, y + a * .7], fill=q)
    klein = lambda b: b.resize((n, n), Image.LANCZOS)
    aussen = klein(deck)
    Image.merge('RGBA', (*klein(farbe).split(), aussen)).save(f'{ZIEL}/nadelstreu_farbe.png', optimize=True)
    global JE
    alt, JE = JE, n / 1.6
    normal(gaussian_filter(np.asarray(klein(hoch), float) / 255, .7) * .006).save(f'{ZIEL}/nadelstreu_normal.jpg', quality=88)
    JE = alt


if __name__ == '__main__':
    spur()
    kehre()
    streu()
