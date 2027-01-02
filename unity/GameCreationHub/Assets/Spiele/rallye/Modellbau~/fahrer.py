#!/usr/bin/env python3
"""Lenkrad, Handschuhe, Arme und Fahrer des Vuk 17 Evo. Achsen und Ursprünge wie im alten rallye-auto.py (siehe VERTRAG.md).
Hände: „Motorcycle Glove“ von yanix (CC-BY 4.0, CREDITS.md) aus dem Motocross-Spiel, hier an den Lenkradkranz gebogen, Zeigefinger geschlossen, neue Felder, Nähte, Stulpe.
Ärmel: Der Stoff wird gerechnet (Gitter aus Fäden, das über dem Arm zusammengeschoben wird), die Falten sind also echte Stauchfalten.
python3 fahrer.py            Dreiecke zählen
python3 fahrer.py bilder     Texturen/anzug_normal.png und handschuh_normal.png (kachelbar; Kachel .12 m und .08 m)"""
import sys
from pathlib import Path

import numpy as np

HIER = Path(__file__).resolve().parent
sys.path[:0] = [str(HIER), str(HIER.parents[2] / 'Basis/Modellbau~')]
from formen import V, Netz, dreh, einheit, glb_lesen, lage  # noqa: E402

SPIELE = HIER.parents[1]
TEX = SPIELE / 'rallye/Texturen'
R_KRANZ, R_DICK = 0.175, 0.0165
HANDGELENK = V(0.050, -0.023, -0.160)  # Wagen.HANDGELENK, vom Kranz aus gemessen
UNTERARM_IN_HAND = V(-0.13, 0.74, 0.66)  # Richtung Ellbogen → Handgelenk im Raum der Hand, Lenkung gerade
AUGE = V(0.35, 1.18, -0.25)


# ---------- Werkzeug ----------
def eins(a):
    return a / (np.linalg.norm(a, axis=-1, keepdims=True) + 1e-12)


def weich(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def normalen(P, I):
    """Glatte Normalen, gleiche Orte zählen als eine Ecke"""
    _, nr = np.unique(np.round(P * 50000).astype(np.int64), axis=0, return_inverse=True)
    nr = nr.reshape(-1)
    F = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
    N = np.zeros((nr.max() + 1, 3))
    for k in range(3):
        np.add.at(N, nr[I[:, k]], F)
    return eins(N)[nr]


def schneide(P, N, U, I, f, rest=()):
    """Trennt ein Netz sauber an f = 0. Zurück: (drin, draußen, Schnittkanten); rest = weitere Werte je Ecke, die mitwandern"""
    A = np.c_[P, N, U, np.column_stack(rest) if len(rest) else np.zeros((len(P), 0))]
    f = np.where(np.abs(f) < 1e-9, 1e-9, f)
    neu, wo, seg = [], {}, []
    basis = len(A)

    def punkt(a, b):
        k = (min(a, b), max(a, b))
        if k not in wo:
            t = f[k[0]] / (f[k[0]] - f[k[1]])
            wo[k] = basis + len(neu)
            neu.append(A[k[0]] * (1 - t) + A[k[1]] * t)
        return wo[k]

    plus = f > 0
    z = plus[I].sum(1)
    drin, drau = [I[z == 3]], [I[z == 0]]
    for t in I[(z == 1) | (z == 2)]:
        allein = plus[t].sum() == 1
        k = int(np.flatnonzero(plus[t] == allein)[0])
        a, b, c = t[k], t[(k + 1) % 3], t[(k + 2) % 3]
        d, e = punkt(a, b), punkt(a, c)
        (drin if allein else drau).append(np.array([[a, d, e]]))
        (drau if allein else drin).append(np.array([[d, b, c], [d, c, e]]))
        seg.append((d, e))
    A = np.vstack([A, neu]) if neu else A

    def satz(l):
        l = np.vstack(l)
        u, nr = np.unique(l, return_inverse=True)
        q = A[u]
        return q[:, :3], eins(q[:, 3:6]), q[:, 6:8], nr.reshape(-1, 3), [q[:, 8 + i] for i in range(len(rest))]
    return satz(drin), satz(drau), (A[:, :3], eins(A[:, 3:6]), seg)


def ketten(P, N, seg):
    """Schnittkanten zu Linien verbinden: [(Punkte, Normalen)]"""
    _, nr = np.unique(np.round(P * 20000).astype(np.int64), axis=0, return_inverse=True)
    nr = nr.reshape(-1)
    ort, nach = {}, {}
    for a, b in seg:
        i, j = int(nr[a]), int(nr[b])
        if i != j:
            ort[i], ort[j] = a, b
            nach.setdefault(i, set()).add(j)
            nach.setdefault(j, set()).add(i)
    aus = []
    while nach:
        start = next((k for k, v in nach.items() if len(v) == 1), next(iter(nach)))
        zug, k = [start], start
        while nach.get(k):
            m = nach[k].pop()
            nach[m].discard(k)
            if not nach[k]:
                del nach[k]
            zug.append(m)
            k = m
        nach.pop(k, None)
        if len(zug) > 3:
            e = [ort[i] for i in zug]
            aus.append((P[e], N[e]))
    return aus


def gleichmaessig(P, N, schritt):
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    t = np.linspace(0, s[-1], max(2, int(s[-1] / schritt) + 1))
    Q = np.column_stack([np.interp(t, s, P[:, k]) for k in range(3)])
    return Q, eins(np.column_stack([np.interp(t, s, N[:, k]) for k in range(3)]))


def naht(n, mat, P, N, stich=0.0034, breit=0.0009, hoch=0.0007, versatz=0.0):
    """Echte Stiche: kleine flache Dächer auf dem Stoff"""
    Q, M = gleichmaessig(P, N, stich)
    a, b, m = Q[:-1], Q[1:], eins(M[:-1] + M[1:])
    d = b - a
    q = eins(np.cross(m, d)) * breit / 2
    o = eins(np.cross(m, d)) * versatz
    a, b = a + d * 0.16 + o, b - d * 0.16 + o
    u, h = -m * 0.0004, m * hoch
    X = np.stack([a + q + u, a - q + u, a + d * 0.15 + h, b + q + u, b - q + u, b - d * 0.15 + h], 1)
    F = np.array([(0, 2, 5), (0, 5, 3), (1, 4, 5), (1, 5, 2)])
    k = len(X)
    if k:
        I = (np.arange(k)[:, None, None] * 6 + F).reshape(-1, 3)
        Nn = np.tile(m[:, None], (1, 6, 1))
        Nn[:, [0, 3]] = eins(m + eins(q))[:, None]
        Nn[:, [1, 4]] = eins(m - eins(q))[:, None]
        X = X.reshape(-1, 3)
        n.tri(mat, X, I, Nn.reshape(-1, 3), X[:, :2])


def paspel(n, mat, P, N, r=0.001, schritt=0.004, ecken=5):
    Q, M = gleichmaessig(P, N, schritt)
    zu = np.linalg.norm(P[0] - P[-1]) < schritt
    T = eins(np.roll(Q, -1, 0) - np.roll(Q, 1, 0)) if zu else eins(np.gradient(Q, axis=0))
    S = eins(np.cross(T, M))
    w = np.arange(ecken) * 2 * np.pi / ecken
    K = np.cos(w)[None, :, None] * S[:, None] + np.sin(w)[None, :, None] * M[:, None]
    flaeche(n, mat, Q[:, None] + K * r, rund=True, N=K)


def flaeche(n, mat, R, rund=True, N=None, U=None, maske=None, um=False):
    """Gitter R[j][i] mit durchgehend glatten Normalen; mat = Name oder Funktion (Spalte, Reihe) → Name"""
    m, k = R.shape[:2]
    P = R.reshape(-1, 3)
    J, K = np.meshgrid(np.arange(m - 1), np.arange(k if rund else k - 1), indexing='ij')
    J, K = J.ravel(), K.ravel()
    a, b = J * k + K, J * k + (K + 1) % k
    c, d = a + k, b + k
    I = np.stack([np.c_[a, b, c], np.c_[b, d, c]], 1)
    if um:
        I = I[:, :, ::-1]
    N = normalen(P, I.reshape(-1, 3)) if N is None else eins(N.reshape(-1, 3))
    # Normalen müssen zur Umlaufrichtung passen
    F = np.cross(P[I[:, 0, 1]] - P[I[:, 0, 0]], P[I[:, 0, 2]] - P[I[:, 0, 0]])
    if (F * N[I[:, 0, 0]]).sum() < 0:
        I, F = I[:, :, ::-1], -F
    if rund:  # Schläuche zeigen nach außen, sonst sieht man in Unity hindurch
        mitte = R.mean(1)[J]
        if (F * (P[I[:, 0]].mean(1) - mitte)).sum() < 0:
            I, N = I[:, :, ::-1], -N
    if U is None:
        du = np.r_[0, np.cumsum(np.linalg.norm(np.diff(R, axis=1).mean(0), axis=1))]
        dv = np.r_[0, np.cumsum(np.linalg.norm(np.diff(R, axis=0), axis=2).mean(1))]
        U = np.stack(np.meshgrid(du, dv), -1)
    U = U.reshape(-1, 2)
    U2 = U
    if rund:  # Naht: letzte Spalte bekommt eigene Ecken
        weite = 2 * U.reshape(m, k, 2)[:, -1] - U.reshape(m, k, 2)[:, -2]
        P, N, U2 = np.vstack([P, R[:, 0]]), np.vstack([N, N.reshape(m, k, 3)[:, 0]]), np.vstack([U, weite])
        letzte = K == k - 1
        I = I.copy()
        t = I[letzte]
        I[letzte] = np.where(t % k == 0, m * k + t // k, t)
    namen = np.array([mat] * len(J)) if isinstance(mat, str) else np.asarray(mat(K, J))
    gut = np.ones(len(J), bool) if maske is None else maske(K, J)
    for x in np.unique(namen):
        t = I[(namen == x) & gut].reshape(-1, 3)
        u, nr = np.unique(t, return_inverse=True)
        n.tri(x, P[u], nr.reshape(-1, 3), N[u], U2[u])


def rauschen(x, y, saat, n=6, f=(20, 60)):
    z = np.random.default_rng(saat)
    return sum(np.sin(x * np.round(z.uniform(0, 3)) + y * z.uniform(*f) + z.uniform(0, 6.28)) * z.uniform(0.4, 1) for _ in range(n)) / n


# ---------- Stoff ----------
def aermel(koerper, schnitt, oben, unten, laenge, saat, n=60, m=72, schritte=420, schwer=(0, 0, 0)):
    """Schlauch aus Stoff über einem Arm entlang y. koerper(y) → (Halbachsen x, z), schnitt(t) → Stoffradius, oben/unten(w) → Höhe der festen Ränder,
    laenge = Stofflänge / Weg. Zurück: Gitter [m][n][3], Stoffmaße U"""
    w = np.arange(n) * 2 * np.pi / n
    t = np.linspace(0, 1, m)
    o, u = oben(w), unten(w)
    weg = (u - o).mean()
    rad = schnitt(t)
    du, dv = 2 * np.pi * rad / n, weg * laenge / (m - 1)
    Y = o[None] + (u - o)[None] * t[:, None]
    ax, az = koerper(Y)
    spiel = 1.10 + 0.05 * rauschen(w[None], Y, saat)
    X = np.stack([np.cos(w)[None] * np.maximum(ax * spiel, rad[:, None] * .93), Y, np.sin(w)[None] * np.maximum(az * spiel, rad[:, None] * .93)], -1)
    z = np.random.default_rng(saat)
    X[1:-1] += z.normal(0, 0.0006, X[1:-1].shape)
    alt = X.copy()
    fest0, fest1 = X[0].copy(), X[-1].copy()

    def paar(a, b, ruhe, k, nur_druck=False):
        d = b - a
        l = np.sqrt((d * d).sum(-1)) + 1e-9
        c = (l - ruhe) / l * 0.5 * k
        if nur_druck:
            c = np.minimum(c, 0)
        return d * c[..., None]

    dia = np.sqrt((0.5 * (du[1:] + du[:-1])) ** 2 + dv ** 2)[:, None]
    for s in range(schritte):
        v = (X - alt) * 0.90
        alt = X.copy()
        X = X + v + np.array(schwer) * 1e-5
        for _ in range(5):
            for g in (0, 1):  # längs
                a, b = X[g:-1:2], X[g + 1::2]
                q = paar(a, b, dv, 1)
                X[g:-1:2], X[g + 1::2] = a + q, b - q
            for g in (0, 1):  # rundum
                i, j = np.arange(g, n, 2), (np.arange(g, n, 2) + 1) % n
                q = paar(X[:, i], X[:, j], du[:, None], 0.9)
                X[:, i] += q
                X[:, j] -= q
            for r in (1, -1):  # schräg
                B = np.roll(X, -r, 1)
                for g in (0, 1):
                    q = paar(X[g:-1:2], B[g + 1::2], dia[g::2], 0.35)
                    X[g:-1:2] += q
                    X[g + 1::2] -= np.roll(q, r, 1)
                    B = np.roll(X, -r, 1)
            # biegen: übernächste Nachbarn halten Abstand
            q = paar(X[:-3], X[3:], dv * 3, 0.10, True)
            X[:-3] += q
            X[3:] -= q
            B = np.roll(X, -2, 1)
            q = paar(X, B, du[:, None] * 2, 0.05, True)
            X += q - np.roll(q, 2, 1)
            # Arm
            ax, az = koerper(X[..., 1])
            e = np.sqrt((X[..., 0] / ax) ** 2 + (X[..., 2] / az) ** 2)
            f = np.maximum(1, 1 / np.maximum(e, .2))
            X[..., 0] *= f
            X[..., 2] *= f
            X[0], X[-1] = fest0, fest1
    for _ in range(1):  # Zacken unter Gittergröße glätten
        X[1:-1] = X[1:-1] * 0.6 + 0.1 * (X[2:] + X[:-2] + np.roll(X, 1, 1)[1:-1] + np.roll(X, -1, 1)[1:-1])
    U = np.stack(np.broadcast_arrays(w[None] * rad.mean(), t[:, None] * weg * laenge), -1).copy()
    return X, U


def arme():
    """Beide Glieder auf der y-Achse: Ursprung oben, Ende bei y = Länge. −z liegt im Auto oben, die Ellbogenbeuge auch: dort staut sich der Stoff"""
    n = 48

    def farbe():
        def f(K, J):
            d = np.abs((K + 0.5) - 36)  # Spalte 36 = −z
            o = np.where(d < 2, 'anzug_weiss', np.where(d < 3, 'anzug_rot', 'anzug'))
            return o
        return f

    def kappe(l, X, y, h):
        """Halbkugel unter dem offenen Ende, damit bei jeder Beuge Stoff zu sehen ist"""
        mitte = X.mean(0)
        R = [mitte + (X - mitte) * np.cos(a) * 0.985 + V(0, h * np.sin(a), 0) for a in np.linspace(0, np.pi / 2 - 0.06, 8)]
        flaeche(l, 'anzug', np.asarray(R))

    # Unterarm
    u = Netz('unterarm')

    def k_u(y):
        t = np.clip(y / 0.27, -.1, 1.05)
        return np.interp(t, (0, .25, .6, .85, 1), (.047, .047, .040, .032, .030)), np.interp(t, (0, .25, .6, .85, 1), (.044, .041, .034, .0265, .025))
    stoff = lambda t: np.interp(t, (0, .25, .6, .88, 1), (.0560, .0560, .0500, .0425, .0355))
    X, U = aermel(k_u, stoff, lambda w: 0.002 - 0.020 * np.sin(w), lambda w: 0.2405 + 0 * w, 1.20, 5, n=n, m=55, schwer=(0, 0, 1.0))
    flaeche(u, farbe(), X, U=U)
    kappe(u, X[0], 0, -0.045)
    # Strickbund: schmal, gerippt, der Ärmel bauscht sich darüber
    w = np.arange(96) * 2 * np.pi / 96
    R = []
    for y, r in ((.2375, .0285), (.2415, .0318), (.2440, .0335), (.254, .0323), (.285, .0300)):
        rr = r + 0.0007 * np.where(np.arange(96) % 4 < 2, 1, -1)
        R.append(np.c_[np.cos(w) * rr * 1.08, np.full(96, y), np.sin(w) * rr * 0.92])
    flaeche(u, 'anzug_rot', np.asarray(R), U=np.stack(np.broadcast_arrays(w[None] * .004, np.array([q[1] for q in R])[:, :1] * .1), -1).copy())  # Strick: fast glatte Stelle der Textur

    # Oberarm
    o = Netz('oberarm')

    def k_o(y):
        t = np.clip(y / 0.29, -.1, 1.1)
        return np.interp(t, (0, .4, .8, 1), (.056, .053, .046, .046)), np.interp(t, (0, .4, .8, 1), (.058, .053, .046, .045))
    X, U = aermel(k_o, lambda t: np.interp(t, (0, .4, .8, 1), (.066, .063, .058, .057)), lambda w: -0.02 + 0 * w, lambda w: 0.285 + 0.018 * np.sin(w), 1.15, 11, n=n, m=44, schwer=(0, 0, 1.0))
    flaeche(o, farbe(), X, U=U)
    kappe(o, X[-1], 0, 0.045)
    kappe(o, X[0], 0, -0.03)
    return [o, u]


# ---------- Hände ----------
def handschuh_quelle():
    """Linker Handschuh in Griffhaltung, Griffmitte im Ursprung: x am Griff nach außen, y Handrücken, z zu den Fingern"""
    import json
    import struct
    b = (SPIELE / 'motocross/CCBY/fahrer_arme.glb').read_bytes()
    nj = struct.unpack('<I', b[12:16])[0]
    j = json.loads(b[20:20 + nj])

    def acc(i):
        a = j['accessors'][i]
        v = j['bufferViews'][a['bufferView']]
        k = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]
        dt = np.dtype({5126: '<f4', 5125: '<u4', 5123: '<u2', 5121: 'u1'}[a['componentType']])
        o, s, c = 28 + nj + v.get('byteOffset', 0) + a.get('byteOffset', 0), v.get('byteStride', k * dt.itemsize), a['count']
        r = np.frombuffer(b, np.uint8, (c - 1) * s + k * dt.itemsize, o)
        return r[np.arange(c)[:, None] * s + np.arange(k * dt.itemsize)[None]].copy().view(dt).reshape(c, k)
    q = j['meshes'][0]['primitives'][0]
    P, UV, J, W = (acc(q['attributes'][k]) for k in ('POSITION', 'TEXCOORD_0', 'JOINTS_0', 'WEIGHTS_0'))
    I = acc(q['indices']).reshape(-1, 3).astype(int)
    namen = [j['nodes'][k]['name'] for k in j['skins'][0]['joints']]
    G = np.zeros((len(P), len(namen)))
    np.add.at(G, (np.arange(len(P))[:, None], J), W)
    haupt = np.array(namen)[G.argmax(1)]
    gut = np.isin(haupt, ['Hand links', 'Zeige1 links', 'Zeige2 links', 'Zeige3 links'])[I].all(1)
    I = I[gut]
    e, I = np.unique(I, return_inverse=True)
    knoten = {k['name']: k for k in j['nodes']}
    return P[e].astype(float) - V(.325, 1.165, .225), UV[e].astype(float), I.reshape(-1, 3), [G[e, namen.index(f'Zeige{k} links')] for k in (1, 2, 3)], [knoten[f'Zeige{k} links'] for k in (1, 2, 3)], knoten['Hand links']


def quat(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def zeigefinger(P, G, knochen, hand):
    """Der Zeigefinger lag auf dem Hebel. Hier schließt er sich um den Kranz wie die anderen"""
    M = lage((0, 0, 0), quat(hand['rotation']))
    ruhe = []
    for k in knochen:
        M = M @ lage(k['translation'], quat(k['rotation']))
        ruhe.append(M)

    def biege(w):
        M, D = lage((0, 0, 0), quat(hand['rotation'])), []
        for k, r, a in zip(knochen, ruhe, w):
            M = M @ lage(k['translation'], quat(k['rotation']) @ dreh(a))
            D.append(M @ np.linalg.inv(r))
        rest = np.clip(1 - sum(G), 0, 1)
        return P * rest[:, None] + sum(g[:, None] * (P @ d[:3, :3].T + d[:3, 3]) for g, d in zip(G, D))
    best = None
    for a in range(-7, 50, 7):
        for b in range(-20, 61, 8):
            for c in range(-20, 61, 10):
                Q = biege((a, b, c))
                f = 0
                for g, ziel in zip(G, ((.0170, .0375), (-.0060, .0315), (-.0225, .0195))):  # so liegen die Glieder des Mittelfingers
                    f += ((Q[g > .6].mean(0)[1:] - ziel) ** 2).sum()
                if best is None or f < best[0]:
                    best = (f, (a, b, c), Q)
    return best[2]


def vieleck(UV, ecken, rund=0.0):
    """Abstand zum Vieleck (Bildpunkte der Vorlage), innen positiv"""
    p = np.c_[UV[:, 0] * 1024, (UV[:, 1] * 2048 - 1080) / 2]
    E = np.asarray(ecken, float)
    d, drin = np.full(len(p), 1e9), np.zeros(len(p), bool)
    for a, b in zip(E, np.roll(E, -1, 0)):
        k = b - a
        t = np.clip(((p - a) @ k) / (k @ k), 0, 1)
        d = np.minimum(d, np.linalg.norm(p - a - t[:, None] * k, axis=1))
        kreuz = (a[1] > p[:, 1]) != (b[1] > p[:, 1])
        x = a[0] + (p[:, 1] - a[1]) / (b[1] - a[1] + 1e-12) * k[0]
        drin ^= kreuz & (p[:, 0] < x)
    return np.where(drin, d, -d) + rund


RUECKEN = [(62, 180), (125, 157), (210, 152), (300, 158), (372, 190), (405, 217), (432, 268), (412, 296), (335, 326), (268, 338), (208, 316), (155, 262), (62, 243), (52, 210)]
MITTE = [(122, 192), (190, 182), (270, 192), (345, 222), (375, 250), (355, 275), (310, 280), (230, 262), (160, 232)]
KNOECHEL = [[(64, 130), (92, 114), (128, 142), (122, 154), (84, 152)], [(236, 94), (280, 94), (284, 122), (274, 135), (230, 132), (228, 112)], [(390, 152), (430, 135), (460, 150), (446, 166), (406, 171)],
            [(444, 228), (500, 222), (510, 236), (500, 248), (448, 248)], [(264, 50), (296, 44), (303, 58), (294, 72), (262, 70)], [(470, 122), (512, 110), (527, 122), (512, 134), (478, 136)], [(540, 226), (586, 219), (591, 232), (545, 240)]]


def hand_links():
    P, UV, I, G, knochen, hand = handschuh_quelle()
    P = zeigefinger(P, G, knochen, hand)
    # Kranz ist dünner als der Lenkergriff: Leder rückt nach, nichts steckt im Kranz
    r = np.hypot(P[:, 1], P[:, 2])
    nah = np.abs(P[:, 0]) < .062
    ziel = np.maximum(R_DICK + .0006, r - .0016 * (1 - weich(r, .02, .045)))
    k = np.where(nah, ziel / np.maximum(r, 1e-6), 1)
    P[:, 1:] *= k[:, None]
    # Felder auf dem Handrücken anheben (Polster)
    N = normalen(P, I)
    _, nr = np.unique(np.round(P * 50000).astype(np.int64), axis=0, return_inverse=True)
    fr, fm = vieleck(UV, RUECKEN), vieleck(UV, MITTE, 4)
    fk = np.max([vieleck(UV, k, 1) for k in KNOECHEL], axis=0)
    h = .0010 * weich(fr, -4, 8) + .0016 * weich(fm, 0, 16) + .0016 * weich(fk, -2, 9)
    nr = nr.reshape(-1)
    hh = np.zeros(nr.max() + 1)
    np.maximum.at(hh, nr, h)
    P = P + N * hh[nr][:, None]
    # in den Raum der Hand am Kranz: (x, y, z) → (y, −x, z); Griff leicht schräg
    P = np.c_[P[:, 1], -P[:, 0], P[:, 2]]
    P[:, 1] += .004
    # Was unter der Stulpe oder innen am Kranz liegt, sieht niemand
    unter = np.hypot(P[:, 0], P[:, 2]) < R_DICK + .0016
    I = I[~(unter[I].all(1) | (P[I][:, :, 2] < -.0765).any(1))]
    P = biege_hand(P)
    # Daumenpolster: das Feld, das der Fahrer sieht
    a, b = V(-.006, .046, -.050), V(-.0265, .0395, -.0165)
    t = np.clip(((P - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
    fd = .0098 - np.linalg.norm(P - a - t[:, None] * (b - a), axis=1) + .002 * t
    N = normalen(P, I)
    P = P + N * (.0013 * weich(fd, -.001, .0035))[:, None]
    return P, UV, I, (fr, fm, fk, fd)


def rueckgrat():
    """Mittellinie Mittelhand → Handgelenk → Ärmel: fängt am Kranz an und läuft im Unterarm aus"""
    a, e = V(.033, .002, -.030), HANDGELENK
    u = einheit(UNTERARM_IN_HAND)
    ta, te = V(.10, -.10, -1.0) * .125, -u * .150
    t = np.linspace(0, 1, 60)[:, None]
    C = (2 * t ** 3 - 3 * t ** 2 + 1) * a + (t ** 3 - 2 * t ** 2 + t) * ta + (-2 * t ** 3 + 3 * t ** 2) * e + (t ** 3 - t ** 2) * te
    C = np.vstack([C, e - u * np.linspace(.002, .05, 20)[:, None]])
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]
    T = eins(np.gradient(C, s, axis=0))
    return C, s, T


def auf_rueckgrat(s, a, b):
    """Punkt bei Bogenlänge s, a nach außen (Handrücken), b am Kranz hinauf"""
    C, S, T = rueckgrat()
    c = np.column_stack([np.interp(s, S, C[:, k]) for k in range(3)])
    t = eins(np.column_stack([np.interp(s, S, T[:, k]) for k in range(3)]))
    x = eins(V(1, 0, 0) - t * t[:, :1])
    y = np.cross(x, t) * 1.0
    y *= np.sign(y[:, 1:2])
    return c + x * np.asarray(a)[:, None] + y * np.asarray(b)[:, None]


def biege_hand(P):
    s = -.030 - P[:, 2]
    g = weich(s, -.012, .02)
    mx, my = .033 + .04 * np.maximum(s, 0), .002
    Q = auf_rueckgrat(np.maximum(s, 0), P[:, 0] - mx, P[:, 1] - my)
    # vor s = 0 gerade weiter
    Q = np.where((s < 0)[:, None], P, Q)
    Q = P * (1 - g[:, None]) + Q * g[:, None]
    # am gebogenen Kranz entlang
    w = np.clip(Q[:, 1], -.07, .07) / R_KRANZ
    f = weich(Q[:, 2], -.075, -.02)
    bogen = np.c_[(R_KRANZ + Q[:, 0]) * np.cos(w) - R_KRANZ, (R_KRANZ + Q[:, 0]) * np.sin(w) + Q[:, 1] - w * R_KRANZ, Q[:, 2]]
    return Q * (1 - f[:, None]) + bogen * f[:, None]


_hand = None


def hand(n):
    """Linke Hand, Kranz im Ursprung: x vom Lenkrad weg, y am Kranz hinauf, −z zum Fahrer"""
    global _hand
    _hand = _hand or hand_links()
    P, UV, I, (fr, fm, fk, fd) = _hand
    N = normalen(P, I)
    d3 = np.linalg.norm(P[I[:, 0]] - P[I[:, 1]], axis=1)
    du = np.linalg.norm(UV[I[:, 0]] - UV[I[:, 1]], axis=1)
    U = UV * np.median(d3 / (du + 1e-9))
    knoe, rest, (A, B, seg) = schneide(P, N, U, I, fk, (fr, fm, fd))
    n.tri('handschuh_rot', *[knoe[k] for k in (0, 3, 1, 2)])
    for p, q in ketten(A, B, seg):
        paspel(n, 'handschuh', p, q, .0008, .0055, 3)
    innen, rest, (A, B, seg) = schneide(*rest[:4], rest[4][1], (rest[4][0], rest[4][2]))
    n.tri('handschuh_rot', *[innen[k] for k in (0, 3, 1, 2)])
    for p, q in ketten(A, B, seg):
        paspel(n, 'handschuh_grau', p, q, .0011, .0045, 4)
    daumen, rest, (A, B, seg) = schneide(*rest[:4], rest[4][1], (rest[4][0],))
    n.tri('handschuh_rot', *[daumen[k] for k in (0, 3, 1, 2)])
    for p, q in ketten(A, B, seg):
        naht(n, 'handschuh_grau', p, q, .0036, .0009, .0008, .0014)
    feld, rest, (A, B, seg) = schneide(*rest[:4], rest[4][0])
    n.tri('handschuh', *[feld[k] for k in (0, 3, 1, 2)])
    n.tri('handschuh', *[rest[k] for k in (0, 3, 1, 2)])
    for p, q in ketten(A, B, seg):
        naht(n, 'handschuh_grau', p, q, .0042, .0010, .0008)
    # Stulpe: lang, weich, über dem Ärmelbund; Klettriegel am Gelenk
    k = 40
    w = np.arange(k) * 2 * np.pi / k

    def ring(s, a, b, falte=0.0):
        r = 1 + falte * (np.sin(3 * w + s * 210) * .5 + np.sin(5 * w - s * 330 + 1) * .3)
        return auf_rueckgrat(np.full(k, s), np.cos(w) * a * r, np.sin(w) * b * r)
    st = [(.046, .0235, .0325, 0), (.050, .0262, .0352, 0), (.056, .0266, .0356, .02), (.069, .0262, .0346, .03), (.082, .0272, .0352, .03), (.092, .0290, .0366, .05), (.102, .0312, .0382, .05),
          (.112, .0332, .0398, .04), (.122, .0350, .0412, .035), (.132, .0366, .0425, .03), (.141, .0378, .0434, .02), (.144, .0380, .0436, .02), (.140, .0355, .0410, .02), (.110, .0300, .036, .0)]
    R = np.asarray([ring(*q) for q in st])
    C, S, T = rueckgrat()
    for i, (s_, g) in enumerate(((.044, 0.0), (.050, .15), (.057, .6))):
        c = np.array([np.interp(s_, S, C[:, q]) for q in range(3)])
        t = eins(np.array([np.interp(s_, S, T[:, q]) for q in range(3)]))
        nah = P[np.abs((P - c) @ t) < .0055] - c
        e = ring(s_, .03, .03) - c
        r_ = np.array([np.sort(np.append((nah @ eins(x))[(eins(nah) @ eins(x)) > .955], .018))[-1] for x in e])
        r_ = (np.roll(r_, 1) + r_ + np.roll(r_, -1)) / 3 + .0012
        R[i] = (c + eins(e) * r_[:, None]) * (1 - g) + ring(s_, *st[i][1:]) * g
    flaeche(n, lambda K, J: np.where((J > 5) & (J < 10) & np.isin(K, range(5, 13)), 'handschuh_rot', 'handschuh'), R)
    feld = np.concatenate([R[6, 5:14], R[7:10, 13], R[10, 13:4:-1], R[9:5:-1, 5]])
    naht(n, 'handschuh_grau', feld, eins(feld - auf_rueckgrat(np.full(len(feld), .11), np.zeros(len(feld)), np.zeros(len(feld)))), .0038, .0010, .0009)
    zu = np.r_[np.arange(k), 0]
    for i, v in ((10, 0), (1, 0)):
        M = eins(R[i] - R[i].mean(0))
        naht(n, 'handschuh_grau', R[i][zu], M[zu], .0038, .0010, .0008)
    M = eins(R[11] - R[11].mean(0))
    paspel(n, 'handschuh_rot', R[11][zu], M[zu], .0017, .006, 5)
    # Riegel
    wo = np.array([.044, .050, .057] + [q[0] for q in st[3:10]])

    def auf_stulpe(s_, dick):
        i = np.searchsorted(wo, s_) - 1
        g = (s_ - wo[i]) / (wo[i + 1] - wo[i])
        q = R[i] * (1 - g) + R[i + 1] * g
        return q + eins(q - q.mean(0)) * dick
    band = np.asarray([auf_stulpe(*q) for q in ((.0605, -.0005), (.061, .0016), (.0625, .0021), (.0765, .0021), (.078, .0016), (.0785, -.0005))])
    flaeche(n, 'handschuh', band)
    lasche = band[:, (np.arange(17) - 4) % k]
    lasche = lasche + eins(lasche - R[4].mean(0)) * .0016
    flaeche(n, 'handschuh_rot', lasche, rund=False)
    for z in (1, 4):
        rand = lasche[z] * .8 + lasche[5 - z] * .2
        naht(n, 'handschuh_grau', rand, eins(rand - R[4].mean(0)), .0034, .0009, .0007)


# ---------- Lenkrad ----------
def lenkrad():
    """Mitte im Ursprung, Drehachse z, ungeneigt; −z zeigt zum Fahrer"""
    l = Netz('lenkrad')
    R, r = R_KRANZ, R_DICK
    W = np.linspace(0, 2 * np.pi, 81)[:-1]
    T = np.linspace(0, 2 * np.pi, 15)[:-1]
    a = np.c_[np.cos(W), np.sin(W), 0 * W]
    # Griffmulden: bei 10 und 2 Uhr dicker, hinten leicht gewellt
    dick = r * (1 + .07 * np.exp(-((W - np.radians(38)) / .12) ** 2) + .07 * np.exp(-((W - np.radians(142)) / .12) ** 2))
    K = np.cos(T)[None, :, None] * a[:, None] + np.sin(T)[None, :, None] * V(0, 0, 1.08)
    X = a[:, None] * R + K * dick[:, None, None]
    X = np.concatenate([X, X[:1]])
    marke = np.radians(4.2)
    flaeche(l, 'wildleder', X, U=np.stack(np.broadcast_arrays(T[None] * r, np.linspace(0, 2 * np.pi, 81)[:, None] * R), -1).copy(), N=np.concatenate([K, K[:1]]))
    # Mittelmarke
    w = np.linspace(np.pi / 2 - marke, np.pi / 2 + marke, 7)
    b = np.c_[np.cos(w), np.sin(w), 0 * w]
    KM = np.cos(T)[None, :, None] * b[:, None] + np.sin(T)[None, :, None] * V(0, 0, 1.08)
    rm = np.array([r * 1.0, r * 1.05, r * 1.055, r * 1.055, r * 1.055, r * 1.05, r * 1.0])
    flaeche(l, 'mittelmarke', b[:, None] * R + KM * rm[:, None, None])
    # Naht auf der Innenseite zum Fahrer: Kreuzstich
    for dreh_t, f in ((np.radians(212), 1),):
        for s in (0,):
            zahl = 112
            w = (np.arange(zahl) + .5) * 2 * np.pi / zahl
            for v in (1, -1):
                c, e = np.c_[np.cos(w - .012 * v), np.sin(w - .012 * v), 0 * w], np.c_[np.cos(w + .012 * v), np.sin(w + .012 * v), 0 * w]
                t0, t1 = dreh_t - .13, dreh_t + .13
                A = c * R + (np.cos(t0) * c + np.sin(t0) * V(0, 0, 1.08)) * r * 1.01
                B = e * R + (np.cos(t1) * e + np.sin(t1) * V(0, 0, 1.08)) * r * 1.01
                if s == 0:
                    m = eins(np.cos(dreh_t) * c + np.sin(dreh_t) * V(0, 0, 1))
                    q = eins(np.cross(B - A, m)) * .00055
                    h = m * .0007
                    P = np.stack([A - q, A + q, (A + B) / 2 + h, B - q, B + q], 1).reshape(-1, 3)
                    I = (np.arange(zahl)[:, None, None] * 5 + np.array([(0, 2, 1), (0, 3, 2), (1, 2, 4), (2, 3, 4)])).reshape(-1, 3)
                    F = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
                    NN = np.repeat(m, 5, 0)
                    I = np.where(((F * NN[I[:, 0]]).sum(1) < 0)[:, None], I[:, ::-1], I)
                    l.tri('mittelmarke', P, I, NN)
    # drei Speichen: gekantetes Alublech mit Langlöchern (9, 3 und 6 Uhr)
    import trimesh
    from shapely.geometry import Point, Polygon
    from shapely.ops import unary_union
    from shapely.affinity import rotate

    sp0 = Polygon([(.030, -.0245), (.085, -.0165), (.172, -.0150), (.172, .0150), (.085, .0165), (.030, .0245)])
    blech = unary_union([rotate(sp0, w0, origin=(0, 0)) for w0 in (4, 176, 270)] + [Point(0, 0).buffer(.050, 24)]).buffer(-.006, 6).buffer(.006, 6).buffer(.008, 6).buffer(-.008, 6)
    blech = blech.difference(unary_union([rotate(Point(x, 0).buffer(q, 8), w0, origin=(0, 0)) for w0 in (4, 176, 270) for x, q in ((.0685, .0070), (.0920, .0062), (.1135, .0055), (.1335, .0048))]))
    blech = blech.simplify(.0003)
    # Topfung: Mitte liegt 30 mm vor dem Kranz Richtung Armaturen
    hoehe = lambda p: .028 * (1 - weich(np.hypot(p[:, 0], p[:, 1]), .055, .150))
    # in Ringen vernetzen: Die Kröpfung hängt nur vom Abstand zur Mitte ab, so bleibt sie ohne Risse
    innen = None
    for weit in (.050, .062, .075, .088, .101, .114, .127, .140, .153, .2):
        kreis = Point(0, 0).buffer(weit, 24)
        stueck = blech.intersection(kreis if innen is None else kreis.difference(innen))
        innen = kreis
        for g in getattr(stueck, 'geoms', [stueck]):
            if g.geom_type != 'Polygon' or g.area < 1e-8:
                continue
            v, i = trimesh.creation.triangulate_polygon(g, engine='earcut')
            i = np.asarray(i)
            for z, vorn in ((-.002, True), (.002, False)):
                P = np.c_[v, hoehe(v) + z]
                F = np.cross(P[i[:, 1]] - P[i[:, 0]], P[i[:, 2]] - P[i[:, 0]])
                q = np.hypot(v[:, 0], v[:, 1])
                steil = (hoehe(np.c_[q + .002, 0 * q]) - hoehe(np.c_[q - .002, 0 * q])) / .004
                Nn = eins(np.c_[steil * v[:, 0] / q.clip(1e-4), steil * v[:, 1] / q.clip(1e-4), -np.ones(len(v))]) * (1 if vorn else -1)
                l.tri('schwarz', P, i if (F[:, 2].mean() < 0) == vorn else i[:, ::-1], Nn)
    for ring in [blech.exterior, *blech.interiors]:
        c = np.asarray(ring.segmentize(.014).coords)
        flaeche(l, 'alu', np.stack([np.c_[c, hoehe(c) - .002], np.c_[c, hoehe(c) + .002]]), rund=False)
    # Nabe: Ring mit sechs Senkschrauben, Hupenknopf
    z = .026
    D = (0, 0, -1)
    l.drehteil('carbon', [(-.040, .030), (-.026, .046), (.004 - .004, .046), (.002, .044), (.002, .028)], (0, 0, z), D, 40)
    l.drehteil('alu', [(.001, .0445), (.0045, .0440), (.0055, .0425), (.0055, .0285), (.0045, .0275), (0, .0270)], (0, 0, z), D, 44)
    for k in range(6):  # Schrauben
        w = np.radians(30 + 60 * k)
        o = (np.cos(w) * .0358, np.sin(w) * .0358, z - .0055)
        l.drehteil('chromdunkel', [(0, .0050), (.0016, .0048), (.0022, .0042), (.0022, .0024), (.0006, .0022), (.0006, 0)], o, D, 8)
    l.drehteil('schwarz', [(0, .0272), (.0075, .0268), (.0095, .0250)], (0, 0, z), D, 36)
    l.drehteil('nabe', [(.0092, .0250), (.0100, .0235), (.0118, .0170), (.0124, .0080), (.0126, 0)], (0, 0, z), D, 36)
    # Tastenkapseln an den Speichen: links Funk/rot, rechts Trip/gelb und grün, dazu Kabel
    for s, knoepfe in ((1, (('schalter_rot', .068, .024), ('schalter_gruen', .091, .021))), (-1, (('schalter_gelb', .068, .024), ('schalter_rot', .091, .021)))):
        for m, x, y in knoepfe:
            y = y + .009
            zz = float(hoehe(np.array([[x, y]]))[0]) - .002
            l.kasten('schwarz', (s * x, y - .004, zz - .001), (.019, .026, .010), .003)
            l.drehteil('chromdunkel', [(.004, .0082), (.0072, .0080), (.0078, .0070), (.0074, .0062)], (s * x, y, zz), D, 20)
            l.drehteil(m, [(.0060, .0062), (.0098, .0060), (.0110, .0048), (.0112, 0)], (s * x, y, zz), D, 18)
        l.rohr('schwarz', [(s * .091, .024, .012), (s * .078, .010, .018), (s * .050, .004, .034), (s * .030, .002, .045)], .0017, 6, rund=.01)
    return l


def haende():
    aus = []
    for s, name in ((1, 'hand_l'), (-1, 'hand_r')):
        n = Netz(name)
        with n.mit(lage(R=dreh(z=s * 14))):
            with n.mit(lage((s * R_KRANZ, 0, 0), None, (s, 1, 1))):
                hand(n)
        aus.append(n)
    return aus


# ---------- Fahrer (von außen) ----------
def fahrer():
    f = Netz('fahrer')
    x = AUGE[0]

    def rumpf(y, b, t, z, e=.85, k=34):
        w = np.arange(k) * 2 * np.pi / k
        c, s = np.cos(w), np.sin(w)
        r = 1 + .018 * np.sin(y * 95 + 2 * w + np.sin(3 * w)) + .012 * np.sin(y * 170 - 3 * w)
        return np.c_[x + np.sign(c) * np.abs(c) ** e * b * r, np.full(k, y) + .006 * np.sin(4 * w + y * 30), z + np.sign(s) * np.abs(s) ** e * t * r]
    st = np.array([(.40, .150, .110, -.27), (.46, .172, .130, -.285), (.54, .168, .122, -.312), (.64, .165, .116, -.335), (.74, .176, .120, -.348), (.84, .192, .122, -.358), (.91, .202, .112, -.362), (.955, .196, .096, -.362),
                   (.985, .160, .082, -.358), (1.005, .110, .070, -.352), (1.030, .068, .064, -.345), (1.070, .062, .062, -.338)])
    ys = np.linspace(.40, 1.07, 30)
    R = np.asarray([rumpf(y, *[np.interp(y, st[:, 0], st[:, k]) for k in (1, 2, 3)]) for y in ys])
    flaeche(f, lambda K, J: np.where((J > 21) & (J < 24), 'anzug_rot', np.where((J >= 24) & (J < 26), 'anzug_weiss', 'anzug')), R)
    vorn = lambda y, dx: np.interp(y, st[:, 0], st[:, 3]) + np.interp(y, st[:, 0], st[:, 2]) * max(0, 1 - (abs(dx) / np.interp(y, st[:, 0], st[:, 1])) ** 2.4) ** .42
    # Gurte mit Dicke: Schulter, Becken, Schritt, Zentralschloss
    def band(punkte, breit, quer=V(1, 0, 0)):
        p = np.asarray(punkte, float)
        t = eins(np.gradient(p, axis=0))
        q = np.broadcast_to(quer, p.shape)
        q = eins(q - t * (q * t).sum(1, keepdims=True))
        o = eins(np.cross(t, q))
        o *= np.sign(o[:, 2:3] + .3)
        R = np.stack([p - q * breit / 2, p - q * breit / 2 + o * .003, p + q * breit / 2 + o * .003, p + q * breit / 2], 1)
        f.gitter('gurt', R if True else R[::-1], kante=30)
        f.gitter('gurt', R[:, ::-1], kante=30)
    for s in (-1, 1):
        P = [(x + s * .075, 1.00, -.47), (x + s * .078, 1.022, -.41), (x + s * .080, 1.018, -.35)]
        P += [(x + s * d, y, vorn(y, d) + .007) for y, d in ((.985, .083), (.95, .084), (.90, .082), (.84, .074), (.76, .062), (.68, .048), (.60, .034), (.55, .026))]
        band(P, .055)
        f.kasten('alu', (x + s * .077, .855, vorn(.855, .077) + .013), (.062, .030, .006), .002, dreh(8))
        band([(x + s * .02, .535, vorn(.535, .02) + .008), (x + s * .08, .525, vorn(.525, .08) + .008), (x + s * .13, .505, vorn(.505, .13) + .008), (x + s * .175, .47, -.27)], .048, V(0, 1, 0))
        # Bein: Hüfte → Knie → Knöchel, mit Falten in Kniekehle und Leiste
        weg = np.array([(x + s * .085, .475, -.25), (x + s * .100, .500, -.10), (x + s * .118, .535, .06), (x + s * .128, .556, .17), (x + s * .130, .545, .25), (x + s * .127, .490, .32), (x + s * .122, .41, .40), (x + s * .117, .33, .48), (x + s * .113, .27, .535)])
        rad = np.array([.088, .084, .075, .068, .064, .060, .057, .050, .042])
        t = np.linspace(0, 8, 32)
        C = np.column_stack([np.interp(t, np.arange(9), weg[:, k]) for k in range(3)])
        C[1:-1] = (C[:-2] + 2 * C[1:-1] + C[2:]) / 4
        T = eins(np.gradient(C, axis=0))
        q = eins(np.cross(T, V(1, 0, 0)))
        k = 20
        w = np.arange(k) * 2 * np.pi / k
        r = np.interp(t, np.arange(9), rad)
        falte = .035 * np.sin(t[:, None] * 5.5 + 1.5 * np.cos(w + s)) + .03 * np.sin(t[:, None] * 9 - 2 * w)
        r = r[:, None] * (1 + falte * (.5 + np.exp(-((t[:, None] - 4) / 1.2) ** 2)))
        R = C[:, None] + r[..., None] * (np.cos(w)[None, :, None] * V(1, 0, 0) + np.sin(w)[None, :, None] * q[:, None])
        flaeche(f, lambda K, J: np.where(np.isin(K, (0, 19) if s > 0 else (9, 10)), 'anzug_weiss', np.where(np.isin(K, (1, 18) if s > 0 else (8, 11)), 'anzug_rot', 'anzug')), R)
        # Rennstiefel
        fx, D = x + s * .113, dreh(-32)
        prof = [(-.075, .034, .030, .005), (-.055, .040, .040, .010), (-.02, .040, .044, .012), (.03, .042, .037, .004), (.08, .046, .030, -.004), (.125, .044, .025, -.008), (.155, .032, .018, -.012), (.166, .014, .009, -.014)]
        w = np.arange(20) * 2 * np.pi / 20
        R = np.asarray([np.c_[np.cos(w) * b, np.maximum(np.sin(w) * h + m, -.034), np.full(20, z)] for z, b, h, m in prof]) @ D.T + V(fx, .235, .575)
        flaeche(f, 'schwarz', R)
        f.loft('schwarz', [R[0] * .99 + R[0].mean(0) * .01, R[0]][::-1], True)
        f.rohr('schwarz', [(x + s * .1135, .30, .508), (x + s * .113, .245, .555)], [.046, .043], 18)
    f.drehteil('alu', [(0, .034), (.010, .033), (.014, .028), (.014, .012), (.018, .011), (.018, 0)], (x, .545, vorn(.545, 0) + .004), (0, .15, 1), 28)
    f.drehteil('schalter_rot', [(.018, .010), (.020, .009), (.020, 0)], (x, .545, vorn(.545, 0) + .004), (0, .15, 1), 16)
    band([(x, .52, vorn(.52, 0) + .008), (x, .47, vorn(.47, 0) + .006), (x, .44, -.17)], .045)

    # HANS: Kragen hinter dem Helm, zwei Ausleger über die Brust, Haltebänder
    w = np.radians(np.linspace(155, 385, 31))
    prof = np.array([(0, .100), (0, .112), (.045, .118), (.092, .117), (.100, .111), (.092, .106), (.045, .104), (0, .100)])
    hoch = np.clip(np.sin(np.radians(np.linspace(0, 180, 31))) * 1.5, .18, 1)
    R = np.asarray([np.c_[x + np.cos(a) * prof[:, 1], 1.020 + prof[:, 0] * h, -.345 + np.sin(a) * prof[:, 1] * .92] for a, h in zip(w, hoch)])
    flaeche(f, 'carbon', R, rund=False)
    for s in (-1, 1):
        ys = (1.045, 1.028, .99, .94, .88, .84)
        zs = [-.37, -.315] + [vorn(y, .088) + .012 for y in ys[2:]]
        R = []
        for y, z, dx in zip(ys, zs, (.104, .102, .098, .092, .085, .083)):
            o = V(0, .010, .004) if y > 1 else V(0, .002, .010)
            R.append([V(x + s * (dx - .021), y, z), V(x + s * (dx - .019), y, z) + o, V(x + s * (dx + .019), y, z) + o, V(x + s * (dx + .021), y, z), V(x + s * (dx - .021), y, z)])
        flaeche(f, 'carbon', np.asarray(R), rund=False)
        f.rohr('schwarz', [(x + s * .109, 1.105, -.385), (x + s * .124, 1.125, -.345)], .0055, 6)
        f.drehteil('alu', [(0, .009), (.004, .008), (.005, 0)], (x + s * .121, 1.128, -.338), (s, 0, 0), 14)
    helm(f, V(x, 1.180, -.325))
    return f


def helm(f, m):
    """Integralhelm: eine Schale, Visier und Streifen sauber herausgeschnitten, Lüfter, Spoiler, Funkstecker und Mikrofon"""
    k, j = 44, 28
    th = np.linspace(.03, np.pi - .58, j)
    w = np.arange(k) * 2 * np.pi / k
    T, W = np.meshgrid(th, w, indexing='ij')
    sx, y, sz = np.sin(T) * np.cos(W), np.cos(T), np.sin(T) * np.sin(W)
    vorn = np.clip(sz, 0, 1)
    b = .124 * (1 - .05 * np.clip(-y, 0, 1))
    l = np.where(sz > 0, .146, .142) + .024 * vorn ** 2 * weich(-y, .15, .62)  # Kinnbügel
    P = np.stack([m[0] + sx * b, m[1] + .006 + y * .140 - .012 * vorn * weich(-y, .3, .8), m[2] + sz * l], -1)
    P[:, :, 1] = np.maximum(P[:, :, 1], m[1] - .118 - .012 * vorn)
    a = np.arange(j - 1)[:, None] * k + np.arange(k)[None]
    c = np.arange(j - 1)[:, None] * k + (np.arange(k)[None] + 1) % k
    I = np.stack([np.stack([a, c, a + k], -1), np.stack([c, c + k, a + k], -1)], 2).reshape(-1, 3)
    P = P.reshape(-1, 3)
    N = normalen(P, I)
    if (N * (P - m)).sum() < 0:
        I, N = I[:, ::-1], -N
    U = P[:, [0, 1]]
    q = P - m
    winkel = np.degrees(np.arctan2(np.abs(q[:, 0]) * 1.15, q[:, 2]))
    hoch = q[:, 1]
    oben, unten = .060 - .012 * (winkel / 85) ** 2, -.040 + .022 * (winkel / 85) ** 2
    vis = np.minimum(np.minimum(oben - hoch, hoch - unten) * 1.0, (86 - winkel) * .0022)
    drin, schale, (A, B, seg) = schneide(P, N, U, I, vis, (q[:, 0], q[:, 1], q[:, 2]))
    f.tri('visier', drin[0] - drin[1] * .0022, drin[3], drin[1], drin[2])
    for p, v in ketten(A, B, seg):
        paspel(f, 'schwarz', p - v * .0006, v, .0026, .016, 5)
    # Mittelstreifen über den Kopf, darunter Band
    x_, y_, z_ = schale[4]
    breit = np.where(y_ > -.02, .024 - .05 * np.clip(-z_, 0, .2), -.01) - np.abs(x_)
    st, rest, (A, B, seg) = schneide(*schale[:4], breit, (x_, y_, z_))
    f.tri('nabe', *[st[i] for i in (0, 3, 1, 2)])
    x_, y_, z_ = rest[4]
    band = .010 - np.abs(y_ + .074 - .10 * z_ - .006)
    st, rest, _ = schneide(*rest[:4], band)
    f.tri('nabe', *[st[i] for i in (0, 3, 1, 2)])
    f.tri('helm', *[rest[i] for i in (0, 3, 1, 2)])
    # untere Kante mit Wulst, Polster innen
    rand = P.reshape(j, k, 3)[-1]
    zu = np.r_[np.arange(k), 0]
    paspel(f, 'schwarz', rand[zu], np.tile(V(0, -1, 0), (k + 1, 1)), .0048, .016, 6)
    R = np.asarray([rand, rand * V(1, 1, 1) * .0 + (rand - rand.mean(0)) * .80 + rand.mean(0) + V(0, .004, 0), (rand - rand.mean(0)) * .62 + rand.mean(0) + V(0, .03, 0)])
    flaeche(f, 'polster', R)
    for s in (-1, 1):  # Visierschraube, Ohrmuschel, Lüfter
        f.drehteil('schwarz', [(-.006, .019), (.003, .018), (.0045, .015), (.0045, .006), (.003, .005), (.003, 0)], m + V(s * .1225, .012, .010), (s, .02, 0), 22)
        f.kasten('schwarz', m + V(s * .046, .121, .068), (.030, .007, .020), .003, dreh(34, s * 12, -s * 14))
        o = P[np.argmin(((P - (m + V(s * .032, -.088, .16))) ** 2).sum(1))]
        f.kasten('schwarz', o, (.028, .009, .008), .003, dreh(0, s * 14))
    # Gegensprechanlage: Bügelmikrofon am Kinn, Spiralkabel zur Schulter
    f.rohr('schwarz', [m + V(.118, -.045, .050), m + V(.116, -.082, .095), m + V(.070, -.104, .150), m + V(.018, -.098, .172)], .0032, 6, rund=.03)
    f.rohr('schwarz', [m + V(.030, -.099, .170), m + V(.002, -.096, .174)], [.0085, .0075], 12)
    t = np.linspace(0, 1, 49)
    K = np.column_stack([m[0] - .116 + .004 * np.sin(t * 3) - .018 * t, m[1] - .085 - .125 * t, m[2] - .01 + .065 * np.sin(t * np.pi) + .02 * t])
    wendel = np.column_stack([np.cos(t * 2 * np.pi * 8), 0 * t, np.sin(t * 2 * np.pi * 8)]) * .0055
    f.rohr('schwarz', K + wendel, .0017, 3)


def baue():
    return [lenkrad(), *haende(), *arme(), fahrer()]


# ---------- Texturen ----------
def bilder():
    from PIL import Image
    n = 1024
    y, x = np.mgrid[0:n, 0:n] / n
    z = np.random.default_rng(17)

    def wolke(f0, f1, steil, saat):
        g = np.random.default_rng(saat).normal(size=(n, n))
        k = np.hypot(np.fft.fftfreq(n)[:, None], np.fft.fftfreq(n)[None]) * n
        h = np.fft.ifft2(np.fft.fft2(g) * np.where((k >= f0) & (k <= f1), 1 / np.maximum(k, 1) ** steil, 0)).real
        return h / h.std()

    def schreib(name, h, staerke):
        gx, gy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * n / 2, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * n / 2
        N = np.dstack([-gx * staerke, gy * staerke, np.ones((n, n))])
        N /= np.linalg.norm(N, axis=2, keepdims=True)
        Image.fromarray(np.uint8(np.clip(N * 127.5 + 128, 0, 255))).save(TEX / name, optimize=True)
        print(TEX / name, 'mittlere Neigung', round(float(np.degrees(np.arccos(N[..., 2])).mean()), 1))
    S = lambda d, b: np.exp(-(d / b) ** 2)
    # Anzug, Kachel .12 m: Köper, Rautensteppung 30 mm mit Stichen, kleine Knitter
    a, b = (x + y) * 4, (x - y) * 4
    da, db = np.abs((a + .5) % 1 - .5), np.abs((b + .5) % 1 - .5)
    kissen = np.sqrt(np.clip(np.sin(np.pi * (a % 1)) * np.sin(np.pi * (b % 1)), 0, 1))
    sa, sb = (np.sin(2 * np.pi * (x - y) * 48) > -.35), (np.sin(2 * np.pi * (x + y) * 48) > -.35)
    stich = np.maximum(S(da, .022) * sa, S(db, .022) * sb)
    koeper = np.sin(2 * np.pi * (x * 150 + y * 150)) * .5 + np.sin(2 * np.pi * (x * 150 - y * 50)) * .2
    knitter = np.abs(wolke(3, 26, 1.5, 3))
    h = .0085 * kissen - .0035 * np.maximum(S(da, .035), S(db, .035)) + .0022 * stich + .00022 * koeper + .0022 * np.minimum(knitter, 2) + .00012 * wolke(80, 400, .2, 5)
    schreib('anzug_normal.png', h, 1.0)
    # Handschuh, Kachel .08 m: Rauleder mit Narben, feine Knickfalten, weite Doppelnaht
    narbe = wolke(40, 200, .6, 7)
    falten = np.abs(wolke(3, 30, 1.3, 9))
    y0 = np.abs((y - .5 + .006 * np.sin(2 * np.pi * x)))
    nah = sum(S(np.abs(y0 - q), .0035) * (np.sin(2 * np.pi * x * 26) > -.4) for q in (.012,))
    h = .00052 * narbe + .0030 * np.minimum(falten, 1.6) - .0035 * S(y0, .006) + .0028 * nah + .00016 * wolke(200, 500, 0, 11)
    schreib('handschuh_normal.png', h, 1.0)


if __name__ == '__main__':
    if 'bilder' in sys.argv[1:]:
        bilder()
    else:
        t = baue()
        for q in t:
            print(f'{q.name:10} {q.zahl():6} Dreiecke  {", ".join(q.teile)}')
        print('gesamt', sum(q.zahl() for q in t))
