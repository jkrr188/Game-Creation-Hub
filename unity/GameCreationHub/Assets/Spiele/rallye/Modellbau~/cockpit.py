#!/usr/bin/env python3
"""Cockpit des Vuk 17 Evo: Armaturenbrett, Käfig, Sitze, Schalter, Beifahrer. Achsen und feste Punkte: VERTRAG.md
python3 cockpit.py bilder → zifferblatt.png, display.png, trip.png, aufkleber.png
python3 cockpit.py probe  → sticht etwas durch Blech oder Scheiben?
python3 cockpit.py zahl   → Dreiecke je Baugruppe"""
import sys
from pathlib import Path

import numpy as np

sys.path[:0] = [str(Path(__file__).resolve().parent), str(Path(__file__).resolve().parents[3] / 'Basis/Modellbau~')]
from formen import Netz, V, dreh, einheit, lage  # noqa: E402

LENKRAD, NEIG = V(0.35, 0.945, 0.29), 20
TAFEL = V(0.35, 0.957, 0.438)
RK = 0.019  # Käfigrohr
BOGEN = 2048

# ---------- Aufkleberbogen: Name → (Breite, Höhe) in Bildpunkten ----------
SCHALTER = ('ZÜNDUNG', 'PUMPE 1', 'PUMPE 2', 'LÜFTER', 'LICHT', 'ZUSATZL.', 'WISCHER', 'WASCHEN', 'GEBLÄSE', 'SCHEIBE', 'INNEN', 'FUNK')
GROSS = {'oeldruck': (384, 384), 'oeltemp': (384, 384), 'wasser': (384, 384), 'uhr1': (384, 384), 'uhr2': (384, 384), 'notiz_l': (400, 560), 'notiz_r': (400, 560),
         'loescher': (400, 300), 'sicherung': (700, 90), 'schild': (420, 230), 'vuk': (420, 160), 'karst': (420, 130), 'bura': (420, 130), 'pass17': (420, 160), 'sprech': (360, 200),
         'gaenge': (200, 200), 'start': (190, 60), 'haupt': (300, 60), 'trip_rahmen': (620, 60), 'helm17': (200, 200), 'vorhinten': (230, 52), 'tafellicht': (230, 52), 'warn': (200, 180)}
FELDER = {**GROSS, **{f's{i}': (190, 52) for i in range(12)}}


def packe():
    x = y = zeile = 4
    zeile, o = 0, {}
    for n in sorted(FELDER, key=lambda k: -FELDER[k][1]):
        b, h = FELDER[n]
        if x + b + 8 > BOGEN:
            x, y, zeile = 4, y + zeile + 8, 0
        o[n], x, zeile = (x, y, b, h), x + b + 8, max(zeile, h)
    assert y + zeile < 1440
    # Große Flächen mit Gebrauchsspuren, fest im freien unteren Teil: So bleiben alle Felder darüber, wo sie sind
    return {**o, 'platte': (4, 1440, 960, 407), 'mitte': (972, 1440, 560, 514), 'tritt': (1540, 1440, 500, 514),
            'etikett': (4, 1855, 300, 90), 'band': (312, 1855, 330, 90), 'abnahme': (650, 1855, 200, 150)}


PLATZ = packe()


def tafel(n, mat, x, y, b, h, z, uv=(0, 0, 1, 1)):
    """Rechteck, das zum Fahrer (-z) zeigt; rechts im Bild = -x"""
    P = V((x + b / 2, y - h / 2, z), (x - b / 2, y - h / 2, z), (x - b / 2, y + h / 2, z), (x + b / 2, y + h / 2, z)).reshape(4, 3)
    u0, v0, u1, v1 = uv
    n.tri(mat, P, [(0, 1, 2), (0, 2, 3)], np.tile([0, 0, -1.0], (4, 1)), [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])


def feld_uv(name):
    x, y, b, h = PLATZ[name]
    return (x + 1) / BOGEN, 1 - (y + h - 1) / BOGEN, (x + b - 1) / BOGEN, 1 - (y + 1) / BOGEN


def kleber(n, name, x, y, b, z, h=None):
    """Aufkleber, Breite b in Metern, Höhe nach dem Bild"""
    _, _, w, k = PLATZ[name]
    tafel(n, 'aufkleber', x, y, b, h or b * k / w, z, feld_uv(name))


def rundbild(n, name, x, y, r, z):
    """rundes Zifferblatt"""
    u0, v0, u1, v1 = feld_uv(name)
    w = np.arange(28) * 2 * np.pi / 28
    P = np.vstack([[(x, y, z)], np.c_[x - np.cos(w) * r, y + np.sin(w) * r, np.full(28, z)]])
    k = np.vstack([[(0, 0)], np.c_[np.cos(w), np.sin(w)]]) * 0.5 + 0.5
    n.tri('aufkleber', P, [(0, 1 + i, 1 + (i + 1) % 28) for i in range(28)], np.tile([0, 0, -1.0], (29, 1)), np.c_[u0 + k[:, 0] * (u1 - u0), v0 + k[:, 1] * (v1 - v0)])


def blech(n, mat, poly, dicke, M=None):
    """Shapely-Vieleck (x, y) mit Löchern als Blech; M legt es in den Raum"""
    import trimesh
    t = trimesh.creation.extrude_polygon(poly, dicke, engine='earcut')
    with n.mit(np.eye(4) if M is None else M):
        n.tri(mat, np.asarray(t.vertices) - [0, 0, dicke / 2], t.faces, kante=30)


def blechbild(n, name, poly, dicke, M):
    """Blech wie oben, aber mit einem Feld des Aufkleberbogens über die ganze Fläche (zeigt nach -z)"""
    import trimesh
    t = trimesh.creation.extrude_polygon(poly, dicke, engine='earcut')
    P = (np.asarray(t.vertices) - [0, 0, dicke / 2])[np.asarray(t.faces)]
    N = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    gut = np.linalg.norm(N, axis=1) > 1e-12
    P, N = P[gut].reshape(-1, 3), np.repeat(N[gut] / np.linalg.norm(N[gut], axis=1, keepdims=True), 3, 0)
    x0, y0, x1, y1 = poly.bounds
    u0, v0, u1, v1 = feld_uv(name)
    with n.mit(M):
        n.tri('aufkleber', P, np.arange(len(P)), N, np.c_[u0 + (x1 - P[:, 0]) / (x1 - x0) * (u1 - u0), v0 + (P[:, 1] - y0) / (y1 - y0) * (v1 - v0)])


def rahmen(a, b, c):
    """Lage, deren x von a nach b zeigt und deren xy-Ebene c enthält"""
    a, b, c = V(*a), V(*b), V(*c)
    x = einheit(b - a)
    z = einheit(np.cross(x, c - a))
    return lage(a, np.c_[x, np.cross(z, x), z])


def rundeck(b, h, r, mx=0, my=0):
    from shapely.geometry import box
    return box(mx - b / 2 + r, my - h / 2 + r, mx + b / 2 - r, my + h / 2 - r).buffer(r, 4)


def kreis(x, y, r, n=5):
    from shapely.geometry import Point
    return Point(x, y).buffer(r, n)


def schraube(n, x, y, z, r=0.0042, mat='alu'):
    """Linsenkopf mit Innensechskant, zeigt nach -z"""
    n.drehteil(mat, [(0, r), (0.0015, r), (0.0026, r * 0.75), (0.0026, r * 0.42)], (x, y, z), (0, 0, -1), 10)
    n.drehteil('schwarz', [(0.0014, r * 0.45), (0.0014, 0)], (x, y, z), (0, 0, -1), 6)


def binder(n, p, d, r, mat='schwarz'):
    """Kabelbinder um p mit Achse d, mit Köpfchen"""
    n.drehteil(mat, [(-0.002, r), (-0.002, r + 0.0015), (0.002, r + 0.0015), (0.002, r)], p, d, 9)


def schelle(n, p, d, oben, r):
    """Alu-Rohrschelle mit Lasche und Schraube; oben = Flächennormale, auf der die Lasche liegt"""
    p, d, oben = V(*p), einheit(V(*d)), V(*oben)
    q = einheit(np.cross(d, oben))
    oben = np.cross(q, d)
    n.drehteil('alu', [(-0.005, r), (-0.005, r + 0.0013), (0.005, r + 0.0013), (0.005, r)], p, d, 10)
    f = p + q * (r + 0.006) - oben * (r - 0.0008)
    n.kasten('alu', f, (0.014, 0.0016, 0.010), 0, np.c_[q, oben, -np.cross(oben, q)], 0)
    n.drehteil('chromdunkel', [(0.0008, 0.0033), (0.0028, 0.0030), (0.0028, 0)], f + q * 0.001, oben, 6)


def gerundet(p, rund):
    """Mittellinie, wie Netz.rohr sie mit `rund` legt"""
    p, o = [V(*q) for q in p], [V(*p[0])]
    for i in range(1, len(p) - 1):
        a, b = p[i - 1] - p[i], p[i + 1] - p[i]
        k = min(rund, np.linalg.norm(a) * 0.45, np.linalg.norm(b) * 0.45)
        a, b = p[i] + einheit(a) * k, p[i] + einheit(b) * k
        o += [(1 - t) ** 2 * a + 2 * t * (1 - t) * p[i] + t * t * b for t in np.linspace(0, 1, 6)]
    return np.array(o + [p[-1]])


def wulst(n, bahn, ra, p, d, r, teile=32):
    """Geschuppte Schweißnaht dort, wo ein Rohr (ab p entlang d, Radius r) auf das Rohr um `bahn` (Radius ra) trifft"""
    d = einheit(V(*d))
    s = einheit(np.cross(d, V(0, 1, 0.01)))
    t = np.cross(d, s)
    A, B = bahn[:-1], np.diff(bahn, axis=0)
    l, w = np.linspace(-0.03, 0.07, 101), np.arange(teile) * 2 * np.pi / teile
    R = []
    for i, a in enumerate(w):
        e = np.cos(a) * s + np.sin(a) * t
        Q = V(*p) + e * r + d * l[:, None]
        f = np.clip(((Q[:, None] - A) * B).sum(2) / (B ** 2).sum(1), 0, 1)
        ab = np.linalg.norm(Q[:, None] - A - f[..., None] * B, axis=2).min(1)
        drin = np.flatnonzero(ab < ra + 0.0006)
        k = Q[drin[-1] if len(drin) else ab.argmin()]
        b = 0.0040 if i % 2 else 0.0028
        R.append([k + b * (np.cos(g) * e - np.sin(g) * d) for g in np.arange(6) * np.pi / 3])
    n.gitter('kaefig', R, zu_u=True, zu_v=True, kante=35)


def strang(n, punkte, r=0.006, mat='kabel', abstand=0.11, rund=0.05):
    n.rohr(mat, punkte, r, 8, rund=rund)
    for a, b in zip(punkte[:-1], punkte[1:]):
        a, b = V(*a), V(*b)
        l = np.linalg.norm(b - a)
        for t in np.arange(0.045, l - 0.03, abstand):
            binder(n, a + (b - a) * t / l, b - a, r)


def wendel(n, mat, a, b, r, dick, gaenge, haengt=0.0):
    """Spiralkabel, das zwischen a und b durchhängt"""
    a, b = V(*a), V(*b)
    t = np.linspace(0, 1, gaenge * 6 + 1)
    m = a + (b - a) * t[:, None] - V(0, 1, 0) * (4 * haengt * t * (1 - t))[:, None]
    d = einheit(b - a)
    q = einheit(np.cross(d, V(0, 1, 0.01)))
    h = np.cross(d, q)
    w = t * gaenge * 2 * np.pi
    n.rohr(mat, m + r * (np.cos(w)[:, None] * q + np.sin(w)[:, None] * h), dick, 4)


def kipper(c, x, y, hoch, farbe):
    c.drehteil('chromdunkel', [(0, 0.0078), (0.0035, 0.0078), (0.0035, 0.0052), (0.0075, 0.0046), (0.0075, 0)], (x, y, 0), (0, 0, -1), 6)
    s = 1 if hoch else -1
    c.rohr('chrom', [(x, y, -0.005), (x, y + s * 0.0062, -0.0175)], [0.0021, 0.0027], 8)
    c.rohr(farbe, [(x, y + s * 0.0056, -0.016), (x, y + s * 0.0103, -0.0265), (x, y + s * 0.0108, -0.0276)], [0.0033, 0.0040, 0.0022], 9)


def rundgeraet(c, name, x, y, r, tief=0.030):
    """Rundinstrument mit Chromring und Zeiger"""
    c.drehteil('schwarz', [(-tief, r + 0.001), (0.004, r + 0.0015), (0.0085, r), (0.0085, r - 0.0025), (0.003, r - 0.004)], (x, y, 0), (0, 0, -1), 28)
    c.drehteil('chromdunkel', [(0.0086, r - 0.0002), (0.0095, r - 0.001), (0.0086, r - 0.0026)], (x, y, 0), (0, 0, -1), 28, 80)
    rundbild(c, name, x, y, r - 0.0035, -0.0035)
    w = np.radians({'oeldruck': 100, 'oeltemp': 62, 'wasser': 78, 'uhr1': 60, 'uhr2': -35}[name])
    d, q = V(-np.cos(w), np.sin(w), 0), V(np.sin(w), np.cos(w), 0)
    m = V(x, y, -0.0052)
    c.tri('schalter_rot' if name[:3] != 'uhr' else 'schwarz', [m - d * r * 0.18 + q * 0.0009, m - d * r * 0.18 - q * 0.0009, m + d * r * 0.72], [(0, 1, 2), (0, 2, 1)], kante=10)
    c.drehteil('schwarz', [(0, 0.003), (0.0015, 0.0026), (0.0018, 0)], (x, y, -0.0048), (0, 0, -1), 10)


# ---------- Armaturenbrett ----------
def brett(c):
    """Beflocktes Brett mit umlaufender Nase; quer leicht gewölbt, vor dem Beifahrer zurückgesetzt"""
    q = [(0.850, 0.640), (0.850, 0.897), (0.800, 0.910), (0.70, 0.930), (0.60, 0.944), (0.545, 0.948), (0.520, 0.946), (0.505, 0.939), (0.496, 0.928), (0.494, 0.915), (0.500, 0.903),
         (0.512, 0.896), (0.530, 0.893), (0.540, 0.885), (0.552, 0.80), (0.585, 0.70), (0.625, 0.650), (0.640, 0.640)]
    R = []
    xs = np.r_[-0.722, -0.718, -0.71, np.linspace(-0.69, 0.69, 41), 0.71, 0.718, 0.722]
    for x in xs:
        t = 1 / (1 + np.exp((x + 0.17) / 0.028))
        vor, rand = 0.045 * t, max(0, abs(x) - 0.705) / 0.017
        k = 0.012 * (1 - (x / 0.72) ** 2)
        z0, y0 = 0.68, 0.80
        R.append([(x, y0 + (y + k * (y > 0.89) - y0) * (1 - 0.05 * rand ** 2), z0 + ((z + vor * (z < 0.66)) - z0) * (1 - 0.05 * rand ** 2)) for z, y in q])
    c.gitter('flock', np.asarray(R), zu_u=True, kante=42)
    for s, r in ((1, R[-1]), (-1, R[0])):
        P = np.vstack([r, np.mean(r, 0)])
        n = len(r)
        c.tri('flock', P, [(i, (i + 1) % n, n) if s > 0 else ((i + 1) % n, i, n) for i in range(n)], kante=20)
    # Entfrosterschlitze unter der Scheibe: dunkle Rahmen mit Lamellen
    for mx in (0.36, -0.36):
        R_ = np.array([[1, 0, 0], [0, 0.98, 0.17], [0, -0.17, 0.98]])
        c.kasten('kunststoff', (mx, 0.9235, 0.765), (0.50, 0.008, 0.046), 0.003, R_, 2)
        for i in range(26):
            c.kasten('schwarz', (mx - 0.228 + i * 0.01825, 0.928, 0.765), (0.0045, 0.005, 0.034), 0, R_, 0)
    # Keder an der Scheibe
    c.rohr('kunststoff', [(x, 0.904 + 0.012 * (1 - (x / 0.72) ** 2), 0.846) for x in np.linspace(-0.70, 0.70, 15)], 0.007, 8)
    # Kappnaht entlang der Nase
    for x in np.arange(-0.69, 0.69, 0.0125):
        if 0.155 < x < 0.545:
            continue
        t = 1 / (1 + np.exp((x + 0.17) / 0.028))
        y = 0.9605 + 0.012 * (1 - (x / 0.72) ** 2) - 0.012
        c.kasten('handschuh_grau', (x, y, 0.5465 + 0.045 * t), (0.0068, 0.0016, 0.0016), 0, None, 0)
    # Kohlefaserleiste auf der Nase, oben und unten mit Alukante, darauf Aufkleber
    vorn = lambda x: 0.4905 + 0.045 / (1 + np.exp((x + 0.17) / 0.028))
    hoch = lambda x: 0.012 * (1 - (x / 0.72) ** 2)
    for x0, x1, n in ((-0.700, 0.150, 23), (0.550, 0.690, 5)):
        xs = np.linspace(x0, x1, n)
        c.gitter('carbon', [[(x, y + hoch(x), vorn(x) + t) for y, t in ((0.901, 0.012), (0.901, 0), (0.935, 0), (0.935, 0.012))] for x in xs])
        for y in (0.901, 0.935):
            c.rohr('alu', [(x, y + hoch(x), vorn(x) + 0.0004) for x in xs], 0.0017, 6)
    for name, x, b in (('band', 0.070, 0.095), ('schild', -0.285, 0.053), ('pass17', -0.385, 0.076), ('karst', -0.492, 0.090), ('abnahme', -0.590, 0.040)):
        kleber(c, name, x, 0.918 + hoch(x), b, vorn(x) - 0.0012)
    for x in (0.132, 0.008, -0.235, -0.440, -0.640):
        schraube(c, x, 0.918 + hoch(x), vorn(x), 0.0036)
    # Kabel vom Wegstreckenzähler zur Hutze, mit Schellen auf dem Brett
    bahn = [V(-0.245, 0.967, 0.655), V(-0.130, 0.9635, 0.600), V(0.060, 0.9635, 0.588), V(0.165, 0.963, 0.600)]
    c.rohr('kabel', bahn, 0.0050, 8, rund=0.05)
    c.rohr('nabe', [p + V(0, -0.002, -0.0070) for p in bahn], 0.0022, 5, rund=0.05)
    for a, b, t in ((0, 1, 0.55), (1, 2, 0.35), (1, 2, 0.80)):
        schelle(c, bahn[a] + (bahn[b] - bahn[a]) * t, bahn[a] - bahn[b], (0, 1, 0), 0.0050)


def hutze(c):
    """Instrumentenhutze als Schale mit runder Lippe, dazu die Blendentafel"""
    x = TAFEL[0]

    def bogen(z, b, oben, unten=0.890):
        h, e, o = oben - unten, 3.6, []
        for w in np.linspace(0, np.pi, 33):
            k, s = np.cos(w), np.sin(w)
            o.append((x + np.sign(k) * abs(k) ** (2 / e) * b, unten + s ** (2 / e) * h, z + 0.018 * (1 - s)))
        return o
    lagen = [bogen(0.745, 0.196, 0.938), bogen(0.66, 0.196, 0.985), bogen(0.56, 0.195, 1.018), bogen(0.47, 0.1935, 1.034), bogen(0.408, 0.192, 1.040), bogen(0.399, 0.1905, 1.0385),
             bogen(0.3955, 0.187, 1.035), bogen(0.398, 0.1835, 1.0315), bogen(0.406, 0.182, 1.030), bogen(0.50, 0.180, 1.029)]
    lagen = np.asarray(lagen)[:, ::-1]
    c.gitter('flock', lagen[:4], kante=60), c.gitter('carbon', lagen[3:8], kante=60), c.gitter('flock', lagen[7:], kante=60)
    for i in range(3, 30):  # Kappnaht, wo der Flock auf die Kohlefaserlippe trifft
        p, d = (lagen[3][i] + lagen[3][i + 1]) / 2, einheit(lagen[3][i + 1] - lagen[3][i])
        m = einheit(V(-d[1], d[0], 0))
        c.kasten('handschuh_grau', p + m * np.sign(m @ (p - V(x, 0.95, p[2]))) * 0.0008 + V(0, 0, 0.004), (0.0070, 0.0016, 0.0016), 0, np.c_[d, np.cross(V(0, 0, 1), d), V(0, 0, 1)], 0)
    # Blendentafel: Kohlefaser mit Gebrauchsspuren auf einer Aluplatte, deren Kante rundum vorsteht
    with c.mit(lage(TAFEL, dreh(16))):
        blech(c, 'alu', rundeck(0.354, 0.150, 0.02, 0, -0.008), 0.003, lage((0, 0, 0.0070)))
        blechbild(c, 'platte', rundeck(0.347, 0.143, 0.0165, 0, -0.008), 0.003, lage((0, 0, 0.0045)))
        for s in (-1, 1):
            for y in (-0.068, 0.047):
                c.drehteil('chromdunkel', [(0, 0.0062), (0.0008, 0.0060), (0.0008, 0.0030)], (s * 0.1635, y, 0.003), (0, 0, -1), 12)
                schraube(c, s * 0.1635, y, 0.0024, 0.0042)
        tafel(c, 'zifferblatt', 0.088, -0.004, 0.118, 0.118, -0.0015)
        # Blende: breiter dunkler Ring, darin der helle Rand des Glases
        c.drehteil('chromdunkel', [(-0.002, 0.0680), (0.006, 0.0670), (0.0102, 0.0640), (0.0105, 0.0618)], (0.088, -0.004, 0.002), (0, 0, -1), 56)
        c.drehteil('chrom', [(0.0104, 0.0620), (0.0112, 0.0612), (0.0104, 0.0602)], (0.088, -0.004, 0.002), (0, 0, -1), 56, 80)
        c.drehteil('schwarz', [(0.0104, 0.0603), (0.0020, 0.0580)], (0.088, -0.004, 0.002), (0, 0, -1), 40)
        blech(c, 'schwarz', rundeck(0.164, 0.106, 0.008, -0.072, -0.006), 0.010, lage((0, 0, 0.0005)))
        tafel(c, 'display', -0.072, -0.006, 0.150, 0.0885, -0.0052)
        for s in (-1, 1):  # Rahmen ums Digitalfeld
            c.kasten('kunststoff', (-0.072 + s * 0.0785, -0.006, -0.005), (0.006, 0.102, 0.006), 0.002, None, 2)
            c.kasten('kunststoff', (-0.072, -0.006 + s * 0.048, -0.005), (0.162, 0.006, 0.006), 0.002, None, 2)
        for i, m in enumerate(('schalter_rot', 'schalter_gelb', 'schalter_gruen')):
            c.drehteil('chromdunkel', [(0, 0.0042), (0.003, 0.0038), (0.003, 0.003)], (0.0135, 0.026 - i * 0.030, 0.003), (0, 0, -1), 12)
            c.drehteil(m, [(0, 0.003), (0.0032, 0.0026), (0.0044, 0)], (0.0135, 0.026 - i * 0.030, 0.003), (0, 0, -1), 10, 80)
    # Lenksäule mit Verkleidung und Hebeln
    c.rohr('schwarz', [LENKRAD + V(0, -0.012, 0.034), LENKRAD + V(0, -0.10, 0.28)], [0.024, 0.030], 16)
    c.kasten('kunststoff', LENKRAD + V(0, -0.050, 0.142), (0.088, 0.070, 0.10), 0.02, dreh(NEIG), 4)
    for s, m in ((1, 'schwarz'), (-1, 'schwarz')):
        a = LENKRAD + V(0, -0.078, 0.120)
        c.rohr('chromdunkel', [a, a + V(s * 0.085, 0.004, -0.008)], 0.0042, 8)
        c.rohr(m, [a + V(s * 0.078, 0.004, -0.007), a + V(s * 0.125, 0.006, -0.012)], [0.006, 0.0075], 10)


def mitte(c):
    """Schalttafel: Instrumente, Kippschalter mit Schildern, Automaten, Anlasser, Hauptschalter"""
    from shapely.geometry import Polygon
    with c.mit(lage((0.0, 0.797, 0.474), dreh(22))):
        p = rundeck(0.318, 0.292, 0.022)
        blech(c, 'kunststoff', p.buffer(0.004), 0.05, lage((0, 0, 0.030)))
        blech(c, 'alu', p, 0.002, lage((0, 0, 0.0040)))
        blechbild(c, 'mitte', rundeck(0.312, 0.286, 0.019), 0.003, lage((0, 0, 0.0015)))
        for s in (-1, 1):
            for y in (-0.132, 0.0, 0.132):
                schraube(c, s * 0.147, y, 0)
        for i, n in enumerate(('oeldruck', 'oeltemp', 'wasser')):
            rundgeraet(c, n, 0.094 - i * 0.094, 0.091, 0.041)
        k = 0
        for j in range(2):
            y = 0.014 - j * 0.058
            c.kasten('alu', (0, y + 0.002, -0.0012), (0.284, 0.049, 0.0024), 0.001, None, 1)
            for i in range(6):
                x = 0.1175 - i * 0.047
                kipper(c, x, y + 0.007, (i * 5 + j * 3) % 4 != 1, ['schalter_rot', 'schwarz', 'schwarz', 'schalter_gelb', 'schwarz', 'schwarz'][(i + j * 3) % 6])
                kleber(c, f's{k}', x, y - 0.0145, 0.040, -0.0028)
                k += 1
            for i in range(7):  # Bügel zwischen den Schaltern
                x = 0.141 - i * 0.047
                c.rohr('chrom', [(x, y - 0.012, -0.002), (x, y - 0.010, -0.021), (x, y + 0.022, -0.021), (x, y + 0.024, -0.002)], 0.0020, 5, rund=0.007)
        for x, y in ((0.1175, 0.014), (-0.1175, -0.044)):  # rote Klappen über Zündung und Funk, offen
            with c.mit(lage((x, y + 0.0235, -0.004), dreh(-62))):
                c.kasten('schalter_rot', (0, -0.016, -0.0125), (0.0200, 0.033, 0.0020), 0.0008, None, 1)
                for s in (-1, 1):
                    c.kasten('schalter_rot', (s * 0.0092, -0.015, -0.0065), (0.0018, 0.031, 0.013), 0, None, 0)
                c.drehteil('chromdunkel', [(-0.0125, 0), (-0.0125, 0.0022), (0.0125, 0.0022), (0.0125, 0)], (0, 0, 0), (1, 0, 0), 6)
        for i in range(5):  # Automaten mit weißem Ring
            x = 0.126 - i * 0.022
            c.drehteil('schwarz', [(0, 0.0085), (0.004, 0.008), (0.004, 0.005), (0.012, 0.005), (0.013, 0.0038), (0.013, 0)], (x, -0.094, 0), (0, 0, -1), 14)
            c.drehteil('handschuh_grau', [(0.0085, 0.0052), (0.0100, 0.0052)], (x, -0.094, 0), (0, 0, -1), 14)
        kleber(c, 'sicherung', 0.082, -0.1155, 0.115, -0.0004)
        # Anlasser
        c.drehteil('chromdunkel', [(0, 0.017), (0.004, 0.016), (0.006, 0.0135), (0.003, 0.0125)], (-0.012, -0.096, 0), (0, 0, -1), 24)
        c.drehteil('schalter_gruen', [(0.002, 0.0122), (0.008, 0.0118), (0.0095, 0.010), (0.009, 0)], (-0.012, -0.096, 0), (0, 0, -1), 20)
        kleber(c, 'start', -0.012, -0.125, 0.036, -0.0004)
        # Hauptschalter rot, mit Griff
        c.drehteil('chromdunkel', [(0, 0.021), (0.003, 0.020), (0.003, 0.014), (0.010, 0.013), (0.010, 0)], (-0.085, -0.093, 0), (0, 0, -1), 24)
        c.kasten('schalter_rot', (-0.085, -0.093, -0.016), (0.011, 0.043, 0.014), 0.004, dreh(0, 0, 38))
        kleber(c, 'haupt', -0.085, -0.125, 0.060, -0.0004)
    # Strebe zwischen Schalttafel und Tunnel
    for s in (-1, 1):
        blech(c, 'carbon', Polygon([(0.60, 0.44), (0.60, 0.80), (0.535, 0.80), (0.565, 0.665), (0.40, 0.44)]).buffer(-0.004).buffer(0.004), 0.004,
              lage((s * 0.128, 0, 0), np.array([[0, 0, 1], [0, 1, 0], [1, 0, 0]], float)))


def beifahrerseite(c):
    """Wegstreckenzähler, Stoppuhren, Sicherungskasten, Leselampe, Sprechanlage"""
    from shapely.geometry import box
    with c.mit(lage((-0.37, 0.994, 0.625), dreh(12))):
        c.kasten('schwarz', (0, 0, 0.035), (0.262, 0.086, 0.07), 0.007)
        blech(c, 'alu', rundeck(0.258, 0.082, 0.006), 0.003, lage((0, 0, -0.0015)))
        blech(c, 'schwarz', rundeck(0.236, 0.050, 0.004, 0, 0.010), 0.004, lage((0, 0, -0.0022)))
        tafel(c, 'trip', 0, 0.010, 0.228, 0.0455, -0.0044)
        for i in range(6):
            c.drehteil('schwarz' if i not in (0, 5) else 'schalter_rot', [(0, 0.0062), (0.005, 0.0058), (0.006, 0)], (0.100 - i * 0.026, -0.0275, -0.003), (0, 0, -1), 14)
        c.drehteil('chromdunkel', [(0, 0.0095), (0.010, 0.009), (0.011, 0.0075), (0.011, 0)], (-0.095, -0.0265, -0.003), (0, 0, -1), 18)
        for s in (-1, 1):
            schraube(c, s * 0.122, 0.034, -0.003, 0.003, 'chromdunkel')
            c.kasten('alu', (s * 0.135, -0.022, 0.045), (0.004, 0.05, 0.05), 0.0015, None, 1)
    # zwei Stoppuhren auf einer Platte daneben
    with c.mit(lage((-0.590, 0.992, 0.632), dreh(12, 10))):
        c.kasten('carbon', (0, -0.004, 0.022), (0.132, 0.074, 0.010), 0.004)
        for s, n in ((1, 'uhr1'), (-1, 'uhr2')):
            rundgeraet(c, n, s * 0.032, 0, 0.029, 0.014)
            c.drehteil('chrom', [(0, 0.0035), (0.008, 0.0035), (0.009, 0.0045), (0.012, 0.0045), (0.012, 0)], (s * 0.032, 0.030, 0.004), (0, 1, 0), 10)
    # Leselampe auf Schwanenhals, an der rechten A-Säule geklemmt: verdeckt dem Fahrer keine Anzeige
    an = V(-0.651, 1.048, 0.585)
    c.drehteil('schwarz', [(-0.014, RK), (-0.014, RK + 0.003), (0.014, RK + 0.003), (0.014, RK)], an, (0.045, 0.175, -0.163), 16)
    hals = [an + V(0.018, 0, -0.016), an + V(0.060, 0.045, -0.050), an + V(0.085, 0.060, -0.140), an + V(0.115, 0.010, -0.200)]
    c.rohr('chromdunkel', hals, 0.0048, 8, rund=0.05)
    for a, b in zip(hals[:-1], hals[1:]):
        a, b = V(*a), V(*b)
        for t in np.linspace(0.3, 0.7, 6):
            c.drehteil('schwarz', [(-0.0016, 0.0048), (0, 0.0056), (0.0016, 0.0048)], a + (b - a) * t, b - a, 8)
    kopf, ri = hals[-1] + V(-0.004, 0.006, 0.008), V(0.45, -0.60, -0.62)
    c.drehteil('schwarz', [(0, 0.006), (0.006, 0.013), (0.030, 0.0165), (0.044, 0.0175), (0.044, 0.015), (0.036, 0.013)], kopf, ri, 18)
    c.drehteil('handschuh_grau', [(0.037, 0.013), (0.038, 0)], kopf, ri, 14)
    # Sicherungskasten in der Front: Platte, Stecksicherungen, Relais
    with c.mit(lage((-0.315, 0.795, 0.583), dreh(12))):
        blech(c, 'carbon', rundeck(0.262, 0.150, 0.010), 0.004)
        for s in (-1, 1):
            for y in (-0.064, 0.064):
                schraube(c, s * 0.121, y, -0.002, 0.0036)
        c.kasten('schwarz', (0.020, 0.030, -0.006), (0.185, 0.050, 0.010), 0.002, None, 1)
        for j in range(2):
            for i in range(10):
                c.kasten(['schalter_rot', 'schalter_gelb', 'nabe', 'schalter_gruen', 'handschuh_grau'][(i * 3 + j * 2) % 5], (0.103 - i * 0.0184, 0.041 - j * 0.022, -0.014), (0.0125, 0.0055, 0.009), 0.001, None, 1)
        kleber(c, 'sicherung', 0.020, -0.004, 0.175, -0.0024, 0.012)
        for i in range(5):
            c.kasten('schwarz' if i % 2 else 'handschuh_grau', (0.098 - i * 0.036, -0.036, -0.014), (0.028, 0.028, 0.024), 0.003, None, 1)
        kleber(c, 'warn', -0.098, 0.026, 0.040, -0.0024)
        c.drehteil('chromdunkel', [(0, 0.014), (0.004, 0.013), (0.004, 0.0095), (-0.01, 0.009)], (-0.100, -0.036, -0.002), (0, 0, -1), 18)
    with c.mit(lage((-0.572, 0.815, 0.580), dreh(12, 8))):  # Sprechanlage
        c.kasten('alu', (0, 0, 0), (0.135, 0.080, 0.044), 0.005)
        kleber(c, 'sprech', 0, 0.010, 0.095, -0.0225)
        for s in (-1, 1):
            c.drehteil('schwarz', [(0, 0.010), (0.010, 0.009), (0.011, 0)], (s * 0.050, -0.026, -0.022), (0, 0, -1), 14)
        for x in (-0.015, 0.015):
            c.drehteil('chromdunkel', [(0, 0.008), (0.006, 0.007), (0.006, 0)], (x, -0.027, -0.022), (0, 0, -1), 10)
            c.rohr('schwarz', [(x, -0.027, -0.026), (x, -0.027, -0.052), (x * 1.5, -0.060, -0.050)], 0.0045, 8, rund=0.015)
    # Kabelbaum unter dem Brett
    strang(c, [(0.10, 0.655, 0.60), (-0.18, 0.690, 0.572), (-0.42, 0.700, 0.572), (-0.66, 0.690, 0.61)], 0.009)
    strang(c, [(0.10, 0.640, 0.61), (-0.20, 0.672, 0.577), (-0.44, 0.683, 0.577), (-0.66, 0.672, 0.62)], 0.0055, 'schalter_rot', 0.13)
    # Strang zwischen Sicherungskasten und Sprechanlage, mit Schellen
    steil = [V(-0.476, 0.868, 0.580), V(-0.478, 0.790, 0.578), V(-0.468, 0.702, 0.570)]
    for dx, r, m in ((0, 0.0058, 'kabel'), (0.0092, 0.0026, 'schalter_gelb'), (-0.0092, 0.0026, 'nabe')):
        c.rohr(m, [p + V(dx, 0, 0) for p in steil], r, 7)
    for t in (0.2, 0.75):
        schelle(c, steil[0] + (steil[1] - steil[0]) * t, steil[1] - steil[0], (0, 0, -1), 0.0058)
    for i in range(4):
        c.rohr(['schalter_gelb', 'kabel', 'nabe', 'kabel'][i], [(-0.24 - i * 0.036, 0.735, 0.565), (-0.24 - i * 0.03, 0.708, 0.552), (-0.25 - i * 0.03, 0.695, 0.566)], 0.0026, 6, rund=0.01)


def duesen(c):
    """runde Luftdüsen außen, links vom Lenkrad dazu Bremskraftversteller und Regler"""
    with c.mit(lage((0.612, 0.765, 0.548), dreh(8, -8))):
        blech(c, 'carbon', rundeck(0.150, 0.092, 0.010), 0.005)
        for a in (-1, 1):
            for b in (-1, 1):
                schraube(c, a * 0.066, b * 0.037, -0.0025, 0.0034)
        c.drehteil('chromdunkel', [(0, 0.021), (0.005, 0.020), (0.005, 0.0165), (0.020, 0.0155), (0.022, 0.0135), (0.022, 0)], (0.030, 0.008, -0.0025), (0, 0, -1), 12, 30)
        c.kasten('schalter_rot', (0.030, 0.014, -0.0250), (0.003, 0.012, 0.002), 0, None, 0)
        c.drehteil('schwarz', [(0, 0.016), (0.014, 0.0145), (0.016, 0.012), (0.016, 0)], (-0.032, 0.008, -0.0025), (0, 0, -1), 16)
        c.kasten('handschuh_grau', (-0.032, 0.014, -0.0190), (0.002, 0.010, 0.002), 0, None, 0)
        kleber(c, 'vorhinten', 0.030, -0.029, 0.052, -0.0029)
        kleber(c, 'tafellicht', -0.032, -0.029, 0.052, -0.0029)
    for x, y, z, ry in ((0.615, 0.855, 0.531, -12), (-0.655, 0.905, 0.545, 12)):
        with c.mit(lage((x, y, z), dreh(6, ry))):
            c.drehteil('kunststoff', [(-0.03, 0.036), (0.003, 0.037), (0.008, 0.034), (0.008, 0.030), (0.0, 0.0265), (-0.015, 0.027), (-0.015, 0)], (0, 0, 0), (0, 0, -1), 28)
            for i in range(-2, 3):
                b = 2 * np.sqrt(0.0275 ** 2 - (i * 0.0105) ** 2)
                c.kasten('schwarz', (0, i * 0.0105, 0.004), (b, 0.0018, 0.014), 0.0006, dreh(22), 1)
            c.kasten('schwarz', (0, 0, -0.003), (0.003, 0.050, 0.008), 0.001, None, 1)


# ---------- Tunnel, Schalthebel, Handbremse, Pedale ----------
def tunnel(c):
    from shapely.geometry import Polygon
    c.profil('carbon', [(0.66, 0.262), (0.66, 0.475), (0.58, 0.475), (0.40, 0.435), (-0.10, 0.405), (-0.62, 0.395), (-0.62, 0.262)], -0.112, 0.112, 0.014)
    for z in (0.30, 0.0, -0.30, -0.55):
        for s in (-1, 1):
            c.drehteil('alu', [(0, 0.005), (0.002, 0.0045), (0.003, 0)], (s * 0.112, 0.33, z), (s, 0, 0), 10)
    # Schalthebel: Bock aus Alu, hoher Hebel, Gelenk, Gestänge
    fuss = V(0.040, 0.432, 0.235)
    c.kasten('alu', fuss + V(0, 0.002, 0.0), (0.085, 0.012, 0.15), 0.003, dreh(3))
    for s in (-1, 1):
        blech(c, 'alu', Polygon([(-0.055, 0), (0.055, 0), (0.022, 0.085), (-0.022, 0.085)]).difference(kreis(0, 0.03, 0.013)), 0.005,
              lage(fuss + V(s * 0.026, 0.006, 0), np.array([[0, 0, 1], [0, 1, 0], [1, 0, 0]], float)))
        for z in (-0.06, 0.06):
            c.drehteil('chromdunkel', [(0, 0.006), (0.005, 0.006), (0.005, 0)], fuss + V(s * 0.035, 0.008, z), (0, 1, 0), 6)
    c.drehteil('chromdunkel', [(-0.034, 0), (-0.034, 0.008), (0.034, 0.008), (0.034, 0)], fuss + V(0, 0.075, 0), (1, 0, 0), 10)
    kn = V(0.082, 0.808, 0.222)
    c.rohr('alu', [fuss + V(0, 0.02, 0), fuss + V(0.004, 0.18, 0.022), kn - V(0, 0.03, 0)], [0.011, 0.0095, 0.0075], 14, rund=0.10)
    c.drehteil('chromdunkel', [(-0.014, 0.012), (-0.010, 0.0145), (0.010, 0.0145), (0.014, 0.012)], fuss + V(0.001, 0.10, 0.008), (0.05, 1, 0.1), 16)
    c.rohr('chromdunkel', [fuss + V(0, 0.045, 0), (0.04, 0.492, 0.60)], 0.008, 10)
    c.drehteil('griff', [(-0.030, 0.0), (-0.030, 0.0105), (-0.018, 0.013), (-0.004, 0.0215), (0.010, 0.0258), (0.024, 0.0250), (0.034, 0.0195), (0.0385, 0.012), (0.0385, 0)], kn, (0.10, 1, -0.10), 24, 60)
    with c.mit(lage(kn + V(0.10, 1, -0.10) * 0.0386, np.c_[V(1, -0.1, 0), einheit(V(0, 0.1, 1)), einheit(V(-0.10, -1, 0.10))])):
        kleber(c, 'gaenge', 0, 0, 0.021, -0.0004)
    # hydraulische Handbremse
    b = V(0.088, 0.412, -0.015)
    c.kasten('alu', b + V(0, 0.004, 0.03), (0.045, 0.010, 0.17), 0.003, dreh(3))
    for s in (-1, 1):
        blech(c, 'alu', Polygon([(-0.035, 0), (0.10, 0), (0.10, 0.030), (0.02, 0.062), (-0.02, 0.062)]), 0.004, lage(b + V(s * 0.014, 0.008, 0), np.array([[0, 0, 1], [0, 1, 0], [1, 0, 0]], float)))
    c.drehteil('chromdunkel', [(-0.022, 0), (-0.022, 0.0065), (0.022, 0.0065), (0.022, 0)], b + V(0, 0.052, 0), (1, 0, 0), 6)
    c.rohr('schalter_rot', [b + V(0, 0.045, 0), b + V(0.002, 0.16, 0.030), b + V(0.004, 0.262, 0.022)], [0.0095, 0.0095, 0.0085], 12, rund=0.06)
    a, e = b + V(0.003, 0.215, 0.029), b + V(0.005, 0.338, 0.008)
    c.rohr('griff', [a, a + (e - a) * 0.04, a + (e - a) * 0.96, e], [0.012, 0.0158, 0.0162, 0.0125], 16)
    for t in np.linspace(0.12, 0.88, 9):
        c.drehteil('griff', [(-0.003, 0.0155), (-0.0015, 0.0178), (0.0015, 0.0178), (0.003, 0.0155)], a + (e - a) * t, e - a, 16)
    c.drehteil('chromdunkel', [(0, 0), (0, 0.0105), (0.055, 0.0105), (0.058, 0.007), (0.085, 0.007), (0.085, 0)], b + V(0, 0.030, 0.045), (0, 0.05, 1), 14)
    c.drehteil('schwarz', [(0, 0), (0, 0.016), (0.030, 0.016), (0.032, 0.018), (0.038, 0.018), (0.038, 0)], b + V(0, 0.036, 0.088), (0, 1, 0), 16)
    c.rohr('kabel', [b + V(0, 0.032, 0.13), b + V(-0.01, 0.045, 0.18), (0.095, 0.447, 0.34), (0.10, 0.48, 0.60)], 0.0042, 8, rund=0.05)


def fussraum(c):
    from shapely.geometry import box
    from shapely.ops import unary_union
    # Bodenwanne mit Sicken, Spritzwand, Stufe hinten
    c.kasten('boden', (0, 0.258, -0.015), (1.44, 0.016, 1.77), 0.004)
    for s in (-1, 1):
        for i in range(4):
            c.kasten('boden', (s * (0.20 + i * 0.135), 0.268, -0.40), (0.050, 0.012, 0.66), 0.0055, None, 2)
        c.kasten('innenblech', (s * 0.718, 0.315, 0.02), (0.045, 0.12, 1.66), 0.012)
    c.kasten('innenblech', (0, 0.57, 0.868), (1.44, 0.62, 0.012), 0.004)
    c.kasten('innenblech', (0, 0.49, -0.905), (1.40, 0.47, 0.012), 0.004)
    for i in range(5):
        c.kasten('innenblech', (-0.50 + i * 0.25, 0.49, -0.897), (0.05, 0.36, 0.012), 0.0055, None, 2)
    c.kasten('flock', (0, 0.722, -1.305), (1.16, 0.014, 0.81), 0.005)
    # gelochte Fußbleche mit Trittmuster
    for mx, mz, b, h, neig in ((0.36, 0.60, 0.42, 0.30, -38), (-0.36, 0.60, 0.42, 0.32, -42)):
        with c.mit(lage((mx, 0.375, mz), dreh(neig + 90))):
            loecher = unary_union([kreis(x, y, 0.012, 3 if mx < 0 else 2) for x in np.arange(-b / 2 + 0.042, b / 2 - 0.02, 0.0672) for y in np.arange(-h / 2 + 0.042, h / 2 - 0.02, 0.0672)])
            blechbild(c, 'tritt', rundeck(b, h, 0.015).difference(loecher), 0.003, np.eye(4))
    for mx in (0.36, -0.36):  # Riffelblech, zertreten und staubig: alles im Bild
        blechbild(c, 'tritt', rundeck(0.42, 0.46, 0.015), 0.003, lage((mx, 0.275, 0.22), dreh(90)))
    # Pedale: Arm, gelochte Platte mit Griffrippen, Waagebalken
    c.rohr('chromdunkel', [(0.14, 0.655, 0.735), (0.56, 0.655, 0.735)], 0.011, 12)
    for px, b, h, y in ((0.215, 0.052, 0.135, 0.405), (0.335, 0.072, 0.072, 0.425), (0.455, 0.066, 0.072, 0.425)):
        c.rohr('chromdunkel', [(px, 0.655, 0.735), (px, 0.52, 0.700), (px, y, 0.648)], [0.011, 0.010, 0.008], 10, rund=0.06)
        loch = unary_union([kreis(x, yy, 0.0052, 2) for x in ((-0.016, 0.016) if b > 0.06 else (-0.012, 0.012)) for yy in np.arange(-h / 2 + 0.014, h / 2 - 0.006, 0.0215)])
        with c.mit(lage((px, y, 0.638), dreh(-22))):
            blech(c, 'alu', rundeck(b, h, 0.008).difference(loch), 0.005)
            for yy in np.arange(-h / 2 + 0.006, h / 2, 0.0215):
                c.kasten('griff', (0, yy + 0.002, -0.0035), (b - 0.010, 0.0030, 0.003), 0.001, None, 1)
        c.drehteil('chromdunkel', [(0, 0), (0, 0.016), (0.07, 0.016), (0.075, 0.010), (0.10, 0.010)], (px, 0.60, 0.745), (0, 0.1, 1), 14)


def loescher(c):
    """Feuerlöscher an der Tunnelflanke vor dem Beifahrersitz, mit Schellen und Schild"""
    m, d = V(-0.172, 0.348, 0.06), V(0, 0, 1)
    r = 0.052
    c.drehteil('schalter_rot', [(0, 0), (0.002, 0.030), (0.016, 0.047), (0.034, r), (0.26, r), (0.285, 0.044), (0.30, 0.024), (0.305, 0.018)], m, d, 30, 50)
    c.drehteil('chrom', [(0.300, 0.018), (0.322, 0.018), (0.325, 0.012), (0.350, 0.012), (0.350, 0)], m, d, 16)
    c.kasten('schwarz', m + V(0, 0.022, 0.335), (0.018, 0.052, 0.022), 0.005)
    c.kasten('schalter_rot', m + V(0, 0.055, 0.305), (0.016, 0.010, 0.10), 0.004, dreh(8))
    c.drehteil('chromdunkel', [(0, 0.010), (0.007, 0.010), (0.007, 0)], m + V(-0.018, 0, 0.335), (-1, 0, 0), 14)
    c.rohr('kabel', [m + V(0, -0.01, 0.345), m + V(-0.02, -0.03, 0.38), m + V(-0.045, -0.04, 0.33), m + V(-0.052, -0.035, 0.18)], 0.006, 8, rund=0.03)
    for z in (0.055, 0.235):
        c.drehteil('alu', [(-0.010, r), (-0.010, r + 0.0022), (0.010, r + 0.0022), (0.010, r)], m + d * z, d, 30)
        c.kasten('chromdunkel', m + V(-0.018, r + 0.004, z), (0.016, 0.010, 0.022), 0.002, None, 1)
    u0, v0, u1, v1 = feld_uv('loescher')
    w = np.radians(np.linspace(28, 152, 11))  # Schild oben auf der Flasche, lesbar von links
    P, U, N = [], [], []
    for j, z in ((0, 0.075), (1, 0.215)):
        for i, a in enumerate(w):
            P.append(m + V(np.cos(a) * (r + 0.0006), np.sin(a) * (r + 0.0006), z))
            N.append((np.cos(a), np.sin(a), 0))
            U.append((u1 + (u0 - u1) * j, v0 + (v1 - v0) * i / 10))
    c.tri('aufkleber', P, [q for i in range(10) for q in ((i, 11 + i, i + 1), (i + 1, 11 + i, 12 + i))], N, U)


# ---------- Käfig ----------
def asaeule(s):
    return [V(s * 0.700, 0.28, 0.735), V(s * 0.700, 0.90, 0.735), V(s * 0.647, 1.068, 0.566), V(s * 0.588, 1.192, 0.392), V(s * 0.538, 1.281, 0.235), V(s * 0.535, 1.301, -0.02), V(s * 0.533, 1.306, -0.60)]


def kaefig(c):
    from shapely.geometry import Polygon
    k = lambda *p, r=RK, rund=0.0, n=12: c.rohr('kaefig', p, r, n, rund=rund)

    def naht(p, d, r=RK):  # Schweißraupe am Rohranschluss
        c.drehteil('kaefig', [(-0.004, r + 0.0002), (0, r + 0.0030), (0.004, r + 0.0002)], p, d, 12, 80)

    def fuss(x, y, z):
        c.kasten('kaefig', (x, y, z), (0.10, 0.006, 0.10), 0.002, None, 1)
        for a in (-1, 1):
            for b in (-1, 1):
                c.drehteil('chromdunkel', [(0, 0.007), (0.006, 0.007), (0.006, 0)], (x + a * 0.038, y + 0.003, z + b * 0.038), (0, 1, 0), 6)
    h = [V(0.700, 0.27, -0.60), V(0.700, 0.90, -0.60), V(0.608, 1.190, -0.60), V(0.538, 1.308, -0.60)]
    k(*h, *[p * V(-1, 1, 1) for p in h[::-1]], rund=0.09, n=14)
    oben = [V(0.538, 1.281, 0.235), V(0.30, 1.302, 0.246), V(0, 1.308, 0.250), V(-0.30, 1.302, 0.246), V(-0.538, 1.281, 0.235)]
    k(*oben, rund=0.2)
    for s in (-1, 1):
        a = asaeule(s)
        k(*a, rund=0.10, n=14)
        fuss(s * 0.672, 0.271, 0.735), fuss(s * 0.672, 0.271, -0.60)
        wulst(c, gerundet(a, 0.10), RK, a[4], (oben[1] if s > 0 else oben[3]) - a[4], RK), naht(a[6] + V(0, 0, 0.022), (0, 0, 1))
        # Knotenbleche: A-Säule/Querrohr und Dachrohr/Hauptbügel, mit Loch
        p, q1, q2 = a[4] + V(0, -0.004, 0), oben[1], a[5]
        M = rahmen(p, q1, q2)
        g = Polygon([(0.012, 0.012), (0.105, 0.012), (0.012, 0.105)]).buffer(-0.004).buffer(0.004).difference(kreis(0.040, 0.040, 0.011, 4))
        blech(c, 'kaefig', g, 0.003, M)
        with c.mit(M):  # gezogener Lochrand
            for t in (-1, 1):
                c.drehteil('kaefig', [(0.0012, 0.0155), (0.0042, 0.0135), (0.0042, 0.0112), (0, 0.0108)], (0.040, 0.040, 0), (0, 0, t), 14)
        p = a[6]
        blech(c, 'kaefig', g, 0.003, rahmen(p, p + V(-s, 0, 0), p + V(0, 0, 1)))
        blech(c, 'kaefig', g, 0.003, rahmen(h[1] * V(s, 1, 1) + V(0, -0.10, 0), h[1] * V(s, 1, 1) + V(0, 0.2, 0), h[1] * V(s, 1, 1) + V(0, -0.1, 1)))
        # Flankenschutz gekreuzt, unten Schweller
        t1, t2, t3, t4 = V(s * 0.700, 0.80, 0.730), V(s * 0.700, 0.40, -0.595), V(s * 0.700, 0.38, 0.730), V(s * 0.700, 0.80, -0.595)
        k(t1, t2, r=0.0175), k(t3, t4, r=0.0175)
        for p, d in ((t1, t2 - t1), (t3, t4 - t3), (t4, t4 - t3)):
            naht(p + einheit(d) * (0.024 if p is not t4 else -0.024), d, 0.0175)
        mm = (t1 + t2) / 2
        raute = Polygon([(-0.12, 0), (0, 0.045), (0.12, 0), (0, -0.045)]).buffer(-0.003).buffer(0.003)
        for dx in (-0.019, 0.019):
            blech(c, 'kaefig', raute, 0.003, lage(mm + V(dx, 0.003, 0), np.array([[0, 0, 1], [0, 1, 0], [1, 0, 0]], float)))
        # Stützen nach hinten
        k(V(s * 0.525, 1.300, -0.615), V(s * 0.510, 0.735, -1.52)), fuss(s * 0.505, 0.732, -1.52)
        # Polster mit Bindern
        u = V(-s * 0.004, -0.007, 0)
        pol = [a[4], a[4] + (a[5] - a[4]) * 0.30, a[5], a[5] + (a[6] - a[5]) * 0.90]
        pol = [q + u for q in pol[1:]]
        pol.insert(1, pol[0] + einheit(pol[1] - pol[0]) * 0.007)
        c.rohr('polster', pol, [0.0205, 0.0265, 0.0265, 0.0265], 20, rund=0.05)
        for z in (0.135, 0.02, -0.14, -0.32, -0.48):  # helle Kabelbinder mit Kopf und abgeschnittenem Ende
            t = (0.235 - z) / 0.255
            p, d = (a[4] + (a[5] - a[4]) * t, a[5] - a[4]) if t < 1 else (a[5] + (a[6] - a[5]) * ((-0.02 - z) / 0.58), a[6] - a[5])
            d = einheit(d)
            c.drehteil('handschuh_grau', [(-0.0022, 0.0262), (-0.0022, 0.0277), (0.0022, 0.0277), (0.0022, 0.0262)], p + u, d, 20)
            e = einheit(V(-s * 0.9, -0.5, 0))
            q = einheit(np.cross(d, e))
            c.kasten('handschuh_grau', p + u + e * 0.0285, (0.0070, 0.0050, 0.0060), 0, np.c_[q, e, np.cross(q, e)], 0)
            c.kasten('handschuh_grau', p + u + e * 0.0300 + q * 0.0055, (0.0060, 0.0012, 0.0036), 0, np.c_[q, e, np.cross(q, e)], 0)
        # Etikett auf dem Polster, zur Fahrzeugmitte gerichtet
        m, d = (pol[1] + pol[2]) / 2, einheit(pol[2] - pol[1])
        e0 = einheit(np.cross(d, V(1, 0, 0)))
        u0, v0, u1, v1 = feld_uv('etikett')
        P, N, U = [], [], []
        for j, w in enumerate(np.radians(np.linspace(-18, 18, 7))):
            e = V(-s, 0, 0) * np.cos(w + 0.5) - V(0, 1, 0) * np.sin(w + 0.5)
            e = einheit(e - d * (e @ d))
            for i, l in enumerate((-0.028, 0.028)):
                P.append(m + d * l + e * 0.0269), N.append(e), U.append((u0 + (u1 - u0) * (i if s < 0 else 1 - i), v1 + (v0 - v1) * j / 6))
        f = [q for j in range(6) for q in ((2 * j, 2 * j + 1, 2 * j + 2), (2 * j + 1, 2 * j + 3, 2 * j + 2))]
        k0 = np.cross(P[1] - P[0], P[2] - P[0]) @ N[0]
        c.tri('aufkleber', P, f if k0 > 0 else [q[::-1] for q in f], N, U)
        for y0, y1 in ((0.55, 0.86),):
            c.rohr('polster', [(s * 0.700, y0, -0.60), (s * 0.700, y1, -0.60)], 0.028, 12)
        # Kabelstrang hinter der A-Säule
        v = V(-s * 0.010, -0.016, -0.018)
        strang(c, [a[1] + v, a[2] + v, a[3] + v, a[4] + v + V(0, -0.002, 0.01)], 0.0048, 'kabel', 0.07, 0.03)
        if s > 0:  # Schellen nur dort, wo der Fahrer sie sieht
            for i, t in ((1, 0.45), (2, 0.50)):  # Band um das Rohr, Öse um den Strang
                p, d = a[i] + (a[i + 1] - a[i]) * t, a[i + 1] - a[i]
                for q, r, b, n in ((p, RK, 0.0045, 18), (p + v, 0.0048, 0.0052, 10)):
                    c.drehteil('alu', [(-b, r), (-b, r + 0.0014), (b, r + 0.0014), (b, r)], q, d, n)
    # Kreuze im Dach und im Hauptbügel, Gurtrohr, Querrohr unterm Brett
    k(V(-0.520, 1.308, -0.58), V(0, 1.327, -0.187), V(0.520, 1.285, 0.205), r=0.0165), k(V(0.520, 1.308, -0.58), V(0.03, 1.326, -0.207), r=0.0165), k(V(-0.03, 1.325, -0.165), V(-0.520, 1.285, 0.205), r=0.0165)
    k(V(0.525, 1.300, -0.61), V(-0.69, 0.33, -0.61)), k(V(-0.655, 1.02, -0.60), V(0.655, 1.02, -0.60))
    k(V(0.50, 1.25, -0.69), V(-0.515, 0.980, -1.128), r=0.0165)
    k(V(-0.70, 0.765, 0.735), V(0.70, 0.765, 0.735))


# ---------- Türen, Netz, Spiegel ----------
def tueren(c):
    from shapely.geometry import Polygon
    from shapely.ops import unary_union
    xn = np.array([[0, 0, 1], [0, 1, 0], [1, 0, 0]], float)  # Blech-x = z, Blech-z = x
    for s in (-1, 1):
        with c.mit(lage((-s * 0.014, 0, 0))):
            umriss = Polygon([(-0.545, 0.40), (-0.545, 0.868), (0.52, 0.868), (0.66, 0.84), (0.66, 0.40), (0.55, 0.365), (-0.42, 0.365)]).buffer(-0.02).buffer(0.02)
            mulde = rundeck(0.42, 0.145, 0.02, -0.08, 0.50)
            blech(c, 'carbon', umriss.difference(mulde), 0.005, lage((s * 0.742, 0, 0), xn))
            blech(c, 'innenblech', umriss.buffer(-0.01), 0.002, lage((s * 0.752, 0, 0), xn))
            # umlaufender Keder und Schrauben
            p = np.asarray(umriss.exterior.coords)[::3]
            c.rohr('kunststoff', [(s * 0.7405, y, z) for z, y in p] + [(s * 0.7405, p[0][1], p[0][0])], 0.0042, 6)
            for z, y in ((-0.52, 0.42), (-0.52, 0.64), (-0.52, 0.84), (-0.17, 0.845), (0.18, 0.845), (0.50, 0.84), (0.635, 0.62), (0.635, 0.42), (0.30, 0.385), (-0.10, 0.385), (-0.35, 0.385)):
                c.drehteil('alu', [(0, 0.0055), (0.0018, 0.005), (0.003, 0.003), (0.002, 0)], (s * 0.7395, y, z), (-s, 0, 0), 10)
            # Brüstung, Zugschlaufe, Öffner, Netztasche
            c.kasten('flock', (s * 0.745, 0.884, 0.055), (0.042, 0.034, 1.20), 0.013)
            c.gitter('gurt', [[(s * (0.738 - 0.032 * np.sin(t * np.pi)), 0.795 + w, 0.30 - 0.17 * t) for w in (-0.0125, 0.0125)][::s] for t in np.linspace(0, 1, 9)], kante=80)
            c.gitter('gurt', [[(s * (0.740 - 0.032 * np.sin(t * np.pi)), 0.795 + w, 0.30 - 0.17 * t) for w in (-0.0125, 0.0125)][::-s] for t in np.linspace(0, 1, 9)], kante=80)
            for z in (0.305, 0.125):
                c.kasten('alu', (s * 0.737, 0.795, z), (0.006, 0.034, 0.018), 0.002, None, 1)
            c.kasten('schwarz', (s * 0.736, 0.795, -0.005), (0.012, 0.046, 0.11), 0.006)
            c.kasten('chrom', (s * 0.726, 0.798, -0.010), (0.010, 0.018, 0.075), 0.004)
            for y in (0.445, 0.475, 0.505, 0.535, 0.560):
                c.rohr('schwarz', [(s * 0.739, y, -0.285), (s * 0.731, y, -0.20), (s * 0.731, y, 0.04), (s * 0.739, y, 0.125)], 0.0018, 4)
            for z in np.linspace(-0.25, 0.09, 10):
                c.rohr('schwarz', [(s * 0.7325, 0.430, z), (s * 0.7325, 0.565, z)], 0.0018, 4)
            c.rohr('gurt', [(s * 0.739, 0.570, -0.29), (s * 0.730, 0.570, -0.19), (s * 0.730, 0.570, 0.03), (s * 0.739, 0.570, 0.13)], 0.005, 6)
        # Fensternetz in der hinteren Hälfte
        seite = lambda y, e=0.0: s * (np.interp(y, [0.90, 0.95, 1.0, 1.1, 1.2, 1.25, 1.3], [0.800, 0.778, 0.755, 0.708, 0.655, 0.625, 0.595]) - 0.036 - e)
        ys, zs = np.linspace(0.915, 1.268, 6), np.linspace(-0.21, -0.565, 7)
        for i, y in enumerate(ys):
            b = 0.0065 if i not in (0, 5) else 0.011
            c.kasten('gurt' if i in (0, 5) else 'polster', (seite(y), y, zs.mean()), (0.0028, b * 2, zs[0] - zs[-1] + 0.016), 0.001, dreh(0, 0, s * 25), 1)
        for z in zs:
            w, stoff = (0.010, 'polster') if z in (zs[0], zs[-1]) else (0.0065, 'polster')
            for y0, y1 in zip(ys[:-1], ys[1:]):
                e = 0.0018
                P = [(seite(y0, e), y0, z - w), (seite(y0, e), y0, z + w), (seite(y1, e), y1, z + w), (seite(y1, e), y1, z - w)]
                c.tri(stoff, P, [(0, 1, 2), (0, 2, 3)], kante=10), c.tri(stoff, P, [(0, 2, 1), (0, 3, 2)], kante=10)
    # Notizbuchtasche an der Beifahrertür
    for s in (-1, 1):
        for name, y, z, b in (('karst', 0.795, 0.535, 0.130), ('bura', 0.690, 0.10, 0.160)):
            with c.mit(lage((s * 0.7246, y, z), dreh(0, s * 90))):
                kleber(c, name, 0, 0, b, 0)
    with c.mit(lage((-0.7135, 0.655, 0.36), dreh(0, -90) @ dreh(7))):
        kleber(c, 'pass17', 0.01, 0.083, 0.150, -0.0054)
        c.kasten('sitzstoff', (0, -0.02, 0), (0.24, 0.15, 0.014), 0.006)
        c.kasten('handschuh_grau', (0.01, 0.045, 0.002), (0.19, 0.13, 0.010), 0.002, None, 1)
        c.kasten('nabe', (0.01, 0.045, -0.004), (0.192, 0.132, 0.002), 0.0008, None, 1)
        c.kasten('gurt', (0, 0.046, -0.010), (0.242, 0.012, 0.006), 0.002, None, 1)


def spiegel(c):
    """Die Spiegelfläche nutzt Rueckspiegel.cs: genau zwei Dreiecke"""
    with c.mit(lage((0, 1.276, 0.206), dreh(8, -6))):
        c.kasten('schwarz', (0, 0, 0.0095), (0.268, 0.060, 0.018), 0.0088, None, 4)
        tafel(c, 'spiegel', 0, 0, 0.25, 0.046, -0.0004)
    c.rohr('schwarz', [(0, 1.276, 0.216), (0, 1.290, 0.246)], 0.0065, 10)
    c.drehteil('chromdunkel', [(-0.012, RK), (-0.012, RK + 0.003), (0.012, RK + 0.003), (0.012, RK)], (0, 1.3078, 0.2498), (1, 0, 0), 18)


# ---------- Sitze ----------
def spline(punkte, n):
    """weiche Kurve durch Stützwerte (Catmull-Rom über die Zeilen)"""
    p = np.asarray(punkte, float)
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    o = []
    for t in np.linspace(0, len(p) - 3 - 1e-9, n):
        i, f = int(t), t % 1
        a, b, c, d = p[i:i + 4]
        o.append(0.5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f ** 3))
    return np.array(o)


def sitz(c, x):
    """Schalensitz aus einem Stück: Wangen, Schulterpartie, Kopfohren; Polsterkissen mit Nähten"""
    #        z      y     halbe Breite, Wange
    k = spline([(0.095, 0.385, 0.205, 0.045), (0.04, 0.405, 0.212, 0.075), (-0.08, 0.390, 0.215, 0.105), (-0.22, 0.372, 0.215, 0.130), (-0.33, 0.375, 0.213, 0.155), (-0.405, 0.43, 0.213, 0.170),
                (-0.435, 0.54, 0.220, 0.185), (-0.465, 0.70, 0.232, 0.170), (-0.495, 0.84, 0.243, 0.145), (-0.518, 0.95, 0.236, 0.120), (-0.530, 1.02, 0.205, 0.105), (-0.538, 1.08, 0.172, 0.135),
                (-0.547, 1.17, 0.160, 0.165), (-0.556, 1.25, 0.148, 0.145), (-0.565, 1.295, 0.105, 0.075)], 52)
    T = np.gradient(k[:, :2], axis=0)
    T /= np.linalg.norm(T, axis=1, keepdims=True)
    N = np.c_[-T[:, 1], T[:, 0]]  # (z, y): zum Insassen
    N *= np.sign(N[10, 1])
    s = np.linspace(-1, 1, 21)
    innen, aussen = [], []
    for i, (z, y, b, w) in enumerate(k):
        g = np.clip((abs(s) - 0.52) / 0.48, 0, 1)
        h = w * (1 - np.sqrt(np.clip(1 - g ** 2, 0, 1)) * (1 - 0.0)) ** 0.9
        u = np.sign(s) * b * np.minimum(1, abs(s) * 1.06) ** 0.96
        # Kissen: dick in der Mitte, Nähte längs und quer
        naht = 1 - np.exp(-((((i + 2) % 6) - 3.0) / 0.8) ** 2)
        kissen = 0.022 * np.clip((0.60 - abs(s)) / 0.06, 0, 1) ** 0.5 * (0.45 + 0.55 * naht) * (1 - 0.45 * np.exp(-(s / 0.035) ** 2))
        kissen = kissen + 0.010 * np.clip((abs(s) - 0.68) / 0.05, 0, 1) * np.clip((0.97 - abs(s)) / 0.05, 0, 1)
        kissen = kissen * (3 < i < 49)
        innen.append([(x + a, y + N[i, 1] * (q + e), z + N[i, 0] * (q + e)) for a, q, e in zip(u, h, kissen)])
        aussen.append([(x + a * 1.055 + np.sign(a) * 0.003, y + N[i, 1] * (q - 0.016), z + N[i, 0] * (q - 0.016)) for a, q in zip(u, h)])
    innen, aussen = np.array(innen), np.array(aussen)
    c.gitter('sitzstoff', innen[:, ::-1], kante=50)
    c.gitter('carbon', aussen[np.r_[0:51:2, 51]][:, ::2], kante=60)
    rand = lambda A, B: (A + B) / 2
    for j in (0, -1):
        c.rohr('polster', rand(innen[:, j], aussen[:, j])[::2], 0.0095, 8)
    c.rohr('polster', rand(innen[0], aussen[0]), 0.011, 8), c.rohr('polster', rand(innen[-1], aussen[-1]), 0.0095, 8)
    # Gurtdurchlässe und Schriftzug an der Kopfstütze
    for q in (-1, 1):
        with c.mit(lage((x + q * 0.078, 1.018, -0.5145), dreh(-8))):
            blech(c, 'schwarz', rundeck(0.078, 0.032, 0.012).difference(rundeck(0.060, 0.016, 0.007)), 0.010)
        c.kasten('schwarz', (x + q * 0.165, 0.335, -0.14), (0.006, 0.10, 0.40), 0.002, None, 1)  # Konsole
        for z in (-0.28, 0.0):
            c.drehteil('chromdunkel', [(0, 0.008), (0.006, 0.008), (0.006, 0)], (x + q * 0.169, 0.335, z), (q, 0, 0), 6)
    with c.mit(lage((x, 1.185, -0.5215), dreh(-6))):
        kleber(c, 'vuk', 0, 0, 0.115, 0)
    # Schultergurte hinter dem Sitz bis zum Gurtrohr
    for q in (-1, 1):
        band(c, [(x + q * 0.078, 1.026, -0.50), (x + q * 0.078, 1.030, -0.545), (x + q * 0.080, 1.043, -0.600), (x + q * 0.080, 1.022, -0.624), (x + q * 0.080, 1.000, -0.610)], 0.050)


def band(c, punkte, breit, mat='gurt', dick=0.0022, quer=(1, 0, 0), glatt=20):
    """Gurtband mit Dicke durch Punkte; quer = Breitenrichtung (Liste je Punkt erlaubt)"""
    p = spline(punkte, glatt)
    q = np.asarray(quer, float)
    q = np.tile(q, (glatt, 1)) if q.ndim == 1 else spline(q, glatt)
    d = np.gradient(p, axis=0)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    n = np.cross(d, q)
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    q = np.cross(n, d)
    R = np.stack([p + q * breit / 2 + n * dick / 2, p - q * breit / 2 + n * dick / 2, p - q * breit / 2 - n * dick / 2, p + q * breit / 2 - n * dick / 2], 1)
    c.loft(mat, R if np.einsum('j,j', np.cross(R[0, 1] - R[0, 0], R[0, 2] - R[0, 1]), d[0]) > 0 else R[:, ::-1], True, 40)


def schloss(c, p, R):
    """Drehschloss"""
    with c.mit(lage(p, R)):
        c.drehteil('chromdunkel', [(-0.010, 0), (-0.010, 0.031), (0.004, 0.031), (0.008, 0.028), (0.008, 0.022)], (0, 0, 0), (0, 0, -1), 28)
        c.drehteil('schalter_rot', [(0.007, 0.022), (0.013, 0.020), (0.014, 0)], (0, 0, 0), (0, 0, -1), 24)
        c.kasten('alu', (0, 0, -0.016), (0.040, 0.009, 0.006), 0.002, dreh(0, 0, 20))


# ---------- Beifahrer ----------
def beifahrer(c):
    """Sitzt rechts, liest den Aufschrieb: Anzug mit Falten, Gurte, Helm mit Sprechgarnitur, Buch auf den Knien"""
    X = -0.35
    r0 = np.random.default_rng(17)

    def koerper(mat, punkte, radien, n=22, schritte=26, falten=0.004, flach=1.0, achse=(1, 0, 0), deckel=True):
        """Schlauch durch Punkte mit Falten; radien je Punkt, flach = Tiefe/Breite"""
        q = spline(np.c_[np.asarray(punkte, float), np.asarray(radien, float)], schritte)
        p, r = q[:, :3], q[:, 3:]
        d = np.gradient(p, axis=0)
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        w = np.arange(n) * 2 * np.pi / n
        ph = r0.random(4) * 6
        R = []
        for i in range(len(p)):
            u = einheit(V(*achse) - d[i] * (V(*achse) @ d[i]))
            v = np.cross(d[i], u)
            l = i / schritte
            f = falten * (np.sin(l * 31 + 1.5 * np.sin(w + ph[0]) + ph[1]) + 0.6 * np.sin(l * 53 + 2 * np.sin(w * 1 + ph[2]) + w + ph[3]))
            a, b = r[i, 0], r[i, -1]
            R.append(p[i] + (np.cos(w) * (a + f))[:, None] * u + (np.sin(w) * (b + f))[:, None] * v)
        c.loft(mat, R, deckel, 80)
        return np.array(R)

    koerper('anzug', [(X, 0.455, -0.285), (X, 0.56, -0.305), (X, 0.70, -0.335), (X, 0.83, -0.352), (X, 0.925, -0.365), (X, 0.985, -0.370), (X, 1.030, -0.365)],
            [(0.165, 0.110), (0.155, 0.108), (0.168, 0.108), (0.190, 0.110), (0.192, 0.100), (0.135, 0.080), (0.072, 0.066)], 26, 28, 0.0035)
    c.drehteil('anzug_weiss', [(0, 0.073), (0.006, 0.076), (0.030, 0.070), (0.032, 0.062)], (X, 1.006, -0.362), (0, 1, 0.08), 24, 80)
    for s in (-1, 1):
        # Beine bis zu den Schuhen am Fußblech
        koerper('anzug', [(X + s * 0.085, 0.490, -0.24), (X + s * 0.105, 0.505, -0.08), (X + s * 0.120, 0.540, 0.08), (X + s * 0.120, 0.545, 0.17), (X + s * 0.112, 0.475, 0.28), (X + s * 0.10, 0.375, 0.44)],
                [(0.088, 0.080), (0.083, 0.078), (0.072, 0.070), (0.066, 0.066), (0.060, 0.060), (0.048, 0.050)], 16, 26, 0.0035)
        c.loft('schwarz', [[(X + s * 0.10 + np.cos(a) * b, y + np.sin(a) * h, z) for a in np.arange(14) * 2 * np.pi / 14] for z, y, b, h in
                           ((0.425, 0.362, 0.030, 0.045), (0.445, 0.362, 0.040, 0.055), (0.50, 0.362, 0.043, 0.050), (0.57, 0.372, 0.047, 0.036), (0.63, 0.385, 0.043, 0.026), (0.648, 0.388, 0.025, 0.015))], True, 70)
        # Arme: Schulter, Ellbogen, Handgelenk
        sch, ell, hg = V(X + s * 0.178, 0.930, -0.350), V(X + s * 0.245, 0.715, -0.235), V(X + s * 0.158, 0.700, -0.030)
        koerper('anzug', [sch + V(-s * 0.03, 0.02, 0), sch + V(s * 0.025, -0.04, 0.01), (sch + ell) / 2 + V(s * 0.015, 0, 0), ell, (ell + hg) / 2 + V(s * 0.004, -0.008, 0.01), hg],
                [(0.066, 0.072), (0.062, 0.066), (0.054, 0.056), (0.051, 0.051), (0.045, 0.045), (0.036, 0.036)], 18, 28, 0.0042)
        d = einheit(hg - ell)
        c.drehteil('anzug_rot', [(-0.012, 0.030), (-0.012, 0.0385), (0.006, 0.0385), (0.008, 0.030)], hg, d, 18, 60)
        # Handschuh greift den Buchrand
        m = V(X + s * 0.112, 0.712, 0.036)
        c.rohr('handschuh', [hg - d * 0.02, hg + d * 0.02, (hg + m) / 2, m, m + V(-s * 0.014, 0.004, 0.022)], [0.031, 0.031, 0.034, 0.036, 0.024], 14)
        for i in range(4):  # Finger unter dem Buch
            p = m + V(s * 0.004, -0.008 + i * 0.002, -0.022 + i * 0.019)
            c.rohr('handschuh', [p + V(s * 0.012, 0, 0), p + V(-s * 0.016, -0.014, 0.010), p + V(-s * 0.042, -0.014, 0.014), p + V(-s * 0.058, -0.010, 0.015)], [0.0115, 0.0112, 0.0102, 0.007], 10)
        p = m + V(-s * 0.002, 0.018, 0.004)  # Daumen auf der Seite
        c.rohr('handschuh', [p, p + V(-s * 0.018, 0.016, 0.016), p + V(-s * 0.040, 0.014, 0.026), p + V(-s * 0.052, 0.010, 0.030)], [0.014, 0.0125, 0.0112, 0.007], 10)
        c.kasten('handschuh_rot', (hg + m) / 2 + V(s * 0.010, 0.0305, -0.004), (0.024, 0.005, 0.016), 0.0024, dreh(-10, 0, -s * 22))
        # Gurte: Schulter, Becken
        band(c, [(X + s * 0.078, 1.026, -0.512), (X + s * 0.076, 1.035, -0.445), (X + s * 0.072, 1.020, -0.345), (X + s * 0.070, 0.965, -0.270), (X + s * 0.066, 0.860, -0.238), (X + s * 0.052, 0.72, -0.222), (X + s * 0.018, 0.598, -0.190)], 0.050, glatt=36)
        c.kasten('alu', (X + s * 0.064, 0.820, -0.2325), (0.060, 0.030, 0.005), 0.002, dreh(-6), 1)
        band(c, [(X + s * 0.200, 0.455, -0.33), (X + s * 0.165, 0.540, -0.215), (X + s * 0.10, 0.577, -0.180), (X + s * 0.022, 0.585, -0.178)], 0.046, quer=[(0, 0.7, 0.7), (0, 0.9, 0.4), (0, 1, 0.1), (0, 1, 0)], glatt=18)
    schloss(c, (X, 0.588, -0.172), dreh(4))
    # Aufschrieb: zwei Seiten, Spiralbindung
    with c.mit(lage((X, 0.718, 0.050), dreh(62))):
        for s, n in ((1, 'notiz_l'), (-1, 'notiz_r')):
            with c.mit(lage((0, 0, 0), dreh(0, s * 9))):
                c.kasten('handschuh_grau', (s * 0.058, 0, 0.004), (0.112, 0.158, 0.007), 0.001, None, 1)
                c.kasten('schwarz', (s * 0.060, 0, 0.0085), (0.118, 0.164, 0.002), 0.0008, None, 1)
                kleber(c, n, s * 0.058, 0, 0.110, 0.0001, 0.156)
        for y in np.linspace(-0.070, 0.070, 15):
            c.drehteil('chrom', [(-0.0008, 0.005), (0.0008, 0.005), (0.0008, 0.0062), (-0.0008, 0.0062), (-0.0008, 0.005)], (0, y, 0.0015), (0, 1, 0), 10)
    # Helm, leicht zum Buch geneigt
    with c.mit(lage((X, 1.155, -0.345), dreh(9, 3))):
        ringe = []
        for t in np.linspace(0.02, np.pi - 0.50, 18):
            y, r = np.cos(t) * 0.138, np.sin(t) ** 0.92
            ringe.append([(np.cos(w) * r * 0.121, y, np.sin(w) * r * 0.146 + 0.004) for w in np.arange(30) * 2 * np.pi / 30])
        c.loft('helm', np.asarray(ringe)[::-1][:, ::-1], True, 80)
        # Gesichtsöffnung mit Rand, Visier, Schirm, Kinnbügel
        w = np.radians(np.linspace(-72, 72, 25))
        prof = lambda y: np.sin(np.arccos(np.clip(y / 0.138, -1, 1))) ** 0.92
        sicht = [[(np.sin(a) * (prof(y) * 0.121 + e), y, np.cos(a) * (prof(y) * 0.146 + e) + 0.004) for a in w] for y, e in ((-0.046, 0.002), (-0.040, 0.005), (-0.01, 0.006), (0.02, 0.006), (0.040, 0.005), (0.047, 0.002))]
        c.gitter('visier', np.asarray(sicht), kante=80)
        for y, e in ((-0.049, 0.003), (0.050, 0.003)):
            c.rohr('schwarz', [(np.sin(a) * (prof(y) * 0.121 + e), y, np.cos(a) * (prof(y) * 0.146 + e) + 0.004) for a in w], 0.0042, 8)
        schirm = [[(np.sin(a) * 0.119, 0.058 + l * 0.06, np.cos(a) * 0.140 + 0.004 + l * (np.cos(a) - 0.40) * 1.3) for a in np.radians(np.linspace(-66, 66, 17))] for l in (0, 0.02, 0.045, 0.062)]
        c.gitter('schwarz', schirm, kante=70), c.gitter('schwarz', np.asarray(schirm)[:, ::-1] - [0, 0.003, 0], kante=70)
        for s in (-1, 1):
            c.drehteil('schwarz', [(0, 0.020), (0.006, 0.019), (0.009, 0.014), (0.009, 0)], (s * 0.117, 0.012, 0.022), (s, 0, 0), 18)
        c.gitter('anzug_rot', [[(np.cos(a) * 0.0215 * e, np.cos(t) * 0.1395, np.sin(t) ** 0.92 * 0.1475 + 0.004) for a, e in ((np.pi, 1), (0, 1))] for t in np.linspace(0.02, 1.10, 9)], kante=80)
        c.rohr('schwarz', [(0.115, -0.030, 0.045), (0.100, -0.068, 0.110), (0.030, -0.078, 0.158)], 0.0032, 6, rund=0.05)  # Mikrofon
        c.rohr('schwarz', [(0.034, -0.078, 0.156), (0.006, -0.079, 0.164)], 0.0085, 10)
    wendel(c, 'schwarz', (X - 0.105, 1.09, -0.315), (-0.585, 0.745, 0.52), 0.0068, 0.0022, 30, 0.035)


def heck(c):
    """Ersatzrad liegend mit Zurrgurten, Kiste und Wagenheber"""
    m = V(0.03, 0.730, -1.215)
    with c.mit(lage(m)):
        c.drehteil('gummi', [(0.030, 0.205), (0.006, 0.225), (0.0, 0.265), (0.012, 0.300), (0.030, 0.315), (0.160, 0.315), (0.178, 0.300), (0.190, 0.265), (0.184, 0.225), (0.160, 0.205)], (0, 0, 0), (0, 1, 0), 48, 50)
        for i in range(48):
            w = i * 2 * np.pi / 48
            for y, d in ((0.095, -14), (0.135, 14)):  # die untere Reihe liegt verdeckt
                c.kasten('gummi', (np.cos(w) * 0.317, y, np.sin(w) * 0.317), (0.012, 0.030, 0.024), 0, dreh(0, -np.degrees(w)) @ dreh(d), 0)
        c.drehteil('alu', [(0.165, 0.208), (0.178, 0.206), (0.176, 0.196), (0.130, 0.186), (0.110, 0.176), (0.125, 0.06), (0.120, 0.0)], (0, 0, 0), (0, 1, 0), 40, 35)
        for i in range(8):
            w = i * np.pi / 4
            c.drehteil('schwarz', [(0.1185, 0.022), (0.1195, 0.0)], (np.cos(w) * 0.122, 0, np.sin(w) * 0.122), (0, 1, 0), 14)
        for w in (0, 120, 240):
            a = np.radians(w + 90)
            e = V(np.cos(a), 0, np.sin(a))
            band(c, [V(0, 0.150, 0), e * 0.20 + V(0, 0.193, 0), e * 0.28 + V(0, 0.194, 0), e * 0.332 + V(0, 0.10, 0), e * 0.335 + V(0, 0.0, 0)], 0.030, quer=(-e[2], 0, e[0]), glatt=16)
        c.drehteil('chromdunkel', [(0.14, 0.03), (0.165, 0.028), (0.168, 0)], (0, 0, 0), (0, 1, 0), 20)
    c.kasten('alu', (0.425, 0.80, -1.28), (0.10, 0.14, 0.26), 0.008)
    c.kasten('schalter_rot', (-0.432, 0.765, -1.20), (0.09, 0.07, 0.42), 0.014)


def dach(c):
    """Lufthutze innen, Innenleuchte"""
    c.kasten('kunststoff', (0, 1.334, -0.40), (0.24, 0.030, 0.17), 0.008)
    for i in range(5):
        c.kasten('schwarz', (0, 1.318, -0.34 - i * 0.030), (0.20, 0.004, 0.012), 0.001, dreh(25), 1)


def baue():
    c = Netz('cockpit')
    for f in (brett, hutze, mitte, beifahrerseite, duesen, tunnel, fussraum, loescher, kaefig, tueren, spiegel, heck, dach, beifahrer):
        f(c)
    for x in (0.35, -0.35):
        sitz(c, x)
    # Anzeigen: Ursprünge wie in Wagen.cs und RallyeAuto.cs
    M = lage(TAFEL, dreh(16))
    q = lambda *p: (M @ V(*p, 1))[:3]
    z = Netz('zeiger')  # Ursprung = Achse, zeigt nach oben; sitzt bei Wagen.ZEIGER
    z.tri('zeiger', [(-0.0030, -0.014, -0.0006), (0.0030, -0.014, -0.0006), (0.0008, 0.0515, -0.0006), (-0.0008, 0.0515, -0.0006)], [(0, 2, 1), (0, 3, 2)], np.tile([0, 0, -1.0], (4, 1)))
    z.drehteil('schwarz', [(-0.001, 0.0100), (0.0035, 0.0098), (0.0050, 0.0080), (0.0052, 0.0)], (0, 0, 0), (0, 0, -1), 24)
    teile = [z]
    for n, (px, py, bx, by) in {'tempo0': (-0.021, 0.006, 0.026, 0.0455), 'tempo1': (-0.046, 0.006, 0.026, 0.0455), 'tempo2': (-0.071, 0.006, 0.026, 0.0455), 'gang': (-0.1195, 0.004, 0.036, 0.063)}.items():
        d = Netz(n, q(px, py, -0.0060))
        with d.mit(M):
            tafel(d, 'ziffern', px, py, bx, by, -0.0060)
        teile.append(d)
    for i in range(10):
        x = 0.142 - i * 0.0315
        l = Netz(f'led{i}', q(x, 0.0585, -0.002))
        with l.mit(M):
            l.drehteil('led', [(-0.002, 0.0058), (0.0015, 0.0058), (0.0042, 0.0042), (0.0052, 0)], (x, 0.0600, 0.003), (0, 0, -1), 14, 80)
        with c.mit(M):
            c.drehteil('chromdunkel', [(0, 0.0072), (0.0016, 0.0070), (0.0018, 0.0057), (0, 0.0056)], (x, 0.0600, 0.003), (0, 0, -1), 14)
        teile.append(l)
    return [c] + teile


# ---------- Bilder ----------
def bilder():
    from PIL import Image, ImageDraw, ImageFilter, ImageFont
    from schau import TEX, studio

    def schrift(g, art='Bold'):
        return ImageFont.truetype(studio.schrift(art), int(g))

    def gross(b, h, f):  # doppelt gezeichnet, dann verkleinert
        k = Image.new('RGB', (b * 2, h * 2), f)
        return k, ImageDraw.Draw(k)

    def fertig(k, name):
        k.resize((k.width // 2, k.height // 2), Image.LANCZOS).save(TEX / name, optimize=True)

    def strahl(d, m, w, r0, r1, f, b):
        c, s = np.cos(np.radians(w)), np.sin(np.radians(w))
        d.line([(m[0] + c * r0, m[1] - s * r0), (m[0] + c * r1, m[1] - s * r1)], fill=f, width=int(b))

    # Drehzahlmesser: 0 … 8000 über 270°, Nadel nach Wagen.cs
    k, d = gross(1024, 1024, (9, 10, 11))
    m, weiss, rot = (1024, 1024), (240, 238, 224), (240, 52, 32)
    for i in range(60):  # mattes Blatt, zur Mitte heller, mit abgesetztem Innenfeld
        r, g = 1010 - i * 16.5, 10 + i * 0.30
        d.ellipse((1024 - r, 1024 - r, 1024 + r, 1024 + r), fill=(int(g), int(g + 1), int(g + 3)))
    d.ellipse((1024 - 470, 1024 - 470, 1024 + 470, 1024 + 470), fill=(20, 21, 24), outline=(74, 76, 78), width=7)
    d.arc((62, 62, 1986, 1986), 135, 45, fill=(150, 150, 142), width=7)
    d.arc((72, 72, 1976, 1976), -(225 - 68 / 80 * 270), 45, fill=rot, width=46)
    d.arc((150, 150, 1898, 1898), -(225 - 68 / 80 * 270), 45, fill=(92, 18, 12), width=70)
    for u in range(81):
        w = 225 - u / 80 * 270
        f = rot if u >= 68 else weiss
        strahl(d, m, w, 800 if u % 10 == 0 else 856 if u % 5 == 0 else 892, 952, f, 30 if u % 10 == 0 else 16 if u % 5 == 0 else 9)
        if u % 10 == 0:
            a = np.radians(w)
            d.text((1024 + np.cos(a) * 655, 1024 - np.sin(a) * 645), str(u // 10), font=schrift(250, 'ExtraBold'), fill=f, anchor='mm')
    d.text((1024, 700), 'VUK', font=schrift(130, 'ExtraBoldItalic'), fill=(226, 226, 216), anchor='mm')
    d.line((900, 780, 1148, 780), fill=rot, width=12)
    d.text((1024, 1280), '1/min', font=schrift(84, 'Medium'), fill=(170, 172, 168), anchor='mm')
    d.text((1024, 1375), '× 1000', font=schrift(84, 'Medium'), fill=(170, 172, 168), anchor='mm')
    fertig(k, 'zifferblatt.png')

    # Digitalfeld: 0,150 × 0,0885 m; Ziffern liegen darüber
    k, d = gross(1024, 604, (6, 12, 14))
    px = lambda x: (0.075 - (x + 0.072)) / 0.150 * 2048  # x auf der Tafel → Bild
    py = lambda y: (0.04425 - (y + 0.006)) / 0.0885 * 1208
    g, l = (104, 150, 158), (34, 56, 62)
    t = px(-0.0965)
    d.line((t, 70, t, 1140), fill=l, width=8)
    d.line((60, py(-0.0215), t - 50, py(-0.0215)), fill=l, width=6)
    d.text((px(-0.046), py(-0.0268)), 'km/h', font=schrift(92, 'SemiBold'), fill=g, anchor='mm')
    d.text((px(-0.1195), py(-0.0345)), 'GANG', font=schrift(92, 'SemiBold'), fill=g, anchor='mm')
    d.text((px(-0.012), py(-0.0400)), 'ÖL 4,2 bar', font=schrift(100, 'Bold'), fill=(96, 208, 128), anchor='lm')
    d.text((px(-0.058), py(-0.0400)), '88 °C', font=schrift(100, 'Bold'), fill=(96, 208, 128), anchor='lm')
    fertig(k, 'display.png')

    # Wegstreckenzähler: Siebensegment
    k, d = gross(1024, 204, (9, 14, 8))

    def segment(x, y, h, z, an, aus):
        b, q = h * 0.52, h * 0.105
        s = dict(a=((0, 0), (b, 0)), b=((b, 0), (b, h / 2)), c=((b, h / 2), (b, h)), d=((0, h), (b, h)), e=((0, h / 2), (0, h)), f=((0, 0), (0, h / 2)), g=((0, h / 2), (b, h / 2)))
        ein = ('abcdef', 'bc', 'abged', 'abgcd', 'fgbc', 'afgcd', 'afgedc', 'abc', 'abcdefg', 'abcdfg')[int(z)]
        for n, ((x0, y0), (x1, y1)) in s.items():
            dx, dy = (q * 0.62, 0) if y0 == y1 else (0, q * 0.62)
            s_ = lambda yy: (h - yy) * 0.10
            a0, a1 = (x + x0 + dx + s_(y0), y + y0 + dy), (x + x1 - dx + s_(y1), y + y1 - dy)
            d.line([a0, a1], fill=an if n in ein else aus, width=int(q))
    for x0, text, komma, titel in ((70, '00245', 2, 'TRIP km'), (1130, '01708', 2, 'GESAMT km')):
        for i, z in enumerate(text):
            segment(x0 + i * 172, 110, 230, z, (150, 255, 128), (18, 32, 16))
            if i == komma:
                d.ellipse((x0 + i * 172 + 128, 322, x0 + i * 172 + 154, 348), fill=(150, 255, 128))
        d.text((x0, 52), titel, font=schrift(52, 'Bold'), fill=(92, 158, 82), anchor='lm')
    fertig(k, 'trip.png')

    # Aufkleberbogen
    G = Image.new('RGB', (BOGEN, BOGEN), (20, 21, 23))

    def rauschen(b, h, zelle, keim, lagen=4):
        """weiches Rauschen 0..1, jede Lage doppelt so fein und halb so stark"""
        r, o, s = np.random.default_rng(keim), np.zeros((h, b)), 0
        for i in range(lagen):
            g = max(2, zelle >> i)
            q = Image.fromarray((r.random((h // g + 2, b // g + 2)) * 255).astype(np.uint8)).resize((b, h), Image.BICUBIC)
            o, s = o + np.asarray(q) / 255 * 0.5 ** i, s + 0.5 ** i
        return o / s

    def kratzer(b, h, zahl, lang, keim, richtung=None):
        r, q = np.random.default_rng(keim), Image.new('L', (b * 2, h * 2), 0)
        d = ImageDraw.Draw(q)
        for _ in range(zahl):
            x, y, w, l = r.random() * b * 2, r.random() * h * 2, r.random() * np.pi if richtung is None else r.normal(richtung, 0.25), r.random() ** 2 * lang * 2
            d.line((x, y, x + np.cos(w) * l, y + np.sin(w) * l), fill=int(r.integers(60, 230)), width=int(r.integers(1, 3)))
        return np.asarray(q.resize((b, h), Image.LANCZOS)) / 255

    def rand(b, h):
        """Abstand zur Bildkante in Bildpunkten"""
        y, x = np.mgrid[:h, :b]
        return np.minimum(np.minimum(x, b - 1 - x), np.minimum(y, h - 1 - y)).astype(float)

    def misch(a, farbe, m):
        return a + (np.array(farbe, float) - a) * np.clip(m, 0, 1)[..., None]

    STAUB = (141, 120, 90)

    def gebraucht(k, staerke, keim):
        """Aufkleber altern: Ecken und Kanten angestoßen, Kratzer, Staub von unten"""
        b, h = k.size
        a, n, e = np.asarray(k, float), rauschen(b, h, 18, keim), rand(b, h)
        a = misch(a, a.mean((0, 1)) * 0.45 + 62, np.clip(n * 9 - 4.9 - e / (1.3 * staerke + 0.2), 0, 1) * 0.8)
        a = misch(a, (150, 148, 142), kratzer(b, h, int(b * staerke / 12), b * 0.16, keim + 1) * 0.55 * staerke)
        a = misch(a, STAUB, staerke * (np.clip(rauschen(b, h, 60, keim + 2) - 0.42, 0, 1) * 0.55 + 0.22 * np.linspace(0, 1, h)[:, None] ** 3))
        return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))

    def feld(n, grund, fn, alt=None):
        x, y, b, h = PLATZ[n]
        k, d = gross(b, h, grund)
        fn(k, d, b * 2, h * 2)
        k = k.resize((b, h), Image.LANCZOS)
        alt = (0 if n in ('oeldruck', 'oeltemp', 'wasser', 'uhr1', 'uhr2') else 0.35 if n.startswith('notiz') else 0.55 if h < 70 else 1) if alt is None else alt
        G.paste(gebraucht(k, alt, sum(map(ord, n))) if alt else k, (x, y))

    def tafelbild(n, keim, mm, koerper, schrift_):
        """Kohlefaserplatte mit Schatten um die Einbauten, blanken Kanten, Kratzern, Staub. mm = Bildpunkte je Meter"""
        x, y, b, h = PLATZ[n]
        yy, xx = np.mgrid[:h, :b]
        g = 0.004 * mm  # Bündel 4 mm wie das Material carbon
        i, j = (xx // g).astype(int), (yy // g).astype(int)
        kette = (i + j) % 4 < 2
        w = np.sin(((np.where(kette, xx, yy) % g) + 0.5) / g * np.pi).clip(0, 1)
        a = np.repeat((np.where(kette, 66, 98) * (0.74 + 0.26 * w))[..., None], 3, 2) * [1, 1.01, 1.04]
        n1, e = rauschen(b, h, 90, keim), rand(b, h)
        a *= (0.88 + 0.30 * n1)[..., None]
        q = Image.new('L', (b, h), 0)
        koerper(ImageDraw.Draw(q))
        a *= 1 - 0.45 * np.asarray(q.filter(ImageFilter.GaussianBlur(0.0035 * mm)), float)[..., None] / 255
        a = misch(a, (128, 128, 126), kratzer(b, h, 150, b * 0.07, keim + 1) * 0.42)
        a = misch(a, STAUB, np.clip(n1 - 0.46, 0, 1) * 0.75 + 0.30 * np.exp(-e / (0.005 * mm)) * n1 + 0.16 * (yy / h) ** 3)
        a = misch(a, (176, 176, 172), np.clip((0.0005 + 0.0045 * np.clip(rauschen(b, h, 26, keim + 2) - 0.45, 0, 1)) * mm - e, 0, 1) * 0.75)
        k = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).resize((b * 2, h * 2), Image.BICUBIC)
        schrift_(ImageDraw.Draw(k))
        G.paste(k.resize((b, h), Image.LANCZOS), (x, y))

    def praege(d, x, y, t, g, f):
        """Prägeband aus der Beschriftungszange"""
        s = schrift(g, 'Bold')
        l = d.textlength(t, font=s) / 2 + g * 0.5
        d.rectangle((x - l, y - g * 0.72, x + l, y + g * 0.72), fill=f)
        d.line((x - l, y - g * 0.72, x + l, y - g * 0.72), fill=tuple(min(255, c + 60) for c in f), width=3)
        d.text((x, y), t, font=s, fill=(232, 228, 216), anchor='mm')

    # Blendentafel: 0,347 × 0,143 m, Mitte y = -0,008
    mm = 960 / 0.347
    X, Y = lambda x: (0.1735 - x) * mm, lambda y: (0.0635 - y) * mm

    def einbau(d):
        d.ellipse((X(0.088 + 0.069), Y(-0.004 + 0.069), X(0.088 - 0.069), Y(-0.004 - 0.069)), fill=255)
        d.rectangle((X(0.0105), Y(0.0485), X(-0.1545), Y(-0.0605)), fill=255)
        for i in range(10):
            d.ellipse((X(0.142 - i * 0.0315 + 0.008), Y(0.068), X(0.142 - i * 0.0315 - 0.008), Y(0.052)), fill=200)

    def worte(d):
        for y, t in ((0.0145, 'ÖL'), (-0.0155, 'LADEN'), (-0.0455, 'LICHT')):
            d.text((X(0.0135) * 2, Y(y) * 2), t, font=schrift(0.0042 * mm * 2, 'Bold'), fill=(214, 212, 202), anchor='mm')
        praege(d, X(-0.072) * 2, Y(-0.0700) * 2, 'SCHALTEN BEI 7200', 0.0062 * mm * 2, (164, 30, 22))
    tafelbild('platte', 31, mm, einbau, worte)

    # Schalttafel: 0,312 × 0,286 m
    m2 = 560 / 0.312
    X2, Y2 = lambda x: (0.156 - x) * m2, lambda y: (0.143 - y) * m2

    def einbau2(d):
        for i in range(3):
            d.ellipse((X2(0.138 - i * 0.094), Y2(0.135), X2(0.050 - i * 0.094), Y2(0.047)), fill=255)
        for y in (0.016, -0.042):
            d.rectangle((X2(0.143), Y2(y + 0.026), X2(-0.143), Y2(y - 0.026)), fill=255)
        for x, r in ((-0.012, 0.018), (-0.085, 0.022), *((0.126 - i * 0.022, 0.009) for i in range(5))):
            d.ellipse((X2(x + r), Y2(-0.094 + r), X2(x - r), Y2(-0.094 - r)), fill=230)

    def worte2(d):
        for x, t in ((0.046, 'ÖL'), (-0.046, 'H₂O')):
            d.line((X2(x) * 2, Y2(0.128) * 2, X2(x) * 2, Y2(0.056) * 2), fill=(150, 148, 140), width=3)
        d.line((X2(0.022) * 2, Y2(-0.078) * 2, X2(0.022) * 2, Y2(-0.130) * 2), fill=(150, 148, 140), width=3)
    tafelbild('mitte', 47, m2, einbau2, worte2)

    # Trittblech: Aluminium mit Riffeln, in der Mitte blank getreten, am Rand Staub
    x, y, b, h = PLATZ['tritt']
    yy, xx = np.mgrid[:h, :b]
    n1, n2, e = rauschen(b, h, 120, 61, 5), rauschen(b, h, 14, 62, 3), rand(b, h)
    a = np.repeat((118 + 26 * (n2 - 0.5) + 16 * (n1 - 0.5))[..., None], 3, 2) * [1, 1.01, 1.02]
    q = Image.new('L', (b, h), 0)
    d = ImageDraw.Draw(q)
    for i in range(-1, b // 30 + 1):
        for j in range(-1, h // 30 + 1):
            v = 8 if (i + j) % 2 else -8
            d.line((i * 30 + 15 - 8, j * 30 + 15 - v, i * 30 + 15 + 8, j * 30 + 15 + v), fill=255, width=5)
    q = np.asarray(q.filter(ImageFilter.GaussianBlur(1)), float) / 255
    a += (q - np.roll(q, (2, 2), (0, 1)))[..., None] * 62 + q[..., None] * 14
    tritt = np.exp(-(((xx - b * 0.34) / 70) ** 2 + ((yy - h * 0.48) / 120) ** 2)) + np.exp(-(((xx - b * 0.67) / 70) ** 2 + ((yy - h * 0.55) / 120) ** 2))
    a = misch(a, (186, 186, 182), kratzer(b, h, 420, 44, 63, np.pi / 2) * 0.55)
    a = misch(a, STAUB, (np.clip(n1 * 1.9 - 0.62, 0, 1) * 0.85 + 0.55 * np.exp(-e / 26)) * (1 - 0.62 * tritt.clip(0, 1)) * (1 - 0.45 * q))
    a = misch(a, (58, 48, 38), np.clip(rauschen(b, h, 34, 64) - 0.66, 0, 1) * 4)
    G.paste(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), (x, y))

    def text(d, xy, t, g, f, art='Bold', anker='mm', breit=None):
        s = schrift(g, art)
        while breit and d.textlength(t, font=s) > breit:
            g *= 0.95
            s = schrift(g, art)
        d.text(xy, t, font=s, fill=f, anchor=anker)

    def rund(titel, einheit_, werte, rot_ab):
        def f(k, d, b, h):
            m = (b / 2, h / 2)
            for i in range(41):
                w = 220 - i / 40 * 260
                strahl(d, m, w, b * (0.37 if i % 10 == 0 else 0.415), b * 0.46, rot if i >= rot_ab else weiss, 14 if i % 10 == 0 else 6)
            for i, t in enumerate(werte):
                a = np.radians(220 - i * 65)
                text(d, (b / 2 + np.cos(a) * b * 0.285, h / 2 - np.sin(a) * h * 0.285), t, 84, rot if i * 10 >= rot_ab else weiss)
            text(d, (b / 2, h * 0.37), titel, 50, weiss, 'Bold', 'mm', b * 0.44)
            text(d, (b / 2, h * 0.66), einheit_, 50, (165, 168, 165), 'Medium')
        return f
    feld('oeldruck', (7, 8, 9), rund('ÖLDRUCK', 'bar', ('0', '2', '4', '6', '8'), 99))
    feld('oeltemp', (7, 8, 9), rund('ÖL', '°C', ('40', '70', '100', '130', '160'), 32))
    feld('wasser', (7, 8, 9), rund('WASSER', '°C', ('40', '60', '80', '100', '120'), 32))

    def uhr(titel, zwoelf):
        def f(k, d, b, h):
            for i in range(60):
                strahl(d, (b / 2, h / 2), i * 6, b * (0.38 if i % 5 == 0 else 0.43), b * 0.46, (20, 20, 20), 12 if i % 5 == 0 else 5)
            for i in range(1, 13):
                a = np.radians(90 - i * 30)
                text(d, (b / 2 + np.cos(a) * b * 0.31, h / 2 - np.sin(a) * h * 0.31), str(i if zwoelf else i * 5), 64, (20, 20, 20))
            text(d, (b / 2, h * 0.66), titel, 44, (170, 40, 28))
        return f
    feld('uhr1', (232, 229, 215), uhr('ZEIT', True))
    feld('uhr2', (232, 229, 215), uhr('STOPP', False))

    def notiz(zeilen, seite):
        def f(k, d, b, h):
            for y in range(150, h, 84):
                d.line((0, y, b, y), fill=(178, 196, 214), width=3)
            d.line((90, 0, 90, h), fill=(222, 150, 150), width=4)
            s = studio.schrift('MediumItalic')
            r = np.random.default_rng(seite)
            for i, t in enumerate(zeilen):
                d.text((120 + r.integers(-10, 14), 134 + i * 84 + r.integers(-6, 6)), t, font=ImageFont.truetype(s, 74), fill=(28, 40, 96) if '!' not in t else (176, 30, 24), anchor='ls')
            text(d, (b - 60, h - 40), str(seite), 50, (90, 90, 90))
        return f
    feld('notiz_l', (238, 235, 222), notiz(('WP 3 · PASS 17', '80  R4 lang', 'in L3 macht zu', '! Kamm  60', 'L5 über Brücke', '120  R2 K', '! nicht cutten', '40  L4 + R4', 'ü. Kuppe  100', 'Kehre L', '60  R5 voll'), 12))
    feld('notiz_r', (238, 235, 222), notiz(('L6  in  R3-', '! Mauer außen', '50  L2 öffnet', '200 Gerade', '! Sprung mitte', 'R4 in L4 in R3', '30 Kehre R', 'Schotter!', '70  L5 lang', 'R6 voll 150', 'ZIEL'), 13))

    def loe(k, d, b, h):
        d.rectangle((0, 0, b, 120), fill=(196, 34, 24))
        text(d, (b / 2, 62), 'FEUERLÖSCHER', 88, (245, 242, 232), 'ExtraBold', breit=b - 40)
        for i, t in enumerate(('2 kg  ABC-Pulver', '1. Stift ziehen', '2. Hebel drücken', '3. auf Brandherd')):
            text(d, (40, 190 + i * 92), t, 62, (24, 24, 24), 'SemiBold', 'lm')
        d.ellipse((b - 210, 300, b - 50, 460), outline=(24, 24, 24), width=12)
        d.pieslice((b - 210, 300, b - 50, 460), 200, 320, fill=(40, 150, 60))
    feld('loescher', (240, 236, 222), loe)

    def sich(k, d, b, h):
        for i, t in enumerate(('10A', '15A', '15A', '20A', '30A', '10A', '5A', '20A')):
            text(d, (b * (i + 0.5) / 8, h * 0.32), t, 60, weiss)
            text(d, (b * (i + 0.5) / 8, h * 0.74), ('ZÜND', 'P1', 'P2', 'LÜFT', 'LICHT', 'FUNK', 'UHR', 'GEBL')[i], 46, (236, 180, 40))
    feld('sicherung', (16, 17, 19), sich)

    def schild(k, d, b, h):
        d.rectangle((12, 12, b - 12, h - 12), outline=(60, 62, 64), width=6)
        text(d, (b / 2, 86), 'VUK 17 EVO', 104, (30, 32, 34), 'ExtraBoldItalic')
        for i, t in enumerate(('Gruppe A · 1995 cm³ · 4WD', 'Fahrgestell VK17-0017', 'Baujahr 1992')):
            text(d, (b / 2, 200 + i * 84), t, 52, (40, 42, 44), 'Medium', breit=b - 60)
    feld('schild', (196, 198, 198), schild)
    feld('vuk', (26, 29, 34), lambda k, d, b, h: (text(d, (b / 2, h * 0.44), 'VUK', 220, (232, 230, 222), 'ExtraBoldItalic'), d.polygon([(b * .25, h * .80), (b * .77, h * .80), (b * .75, h * .88), (b * .23, h * .88)], fill=(196, 40, 28))))
    feld('karst', (238, 184, 30), lambda k, d, b, h: text(d, (b / 2, h / 2), 'KARST ÖL', 150, (24, 24, 24), 'ExtraBoldItalic', breit=b - 50))
    feld('bura', (18, 19, 21), lambda k, d, b, h: text(d, (b / 2, h / 2), 'BURA reifen', 130, (240, 238, 230), 'ExtraBoldItalic', breit=b - 50))
    feld('pass17', (28, 62, 150), lambda k, d, b, h: text(d, (b / 2, h / 2), 'PASS 17 RALLYE', 130, (240, 238, 230), 'ExtraBoldItalic', breit=b - 50))

    def sprech(k, d, b, h):
        text(d, (b / 2, 76), 'VUK SPRECH 2', 84, (236, 232, 220), 'ExtraBoldItalic', breit=b - 40)
        d.line((40, 140, b - 40, 140), fill=(196, 40, 28), width=10)
        text(d, (b / 2, 230), 'FAHRER     BEIF.', 60, (190, 192, 190), breit=b - 40)
        text(d, (b / 2, 330), 'LAUTSTÄRKE', 50, (150, 152, 150))
    feld('sprech', (18, 20, 23), sprech)

    def gaenge(k, d, b, h):
        for x in (0.25, 0.5, 0.75):
            d.line((b * x, h * 0.30, b * x, h * 0.70), fill=weiss, width=14)
        d.line((b * 0.25, h / 2, b * 0.75, h / 2), fill=weiss, width=14)
        for (x, y), t in zip(((.25, .16), (.25, .85), (.5, .16), (.5, .85), (.75, .16), (.75, .85)), 'R12345'):
            text(d, (b * x, h * y), t, 84, rot if t == 'R' else weiss)
    feld('gaenge', (14, 15, 16), gaenge)
    feld('start', (14, 15, 17), lambda k, d, b, h: text(d, (b / 2, h / 2), 'START', 92, weiss))
    feld('haupt', (196, 34, 24), lambda k, d, b, h: text(d, (b / 2, h / 2), 'HAUPTSCHALTER', 80, weiss, breit=b - 30))
    feld('trip_rahmen', (20, 21, 23), lambda k, d, b, h: text(d, (b / 2, h / 2), 'VUK WEGSTRECKE', 80, weiss))
    feld('helm17', (239, 237, 230), lambda k, d, b, h: text(d, (b / 2, h / 2), '17', 300, (28, 62, 150), 'ExtraBoldItalic'))

    def warn(k, d, b, h):
        d.polygon([(b / 2, 16), (b - 16, h - 16), (16, h - 16)], fill=(20, 20, 20))
        d.polygon([(b / 2, 62), (b - 56, h - 40), (56, h - 40)], fill=(240, 186, 30))
        d.polygon([(b * .54, 110), (b * .42, 225), (b * .50, 225), (b * .45, 312), (b * .60, 196), (b * .51, 196)], fill=(20, 20, 20))
    feld('warn', (240, 186, 30), warn)
    for n, t in (('vorhinten', 'V  BREMSE  H'), ('tafellicht', 'TAFELLICHT')):
        feld(n, (14, 15, 17), lambda k, d, b, h, t=t: text(d, (b / 2, h / 2), t, 72, weiss, breit=b - 20))
    for i, t in enumerate(SCHALTER):
        feld(f's{i}', (14, 15, 17), lambda k, d, b, h, t=t: text(d, (b / 2, h / 2), t, 78, weiss, breit=b - 24))
    feld('etikett', (214, 211, 200), lambda k, d, b, h: (d.rectangle((0, 0, 110, h), fill=(196, 40, 28)), text(d, (55, h / 2), '17', 84, (240, 238, 230), 'ExtraBoldItalic'),
                                                         text(d, (135, h * 0.33), 'VUK KÄFIGPOLSTER', 60, (28, 30, 32), 'Bold', 'lm', b - 160), text(d, (135, h * 0.72), 'nach Unfall tauschen', 46, (60, 62, 64), 'Medium', 'lm', b - 160)))
    feld('band', (206, 192, 152), lambda k, d, b, h: text(d, (b / 2, h * 0.52), 'vorn 1,9  hinten 1,8', 92, (30, 40, 92), 'MediumItalic', breit=b - 50))
    feld('abnahme', (236, 196, 40), lambda k, d, b, h: (text(d, (b / 2, 50), 'ABNAHME', 72, (24, 24, 24), 'Bold', breit=b - 40), text(d, (b / 2, 150), 'A 17', 130, (24, 24, 24), 'ExtraBold'),
                                                        text(d, (b / 2, 258), 'PASS 17 · 1992', 46, (24, 24, 24), 'SemiBold', breit=b - 40)))
    G.save(TEX / 'aufkleber.png', optimize=True)


def probe():
    """Strahl nach oben und außen: bleibt jede Ecke unter Blech und Glas des Delta?"""
    from formen import glb_lesen
    from schau import quelle
    D = []
    for k, m, P, N, I in glb_lesen(quelle()):
        if k.split('_')[0] in ('Body', 'Glass'):
            D.append((P * [1.13, 1.0366, 1.0366] + [0, 0.022, 0.0134])[I])
    try:  # dazu das Innenblech der neuen Karosse
        import karosse
        D += [p[i][p[i][:, :, 1].min(1) > 1.0] for n in karosse.baue() if n.name == 'innenblech' for l in n.teile.values() for p, _, _, i in l]
    except ImportError:
        pass
    D = np.vstack(D)
    a, e1, e2 = D[:, 0], D[:, 1] - D[:, 0], D[:, 2] - D[:, 0]
    aus = {}
    for n in baue():
        for mat, teile in n.teile.items():
            P = np.unique(np.vstack([t[0] for t in teile]).round(2), axis=0)
            for p in P[P[:, 1] > 0.86]:
                o = V(0, 1.0, -0.2) if p[2] < 0.3 else V(0, 0.95, 0.2)
                d = p - o
                h = np.cross(d, e2)
                q = (e1 * h).sum(1)
                q = np.where(abs(q) < 1e-14, 1e-14, q)
                s = o - a
                u = (s * h).sum(1) / q
                r = np.cross(s, e1)
                v, t = r @ d / q, (e2 * r).sum(1) / q
                g = (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0.3) & (t < 1 - 0.004)
                if g.any():
                    aus.setdefault((n.name, mat), []).append((*p, round(float((1 - t[g].min()) * np.linalg.norm(d)) * 1000)))
    for k, l in aus.items():
        l.sort(key=lambda q: -q[3])
        print(k, len(l), 'Ecken draußen, schlimmste (x, y, z, mm):', [tuple(float(round(v, 2)) for v in q) for q in l[:5]])
    print('Probe fertig' if aus else 'Nichts ragt heraus')


def zahl():
    c = Netz('cockpit')
    for f in (brett, hutze, mitte, beifahrerseite, duesen, tunnel, fussraum, loescher, kaefig, tueren, spiegel, heck, dach, beifahrer, lambda c: sitz(c, 0.35)):
        vor = c.zahl()
        f(c)
        print(f.__name__, c.zahl() - vor)
    print('Summe aller Knoten (höchstens 90000):', sum(n.zahl() for n in baue()))


if __name__ == '__main__':
    {'bilder': bilder, 'probe': probe, 'zahl': zahl}[sys.argv[1] if len(sys.argv) > 1 else 'bilder']()
