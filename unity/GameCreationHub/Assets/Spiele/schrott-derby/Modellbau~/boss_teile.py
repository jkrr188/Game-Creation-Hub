"""Anbauten des Boss-Trucks (Pritsche, Rahmen, Kabine innen), seine Flammen, dazu der Weg „bemaltes Bild → veredeln.py“ (auch für den Buggy)."""
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

from gemeinsam import LEHM, ROST, ab, dreiseitig, misch, rausch, weich  # noqa: F401
import veredeln
from formen import Netz, V, dreh


# ---------- Hin und her zwischen glb.py (v von oben) und formen.py (v von unten) ----------
def als_netz(name, netze, ort=(0, 0, 0)):
    n = Netz(name, ort)
    for t in netze:
        w, i = np.unique(t['I'], return_inverse=True)
        u = t['U'][w] % 1.0000001
        n.teile.setdefault(t['mat'], []).append((t['P'][w], t['N'][w], np.c_[u[:, 0], 1 - u[:, 1]], i.reshape(-1, 3)))
    return n


def als_teile(n, mat=None):
    aus = {}
    for m, q in n.teile.items():
        aus.setdefault(mat or m, []).extend(q)
    fertig = []
    for m, q in aus.items():
        v = np.cumsum([0] + [len(p) for p, *_ in q])
        P, N, U = (np.concatenate([x[k] for x in q]) for k in range(3))
        I = np.concatenate([x[3] + o for x, o in zip(q, v)])
        _, erst, neu = np.unique(np.round(np.c_[P * 2e4, N * 60, U * 2e4]).astype(np.int64), axis=0, return_index=True, return_inverse=True)  # gleiche Ecken verschmelzen: Beulen verformen jede Ecke zur Laufzeit
        fertig.append(dict(mat=m, P=P[erst], N=N[erst], U=np.c_[U[erst, 0], 1 - U[erst, 1]], I=neu.reshape(-1)[I]))
    return fertig


# ---------- Ort je Bildpunkt ----------
def orte(t, g, rand=8):
    """Ort, Normale, Nummer des Dreiecks je Bildpunkt (am Rand des Bogens vom Nachbarn) und wo überhaupt etwas liegt"""
    I = t['I']
    U = t['U'][I] % 1.0000001
    tri, ba = veredeln.raster(np.stack([U[..., 0], 1 - U[..., 1]], -1), g)
    da = tri >= 0
    weg, i = ndimage.distance_transform_edt(~da, return_indices=True)
    tri, ba = tri[i[0], i[1]], ba[i[0], i[1]]
    k = np.stack([1 - ba.sum(-1), ba[..., 0], ba[..., 1]], -1)
    f = lambda X: np.einsum('hwk,hwkc->hwc', k, X[I][tri].astype(np.float32))
    return f(t['P']).astype(np.float32), f(t['N']).astype(np.float32), tri, weg < rand


def rosten(farbe, rauh, metall, p, n, maske):
    """Echter Rost (Bild) dort, wo maske 1 ist, mit dunklem Saum"""
    r, rand = weich(.45, .60, maske), weich(.25, .5, maske)
    farbe = misch(farbe, farbe * .5 + np.array([.10, .05, .03]), rand * .7)
    farbe = misch(farbe, dreiseitig(ROST, p, n, .7) * np.array([.92, .80, .74]) * (.34 + .42 * rausch(p, .2, 9, 3))[..., None], r)
    return farbe, rauh + (.85 - rauh) * r, metall * (1 - r)


def ohne_verzerrte(netze, gruppe):
    """Dreiecke, deren Bildkoordinaten fast auf einem Strich liegen, als „rest“ führen: Sie werfen Schatten, verderben aber nicht das Maß der Spuren"""
    aus = []
    for n in netze:
        k = Netz(n.name, n.ort)
        for m, q in n.teile.items():
            if m not in gruppe:
                k.teile[m] = q
                continue
            for P, N, U, I in q:
                e = P[I]
                lu, lv = veredeln.rahmen(e, N[I], U[I])[2:]
                mass, a = np.sqrt(lu * lv), np.linalg.norm(np.cross(e[:, 1] - e[:, 0], e[:, 2] - e[:, 0]), axis=1)
                o = np.argsort(mass)
                gut = mass < 2.5 * mass[o][np.searchsorted(np.cumsum(a[o]), a.sum() / 2)]
                for name, w in ((m, gut), ('rest', ~gut)):
                    if w.any():
                        k.teile.setdefault(name, []).append((P, N, U, I[w]))
        aus.append(k)
    return aus


def altern_lassen(name, mat, netze, farbe, normal, ao, rauh, metall, regler, keim=1, art='lack', g=None, **mehr):
    """Bemaltes Bild als Grund, darüber die Gebrauchsspuren aus veredeln.py → Texturen/<name>_*"""
    g = g or farbe.shape[0]
    b8 = lambda a: Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
    with tempfile.TemporaryDirectory() as o:
        wege = {k: str(Path(o) / f'{k}.png') for k in ('farbe', 'arm', 'normal')}
        b8(farbe).save(wege['farbe'], compress_level=1)
        b8(np.stack([ao, rauh, metall], -1)).save(wege['arm'], compress_level=1)
        normal.save(wege['normal'], compress_level=1)
        r = veredeln.bilder(ohne_verzerrte(netze, [mat]), regler, g, keim, {mat: dict(art=art), 'glas': dict(art='glas')}, wahl={mat: wege}, gruppe=[mat], **mehr)
    schreiben(name, r, g)


def schreiben(name, r, g):
    m = r['maske'].astype(np.float32) / 255
    ab(name, r['farbe'].astype(np.float32) / 255, Image.fromarray(r['normal']), m[..., 1], 1 - m[..., 3], m[..., 0], g)


# ---------- Flammen ----------
def _zunge(bild, m, punkte, breit):
    """Geschwungene Zunge: dicker Bauch, spitz auslaufend"""
    p = np.array(punkte, float)
    k = np.linspace(0, 1, len(p))
    from scipy.interpolate import make_interp_spline
    t = np.linspace(0, 1, 420)
    q = make_interp_spline(k, p, k=min(3, len(p) - 1))(t)
    r = breit * np.clip((1 - t) ** .85 * (1 + .55 * np.sin(np.pi * np.clip(t * 1.5, 0, 1)) ** 2), .003, 9)
    from PIL import ImageDraw
    d = ImageDraw.Draw(bild)
    for (x, y), a in zip(q, r):
        x, y, a = x * m, bild.size[1] - y * m, a * m
        d.ellipse((x - a, y - a, x + a, y + a), fill=255)


def flammen(s, y, keim=1, breite=1.0, los=.66):
    """Flammen in der abgewickelten Kabine: s = Weg von der Mitte der Front um die Ecke nach hinten (m), y = Höhe. → Abstand zum Rand in m (innen +, außen −)"""
    m, W, H = 300, 4.8, 3.6
    im = Image.new('L', (int(W * m), int(H * m)), 0)
    r = np.random.default_rng(keim)
    hoehen = [.80, 1.12, 1.47, 1.84, 2.22, 2.62, 3.02, 3.34]
    lang = [2.3, 3.5, 2.8, 4.2, 3.1, 4.0, 2.9, 3.6]
    for h, l in zip(hoehen, lang):
        l = l * (.95 + .1 * r.random())
        b = (.108 + .035 * r.random()) * breite
        hub = (.15 + .08 * r.random()) * (1 if r.random() < .6 else -1)
        a = los - .30
        _zunge(im, m, [(a, h), (a + (l - a) * .28, h + hub * .55), (a + (l - a) * .55, h - hub * .55), (a + (l - a) * .8, h + hub * .35), (l, h + .16 + hub * .4)], b)
        if r.random() < .8:  # Nebenzunge
            x = a + (l - a) * (.30 + .12 * r.random())
            _zunge(im, m, [(x, h + .02), (x + .30, h + .10), (x + .55, h + .05), (x + .85, h + .19)], b * .42)
    F = np.asarray(im) > 127
    spalte = (np.arange(F.shape[1]) + .5) / m
    F = F | (spalte[None] < los - .12)
    weit = .035 * m  # Kehlen rund ausmalen (schließen)
    F = ndimage.distance_transform_edt(ndimage.distance_transform_edt(~F) < weit) >= weit
    D = (ndimage.distance_transform_edt(F) - ndimage.distance_transform_edt(~F)) / m
    return ndimage.map_coordinates(D.astype(np.float32), [(H - y) * m - .5, s * m - .5], order=1, mode='nearest')


def flammenlack(p, n, grund):
    """Handgemalt: dunkle Geisterflammen, darüber Gelb → Orange → Blutrot mit Zierlinie. Gibt Farbe und Deckung der Farbe zurück"""
    X, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
    s = X + np.maximum(3.30 - z, 0)
    w = lambda k, a, mass: (rausch(p, mass, k, 2) - .5) * a  # zittrige Hand
    s2, y2 = s + w(3, .05, .35), y + w(5, .05, .35)
    geist = flammen(np.maximum(s2 - .42, 0), y2 + .17, 8, .8)
    f = misch(grund, np.array([.20, .016, .014]) * (.75 + .5 * rausch(p, .3, 15, 3))[..., None], weich(-.004, .004, geist))
    f = misch(f, np.array([.34, .035, .02]), weich(.016, .010, np.abs(geist + .0)))
    d = flammen(s2, y2, 2)
    lauf = s + (y - 1.8) * .12 + w(7, .5, .6)
    rot, ora, gelb, hell = (np.array(c) for c in ([.56, .030, .018], [.84, .20, .015], [.93, .47, .025], [.97, .70, .16]))
    c = np.zeros_like(f) + hell
    c = misch(c, gelb, weich(.15, .60, lauf))
    c = misch(c, ora, weich(.75, 1.55, lauf))
    c = misch(c, rot, weich(1.75, 3.0, lauf))
    rand = weich(.085, .012, d)  # zum Rand hin mit der Spritzpistole dunkler
    c = misch(c, c * np.array([.86, .42, .28]), rand * .85)
    strich = rausch(p * np.array([1, 9, 1]), .5, 21, 3)  # Pinselzug nach hinten
    c = c * (.86 + .28 * strich)[..., None]
    f = misch(f, c, weich(-.003, .003, d))
    breit = .0075 + .004 * rausch(p, .25, 31, 2)
    f = misch(f, np.array([.90, .84, .66]), weich(breit + .003, breit - .003, np.abs(d)) * weich(.18, .30, rausch(p, .16, 33, 3)))
    return f


# ---------- Anbauten ----------
STOFFE = dict(rahmen=dict(farbe='#35302c', art='lack', glaette=.38), stahl=dict(farbe='#7d766d', art='metall', glaette=.48), holz=dict(farbe='#6b5642', art='holz'), leder=dict(farbe='#8a3c26', art='stoff', glaette=.34),
              gummi=dict(farbe='#1b1a19', art='gummi'), innen=dict(farbe='#2b2826', art='kunststoff', glaette=.3), rot=dict(farbe='#7c1c13', art='lack', glaette=.45), knochen=dict(farbe='#e0d5b8', art='kunststoff', glaette=.4))
Y = lambda a: dreh(0, a, 0)


def _schraube(n, ort, achse, r=.016, mat='stahl'):
    n.drehteil(mat, [(0, r), (r * .8, r), (r * 1.1, r * .7), (r * 1.1, 0)], ort, achse, 6, 30)


def _kette(n, a, b, tief, glied=.085, r=.0095, mat='stahl'):
    a, b = V(*a), V(*b)
    q = [a + (b - a) * t - V(0, 1, 0) * tief * 4 * t * (1 - t) for t in np.linspace(0, 1, 200)]
    weg = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
    zahl = int(weg[-1] / (glied * .68))
    for i in range(zahl):
        k = np.searchsorted(weg, (i + .5) * weg[-1] / zahl)
        m, d = q[k], q[min(k + 1, 199)] - q[max(k - 1, 0)]
        d = d / np.linalg.norm(d)
        h = np.cross(d, V(0, 0, 1)); h /= np.linalg.norm(h)
        h = h if i % 2 else np.cross(d, h)
        ring = []
        for w in np.arange(8) * np.pi / 4:
            mitte = m + d * np.cos(w) * glied * .5 + h * np.sin(w) * glied * .30
            aus = d * np.cos(w) + h * np.sin(w)
            quer = np.cross(d, h)
            ring.append([mitte + r * (np.cos(v) * aus + np.sin(v) * quer) for v in np.arange(4) * np.pi / 2])
        n.gitter(mat, ring, zu_u=True, zu_v=True, kante=80)


def heck():
    n = Netz('karosse')
    r = np.random.default_rng(4)
    # Längsträger als Doppel-T, Querträger, Knotenbleche
    for s in (-1, 1):
        for y, b, h in ((1.085, .15, .03), (1.22, .035, .26), (1.345, .15, .03)):
            n.kasten('rahmen', (s * .50, y, -2.12), (b, h, 3.22), .006, n=1)
        for z in np.linspace(-3.55, -.72, 6):
            n.kasten('rahmen', (s * .50, 1.215, z), (.13, .23, .025), .004, n=1)
            _schraube(n, (s * .545, 1.10, z + .07), (0, 1, 0)), _schraube(n, (s * .455, 1.10, z - .07), (0, 1, 0))
        # Randprofil der Pritsche mit Rungentaschen und Ösen
        n.kasten('rahmen', (s * 1.235, 1.445, -2.12), (.05, .15, 3.30), .008, n=2)
        n.kasten('stahl', (s * 1.262, 1.505, -2.12), (.03, .018, 3.28), .005, n=1)
        for z in np.linspace(-3.5, -.75, 7):
            n.kasten('rahmen', (s * 1.272, 1.44, z), (.045, .135, .11), .010, n=2)
            _schraube(n, (s * 1.292, 1.475, z), (s, 0, 0), .013), _schraube(n, (s * 1.292, 1.405, z), (s, 0, 0), .013)
        for z in (-3.27, -2.35, -1.43):
            n.rohr('stahl', [(s * 1.25, 1.385, z - .06), (s * 1.25, 1.325, z - .035), (s * 1.25, 1.325, z + .035), (s * 1.25, 1.385, z + .06)], .011, 6, rund=.03)
    for z in np.linspace(-3.62, -.62, 7):
        n.kasten('rahmen', (0, 1.40, z), (2.42, .085, .09), .008, n=1)
    # Bohlen, jede etwas anders
    b = 2.40 / 11
    for i in range(11):
        v, h = r.uniform(0, .03), r.uniform(-.004, .003)
        n.kasten('holz', (-1.20 + b * (i + .5), 1.478 + h, -2.12 + r.uniform(-.01, .01)), (b - .012 - r.uniform(0, .008), .05, 3.26 - v), .007, dreh(0, r.uniform(-.12, .12), r.uniform(-.5, .5)), 2)
        for z in (-3.62, -2.12, -.62):
            _schraube(n, (-1.20 + b * (i + .5), 1.500 + h, z), (0, 1, 0), .012)
    for z in (-3.755, -.485):
        n.kasten('rahmen', (0, 1.445, z), (2.50, .15, .045), .008, n=2)
    # Stoßbalken hinten, Zughaken, Ketten, Schmutzlappen
    n.kasten('rahmen', (0, .68, -3.80), (2.72, .30, .15), .030, n=3)
    n.kasten('stahl', (0, .80, -3.882), (2.60, .035, .02), .006, n=1)
    for s in (-1, 1):
        n.kasten('rahmen', (s * .485, .76, -3.66), (.16, .62, .20), .012, n=2)
        n.kasten('rahmen', (s * .485, .98, -3.755), (.20, .32, .03), .008, n=2)
        for y in (.88, 1.08):
            for x in (-.065, .065):
                _schraube(n, (s * .485 + x, y, -3.77), (0, 0, -1), .016)
        n.kasten('rot', (s * 1.36, .68, -3.80), (.05, .36, .19), .014, n=2)
        for x in (.80, 1.15):
            _schraube(n, (s * x, .62, -3.875), (0, 0, -1), .020)
        n.rohr('stahl', [(s * .78, .60, -3.86), (s * .78, .50, -3.885), (s * .86, .44, -3.885), (s * .94, .50, -3.885), (s * .94, .60, -3.86)], .020, 8, rund=.05)
        # Lappen leicht gebogen
        R = [[(s * x, y, -3.70 - .035 * np.sin((.92 - y) * 4) + .010 * np.sin(x * 9) + d) for x in np.linspace(.74, 1.62, 7)] for d, ys in ((0, np.linspace(.92, .20, 7)), (.014, np.linspace(.20, .92, 7))) for y in ys]
        n.gitter('gummi', R, zu_v=True)
        n.kasten('stahl', (s * 1.18, .24, -3.735), (.86, .05, .012), .004, n=1)
    _kette(n, (-.78, .52, -3.875), (-.10, .58, -3.875), .17)
    _kette(n, (.78, .52, -3.875), (.10, .58, -3.875), .13)
    n.kasten('stahl', (0, .68, -3.885), (.34, .34, .025), .010, n=2)
    for x in (-.13, .13):
        for y in (.55, .81):
            _schraube(n, (x, y, -3.895), (0, 0, -1), .020)
    n.rohr('stahl', [(0, .74, -3.86), (0, .745, -3.90), (0, .70, -3.90), (0, .60, -3.90), (.0, .60, -3.87)], [.045, .045, .04, .04, .03], 10, rund=.03)
    # Kopfwand hinter der Kabine: Rohrrahmen, Blech, Gitter, Streben nach hinten
    z = -.58
    for s in (-1, 1):
        n.rohr('rahmen', [(s * 1.02, 1.50, z), (s * 1.02, 2.72, z), (s * .80, 2.94, z), (0, 2.94, z)], .050, 10, rund=.10)
        n.rohr('rahmen', [(s * 1.02, 2.45, z), (s * 1.08, 1.53, -1.35)], .036, 8)
        n.kasten('stahl', (s * 1.02, 1.525, z), (.20, .03, .20), .006, n=1)
        for a in (-.07, .07):
            for c in (-.07, .07):
                _schraube(n, (s * 1.02 + a, 1.535, z + c), (0, 1, 0), .014)
    for y in (2.12, 2.50):
        n.rohr('rahmen', [(-1.02, y, z), (1.02, y, z)], .030, 8)
    for x in np.linspace(-.85, .85, 9):
        n.rohr('stahl', [(x, 2.12, z), (x, 2.92, z)], .013, 6)
    n.kasten('rot', (0, 1.81, z), (1.94, .58, .018), .006, n=1)
    for x in np.linspace(-.9, .9, 7):
        for y in (1.57, 2.06):
            _schraube(n, (x, y, z - .010), (0, 0, -1), .014), _schraube(n, (x, y, z + .010), (0, 0, 1), .014)
    for y, t in ((2.50, .24), (2.12, .20)):
        _kette(n, (-.95, y, z - .05), (.95, y, z - .05), t, .10, .011)
    return n


def kabine():
    """Innenraum: Boden, Rückwand, Himmel, zwei Sitze, Armaturen, Lenkrad und der Schrottkönig als Schatten hinter der Scheibe"""
    n = Netz('karosse')
    n.kasten('innen', (0, 1.335, 1.95), (2.66, .04, 2.05), .01, n=1)
    n.kasten('innen', (0, 2.18, .98), (2.66, 1.72, .05), .01, n=1)
    n.kasten('innen', (0, 3.055, 1.85), (2.60, .03, 1.75), .01, n=1)
    for i in range(6):  # gesteppte Rückwand
        for k in range(2):
            n.kasten('leder', (-1.08 + i * .432, 1.98 + k * .56, 1.03), (.415, .54, .07), .034, n=3)
    for s in (-1, 1):
        n.kasten('innen', (s * 1.325, 1.84, 2.0), (.035, 1.00, 1.95), .012, n=1)
        n.kasten('leder', (s * 1.30, 2.02, 2.05), (.05, .30, 1.0), .022, n=2)
        n.kasten('innen', (s * 1.335, 2.66, 1.36), (.025, .74, .74), .008, n=1)
        x = s * .62
        n.kasten('rahmen', (x, 1.50, 1.86), (.40, .30, .40), .02, n=1)
        n.kasten('leder', (x, 1.74, 1.90), (.60, .20, .60), .075, n=4)
        n.kasten('leder', (x, 2.16, 1.58), (.56, .74, .17), .075, dreh(-9, 0, 0), 4)
        for w in (-1, 1):
            n.kasten('leder', (x + w * .265, 2.13, 1.64), (.10, .62, .20), .045, dreh(-9, 0, 0), 3)
            n.kasten('leder', (x + w * .28, 1.80, 1.92), (.09, .17, .54), .040, n=3)
        n.kasten('leder', (x, 2.66, 1.50), (.34, .22, .13), .055, dreh(-9, 0, 0), 3)
    # Armaturenbrett mit Uhren, Haltegriff, Lenkrad links (glTF +x)
    n.loft('innen', [[(x, 1.55, 3.10), (x, 2.17, 3.12), (x, 2.22, 2.95), (x, 2.17, 2.74), (x, 1.98, 2.70), (x, 1.62, 2.86)] for x in (1.30, -1.30)], kante=30)
    for i, x in enumerate((.86, .68, .50, .32)):
        r = .055 if i in (1, 2) else .038
        n.drehteil('stahl', [(0, r + .010), (.014, r + .008), (.014, r), (.004, r)], (x, 2.085, 2.713), (0, .2, -1), 14)
        n.drehteil('knochen', [(.004, r), (.005, 0)], (x, 2.085, 2.713), (0, .2, -1), 14)
    a = V(0, .80, -.60)
    o, u = V(.60, 2.17, 2.52), V(1, 0, 0)
    w = np.cross(a, u)
    for k, r, dick in ((0, .235, .017),):
        n.gitter('gummi', [[o + (r + dick * np.cos(v)) * (np.cos(t) * u + np.sin(t) * w) + dick * np.sin(v) * a for v in np.arange(7) * 2 * np.pi / 7] for t in np.arange(26) * 2 * np.pi / 26], zu_u=True, zu_v=True, kante=80)
    for t in (.3, 2.84, 4.71):
        n.rohr('stahl', [o, o + .235 * (np.cos(t) * u + np.sin(t) * w)], .011, 6)
    n.rohr('innen', [o + a * .02, o - a * .45], [.045, .035], 10)
    n.rohr('stahl', [(.14, 1.35, 2.35), (.16, 1.85, 2.30), (.16, 1.97, 2.27)], .013, 7), n.drehteil('knochen', [(-.04, 0), (-.03, .032), (0, .042), (.03, .032), (.04, 0)], (.16, 1.99, 2.265), (0, 1, 0), 12)
    # Fahrer
    q = lambda y, b, t, z, x=.60: [(x + b * np.cos(v), y, z + t * np.sin(v)) for v in -np.arange(16) * 2 * np.pi / 16]
    n.loft('leder', [q(1.86, .20, .15, 1.86), q(2.10, .21, .15, 1.80), q(2.36, .255, .15, 1.76), q(2.47, .20, .12, 1.76), q(2.53, .08, .08, 1.78)], kante=70)
    n.drehteil('knochen', [(0, .075), (.05, .118), (.13, .137), (.20, .122), (.255, .07), (.27, 0)], (.60, 2.545, 1.80), (0, 1, .05), 18, 60)
    n.kasten('innen', (.60, 2.685, 1.905), (.20, .062, .075), .028, n=3)
    n.kasten('stahl', (.60, 2.60, 1.905), (.15, .085, .075), .030, n=3)
    for s in (-1, 1):
        sch, hand = V(.60 + s * .25, 2.38, 1.78), o + .225 * (s * .96 * u + .25 * w)
        n.rohr('leder', [sch, (sch + hand) / 2 + V(s * .10, -.15, -.02), hand], [.085, .065, .045], 10, rund=.1)
        n.drehteil('gummi', [(-.05, 0), (-.03, .042), (.02, .046), (.05, 0)], hand, (1, 0, 0), 10, 60)
        n.drehteil('rahmen', [(-.02, .13), (.03, .115), (.07, .06), (.08, 0)], sch + V(0, .02, 0), (s * .5, .85, 0), 12)
        for w2 in (0, .05):
            n.drehteil('stahl', [(0, .022), (.12, 0)], sch + V(s * (.03 + w2), .09 - w2 * .7, -.02 + w2), (s * .6, .8, 0), 6)
    return n
