#!/usr/bin/env python3
"""Rad (Schotterreifen, Felge, Bremsscheibe) und stehende Teile (Sattel, Federbein, Lenker, Antriebswelle) des Rallye-Autos.
Ursprung = Radmitte, x = Außenseite. `python3 rad.py bilder` malt reifen.png, reifen_normal.png, reifen_maske.png.
Reifenbogen: Flanke als Scheibe von außen gesehen, in der leeren Mitte Kacheln für die Stollen, in der Ecke links unten der Rillengrund.
Die anderen drei Ecken tragen Farbe, Staub und Steinschläge der Felge: rechts oben das Bett, rechts unten die Speichen, links oben die Nabe."""
import sys
from pathlib import Path

import numpy as np

sys.path[:0] = [str(Path(__file__).resolve().parent), str(Path(__file__).resolve().parents[3] / 'Basis/Modellbau~')]
from formen import Netz, V, dreh, einheit, glaette, lage  # noqa: E402

G = 2048
S = 0.485 / 0.305  # Flanke: Bildbreiten je Meter
K = 4400 / G  # Stollen: Bildbreiten je Meter
ECKE = (0.012, 0.118)  # Rillengrund, Quadrat links unten
N_ROLL = 32

# Felge in den Ecken des Reifenbogens. Der Stoff 'felge' nimmt dieselben Bilder wie 'reifen', aber ohne Farbton und mit Klarlack (RallyeAuto.cs)
FELGE = 'felge'
FE, FW = .853, .142  # Ecke: Anfang und Breite (Bildkoordinaten, v nach oben)
NABE, KN = (.076, .924), .071 / .070  # Mitte der Nabe, Bildbreiten je Meter
# Horn, Stufe und Tiefbett von außen nach innen: (x, Radius)
LIPPE = [(.0860, .1950), (.0955, .2040), (.0995, .2068), (.1028, .2055), (.1037, .2020), (.1030, .1985), (.1000, .1968), (.0950, .1958), (.0930, .1930), (.0915, .1885), (.0880, .1868), (.0760, .1850), (.0735, .1815), (.0600, .1785)]
LT = 1 - .70 * np.r_[0, np.cumsum(np.linalg.norm(np.diff(LIPPE, axis=0), axis=1))] / np.linalg.norm(np.diff(LIPPE, axis=0), axis=1).sum()
TROMMEL = [(.0620, .1800), (.0420, .1690), (-.0100, .1690), (-.0300, .1770), (-.0850, .1800), (-.0950, .1920), (-.1000, .2060)]

# Querschnitt der Karkasse von außen (+x) bis zur Lauffläche, gespiegelt für innen: (x, Radius)
HALB = [(0.082, 0.192), (0.0915, 0.2035), (0.0985, 0.218), (0.1030, 0.236), (0.1040, 0.254), (0.1020, 0.273), (0.0965, 0.290), (0.0860, 0.3025), (0.0680, 0.3095), (0.036, 0.3130), (0.0, 0.3140)]


def quer():
    """Lauffläche als glatte Kurve: Bogenlänge t ab Mitte (+ = außen) → Punkt, Normale"""
    P = np.array(HALB[::-1])
    for _ in range(3):  # Ecken abschneiden
        Q = np.empty((2 * len(P) - 2, 2))
        Q[0::2], Q[1::2] = .75 * P[:-1] + .25 * P[1:], .25 * P[:-1] + .75 * P[1:]
        P = np.vstack([P[:1], Q[1:-1], P[-1:]])
    t = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    return t, P


_T, _P = quer()


def auf(t):
    a, s = np.abs(t), np.where(np.asarray(t) < 0, -1., 1.)
    p = np.array([np.interp(a, _T, _P[:, k]) for k in (0, 1)]).T
    q = np.array([np.interp(a + .002, _T, _P[:, k]) - np.interp(np.maximum(a - .002, 0), _T, _P[:, k]) for k in (0, 1)]).T
    q /= np.linalg.norm(q, axis=1, keepdims=True)
    return np.c_[p[:, 0] * s, p[:, 1]], np.c_[-q[:, 1] * s, q[:, 0]]


def flaechen(n, mat, P, I, U, kante=38):
    """Wie Netz.tri, aber mit eigenen Bildkoordinaten"""
    P, I = np.asarray(P, float), np.asarray(I, int)
    F = np.linalg.norm(np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]), axis=1) > 1e-12
    I = I[F]
    _, N, J = glaette(P, I, kante)
    j, i = J.reshape(-1), I.reshape(-1)
    _, erst, neu = np.unique(np.c_[i, j], axis=0, return_index=True, return_inverse=True)
    n.teile.setdefault(mat, []).append((P[i[erst]], N[j[erst]], np.asarray(U, float)[i[erst]], neu.reshape(-1, 3)))


def reifen(r):
    # Karkasse: Flanken mit Schrift (Scheibe), Rillengrund (Ecke)
    n = 64
    w = np.arange(n + 1) * 2 * np.pi / n
    c, s = np.cos(w), np.sin(w)
    for seite in (1, -1):
        for k, H in (('flanke', HALB[:8] if seite > 0 else [HALB[0], HALB[4], HALB[7]]), ('grund', [HALB[7], HALB[8], HALB[10]])):  # innen gröber
            P, U = [], []
            for m, (x, h) in enumerate(H):
                P.append(np.c_[np.full(n + 1, x * seite), h * c, h * s])
                if k == 'flanke':
                    U.append(np.c_[.5 - seite * h * s * S, .5 + h * c * S])
                else:
                    a = np.where(np.arange(n + 1) % 2, *ECKE[::-1])
                    U.append(np.c_[a, np.full(n + 1, ECKE[0] + (ECKE[1] - ECKE[0]) * m / (len(H) - 1))])
            I = []
            for j in range(len(H) - 1):
                for i in range(n):
                    a, b, e, f = j * (n + 1) + i, j * (n + 1) + i + 1, (j + 1) * (n + 1) + i, (j + 1) * (n + 1) + i + 1
                    I += [(a, b, e), (b, f, e)]
            I = np.array(I)
            flaechen(r, 'reifen', np.vstack(P), I[:, ::-1] if seite > 0 else I, np.vstack(U), 60)
    # Stollen: zwei Mittelreihen (Pfeil), zwei Schulterreihen, die um die Schulter greifen
    z = np.random.default_rng(17)
    teil = 2 * np.pi / N_ROLL
    for seite in (1, -1):
        for i in range(N_ROLL):
            w0 = (i + (0 if seite > 0 else .5)) * teil
            j = z.normal(0, .0005, 4)
            stolle(r, seite, (.0035, .0385), w0, .0395, .016, .0108, i % 3 + 3, 0, j)
            gross = i % 2
            stolle(r, seite, (.0475, .066, .084, .099, .1120 if gross else .1040) if seite > 0 else (.0475, .084, .1120 if gross else .1040), w0 + teil * .62, .0405 if gross else .036, -.007, .0108, i % 3, 1, j)


def stolle(r, seite, ts, w0, lang, schraeg, hoch, kachel, schulter, jit):
    """Stollen zwischen den Bogenlängen ts, lang (m) in Laufrichtung, schraeg = Versatz über die Breite"""
    f, d = .0027, .0024  # Fase (mit weichen Normalen: rundgefahrene Kante), Anzug der Flanken
    t0, t1 = ts[0], ts[-1]
    tm = np.r_[t0 - d, t0, t0 + f, ts[1:-1], t1 - f, t1, t1 + d]
    lv = np.r_[0, 1, 2, np.full(len(ts) - 2, 2), 2, 1, 0]
    h = lang / 2
    qs = np.r_[-h - d, -h, -h + f, h - f, h, h + d]
    lq = np.array([0, 1, 2, 2, 1, 0])
    p, n = auf(tm)
    P, U, L = [], [], []
    sp, ze = kachel // 3, kachel % 3
    u0, v0 = .2865 + (.2135 * (1 - sp)) + .10675, .2865 + .1423 * (ze + .5)
    mitte = (t0 + t1) / 2
    for a in range(len(tm)):
        g = (tm[a] - t0) / (t1 - t0)
        for b in range(6):
            l = min(lv[a], lq[b])
            # Schulter läuft nach außen flacher und schmaler aus
            H = hoch if not schulter else hoch * np.interp(tm[a], [.088, t1], [1, .42])
            eng = 1 if not schulter else np.interp(tm[a], [.085, t1], [1, .80])
            e = (-.0015, H - f, H)[l] + (jit[b % 4] if l == 2 else 0)
            bog = qs[b] * eng + schraeg * (g - .5)
            x, y = p[a] + n[a] * e
            w = w0 + bog / .325
            P.append((x * seite, y * np.cos(w), y * np.sin(w)))
            ab = (2 - l) * .0040
            uu = np.clip(tm[a] - mitte + np.sign(tm[a] - mitte) * ab * (lv[a] < 2), -.0475, .0475)
            U.append((u0 + uu * K, v0 + np.clip(qs[b] * eng + np.sign(qs[b]) * ab * (lq[b] < 2), -.0320, .0320) * K))
            L.append(l)
    I = []
    for a in range(len(tm) - 1):
        for b in range(5):
            i = a * 6 + b
            for t in ((i, i + 6, i + 1), (i + 1, i + 6, i + 7)):
                if max(L[q] for q in t) > 0:
                    I.append(t)
    P, I = np.array(P), np.array(I)
    # außen hat (t, w) die andere Händigkeit als innen
    flaechen(r, 'reifen', P, I[:, ::-1] if seite > 0 else I, U, 58)


# ---------- Felge ----------
def dreh_bild(r, mat, prof, n, uv, kante=32):
    """Drehteil um x mit eigenen Bildkoordinaten: uv(Nummer im Profil, Winkel) → u, v. Alle Winkel laufen von y nach z"""
    w = np.arange(n + 1) * 2 * np.pi / n
    P = np.vstack([np.c_[np.full(n + 1, x), h * np.cos(w), h * np.sin(w)] for x, h in prof])
    U = np.vstack([np.c_[uv(j, w)] for j in range(len(prof))])
    a = (np.arange(len(prof) - 1)[:, None] * (n + 1) + np.arange(n)).reshape(-1)
    flaechen(r, mat, P, np.vstack([np.c_[a, a + 1, a + n + 1], np.c_[a + 1, a + n + 2, a + n + 1]]), U, kante)


def felge(r):
    x = (1, 0, 0)

    # Horn und Bett: zehn Abschnitte von Speiche zu Speiche aus zwei Streifen, teils gespiegelt. An den Speichen sind alle Streifen gleich
    for prof, T, n in ((LIPPE, LT, 6), (TROMMEL, (.30, .22, .13, .09, .04, .01, 0), 3)):
        P, U, I, o = [], [], [], 0
        for i, (streifen, um) in enumerate(((0, 0), (1, 0), (0, 1), (1, 1), (1, 0), (0, 0), (1, 1), (0, 1), (1, 0), (0, 1))):
            w, t = (i + np.arange(n + 1) / n) * np.pi / 5, np.arange(n + 1) / n
            for (x0, q), v in zip(prof, T):
                P.append(np.c_[np.full(n + 1, x0), q * np.cos(w), q * np.sin(w)])
                U.append(np.c_[FE + FW * (1 - t if um else t), np.full(n + 1, FE + .074 * streifen + .068 * v)])
            a = (o + np.arange(len(prof) - 1)[:, None] * (n + 1) + np.arange(n)).reshape(-1)
            I += [np.c_[a, a + 1, a + n + 1], np.c_[a + 1, a + n + 2, a + n + 1]]
            o += len(prof) * (n + 1)
        flaechen(r, FELGE, np.vstack(P), np.vstack(I), np.vstack(U), 22)
    # Zehn Speichen, tief nach innen gezogen: Fase, Grat, runde Hohlkehle; an Nabe und Bett laufen sie breit aus
    h = np.array([.050, .0615, .071, .082, .102, .123, .143, .157, .168, .177, .1875])
    g = np.clip((h - .060) / .1185, 0, 1.05)
    vorn = .0235 + .0535 * g ** 1.55
    halb = np.array([.0158, .0172, .0158, .0134, .0115, .0109, .0115, .0130, .0160, .0215, .0310])
    tief = np.interp(h, [.05, .09, .14, .18], [.026, .021, .019, .019])
    kehle = np.interp(h, [.066, .084, .150, .172], [0, .0085, .0080, 0])
    for i in range(10):
        c, s, P, U = np.cos(i * np.pi / 5), np.sin(i * np.pi / 5), [], []
        u0, um = FE + .0475 * (i * 7 % 3) + .02225, -1 if i % 4 > 1 else 1
        for y, v, b, d, k in zip(h, vorn, halb, tief, kehle):
            e, q = .0030, b * .58
            z = np.array([-.62 * b, -b, e - b, -q, -q * .66, 0, q * .66, q, b - e, b, .62 * b])
            t = np.array([v - d, v - e, v, v, v - k * .78, v - k, v - k * .78, v, v, v - e, v - d])
            P.append(np.c_[t, y * c - z * s, y * s + z * c][::-1])
            U.append(np.c_[u0 + um * .02225 * np.array([-1, -.64, -.50, -.38, -.25, 0, .25, .38, .50, .64, 1]), np.full(11, .005 + FW * (y - .05) / .1375)][::-1])
        a = (np.arange(len(h) - 1)[:, None] * 11 + np.arange(10)).reshape(-1)
        flaechen(r, FELGE, np.vstack(P), np.vstack([np.c_[a, a + 1, a + 11], np.c_[a + 1, a + 12, a + 11]]), np.vstack(U), 32)
    # Gegossene Nabe mit Mulde, Kappe, Muttern
    nabe = [(-.0100, .0665), (.0165, .0690), (.0228, .0678), (.0262, .0635), (.0262, .0345), (.0225, .0330), (.0150, .0315), (.0150, .0280)]
    dreh_bild(r, FELGE, nabe, 36, lambda j, w: (NABE[0] - nabe[j][1] * np.sin(w) * KN, NABE[1] + nabe[j][1] * np.cos(w) * KN), 30)
    r.drehteil('chromdunkel', [(.0140, .0300), (.0300, .0290), (.0325, .0265), (.0325, .0215), (.0290, .0205), (.0290, .0140)], (0, 0, 0), x, 20, 30)
    r.drehteil('chromdunkel', [(.0280, .0150), (.0440, .0150), (.0465, .0128), (.0465, .0070), (.0400, .0062), (.0400, .0)], (0, 0, 0), x, 6, 20)
    for i in range(5):
        w = np.radians(i * 72 + 18)
        o = (0, np.cos(w) * .0488, np.sin(w) * .0488)
        r.drehteil('bremse', [(.0255, .0136), (.0278, .0133), (.0282, .0090)], o, x, 12, 30)
        r.drehteil('chromdunkel', [(.0280, .0094), (.0395, .0094), (.0415, .0078), (.0415, .0052)], o, x, 6, 20)
        r.drehteil('bremse', [(.0410, .0052), (.0455, .0048), (.0460, .0)], o, x, 8, 30)
    # Ventil zwischen zwei Speichen, Klebegewichte im Bett
    with r.mit(lage(R=dreh(18))):
        r.rohr('chromdunkel', [(.0740, .1845, 0), (.0775, .1760, 0), (.0850, .1705, 0)], [.0058, .0042, .0034], 6)
        r.rohr('bremse', [(.0840, .1711, 0), (.0915, .1660, 0)], .0046, 6)
    for w in (126, 131.5, 137, 270, 275.5):
        with r.mit(lage(R=dreh(w))):
            r.kasten('bremse', (.030, .1672, 0), (.014, .0045, .0135), 0)


def scheibe(r):
    """Innenbelüftet und gelocht: zwei Ringe mit Stegen, Topf"""
    import trimesh
    from shapely.geometry import Polygon
    def kreis(y, z, h, n, w0=0):
        w = np.arange(n) * 2 * np.pi / n + w0
        return np.c_[y + h * np.cos(w), z + h * np.sin(w)]
    a, b, n = .0860, .1500, 48
    loch, nut = [], []
    for i in range(12):
        for k, h in enumerate((.0975, .1100, .1220, .1365)):
            if k == 3 and i % 2 or k == 0 and not i % 2:
                continue
            w = np.radians(i * 30 + k * 9.5)
            loch.append(kreis(h * np.cos(w), h * np.sin(w), .0034, 6))
    for i in range(0, 12, 2):  # geschwungene Nuten zwischen den Lochreihen
        h = np.array([.0945, .1180, .1415])
        w = np.radians(i * 30 + 15 + (h - .0975) / .039 * 28.5)
        nut.append(np.r_[np.c_[h * np.cos(w - .0010 / h), h * np.sin(w - .0010 / h)], np.c_[h * np.cos(w + .0010 / h), h * np.sin(w + .0010 / h)][::-1]])
    v, t = trimesh.creation.triangulate_polygon(Polygon(kreis(0, 0, .1460, n), [kreis(0, 0, a, n // 2)] + loch + nut), engine='earcut')
    P = np.c_[np.full(len(v), -.0160), v]
    u = np.cross(P[t[:, 1]] - P[t[:, 0]], P[t[:, 2]] - P[t[:, 0]])[:, 0] < 0
    t[u] = t[u][:, ::-1]
    r.tri('bremse', P, t, kante=20)
    grund = lambda q: ECKE[0] + .012 + .08 * ((q[:, :1] + .15) / .3 * [[1, 0]] + (q[:, 1:] + .15) / .3 * [[0, 1]])
    for l, x0 in [(l, -.0200) for l in loch] + [(l, -.0172) for l in nut]:  # dunkler, staubiger Grund dahinter
        k = len(l)
        I = [(0, i, i + 1) for i in range(1, k - 1)] if k == 6 and x0 < -.019 else [(0, 1, 4), (0, 4, 5), (1, 2, 3), (1, 3, 4)]
        l = l * 1.0 if x0 > -.019 else l.mean(0) + (l - l.mean(0)) * 1.35
        flaechen(r, 'reifen', np.c_[np.full(k, x0), l], I, grund(l), 20)
    x = (1, 0, 0)
    # Rostiger Rand, den die Beläge nicht erreichen
    dreh_bild(r, 'reifen', [(-.0235, b), (-.0172, b), (-.0160, .1488), (-.0160, .1460)], n, lambda j, w: (np.where(np.arange(len(w)) % 2, .03, .10), np.full(len(w), .02 + .028 * j)), 30)
    r.drehteil('bremse', [(-.0440, a), (-.0440, b), (-.0365, b), (-.0365, a)], (0, 0, 0), x, n // 2, 30)
    for i in range(26):
        w = i * 2 * np.pi / 26
        q = [(-.0235, .147), (-.0365, .147), (-.0365, .120), (-.0235, .120)]
        P = [(l, h * np.cos(w + (.147 - h) * 4), h * np.sin(w + (.147 - h) * 4)) for l, h in q]
        r.tri('bremse', P, [(0, 1, 2), (0, 2, 3)], kante=20)
    r.drehteil('chromdunkel', [(-.0300, .0885), (-.0150, .0885), (-.0130, .0860), (-.0130, .0700), (-.0120, .0600)], (0, 0, 0), x, 24, 30)


# ---------- stehende Teile ----------
def sattel(s):
    def bogen(mat, prof, w0, w1, n=6, spitz=.93):
        """Querschnitt (x, Radius) am Kreis entlang, Enden etwas kleiner"""
        P, R = np.array(prof, float), []
        m = P.mean(0)
        for i, w in enumerate(np.radians(np.r_[w0, np.linspace(w0 + 1.5, w1 - 1.5, n - 2), w1])):
            q = m + (P - m) * (spitz if i in (0, n - 1) else 1)
            R.append([(x, h * np.cos(w), h * np.sin(w)) for x, h in q])
        s.loft(mat, R, True, 24)
    a, b = 42, 98
    bogen('sattel', [(-.0120, .104), (.0005, .104), (.0052, .1085), (.0052, .1470), (.0005, .1565), (-.0120, .1590)], a, b, 7, .88)
    bogen('sattel', [(-.0480, .1585), (-.0620, .1565), (-.0680, .146), (-.0680, .109), (-.0630, .104), (-.0480, .104)], a, b, 4)
    for w0, w1 in ((a, 50), (66, 74), (90, b)):  # Brücken, dazwischen sieht man die Beläge
        bogen('sattel', [(-.0500, .1525), (-.0100, .1525), (-.0100, .1595), (-.0140, .1612), (-.0460, .1612), (-.0500, .1595)], w0, w1, 4, .97)
    for x in (-.0137, -.0463):
        bogen('schwarz', [(x - .0022, .108), (x + .0022, .108), (x + .0022, .1555), (x - .0022, .1555)], 48, 92, 4, 1)
    for w in (56, 84):  # Kolbenbohrungen: angegossener Ring, eingeschraubter dunkler Deckel
        c, q = np.cos(np.radians(w)), np.sin(np.radians(w))
        o = (0, .1265 * c, .1265 * q)
        s.drehteil('sattel', [(.0040, .0185), (.0080, .0168), (.0080, .0130), (.0062, .0124)], o, (1, 0, 0), 12, 30)
        s.drehteil('schwarz', [(.0060, .0126), (.0074, .0108), (.0074, .0050), (.0060, .0040), (.0060, 0)], o, (1, 0, 0), 6, 30)
    for w in (67, 70, 73):  # Kühlrippen
        with s.mit(lage(R=dreh(w))):
            s.kasten('sattel', (.0060, .1285, 0), (.0050, .034, .0022), 0)
    for w in (45.5, 94.5):
        c, q = np.cos(np.radians(w)), np.sin(np.radians(w))
        for h in (.115, .145):
            s.drehteil('schwarz', [(.0030, .0046), (.0092, .0044), (.0092, 0)], (0, h * c, h * q), (1, 0, 0), 6, 20)
    # Bremsleitung
    s.rohr('schwarz', [(-.070, .110, .100), (-.105, .125, .085), (-.150, .200, .050), (-.215, .260, .040)], .0042, 4, rund=.0)
    # Achsschenkel, Radlager
    s.drehteil('schwarz', [(-.100, .030), (-.100, .046), (-.060, .050), (-.050, .060), (-.046, .060)], (0, 0, 0), (1, 0, 0), 12, 30)
    s.loft('schwarz', np.array([[(-.086 + x, y, z * b) for x, z in ((.016, -1), (.016, 1), (-.016, 1), (-.016, -1))] for y, b in ((-.110, .016), (-.055, .036), (.05, .038), (.125, .022))])[:, ::-1], True, 30)
    s.kasten('schwarz', (-.070, .078, .078), (.016, .085, .030), 0, dreh(48))
    # Federbein
    u, o = V(-.118, .070, -.004), V(-.215, .420, -.036)
    e = einheit(o - u)
    s.rohr('schwarz', [u, u + e * .030], .030, 10)
    s.rohr('schwarz', [u + e * .01, u + e * .200], .0235, 11)
    s.drehteil('schwarz', [(.118, .024), (.118, .050), (.126, .050), (.126, .024)], u, e, 12, 30)
    balg = [(.196, .0185)] + [(.204 + .0112 * i, .0262 if i % 2 else .0190) for i in range(12)] + [(.338, .0200)]  # Faltenbalg über der Kolbenstange
    s.drehteil('schwarz', balg, u, e, 8, 25)
    s.drehteil('schwarz', [(.338, .020), (.338, .050), (.347, .051), (.356, .030), (.362, .0)], u, e, 12, 30)
    q = einheit(np.cross(e, V(1, 0, 0)))
    p = np.cross(e, q)
    n, um = 64, 5.2
    w = np.linspace(0, um * 2 * np.pi, n)
    l = .130 + .204 * np.clip((np.linspace(0, 1, n) - .05) / .9, 0, 1)
    s.rohr('feder', [u + e * k + .0415 * (np.cos(t) * q + np.sin(t) * p) for k, t in zip(l, w)], .0062, 7)
    # Querlenker als Dreieck, Traggelenk, Spurstange
    g = V(-.092, -.112, 0)
    for z in (.135, -.115):
        s.rohr('schwarz', [g + V(-.012, 0, 0), (-.200, -.116, z * .42), (-.360, -.092, z)], [.0165, .0150, .0130], 7)
    s.rohr('schwarz', [(-.215, -.113, .055), (-.215, -.113, -.050)], .011, 6)
    s.drehteil('schwarz', [(-.018, .014), (.010, .020), (.022, .014), (.022, 0)], g, (0, 1, 0), 10, 30)
    s.rohr('schwarz', [(-.095, -.020, -.105), (-.345, -.010, -.120)], .0085, 6)
    s.rohr('schwarz', [(-.086, -.02, -.02), (-.092, -.020, -.105)], .0120, 6)
    # Antriebswelle mit Faltenmanschette
    f = [(-.100, .036), (-.108, .043)]
    for i in range(3):
        h = .0405 - i * .0080
        f += [(-.118 - i * .021, h - .006), (-.128 - i * .021, h)]
    f += [(-.186, .0165)]
    s.drehteil('schwarz', f[::-1], (0, 0, 0), (1, 0, 0), 9, 25)
    s.rohr('schwarz', [(-.17, 0, 0), (-.35, -.012, 0)], .0125, 8, False)


def baue():
    r, s = Netz('rad'), Netz('sattel')
    reifen(r), felge(r), scheibe(r), sattel(s)
    return [r, s]


# ---------- Bilder ----------
def rausch(r, g, n, lagen=4, form=None):
    """Glattes Rauschen 0..1, n = Körner über das Bild"""
    from PIL import Image
    a, b = form or (g, g)
    o = np.zeros((a, b), np.float32)
    for i in range(lagen):
        m = min(n * 2 ** i, max(a, b))
        k = r.random((max(2, int(m * a / max(a, b))), max(2, int(m * b / max(a, b))))).astype(np.float32)
        o += np.asarray(Image.fromarray(k).resize((b, a), Image.BICUBIC)) / 2 ** i
    o -= o.min()
    return o / o.max()


def weich(a, r):
    """Zweimal Kastenmittel mit Halbmesser r"""
    for _ in range(2):
        for ax in (0, 1):
            p = np.cumsum(np.pad(a, [(r + 1, r) if k == ax else (0, 0) for k in (0, 1)], 'edge').astype(np.float64), ax)
            n = p.shape[ax]
            a = ((np.take(p, range(2 * r + 1, n), ax) - np.take(p, range(n - 2 * r - 1), ax)) / (2 * r + 1)).astype(np.float32)
    return a


def felge_malen(r, u, v, F, hoehe, glatt, ao, fein, korn):
    """Drei Ecken des Reifenbogens: weißer Lack, Schatten in den Winkeln, Bremsstaub von innen, Schotterstaub, Steinschläge bis aufs Alu"""
    from PIL import Image, ImageDraw, ImageFont
    from schau import studio
    wolke, streif = rausch(r, G, 70, 4), rausch(r, G, 190, 3)
    lack, alu = np.array([222, 219, 210], np.float32), np.array([136, 133, 127], np.float32)
    schotter, bremse, rost = (np.array(c, np.float32) for c in ((142, 120, 94), (58, 51, 45), (96, 66, 44)))

    def treffer(x, y, orte, klein, gross):
        """Abplatzer: unrunde Flecken in Metern, 0..1"""
        o = np.zeros_like(x)
        for a, b in orte:
            q = klein + (gross - klein) * r.random() ** 3
            d = np.hypot((x - a) * r.uniform(.7, 1.3), (y - b) * r.uniform(.7, 1.3))
            o = np.maximum(o, np.clip((q * (.75 + .6 * korn[m]) - d) / .00035 + .5, 0, 1))
        return o

    def lege(schatten, staub, russ, platz, h=0., blank=0.):
        """Schichten übereinander: Lack, blanke Kante, Ruß, Staub, Steinschlag; zuletzt der Schatten"""
        C = lack * (1 + (fein[m][:, None] - .5) * .05)
        for ton, a in ((alu, blank), (bremse, russ), (schotter, staub), (alu * .85, platz)):
            C = C + (ton - C) * np.clip(np.broadcast_to(a, schatten.shape), 0, 1)[:, None]
        kern = np.clip(platz * 2 - 1.2, 0, 1) * (korn[m] > .55)
        C = C + (rost - C) * (kern * .6)[:, None]
        schatten = np.clip(schatten, 0, 1)
        F[m] = C * (1 - .62 * schatten[:, None])
        hoehe[m] = h - platz * .00035 + (streif[m] - .5) * .00010
        glatt[m], ao[m] = np.clip(.66 - .45 * np.clip(staub + russ, 0, 1) - .2 * platz, .08, 1), 1 - .6 * schatten

    glocke = lambda x, a, b: np.exp(-((x - a) / b) ** 2)
    # Horn und Bett: s von Speiche zu Speiche (0.125 m), t vom Grund (0) bis außen (1)
    m = (u > .846) & (v > .846)
    oben = v[m] > .924
    s, t = np.clip((u[m] - FE) / FW, 0, 1), np.clip((v[m] - FE - .074 * oben) / .068, 0, 1)
    rand = np.clip(np.minimum(s, 1 - s) / .10, 0, 1)
    ruhig = rand * (.25 + .75 * np.clip((t - .30) / .25, 0, 1))  # die Trommel ist im Bild gestaucht: dort keine Wolken
    n1, n2 = .5 + (wolke[m] - .5) * ruhig, .5 + (streif[m] - .5) * ruhig
    speiche = glocke(np.minimum(s, 1 - s), 0, .13) * np.clip((.66 - t) / .12, 0, 1)
    orte = [(r.uniform(.006, .119) + .2 * (i % 2), r.choice([r.uniform(LT[5], LT[2]), r.uniform(LT[9], LT[5]), r.uniform(.3, LT[10])], p=[.62, .25, .13]) * .098) for i in range(64)]
    platz = treffer(s * .125 + .2 * oben, t * .098, orte, .0002, .0017) * .8
    winkel = glocke(t, LT[7] + .01, .028) * .95 + glocke(t, LT[10] - .005, .022) * .85 + glocke(t, LT[11] - .01, .05) * .75 + glocke(t, 1, .11) + np.clip((.34 - t) / .34, 0, 1) * .6
    lege(.60 * winkel + .55 * speiche, .07 + .62 * np.clip(winkel * .8 + .35 * speiche + n1 * 1.2 - .80, 0, 1) + .15 * (n2 - .5), np.clip((.54 - t) * 1.5 + (n1 - .5) * .4, 0, .62),
         platz, blank=glocke(t, LT[4], .018) * np.clip(n2 * 3 - 1.3, 0, .75) + glocke(t, (LT[8] + LT[9]) / 2, .016) * .55)
    # Speichen: a = Abstand von der Mitte (1 = Rückkante), t von der Nabe (0) zum Bett (1)
    m = (u > .846) & (v < .154)
    k = np.clip(np.floor((u[m] - FE + .0015) / .0475), 0, 2)
    x, t = np.clip((u[m] - FE - .0475 * k) / .0445, 0, 1) * 2 - 1, np.clip((v[m] - .005) / FW, 0, 1)
    a, n1, n2 = np.abs(x), wolke[m], streif[m]
    orte = [(r.choice([-1, 1]) * r.beta(2, 1.6) * .0155 + .1 * (i % 3), r.beta(1.6, 1.1) * .137) for i in range(54)]
    platz = treffer(x * .023 + .1 * k, t * .1375, orte, .0002, .0011) * .8
    seite, mulde = np.clip((a - .62) / .38, 0, 1), np.clip(1 - a / .36, 0, 1) * np.clip(np.minimum((t - .13) / .10, (.86 - t) / .10), 0, 1)
    ende = glocke(t, 0, .07) * .8 + glocke(t, 1, .07)
    grat = np.maximum(glocke(a, .64, .035), glocke(a, .50, .025) * .8) * np.clip(korn[m] * 2.4 + n1 * 1.4 - 1.75, 0, 1)
    lege(.70 * seite ** .8 + .36 * mulde ** .6 + .45 * ende, .06 + .58 * np.clip(.55 * mulde + .8 * ende + .35 * seite + n1 * 1.0 - .74, 0, 1) + .15 * (n2 - .5),
         np.clip(.75 * seite + .24 * (1 - t) ** 1.5 + .10 * mulde + (n1 - .5) * .35 - .05, 0, .75), platz, blank=grat * .7)
    # Nabe von außen: Muttern bei 18°, 90° …, dazwischen gegossene Schrift
    m = (u < .154) & (v > .846)
    z, y = -(u[m] - NABE[0]) / KN, (v[m] - NABE[1]) / KN
    q, n1, n2 = np.hypot(y, z), wolke[m], streif[m]
    g = int(round(.154 * G))
    bild = Image.new('L', (g * 4, g * 4))
    for w, text in ((54, 'VUK'), (126, '7J'), (198, 'ET 38'), (270, '15'), (342, '5×98')):
        d = ImageFont.truetype(studio.schrift('Inter-Bold'), int(.0062 / .73 * KN * G * 4))
        feld = Image.new('L', (400, 400))
        ImageDraw.Draw(feld).text((200, 200), text, 255, d, anchor='mm')
        feld = feld.rotate(w, Image.BICUBIC)
        h = .0515
        bild.paste(255, (int((NABE[0] - h * np.sin(np.radians(w)) * KN) * G * 4) - 200, int((1 - NABE[1] - h * np.cos(np.radians(w)) * KN) * G * 4) - 200), feld)
    voll = np.zeros((G, G), np.float32)
    voll[:g, :g] = np.asarray(bild.resize((g, g), Image.LANCZOS), np.float32) / 255
    wort = voll[m]
    mutter = np.min([np.hypot(y - .0488 * np.cos(w), z - .0488 * np.sin(w)) for w in np.radians(np.arange(5) * 72 + 18)], axis=0)
    tasche = np.clip((mutter - .0162) / .0008, 0, 1)  # gefräster Sitz der Muttern
    orte = [(r.uniform(-.066, .066), r.uniform(-.066, .066)) for _ in range(45)]
    winkel = np.maximum(glocke(mutter, .0140, .0016), .7 * glocke(mutter, .0165, .0008)) + np.clip((.0355 - q) / .004, 0, 1)
    lege(.75 * winkel + .55 * np.clip((q - .0640) / .004, 0, 1) + .30 * (weich(voll, 3)[m] - wort * .9).clip(0, 1) * 2, .07 + .60 * np.clip(.45 * winkel + n1 * 1.0 - .60, 0, 1) + .15 * (n2 - .5),
         np.clip(.16 + .5 * (n1 - .5) + .5 * (q < .0355), 0, .65), treffer(y, z, orte, .0003, .0014), h=tasche * .0006 + wort * .0005,
         blank=(1 - tasche) * np.clip(korn[m] * 2 - .5, 0, .8) + .9 * wort * np.clip(korn[m] * 2, .4, 1) + .5 * glocke(q, .0634, .0008) * (korn[m] > .45))


def bilder():
    from PIL import Image, ImageDraw, ImageFont
    from schau import TEX, studio
    r = np.random.default_rng(1992)
    # 1. Flanke als Streifen: Spalte = Winkel im Uhrzeigersinn ab oben, Zeile = Radius (außen oben)
    B, R0, R1 = 8192, .185, .309
    px = B / (2 * np.pi * .24)
    Z = int((R1 - R0) * px)
    zeile = lambda h: int((R1 - h) * px)

    def schrift(bild, text, grad, h0, h1, breit=1., datei='InterDisplay-BlackItalic', luft=0.):
        """Schrift zwischen den Radien h0..h1, mittig bei grad"""
        d = ImageFont.truetype(studio.schrift(datei), 300)
        teile = [d.getlength(c) + 300 * luft for c in text]
        t = Image.new('L', (int(sum(teile)) + 80, 420))
        x, m = 40, ImageDraw.Draw(t)
        for c, b in zip(text, teile):
            m.text((x, 320), c, 255, d, anchor='ls')
            x += b
        k = m.textbbox((0, 320), 'H', d, anchor='ls')
        t = t.crop((0, k[1] - 20, t.width, k[3] + 20))
        f = (h1 - h0) * px / (k[3] - k[1])
        t = t.resize((int(t.width * f * breit), int(t.height * f)), Image.LANCZOS)
        o = Image.new('L', bild.size)
        x, y = int(grad / 360 * B - t.width / 2), int(zeile(h1) - 20 * f)
        for v in (-B, 0, B):
            o.paste(t, (x + v, y))
        bild.paste(255, (0, 0), o)

    weiss, erhaben = Image.new('L', (B, Z)), Image.new('L', (B, Z))
    for g in (0, 180):
        schrift(weiss, 'BURA', g, .2265, .2495, 1.30, 'InterDisplay-BoldItalic', .10)
    for g in (90, 270):
        schrift(weiss, 'GRAVEL K4', g, .2335, .2455, 1.20, 'InterDisplay-BoldItalic', .08)
        schrift(erhaben, '205/65 R15', g, .2195, .2275, 1.15, 'Inter-Bold', .06)
    for g, t in ((45, 'SPECIAL STAGE ONLY'), (135, 'TUBELESS  94Q'), (225, 'COMPOUND S4  REINFORCED'), (315, 'ROTATION')):
        schrift(erhaben, t, g, .2330, .2395, 1.1, 'Inter-Bold', .08)
    for g in (45, 225):
        schrift(erhaben, 'BURA REIFENWERK', g, .2200, .2250, 1.1, 'Inter-Bold', .08)
    d = ImageDraw.Draw(erhaben)
    for g in (322.5, 324.5, 326.5):  # Laufrichtungspfeil
        x, y = g / 360 * B, zeile(.2362)
        d.polygon([(x, y - 18), (x + 22, y), (x, y + 18), (x + 12, y)], 255)
    weiss, erhaben = (np.asarray(k, np.float32) / 255 for k in (weiss, erhaben))
    h = R1 - np.arange(Z)[:, None] / px
    H = weiss * .0009 + erhaben * .0006
    for a, b, t in ((.2580, .2598, .0010), (.2140, .2152, .0008), (.2085, .2092, .0005), (.2050, .2062, .0010), (.2640, .2646, .0005)):
        H = H + t * np.clip(np.minimum(h - a, b - h) / .0004 + .5, 0, 1)
    w = np.arange(B)[None, :]
    for v in (0, 22.5, 45, 67.5):  # kleine Verschleißmarken, feine Riffelung am Rand
        H += .0007 * (np.abs((w / B * 360 - v + 45) % 90 - 45) < .25) * (h > .2605) * (h < .281)
    H += .00022 * np.clip(np.sin(w / B * 2 * np.pi * 420) * 2, -1, 1) * (h > .2155) * (h < .2180)
    # Feine Rippen: strahlenförmiges Band unter der Schulter, darüber umlaufende Rillen; die Schrift steht auf einem Feld aus flachen Ringen
    H += .00030 * np.clip(np.sin(w / B * 2 * np.pi * 360) * 2, -1, 1) * (h > .2540) * (h < .2578)
    H += .00022 * np.clip(np.sin(h * 2 * np.pi / .0019) * 2, -1, 1) * (h > .2660) * (h < .2960)
    H += .00007 * np.sin(h * 2 * np.pi / .0015) * (h > .2190) * (h < .2530) * (1 - weiss) * (1 - erhaben)
    # 2. auf die Scheibe biegen (vierfach abgetastet)
    y, x = np.mgrid[0:G, 0:G].astype(np.float32)
    dx, dy = (x + .5) / G - .5, .5 - (y + .5) / G
    rad = np.hypot(dx, dy) / S
    w = (np.arctan2(dx, dy) / (2 * np.pi)) % 1 * B
    q = (R1 - rad) * px

    def biege(A):
        A = weich(A, 1)
        i, j = np.clip(q, 0, Z - 1.01), w - .5
        i0, j0 = i.astype(int), np.floor(j).astype(int)
        fi, fj = i - i0, j - j0
        j1, j0 = (j0 + 1) % B, j0 % B
        return ((A[i0, j0] * (1 - fj) + A[i0, j1] * fj) * (1 - fi) + (A[i0 + 1, j0] * (1 - fj) + A[i0 + 1, j1] * fj) * fi).astype(np.float32)

    flanke = rad > .187
    hoehe, farbe = biege(H) * flanke, biege(weiss) * flanke
    fein, mittel, grob = rausch(r, G, 700, 2), rausch(r, G, 60, 5), rausch(r, G, 9, 5)
    hoehe += (fein - .5) * .00010 + (mittel - .5) * .00012
    relief = np.clip((hoehe - weich(hoehe, 7)) * 1600, -1, 1)
    # Staub: in den Ecken der Schrift, oben an der Schulter und am Felgenhorn
    staub = np.clip(.20 + .55 * (grob - .45) + .50 * (mittel - .5) + .45 * np.clip((rad - .262) / .035, 0, 1) + .35 * np.clip((.212 - rad) / .012, 0, 1) - .55 * relief, 0, 1)
    koernig = rausch(r, G, 330, 2)
    abrieb = np.clip((mittel * .50 + koernig * .30 + fein * .20 + grob * .15 - .56) * 3.2, 0, 1)
    # Streifer von Steinen und Banketten: kurze helle Schrammen in Laufrichtung
    w0 = w / B
    schramme = np.zeros_like(rad)
    for _ in range(150):
        a, l, q0 = r.random(), r.uniform(.004, .022), r.uniform(.222, .285)
        da = (w0 - a + .5) % 1 - .5
        schramme = np.maximum(schramme, np.clip(1 - np.abs(rad - q0 - da * r.normal(0, .15)) / r.uniform(.0004, .0009), 0, 1) * np.clip(1.5 - np.abs(da) / l * 1.5, 0, 1) * r.uniform(.3, 1))
    schramme *= flanke * np.clip(koernig * 2.2 - .5, 0, 1)
    hoehe -= schramme * .00012
    gummi = np.array([27, 26, 25], np.float32) * (1 + (fein[..., None] - .5) * .35)
    F = gummi + schramme[..., None] * np.array([34, 31, 28], np.float32)
    F = F + (np.array([172, 167, 154], np.float32) - F) * (farbe * (1 - .62 * abrieb) * (1 - .6 * schramme) * .86)[..., None]
    ton = np.array([122, 101, 78], np.float32)
    F = F + (ton - F) * (staub * .50)[..., None]
    glatt = .30 - .16 * staub + .05 * farbe
    ao = np.clip(1 + relief * .35, .5, 1)
    # 3. Stollenkacheln in der Mitte: 2 Spalten (Mittel-, Schulterstollen) × 3 Zeilen
    u, v = (x + .5) / G, 1 - (y + .5) / G
    for sp in range(2):
        for ze in range(3):
            u0, v0 = .2865 + .2135 * (1 - sp) + .10675, .2865 + .1423 * (ze + .5)
            m = (np.abs(u - u0) <= .10675) & (np.abs(v - v0) <= .07115)
            a, b = (u[m] - u0) / K, (v[m] - v0) / K  # Meter im Stollen
            k = r.random(4)
            halb_a, halb_b = (.0175, .0198) if sp else (.0320, .0198)
            innen = np.minimum(halb_a - np.abs(a), halb_b - np.abs(b))
            zack = np.sin(a * 2 * np.pi / .0075 + k[0] * 6) * .0010
            lam = np.abs(b - zack - (-.0004 + (k[1] - .5) * .003)) - .00055  # Lamelle
            lam = np.clip(1 - lam / .0005, 0, 1) * (innen > .0030) * ((np.abs(a) < .0235) if not sp else 1)
            if not sp:  # Schulter: kurze Kerben nach außen
                lam = np.maximum(lam, np.clip(1 - (np.abs(np.abs(b) - .0100) - .0006) / .0005, 0, 1) * (a > .020) * (a < .036))
            fe, mi, gr = fein[m], mittel[m], grob[m]
            kratz = np.clip((rausch(r, G, 260, 3)[m] - .62) * 6, 0, 1)
            welle = np.sin(b * 2 * np.pi / .0026 + mi * 14 + a * 160) * np.clip(innen / .003, 0, 1) * np.clip(mi * 2 - .5, 0, 1)  # Abrieb quer zur Laufrichtung
            hoehe[m] = -lam * .0018 - kratz * .00030 + (fe - .5) * .00016 + (mi - .5) * .0003 + welle * .00013
            kante = np.clip(1 - np.abs(innen - .0008) / .0022, 0, 1)
            tief = np.clip(-innen / .006, 0, 1)
            st = np.clip(.24 + .8 * (mi - .5) + .35 * kratz + .30 * kante * mi + .85 * tief + .6 * lam, 0, 1)
            g = np.array([35, 34, 33], np.float32) * (1 + (fe[:, None] - .5) * .5 + .20 * welle[:, None] + .55 * (kante * koernig[m])[:, None])
            F[m] = (g + (ton - g) * (st * .62)[:, None]) * (1 - .55 * lam[:, None]) * (1 - .25 * tief[:, None])
            glatt[m], ao[m] = .17 - .09 * st, np.clip(1 - .7 * lam - .40 * tief, .3, 1)
    # 4. Rillengrund in der Ecke: festgefahrener Staub, kleine Steine
    m = (u < ECKE[1] + .008) & (v < ECKE[1] + .008)
    stein = np.clip((rausch(r, G, 500, 2)[m] - .60) * 5, 0, 1)
    st = np.clip(.55 + .8 * (mittel[m] - .5) + .4 * stein, 0, 1)
    F[m] = np.array([26, 24, 22], np.float32) + (np.array([112, 92, 70], np.float32) - 26) * (st * .68)[:, None]
    hoehe[m], glatt[m], ao[m] = stein * .0008 + (mittel[m] - .5) * .0006, .08, .62
    felge_malen(r, u, v, F, hoehe, glatt, ao, fein, koernig)
    # 5. Normalen (+Y oben): Meter je Bildpunkt hängt von Flanke, Stollen oder Felge ab
    meter = np.where((u > .2865) & (u < .7135) & (v > .2865) & (v < .7135), 1 / (K * G), 1 / (S * G))
    meter = np.where((u > .846) & ((v > .846) | (v < .154)) | (u < .154) & (v > .846), 1 / (1.1 * G), meter)
    gx, gy = np.zeros_like(hoehe), np.zeros_like(hoehe)
    gx[:, 1:-1], gy[1:-1] = (hoehe[:, 2:] - hoehe[:, :-2]) / 2, (hoehe[:-2] - hoehe[2:]) / 2
    n = np.dstack([-gx / meter, -gy / meter, np.ones_like(gx)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    Image.fromarray(np.clip(F, 0, 255).astype(np.uint8)).save(TEX / 'reifen.png', optimize=True)
    Image.fromarray(np.round(n * 127.5 + 127.5).astype(np.uint8)).save(TEX / 'reifen_normal.png', optimize=True)
    M = np.dstack([np.zeros_like(ao), ao, np.zeros_like(ao), np.clip(glatt, .03, 1)])
    Image.fromarray(np.round(M * 255).astype(np.uint8), 'RGBA').save(TEX / 'reifen_maske.png', optimize=True)


if __name__ == '__main__':
    if 'bilder' in sys.argv:
        bilder()
    for t in baue():
        P = np.vstack([p for q in t.teile.values() for p, *_ in q])
        print(t.name, t.zahl(), {m: sum(len(i) for *_, i in q) for m, q in t.teile.items()}, 'x', P[:, 0].min().round(4), P[:, 0].max().round(4), 'r', np.hypot(P[:, 1], P[:, 2]).max().round(4))
