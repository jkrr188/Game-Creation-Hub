#!/usr/bin/env python3
"""Rechnet die Staubtexturen fürs Motocross (nur numpy + Pillow, keine fremden Bilder).
staub.png      1024², 4 × 4 Felder: jede Zeile eine Wolkenform, die sich über 4 Bilder auflöst.
               RG = Wölbung (Normale), B = Dicke, A = Deckung
krume.png      1024², 4 × 4 Felder wie staub.png: jede Zeile ein Schwarm feiner Krümel, der über 4 Bilder auseinanderfliegt
spritzer.png   512 × 128, 4 unscharfe Dreckspritzer fürs Visier (Farbe in RGB, Deckung in A)
Aufruf: python3 textur.py <Ordner>"""
import sys, numpy as np
from PIL import Image, ImageFilter
G = 256

def rausch(form, frei, saat):
    """Glattes 3D-Rauschen auf einem Gitter; form = (z, y, x), frei = Zellen je Achse"""
    r = np.random.default_rng(saat); g = r.random((frei[0] + 2, frei[1] + 2, frei[2] + 2)); o = []
    for n, f in zip(form, frei): p = np.linspace(0, f, n, endpoint=False); i = p.astype(int); t = p - i; o.append((i, t * t * t * (t * (t * 6 - 15) + 10)))
    (iz, tz), (iy, ty), (ix, tx) = o; tz, ty, tx = tz[:, None, None], ty[None, :, None], tx[None, None, :]
    def e(a, b, c): return g[np.ix_(iz + a, iy + b, ix + c)]
    def x(a, b): return e(a, b, 0) * (1 - tx) + e(a, b, 1) * tx
    def y(a): return x(a, 0) * (1 - ty) + x(a, 1) * ty
    return y(0) * (1 - tz) + y(1) * tz
def fbm(form, frei, saat, stufen=5):
    s, a, w = 0, 1, 0
    for k in range(stufen): s = s + a * rausch(form, (max(1, frei[0] * 2 ** min(k, 2)), frei[1] * 2 ** k, frei[2] * 2 ** k), saat + k); w += a; a *= .52
    return s / w
def weich(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def wolke(saat):
    """4 Bilder einer Form: erst fest geballt, dann größer, fransiger, dünner"""
    r = np.random.default_rng(saat); y, x = np.mgrid[0:G, 0:G] / (G / 2) - 1 + 1 / G; n = 4
    wx, wy = fbm((n, G, G), (1, 3, 3), saat + 10) - .5, fbm((n, G, G), (1, 3, 3), saat + 20) - .5; fein = fbm((n, G, G), (1, 5, 5), saat + 30, 6); aus = []
    ballen = [(r.uniform(-.38, .38), r.uniform(-.34, .34), r.uniform(.30, .56)) for _ in range(14)]
    for i in range(n):
        t = i / (n - 1); v = .60 + .45 * t; X, Y = x + wx[i] * v, y + wy[i] * v; d = 0
        for a, b, g in ballen: s = 1 + .15 * t; d = d + np.exp(-2.6 * ((X - a * s) ** 2 + (Y - b * s) ** 2) / (g * s) ** 2) * g * .42
        d = d * (.12 + 1.75 * weich(.24 + .05 * t, .80, fein[i])) * (1 - .22 * t); d *= weich(1, .60, np.hypot(x, y)); aus.append(d)
    return aus
def weichzeichnen(d, r):
    k = np.exp(-np.arange(-3 * r, 3 * r + 1) ** 2 / (2 * r * r)); k /= k.sum(); p = np.pad(d, 3 * r, mode='edge')
    p = np.apply_along_axis(lambda v: np.convolve(v, k, 'valid'), 0, p); return np.apply_along_axis(lambda v: np.convolve(v, k, 'valid'), 1, p)

def staub():
    b = np.zeros((4 * G, 4 * G, 4))
    for z in range(4):
        for s, d in enumerate(wolke(100 * (z + 1))):
            h = weichzeichnen(d, 3); gy, gx = np.gradient(h); st = 20; nx, ny = -gx * st, gy * st; l = np.sqrt(nx * nx + ny * ny + 1)
            f = b[z * G:(z + 1) * G, s * G:(s + 1) * G]; f[..., 0], f[..., 1] = nx / l * .5 + .5, ny / l * .5 + .5; f[..., 2] = np.clip(h * .62, 0, 1); f[..., 3] = 1 - np.exp(-weichzeichnen(d, 1) * 1.25)
    return Image.fromarray((np.clip(b, 0, 1) * 255 + .5).astype('uint8'), 'RGBA')

def krume():
    """Schwarm aus vielen Krümeln in einem Viereck: füllt die Fontäne zwischen den echten Klumpen, kostet aber nur ein Teilchen"""
    b = np.zeros((4 * G, 4 * G, 4)); b[..., :2] = .5
    for z in range(4):
        r = np.random.default_rng(300 + z); n = 170; w = r.uniform(0, 2 * np.pi, n); weit = r.random(n) ** .75; weit[:20] *= .4; gross = 1.1 + 4.6 * r.random(n) ** 5
        for s in range(4):
            f = b[z * G:(z + 1) * G, s * G:(s + 1) * G]; auf = .50 + .155 * s; duenn = r.random(n) < 1 - .13 * s
            for k in range(n):
                if not duenn[k]: continue
                R, q = gross[k], weit[k] * auf * G / 2 * .93; cx, cy = G / 2 + np.cos(w[k]) * q, G / 2 + np.sin(w[k]) * q * (.8 + .2 * np.sin(k)); m = int(R + 2)
                x0, y0 = int(max(0, cx - m)), int(max(0, cy - m)); Y, X = np.mgrid[y0:min(G, y0 + 2 * m + 2), x0:min(G, x0 + 2 * m + 2)]; dx, dy = (X - cx) / R, (Y - cy) / (R * (.7 + .3 * np.cos(k * 1.7))); d = np.hypot(dx, dy); a = np.clip((1 - d) * R + .5, 0, 1)
                t = f[y0:min(G, y0 + 2 * m + 2), x0:min(G, x0 + 2 * m + 2)]; vorn = a > t[..., 3]; t[..., 0][vorn] = np.clip(dx * .5 + .5, 0, 1)[vorn]; t[..., 1][vorn] = np.clip(-dy * .5 + .5, 0, 1)[vorn]; t[..., 2][vorn] = (.9 * a)[vorn]; t[..., 3] = np.maximum(t[..., 3], a)
    return Image.fromarray((np.clip(b, 0, 1) * 255 + .5).astype('uint8'), 'RGBA')

def spritzer():
    g = 128; b = np.zeros((g, 4 * g, 4)); y, x = np.mgrid[0:g, 0:g] / (g / 2) - 1
    for i in range(4):
        r = np.random.default_rng(40 + i); w = fbm((1, g, g), (1, 4, 4), 60 + i)[0] - .5; d = np.zeros((g, g))
        for k in range(1 + i * 2): a, q = (0, 0) if k == 0 else (r.uniform(-.55, .55), r.uniform(-.55, .55)); gr = r.uniform(.24, .34) if k == 0 else r.uniform(.05, .13); d = np.maximum(d, 1 - weich(gr * .55, gr * 1.35, np.hypot(x - a + w * .25, (y - q) * r.uniform(.8, 1.1) + w * .2)))
        d = weichzeichnen(d, 2) * weich(1, .8, np.maximum(abs(x), abs(y))); f = b[:, i * g:(i + 1) * g]; f[..., :3] = np.array([.23, .165, .11]) * (.75 + .6 * weichzeichnen(w + .5, 2))[..., None]; f[..., 3] = d
    return Image.fromarray((np.clip(b, 0, 1) * 255 + .5).astype('uint8'), 'RGBA')

if __name__ == '__main__':
    o = sys.argv[1]; krume().save(o + '/krume.png', optimize=True); staub().save(o + '/staub.png', optimize=True); spritzer().save(o + '/spritzer.png', optimize=True)
