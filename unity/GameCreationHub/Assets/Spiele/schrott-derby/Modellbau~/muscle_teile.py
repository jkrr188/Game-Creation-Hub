"""Anbauteile und Lack des Spielerautos: Scheinwerfer, Kühlergrill, Rückleuchten, Instrumente, Spiegel, Scheibengummi.
umbau() tauscht die flachen Teile des Quellmodells aus, atlas() malt ihren Bogen (Texturen/muscle_teile_*), lack() lässt den Wagen altern (Basis veredeln.py).
Stoffe: teile = eigener Bogen, klarglas/rotglas = durchsichtig, lampen = leuchtet (hinter z = 0 macht Unity daraus rot). Achsen wie im Vertrag."""
import io

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import studio
from formen import Netz
from gemeinsam import ab, kasten, rausch, stuecke, wahl, weich

B = 1024  # Kante des Bogens; Felder in Bildpunkten (x0, y0, x1, y1), Zeile 0 oben
FELD = dict(waben=(0, 0, 1024, 176), uhr0=(0, 180, 256, 436), uhr1=(256, 180, 512, 436), uhr2=(512, 180, 768, 436), uhr3=(768, 180, 1024, 436),
            chrom=(0, 440, 256, 696), schwarz=(256, 440, 512, 696), gummi=(512, 440, 768, 696), reflektor=(768, 440, 1024, 696),
            amber=(0, 700, 256, 956), rot=(256, 700, 512, 956), spiegel=(512, 700, 768, 956), weiss=(768, 700, 1024, 956))


def feld(u, name):
    """0..1 (v nach oben) → Platz im Bogen (v nach unten)"""
    x0, y0, x1, y1 = FELD[name]
    u = np.clip(u, 0, 1)
    return np.c_[x0 + 4 + u[:, 0] * (x1 - x0 - 8), y1 - 4 - u[:, 1] * (y1 - y0 - 8)] / B


def spanne(u):
    """In 0..1 einpassen, Seitenverhältnis bleibt"""
    return (u - u.min(0)) / max(np.ptp(u, 0).max(), 1e-6)


def fertig(n):
    """Netz → Liste wie in glb.py. Stoff „teile:chrom“ liegt im Feld chrom"""
    aus = {}
    for mat, stuecke_ in n.teile.items():
        m, _, f = mat.partition(':')
        for p, q, u, i in stuecke_:
            aus.setdefault(m, []).append((p, q, feld(spanne(u) if u.min() < 0 or u.max() > 1 or f in ('chrom', 'schwarz', 'gummi') else u, f) if f else spanne(u), i))
    r = []
    for m, t in aus.items():
        o = np.cumsum([0] + [len(x[0]) for x in t])
        r.append(dict(name='neu', mat=m, P=np.vstack([x[0] for x in t]), N=np.vstack([x[1] for x in t]), U=np.vstack([x[2] for x in t]), I=np.vstack([x[3] + k for x, k in zip(t, o)])))
    return r


def flaeche(n, mat, R, zu, U=None, kante=80):
    """Gitter R[j][i] als Fläche, die nach zu schaut"""
    R = np.asarray(R, float)
    h, w = R.shape[:2]
    k = np.arange(h * w).reshape(h, w)
    a, b, c, d = k[:-1, :-1].ravel(), k[:-1, 1:].ravel(), k[1:, :-1].ravel(), k[1:, 1:].ravel()
    I, P = np.r_[np.c_[a, b, c], np.c_[b, d, c]], R.reshape(-1, 3)
    F = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
    if (F @ np.array(zu, float)).sum() < 0:
        I = I[:, ::-1]
        F = -F
    N = np.zeros_like(P)
    for e in range(3):
        np.add.at(N, I[:, e], F)
    N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-20
    n.tri(mat, P, I[np.linalg.norm(F, axis=1) > 1e-12], N, np.asarray(U, float).reshape(-1, 2) if U is not None else None)


def scheibe(n, mat, c, rx, ry, a, zu, zahl=28):
    """Ebene Ellipse, a = Richtung „oben“ im Bild, zu = Blickrichtung der Fläche"""
    zu = np.array(zu, float) / np.linalg.norm(zu)
    a = np.array(a, float) - zu * (np.array(a, float) @ zu)
    a /= np.linalg.norm(a)
    s = np.cross(a, zu)  # rechts, von vorn gesehen
    w = np.arange(zahl) * 2 * np.pi / zahl
    P = np.vstack([c, c + rx * np.cos(w)[:, None] * s + ry * np.sin(w)[:, None] * a])
    U = np.vstack([[.5, .5], np.c_[.5 + .5 * np.cos(w), .5 + .5 * np.sin(w)]])
    I = np.array([(0, 1 + i, 1 + (i + 1) % zahl) for i in range(zahl)])
    if np.cross(P[2] - P[1], P[0] - P[1]) @ zu < 0:
        I = I[:, ::-1]
    n.tri(mat, P, I, np.tile(zu, (len(P), 1)), U)


def scheinwerfer(n, x, y, z):
    """Glas vorn bei z (Rand), Schale dahinter. Riffelung senkrecht, unten feiner gestuft"""
    ort, r = (x, y, z), .0895
    q = np.linspace(1, .12, 12)
    R = [[(x + r * s * np.cos(w), y + r * s * np.sin(w), z - .002 - .068 * (1 - s * s)) for w in np.linspace(0, 2 * np.pi, 41)] for s in q]
    U = [[(.5 + .5 * s * np.cos(w), .5 + .5 * s * np.sin(w)) for w in np.linspace(0, 2 * np.pi, 41)] for s in q]
    flaeche(n, 'teile:reflektor', R, (0, 0, 1), U)
    n.drehteil('teile:chrom', [(-.071, .0), (-.071, .021), (-.060, .021), (-.056, .014), (-.050, .013)], ort, (0, 0, 1), 16)  # Fassung
    n.drehteil('lampen', [(-.050, .0115), (-.040, .0135), (-.030, .0125), (-.022, .0075), (-.019, 0)], ort, (0, 0, 1), 14, 80)  # Birne
    sp = np.linspace(-1, 1, 73)
    X = r * np.sin(sp * np.pi / 2 * .995)
    X = .5 * X + .5 * r * sp * .999
    R = []
    for t in np.linspace(-1, 1, 15):
        Y = t * np.sqrt(np.maximum(r * r - X * X, 0))
        d = 1 - (X * X + Y * Y) / (r * r)
        rille = .0011 * np.cos(X / .0135 * 2 * np.pi) * weich(0, .12, d) * np.where(Y < -.02, .55, 1)
        R.append(np.c_[x + X, y + Y, z + .003 + .021 * d + rille + .0012 * weich(.004, 0, np.abs(Y + .02)) * d])
    flaeche(n, 'klarglas', R, (0, 0, 1))
    n.drehteil('teile:chrom', [(-.012, .0885), (.004, .0880), (.009, .0905), (.0105, .0945), (.008, .0990), (.001, .1010), (-.012, .1010)][::-1], ort, (0, 0, 1), 44, 70)
    for w in (90, 210, 330):
        w = np.radians(w)
        n.drehteil('teile:schwarz', [(.006, .0042), (.0118, .0040), (.0128, .0028), (.0128, 0)], (x + .0950 * np.cos(w), y + .0950 * np.sin(w), z), (0, 0, 1), 8)


def grill(n, zf):
    """Schacht, Kühlernetz hinten, fünf verchromte Lamellen davor; eine ist verbogen"""
    w = np.array([(-.394, .698), (-.378, .681), (-.19, .672), (0, .669), (.19, .672), (.378, .681), (.394, .698), (.394, .785), (.378, .803), (0, .805), (-.378, .803), (-.394, .785), (-.394, .698)])
    hinten = lambda x: zf(x) - .145
    R = [[(x, y, zf(x) + .004 if k == 0 else zf(x) - .145 * k) for x, y in w] for k in (0, .5, 1)]
    k = np.asarray(R)
    for i in range(len(w) - 1):  # jede Wand schaut nach innen
        m = (w[i] + w[i + 1]) / 2
        flaeche(n, 'teile:schwarz', k[:, i:i + 2], (-m[0] * (abs(m[0]) > .38), -(m[1] - .74) * 9, 0))
    xs = np.linspace(-.394, .394, 9)
    flaeche(n, 'teile:waben', [[(x, y, hinten(x)) for x in xs] for y in (.667, .806)], (0, 0, 1), [[((x + .394) / .788, v) for x in xs] for v in (0, 1)])
    prof = np.array([(-.052, .0015), (-.010, .0032), (-.002, .0030), (.0015, .0012), (.0015, -.0012), (-.002, -.0030), (-.010, -.0032), (-.052, -.0015)])
    for i, y in enumerate(np.linspace(.690, .784, 5)):
        b = .389 if .7 < y < .78 else .376
        ringe = []
        for x in np.linspace(-b, b, 25):
            krumm = -.013 * np.exp(-((x + .19) / .05) ** 2) if i == 3 else -.004 * np.exp(-((x - .1) / .06) ** 2) if i == 1 else 0
            ringe.append([(x, y + krumm + v, zf(x) - .004 + krumm * .9 + u) for u, v in prof])
        n.loft('teile:chrom', ringe, True, 60)
    for x in np.linspace(-.33, .33, 11):
        n.kasten('teile:schwarz', (x, .737, zf(x) - .040), (.004, .128, .040), .001, n=1)
    # Plakette
    n.drehteil('teile:chrom', [(-.02, .0235), (.006, .0235), (.009, .0215), (.009, .019), (.006, .0185)], (0, .737, zf(0)), (0, 0, 1), 28)
    scheibe(n, 'teile:rot', np.array([0, .737, zf(0) + .0065]), .0187, .0187, (0, 1, 0), (0, 0, 1), 24)


def leuchtenrand(x):
    """Unter- und Oberkante des Leuchtenbands, außen spitz zulaufend"""
    t = weich(.738, .800, np.abs(x))
    return .6535 + .030 * t, .7475 - .024 * t


def rueckleuchten(n, tief):
    """Je Seite drei rote Kammern hinter geripptem Glas, innen die Rückfahrleuchte. tief(x, y) = Blech dahinter"""
    for s in (1, -1):
        for a, b, art in ((.036, .124, 'klarglas'), (.136, .342, 'rotglas'), (.352, .558, 'rotglas'), (.568, .792, 'rotglas')):
            mx, grund = (a + b) / 2, min(tief(s * x, y) for x in np.linspace(a, b, 7) for y in (.655, .68, .70, .72, .745)) - .003
            vorn = min(grund - .016, -2.492)
            nx = int((b - a) / .0125 * 5) + 1
            xs = np.linspace(a, b, nx)
            lo, hi = leuchtenrand(xs)
            P, G = [], []
            for t in np.linspace(0, 1, 13):
                y = lo + (hi - lo) * t
                e = np.minimum(np.minimum((xs - a), (b - xs)) / .010, np.minimum(t, 1 - t) * (hi - lo) / .010)  # Rand rund
                rund = np.sqrt(np.clip(1 - (1 - np.clip(e, 0, 1)) ** 2, 0, 1))
                rippe = .0013 * np.cos((xs - a) / .0125 * 2 * np.pi) * rund + .0011 * np.cos(t * 2 * np.pi * 3) * rund
                P.append(np.c_[s * xs, y, vorn + .004 - .010 * rund - rippe])
            flaeche(n, art, P, (0, 0, -1))
            for t in (0, .5, 1):
                G.append(np.c_[s * xs[::5], (lo + (hi - lo) * t)[::5], np.full(len(xs[::5]), grund)])
            flaeche(n, 'teile:reflektor', G, (0, 0, -1), [np.c_[np.linspace(0, 1, len(G[0])), np.full(len(G[0]), .5 + .46 * (t - .5))] for t in (0, .5, 1)])
            rand = np.vstack([np.c_[s * xs[::5], lo[::5]], np.c_[s * xs[::5], hi[::5]][::-1]])
            rand = np.vstack([rand, rand[:1]])
            n.rohr('teile:chrom', [(x, y, vorn + .0005) for x, y in rand], .0042, 6, False)
            for i in range(len(rand) - 1):
                m = (rand[i] + rand[i + 1]) / 2 - [s * mx, .7005]
                flaeche(n, 'teile:chrom', [[(*rand[i], grund), (*rand[i + 1], grund)], [(*rand[i], vorn + .002), (*rand[i + 1], vorn + .002)]], (-m[0], -m[1], 0))
            if art == 'rotglas':
                n.drehteil('lampen', [(0, .027), (.004, .025), (.008, .016), (.0095, 0)], (s * mx, .7005, grund - .0005), (0, 0, -1), 20, 80)
            else:
                n.drehteil('teile:chrom', [(0, .014), (.006, .012), (.009, 0)], (s * mx, .7005, grund - .0005), (0, 0, -1), 16, 80)
    g = tief(0, .70) - .004
    n.kasten('teile:schwarz', (0, .7005, g - .006), (.058, .094, .014), .003)
    n.drehteil('teile:chrom', [(0, .0165), (.005, .016), (.007, .013), (.005, .010), (.005, 0)], (0, .7005, g - .013), (0, 0, -1), 24)  # Schloss vom Kofferraum


def instrumente(n, chrom):
    """Vier Zifferblätter in die leeren Chromringe"""
    for i, x in enumerate((.229, .330, .431, .532)):
        t = wahl(chrom, kasten(chrom, (x - .055, .92, .40), (x + .055, 1.05, .47)))
        e = t['P'][np.unique(t['I'])]
        if len(e) < 8:
            continue
        m = (e.min(0) + e.max(0)) / 2
        a = np.linalg.svd(e - e.mean(0))[2][2]
        a = a * -np.sign(a[2])  # zum Fahrer
        scheibe(n, f'teile:uhr{i}', m + a * (((e - m) @ a).max() - .0015), .0415, .0415, (0, 1, 0), a, 32)


def scheibengummi(n, glas):
    """Dichtung entlang der Ränder aller Scheiben"""
    l, c = stuecke(glas)
    for k in range(c):
        I = glas['I'][l == k]
        _, w = np.unique(np.round(glas['P'] / 1e-4).astype(np.int64), axis=0, return_inverse=True)
        w = w.ravel()
        J, ort = w[I], {}
        for a, b in zip(w[I].ravel(), I.ravel()):
            ort[a] = glas['P'][b]
        zahl = {}
        for a, b in np.r_[J[:, [0, 1]], J[:, [1, 2]], J[:, [2, 0]]]:
            zahl[(min(a, b), max(a, b))] = zahl.get((min(a, b), max(a, b)), 0) + 1
        nach = {}
        for (a, b), z in zahl.items():
            if z == 1 and a != b:
                nach.setdefault(a, []).append(b), nach.setdefault(b, []).append(a)
        if not nach or any(len(v) != 2 for v in nach.values()):
            continue
        start = next(iter(nach))
        zug, vor = [start], None
        while True:
            q = [x for x in nach[zug[-1]] if x != vor]
            vor = zug[-1]
            if q[0] == start or len(zug) > 400:
                break
            zug.append(q[0])
        n.rohr('teile:gummi', [ort[a] for a in zug + [start]], .0065, 6, False)


def umbau(K, hoehe):
    """K: {Stoff: Netz} des Quellmodells → (K ohne die flachen Teile, {Teil: neue Netze}). hoehe(x, y) = z vom Heckblech"""
    K = dict(K)
    C, G, W, R = K['chrom'], K['glas'], K['lampen'], K['reifen']
    lampe = Netz('glas')
    for s in (1, -1):
        scheinwerfer(lampe, s * .7857, .7511, 2.206)
        scheinwerfer(lampe, s * .5963, .7511, 2.233)
    rueckleuchten(lampe, hoehe)
    rahmen = C['P'][np.unique(C['I'][kasten(C, (-.43, .655, 2.26), (.43, .815, 2.33)) & ~kasten(C, (-.43, .655, 2.255), (.43, .815, 2.302))])]
    bx, ax = np.polyfit(rahmen[:, 0] ** 2, rahmen[:, 2], 1)
    innen = Netz('karosse')
    grill(innen, lambda x: ax + bx * x * x)
    instrumente(innen, C)
    K['glas'] = wahl(G, ~kasten(G, (-1, .6, 2.15), (1, .9, 2.3)))
    scheibengummi(innen, K['glas'])
    # Blinker und Begrenzungsleuchten: geripptes Glas statt Dauerlicht
    band = kasten(W, (-.85, .6, -2.53), (.85, .8, -2.45))
    l, c = stuecke(W)
    blink = []
    for k in range(c):
        m = (l == k) & ~band
        if not m.any():
            continue
        t = wahl(W, m)
        e = t['P'][np.unique(t['I'])]
        lo, g = e.min(0), np.ptp(e, 0)
        quer = 0 if abs(e[:, 0].mean()) < .8 else 2
        u = (t['P'] - lo) / np.maximum(g, 1e-6)
        blink.append(dict(t, mat='teile', U=feld(u[:, [quer, 1]], 'rot' if e[:, 2].mean() < 0 else 'amber')))
    del K['lampen']
    raus = kasten(C, (-.88, .6585, 2.1), (.88, .8435, 2.235)) | kasten(C, (-.42, .665, 2.255), (.42, .8025, 2.302))
    m = R['P'][R['I']].mean(1)
    K['reifen'] = wahl(R, ~((np.abs(m[:, 0]) < .392) & (m[:, 1] > .676) & (m[:, 1] < .80) & (m[:, 2] > 2)))
    neu = dict(karosse=fertig(innen), glas=fertig(lampe) + blink)
    for s, name in ((-1, 'tuer_r'), (1, 'tuer_l')):  # Griff und Spiegel sitzen an der Tür und fallen mit ihr ab
        a, b = (-1.13, -.89) if s < 0 else (.89, 1.13)
        q = kasten(C, (a, .86, -.68), (b, .93, -.50)) | kasten(C, (a, .94, .25), (b, 1.06, .40))
        raus |= q
        n = Netz(name)
        scheibe(n, 'teile:spiegel', np.array([s * 1.035, 1.0145, .2605]), .066, .034, (0, 1, 0), (0, 0, -1), 32)
        w = np.linspace(0, 2 * np.pi, 33)
        n.rohr('teile:schwarz', [(s * 1.035 + .068 * np.cos(x), 1.0145 + .036 * np.sin(x), .261) for x in w], .0035, 6, False)
        n.drehteil('teile:chrom', [(0, .0115), (.005, .0112), (.007, .009), (.005, .007), (.005, 0)], (s * .938, .838, -.60), (s, .05, 0), 18)  # Türschloss
        neu[name] = [wahl(C, q)] + fertig(n)
    K['chrom'] = wahl(C, ~raus)
    return K, neu


def strahl(L):
    """hoehe(x, y): hinterster Punkt des Blechs an dieser Stelle"""
    A = L['P'][L['I']]
    A = A[A[..., 2].mean(1) < -2.3]
    a, b, c = A[:, 0], A[:, 1], A[:, 2]
    d = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1])
    d = np.where(np.abs(d) < 1e-12, 1e-12, d)

    def f(x, y):
        u = ((x - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (y - a[:, 1])) / d
        v = ((b[:, 0] - a[:, 0]) * (y - a[:, 1]) - (x - a[:, 0]) * (b[:, 1] - a[:, 1])) / d
        m = (u >= 0) & (v >= 0) & (u + v <= 1)
        return float((a[:, 2] + u * (b[:, 2] - a[:, 2]) + v * (c[:, 2] - a[:, 2]))[m].min()) if m.any() else -2.47
    return f


# ---------- Bogen der Anbauteile ----------
def atlas():
    yy, xx = np.mgrid[0:B, 0:B].astype(np.float32)
    F, H = np.full((B, B, 3), .08, np.float32), np.zeros((B, B), np.float32)
    rau, met, ao = np.full((B, B), .5, np.float32), np.zeros((B, B), np.float32), np.ones((B, B), np.float32)
    P = np.stack([xx / 256, yy / 256, np.zeros_like(xx)], -1)
    grob, fein = rausch(P, .5, 3, 4), rausch(P, .06, 9, 3)
    def leg(name, farbe, r, m, h=0.):
        x0, y0, x1, y1 = FELD[name]
        s = np.s_[y0:y1, x0:x1]
        F[s], rau[s], met[s] = farbe if np.ndim(farbe) < 3 else farbe[s], r if np.ndim(r) == 0 else r[s], m if np.ndim(m) == 0 else m[s]
        H[s] = h if np.ndim(h) == 0 else h[s]
        return s
    # Waben, 1 Zelle = 22 Punkte
    c, best = 22., np.full((B, B), 1e9, np.float32)
    for o in (0, 1):
        gx, gy = (xx - o * c / 2) / c, (yy - o * c * .866) / (c * 1.732)
        dx, dy = (gx - np.round(gx)) * c, (gy - np.round(gy)) * c * 1.732
        best = np.minimum(best, np.maximum(np.abs(dx), np.abs(dx) * .5 + np.abs(dy) * .866))
    steg = weich(c / 2 - 3.2, c / 2 - 1.6, best)
    leg('waben', np.array([.02, .019, .018]) + steg[..., None] * np.array([.30, .27, .23]) * (.6 + .6 * grob[..., None]), .55 + .3 * (1 - steg), .7 * steg, steg * 3)
    fleck = weich(.60, .72, grob * .6 + fein * .4)
    leg('chrom', np.array([.80, .79, .77]) * (.86 + .14 * grob[..., None]) * (1 - .55 * fleck[..., None]) + fleck[..., None] * np.array([.14, .07, .03]), .16 + .22 * fein + .4 * fleck, 1 - .7 * fleck, -fleck * .4)
    leg('schwarz', np.array([.105, .10, .095]) + .07 * grob[..., None], .55 + .3 * grob, 0., fein * .4)
    leg('gummi', np.array([.085, .082, .078]) + .09 * (grob[..., None] * fein[..., None]), .78 + .15 * grob, 0., fein * .5)
    def polar(name):
        x0, y0, x1, y1 = FELD[name]
        x, y = (xx - (x0 + x1) / 2) / ((x1 - x0) / 2 - 4), -(yy - (y0 + y1) / 2) / ((y1 - y0) / 2 - 4)
        return x, y, np.hypot(x, y), np.arctan2(x, y)
    _, _, r, w = polar('reflektor')
    leg('reflektor', np.array([.93, .92, .89]) * (.82 + .18 * r[..., None].clip(0, 1)) * (.93 + .07 * grob[..., None]), .09 + .10 * fein, 1., 1.1 * np.cos(w * 18) * weich(.15, .5, r))
    rippe = lambda p: np.cos(xx / p * 2 * np.pi) + .8 * np.cos(yy / p * 2 * np.pi)
    for name, f, p in (('amber', (.80, .33, .03), 18), ('rot', (.42, .025, .02), 18), ('weiss', (.80, .80, .77), 18)):
        leg(name, np.array(f) * (.72 + .13 * rippe(p)[..., None]) * (.85 + .2 * grob[..., None]), .12 + .25 * fein * grob, 0., rippe(p) * 1.3)
    leg('spiegel', np.array([.88, .90, .91]) * (.95 + .05 * grob[..., None]), .03 + .08 * weich(.55, .8, grob), 1.)
    # Zifferblätter: Tempo, Drehzahl, Öl, Tank
    for i, (was, zahlen, zeiger) in enumerate((('km/h', range(0, 241, 40), .36), ('x1000', range(0, 9), .22), ('OIL', (0, 2, 4, 6), .55), ('FUEL', ('E', '½', 'F'), .18))):
        q = 1024
        im = Image.new('RGB', (q, q), (16, 15, 14))
        z = ImageDraw.Draw(im)
        gross, klein = (ImageFont.truetype(studio.schrift('Bold'), g) for g in (104 if i != 0 else 88, 74))
        zahlen = list(zahlen)
        pos = lambda t, r: (q / 2 + r * q / 2 * np.sin(np.radians(-130 + 260 * t)), q / 2 - r * q / 2 * np.cos(np.radians(-130 + 260 * t)))
        teil = 5 if len(zahlen) < 9 else 4
        for k in range((len(zahlen) - 1) * teil + 1):
            t = k / ((len(zahlen) - 1) * teil)
            f = (222, 70, 34) if t > .84 and i < 2 else (236, 226, 196)
            z.line([pos(t, .95), pos(t, .80 if k % teil == 0 else .87)], f, 16 if k % teil == 0 else 8)
        for k, x in enumerate(zahlen):
            z.text(pos(k / (len(zahlen) - 1), .62), str(x), (236, 226, 196), gross, anchor='mm')
        z.text((q / 2, q * .76), was, (200, 190, 160), klein, anchor='mm')
        a, b = np.array(pos(zeiger, .84)), np.array(pos(zeiger, -.16))
        s = np.array([-(a - b)[1], (a - b)[0]]) / np.linalg.norm(a - b)
        z.polygon([tuple(a + s * 5), tuple(a - s * 5), tuple(b - s * 16), tuple(b + s * 16)], (240, 84, 30))
        z.ellipse([q / 2 - 62, q / 2 - 62, q / 2 + 62, q / 2 + 62], (44, 42, 40))
        voll = np.zeros((B, B, 3), np.float32)
        x0, y0, x1, y1 = FELD[f'uhr{i}']
        voll[y0:y1, x0:x1] = np.asarray(im.resize((256, 256), Image.LANCZOS), np.float32) / 255
        leg(f'uhr{i}', voll * (.9 + .1 * grob[..., None]) + .03 * grob[..., None], .42, 0.)
    gy, gx = np.gradient(H)
    N = np.stack([-gx, gy, np.ones_like(H) * 1.6], -1)
    N /= np.linalg.norm(N, axis=-1, keepdims=True)
    ab('muscle_teile', F, Image.fromarray(np.round((N * .5 + .5) * 255).astype(np.uint8)), ao, rau, met, B)


# ---------- Lack ----------
def spaltmass(L, p, weit=.05):
    """Abstand jedes Bildpunkts zur nächsten Fuge (scharfe Kehle im Blech: Türen, Haube, Kofferraumdeckel), höchstens weit Meter"""
    from scipy.spatial import cKDTree
    _, erst, w = np.unique(np.round(L['P'] / 2e-4).astype(np.int64), axis=0, return_index=True, return_inverse=True)
    O, I = L['P'][erst], w.ravel()[L['I']]
    F = np.cross(O[I[:, 1]] - O[I[:, 0]], O[I[:, 2]] - O[I[:, 0]])
    F /= np.linalg.norm(F, axis=1, keepdims=True) + 1e-20
    F *= np.sign((F * L['N'][L['I']].sum(1)).sum(1))[:, None]
    M, t = O[I].mean(1), np.tile(np.arange(len(I)), 3)
    E = np.sort(np.r_[I[:, [0, 1]], I[:, [1, 2]], I[:, [2, 0]]], 1)
    o = np.lexsort((E[:, 1], E[:, 0]))
    E, t = E[o], t[o]
    k = np.flatnonzero((E[1:] == E[:-1]).all(1))
    a, b, E = t[k], t[k + 1], E[k]
    kehle = ((F[a] * F[b]).sum(1) < .88) & (((M[b] - M[a]) * F[a]).sum(1) > 0) & (M[a][:, 1] > .25)
    E = E[kehle]
    q = np.linspace(0, 1, 60)[:, None, None]
    S = (O[E[:, 0]] * (1 - q) + O[E[:, 1]] * q).reshape(-1, 3)
    print(f'  Fugen: {np.linalg.norm(O[E[:, 1]] - O[E[:, 0]], axis=1).sum():.1f} m')
    d, _ = cKDTree(S).query(p.reshape(-1, 3), distance_upper_bound=weit, workers=2)
    return np.minimum(d, weit).reshape(p.shape[:2]).astype(np.float32)


def lack(teile, farbe, normal, ao, rauh, metall, regler, g):
    """Alterung des fertig bemalten Lacks: Rost an Kanten, Fugen und unten, Läufer, Staub, Kratzer. teile = Teile wie in glb.py (ohne Räder)"""
    import veredeln
    def png(a):
        b = io.BytesIO()
        (a if isinstance(a, Image.Image) else Image.fromarray(np.round(np.clip(a, 0, 1) * 255).astype(np.uint8))).save(b, 'PNG', compress_level=1)
        return b.getvalue()
    netze = []
    for t in teile:
        n = Netz(t['name'])
        for q in t['netze']:
            if len(q['I']) and q['mat'] not in ('klarglas', 'rotglas', 'glas', 'lampen'):
                n.teile.setdefault(q['mat'], []).append((q['P'], q['N'], np.c_[q['U'][:, 0], 1 - q['U'][:, 1]], q['I']))
        if n.teile:
            netze.append(n)
    b = veredeln.bilder(netze, regler, g, 13, dict(lack=dict(art='lack')), None, dict(lack=dict(farbe=png(farbe), normal=png(normal), arm=png(np.stack([ao, rauh, metall], -1)))), ['lack'], staubfarbe='#a08a6c', rostfarbe='#6a3519')
    b = b.get('lack', b)
    f, m = b['farbe'].astype(np.float32) / 255, b['maske'].astype(np.float32) / 255
    ab('muscle_lack', f, Image.fromarray(b['normal'][..., :3]), m[..., 1], 1 - m[..., 3], m[..., 0])
