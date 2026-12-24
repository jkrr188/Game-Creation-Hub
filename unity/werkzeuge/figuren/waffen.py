"""Waffen in den Händen der Gegner und der Schild: eigenes Netz je Waffe, ein gemeinsames Texturblatt.
Ursprung = Pistolengriff, Lauf nach +Z, Maße wie src/kit/foot/figur.js (WAFFEN, SCHILD). Knoten „muendung“, „vorn“, „magazin“."""
import math
import sys
import numpy as np
from baukasten import Blatt, Teil, hexf, kratzer, quader, rausch, rohr, schale, schrift, stempel, stufe
from figuren import ZIEL, Figur, aufdruck, dreh, hart, leucht
from grund import Glb
from typen import DUNKEL, HELL, NAME, _glasmal

STAHL, KUNST = '#2b2e33', '#191b1f'
METALL = hart(STAHL, .36, .8, staub=.12, met=.85)
POLY = hart(KUNST, .62, .55, staub=.2)
GUMMI = hart('#101113', .85, .1, staub=.25)


def riffel(q):
    q.hoehe += np.sin(q.v * 2 * np.pi / .0042) * .0006


GRIFF = hart(KUNST, .75, .35, staub=.2, mehr=riffel)


def schlitze(q):
    x, y = (q.u % .024) - .012, q.v - (q.lo[1] + q.hi[1]) / 2
    s = stufe(.0045, .0035, np.abs(x)) * stufe(.011, .009, np.abs(y))
    q.hoehe -= s * .003
    q.farbe = q.farbe * (1 - .5 * s[:, None])


KUEHL = hart(KUNST, .55, .7, staub=.2, mehr=schlitze)


class Waffe:
    def __init__(self, name):
        self.name, self.teile, self.nr = name, [], 0

    def _dazu(self, v, f, uv, fuv, mal, karte):
        self.nr += 1
        t = Teil(f'{self.name}_{self.nr}', v, f, uv, fuv, np.zeros((len(v), 1)), mal, 1.0, karte or f'{self.name}_{self.nr}')
        t.n = Figur.glatt(t)
        self.teile.append(t)

    def k(self, g, m, mal=POLY, w=0, fase=.003, karte=None):
        self._dazu(*quader(m, g, dreh([1, 0, 0], w) if w else None, fase), mal, karte)

    def r(self, a, b, r0, mal=METALL, r1=None, seg=14, st=None, karte=None):
        self._dazu(*rohr(a, b, r0, r1, seg, True, st), mal, karte)

    def griff(self):
        self.k((.030, .098, .044), (0, -.052, -.014), GRIFF, .28, .008)
        self.k((.008, .006, .050), (0, -.036, .040), METALL, 0, .002)   # Abzugsbügel
        self.k((.008, .034, .005), (0, -.020, .064), METALL, 0, .002)
        self.k((.006, .022, .006), (0, -.018, .040), METALL, .3, .002)

    def visier(self, z=.05):
        self.k((.036, .014, .070), (0, .074, z), METALL, 0, .003)
        self.r((0, .098, z - .030), (0, .098, z + .032), .020, METALL, st=[(0, .0205), (.12, .0215), (.2, .019), (.8, .019), (.88, .0215), (1, .0205)])
        self.r((0, .098, z + .0325), (0, .098, z + .0335), .0165, _glasmal('#5a2018'))
        self.r((0, .098, z - .0315), (0, .098, z - .0305), .0165, _glasmal('#20303a'))

    def schiene(self, z0, z1, y=.0655, b=.022):
        n = int((z1 - z0) / .02)
        self.k((b * .75, .006, z1 - z0), (0, y, (z0 + z1) / 2), METALL, 0, .001)
        for i in range(n):
            self.k((b, .005, .011), (0, y + .004, z0 + (i + .5) * (z1 - z0) / n), METALL, 0, .0012, karte='schiene')


def gewehr():
    w = Waffe('gewehr')
    w.k((.040, .046, .215), (0, .036, .035), METALL, 0, .006)
    w.k((.036, .034, .150), (0, .004, .050), POLY, 0, .006)
    w.griff()
    w.schiene(-.06, .36)
    w.k((.044, .050, .230), (0, .030, .255), KUEHL, 0, .010)
    w.r((0, .028, .36), (0, .028, .52), .0095)
    w.r((0, .028, .505), (0, .028, .56), .014, st=[(0, .011), (.1, .014), (.9, .014), (1, .012)])
    w.k((.018, .040, .018), (0, .048, .385), METALL, 0, .003)
    w.k((.026, .090, .056), (0, -.045, .098), POLY, -.10, .005)
    w.k((.026, .085, .054), (0, -.122, .115), POLY, -.28, .005)
    w.k((.010, .012, .050), (.024, .046, .02), METALL, 0, .003)   # Verschlussfenster
    w.r((0, .030, -.06), (0, .030, -.20), .0135)
    w.k((.036, .052, .110), (0, .018, -.165), POLY, 0, .010)
    w.k((.038, .112, .040), (0, .000, -.232), POLY, .06, .010)
    w.k((.036, .108, .010), (0, .000, -.256), GUMMI, .06, .004)
    w.visier()
    w.k((.026, .024, .050), (.032, .030, .30), POLY, 0, .004)      # Lampe
    w.r((.032, .030, .325), (.032, .030, .345), .011, METALL)
    return w, (0, .028, .565), (0, -.004, .235), (0, -.115, .112)


def mp():
    w = Waffe('mp')
    w.k((.040, .066, .230), (0, .026, .030), METALL, 0, .008)
    w.griff()
    w.schiene(-.07, .20)
    w.k((.030, .180, .038), (0, -.078, .105), POLY, -.10, .005)
    w.r((0, .028, .14), (0, .028, .31), .0205, KUEHL)
    w.k((.034, .022, .110), (0, .000, .200), POLY, 0, .006)
    w.r((0, .028, .30), (0, .028, .38), .0125, st=[(0, .0095), (.35, .0095), (.4, .0135), (1, .0125)])
    w.k((.012, .012, .200), (.017, .034, -.165), METALL, 0, .003, karte='mpschaft')
    w.k((.012, .012, .200), (-.017, .034, -.165), METALL, 0, .003, karte='mpschaft')
    w.k((.040, .092, .016), (0, .012, -.262), GUMMI, 0, .005)
    w.visier(.03)
    return w, (0, .028, .385), (0, -.010, .185), (0, -.095, .108)


def mg():
    w = Waffe('mg')
    w.k((.062, .078, .280), (0, .024, .030), METALL, 0, .008)
    w.k((.066, .024, .190), (0, .068, .045), METALL, 0, .006)
    w.griff()
    w.k((.060, .054, .200), (0, .026, .250), KUEHL, 0, .010)
    w.r((0, .028, .34), (0, .028, .64), .016, st=[(0, .019), (.08, .019), (.1, .016), (.45, .016), (.47, .019), (.53, .019), (.55, .015), (1, .014)])
    w.r((0, .028, .625), (0, .028, .685), .017, st=[(0, .015), (.2, .018), (.85, .018), (1, .021)])
    w.r((0, -.002, .34), (0, -.002, .52), .0095)
    for s in (1, -1):
        w.r((.014 * s, -.004, .55), (.026 * s, -.034, .36), .0062, seg=8, karte='mgbein')
    w.k((.105, .125, .130), (.018, -.085, .095), hart('#30352a', .7, .8, staub=.3), 0, .010)
    w.k((.034, .020, .080), (.040, -.010, .080), hart('#8a6a2c', .35, .4, met=.8), .0, .004)   # Gurt
    w.k((.040, .060, .130), (0, .012, -.170), POLY, 0, .010)
    w.k((.042, .125, .050), (0, -.006, -.250), POLY, .05, .012)
    w.k((.040, .120, .010), (0, -.006, -.280), GUMMI, .05, .004)
    w.r((0, .110, .02), (0, .110, .14), .010, POLY)
    w.k((.014, .030, .016), (0, .092, .03), METALL)
    w.k((.014, .030, .016), (0, .092, .13), METALL)
    return w, (0, .028, .69), (0, -.006, .245), (.018, -.12, .095)


def langgewehr():
    w = Waffe('langgewehr')
    w.k((.042, .048, .300), (0, .032, .040), METALL, 0, .007)
    w.k((.040, .036, .420), (0, .000, .110), hart('#3b4148', .6, .8, staub=.25), 0, .010)
    w.griff()
    w.r((0, .030, .19), (0, .030, .80), .0125, st=[(0, .0165), (.35, .0135), (1, .0115)])
    w.r((0, .030, .79), (0, .030, .915), .020, hart('#1b1d20', .5, .6, met=.5), st=[(0, .012), (.05, .019), (.95, .019), (1, .017)])
    w.k((.028, .062, .074), (0, -.042, .105), POLY, 0, .006)
    w.schiene(-.08, .20)
    glas = _glasmal('#7a2416')
    w.r((0, .112, -.10), (0, .112, .20), .017, hart('#16181b', .45, .6, met=.4), seg=18, st=[(0, .0215), (.18, .0215), (.24, .0155), (.62, .0155), (.74, .0275), (1, .0285)])
    w.r((0, .112, .2005), (0, .112, .2018), .0245, glas, seg=18)
    w.r((0, .112, -.1018), (0, .112, -.1005), .018, _glasmal('#20303a'))
    w.r((0, .120, .035), (0, .142, .035), .012, METALL)
    for z in (-.03, .085):
        w.k((.026, .036, .016), (0, .088, z), METALL, 0, .003, karte='ring')
    w.k((.036, .046, .180), (0, .008, -.180), hart('#3b4148', .6, .8, staub=.25), 0, .010)
    w.k((.034, .030, .110), (0, .046, -.175), GUMMI, 0, .010)
    w.k((.038, .122, .040), (0, -.012, -.280), hart('#3b4148', .6, .8, staub=.25), 0, .012)
    w.k((.036, .118, .012), (0, -.012, -.305), GUMMI, 0, .004)
    for s in (1, -1):
        w.r((.016 * s, -.012, .50), (.030 * s, -.030, .30), .0058, seg=8, karte='lgbein')
    w.k((.040, .020, .030), (0, .004, .505), METALL, 0, .004)
    return w, (0, .030, .92), (0, -.024, .255), (0, -.055, .105)


def pistole():
    w = Waffe('pistole')
    w.k((.030, .098, .042), (0, -.050, -.012), GRIFF, .24, .007)
    w.k((.028, .034, .190), (0, .036, .066), METALL, 0, .005)
    w.k((.026, .022, .150), (0, .008, .062), POLY, 0, .005)
    w.k((.008, .006, .046), (0, -.030, .040), POLY, 0, .002)
    w.k((.008, .030, .005), (0, -.014, .062), POLY, 0, .002)
    w.r((0, .038, .158), (0, .038, .170), .0085)
    w.k((.004, .008, .008), (0, .056, .152), METALL, 0, .001)
    w.k((.016, .008, .008), (0, .056, -.022), METALL, 0, .001)
    return w, (0, .038, .175), (0, -.050, -.005), (0, -.09, -.02)


def schild():
    """Gewölbt, 60 × 124 cm, Sichtfenster oben, Aufschrift, Warnstreifen; Ursprung = Griff in der Mitte"""
    w = Waffe('schild')
    h, b = .62, .30

    def tief(x):
        return -x * x * 1.1
    ys = np.linspace(-h + .010, h - .010, 24)
    xs = np.linspace(-1, 1, 15)
    P = np.array([[(x * (b - .010) * (1 - .14 * max(0, abs(y) - h + .09) / .09), y, tief(x * b)) for x in xs] for y in ys])

    def vorn(q):
        m = (q.lo + q.hi) / 2
        x, y = q.u - m[0], q.v - m[1]
        q.farbe[:] = hexf('#36527f')
        # Schraffe
        for y0, y1 in ((-.06, .03), (-h + .08, -h + .14)):
            s = (y > y0) & (y < y1)
            z = ((x + y) % .11) < .055
            q.farbe[s & z] = hexf('#d9e34e')
            q.farbe[s & ~z] = hexf('#15181f')
            q.leucht[s & z] = .05
            q.hoehe += s * .0008
        aufdruck(q, NAME, (m[0], m[1] + .185), (.52, .128), DUNKEL, HELL)
        # Fenster als vertiefte, spiegelnde Scheibe
        f = np.maximum(np.abs(x) / .205, np.abs(y - (h - .17)) / .082)
        glas = f < 1
        lauf = np.clip((y - (h - .25)) / .16, 0, 1)
        q.farbe[glas] = (np.array([.10, .14, .17]) * (1 - lauf[:, None]) + np.array([.30, .38, .44]) * lauf[:, None])[glas]
        q.hoehe -= glas * .003
        rahmen = (f >= 1) & (f < 1.10)
        q.farbe[rahmen] = hexf('#11151b')
        q.hoehe += rahmen * .003
        # Sicke rundum, Nieten, Einschläge
        r = np.maximum(np.abs(x) - (b - .03), np.abs(y) - (h - .03))
        q.hoehe -= stufe(.006, .002, np.abs(r)) * .002
        n = stufe(.007, .0055, np.hypot(np.abs(np.abs(x) - .245), ((y + .55) % .22) - .11))
        q.hoehe += n * .002
        q.rau[:] = np.where(glas, .10, .42)
        rr = np.random.default_rng(5)
        for _ in range(7):
            cx, cy = rr.uniform(-.24, .24), rr.uniform(-.55, .3)
            d = np.hypot(x - cx, y - cy)
            q.hoehe -= stufe(.010, .0, d) * .003
            k_ = stufe(.011, .006, d)[:, None]
            q.farbe = q.farbe * (1 - k_) + np.array([.42, .43, .44]) * k_
    v, f, uv = schale(P, .012, .006)
    w._dazu(v, f, uv, f, hart('#36527f', .42, 1.0, staub=.5, mehr=vorn), None)
    R = P[:, ::-1] - [0, 0, .012]
    v, f, uv = schale(R, .002, .004)

    def hinten(q):
        m = (q.lo + q.hi) / 2
        x, y = q.u - m[0], q.v - m[1]
        g = np.maximum(np.abs(x) / .205, np.abs(y - (h - .17)) / .082) < 1
        q.farbe[g] = [.22, .28, .32]
        q.rau[g] = .15
        p = np.maximum(np.abs(x) / .12, np.abs(y - .02) / .16) < 1
        q.farbe[p] = [.06, .065, .07]
        q.rau[p] = .9
        q.hoehe += p * .004
    w._dazu(v, f, uv, f, hart('#1d2430', .6, .6, staub=.4, mehr=hinten), None)
    for s in (1, -1):
        w.k((.018, .160, .014), (.055 * s, .02, -.055), GUMMI, 0, .005, karte='schildgriff')
        for y in (-.05, .09):
            w.k((.018, .018, .042), (.055 * s, y, -.034), METALL, 0, .003, karte='schildsteg')
    return w, (0, 0, 0), (0, .02, -.055), (0, 0, 0)


def main():
    alle = [f() for f in (gewehr, mp, mg, langgewehr, pistole, schild)]
    klein = '--klein' in sys.argv
    g = 1024 if klein else 2048
    # Jede Waffe weit weg von den anderen, sonst verschatten sie sich
    for i, (w, *_ ) in enumerate(alle):
        for t in w.teile:
            t.v = t.v + [i * 3.0, 3, 0]  # hoch über dem Boden, sonst malt altern() Straßenstaub
    teile = [t for w, *_ in alle for t in w.teile]
    B = Blatt(teile, g, dichte_max=1400)
    B.raster()
    B.verdecke(zelle=.004, vorsprung=.006)
    B.male()
    B.karten(ZIEL, 'waffen')
    G = Glb()
    for i, (w, m, v, mag) in enumerate(alle):
        P, N, U, F, o = [], [], [], [], 0
        for t in w.teile:
            e, k = np.unique(np.stack([t.f.ravel(), t.fuv.ravel()], 1), axis=0, return_inverse=True)
            P.append(t.v[e[:, 0]] - [i * 3.0, 3, 0]), N.append(t.n[e[:, 0]]), U.append(t.blatt[e[:, 1]] / g), F.append(k.reshape(-1, 3) + o)
            o += len(e)
        P, N, U, F = (np.concatenate(x) for x in (P, N, U, F))
        G.j['meshes'].append(dict(name=w.name, primitives=[dict(attributes=dict(POSITION=G.feld(P.astype('<f4'), 'VEC3', True), NORMAL=G.feld(N.astype('<f4'), 'VEC3'), TEXCOORD_0=G.feld(U.astype('<f4'), 'VEC2')),
                                                                 indices=G.feld(F.astype('<u4').ravel(), 'SCALAR'), material=G.material('waffen'))]))
        k = G.knoten(w.name, None, mesh=len(G.j['meshes']) - 1)
        G.knoten('muendung', k, m), G.knoten('vorn', k, v), G.knoten('magazin', k, mag)
        print(w.name, len(F), 'Dreiecke')
    G.schreibe(f'{ZIEL}/waffen.glb')
    print('Dichte', round(B.dichte))


if __name__ == '__main__':
    main()
