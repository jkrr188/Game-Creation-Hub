#!/usr/bin/env python3
"""Rad (Schotterreifen, Felge, Bremsscheibe) und stehende Teile (Sattel, Federbein, Lenker, Antriebswelle) des Rallye-Autos.
Ursprung = Radmitte, x = Außenseite. `python3 rad.py bilder` malt reifen.png, reifen_normal.png, reifen_maske.png.
Reifenbogen: Flanke als Scheibe von außen gesehen, in der leeren Mitte Kacheln für die Stollen, in der Ecke der Rillengrund."""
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
        for k, H in (('flanke', HALB[:8] if seite > 0 else HALB[:8:3] + [HALB[7]]), ('grund', HALB[7:])):  # innen gröber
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
    f, d = .0020, .0024  # Fase, Anzug der Flanken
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
    flaechen(r, 'reifen', P, I[:, ::-1] if seite > 0 else I, U, 30)


# ---------- Felge ----------
def felge(r):
    x = (1, 0, 0)
    r.drehteil('felge', [(.082, .1925), (.0915, .1985), (.0965, .2050), (.1005, .2070), (.1035, .2045), (.1035, .1985), (.1000, .1925), (.0920, .1865), (.0800, .1835), (.0690, .1800), (.0600, .1760)], (0, 0, 0), x, 64, 32)
    r.drehteil('felge', [(.0620, .1786), (.0420, .1690), (-.0100, .1690), (-.0300, .1770), (-.0850, .1800), (-.0950, .1920), (-.1000, .2060)], (0, 0, 0), x, 32, 32)
    # Zehn Speichen, tief nach innen gezogen, mit Hohlkehle; an Nabe und Bett laufen sie breit aus
    h = np.array([.050, .061, .071, .082, .102, .123, .143, .157, .167, .175, .1835])
    g = np.clip((h - .060) / .1185, 0, 1.05)
    vorn = .0235 + .0535 * g ** 1.55
    halb = np.array([.0158, .0172, .0158, .0134, .0115, .0109, .0115, .0130, .0158, .0205, .0270])
    tief = np.interp(h, [.05, .09, .14, .18], [.026, .021, .019, .019])
    kehle = np.interp(h, [.071, .084, .150, .166], [0, .0072, .0066, 0])
    for i in range(10):
        with r.mit(lage(R=dreh(i * 36))):
            ringe = []
            for y, v, b, d, k in zip(h, vorn, halb, tief, kehle):
                e, q = .0028, b * .56
                ringe.append([(v - e, y, -b), (v, y, -b + e), (v, y, -q), (v - k, y, -q * .70), (v - k, y, q * .70), (v, y, q), (v, y, b - e), (v - e, y, b), (v - d, y, b * .62), (v - d, y, -b * .62)])
            r.loft('felge', np.asarray(ringe)[:, ::-1], False, 32)
    # Nabe mit Mulde, Kappe, Muttern
    r.drehteil('felge', [(-.014, .0660), (.0180, .0690), (.0240, .0665), (.0262, .0620), (.0262, .0345), (.0235, .0325), (.0150, .0315), (.0150, .0280)], (0, 0, 0), x, 36, 30)
    r.drehteil('chromdunkel', [(.0140, .0300), (.0300, .0290), (.0325, .0265), (.0325, .0215), (.0290, .0205), (.0290, .0140)], (0, 0, 0), x, 20, 30)
    r.drehteil('chromdunkel', [(.0280, .0150), (.0440, .0150), (.0465, .0128), (.0465, .0070), (.0400, .0062), (.0400, .0)], (0, 0, 0), x, 6, 20)
    for i in range(5):
        w = np.radians(i * 72 + 18)
        o = (0, np.cos(w) * .0488, np.sin(w) * .0488)
        r.drehteil('chromdunkel', [(.0255, .0125), (.0285, .0120), (.0295, .0096)], o, x, 12, 30)
        r.drehteil('chromdunkel', [(.0280, .0094), (.0395, .0094), (.0415, .0078), (.0415, .0052)], o, x, 6, 20)
        r.drehteil('bremse', [(.0410, .0052), (.0455, .0048), (.0460, .0)], o, x, 8, 30)
    # Ventil zwischen zwei Speichen, Klebegewichte im Bett
    with r.mit(lage(R=dreh(18))):
        r.rohr('chromdunkel', [(.0700, .1820, 0), (.0740, .1745, 0), (.0810, .1690, 0)], [.0052, .0042, .0036], 7)
        r.rohr('chromdunkel', [(.0805, .1693, 0), (.0880, .1645, 0)], .0044, 7)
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
    a, b, n = .0860, .1500, 52
    loch = []
    for i in range(12):
        for k, h in enumerate((.0975, .1100, .1220, .1365)):
            if k == 3 and i % 2 or k == 0 and not i % 2:
                continue
            w = np.radians(i * 30 + k * 9.5)
            loch.append(kreis(h * np.cos(w), h * np.sin(w), .0034, 6))
    v, t = trimesh.creation.triangulate_polygon(Polygon(kreis(0, 0, b - .001, n), [kreis(0, 0, a, n // 2)] + loch), engine='earcut')
    P = np.c_[np.full(len(v), -.0160), v]
    u = np.cross(P[t[:, 1]] - P[t[:, 0]], P[t[:, 2]] - P[t[:, 0]])[:, 0] < 0
    t[u] = t[u][:, ::-1]
    r.tri('bremse', P, t, kante=20)
    for l in loch:
        r.gitter('bremse', [[(-.0160, *q) for q in l], [(-.0235, *q) for q in l]], zu_u=True, kante=60)
    x = (1, 0, 0)
    r.drehteil('bremse', [(-.0235, b), (-.0170, b), (-.0160, b - .001)], (0, 0, 0), x, n, 30)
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
        s.loft(mat, np.asarray(R)[:, ::-1], True, 30)
    a, b = 42, 98
    bogen('sattel', [(-.0120, .104), (.0020, .104), (.0062, .109), (.0062, .146), (.0010, .1565), (-.0120, .1585)], a, b)
    bogen('sattel', [(-.0480, .1585), (-.0620, .1565), (-.0680, .146), (-.0680, .109), (-.0630, .104), (-.0480, .104)], a, b, 4)
    for w0, w1 in ((a, 50), (66, 74), (90, b)):  # Brücken, dazwischen sieht man die Beläge
        bogen('sattel', [(-.0500, .1525), (-.0100, .1525), (-.0100, .1595), (-.0140, .1612), (-.0460, .1612), (-.0500, .1595)], w0, w1, 4, .97)
    for x in (-.0137, -.0463):
        bogen('schwarz', [(x - .0022, .108), (x + .0022, .108), (x + .0022, .1555), (x - .0022, .1555)], 48, 92, 4, 1)
    for w in (57, 83):  # vier Kolben: zwei Deckel je Seite
        c, q = np.cos(np.radians(w)), np.sin(np.radians(w))
        s.drehteil('sattel', [(.0050, .0175), (.0088, .0165), (.0095, .0150), (.0095, .0110), (.0078, .0100), (.0078, 0)], (0, .1265 * c, .1265 * q), (1, 0, 0), 12, 30)
        s.drehteil('sattel', [(.0670, .0175), (.0740, .0160), (.0740, 0)], (0, .1265 * c, .1265 * q), (-1, 0, 0), 6, 30)
    for w in (66.5, 70, 73.5):  # Kühlrippen
        with s.mit(lage(R=dreh(w))):
            s.kasten('sattel', (.0066, .1285, 0), (.0052, .034, .0024), 0)
    for w in (46, 94):
        c, q = np.cos(np.radians(w)), np.sin(np.radians(w))
        for h in (.114, .146):
            s.drehteil('schwarz', [(.0040, .0050), (.0098, .0048), (.0098, 0)], (0, h * c, h * q), (1, 0, 0), 6, 20)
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
    s.rohr('schwarz', [u + e * .200, u + e * .362], .011, 8)
    s.drehteil('schwarz', [(.338, .020), (.338, .050), (.347, .051), (.356, .030), (.362, .0)], u, e, 12, 30)
    q = einheit(np.cross(e, V(1, 0, 0)))
    p = np.cross(e, q)
    n, um = 45, 5.2
    w = np.linspace(0, um * 2 * np.pi, n)
    l = .130 + .204 * np.clip((np.linspace(0, 1, n) - .05) / .9, 0, 1)
    s.rohr('feder', [u + e * k + .0415 * (np.cos(t) * q + np.sin(t) * p) for k, t in zip(l, w)], .0060, 4)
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
    for i in range(4):
        h = .0405 - i * .0062
        f += [(-.116 - i * .016, h - .006), (-.124 - i * .016, h)]
    f += [(-.180, .0165), (-.186, .0165)]
    s.drehteil('schwarz', f[::-1], (0, 0, 0), (1, 0, 0), 12, 25)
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
        schrift(weiss, 'BURA', g, .2205, .2545, 1.25, luft=.05)
    for g in (90, 270):
        schrift(weiss, 'GRAVEL K4', g, .2335, .2530, 1.15, luft=.03)
        schrift(erhaben, '205/65 R15', g, .2190, .2290, 1.15, 'Inter-Bold', .06)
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
    H += .00018 * np.clip(np.sin(w / B * 2 * np.pi * 420) * 2, -1, 1) * (h > .2155) * (h < .2180)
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
    abrieb = np.clip((mittel * .55 + fein * .25 + grob * .35 - .60) * 5, 0, 1)
    gummi = np.array([27, 26, 25], np.float32) * (1 + (fein[..., None] - .5) * .35)
    F = gummi
    F = F + (np.array([178, 173, 160], np.float32) - F) * (farbe * (1 - .55 * abrieb) * .92)[..., None]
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
            hoehe[m] = -lam * .0018 - kratz * .00030 + (fe - .5) * .00016 + (mi - .5) * .0003
            kante = np.clip(1 - np.abs(innen - .0008) / .0022, 0, 1)
            tief = np.clip(-innen / .006, 0, 1)
            st = np.clip(.30 + .8 * (mi - .5) + .35 * kratz + .35 * kante * mi + .55 * tief + .5 * lam, 0, 1)
            g = np.array([33, 31, 29], np.float32) * (1 + (fe[:, None] - .5) * .5)
            F[m] = (g + (ton - g) * (st * .62)[:, None]) * (1 - .55 * lam[:, None]) * (1 - .25 * tief[:, None])
            glatt[m], ao[m] = .17 - .09 * st, np.clip(1 - .7 * lam - .40 * tief, .3, 1)
    # 4. Rillengrund in der Ecke: festgefahrener Staub, kleine Steine
    m = (u < ECKE[1] + .008) & (v < ECKE[1] + .008)
    stein = np.clip((rausch(r, G, 500, 2)[m] - .60) * 5, 0, 1)
    st = np.clip(.55 + .8 * (mittel[m] - .5) + .4 * stein, 0, 1)
    F[m] = np.array([26, 24, 22], np.float32) + (np.array([112, 92, 70], np.float32) - 26) * (st * .68)[:, None]
    hoehe[m], glatt[m], ao[m] = stein * .0008 + (mittel[m] - .5) * .0006, .08, .62
    # 5. Normalen (+Y oben): Meter je Bildpunkt hängt von Flanke oder Stollen ab
    meter = np.where((u > .2865) & (u < .7135) & (v > .2865) & (v < .7135), 1 / (K * G), 1 / (S * G))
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
