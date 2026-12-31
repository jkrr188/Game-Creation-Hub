"""Alle Baugruppen der fünf Bikes. Cockpit, Räder, Gabel und Zubehör sind hier gebaut, Rahmen, Motor und Kunststoff kommen aus vorlagen/ (vorlagen.py). Punkte in Metern, Unity-Achsen (form.py)"""
from form import *
from mathutils.bvhtree import BVHTree
import pathlib

VORN, HINTEN, SCHWINGE, STEUER = v(0, .339, .74), v(0, .33, -.74), v(0, .486, -.16), v(0, .979, .30)
AUF, VOR = v(0, .899, -.438), v(0, .438, .899)  # Lenkachse nach oben, quer dazu nach vorn
QUER = v(1, 0, 0); HOLM_X, HOLM_VOR = .093, .054  # Gabelholme
GRIFF = v(.325, 1.165, .225)  # Mitte des rechten Griffs. Hier greift der Fahrer (Fahrer.cs), nicht ändern
BIKES = ['wespe', 'luchs', 'donner', 'furie', 'volt']; ZWEI = ('wespe', 'furie'); VIER = ('luchs', 'donner')
SEITE = ((0, 0, 1), (0, 1, 0), (1, 0, 0))  # Ebene z, y für Frästeile von der Seite


def L(x, auf, vor): return STEUER + QUER * x + AUF * auf + VOR * vor
def fein(): return FEIN[0] == 1
STUFE = {1: 'nah', .5: 'mittel', 0: 'fern'}


KETTE_X = -.080  # läuft außen am Reifen vorbei
COCKPIT = [False]  # im Cockpit sieht man jede Schraube von nah


def schraube(N, p, d, r=.0045, h=.004, mat='stahl', innen=True):
    """Innensechskant mit Bund"""
    if not fein(): return
    p, d = np.asarray(p, float), norm(d)
    if not COCKPIT[0]: N.dreh(mat, p, d, [(0, r * 1.4), (.0010, r * 1.35), (.0011, r), (h, r * .9), (h, 0)], 6, 25); return
    N.dreh(mat, p, d, [(0, r * 1.45), (.0009, r * 1.45), (.0011, r), (h, r), (h + .0004, r * .85), (h + .0004, r * .52 if innen else 0)], 14)
    if innen: a, b, _ = basis(d); N.platte('dunkel', p + d * (h - .0004), (a, b, d), [kreis(r * .56, 6)], .0008, 0)


LEITUNG = -.1265, .090  # die Bremsleitung läuft hier genau in Richtung der Gabel: Beim Eintauchen schiebt sich das untere Stück im oberen entlang
BEWEGT = []  # was sich nah bewegt: (Netz, Teil, Drehpunkt, Achse), Namen wie Regung in Laufzeit/Bikeleben.cs


def beweglich(name, ort, achse):
    """Eigenes Netz für ein Teil, das die Laufzeit bewegt. Achse: positiver Winkel = gezogen, Gas auf, gedrückt"""
    N = Netz(name); N.extra = f'dreh:{name}:' + ','.join(f'{a:.5f}' for a in ort) + ':' + ','.join(f'{a:.5f}' for a in achse); BEWEGT.append(N); return N


def trenne(N, wahl):
    """Dreiecke herausnehmen: wahl(Stoff, Mitten) → Maske → (Netz mit ihnen, Rest)"""
    A, B = Netz(N.name), Netz(N.name)
    for m, l in N.t.items():
        for a in l:
            q = np.repeat(wahl(m, a[0].reshape(-1, 3, 3).mean(1)), 3)
            for Z, k in ((A, q), (B, ~q)):
                if k.any(): Z.t.setdefault(m, []).append(tuple(x[k] for x in a))
    return A, B


def griffachse(s): a = norm(v(s, .06, -.16)); return a, v(s * GRIFF[0], GRIFF[1], GRIFF[2])


# ---------- Cockpit ----------
def lenker(art):
    """Die Griffe bleiben, wo sie sind. hoch = tief geklemmt, stark hochgezogen, mit Querstrebe; flach = hohe Klemmböcke, fast gerades Rohr"""
    N = Netz('lenker_' + art); auf = dict(serie=.128, hoch=.116, flach=.152)[art]; m = L(0, auf, .010); dick = .0143 if art != 'hoch' else .0128; h = []
    for s in (1, -1):
        a, g = griffachse(s); i = g - a * .118; k = m + v(s * .062, 0, 0)
        kn = m + (i - m) * .56 + v(s * .012, .006 if art == 'hoch' else -.004, .004)
        h.append([(k, dick), (m + v(s * .092, .002, 0), dick), (kn, dick * .93), (i, .0116), (g - a * .085, .0111), (g + a * .058, .0111)])
    p = h[1][::-1] + h[0]; N.zug('lenker', [q for q, _ in p], [r for _, r in p], 18, 5)
    # Rändelung in der Klemme und Maßstriche
    if fein():
        for s in (1, -1): N.zug('raendel', [m + v(s * .034, 0, 0), m + v(s * .062, 0, 0)], dick + .0002, 28, 1, kachel=1)
    # Klemmböcke mit Deckel und vier Schrauben
    for s in (1, -1):
        o = m + v(s * .046, 0, 0); unten = .104; ho = auf - unten
        N.platte('schwarz', o, (VOR, AUF, QUER), [rund([(-.021, -.0008), (-.021, -ho * .5), (-.016, -ho), (.016, -ho), (.021, -ho * .5), (.021, -.0008)], .003)], .026, .0014, 2)
        N.platte('akzent', o + AUF * .0012, (VOR, AUF, QUER), [rund([(-.021, 0), (-.021, .008), (-.012, .0195), (.012, .0195), (.021, .008), (.021, 0)], [0, .004, .009, .009, .004, 0])], .026, .0014, 2)
        for q in (-1, 1):
            for t in (-.0075, .0075): schraube(N, o + VOR * q * .0165 + AUF * .0098 + QUER * t, AUF, .0033, .0045)
    if art == 'hoch':  # Querstrebe
        q = m + v(0, .046, -.006); N.zug('lenker', [q - QUER * .118, q + QUER * .118], .0062, 14, 1)
        for s in (1, -1): N.kasten('schwarz', q + v(s * .118, -.002, 0), (.016, .020, .024), .004)
    # Polster: gewölbter Block mit weicher Kante, umlaufender Naht und Bezug aus dem Dekorbild
    pm = m + (v(0, .046, -.006) if art == 'hoch' else AUF * .036 - VOR * .012); breit, tief, hoch_ = (.092, .027, .022) if art != 'flach' else (.076, .025, .017)
    oben = norm(v(0, .80, -.60)); vorn = np.cross(QUER, oben); n1, n2 = (28, 28) if fein() else (8, 10); M = []; U = []
    for i in range(n1 + 1):
        t = math.pi * i / n1; x = -math.cos(t); rr = max(1e-3, (1 - abs(x) ** 7)) ** (1 / 3.2); z = []; uu = []
        for j in range(n2 + 1):
            w = 2 * math.pi * j / n2; c, s_ = math.cos(w), math.sin(w); f = (abs(c) ** 3.4 + abs(s_) ** 3.4) ** (-1 / 3.4); a, b = c * f * tief * rr, s_ * f * hoch_ * rr
            taille = 1 - .10 * math.exp(-(x / .30) ** 2); naht = .0011 * (math.exp(-((abs(x) - .80) / .012) ** 2)) * (rr > .8)
            z.append(pm + QUER * x * breit + vorn * a * taille + oben * (b - naht * np.sign(b) - (.0025 * (x * x) if b > 0 else 0))); uu.append(atlas('polster', (x * breit, a if b > -.3 * hoch_ else math.copysign(tief * 1.02, a))))
        M.append(z); U.append(uu)
    N.gitter_naht('lack', np.array(M)[::-1], np.array(U)[::-1], 40)
    if fein():
        for s in (1, -1): N.zug('dunkel', [pm + QUER * s * breit * .80 + vorn * math.cos(w) * f * (tief * .955) + oben * math.sin(w) * f * (hoch_ * .955) for w in np.linspace(0, 2 * math.pi, 41) for f in [(abs(math.cos(w)) ** 3.4 + abs(math.sin(w)) ** 3.4) ** (-1 / 3.4)]], .0011, 5, 1, False)
    return N


def armaturen(bike):
    N = Netz('armaturen'); strom = bike == 'volt'
    for s in (1, -1):
        a, g = griffachse(s)
        # Griffgummi: Muster kommt als Normalbild, dazu Ringe innen und außen
        G = beweglich('Gasgriff', g, -a) if fein() and s > 0 else N; G.dreh('griff', g, a, [(-.0655, .0125), (-.0655, .0245), (-.0640, .0258), (-.0620, .0255), (-.0605, .0238), (-.0595, .0180), (-.056, .0168), (.050, .0166), (.0535, .0172), (.055, .0200), (.0565, .0212), (.0600, .0212), (.0620, .0195), (.0625, .0100), (.0625, 0)], 30, 50)
        if fein():
            for q in (-.050, -.002, .044): G.dreh('griff', g, a, [(q, .0166), (q + .0006, .0176), (q + .0026, .0176), (q + .0032, .0166)], 30, 50)
        # Ebene der Hebel: 17° nach unten, dort liegt der Zeigefinger
        d = v(s * .318, 1.146, .297) - g; f = norm(d - a * (d @ a)); n = np.cross(a, f); n = n if n[1] > 0 else -n; ax = (a, f, n); O = g
        # geschmiedeter Hebel: flacher Querschnitt, Knick am Drehpunkt, Kugel am Ende
        bl = [(-.106, .044, .0060, .0048), (-.0975, .0525, .0080, .0050), (-.080, .0605, .0078, .0048), (-.050, .0670, .0064, .0044), (-.010, .0705, .0058, .0042), (.025, .0695, .0056, .0042), (.046, .0650, .0050, .0042), (.056, .0605, .0044, .0044)]
        H = beweglich('Bremshebel' if s > 0 else 'Kupplungshebel', O + a * -.0975 + f * .0525, -np.cross(a, f)) if fein() else N
        H.zug('hebel', [O + a * q[0] + f * q[1] for q in bl], [(q[2], q[3]) for q in bl], 12, 4, hoch=n); k = O + a * .0575 + f * .0600; H.dreh('hebel', k, a, [(-.0066 * math.cos(q), .0066 * math.sin(q)) for q in np.linspace(0, math.pi, 8)], 14, 60)
        if fein():
            N.platte('schwarz', O, ax, [rund([(-.122, .034), (-.118, .062), (-.094, .064), (-.084, .052), (-.084, .034)], .006)], .0155, .001)  # Hebelbock (Gabel um den Hebel)
            schraube(N, O + a * -.0975 + f * .0525 + n * .0078, n, .0042, .004); N.dreh('stahl', O + a * -.0975 + f * .0525 - n * .0122, n, [(0, 0), (0, .0052), (.004, .0052)], 6, 20)
        # Schelle um das Rohr
        o = g - a * .1045; N.dreh('schwarz', o, a, [(-.0095, .0112), (-.0095, .0165), (-.0085, .0175), (.0085, .0175), (.0095, .0165), (.0095, .0112)], 28)
        N.kasten('schwarz', o + f * .022, (.019, .012, .030), .003, (a, n, f))
        for q in (-1, 1): N.kasten('schwarz', o + n * q * .0185 + f * .002, (.017, .010, .014), .002, (a, n, f)); schraube(N, o + n * q * .0185 - f * .0045, -f, .0030, .0035)
        if s > 0:
            # Bremspumpe mit Behälter, Deckel, Schauglas
            z = o + f * .040 + n * .001; N.dreh('schwarz', z + a * .010, -a, [(0, 0), (0, .0088), (.002, .0098), (.034, .0098), (.036, .0112), (.041, .0112), (.043, .0085), (.050, .0085), (.050, 0)], 24)
            b = z + n * .0215 - a * .008; hoch = norm(v(0, 1, -.12)); r = norm(a - hoch * (a @ hoch)); q = np.cross(r, hoch); fo = rund([(-.027, -.0165), (.027, -.0165), (.027, .0165), (-.027, .0165)], .008)
            N.platte('schwarz', b, (r, q, -hoch), [fo], .022, .0016, 2); N.platte('dunkel', b + hoch * .0118, (r, q, -hoch), [fo * 1.03], .0026, .0010, 2); N.platte('akzent', b + hoch * .0146, (r, q, -hoch), [fo], .0040, .0014, 2)
            for k in (-1, 1): schraube(N, b + hoch * .0160 + r * k * .0190 , hoch, .0030, .0022)
            if fein(): N.platte('dunkel', b + hoch * .0168, (r, q, -hoch), [rund([(-.011, -.008), (.011, -.008), (.011, .008), (-.011, .008)], .004)], .0008, .0003)
            hin = -q if (-q) @ v(0, 0, -1) > 0 else q; N.dreh('stahl', b + hin * .0150 - hoch * .002, hin, [(0, .0062), (.0030, .0062), (.0030, .0048), (.0022, .0046)], 20); N.dreh('glas', b + hin * .0150 - hoch * .002, hin, [(.0022, .0046), (.0024, 0)], 20)
            # Bremsleitung mit Hohlschraube, läuft vor dem Holm nach unten
            e = z - a * .038; N.dreh('stahl', e - n * .010, n, [(0, 0), (0, .0068), (.004, .0068), (.0045, .0085), (.0155, .0085), (.016, .0068), (.020, .0068), (.020, 0)], 6, 20)
            N.zug('leitung', [e - a * .004, e - a * .030 + v(0, .012, .020), v(.135, 1.135, .385), L(.095, .045, .098), L(.010, -.012, .104), L(-.090, -.030, .106), L(-.1240, -.075, .096), L(LEITUNG[0], -.12, LEITUNG[1]), L(LEITUNG[0], -.30, LEITUNG[1]), L(LEITUNG[0], -.475, LEITUNG[1])], .0038, 8, 9)
            N.zug('stahl', [e - a * .004, e - a * .022 + v(0, .0075, .012)], .0052, 12, 1)
            if not strom:
                # Gasgriff: geteiltes Gehäuse, Tülle, zwei Züge
                h = g - a * .0790; N.dreh('dunkel', h, a, [(-.0135, .013), (-.0135, .0215), (-.012, .0235), (-.0012, .0245), (-.0008, .0238), (.0008, .0238), (.0012, .0245), (.0110, .0235), (.0125, .0215), (.0125, .013)], 32)
                N.kasten('dunkel', h + n * .021 + f * .010 - a * .001, (.024, .020, .026), .005, (a, n, f))
                for q in (-1, 1): schraube(N, h + n * q * .0225 - f * .010, -f, .0026, .003)
                for k in (0, 1):
                    st = h + n * (.026 - k * .001) + f * (.018) + a * (k * .012 - .008); N.zug('stahl', [st, st + f * .016 - a * .006], .0042, 12, 1); N.zug('gummi', [st + f * .014 - a * .005, st + f * .032 - a * .014], [.0056, .0036], 12, 1)
                    N.zug('leitung', [st + f * .028 - a * .012, st + f * .055 - a * .036 + v(0, .008, 0), v(.128 + k * .011, 1.150, .372), v(.070 + k * .011, 1.050, .368), v(.038 + k * .009, .955, .330)], .0027, 8, 12)
            else: N.dreh('dunkel', g - a * .0790, a, [(-.0135, .013), (-.0135, .0235), (-.012, .0250), (.0110, .0250), (.0125, .0235), (.0125, .013)], 32)
            if bike != 'wespe':  # Startknopf
                k = g - a * .134; N.dreh('dunkel', k, a, [(-.007, .012), (-.007, .0165), (.007, .0165), (.007, .012)], 24); N.kasten('dunkel', k - f * .012 + n * .010, (.016, .020, .014), .004, (a, n, f)); N.dreh('knopf_gruen', k - f * .0185 + n * .012, -f, [(0, .0050), (.0028, .0050), (.0034, .0042), (.0034, 0)], 18)
        else:
            z = o + f * .034 + n * .001
            if not strom:
                # Kupplungszug mit Einstellrad und Faltenbalg
                N.dreh('schwarz', z + a * .004, -a, [(0, .004), (0, .0080), (.022, .0080), (.022, .0048), (.024, .0048)], 20)
                N.dreh('akzent', z - a * .020, -a, [(0, .0050), (0, .0102), (.0015, .0110), (.0085, .0110), (.010, .0102), (.010, .0040)], 14, 20)
                N.dreh('gummi', z - a * .030, -a, sum([[(i * .0055, .0064), (i * .0055 + .0027, .0078)] for i in range(5)], []) + [(.028, .0040)], 14, 60)
                e = z - a * .058; N.zug('leitung', [e, e - a * .022 + v(0, .008, .012), v(-.128, 1.140, .380), v(-.080, 1.03, .378), v(-.045, .93, .335), v(-.050, .84, .27)], .0034, 8, 14)
            else:
                N.zug('leitung', [z, z - a * .05 + v(0, .008, .014), v(-.12, 1.13, .378), v(-.07, 1.02, .375), v(-.045, .93, .335)], .0034, 8, 14)
            # Ausschalter und Zündkarten-Schalter
            k = g - a * .0815; N.dreh('dunkel', k, a, [(-.0085, .012), (-.0085, .0172), (-.0075, .0182), (.0075, .0182), (.0085, .0172), (.0085, .012)], 28)
            N.kasten('dunkel', k + n * .0165 - f * .009, (.018, .013, .018), .004, (a, n, f)); h = norm(n - f * .55); N.dreh('knopf_rot', k + n * .0205 - f * .0145, h, [(0, .0062), (.0030, .0062), (.0040, .0052), (.0040, 0)], 22)
            k = g - a * .132; N.dreh('dunkel', k, a, [(-.0065, .012), (-.0065, .0160), (.0065, .0160), (.0065, .012)], 24); N.kasten('dunkel', k - f * .013 + n * .008, (.015, .017, .010), .003, (a, n, f)); N.kasten('leucht' if strom else 'stahl', k - f * .0185 + n * .010, (.005, .009, .002), .0008, (a, n, f))
            N.zug('leitung', [k - f * .008 + n * .004, k - a * .02 + v(0, -.004, .016), v(-.10, 1.10, .30), v(-.03, 1.0, .315)], .0022, 7, 6)
    return N


def bruecke():
    """Obere Gabelbrücke, gefräst mit Taschen, Lenkkopfmutter, Gabelkappen mit Einstellern, untere Brücke"""
    N = Netz('bruecke'); ax = (QUER, VOR, AUF)
    halb = [(0, .046), (.034, .050), (.060, .080), (.093, .092), (.124, .076), (.131, .050), (.122, .024), (.094, .015), (.066, .020), (.050, -.010), (.030, -.030), (0, -.034)]
    um = rund(halb + [(-x, y) for x, y in halb[-2:0:-1]], .010, 2)
    loch = [kreis(.0292, 32, (s * HOLM_X, HOLM_VOR)) for s in (1, -1)]
    fenster = [rund([(s * .022, .030), (s * .050, .040), (s * .054, .016), (s * .040, .000), (s * .026, .004)][::s], .005) for s in (1, -1)]
    N.platte('bruecke', L(0, .090, 0), ax, [um] + loch + fenster + [kreis(.013, 28)], .026, .0022, 2)
    # Tasche in der Mitte sitzt tiefer und glänzt gefräst
    N.platte('akzent', L(0, .0890, 0), ax, [rund([(-.060, .042), (.060, .042), (.056, .002), (.030, -.024), (-.030, -.024), (-.056, .002)], .006), kreis(.013, 28)], .0205, .0004)
    for s in (1, -1):
        for y in (.030, .078): schraube(N, L(s * .131, .090, y - .002) - QUER * s * .006, QUER * s, .0034, .003)
        N.platte('schwarz', L(s * .128, .090, HOLM_VOR), (VOR, AUF, QUER * s), [rund([(-.036, -.011), (.036, -.011), (.036, .011), (-.036, .011)], .004)], .008, .001)
        # Gabelkappe mit Sechskant, Einstellschraube und Entlüftung
        k = L(s * HOLM_X, .1035, HOLM_VOR); N.dreh('gabel', k - AUF * .02, AUF, [(0, .0285), (.026, .0285), (.0275, .0272), (.0275, .0240)], 40)
        N.dreh('akzent', k, AUF, [(.0070, .0240), (.0095, .0238), (.0105, .0226), (.0105, .0165)], 40); N.platte('akzent', k + AUF * .0130, ax, [kreis(.0158, 6)], .0055, .0008); N.dreh('schwarz', k, AUF, [(.0155, .0095), (.0205, .0095), (.0212, .0088), (.0212, 0)], 24)
        if fein(): N.kasten('stahl', k + AUF * .0214, (.0125, .0008, .0020), .0002, (QUER, AUF, VOR)); schraube(N, k + AUF * .0100 + VOR * .0195, AUF, .0019, .0022)
    N.dreh('akzent', L(0, .1030, 0), AUF, [(0, .0185), (.0012, .0190), (.0022, .0160)], 32); N.platte('akzent', L(0, .1085, 0), ax, [kreis(.0165, 6), kreis(.0085, 24)], .0090, .0012, 2); N.dreh('dunkel', L(0, .108, 0), AUF, [(0, .0086), (.001, 0)], 20)
    # untere Brücke, breite Klemmung mit je zwei Schrauben
    N.platte('schwarz', L(0, -.086, 0), ax, [um] + loch, .036, .003)
    for s in (1, -1):
        for y in (-.012, .012): schraube(N, L(s * .126, -.086 + y, .078), VOR, .0038, .004)
    N.dreh('stahl', L(0, -.07, 0), AUF, [(0, .013), (.15, .013)], 20)
    return N


def tafel_vorn(licht=False):
    """Nummerntafel: gewölbte Schale vor den Holmen; licht = Lampenmaske für Enduro"""
    N = Netz('tafel'); halb = [(0, .128), (.066, .128), (.094, .108), (.100, .060), (.090, -.020), (.066, -.080), (.036, -.100), (0, -.102)]
    um = rund(halb + [(-x, y) for x, y in halb[-2:0:-1]], .022, 5); P, F = fuelle(um, [[(-.093, .070), (-.05, .083), (.05, .083), (.093, .070)]] if not licht else [], .017)
    def tiefe(q): x, y = q[:, 0], q[:, 1]; return .128 - 3.6 * x ** 2 - .55 * np.maximum(0, y - .083) + .10 * (y + .1) * 0 - .9 * np.maximum(0, -.03 - y) ** 1.3 + (.030 * np.exp(-((x / .062) ** 4 + ((y - .01) / .055) ** 4)) if licht else 0)
    V = STEUER + QUER * P[:, :1] + AUF * P[:, 1:] + VOR * tiefe(P)[:, None]; uv = atlas('tafel', P); N.blech('lack', V, F, uv, .0032, 'dunkel')
    if licht:
        o = L(0, .010, .150); N.dreh('dunkel', o - VOR * .02, VOR, [(0, .046), (.030, .050), (.032, .050), (.034, .046), (.030, .043), (.022, .041)], 40); N.dreh('chrom', o, VOR, [(.0, .012), (.004, .030), (.012, .042)], 32); N.dreh('scheinwerfer', o + VOR * .010, VOR, [(0, .042), (.004, .030), (.006, 0)], 32)
    if fein():
        # Halter zum Lenker: zwei Gummilaschen und Steg
        for s in (1, -1): N.zug('gummi', [L(s * .040, .108, .108), L(s * .040, .134, .070), L(s * .040, .142, .020), L(s * .040, .126, .000)], [(.007, .0016)] * 4, 8, 5, form=rund([(-1, -1), (1, -1), (1, 1), (-1, 1)], .3, 2))
        N.platte('dunkel', L(0, .055, .112), (QUER, AUF, VOR), [rund([(-.060, -.03), (.060, -.03), (.048, .030), (-.048, .030)], .008), rund([(-.040, -.016), (.040, -.016), (.032, .016), (-.032, .016)], .006)], .004, .001)
    return N


def handschutz():
    N = Netz('handschutz')
    for s in (1, -1):
        a, g = griffachse(s); p = [g + a * .060, g + a * .076 + v(0, -.002, .030), g + a * .060 + v(0, -.010, .100), g - a * .060 + v(0, -.022, .128), g - a * .150 + v(0, -.030, .092), L(s * .115, .128, .014)]
        N.zug('alu', p, [(.0045, .010)] * 6, 8, 6, form=rund([(-1, -1), (1, -1), (1, 1), (-1, 1)], .4, 2)); schraube(N, g + a * .070, a, .005, .003)
        um = rund([(-.100, -.026), (-.086, .020), (-.036, .040), (.046, .036), (.080, .016), (.082, -.018), (.054, -.038), (-.030, -.044)], .018, 4); P, F = fuelle(um, [], .012)
        x, y = P[:, 0], P[:, 1]; V = (g + a * x[:, None] + v(0, 1, .05) * (y[:, None] - .006) + v(0, 0, 1) * (.138 - 4.0 * np.maximum(0, x) ** 2 - 1.4 * np.minimum(0, x) ** 2 - 2.5 * y ** 2)[:, None])
        fl = F if s < 0 else F[:, ::-1]; q = np.cross(V[fl[:, 1]] - V[fl[:, 0]], V[fl[:, 2]] - V[fl[:, 0]]); fl = fl if q[:, 2].sum() > 0 else fl[:, ::-1]
        N.blech('lack', V, fl, atlas('hand_r' if s > 0 else 'hand_l', np.c_[P[:, 0] * s, P[:, 1]]), .003, 'dunkel')
    return N


# ---------- Gabel ----------
def holme():
    """Obere Rohre, fest in den Brücken"""
    N = Netz('holme')
    for s in (1, -1): N.dreh('gabel', L(s * HOLM_X, -.42, HOLM_VOR), AUF, [(0, .0245), (0, .0300), (.012, .0305), (.030, .0305), (.034, .0285), (.250, .0285), (.260, .0295), (.400, .0295), (.410, .0285), (.525, .0285)], 40, 25); N.dreh('gummi', L(s * HOLM_X, -.428, HOLM_VOR), AUF, [(0, .0245), (.001, .0275), (.008, .0290), (.009, .0245)], 32)
    return N


def tauchrohre():
    N = Netz('tauchrohre')
    achs = L(0, -.768, HOLM_VOR)
    for s in (1, -1):
        o = L(s * HOLM_X, -.768, HOLM_VOR); N.dreh('chrom', o + AUF * .02, AUF, [(0, .0235), (.45, .0235)], 32)
        um = rund([(-.024, .075), (.024, .075), (.030, .030), (.052, .024), (.084, .014), (.088, -.012), (.070, -.028), (.030, -.030), (-.018, -.014)], .008); N.platte('alu', o, (VOR, AUF, QUER), [um, kreis(.012, 20, (.061, 0))], .040, .004, 2); schraube(N, o + VOR * .030 - AUF * .030, -AUF, .005, .003); schraube(N, o + VOR * .012 - AUF * .024, -AUF, .005, .003)
        # Schützer: gewölbte Schale vor dem blanken Rohr
        P, F = fuelle(rund([(-.052, .245), (.052, .245), (.056, .10), (.046, .02), (.020, -.015), (-.020, -.015), (-.046, .02), (-.056, .10)], .012), [], .022); w = P[:, 0] / .040; f = .040
        V = o + QUER * (np.sin(w) * f)[:, None] + AUF * P[:, 1:] + VOR * (np.cos(w) * f - .006 + .010 * np.exp(-((P[:, 1] - .02) / .05) ** 2))[:, None]; N.blech('lack', V, F, atlas('holm_r' if s > 0 else 'holm_l', P), .003, 'dunkel')
    N.zug('stahl', [VORN - QUER * .125, VORN + QUER * .122], .0115, 24, 1); N.dreh('akzent', VORN + QUER * .115, QUER, [(0, .0165), (.006, .0165), (.0085, .0145), (.0085, .0075), (.004, .0075)], 6, 20)
    for s in (1, -1): N.dreh('akzent', VORN + QUER * s * .046, QUER * s, [(0, .022), (.024, .018), (.026, .014)], 28)
    return N


def bremse_vorn(gross):
    N = Netz('bremse_vorn'); r = .1375 if gross else .130; b = VORN + v(-.060, 0, 0); w = math.radians(152); d = v(0, math.sin(w), math.cos(w)); t = v(0, math.cos(w), -math.sin(w)); o = b + d * (r - .018)
    um = rund([(-.050, -.020), (-.036, .024), (.036, .026), (.052, -.016), (.030, -.030), (-.030, -.030)], .010, 3); farbe = 'akzent' if gross else 'schwarz'
    N.platte(farbe, o - QUER * .017, (t, d, -QUER), [um], .022, .004, 2); N.platte('schwarz', o + QUER * .014, (t, d, QUER), [um * .9], .016, .003, 2)
    for k in (-1, 1):
        N.dreh('stahl', o - QUER * .028 + t * k * .019, -QUER, [(0, .0125), (.0015, .0125), (.002, .009), (.0025, 0)], 24)
        if gross: N.dreh('stahl', o - QUER * .028 + t * k * .019 + d * 0, -QUER, [(.0025, .006), (.0035, 0)], 12)
    N.kasten('alu', b + d * (r + .010) + v(-.015, .010, -.030), (.012, .060, .020), .004); N.zug('leitung' if not gross else 'stahl', [o - QUER * .028 - t * .04, o + v(-.02, .06, -.05), L(-.128, -.57, .078), L(LEITUNG[0], -.50, LEITUNG[1]), L(LEITUNG[0], -.43, LEITUNG[1]), L(LEITUNG[0], -.355, LEITUNG[1])], .0036, 8, 5); return N


# ---------- Räder ----------
def scheibe(N, o, r, seite, loecher=22, dicke=.0032):
    n = loecher; w = np.linspace(0, 2 * math.pi, seg(n * 6), endpoint=False); q = lambda a: np.c_[np.cos(a), np.sin(a)]; au = q(w) * (r - .0035 + .0035 * np.cos(w * n / 2))[:, None]; iw = np.linspace(0, 2 * math.pi, seg(96), endpoint=False); inn = q(iw) * (r * .70 + .004 * np.cos(iw * 6))[:, None]
    l = [kreis(.0042, 6, tuple(q(np.array([k * 2 * math.pi / n]))[0] * (r * (.80 if k % 2 else .90)))) for k in range(n)] if fein() else []; N.platte('stahl', o, SEITE, [au, inn] + l, dicke, 0)
    for k in range(6 if fein() else 0):
        a = k * math.pi / 3; d = v(0, math.sin(a), math.cos(a)); t = v(0, math.cos(a), -math.sin(a)); N.platte('schwarz', o, (t, d, QUER), [rund([(-.010, r * .72), (.010, r * .72), (.016, .030), (-.016, .030)], .004)], dicke + .001, 0); schraube(N, o + d * .036 + QUER * seite * .002, QUER * seite, .0034, .002)


def rad(vorn):
    N = Netz('rad'); o = VORN if vorn else HINTEN; rf = .268 if vorn else .245; b = .024 if vorn else .031
    pr = [(-b, rf - .006), (-b - .002, rf + .006), (-b - .001, rf + .0095), (-b + .003, rf + .0095), (-b + .004, rf - .002), (0, rf - .006), (b - .004, rf - .002), (b - .003, rf + .0095), (b + .001, rf + .0095), (b + .002, rf + .006), (b, rf - .006), (b * .30, rf - .0185), (-b * .30, rf - .0185), (-b, rf - .006)]
    N.dreh('felge', o, QUER, pr, {1: 104, .5: 90, 0: 60}[FEIN[0]], 30)  # nah 64 Segmente
    hb, hr = (.034, .024) if vorn else (.040, .030)
    N.dreh('nabe', o, QUER, [(-hb - .006, .012), (-hb - .006, hr + .004), (-hb - .004, hr + .010), (-hb, hr + .010), (-hb + .004, hr + .001), (-hb * .4, hr * .72), (hb * .4, hr * .72), (hb - .004, hr + .001), (hb, hr + .010), (hb + .004, hr + .010), (hb + .006, hr + .004), (hb + .006, .012)], 28, 30)
    n = {1: 36, .5: 28, 0: 14}[FEIN[0]]
    for i in range(n):  # Speichen kreuzen sich dreifach
        s = 1 if i % 2 else -1; a = i * 2 * math.pi / n; u = a + (1 if (i // 2) % 2 else -1) * 1.02; h = o + v(s * (hb - .001), math.sin(u) * (hr + .006), math.cos(u) * (hr + .006)); f = o + v(s * .003, math.sin(a) * (rf - .018), math.cos(a) * (rf - .018))
        N.zug('speiche', [h, f], .0019 if vorn else .0021, 6 if fein() else 3, 1, False); d = norm(f - h)
        if fein(): N.dreh('akzent', f - d * .014, d, [(0, .0036), (.017, .0036)], 6, 20)
    if not vorn: N.dreh('akzent', o + QUER * .05, QUER, [(0, .030), (.010, .020), (.030, .018), (.032, .012)], 24)
    return N


REIFEN = dict(  # je Reihe über die halbe Breite (Winkel des Querschnitts in Grad, halb lang, halb breit, hoch), Teilung
    serie=(((0, .0085, .0125, .0145), (30, .0095, .0085, .0145), (56, .0090, .0070, .0130)), 40, 46), sand=(((14, .0060, .0200, .0215), (52, .0070, .0085, .0170)), 26, 40),
    hart=(((0, .0065, .0085, .0100), (20, .0065, .0060, .0100), (38, .0070, .0060, .0100), (57, .0070, .0060, .0095)), 56, 62), enduro=(((0, .0110, .0100, .0120), (24, .0100, .0070, .0120), (42, .0085, .0060, .0115), (60, .0110, .0050, .0100)), 44, 50))


def reifen(art, vorn):
    """Karkasse mit Wulst und Schulterrippen, darauf einzelne Stollen mit schrägen Flanken"""
    N = Netz('reifen'); reihen, th, tv = REIFEN[art]; o = VORN if vorn else HINTEN; b, ra, rf = (.041, .335, .268) if vorn else (.056, .335, .245); hoch = max(q[3] for q in reihen) if FEIN[0] else .002; rk = ra - hoch; hq = rk - rf - .004
    # Querschnitt: Superellipse von Wulst zu Wulst
    def quer(w): c, s = math.cos(w), math.sin(w); f = (abs(c) ** 2.3 + abs(s) ** 2.3) ** (-1 / 2.3); return s * f * b * .93, rk - .55 * hq + c * f * .55 * hq
    ws = np.radians(np.linspace(-138, 138, 15 if fein() else 9)); pr = [quer(w) for w in ws]; pr = [(-b * .52, rf + .004)] + pr + [(b * .52, rf + .004)]; K = Netz(''); K.dreh('flanke', o, QUER, pr, {1: 92, .5: 80, 0: 78}[FEIN[0]], 50); p_ = np.array(pr); lang = np.linalg.norm(np.diff(p_, axis=0), axis=1).sum(); rm = p_[:, 1].mean()
    for P, M, U in K.t['flanke']: N.t.setdefault('flanke' if FEIN[0] else 'gummi', []).append((P, M, U / [rm * 2 * math.pi / 3, lang]))  # Bild dreimal um den Reifen, einmal von Wulst zu Wulst
    if not FEIN[0]: return N
    n = tv if vorn else th; P, F = [], []
    for k in range(n):
        for z, (g, hl, hb, hh) in enumerate(reihen):
            for s in ((1, -1) if g else (1,)):
                if art == 'sand' and not vorn and g == 14 and s < 0: continue
                gr, br = (0, .036) if art == 'sand' and not vorn and g == 14 else (g, hb * (.80 if vorn else 1))
                if z % 2 == 0 and g == 0 and art == 'serie' and k % 2: teil = ((-1, .55), (1, .55))
                else: teil = ((0, 1),)
                for vs, fb in teil:
                    a0 = (k + (.5 if z % 2 else 0)) * 2 * math.pi / n; w = math.radians(gr) * s; m, r = quer(w); m2, r2 = quer(w + .02); t = norm(v(m2 - m, r2 - r, 0)); hin = v(-t[1], t[0], 0); hin = hin if hin[1] > 0 else -hin; ec = []
                    for h_, k_ in ((-.003, 1.18), (hh - .0016, .97), (hh, .80)) if fein() else ((-.003, 1.18), (hh, .90)):
                        for l_, q_ in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                            p = v(m, r, 0) + t * (q_ * br * fb * k_ + vs * br * 1.05) + hin * h_; wi = a0 + l_ * hl * k_ / ra + (.10 * hl / ra * q_ * s if g else 0); ec.append(o + v(p[0], math.cos(wi) * p[1], math.sin(wi) * p[1]))
                    i = len(P); P += ec
                    e_ = len(ec) - 4; f = [[e_, e_ + 1, e_ + 2, e_ + 3]] + [[z_ + j_, z_ + (j_ + 1) % 4, z_ + (j_ + 1) % 4 + 4, z_ + j_ + 4] for z_ in range(0, e_, 4) for j_ in range(4)]; q = np.cross(ec[5] - ec[4], ec[6] - ec[4]); aus = ec[4] - ec[0]
                    F += [[i + j for j in (x if q @ aus > 0 else x[::-1])] for x in f]
    N.roh('stollen', P, F, None, 60 if fein() else 20); return N


def kettenblatt(z):
    fein = lambda: FEIN[0]
    N = Netz('kettenblatt'); o = HINTEN + v(KETTE_X, 0, 0); r = .0159 / 2 / math.sin(math.pi / z); w = np.arange(z * 4) * 2 * math.pi / (z * 4); p = w * z % (2 * math.pi); ra = r + .0035 * np.clip(np.cos(p) * 1.6, -1, 1) - .001
    if fein() == 1:
        loch = []
        for k in range(6):
            a = np.radians(np.linspace(k * 60 + 8, k * 60 + 52, 8)); loch.append(rund(np.vstack([np.c_[np.cos(a), np.sin(a)] * (r - .016), np.c_[np.cos(a), np.sin(a)][::-1] * .062]), .005, 2))
        N.platte('blatt', o, SEITE, [np.c_[np.cos(w), np.sin(w)] * ra[:, None], kreis(.036, 30)] + loch, .0062, 0)
        for k in range(6): a = k * math.pi / 3; d = v(0, math.sin(a), math.cos(a)); N.dreh('stahl', o + d * .049 - QUER * .003, -QUER, [(0, .0075), (.005, .0075), (.0055, .0065), (.0055, 0)], 6, 20)
    else:  # Ring mit Armen, eine volle Scheibe wäre von weitem ein oranger Fleck
        n = 40 if fein() else 20
        for a, b in ((r + .001, r - .017), (.052, .030)):
            w = np.linspace(0, 2 * math.pi, n + 1)
            for q in (1, -1): N.flaeche('blatt', [[o + v(q * .003, math.sin(g) * x, math.cos(g) * x) for x in (b, a)] for g in w], um=q > 0)
        for k in range(6): a = k * math.pi / 3; d = v(0, math.sin(a), math.cos(a)); N.kasten('blatt', o + d * (r * .5 + .018), (.006, r - .05, .013), 0, (QUER, d, np.cross(QUER, d)))
    N.dreh('nabe', o, QUER, [(-.004, .020), (-.004, .038), (.010, .044), (.020, .036), (.036, .030), (.046, .034)], 32); return N


TAKTE = 3
def kette(z, takt=0):
    """Einzelne Laschen und Rollen, liegt um Ritzel und Kettenblatt. takt 0…1 = so weit ist sie um zwei Glieder weitergelaufen (vorwärts)"""
    N = Netz('kette'); x = KETTE_X; r2 = .0159 / 2 / math.sin(math.pi / z); r1 = .0159 / 2 / math.sin(math.pi / 13); A = v(x, .487, -.112); B = HINTEN + v(x, 0, 0); d = B - A; l = np.linalg.norm(d); w = math.atan2(d[1], d[2]); g = math.acos((r2 - r1) / l) ; pt = []
    # Außentangenten: oben und unten
    def P(m, r, a): return m + v(0, math.sin(a), math.cos(a)) * r
    ao, au = w + math.pi - g, w - math.pi + g; ao, au = w + (math.pi - g), w - (math.pi - g)
    for a in np.linspace(au, ao - 2 * math.pi, 14): pt.append(P(A, r1, a))
    for a in np.linspace(ao, au, 40): pt.append(P(B, r2, a))
    pt.append(pt[0]); pt = np.array(pt); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pt, axis=0), axis=1))]; n = int(round(s[-1] / .0159)); n -= n % 2; q = (np.linspace(0, s[-1], n + 1)[:-1] + takt * 2 * s[-1] / n) % s[-1]; K = np.stack([np.interp(q, s, pt[:, k]) for k in range(3)], 1)
    if not fein(): N.zug('kette', np.vstack([pt[::3], pt[:1]]), [(.008, .008)] * (len(pt[::3]) + 1), 4, 1, False); return N
    um = lambda b: [(-.0040, -b * .72), (0, -b), (.0044, -b * .78), (.0100, -b * .42), (.0155, -b * .78), (.0199, -b), (.0239, -b * .72), (.0239, b * .72), (.0199, b), (.0155, b * .78), (.0100, b * .42), (.0044, b * .78), (0, b), (-.0040, b * .72)]  # Acht mit Taille
    for i in range(n):
        a, b = K[i], K[(i + 1) % n]; t = norm(b - a); h = np.cross(QUER, t); lang = np.linalg.norm(b - a); u = np.array([(p[0] * lang / .0199, p[1]) for p in um(.0076)]); breit = .0052 if i % 2 else .0078; stoff_ = 'kette' if i % 2 else 'glied'
        for q_ in (1, -1):
            V = a + QUER * (q_ * breit) + u[:, :1] * t + u[:, 1:] * h; m = len(u); W = V + QUER * q_ * .0014; k = np.cross(t, h) @ QUER * q_; F = [list(range(m, 2 * m))]; N.roh(stoff_, np.vstack([V, W]), F if np.cross(W[1] - W[0], W[2] - W[1]) @ QUER * q_ > 0 else [f[::-1] for f in F], None, 30)
        N.dreh('stahl', a - QUER * .0052, QUER, [(0, .0050), (.0104, .0050)], 5, 80)
    return N


def bremse_hinten():
    N = Netz('bremse_hinten'); r = .120; b = HINTEN + v(.064, 0, 0); w = math.radians(38); d = v(0, math.sin(w), math.cos(w)); t = v(0, math.cos(w), -math.sin(w)); o = b + d * (r - .012); N.platte('schwarz', o + QUER * .012, (t, d, QUER), [rund([(-.040, -.026), (-.030, .022), (.030, .022), (.040, -.026)], .009, 3)], .024, .004, 2); N.dreh('stahl', o + QUER * .024, QUER, [(0, .013), (.002, .013), (.0028, .009), (.0028, 0)], 24)
    N.platte('dunkel', b + v(.016, .0, 0), SEITE, [rund([(-.02, -.10), (.045, -.085), (.095, -.02), (.075, .0), (.0, -.02), (-.03, -.06)], .012)], .004, .001); N.zug('leitung', [o + v(.012, .02, .03), v(.100, .47, -.45), v(.105, .50, -.30), v(.100, .47, -.17)], .0036, 8, 6); return N


# ---------- Fahrgestell ----------
def rasten(bike):
    """Hier stehen die Stiefel (griffe.json), nicht verschieben"""
    N = Netz('rasten')
    if not fein(): [N.kasten('stahl', v(s * .165, .444, -.10), (.13, .014, .05), 0) for s in (1, -1)]; return N
    for s in (1, -1):
        # Rasten: Zahnkranz, Gelenk
        r = v(s * .185, .450, -.10); N.kasten('stahl', r + v(-s * .070, -.012, 0), (.030, .030, .032), .004); 
        if fein():
            for z in (-.024, .024): N.kasten('stahl', r + v(0, -.006, z), (.094, .011, .005), 0)
            for i in range(7): N.kasten('stahl', r + v(s * (-.042 + i * .014), -.0045, 0), (.004, .013, .046), 0)
            for i in range(12): N.dreh('stahl', r + v(s * (-.040 + i % 6 * .016), .0005, -.024 if i < 6 else .024), (0, 1, 0), [(0, .0030), (.0055, .0012), (.0055, 0)], 5, 20)
        else: N.kasten('stahl', r - v(0, .006, 0), (.09, .012, .05), 0)
    if bike == 'volt': B = beweglich('Fussbremse', (.112, .415, -.095), QUER); B.zug('alu', [v(.112, .415, -.095), v(.128, .392, .0), v(.136, .400, .085), v(.140, .425, .125)], [(.004, .010), (.004, .009), (.004, .008), (.004, .006)], 8, 5); B.kasten('alu', v(.152, .427, .127), (.036, .008, .020), .002)
    return N


# ---------- Auspuff ----------
TOPF = rund([(-1, -.72), (-.45, -1.12), (.45, -1.12), (1, -.72), (1, .72), (.45, 1.12), (-.45, 1.12), (-1, .72)], .30, 3)


def topf(bike, art):
    """Endtopf. serie = Alu, titan = kürzer mit Carbonkappe (Stoff wird getauscht), leise = lang und dick mit kleinem Rohr"""
    N = Netz('topf'); zwei = False; zt = bike in ZWEI
    for s in (1, -1) if zwei else (1,):
        a, b = (v(.122, .658, -.432), v(.137, .822, -.735)) if zt else (v(.133, .671, -.400), v(.146, .848, -.755)); r = (.036 if zt else .040 if zwei else .046) * (1.10 if art == 'leise' else .96 if art == 'titan' else 1); d = norm(b - a); b = b + d * (.05 if art == 'leise' else -.04 if art == 'titan' else 0); l = np.linalg.norm(b - a); f = TOPF if not zt else None; hoch = np.cross(d, QUER)
        if zt: N.dreh('schwarz', a, d, [(0, .017), (.012, .020), (.050, r), (.062, r + .001), (.066, r)], 32); N.dreh('topf', a, d, [(.064, r), (l - .045, r)], 36); N.dreh('kappe', a, d, [(l - .048, r + .001), (l - .020, r + .001), (l - .004, r * .80), (l, r * .55), (l, r * .40)], 36)
        else:
            N.zug('schwarz', [a, a + d * .015, a + d * .055, a + d * .072], [(.020, .017), (.023, .020), (r * 1.01, r * 1.01), (r * 1.02, r * 1.02)], 12, 1, form=f); N.zug('topf', [a + d * .068, b - d * .060], [(r, r)] * 2, 12, 1, form=f); N.zug('kappe', [b - d * .064, b - d * .030, b - d * .006, b], [(r * 1.03, r * 1.03), (r * 1.03, r * 1.03), (r * .80, r * .80), (r * .60, r * .60)], 12, 1, form=f)
        e = r * (.26 if art == 'leise' else .44); N.dreh('stahl', b - d * .012, d, [(0, e), (.026, e), (.0265, e - .002), (.004, e - .002)], 24); N.dreh('russ', b - d * .012, d, [(.006, e - .002), (.0062, 0)], 20)
        if fein():
            for q in (.13, .86): N.zug('stahl', [a + d * (l * q - .005), a + d * (l * q + .005)], [(r * 1.035, r * 1.035)] * 2, 32, 1, form=f)
            N.kasten('schwarz', a + d * l * .42 + v(-s * .036, .036, 0), (.030, .034, .030), .005)
            if art != 'serie': o = a + d * l * .52 + v(s * r * 1.005, 0, 0) * (1 if not zt else 1.0); N.platte('schild', o, (d, hoch, QUER * s), [rund([(-.055, -.011), (.055, -.011), (.050, .011), (-.060, .011)], .003)], .0012, .0003)
    return N


# Bild: 1,6 m im Quadrat. name: (Mitte u, v in Metern, Mitte der Form, gedreht)
SEIT = 1.6
FELD = dict(kuehler_r=((.41, 1.37), (.150, .840)), kuehler_l=((1.19, 1.37), (.150, .840)), seite_r=((.36, .985), (-.490, .815)), seite_l=((1.06, .985), (-.490, .815)), tafel=((.115, .66), (0, .013)), vorne=((1.488, .48), (0, .44)), heck=((.52, .42), (0, .32)), polster=((1.0, .25), (0, 0)),
            holm_r=((.700, .47), (0, .115)), holm_l=((.830, .47), (0, .115)), hand_r=((1.02, .55), (0, .005)), hand_l=((1.255, .55), (0, .005)), rein=((.05, .05), (0, 0)))


SPIEGEL = dict(kuehler_l=-1, seite_l=-1, tafel=-1, hand_r=-1, hand_l=-1)  # so ist Schrift von außen lesbar


def atlas(name, p):
    """Ort auf dem Teil (Meter) → UV im Dekorbild. Linke Seiten sind gespiegelt, damit Schrift lesbar bleibt"""
    (u, w), (x, y) = FELD[name]; p = np.asarray(p, float); s = SPIEGEL.get(name, 1)
    return np.stack([(u + s * (p[..., 0] - x)) / SEIT, (w + p[..., 1] - y) / SEIT], -1)


def deckel_tank(bike):
    """Tankdeckel mit Griffmulden, Entlüftung in den Lenkkopf. Bei der Volt eine Ladeklappe"""
    N = Netz('tankdeckel'); q = BAU[bike][1]; vorlage(q, ()); z = .150 if q != 'stark' else .115; W = [form(bike, V.astype(float)) for k, V in VOLL[q].items() if k.startswith('V|nah|tank') or k.startswith('V|nah|sitz')]; o = v(0, max(W[k][(abs(W[k][:, 0]) < .035) & (abs(W[k][:, 2] - z) < .03)][:, 1].max(initial=0) for k in range(len(W))) + .001, z); d = norm(v(0, 1, -.03)); strom = bike == 'volt'
    if not fein(): N.dreh('dunkel' if strom else 'tankdeckel', o, d, [(.0, .036), (.020, .033), (.020, 0)], 24); return N
    N.dreh('schwarz', o, d, [(-.006, .046), (.003, .046), (.0045, .044), (.0045, .036)], 48)
    if strom:  # Ladeklappe mit Leuchtring
        N.dreh('leucht', o, d, [(.0045, .036), (.0056, .035), (.0056, .032), (.0045, .031)], 48); N.dreh('dunkel', o, d, [(.0045, .031), (.0070, .030), (.0078, .027), (.0078, 0)], 48); N.kasten('schwarz', o + d * .0085, (.030, .003, .008), .0012); return N
    w = np.linspace(0, 2 * math.pi, 73)[:-1]; r = .0335 + .0016 * np.clip(np.cos(w * 12) * 2.2, -1, 1); N.platte('tankdeckel', o + d * .0125, basis(d)[:2] + (d,), [np.c_[np.cos(w), np.sin(w)] * r[:, None]], .0165, .0018, 2, 50)
    N.dreh('schwarz', o, d, [(.0205, .0235), (.0225, .0225), (.0225, .0150), (.0210, .0140), (.0210, 0)], 40); N.dreh('stahl', o, d, [(.021, .0062), (.028, .0060), (.029, .0040), (.034, .0038), (.034, 0)], 14)
    N.zug('leitung', [o + d * .031, o + v(.002, .050, .010), o + v(.004, .056, .045), o + v(.003, .036, .085), L(0, .118, .0)], .0032, 9, 7); return N


def enduro_koerper():
    """Motorschutz, Seitenständer, Rücklicht"""
    N = Netz('enduro'); sp = [(.168, .440), (.156, .398), (.122, .352), (.06, .335), (-.02, .335), (-.13, .352)]; r = lambda x: .05 * max(0, abs(x) - .075) / .03; flach = lambda z: min(1, max(0, (.145 - z) / .06)); M = [[v(x, y + r(x) * flach(z), z - .8 * r(x) * (1 - flach(z))) for x in (-.112, -.095, -.075, 0, .075, .095, .112)] for z, y in kurve(sp, 4)]; V = np.array(M).reshape(-1, 3); a, b = len(M), 7
    F = np.array([f for i in range(a - 1) for j in range(b - 1) for k in [i * b + j] for f in ([k, k + 1, k + b + 1], [k, k + b + 1, k + b])]); n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])[:, 1].sum(); N.blech('alu', V, F if n < 0 else F[:, ::-1], V[:, [0, 2]], .004, 'alu', 30)
    N.zug('stahl', [v(-.110, .395, -.085), v(-.140, .37, -.20), v(-.150, .365, -.40)], .0095, 14, 3); N.kasten('stahl', v(-.152, .365, -.415), (.012, .036, .050), .004); return N


def ruecklicht(bike):
    """Sitzt unter der Spitze des Hecks"""
    N = Netz('ruecklicht'); q = BAU[bike][1]; vorlage(q, ()); V = np.vstack([form(bike, V.astype(float)) for k, V in VOLL[q].items() if k in ('V|nah|heck|lack', 'V|nah|heck|haut', 'V|nah|lack|lack', 'V|nah|lack|haut')]); z = V[:, 2].min() + .055; y = V[(abs(V[:, 2] - z) < .03) & (abs(V[:, 0]) < .04)][:, 1].min()
    N.kasten('dunkel', v(0, y - .006, z + .012), (.078, .022, .040), .005); N.kasten('ruecklicht', v(0, y - .007, z - .012), (.070, .016, .012), .004); return N


# ---------- Baugruppen aus den CC-BY-Vorlagen (vorlagen.py) ----------
VOLL = {}
# Bike: Quelle für Rahmen und Motor, Quelle für Kunststoff, Sitz und Tank, Verformung
BAU = dict(wespe=('yz', 'yz'), luchs=('ktm', 'yz'), donner=('ktm', 'ktm'), furie=('yz', 'ktm'), volt=('stark', 'stark'))
GRENZE = dict(yz=-.14, ktm=-.20, stark=-.22)  # vorn Kühlerverkleidung, dahinter Seitentafel
weich = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))


def form(bike, V):
    """Eigener Umriss je Bike: Kunststoff, Sitz und Tank werden gemeinsam weich verzogen"""
    x, y, z = V.T.copy(); vorn, hinten = weich((z - .02) / .20), weich((-.30 - z) / .55); tief = np.maximum(0, .86 - y)
    if bike == 'luchs': z = z + vorn * .035 + hinten * .070; y = y + vorn * tief * .42 - hinten * .004; x = x * (1 + .05 * vorn)
    if bike == 'wespe': y = y + hinten * .022 - vorn * tief * .12; x = x * (1 - .05 * vorn); z = z - hinten * .015
    if bike == 'furie': y = y + hinten * .050 - vorn * tief * .55; x = x * (1 + .10 * vorn + .06 * hinten); z = z + hinten * .040 + vorn * .02
    if bike == 'donner': z = z - hinten * .010; y = y - vorn * tief * .10
    return np.c_[x, y, z]


def heckteil(quelle, m, n): return (np.abs(n[:, 1]) > .5) & (m[:, 2] < -.66) & (m[:, 1] > .90) if quelle == 'stark' else np.zeros(len(m), bool)
def beidseitig(V, F):
    F = F[V[F][:, :, 0].mean(1) < 0]; return np.vstack([V, V * [-1, 1, 1]]), np.vstack([F, F[:, ::-1] + len(V)])


def vorlage(quelle, gruppen, bike=None, winkel=34, flach=False):
    """→ Netz. Lackteile bekommen ihr Stück aus dem Dekorbild, von der Seite oder von oben aufgelegt"""
    if quelle not in VOLL: VOLL[quelle] = dict(np.load(pathlib.Path(__file__).resolve().parent / f'vorlagen/{quelle}.npz'))
    N = Netz('+'.join(gruppen))
    for k, V in VOLL[quelle].items():
        art, wo_, g, mat = k.split('|')
        if art != 'V': continue
        if wo_ != ('mittel' if not FEIN[0] and (mat in ('anlauf', 'birne') or quelle == 'yz' and g in ('schwinge', 'fluegel', 'lack')) else STUFE[FEIN[0]]): continue  # diese Teile zerfallen in der fernen Fassung in Splitter
        F = VOLL[quelle]['F' + k[1:]].astype(int)
        if g not in gruppen: continue
        if flach and g == 'koerper': F = F[~((V[F][:, :, 2].mean(1) < -.38) & (V[F][:, :, 1].max(1) > .925))]  # Heckrahmen stünde über das niedrigere Heck hinaus
        if 'N' + k[1:] in VOLL[quelle]: E = F.ravel(); N.t.setdefault(mat, []).append(tuple(VOLL[quelle][c + k[1:]][E].astype(float) for c in 'VNU')); continue  # gebacken: Richtungen und UV gehören zum Bild
        V = form(bike, V.astype(float)) if bike else V.astype(float)
        if g == 'fluegel': V[:, 1] += .010 if quelle == 'stark' else (.030 if bike == 'furie' else .024) + .026 * np.clip((V[:, 2] - .45) / .40, 0, 1)  # Platz für das ganz eingefederte Rad (federn.py)
        if g == 'lack' and bike == 'furie': V, F = beidseitig(V, F)  # die rechte Seite der Vorlage hat ein Loch für ihren eigenen Endtopf
        if g == 'schwinge':  # Lager und Achse auf unsere Punkte legen
            a, b = dict(ktm=((.469, -.176), (.338, -.745)), yz=((.453, -.150), (.335, -.722)), stark=((.503, -.200), (.357, -.752)))[quelle]; a, b = np.array(a), np.array(b); A, B = SCHWINGE[1:], HINTEN[1:]; c = complex(*(B - A)[::-1]) / complex(*(b - a)[::-1]); w = ((V[:, 2] - a[1]) + 1j * (V[:, 1] - a[0])) * c; V = np.c_[V[:, 0], A[0] + w.imag, A[1] + w.real]
        if mat == 'anlauf': a = np.linalg.norm(V - [0, .62, .19], axis=1); N.roh(mat, V, F, np.c_[V[:, 0], .02 + a], winkel); continue  # Anlassfarben: am Zylinder blau, nach hinten gelb und grau
        if mat not in ('lack', 'haut'): N.roh(mat, V, F, None, winkel); continue
        m = V[F].mean(1); n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); n /= np.maximum(1e-12, np.linalg.norm(n, axis=1))[:, None]; s = np.where(m[:, 0] > 0, 1, 0)
        hinein = n[:, 1] < -.25 if g != 'lack' else n[:, 0] * (s * 2 - 1) < -.2  # Rückseiten ohne Dekor
        if mat == 'haut':  # einfache Haut: Rückseite dazu, etwas dahinter
            K = np.zeros_like(V); f = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); [np.add.at(K, F[:, k], f) for k in range(3)]; K /= np.maximum(1e-12, np.linalg.norm(K, axis=1))[:, None]; N.roh('dunkel', V - K * .0018, F[:, ::-1], None, winkel)
        if g == 'lack':  # was hinter einer anderen Verkleidung liegt, bleibt ebenfalls ohne Dekor
            B = BVHTree.FromPolygons(V.tolist(), F.tolist()); hinein |= np.array([B.ray_cast(Vector((a[0] + (2 * c - 1) * .004, a[1], a[2])), Vector((2 * c - 1, 0, 0)), .4)[0] is not None for a, c in zip(m + n * .001, s)])
        rand_ = []
        if g == 'lack' and bike:  # einzelne Lappen neben dem gezeichneten Feld bekommen nur die Grundfarbe vom Rand, sonst rutscht dort das Nachbarfeld hinein
            from shapely.geometry import Polygon; from shapely import contains_xy
            from shapely.ops import nearest_points; from shapely.geometry import Point; vo = m[:, 2] > GRENZE[quelle]; weg = np.zeros(len(F), bool)
            for f_ in ('kuehler', 'seite'):
                for s_ in (1, -1):
                    p_ = Polygon(umriss(bike, f_, s_)); i_ = np.flatnonzero(~hinein & ~heckteil(quelle, m, n) & (s == (s_ > 0)) & (vo == (f_ == 'kuehler')) & ~contains_xy(p_.buffer(.010), V[F][:, :, 2], V[F][:, :, 1]).all(1)); weg[i_] = True
                    for j_ in i_: a = nearest_points(p_.buffer(-.0025), Point(m[j_, 2], m[j_, 1]))[0]; rand_.append((F[j_], atlas(f_ + ('_r' if s_ > 0 else '_l'), np.array([[a.x, a.y]]) + (V[F[j_]][:, [2, 1]] - m[j_, [2, 1]]) * .02)))
            F, m, n, s, hinein = (a[~weg] for a in (F, m, n, s, hinein))
        if hinein.any(): N.roh('dunkel', V, F[hinein], None, winkel); F, m, n, s = (a[~hinein] for a in (F, m, n, s))
        if g in ('fluegel', 'heck'): wahl_ = {dict(fluegel='vorne', heck='heck')[g]: np.ones(len(F), bool)}
        else: heck = heckteil(quelle, m, n); vo = m[:, 2] > GRENZE[quelle]; wahl_ = {'heck': heck, 'kuehler_r': ~heck & vo & (s == 1), 'kuehler_l': ~heck & vo & (s == 0), 'seite_r': ~heck & ~vo & (s == 1), 'seite_l': ~heck & ~vo & (s == 0)}
        # Richtungen über alle Lackteile gemeinsam, UV je Feld
        P2 = []; F2 = []; FU = []; z = 0
        for t_, u_ in rand_: F2.append(t_[None]); P2.append(u_); FU.append(np.array([[z, z + 1, z + 2]])); z += 3
        for name, q in wahl_.items():
            P = np.c_[V[:, 0], np.maximum(0, (-.40 - V[:, 2]))] if name == 'heck' else np.c_[V[:, 0], V[:, 2] - V[:, 2].min()] if name == 'vorne' else V[:, [2, 1]]
            P2.append(atlas(name, P)); F2.append(F[q]); FU.append(F[q] + z); z += len(V)
        N.ecken('lack', V, np.vstack(F2), np.vstack(P2), np.vstack(FU), winkel)
    return N


LOCH = {}  # Öffnungen und zurückgesetzte Stellen je Feld, dort steht keine Schrift
def umriss(bike, feld, s=1):
    """Umriss des Lackteils von der Seite (z, y), für die Zeichnung im Dekorbild"""
    from shapely.geometry import Polygon; from shapely.ops import unary_union
    q = BAU[bike][1]; vorlage(q, ('lack',)); k = [k[1:] for k in VOLL[q] if k.startswith('V|nah|lack|') and k[11:] in ('lack', 'haut')]; z = np.cumsum([0] + [len(VOLL[q]['V' + a]) for a in k]); V = form(bike, np.vstack([VOLL[q]['V' + a] for a in k]).astype(float)); F = np.vstack([VOLL[q]['F' + a].astype(int) + b for a, b in zip(k, z)]); V, F = beidseitig(V, F) if bike == 'furie' else (V, F); m = V[F].mean(1); n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); n /= np.maximum(1e-12, np.linalg.norm(n, axis=1))[:, None]
    w = (m[:, 0] * s > 0) & ((m[:, 2] > GRENZE[q]) if feld == 'kuehler' else (m[:, 2] <= GRENZE[q]) & ~heckteil(q, m, n)); P = [Polygon(t[:, [2, 1]]) for t in V[F[w]]]; g = unary_union([p.buffer(.0008) for p in P if p.area > 1e-8]); g = max(g.geoms, key=lambda a: a.area) if hasattr(g, 'geoms') else g; aussen = unary_union([p.buffer(.0008) for p, a in zip(P, n[w][:, 0] * s) if a > .3 and p.area > 1e-8]); LOCH[bike, feld, s] = g.difference(aussen).buffer(-.0015).buffer(.0015); return np.array(g.simplify(.0015).exterior.coords)[:-1]


def zutat(bike):
    """Eigener Kupplungsdeckel über dem Schriftzug der Vorlage, Luftfilterkasten"""
    N = Netz('zutat'); q = BAU[bike][0]
    if q == 'stark' or not FEIN[0]: return N
    y, z, r_ = dict(ktm=(.533, -.041, .079), yz=(.4725, -.038, .068))[q]; V = np.vstack([V for k, V in VOLL[q].items() if k.startswith('V|nah|koerper')]); x = V[(np.hypot(V[:, 1] - y, V[:, 2] - z) < r_ * .8) & (V[:, 0] > 0)][:, 0].max(); o = v(x + .001, y, z)
    N.dreh('deckel', o, QUER, [(-.016, r_), (-.001, r_), (.0015, r_ * .965), (.0015, r_ * .80), (-.0005, r_ * .78), (-.0005, r_ * .40), (.0025, r_ * .37), (.0025, 0)], 56, 25)
    if fein():
        for i in range(6): w = i * math.pi / 3 + .4; d = v(0, math.sin(w), math.cos(w)); schraube(N, o + d * r_ * .885 + QUER * .0014, QUER, .0036, .003)
        for i in range(12): w = i * math.pi / 6; d = v(0, math.sin(w), math.cos(w)); N.zug('deckel', [o + d * r_ * .44, o + d * r_ * .74], [(.0022, .0020)] * 2, 6, 1)
    if bike == 'furie': N.kasten('dunkel', v(0, .800, -.300), (.150, .170, .250), .03)
    return N


def naht(quelle, z):
    """Schweißraupen um die Schwinge: Schnitt durch das Netz, darauf Schuppen"""
    from shapely.geometry import LineString; from shapely.ops import polygonize, unary_union
    N = Netz('naht'); S = vorlage(quelle, ('schwinge',)).t['rahmen']; P = np.concatenate([a[0] for a in S]).reshape(-1, 3, 3); L = []
    for t in P:
        d = t[:, 2] - z
        if (d > 0).all() or (d < 0).all(): continue
        q = [t[i] + (t[(i + 1) % 3] - t[i]) * d[i] / (d[i] - d[(i + 1) % 3]) for i in range(3) if (d[i] > 0) != (d[(i + 1) % 3] > 0)]
        if len(q) == 2 and np.linalg.norm(q[0] - q[1]) > 1e-5: L.append(LineString(np.round([q[0][:2], q[1][:2]], 5)))
    for p in polygonize(unary_union(L)):
        if p.area < 6e-4 or p.area > .012: continue
        l = p.exterior.length; n = int(l / .010) // 2 * 2; q = [p.exterior.interpolate(l * i / n) for i in range(n + 1)]; N.zug('naht', [v(a.x, a.y, z) for a in q], [.0036 if i % 2 else .0024 for i in range(n + 1)], 5, 1, False)
    return N


# Federbein je Vorlage: unteres und oberes Auge (Seitenansicht y, z)
FEDERBEIN = dict(ktm=((.345, -.272), (.770, -.110)), yz=((.352, -.281), (.797, -.139)), stark=((.400, -.352), (.845, -.215)))
PEDAL = dict(ktm=((.447, -.030), (.466, -.104)), yz=((.430, -.035), (.437, -.128)))  # Drehpunkt Schalthebel links, Fußbremse rechts
ZUGSTANGE = v(0, .460, -.305)  # so angelenkt bleibt ihre Länge beim Einfedern gleich (auf 3 % genau)


def federbein(quelle):
    """Oben fest am Rumpf (→ Netz), Feder wird kürzer, Fuß mit Kolbenstange fährt hoch, Zugstangen zur Schwinge"""
    u, o = (v(0, *a) for a in FEDERBEIN[quelle]); d = norm(o - u); N = vorlage(quelle, ('feder',)); t = lambda P: (P - u) @ d
    P = np.concatenate([a[0] for a in N.t['feder']]); a, b = t(P).min(), t(P).max(); mitte = (a + b) / 2
    fremd = lambda m, M: (M[:, 2] > -.10) & (M[:, 1] < .6)
    feder, rest = trenne(N, lambda m, M: np.full(len(M), m == 'feder')); inseln = {}
    # Zusammenhängende Teile gehören ganz nach oben oder ganz nach unten: Kolbenstange und Zylinder überlappen sich
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    unten, fest = Netz('federfuss'), Netz('federbein')
    for m, l in rest.t.items():
        for p, n_, w in l:
            _, j = np.unique(np.round(p, 4), axis=0, return_inverse=True); T = j.ravel().reshape(-1, 3); c, k = connected_components(coo_matrix((np.ones(len(T) * 2), (np.r_[T[:, 0], T[:, 1]], np.r_[T[:, 1], T[:, 2]])), shape=(T.max() + 1,) * 2), False); k = k[T[:, 0]]; M = p.reshape(-1, 3, 3).mean(1); tief = np.zeros(len(T), bool)
            for i in range(c):
                q = k == i
                if q.any(): x = t(p.reshape(-1, 3, 3)[q].reshape(-1, 3)); tief[q] = (x.min() + x.max()) / 2 < mitte - .02 and not fremd(m, M[q]).any()
            for Z, q in ((unten, tief), (fest, ~tief)):
                q = np.repeat(q, 3)
                if q.any(): Z.t.setdefault('schwarz' if Z is unten and m == 'gabel' else m, []).append((p[q], n_[q], w[q]))
    F = beweglich('Feder', u + d * b, d * (b - a)); F.dazu(feder); B = beweglich('Federfuss', u, d); B.dazu(unten)
    B.dreh('stahl', u + d * (a - .01), d, [(0, .008), (mitte - a + .03, .008)], 14)  # Kolbenstange
    Z = beweglich('Umlenkung', ZUGSTANGE, u - ZUGSTANGE); r = norm(u - ZUGSTANGE); h = np.cross(QUER, r); l = np.linalg.norm(u - ZUGSTANGE)
    for s in (1, -1): Z.platte('alu', ZUGSTANGE + QUER * s * .034, (r, h, QUER), [rund([(-.013, -.011), (l * .5, -.007), (l + .013, -.011), (l + .013, .011), (l * .5, .007), (-.013, .011)], .008)], .006, .0008)
    for p in (ZUGSTANGE, u): Z.dreh('stahl', p - QUER * .040, QUER, [(0, 0), (0, .008), (.080, .008), (.080, 0)], 10)
    return fest


def motorrad(stufe=1):
    """→ Liste (wo, bikes, steck, arten, Netz)"""
    FEIN[0] = stufe; o = []; BEWEGT.clear(); dazu = lambda wo, n, bikes=(), steck='', arten=(): o.append((wo, tuple(bikes), steck, tuple(arten), n)); nah = stufe == 1
    def los(wo, bikes):
        for N in BEWEGT: dazu(wo if N.name != 'Umlenkung' else 'schwinge', N, bikes)
        BEWEGT.clear()
    COCKPIT[0] = nah
    for a in ('serie', 'hoch', 'flach') if nah else ('serie',): dazu('lenkung', lenker(a), (), 'Lenker', (a,) if nah else ())
    for b, l in (('wespe', ('wespe',)), ('donner', ('luchs', 'donner', 'furie')), ('volt', ('volt',))) if FEIN[0] else (): dazu('lenkung', armaturen(b), l); los('lenkung', l)
    N = Netz('lenkung'); N.dazu(bruecke()).dazu(holme())
    if not FEIN[0]: [N.zug('dunkel', [g - a * .06, g + a * .062], .0185, 6, 1) for s in (1, -1) for a, g in (griffachse(s),)]  # Griffe, sonst wird der Lenker in der Ferne dünn
    dazu('lenkung', N); dazu('lenkung', tafel_vorn(), (), 'Schutz', ('serie', 'handschutz') if nah else ())
    if nah: dazu('lenkung', tafel_vorn(True), (), 'Schutz', ('enduro',)); dazu('lenkung', handschutz(), (), 'Schutz', ('handschutz', 'enduro')); COCKPIT[0] = False; dazu('koerper', enduro_koerper(), (), 'Schutz', ('enduro',))
    COCKPIT[0] = False
    dazu('gabel', tauchrohre())
    for g in (False, True) if nah else (False,): dazu('gabel', bremse_vorn(g), (), 'Bremsen', (('gross',) if g else ('serie',)) if nah else ()); N = Netz('scheibe_vorn'); scheibe(N, VORN + v(-.060, 0, 0), .1375 if g else .130, -1); dazu('vorderrad', N, (), 'Bremsen', (('gross',) if g else ('serie',)) if nah else ())
    dazu('vorderrad', rad(True)); N = rad(False); scheibe(N, HINTEN + v(.064, 0, 0), .120, 1, 18); dazu('hinterrad', N)
    for a in REIFEN if nah else ('serie',): dazu('vorderrad', reifen(a, True), (), 'Reifen', (a,) if nah else ()); dazu('hinterrad', reifen(a, False), (), 'Reifen', (a,) if nah else ())
    for a, z in (('serie', 48), ('kurz', 52), ('lang', 45)) if nah else (('serie', 48),): dazu('hinterrad', kettenblatt(z), (), 'Uebersetzung', (a,) if nah else ()); [dazu('schwinge', K, (), 'Uebersetzung', (a,) if nah else ()) for i in range(TAKTE if nah else 1) for K in (kette(z, i / TAKTE),) if not setattr(K, 'extra', f'kette:{i}:{z}' if nah else '')]
    for b in BIKES:
        if nah: dazu('koerper', ruecklicht(b), (b,), 'Schutz', ('enduro',))
        q, p = BAU[b]; N = vorlage(q, ('schwinge',)); N.dazu(bremse_hinten()) if q == 'stark' else None; [N.dazu(naht(q, z)) for z in ((-.255, -.660) if nah else ())]; dazu('schwinge', N, (b,))
        N = vorlage(q, ('koerper',) if nah else ('koerper', 'feder', 'hebel'), flach=b == 'luchs')
        if q == 'stark':  # die Kette der Vorlage weg (wir haben eine eigene), ihre Umlenkung an die Schwinge
            _, N = trenne(N, lambda m, M: (M[:, 0] > -.0895) & (M[:, 0] < -.0765) & (M[:, 2] < -.15) & (M[:, 1] < .48))
            if nah: link, N = trenne(N, lambda m, M: (abs(M[:, 0]) < .065) & (M[:, 1] < .475) & (M[:, 2] < -.225) if m == 'motor_stark' else np.zeros(len(M), bool)); link.name = 'umlenkung'; dazu('schwinge', link, (b,))
        if nah:
            N.dazu(federbein(q))
            if q in PEDAL: links, rechts = trenne(vorlage(q, ('hebel',)), lambda m, M: M[:, 0] < 0); beweglich('Schalthebel', (-.1, *PEDAL[q][0]), QUER).dazu(links); beweglich('Fussbremse', (.12, *PEDAL[q][1]), QUER).dazu(rechts)
        N.dazu(vorlage(p, ('sitz', 'tank', 'lack', 'heck') + (('kasten',) if b == 'wespe' else ()), b)).dazu(deckel_tank(b)).dazu(rasten(b)).dazu(zutat(b)); dazu('koerper', N, (b,)); los('koerper', (b,)); dazu('lenkung', vorlage(p, ('fluegel',), b), (b,))
        if b != 'volt':
            for a in ('serie', 'titan', 'leise') if nah else ('serie',): dazu('koerper', topf(b, a), (b,), 'Auspuff', (a,) if nah else ())
    FEIN[0] = 1; return o
