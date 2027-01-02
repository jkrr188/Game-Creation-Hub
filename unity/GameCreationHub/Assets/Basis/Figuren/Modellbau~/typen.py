"""Modul: Aussehen der Soldaten und von Mara (Farben, Helm, Weste, Taschen)
Fünf KORDON-Einheiten und Mara. KORDON ist erfunden, keine echten Abzeichen."""
import math
import numpy as np
from baukasten import hexf, schrift, stufe, kratzer, rausch, stempel
from figuren import GRAD, NR, Figur, aufdruck, altern, hart, leucht, molle, naht, norm, stoff, hexl

GELB = '#e2ee4a'
NAME = schrift('KORDON', 512, 128)
NUMMER = schrift('K7', 256, 128)


def zeichen_bild():
    """Erfundenes Zeichen: offener Ring mit Balken"""
    y, x = np.mgrid[0:128, 0:128] / 64 - 1
    r = np.hypot(x, y)
    ring = stufe(.10, .06, np.abs(r - .62)) * ((np.abs(x) > .22) | (y > 0))
    return np.maximum(ring, (np.abs(x) < .09) * (y > -.9) * (y < .18)).astype(np.float32)


ZEICHEN = zeichen_bild()
DUNKEL, HELL = hexf('#10141c'), hexf('#eef1e4')

TYPEN = {
    # Streife: hellblaues Hemd, Einsatzmütze, Weste mit Signalstreifen
    'soldat': dict(muskel=.62, gewicht=.5, alter=.18, hemd='#a6c4ea', hose='#1f2b49', weste='#1a2233', ruest='#12161f', signal=GELB, haut='skin_middleage_caucasian_male.jpg', haar='#2c211a', waffe='gewehr'),
    # Greifer: Sturmhaube, rote Armbinden, schlank und schnell
    'sturm': dict(muskel=.72, gewicht=.36, alter=.05, hemd='#2b3852', hose='#1f2b45', weste='#191d26', ruest='#11151c', signal='#e2321f', haube='#15171c', haut='skin_young_caucasian_male.jpg', haar='#1c1613', waffe='mp'),
    # Rammtrupp: breit, geschlossener Panzerhelm, orange Schultern
    'schwer': dict(muskel=.95, gewicht=.78, alter=.2, gross=1.05, hemd='#20242e', hose='#1a1e27', weste='#15181f', ruest='#14161b', platte='#2c3340', helm='#262b36', signal='#ff7a1c', schulter='#d2601a', haube='#101216', waffe='mg'),
    # Schildträger: weißer Helm mit Klappvisier, Körperschutz
    'schild': dict(muskel=.8, gewicht=.6, alter=.25, hemd='#2c3c5e', hose='#263452', weste='#2f3e5e', ruest='#151a24', platte='#4a5c80', helm='#eef1f4', signal=GELB, haut='skin_middleage_caucasian_male.jpg', haube='#20242c', waffe='pistole'),
    # Scharfschütze: grauer Umhang mit Kapuze, Schutzbrille mit rotem Glas
    'schuetze': dict(muskel=.55, gewicht=.38, alter=.1, hemd='#3a4454', hose='#2a3240', weste='#2a3240', ruest='#20262f', tuch='#8a949c', signal='#ff3a2a', haube='#232a33', haut='skin_young_caucasian_male.jpg', tarn=('#2c3440', '#525c6a'), waffe='langgewehr'),
    # Infizierter: zerrissene, blutige Alltagskleidung, blasse Haut, leuchtende Augen
    'infiziert': dict(muskel=.45, gewicht=.22, alter=.35, hemd='#5d5046', hose='#3a3934', ruest='#241d18', nackte_haende=True, haut='skin_old_caucasian_male.jpg', hautton='#b4c4c2', hemd2='#5a5349', haar='#2b2621', kurzhaar=.75, stiefel='#2a2119', staub=1.1, bart=.35),
    # Mara, Widerstand: Feldjacke, Strickmütze, senfgelbes Halstuch, Umhängetasche, Kopfhörer mit Mikrofon
    'mara': dict(art='female', muskel=.55, gewicht=.42, alter=.12, gross=.985, hemd='#5a5d44', hose='#2e3138', ruest='#3a2a1d', nackte_haende=True, haut='skin_young_caucasian_female.jpg', hemd2='#8d8676', haar='#3a2115', bart=0,
                 stiefel='#3b2a1e', tuch='#c08a2a', muetze='#4a3036', staub=.7, knie=True),
}


def streifen(farbe, staerke=.05):
    """Reflexband: hell, feines Raster, leuchtet schwach"""
    def mehr(q):
        q.farbe[:] = hexl(farbe)
        mitte = np.abs(q.v - (q.lo[1] + q.hi[1]) / 2)
        silber = mitte < (q.hi[1] - q.lo[1]) * .16
        q.farbe[silber] = [.78, .8, .8]
        q.rau[:] = np.where(silber, .32, .6)
        q.leucht[:] = staerke
        q.hoehe += np.sin((q.u + q.v) * 2 * np.pi / .003) * np.sin((q.u - q.v) * 2 * np.pi / .003) * .00012
    return stoff(farbe, naht_ab=.003, staub=.35, mehr=mehr)


def ruesten(F):
    k, G, g = F.k, F.gelenke, F.gross
    yB, yN = G['becken'][1], G['hals'][1]
    z0 = float(np.median(F.punkte[(F.pw[:, NR['brust']] > .6)][:, 2]))
    T = F.mantel((0, yB - .1 * g, z0), (0, yN + .02 * g, z0), ('becken', 'bauch', 'brust', 'oberschenkelL', 'oberschenkelR'), schwelle=.72, glatt=3)
    F.T = T

    def h(y):  # alte Körperhöhe (Meter bei 1,78 m) → Lage auf der Rumpfachse
        return y * g - T.a[1]
    from baukasten import Mantel
    nk = Mantel(F.p[(F.haut_w[:, [NR['hals'], NR['brust']]].sum(1) > .7)], (0, G['hals'][1] - .13 * g, G['hals'][2] - .01), (0, G['hals'][1] + .10 * g, G['hals'][2] - .01), glatt=2)
    if F.typ != 'mara':
        F.flaeche('unterhemd', nk, -180, 180, .02, (.150 if F.typ in ('soldat', 'infiziert', 'mara') else .200) * g, 26, 9, .0035, .004, stoff(k.get('hemd2', '#14161a'), 0, staub=.1),
                  knochen={'brust': .5, 'hals': .5}, kante=.001, dichte=.6)
    if F.typ == 'infiziert':
        return
    if F.typ == 'mara':
        zivil(F, T, h)
        return
    V, R = k['weste'], k['ruest']
    platten = F.typ == 'schwer'
    bein = {s: F.mantel(G['oberschenkel' + s], G['unterschenkel' + s], ('oberschenkel' + s,), glatt=2) for s in 'LR'}
    wade = {s: F.mantel(G['unterschenkel' + s], G['fuss' + s] - [0, .02, 0], ('unterschenkel' + s, 'fuss' + s), glatt=2) for s in 'LR'}
    oarm = F.mantel(G['oberarmL'], G['unterarmL'], ('oberarmL', 'schulterL'), vorn=(1, .6, 0), schwelle=.55, glatt=2, rand=.05)
    uarm = F.mantel(G['unterarmL'], G['handL'], ('unterarmL',), vorn=(1, .6, 0), glatt=2)
    F.arm = oarm

    weste = F.typ in ('soldat', 'sturm', 'schwer', 'schild')
    if weste:
        dick = .030 if platten else .024

        def oben_v(w):  # Halsausschnitt und Armlöcher
            a = abs(w)
            return h(1.405) - stufe(30, 10, a) * .035 * g - stufe(48, 80, a) * .115 * g

        def oben_h(w):
            a = abs(((w - 180 + 180) % 360) - 180)
            return h(1.455) - stufe(24, 6, a) * .012 - stufe(46, 80, a) * .165 * g
        druck_v = [(NAME, (.0, (.287 * g)), (.17, .042), DUNKEL, HELL)] if F.typ in ('soldat', 'sturm') else []
        druck_h = [(NAME, (.0, (.287 * g)), (.27, .068), DUNKEL, HELL)]
        breit = None

        def druck(liste):  # Mitte der Karte als Nullpunkt
            def mehr(q):
                m = (q.lo[0] + q.hi[0]) / 2
                for b, (x, y), gr, gd, zz in liste:
                    aufdruck(q, b, (m + x, q.lo[1] + y), gr, gd, zz)
            return mehr
        del breit
        F.flaeche('weste_vorn', T, -86, 86, h(1.075), h(1.42), 27, 16, .024, dick, stoff(V, .010, (.08, .25 * g), staub=.45, mehr=druck(druck_v)), oben=oben_v, kante=.007, glaetten=3)
        F.flaeche('weste_hinten', T, 94, 266, h(1.075), h(1.46), 27, 16, .024, dick, stoff(V, .010, (.08, .24 * g), staub=.45, mehr=druck(druck_h)), oben=oben_h, kante=.007, glaetten=3)
        F.flaeche('weste_seite', T, 74, 106, h(1.09), h(1.24), 7, 7, .030, .016, stoff(V, .006, (.02, .13)), spiegel=True)
        # Schultergurte: Band von der Vorderkante über die nackte Schulter zur Rückenplatte
        P = F.punkte[(F.punkte[:, 0] > 0) & (F.pw[:, [NR['brust'], NR['schulterL'], NR['oberarmL']]].sum(1) > .5)]
        ort = []
        for zz in np.linspace(-1, 1, 13):
            reihe = []
            for i, x in enumerate(np.linspace(.092, .142, 5) * g):
                z = z0 + .004 - zz * .074 * g
                ab = np.hypot(P[:, 0] - x, P[:, 2] - z)
                y = np.percentile(P[ab < max(.014 * g, ab.min() + .004), 1], 92) + .017
                p = np.array([x, y, z])
                if abs(zz) > .99:
                    w = (x / (.117 * g) * (30 if zz < 0 else 27)) * GRAD
                    p = T.ort(np.array(w if zz < 0 else math.pi - w), np.array(h(1.385 if zz < 0 else 1.425)), .030)
                reihe.append(p)
            ort.append(reihe)
        ort = np.array(ort)
        for _ in range(3):
            ort[1:-1] = (ort[:-2] + 2 * ort[1:-1] + ort[2:]) / 4
        from baukasten import Teil, schale
        v, f, uv = schale(ort, .014, .004)
        F.dazu(Teil('schultergurt', v, f, uv, f, F.naechste(v), stoff(V, .007, staub=.6)), spiegel=True)
        if not platten:
            for i, w in enumerate((-27, 0, 27)):
                for n, b2 in (('magazin', .0), ('klappe', .008)):
                    if n == 'magazin':
                        F.tasche('magtasche' if i == 0 else f'magtasche{i}', T, w, h(1.185), .076 * g, .135, .036, stoff(R, .006, staub=.4, mehr=None), ab=.022, karte='magtasche', nx=5, ny=5)
                    else:
                        F.tasche('magklappe' if i == 0 else f'magklappe{i}', T, w, h(1.236), .080 * g, .046, .042, stoff(V, .005), ab=.022, karte='magklappe', kante=.006)
            F.tasche('rueckentasche', T, 180, h(1.150), .20, .11, .045, stoff(R, .008, staub=.55), ab=.022, nx=6, ny=5)
        # Funkgerät mit Antenne und Schlaufe
        o, quer, hoch, raus = F.tasche('funk', T, 40, h(1.335), .058, .105, .036, hart(R, .5, .35, mehr=lambda q: _funk(q)), ab=.022, kante=.004)
        spitze = o + hoch * .20 + raus * .012 - quer * .016
        F.rohr('antenne', o + hoch * .045 + raus * .018 - quer * .016, spitze, .0048, hart('#0c0d10', .7, .1), F_g(F, o), r1=.003, seg=7)
        F.tasche('ifak', T, -78, h(1.15), .10, .12, .05, stoff(R, .008, mehr=_kreuz), ab=.032, nx=5, ny=5)
    # Unterhemd im Kragen, Gürtel mit Taschen, Holster
    F.flaeche('guertel', T, -180, 180, h(1.0), h(1.045), 34, 3, .012, .010, stoff(R, .004, staub=.4, mehr=_schnalle), knochen='becken', kante=.002)
    if F.typ != 'schwer':
        F.tasche('guerteltasche', T, -58 if weste else 60, h(1.0), .085, .10, .038, stoff(R, .007), knochen='becken', ab=.012, nx=5, ny=5)
    if F.typ != 'schuetze':
        F.tasche('holster', bein['R'], 92, .10 * g, .085, .19, .038, hart(R, .55, .4), knochen='oberschenkelR', ab=.004, nx=4, ny=6, kante=.010)
        F.flaeche('holsterband', bein['R'], -180, 180, .115 * g, .145 * g, 20, 3, .004, .006, stoff(R, .004), knochen='oberschenkelR', kante=.002)
    F.tasche('beintasche', bein['L'], -92, .16 * g, .125, .15, .035, stoff(k['hose'], .008, staub=.7), knochen='oberschenkelL', ab=.002, nx=5, ny=5, kante=.012)
    # Knieschoner: Schale plus Polster
    for s in 'LR':
        km = F.mantel(G['oberschenkel' + s] + (G['unterschenkel' + s] - G['oberschenkel' + s]) * .72, G['unterschenkel' + s] + (G['fuss' + s] - G['unterschenkel' + s]) * .36,
                      ('oberschenkel' + s, 'unterschenkel' + s), glatt=4)
        F.flaeche('kniepolster' + s, km, -62, 62, .035 * g, .215 * g, 11, 9, .006, .014, stoff(R, .006, staub=1.0), knochen={'unterschenkel' + s: .5, 'oberschenkel' + s: .5}, karte='kniepolster', form_=lambda w, t, q: .016 * np.sin(np.pi * np.clip(q, 0, 1)) ** .6)
        F.flaeche('knieschale' + s, km, -44, 44, .062 * g, .190 * g, 11, 9, .020, .012, hart(k.get('platte', '#1d222b'), .5, 1.0, staub=1.1, mehr=_rippen), knochen={'unterschenkel' + s: .5, 'oberschenkel' + s: .5}, karte='knieschale',
                  form_=lambda w, t, q: .020 * np.sin(np.pi * np.clip(q, 0, 1)) ** .5 - (np.abs(w) / 44) ** 2 * .006)
    # Signalstreifen
    if F.typ in ('soldat', 'schild', 'schwer'):
        S = streifen(k['signal'])
        F.flaeche('streifen_brust', T, -84, 84, h(1.282), h(1.318), 22, 3, .0275, .005, S, kante=.0015, glaetten=0)
        F.flaeche('streifen_ruecken', T, 96, 264, h(1.255), h(1.291), 22, 3, .0275, .005, S, kante=.0015)
        F.flaeche('streifen_arm', oarm, -180, 180, .125 * g, .158 * g, 18, 3, .0035, .003, S, spiegel=True, kante=.001)
        for s in 'LR':
            F.flaeche('streifen_bein' + s, wade[s], -180, 180, .115 * g, .148 * g, 18, 3, .004, .003, S, knochen='unterschenkel' + s, karte='streifen_bein', kante=.001)
    if F.typ == 'sturm':
        F.flaeche('armbinde', oarm, -180, 180, .06 * g, .155 * g, 20, 6, .012, .009, stoff(k['signal'], .006, staub=.35, mehr=_binde), spiegel=True, kante=.002)
        F.tasche('granate', T, 62, h(1.20), .045, .09, .04, hart('#3a4230', .6, .6), ab=.026)
        F.flaeche('ellenbogen', F.mantel(G['oberarmL'] + (G['unterarmL'] - G['oberarmL']) * .7, G['unterarmL'] + (G['handL'] - G['unterarmL']) * .3, ('oberarmL', 'unterarmL'), vorn=(1, .2, -1), glatt=4),
                  -52, 52, .012, .135, 9, 7, .008, .012, hart('#1a1f28', .55, .9), knochen='unterarmL', spiegel=True, form_=lambda w, t, q: .012 * np.sin(np.pi * np.clip(q, 0, 1)) ** .5)
    if F.typ in ('schwer', 'schild'):
        P = hart(k['platte'], .46, .9, staub=.55, mehr=_lueftung)
        schul = hart(k.get('schulter', k['platte']), .45, 1.0, staub=.5, mehr=_lueftung)

        def deckel(w, t, q):
            return .016 + .016 * np.sin(np.pi * np.clip(q, 0, 1)) ** .5
        F.flaeche('schulterplatte', oarm, -100, 100, -.035, .135 * g, 15, 10, .012, .016, schul, spiegel=True, knochen={'oberarmL': .75, 'schulterL': .25}, form_=deckel, kante=.006)
        F.flaeche('schulterplatte2', oarm, -88, 88, .115 * g, .20 * g, 13, 6, .010, .012, schul, spiegel=True, knochen='oberarmL', form_=lambda w, t, q: .008 * np.sin(np.pi * q), kante=.005)
        F.flaeche('unterarmplatte', uarm, -95, 95, .03, uarm.L - .035, 13, 9, .010, .014, P, spiegel=True, knochen='unterarmL', form_=lambda w, t, q: .008 * np.sin(np.pi * q), kante=.005)
        for s in 'LR':
            F.flaeche('schenkelplatte' + s, bein[s], -62, 62, .06 * g, .295 * g, 12, 10, .010, .014, P, knochen='oberschenkel' + s, karte='schenkelplatte', form_=lambda w, t, q: .010 * np.sin(np.pi * q), kante=.006)
            F.flaeche('schienplatte' + s, wade[s], -66, 66, .095 * g, .275 * g, 12, 10, .012, .014, P, knochen='unterschenkel' + s, karte='schienplatte', form_=lambda w, t, q: .010 * np.sin(np.pi * q), kante=.006)
    if platten:
        P = hart(k['platte'], .44, 1.0, staub=.45, mehr=_brust(k))
        F.flaeche('brustpanzer', T, -46, 46, h(1.215), h(1.415), 15, 10, .046, .030, P, form_=lambda w, t, q: .016 * np.sin(np.pi * np.clip(q, 0, 1)) ** .5 * np.cos(w * GRAD), oben=lambda w: h(1.415) - stufe(26, 46, abs(w)) * .05, kante=.008, glaetten=2)
        for i, y in enumerate((1.165, 1.112)):
            F.flaeche(f'bauchglied{i}', T, -42, 42, h(y), h(y + .046), 13, 4, .040 - i * .003, .020, hart(k['platte'], .46, 1.0), karte='bauchglied', kante=.006)
        v = F.tasche('rueckenkasten', T, 180, h(1.29), .30, .32, .085, hart(k['platte'], .48, 1.0, staub=.6, mehr=_ruecken(k)), ab=.026, nx=8, ny=8, kante=.018)
        del v
        F.flaeche('kragen', F.mantel((0, G['hals'][1] - .06, G['hals'][2]), (0, G['hals'][1] + .06, G['hals'][2]), ('hals', 'brust', 'kopf'), schwelle=.4, glatt=6), -180, 180, .03, .105, 28, 5, .034, .018, hart(k['platte'], .5, .7), knochen='brust', kante=.006)
        F.tasche('mggurt', T, 34, h(1.16), .11, .12, .06, stoff('#2c3126', .008), ab=.036, nx=5, ny=5)
    kopf(F)
    if F.typ == 'schuetze':
        umhang(F, T, h)


def _strick(q):
    q.hoehe += np.abs(np.sin(q.u * 2 * np.pi / .009)) * .0016 + np.sin(q.v * 2 * np.pi / .006) * .0003
    q.farbe = q.farbe * (.8 + .3 * np.abs(np.sin(q.u * 2 * np.pi / .009)))[:, None]


def _straehnen(q):
    n = rausch(np.stack([q.u * 6, q.v * .35, q.u * 0], 1), .012, 3)
    q.farbe = q.farbe * (.55 + .9 * n)[:, None]
    q.hoehe += (n - .5) * .006
    q.rau[:] = .5


def zivil(F, T, h):
    """Mara: Alltagskleidung mit Jackensaum, Kragen, Halstuch, Umhängetasche, Mütze und Kopfhörer"""
    from baukasten import Teil, schale
    k, G, g, R = F.k, F.gelenke, F.gross, F.k['ruest']
    M, H = F.kopfmitte, F.kopfhalb
    jacke = stoff(k['hemd'], .012, staub=.5)
    F.flaeche('saum', T, 8, 352, h(.90), h(1.075), 40, 6, .010, .007, jacke, knochen='becken', dichte=.7, kante=.003, form_=lambda w, t, q: (1 - q) * (.012 + .006 * np.sin(w * GRAD * 7)))
    for s, n in ((1, 'jackentasche'), (-1, 'jackentasche_r')):
        F.tasche(n, T, s * 34, h(1.175), .080, .085, .016, jacke, ab=.004, karte='jackentasche', nx=4, ny=4, kante=.004)
    bein = F.mantel(G['oberschenkelL'], G['unterschenkelL'], ('oberschenkelL',), glatt=2)
    F.tasche('beintasche', bein, -92, .17 * g, .115, .14, .026, stoff(k['hose'], .008, staub=.7), knochen='oberschenkelL', ab=.002, nx=5, ny=5, kante=.010)
    # Umhängetasche: Riemen von der rechten Schulter zur linken Hüfte
    for n, w0, w1 in (('riemen', -34, 92), ('riemen_h', 326, 88)):
        a, b = min(w0, w1), max(w0, w1)

        def hoch(w, w0=w0, w1=w1):
            return h(1.41) - (w - w0) / (w1 - w0) * .40 * g
        F.flaeche(n, T, a, b, h(1.0), h(1.04), 24, 3, .014, .005, stoff(R, .004), karte='riemen', kante=.0015, oben=lambda w: hoch(w) + .019, unten=lambda w: hoch(w) - .019)
    F.tasche('tasche', T, 96, h(.93), .24, .19, .075, stoff('#4d4433', .010, staub=.8), knochen='becken', ab=.022, nx=7, ny=6, kante=.016)
    F.tasche('taschenklappe', T, 96, h(.975), .25, .10, .084, stoff('#574c39', .008, staub=.6), knochen='becken', ab=.022, nx=7, ny=4, kante=.010)
    m = F.mantel((0, G['hals'][1] - .07, G['hals'][2]), (0, G['hals'][1] + .06, G['hals'][2]), ('hals', 'brust', 'kopf'), schwelle=.4, glatt=6)
    F.flaeche('halstuch', m, -180, 180, .005, .095, 34, 8, .013, .012, stoff(k['tuch'], .008, staub=.35), knochen={'brust': .55, 'hals': .45}, dichte=.8, kante=.004,
              form_=lambda w, t, q: .010 + .010 * np.sin(q * 11 + w * GRAD * 2) + .018 * (1 - q) + .018 * (1 - q) * np.exp(-(w / 28) ** 2))
    # Haare bis zum Kiefer, darüber die Mütze
    E = H + [.010, .010, .012]
    F.bogen('haare', M, E, 46, 314, -58, 40, .012, stoff(k['haar'], 0, staub=0, mehr=_straehnen), nx=40, ny=9, kante=.004)
    E = H + [.017, .020, .021]
    F.kuppel('strickmuetze', M + [0, .006, -.008], E, lambda w: 15 - 15 * stufe(35, 110, abs(w)), stoff(k['muetze'], 0, staub=.2, rau=.96, mehr=_strick), dicke=.009, nx=36, ny=10,
             beule=lambda w, e: .06 * max(0, -math.cos(w * GRAD)) * math.sin(max(0, e) * GRAD) + .02 * math.sin(max(0, e) * GRAD))
    seite = H[0] + .016
    for s, n in ((1, 'hoerer'), (-1, 'hoerer_r')):
        o = np.array([s * seite, F.augenhoehe - .012 * g, G['kopf'][2] - .010])
        F.rohr(n, o - [s * .012, 0, 0], o + [s * .022, 0, 0], .034, hart('#23262b', .5, .6), 'kopf', seg=16, karte='hoerer', stationen=[(0, .032), (.35, .035), (.8, .032), (1, .024)])
    w = np.linspace(-108, 108, 21) * GRAD
    P = np.stack([np.stack([np.sin(w) * (E[0] + .014), M[1] + .006 + np.cos(w) * (E[1] + .014), np.full(21, G['kopf'][2] - .010 + z)], 1) for z in (.012, -.012)])
    v, f, uv = schale(P, .006, .002)
    F.dazu(Teil('buegel', v, f, uv, f, F.fix(len(v), 'kopf'), hart('#23262b', .5, .5)))
    a, b = np.array([seite + .012, F.augenhoehe - .03, G['kopf'][2] + .004]), np.array([.026, F.augenhoehe - .078, F.nase - .006])
    m = (a + b) / 2 + [.020, -.012, .01]
    F.rohr('mikro', a, m, .0026, hart('#111317', .6, .2), 'kopf', seg=6)
    F.rohr('mikro2', m, b, .0026, hart('#111317', .6, .2), 'kopf', seg=6, karte='mikro')
    F.kasten('mikrokopf', b, (.016, .012, .010), hart('#0c0d10', .9, 0), 'kopf', fase=.003)


def F_g(F, o):
    w = F.naechste(np.asarray(o)[None])[0]
    from figuren import NAMEN
    return {NAMEN[i]: w[i] for i in np.nonzero(w > .02)[0]}


# ---------- Muster ----------
def _schnalle(q):
    m = (q.lo + q.hi) / 2
    x, y = np.abs(q.u - m[0]), np.abs(q.v - m[1])
    s = (x < .032) & (y < .020)
    q.farbe[s] = [.07, .075, .08]
    q.rau[s] = .4
    q.hoehe += s * .002 - (s & (np.abs(x - .018) < .002)) * .002


def _funk(q):
    m = (q.lo + q.hi) / 2
    x, y = q.u - m[0], q.v - m[1]
    gitter_ = (np.abs(x) < .018) & (y < .0) & (y > -.036)
    q.hoehe -= gitter_ * (np.sin(y * 2 * np.pi / .005) > 0) * .0012
    d = (np.abs(x) < .017) & (np.abs(y - .022) < .010)
    q.farbe[d] = [.10, .16, .13]
    q.rau[d] = .15


def _kreuz(q):
    m = (q.lo + q.hi) / 2
    x, y = np.abs(q.u - m[0]), np.abs(q.v - m[1])
    z = ((x < .006) & (y < .018)) | ((y < .006) & (x < .018))
    q.farbe[z] = [.62, .64, .62]


def _rippen(q):
    y = (q.v - q.lo[1]) / (q.hi[1] - q.lo[1])
    r = stufe(.0035, .001, np.abs(((q.v - q.lo[1]) % .024) - .012)) * stufe(.22, .3, y) * stufe(.78, .7, y)
    q.hoehe -= r * .0018


def _lueftung(q):
    m = (q.lo + q.hi) / 2
    h = q.hi - q.lo
    x, y = (q.u - m[0]) / h[0], (q.v - m[1]) / h[1]
    rahmen = stufe(.012, .004, np.abs(np.maximum(np.abs(x), np.abs(y)) - .36))
    q.hoehe -= rahmen * .0016
    schlitz = (np.abs(x) < .16) & (np.abs(y) < .2) & (np.sin(y * h[1] * 2 * np.pi / .014) > .35)
    q.hoehe -= schlitz * .0022
    niete = stufe(.0045, .0035, np.hypot((np.abs(x) - .41) * h[0], (np.abs(y) - .40) * h[1]))
    q.hoehe += niete * .0012
    q.met = np.maximum(q.met, niete * .8)


def _brust(k):
    def mehr(q):
        m = (q.lo[0] + q.hi[0]) / 2
        t = q.hi[1] - q.lo[1]
        aufdruck(q, NAME, (m, q.lo[1] + t * .60), (.19, .046), DUNKEL, HELL)
        z = (np.abs(q.u - m) < .075) & (np.abs(q.v - q.lo[1] - t * .80) < .009)
        q.farbe[z] = hexf(k['signal'])
        q.leucht[z] = .8
        q.hoehe -= stufe(.004, .001, np.abs(np.abs(q.u - m) - .115)) * .0018
        q.hoehe -= stufe(.004, .001, np.abs(q.v - q.lo[1] - t * .36)) * .0018
    return mehr


def _ruecken(k):
    def mehr(q):
        m = (q.lo + q.hi) / 2
        aufdruck(q, NAME, (m[0], m[1] + .07), (.24, .060), DUNKEL, HELL)
        x, y = q.u - m[0], q.v - m[1]
        s = (np.abs(x) < .09) & (y < .01) & (y > -.09) & (np.sin(y * 2 * np.pi / .018) > .2)
        q.hoehe -= s * .003
        q.hoehe -= stufe(.004, .001, np.abs(np.maximum(np.abs(x) - .125, np.abs(y) - .135))) * .002
    return mehr


def _binde(q):
    m = (q.lo + q.hi) / 2
    for x in (-.11, .11):
        aufdruck(q, ZEICHEN, (m[0] + x, m[1]), (.055, .055), hexf('#10141c'), HELL, patch=False)


def _schnuerung(q):
    m = (q.lo[0] + q.hi[0]) / 2
    x = q.u - m
    y = q.v - q.lo[1]
    zunge = np.abs(x) < .022
    q.hoehe -= zunge * .0012
    schnur = stufe(.0032, .0014, np.minimum(np.abs(((y + x * .5) % .017) - .0085), np.abs(((y - x * .5) % .017) - .0085))) * zunge
    q.hoehe += schnur * .0024
    q.farbe = q.farbe * (1 + schnur[:, None] * .5)
    ring = stufe(.0040, .003, np.hypot(np.abs(x) - .027, (y % .017) - .0085))
    q.met = np.maximum(q.met, ring * .7)
    q.farbe = q.farbe * (1 + ring[:, None] * 1.5)
    q.hoehe += stufe(.75, .8, y / (q.hi[1] - q.lo[1])) * .0015


# ---------- Köpfe ----------
def kopf(F):
    k, g = F.k, F.gross
    M, H = F.kopfmitte, F.kopfhalb
    R = k['ruest']
    seite = H[0]

    def hoerer(farbe, x=0.0, tief=.0):
        for s, n in ((1, 'hoerer'), (-1, 'hoerer_r')):
            o = np.array([s * (seite - .013 + x), F.augenhoehe - .012 * g, F.gelenke['kopf'][2] - .012 + tief])
            F.rohr(n, o - [s * .012, 0, 0], o + [s * .024, 0, 0], .036, hart(farbe, .55, .5), 'kopf', seg=16, karte='hoerer', stationen=[(0, .034), (.35, .037), (.8, .034), (1, .026)])
    if F.typ == 'soldat':  # Einsatzmütze
        E = np.array([H[0] - .004, H[1] + .022, H[2] + .010])
        F.kuppel('muetze', M + [0, .004, 0], E, lambda w: 13, stoff('#1d2740', 0, staub=.35, mehr=_muetze), dicke=.008, nx=30, ny=8, beule=lambda w, e: .045 * math.sin(max(0, e - 14) / 76 * math.pi) + .02 * max(0, math.cos(w * GRAD)) * math.sin(max(0, e - 14) / 76 * math.pi))
        F.bogen('muetzenband', M + [0, .004, 0], E + .003, -180, 180, 13.2, 17.0, .003, streifen(k['signal'], .08), nx=34, ny=2, kante=.001)
        # Schirm: gewölbte Platte nach vorn unten
        w = np.linspace(-62, 62, 13) * GRAD
        P = np.zeros((5, 13, 3))
        for j, q in enumerate(np.linspace(0, 1, 5)):
            vor = E * [1, 0, 1]
            r = 1 + q * .62 * np.cos(w * .95) ** .8
            y = M[1] + .004 + E[1] * math.sin(13 * GRAD) - q * .026 * np.cos(w) - np.abs(np.sin(w)) ** 2 * (.010 + .014 * q) + .002
            P[j] = np.stack([np.sin(w) * vor[0] * (1 + q * .10) * .985, y, M[2] + np.cos(w) * vor[2] * .985 * r], 1)
        from baukasten import Teil, schale
        P = P[::-1]
        v, f, uv = schale(P, .004, .002)
        F.dazu(Teil('schirm', v, f, uv, f, F.fix(len(v), 'kopf'), stoff('#161d30', .006, staub=.3)))
        v, f, uv = schale(P[::-1] - [0, .0042, 0], .001, .001)
        F.dazu(Teil('schirm_unten', v, f, uv, f, F.fix(len(v), 'kopf'), stoff('#121726', 0)))
        hoerer('#15181e', .004)
        a = np.array([seite + .004, F.augenhoehe - .03, F.gelenke['kopf'][2]])
        b = np.array([.028, F.augenhoehe - .075, F.nase - .012])
        m = (a + b) / 2 + [.022, -.012, .01]
        F.rohr('mikro', a, m, .0026, hart('#111317', .6, .2), 'kopf', seg=6)
        F.rohr('mikro2', m, b, .0026, hart('#111317', .6, .2), 'kopf', seg=6, karte='mikro')
        F.kasten('mikrokopf', b, (.016, .012, .010), hart('#0c0d10', .9, 0), 'kopf', fase=.003)
    if F.typ == 'sturm':  # Sturmhaube, Bügel, Schutzbrille auf der Stirn
        hoerer('#23272e', .006)
        E = H + [.016, .012, .010]
        w = np.linspace(-88, 88, 17) * GRAD
        P = np.stack([np.stack([np.sin(w) * E[0], M[1] + np.cos(w) * E[1], np.full(17, F.gelenke['kopf'][2] - .012 + z)], 1) for z in (.014, -.014)])
        from baukasten import Teil, schale
        v, f, uv = schale(P, .006, .002)
        F.dazu(Teil('buegel', v, f, uv, f, F.fix(len(v), 'kopf'), hart('#23272e', .6, .4)))
        B = np.array([H[0] + .006, H[1] + .006, H[2] + .008])
        F.bogen('brillenband', M, B, -180, 180, 24, 33, .003, stoff('#1b1e24', .003), nx=34, ny=3, kante=.001)
        F.bogen('brille', M, B + .012, -44, 44, 17, 41, .016, hart('#101216', .5, .3), nx=14, ny=6, kante=.006)
        F.bogen('brillenglas', M, B + .015, -36, 36, 20.5, 37, .004, _glasmal('#2a3f38'), nx=12, ny=5, kante=.003)
    if F.typ == 'schild':  # Einsatzhelm mit großem Klappvisier und Nackenschutz
        E = np.array([H[0] + .030, H[1] + .028, H[2] + .026])
        F.kuppel('helm', M, E, lambda w: 8 - 34 * stufe(48, 100, abs(w)), hart(k['helm'], .30, .55, staub=.4, mehr=_helm), dicke=.012, nx=36, ny=10)
        F.bogen('helmnummer', M, E + .002, -24, 24, 30, 48, .0015, lambda q: _nummer(q), nx=8, ny=5, kante=.0005)
        F.bogen('helmrand', M, E + .008, -78, 78, 4, 13, .014, hart(R, .5, .7), nx=18, ny=3, kante=.004)
        F.bogen('visier', M + [0, 0, .004], E + [.016, .03, .026], -74, 74, -52, 8, .0035, None, nx=22, ny=9, stoff='glas', kante=.001)
        F.bogen('visierrand', M + [0, 0, .004], E + [.018, .032, .028], -75, 75, -55.5, -50, .008, hart(R, .5, .8), nx=22, ny=2, kante=.002)
        for s, n in ((1, 'gelenk'), (-1, 'gelenk_r')):
            o = np.array([s * (E[0] + .008), M[1] + .012, M[2] + .03])
            F.rohr(n, o - [s * .012, 0, 0], o + [s * .012, 0, 0], .021, hart(R, .5, .8), 'kopf', seg=14, karte='gelenk')
        F.bogen('nacken', M + [0, -.02, -.008], E + [.004, .05, .012], 112, 248, -62, -20, .014, stoff(R, .008), nx=14, ny=6, knochen='hals', kante=.005)
        F.bogen('kinnriemen', M, H + [.008, .03, .004], -34, 34, -68, -58, .003, stoff('#15181e', .003), nx=10, ny=3, kante=.001)
    if F.typ == 'schwer':  # geschlossener Panzerhelm, Kinnteil, leuchtender Sehschlitz
        E = np.array([H[0] + .034, H[1] + .030, H[2] + .030])
        hm = hart(k['helm'], .42, 1.0, staub=.4, mehr=_panzerhelm)
        F.kuppel('helm', M, E, lambda w: -6 - 30 * stufe(60, 110, abs(w)), hm, dicke=.014, nx=36, ny=10, beule=lambda w, e: .02 * max(0, math.cos(w * 2 * GRAD)) * math.cos(e * GRAD))
        F.bogen('kinnteil', M + [0, 0, .004], E + [.006, .040, .018], -84, 84, -58, -9, .020, hart(k['helm'], .45, 1.0, mehr=_rippen), nx=20, ny=8, kante=.007)
        F.bogen('schlitz_grund', M, E + [.004, .004, .010], -64, 64, -7.5, 5.5, .010, hart('#07080a', .25, .1), nx=18, ny=3, kante=.002)
        F.bogen('schlitz', M, E + [.006, .006, .0125], -52, 52, -3.0, .8, .003, leucht(k['signal'], 1.0), nx=18, ny=2, kante=.001)
        F.bogen('stirnplatte', M, E + [.010, .008, .012], -50, 50, 8, 46, .012, hart(k['platte'], .42, 1.0, mehr=_lueftung), nx=14, ny=7, kante=.006)
        for s, n in ((1, 'filter'), (-1, 'filter_r')):
            o = np.array([s * .050, M[1] - .105 * g, M[2] + E[2] - .012])
            F.rohr(n, o - [s * .012, 0, .03], o + [s * .020, -.010, .024], .026, hart('#0e1013', .6, .7), 'kopf', seg=16, karte='filter', stationen=[(0, .024), (.3, .027), (.85, .027), (1, .021)])
        for s, n in ((1, 'ohrplatte'), (-1, 'ohrplatte_r')):
            F.kasten(n, (s * (E[0] + .006), M[1] - .02, M[2] - .012), (.018, .085, .105), hart(k['platte'], .46, 1.0), 'kopf', fase=.006, karte='ohrplatte')
        F.bogen('helmunterteil', M + [0, -.01, -.004], E + [.0, .035, .0], 80, 280, -58, -22, .014, hart(k['helm'], .5, .6), nx=20, ny=5, kante=.005)
    if F.typ == 'schuetze':  # Kapuze und Schutzbrille mit rotem Glas
        E = np.array([H[0] + .030, H[1] + .030, H[2] + .030])
        F.kuppel('kapuze', M + [0, .002, -.010], E, lambda w: (28 - 105 * stufe(36, 62, abs(w))), _tuch(k), dicke=.012, nx=40, ny=12, dichte=.8, beule=lambda w, e: .008 * math.sin(e * 5 * GRAD + w * 3 * GRAD) + .10 * max(0, -math.cos(w * GRAD)) * math.sin(max(0, e) * GRAD) + .03 * math.cos(3 * w * GRAD) * math.cos(e * GRAD))
        B = np.array([H[0] + .004, H[1], H[2] + .010])
        yy = M + [0, F.augenhoehe - M[1], 0]
        F.bogen('brille', yy, B + .014, -46, 46, -17, 19, .022, hart('#14181c', .5, .5), nx=14, ny=6, kante=.007)
        for s, n in ((1, 'glasrot'), (-1, 'glasrot_r')):
            o = np.array([s * .033, F.augenhoehe, F.nase + .000])
            F.rohr(n + '_ring', o + [0, 0, -.02], o + [s * .003, 0, .017], .025, hart('#0c0e11', .45, .5), 'kopf', seg=18, karte='glasring')
            F.rohr(n, o + [s * .002, 0, .005], o + [s * .0032, 0, .0185], .0205, leucht(k['signal'], .5, .1), 'kopf', seg=18, karte='glasrot')
        F.bogen('brillenband', M, H + .007, 40, 320, 0, 9, .003, stoff('#1b1e24', .003), nx=30, ny=3, kante=.001)


def _glasmal(farbe):
    def mal(q):
        q.farbe[:] = hexf(farbe)
        q.rau[:] = .08
        q.met[:] = .35
        y = (q.v - q.lo[1]) / (q.hi[1] - q.lo[1])
        q.farbe *= (.6 + .8 * y)[:, None]
        q.rau += kratzer(q.u, q.v) * .3
    return mal


def _muetze(q):
    r = np.hypot(q.u, q.v)
    w = np.arctan2(q.u, -q.v)
    for i in range(6):
        d = np.abs(((w - i * np.pi / 3 + np.pi) % (2 * np.pi)) - np.pi) * r
        l = stufe(.002, .0008, d)
        q.hoehe -= l * .0012
    q.hoehe += stufe(.010, .008, r) * .004
    aufdruck(q, ZEICHEN, (0, -.105), (.046, .046), DUNKEL, HELL)


def _helm(q):
    r = np.hypot(q.u, q.v)
    q.hoehe -= stufe(.003, .001, np.abs(r - .10)) * .0010
    y = np.abs(np.abs(q.u) - .03)
    q.hoehe += stufe(.004, .002, y) * stufe(.10, .09, r) * .0012


def _panzerhelm(q):
    r = np.hypot(q.u, q.v)
    q.hoehe -= stufe(.0035, .001, np.abs(np.abs(q.u) - .045)) * .0018
    q.hoehe -= stufe(.0035, .001, np.abs(r - .13)) * .0018
    niete = stufe(.0045, .0035, np.hypot(np.abs(q.u) - .060, ((q.v + .2) % .05) - .025))
    q.hoehe += niete * .0012


def _nummer(q):
    q.farbe[:] = DUNKEL
    q.rau[:] = .5
    m = (q.lo + q.hi) / 2
    aufdruck(q, NUMMER, (m[0], m[1]), (.085, .042), DUNKEL, HELL, patch=False)
    altern(q, .2, .5)


def _tuch(k):
    def mehr(q):
        n = rausch(q.p * [1, .5, 1], .09, 2)
        for f, c in ((.55, '#7d8892'), (.64, '#5b6670')):
            a = stufe(f, f + .02, n)[:, None]
            q.farbe = q.farbe * (1 - a) + hexf(c) * a
        q.hoehe += (rausch(q.p * [2.5, .5, 2.5], .05, 2) - .5) * .008
        grob = np.sin(q.u * 2 * np.pi / .0032) * np.sin(q.v * 2 * np.pi / .0032)
        q.hoehe += grob * .0002
    return stoff(k['tuch'], .010, staub=.7, rau=.95, mehr=mehr)


def umhang(F, T, h):
    """Umhang: Rücken und Schultern bedeckt, vorn offen; hängt am Rücken und geht mit Hüfte und Beinen ein Stück mit"""
    k, g, G = F.k, F.gross, F.gelenke

    def gew(v):
        w = np.zeros((len(v), 21))
        y = v[:, 1] / g
        a = stufe(1.18, 1.30, y)
        b = stufe(1.02, 1.14, y) * (1 - a)
        c = 1 - a - b
        l = stufe(.98, .70, y) * .55
        w[:, NR['brust']], w[:, NR['bauch']] = a, b
        w[:, NR['becken']] = c * (1 - l)
        links = stufe(-.12, .12, v[:, 0])
        w[:, NR['oberschenkelL']], w[:, NR['oberschenkelR']] = c * l * links, c * l * (1 - links)
        return w

    def falten(w, t, q):
        unten = 1 - q
        return .018 + unten * (.045 + .020 * np.sin(w * GRAD * 9 + 1.3) + .012 * np.sin(w * GRAD * 17)) + .012 * stufe(.75, 1, q)
    F.flaeche('umhang', T, 62, 298, h(.70), h(1.47), 44, 20, .0, .006, _tuch(k), knochen=gew, form_=falten, dichte=.62, kante=.003,
              unten=lambda w: h(.70 + .05 * math.sin(w * .09) + .10 * stufe(60, 0, min(w - 62, 298 - w))), oben=lambda w: h(1.485) - stufe(40, 0, min(w - 62, 298 - w)) * .05)
    A = F.arm

    def garm(v):
        w = np.zeros((len(v), 21))
        t = np.clip((v - A.a) @ A.y / A.L, -.2, 1)
        o = stufe(-.12, .22, t)
        w[:, NR['oberarmL']], w[:, NR['schulterL']] = o * .85, 1 - o * .85
        return w
    F.flaeche('umhang_schulter', A, -140, 140, -.045, .235 * g, 24, 12, .0, .006, _tuch(k), knochen=garm, spiegel=True, dichte=.62, kante=.003,
              form_=lambda w, t, q: .016 + q * (.018 + .010 * np.sin(w * GRAD * 7)), oben=lambda w: .235 * g + .02 * math.sin(w * .05))
    # Halstuch schließt die Lücke zwischen Kapuze und Umhang
    m = F.mantel((0, G['hals'][1] - .07, G['hals'][2]), (0, G['hals'][1] + .06, G['hals'][2]), ('hals', 'brust', 'kopf'), schwelle=.4, glatt=6)
    F.flaeche('halstuch', m, -180, 180, .015, .125, 32, 7, .016, .012, _tuch(k), knochen={'brust': .5, 'hals': .5}, dichte=.7, form_=lambda w, t, q: .012 * np.sin(q * 9 + w * GRAD * 2) + .014 * (1 - q), kante=.004)
    F.flaeche('riemen', T, -70, 74, h(1.13), h(1.17), 24, 3, .010, .005, stoff(k['ruest'], .004), kante=.0015, oben=lambda w: h(1.17) + (w + 70) / 144 * .22 * g, unten=lambda w: h(1.13) + (w + 70) / 144 * .22 * g)
    for i, w in enumerate((-30, -8, 14)):
        F.tasche(f'patronen{i}', T, w, h(1.12), .058, .095, .030, stoff(k['ruest'], .005), ab=.004, karte='patronen')
