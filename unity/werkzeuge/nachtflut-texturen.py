"""Himmel der Mondnacht, Wellen und Schaum für Nachtflut, komplett gerechnet (keine fremden Bilder).
Aufruf: python3 unity/werkzeuge/nachtflut-texturen.py  (numpy, scipy, Pillow)"""
import os
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, zoom

AUS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../GameCreationHub/Assets/Spiele/nachtflut/Texturen')
R = np.random.default_rng(12)


def stufe(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def kachel(n, felder, saat):
    """Weiches Rauschen 0…1 im Kreis: an allen Rändern nahtlos"""
    r = np.random.default_rng(saat).random((felder, felder))
    g = np.pad(r, 3, mode='wrap')
    z = zoom(g, n / felder, order=3)
    o = int(3 * n / felder)
    return np.clip(z[o:o + n, o:o + n], 0, 1)


def wolken(d, weite, saat, oktaven=6):
    """Rauschen auf der Himmelskuppel: Richtung auf eine hohe Ebene geworfen, damit die Wolken am Horizont flacher werden"""
    rng = np.random.default_rng(saat)
    y = np.maximum(d[..., 1], .02) + .10
    u, v = d[..., 0] / y * weite, d[..., 2] / y * weite * .6
    s, g, k = 0, 0, 1.0
    for _ in range(oktaven):
        t = rng.random((64, 64))
        i, j = np.floor(u).astype(int), np.floor(v).astype(int)
        a, b = u - i, v - j
        a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b)
        q = lambda x, z: t[z & 63, x & 63]
        s = s + k * ((q(i, j) * (1 - a) + q(i + 1, j) * a) * (1 - b) + (q(i, j + 1) * (1 - a) + q(i + 1, j + 1) * a) * b)
        g, k, u, v = g + k, k * .55, u * 2.03 + 9.1, v * 2.03 + 3.7
    return s / g


def schreibe_hdr(pfad, bild):
    """Radiance RGBE mit Lauflängen je Kanal (so liest es Stimmung.SonneImHimmel)"""
    h, w, _ = bild.shape
    m = bild.max(2)
    f, e = np.frexp(np.maximum(m, 1e-32))
    k = np.where(m > 1e-30, f * 256 / np.maximum(m, 1e-32), 0)
    p = np.concatenate([np.clip(bild * k[..., None], 0, 255), np.where(m > 1e-30, e + 128, 0)[..., None]], 2).astype(np.uint8)
    aus = bytearray(b'#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n' + f'-Y {h} +X {w}\n'.encode())
    for y in range(h):
        aus += bytes([2, 2, w >> 8, w & 255])
        for c in range(4):
            z = p[y, :, c]
            grenzen = np.flatnonzero(np.diff(z)) + 1
            von = np.concatenate([[0], grenzen])
            bis = np.concatenate([grenzen, [w]])
            lose = bytearray()

            def leere():
                for i in range(0, len(lose), 128):
                    s = lose[i:i + 128]
                    aus.append(len(s))
                    aus.extend(s)
                lose.clear()
            for a, b in zip(von, bis):
                n, v = int(b - a), int(z[a])
                if n < 4:
                    lose += bytes([v]) * n
                    continue
                leere()
                while n > 0:
                    s = min(127, n)
                    aus += bytes([128 + s, v])
                    n -= s
            leere()
    open(pfad, 'wb').write(aus)


def himmel(w=2048, mond_hoch=27.0):
    h = w // 2
    v, u = np.mgrid[0:h, 0:w]
    phi, th = (u + .5) / w * 2 * np.pi, (.5 - (v + .5) / h) * np.pi
    d = np.stack([np.sin(phi) * np.cos(th), np.sin(th), np.cos(phi) * np.cos(th)], -1)
    mh, mp = np.radians(mond_hoch), np.pi        # Mond in der Bildmitte
    mond = np.array([np.sin(mp) * np.cos(mh), np.sin(mh), np.cos(mp) * np.cos(mh)])
    nah = np.clip(d @ mond, -1, 1)
    winkel = np.degrees(np.arccos(nah))
    y = d[..., 1]
    # Grund: nachtblau, zum Horizont heller und grünlicher
    hor = np.exp(-np.maximum(y, 0) * 5.5)[..., None]
    f = np.array([.030, .052, .098]) * (1 - hor) + np.array([.075, .108, .128]) * hor
    # Sterne: wenige helle, viele schwache, am Horizont vom Dunst verschluckt
    st = np.zeros((h, w))
    n = 5200
    zf = R.random(n) ** 1.0
    sy = ((.5 - np.arcsin(zf) / np.pi) * h).astype(int)
    sx = (R.random(n) * w).astype(int)
    np.add.at(st, (np.clip(sy, 0, h - 1), sx), .05 + 1.6 * R.random(n) ** 9)
    st = gaussian_filter(st, .55, mode='wrap') * 2.6 * stufe(.05, .45, y)
    f = f + st[..., None] * np.array([.85, .93, 1.1])
    # Wolken: Fetzen, vor dem Mond hell gerändert
    c = wolken(d, 1.15, 4)
    fetzen = wolken(d, 3.4, 9, 4)
    dicht = stufe(.47, .74, c + (fetzen - .5) * .22) * stufe(-.01, .05, y)
    schein = np.exp(-winkel / 9) * 1.15 + np.exp(-winkel / 34) * .26
    rand = dicht * (1 - dicht) * 4
    wolke = np.array([.030, .042, .060]) * (.7 + .9 * fetzen[..., None]) + schein[..., None] * np.array([.62, .72, .84]) * (.16 + .84 * rand[..., None])
    f = f * (1 - dicht[..., None] * .93) + wolke * dicht[..., None]
    f = f + (np.exp(-winkel / 3.2) * .55 + np.exp(-winkel / 13) * .14)[..., None] * np.array([.75, .86, 1]) * (1 - .55 * dicht[..., None])
    scheibe = stufe(.62, .50, winkel)
    flecken = .72 + .28 * stufe(.35, .65, wolken(np.stack([d[..., 0] * 40, np.ones_like(y), (d[..., 1] - mond[1]) * 40], -1), 4, 21, 3))
    f = f * (1 - scheibe[..., None]) + (scheibe * flecken * (1 - .35 * dicht))[..., None] * np.array([24, 26, 28])
    # unter dem Horizont: dunkles Meer, damit Spiegelungen von unten nichts aufhellen
    unten = stufe(0, -.05, y)[..., None]
    f = f * (1 - unten) + np.array([.018, .028, .036]) * unten
    schreibe_hdr(f'{AUS}/himmel_mondnacht.hdr', f.astype(np.float64))
    Image.fromarray((np.clip(f * 2.2, 0, 1) ** (1 / 2.2) * 255).astype(np.uint8)).resize((1024, 512)).save('/tmp/himmel_mondnacht.jpg')


def wellen(n=1024):
    y, x = np.mgrid[0:n, 0:n] / n
    h = np.zeros((n, n))
    r = np.random.default_rng(5)
    for _ in range(90):
        k = r.integers(1, 26, 2) * np.array([1, 1]) * [1, r.choice([-1, 1])]
        l = np.hypot(*k)
        if l < 2 or abs(np.arctan2(k[0], k[1])) > 1.25 and r.random() < .7:
            continue
        p = 2 * np.pi * (k[0] * x + k[1] * y + r.random())
        h += (np.exp(np.sin(p)) - 1.27) * l ** -1.35
    h += (kachel(n, 64, 3) - .5) * .05
    h /= h.std()
    gx, gy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 5.5, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 5.5
    q = np.stack([-gx, gy, np.ones_like(h)], -1)
    q /= np.linalg.norm(q, axis=-1, keepdims=True)
    Image.fromarray(((q * .5 + .5) * 255).astype(np.uint8)).save(f'{AUS}/wellen_normal.png')


def schaum(b=1024, h=256):
    """Ein Auslaufen der Welle: oben (v = 1) die Schaumkante auf dem Sand, unten Schlieren im Wasser"""
    a = np.concatenate([kachel(b, 24, 1)[:h], ], 0)
    f = kachel(b, 90, 2)[:h]
    ff = kachel(b, 220, 6)[:h]
    v = np.linspace(1, 0, h)[:, None]
    kante = .80 + (kachel(b, 9, 8)[:1] - .5) * .22
    netz = 1 - np.abs(f - .5) * 2
    loch = stufe(.55, .95, netz * .72 + ff * .28)
    vorn = stufe(kante + .015, kante - .02, v) * np.exp(-np.maximum(kante - v, 0) * 13)
    schleier = stufe(kante, kante - .05, v) * stufe(0, .35, v) * loch * stufe(.35, .75, a)
    al = np.clip(vorn * (.55 + .6 * ff) + schleier * .62, 0, 1)
    c = np.clip(.80 + .2 * ff, 0, 1)
    Image.fromarray((np.stack([c * .93, c * .98, c, al], -1) * 255).astype(np.uint8), 'RGBA').save(f'{AUS}/schaum.png')


if __name__ == '__main__':
    os.makedirs(AUS, exist_ok=True)
    himmel()
    wellen()
    schaum()
