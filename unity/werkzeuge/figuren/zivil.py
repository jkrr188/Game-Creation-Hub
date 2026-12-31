"""python3 zivil.py [name …] : acht Leute in Alltagskleidung für das Publikum (Basis/Figuren/Publikum.cs).
Schreibt <name>.glb (Nahstufe, Haare als eigenes Teilnetz), <name>_{farbe,farbe1,farbe2,normal,orm}.jpg (1K) und <name>_haar.png nach
Basis/Figuren/Modelle/Zivil. Danach stufen.mjs für die Fernstufen. Körper, Kleidung und Haare: MakeHuman (CC0) über ara3d-data.
Firmenzeichen der Vorlagen werden nicht übernommen: Oberteile und Schuhe malen wir selbst.
--bilder malt nur die Bilder neu, Netze und Fernstufen bleiben, wie sie sind."""
import math
import os
import sys
import time
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from grund import BASIS, Glb, form, gelenk, kleide, normalen
from baukasten import Bild, Blatt, Mantel, Teil, hexf, kissen, rausch, schale, stufe
from figuren import ELTERN, GRAD, GW, NAMEN, NR, TAUSCH, ZIEL, Figur, altern, dreiecke, flaechenpunkte, hart, norm, schliesse_hand, stoff
from typen import _straehnen, _strick

AUS = ZIEL + '/Zivil'
G = 1024
HAAR = (0, 804, 220, 220)  # Platz der Haare im Blatt; Publikum.cs/PublikumBau.cs rechnet damit das eigene Haarbild um
FREI = ((224, 804, 540, 220), (768, 896, 200, 128))

LEUTE = {
    # Feldjacke über gestreiftem Hemd, Bart
    'jacke': dict(muskel=.5, gewicht=.62, alter=.35, haut='skin_middleage_caucasian_male.jpg', kleid='outfit_male_casualsuit05', schuh='shoes_shoes04', frisur='hair_short02', bart=1.25,
                  haar='#4a3220', art_oben='jacke', farben=(('#59603f', '#36506f', '#8c4a3c'), ('#5a3c26', '#2c3542', '#c9c2b0'), ('#2f3b52', '#6b5f48', '#d8d2c2')), schuhe='#3a2a1c',
                  mehr={'head/head-square': .5, 'nose/nose-hump-incr': .4, 'chin/chin-width-incr': .4}),
    # Kapuzenpulli, jung
    'hoodie': dict(muskel=.6, gewicht=.36, alter=.0, herkunft='african', haut='skin_young_african_male.jpg', kleid='outfit_male_casualsuit02', schuh='shoes_shoes05', frisur='hair_afro01', bart=.15,
                   haar='#17120f', art_oben='hoodie', dicke=.010, farben=(('#8f9499', '#25303f', '#8f9499'), ('#7a2b2a', '#1d1f24', '#7a2b2a'), ('#2b4d49', '#4c5c70', '#2b4d49')), schuhe='#e4e1d8',
                   mehr={'head/head-oval': .6}),
    # Kariertes Hemd, grauer Mann mit Bauch
    'karo': dict(muskel=.45, gewicht=.88, alter=.85, haut='skin_old_caucasian_male.jpg', kleid='outfit_male_casualsuit03', schuh='shoes_shoes01', frisur='hair_short04', bart=.9,
                 haar='#b9b6b0', art_oben='karo', farben=(('#9b2f2a', '#3c5170', '#1f1c1c'), ('#2f5668', '#5d5648', '#d8d3c4'), ('#4f6b3e', '#2e3b4d', '#d9c98a')), schuhe='#5b3a22',
                 mehr={'head/head-round': .7, 'nose/nose-volume-incr': .6, 'stomach/stomach-pregnant-incr': .7}),
    # T-Shirt, Schirmmütze, Sonnenbrille
    'shirt': dict(muskel=.55, gewicht=.45, alter=.05, herkunft='asian', haut='skin_young_asian_male.jpg', kleid='outfit_male_casualsuit04', schuh='shoes_shoes05', frisur='hair_short04', bart=.2,
                  haar='#14110f', art_oben='shirt', kappe='#22304a', brille=True, farben=(('#e2dfd6', '#3f5a7c', '#c4452f'), ('#25282e', '#7a6d52', '#d9a62c'), ('#c9702b', '#26303f', '#f0ead8')), schuhe='#33373d',
                  mehr={'head/head-oval': .4}),
    # Regenjacke mit Kapuze im Nacken
    'regen': dict(art='female', muskel=.45, gewicht=.5, alter=.3, haut='skin_middleage_caucasian_female.jpg', kleid='outfit_male_casualsuit02', schuh='shoes_shoes02', frisur='hair_toigo_curled_under_bob', bart=0,
                  haar='#6b3f22', art_oben='regen', dicke=.013, farben=(('#dba21f', '#2f435c', '#2a2f36'), ('#b23a34', '#23272e', '#2a2f36'), ('#2c7c86', '#3d4a5a', '#e0ddd2')), schuhe='#4a4238', mehr={'head/head-round': .3}),
    # T-Shirt mit Rucksack, Pferdeschwanz
    'rucksack': dict(art='female', muskel=.5, gewicht=.38, alter=.0, haut='skin_young_caucasian_female.jpg', kleid='outfit_female_casualsuit01', schuh='shoes_shoes05', frisur='hair_ponytail01', bart=0,
                     haar='#a8804a', art_oben='shirt', tasche='#3f5a4c', farben=(('#3b7d84', '#3e5876', '#e9e4d6'), ('#e6e2d8', '#282c33', '#7d3550'), ('#8b4660', '#6e87a4', '#efe9dc')), schuhe='#c9c3b6',
                     mehr={'head/head-oval': .5}),
    # Strickmütze, Pulli und Halstuch
    'muetze': dict(art='female', muskel=.45, gewicht=.72, alter=.4, herkunft='african', haut='skin_middleage_african_female.jpg', kleid='outfit_male_casualsuit02', schuh='shoes_shoes02', frisur='hair_afro01', bart=0,
                   haar='#1b1512', art_oben='strick', dicke=.006, muetze='#b8862f', tuch='#e0d6c0', farben=(('#5a3350', '#2c3a50', '#e0d6c0'), ('#b4ad9c', '#4a3f38', '#7a2f2f'), ('#31506e', '#23262c', '#c9a24a')), schuhe='#3b2f28',
                   mehr={'head/head-round': .5}),
    # Jeanshemd, ältere Frau mit grauem Haar
    'grau': dict(art='female', muskel=.4, gewicht=.6, alter=.85, herkunft='asian', haut='skin_old_asian_female.jpg', kleid='outfit_male_casualsuit03', schuh='shoes_shoes01', frisur='hair_toigo_blunt_bob', bart=0,
                 haar='#a9a7a4', art_oben='bluse', farben=(('#7c93ab', '#4c463e', '#e8e4da'), ('#a45f5a', '#2c3444', '#e8e4da'), ('#d9d3c3', '#54657a', '#6b5a48')), schuhe='#4c3a30', mehr={'head/head-round': .4}),
}


# Je Fassung ein eigener Hautton (Faktor auf die Vorlage) und ein eigenes Muster auf dem Oberteil
HAUTTON = {'african': ((1, 1, 1), (1.34, 1.30, 1.26), (.78, .76, .76)), 'asian': ((.94, .92, .90), (1.03, 1.01, 1), (.80, .73, .66))}
HAUTTON[None] = ((.95, .91, .88), (.82, .72, .63), (1.02, .97, .95))
MUSTER = {'jacke': ('', 'stepp', 'block'), 'hoodie': ('druck', 'streifen', 'block'), 'regen': ('reflex', 'block', 'reflex'), 'shirt': ('', 'raglan', 'druck'), 'strick': ('', 'streifen', 'raglan'), 'bluse': ('', 'punkte', 'gitter')}
KAPPEN = ('#22304a', '#a5301f', '#4b5138')
MUETZEN = ('#b8862f', '#32363c', '#7c2f33')
SCHRIFT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../GameCreationHub/Assets/Basis/Kampf/Anzeige/Resources/Schrift/Aileron-Heavy.ttf')


def druckbild(x, y, zeilen, breite=.27):
    """Deckung eines Aufdrucks an den Orten x, y (Meter um die Mitte): Zeilen aus (Text, Größe)"""
    b = Image.new('L', (540, 400))
    z, o = ImageDraw.Draw(b), 20
    for text, g in zeilen:
        z.text((270, o), text, font=ImageFont.truetype(SCHRIFT, g), fill=255, anchor='mt')
        o += int(g * .95)
    a = np.asarray(b, np.float32) / 255
    i, j = ((.5 * 400 / 540 - y / breite) * 540).astype(int), ((x / breite + .5) * 540).astype(int)
    drin = (i >= 0) & (i < 400) & (j >= 0) & (j < 540)
    return np.where(drin, a[np.clip(i, 0, 399), np.clip(j, 0, 539)], 0)


def gewebe(q, weite=.0045, staerke=1.0):
    """Stoff statt Plastik: grobe Fäden, verwaschene Stellen, kein Glanz"""
    n, w = rausch(q.p, weite, 2) - .5, rausch(q.p + 7.7, .11, 2) - .5
    q.hoehe += n * .0009 * staerke
    q.farbe = q.farbe * (1 + .24 * n * staerke + .16 * w)[:, None]
    q.rau = np.maximum(q.rau, .90)


def falten(q, staerke=1.0):
    """Weiche Zugfalten: schräge, gestreckte Wellen. Gibt die Helligkeit zurück, die Höhe geht in die Normale"""
    x, y, z = q.p.T
    s = np.abs(x)
    a = rausch(np.stack([s * .9 + y * .55, y * .30 - s * .2, z * .9], 1), .060, 1) - .5
    b = rausch(np.stack([x * .35, y * 1.3 + s * .5, z * .35], 1) + 5.3, .070, 1) - .5
    f = a * .8 + b * .6
    q.hoehe += f * .016 * staerke
    return 1 + .34 * f * staerke


class Zivil(Figur):
    def __init__(self, name, k):
        self.typ, self.k, self.teile, self.fest = name, k, [], {}
        self.gross = 1.0
        self.nr = 0
        p = form(k['muskel'], k['gewicht'], k.get('herkunft', 'caucasian'), k['alter'], {'mouth/mouth-angles-up': .8, 'mouth/mouth-dimples-in': .4, **k.get('mehr', {})}, k.get('art', 'male'))
        self.anzug, self.schuh, self.auge = (kleide(p, f'proxies/{n}.pack') for n in (k['kleid'], k['schuh'], 'eyes_low-poly'))
        self.haare = kleide(p, f'proxies/{k["frisur"]}.pack')
        self.braue = flaechenpunkte(kleide(p, 'proxies/eyebrows_eyebrow001.pack'))
        boden = self.schuh['v'][:, 1].min()
        def um(v): return (v - [0, boden, 0]) * .1
        p = um(p)
        for t in (self.anzug, self.schuh, self.auge, self.haare):
            t['v'] = um(t['v'])
        self.braue = um(self.braue)
        # Socken schlanker als die Hosenbeine, sonst stechen sie durch
        v = self.schuh['v']
        for s in 'LR':
            m = um(gelenk(p * 10 + [0, boden, 0], f'foot.{s}____head'))
            sein = np.sign(v[:, 0]) == np.sign(m[0])
            enger = 1 - .35 * stufe(.075, .115, v[sein, 1])
            for i in (0, 2):
                v[sein, i] = m[i] + (v[sein, i] - m[i]) * enger
        p, self.griffR = schliesse_hand(p, 'R', [(20, 26, 16), (26, 32, 20), (24, 30, 18), (32, 38, 24)], (6, 14, 16))
        p, self.griffL = schliesse_hand(p, 'L', [(22, 24, 16), (24, 32, 20), (28, 34, 20), (26, 30, 24)], (6, 14, 16))
        self.p, self.gelenke, self.haut_w = p, self._gelenke(p), GW
        self.koerper()
        self.anziehen()

    # ---------- Körper ----------
    def koerper(self):
        k, p = self.k, self.p
        weg = np.zeros(len(p), bool)
        weg[self.anzug['weg']] = weg[self.schuh['weg']] = True
        B, U = BASIS['faceVerts'].reshape(-1, 4).astype(int), BASIS['faceUVs'].reshape(-1, 4).astype(int)
        uv = BASIS['uvs'].reshape(-1, 2).astype(float)
        echt = (B.max(1) < 13380) & ~weg[B].all(1)
        m = uv[U].mean(1)
        kopf = echt & (m[:, 0] > .64) & (m[:, 1] > .148) & (m[:, 1] < .825)
        # Brustausschnitt: offene Kragen brauchen Haut dahinter, auch wo die Kleidung sie sonst wegnimmt (etwas nach innen gesetzt)
        o = p[B].mean(1)
        aus = (B.max(1) < 13380) & (np.abs(o[:, 0]) < .085) & (o[:, 1] > self.gelenke['hals'][1] - .20) & (o[:, 2] > self.gelenke['brust'][2])
        ober = (echt | aus) & (m[:, 0] < .765) & (m[:, 1] > .72) & ~kopf
        innen = p.copy()
        nur = np.setdiff1d(np.unique(B[aus & ~echt]), np.unique(B[echt]))
        innen[nur] -= normalen(p, dreiecke(B[BASIS['faceVerts'].reshape(-1, 4).max(1) < 13380]))[nur] * .004
        self.kopfpunkte = p[np.unique(B[(BASIS['faceVerts'].reshape(-1, 4).max(1) < 13380) & (m[:, 0] > .64) & (m[:, 1] > .148) & (m[:, 1] < .825)])]
        kp = self.kopfpunkte[self.kopfpunkte[:, 1] > self.gelenke['kopf'][1]]
        self.kopfmitte = np.array([0, (kp[:, 1].max() + self.gelenke['kopf'][1]) / 2, (kp[:, 2].max() + kp[:, 2].min()) / 2 - .008])
        self.kopfhalb = np.array([np.abs(kp[:, 0]).max(), kp[:, 1].max() - self.kopfmitte[1], (kp[:, 2].max() - kp[:, 2].min()) / 2])
        self.augenhoehe, self.nase = self.auge['v'][:, 1].mean(), kp[:, 2].max()
        self._koerperteil('haut', p, B[kopf], uv, U[kopf], GW, self.mal_kopf, (640, 0, 384, 640, .64, .148, .996, .825))
        self._koerperteil('arme', innen, B[ober], uv, U[ober], GW, self.mal_haut, (320, 640, 448, 164, 0, .72, .765, 1))
        hand = echt & (m[:, 1] < .2) & (m[:, 0] > .356) & (m[:, 0] < .768) & (GW[B][:, :, [NR['handL'], NR['handR']]].sum(2) > .3).all(1)
        self._koerperteil('haende', p, B[hand], uv, U[hand], GW, self.mal_haut, (0, 640, 320, 164, .356, .005, .768, .203))
        self.kleidung()
        a = self.schuh
        self._koerperteil('schuhe', a['v'], a['viereck'], a['uv'], a['fuv'], self.gew(a), self.mal_schuh, (768, 640, 256, 256, 0, 0, 1, 1))
        a = self.auge
        self._koerperteil('auge', a['v'], a['viereck'], a['uv'], a['fuv'], self.fix(len(a['v']), 'kopf'), self.mal_auge, (972, 896, 52, 52, 0, 0, 1, 1))
        self.punkte, self.pw = self._dicht(['oben', 'hose', 'schuhe', 'haut', 'arme'])
        self.haar()

    def kleidung(self):
        """Kleidungsstück in Oberteil, Hose und (bei der Jacke) Hemd darunter zerlegen: zusammenhängende Inseln im Bild"""
        a, k = self.anzug, self.k
        f = a['fuv']
        eltern = np.arange(len(a['uv']))
        for _ in range(60):
            n = eltern[f].min(1)
            neu = eltern.copy()
            np.minimum.at(neu, f.ravel(), np.repeat(n, 4))
            neu = neu[neu]
            if (neu == eltern).all():
                break
            eltern = neu
        insel = eltern[f[:, 0]]
        mitte = a['v'][a['viereck']].mean(1)
        haut = Bild(k['kleid'] + '.jpg')
        c = haut.hol(*a['uv'][f].mean(1).T)
        art = np.zeros(len(f), int)
        for i in np.unique(insel):
            s = insel == i
            art[s] = 1 if mitte[s, 1].mean() < .76 else 2 if k['art_oben'] == 'jacke' and (c[s, 0] - c[s, 1]).mean() > .035 else 0
        v = a['v'].copy()
        if k.get('dicke'):  # dicker Stoff: Oberteil nach außen schieben
            q = np.zeros(len(v), bool)
            q[np.unique(a['viereck'][art == 0])] = True
            n = normalen(v, dreiecke(a['viereck']))
            _, g = np.unique(np.round(v * 20000).astype(int), axis=0, return_inverse=True)
            s = np.zeros((g.max() + 1, 3))
            np.add.at(s, g.ravel(), n)
            n = s[g.ravel()] / np.maximum(np.linalg.norm(s[g.ravel()], axis=1, keepdims=True), 1e-9)
            w = self.gew(a)
            hand = np.linalg.norm(v[:, None] - np.stack([self.gelenke['handL'], self.gelenke['handR']]), axis=2).min(1)
            v += (n * (k['dicke'] * stufe(.0, .10, hand) * q)[:, None])
        self.anzug['v'] = v
        w = self.gew(a)
        for i, name, mal in ((0, 'oben', self.mal_oben), (1, 'hose', self.mal_hose), (2, 'hemd', self.mal_hemd)):
            if (art == i).any():
                self._koerperteil(name, v, a['viereck'][art == i], a['uv'], f[art == i], w, mal, (0, 0, 640, 640, 0, 0, 1, 1))

    def haar(self):
        """Haarkarten: ganze Karten nah mit Ausschnitt, für die Ferne nur die dichten Flächen"""
        a, k = self.haare, self.k
        f, fuv = a['viereck'], a['fuv']
        if k.get('kappe') or k.get('muetze'):
            m = a['v'][f].mean(1)
            q = m - self.kopfmitte
            grenze = self.kopfhalb[1] * np.where(q[:, 2] > .02, .02, -.12 if k.get('kappe') else -.10)
            s = q[:, 1] < grenze
            f, fuv = f[s], fuv[s]
        a['viereck'], a['fuv'] = f, fuv
        if not len(f):
            return
        self._koerperteil('haare', a['v'], f, a['uv'], fuv, self.fix(len(a['v']), 'kopf') * .0 + self.haar_w(a), self.mal_haar, (*HAAR, 0, 0, 1, 1))

    def haar_w(self, a):
        """Haare gehen mit dem Kopf, lange Strähnen unter dem Kinn zum Teil mit Hals und Brust"""
        w = np.zeros((len(a['v']), 21))
        t = stufe(self.gelenke['kopf'][1] - .02, self.gelenke['kopf'][1] - .16, a['v'][:, 1]) * .7
        w[:, NR['kopf']], w[:, NR['brust']] = 1 - t, t
        return w

    def naechste(self, v, namen=('oben',)):
        return super().naechste(v, namen)

    # ---------- Zubehör ----------
    def anziehen(self):
        k, g = self.k, self.gelenke
        yB, yN = g['becken'][1], g['hals'][1]
        z0 = float(np.median(self.punkte[self.pw[:, NR['brust']] > .6][:, 2]))
        T = self.T = self.mantel((0, yB - .1, z0), (0, yN + .02, z0), ('becken', 'bauch', 'brust', 'oberschenkelL', 'oberschenkelR'), schwelle=.72, glatt=3)
        self.h = h = lambda y: y * (yN / 1.50) - T.a[1]  # Höhe beim Durchschnittsmenschen → Lage auf der Rumpfachse
        if k['art_oben'] in ('hoodie', 'regen'):
            self.kapuze(k['art_oben'] == 'regen')
        if k['art_oben'] == 'hoodie':
            self.flaeche('beutel', T, -34, 34, h(1.02), h(1.16), 12, 6, .003, .010, self.nur('stoff_oben'), kante=.004, glaetten=1)
            for s in (-1, 1):
                a = T.ort(np.array(s * 9 * GRAD), np.array(h(1.405)), .016)
                b = T.ort(np.array(s * 11 * GRAD), np.array(h(1.27)), .010)
                self.rohr('schnur' if s < 0 else 'schnur_r', a, b, .0028, stoff('#d8d5cc', 0, staub=.1), 'brust', seg=6, karte='schnur')
        if k['art_oben'] == 'regen':
            for s in (-1, 1):
                self.tasche('regentasche' if s < 0 else 'regentasche_r', T, s * 38, h(1.09), .13, .035, .010, self.nur('stoff_oben'), ab=.002, nx=4, ny=3, kante=.004, karte='regentasche')
        if k.get('tasche'):
            self.rucksack()
        if k.get('tuch'):
            m = self.mantel((0, yN - .07, g['hals'][2]), (0, yN + .06, g['hals'][2]), ('hals', 'brust', 'kopf'), schwelle=.4, glatt=6)
            m.R = np.minimum(m.R, .066)
            self.flaeche('tuch', m, -180, 180, .0, .088, 34, 8, .014, .012, self.nur('stoff_tuch'), knochen={'brust': .55, 'hals': .45}, dichte=.7, kante=.004,
                         form_=lambda w, t, q: .008 + .004 * np.sin(q * 11 + w * GRAD * 2) + .018 * (1 - q) + .016 * (1 - q) * np.exp(-(w / 28) ** 2))
        M, H = self.kopfmitte, self.kopfhalb
        if k.get('muetze'):
            wolle = self.je(MUETZEN, .1, rau=.96, mehr=_strick)
            self.kuppel('strickmuetze', M + [0, .006, -.006], H + [.016, .022, .018], lambda w: 14 - 22 * stufe(35, 110, abs(w)), wolle, dicke=.010, nx=32, ny=9,
                        beule=lambda w, e: .06 * max(0, -math.cos(w * GRAD)) * math.sin(max(0, e) * GRAD))
            self.bogen('bund', M + [0, .006, -.006], H + [.020, .024, .022], -180, 180, -6, 12, .004, wolle, nx=34, ny=3)
            b = self.teile[-1]
            unten = lambda x, z: -20 * stufe(35, 110, np.abs(np.arctan2(x, z)) / GRAD) * GRAD * H[1]
            b.v[:, 1] += unten(b.v[:, 0], b.v[:, 2] - M[2])
        if k.get('kappe'):
            self.schirmmuetze()
        if k.get('brille'):
            y = self.augenhoehe - M[1]
            for s in (-1, 1):
                self.bogen('glas' if s < 0 else 'glas_r', M + [0, y, .004], H + [-.002, 0, .010], *sorted((s * 9, s * 45)), -9, 7, .003, self.nur('glas'), nx=10, ny=6, kante=.004)
                b = self.teile[-1].v  # Tropfenform statt Rechteck
                a, d = np.abs(np.arctan2(b[:, 0], b[:, 2] - M[2])) / GRAD, b[:, 1] - self.augenhoehe
                b[:, 1] -= np.where(d < 0, d, d * .5) * np.clip(np.abs(a - 25) / 19, 0, 1) ** 2.2 * .75
                a = np.array([s * (H[0] * .80), self.augenhoehe + .008, M[2] + H[2] * .72])
                self.rohr('buegel' if s < 0 else 'buegel_r', a, np.array([s * (H[0] + .001), self.augenhoehe + .012, g['kopf'][2] - .012]), .0026, hart('#121317', .4, 0, staub=0), 'kopf', seg=6, karte='buegel')
            self.bogen('steg', M + [0, y, .004], H + [-.002, 0, .012], -8, 8, 3, 7, .003, hart('#121317', .4, 0, staub=0), nx=5, ny=2)

    def je(self, farben, staub, vorn=False, **mehr):
        """Maler mit eigener Farbe je Fassung; vorn = in der mittleren Fassung helles Feld über dem Schirm"""
        def mal(q):
            stoff(farben[self.nr], 0, staub=staub, **mehr)(q)
            if vorn and self.nr == 1:
                d = q.p - self.kopfmitte
                q.farbe[(d[:, 2] > .02) & (np.abs(np.arctan2(d[:, 0], d[:, 2])) < .62) & (d[:, 1] > .034)] = [.80, .78, .72]
        return mal

    def nur(self, was):
        """Maler, der erst beim Malen nachsieht, welche Farbe die Fassung hat"""
        def mal(q):
            f = self.farben
            if was == 'glas':
                q.farbe[:] = [.03, .035, .045]
                q.rau[:] = .08
                return
            q.farbe = np.repeat(hexf(f[2] if was == 'stoff_tuch' else f[0])[None], len(q.u), 0)
            if not (self.k['art_oben'] == 'regen' and was == 'stoff_oben'):
                gewebe(q)
            else:
                q.rau[:] = .58
            q.farbe *= falten(q, .6)[:, None]
            if was == 'stoff_tuch':
                q.hoehe += np.sin((q.u + q.v) * 2 * np.pi / .008) * .0005
            altern(q, .12, fett=.35)
        return mal

    def kapuze(self, regen):
        """Kapuze liegt im Nacken: Wulst um den Hals, hinten breit und tief"""
        g = self.gelenke
        m = self.mantel((0, g['hals'][1] - .10, g['hals'][2] - .01), (0, g['hals'][1] + .06, g['hals'][2] - .01), ('hals', 'brust'), schwelle=.6, glatt=5)
        nx, ny = 33, 10
        w = np.linspace(48, 312, nx) * GRAD
        ende = stufe(0, .16, np.linspace(0, 1, nx)) * stufe(1, .84, np.linspace(0, 1, nx))  # läuft vorn neben dem Hals aus
        P = np.zeros((ny, nx, 3))
        hinten = ((1 - np.cos(w)) / 2) ** 1.6 * ende
        for j, q in enumerate(np.linspace(1, 0, ny)):  # q = 1 unten außen, 0 = innere Oberkante
            y = .088 + .030 * hinten * math.cos(q * math.pi / 2) - (.030 + .010 * ende + .150 * hinten) * q ** 1.25
            r = np.minimum(m.r(w, .09), .075) + .008 + (.012 * ende + .060 * hinten) * math.sin(q * math.pi) ** .7 + (.018 + .030 * hinten) * q
            P[j] = m.a + np.outer(y, [0, 1, 0]).reshape(-1, 3) + (r * np.sin(w))[:, None] * m.x + (r * np.cos(w))[:, None] * m.z
            P[j] += ((np.sin(w * 5) * .003 * math.sin(q * math.pi))[:, None]) * [0, 1, 0]
        v, f, uv = schale(P, .012, .004)
        self.dazu(Teil('kapuze', v, f, uv, f, self.fix(len(v), {'brust': .85, 'hals': .15}), self.nur('stoff_oben'), .7))

    def rucksack(self):
        k, T, h = self.k, self.T, self.h
        farbe = k['tasche']
        s = stoff(farbe, .010, staub=.35)
        self.tasche('sack', T, 180, h(1.22), .27, .40, .15, s, ab=.004, nx=8, ny=9, kante=.035, knochen={'brust': .7, 'bauch': .3}, dichte=.75)
        self.tasche('fach', T, 180, h(1.13), .21, .17, .045, s, ab=.150, nx=6, ny=5, kante=.018, knochen={'brust': .7, 'bauch': .3}, dichte=.8)
        P = self.punkte[(self.punkte[:, 0] > 0) & (self.pw[:, [NR['brust'], NR['schulterL'], NR['oberarmL']]].sum(1) > .5)]
        z0, x0 = T.a[2], .088
        reihen = []
        for q in np.linspace(0, 1, 23):
            reihe = []
            for dx in (-.024, 0, .024):
                if q < .45:  # vorn hoch
                    t = q / .45
                    w = (30 + 52 * (1 - t) ** 2) * GRAD + dx * 6
                    reihe.append(T.ort(np.array(w), np.array(h(1.12 + .27 * t)), .008))
                elif q > .7:  # hinten hinunter
                    t = (q - .7) / .3
                    reihe.append(T.ort(np.array(math.pi - 30 * GRAD - dx * 6), np.array(h(1.42 - .30 * t)), .010))
                else:
                    t = (q - .45) / .25
                    x, z = x0 + dx, z0 + .070 * math.cos(t * math.pi)
                    ab = np.hypot(P[:, 0] - x, P[:, 2] - z)
                    reihe.append(np.array([x, np.percentile(P[ab < max(.014, ab.min() + .004), 1], 92) + .010, z]))
            reihen.append(reihe)
        O = np.array(reihen)
        def heraus(O):  # nirgends im Körper: seitlich am Rumpf, oben auf der Schulter
            q = O - T.a
            t = q[..., 1]
            r, w = np.hypot(q[..., 0], q[..., 2]), np.arctan2(q[..., 0], q[..., 2])
            soll = T.r(w, np.clip(t, 0, T.L)) + .009
            seite = t < h(1.37)
            k = np.where(seite & (r < soll), soll / np.maximum(r, .01), 1)
            O = O.copy()
            O[..., 0], O[..., 2] = T.a[0] + q[..., 0] * k, T.a[2] + q[..., 2] * k
            for i, j in np.argwhere(~seite):
                ab = np.hypot(P[:, 0] - O[i, j, 0], P[:, 2] - O[i, j, 2])
                if ab.min() < .012:
                    O[i, j, 1] = max(O[i, j, 1], np.percentile(P[ab < .014, 1], 95) + .009)
            return O
        for _ in range(8):
            O[1:-1] = (O[:-2] + 2 * O[1:-1] + O[2:]) / 4
            O = heraus(O)
        O = O[:, ::-1]  # Vorderseite nach außen
        v, f, uv = schale(O, .008, .003)
        t = Teil('gurt', v, f, uv, f, self.naechste(v, ('oben',)), stoff('#23272a', .005, staub=.3))
        n = self.glatt(t)
        mitte = np.array([x0, h(1.25) + T.a[1], z0])
        if ((v - mitte) * n).sum(1).mean() < 0:
            t.f = t.fuv = f[:, ::-1]
        self.dazu(t, spiegel=True)

    def schirmmuetze(self):
        k, M, H = self.k, self.kopfmitte, self.kopfhalb
        E = np.array([H[0] + .004, H[1] + .009, H[2] + .006])

        def naehte(q):
            q.hoehe += np.abs(np.sin(np.arctan2(q.p[:, 0], q.p[:, 2] - M[2]) * 3)) ** .15 * .0015
        m = self.je(KAPPEN, .15, vorn=True, rau=.9, mehr=naehte)
        self.kuppel('kappe', M + [0, .002, 0], E, lambda w: 9 - 6 * stufe(60, 140, abs(w)), m, dicke=.006, nx=30, ny=8, beule=lambda w, e: .03 * max(0, math.cos(w * GRAD)) * math.sin(max(0, e) / 90 * math.pi))
        w = np.linspace(-74, 74, 15) * GRAD
        P = np.zeros((5, 15, 3))
        for j, q in enumerate(np.linspace(0, 1, 5)):
            r = 1 + q * .68 * np.cos(w * .98) ** .8
            y = M[1] + .008 + E[1] * math.sin(9 * GRAD) - q * .022 * np.cos(w) - np.sin(w) ** 2 * (.001 + .014 * q)
            P[j] = np.stack([np.sin(w) * E[0] * (1 + q * .08) * .97, y, M[2] + np.cos(w) * E[2] * .97 * r], 1)
        P = P[::-1]
        for n, Q in (('schirm', P), ('schirm_unten', P[::-1] - [0, .004, 0])):
            v, f, uv = schale(Q, .0035, .0015)
            self.dazu(Teil(n, v, f, uv, f, self.fix(len(v), 'kopf'), m))

    # ---------- Malen ----------
    def mal_kopf(self, q):
        bart = self.k['bart']
        self.k = dict(self.k, bart=0)
        super().mal_kopf(q)
        self.k = dict(self.k, bart=bart)
        self.haut_leben(q)
        # Wangen, Nase und Ohren sind besser durchblutet, Stirn und Nase glänzen etwas mehr
        x, y, z = np.abs(q.p[:, 0]), q.p[:, 1] - self.augenhoehe, q.p[:, 2] - self.gelenke['kopf'][2]
        rot = np.maximum(np.exp(-((x - .042) / .020) ** 2 - ((y + .042) / .020) ** 2) * stufe(.02, .05, z), np.exp(-(x / .016) ** 2 - ((y + .040) / .016) ** 2) * stufe(.06, .08, z))
        rot = np.maximum(rot, stufe(.066, .078, x) * stufe(-.075, -.055, y) * stufe(.03, .01, y) * .7)
        q.farbe = q.farbe * (1 + rot[:, None] * np.array([.02, -.17, -.15]))
        q.rau -= .09 * np.exp(-(x / .035) ** 2) * stufe(-.05, -.03, y) * stufe(.04, .07, z) * stufe(.05, .03, y)
        if bart <= 0:
            return
        # Bart: Kinn, Kiefer und Oberlippe mit weichem Rand aus einzelnen Haaren, Lippen frei
        x, y, z = np.abs(q.p[:, 0]), q.p[:, 1] - self.augenhoehe, q.p[:, 2] - self.gelenke['kopf'][2]
        rand = -.046 - .030 * stufe(.055, .020, x) - .006 * stufe(.02, 0, x)
        n = rausch(q.p, .014, 2) - .5
        flaeche = stufe(rand + .012, rand - .016, y + n * .016) * stufe(-.005, .035, z) * stufe(-.150, -.118, y)
        lippe = stufe(1.25, .85, np.hypot(x / .026, (y + .0705) / .0085))
        haar = .45 + .55 * rausch(q.p * [1, .45, 1], .0024, 2)
        a = np.clip(flaeche * haar * (1 - lippe) * min(bart, 1.4), 0, .82)[:, None]
        q.farbe = q.farbe * (1 - a) + hexf(self.k['haar']) * .9 * a
        q.rau += a[:, 0] * .2

    def haut_leben(self, q):
        """Hautton der Fassung, Flecken und Poren. Matt: Mit Rauheit .55 glänzten die Gesichter in der Abendsonne wie Plastik"""
        n, w = rausch(q.p, .0032, 2) - .5, rausch(q.p + 2.9, .028, 3) - .5
        q.farbe = q.farbe * np.array(HAUTTON[self.k.get('herkunft') if self.k.get('herkunft') in HAUTTON else None][self.nr])
        q.farbe = q.farbe * (1 + w[:, None] * np.array([.10, .22, .24]) + (n * .12)[:, None])
        q.farbe = np.clip(q.farbe * .90 + (q.farbe @ np.array([.3, .59, .11]))[:, None] * .10, 0, 1)
        q.hoehe += n * .0006
        q.rau = np.maximum(q.rau, .70) + n * .10

    def mal_haut(self, q):
        q.farbe = Bild(self.k['haut']).hol(q.u, q.v)
        q.hoehe += (rausch(q.p, .004, 2) - .5) * .0003
        self.haut_leben(q)
        altern(q, .05, fett=.15)

    def mal_haar(self, q):
        b = Bild(self.k['frisur'] + '.png').hol(q.u, q.v) @ np.array([.3, .59, .11])
        rel = np.clip(b / max(np.median(b), .02), .3, 2.2) ** .8
        q.farbe = np.clip(hexf(self.k['haar']) * rel[:, None], 0, 1)
        q.rau[:] = .84
        q.hoehe += (rel - 1) * .0012

    def mal_auge(self, q):
        q.farbe = Bild('eyes_brown.png').hol(q.u, q.v)
        q.rau[:] = .15

    def mal_schuh(self, q):
        """Schlichter Schuh ohne Zeichen: helle Sohle, Kappe und Schnürung nach dem Ort am Fuß"""
        f = hexf(self.k['schuhe'])
        leder = self.k['schuh'] in ('shoes_shoes01', 'shoes_shoes04')
        q.farbe = np.repeat(f[None], len(q.u), 0)
        q.rau[:] = .5 if leder else .8
        s = 1 if q.p[:, 0].mean() > 0 else -1
        del s
        x = np.abs(q.p[:, 0]) - abs(self.gelenke['fussL'][0]) - (q.p[:, 2] - self.gelenke['fussL'][2]) * .18
        z = q.p[:, 2] - self.gelenke['fussL'][2]
        sohle = stufe(.030, .026, q.p[:, 1])[:, None]
        schnur = (np.abs(x) < .022) & (z > .03) & (z < .115) & (q.n[:, 1] > .25)
        band = (np.sin(z * 2 * np.pi / .017) > .1) & schnur
        q.farbe[schnur] *= .75
        q.farbe[band] = [.80, .79, .75] if not leder else f * .45
        q.hoehe += band * .0016
        naht_ = stufe(.0025, .001, np.abs(z - .125 + x * x * 9)) * (q.n[:, 1] > 0)
        q.hoehe -= naht_ * .0010
        q.farbe *= (1 - .35 * naht_)[:, None]
        q.farbe = q.farbe * (1 - sohle) + (np.array([.80, .79, .75]) if not leder else np.array([.07, .055, .045])) * sohle
        q.hoehe += (rausch(q.p, .010, 2) - .5) * .0012
        altern(q, .30, fett=.3)

    def mal_hose(self, q):
        name = self.k['kleid']
        b = Bild(name + '.jpg').hol(q.u, q.v) @ np.array([.3, .59, .11])
        n = Bild(name + '_normal.jpg').hol(q.u, q.v) * 2 - 1
        q.nq = n[:, :2] / np.maximum(n[:, 2:3], .3)
        q.farbe = np.clip(hexf(self.farben[1]) * (np.clip(b / np.median(b), .35, 1.7) ** .55)[:, None], 0, 1)
        # Oberschenkel und Knie sind ausgewaschen, dazu die schräge Bindung von Köper
        y = q.p[:, 1] / self.gelenke['hals'][1]
        q.farbe *= (1 + .26 * np.exp(-((y - .42) / .11) ** 2) * stufe(.1, .8, q.n[:, 2]) - .10 * stufe(.10, .04, y))[:, None]
        q.farbe *= (1 + .07 * np.sin((q.p[:, 1] + (q.p[:, 0] + q.p[:, 2]) * .7) * 2 * np.pi / .007))[:, None]
        gewebe(q, .005)
        altern(q, .25, fett=.3)

    def mal_hemd(self, q):
        """Hemd unter der offenen Jacke: feine Streifen aus der Vorlage, neue Farbe"""
        b = Bild(self.k['kleid'] + '.jpg').hol(q.u, q.v) @ np.array([.3, .59, .11])
        t = stufe(.10, .30, b)[:, None]
        q.farbe = hexf(self.farben[2]) * (.45 + .55 * t)
        gewebe(q)
        altern(q, .1, fett=.3)

    def mal_oben(self, q):
        art, f = self.k['art_oben'], [hexf(c) for c in self.farben]
        name = self.k['kleid']
        g = self.gelenke
        y, x, z = q.p[:, 1], q.p[:, 0], q.p[:, 2]
        arm = np.clip((np.abs(x) - np.abs(g['oberarmL'][0])) / (np.abs(g['handL'][0]) - np.abs(g['oberarmL'][0])), 0, 1)
        vorn = z > g['brust'][2]
        taille = y / g['hals'][1]
        q.farbe = np.repeat(f[0][None], len(x), 0)
        q.rau[:] = .9
        eigen = art in ('shirt', 'hoodie', 'regen', 'strick')
        if eigen:  # die Vorlage ist glatt und trägt ein Firmenzeichen: Falten selbst machen, Farbe gar nicht übernehmen
            q.farbe *= falten(q, 1.0 if art != 'strick' else .5)[:, None]
        else:
            n = Bild(name + '_normal.jpg').hol(q.u, q.v) * 2 - 1
            q.nq = n[:, :2] / np.maximum(n[:, 2:3], .3)
        if art == 'shirt' and self.nr:
            q.farbe *= (1 - .25 * stufe(.972, .980, taille) * (arm < .05))[:, None]
        elif art == 'shirt':
            k = stufe(.972, .980, taille) * (arm < .05)
            ringe = ((taille > .80) & (taille < .86)) if self.k.get('tasche') is None else (np.sin(y * 2 * np.pi / .045) > .55)
            q.farbe = np.where((ringe & (arm < .02))[:, None], f[2] * falten(q, 0)[:, None], q.farbe)
            q.farbe = q.farbe * (1 - .25 * k[:, None])
        if art == 'karo':
            a, b_ = np.sin(q.u * 2 * np.pi * 17), np.sin(q.v * 2 * np.pi * 17)
            t = .5 * (stufe(-.15, .15, a) + stufe(-.15, .15, b_))
            q.farbe = f[0] * (1 - t[:, None]) + (f[0] * .22 + f[2] * .30) * t[:, None]
            fein = np.maximum(stufe(.985, .998, np.sin(q.u * 2 * np.pi * 17 + .9)), stufe(.985, .998, np.sin(q.v * 2 * np.pi * 17 + .9)))[:, None] * .55
            q.farbe = q.farbe * (1 - fein) + np.array([.85, .80, .66]) * fein
        if art in ('jacke', 'karo', 'bluse'):
            b = Bild(name + '.jpg').hol(q.u, q.v) @ np.array([.3, .59, .11])
            if art == 'jacke':
                q.farbe *= (np.clip(b / np.median(b), .4, 1.6) ** .7)[:, None]
            q.farbe *= falten(q, .22)[:, None]
        if art in ('karo', 'bluse'):  # Knopfleiste
            leiste = stufe(.0022, .0008, np.abs(np.abs(x) - .016)) * vorn * (arm < .01)
            q.hoehe -= leiste * .001
            q.farbe *= (1 - .35 * leiste)[:, None]
            knopf = (np.hypot(x, (y % .085) - .042) < .0055) & vorn
            q.farbe[knopf] = [.80, .77, .70]
            q.hoehe += knopf * .001
        if art == 'hoodie':
            q.hoehe += (rausch(q.p, .006, 2) - .5) * .0010
        if art == 'strick':
            r = np.abs(np.sin(q.u * 640 * 2 * np.pi / 26))
            q.hoehe += r * .0012
            q.farbe *= (.82 + .24 * r)[:, None]
            m = (np.abs(taille - .86) < .022) & (np.sin(np.arctan2(x, z - g['brust'][2]) * 26 + (y - .86 * g['hals'][1]) * 180) > 0) & (arm < .5)
            q.farbe[m] = f[2] * .9
        if art == 'regen':
            q.rau[:] = .58
            oben_ = stufe(.846, .850, taille)[:, None]
            q.farbe = q.farbe * (1 - oben_) + (q.farbe * .82) * oben_
            naht_ = stufe(.0035, .0012, np.abs(y - .848 * g['hals'][1])) * (arm < .35)
            zip_ = (np.abs(x) < .007) & vorn
            q.farbe[zip_] = f[2]
            q.hoehe += zip_ * (np.sin(y * 2 * np.pi / .005) * .0006 + .001) - naht_ * .0012
            q.farbe *= (1 - .3 * naht_)[:, None]
        if art in ('hoodie', 'strick', 'regen'):  # Bündchen
            b = np.maximum(stufe(.90, .93, arm), stufe(g['becken'][1] - .015, g['becken'][1] - .035, y) * (arm < .3))
            if art != 'regen':
                q.hoehe += b * np.sin(np.where(arm > .5, np.arctan2(z, y), np.arctan2(x, z)) * 90) * .0008
            q.farbe *= (1 - .18 * b)[:, None]
        self.muster(q, MUSTER.get(art, ('',) * 3)[self.nr], arm, vorn, taille)
        if art != 'regen':
            gewebe(q, .007 if art in ('hoodie', 'strick') else .0045, 1.3 if art in ('hoodie', 'strick') else 1)
        altern(q, .12, fett=.35)

    def muster(self, q, was, arm, vorn, taille):
        """Aufdruck, Streifen und Farbfelder. Nur Farbe: Alle Fassungen teilen sich eine Normale"""
        x, y, z = q.p.T
        f = [hexf(c) for c in self.farben]
        zweite = f[2] if np.abs(f[2] - f[0]).sum() > .35 else np.array([.80, .78, .72]) if f[0].mean() < .45 else np.array([.12, .13, .16])
        licht = (q.farbe.mean(1) / max(f[0].mean(), .02))[:, None]
        def farb(a, c): q.farbe = q.farbe * (1 - a[:, None]) + np.clip(c * licht, 0, 1) * a[:, None]
        if was == 'stepp':
            r = np.abs(np.sin(np.pi * (y + .010 * np.sin(x * 23)) / .070))
            q.farbe *= (.62 + .48 * r ** .45)[:, None]
        if was == 'block':
            farb(np.where(arm > .02, stufe(.30, .29, arm), stufe(.838, .842, taille)), zweite)
        if was == 'raglan':
            farb(stufe(.0, .02, arm), zweite)
        if was == 'streifen':
            farb(np.maximum(((taille > .800) & (taille < .822) | (taille > .834) & (taille < .845)) * (arm < .02), ((arm > .30) & (arm < .35) | (arm > .38) & (arm < .405))) * 1., zweite)
        if was == 'reflex':
            farb(np.maximum(((taille > .775) & (taille < .800)) * (arm < .02), (arm > .48) & (arm < .56)) * 1., np.array([.70, .72, .70]))
        if was == 'punkte':
            r = .024
            farb(stufe(.0052, .0040, np.hypot((y + x * .5) % r - r / 2, (np.arctan2(x, z) * .14 - y * .5) % r - r / 2)), zweite)
        if was == 'gitter':
            w = np.arctan2(x, z) * .14
            farb(np.maximum(stufe(.0030, .0020, np.abs(y % .036 - .018)), stufe(.0030, .0020, np.abs(w % .036 - .018))) * .8, zweite)
        if was == 'druck':
            h = y - .845 * self.gelenke['hals'][1]
            nah = arm < .02
            a = np.where(vorn, druckbild(x, h, (('VOLLGAS', 104), ('MOTOCROSS', 54))), druckbild(-x, h - .02, (('450', 250),))) * nah
            farb(a * (.72 + .28 * stufe(.35, .55, rausch(q.p, .02, 2))), zweite)


def rahmen(g):
    from baue import rahmen as r
    return [float(x) for x in r(g)]


def sammle(teile):
    from baue import sammle as s
    return s(teile, 'koerper')


def baue(name, nur_bilder=False):
    t0 = time.time()
    k = LEUTE[name]
    F = Zivil(name, k)
    F.farben = k['farben'][0]
    B = Blatt(F.teile, G, F.fest, FREI, dichte_max=700)
    B.raster()
    B.verdecke(richtungen=48)
    # Verdeckte Haut unter der Kleidung weglassen
    ao = B.flaeche(B.ao)
    for t in F.teile:
        if t.name in ('haut', 'arme', 'hose', 'hemd'):
            q = np.clip(t.blatt[t.fuv].mean(1).astype(int), 0, G - 1)
            e = np.clip(t.blatt[t.fuv].astype(int), 0, G - 1)
            s = np.maximum(ao[q[:, 1], q[:, 0]], ao[e[..., 1], e[..., 0]].max(1)) > .03
            t.f, t.fuv = t.f[s], t.fuv[s]
    os.makedirs(AUS, exist_ok=True)
    for i in (1, 2, 0):
        F.farben, F.nr = k['farben'][i], i
        B.male()
        B.karten(AUS, name, .55)
        if i:
            os.replace(f'{AUS}/{name}_farbe.jpg', f'{AUS}/{name}_farbe{i}.jpg')
    # Haarbild mit Deckung in halber Auflösung der Vorlage
    x, y, w, h = HAAR
    a = Image.open(os.environ.get('ARA3D', '') + f'/textures/{k["frisur"]}.png').convert('RGBA').resize((512, 512), Image.LANCZOS)
    a = np.asarray(a, np.float32) / 255
    grau = a[..., :3] @ np.array([.3, .59, .11])
    dicht = a[..., 3] > .5
    rel = np.clip(grau / max(np.median(grau[dicht]), .02), .3, 2.2) ** .8
    c = np.clip(hexf(k['haar']) * rel[..., None], 0, 1)
    c[a[..., 3] < .05] = hexf(k['haar']) * .8
    b = Image.fromarray((np.dstack([c, np.clip(a[..., 3] * 1.25, 0, 1)]) * 255).astype(np.uint8))
    b.quantize(200, method=Image.Quantize.FASTOCTREE).save(f'{AUS}/{name}_haar.png', optimize=True)
    if nur_bilder:
        print(f'{name}: Bilder {time.time() - t0:.1f} s', flush=True)
        return

    haare = [t for t in F.teile if t.name == 'haare']
    rest = [t for t in F.teile if t.name != 'haare']
    # Vorlage der Fernstufen: alles weg, was in Falten, im Mund oder unter dem Stoff liegt, sonst sticht es beim Vereinfachen durch
    fern = []
    for t in rest:
        if t.name in ('schnur', 'schnur_r', 'schirm_unten'):
            continue
        e = np.clip(t.blatt[t.fuv].astype(int), 0, G - 1)
        licht = ao[e[..., 1], e[..., 0]].mean(1)
        s = licht > {'haut': .16, 'arme': .42, 'hemd': .12, 'hose': .10, 'oben': .06, 'haende': .10}.get(t.name, -1)
        u = Teil(t.name, t.v, t.f[s], t.uv, t.fuv[s], t.w, None)
        u.n, u.blatt = t.n, t.blatt
        fern.append(u)
    G_ = Glb()
    wurzel = G_.knoten(name, extras=dict(gross=float(F.kopfpunkte[:, 1].max())))
    ids = []
    for i, n in enumerate(NAMEN):
        e = ELTERN[i]
        ids.append(G_.knoten(n, wurzel if e < 0 else ids[e], F.gelenke[n] - (0 if e < 0 else F.gelenke[NAMEN[e]])))
    for s in 'LR':
        g = getattr(F, 'griff' + s)
        G_.knoten('griff' + s, ids[NR['hand' + s]], g['ort'] - F.gelenke['hand' + s], rotation=rahmen(g))
    G_.knoten('augen', ids[4], np.array([0, F.augenhoehe, F.nase - .03]) - F.gelenke['kopf'])
    ibm = np.tile(np.eye(4, dtype='<f4'), (21, 1, 1))
    for i, n in enumerate(NAMEN):
        ibm[i, :3, 3] = -F.gelenke[n]
    G_.j['skins'].append(dict(inverseBindMatrices=G_.feld(ibm.transpose(0, 2, 1).reshape(21, 16).astype('<f4'), 'MAT4'), joints=ids, skeleton=ids[0]))
    prim, zahl = [], {}
    gruppen = [('koerper', rest), ('koerperfest', fern), ('haar', haare)]
    if haare:  # Ferne ohne Ausschnitt: nur dichte Haarflächen
        t = haare[0]
        q = np.clip((t.blatt[t.fuv].mean(1) - [x, y]) / [w, h] * 512, 0, 511).astype(int)
        e = np.clip((t.blatt[t.fuv] - [x, y]) / [w, h] * 512, 0, 511).astype(int)
        deck = (a[q[:, 1], q[:, 0], 3] + a[e[..., 1], e[..., 0], 3].mean(1)) / 2 > .55
        fest = Teil('haarfest', t.v, t.f[deck], t.uv, t.fuv[deck], t.w, None)
        fest.n, fest.blatt = t.n, t.blatt
        gruppen.append(('haarfest', [fest]))
    for stoff_, teile in gruppen:
        P, N, U, J, W, D = sammle(teile)
        if P is None:
            continue
        zahl[stoff_] = len(D)
        prim.append(dict(attributes=dict(POSITION=G_.feld(P.astype('<f4'), 'VEC3', True), NORMAL=G_.feld(N.astype('<f4'), 'VEC3'), TEXCOORD_0=G_.feld((U / G).astype('<f4'), 'VEC2'),
                                         JOINTS_0=G_.feld(J.astype('<u2'), 'VEC4'), WEIGHTS_0=G_.feld(W.astype('<f4'), 'VEC4')),
                         indices=G_.feld(D.astype('<u4').ravel(), 'SCALAR'), material=G_.material(stoff_)))
    G_.j['meshes'].append(dict(name=name + '_0', primitives=prim))
    G_.knoten(name + '_0', None, mesh=0, skin=0)
    G_.schreibe(f'{AUS}/{name}.glb')
    print(f'{name}: {zahl} Dreiecke, Dichte {B.dichte:.0f}, Höhe {F.kopfpunkte[:, 1].max():.2f} m, {time.time() - t0:.1f} s', flush=True)


if __name__ == '__main__':
    for n in [a for a in sys.argv[1:] if not a.startswith('-')] or list(LEUTE):
        baue(n, '--bilder' in sys.argv)
