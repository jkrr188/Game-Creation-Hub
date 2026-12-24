"""Die Infizierten der Funkinsel (Nachtflut): drei Körper, je drei Farb- und Kleidungsvarianten auf demselben Netz.
Aufruf: ARA3D=<ara3d-data>/assets python3 infizierte.py [infiziert laeufer brocken] [--klein]
        dann MESHOPT=<meshopt_simplifier.js> node stufen.mjs <Ziel>/<typ>.glb 14000 4200 1100
Schreibt nach Basis/Figuren/Modelle/Infizierte: <typ>.glb, <typ>_{normal,orm,leucht}.jpg und <typ>_{a,b,c}_farbe.jpg.
Körper, Kleidung und Haut: MakeHuman (CC0). Zurückhaltend: fahle Haut, Risse, Nässe und Schlick, wenig altes Blut."""
import math
import os
import sys
import time
import numpy as np
from PIL import Image, ImageFilter
import figuren
from baue import rahmen, sammle
from baukasten import Bild, Blatt, hexf, rausch, stufe
from figuren import ELTERN, GW, NAMEN, NR, Figur, altern, dreiecke
from grund import BASIS, Glb, kleide, normalen

ZIEL = os.path.join(figuren.ZIEL, 'Infizierte')

TYPEN = {
    # Inselbewohner: gestreiftes Hemd, Jeans
    'infiziert': dict(bau=dict(muskel=.42, gewicht=.30, alter=.55, gross=1.0), kleidung='outfit_male_casualsuit03', risse=.62, nass=.80, varianten=[
        dict(oben='#7a7668', unten='#3c434a', haut='#aeb6a8', haar='#3a342c', kurzhaar=.85, stiefel='#2b221a', saat=1, streifen=1),
        dict(oben='#4d5a5e', unten='#51493c', haut='#a9b0ae', haar='#6b675d', kurzhaar=.6, stiefel='#1f1e1c', saat=5, streifen=.35),
        dict(oben='#6b5548', unten='#2d3136', haut='#b6b09c', haar='#1f1a16', kurzhaar=1, stiefel='#33291e', saat=9, streifen=.8)]),
    # Läufer: ausgezehrt, T-Shirt, bloße Arme
    'laeufer': dict(bau=dict(muskel=.46, gewicht=.02, alter=.22, gross=.985), kleidung='outfit_male_casualsuit04', risse=.55, nass=.55, varianten=[
        dict(oben='#83867d', unten='#34393f', haut='#a7b2aa', haar='#241d18', kurzhaar=.95, stiefel='#22201e', saat=2, streifen=0),
        dict(oben='#3f4c46', unten='#4a4438', haut='#b3b0a2', haar='#4a3b2a', kurzhaar=1, stiefel='#2e251c', saat=6, streifen=0),
        dict(oben='#6d4c3e', unten='#2b2e33', haut='#a3aca9', haar='#15120f', kurzhaar=.8, stiefel='#1c1b1a', saat=11, streifen=0)]),
    # Brocken: Hafenarbeiter, massig, Latzhose
    'brocken': dict(bau=dict(muskel=.85, gewicht=.92, alter=.5, gross=1.03), kleidung='outfit_male_worksuit01', risse=.60, nass=.95, varianten=[
        dict(oben='#8a8676', unten='#3e4c57', haut='#a5ada0', haar='#4c463c', kurzhaar=.5, stiefel='#2a231b', saat=3, streifen=0),
        dict(oben='#5d5a50', unten='#6c5a30', haut='#aeb0a6', haar='#2a241d', kurzhaar=.7, stiefel='#201f1d', saat=7, streifen=0),
        dict(oben='#45504f', unten='#4a4238', haut='#b0a898', haar='#7a756a', kurzhaar=.35, stiefel='#2f261c', saat=13, streifen=0)]),
}


def weich_bild(name):
    """Stark geglättete Fassung einer Quelltextur"""
    q = Bild(name)
    if name + '~' not in Bild.lager:
        o = object.__new__(Bild)
        o.a = np.asarray(Image.fromarray((q.a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(q.a.shape[0] / 70)), np.float32) / 255
        Bild.lager[name + '~'] = o
    return Bild.lager[name + '~']


class Infizierter(Figur):
    def __init__(self, typ, d):
        self.d, self.name_ = d, typ
        self.wahl(0)
        alt = figuren.kleide
        figuren.kleide = lambda p, datei: alt(p, datei.replace('outfit_male_casualsuit01', d['kleidung']))
        try:
            super().__init__('infiziert', self.k)
        finally:
            figuren.kleide = alt

    def wahl(self, i):
        """Variante i: nur Farben und Startwert, Netz und Risse bleiben"""
        v = self.d['varianten'][i]
        self.v = v
        self.k = dict(self.d['bau'], nackte_haende=True, haut='skin_old_caucasian_male.jpg', haar=v['haar'], kurzhaar=v['kurzhaar'], stiefel=v['stiefel'], bart=.5)

    def koerper(self):
        super().koerper()
        # Arme, die nicht im Ärmel stecken
        B, U = BASIS['faceVerts'].reshape(-1, 4).astype(int), BASIS['faceUVs'].reshape(-1, 4).astype(int)
        uv = BASIS['uvs'].reshape(-1, 2).astype(float)
        weg = np.zeros(len(self.p), bool)
        weg[self.anzug['weg']] = True
        echt = (B.max(1) < 13380) & ~weg[B].all(1)
        x = 0
        for s in 'LR':
            arm = GW[B][:, :, [NR['oberarm' + s], NR['unterarm' + s], NR['hand' + s]]].sum(2)
            hand = (GW[B][:, :, NR['hand' + s]] > .35).all(1)
            f = echt & (arm > .5).all(1) & ~hand
            if f.sum() < 40:
                continue
            q = uv[U[f]].reshape(-1, 2)
            lo, hi = q.min(0), q.max(0)
            b = int(500 * (hi[0] - lo[0]) / max(hi[0] - lo[0], hi[1] - lo[1]))
            h = int(500 * (hi[1] - lo[1]) / max(hi[0] - lo[0], hi[1] - lo[1]))
            self._koerperteil('arm' + s, self.p, B[f], uv, U[f], GW, self.mal_hand, (4 + x, 1540, b, h, lo[0], lo[1], hi[0], hi[1]))
            x += b + 12
        # Hals und Ausschnitt: alles Freie oberhalb der Brust, das noch zu keinem Teil gehört
        kopf = set(map(tuple, self._kopfvierecke(B, U, uv)))
        oben = echt & (GW[B][:, :, [NR['hals'], NR['brust'], NR['schulterL'], NR['schulterR'], NR['kopf']]].sum(2) > .6).all(1) & (self.p[B][..., 1].min(1) > self.gelenke['brust'][1] - .05)
        f = oben & np.array([tuple(q) not in kopf for q in B]) & (uv[U].mean(1)[:, 0] < .69)
        if f.any():
            q = uv[U[f]].reshape(-1, 2)
            lo, hi = q.min(0), q.max(0)
            self._koerperteil('hals', self.p, B[f], uv, U[f], GW, self.mal_hals, (1060, 1545, 470, 470, lo[0], lo[1], hi[0], hi[1]))

    def _kopfvierecke(self, B, U, uv):
        m = uv[U].mean(1)
        return B[(m[:, 0] > .69) & (m[:, 1] > .13) & (m[:, 1] < .87)]

    def mal_hals(self, q):
        self.haut(q, Bild('skin_old_caucasian_male_bare.jpg').hol(q.u, q.v))

    # ---------- Malen ----------
    def haut(self, q, bild=None):
        """Fahl, fleckig, bläulich an den Rändern; feine Adern nur stellenweise"""
        c = Bild(self.k['haut']).hol(q.u, q.v) if bild is None else bild
        hell = (c @ np.array([.3, .59, .11]))[:, None]
        c = (c * .42 + hell * .58) * hexf(self.v['haut']) * 1.12
        s = self.v['saat']
        fleck = stufe(.50, .72, rausch(q.p + s, .07, 3))[:, None]
        c = c * (1 - fleck * [.24, .30, .20])
        rot = stufe(.58, .74, rausch(q.p * [1, .7, 1] + 3 * s, .045, 3))[:, None]
        c = c * (1 - rot * [.10, .25, .22])
        a = rausch(q.p + 7.3, .016, 2)
        ader = stufe(.030, .004, np.abs(a - .5)) * stufe(.54, .70, rausch(q.p + 1.7 * s, .06, 2))
        q.farbe = c * (1 - ader[:, None] * [.32, .22, .16])
        q.rau[:] = .50 + .14 * fleck[:, 0]
        q.hoehe += (rausch(q.p, .0035, 2) - .5) * .00035 + ader * .0004
        self.dreck(q, .5)

    def dreck(self, q, k):
        """Nasser Schlick von unten, dunkle Schlieren; darunter glänzt der Stoff"""
        n = rausch(q.p * [1, .5, 1] + self.v['saat'], .16, 3)
        s = stufe(.52, .74, n + stufe(.7, .0, q.p[:, 1]) * .30) * k
        q.farbe = q.farbe * (1 - s[:, None]) + np.array([.125, .118, .092]) * s[:, None]
        q.rau = np.clip(q.rau - s * .22, .2, 1)

    def altblut(self, q, maske):
        q.farbe = q.farbe * (1 - maske[:, None]) + np.array([.105, .040, .030]) * maske[:, None]
        q.rau = q.rau - maske * .12

    def mal_kopf(self, q):
        k = self.k
        typ, self.typ = self.typ, 'maske'
        super().mal_kopf(q)      # Haare, Brauen, Bartschatten
        self.typ = typ
        farbig = q.farbe.copy()
        roh = Bild(k['haut']).hol(q.u, q.v)
        haar = np.clip(1 - (farbig.sum(1) / np.maximum(roh.sum(1), .05)), 0, 1)
        self.haut(q)
        y = q.p[:, 1] - self.augenhoehe
        haar = np.maximum(haar, stufe(.062, .088, y) * k['kurzhaar'] * (.55 + .45 * rausch(q.p, .010, 2)))  # Scheitel nicht kahl lassen
        a = stufe(.25, .75, haar)[:, None]
        q.farbe = q.farbe * (1 - a * .9) + hexf(k['haar']) * a * .9
        y, z = q.p[:, 1] - self.augenhoehe, q.p[:, 2] - self.gelenke['kopf'][2]
        x = np.abs(q.p[:, 0])
        vorn = stufe(.02, .05, z)
        hoehle = stufe(.036, .008, np.hypot((y + .004) * 1.15, x - .032)) * vorn
        q.farbe = q.farbe * (1 - hoehle[:, None] * [.58, .68, .60])
        wange = stufe(.030, .008, np.hypot((y + .048) * .8, x - .043)) * vorn
        q.farbe = q.farbe * (1 - wange[:, None] * [.30, .34, .28])
        mund = stufe(.030, .010, np.hypot((y + .072) * 1.5, x * .8)) * vorn
        q.farbe = q.farbe * (1 - mund[:, None] * [.38, .50, .46])
        tropf = stufe(-.066, -.080, y) * stufe(.030, .012, x + (rausch(q.p + self.v['saat'], .02, 2) - .5) * .03) * stufe(.05, .08, z) * stufe(.42, .60, rausch(q.p * [1, .25, 1] + self.v['saat'], .016, 2))
        self.altblut(q, tropf * .75)

    def mal_hand(self, q):
        self.haut(q)
        # Fingerspitzen und Knöchel dunkel, Kratzer am Unterarm
        n = stufe(.60, .72, rausch(q.p * [1, .4, 1] + self.v['saat'], .03, 3))
        self.altblut(q, n * .5)

    def mal_anzug(self, q):
        d, v = self.d, self.v
        name = d['kleidung']
        b = Bild(name + '.jpg').hol(q.u, q.v)
        n = Bild(name + '_normal.jpg').hol(q.u, q.v) * 2 - 1
        q.nq = n[:, :2] / np.maximum(n[:, 2:3], .3) * 1.1
        hell = b @ np.array([.3, .59, .11])
        g = self.gross
        if name.endswith('worksuit01'):
            hose = (b[:, 2] > b[:, 0] * 1.12) | (hell < .35)
        elif name.endswith('casualsuit04'):
            hose = q.v < .588
        else:       # Jeans ist blau, das Hemd nicht: weich gelesen, damit helle Stellen nicht springen
            w = weich_bild(name + '.jpg').hol(q.u, q.v)
            hose = w[:, 2] > w[:, 0] * 1.22 + .02
        muster = np.clip(hell / max(np.median(hell[~hose]), .05), .35, 1.9)
        if name.endswith('casualsuit04'):
            muster = np.ones(len(hell))     # Aufdruck des Musterhemds weglassen
        if name.endswith('worksuit01'):
            muster = .85 + .15 * muster
        muster = 1 + (muster - 1) * (.55 * v['streifen'] if v['streifen'] else 0)
        jeans = np.clip(hell / np.median(hell[hose]), .45, 1.7) ** .8
        oben, unten = hexf(v['oben']) * .62, hexf(v['unten']) * .72
        q.farbe = np.where(hose[:, None], unten * jeans[:, None], oben * muster[:, None])
        q.rau[:] = .88
        falte = rausch(q.p * [1, .5, 1], .05, 3)
        q.farbe = q.farbe * (.70 + .60 * falte)[:, None] * (.72 + .56 * rausch(q.p + v['saat'], .30, 4))[:, None]
        q.hoehe += (falte - .5) * .004
        # verblichen und verdreckt
        aus = stufe(.45, .7, rausch(q.p + 2.2, .22, 3))[:, None]
        q.farbe = q.farbe * (1 - aus * .30) + q.farbe.mean(1, keepdims=True) * aus * .30
        # Risse: schmale, ausgefranste Schlitze, gehäuft an Knien, Ellbogen, Schulter und Säumen; darunter Haut im Schatten
        ge = self.gelenke
        nah = np.zeros(len(q.u))
        for o in ('unterschenkelL', 'unterschenkelR', 'unterarmL', 'unterarmR', 'oberarmR', 'bauch'):
            nah = np.maximum(nah, stufe(.19, .04, np.linalg.norm(q.p - ge[o], axis=1)) * (.13 if o != 'bauch' else .06))
        saum = stufe(.36, .25, q.p[:, 1] / g) * .13
        fein = rausch(q.p + .7, .011, 2) - .5
        r = rausch(q.p * [1, .30, 1] + 4.4, .036, 2) + (rausch(q.p + 1.1, .16, 2) - .5) * .45 + nah + saum + fein * .16
        s0 = d['risse'] + .205
        riss = stufe(s0, s0 + .012, r)
        rand = stufe(s0 - .045, s0, r) * (1 - riss)
        faden = .6 + .8 * (np.sin(q.u * 2 * np.pi * 700) * .5 + .5)
        q.farbe = q.farbe * (1 - rand[:, None] * .22) + rand[:, None] * .05 * faden[:, None]
        haut = hexf(v['haut']) * .40 * (.7 + .5 * rausch(q.p, .03, 2))[:, None]
        q.farbe = q.farbe * (1 - riss[:, None]) + haut * riss[:, None]
        q.hoehe += rand * .0007 - riss * .0012
        q.nq = q.nq * (1 - riss[:, None] * .7)
        # ein alter Fleck je Variante, an wechselnder Stelle
        zufall = np.random.default_rng(v['saat'])
        w = zufall.random() * 6.28
        ort = ge['brust'] * .5 + ge['bauch'] * .5 + [math.sin(w) * .15, -.02 + .16 * zufall.random(), math.cos(w) * .13]
        ab = np.linalg.norm((q.p - ort) * [1, .62, 1], axis=1) + (rausch(q.p * [1, .4, 1] + v['saat'], .05, 3) - .5) * .16
        self.altblut(q, stufe(.10, .055, ab) * .82)
        # aus dem Meer: bis zu einer unruhigen Linie nass und dunkel
        nass = stufe(d['nass'] + .10, d['nass'] - .06, q.p[:, 1] + (rausch(q.p + v['saat'], .18, 2) - .5) * .35)
        q.farbe = q.farbe * (1 - nass[:, None] * .34)
        q.rau = q.rau - nass * .20
        self.dreck(q, .85)

    def mal_stiefel(self, q):
        super().mal_stiefel(q)
        q.rau = q.rau - .15
        self.dreck(q, .9)

    def mal_auge(self, q):
        q.farbe = Bild('eyes_ice.png').hol(q.u, q.v) * .35 + np.array([.62, .64, .56]) * .65
        q.rau[:] = .14
        q.leucht[:] = .5


def baue(typ, groesse=2048):
    t0 = time.time()
    d = TYPEN[typ]
    F = Infizierter(typ, d)
    f = groesse / 2048
    fest = {n: (x * f, y * f, w * f, h * f, *uv) for n, (x, y, w, h, *uv) in F.fest.items()}
    B = Blatt(F.teile, groesse, fest, dichte_max=900 * f)
    B.raster()
    B.verdecke()
    os.makedirs(ZIEL, exist_ok=True)
    for i, b in enumerate('abc'):
        F.wahl(i)
        B.male()
        B.karten(ZIEL, f'{typ}_{b}')
        for n in ('normal', 'orm', 'leucht'):
            q = f'{ZIEL}/{typ}_{b}_{n}.jpg'
            if i == 0:
                os.replace(q, f'{ZIEL}/{typ}_{n}.jpg')
            else:
                os.remove(q)
    G = Glb()
    wurzel = G.knoten(typ, extras=dict(gross=F.gross))
    ids = []
    for i, n in enumerate(NAMEN):
        e = ELTERN[i]
        ids.append(G.knoten(n, wurzel if e < 0 else ids[e], F.gelenke[n] - (0 if e < 0 else F.gelenke[NAMEN[e]])))
    for s in 'LR':
        g = getattr(F, 'griff' + s)
        G.knoten('griff' + s, ids[NAMEN.index('hand' + s)], g['ort'] - F.gelenke['hand' + s], rotation=[float(x) for x in rahmen(g)])
    G.knoten('augen', ids[4], np.array([0, F.augenhoehe, F.nase - .03]) - F.gelenke['kopf'])
    ibm = np.tile(np.eye(4, dtype='<f4'), (21, 1, 1))
    for i, n in enumerate(NAMEN):
        ibm[i, :3, 3] = -F.gelenke[n]
    G.j['skins'].append(dict(inverseBindMatrices=G.feld(ibm.transpose(0, 2, 1).reshape(21, 16).astype('<f4'), 'MAT4'), joints=ids, skeleton=ids[0]))
    P, N, U, J, W, D = sammle(F.teile, 'koerper')
    prim = dict(attributes=dict(POSITION=G.feld(P.astype('<f4'), 'VEC3', True), NORMAL=G.feld(N.astype('<f4'), 'VEC3'), TEXCOORD_0=G.feld((U / groesse).astype('<f4'), 'VEC2'),
                                JOINTS_0=G.feld(J.astype('<u2'), 'VEC4'), WEIGHTS_0=G.feld(W.astype('<f4'), 'VEC4')),
                indices=G.feld(D.astype('<u4').ravel(), 'SCALAR'), material=G.material(typ))
    G.j['meshes'].append(dict(name=typ + '_0', primitives=[prim]))
    G.knoten(typ + '_0', None, mesh=0, skin=0)
    G.schreibe(f'{ZIEL}/{typ}.glb')
    print(f'{typ}: {len(D)} Dreiecke, Teile {[t.name for t in F.teile]}, Höhe {F.kopfpunkte[:, 1].max():.3f} m, {time.time() - t0:.1f} s', flush=True)


if __name__ == '__main__':
    klein = '--klein' in sys.argv
    for n in [a for a in sys.argv[1:] if not a.startswith('-')] or list(TYPEN):
        baue(n, 1024 if klein else 2048)
