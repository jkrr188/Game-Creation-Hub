#!/usr/bin/env python3
"""Räder für Muscle (Fünfspeiche mit Tiefbett, Straßenreifen) und Pickup (gelochte Stahlfelge, Geländereifen), eigener Code.
Form: `rad_teil('muscle')` liefert den fertigen Knoten für auto_muscle.py / auto_pickup.py, ganz ohne Blender (unter 1 s).
Bilder: `raeder.py [--kante 1024]` rechnet den gemeinsamen Satz Texturen/raeder_* (Abnutzung aus Basis/Modellbau~/veredeln.py).
Maße innen: a = nach außen (Unity +x, glTF −x), r = Abstand zur Achse, w = Winkel (0 = oben, von außen gesehen im Uhrzeigersinn).
Bild: Was sich am Rad wiederholt, liegt nur einmal im Bogen (`kopien`). Wer Maße ändert, verschiebt den Bogen: danach Bilder neu rechnen."""
import numpy as np

import gemeinsam
from gemeinsam import ab, kasten, misch, rausch, schrift, stempel, teil, wahl, weich

B = 2048                      # Einheit des Bogens, unabhängig von --kante
FLANKE = dict(muscle=(0, 326), pickup=(334, 660))  # Zeilen der Reifenflanken, darunter liegt alles andere
AB_ZEILE, RAND = 668, 5
TAU = 2 * np.pi

# Querschnitt je Rad, Hälfte außen. profil = Oberkante der Blöcke, grund = Rillengrund und Flanke (ab `flanke` ohne Blöcke)
MASS = dict(
    muscle=dict(teilungen=50, sektor=5, speichen=5, felge=1,
                profil=[(0, .3600), (.040, .3596), (.076, .3582), (.105, .3540), (.1285, .3390), (.1405, .3185)],
                grund=[(0, .3505), (.076, .3488), (.102, .3450), (.1235, .3335), (.1405, .3180), (.1455, .2900), (.1410, .2580), (.1290, .2320), (.1150, .2090)], flanke=4),
    pickup=dict(teilungen=24, sektor=2, speichen=8, felge=1,
                profil=[(0, .4200), (.050, .4192), (.108, .4130), (.1385, .3930), (.1520, .3600)],
                grund=[(0, .4040), (.1260, .3870), (.1515, .3580), (.1555, .3200), (.1440, .2650), (.1200, .2120)], flanke=2))


def raum(a, r, w):
    a, r, w = np.broadcast_arrays(*(np.asarray(x, float) for x in (a, r, w)))
    return np.stack([-a, r * np.cos(w), r * np.sin(w)], -1)


class Rad:
    """Sammelt Flächen je Ecke: P, N (t, 3, 3) und U in Metern auf einer eigenen Karte; `kopien` mal um die Achse gedreht"""

    def __init__(self, art):
        self.art, self.m, self.stuecke = art, MASS[art], []

    def dazu(self, stoff, P, N, U, kopien=1, fest=None):
        gut = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) > 1e-11
        P, N, U = P[gut], N[gut], U[gut]
        falsch = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * N.sum(1)).sum(1) < 0
        for X in (P, N, U):
            X[falsch] = X[falsch][:, ::-1]
        self.stuecke.append(dict(stoff=stoff, P=P, N=N, U=U, kopien=kopien, fest=fest))

    def gitter(self, stoff, P, N, U, **k):
        """Felder (j, i, …) → zwei Dreiecke je Masche"""
        d = lambda X: np.concatenate([np.stack([X[:-1, :-1], X[1:, :-1], X[1:, 1:]], 2), np.stack([X[:-1, :-1], X[1:, 1:], X[:-1, 1:]], 2)]).reshape(-1, 3, X.shape[-1])
        self.dazu(stoff, d(P), d(N), d(U), **k)

    def dreh(self, stoff, prof, n, innen=False, kopien=1, von=0, bis=None, flach=False, kante=50, **k):
        """Querschnitt [(a, r)] um die Achse. Normalen links der Laufrichtung, innen=True dreht sie um; flach = Karte von vorn statt abgewickelt"""
        q = np.asarray(prof, float)
        t = np.diff(q, axis=0)
        t /= np.linalg.norm(t, axis=1, keepdims=True)
        nn = np.c_[-t[:, 1], t[:, 0]] * (-1 if innen else 1)
        lang = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
        w = np.linspace(0, TAU / kopien, n // kopien + 1)
        for j in range(von, len(q) - 1 if bis is None else bis):
            ecke = []
            for i, x in ((j, j - 1), (j + 1, j + 1)):  # weich, wenn der Knick klein ist
                v = nn[j] + (nn[x] if 0 <= x < len(nn) and nn[x] @ nn[j] > np.cos(np.radians(kante)) else 0)
                ecke.append(v / np.linalg.norm(v))
            P = raum(q[j:j + 2, :1], q[j:j + 2, 1:], w[None])
            ne = np.array(ecke)
            N = np.stack([np.repeat(-ne[:, :1], len(w), 1), ne[:, 1:] * np.cos(w), ne[:, 1:] * np.sin(w)], -1)
            U = P[..., [2, 1]].copy() if flach else np.stack(np.broadcast_arrays(w[None] * q[:, 1].max(), lang[j:j + 2, None]), -1)
            self.gitter(stoff, P, N, U, kopien=kopien, **k)
            if j > von:  # eine Karte für das ganze Drehteil
                x = self.stuecke.pop()
                for f in 'PNU':
                    self.stuecke[-1][f] = np.concatenate([self.stuecke[-1][f], x[f]])

    def block(self, s0, s1, mitte, halb, schief, tief=None):
        """Ein Profilblock zwischen den Stellen s0 und s1 (a, quer über den Reifen): Deckfläche folgt der runden Schulter, vier Wände bis zum Rillengrund"""
        o, g = (np.array([(-a, r) for a, r in m[:0:-1]] + list(m)) for m in (self.m['profil'], self.m['grund'][:self.m['flanke'] + 1]))
        a = np.r_[s0, [x for x in o[:, 0] if s0 + .004 < x < s1 - .004], s1]
        r = np.interp(a, o[:, 0], o[:, 1])
        rg = np.minimum(np.interp(a, g[:, 0], g[:, 1]), r - .0004)
        if tief:
            rg = np.maximum(rg, r - tief)
        R = self.m['profil'][0][1]
        s = np.r_[0, np.cumsum(np.hypot(np.diff(a), np.diff(r)))]
        w = mitte + schief(a)[:, None] + np.array([-halb, halb]) / R
        # unten etwas breiter, wie aus der Form gezogen
        oben, unten = raum(a[:, None], r[:, None], w), raum(a[:, None], rg[:, None], w + np.array([-1, 1]) * .0012 / R)
        UO = np.stack([w * R, np.repeat(s[:, None], 2, 1)], -1)
        da, dr = np.gradient(a), np.gradient(r)
        NO = raum(-dr[:, None], da[:, None], w)
        NO /= np.linalg.norm(NO, axis=-1, keepdims=True)
        teile = [(oben, NO, UO)]
        t = (r - rg)[:, None]
        for i, vz in ((0, -1), (1, 1)):
            teile.append((np.stack([oben[:, i], unten[:, i]], 1), vz, np.stack([UO[:, i], UO[:, i] + np.c_[vz * t, 0 * t]], 1)))
        for j, vz in ((0, -1), (-1, 1)):
            if t[j] > .002:
                teile.append((np.stack([oben[j], unten[j]]), 0, np.stack([UO[j], UO[j] + [0, vz * t[j, 0]]])))
        m, aus = oben.mean((0, 1)), []
        for P, N, U in teile:
            d = lambda X: np.concatenate([np.stack([X[:-1, :-1], X[1:, :-1], X[1:, 1:]], 2), np.stack([X[:-1, :-1], X[1:, 1:], X[:-1, 1:]], 2)]).reshape(-1, 3, X.shape[-1])
            p = d(P)
            if np.ndim(N) == 0:
                f = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
                f *= np.sign((f * (p.mean(1) - m)).sum(1, keepdims=True))
                n = np.repeat((f / (np.linalg.norm(f, axis=1, keepdims=True) + 1e-15))[:, None], 3, 1)
            else:
                n = d(N)
            aus.append((p, n, d(U)))
        self.dazu('reifen', *(np.concatenate(x) for x in zip(*aus)), kopien=self.m['teilungen'] // self.m['sektor'])

    def scheibe(self, stoff, loch, r0, r1, vorn, grat, je, dick, rund, ecken):
        """Felgenschüssel mit Fenstern. loch(q) = halber Winkel des Fensters in Höhe q, vorn(r) = Lage der Vorderseite, grat(r) = Buckel in der Speichenmitte"""
        N, kop = self.m['speichen'], self.m['felge']
        x = np.linspace(-1, 1, je + 1)[:-1]
        S = np.r_[np.c_[x, 0 * x - 1], np.c_[0 * x + 1, x], np.c_[-x, 0 * x + 1], np.c_[0 * x - 1, -x]]
        S = np.r_[S, S[:1]]
        k = ((np.abs(S) ** ecken).sum(1) ** (1 / ecken))[:, None]
        E = S / k
        rm, rh, hw = loch

        def ring(f, hinten=0., zu=0.):
            """Fensterrand, um f nach außen versetzt; zu = Weg zur Sektorgrenze 0..1"""
            r = rm + E[:, 1] * (rh + f)
            w = E[:, 0] * (hw(r) + f / r)
            re, we = np.where(S[:, 1] < 0, rm + S[:, 1] * (rm - r0), rm + S[:, 1] * (r1 - rm)), S[:, 0] * np.pi / N
            r, w = r + (re - r) * zu, w + (we - w) * zu
            speiche = weich(.25, 1, np.abs(w) / (np.pi / N))
            return np.stack([vorn(r) + grat(r) * speiche - hinten, r, w], -1)
        ringe = [ring(-.002, dick), ring(0, rund), ring(rund), ring(rund, 0, .5), ring(rund, 0, 1)]
        L = np.array(ringe)
        voll = np.concatenate([L + [0, 0, i * TAU / N] for i in range(N)], 1).reshape(len(L), N, -1, 3)
        P = raum(voll[..., 0], voll[..., 1], voll[..., 2])
        d = lambda X: np.concatenate([np.stack([X[:-1, :, :-1], X[1:, :, :-1], X[1:, :, 1:]], -2), np.stack([X[:-1, :, :-1], X[1:, :, 1:], X[:-1, :, 1:]], -2)], 0)
        D = d(P)                                     # (Ring, Fenster, Ecke, 3, 3)
        nr = lambda X: np.unique(np.round(X.reshape(-1, 3) * 20000).astype(int), axis=0, return_inverse=True)[1].reshape(-1)
        F = np.cross(D[..., 1, :] - D[..., 0, :], D[..., 2, :] - D[..., 0, :])
        M = raum(np.full(N, vorn(rm) - .5 * dick), np.full(N, rm), np.arange(N) * TAU / N)[None, :, None]
        wand = np.arange(len(D)) % (len(L) - 1) == 0  # Lochwand zeigt zur Fenstermitte, der Rest nach vorn
        soll = np.where(wand[:, None, None, None], M - D.mean(-2), np.array([-1., 0, 0]))
        F *= np.sign((F * soll).sum(-1, keepdims=True))
        Fe = np.repeat(F[..., None, :], 3, -2)
        i = nr(D) * 2 + np.repeat(np.broadcast_to(wand[:, None, None], D.shape[:3]).reshape(-1), 3)
        Nn = np.zeros((i.max() + 1, 3))
        np.add.at(Nn, i, Fe.reshape(-1, 3))
        Nn = (Nn[i] / (np.linalg.norm(Nn[i], axis=1, keepdims=True) + 1e-15)).reshape(D.shape)
        n = N // kop
        self.dazu(stoff, *(X[~wand][:, :n].reshape(-1, 3, X.shape[-1]) for X in (D, Nn, D[..., [2, 1]])), kopien=kop)
        um = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P[1, 0], axis=0), axis=1))]
        for f in range(n):  # Lochwände abgewickelt
            U = np.zeros((2, 1, len(um), 2))
            U[..., 0], U[1, ..., 1] = um, dick
            self.dazu(stoff, *(X.reshape(-1, 3, X.shape[-1]).copy() for X in (D[wand][:, f], Nn[wand][:, f], d(U))), kopien=kop)

    def mutter(self, stoff, a, r, w, gross, hoch, kopien, spitz=True):
        """Radmutter: Sechskant, oben kegelig"""
        ring = lambda q, h, ecken=0.: np.stack([np.full(7, a + h), q * np.cos(np.arange(7) * TAU / 6 + ecken), q * np.sin(np.arange(7) * TAU / 6 + ecken)], -1)
        L = [ring(gross * 1.25, -.004), ring(gross, .004), ring(gross, hoch * .75), ring(gross * .6, hoch)] if spitz else [ring(gross, -.003), ring(gross * .9, hoch)]
        c, s = np.cos(w), np.sin(w)
        welt = lambda q: np.stack([-q[..., 0], (r + q[..., 1]) * c - q[..., 2] * s, (r + q[..., 1]) * s + q[..., 2] * c], -1)
        L = np.array(L)
        P, m = welt(L), welt(np.array([a - .01, 0, 0]))
        d = lambda X: np.concatenate([np.stack([X[:-1, :-1], X[1:, :-1], X[1:, 1:]], 2), np.stack([X[:-1, :-1], X[1:, 1:], X[:-1, 1:]], 2)]).reshape(-1, 3, X.shape[-1])
        h = np.r_[0, np.cumsum(np.linalg.norm(np.diff(L[:, 0], axis=0), axis=1))]
        U = np.stack(np.broadcast_arrays(np.arange(7) * gross, h[:, None]), -1)
        deck = np.array([[0, i, i + 1] for i in range(1, 5)])
        p, u = np.concatenate([d(P), P[-1][deck]]), np.concatenate([d(U), L[-1][deck][..., 1:] + [gross * 1.2, h[-1] + gross * 1.3]])
        f = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        f *= np.sign((f * (p.mean(1) - m)).sum(1, keepdims=True))
        self.dazu(stoff, p, np.repeat((f / (np.linalg.norm(f, axis=1, keepdims=True) + 1e-15))[:, None], 3, 1), u, kopien=kopien)

    def reifen(self):
        m = self.m
        g, f = m['grund'], m['flanke']
        ganz = [(-a, r) for a, r in g[:0:-1]] + list(g)
        n, e = len(g) - 1, m['teilungen'] // m['sektor']
        self.dreh('reifen', ganz, m['teilungen'], kopien=e, von=n - f, bis=n + f)
        lang = np.r_[0, np.cumsum(np.hypot(*np.diff(np.array(g[f:]), axis=0).T))]
        for innen in (False, True):  # beide Flanken teilen sich eine Karte, innen gespiegelt, damit die Schrift lesbar bleibt
            self.dreh('reifen' if not innen else 'reifen_kopie', ganz, m['teilungen'], kopien=2, von=n + f if not innen else 0, bis=None if not innen else n - f, fest=self.art)
            s = self.stuecke[-1]
            r, w = np.hypot(s['P'][..., 1], s['P'][..., 2]), np.arctan2(s['P'][..., 2], s['P'][..., 1])
            w = np.where(w < -1e-6, w + TAU, w) / np.pi
            z0, z1 = FLANKE[self.art]
            v = np.interp(r, np.array(g[f:])[::-1, 1], 1 - lang[::-1] / lang[-1])  # 1 = Schulter
            s['U'] = np.stack([1 - w if innen else w, 1 - (z1 + (z0 - z1) * v) / B], -1)


def muscle():
    b = Rad('muscle')
    b.reifen()
    t, zufall = TAU / 50, (0, .0012, -.0008, .0016, -.0012)
    for i in range(5):
        h = .0172 + zufall[i]
        b.block(-.019, .019, (i + .5) * t, h, lambda a: np.abs(a) * 3.0)
        for s in (-1, 1):
            k = (lambda a, s=s: np.abs(a) * 2.2)
            lo, hi = sorted((s * .028, s * .067))
            b.block(lo, hi, (i + .5 + .25 * s) * t, h - .0012, k)
            lo, hi = sorted((s * .0765, s * .1405))
            b.block(lo, hi, (i + .5 - .2 * s) * t, h + .0006, lambda a: (np.abs(a) - .08) * .8)
    b.dreh('lippe', [(.110, .2130), (.1185, .2165), (.1250, .2135), (.1255, .2085), (.1195, .2035), (.1120, .2000), (.1075, .1945), (.0480, .1870), (.0380, .1795)], 50, innen=True)
    b.dreh('felge', [(.0380, .1795), (-.0600, .1795), (-.0950, .1880), (-.1120, .2050), (-.1190, .2150)], 50, innen=True)
    vorn = lambda r: .034 + .030 * weich(.172, .070, r)
    halb = lambda r: np.pi / 5 - np.arcsin(np.minimum((.0215 + .010 * weich(.11, .168, r) + .006 * weich(.11, .08, r)) / r, .55))
    b.scheibe('felge', (.1265, .0395, halb), .028, .1805, vorn, lambda r: .010 * weich(.060, .095, r) * weich(.182, .150, r), 6, .030, .0045, 4.5)
    b.dreh('trommel', [(-.040, .1660), (.0020, .1660), (.0060, .1600), (.0060, .0900), (.0120, .0800), (.0120, .0004)], 30, flach=True)
    b.dreh('kappe', [(.056, .0430), (.0700, .0425), (.0725, .0385), (.0860, .0350), (.0945, .0260), (.0975, .0120), (.0980, .0004)], 25, flach=True)
    b.mutter('mutter', .0655, .0605, TAU / 10, .0098, .021, 5)
    b.mutter('kappe', .0480, .1835, 1.1, .0045, .030, 1)   # Ventil
    return b


def pickup():
    b = Rad('pickup')
    b.reifen()
    t = TAU / 24
    for i in range(2):
        h = .0400 + .003 * i
        for s in (-1, 1):
            k = (lambda a, s=s: s * np.sin(a * s * 30) * .020)
            lo, hi = sorted((s * .0075, s * (.056 + .006 * i)))
            b.block(lo, hi, (i + .5 + .23 * s) * t, h, lambda a, s=s: np.abs(a) * 1.1)
            lo, hi = sorted((s * (.074 - .004 * i), s * (.1515 - .0085 * i)))
            b.block(lo, hi, (i + .5 - .25 * s) * t, h - .003, lambda a: (np.abs(a) - .075) * -.35)
    b.dreh('felge', [(.1170, .2170), (.1270, .2200), (.1285, .2130), (.1180, .2030), (.0500, .1935), (-.0950, .1900), (-.1230, .2160)], 48, innen=True)
    vorn = lambda r: .030 + .22 * (.186 - r)  # Kegel: gewölbt hielte veredeln.py die Flächenkanten für Kanten
    b.scheibe('felge', (.1420, .0210, lambda r: np.sqrt(np.maximum(0 * r + .0225 ** 2, 0)) / r), .035, .1965, vorn, lambda r: 0 * r, 3, .012, .0040, 2.)
    b.dreh('kappe', [(.040, .0520), (.0820, .0480), (.0980, .0360), (.1030, .0004)], 16, flach=True)
    b.mutter('mutter', .0545, .0715, TAU / 16, .0115, .018, 8, spitz=False)
    return b


_fertig = {}


def bogen():
    """Beide Räder bauen und die Karten packen → {Name: Rad}, U danach 0..1 (v von unten)"""
    if _fertig:
        return _fertig
    raeder = dict(muscle=muscle(), pickup=pickup())
    K = [s for b in raeder.values() for s in b.stuecke if not s['fest']]
    for s in K:
        s['U'] = s['U'] - s['U'].reshape(-1, 2).min(0)
        if np.ptp(s['U'][..., 1]) > np.ptp(s['U'][..., 0]):
            s['U'] = s['U'][..., ::-1].copy()
    G = np.array([s['U'].reshape(-1, 2).max(0) for s in K])
    folge = np.argsort(-G[:, 1], kind='stable')

    def packe(k):
        """Fächer von oben nach unten, kleine Karten füllen die Reste"""
        faecher, unten, ort = [], AB_ZEILE, {}
        for i in folge:
            w, h = np.ceil(G[i] * k) + RAND
            for f in faecher:
                if f[2] >= h and f[0] + w <= B:
                    break
            else:
                f = [0, unten, h]
                faecher.append(f)
                unten += h
            ort[i] = (f[0] + RAND / 2, f[1] + RAND / 2)
            f[0] += w
        return ort, unten <= B and max(f[0] for f in faecher) <= B
    lo, hi = 200., 4000.
    for _ in range(24):
        k = (lo + hi) / 2
        lo, hi = (k, hi) if packe(k)[1] else (lo, k)
    ort, _ = packe(lo)
    for i, s in enumerate(K):
        x, y = ort[i]
        s['U'] = np.stack([(x + s['U'][..., 0] * lo) / B, 1 - (y + s['U'][..., 1] * lo) / B], -1)
    _fertig.update(raeder)
    _fertig['punkt'] = 1000 / lo
    return _fertig


def _dreh(X, w):
    c, s = np.cos(w), np.sin(w)
    return np.stack([X[..., 0], X[..., 1] * c - X[..., 2] * s, X[..., 1] * s + X[..., 2] * c], -1)


def rad_teil(art, name='rad', ort=(0, 0, 0)):
    """Fertiges Rad als Knoten für gemeinsam.modell(), alles aus dem Stoff „raeder“"""
    P, N, U = [], [], []
    for s in bogen()[art].stuecke:
        for i in range(s['kopien']):
            w = i * TAU / s['kopien']
            P.append(_dreh(s['P'], w)), N.append(_dreh(s['N'], w)), U.append(s['U'])
    P, N, U = (np.concatenate(x).reshape(-1, x[0].shape[-1]) for x in (P, N, U))
    _, erst, nr = np.unique(np.round(np.c_[P * 50000, N * 250, U * 20000]).astype(np.int64), axis=0, return_index=True, return_inverse=True)
    I = nr.reshape(-1, 3)
    return teil(name, [dict(mat='raeder', P=P[erst] + np.array(ort, float), N=N[erst], U=np.c_[U[erst][:, 0], 1 - U[erst][:, 1]], I=I)], ort)


def ohne_trommeln(n):
    """Muscle: Die festen Radtrommeln des Quellmodells (x bis 0,87) ragten durch das neue Tiefbett"""
    weg = np.zeros(len(n['I']), bool)
    for x in (-.74, .74):
        for z in (-1.42, 1.42):
            weg |= kasten(n, (x - .15, .17, z - .22), (x + .15, .59, z + .22))
    return wahl(n, ~weg)


# ---------- Bilder ----------
def hoehe(art, stoff, a, r, w):
    """Feines Relief in Metern: Ringe, Schrift und Rippen der Flanke, Lamellen in den Blöcken, Dellen im Blech. → (Höhe, Schriftmaske)"""
    R, weiss = MASS[art]['profil'][0][1], np.zeros(r.shape)
    if stoff != 'reifen':
        p = raum(a, r, w)
        return .00016 * rausch(p, .03, 3, 2) + (.00003 * rausch(np.stack([a, r, 0 * r], -1), .0016, 5, 2) if stoff == 'lippe' else 0), weiss
    flanke = (r < MASS[art]['grund'][MASS[art]['flanke']][1]) & (a > .1)
    ringe = ((.222, .0016, .0012), (.2275, .0012, .0008), (.2455, .0009, .0006), (.2985, .0009, .0006), (.3015, .0009, .0006)) if art == 'muscle' else ((.226, .002, .0016), (.2330, .0014, .0010), (.2500, .001, .0008), (.3180, .0012, .0010), (.3225, .0012, .0010))
    h = sum(t * np.exp(-((r - q) / b) ** 2) for q, b, t in ringe)
    rm = .2715 if art == 'muscle' else .2835
    rippen = (.3025, .3175) if art == 'muscle' else (.3245, .3560)
    h = h + .0007 * weich(rippen[0], rippen[0] + .0015, r) * (.5 + .5 * np.sign(np.sin(w * (180 if art == 'muscle' else 120))))
    for text, mitte, hoch, tief, hell in ((('STAUBTEUFEL', .5, .0290, .0013, 1), ('GT RADIAL  285/55 R16', 1.5, .0130, .0008, 0)) if art == 'muscle' else (('BÜFFEL', .5, .0400, .0016, 0), ('GELÄNDE  33×12.50 R16', 1.5, .0150, .0010, 0))):
        x = schrift(text)
        mass = hoch * x.shape[1] / x.shape[0] * (1 if hoch < .02 else 1.15)
        s = stempel(x, (w % np.pi - mitte * np.pi / 2) * rm, r, 0, rm, mass, hoch)
        h = h + tief * s
        weiss = np.maximum(weiss, s * hell)
    h, weiss = h * flanke, weiss * flanke
    kante = np.interp(np.abs(a), *np.array(MASS[art]['profil']).T)
    deck = (r > kante - .0012) & (np.abs(a) < (.125 if art == 'muscle' else .135))
    n = MASS[art]['teilungen']
    zick = np.abs((a * 90) % 1 - .5) * .10
    lamelle = np.abs((w * n / TAU * (3 if art == 'muscle' else 4) + zick * 3 + np.abs(a) * 20) % 1 - .5) * TAU * R / n / (3 if art == 'muscle' else 4)
    return h - .0011 * weich(.0011, .0003, lamelle) * deck, weiss


STOFFE = dict(
    muscle=dict(reifen=dict(farbe='#1b1a19', art='gummi', glaette=.24), lippe=dict(farbe='#a3a09a', art='metall', glaette=.62), felge=dict(farbe='#3b3d3f', art='lack', glaette=.50),
                trommel=dict(farbe='#4a3a30', art='metall', glaette=.25, metall=.4), kappe=dict(farbe='#96928a', art='metall', glaette=.60), mutter=dict(farbe='#8b867d', art='metall', glaette=.55)),
    pickup=dict(reifen=dict(farbe='#1c1a18', art='gummi', glaette=.18), felge=dict(farbe='#a89f8b', art='lack', glaette=.42), kappe=dict(farbe='#7f7a70', art='metall', glaette=.45), mutter=dict(farbe='#5f564c', art='metall', glaette=.35)))
REGLER = dict(muscle=dict(kanten=.62, kratzer=.45, rost=.46, staub=.44, laeufer=0, fugen=.7, abwechslung=.6), pickup=dict(kanten=.72, kratzer=.5, rost=.62, staub=.42, laeufer=0, fugen=.75, abwechslung=.7))


def male(art, g):
    """Ein Rad: Relief selbst, Abnutzung von veredeln. Das Rad liegt dabei flach (außen = oben), so kennt der Schmutz keine Drehrichtung"""
    import io

    import veredeln
    from formen import Netz
    from PIL import Image
    netz, liege = Netz('rad'), lambda X: np.stack([X[..., 1], -X[..., 0], X[..., 2]], -1)
    for s in bogen()[art].stuecke:
        for i in range(s['kopien']):
            w = i * TAU / s['kopien']
            netz.teile.setdefault(s['stoff'] if i == 0 else 'kopie', []).append((liege(_dreh(s['P'], w)).reshape(-1, 3), liege(_dreh(s['N'], w)).reshape(-1, 3), s['U'].reshape(-1, 2), np.arange(s['P'].size // 3).reshape(-1, 3)))
    werte = STOFFE[art]
    P, N, U, _, S, namen = veredeln.dreiecke([netz])
    mein = np.flatnonzero(np.isin(S, [namen.index(m) for m in werte]))
    tri, ba = veredeln.raster(U[mein], g)
    da = tri >= 0
    t = mein[tri[da]]
    k = np.c_[1 - ba[da].sum(1), ba[da]]
    p = np.einsum('ij,ijk->ik', k, P[t])
    a, r, w = p[:, 1], np.hypot(p[:, 0], p[:, 2]), np.arctan2(p[:, 2], p[:, 0])
    H, weiss = np.zeros(len(t)), np.zeros(len(t))
    for m in werte:
        q = S[t] == namen.index(m)
        H[q], weiss[q] = hoehe(art, m, a[q], r[q], w[q])
    from scipy.ndimage import distance_transform_edt
    nah = tuple(distance_transform_edt(~da, return_distances=False, return_indices=True))
    weit = distance_transform_edt(~da)
    bild = lambda x: (lambda M: (M.__setitem__(da, x), M[nah])[1])(np.zeros((g, g) + np.shape(x)[1:]))
    M = bild(H)
    _, _, lu, lv = veredeln.rahmen(P, N, U)
    dx, dy = (np.roll(M, -1, 1) - np.roll(M, 1, 1)) / 2, (np.roll(M, 1, 0) - np.roll(M, -1, 0)) / 2
    n = np.c_[-dx[da] / (lu[t] / g), -dy[da] / (lv[t] / g), np.ones(len(t))]
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    f = io.BytesIO()
    Image.fromarray((bild(n * .5 + .5) * 255).round().astype(np.uint8)).save(f, 'PNG', compress_level=1)
    b = veredeln.bilder([netz], REGLER[art], g, 7, werte, wahl={m: dict(normal=f.getvalue()) for m in werte}, gruppe=list(werte), staubfarbe='#8a7459', rostfarbe='#55301c')
    farbe, maske = (b[x].astype(np.float32)[da] / 255 for x in ('farbe', 'maske'))
    me, ao, gl = maske[:, 0], maske[:, 1], maske[:, 3]
    # Gummi: abgewetzte helle Schrift, Staub in Rillen und Lamellen, Lauffläche grau gefahren
    gummi = S[t] == namen.index('reifen')
    grob, fein = rausch(p, .06, 11, 3), rausch(p, .009, 12, 2)
    farbe = misch(farbe, np.array([.62, .57, .48]), weiss * weich(.34, .56, grob * .6 + fein * .4) * .72)
    kante = np.interp(np.abs(a), *np.array(MASS[art]['profil']).T)
    lauf = gummi & (r > MASS[art]['grund'][MASS[art]['flanke']][1])
    oben = lauf * weich(.0035, .0006, kante - r)
    farbe = misch(farbe, np.array([.150, .141, .130]) * (.75 + .5 * grob)[:, None], oben * .85)
    staub = lauf * weich(.002, .0075, kante - r) * (.42 + .5 * grob) + gummi * (~lauf) * (.10 + .30 * weich(.45, .75, grob) + .28 * np.clip(-np.minimum(H, 0) * 900, 0, 1))
    staub = np.clip(staub * (1.1 if art == 'pickup' else .9), 0, .85)
    farbe = misch(farbe, np.array([.40, .32, .235]) * (.72 + .5 * fein)[:, None], staub)
    gl = gl * (1 - .6 * staub)
    return bild(farbe), bild(b['normal'].astype(np.float32)[da] / 255), bild(np.c_[ao, 1 - gl, me]), weit


def male_alles(g):
    from PIL import Image
    teile = [male(art, g) for art in ('muscle', 'pickup')]
    erst = (teile[0][3] <= teile[1][3])[..., None]   # jeder leere Punkt gehört zum näheren Rad
    farbe, normal, arm = (np.where(erst, x, y) for x, y in list(zip(*teile))[:3])
    ab('raeder', farbe, Image.fromarray((np.clip(normal, 0, 1) * 255).round().astype(np.uint8)), *(arm[..., i] for i in range(3)))


if __name__ == '__main__':
    import argparse
    import time
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument('--kante', type=int, default=2048)
    a.add_argument('--form', action='store_true', help='nur Dreiecke und Bogen melden')
    a = a.parse_args()
    t = time.time()
    for n in ('muscle', 'pickup'):
        x = rad_teil(n)['netze'][0]
        print(n, len(x['I']), 'Dreiecke,', len(x['P']), 'Ecken, von', x['P'].min(0).round(3), 'bis', x['P'].max(0).round(3))
    print(f"Bogen: {bogen()['punkt']:.2f} mm je Punkt bei {B}")
    if not a.form:
        male_alles(a.kante)
    print(f'raeder fertig, {time.time() - t:.0f} s')
