"""Alle Baugruppen der fünf Bikes. Eigene Formen, keiner Marke nachgebaut. Punkte in Metern, Unity-Achsen (form.py)"""
from form import *

VORN, HINTEN, SCHWINGE, STEUER = v(0, .339, .74), v(0, .33, -.74), v(0, .486, -.16), v(0, .979, .30)
AUF, VOR = v(0, .899, -.438), v(0, .438, .899)  # Lenkachse nach oben, quer dazu nach vorn
QUER = v(1, 0, 0); HOLM_X, HOLM_VOR = .093, .054  # Gabelholme
GRIFF = v(.325, 1.165, .225)  # Mitte des rechten Griffs. Hier greift der Fahrer (Fahrer.cs), nicht ändern
BIKES = ['wespe', 'luchs', 'donner', 'furie', 'volt']; ZWEI = ('wespe', 'furie'); VIER = ('luchs', 'donner')
SEITE = ((0, 0, 1), (0, 1, 0), (1, 0, 0))  # Ebene z, y für Frästeile von der Seite


def L(x, auf, vor): return STEUER + QUER * x + AUF * auf + VOR * vor
def fein(): return FEIN[0] == 1


COCKPIT = [False]  # im Cockpit sieht man jede Schraube von nah


def schraube(N, p, d, r=.0045, h=.004, mat='stahl', innen=True):
    """Innensechskant mit Bund"""
    if not fein(): return
    p, d = np.asarray(p, float), norm(d)
    if not COCKPIT[0]: N.dreh(mat, p, d, [(0, r * 1.4), (.0010, r * 1.35), (.0011, r), (h, r * .9), (h, 0)], 6, 25); return
    N.dreh(mat, p, d, [(0, r * 1.45), (.0009, r * 1.45), (.0011, r), (h, r), (h + .0004, r * .85), (h + .0004, r * .52 if innen else 0)], 14)
    if innen: a, b, _ = basis(d); N.platte('dunkel', p + d * (h - .0004), (a, b, d), [kreis(r * .56, 6)], .0008, 0)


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
    N.gitter_naht('lack', np.array(M), np.array(U), 40)
    if fein():
        for s in (1, -1): N.zug('dunkel', [pm + QUER * s * breit * .80 + vorn * math.cos(w) * f * (tief * .955) + oben * math.sin(w) * f * (hoch_ * .955) for w in np.linspace(0, 2 * math.pi, 41) for f in [(abs(math.cos(w)) ** 3.4 + abs(math.sin(w)) ** 3.4) ** (-1 / 3.4)]], .0011, 5, 1, False)
    return N


def armaturen(bike):
    N = Netz('armaturen'); strom = bike == 'volt'
    for s in (1, -1):
        a, g = griffachse(s)
        # Griffgummi: Muster kommt als Normalbild, dazu Ringe innen und außen
        N.dreh('griff', g, a, [(-.0655, .0125), (-.0655, .0245), (-.0640, .0258), (-.0620, .0255), (-.0605, .0238), (-.0595, .0180), (-.056, .0168), (.050, .0166), (.0535, .0172), (.055, .0200), (.0565, .0212), (.0600, .0212), (.0620, .0195), (.0625, .0100), (.0625, 0)], 30, 50)
        if fein():
            for q in (-.050, -.002, .044): N.dreh('griff', g, a, [(q, .0166), (q + .0006, .0176), (q + .0026, .0176), (q + .0032, .0166)], 30, 50)
        # Ebene der Hebel: 17° nach unten, dort liegt der Zeigefinger
        d = v(s * .318, 1.146, .297) - g; f = norm(d - a * (d @ a)); n = np.cross(a, f); n = n if n[1] > 0 else -n; ax = (a, f, n); O = g
        # geschmiedeter Hebel: flacher Querschnitt, Knick am Drehpunkt, Kugel am Ende
        bl = [(-.106, .044, .0060, .0048), (-.0975, .0525, .0080, .0050), (-.080, .0605, .0078, .0048), (-.050, .0670, .0064, .0044), (-.010, .0705, .0058, .0042), (.025, .0695, .0056, .0042), (.046, .0650, .0050, .0042), (.056, .0605, .0044, .0044)]
        N.zug('hebel', [O + a * q[0] + f * q[1] for q in bl], [(q[2], q[3]) for q in bl], 12, 4, hoch=n); k = O + a * .0575 + f * .0600; N.dreh('hebel', k, a, [(-.0066 * math.cos(q), .0066 * math.sin(q)) for q in np.linspace(0, math.pi, 8)], 14, 60)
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
            N.zug('leitung', [e - a * .004, e - a * .030 + v(0, .012, .020), v(.135, 1.135, .385), L(.095, .045, .098), L(.010, -.035, .100), L(-.090, -.130, .096), L(-.126, -.26, .086), L(-.1265, -.475, .076)], .0038, 8, 6)
            N.zug('stahl', [e - a * .004, e - a * .022 + v(0, .0075, .012)], .0052, 12, 1)
            if not strom:
                # Gasgriff: geteiltes Gehäuse, Tülle, zwei Züge
                h = g - a * .0790; N.dreh('dunkel', h, a, [(-.0135, .013), (-.0135, .0215), (-.012, .0235), (-.0012, .0245), (-.0008, .0238), (.0008, .0238), (.0012, .0245), (.0110, .0235), (.0125, .0215), (.0125, .013)], 32)
                N.kasten('dunkel', h + n * .021 + f * .010 - a * .001, (.024, .020, .026), .005, (a, n, f))
                for q in (-1, 1): schraube(N, h + n * q * .0225 - f * .010, -f, .0026, .003)
                for k in (0, 1):
                    st = h + n * (.026 - k * .001) + f * (.018) + a * (k * .012 - .008); N.zug('stahl', [st, st + f * .016 - a * .006], .0042, 12, 1); N.zug('gummi', [st + f * .014 - a * .005, st + f * .032 - a * .014], [.0056, .0036], 12, 1)
                    N.zug('leitung', [st + f * .028 - a * .012, st + f * .055 - a * .036 + v(0, .008, 0), v(.128 + k * .011, 1.150, .372), v(.070 + k * .011, 1.050, .368), v(.038 + k * .009, .955, .330)], .0027, 8, 7)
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
                e = z - a * .058; N.zug('leitung', [e, e - a * .022 + v(0, .008, .012), v(-.128, 1.140, .380), v(-.080, 1.03, .378), v(-.045, .93, .335), v(-.050, .84, .27)], .0034, 10, 7)
            else:
                N.zug('leitung', [z, z - a * .05 + v(0, .008, .014), v(-.12, 1.13, .378), v(-.07, 1.02, .375), v(-.045, .93, .335)], .0034, 10, 7)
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
    N.kasten('alu', b + d * (r + .010) + v(-.015, .010, -.030), (.012, .060, .020), .004); N.zug('leitung' if not gross else 'stahl', [o - QUER * .028 - t * .04, o + v(-.02, .06, -.05), L(-.128, -.55, .066), L(-.1265, -.44, .078), L(-.1265, -.355, .081)], .0036, 8, 5); return N


# ---------- Räder ----------
def scheibe(N, o, r, seite, loecher=22, dicke=.0032):
    n = loecher; w = np.linspace(0, 2 * math.pi, seg(n * 6), endpoint=False); q = lambda a: np.c_[np.cos(a), np.sin(a)]; au = q(w) * (r - .0035 + .0035 * np.cos(w * n / 2))[:, None]; iw = np.linspace(0, 2 * math.pi, seg(96), endpoint=False); inn = q(iw) * (r * .70 + .004 * np.cos(iw * 6))[:, None]
    l = [kreis(.0042, 6, tuple(q(np.array([k * 2 * math.pi / n]))[0] * (r * (.80 if k % 2 else .90)))) for k in range(n)] if fein() else []; N.platte('stahl', o, SEITE, [au, inn] + l, dicke, 0)
    for k in range(6):
        a = k * math.pi / 3; d = v(0, math.sin(a), math.cos(a)); t = v(0, math.cos(a), -math.sin(a)); N.platte('schwarz', o, (t, d, QUER), [rund([(-.010, r * .72), (.010, r * .72), (.016, .030), (-.016, .030)], .004)], dicke + .001, .0006); schraube(N, o + d * .036 + QUER * seite * .002, QUER * seite, .0034, .002)


def rad(vorn):
    N = Netz('rad'); o = VORN if vorn else HINTEN; rf = .268 if vorn else .245; b = .024 if vorn else .031
    pr = [(-b, rf - .006), (-b - .002, rf + .006), (-b - .001, rf + .0095), (-b + .003, rf + .0095), (-b + .004, rf - .002), (0, rf - .006), (b - .004, rf - .002), (b - .003, rf + .0095), (b + .001, rf + .0095), (b + .002, rf + .006), (b, rf - .006), (b * .30, rf - .0185), (-b * .30, rf - .0185), (-b, rf - .006)]
    N.dreh('felge', o, QUER, pr, 52, 30)
    hb, hr = (.034, .024) if vorn else (.040, .030)
    N.dreh('nabe', o, QUER, [(-hb - .006, .012), (-hb - .006, hr + .004), (-hb - .004, hr + .010), (-hb, hr + .010), (-hb + .004, hr + .001), (-hb * .4, hr * .72), (hb * .4, hr * .72), (hb - .004, hr + .001), (hb, hr + .010), (hb + .004, hr + .010), (hb + .006, hr + .004), (hb + .006, .012)], 28, 30)
    n = 36 if fein() else 18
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
    N = Netz('reifen'); reihen, th, tv = REIFEN[art]; o = VORN if vorn else HINTEN; b, ra, rf = (.041, .335, .268) if vorn else (.056, .335, .245); hoch = max(q[3] for q in reihen) if fein() else .002; rk = ra - hoch; hq = rk - rf - .004
    # Querschnitt: Superellipse von Wulst zu Wulst
    def quer(w): c, s = math.cos(w), math.sin(w); f = (abs(c) ** 2.3 + abs(s) ** 2.3) ** (-1 / 2.3); return s * f * b * .93, rk - .55 * hq + c * f * .55 * hq
    ws = np.radians(np.linspace(-138, 138, 15 if fein() else 9)); pr = [quer(w) for w in ws]; pr = [(-b * .52, rf + .004)] + pr + [(b * .52, rf + .004)]; N.dreh('gummi', o, QUER, pr, 48 if fein() else 78, 50)
    if not fein(): return N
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
                    for h_, k_ in ((-.003, 1.18), (hh, .90)):
                        for l_, q_ in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                            p = v(m, r, 0) + t * (q_ * br * fb * k_ + vs * br * 1.05) + hin * h_; wi = a0 + l_ * hl * k_ / ra + (.10 * hl / ra * q_ * s if g else 0); ec.append(o + v(p[0], math.cos(wi) * p[1], math.sin(wi) * p[1]))
                    i = len(P); P += ec
                    f = [[4, 5, 6, 7], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]]; q = np.cross(ec[5] - ec[4], ec[6] - ec[4]); aus = ec[4] - ec[0]
                    F += [[i + j for j in (x if q @ aus > 0 else x[::-1])] for x in f]
    N.roh('stollen', P, F, None, 20); return N


def kettenblatt(z):
    N = Netz('kettenblatt'); o = HINTEN + v(-.052, 0, 0); r = .0159 / 2 / math.sin(math.pi / z); w = np.arange(z * 4) * 2 * math.pi / (z * 4); p = w * z % (2 * math.pi); ra = r + .0035 * np.clip(np.cos(p) * 1.6, -1, 1) - .001
    if fein():
        loch = []
        for k in range(6):
            a = np.radians(np.linspace(k * 60 + 8, k * 60 + 52, 8)); loch.append(rund(np.vstack([np.c_[np.cos(a), np.sin(a)] * (r - .016), np.c_[np.cos(a), np.sin(a)][::-1] * .062]), .005, 2))
        N.platte('blatt', o, SEITE, [np.c_[np.cos(w), np.sin(w)] * ra[:, None], kreis(.036, 30)] + loch, .0062, 0)
        for k in range(6): a = k * math.pi / 3; d = v(0, math.sin(a), math.cos(a)); N.dreh('stahl', o + d * .049 - QUER * .003, -QUER, [(0, .0075), (.005, .0075), (.0055, .0065), (.0055, 0)], 6, 20)
    else: N.platte('blatt', o, SEITE, [kreis(r, 36)], .006, 0)
    N.dreh('nabe', o, QUER, [(-.001, .020), (-.001, .038), (.010, .042), (.016, .038)], 32); return N


def kette(z):
    """Einzelne Laschen und Rollen, liegt um Ritzel und Kettenblatt"""
    N = Netz('kette'); x = -.052; r2 = .0159 / 2 / math.sin(math.pi / z); r1 = .0159 / 2 / math.sin(math.pi / 13); A = v(x, .487, -.112); B = HINTEN + v(x, 0, 0); d = B - A; l = np.linalg.norm(d); w = math.atan2(d[1], d[2]); g = math.acos((r2 - r1) / l) ; pt = []
    # Außentangenten: oben und unten
    def P(m, r, a): return m + v(0, math.sin(a), math.cos(a)) * r
    ao, au = w + math.pi - g, w - math.pi + g; ao, au = w + (math.pi - g), w - (math.pi - g)
    for a in np.linspace(au, ao - 2 * math.pi, 14): pt.append(P(A, r1, a))
    for a in np.linspace(ao, au, 40): pt.append(P(B, r2, a))
    pt.append(pt[0]); pt = np.array(pt); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pt, axis=0), axis=1))]; n = int(round(s[-1] / .0159)); n -= n % 2; q = np.linspace(0, s[-1], n + 1)[:-1]; K = np.stack([np.interp(q, s, pt[:, k]) for k in range(3)], 1)
    if not fein(): N.zug('kette', np.vstack([pt[::3], pt[:1]]), [(.008, .008)] * (len(pt[::3]) + 1), 4, 1, False); return N
    um = lambda b: [(-.0036, -b * .85), (.0199 + .0036, -b * .85), (.0199 + .0064, 0), (.0199 + .0036, b * .85), (-.0036, b * .85), (-.0066, 0)]
    for i in range(n):
        a, b = K[i], K[(i + 1) % n]; t = norm(b - a); h = np.cross(QUER, t); lang = np.linalg.norm(b - a); u = np.array([(p[0] * lang / .0199, p[1]) for p in um(.0072)]); breit = .0062 if i % 2 else .0084
        for q_ in (1, -1):
            V = a + QUER * (q_ * breit) + u[:, :1] * t + u[:, 1:] * h; m = len(u); W = V + QUER * q_ * .0014; k = np.cross(t, h) @ QUER * q_; F = [list(range(m, 2 * m))] + [[j, (j + 1) % m, (j + 1) % m + m, j + m] for j in range(m)]; N.roh('kette', np.vstack([V, W]), F if k > 0 else [f[::-1] for f in F], None, 30)
        N.dreh('kette', a - QUER * .0060, QUER, [(0, .0046), (.0120, .0046)], 5, 80)
    return N


def schwinge(stahl=False):
    N = Netz('schwinge'); form = rund([(-1, -1), (1, -1), (1, 1), (-1, 1)], .32, 1)
    for s in (1, -1):
        N.zug('rahmen', [v(s * .088, .486, -.135), v(s * .088, .482, -.19), v(s * .090, .455, -.33), v(s * .098, .395, -.55), v(s * .101, .345, -.70), v(s * .101, .333, -.785)], [(.012, .028), (.014, .034), (.013, .036), (.012, .029), (.012, .024), (.011, .021)], 8, 5, form=form)
        # Achsaufnahme mit Kettenspanner
        N.platte('rahmen', HINTEN + v(s * .101, 0, -.010), SEITE, [rund([(.050, -.024), (.050, .024), (-.040, .024), (-.052, .010), (-.052, -.010), (-.040, -.024)], .006)], .026, .002); N.kasten('akzent', HINTEN + v(s * .1155, 0, 0), (.004, .032, .036), .002); N.zug('stahl', [HINTEN + v(s * .101, 0, -.055), HINTEN + v(s * .101, 0, -.082)], .0042, 10, 1); N.dreh('stahl', HINTEN + v(s * .101, 0, -.062), v(0, 0, -1), [(0, 0), (0, .0078), (.006, .0078), (.006, 0)], 6, 20)
    N.zug('rahmen', [v(-.09, .462, -.285), v(0, .468, -.290), v(.09, .462, -.285)], [(.030, .026)] * 3, 8, 2, form=form); N.dreh('schwarz', SCHWINGE - QUER * .112, QUER, [(0, 0), (0, .016), (.224, .016), (.224, 0)], 24)
    N.zug('stahl', [HINTEN - QUER * .124, HINTEN + QUER * .122], .0125, 24, 1); N.dreh('akzent', HINTEN + QUER * .117, QUER, [(0, .019), (.008, .019), (.010, .017), (.010, .008), (.005, .008)], 6, 20); N.dreh('akzent', HINTEN - QUER * .117, -QUER, [(0, .019), (.008, .019), (.010, .017), (.010, .008), (.005, .008)], 6, 20)
    # Kettenschleifer, Kettenführung
    N.zug('dunkel', [v(-.070, .520, -.150), v(-.070, .517, -.20), v(-.072, .492, -.33)], [(.020, .006)] * 3, 8, 4, form=form)
    N.platte('dunkel', v(-.052, .300, -.545), SEITE, [rund([(-.045, -.030), (.045, -.022), (.050, .040), (-.035, .036)], .010), rund([(-.030, -.012), (.032, -.006), (.034, .018), (-.024, .016)], .005)], .042, .003)
    return N


def bremse_hinten():
    N = Netz('bremse_hinten'); r = .120; b = HINTEN + v(.064, 0, 0); w = math.radians(38); d = v(0, math.sin(w), math.cos(w)); t = v(0, math.cos(w), -math.sin(w)); o = b + d * (r - .012); N.platte('schwarz', o + QUER * .012, (t, d, QUER), [rund([(-.040, -.026), (-.030, .022), (.030, .022), (.040, -.026)], .009, 3)], .024, .004, 2); N.dreh('stahl', o + QUER * .024, QUER, [(0, .013), (.002, .013), (.0028, .009), (.0028, 0)], 24)
    N.platte('dunkel', b + v(.016, .0, 0), SEITE, [rund([(-.02, -.10), (.045, -.085), (.095, -.02), (.075, .0), (.0, -.02), (-.03, -.06)], .012)], .004, .001); N.zug('leitung', [o + v(.012, .02, .03), v(.100, .47, -.45), v(.105, .50, -.30), v(.100, .47, -.17)], .0036, 8, 6); return N


# ---------- Fahrgestell ----------
def rahmen(rohr):
    """rohr = Stahlrohre wie früher, sonst Alu-Brückenrahmen mit Kastenprofilen"""
    N = Netz('rahmen'); form = rund([(-1, -1), (1, -1), (1, 1), (-1, 1)], .38, 1); N.dreh('rahmen', L(0, -.066, 0), AUF, [(0, .020), (0, .030), (.012, .032), (.018, .028), (.115, .028), (.121, .032), (.134, .030), (.134, .020)], 36)
    N.dreh('schwarz', L(0, .066, 0), AUF, [(0, .033), (.006, .033), (.009, .028)], 32)
    for s in (1, -1):
        if rohr:
            N.zug('rahmen', [v(s * .012, .950, .285), v(s * .035, .915, .16), v(s * .058, .865, .0), v(s * .080, .74, -.12), v(s * .088, .60, -.165), v(s * .088, .46, -.165)], .0155, 16, 6); N.zug('rahmen', [v(s * .010, .885, .315), v(s * .030, .70, .285), v(s * .058, .46, .235), v(s * .066, .372, .17), v(s * .066, .355, .04), v(s * .072, .372, -.12), v(s * .088, .45, -.165)], .0140, 16, 6)
        else:
            N.zug('rahmen', [v(s * .024, .948, .285), v(s * .062, .920, .215), v(s * .094, .845, .085), v(s * .102, .735, -.055), v(s * .100, .610, -.140), v(s * .094, .500, -.170), v(s * .088, .430, -.165)], [(.013, .040), (.014, .050), (.013, .049), (.013, .043), (.0135, .040), (.015, .040), (.012, .028)], 8, 5, form=form)
            N.zug('rahmen', [v(s * .008, .880, .318), v(s * .022, .70, .295), v(s * .052, .47, .240), v(s * .062, .378, .175), v(s * .063, .352, .05), v(s * .072, .372, -.11), v(s * .088, .435, -.165)], [(.015, .017)] * 7, 8, 5, form=form)
            # Schwingenlager-Platte mit Fräsfeldern
            N.platte('rahmen', v(s * .100, .500, -.168), SEITE, [rund([(-.040, -.085), (.030, -.085), (.044, -.02), (.052, .080), (.004, .092), (-.036, .030)], .014, 3), rund([(-.018, .030), (.020, .034), (.018, .066), (.0, .062)], .006)], .016, .003, 2)
        N.dreh('akzent', v(s * .106, .486, -.16), QUER * s, [(0, .021), (.006, .021), (.0085, .018), (.0085, .010), (.004, .010)], 24)
        # Heckrahmen
        N.zug('rahmen', [v(s * .060, .870, -.030), v(s * .064, .885, -.25), v(s * .062, .905, -.62)], [(.0085, .012)] * 3, 8, 4, form=form); N.zug('rahmen', [v(s * .084, .630, -.165), v(s * .076, .72, -.33), v(s * .064, .885, -.58)], [(.0080, .011)] * 3, 8, 4, form=form)
        # Rasten: Zahnkranz, Gelenk
        r = v(s * .185, .450, -.10); N.kasten('stahl', r + v(-s * .070, -.012, 0), (.030, .030, .032), .004); 
        if fein():
            for z in (-.024, .024): N.kasten('stahl', r + v(0, -.006, z), (.094, .011, .005), 0)
            for i in range(7): N.kasten('stahl', r + v(s * (-.042 + i * .014), -.0045, 0), (.004, .013, .046), 0)
            for i in range(12): N.dreh('stahl', r + v(s * (-.040 + i % 6 * .016), .0005, -.024 if i < 6 else .024), (0, 1, 0), [(0, .0030), (.0055, .0012), (.0055, 0)], 5, 20)
        else: N.kasten('stahl', r - v(0, .006, 0), (.09, .012, .05), 0)
    N.zug('rahmen', [v(-.062, .905, -.60), v(.062, .905, -.60)], .009, 10, 1)
    # Federbein mit Schraubenfeder, Ausgleichsbehälter, oben und unten Lager
    u, o = v(0, .485, -.235), v(0, .815, -.115); d = norm(o - u); l = np.linalg.norm(o - u); a, b, _ = basis(d); N.dreh('chrom', u, d, [(.03, .008), (l * .55, .008)], 14); N.dreh('schwarz', u, d, [(l * .5, .024), (l, .024), (l, .001)], 24); N.dreh('akzent', u, d, [(l * .86, .024), (l * .86, .037), (l * .90, .037), (l * .905, .024)], 28); N.dreh('schwarz', u, d, [(.050, .008), (.050, .036), (.060, .036), (.064, .010)], 28)
    if fein(): w = np.linspace(0, 2 * math.pi * 6.5, 6 * 13 + 7); N.zug('feder', [u + d * (.066 + (l * .86 - .070) * i / (len(w) - 1)) + (a * math.cos(q) + b * math.sin(q)) * .0315 for i, q in enumerate(w)], .0056, 7, 1)
    else: N.dreh('feder', u, d, [(.066, .034), (l * .85, .034)], 10)
    N.dreh('schwarz', o + v(.052, -.055, .010), v(.02, .02, -1), [(0, 0), (0, .020), (.004, .023), (.100, .023), (.104, .020), (.104, 0)], 24)
    # Bremspedal rechts, Schalthebel links
    N.zug('alu', [v(.112, .415, -.095), v(.128, .392, .0), v(.136, .400, .085), v(.140, .425, .125)], [(.004, .010), (.004, .009), (.004, .008), (.004, .006)], 8, 5, form=form); N.kasten('alu', v(.152, .427, .127), (.036, .008, .020), .002)
    return N


def schalthebel():
    N = Netz('schalthebel'); N.zug('alu', [v(-.112, .455, -.030), v(-.128, .448, .03), v(-.132, .440, .10)], [(.004, .009), (.004, .008), (.004, .007)], 8, 4, form=rund([(-1, -1), (1, -1), (1, 1), (-1, 1)], .38, 1)); N.zug('gummi', [v(-.134, .440, .102), v(-.170, .440, .102)], .0080, 14, 1); N.dreh('alu', v(-.100, .455, -.030), -QUER, [(0, .011), (.016, .011), (.017, 0)], 18); return N


def kuehler():
    """Zwei Kühler mit schwarzen Lamellen davor, Schläuche mit Schellen"""
    N = Netz('kuehler')
    for s in (1, -1):
        o = v(s * .080, .838, .262); ax = (v(1, 0, -s * .10), norm(v(0, 1, .06)), v(s * .10, -.06, 1)); N.kasten('lamelle', o, (.076, .200, .024), .002, ax); A = [norm(q) for q in ax]
        for q in (-1, 1): N.kasten('alu', o + A[1] * q * .108, (.084, .022, .034), .007, ax)
        if fein():
            for i in range(9): N.kasten('dunkel', o + A[2] * .024 + A[1] * (-.088 + i * .022), (.084, .0035, .022), 0, (A[0], norm(A[1] + A[2] * .8), norm(A[2] - A[1] * .8)))
            for q in (-1, 1): N.kasten('dunkel', o + A[2] * .024 + A[0] * q * .042, (.006, .205, .022), .002, ax)
        N.zug('leitung', [o - A[1] * .110, o + v(-s * .015, -.150, .0), v(s * .060, .640, .235), v(s * .055, .600, .185)], .0115, 14, 5); N.dreh('stahl', o - A[1] * .118, -A[1], [(0, .0115), (0, .0132), (.008, .0132), (.008, .0115)], 20)
    return N


# ---------- Motoren ----------
def gehaeuse(N, s=1.0, unten=0):
    m = v(0, .485, -.030); um = [(.160, -.078), (.186, .010), (.156, .095), (.070, .125), (-.080, .125), (-.150, .095), (-.165, .0), (-.140, -.085), (-.020, -.122 - unten), (.115, -.122 - unten)]; u = rund(np.array(um) * s, .030, 4); N.platte('guss', m, SEITE, [u], .150, .012, 3); N.platte('guss', m, SEITE, [u * 1.035], .008, .001)
    for x in (.079, -.079): N.platte('guss', m + v(x, 0, 0), SEITE, [rund(np.array(um) * s * .94, .026, 4)], .010, .002)
    if fein():
        for i in range(len(um)): schraube(N, m + v(.084, um[i][1] * s * .89, um[i][0] * s * .89), QUER, .0040, .003)
    return m


def rippen(N, o, ax, b, t, n, abst, mat='guss'):
    for i in range(n if fein() else 0): N.kasten(mat, o + np.asarray(ax[1]) * i * abst, (b, .0035, t), .001, ax)


def deckel(N, o, s, r, dick, n=7, innen_=.62, ring='akzent'):
    N.dreh('deckel', o, QUER * s, [(0, r), (dick * .70, r), (dick * .92, r * .93), (dick, r * .80), (dick, r * innen_), (dick * .86, r * (innen_ - .03)), (dick * .86, 0)], 48, 25)
    if ring: N.dreh(ring, o, QUER * s, [(dick * .86, r * .50), (dick * .97, r * .48), (dick * 1.02, r * .40), (dick * 1.02, 0)], 36)
    for i in range(n): w = 2 * math.pi * (i + .3) / n; schraube(N, o + v(s * dick * .72, math.sin(w) * r * .985, math.cos(w) * r * .985), QUER * s, .0036, .0045)


def ritzel(N):
    N.platte('stahl', v(-.052, .487, -.112), SEITE, [kreis(.031, 26)], .008, .001); N.platte('dunkel', v(-.084, .492, -.100), SEITE, [rund([(-.055, -.030), (.045, -.050), (.055, .030), (.0, .052), (-.050, .034)], .016, 3), rund([(-.030, -.010), (.010, -.018), (.018, .014), (-.024, .018)], .006)], .012, .003, 2)


def motor_viertakt(gross):
    N = Netz('motor'); gehaeuse(N); ax = (QUER, norm(v(0, 1, .10)), norm(v(0, -.10, 1))); k = v(0, .612, .066); A = [norm(q) for q in ax]
    P = lambda x, y, z: k + A[0] * x + A[1] * y + A[2] * z
    N.kasten('guss', P(0, .028, 0), (.128, .076, .134), .014, ax, 3); rippen(N, P(0, .006, 0), ax, .134, .140, 5, .0125); N.kasten('alu', P(0, .088, .002), (.142, .052, .154), .010, ax, 3)  # Zylinder, Kopf
    N.kasten('guss', P(.0, .064, .0), (.146, .004, .158), .001, ax)
    N.platte('deckel', P(0, .134, .002), (A[0], A[2], A[1]), [rund([(-.069, -.072), (.069, -.072), (.069, .044), (.044, .074), (-.044, .074), (-.069, .044)], .016, 3)], .050, .009, 2); N.platte('akzent', P(0, .112, .002), (A[0], A[2], A[1]), [rund([(-.071, -.074), (.071, -.074), (.071, .046), (.046, .076), (-.046, .076), (-.071, .046)], .016, 3)], .0035, .0006)
    for x, z in ((-.052, -.054), (.052, -.054), (-.050, .034), (.050, .034)): schraube(N, P(x, .156, z), A[1], .0045, .004)
    N.kasten('deckel', P(-.072, .060, 0), (.022, .156, .066), .008, ax, 2); N.dreh('stahl', P(-.083, .085, 0), -QUER, [(0, .010), (.006, .010), (.007, .006), (.007, 0)], 6, 20)
    N.dreh('dunkel', P(0, .156, -.01), A[1], [(0, .013), (.016, .013), (.020, .010), (.022, 0)], 18); N.zug('leitung', [P(0, .172, -.01), P(.0, .186, -.03), P(.03, .180, -.09), P(.04, .15, -.13)], .0036, 8, 6)
    # Drosselklappe hinten
    N.dreh('gummi', P(0, .090, -.070), -A[2], [(0, .026), (.022, .025), (.024, .028), (.034, .028)], 24); N.dreh('schwarz', P(0, .090, -.104), -A[2], [(0, .026), (.040, .026), (.042, .030), (.070, .032)], 24); N.kasten('schwarz', P(.034, .092, -.122), (.020, .030, .034), .004, ax)
    deckel(N, v(.079, .492, -.085), 1, .074 if gross else .068, .034, 8); deckel(N, v(.079, .475, .055), 1, .040, .030, 5); deckel(N, v(-.079, .478, .040), -1, .060, .034, 7, .55, None); N.dreh('dunkel', v(-.111, .478, .040), -QUER, [(0, .022), (.003, .020), (.003, 0)], 20)
    N.zug('leitung', [v(.095, .475, .092), v(.098, .52, .135), v(.09, .60, .18)], .0100, 12, 5); ritzel(N); return N


def motor_zweitakt(gross):
    N = Netz('motor'); g = 1.0 if gross else .92; gehaeuse(N, g); ax = (QUER, norm(v(0, 1, -.06)), norm(v(0, .06, 1))); k = v(0, .606 if gross else .600, .045); A = [norm(q) for q in ax]; P = lambda x, y, z: k + A[0] * x + A[1] * y + A[2] * z; b = .134 if gross else .114
    form = rund([(-b / 2, -b * .52), (b / 2, -b * .52), (b / 2, b * .52), (-b / 2, b * .52)], b * .22, 5)
    N.platte('alu', P(0, .050, 0), (A[0], A[2], A[1]), [form], .090, .004, 2)
    for y in (.010, .030, .050, .070, .090): N.platte('alu', P(0, y, 0), (A[0], A[2], A[1]), [form * 1.09], .0042, .0008)
    N.platte('deckel', P(0, .112, 0), (A[0], A[2], A[1]), [form * 1.02], .030, .006, 3); N.dreh('deckel', P(0, .124, 0), A[1], [(0, b * .40), (.008, b * .34), (.014, b * .16), (.014, 0)], 32)
    for i in range(6): w = i * math.pi / 3 + .5; schraube(N, P(math.cos(w) * b * .43, .127, math.sin(w) * b * .43), A[1], .0045, .006, innen=False)
    N.dreh('stahl', P(0, .136, 0), A[1], [(0, .010), (.006, .010)], 6, 20); N.dreh('gummi', P(0, .140, 0), A[1], [(0, .008), (.010, .0095), (.030, .0095), (.034, .008), (.034, 0)], 16); N.zug('leitung', [P(0, .172, 0), P(-.01, .188, -.03), P(-.03, .180, -.09), P(-.035, .12, -.13)], .0038, 8, 6)
    N.platte('deckel', P(-b * .56, .045, .012), (A[2], A[1], -QUER), [rund([(-.034, -.030), (.034, -.030), (.030, .032), (-.030, .032)], .010, 3)], .018, .004, 2)  # Auslasssteuerung
    for y, z in ((-.022, -.026), (-.022, .026), (.024, .0)): schraube(N, P(-b * .56 - .009, .045 + y, .012 + z), -QUER, .0036, .004)
    N.dreh('alu', P(0, .040, b * .5), A[2], [(0, .032), (.014, .030), (.016, .026)], 28)
    # Vergaser mit Schwimmerkammer
    N.kasten('gummi', P(0, .030, -b * .5 - .012), (.062, .052, .030), .010, ax); N.dreh('alu', P(0, .034, -b * .5 - .022), norm(v(0, .1, -1)), [(0, .024), (.016, .024), (.018, .028), (.052, .028), (.054, .024), (.074, .027)], 24); N.dreh('alu', P(0, .034, -b * .5 - .052), A[1], [(-.062, 0), (-.062, .012), (-.054, .020), (-.022, .022), (.050, .019), (.052, .022), (.060, .022), (.062, .012), (.066, 0)], 20)
    deckel(N, v(.079, .492, -.085), 1, (.074 if gross else .066), .030, 8); deckel(N, v(.079, .470, .045), 1, .036, .026, 4); deckel(N, v(-.079, .478, .035), -1, .062 if gross else .054, .030, 6, .55, None); ritzel(N)
    # Kickstarter
    N.dreh('stahl', v(.106, .520, -.135), QUER, [(0, .012), (.024, .012), (.026, 0)], 16); N.zug('alu', [v(.124, .520, -.135), v(.132, .60, -.165), v(.138, .690, -.185)], [(.009, .006), (.008, .005), (.007, .005)], 10, 4); N.zug('stahl', [v(.136, .690, -.185), v(.168, .700, -.188)], .0070, 12, 1); return N


def motor_strom():
    """Akkukasten als tragendes Bauteil mit Kühlrippen, darunter der Motor, orange Starkstromkabel"""
    N = Netz('motor'); um = rund([(.215, -.085), (.232, .150), (.165, .235), (-.020, .215), (-.085, .110), (-.090, -.040), (.030, -.120)], .026, 5); o = v(0, .640, .030); N.platte('akku', o, SEITE, [um], .168, .010, 3); N.platte('alu', o, SEITE, [um * 1.015], .010, .001)
    for s in (1, -1):
        if fein():
            for i in range(9): y = -.070 + i * .030; l0, l1 = -.060 - .010 * abs(i - 4) * 0 + max(0, (y - .11)) * .55, .200 - max(0, y - .13) * .5; N.kasten('alu', o + v(s * .089, y, (l0 + l1) / 2), (.016, .0050, l1 - l0), .0018)
            for p in [q for q in um[::max(1, len(um) // 11)] if q[0] > 0]: schraube(N, o + v(s * .083, p[1] * .93, p[0] * .93), QUER * s, .0045, .004)
        N.kasten('leucht', o + v(s * .0905, -.092, .085), (.008, .008, .150), .003)
        deckel(N, v(s * .070, .462, -.075), s, .078, .036, 9, .66)
        N.dreh('leucht', v(s * .106, .462, -.075), QUER * s, [(0, .055), (.0012, .055), (.0012, .051), (0, .051)], 40)
    m = v(0, .462, -.075); N.dreh('alu', m - QUER * .075, QUER, [(0, .074), (.150, .074)], 48)
    for i in range(9 if fein() else 0): N.dreh('alu', m + QUER * (-.066 + i * .0155), QUER, [(0, .074), (0, .083), (.006, .083), (.006, .074)], 48)
    for i in range(3): N.zug('kabel', [v(.074, .560 - i * .012, .165 - i * .022), v(.110, .528 - i * .006, .150 - i * .024), v(.116, .490, .080 - i * .022), v(.106, .478, .010 - i * .014), v(.084, .474, -.018 - i * .010)], .0070, 12, 6)
    ritzel(N); return N


# ---------- Auspuff ----------
TOPF = rund([(-1, -.72), (-.45, -1.12), (.45, -1.12), (1, -.72), (1, .72), (.45, 1.12), (-.45, 1.12), (-1, .72)], .30, 3)


def kruemmer(bike):
    N = Netz('kruemmer')
    def P(s, x, y, z): return v(s * x, y, z)
    if bike in VIER:
        for s in (1, -1) if bike == 'donner' else (1,):
            p = [P(s, .012 if bike == 'luchs' else .030, .690, .125), P(s, .024, .688, .185), P(s, .052, .640, .235), P(s, .092, .575, .215), P(s, .118, .548, .130), P(s, .122, .560, .020), P(s, .116, .598, -.110), P(s, .100, .645, -.230), P(s, .096, .682, -.345)]
            N.zug('anlauf', p, [.0205, .0205, .021, .0215, .0220, .0220, .0220, .0215, .0205], 18, 5); N.dreh('stahl', p[0] + v(0, .002, 0), norm(p[1] - p[0]), [(0, .030), (.008, .030), (.010, .023)], 24)
            if bike == 'luchs': N.dreh('titan', p[4] + v(0, .004, .022), norm(p[5] - p[4]), [(0, .022), (.018, .036), (.075, .036), (.093, .022)], 32)
            N.dreh('stahl', p[-1] - norm(p[-1] - p[-2]) * .02, norm(p[-1] - p[-2]), [(0, .021), (0, .0245), (.012, .0245), (.012, .021)], 24)
            if fein(): N.platte('carbon', P(s, .1475, .556, .085), ((0, .03, 1), (0, 1, -.03), QUER * s), [rund([(-.095, -.020), (.080, -.030), (.095, .006), (.060, .026), (-.085, .030)], .012, 3)], .0022, .0008); [schraube(N, P(s, .148, .556, .085 + q), QUER * s, .0036, .002) for q in (-.075, .070)]
    else:
        g = 1.0 if bike == 'furie' else .82; y = 0 if bike == 'furie' else .012
        k = [(v(0, .632, .100), .023), (v(.006, .620, .190), .025), (v(.022, .560, .285), .033), (v(.060, .480, .300), .050), (v(.098, .442, .215), .062), (v(.116, .462, .100), .063), (v(.120, .525, -.010), .047), (v(.112, .592, -.120), .027), (v(.100, .650, -.235), .0165), (v(.096, .684, -.350), .0145)]
        N.zug('birne', [p + v(0, y, 0) for p, _ in k], [r * g for _, r in k], 22, 6); c = kurve([np.r_[p + v(0, y, 0), r * g] for p, r in k], 6)
        if fein():  # Schweißnähte zwischen den Blechringen
            for i in range(9, 45, 6): d = norm(c[i + 1][:3] - c[i - 1][:3]); q, r = c[i][:3], c[i][3]; N.dreh('naht', q, d, [(-.0022, r - .0002), (-.0008, r + .0012), (.0008, r + .0012), (.0022, r - .0002)], 22)
            for q in (2, 8): N.zug('stahl', [k[q][0] + v(0, y + .01, 0), k[q][0] + v(-.05, y + .05, -.03)], .003, 6, 1)
    return N


def topf(bike, art):
    """Endtopf. serie = Alu, titan = kürzer mit Carbonkappe (Stoff wird getauscht), leise = lang und dick mit kleinem Rohr"""
    N = Netz('topf'); zwei = bike == 'donner'; zt = bike in ZWEI
    for s in (1, -1) if zwei else (1,):
        a, b = v(s * .096, .682, -.350), v(s * (.098 if art == 'leise' else .106), .850 if not zt else .838, (-.800 if zwei else -.850) + (.06 if zt else 0)); r = (.036 if zt else .040 if zwei else .046) * (1.10 if art == 'leise' else .96 if art == 'titan' else 1); d = norm(b - a); b = b + d * (.05 if art == 'leise' else -.04 if art == 'titan' else 0); l = np.linalg.norm(b - a); f = TOPF if not zt else None; hoch = np.cross(d, QUER)
        if zt: N.dreh('schwarz', a, d, [(0, .017), (.012, .020), (.050, r), (.062, r + .001), (.066, r)], 32); N.dreh('topf', a, d, [(.064, r), (l - .045, r)], 36); N.dreh('kappe', a, d, [(l - .048, r + .001), (l - .020, r + .001), (l - .004, r * .80), (l, r * .55), (l, r * .40)], 36)
        else:
            N.zug('schwarz', [a, a + d * .015, a + d * .055, a + d * .072], [(.020, .017), (.023, .020), (r * 1.01, r * 1.01), (r * 1.02, r * 1.02)], 12, 1, form=f); N.zug('topf', [a + d * .068, b - d * .060], [(r, r)] * 2, 12, 1, form=f); N.zug('kappe', [b - d * .064, b - d * .030, b - d * .006, b], [(r * 1.03, r * 1.03), (r * 1.03, r * 1.03), (r * .80, r * .80), (r * .60, r * .60)], 12, 1, form=f)
        e = r * (.26 if art == 'leise' else .44); N.dreh('stahl', b - d * .012, d, [(0, e), (.026, e), (.0265, e - .002), (.004, e - .002)], 24); N.dreh('russ', b - d * .012, d, [(.006, e - .002), (.0062, 0)], 20)
        if fein():
            for q in (.13, .86): N.zug('stahl', [a + d * (l * q - .005), a + d * (l * q + .005)], [(r * 1.035, r * 1.035)] * 2, 32, 1, form=f)
            N.kasten('schwarz', a + d * l * .42 + v(-s * .036, .036, 0), (.030, .034, .030), .005)
            if art != 'serie': o = a + d * l * .52 + v(s * r * 1.005, 0, 0) * (1 if not zt else 1.0); N.platte('schild', o, (d, hoch, QUER * s), [rund([(-.055, -.011), (.055, -.011), (.050, .011), (-.060, .011)], .003)], .0012, .0003)
    return N


# ---------- Verkleidung ----------
# Je Bike: Umriss (z, y) der Kühlerverkleidung, Faltlinien, Wölbung (z, y, x); Seitentafel; Kotflügel
KUEHLER = dict(
    wespe=dict(um=[(-.135, .925), (.10, .990), (.24, 1.030), (.385, 1.000), (.452, .905), (.405, .800), (.300, .690), (.215, .700), (.130, .800), (-.02, .878)], r=[.01, .05, .04, .03, .03, .04, .02, .03, .06, .08], falten=[[(-.06, .915), (.15, .955), (.30, .935), (.428, .885)], [(.10, .845), (.25, .820), (.36, .780)]]),
    luchs=dict(um=[(-.160, .905), (.02, .975), (.20, 1.035), (.350, 1.010), (.442, .930), (.430, .800), (.330, .672), (.235, .640), (.160, .740), (.02, .840), (-.13, .870)], r=[.02, .08, .06, .05, .05, .07, .04, .03, .08, .08, .02], falten=[[(-.10, .895), (.10, .925), (.27, .900), (.40, .800)]]),
    donner=dict(um=[(-.150, .930), (.06, .982), (.215, 1.040), (.372, 1.015), (.462, .915), (.398, .858), (.425, .770), (.310, .655), (.225, .668), (.165, .775), (.01, .858), (-.12, .890)], r=[.012, .06, .03, .03, .02, .015, .02, .02, .03, .05, .06, .012], falten=[[(-.12, .915), (.10, .948), (.25, .975), (.42, .930)], [(-.02, .885), (.17, .870), (.30, .880), (.398, .860)], [(.19, .790), (.30, .775), (.405, .800)]]),
    furie=dict(um=[(-.130, .930), (.05, .975), (.20, 1.030), (.360, 1.030), (.430, .980), (.405, .820), (.345, .640), (.230, .620), (.160, .720), (.03, .820), (-.12, .860)], r=[.03, .08, .05, .03, .03, .06, .04, .04, .06, .06, .03], falten=[[(.02, .90), (.36, .93)]]),
    volt=dict(um=[(-.180, .900), (.03, .975), (.21, 1.035), (.340, 1.030), (.448, .960), (.365, .840), (.255, .760), (.120, .800), (-.05, .845), (-.17, .865)], r=[.008, .06, .03, .02, .012, .02, .03, .04, .04, .008], falten=[[(-.15, .885), (.08, .915), (.26, .940), (.43, .955)], [(.02, .870), (.20, .850), (.33, .835)]]))
SEITEN = dict(
    wespe=dict(um=[(-.190, .880), (-.240, .930), (-.52, .938), (-.80, .965), (-.690, .850), (-.560, .712), (-.420, .668), (-.300, .720)], r=[.03, .02, .1, .015, .05, .04, .05, .05]),
    luchs=dict(um=[(-.180, .860), (-.230, .925), (-.50, .935), (-.77, .955), (-.710, .830), (-.590, .700), (-.420, .650), (-.270, .690)], r=[.03, .02, .1, .03, .06, .05, .06, .05]),
    donner=dict(um=[(-.175, .880), (-.230, .930), (-.50, .936), (-.79, .962), (-.735, .870), (-.640, .800), (-.560, .690), (-.400, .655), (-.255, .705)], r=[.02, .015, .1, .012, .03, .03, .03, .04, .04]),
    furie=dict(um=[(-.180, .845), (-.210, .930), (-.50, .945), (-.74, .960), (-.755, .860), (-.660, .700), (-.450, .640), (-.260, .690)], r=[.03, .02, .1, .03, .04, .04, .06, .05]),
    volt=dict(um=[(-.215, .875), (-.270, .925), (-.55, .935), (-.84, .985), (-.660, .860), (-.480, .760), (-.330, .775)], r=[.02, .015, .1, .008, .05, .05, .03]))
HECK = dict(wespe=(1.00, 0, 1), luchs=(1.0, -.005, 1.05), donner=(1.0, 0, 1), furie=(1.05, .025, 1.12), volt=(.98, .035, .72))
VORNE = dict(wespe=(1.0, 1), luchs=(1.0, 1.06), donner=(1.02, 1), furie=(1.05, 1.12), volt=(.97, .84))

# Bild: 1,6 m im Quadrat. name: (Mitte u, v in Metern, Mitte der Form, gedreht)
SEIT = 1.6
FELD = dict(kuehler_r=((.32, 1.38), (.150, .840)), kuehler_l=((.98, 1.38), (.150, .840)), seite_r=((.36, .985), (-.490, .815)), seite_l=((1.06, .985), (-.490, .815)), tafel=((.115, .66), (0, .013)), vorne=((1.51, .48), (0, .44)), heck=((.52, .42), (0, .32)), polster=((.83, .74), (0, 0)),
            holm_r=((.700, .47), (0, .115)), holm_l=((.830, .47), (0, .115)), hand_r=((1.06, .55), (0, .005)), hand_l=((1.30, .55), (0, .005)), rein=((.05, .05), (0, 0)))


SPIEGEL = dict(kuehler_l=-1, seite_l=-1, tafel=-1, hand_r=-1, hand_l=-1)  # so ist Schrift von außen lesbar


def atlas(name, p):
    """Ort auf dem Teil (Meter) → UV im Dekorbild. Linke Seiten sind gespiegelt, damit Schrift lesbar bleibt"""
    (u, w), (x, y) = FELD[name]; p = np.asarray(p, float); s = SPIEGEL.get(name, 1)
    return np.stack([(u + s * (p[..., 0] - x)) / SEIT, (w + p[..., 1] - y) / SEIT], -1)


def seitenteil(N, um, r, falten, flaeche, name, s, dicke=.0036, raster=.028):
    P, F = fuelle(rund(um, r, 4), falten, raster); x = flaeche(P); V = np.c_[s * x, P[:, 1], P[:, 0]]; N.blech('lack', V, F[:, ::-1] if s > 0 else F, atlas(name + ('_r' if s > 0 else '_l'), P), dicke, 'dunkel', 24)


def verkleidung(bike):
    N = Netz('verkleidung'); q = KUEHLER[bike]
    st = [(-.18, .92, .082), (-.15, .86, .088), (.0, .97, .080), (.02, .86, .112), (.10, .98, .084), (.20, 1.035, .080), (.22, .93, .128), (.20, .80, .134), (.25, .65, .128), (.33, 1.03, .098), (.38, .92, .156), (.36, .80, .160), (.33, .68, .146), (.46, .92, .168), (.44, .80, .170), (.42, 1.0, .140)]
    f0 = woelbung(st, 1e-4)
    def flaeche(p):
        x = f0(p)
        for i, l in enumerate(q['falten']):  # Faltlinie: die Fläche darüber springt zurück, Kante scharf
            l = np.array(l); y = np.interp(p[:, 0], l[:, 0], l[:, 1]); ein = np.clip((p[:, 0] - l[0, 0]) / .07, 0, 1) * np.clip((l[-1, 0] + .03 - p[:, 0]) / .05, 0, 1); d = p[:, 1] - y; x += ein * (.011 * np.exp(-np.maximum(0, -d) / .040) * (d <= 1e-6) + .011 * np.exp(-np.maximum(0, d) / .010) * (d > 1e-6))
        return x
    sq = SEITEN[bike]; g0 = woelbung([(-.17, .88, .092), (-.25, .93, .088), (-.30, .70, .118), (-.42, .65, .140), (-.45, .80, .156), (-.50, .93, .104), (-.60, .72, .150), (-.65, .82, .152), (-.70, .94, .100), (-.84, .97, .080), (-.75, .88, .118)], 1e-4)
    falte = [(-.20, .905), (-.50, .905), (-.74, .930)]; hinten = lambda p: g0(p) + .006 * (p[:, 1] < np.interp(-p[:, 0], [.2, .5, .74], [.905, .905, .930]))
    for s in (1, -1): seitenteil(N, q['um'], q['r'], q['falten'], flaeche, 'kuehler', s); seitenteil(N, sq['um'], sq['r'], [falte], hinten, 'seite', s)
    for s in (1, -1):
        for z, y in ((.34, .97), (.27, .70)) : schraube(N, v(s * (flaeche(np.array([[z, y]]))[0] + .0005), y, z), QUER * s, .0050, .002)
        for z, y in ((-.27, .885), (-.42, .69)): schraube(N, v(s * (hinten(np.array([[z, y]]))[0] + .0005), y, z), QUER * s, .0050, .002)
    # Kotflügel vorn und hinten: Spante quer zur Fahrt
    def fluegel(name, sp, rippe, unter):
        sp = kurve(sp, 4 if fein() else 1); us = np.linspace(-1, 1, 15 if fein() else 7); M, U = [], []; lang = 0
        for i, (z, y, w, dr) in enumerate(sp):
            if i: lang += np.hypot(z - sp[i - 1][0], y - sp[i - 1][1])
            pl = np.clip((.46 - np.abs(us)) / .06, 0, 1); M.append(np.c_[us * w, y - dr * np.abs(us) ** 3.5 + rippe * pl * pl * (3 - 2 * pl), np.full(len(us), z)]); U.append(atlas(name, np.c_[us * w, np.full(len(us), lang)]))
        a, b = len(M), len(us); F = []
        for i in range(a - 1):
            for j in range(b - 1): k = i * b + j; F += [[k, k + b, k + b + 1], [k, k + b + 1, k + 1]]
        V = np.array(M).reshape(-1, 3); F = np.array(F); n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])[:, 1].sum(); N.blech('lack', V, F if n > 0 else F[:, ::-1], np.array(U).reshape(-1, 2), .0034, unter, 26)
    l, h, b = HECK[bike]; fluegel('heck', [(-.40, .902, .086 * b, .012), (-.52, .912, .090 * b, .022), (-.66, .935, .086 * b, .028), (-.80, .968 + h * .5, .077 * b, .028), (-.92 * l, 1.000 + h, .062 * b, .022), (-1.00 * l, 1.022 + h, .040 * b, .010)], .004, 'dunkel')
    # Innenkotflügel und Luftfilterkasten: dunkel, füllt die Lücke unter der Bank
    N.zug('dunkel', [v(0, .700, -.330), v(0, .800, -.420), v(0, .870, -.560), v(0, .895, -.66)], [(.055, .030), (.060, .030), (.062, .022), (.055, .010)], 12, 4, form=rund([(-1, -1), (1, -1), (1, 1), (-1, 1)], .4, 3)); N.kasten('dunkel', v(0, .815, -.27), (.136, .130, .200), .03); N.kasten('dunkel', v(0, .905, -.10), (.100, .060, .24), .02)
    return N


def kotfluegel(bike):
    """Vorderer Kotflügel, dreht mit der Lenkung"""
    N = Netz('kotfluegel'); l, b = VORNE[bike]; sp = kurve([(z if z < .5 else .5 + (z - .5) * l, y, w * b, d) for z, y, w, d in ((.235, .790, .046, .012), (.305, .848, .060, .024), (.410, .886, .070, .042), (.540, .903, .077, .054), (.680, .901, .079, .056), (.810, .882, .074, .048), (.920, .852, .060, .034), (.985, .828, .036, .014))], 4 if fein() else 1)
    us = np.linspace(-1, 1, 15 if fein() else 7); M, U = [], []; lang = 0
    for i, (z, y, w, dr) in enumerate(sp):
        if i: lang += np.hypot(z - sp[i - 1][0], y - sp[i - 1][1])
        pl = np.clip((.50 - np.abs(us)) / .07, 0, 1); M.append(np.c_[us * w, y - dr * np.abs(us) ** 3.5 + .005 * pl * pl * (3 - 2 * pl), np.full(len(us), z)]); U.append(atlas('vorne', np.c_[us * w, np.full(len(us), lang)]))
    a, b_ = len(M), len(us); F = np.array([f for i in range(a - 1) for j in range(b_ - 1) for k in [i * b_ + j] for f in ([k, k + b_, k + b_ + 1], [k, k + b_ + 1, k + 1])]); V = np.array(M).reshape(-1, 3)
    if np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])[:, 1].sum() < 0: F = F[:, ::-1]
    N.blech('lack', V, F, np.array(U).reshape(-1, 2), .0034, 'dunkel', 26)
    for x, z in ((.030, .36), (-.030, .36), (.030, .43), (-.030, .43)): schraube(N, v(x, np.interp(z, sp[:, 0], sp[:, 1]) + .004, z), (0, 1, 0), .0048, .002)
    return N


def tank(bike):
    """Schwarzer Tank zwischen den Verkleidungen, Deckel mit Griffmulden, Entlüftung in den Lenkkopf"""
    N = Netz('tank'); sp = kurve([(-.02, .955, .066), (.06, .982, .074), (.14, 1.000, .080), (.22, 1.006, .082), (.30, .998, .076), (.355, .965, .058), (.375, .900, .045)], 4 if fein() else 1); us = np.linspace(-1, 1, 21 if fein() else 7)
    M = np.array([np.c_[us * w * (1 + .12 * np.abs(us) ** 6), y - .055 * np.abs(us) ** 5 - .010 * us ** 2, np.full(len(us), z) ] for z, y, w in sp]); N.flaeche('tank', M, winkel=40, um=True)
    o = v(0, 1.004, .168); d = norm(v(0, 1, -.03)); strom = bike == 'volt'
    N.dreh('schwarz', o, d, [(-.006, .046), (.003, .046), (.0045, .044), (.0045, .036)], 48)
    if strom:  # Ladeklappe mit Leuchtring
        N.dreh('leucht', o, d, [(.0045, .036), (.0056, .035), (.0056, .032), (.0045, .031)], 48); N.dreh('dunkel', o, d, [(.0045, .031), (.0070, .030), (.0078, .027), (.0078, 0)], 48); N.kasten('schwarz', o + d * .0085, (.030, .003, .008), .0012); return N
    if fein():
        w = np.linspace(0, 2 * math.pi, 97)[:-1]; r = .0335 + .0016 * np.clip(np.cos(w * 12) * 2.2, -1, 1); N.platte('tankdeckel', o + d * .0125, basis(d)[:2] + (d,), [np.c_[np.cos(w), np.sin(w)] * r[:, None]], .0165, .0018, 2, 50)
    else: N.dreh('tankdeckel', o, d, [(.004, .033), (.020, .033), (.020, 0)], 12)
    N.dreh('schwarz', o, d, [(.0205, .0235), (.0225, .0225), (.0225, .0150), (.0210, .0140), (.0210, 0)], 40); N.dreh('stahl', o, d, [(.021, .0062), (.028, .0060), (.029, .0040), (.034, .0038), (.034, 0)], 14)
    N.zug('leitung', [o + d * .031, o + v(.002, .050, .010), o + v(.004, .056, .045), o + v(.003, .036, .085), L(0, .118, .0)], .0032, 9, 7); return N


def sitz(bike):
    """Flache Bank mit Kante, Querrippen und griffigem Bezug"""
    N = Netz('sitz'); hoch = .012 if bike == 'furie' else 0; sp = kurve([(.128, 1.008, .046, .030), (.060, .994, .058, .060), (-.040, .975, .066, .080), (-.180, .966, .073, .088), (-.340, .964, .080, .080), (-.480, .968 + hoch, .084, .062), (-.590, .976 + hoch, .080, .046), (-.640, .974 + hoch, .066, .036)], 5 if fein() else 2); us = np.linspace(-1, 1, 19 if fein() else 9)
    M, U = [], []; lang = 0
    for i, (z, y, w, dr) in enumerate(sp):
        if i: lang += np.hypot(z - sp[i - 1][0], y - sp[i - 1][1])
        a = np.abs(us); kn = .66; ob = a <= kn; x = np.where(ob, a / kn * w * .86, w * (.86 + .13 * np.clip((a - kn) / .10, 0, 1) ** .7 + .10 * (a - kn) / (1 - kn))); t = np.where(ob, .008 * (a / kn) ** 3, .008 + dr * np.maximum(0, (a - kn) / (1 - kn)) ** .92); M.append(np.c_[np.sign(us) * x, y - t, np.full(len(us), z)]); s = np.r_[0, np.cumsum(np.hypot(np.diff(x * np.sign(us)), np.diff(t)))]; U.append(np.c_[s - s.mean(), np.full(len(us), lang)])
    N.flaeche('sitz', np.array(M), winkel=50, uv=np.array(U), um=False)
    if fein():
        for z in np.arange(-.50, .02, .040):  # Rippen
            y = np.interp(-z, -sp[:, 0], sp[:, 1]); w = np.interp(-z, -sp[:, 0], sp[:, 2]) * .80; xs = np.linspace(-1, 1, 9); N.zug('sitz', [v(x * w, y - .008 * abs(x * .93) ** 3 + .0002, z - .010 * abs(x) ** 1.5) for x in xs], [(.0045, .0022)] * 9, 6, 1)
        for s in (1, -1): N.zug('naht_sitz', [v(s * w * .872, y - .0075, z) for z, y, w, dr in sp[2:-1]], .0010, 5, 1, False)
    return N


def enduro_koerper():
    """Motorschutz, Seitenständer, Rücklicht"""
    N = Netz('enduro'); sp = [(.292, .50), (.276, .43), (.222, .362), (.13, .332), (-.02, .325), (-.14, .345)]; r = lambda x: .05 * max(0, abs(x) - .075) / .03; flach = lambda z: min(1, max(0, (.255 - z) / .07)); M = [[v(x, y + r(x) * flach(z), z - .8 * r(x) * (1 - flach(z))) for x in (-.112, -.095, -.075, 0, .075, .095, .112)] for z, y in kurve(sp, 4)]; V = np.array(M).reshape(-1, 3); a, b = len(M), 7
    F = np.array([f for i in range(a - 1) for j in range(b - 1) for k in [i * b + j] for f in ([k, k + 1, k + b + 1], [k, k + b + 1, k + b])]); n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])[:, 1].sum(); N.blech('alu', V, F if n < 0 else F[:, ::-1], V[:, [0, 2]], .004, 'alu', 30)
    N.zug('stahl', [v(-.110, .395, -.085), v(-.140, .37, -.20), v(-.150, .365, -.40)], .0095, 14, 3); N.kasten('stahl', v(-.152, .365, -.415), (.012, .036, .050), .004); N.kasten('ruecklicht', v(0, .985, -.985), (.070, .020, .012), .004); return N


def motorrad(stufe=1):
    """→ Liste (wo, bikes, steck, arten, Netz)"""
    FEIN[0] = stufe; o = []; dazu = lambda wo, n, bikes=(), steck='', arten=(): o.append((wo, tuple(bikes), steck, tuple(arten), n)); nah = stufe == 1
    COCKPIT[0] = nah
    for a in ('serie', 'hoch', 'flach') if nah else ('serie',): dazu('lenkung', lenker(a), (), 'Lenker', (a,) if nah else ())
    if nah: [dazu('lenkung', armaturen(b), l) for b, l in (('wespe', ('wespe',)), ('donner', ('luchs', 'donner', 'furie')), ('volt', ('volt',)))]
    N = Netz('lenkung'); N.dazu(bruecke()).dazu(holme()); dazu('lenkung', N); dazu('lenkung', tafel_vorn(), (), 'Schutz', ('serie', 'handschutz') if nah else ())
    if nah: dazu('lenkung', tafel_vorn(True), (), 'Schutz', ('enduro',)); dazu('lenkung', handschutz(), (), 'Schutz', ('handschutz', 'enduro')); COCKPIT[0] = False; dazu('koerper', enduro_koerper(), (), 'Schutz', ('enduro',))
    COCKPIT[0] = False
    dazu('gabel', tauchrohre())
    for g in (False, True) if nah else (False,): dazu('gabel', bremse_vorn(g), (), 'Bremsen', (('gross',) if g else ('serie',)) if nah else ()); N = Netz('scheibe_vorn'); scheibe(N, VORN + v(-.060, 0, 0), .1375 if g else .130, -1); dazu('vorderrad', N, (), 'Bremsen', (('gross',) if g else ('serie',)) if nah else ())
    dazu('vorderrad', rad(True)); N = rad(False); scheibe(N, HINTEN + v(.064, 0, 0), .120, 1, 18); dazu('hinterrad', N)
    for a in REIFEN if nah else ('serie',): dazu('vorderrad', reifen(a, True), (), 'Reifen', (a,) if nah else ()); dazu('hinterrad', reifen(a, False), (), 'Reifen', (a,) if nah else ())
    for a, z in (('serie', 48), ('kurz', 52), ('lang', 45)) if nah else (('serie', 48),): dazu('hinterrad', kettenblatt(z), (), 'Uebersetzung', (a,) if nah else ()); dazu('schwinge', kette(z), (), 'Uebersetzung', (a,) if nah else ())
    N = schwinge(); N.dazu(bremse_hinten()); dazu('schwinge', N)
    dazu('koerper', rahmen(False), ('luchs', 'donner', 'volt')); dazu('koerper', rahmen(True), ZWEI); alle = Netz('kuehler'); alle.dazu(kuehler()).dazu(schalthebel()); dazu('koerper', alle, ZWEI + VIER)
    dazu('koerper', motor_zweitakt(False), ('wespe',)); dazu('koerper', motor_zweitakt(True), ('furie',)); dazu('koerper', motor_viertakt(False), ('luchs',)); dazu('koerper', motor_viertakt(True), ('donner',)); dazu('koerper', motor_strom(), ('volt',))
    for b in ZWEI + VIER:
        dazu('koerper', kruemmer(b), (b,))
        for a in ('serie', 'titan', 'leise') if nah else ('serie',): dazu('koerper', topf(b, a), (b,), 'Auspuff', (a,) if nah else ())
    for b in BIKES: N = verkleidung(b); N.dazu(tank(b)).dazu(sitz(b)); dazu('koerper', N, (b,)); dazu('lenkung', kotfluegel(b), (b,))
    FEIN[0] = 1; return o
