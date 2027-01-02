"""Karosserie „Vuk 17 Evo“: Blech und Kleinteile aus rallye_delta.glb (TARANTULA, CC-BY 4.0) ohne Marken, Innenausbau und Räder,
Radläufe ausgestellt, dazu Rallye-Anbauten. baue() → [karosse, innenblech, scheiben, frontschmutz]. Maße und Materialien: VERTRAG.md.
python3 karosse.py backen → Texturen/lack_normal.png (4096) und lack_ao.png (2048); braucht bpy."""
import sys
from pathlib import Path

import numpy as np

sys.path[:0] = [str(Path(__file__).resolve().parent), str(Path(__file__).resolve().parents[3] / 'Basis/Modellbau~')]
from formen import Netz, V, dreh, einheit, glb_lesen, lage  # noqa: E402
from schau import LACK_FELDER, TEX, lack_uv, quelle  # noqa: E402

ACHSEN, NABE = (1.278, -1.272), 0.325
LEUCHTE = (0.722, 0.815)  # oranges Band in der Heckleuchte


# ---------- Werkzeug ----------
def stuecke(P, I):
    """Nummer des zusammenhängenden Teils je Dreieck"""
    _, nr = np.unique(np.round(P / [1.13, 1.0366, 1.0366] * 5000).astype(np.int64), axis=0, return_inverse=True)
    J = nr.reshape(-1)[I]
    l = np.arange(J.max() + 1)
    while True:
        m, a = l[J].min(1), l.copy()
        for k in range(3):
            np.minimum.at(a, J[:, k], m)
        a = a[a]
        if (a == l).all():
            return np.unique(l[J[:, 0]], return_inverse=True)[1]
        l = a


def nur(P, N, I):
    g, neu = np.unique(I, return_inverse=True)
    return P[g], N[g], neu.reshape(-1, 3)


def flaeche(P, I):
    return np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])


def richte(P, N, I):
    """Dreiecke so drehen, dass sie zu den gespeicherten Normalen passen"""
    f = np.einsum('ij,ij->i', flaeche(P, I), N[I].sum(1)) < 0
    I = I.copy()
    I[f] = I[f][:, ::-1]
    return I


def feiner(P, N, I, weit, wo):
    """Teilt lange Kanten (auf beiden Seiten gleich), wo `wo(Kantenmitte)` gilt"""
    for _ in range(12):
        E = np.stack([(P[I[:, k]] + P[I[:, (k + 1) % 3]]) / 2 for k in range(3)], 1)
        L = np.stack([np.linalg.norm(P[I[:, k]] - P[I[:, (k + 1) % 3]], axis=1) for k in range(3)], 1)
        L += E.sum(2) * 1e-7  # gleiche Kante, gleiche Länge: eindeutige Reihenfolge
        L = np.where(wo(E.reshape(-1, 3)).reshape(-1, 3), L, 0)
        k, lang = L.argmax(1), L.max(1)
        t = lang > weit
        if not t.any():
            break
        r = np.flatnonzero(t)
        a, b, c = I[r, k[t]], I[r, (k[t] + 1) % 3], I[r, (k[t] + 2) % 3]
        m = len(P) + np.arange(len(r))
        P, n = np.vstack([P, (P[a] + P[b]) / 2]), N[a] + N[b]
        N = np.vstack([N, n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-12)])
        I = np.vstack([I[~t], np.c_[a, m, c], np.c_[m, b, c]])
    return P, N, I


def weich(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def radlauf(P):
    """Radläufe höher und weiter nach außen, damit das Schotterrad mit Federweg und Einschlag hineinpasst"""
    P = P.copy()
    x, y, z = P.T
    dx, dy = np.zeros(len(P)), np.zeros(len(P))
    for zr, hoch, weit in ((ACHSEN[0], 0.014, 0.046), (ACHSEN[1], 0.034, 0.050)):
        r = np.hypot(z - zr, y - NABE)
        dy += hoch * weich((0.60 - r) / 0.20) * weich((y - 0.36) / 0.26)
        dx += weit * weich((0.58 - r) / 0.17) * weich((0.90 - y) / 0.16) * weich((y - 0.10) / 0.2)
    P[:, 1] += dy * weich((np.abs(x) - 0.45) / 0.2)
    P[:, 0] += np.sign(x) * dx * weich((np.abs(x) - 0.66) / 0.14)
    return P


def biege(P, N):
    Q, e = radlauf(P), 1e-4
    J = np.stack([(radlauf(P + np.eye(3)[k] * e) - Q) / e for k in range(3)], 2)
    M = np.einsum('nij,nj->ni', np.linalg.inv(J).transpose(0, 2, 1), N)
    return Q, M / (np.linalg.norm(M, axis=1, keepdims=True) + 1e-12)


def radhaus(P):
    """Radhausschale auf Abstand zum Rad: nirgends näher als 0,385 (Seite) bis 0,445 (oben) an der Nabe"""
    P = P.copy()
    for zr in ACHSEN:
        z, y = P[:, 2] - zr, P[:, 1] - NABE
        r, s = np.hypot(z, y) + 1e-9, np.clip(y / (np.hypot(z, y) + 1e-9), 0, 1)
        soll = 0.385 + 0.060 * s * s
        m = (np.abs(P[:, 0]) > 0.58) & (r < soll) & (r > 0.25) & (y > -0.1)
        P[m, 2], P[m, 1] = zr + (z * soll / r)[m], NABE + (y * soll / r)[m]
    return P


def lack(k, P, N, I, fest=None):
    """Lack mit UV aus dem gemeinsamen Bogen: ein Feld je Dreieck, Nachbarn gleichen sich an"""
    F = flaeche(P, I)
    F /= np.linalg.norm(F, axis=1, keepdims=True) + 1e-12
    w = np.stack([F[:, 0], -F[:, 0], np.abs(F[:, 1]) * 1.12, F[:, 2], -F[:, 2]], 1)
    c = P[I].mean(1)
    w[(np.abs(c[:, 0]) > 0.72) & (c[:, 1] < 0.96), 2] *= 0.72  # Kotflügelschultern gehören zur Seite, sonst zerreißt dort die Schrift
    w[(c[:, 1] < 0.85) & (np.abs(c[:, 0]) > 0.74) & (c[:, 2] > -0.95) & (c[:, 2] < 0.85), 2] = -1  # Türsicke und Schweller gehören zur Seite
    hoch = c[:, 1] > 1.04
    w[hoch, 3:] = -1  # vorn/hinten reicht der Bogen nur bis 1,05 m
    if fest is not None:
        w[:, :] = -1
        w[:, fest] = 1
    else:
        _, nr = np.unique(np.round(P * 5000).astype(np.int64), axis=0, return_inverse=True)
        J = nr.reshape(-1)[I]
        ka = np.sort(np.stack([J, np.roll(J, -1, 1)], 2), 2).reshape(-1, 2)
        sch = ka[:, 0].astype(np.int64) * (J.max() + 1) + ka[:, 1]
        o = np.argsort(sch, kind='stable')
        g = np.flatnonzero(sch[o][1:] == sch[o][:-1])
        a, b = o[g] // 3, o[g + 1] // 3
        glatt = np.einsum('ij,ij->i', F[a], F[b]) > 0.94
        a, b = a[glatt], b[glatt]
        ur = w.copy()
        for _ in range(8):
            feld = w.argmax(1)
            s = ur.copy()
            for p, q in ((a, b), (b, a)):
                np.add.at(s, (p, feld[q]), 0.07)
            s[ur < 0.35] = -1
            s[ur.max(1) < 0.35] = ur[ur.max(1) < 0.35]
            w = s
        feld = w.argmax(1)
        for _ in range(3):  # kleine Inseln gehen im Nachbarfeld auf
            l, gl = np.arange(len(I)), feld[a] == feld[b]
            while True:
                q = l.copy()
                np.minimum.at(q, a[gl], l[b[gl]])
                np.minimum.at(q, b[gl], l[a[gl]])
                q = q[q]
                if (q == l).all():
                    break
                l = q
            fl = np.bincount(l, np.linalg.norm(flaeche(P, I), axis=1) / 2, len(I))[l]
            for p, q in ((a, b), (b, a)):
                m = (feld[p] != feld[q]) & (fl[p] < 0.004) & (fl[q] > fl[p]) & (ur[p, feld[q]] > 0.2)
                feld[p[m]] = feld[q[m]]
        w = np.eye(5)[feld]
    feld = w.argmax(1)
    for f, name in enumerate(LACK_FELDER):
        if (feld == f).any():
            p, n, i = nur(P, N, I[feld == f])
            u = lack_uv(p, name)
            k.tri('lack', p, i, n, np.c_[u[:, 0], 1 - u[:, 1]])


def lackteil(k, f, fest=None):
    for p, n, _, i in f.teile.get('lack', []):
        lack(k, p, n, i, fest)


class Tast:
    """Tastet die Blechfläche ab: Strahl → vorderster Treffer und Normale"""

    def __init__(self, k):
        self.T = np.concatenate([p[i] for p, _, _, i in k.teile['lack']])

    def __call__(self, o, d):
        o, d = V(*o), einheit(V(*d))
        a, e1, e2 = self.T[:, 0], self.T[:, 1] - self.T[:, 0], self.T[:, 2] - self.T[:, 0]
        h = np.cross(d, e2)
        det = np.einsum('ij,ij->i', e1, h)
        det = np.where(np.abs(det) < 1e-12, 1e-12, det)
        s = o - a
        u = np.einsum('ij,ij->i', s, h) / det
        q = np.cross(s, e1)
        v, t = q @ d / det, np.einsum('ij,ij->i', e2, q) / det
        m = (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6) & (t > 0)
        if not m.any():
            return None, None
        j = np.flatnonzero(m)[t[m].argmin()]
        n = einheit(np.cross(e1[j], e2[j]))
        return o + d * t[j], n if n @ d < 0 else -n


class Glas:
    """Leuchtenglas neu vernetzt: geordnetes Gitter auf der alten Fläche, quer zur Blickrichtung `aus` abgetastet, mit Prismenrillen"""

    def __init__(self, P, I, aus):
        from shapely.geometry import MultiPoint
        self.aus = einheit(V(*aus))
        self.quer = np.cross(V(0, 1, 0), self.aus)
        self.tast = Tast.__new__(Tast)
        self.tast.T = P[I]
        self.h = np.array(MultiPoint(np.c_[P @ self.quer, P[:, 1]]).convex_hull.simplify(0.0006).exterior.coords)
        self.m = self.h.mean(0)
        self.y0, self.y1 = self.h[:, 1].min(), self.h[:, 1].max()

    def punkt(self, s, y):
        for zu in (0.002, 0.01, 0.03, 0.08):  # am Rand etwas nach innen rücken, bis der Strahl trifft
            a, b = s + (self.m[0] - s) * zu, y + (self.m[1] - y) * zu
            p, n = self.tast(self.quer * a + V(0, b, 0) + self.aus * 5, -self.aus)
            if p is not None:
                return p + self.quer * (s - a) + V(0, y - b, 0), n
        return None, None

    def breite(self, y):
        y = np.clip(y, self.y0 + 2e-4, self.y1 - 2e-4)
        a, b = self.h[:-1], self.h[1:]
        m = (a[:, 1] - y) * (b[:, 1] - y) <= 0
        a, b = a[m], b[m]
        d = b[:, 1] - a[:, 1]
        s = np.where(np.abs(d) < 1e-9, a[:, 0], a[:, 0] + (y - a[:, 1]) / np.where(np.abs(d) < 1e-9, 1, d) * (b[:, 0] - a[:, 0]))
        return s.min(), s.max()

    def zeile(self, y, n=9):
        return [p for p in (self.punkt(s, y)[0] for s in np.linspace(*self.breite(y), n)) if p is not None]

    def rand(self):
        r = [p for p in (self.punkt(*q)[0] for q in self.h[:-1]) if p is not None]
        return [*r, r[0], r[1]]

    def netz(self, k, mat, lo=-9, hi=9, wy=0, wx=0, tief=0.0013):
        lo, hi = max(lo, self.y0), min(hi, self.y1)
        ys = np.linspace(lo, hi, 2 * round((hi - lo) / wy) + 1 if wy else 6)
        m = 2 * round(np.ptp(self.h[:, 0]) / wx) + 1 if wx else 10
        R = []
        for j, y in enumerate(ys):
            z = []
            for i, s in enumerate(np.linspace(*self.breite(y), m)):
                p, n = self.punkt(s, y)
                if p is None:
                    p, n = z[-1] if z else (self.quer * s + V(0, y, 0) + self.aus * (self.tast.T.reshape(-1, 3) @ self.aus).max(), self.aus)
                z.append((p, n))
            R.append([p - n * tief * bool((wy and j % 2) or (wx and i % 2)) for i, (p, n) in enumerate(z)])
        k.gitter(mat, R, kante=7)


def fugen(k, P, I):
    """Spaltmaße: Wo zwei Blechteile aneinanderstoßen, bekommt die Kante eine dunkle Fuge und innen eine schmale Fase, die Licht fängt"""
    from scipy.spatial import cKDTree
    K = stuecke(P, I)
    _, nr = np.unique(np.round(P * 5000).astype(np.int64), axis=0, return_inverse=True)
    J = nr.reshape(-1)[I]
    F = flaeche(P, I)
    gross = np.linalg.norm(F, axis=1)
    F /= gross[:, None] + 1e-12
    a = np.sort(np.stack([J, np.roll(J, -1, 1)], 2), 2).reshape(-1, 2)
    sch = a[:, 0].astype(np.int64) * (J.max() + 1) + a[:, 1]
    o = np.argsort(sch, kind='stable')
    g = np.flatnonzero(sch[o][1:] == sch[o][:-1])
    e, f = o[g], o[g + 1]
    m = (np.einsum('ij,ij->i', F[e // 3], F[f // 3]) < 0.88) & (gross[e // 3] > 1e-8) & (gross[f // 3] > 1e-8)
    e, f = e[m], f[m]
    A, B = P[I[e // 3, e % 3]], P[I[e // 3, (e % 3 + 1) % 3]]
    c = (A + B) / 2
    weg = c - np.c_[np.zeros(len(c)), np.full(len(c), 0.55), c[:, 2] * 0.6]
    weg /= np.linalg.norm(weg, axis=1, keepdims=True)
    wa, wb = np.einsum('ij,ij->i', F[e // 3], weg), np.einsum('ij,ij->i', F[f // 3], weg)
    t = np.where(wa >= wb, e // 3, f // 3)
    n, lang = F[t], np.linalg.norm(B - A, axis=1)
    d = (B - A) / (lang[:, None] + 1e-12)
    q = np.cross(n, d)
    q *= -np.sign(np.einsum('ij,ij->i', P[I[t]].mean(1) - c, q))[:, None]  # zeigt vom Blech weg in die Fuge
    teil = K[t]
    X = np.concatenate([A + (B - A) * s for s in (0, .25, .5, .75, 1)])
    Kx = np.tile(teil, 5)
    weit = np.full(len(c), 9.0)
    for s in np.unique(teil):
        if (Kx != s).any():
            m = teil == s
            weit[m] = cKDTree(X[Kx != s]).query(c[m] + q[m] * 0.002)[0]
    nah = (weit < 0.013) & (np.maximum(wa, wb) > 0.25) & (lang > 0.0015)    # Nur durchgehende Fugen: zusammenhängende Kanten, zusammen mindestens 30 cm und überwiegend dicht am Nachbarblech
    w = np.flatnonzero(nah)
    _, ecke = np.unique(np.round(np.concatenate([A[w], B[w]]) * 1000).astype(np.int64), axis=0, return_inverse=True)
    ecke = ecke.reshape(2, -1)
    l = np.arange(ecke.max() + 1)
    while True:
        alt = l.copy()
        u = np.minimum(l[ecke[0]], l[ecke[1]])
        np.minimum.at(l, ecke[0], u), np.minimum.at(l, ecke[1], u)
        if (l == alt).all():
            break
    zug = l[ecke[0]]
    ganz, dicht = np.bincount(zug, lang[w], len(l)), np.bincount(zug, lang[w] * (weit[w] < 0.0075), len(l))
    m = np.zeros(len(c), bool)
    m[w] = (ganz[zug] > 0.30) & (dicht[zug] > 0.5 * ganz[zug])
    A, B, n, q, d = A[m], B[m], n[m], q[m], d[m]
    anz = len(A)
    print('Fugenkanten', anz, 'nah', nah.sum(), 'Kanten', len(nah), 'Länge', (lang[m].sum()).round(1))
    dreht = np.einsum('ij,ij->i', np.cross(B - A, q), n) < 0
    i = np.arange(anz)

    def streifen(innen, aussen, hoch):
        v = np.concatenate([A - d * 0.0004 + q * innen, B + d * 0.0004 + q * innen, B + d * 0.0004 + q * aussen, A - d * 0.0004 + q * aussen]) + np.tile(n, (4, 1)) * hoch
        j = np.concatenate([np.c_[i, i + anz, i + 2 * anz], np.c_[i, i + 2 * anz, i + 3 * anz]])
        w = np.tile(dreht, 2)
        j[w] = j[w][:, ::-1]
        return v, j

    v, j = streifen(-0.0002, 0.0036, 0.0003)
    k.tri('schwarz', v, j, np.tile(n, (4, 1)))
    v, j = streifen(-0.0030, -0.0002, 0.00025)
    kipp = n * 0.78 + q * 0.62
    lack(k, v, np.concatenate([n, n, kipp, kipp]), j)


# ---------- Delta ----------
SCHWARZ_INNEN = (4, 6, 10)  # Innenschale, Türverkleidung, Heckklappe
SCHWARZ_AUSSEN = (1, 2, 3, 5, 9, 20, 28, 29, 30, 32, 36, 42, 49, 50, 54, 55, 56)  # Fugen, hinter Gittern
DICHTUNG = {31, 37, 14, 197, 20, 200, 17, 201, 19, 198, 18, 203, 23, 218, 22, 219, 21, 220, 134, 204, 137, 143, 163}
LAPPEN = {0, 209, 1, 210}
KLAMMER = {66, 97, 103, 112, 117, 121, 139, 146, 151, 157, 164, 170}


def delta(k, innen, scheiben, schmutz):
    for name, mat, P, N, I in glb_lesen(quelle()):
        if name.startswith(('rad_', 'rim_', 'Shield', 'Cube', 'Heating', 'Frame', 'Number', 'Light_Glass_Bump')):
            continue
        P = P * [1.13, 1.0366, 1.0366] + [0, 0.022, 0.013366]
        N = N / [1.13, 1.0366, 1.0366]
        N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
        I = richte(P, N, I)
        K = stuecke(P, I)
        if name.startswith('Body'):
            P, N, I = feiner(P, N, I, 0.045, lambda m: (np.abs(m[:, 0]) > 0.62) & (np.minimum(np.abs(m[:, 2] - ACHSEN[0]), np.abs(m[:, 2] - ACHSEN[1])) < 0.62) & (m[:, 1] < 0.93))
            P, N = biege(P, N)
            # Flügelrückseite: eigener Streifen im Bogen (FLUEGEL in rallye-lack.py), sonst stünde die Schrift spiegelverkehrt
            F = flaeche(P, I)
            F /= np.linalg.norm(F, axis=1, keepdims=True) + 1e-12
            c = P[I].mean(1)
            heck = (c[:, 1] > 1.33) & (c[:, 2] < -1.22) & (F[:, 2] < -0.3) & (np.abs(c[:, 0]) < 0.64)
            if heck.any():
                p, n, i = nur(P, N, I[heck])
                y0, y1 = p[:, 1].min(), p[:, 1].max()
                print('Flügelrückseite', len(i), p.min(0).round(2), p.max(0).round(2))
                u, v = .681 - (p[:, 1] - y0) / (y1 - y0) * .038, .8345 + p[:, 0] * .215
                k.tri('lack', p, i, n, np.c_[u, 1 - v])
            lack(k, P, N, I[~heck])
            fugen(k, P, I)
            continue
        if name.startswith('Glass'):
            for s in np.unique(K):
                p, n, i = nur(P, N, I[K == s])
                vorn = p[:, 2].mean() > 0.35 and np.ptp(p[:, 0]) > 1
                u = np.c_[(p[:, 0] - p[:, 0].min()) / np.ptp(p[:, 0]), (p[:, 1] - p[:, 1].min()) / np.ptp(p[:, 1])]
                scheiben.tri('frontscheibe' if vorn else 'glas', p, i, n, u)
                if vorn:
                    aussen = flaeche(p, i)[:, 2] > 0
                    q, m, j = p + [0, 0.002, 0.002], n, i[aussen]
                    schmutz.tri('scheibenschmutz', q, j, m, u)
            continue
        if name.startswith('Black'):
            for s in np.unique(K):
                p, n, i = nur(P, N, I[K == s])
                if s == 0:
                    p, n, i = feiner(p, n, i, 0.07, lambda m: np.abs(m[:, 0]) > 0.5)
                    p = radhaus(radlauf(p))
                    i = i.copy()
                    c, f = p[i].mean(1), flaeche(p, i)
                    for zr in ACHSEN:  # Schale zeigt überall zum Rad
                        a = np.c_[np.zeros(len(c)), NABE - c[:, 1], zr - c[:, 2]]
                        q = np.einsum('ij,ij->i', a, f) < -0.5 * np.linalg.norm(a, axis=1) * np.linalg.norm(f, axis=1)
                        q &= (np.linalg.norm(a, axis=1) < 0.56) & (np.abs(c[:, 0]) > 0.5) & (c[:, 1] > 0.3)
                        i[q] = i[q][:, ::-1]
                    k.tri('unterboden', p, i, kante=45)
                elif s in SCHWARZ_INNEN:
                    q = radhaus(p)
                    e = q[i]
                    # Boden, Tunnel und Brettreste des Originals ersetzt cockpit.py
                    weg = (e[:, :, 1].max(1) < 0.66) | ((e[:, :, 1].max(1) < 1.0) & (np.abs(e[:, :, 0]).max(1) < 0.70))
                    if (~weg).any():
                        innen.tri('innenblech', *(lambda a: (a[0], a[2], a[1]))(nur(q, n, i[~weg])))
                elif s in SCHWARZ_AUSSEN:
                    k.tri('schwarz', radhaus(radlauf(p)), i, n)
            continue
        for s in np.unique(K):
            p, n, i = nur(P, N, I[K == s])
            g, c = np.ptp(p, axis=0), p.mean(0)
            klein = g.max() < 0.017
            zusatz = c[2] > 2.03 and 0.655 < p[:, 1].min() and p[:, 1].max() < 0.815 and np.abs(p[:, 0]).max() < 0.385
            if zusatz or (name.startswith('Light') and c[2] > 1.85 and c[1] > 0.6):
                continue  # Zusatz- und Hauptscheinwerfer baut scheinwerfer() neu
            if name.startswith('Detail'):
                if s in (51, 52, 186):
                    continue
                m = 'kunststoff'
                if s in DICHTUNG:
                    m = 'gummi'
                elif s in LAPPEN:
                    continue
                elif s in KLAMMER or klein:
                    if s in (3, 4, 5, 6, 24, 25, 26, 27, 214, 215, 216, 217, 229, 230, 231, 232):
                        continue
                    m = 'chromdunkel'
                elif 71 <= s <= 94:
                    continue  # Kühler: kuehler()
                elif s in (131, 135, 136, 28):
                    m = 'schwarz'
            elif name.startswith('Exhaust'):
                m = 'auspuff'
            elif name.startswith('Light_Front'):
                m = 'spiegel' if s in (0, 30) else 'birne' if s in (3, 32, 5, 29, 8, 27, 14, 16, 18, 20, 12, 22, 10, 24) else 'chrom'
            elif name.startswith('Light_Rear'):
                m = 'chromdunkel' if klein else 'chrom'
            elif name.startswith('Light_glass.001'):
                # Kammern: unten Rückstrahler mit Pyramiden, darüber Riffelglas; dazwischen dunkle Stege
                a = Glas(p, i, (np.sign(c[0]) * 0.8, 0, -1))
                a.netz(k, 'ruecklicht', hi=0.664, wy=0.009, wx=0.010)
                a.netz(k, 'ruecklicht', 0.664, LEUCHTE[0], 0.0073)
                a.netz(k, 'blinker', *LEUCHTE, 0.0093)
                a.netz(k, 'ruecklicht', lo=LEUCHTE[1], wy=0.0073)
                for h in (0.664, *LEUCHTE):
                    k.rohr('schwarz', a.zeile(h), 0.0022, 5)
                k.rohr('gummi', a.rand(), 0.0034, 6, False)
                continue
            elif name.startswith('Light_glass.002'):
                if c[2] > 1.9:
                    a = Glas(p, i, (np.sign(c[0]) * 0.6, 0, 1))
                    a.netz(k, 'blinker', wx=0.0075)
                    k.rohr('gummi', a.rand(), 0.0022, 6, False)
                    continue
                m = 'blinker'
            else:
                if c[2] > 1.9 and np.ptp(p[:, 0]) > 0.09:  # Nebelscheinwerfer
                    Glas(p, i, (0, 0, 1)).netz(k, 'streuglas', wx=0.0085, tief=0.0014)
                    continue
                m = 'streuglas'
            k.tri(m, p, i, n)


# ---------- Anbauten ----------
def schraube(k, ort, n, r=0.006, mat='chromdunkel', h=0.004):
    """Linsenkopf mit Scheibe und Innensechskant"""
    k.drehteil(mat, [(0, r * 1.45), (h * 0.25, r * 1.45), (h * 0.3, r), (h * 0.8, r * 0.92), (h, r * 0.7), (h, r * 0.42), (h * 0.45, r * 0.38), (h * 0.45, 0)], ort, n, 12, 35)


def kante(k, zr):
    """Radlaufkante aus dem fertigen Blech ablesen: je Winkel innerster Punkt der Außenhaut"""
    T = np.concatenate([p[i] for p, _, _, i in k.teile['lack']])
    T = T[(T[:, :, 0].min(1) > 0.74) & (np.abs(T[:, :, 2].mean(1) - zr) < 0.6)]
    E = np.concatenate([T[:, [a, (a + 1) % 3]] for a in range(3)])
    z, y = E[:, :, 2] - zr, E[:, :, 1] - NABE
    aus = []
    for w in np.arange(-14, 195, 3.0):
        c, s = np.cos(np.radians(w)), np.sin(np.radians(w))
        d = z * -s + y * c
        t = z * c + y * s
        m = (d[:, 0] * d[:, 1] <= 0) & (t.min(1) > 0.2) & (np.abs(d[:, 0] - d[:, 1]) > 1e-9)
        if not m.any():
            continue
        f = d[m, 0] / (d[m, 0] - d[m, 1])
        r = t[m, 0] + f * (t[m, 1] - t[m, 0])
        x = E[m, 0, 0] + f * (E[m, 1, 0] - E[m, 0, 0])
        nah = r < r.min() + 0.012
        aus.append((w, r.min(), x[nah].max()))
    a = np.array(aus)
    for sp in (1, 2):
        for _ in range(2):
            g = a[:, sp].copy()
            a[1:-1, sp] = (g[:-2] + 2 * g[1:-1] + g[2:]) / 4
    return a


def gewebe(k, mat, x0, x1, y0, y1, z, weit=0.011, r=0.0011):
    """Echtes Drahtgitter; z(x, y)"""
    for x in np.arange(x0, x1, weit):
        k.rohr(mat, [(x, y0, z(x, y0)), (x, y1, z(x, y1))], r, 4, False)
    for y in np.arange(y0, y1, weit):
        k.rohr(mat, [(x, y, z(x, y) + r) for x in np.linspace(x0, x1, 5)], r, 4, False)


def scheinwerfer(k, ort, r, tief, zusatz, riffel):
    """Runder H1-Scheinwerfer, Achse +z: Parabolreflektor, Birne mit Blendkappe, Streuglas, Zierring; als Zusatzlampe mit Topf, Klammern und Bügel"""
    o, z = V(*ort), (0, 0, 1)
    innen = r - 0.005
    bahn = [(-tief + (tief - 0.005) * (q / innen) ** 2, q) for q in np.linspace(innen, 0.013, 7)]
    k.drehteil('chrom', bahn, o, z, 30)
    k.drehteil('schwarz', [(bahn[-1][0], 0.013), (-tief - 0.004, 0.012), (-tief - 0.004, 0.0)], o, z, 16)
    # Birne: Sockel, Glaskolben, Blendkappe auf drei Stegen
    kopf = -tief + 0.034
    k.drehteil('chromdunkel', [(-tief - 0.004, 0.0095), (-tief + 0.005, 0.0095), (-tief + 0.005, 0.006)], o, z, 12)
    k.drehteil('birne', [(-tief + 0.005, 0.0062), (kopf - 0.006, 0.0062), (kopf, 0.003), (kopf + 0.001, 0)], o, z, 12)
    k.drehteil('chrom', [(kopf - 0.011, 0.0100), (kopf + 0.003, 0.0100), (kopf + 0.007, 0.0070), (kopf + 0.0085, 0)], o, z, 12, 50)
    k.drehteil('schwarz', [(kopf + 0.003, 0.0096), (kopf - 0.011, 0.0096)], o, z, 12)
    for w in (90, 210, 330):
        e = V(np.cos(np.radians(w)), np.sin(np.radians(w)), 0)
        k.rohr('chromdunkel', [o + e * 0.0098 + V(0, 0, kopf - 0.006), o + e * 0.026 + V(0, 0, np.interp(0.026, [q for _, q in bahn[::-1]], [l for l, _ in bahn[::-1]]))], 0.0011, 4, False)
    # Dichtung, Zierring, Fassung
    k.drehteil('gummi', [(0.0012, r), (0.0016, r - 0.0035), (-0.005, r - 0.0052)], o, z, 36)
    k.drehteil('chromdunkel' if zusatz else 'chrom', [(-0.010, r + 0.0055), (0.000, r + 0.0060), (0.0028, r + 0.0045), (0.0034, r + 0.0022), (0.0018, r - 0.0004)], o, z, 32, 50)
    # Streuglas: gewölbt; geriffelt (Breitstrahler) oder klar mit Ringprisma (Fernlicht)
    g, wolb = r - 0.0008, 0.011 if zusatz else 0.008
    if riffel:
        xs, R = np.linspace(-g, g, 31), []
        for t in np.linspace(-1, 1, 6):
            y = t * np.sqrt(np.maximum(g * g - xs * xs, 0))
            rand = np.clip((1 - np.hypot(xs, y) / g) * 9, 0, 1)
            R.append(np.c_[xs, y, 0.001 + wolb * (1 - (xs ** 2 + y ** 2) / g ** 2) - 0.0013 * (np.arange(31) % 2) * rand] + o)
        k.gitter('streuglas', R, kante=9)
    else:
        prof = [(0.001 + wolb * (1 - (q / g) ** 2) + dz, q) for q, dz in ((g, 0), (g * .85, 0), (g * .70, 0), (g * .56, 0), (g * .54, -.0016), (g * .46, 0), (g * .44, -.0016), (g * .36, 0), (g * .34, -.0016), (g * .26, 0), (g * .13, 0), (0, 0))]
        k.drehteil('streuglas', prof, o, z, 28, 14)
    if not zusatz:
        k.drehteil('kunststoff', [(-0.014, r + 0.013), (0.000, r + 0.0125), (0.0015, r + 0.0100), (-0.004, r + 0.0062), (-0.010, r + 0.0062)], o, z, 32, 40)
        return
    k.drehteil('kunststoff', [(-tief - 0.009, 0), (-tief - 0.009, 0.026), (-tief - 0.004, 0.034), (-tief * 0.55, r - 0.006), (-0.018, r + 0.003), (-0.013, r + 0.0075), (-0.006, r + 0.0075), (-0.005, r + 0.005)], o, z, 28, 32)
    for w in (90, 210, 330):
        e = V(np.cos(np.radians(w)), np.sin(np.radians(w)), 0)
        D = dreh(0, 0, w - 90)
        k.kasten('chromdunkel', o + e * (r + 0.0078) + V(0, 0, -0.004), (0.014, 0.004, 0.016), 0.001, D, 1)
        k.drehteil('chromdunkel', [(0, 0.0034), (0.0022, 0.0030), (0.0022, 0)], o + e * (r + 0.0095) + V(0, 0, -0.005), e, 6, 30)
    # Bügel und Fuß
    w = np.radians(np.linspace(180, 360, 15))
    k.rohr('schwarz', [o + V(np.cos(t) * (r + 0.0125), np.sin(t) * (r + 0.0125), -0.022) for t in w], 0.0042, 6)
    k.kasten('schwarz', o + V(0, -r - 0.018, -0.026), (0.046, 0.012, 0.030), 0.002, None, 1)
    for s in (1, -1):
        schraube(k, o + V(s * (r + 0.0140), 0.002, -0.022), (s, 0, 0), 0.0055, h=0.006)


def kuehler(k):
    """Ladeluft- und Wasserkühler hinter dem Gitter: senkrechte Rohre, davor schräge Lamellen mit Tiefe"""
    for x in np.arange(-0.345, 0.346, 0.0115):
        k.gitter('alu', [[(x + a, y, zz) for a, zz in ((-0.0035, 1.893), (0, 1.899), (0.0035, 1.893))] for y in (0.390, 0.757)], kante=20)
    for y in np.arange(0.398, 0.757, 0.0153):
        k.loft('alu', [[(x, y + 0.0060, 1.906), (x, y - 0.0060, 1.930), (x, y - 0.0008, 1.9325), (x, y + 0.0085, 1.907)] for x in (-0.352, 0.352)][::-1], True, 20)


def luefter(k):
    """Haubenschlitze: aufgestellte Lamellen mit dunkler Öffnung nach hinten, seitlich gefasst"""
    oben = Tast(k)
    oben.T = np.concatenate([p[i] for m in ('lack', 'kunststoff', 'schwarz') for p, _, _, i in k.teile[m]])
    for x0, x1, z0, z1, anz in ((-0.455, 0.455, 1.095, 1.222, 6), (-0.410, 0.410, 1.660, 1.762, 5), (0.580, 0.670, 1.655, 1.745, 5), (-0.670, -0.580, 1.655, 1.745, 5)):
        xs = np.linspace(x0, x1, 9 if x1 - x0 > 0.5 else 3)
        # glatte Fläche durch die Oberseite des Einsatzes, damit die Lamellen gerade stehen
        q = [oben((x, 1.3, z), (0, -1, 0))[0] for x in np.linspace(x0, x1, 9) for z in np.linspace(z0, z1, 9)]
        q = np.array([p for p in q if p is not None and p[1] > 0.7])
        form = lambda x, z: np.stack([np.ones_like(x), x - (x0 + x1) / 2, z - (z0 + z1) / 2, (x - (x0 + x1) / 2) ** 2], -1)
        for _ in range(3):
            b = np.linalg.lstsq(form(q[:, 0], q[:, 2]), q[:, 1], rcond=None)[0]
            e = q[:, 1] - form(q[:, 0], q[:, 2]) @ b
            q = q[e > -0.001] if (e > -0.001).sum() > 12 else q
        hoehe = lambda x, z: float(form(np.array(x), np.array(z)) @ b)
        for z in np.linspace(z0 + 0.016, z1, anz):
            ringe = []
            for x in xs:
                u, v = hoehe(x, z), hoehe(x, z - 0.012)
                ringe.append([(x, u - 0.001, z), (x, u + 0.0010, z), (x, v + 0.0090, z - 0.013), (x, v + 0.0074, z - 0.013)])
            f = np.asarray(ringe)
            n = np.cross(f[0, 1] - f[0, 0], f[0, 2] - f[0, 1])
            k.loft('kunststoff', f if n[0] > 0 else f[:, ::-1], True, 25)
        for x in (x0, x1):
            k.rohr('gummi', [(x, hoehe(x, z) + 0.002, z) for z in np.linspace(z0 - 0.002, z1 + 0.002, 3)], 0.0032, 5)


def kleinteile(k, tast):
    """Schrauben, Gummilippe, Wagenheberaufnahmen, Streben, Einsatz in den Radhäusern"""
    # Gummilippe an der Unterkante der Frontschürze
    lippe = []
    for x in np.linspace(-0.80, 0.80, 41):
        for y in np.arange(0.236, 0.34, 0.004):
            p, n = tast((x, y, 3), (0, 0, -1))
            if p is not None and p[2] > 1.7:
                lippe.append((x, y - 0.002, p[2] - 0.003))
                break
    if len(lippe) > 20:
        k.rohr('gummi', lippe, 0.0065, 6)
    # Schnellverschlüsse an der Stoßstange
    for x in (-0.62, -0.25, 0.25, 0.62):
        p, n = tast((x, 0.583, 3), (0, 0, -1))
        if p is not None and p[2] > 1.9 and n[2] > 0.7:
            k.drehteil('alu', [(0, 0.0115), (0.0015, 0.0110), (0.0022, 0.0085), (0.0010, 0.0070), (0.0010, 0)], p, n, 16, 30)
            k.kasten('chromdunkel', p + n * 0.0014, (0.0105, 0.0022, 0.002), 0.0005, None, 1)
    # Wagenheberaufnahmen im Schweller
    for s in (1, -1):
        for z in (0.62, -0.66):
            p, n = tast((s * 2, 0.262, z), (-s, 0, 0))
            if p is not None and abs(p[0]) > 0.7:
                k.drehteil('alu', [(0, 0.026), (0.003, 0.025), (0.004, 0.022), (0.004, 0.016), (-0.001, 0.015)], p, n, 20, 30)
                k.drehteil('schwarz', [(0.0012, 0.0155), (0.0011, 0)], p, n, 14)
    # Unterfahrschutz: gerollte Vorderkante und Streben zur Schürze
    k.rohr('alu', [(x, 0.282, 2.023) for x in (-0.512, -0.508, 0.508, 0.512)], [0.005, 0.0085, 0.0085, 0.005], 10)
    for s in (1, -1):
        k.rohr('alu', [(s * 0.47, 0.262, 1.985), (s * 0.47, 0.335, 1.955)], 0.0070, 8)
    # Radhäuser: Sicken und Klipse auf der Schale
    schale = Tast(k)
    schale.T = np.concatenate([p[i] for p, _, _, i in k.teile['unterboden']])
    for zr in ACHSEN:
        for s in (1, -1):
            for x in (0.645, 0.700, 0.755):
                bahn = []
                for w in np.radians(np.arange(40, 141, 7)):
                    d = V(0, np.sin(w), np.cos(w))
                    p, _ = schale((s * x, NABE, zr), d)
                    if p is None or not 0.38 < np.hypot(p[1] - NABE, p[2] - zr) < 0.56:
                        if len(bahn) > 2:
                            k.rohr('unterboden', bahn, 0.0042, 4, False)
                        bahn = []
                        continue
                    bahn.append(p - d * 0.0005)
                    if x == 0.755 and len(bahn) % 4 == 2:
                        k.drehteil('kunststoff', [(0, 0.011), (0.002, 0.0105), (0.0035, 0.006), (0.0035, 0)], p + V(s * 0.022, 0, 0), -d, 10, 30)
                if len(bahn) > 2:
                    k.rohr('unterboden', bahn, 0.0042, 4, False)


def anbau(k):
    tast = Tast(k)
    dach = lambda x, z: tast((x, 3, z), (0, -1, 0))
    for s in (1, -1):
        scheinwerfer(k, (s * 0.1025, 0.737, 2.103), 0.0705, 0.058, True, False)
        scheinwerfer(k, (s * 0.2970, 0.737, 2.103), 0.0705, 0.058, True, True)
        scheinwerfer(k, (s * 0.5075, 0.6945, 1.953), 0.0600, 0.060, False, False)
        scheinwerfer(k, (s * 0.6600, 0.6945, 1.954), 0.0600, 0.060, False, True)
    kuehler(k)
    luefter(k)
    kleinteile(k, tast)

    # Radläufe: Gummilippe, Schrauben, Schmutzfänger
    for zr in ACHSEN:
        a = kante(k, zr)
        for s in (1, -1):
            bahn = [(s * (x + 0.001), NABE + np.sin(np.radians(w)) * r, zr + np.cos(np.radians(w)) * r) for w, r, x in a]
            k.rohr('gummi', bahn, 0.0065, 8)
            # Innenflansch bis zur Schale, damit nirgends ein Spalt offen bleibt
            auss = np.array(bahn)
            inn = auss + np.c_[np.full(len(a), -s * 0.10), (np.maximum(np.sin(np.radians(a[:, 0])), 0) * 0.040), (np.cos(np.radians(a[:, 0])) * 0.012)]
            for q in (1, -1):
                k.gitter('schwarz', np.stack([auss, inn])[::q])
            for w in np.arange(18, 170, 19):
                r = np.interp(w, a[:, 0], a[:, 1]) + 0.026
                p, n = tast((s * 2, NABE + np.sin(np.radians(w)) * r, zr + np.cos(np.radians(w)) * r), (-s, 0, 0))
                if p is not None and abs(p[0]) > 0.82:
                    schraube(k, p - n * 0.0005, n, 0.0055)
    for s in (1, -1):
        for zl, x0, x1, oben in ((ACHSEN[0] - 0.385, 0.655, 0.915, 0.47), (ACHSEN[1] - 0.395, 0.655, 0.915, 0.43)):
            ringe = []
            for t in np.linspace(0, 1, 9):
                y, z, b = oben - t * (oben - 0.085), zl - 0.035 * t ** 1.6, 0.004 * t
                e = 0.022 if t == 1 else 0
                xs = np.linspace(x0 + e, x1 + b - e, 7)
                ringe.append([(s * x, y, z + 0.0035 + 0.006 * np.sin((x - x0) / (x1 - x0) * np.pi) * t) for x in xs]
                             + [(s * x, y, z - 0.0035 + 0.006 * np.sin((x - x0) / (x1 - x0) * np.pi) * t) for x in xs[::-1]])
            R = np.asarray(ringe)
            k.loft('lappen', R if s < 0 else R[:, ::-1], True, 40)
            k.kasten('alu', (s * (x0 + x1) / 2, oben - 0.03, zl - 0.007), (x1 - x0 - 0.04, 0.022, 0.003), 0.001)
            for x in np.linspace(x0 + 0.04, x1 - 0.04, 4):
                schraube(k, (s * x, oben - 0.03, zl - 0.0085), (0, 0, -1), 0.005)

    # Unterfahrschutz: gekantetes Alublech mit Sicken, Schrauben und Ablauflöchern
    bahn = [(2.022, 0.282), (2.006, 0.246), (1.965, 0.212), (1.86, 0.190), (1.60, 0.165), (1.15, 0.150), (1.02, 0.160)]
    zb, yb = np.array(bahn)[::-1].T
    yu = lambda z: np.interp(z, zb, yb)
    zz = np.unique(np.r_[zb, np.linspace(1.02, 1.95, 12)])[::-1]
    xs = np.r_[-0.53, -0.505, np.linspace(-0.48, 0.48, 41), 0.505, 0.53]
    sicke = lambda x, z: 0.006 * np.clip(1.6 - 3.2 * abs(((x / 0.16) % 1) - 0.5), 0, 1) * weich((1.90 - z) / 0.06) * weich((z - 1.07) / 0.05)
    obl = [[(x, yu(z) + max(0, abs(x) - 0.505) * 0.9 - sicke(x, z), z) for x in xs] for z in zz]
    obl = np.asarray(obl)
    k.gitter('alu', obl[:, ::-1], kante=24)
    k.gitter('alu', obl + [0, 0.005, 0], kante=24)
    rand = np.concatenate([obl[0], obl[1:, -1], obl[-1, ::-1][1:], obl[::-1, 0][1:-1]])
    k.gitter('alu', np.stack([rand + [0, 0.005, 0], rand]), zu_u=True)
    for x in (-0.44, -0.16, 0.16, 0.44):
        schraube(k, (x, 0.264, 2.0145), (0, -0.4, 0.92), 0.008, 'chrom')
        for z in (1.94, 1.10):
            schraube(k, (x + 0.08 * (abs(x) < 0.3) * np.sign(x), yu(z), z), (0, -1, 0.15), 0.008, 'chrom')
    for x in (-0.32, 0, 0.32):
        for z in (1.72, 1.45, 1.25):
            k.drehteil('schwarz', [(0.0015, 0.020), (0.002, 0.0)], (x, yu(z), z), (0, -1, 0), 16)

    # Kühlergitter: Draht vor den Rippen, seitlich neben den Blinkern
    gewebe(k, 'netz', -0.365, 0.365, 0.425, 0.555, lambda x, y: 2.032)
    for s in (1, -1):
        x0, x1 = sorted((s * 0.415, s * 0.655))
        gewebe(k, 'netz', x0, x1, 0.478, 0.545, lambda x, y: 2.030 - (abs(x) - 0.41) * 0.10)

    # Abschleppschlaufen: vorn und hinten Gurtband mit Öse
    for zo, yo, ri, xo in ((2.035, 0.345, 1, -0.33), (-1.905, 0.335, -1, -0.28)):
        bogen = [(xo, yo + 0.032, zo - ri * 0.03)] + [(xo, yo + 0.032 * np.cos(w), zo + ri * (0.018 + 0.052 * np.sin(w))) for w in np.linspace(0, np.pi, 15)] + [(xo, yo - 0.032, zo - ri * 0.03)]
        ringe = []
        for i, p in enumerate(bogen):
            p = V(*p)
            d = einheit(V(*bogen[min(i + 1, len(bogen) - 1)]) - V(*bogen[max(i - 1, 0)]))
            q = np.cross(d, V(1, 0, 0)) * 0.0022
            ringe.append([p + V(0.021, 0, 0) + q, p - V(0.021, 0, 0) + q, p - V(0.021, 0, 0) - q, p + V(0.021, 0, 0) - q])
        R = np.asarray(ringe) if ri < 0 else np.asarray(ringe)[:, ::-1]
        k.gitter('haken', R, zu_u=True, kante=40)
        k.kasten('alu', (xo, yo + 0.032, zo + ri * 0.004), (0.05, 0.009, 0.022), 0.002)

    # Haubenhalter: Teller, Stift, Splint, Sicherungsseil
    for s in (1, -1):
        for x, z in ((0.55, 1.78), (0.50, 1.045)):
            p, n = dach(s * x, z)
            k.drehteil('alu', [(0, 0.024), (0.0015, 0.024), (0.0035, 0.021), (0.0035, 0.009), (0.001, 0.008)], p, n, 28, 30)
            k.drehteil('chromdunkel', [(0, 0.0058), (0.020, 0.0058), (0.0225, 0.004), (0.0225, 0)], p, n, 12, 35)
            e = einheit(np.cross(n, V(0.25, 0, 1)))
            f = np.cross(e, n)
            o = p + n * 0.011
            k.rohr('chrom', [o - e * 0.018, o + e * 0.022, o + e * 0.030 + f * 0.007, o + e * 0.022 + f * 0.013, o - e * 0.004 + f * 0.0085], 0.0013, 6, rund=0.007)
            enden = [o + e * 0.030 + f * 0.007, p + e * 0.045 + f * 0.03 + n * 0.006, p + e * 0.03 + f * 0.060 + n * 0.004]
            k.rohr('schwarz', enden, 0.0011, 5, rund=0.03)
            schraube(k, p + e * 0.03 + f * 0.060 - n * 0.001, n, 0.0035)

    # Dachhutze mit offenem Maul, Steg und Gitter
    zl = [0.060, 0.045, 0.0, -0.08, -0.18, -0.30, -0.42, -0.50]
    hh = [0.066, 0.070, 0.0725, 0.071, 0.062, 0.044, 0.020, 0.004]
    bb = [0.165, 0.166, 0.167, 0.165, 0.160, 0.150, 0.136, 0.126]
    w = np.linspace(0, 1, 25)

    def bug(z, h, b, d=0.0):
        """Querschnitt: links unten → über die Mitte → rechts unten, unten auf dem Dach"""
        aus = []
        for t in w:
            u = 1 - 2 * t
            x = np.sign(u) * (1 - (1 - abs(u)) ** 1.7) * (b - d)
            y = (h - d) * (1 - abs(u) ** 5.0) ** 0.5
            p, _ = dach(x, z)
            aus.append((x, p[1] - 0.002 + y, z))
        return aus

    f = Netz('x')
    aussen = [bug(z, h, b) for z, h, b in zip(zl, hh, bb)]
    f.gitter('lack', np.asarray(aussen)[:, ::-1], kante=40)
    lackteil(k, f, 2)
    drin = [bug(z, h, b, 0.007) for z, h, b in zip(zl[:5], hh, bb)]
    k.gitter('schwarz', np.asarray(drin), kante=40)
    k.gitter('kunststoff', np.stack([drin[0], aussen[0]]), kante=30)
    k.gitter('kunststoff', np.stack([aussen[0], drin[0]]), kante=30)
    yd = dach(0, 0.05)[0][1]
    for x in (-0.055, 0.055):
        k.kasten('kunststoff', (x, yd + 0.028, 0.0), (0.005, 0.062, 0.08), 0.002)
    gewebe(k, 'netz', -0.152, 0.152, yd + 0.002, yd + 0.056, lambda x, y: 0.012, 0.010, 0.0009)
    for x in (-0.166, 0.166):
        for z in (0.02, -0.12, -0.26):
            p, n = dach(x * 1.07, z)
            schraube(k, p, n, 0.0045)

    # Heckflügel: verstellbares Oberblatt aus Carbon über dem Serienflügel
    bogen = [(0.0, 0.0), (0.012, 0.011), (0.035, 0.016), (0.065, 0.012), (0.095, 0.0), (0.095, -0.002), (0.065, 0.006), (0.035, 0.008), (0.012, 0.003)]
    c, si = np.cos(np.radians(27)), np.sin(np.radians(27))
    zy = [(-1.285 - u * c - v * si, 1.487 + u * si + v * c) for u, v in bogen]
    k.profil('carbon', zy, -0.545, 0.545, 0, kante=40)
    for s in (1, -1):
        x = s * 0.549
        k.profil('carbon', [(-1.235, 1.400), (-1.245, 1.478), (-1.275, 1.520), (-1.395, 1.560), (-1.412, 1.545), (-1.372, 1.440), (-1.330, 1.405)], x - 0.0025, x + 0.0025, 0.001)
        for z, y in ((-1.296, 1.492), (-1.262, 1.435), (-1.335, 1.435)):
            schraube(k, (x + s * 0.0025, y, z), (s, 0, 0), 0.0055, 'alu')
        for j in range(5):  # Lochreihe zum Verstellen
            a = np.radians(8 + j * 11)
            o = V(x + s * 0.003, 1.492 + 0.068 * np.sin(a), -1.296 - 0.068 * np.cos(a))
            k.drehteil('alu' if j == 2 else 'schwarz', [(0, 0.0042), (0.004 if j == 2 else 0.0004, 0.0038), (0.004 if j == 2 else 0.0005, 0)], o, (s, 0, 0), 10)
        x = s * 0.19
        k.profil('alu', [(-1.262, 1.43), (-1.285, 1.485), (-1.325, 1.507), (-1.332, 1.497), (-1.305, 1.475), (-1.295, 1.43)], x - 0.003, x + 0.003, 0.001)

    # Endrohr: Mantel, umgelegter Rand, Innenrohr
    o, d = V(0.625, 0.372, -1.845), V(0.0, -0.03, -1)
    k.drehteil('auspuff', [(-0.06, 0.037), (0.0, 0.043), (0.068, 0.045), (0.072, 0.0435), (0.072, 0.0405), (0.066, 0.039), (-0.05, 0.036)], o, d, 32, 40)
    k.drehteil('chromdunkel', [(0.050, 0.030), (0.052, 0.0285), (0.050, 0.027), (-0.05, 0.027), (-0.05, 0.0)], o, d, 24, 40)
    k.drehteil('auspuff', [(-0.05, 0.030), (0.050, 0.030)], o, d, 24)
    k.drehteil('schwarz', [(-0.02, 0.039), (-0.021, 0.028)], o, d, 24)

    # Dach: Funkantenne, flache GPS-Antenne, Kabel
    p, n = dach(-0.30, -0.62)
    k.drehteil('schwarz', [(0, 0.022), (0.006, 0.021), (0.016, 0.012), (0.030, 0.008), (0.034, 0.0)], p, n, 18)
    k.rohr('schwarz', [p + n * 0.028, p + V(0, 0.16, -0.05), p + V(0, 0.38, -0.155)], [0.0032, 0.0022, 0.0012], 6)
    p, n = dach(0.28, -0.70)
    k.drehteil('kunststoff', [(0, 0.036), (0.008, 0.035), (0.015, 0.028), (0.018, 0.012), (0.018, 0)], p, n, 28, 50)

    # Scheibenhalter an der Heckscheibe, Ziehgriff der Feuerlöschanlage und Hauptschalter vor der Frontscheibe
    for x in (-0.60, -0.565):
        p, n = dach(x, 1.02)
        k.drehteil('haken' if x < -0.58 else 'chromdunkel', [(0, 0.009), (0.004, 0.009), (0.005, 0.005), (0.014, 0.005), (0.015, 0.0)], p, n, 14)


def baue():
    k, innen, scheiben, schmutz = Netz('karosse'), Netz('innenblech'), Netz('scheiben'), Netz('frontschmutz')
    delta(k, innen, scheiben, schmutz)
    anbau(k)
    return [k, innen, scheiben, schmutz]


# ---------- Bilder ----------
def feldpunkt(feld, x, y, z, n):
    u, v = lack_uv(np.array([[x, y, z]]), feld)[0]
    return u * n, v * n


def rauschen(n, welle, saat):
    """Weiches Rauschen (Wellenlänge in Bildpunkten), Mittel 0, Streuung 1"""
    g = np.fft.rfft2(np.random.default_rng(saat).normal(size=(n, n)).astype(np.float32))
    f = np.hypot(np.fft.fftfreq(n)[:, None], np.fft.rfftfreq(n)[None])
    a = np.fft.irfft2(g * np.exp(-(f * welle) ** 2 * 2), s=(n, n))
    return (a - a.mean()) / a.std()


def backen_normal(n=4096):
    """Das Delta hat für den Lack keine Normalmap: feine Handarbeitsdellen, Nietreihen und Schweißnaht-Sicken aus einer Höhenkarte (Meter)"""
    from PIL import Image
    h = (rauschen(n, 150, 1) * 0.00022 + rauschen(n, 45, 2) * 0.000018).astype(np.float32)
    mpp = 1 / (0.235 * n)

    def niet(feld, x, y, z, r=0.0048, hoch=0.0011):
        u, v = feldpunkt(feld, x, y, z, n)
        s = LACK_FELDER[feld][2] * n
        k = int(r * s * 2) + 2
        a, b = int(u), int(v)
        if not (k < a < n - k and k < b < n - k):
            return
        Y, X = np.mgrid[b - k:b + k + 1, a - k:a + k + 1]
        d = np.hypot(X - u, Y - v) / (r * s)
        h[b - k:b + k + 1, a - k:a + k + 1] += hoch * np.sqrt(np.clip(1 - d * d, 0, 1)) - 0.00035 * np.exp(-((d - 1.15) / 0.18) ** 2)

    for feld, s in (('links', 1), ('rechts', -1)):
        for z in np.arange(-0.84, 0.86, 0.085):
            niet(feld, s * 0.8, 0.292, z)
    for s in (1, -1):
        for z in np.arange(-1.05, 0.06, 0.09):
            niet('oben', s * 0.545, 1.45, z, 0.004)
    for x in np.arange(-0.48, 0.49, 0.08):
        niet('oben', x, 1.45, -1.12, 0.004)
    gy, gx = np.gradient(h, mpp)
    N = np.stack([-gx, gy, np.ones_like(h)], 2)
    N /= np.linalg.norm(N, axis=2, keepdims=True)
    Image.fromarray(np.round((N * 0.5 + 0.5) * 255).astype(np.uint8)).save(TEX / 'lack_normal.png', optimize=True)


def backen_ao(n=2048, proben=96):
    import bpy
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    from PIL import Image
    netze = baue()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    P, U, rest = [], [], []
    for t in netze:
        if t.name == 'frontschmutz':
            continue
        for m, v in t.teile.items():
            for p, _, u, i in v:
                if m == 'lack':
                    P.append(p[i]), U.append(u[i])
                elif m not in ('glas', 'frontscheibe', 'streuglas', 'netz'):
                    rest.append(p[i])
    P, U = np.concatenate(P), np.concatenate(U)
    # Was hinter anderem Blech desselben Feldes liegt, wird nicht gebacken, sonst überschreibt es das sichtbare
    richt = np.array([(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, 0, 1), (0, 0, -1)], float)
    d = flaeche(P.reshape(-1, 3), np.arange(len(P) * 3).reshape(-1, 3)) @ richt.T
    c = U.mean(1)
    v = 1 - c[:, 1]
    feld = np.where(v < 0.344, 0, np.where(v < 0.684, 1, np.where(c[:, 0] < 0.685, 2, np.where(v < 0.843, 3, 4))))
    vorn = np.ones(len(P), bool)
    for f in range(5):
        w = np.flatnonzero(feld == f)
        b = BVHTree.FromPolygons(P[w].reshape(-1, 3).tolist(), np.arange(len(w) * 3).reshape(-1, 3).tolist())
        for j in w:
            o = P[j].mean(0) + richt[f] * 0.002
            vorn[j] = b.ray_cast(Vector(o), Vector(richt[f]))[0] is None and d[j, f] > 0

    def ding(name, T, uv=None):
        me = bpy.data.meshes.new(name)
        me.from_pydata(T.reshape(-1, 3).tolist(), [], np.arange(len(T) * 3).reshape(-1, 3).tolist())
        if uv is not None:
            me.uv_layers.new().data.foreach_set('uv', uv.reshape(-1))
        o = bpy.data.objects.new(name, me)
        s.collection.objects.link(o)
        return o

    ding('rest', np.concatenate([*rest, P[~vorn]]))
    o = ding('lack', P[vorn], U[vorn])
    m = bpy.data.materials.new('m')
    m.use_nodes = True
    k = m.node_tree.nodes.new('ShaderNodeTexImage')
    k.image = bild = bpy.data.images.new('ao', n, n, float_buffer=True, alpha=True)
    bild.colorspace_settings.name = 'Non-Color'
    bild.generated_color = (1, 1, 1, 1)
    m.node_tree.nodes.active = k
    o.data.materials.append(m)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    s.world = bpy.data.worlds.new('w')
    s.world.light_settings.distance = 0.35
    s.render.engine, s.cycles.samples = 'CYCLES', proben
    s.render.threads_mode, s.render.threads = 'FIXED', 2
    bpy.ops.object.bake(type='AO', margin=8, use_clear=False)
    a = np.empty(n * n * 4, np.float32)
    bild.pixels.foreach_get(a)
    a = np.clip(a.reshape(n, n, 4)[::-1, :, 0], 0, 1)
    # leicht glätten (Rauschen der Stichproben)
    g = np.pad(a, 1, mode='edge')
    a = sum(g[1 + y:n + 1 + y, 1 + x:n + 1 + x] * w for y, x, w in ((0, 0, .4), (0, 1, .1), (0, -1, .1), (1, 0, .1), (-1, 0, .1), (1, 1, .05), (-1, -1, .05), (1, -1, .05), (-1, 1, .05)))
    Image.fromarray((a * 255).astype(np.uint8)).save(TEX / 'lack_ao.png', optimize=True)


def backen():
    backen_normal()
    backen_ao()


if __name__ == '__main__':
    if 'backen' in sys.argv:
        backen()
    elif 'teile' in sys.argv:  # Übersicht der Einzelteile des Delta: Nummer, Dreiecke, kleinste und größte Ecke
        for name, mat, P, N, I in glb_lesen(quelle()):
            if name.startswith(('rad_', 'rim_')):
                continue
            P = P * [1.13, 1.0366, 1.0366] + [0, 0.022, 0.013366]
            K = stuecke(P, I)
            print('==', name, mat, len(I), K.max() + 1)
            for s in np.unique(K):
                p = P[np.unique(I[K == s])]
                if np.ptp(p, axis=0).max() > 0.06 and p[:, 0].mean() > -0.02:
                    print(s, (K == s).sum(), *p.min(0).round(3), '|', *p.max(0).round(3))
    else:
        t = baue()
        print({n.name: n.zahl() for n in t}, sum(n.zahl() for n in t))
        print({m: sum(len(i) for *_, i in v) for m, v in t[0].teile.items()})
