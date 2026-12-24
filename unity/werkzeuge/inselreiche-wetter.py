#!/usr/bin/env python3
"""Rechnet die Bilder für das Wetter über Inselreiche (Resources/InselWetter/*.bytes, Inhalt PNG, linear geladen).

Wolke.bytes   2x2 Wolkenballen: RG = Wölbung, B = Helligkeit im Inneren (Selbstschatten), A = Deckung
Rausch.bytes  nahtloses Rauschen: R = weich, G = ausgefranst, B = fein, A = Zellen
Symbole.bytes 3x2 Wetterzeichen als Abstandsfeld: Sonne, Regen, Frost / Sterne, Sturm, Nebel
Aufruf: python3 -I unity/werkzeuge/inselreiche-wetter.py   (numpy, scipy, pillow)
"""
import io, os
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

ZIEL = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'GameCreationHub', 'Assets', 'Spiele', 'inselreiche', 'Resources', 'InselWetter')
rng = np.random.default_rng(612)


def fbm(form, grund, abfall=.55, oktaven=5):
    """Nahtloses Rauschen aus weich gefiltertem Zufall."""
    y = np.zeros(form)
    for o in range(oktaven): x = nd.gaussian_filter(rng.normal(size=form), grund / 2 ** o, mode='wrap'); y += x / x.std() * abfall ** o
    return y / y.std()


def speichere(name, bild):
    p = io.BytesIO(); Image.fromarray(np.clip(bild * 255 + .5, 0, 255).astype(np.uint8)).save(p, 'PNG', optimize=True)
    with open(os.path.join(ZIEL, name + '.bytes'), 'wb') as f: f.write(p.getvalue())
    print(name, bild.shape, len(p.getvalue()) // 1024, 'KB')


def ballen(n=128, aus=512):
    z, y, x = np.mgrid[-1:1:n * 1j, -1:1:n * 1j, -1:1:n * 1j]; d = np.full((n,) * 3, -9.0)  # Haufen aus Kugeln, unten flacher
    for _ in range(17): c = rng.normal(0, .27, 3); c[1] = c[1] * .75; r = rng.uniform(.20, .40); d = np.maximum(d, 1 - np.sqrt((x - c[0]) ** 2 + (y - c[1]) ** 2 + (z - c[2]) ** 2) / r)
    dichte = np.clip((d * .9 + .30 * fbm((n,) * 3, 11, .6) * .55 - .02) * 3.2, 0, 1) * np.clip((1 - np.sqrt(x * x + y * y + z * z)) * 5, 0, 1); dichte = nd.gaussian_filter(dichte, .6)
    schritt = 2 / n; tau = np.cumsum(dichte, 0) * schritt * 9; durch = np.exp(-tau); beitrag = dichte * durch; a = 1 - durch[-1]
    tiefe = (beitrag * np.arange(n)[:, None, None]).sum(0) / (beitrag.sum(0) + 1e-6); gross = nd.gaussian_filter(dichte, 2.2); g = [(beitrag * -np.gradient(gross, axis=i)).sum(0) / (beitrag.sum(0) + 1e-6) for i in (2, 1, 0)]
    l = np.sqrt(sum(q * q for q in g)) + 5e-3; nx, ny = g[0] / l, g[1] / l
    oben = np.exp(-(np.cumsum(dichte[:, ::-1], 1)[:, ::-1]) * schritt * 2.2); innen = (beitrag * oben).sum(0) / (beitrag.sum(0) + 1e-6)  # Licht von oben durch den Ballen
    b = np.stack([nx * .5 + .5, ny * .5 + .5, innen, np.clip(a * 1.06, 0, 1)], -1); b = np.stack([nd.zoom(b[..., i], aus / n, order=1) for i in range(4)], -1); b[..., 0:3] = np.stack([nd.gaussian_filter(b[..., i], 2) for i in range(3)], -1)
    fein = fbm((aus, aus), 7, .6, 4); rand = 4 * b[..., 3] * (1 - b[..., 3]); b[..., 3] = np.clip(b[..., 3] + fein * .10 * rand, 0, 1); return b[::-1]


def zeichen(n=256):
    s = 4 * n; aus = np.zeros((2 * n, 3 * n))
    def neu(): i = Image.new('L', (s, s)); return i, ImageDraw.Draw(i)
    def linie(d, p, w): d.line([tuple(q) for q in p], 255, w, 'curve'); [d.ellipse((q[0] - w / 2, q[1] - w / 2, q[0] + w / 2, q[1] + w / 2), 255) for q in p]
    def wolke(d, cx, cy, g): [d.ellipse((cx + a * g - r * g, cy + b * g - r * g, cx + a * g + r * g, cy + b * g + r * g), 255) for a, b, r in ((-.55, .1, .38), (0, -.18, .52), (.55, .08, .40))]; d.rounded_rectangle((cx - .9 * g, cy, cx + .95 * g, cy + .48 * g), .24 * g, 255)
    c = s / 2; bilder = []
    i, d = neu(); r = s * .17; d.ellipse((c - r, c - r, c + r, c + r), 255)
    for k in range(12): w = k * np.pi / 6; a, b = s * .235, s * (.36 if k % 2 == 0 else .31); linie(d, [(c + a * np.cos(w), c + a * np.sin(w)), (c + b * np.cos(w), c + b * np.sin(w))], int(s * .032))
    bilder.append(i); i, d = neu(); wolke(d, c, s * .38, s * .30); [linie(d, [(c + q * s, s * (.62 + v)), (c + q * s - s * .05, s * (.76 + v))], int(s * .036)) for q, v in ((-.17, 0), (.02, .05), (.21, 0))]
    bilder.append(i); i, d = neu()
    for k in range(6):
        w = k * np.pi / 3 + np.pi / 6; u = np.array([np.cos(w), np.sin(w)]); m = np.array([c, c]); linie(d, [m, m + u * s * .36], int(s * .03))
        for q in (.17, .27):
            for v in (-1, 1): e = np.array([np.cos(w + v * .95), np.sin(w + v * .95)]); linie(d, [m + u * s * q, m + u * s * q + e * s * (.10 if q < .2 else .075)], int(s * .024))
    bilder.append(i); i, d = neu(); q = s * .27; d.ellipse((c - q - s * .05, c - q, c + q - s * .05, c + q), 255); d.ellipse((c - q + s * .09, c - q - s * .05, c + q + s * .09, c + q - s * .05), 0)
    for x, y, g in ((.66, .36, .085), (.74, .60, .05), (.55, .55, .04)): d.polygon([(s * (x + g * (1 if k % 2 == 0 else .36) * np.sin(k * np.pi / 4)), s * (y - g * (1 if k % 2 == 0 else .36) * np.cos(k * np.pi / 4))) for k in range(8)], 255)
    bilder.append(i); i, d = neu(); wolke(d, c, s * .34, s * .30); d.polygon([(s * x, s * y) for x, y in ((.54, .55), (.40, .75), (.495, .75), (.44, .92), (.62, .68), (.52, .68), (.60, .55))], 255)
    bilder.append(i); i, d = neu()
    for k, (a, b) in enumerate(((.20, .72), (.28, .82), (.16, .66), (.30, .78))): linie(d, [(s * x, s * (.30 + k * .13) + s * .022 * np.sin(x * 22 + k)) for x in np.linspace(a, b, 40)], int(s * .042))
    bilder.append(i)
    for k, b in enumerate(bilder): m = np.asarray(b) > 127; f = nd.distance_transform_edt(m) - nd.distance_transform_edt(~m); f = np.clip(.5 + f / (s * .16), 0, 1)[2::4, 2::4]; aus[(1 - k // 3) * n:(2 - k // 3) * n, k % 3 * n:(k % 3 + 1) * n] = f[::1]
    return aus


os.makedirs(ZIEL, exist_ok=True)
t = [ballen() for _ in range(4)]; w = np.vstack([np.hstack(t[:2]), np.hstack(t[2:])]); speichere('Wolke', w)
n = 512; norm = lambda x: np.clip(.5 + x * .2, 0, 1); grob = fbm((n, n), 46, .5, 6); pk = rng.uniform(0, n, (90, 2)); yy, xx = np.mgrid[0:n, 0:n]; zell = np.full((n, n), 1e9)
for p in pk: dx = np.abs(xx - p[0]); dy = np.abs(yy - p[1]); zell = np.minimum(zell, np.hypot(np.minimum(dx, n - dx), np.minimum(dy, n - dy)))
rot = np.stack([norm(grob), norm(-np.abs(fbm((n, n), 34, .6, 6)) * 1.6 + 1.2), norm(fbm((n, n), 9, .65, 4)), np.clip(zell / 50, 0, 1)], -1); speichere('Rausch', rot)
z = zeichen(); speichere('Symbole', z)
