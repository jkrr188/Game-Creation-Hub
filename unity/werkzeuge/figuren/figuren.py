"""Baut die Körper der KORDON-Gegner und der Infizierten: ein Netz und ein Texturblatt je Typ, dazu Waffen und Schild.
Aufruf: python3 figuren.py [typ …] [--klein]   (danach stufen.mjs für die einfachen Fernstufen)
Vorlage für Farben und Silhouetten: src/kit/foot/figur.js"""
import math
import os
import numpy as np
from grund import BASIS, KNOCHEN, META, Glb, form, gelenk, gewichte, kleide, normalen
from baukasten import (Bild, Blatt, Mantel, Teil, bogenlaenge, gitter, hexf, kissen, kratzer, quader, rausch, rohr, schale, schrift, stempel, stufe)

ZIEL = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../GameCreationHub/Assets/Basis/Figuren/Modelle')
NAMEN = ['becken', 'bauch', 'brust', 'hals', 'kopf', 'schulterL', 'oberarmL', 'unterarmL', 'handL', 'schulterR', 'oberarmR', 'unterarmR', 'handR',
         'oberschenkelL', 'unterschenkelL', 'fussL', 'zehenL', 'oberschenkelR', 'unterschenkelR', 'fussR', 'zehenR']
ELTERN = [-1, 0, 1, 2, 3, 2, 5, 6, 7, 2, 9, 10, 11, 0, 13, 14, 15, 0, 17, 18, 19]
NR = {n: i for i, n in enumerate(NAMEN)}
TAUSCH = [NR[n[:-1] + ('R' if n[-1] == 'L' else 'L')] if n[-1] in 'LR' else i for i, n in enumerate(NAMEN)]
GRAD = math.pi / 180


def meiner(k):
    """MakeHuman-Knochen → einer der 21 eigenen"""
    s = k[-1] if k[-2:] in ('.L', '.R') else ''
    for vorn, ziel in (('root', 'becken'), ('pelvis', 'becken'), ('spine05', 'bauch'), ('spine04', 'bauch'), ('spine03', 'bauch'), ('spine0', 'brust'), ('breast', 'brust'),
                       ('neck', 'hals'), ('clavicle', 'schulter' + s), ('shoulder', 'schulter' + s), ('upperarm', 'oberarm' + s), ('lowerarm', 'unterarm' + s),
                       ('wrist', 'hand' + s), ('metacarpal', 'hand' + s), ('finger', 'hand' + s), ('upperleg', 'oberschenkel' + s), ('lowerleg', 'unterschenkel' + s),
                       ('foot', 'fuss' + s), ('toe', 'zehen' + s)):
        if k.startswith(vorn):
            return NR[ziel]
    return NR['kopf']


MH = gewichte()
UM = np.zeros((len(KNOCHEN), 21))
for _n, _i in KNOCHEN.items():
    UM[_i, meiner(_n)] = 1
GW = MH @ UM


def dreh(achse, w):
    x, y, z = np.asarray(achse, float) / np.linalg.norm(achse)
    c, s = math.cos(w), math.sin(w)
    k = 1 - c
    return np.array([[c + x * x * k, x * y * k - z * s, x * z * k + y * s], [y * x * k + z * s, c + y * y * k, y * z * k - x * s], [z * x * k - y * s, z * y * k + x * s, c + z * z * k]])


def norm(v):
    return np.asarray(v, float) / np.linalg.norm(v)


def schliesse_hand(p, s, finger, daumen):
    """Finger um einen Griff legen (fest eingebacken): finger = Winkel je Finger und Glied"""
    p = p.copy()
    W = gelenk(p, f'wrist.{s}____head')
    k = {f: gelenk(p, f'finger{f}-1.{s}____head') for f in range(1, 6)}
    vor = norm((k[3] + k[4]) / 2 - W)
    quer = norm(k[2] - k[5])
    quer = norm(quer - vor * (quer @ vor))
    hand = np.cross(vor, quer) * (1 if s == 'R' else -1)  # zeigt aus der Handfläche heraus
    T = {}
    for f in range(1, 6):
        M, o = np.eye(3), np.zeros(3)
        for g in range(1, 4):
            q = f'finger{f}-{g}.{s}'
            a = gelenk(p, q + '____head')
            r = norm(gelenk(p, q + '____tail') - a)
            if f == 1:
                achse = norm(np.cross(r, norm(hand * .75 - quer * .65)))
                w = daumen[g - 1]
            else:
                achse = norm(np.cross(r, hand))
                w = finger[f - 2][g - 1]
            D = dreh(achse, w * GRAD)
            a2 = M @ a + o
            M2 = M @ D
            o = a2 - M2 @ a
            M = M2
            T[KNOCHEN[q]] = (M.copy(), o.copy())
    neu = np.zeros_like(p)
    rest = np.ones(len(p))
    for b, (M, o) in T.items():
        w = MH[:, b]
        neu += (p @ M.T + o) * w[:, None]
        rest -= w
    p2 = neu + p * rest[:, None]
    mitte = (k[3] + k[4]) / 2 + hand * .030 - vor * .008
    return p2, dict(ort=mitte, vor=vor, hoch=quer, hand=hand)


# ---------- Malen ----------
def altern(q, staub=.5, abrieb=0.0, fett=.25):
    """Benutzt aussehen: Staub von unten, Flecken, Schmutz in Ritzen, blanke Kanten"""
    n1, n2 = rausch(q.p, .21, 3), rausch(q.p + 3.1, .045, 3)
    q.farbe = q.farbe * (1 + (n1 - .5) * .34 + (n2 - .5) * .16)[:, None]
    q.rau = q.rau + (n2 - .5) * .16
    unten = stufe(.75, .02, q.p[:, 1]) * stufe(.34, .7, n1 * .6 + n2 * .4 + stufe(.4, 0, q.p[:, 1]) * .22)
    oben = stufe(.55, 1, q.n[:, 1]) * .16 * stufe(.4, .7, n1)
    s = np.clip((unten * .8 + oben) * staub, 0, .75)[:, None]
    q.farbe = q.farbe * (1 - s) + np.array([.44, .39, .33]) * s
    q.rau = np.clip(q.rau + s[:, 0] * .25, 0, 1)
    ritze = stufe(.55, .15, q.ao) * fett
    q.farbe = q.farbe * (1 - ritze[:, None] * .7)
    if abrieb > 0:
        rand = np.minimum(np.minimum(q.u - q.lo[0], q.hi[0] - q.u), np.minimum(q.v - q.lo[1], q.hi[1] - q.v))
        k = (stufe(.012, .002, np.abs(rand - .008)) * stufe(.45, .65, n2) + kratzer(q.u, q.v) * stufe(.35, .6, n1) * .8) * abrieb
        k = np.clip(k, 0, 1)
        hell = np.clip(q.farbe * 1.5 + .16, 0, 1)
        q.farbe = q.farbe * (1 - k[:, None]) + hell * k[:, None]
        q.rau = np.clip(q.rau + k * .18, 0, 1)
        q.hoehe = q.hoehe - kratzer(q.u, q.v) * .00025 * abrieb


def naht(q, abstand, tiefe=.0009):
    """Doppelte Steppnaht parallel zum Rand der Karte"""
    a = np.minimum(q.u - q.lo[0], q.hi[0] - q.u)
    b = np.minimum(q.v - q.lo[1], q.hi[1] - q.v)
    rand = np.minimum(a, b)
    lauf = np.where(a < b, q.v, q.u)
    for d in (abstand, abstand + .007):
        l = stufe(.0016, .0006, np.abs(rand - d))
        stich = (np.sin(lauf * 2 * np.pi / .0042) > -.3)
        q.hoehe += l * (np.where(stich, .0004, -.0004)) - l * tiefe * .4
        q.farbe = q.farbe * (1 - .22 * l[:, None] * stich[:, None])


def molle(q, y0, y1, x0=None, x1=None, farbe=None):
    """Gurtband-Reihen einer Weste: 25 mm Band, 13 mm Lücke, alle 38 mm vernäht"""
    x0 = q.lo[0] + .02 if x0 is None else x0
    x1 = q.hi[0] - .02 if x1 is None else x1
    y = (q.v - y0) % .038
    im = (q.v > y0) & (q.v < y1) & (q.u > x0) & (q.u < x1)
    band = stufe(0, .0012, y) * stufe(.0262, .025, y) * im
    x = (q.u - x0) % .038
    stich = stufe(.0022, .0010, np.abs(x - .019))
    bauch = np.sin(np.clip(((x + .019) % .038) / .038, 0, 1) * np.pi) * .0011
    q.hoehe += band * (.0012 + bauch * (1 - stich))
    q.farbe = q.farbe * (1 - .10 * band[:, None] + .0) * (1 - .3 * (band * stich)[:, None])
    fein = np.sin(q.v * 2 * np.pi / .0021) * .00012
    q.hoehe += band * fein


def aufdruck(q, bild, mitte, groesse, grund, zeichen, patch=True):
    s = stempel(bild, q.u, q.v, mitte, groesse)
    d = s >= 0
    s = np.clip(s, 0, 1)[:, None]
    neu = grund * (1 - s) + zeichen * s if patch else q.farbe * (1 - s) + zeichen * s
    q.farbe = np.where(d[:, None], neu, q.farbe)
    q.hoehe += d * (.0011 if patch else 0) + s[:, 0] * d * .0004
    q.rau = np.where(d, .75, q.rau)


def stoff(farbe, naht_ab=.007, reihen=None, drucke=(), staub=.5, rau=.88, mehr=None):
    f = hexf(farbe)

    def mal(q):
        q.farbe = np.repeat(f[None], len(q.u), 0)
        q.rau[:] = rau
        falte = (rausch(q.p * [1, 2.2, 1], .06, 2) - .5) * .004
        q.hoehe += falte
        if reihen:
            molle(q, *reihen)
        if naht_ab:
            naht(q, naht_ab)
        for d in drucke:
            aufdruck(q, *d)
        if mehr:
            mehr(q)
        altern(q, staub)
    return mal


def hart(farbe, rau=.42, abrieb=.6, staub=.45, mehr=None, met=0.0, naht_ab=0):
    f = hexf(farbe)

    def mal(q):
        q.farbe = np.repeat(f[None], len(q.u), 0)
        q.rau[:] = rau
        q.met[:] = met
        q.hoehe += (rausch(q.p, .004, 1) - .5) * .00018  # feine Spritzguss-Haut
        if mehr:
            mehr(q)
        altern(q, staub, abrieb)
    return mal


def leucht(farbe, staerke, rau=.35):
    f = hexf(farbe)

    def mal(q):
        q.farbe = np.repeat(f[None], len(q.u), 0)
        q.rau[:] = rau
        q.leucht[:] = staerke
        raster = (np.abs(np.sin(q.u * 900)) + np.abs(np.sin(q.v * 900))) * .5
        q.farbe = q.farbe * (.86 + .14 * raster)[:, None]
    return mal


def hexl(h):
    return hexf(h)


# ---------- Eine Figur ----------
class Figur:
    def __init__(self, typ, k):
        self.typ, self.k, self.teile, self.fest = typ, k, [], {}
        p = form(k.get('muskel', .7), k.get('gewicht', .5), k.get('herkunft', 'caucasian'), k.get('alter', .1), k.get('mehr'), k.get('art', 'male'))
        self.gross = k.get('gross', 1.0)
        # erst Kleidung auf dem ungekrümmten Körper, dann Hände schließen
        self.anzug = kleide(p, 'proxies/outfit_male_casualsuit01.pack')
        self.schuh = kleide(p, 'proxies/shoes_shoes03.pack')
        self.auge = kleide(p, 'proxies/eyes_low-poly.pack')
        self.braue = flaechenpunkte(kleide(p, 'proxies/eyebrows_eyebrow001.pack'))
        boden = self.schuh['v'][:, 1].min()
        s = .1 * self.gross

        def um(v):
            return (v - [0, boden, 0]) * s
        p0 = p
        p = um(p)
        for t in (self.anzug, self.schuh, self.auge):
            t['v'] = um(t['v'])
        self.braue = um(self.braue)
        # Hosenbeine enden gebauscht im Stiefelschaft
        v, gross = self.anzug['v'], self.gross
        for s_ in 'LR':
            a, b = um(gelenk(p0, f'lowerleg01.{s_}____head')), um(gelenk(p0, f'foot.{s_}____head'))
            sein = (np.sign(v[:, 0]) == np.sign(a[0])) & (v[:, 1] < .34 * gross) & (np.abs(v[:, 0]) < .42)
            t = (a[1] - v[sein, 1]) / (a[1] - b[1])
            mitte = a + (b - a) * t[:, None]
            k_ = 1 + .10 * np.exp(-((v[sein, 1] / gross - .285) / .03) ** 2) - .36 * stufe(.265, .215, v[sein, 1] / gross)
            for i_ in (0, 2):
                v[sein, i_] = mitte[:, i_] + (v[sein, i_] - mitte[:, i_]) * k_
        w_ = self.schuh['v']
        hoch_ = stufe(.12, .19, w_[:, 1])
        for s_ in (1, -1):
            sein = np.sign(w_[:, 0]) == s_
            m_ = w_[sein & (w_[:, 1] > .17)].mean(0)
            for i_ in (0, 2):
                w_[sein, i_] = m_[i_] + (w_[sein, i_] - m_[i_]) * (1 + .13 * hoch_[sein])
        faust = [(58, 72, 38), (62, 74, 40), (64, 76, 42)]
        frei = k.get('nackte_haende')  # ohne Waffe: offene Hand
        zeige = [(30, 42, 18)] if not frei else [(38, 40, 25)]
        if frei:
            faust = [(34, 44, 28), (30, 40, 24), (42, 48, 30)]
        p, self.griffR = schliesse_hand(p, 'R', zeige + faust, (12, 26, 30))
        p, self.griffL = schliesse_hand(p, 'L', ([(46, 58, 30)] + [(48, 60, 32)] * 3) if not frei else [(36, 38, 22), (30, 42, 26), (40, 46, 28), (30, 36, 30)], (8, 20, 22))
        self.p = p
        self.gelenke = self._gelenke(p)
        self.haut_w = GW
        self.koerper()

    def _gelenke(self, p):
        g = {}

        def j(n):
            return gelenk(p, n + '____head')
        hl, hr = j('upperleg01.L'), j('upperleg01.R')
        g['becken'] = (hl + hr) / 2 + [0, .035, 0]
        g['bauch'], g['brust'] = j('spine04'), j('spine02')
        g['hals'], g['kopf'] = j('neck01'), j('head')
        for s in 'LR':
            g['schulter' + s], g['oberarm' + s], g['unterarm' + s], g['hand' + s] = j('clavicle.' + s), j('upperarm01.' + s), j('lowerarm01.' + s), j('wrist.' + s)
            g['oberschenkel' + s], g['unterschenkel' + s], g['fuss' + s] = j('upperleg01.' + s), j('lowerleg01.' + s), j('foot.' + s)
            z = np.mean([j(f'toe{i}-1.{s}') for i in range(1, 6)], 0)
            g['zehen' + s] = np.array([z[0], .028 * self.gross, z[2]])
        return g

    # Gewichte der Kleidung aus ihren Bezugspunkten
    def gew(self, t):
        w = (GW[t['ref']] * np.clip(t['w'], 0, None)[..., None]).sum(1)
        return w / np.maximum(w.sum(1, keepdims=True), 1e-9)

    def dazu(self, t, spiegel=False):
        t.n = self.glatt(t)
        self.teile.append(t)
        if spiegel:
            r = t.spiegel(TAUSCH)
            r.n = self.glatt(r)
            self.teile.append(r)
        return t

    @staticmethod
    def glatt(t):
        n = normalen(t.v, t.f)
        _, i = np.unique(np.round(t.v * 20000).astype(int), axis=0, return_inverse=True)
        i = i.ravel()
        s = np.zeros((i.max() + 1, 3))
        np.add.at(s, i, n)
        n = s[i]
        return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)

    def koerper(self):
        k, p = self.k, self.p
        weg = np.zeros(len(p), bool)
        weg[self.anzug['weg']] = weg[self.schuh['weg']] = True
        B = BASIS['faceVerts'].reshape(-1, 4).astype(int)
        U = BASIS['faceUVs'].reshape(-1, 4).astype(int)
        uv = BASIS['uvs'].reshape(-1, 2).astype(float)
        echt = B.max(1) < 13380
        m = uv[U].mean(1)
        kopf = echt & (GW[B][:, :, [NR['kopf'], NR['hals'], NR['brust']]].sum(2) > .5).all(1) & (m[:, 0] > .69) & (m[:, 1] > .13) & (m[:, 1] < .87) & ~weg[B].all(1)
        n = normalen(p, dreiecke(B[echt]))
        self.kopfpunkte = p[np.unique(B[kopf])]
        kp = self.kopfpunkte[self.kopfpunkte[:, 1] > self.gelenke['kopf'][1]]
        self.kopfmitte = np.array([0, (kp[:, 1].max() + self.gelenke['kopf'][1]) / 2, (kp[:, 2].max() + kp[:, 2].min()) / 2 - .008])
        self.kopfhalb = np.array([np.abs(kp[:, 0]).max(), kp[:, 1].max() - self.kopfmitte[1], (kp[:, 2].max() - kp[:, 2].min()) / 2])
        self.augen = self.auge['v']
        self.augenhoehe = self.augen[:, 1].mean()
        self.nase = kp[:, 2].max()
        dick = np.zeros(len(p))
        if k.get('haube'):
            dick = self.haube(p) * .0032
        q = p + n * dick[:, None]
        # Handschuh trägt auf
        hand = GW[:, [NR['handL'], NR['handR']]].sum(1)
        if not k.get('nackte_haende'):
            q = q + n * (stufe(.5, .95, hand) * .0014)[:, None]
        self._koerperteil('haut', q, B[kopf], uv, U[kopf], GW, self.mal_kopf, (1536, 0, 512, 1280, .705, .13, .997, .87))
        for s, u0, u1 in (('L', .565, .768), ('R', .356, .559)):
            f = echt & (GW[B][:, :, NR['hand' + s]] > .35).all(1)
            self._koerperteil('hand' + s, q, B[f], uv, U[f], GW, self.mal_hand, (1536 if s == 'L' else 1792, 1280, 256, 256, u0, .005, u1, .203))
        a = self.anzug
        lang = (a['v'][a['viereck']][..., 1].max(1) > .20 * self.gross) if self.typ != 'infiziert' else np.ones(len(a['viereck']), bool)
        a['viereck'], a['fuv'] = a['viereck'][lang], a['fuv'][lang]
        self._koerperteil('anzug', a['v'], a['viereck'], a['uv'], a['fuv'], self.gew(a), self.mal_anzug, (0, 0, 1536, 1536, 0, 0, 1, 1))
        a = self.schuh
        self._koerperteil('stiefel', a['v'], a['viereck'], a['uv'], a['fuv'], self.gew(a), self.mal_stiefel, (1536, 1536, 512, 512, 0, .02, .87, 1))
        a = self.auge
        w = np.zeros((len(a['v']), 21))
        w[:, NR['kopf']] = 1
        self._koerperteil('auge', a['v'], a['viereck'], a['uv'], a['fuv'], w, self.mal_auge, (1536, 1280, 96, 96, 0, 0, 1, 1))
        # Hüllen für die Ausrüstung: dichte Punkte auf Anzug und Stiefeln, nach Körperteil getrennt
        self.punkte, self.pw = self._dicht(['anzug', 'stiefel', 'haut', 'handL', 'handR'])

    def _koerperteil(self, name, v, viereck, uv, fuv, w, mal, fest):
        idx, neu = np.unique(viereck, return_inverse=True)
        uidx, uneu = np.unique(fuv, return_inverse=True)
        t = Teil(name, v[idx], dreiecke(neu.reshape(-1, 4)), uv[uidx], dreiecke(uneu.reshape(-1, 4)), w[idx], mal)
        self.fest[name] = tuple(x for x in fest)
        self.dazu(t)

    def _dicht(self, namen, abstand=.006):
        P, W = [], []
        for t in self.teile:
            if t.name in namen:
                A = t.v[t.f]
                w = t.w[t.f].mean(1)
                n = np.clip(np.ceil(np.linalg.norm(A - np.roll(A, 1, 1), axis=-1).max(1) / abstand).astype(int), 1, 8)
                for k in range(1, 9):
                    s = n == k
                    if not s.any():
                        continue
                    for i in range(k + 1):
                        for j in range(k + 1 - i):
                            b = np.array([i, j, k - i - j]) / k
                            P.append(np.einsum('ijk,j->ik', A[s], b))
                            W.append(w[s])
        return np.concatenate(P), np.concatenate(W)

    def mantel(self, a, b, knochen, vorn=(0, 0, 1), schwelle=.5, **mehr):
        s = self.pw[:, [NR[n] for n in knochen]].sum(1) > schwelle
        return Mantel(self.punkte[s], a, b, vorn, **mehr)

    def naechste(self, v, namen=('anzug',)):
        """Gewichte vom nächsten Punkt der Kleidung, damit Ausrüstung mitgeht"""
        P = np.concatenate([t.v for t in self.teile if t.name in namen])
        W = np.concatenate([t.w for t in self.teile if t.name in namen])
        i = np.concatenate([((c[:, None] - P[None]) ** 2).sum(-1).argmin(1) for c in np.array_split(v, max(1, len(v) // 400))])
        return W[i]

    def fix(self, n, knochen):
        w = np.zeros((n, 21))
        for b, a in (knochen.items() if isinstance(knochen, dict) else [(knochen, 1)]):
            w[:, NR[b]] = a
        return w

    # ---------- Malen des Körpers ----------
    def haube(self, p):
        """1 = von der Sturmhaube bedeckt; frei bleibt ein Streifen um die Augen"""
        y, z, x = p[:, 1] - self.augenhoehe, p[:, 2] - self.gelenke['kopf'][2], np.abs(p[:, 0])
        frei = stufe(.026, .020, np.abs(y - .003)) * stufe(.062, .054, x) * stufe(.02, .045, z)
        return (1 - frei) * GW[:, [NR['kopf'], NR['hals']]].sum(1) if len(p) == len(GW) else 1 - frei

    def mal_kopf(self, q):
        k = self.k
        haut = Bild(k.get('haut', 'skin_middleage_caucasian_male.jpg')).hol(q.u, q.v)
        ton = hexf(k['hautton']) if 'hautton' in k else np.ones(3)
        q.farbe = haut * ton
        q.rau[:] = .52
        n = rausch(q.p, .0035, 2)
        q.hoehe += (n - .5) * .00035
        # Brauen, kurze Haare und Bartschatten nach dem Ort im Kopf
        fern = np.full(len(q.u), 1.0)
        nah = np.abs(q.p[:, 1] - self.braue[:, 1].mean()) < .02
        if nah.any():
            fern[nah] = np.concatenate([np.sqrt(((c[:, None] - self.braue[None]) ** 2).sum(-1).min(1)) for c in np.array_split(q.p[nah], max(1, nah.sum() // 3000))])
        haar = hexf(k.get('haar', '#2a211b'))
        faser = rausch(q.p * [1.0, 3.0, 1.0], .0022, 2)
        b = stufe(.0030, .0004, fern) * (.35 + .65 * faser)
        y = q.p[:, 1] - self.augenhoehe
        z = q.p[:, 2] - self.gelenke['kopf'][2]
        kappe = stufe(.028, .044, y - stufe(.0, .06, z) * .052 + stufe(.02, -.04, z) * .07 + (rausch(q.p, .012, 2) - .5) * .012)
        bart = stufe(-.052, -.07, y) * stufe(.03, .055, z) * (.35 + .3 * rausch(q.p, .02, 2)) * k.get('bart', .6)
        a = np.clip(np.maximum(b * .92, np.maximum(kappe * .86 * k.get('kurzhaar', 1), bart)), 0, 1)[:, None]
        q.farbe = q.farbe * (1 - a) + haar * a
        q.rau = q.rau + a[:, 0] * .25
        if k.get('haube'):
            h = self.haube(q.p)
            h = stufe(.35, .65, h)[:, None]
            strick = np.sin(q.u * 2 * np.pi * 420) * .5 + .5
            q.farbe = q.farbe * (1 - h) + hexf(k['haube']) * (.85 + .15 * strick[:, None]) * h
            q.rau = q.rau * (1 - h[:, 0]) + .95 * h[:, 0]
            q.hoehe += h[:, 0] * (.0012 + strick * .00025) + h[:, 0] * (rausch(q.p * [1, 2, 1], .03, 2) - .5) * .003
            q.leucht[:] = 0
        if self.typ == 'infiziert':
            v = rausch(q.p * [1, .8, 1], .03, 3)
            ader = stufe(.035, .0, np.abs(v - .5)) * .6
            q.farbe = q.farbe * (1 - ader[:, None] * .55) * [.94, 1, .92]
            blut = stufe(-.03, -.06, y) * stufe(.05, .08, z) * stufe(.4, .6, rausch(q.p * [1, .35, 1], .018, 2))
            blut = np.maximum(blut, stufe(.66, .72, rausch(q.p, .05, 3)))[:, None] * .9
            q.farbe = q.farbe * (1 - blut) + np.array([.16, .025, .02]) * blut
            hoehle = stufe(.032, .012, np.hypot(y - .002, np.abs(np.abs(q.p[:, 0]) - .032)))[:, None] * (z > .03)[:, None] * .6
            q.farbe = q.farbe * (1 - hoehle * [.55, .75, .75])
        else:
            altern(q, .12, fett=.12)

    def mal_hand(self, q):
        k = self.k
        if k.get('nackte_haende'):
            q.farbe = Bild(k.get('haut', 'skin_middleage_caucasian_male.jpg')).hol(q.u, q.v) * (hexf(k['hautton']) if 'hautton' in k else 1)
            q.rau[:] = .55
            if self.typ == 'infiziert':
                b = stufe(.45, .62, rausch(q.p, .03, 3))[:, None] * .9
                q.farbe = q.farbe * (1 - b) + np.array([.13, .025, .02]) * b
            return
        q.farbe = np.repeat(hexf(k.get('handschuh', '#1b1d21'))[None], len(q.u), 0)
        q.rau[:] = .8
        q.hoehe += (rausch(q.p, .012, 2) - .5) * .003 + np.sin(q.u * 2 * np.pi * 500) * .00008
        altern(q, .35, .25)

    def mal_anzug(self, q):
        """Hemd und Hose aus dem MakeHuman-Bild: Nähte und Falten bleiben, die Farbe kommt von uns"""
        k = self.k
        b = Bild('outfit_male_casualsuit01.jpg').hol(q.u, q.v)
        n = Bild('outfit_male_casualsuit01_normal.jpg').hol(q.u, q.v) * 2 - 1
        q.nq = n[:, :2] / np.maximum(n[:, 2:3], .3) * 1.15
        hell = b @ np.array([.3, .59, .11])
        gurt = self.gelenke['becken'][1] + .066 * self.gross
        arm = GWarm(self, q)
        hose = (q.p[:, 1] < gurt + .004) & ~arm
        mh, mo = np.median(hell[~hose]), np.median(hell[hose])
        oben, unten = hexf(k['hemd']), hexf(k['hose'])
        relo, relu = np.clip(hell / mh, .3, 1.9) ** .75, np.clip(hell / mo, .3, 1.8) ** .6
        q.farbe = np.where(hose[:, None], unten * relu[:, None], oben * relo[:, None])
        q.rau[:] = np.where(hose, .9, .84)
        guertel = (k.get('waffe') is None) & (np.abs(q.p[:, 1] - gurt - .012) < .022 * self.gross) & ~arm
        q.farbe[guertel] = hexf(k.get('ruest', '#14171d')) * np.clip(hell[guertel] / .2, .6, 1.5)[:, None]
        q.rau[guertel] = .5
        if k.get('tarn'):
            t1, t2 = rausch(q.p * [1, 1.7, 1], .11, 2), rausch(q.p * [1, 1.7, 1] + 9, .07, 2)
            for t, f, c in ((t1, .56, k['tarn'][0]), (t2, .60, k['tarn'][1])):
                a = stufe(f, f + .015, t)[:, None]
                q.farbe = q.farbe * (1 - a) + hexf(c) * a * (.7 + .3 * relo[:, None])
        q.hoehe += (rausch(q.p * [1, .6, 1], .05, 2) - .5) * .003
        if self.typ == 'infiziert':
            blut = stufe(.56, .68, rausch(q.p * [1, .6, 1], .13, 3) + stufe(1.0, 1.35, q.p[:, 1]) * .1)[:, None] * .85
            q.farbe = q.farbe * (1 - blut) + np.array([.12, .022, .018]) * blut
            q.rau = q.rau - blut[:, 0] * .35
        if k.get('knie'):
            a = stufe(.08, .03, np.abs(q.p[:, 1] - self.gelenke['unterschenkelL'][1]))[:, None] * .35 * (q.p[:, 2] > 0.02)[:, None]
            q.farbe = q.farbe * (1 - a) + np.array([.4, .36, .3]) * a
        altern(q, k.get('staub', .6))

    def mal_stiefel(self, q):
        b = Bild('outfit_shoes03.jpg').hol(q.u, q.v)
        hell = b @ np.array([.3, .59, .11])
        q.farbe = hexf(self.k.get('stiefel', '#17171a')) * np.clip(hell / max(np.median(hell), .02), .45, 1.9)[:, None]
        q.rau[:] = .58
        q.hoehe += (rausch(q.p, .012, 3) - .5) * .0022
        altern(q, .32, .35)

    def mal_auge(self, q):
        q.farbe = Bild('eyes_brown.png').hol(q.u, q.v)
        q.rau[:] = .12
        if self.typ == 'infiziert':
            q.farbe = q.farbe * [1, .78, .5]
            q.leucht[:] = .35

    # ---------- Ausrüstung: Hilfen ----------
    def flaeche(self, name, m, w0, w1, t0, t1, nx, ny, ab, dicke, mal, knochen=None, oben=None, unten=None, kante=.004, form_=None, spiegel=False, karte=None, dichte=1.0, stoff='koerper', glaetten=0):
        """Fläche auf einem Mantel: Winkel in Grad, t in Metern entlang der Achse. Ohne knochen gehen die Gewichte mit der Kleidung"""
        w = np.linspace(w0 * GRAD, w1 * GRAD, nx)
        o = np.array([oben(x / GRAD) if oben else t1 for x in w])
        u = np.array([unten(x / GRAD) if unten else t0 for x in w])
        s = np.linspace(0, 1, ny)[:, None]
        T = u + (o - u) * s
        W = np.repeat(w[None], ny, 0)
        A = np.full_like(T, ab) if form_ is None else ab + form_(W / GRAD, T, s.repeat(nx, 1))
        P = m.ort(W, T, A)
        for _ in range(glaetten):
            I = P.copy()
            I[1:-1, 1:-1] = (P[:-2, 1:-1] + P[2:, 1:-1] + P[1:-1, :-2] + P[1:-1, 2:] + 2 * P[1:-1, 1:-1]) / 6
            P = I
        v, f, uv = schale(P, dicke, kante)
        g = self.naechste(v) if knochen is None else self.fix(len(v), knochen) if not callable(knochen) else knochen(v)
        return self.dazu(Teil(name, v, f, uv, f, g, mal, dichte, karte, stoff), spiegel)

    def tasche(self, name, m, w, t, b, h, d, mal, knochen=None, ab=0, kante=.008, kipp=0, spiegel=False, karte=None, dichte=1.0, nx=4, ny=4, dreh_=0):
        o = m.ort(np.array(w * GRAD), np.array(t), ab - .004)
        r0 = (m.r((w + 4) * GRAD, t), m.r((w - 4) * GRAD, t))
        quer = norm(m.ort(np.array((w + 5) * GRAD), np.array(t)) - m.ort(np.array((w - 5) * GRAD), np.array(t)))
        del r0
        hoch = norm(m.ort(np.array(w * GRAD), np.array(t + .03)) - m.ort(np.array(w * GRAD), np.array(t - .03)))
        if m.y[1] < 0:
            quer, hoch = -quer, -hoch
        raus = norm(np.cross(quer, hoch))
        hoch = np.cross(raus, quer)
        if kipp:
            R = dreh(quer, kipp * GRAD)
            hoch, raus = R @ hoch, R @ raus
        if dreh_:
            R = dreh(raus, dreh_ * GRAD)
            hoch, quer = R @ hoch, R @ quer
        krumm = max(.05, float(m.r(w * GRAD, t)))
        v, f, uv = kissen((o, quer, hoch, raus), b, h, d + .004, kante, nx, ny, lambda x, y: x * x / (2 * krumm))
        g = np.repeat(self.naechste(o[None]), len(v), 0) if knochen is None else self.fix(len(v), knochen)
        self.dazu(Teil(name, v, f, uv, f, g, mal, dichte, karte), spiegel)
        return o, quer, hoch, raus

    def kasten(self, name, ort, g, mal, knochen, dreh_=None, fase=.003, karte=None, spiegel=False, dichte=1.0, stoff='koerper'):
        v, f, uv, fuv = quader(ort, g, dreh_, fase)
        return self.dazu(Teil(name, v, f, uv, fuv, self.fix(len(v), knochen), mal, dichte, karte, stoff), spiegel)

    def rohr(self, name, a, b, r0, mal, knochen, r1=None, seg=12, karte=None, spiegel=False, stationen=None, dichte=1.0):
        v, f, uv, fuv = rohr(a, b, r0, r1, seg, True, stationen)
        return self.dazu(Teil(name, v, f, uv, fuv, self.fix(len(v), knochen), mal, dichte, karte), spiegel)

    def kuppel(self, name, mitte, halb, e0, mal, dicke=.006, nx=32, ny=9, w0=-180, w1=180, e1=90, knochen='kopf', karte=None, dichte=1.0, beule=None, stoff='koerper'):
        """Schale einer Kugelform (Helm, Kapuze): e0(w) = Unterkante in Grad Höhe, w in Grad (0 vorn)"""
        w = np.linspace(w0, w1, nx)
        s = np.linspace(0, 1, ny)
        P = np.zeros((ny, nx, 3))
        U = np.zeros((ny, nx, 2))
        rm = float(np.mean(halb))
        for i, a in enumerate(w):
            u = e0(a) if callable(e0) else e0
            for j, q in enumerate(s):
                e = (u + (e1 - u) * q) * GRAD
                c = np.array([math.sin(a * GRAD) * math.cos(e), math.sin(e), math.cos(a * GRAD) * math.cos(e)])
                P[j, i] = mitte + np.asarray(halb) * c * (1 + (beule(a, e / GRAD) if beule else 0))
                r = (90 * GRAD - e) * rm
                U[j, i] = (math.sin(a * GRAD) * r, -math.cos(a * GRAD) * r)
        n = P - mitte
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
        innen = [P[0] - n[0] * dicke, P[0] - n[0] * dicke * .3 - [0, .0015, 0]]
        r0 = np.linalg.norm(U[0], axis=1, keepdims=True)
        aussen = [U[0] * (r0 + dicke + .004) / r0, U[0] * (r0 + .003) / r0]
        P = np.concatenate([np.array(innen), P])
        U = np.concatenate([np.array(aussen), U])
        f = gitter(nx, ny + 2)
        v = P.reshape(-1, 3)
        return self.dazu(Teil(name, v, f, U.reshape(-1, 2), f, self.fix(len(v), knochen), mal, dichte, karte, stoff))

    def bogen(self, name, mitte, halb, w0, w1, e0, e1, dicke, mal, nx=16, ny=6, knochen='kopf', stoff='koerper', kante=.002, dichte=1.0, spiegel=False):
        """Gewölbtes Stück auf derselben Kugelform (Visier, Schirm, Rahmen)"""
        W, E = np.meshgrid(np.linspace(w0, w1, nx) * GRAD, np.linspace(e0, e1, ny) * GRAD)
        P = mitte + np.asarray(halb) * np.stack([np.sin(W) * np.cos(E), np.sin(E), np.cos(W) * np.cos(E)], -1)
        v, f, uv = schale(P, dicke, kante)
        return self.dazu(Teil(name, v, f, uv, f, self.fix(len(v), knochen), mal, dichte, None, stoff), spiegel)


def GWarm(fig, q):
    """Punkte des Anzugs, die zu den Ärmeln gehören (Hände hängen tiefer als der Gürtel)"""
    a = fig.gelenke['oberarmL']
    b = fig.gelenke['handL']
    x = np.abs(q.p[:, 0])
    t = np.clip((x - a[0]) / (b[0] - a[0]), 0, 1)
    y = a[1] + (b[1] - a[1]) * t
    return (x > a[0] * .98) & (q.p[:, 1] > y - .13) | (q.p[:, 1] > a[1])


def flaechenpunkte(t, n=5):
    A = t['v'][t['viereck']]
    P = []
    for i in range(n):
        for j in range(n):
            x, y = i / (n - 1), j / (n - 1)
            P.append(A[:, 0] * (1 - x) * (1 - y) + A[:, 1] * x * (1 - y) + A[:, 2] * x * y + A[:, 3] * (1 - x) * y)
    return np.concatenate(P)


def dreiecke(q):
    return np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])
