"""Lack des Buggys: abgeplatzte Schichten, mit dem Pinsel gemalte Nummer, Schweißnähte an den Rohrknoten, Öl am Motor."""
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.interpolate import make_interp_spline
from scipy.spatial import cKDTree

import boss_teile as bt
from einlesen import verschweisst
from gemeinsam import misch, rausch, stempel, stuecke, weich
from messen import kanten

GELB, TUERKIS, GRUND = (np.array(c) for c in ([.70, .47, .075], [.20, .42, .40], [.33, .21, .14]))
SECHS = [(.66, .97), (.42, .84), (.22, .56), (.16, .28), (.32, .05), (.60, .04), (.76, .24), (.66, .45), (.42, .50), (.22, .36)]


def nummer(keim=3):
    """„66“ mit breitem Pinsel: ungleich dick, Borstenspuren, zwei Nasen. 0..1"""
    r = np.random.default_rng(keim)
    b, h = 900, 760
    im = Image.new('L', (b, h), 0)
    d = ImageDraw.Draw(im)
    for k, (dx, gr, kipp) in enumerate(((40, 560, -.05), (440, 590, .06))):
        p = np.array(SECHS) + r.normal(0, .014, (len(SECHS), 2))
        q = make_interp_spline(np.linspace(0, 1, len(p)), p, k=3)(np.linspace(0, 1, 700))
        for i, (x, y) in enumerate(q):
            a = 46 + 9 * np.sin(i / 90 + k) - 14 * (i / 700) ** 3
            X, Y = dx + (x + y * kipp) * gr * .72, 640 - y * gr
            d.ellipse((X - a * 1.05, Y - a * .85, X + a * 1.05, Y + a * .85), fill=255)
        for x, l in ((r.uniform(.35, .5), r.uniform(50, 85)), (r.uniform(.55, .68), r.uniform(20, 50))):  # Nasen
            X = dx + x * gr * .72
            d.line((X, 640, X + 2, 660 + l), fill=255, width=9)
            d.ellipse((X - 6, 652 + l, X + 10, 670 + l), fill=255)
    a = np.asarray(im).astype(np.float32) / 255
    w = ndimage.gaussian_filter(r.normal(size=(h, b)), (5, 42))  # Borsten
    w = w / w.std()
    return np.clip(ndimage.gaussian_filter(a, 1.2) * (1 - .55 * weich(1.0, 2.0, w)), 0, 1)


def nahtpunkte(B, stueck):
    """Punkte auf den einspringenden Kanten des Rohrrahmens: dort stößt Rohr an Rohr → Ort, Lauf entlang der Naht"""
    l, _ = stuecke(B)
    q = B['P'][B['I'][l == stueck]]
    W, O = verschweisst(q)
    F = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
    F /= np.linalg.norm(F, axis=1)[:, None] + 1e-20
    E, K, *_ = kanten(W, F)
    m = q.mean(1)
    knick = np.arccos(np.clip((F[K[:, 0]] * F[K[:, 1]]).sum(1), -1, 1))
    hohl = (((m[K[:, 1]] - m[K[:, 0]]) * F[K[:, 0]]).sum(1) > 0) & (knick > np.radians(28))
    P, L = [], []
    for a, b in O[E[hohl]]:
        t = np.linspace(0, 1, max(2, int(np.linalg.norm(b - a) / .003)))[:, None]
        P.append(a + (b - a) * t), L.append(((a + (b - a) * t) @ ((b - a) / (np.linalg.norm(b - a) + 1e-9))))
    return np.concatenate(P), np.concatenate(L)


def lack(p, n, aussen):
    """Gelb über altem Türkis über Grundierung, großflächig abgeplatzt → Farbe, Höhe der Schicht, wo blankes Blech liegt"""
    X, y, z = -p[..., 0], p[..., 1], p[..., 2]
    grob, fein = rausch(p, .34, 3, 4), rausch(p, .045, 9, 4)
    ab = grob * .62 + fein * .38 + .10 * weich(.75, .40, y)  # unten mehr Steinschlag
    f = GELB * (.80 + .36 * rausch(p, .55, 12, 4))[..., None]
    f = misch(f, f * .55 + np.array([.34, .31, .24]), weich(.3, 1, n[..., 1]) * .55)  # oben von der Sonne ausgeblichen
    # mit der Rolle aufgetragenes Feld, darauf die Nummer: Haube, Seiten, Heck
    zahl, hell, schwarz = nummer(), np.array([.74, .70, .58]), np.array([.045, .042, .040])
    for u, v, wo, mu, mv, gr in ((-X, -z, n[..., 1] > .7, 0, -.56, .40), (z, y, n[..., 0] < -.5, .40, .665, .36), (-z, y, n[..., 0] > .5, -.40, .665, .36), (X, y, (n[..., 2] < -.45) & (y < .95), 0, .69, .30)):
        w = (rausch(p, .05, 17, 3) - .5) * .03
        feld = weich(gr * .66, gr * .64, np.abs(u - mu) + w) * weich(gr * .56, gr * .54, np.abs(v - mv) + w) * wo * aussen
        ab = ab - .085 * feld  # die Nummer wurde später aufgemalt und hält noch
        f = misch(f, hell * (.85 + .25 * rausch(p * [1, 6, 6], .3, 19, 3))[..., None], feld * weich(.20, .30, rausch(p, .12, 21, 3)))
        f = misch(f, schwarz, stempel(zahl, u + w * .2, v, mu, mv - gr * .03, gr * 1.18, gr) * wo * aussen)
    # schwarzer Pinselstrich über die Motorhaube zur Nase, Dach ebenso
    strich = weich(.056, .050, np.abs(np.abs(p[..., 0]) - .29 + .06 * weich(.4, 1.7, z)) + (rausch(p, .10, 23, 3) - .5) * .03) * (n[..., 1] > .5) * aussen * weich(.25, .40, rausch(p * [1, 1, .15], .06, 27, 2))
    f = misch(f, schwarz * 1.3, strich * .9)
    s1, s2, s3 = weich(.575, .580, ab), weich(.612, .617, ab), weich(.640, .650, ab)
    saum = weich(.557, .575, ab) * (1 - s1)
    f = misch(f, f * .72, saum)
    f = misch(f, TUERKIS * (.8 + .4 * fein)[..., None], s1)
    f = misch(f, GRUND * (.75 + .5 * fein)[..., None], s2)
    return f, 1.0 - .40 * s1 - .35 * s2 - .25 * s3, s3


def naehte(p, rahmen, punkte, lauf):
    """Abstand zur nächsten Naht und die Schuppen der Raupe"""
    d, i = cKDTree(punkte).query(p[rahmen], distance_upper_bound=.30)
    ok = np.isfinite(d)
    D, S = np.full(p.shape[:2], .30, np.float32), np.zeros(p.shape[:2], np.float32)
    s = np.zeros(len(d), np.float32)
    s[ok] = .5 + .5 * np.sin(lauf[i[ok]] * 2 * np.pi / .011)
    D[rahmen], S[rahmen] = np.where(ok, d, .30), s
    return D, S


def erhaben(normal, hoehe, staerke):
    """Höhe (in Bildpunkten) in die Normalkarte einrechnen"""
    g = hoehe.shape[0]
    a = np.asarray(normal.resize((g, g), Image.LANCZOS)).astype(np.float32) / 127.5 - 1
    dx, dy = (np.roll(hoehe, -1, 1) - np.roll(hoehe, 1, 1)) / 2, -(np.roll(hoehe, -1, 0) - np.roll(hoehe, 1, 0)) / 2
    a[..., 0] -= dx * staerke
    a[..., 1] -= dy * staerke
    a[..., 2] = np.maximum(a[..., 2], .2)
    a /= np.linalg.norm(a, axis=-1, keepdims=True)
    return Image.fromarray(np.clip((a + 1) * 127.5, 0, 255).astype(np.uint8))
