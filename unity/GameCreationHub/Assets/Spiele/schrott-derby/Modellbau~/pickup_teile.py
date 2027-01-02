"""Teile und Lack für den Pickup: runde Radläufe, Haube mit Sicken, Scheinwerfer, Grill, Leuchten, Scheiben mit Gummis, Zweifarblack mit gepinselter Schrift. Benutzt von auto_pickup.py"""
import io

import numpy as np
import trimesh
import veredeln
from formen import Netz, V, dreh, einheit, glaette
from glb import stuecke
from malen import schrift
from PIL import Image, ImageFilter
from scipy import ndimage
from shapely.geometry import Polygon
from shapely.ops import unary_union
from veredeln import Rauschen, fasen, glatt, raster  # noqa: F401
from einlesen import aus_blender, dreiecke, verschweisst

LACK = ('lack', 'neben', 'chrom', 'schwarz', 'gummi')  # außen, gemeinsamer Bogen → pickup_*
ALT = 'pickup_innen'  # innen, unten, Motor: alter Bogen
TUERKIS, CREME, GRUND, ROT = (np.array(c, np.float32) for c in ((.055, .33, .35), (.80, .71, .53), (.43, .20, .13), (.60, .09, .05)))


# ---------- Netze ----------
def zu_netz(name, t, ort=(0, 0, 0), stoff=ALT, kante=50):
    """Teil aus glb.py → Netz, Normalen neu (kante 0 = behalten). formen zählt v von unten"""
    n = Netz(name, ort)
    w = np.unique(t['I'])
    nr = np.zeros(len(t['P']), int)
    nr[w] = np.arange(len(w))
    P, N, U, I = t['P'][w], t['N'][w], np.c_[t['U'][w, 0], 1 - t['U'][w, 1]], nr[t['I']]
    if kante:  # je Ecke eigene Bildkoordinaten behalten
        Q, M, J = glaette(P, I, kante)
        gut = np.linalg.norm(np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]), axis=1) > 1e-12
        n.teile[stoff] = [(P[I[gut]].reshape(-1, 3), M[J].reshape(-1, 3), U[I[gut]].reshape(-1, 2), np.arange(3 * gut.sum()).reshape(-1, 3))]
    else:
        n.teile[stoff] = [(P, N, U, I)]
    return n


def zu_teil(n):
    """Netz → Teil für glb.schreibe"""
    netze = []
    for mat, teile in n.teile.items():
        o, P, N, U, I = 0, [], [], [], []
        for p, q, u, i in teile:
            P.append(p), N.append(q), U.append(u), I.append(np.asarray(i) + o)
            o += len(p)
        P, N, U, I = map(np.vstack, (P, N, U, I))
        _, erst, neu = np.unique(np.round(np.c_[P * 50000, N * 250, U * 20000]).astype(np.int64), axis=0, return_index=True, return_inverse=True)
        netze.append(dict(mat=mat, P=P[erst], N=N[erst], U=np.c_[U[erst, 0], 1 - U[erst, 1]], I=neu.reshape(-1)[I]))
    return dict(name=n.name, ort=np.array(n.ort, float), netze=netze)


def radlauf_rund(t, achsen=(1.6, -1.6), mal=2):
    """Radläufe: Kanten entlang des Bogens halbieren, neuer Punkt auf einer Kurve durch die Nachbarn. Alles andere bleibt"""
    for _ in range(mal):
        P, U, N, I = t['P'], t['U'], t['N'], t['I']
        W, O = verschweisst(P[I])
        E = np.sort(np.concatenate([W[:, [0, 1]], W[:, [1, 2]], W[:, [2, 0]]]), 1)
        K = np.unique(E[E[:, 0] != E[:, 1]], axis=0)
        ra = [np.hypot(O[:, 2] - z, O[:, 1] - .45) for z in achsen]
        r, z = np.minimum(*ra), np.where(ra[0] < ra[1], *achsen)
        nah = (r < .68) & (r > .36) & (np.abs(O[:, 0]) > .62) & (O[:, 1] > .5) & (O[:, 1] < 1.1)
        a, b = K.T
        L = np.linalg.norm(O[a] - O[b], axis=1)
        w = np.arctan2(O[:, 1] - .45, O[:, 2] - z)
        bogen = nah[a] & nah[b] & (np.abs(O[a, 0] - O[b, 0]) < .3 * L) & (np.abs(r[a] - r[b]) < .5 * L) & (np.abs(w[a] - w[b]) < .8) & (L > .03)
        K, L = K[bogen], L[bogen]
        je = {}
        for k, (x, y) in enumerate(K):
            je.setdefault(x, []).append(y), je.setdefault(y, []).append(x)

        def tangente(v, zu):  # Richtung in v auf zu hin, gemittelt mit der Kante davor
            d = einheit(O[zu] - O[v])
            c = [(einheit(O[v] - O[x]) @ d, x) for x in je[v] if x != zu]
            if c and max(c)[0] > .7:
                return einheit(d + einheit(O[v] - O[max(c)[1]]))
            return d
        mitte = {(x, y): (O[x] + O[y]) / 2 + (tangente(x, y) + tangente(y, x)) * l / 8 for (x, y), l in zip(K, L)}
        P, U, N, I2 = list(P), list(U), list(N), []
        for f, v in zip(I, W):
            m = []
            for i in range(3):
                j = (i + 1) % 3
                q = mitte.get((min(v[i], v[j]), max(v[i], v[j])))
                if q is None:
                    m.append(None)
                else:
                    m.append(len(P)), P.append(q), U.append((U[f[i]] + U[f[j]]) / 2), N.append(einheit(N[f[i]] + N[f[j]]))
            zahl = sum(x is not None for x in m)
            if zahl == 0:
                I2.append(list(f))
            elif zahl == 3:
                I2 += [[f[0], m[0], m[2]], [m[0], f[1], m[1]], [m[2], m[1], f[2]], [m[0], m[1], m[2]]]
            else:
                ring = []
                for i in range(3):
                    ring.append(f[i])
                    if m[i] is not None:
                        ring.append(m[i])
                s = next(i for i, x in enumerate(ring) if x in m and (zahl == 1 or ring[(i + 2) % 5] in m))  # Fächer vom Mittelpunkt aus
                ring = ring[s:] + ring[:s]
                I2 += [[ring[0], ring[i], ring[i + 1]] for i in range(1, len(ring) - 1)]
        t = dict(t, P=np.array(P), U=np.array(U), N=np.array(N), I=np.array(I2))
    return t


def ohne(t, zahl):
    """Stücke mit genau so vielen Dreiecken abtrennen → (Rest, Stücke)"""
    l, _ = stuecke(t)
    m = np.isin(l, [k for k, z in enumerate(np.bincount(l)) if z in zahl])
    return dict(t, I=t['I'][~m]), dict(t, I=t['I'][m])


def tiefe(t, x, y, s):
    """Vorderste Fläche (s = 1: größtes z, −1: kleinstes) an der Stelle x, y"""
    D = t['P'][t['I']]
    a, b, c = D[:, 0, :2], D[:, 1, :2], D[:, 2, :2]
    n = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1])
    n = np.where(np.abs(n) < 1e-9, np.nan, n)
    u = ((x - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (y - a[:, 1])) / n
    v = ((b[:, 0] - a[:, 0]) * (y - a[:, 1]) - (x - a[:, 0]) * (b[:, 1] - a[:, 1])) / n
    m = (u > -.01) & (v > -.01) & (u + v < 1.01)
    z = D[m, 0, 2] + u[m] * (D[m, 1, 2] - D[m, 0, 2]) + v[m] * (D[m, 2, 2] - D[m, 0, 2])
    return s * np.max(s * z) if len(z) else None


# ---------- Haube ----------
STATION = {0: ((1.434, 1.181), (1.406, 2.05), (1.394, 2.308), (1.380, 2.346), (1.318, 2.405), (1.264, 2.449)), .22: ((1.430, 1.178), (1.401, 2.05), (1.394, 2.308), (1.377, 2.346), (1.315, 2.404), (1.264, 2.449)),
           .45: ((1.430, 1.146), (1.404, 1.95), (1.394, 2.292), (1.377, 2.337), (1.311, 2.402), (1.263, 2.445)), .70: ((1.424, 1.089), (1.382, 1.95), (1.374, 2.244), (1.359, 2.318), (1.318, 2.370), (1.262, 2.433)),
           .842: ((1.395, 1.040), (1.368, 1.95), (1.356, 2.240), (1.340, 2.310), (1.300, 2.352), (1.261, 2.408))}


def haube_punkt(x, v):
    """v 0 = Scheibe … 5 = Nase, glatt zwischen den Stützstellen"""
    from scipy.interpolate import PchipInterpolator as Kurve
    s = np.array(sorted(STATION))
    q = np.array([STATION[k] for k in s])
    y, z = (Kurve(s, [Kurve(np.arange(6), q[i, :, a])(v) for i in range(len(s))])(abs(x)) for a in (0, 1))
    lauf = glatt(1.17, 1.34, z) * glatt(2.36, 2.16, z)
    hutze = glatt(.245, .185, abs(x) + .05 * (z - 1.7)) * .030  # Höcker in der Mitte
    sicke = np.exp(-((abs(x) - .60 + .03 * (z - 1.7)) / .020) ** 2) * .013 - np.exp(-((abs(x) - .335) / .016) ** 2) * .007
    return V(x, y + lauf * (hutze + sicke), z)


def haube(n):
    halb = np.array([0, .10, .175, .195, .215, .235, .29, .318, .335, .352, .41, .50, .562, .582, .60, .618, .638, .72, .80, .832, .838])
    xs = np.r_[halb[::-1], -halb[1:]]
    vs = np.r_[0, .07, .14, .22, .35, .55, .8, 1, 1.35, 1.6, 1.85, 2.1, 2.5, 3, 3.35, 3.7, 4.1, 4.55, 5]
    R = np.array([[haube_punkt(x, v) for x in xs] for v in vs])
    # ringsum umgebördelt
    R = np.concatenate([R[:1] + [0, -.030, .004], R[:1] + [0, -.005, -.001], R, R[-1:] + [0, -.024, -.012]])
    R = np.concatenate([R[:, :1] + [-.006, -.030, 0], R[:, :1] + [.002, -.006, 0], R, R[:, -1:] + [-.002, -.006, 0], R[:, -1:] + [.006, -.030, 0]], 1)
    n.gitter('lack', R, kante=40)
    for s in (-1, 1):  # eingeschweißte Lüftungsschlitze, Haubenhalter
        for i in range(5):
            p = haube_punkt(s * .465, 1.02 - i * .17)
            n.kasten('lack', p + [0, .004, 0], (.155, .016, .042), .006, dreh(x=16), 1)
            n.kasten('schwarz', p + [0, .006, .019], (.140, .012, .008), .002, None, 1)
        p = haube_punkt(s * .72, 2.1)
        n.drehteil('chrom', [(-.002, .022), (.003, .022), (.005, .018), (.005, .007), (.020, .006), (.022, 0)], p, (0, 1, 0), 10)


# ---------- Front und Heck ----------
def lampe(n, s, r=.088, ganz=True):
    """Runder Scheinwerfer in eckiger Blende: Blende, Chromring, hohler Reflektor, Birne, geriffeltes Streuglas"""
    m, k = V(s * .752, 1.010, 0), 32
    w = np.arange(k) * 2 * np.pi / k
    c, d = np.cos(w), np.sin(w)
    kr = lambda q, z: np.c_[m[0] + s * q * c, m[1] + q * d, np.full(k, z)]

    def eckig(a, b, z, e=5.):
        q = (np.abs(c / a) ** e + np.abs(d / b) ** e) ** (-1 / e)
        bieg = .030 * np.clip((q * c - .05) / .12, 0, 1) ** 2  # außen mit dem Kotflügel zurück
        return np.c_[m[0] + s * q * c, m[1] + q * d, z - bieg]
    fl = (lambda R: R) if s > 0 else (lambda R: R[:, ::-1])
    n.gitter('lack', fl(np.array([eckig(.176, .111, 2.215), eckig(.176, .111, 2.338), eckig(.170, .106, 2.346), kr(r + .020, 2.346), kr(r + .016, 2.335)])), zu_u=True, kante=30)
    n.gitter('chrom', fl(np.array([kr(r + .018, 2.338), kr(r + .017, 2.352), kr(r + .010, 2.358), kr(r + .002, 2.354), kr(r, 2.342)])), zu_u=True, kante=50)
    n.gitter('chrom', fl(np.array([kr(r, 2.342), kr(r * .93, 2.318), kr(r * .78, 2.292), kr(r * .52, 2.270), kr(r * .2, 2.262), kr(.002, 2.262)])), zu_u=True, kante=70)
    n.drehteil('lampen', [(0, .012), (.022, .012), (.034, .020), (.048, .018), (.054, .008), (.055, 0)], (m[0], m[1], 2.262), (0, 0, 1), 10)
    sp, R = 13, []
    zack = np.random.default_rng(4).random(sp * 2 + 1)
    for i in range(sp * 2 + 1):  # senkrechte Riffel
        x = (i / sp - 1) * r * .995
        h = np.sqrt(max(r * r - x * x, 1e-8))
        unten = -h if ganz else np.clip(-.01 + .05 * zack[i] + .9 * x, -h, h)  # zerschlagen: nur oben steht noch Glas
        R.append([(m[0] - x, m[1] + y, 2.346 + .020 * (1 - (x * x + y * y) / r ** 2) + (.0026 if i % 2 else 0)) for y in np.linspace(unten, h, 6)])
    n.gitter('klarglas', np.array(R), kante=12)


def front(n, K):
    for s in (1, -1):
        lampe(n, s, ganz=s > 0)
        z = tiefe(K, s * .82, .80, 1)
        z = (z if z else 2.359) + .002
        n.kasten('chrom', (s * .822, .800, z), (.205, .084, .022), .008, dreh(y=s * 3), 1)  # Blinker
        for i in range(6):
            n.kasten('blinker', (s * (.746 + i * .0305), .800, z + .012 - i * .0016), (.0285, .062, .018), .007, None, 1)
    kurve = lambda x: 2.352 - .020 * (x / .56) ** 2
    bogen = lambda y, x0, x1, h, t, stoff, zahl=9: n.loft(stoff, np.array([[(x, y + a, kurve(x) + b) for a, b in ((-h, -t), (-h, -.004), (-h * .5, 0), (h * .5, 0), (h, -.004), (h, -t))] for x in np.linspace(x0, x1, zahl)])[::-1], True, 50)
    for y, h in ((.922, .010), (1.010, .012), (1.104, .010)):
        bogen(y, -.566, .566, h, .045, 'chrom')
    r = np.random.default_rng(7)
    for i in range(33):  # Lamellen mit Tiefe, ein paar fehlen oder sind verbogen
        x = -.544 + i * .034
        if i in (20, 21, 27):
            continue
        for y0, y1 in ((.930, 1.000), (1.020, 1.096)):
            k = r.normal(0, .0015, 2) + ((.014, -.006) if i in (19, 22) else 0)
            z = kurve(x) - .008
            n.loft('schwarz', np.array([[(x + dx - .0045, y, z - .055), (x + dx - .0045, y, z - .006), (x + dx, y, z), (x + dx + .0045, y, z - .006), (x + dx + .0045, y, z - .055)] for y, dx in ((y0 - .004, k[0]), ((y0 + y1) / 2, k.mean() * 1.6), (y1 + .004, k[1]))]), False, 30)


def heck(n, L):
    """Rückleuchten: geriffelte Gläser auf der Form der alten, rot, weiß und orange geteilt"""
    for s in (1, -1):
        for stoff, x0, x1, y0, y1 in (('ruecklicht', .756, .856, 1.046, 1.168), ('blinker', .864, .962, 1.088, 1.168), ('klarglas', .864, .962, 1.046, 1.080)):
            xs, ys = np.linspace(x0, x1, 9), np.linspace(y0, y1, 5)
            R = []
            for j, x in enumerate(xs):
                q = [tiefe(L, s * x, y, -1) for y in ys]
                q = [v for v in q if v is not None] or [-2.915]
                z = min(q)
                rand = j in (0, 8)
                R.append([(s * x, y, z - (0 if rand or i in (0, 6) else .010 + .003 * (j % 2))) for i, y in enumerate(np.r_[ys[0], ys[0] + .004, ys[1:4], ys[4] - .004, ys[4]])])
            n.gitter(stoff, np.array(R)[::1 if s > 0 else -1], kante=14)
        x, y = .859, 1.107
        z = tiefe(L, s * x, y, -1) or -2.915
        for p, g in (((.859, 1.107), (.008, .136)), ((.859, 1.174), (.222, .010)), ((.859, 1.039), (.222, .010)), ((.749, 1.107), (.010, .140))):
            n.kasten('chrom', (s * p[0], p[1], (tiefe(L, s * p[0], p[1], -1) or z) - .004), (*g, .020), .003, None, 1)


# ---------- Scheiben ----------
def oeffnung(D, ax, gross=.1):
    """Löcher im Blech, gesehen entlang der fehlenden Achse"""
    u = unary_union([Polygon(q[:, ax]).buffer(1e-5) for q in D if abs(np.linalg.det(q[1:, ax] - q[0, ax])) > 1e-9])
    return [p for g in getattr(u, 'geoms', [u]) for r in g.interiors if (p := Polygon(r).simplify(.003)).area > gross]


KACHEL = 1.64  # Meter je Kante des Scheibenbilds
FELD = dict(vorn_l=(.02, .02), vorn_r=(.83, .02), tuer_l=(.02, .50), tuer_r=(.99, .50), heck=(.02, .99))  # Ecke links oben, Meter
SPRUNG = {}  # Name → Mitte des Einschlags, Meter im Bild


def scheibe(n, name, form, raum, aussen, bruch=(), sprung=None):
    """form: Öffnung (u, v) in Metern, raum(u, v) → Ort, aussen: Richtung nach draußen, bruch: [(u, v, Größe)] fehlt"""
    form = form.buffer(.010, join_style=2)
    u0, v0, u1, v1 = form.bounds
    fu, fv = FELD[name]
    bild = lambda q: np.c_[(fu + q[:, 0] - u0) / KACHEL, 1 - (fv + v1 - q[:, 1]) / KACHEL]
    SPRUNG[name] = [(fu + a - u0, fv + v1 - b) for a, b in ([b[:2] for b in bruch] + ([sprung] if sprung else []))]
    r, rest = np.random.default_rng(sum(map(ord, name))), form
    for a, b, g in bruch:
        k = 13
        w = (np.arange(k) + r.uniform(-.3, .3, k)) * 2 * np.pi / k
        q = g * r.uniform(.55, 1.05, k) * np.where(r.random(k) < .25, 1.5, 1)
        rest = rest.difference(Polygon(np.c_[a + q * np.cos(w), b + q * np.sin(w) * .8]))
    dick = einheit(V(*aussen)) * .0055
    for g in getattr(rest, 'geoms', [rest]):
        if g.area < .0012 or g.distance(form.exterior) > .002:  # lose Splitter fallen heraus
            continue
        g = g.segmentize(.14)
        q, i = trimesh.creation.triangulate_polygon(g, engine='earcut')
        P = np.array([raum(*x) for x in q])
        f = np.cross(P[i[:, 1]] - P[i[:, 0]], P[i[:, 2]] - P[i[:, 0]]) @ dick < 0
        i[f] = i[f][:, ::-1]
        N = np.tile(einheit(np.cross(P[i[0, 1]] - P[i[0, 0]], P[i[0, 2]] - P[i[0, 0]])), (len(P), 1))
        n.tri('glas_alt', P, i, N, bild(np.asarray(q)))
        for ring in [g.exterior, *g.interiors]:  # Bruchkante zeigt die Dicke
            c = np.asarray(ring.coords)
            frei = [form.exterior.distance(Polygon([a, b, (a + b) / 2 + 1e-6]).centroid) > .004 for a, b in zip(c, c[1:])]
            for a, b, fr in zip(c, c[1:], frei):
                if fr:
                    A, B = raum(*a), raum(*b)
                    n.tri('glaskante', [A, B, B - dick, A - dick], [(0, 1, 2), (0, 2, 3)])
    return form


def dichtung(n, form, raum, aussen, r=.011, seiten=5):
    """Gummi rund um die Öffnung"""
    c = np.asarray(form.buffer(-.014).simplify(.002).segmentize(.3).exterior.coords)[:-1]
    P, a = np.array([raum(*x) for x in c]), einheit(V(*aussen))
    R = []
    for i, p in enumerate(P):
        d = einheit(P[(i + 1) % len(P)] - P[i - 1])
        q = einheit(np.cross(d, a))
        h = np.cross(q, d)
        R.append([p + r * (1.25 * np.cos(w) * q + np.sin(w) * h) for w in np.arange(seiten) * 2 * np.pi / seiten])
    n.gitter('gummi', R, True, True, 70)


def ebene(pkt, quadrat=False):
    """Ausgleichsfläche: pkt (u, v, w) → w(u, v)"""
    p = np.asarray(pkt, float)
    f = lambda u, v: np.stack([np.ones_like(u), u, v] + ([u * u] if quadrat else []), -1)
    k = np.linalg.lstsq(f(p[:, 0], p[:, 1]), p[:, 2], rcond=None)[0]
    return lambda u, v: float(f(np.float64(u), np.float64(v)) @ k)


def scheiben(karosse, glas, tueren, K, T):
    l, _ = stuecke(K)
    D = K['P'][K['I'][l == np.argmax(np.bincount(l))]]
    m = D.mean(1)
    vorn = oeffnung(D[(m[:, 2] > .3) & (m[:, 1] > 1.38)], [0, 1])
    wz = ebene([(s * x, y, z) for s in (1, -1) for x, y, z in ((.07, 1.865, .695), (.731, 1.862, .548), (.07, 1.46, 1.018), (.692, 1.46, .911))], True)
    zv = lambda x, y: V(x, y, wz(abs(x), y) - .004)
    for f in vorn:
        s = 1 if f.centroid.x > 0 else -1
        f = scheibe(glas, 'vorn_l' if s > 0 else 'vorn_r', f, zv, (0, .6, 1), [] if s > 0 else [(-.50, 1.70, .115)], (.40, 1.62) if s > 0 else None)
        dichtung(karosse, f, zv, (0, .6, 1))
    zh = lambda x, y: V(x, y, -.292 - (1.801 - y) * .158)
    f = oeffnung(D[(m[:, 2] < 0) & (m[:, 1] > 1.3)], [0, 1])[0]
    dichtung(karosse, scheibe(glas, 'heck', f, zh, (0, .15, -1), [(.33, 1.72, .10)]), zh, (0, .15, -1))
    for s, t, n in zip((1, -1), T, tueren):
        D = t['P'][t['I'][stuecke(t)[0] == np.argmax(np.bincount(stuecke(t)[0]))]]
        f = oeffnung(D, [2, 1])[0]
        xt = lambda z, y, s=s: V(s * (.868 - (y - 1.452) * .242), y, z)
        f = scheibe(n, 'tuer_l' if s > 0 else 'tuer_r', f, xt, (s, .2, 0), [(.06, 1.78, .25), (-.12, 1.86, .15)] if s > 0 else [], None if s > 0 else (.18, 1.68))
        dichtung(n, f, xt, (s, .2, 0), .009)


def scheibenbild(g=1024):
    """Farbe und Deckung: Staub, Wischerbogen, Risse um jeden Einschlag"""
    y, x = np.mgrid[:g, :g].astype(np.float32) * KACHEL / g
    R, P = Rauschen(5), np.c_[x.reshape(-1), y.reshape(-1), np.zeros(g * g, np.float32)]
    gr, mi, fe = (R(P, w, 3).reshape(g, g) for w in (.5, .12, .02))
    staub = .30 + .42 * gr * mi + .14 * fe
    for (fu, fv), h in ((FELD[k], .44) for k in FELD):
        drin = (x > fu - .01) & (y > fv - .01) & (y < fv + h)
        staub += drin * .50 * glatt(.24, h, y - fv + .05 * (gr - .5))  # unten sammelt sich Dreck
    for k in ('vorn_l', 'vorn_r'):
        fu, fv = FELD[k]
        r = np.hypot(x - fu - .36, y - fv - .46)
        drin = (x > fu) & (x < fu + .76) & (y > fv) & (y < fv + .44)
        staub -= drin * glatt(.40, .385, r) * glatt(.10, .13, r) * (.34 + .10 * np.sin(r * 420) * mi)
    # Laufspuren von oben nach unten
    staub += .16 * glatt(.62, .8, R(P * np.array([1, .06, 1], np.float32), .03, 2).reshape(g, g)) * gr
    a = np.clip(staub, .16, .90)
    farbe = np.stack([.33 + .20 * staub, .29 + .175 * staub, .22 + .13 * staub], -1) * (.85 + .3 * mi[..., None])
    farbe += (np.array([.03, .045, .045]) - farbe) * np.clip(1 - staub * 1.9, 0, .9)[..., None]
    r0 = np.random.default_rng(11)
    from PIL import ImageDraw
    q = 2
    im = Image.new('L', (g * q, g * q))
    d = ImageDraw.Draw(im)
    for name, mitten in SPRUNG.items():
        fu, fv = FELD[name]
        for a0, b0 in mitten:
            strahl = []
            for w in np.linspace(0, 2 * np.pi, 15)[:-1] + r0.uniform(-.16, .16, 14):
                l, p, zug = r0.uniform(.12, .46), np.array([a0, b0]), [np.array([a0, b0])]
                for _ in range(int(l / .018)):
                    w += r0.normal(0, .10)
                    p = p + .018 * np.array([np.cos(w), np.sin(w)])
                    zug.append(p)
                strahl.append(zug)
                d.line([tuple(v * g * q / KACHEL) for v in zug], fill=int(r0.uniform(110, 230)), width=2)
            for k in (2, 4, 7, 11):
                for s1, s2 in zip(strahl, strahl[1:] + strahl[:1]):
                    if len(s1) > k and len(s2) > k and r0.random() < .8:
                        d.line([tuple(s1[k] * g * q / KACHEL), tuple(s2[k] * g * q / KACHEL)], fill=110, width=1)
    riss = np.asarray(im.resize((g, g), Image.LANCZOS), np.float32) / 255
    hof = ndimage.gaussian_filter(riss, 3)
    # Risse nur im eigenen Feld: Nachbarfelder haben eigene Einschläge, kleine Überläufer fallen als Kratzer nicht auf
    farbe += (np.array([.66, .70, .67]) - farbe) * np.clip(riss * .9 + hof * .25, 0, 1)[..., None]
    a = np.clip(a + riss * .6 + hof * .2, 0, .96)
    return Image.fromarray((np.dstack([np.clip(farbe, 0, 1), a]) * 255).astype(np.uint8), 'RGBA')


# ---------- außen oder innen ----------
def aussen(netze):
    """Je Netz und Dreieck: von draußen zu sehen? Strahlen von der Fläche weg, Blick von unten zählt nicht"""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    P, N, U, T, S, _ = dreiecke(netze)
    W, O = verschweisst(P)
    baum = BVHTree.FromPolygons(O.tolist(), W.tolist())
    F = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    F /= np.linalg.norm(F, axis=1, keepdims=True) + 1e-20
    k = 40
    w, h = np.arange(k) * 2.39996, np.linspace(-.12, .96, k)
    R = np.c_[np.cos(w) * np.sqrt(1 - h * h), h, np.sin(w) * np.sqrt(1 - h * h)]
    frei, M = np.zeros(len(P)), P.mean(1)
    for i in range(len(P)):
        v = R[R @ F[i] > .15]
        s = [baum.ray_cast(Vector(M[i] + F[i] * .002), Vector(r), 9)[0] is None for r in v]
        frei[i] = np.sum(s) / max(len(v), 4)
    gut = (frei > .12) | ((M[:, 2] < -.43) & (M[:, 1] > .70) & (F[:, 1] > -.3) & (np.abs(M[:, 0]) < .87))  # Ladefläche ganz
    K = np.sort(np.concatenate([W[:, [0, 1]], W[:, [1, 2]], W[:, [2, 0]]]), 1)
    nr, t = np.unique(K, axis=0, return_inverse=True)[1].reshape(-1), np.tile(np.arange(len(W)), 3)
    for _ in range(3):  # Einzelne Flecken folgen ihren Nachbarn, schmale Streifen am Rand auch
        je = np.bincount(nr, gut[t])[nr] - gut[t]
        nachbarn = np.bincount(t, np.minimum(je, 1))
        gut = (gut & (nachbarn > 0)) | (nachbarn >= 2)
    halb = (frei < .40) | (F[:, 1] < -.5) | (M[:, 1] < .53) | ((M[:, 2] < -.43) & (M[:, 1] < 1.385) & (np.abs(M[:, 0]) < .87) & (T == 0))  # kaum zu sehen: weniger Bildpunkte
    stoff = np.where(~gut, ALT, np.where(halb, 'neben', 'lack'))
    print('Flächen m²:', {s: round(float(np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1)[stoff == s].sum() / 2), 1) for s in np.unique(stoff)})
    return [stoff[T == t] for t in range(len(netze))]


def teile_stoffe(n, stoff):
    """Dreiecke eines Netzes auf neuen Stoff (je Dreieck ein Name) verteilen"""
    (p, q, u, i), = n.teile.pop(ALT)
    for s in np.unique(stoff):
        n.teile.setdefault(str(s), []).append((p, q, u, i[stoff == s]))


def packen(netze, rand=.0011):
    """Inseln noch einmal dichter legen: kleine dürfen in Löcher und Buchten der großen"""
    import bpy
    veredeln.leer()
    alle = [veredeln.nach_blender(n, list(n.teile)) for n in netze]
    for o, n in zip(alle, netze):
        for m in n.teile:
            o.data.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
        o.select_set(True)
    bpy.context.view_layer.objects.active = alle[0]
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT'), bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(udim_source='CLOSEST_UDIM', rotate=True, scale=True, margin_method='ADD', margin=rand, shape_method='CONCAVE')
    bpy.ops.object.mode_set(mode='OBJECT')
    aus = []
    for o, n in zip(alle, netze):
        a = np.empty(len(o.data.loops) * 3, np.float32)
        o.data.attributes['n0'].data.foreach_get('vector', a)
        o.data.normals_split_custom_set(a.reshape(-1, 3))
        r = aus_blender(o)
        r.name, r.ort = n.name, n.ort
        aus.append(r)
    return aus


def bogen(netze, klein=.40):
    """Neuer Bogen für die Außenteile. „neben“ bekommt weniger Platz: dafür kurz verkleinert"""
    gross, kl = [], []
    for n in netze:
        a, b = Netz(n.name, n.ort), Netz(n.name, n.ort)
        a.teile = {m: t for m, t in n.teile.items() if m != 'neben'}
        b.teile = {m: [(p * klein, q, u, i) for p, q, u, i in t] for m, t in n.teile.items() if m == 'neben'}
        gross.append(a), kl.append(b)
    da = [n for n in kl if n.teile]
    aus = veredeln.atlas(gross + da)
    aus = packen(aus)
    for n, k in zip(da, aus[len(gross):]):
        aus[kl.index(n)].teile['neben'] = [(p / klein, q, u, i) for p, q, u, i in k.teile['neben']]
    return aus[:len(gross)]


# ---------- Lack ----------
def pinsel(text, keim, hoch=300):
    """Von Hand gepinselt: Buchstaben tanzen, Ränder fransen, Borsten ziehen Streifen, ein paar Nasen laufen"""
    r, x, teile = np.random.default_rng(keim), 0, []
    for b in text:
        if b == ' ':
            x += int(hoch * .30)
            continue
        im = Image.fromarray((schrift(b, hoch) * 255).astype(np.uint8))
        im = im.resize((int(im.width * r.uniform(.80, .90)), int(im.height * r.uniform(.94, 1.06)))).rotate(r.uniform(-3.5, 3.5), expand=True, resample=Image.BICUBIC)
        teile.append((x, int(r.uniform(-.04, .04) * hoch), im))
        x += im.width + int(hoch * .035)
    B = Image.new('L', (x + 80, int(hoch * 1.55)))
    for a, y, im in teile:
        B.paste(255, (a + 40, int(hoch * .22) + y), im)
    M = np.asarray(B.filter(ImageFilter.GaussianBlur(5)), np.float32) / 255
    h, w = M.shape
    rau = lambda sx, sy: (lambda q: q / (np.abs(q).max() + 1e-6))(ndimage.gaussian_filter(r.normal(size=(h, w)).astype(np.float32), (sy, sx)))
    Y, X = np.mgrid[:h, :w].astype(np.float32)
    M = ndimage.map_coordinates(M, (Y + 9 * rau(28, 20) + 3 * rau(4, 4), X + 9 * rau(20, 28) + 3 * rau(4, 4)), order=1)
    M = glatt(.42, .58, M)
    for _ in range(max(2, len(teile) // 3)):  # Nasen
        a, _, im = teile[r.integers(len(teile))]
        sp = a + 40 + int(im.width * r.uniform(.2, .8))
        z = np.flatnonzero(M[:, min(sp, w - 1)] > .5)
        if len(z):
            l = int(hoch * r.uniform(.10, .28))
            b = 5.5 * np.clip(1.15 - np.maximum(Y - z[-1], 0) / l * .5, 0, 2)
            M = np.maximum(M, glatt(b + 1.5, b - 1.5, np.abs(X - sp)) * (Y > z[-1] - 12) * (Y < z[-1] + l))
    return M * (.80 + .20 * glatt(-.35, .25, rau(60, 1.6)))


def stempel(M, u, v, mu, mv, breite):
    """Bild mittig auf (mu, mv), Seitenverhältnis bleibt"""
    h, w = M.shape
    x, y = ((u - mu) / breite + .5) * w - .5, h / 2 - (v - mv) / breite * w - .5
    return ndimage.map_coordinates(M, (y, x), order=1, cval=0)


def bemale(netze, g):
    """Grundlack auf dem Bogen → Bilder für veredeln.bilder"""
    P, N, U, T, S, namen = dreiecke(netze)
    mein = np.flatnonzero(np.isin(S, [namen.index(m) for m in LACK if m in namen]))
    tri, ba = raster(U[mein], g)
    da = tri >= 0
    t = mein[tri[da]]
    k = np.c_[1 - ba[da].sum(1), ba[da]].astype(np.float32)
    p, n = (np.einsum('ij,ijk->ik', k, X[t].astype(np.float32)) for X in (P, N))
    teil, stoff = np.array([x.name for x in netze])[T[t]], np.array(namen)[S[t]]
    x, y, z = p.T
    R, ax = Rauschen(3), np.abs(x)
    gr, mi, fe = R(p, .55), R(p + 5, .09), R(p + 9, .02, 2)
    seite = (np.abs(n[:, 0]) > .45) & (ax > .6)
    f = np.tile(TUERKIS, (len(t), 1))
    gl, me = np.full(len(t), .70, np.float32), np.zeros(len(t), np.float32)

    def auf(farbe, m, glanz=None, metall=None):
        m = np.clip(m, 0, 1).astype(np.float32)
        f[:] += (farbe - f) * m[:, None]
        if glanz is not None:
            gl[:] += (glanz - gl) * m
        if metall is not None:
            me[:] += (metall - me) * m
    pick = lambda a, b, v: glatt(a, b, v)
    abge = lambda a: pick(a, a + .12, .55 * mi + .45 * fe + .25 * (gr - .5))  # wo alte Farbe noch hält
    lackiert = np.isin(stoff, ['lack', 'neben'])
    # Zweifarbig: Creme zwischen Zierleiste und Schweller und auf dem Dach
    auf(CREME, lackiert * seite * pick(1.118, 1.114, y) * pick(.700, .704, y) * (z < 2.16) * (z > -2.77) * (teil != 'klappe'))
    auf(CREME, lackiert * pick(1.895, 1.90, y + .012 * (n[:, 1] < .2)) * np.char.startswith(teil, 'karosse'))
    auf(GRUND, lackiert * (teil == 'tuer_r') * abge(.16), .34)  # Ersatztür, nur grundiert
    auf(TUERKIS * .55 + .08, lackiert * (teil == 'tuer_r') * pick(.62, .70, gr) * .8, .45)
    innen_bett = (z < -.47) & (z > -2.80) & (ax < .83) & (y < 1.392) & (teil == 'karosse')
    auf(np.array([.075, .075, .078], np.float32), lackiert * innen_bett, .30)
    auf(np.array([.06, .055, .05], np.float32), lackiert * (teil == 'karosse') * (z > 2.17) * (y > .89) * (y < 1.13) * (z < 2.335) * (ax < .93), .25)  # hinter dem Grill
    # Zierleiste, Blenden, Stoßstangen blank
    leiste = lackiert * seite * (ax > .985) * pick(1.126, 1.128, y) * pick(1.206, 1.204, y) * np.isin(teil, ['karosse', 'tuer_l', 'tuer_r'])
    auf(np.array([.60, .59, .56], np.float32), leiste * abge(.06), .74, .95)
    auf(np.array([.36, .355, .35], np.float32), (stoff == 'chrom') * np.char.startswith(teil, 'stoss'), .62, .9)
    rahmen = lackiert * (teil == 'karosse') * (z > 2.335) * (y < 1.215) * (y > .86) * (n[:, 2] > -.2) * (ax < .965)
    auf(np.array([.60, .59, .56], np.float32), rahmen * abge(.05), .72, .95)
    for m, c, a, b in (('chrom', (.66, .65, .62), .84, 1.), ('schwarz', (.050, .050, .052), .42, 0), ('gummi', (.040, .039, .038), .22, 0)):
        auf(np.array(c, np.float32), (stoff == m) * ~np.char.startswith(teil, 'stoss'), a, b)
    # Spiegel und Griffe
    auf(np.array([.05, .05, .052], np.float32), lackiert * np.isin(teil, ['tuer_l', 'tuer_r']) * ((ax > 1.03) | ((z > .575) & (z < .675) & (ax > .985) & (y > 1.222) & (y < 1.345))), .45)
    auf(np.array([.60, .59, .56], np.float32), lackiert * np.isin(teil, ['tuer_l', 'tuer_r']) * (z > -.262) * (z < -.053) * (y > 1.25) * (y < 1.298) * (ax > .962), .78, 1)
    for a, b in ((1.90, 2.065), (-2.52, -2.355)):  # Seitenreflektoren
        auf(np.array([.55, .17, .02], np.float32), lackiert * (z > a) * (z < b) * (y > 1.152) * (y < 1.191) * (ax > 1.0), .8, 0)
    # Schrift: auf dem glatten Streifen über der Zierleiste, weg von Radlauf und Fugen
    M = pinsel('SCHROTT ODER TOT', 3)
    haelt = .35 + .65 * abge(.10)
    for q in (1, -1):
        auf(CREME * 1.06, lackiert * (x * q > .85) * (teil == 'karosse') * (z < -.5) * (n[:, 0] * q > .2) * stempel(M, -z * q, y, 1.70 * q, 1.291, 1.98) * haelt, .42)
    auf(CREME * 1.06, lackiert * (teil == 'klappe') * (n[:, 2] < -.3) * stempel(pinsel('FRISS STAUB', 8), -x, y, 0, 1.030, .86) * haelt, .42)
    # Großes Kreuz auf der Haube, zwei Pinselzüge
    strich = lambda a, b: pick(.066, .056, np.abs(a) + .010 * (mi - .5)) * pick(.50, .47, np.abs(b) + .05 * (R(p * np.array([8, 1, 1], np.float32), .06, 2) - .5))
    u, v = x * .74 + (z - 1.74) * .67, -x * .67 + (z - 1.74) * .74
    auf(ROT, (teil == 'haube') * lackiert * (n[:, 1] > .4) * np.maximum(strich(u, v), strich(v, u)) * (.5 + .5 * abge(.16)), .45)
    F, MA = np.zeros((g, g, 3), np.float32), np.zeros((g, g, 4), np.float32)
    F[da], MA[da] = np.clip(f, 0, 1), np.c_[me, np.ones_like(me), np.ones_like(me), gl]
    i = ndimage.distance_transform_edt(~da, return_distances=False, return_indices=True)
    def bild(a, art):  # veredeln liest Bilder als Datei
        o = io.BytesIO()
        Image.fromarray((a[i[0], i[1]] * 255).round().astype(np.uint8), art).save(o, 'PNG', compress_level=1)
        return o.getvalue()
    satz = dict(farbe=bild(F, 'RGB'), maske=bild(MA, 'RGBA'))
    # Wo Rost zuerst frisst: Radläufe, Schweller, Ladekante, Haubenkante
    rad = np.minimum(np.hypot(z - 1.6, y - .45), np.hypot(z + 1.6, y - .45))
    wo = np.maximum.reduce([pick(.70, .58, rad) * (ax > .80), pick(.74, .60, y), pick(1.355, 1.39, y) * (z < -.44), .8 * pick(1.35, 1.29, y) * (z > 2.2) * (y > 1.2), .55 * (teil == 'klappe') * pick(.95, .84, y)]) * lackiert
    W = np.zeros((g, g), np.float32)
    W[da] = glatt(.40, .60, wo * .78 + .30 * (gr - .5) + .30 * (mi - .5))
    return satz, W[i[0], i[1]]


def lackbilder(netze, g):
    """Zwei Durchgänge mit veredeln (gebraucht und verrottet), gemischt nach Lage. Schatten nur einmal backen"""
    satz, W = bemale(netze, g)
    stoffe = [m for m in LACK if any(m in n.teile for n in netze)]
    alt, lager = veredeln.backe, []

    def backe(*a, **k):
        if not lager:
            lager.append(alt(*a, **k))
        return lager[0]
    veredeln.backe = backe
    try:
        werte = dict(neben=dict(art='lack'), chrom=dict(art='metall'), schwarz=dict(art='kunststoff'), gummi=dict(art='gummi'))
        eins, zwei = (veredeln.bilder(netze, r, g, 3, werte, None, {m: satz for m in stoffe}, stoffe, ()) for r in (
            dict(kanten=.55, kratzer=.60, rost=.45, staub=.36, laeufer=.60, fugen=.60, abwechslung=.55),
            dict(kanten=1, kratzer=.60, rost=1, staub=.42, laeufer=.90, fugen=.70, abwechslung=.80)))
    finally:
        veredeln.backe = alt
    return {k: (eins[k] + (zwei[k].astype(np.float32) - eins[k]) * W[..., None]).round().astype(np.uint8) for k in eins}


def eins(netze):
    """Mehrere Stoffe zu einem Netz"""
    o, r = 0, dict(mat=netze[0]['mat'])
    I = []
    for n in netze:
        I.append(n['I'] + o)
        o += len(n['P'])
    return dict(r, I=np.vstack(I), **{k: np.vstack([n[k] for n in netze]) for k in 'PNU'})


def sammeln(netze):
    """Je Stoff ein Netz"""
    return [eins([n for n in netze if n['mat'] == m]) for m in dict.fromkeys(n['mat'] for n in netze)]
