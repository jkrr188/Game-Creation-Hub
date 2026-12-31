"""Malt je Bike ein Dekorbild (2048², Farbe und Normalen) als Vektorgrafik und die kleinen kachelbaren Normalbilder.
Alles hier ist erfunden: Namen, Zeichen und Muster gehören keiner echten Marke. Aufruf: python3 dekor.py [bike …]"""
import sys, pathlib, subprocess, os, re; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from teile import *
from PIL import Image, ImageFilter
HIER = pathlib.Path(__file__).resolve().parent; SPIEL = HIER.parents[1] / 'GameCreationHub/Assets/Spiele/motocross'; ZIEL = SPIEL / 'Texturen'; TMP = pathlib.Path(os.environ.get('BIKE_ARBEIT', '/tmp/motocross-bike')); TMP.mkdir(exist_ok=True, parents=True); PX = 2048
NAMEN = dict(wespe=('WESPE', '125'), luchs=('LUCHS', '250F'), donner=('DONNER', '450'), furie=('FURIE', '500'), volt=('VOLT', 'E'))
NUMMER = dict(wespe='125', luchs='250', donner='450', furie='500', volt='E')
WORTE = ['TALWERK', 'KIESGRUBE 9', 'RILLE', 'STAUBKORN', 'SPORN', 'HUB RACING']


def hexrgb(h): return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], float)
def misch(a, b, t): return '#%02x%02x%02x' % tuple(int(round(x)) for x in hexrgb(a) * (1 - t) + hexrgb(b) * t)
def hell(h): return hexrgb(h) @ [.3, .59, .11] > 120


class Feld:
    """Zeichnet in den Metern des Teils (x, y wie in teile.atlas) mit Ausschnitt auf den Umriss"""
    nr = 0
    def __init__(s, name, umriss, hoehe=False): Feld.nr += 1; s.id = f'c{Feld.nr}'; s.name = name; s.um = np.asarray(umriss, float); s.o = []; s.hoehe = hoehe; s.sp = SPIEGEL.get(name, 1)
    def pfad(s, p, zu=True): return 'M' + 'L'.join(f'{x:.5f},{y:.5f}' for x, y in p) + ('Z' if zu else '')
    def flaeche(s, p, farbe, a=1, h=None): s.o.append(f'<path d="{s.pfad(p)}" fill="{farbe if not s.hoehe else h or "none"}" opacity="{a}"/>')
    def linie(s, p, farbe, b, a=1, h=None, zu=False, art='round'): s.o.append(f'<path d="{s.pfad(p, zu)}" fill="none" stroke="{farbe if not s.hoehe else h or "none"}" stroke-width="{b}" stroke-linejoin="{art}" stroke-linecap="butt" opacity="{a}"/>')
    def text(s, x, y, g, t, farbe, dreh=0, rand=None, rb=0, schraeg=1, gewicht=800, eng=-.02, anker='middle', h=None, a=1):
        if s.hoehe and not h: return
        r = f'stroke="{rand}" stroke-width="{rb}" paint-order="stroke" stroke-linejoin="round"' if rand and not s.hoehe else ''
        s.o.append(f'<text transform="translate({x},{y}) scale({s.sp},-1) rotate({-dreh * s.sp})" font-family="Inter Display, Inter" font-weight="{gewicht}" font-style="{"italic" if schraeg else "normal"}" font-size="{g}" letter-spacing="{eng * g}" text-anchor="{anker}" fill="{farbe if not s.hoehe else h}" opacity="{a}" {r}>{t}</text>')
    def raster(s, von, bis, y0, y1, farbe, n=26, r=.0042):
        """Punktraster, das ausläuft"""
        if s.hoehe: return
        d = abs(bis - von) / n
        for i in range(n):
            x = von + (bis - von) * i / n; q = r * (1 - i / n) ** .8
            for j, y in enumerate(np.arange(y0 + (i % 2) * d / 2, y1, d)): s.o.append(f'<circle cx="{x:.4f}" cy="{y:.4f}" r="{q:.5f}" fill="{farbe}"/>')
    def fertig(s, lack, rand=.006):
        (u, w), (x, y) = FELD[s.name]; k = PX / SEIT; m = f'matrix({s.sp * k},0,0,{-k},{(u - s.sp * x) * k},{PX - (w - y) * k})'; g = f'<path d="{s.pfad(s.um)}"'
        r = '' if s.hoehe else f'{g} fill="none" stroke="{lack}" stroke-width="{2 * rand}" stroke-linejoin="round"/>'
        p_ = np.vstack([s.um, s.um[:1]]); z = getattr(s, 'grenze', None); weg = [p_] if z is None else [q[1:] for q in np.split(p_, np.flatnonzero(np.abs(p_[:, 0] - z) < .022))]; h = '<path d="' + ''.join(s.pfad(q, False) for q in weg if len(q) > 1) + '"'  # keine helle Kante, wo ein Feld mitten im Teil endet
        k_ = '' if s.hoehe else f'{h} fill="none" stroke="{misch(lack, "#ffffff", .22)}" stroke-width=".0024" stroke-linejoin="round" opacity=".55"/>'  # abgegriffene helle Kante
        return f'<clipPath id="{s.id}">{g}/></clipPath><g transform="{m}">{"" if s.hoehe else g + f""" fill="{lack}" stroke="{lack}" stroke-width=".03"/>"""}<g clip-path="url(#{s.id})">{"".join(s.o)}{r}{k_}</g></g>'


def schraeg(x0, x1, y0=.60, y1=1.06, neig=.45): return [(x0 + (y0 - .84) * neig, y0), (x1 + (y0 - .84) * neig, y0), (x1 + (y1 - .84) * neig, y1), (x0 + (y1 - .84) * neig, y1)]


def kuehler(f, bike, F, name, zahl):
    mx, my, h, w = passe(f.um, len(name) * .72, (-6, 0, 6, 12), (-.30, dict(volt=.12, wespe=.14, luchs=.14, donner=.185).get(bike, .24)), .010, .085, f.loch); g = h / .80; w = math.radians(w); mx, my, w = mx + math.sin(w) * g * .36, my - math.cos(w) * g * .36, math.degrees(w)
    lack, akz = F['farbe'], F['akzent']; dunkel = misch(lack, '#05070a', .80); w_ = '#f4f3ef'; tief = misch(lack, '#05070a', .38)
    if bike == 'donner':
        f.flaeche([(.50, 1.1), (.24, 1.1), (.12, .93), (.21, .90), (.08, .70), (.10, .6), (.5, .6)], tief)
        f.raster(.13, -.10, .84, .95, tief, 20, .0050)
        f.flaeche([(.455, .955), (.255, 1.06), (.235, 1.06), (.325, .955), (.235, .935), (.335, .80), (.205, .64), (.245, .64), (.395, .80), (.300, .905), (.470, .930)], akz)
        f.flaeche([(.222, 1.06), (.206, 1.06), (.288, .962), (.196, .942), (.296, .80), (.172, .64), (.188, .64), (.318, .80), (.224, .932), (.314, .952)], w_)
        f.text(mx, my, g, name, w_, w)
    elif bike == 'wespe':
        for i in range(3): x = .44 - i * .070; f.flaeche(schraeg(x - .036 + i * .003, x, neig=.62), '#121316')
        f.text(mx, my, g, name, '#121316', w)
    elif bike == 'luchs':
        tuerk = misch(lack, '#ffffff', .30); f.flaeche([(.5, 1.1), (.30, 1.1), (.22, .95), (.33, .86), (.20, .74), (.24, .6), (.5, .6)], '#14181b')
        for i, (a, b) in enumerate(((0, .022), (.036, .014), (.060, .008))): f.linie(np.array([(.30, 1.08), (.215, .955), (.318, .862), (.185, .742), (.23, .60)]) - [a + .012, 0], w_ if i < 2 else tuerk, b, art='miter')
        for i in range(3): f.linie([(.345 + i * .030, .98 - i * .02), (.375 + i * .022, .885), (.345 + i * .026, .80)], lack, .009, .9)  # Krallen
        f.text(mx, my, g, name, w_, w, lack, g * .16)
    elif bike == 'furie':
        gelb = '#ffe14a'; f.flaeche([(.5, 1.1), (.29, 1.1), (.24, .97), (.31, .93), (.20, .82), (.27, .78), (.17, .6), (.5, .6)], akz); f.linie([(.275, 1.1), (.225, .965), (.292, .928), (.185, .82), (.252, .782), (.155, .6)], gelb, .020, art='miter'); f.linie([(.250, 1.1), (.202, .958), (.262, .925), (.160, .82), (.225, .785), (.135, .6)], '#2b1a6b', .012, art='miter')
        for i in range(11):
            for j in range(9): x, y = .335 + i * .019, .70 + j * .019; f.flaeche([(x, y), (x + .0095, y), (x + .0095, y + .0095), (x, y + .0095)], '#2b1a6b', max(0, .9 - abs(j - 4) * .16)) if (i + j) % 2 else None
        f.text(mx, my, g, name, w_, w, '#2b1a6b', g * .16)
    else:
        for i in range(5): x = .34 - i * .032; f.linie([(x + .12, 1.06), (x, .93), (x + .05, .86), (x - .05, .74)], akz, .0055 - i * .0008, 1 - i * .16, art='miter')
        f.flaeche([(.50, 1.06), (.43, 1.06), (.335, .945), (.385, .875), (.30, .74), (.5, .7)], '#101316'); f.text(mx, my, g, name, akz, w)


def passe(um, aspekt, dreh=(0,), x=(-9, 9), rand=.012, groesst=.13, loch=None):
    """Größtes Rechteck (Breite = aspekt · Höhe), das in den Umriss passt → x, y, Höhe, Winkel"""
    from shapely.geometry import Polygon, box; from shapely import affinity; from shapely.prepared import prep
    p = Polygon(um).buffer(0); p = (p.difference(loch) if loch is not None else p).intersection(box(x[0], -9, x[1], 9)).buffer(-rand); p = max(p.geoms, key=lambda a: a.area) if hasattr(p, 'geoms') else p; q = prep(p); a, b, c, d = p.bounds; o = (0, 0, 0, 0)
    for h in np.arange(.02, groesst, .004):
        for w in dreh:
            for mx in np.arange(a, c, .010):
                for my in np.arange(b, d, .008):
                    if h > o[2] and q.contains(affinity.translate(affinity.rotate(box(-h * aspekt / 2, -h / 2, h * aspekt / 2, h / 2), w, origin=(0, 0)), mx, my)): o = (mx, my, h, w)
    return o


def seite(f, bike, F, zahl):
    from shapely.geometry import Polygon
    lack, akz, schild, zif = F['farbe'], F['akzent'], F['schild'], F['ziffer']; x1 = f.um[:, 0].max(); k = min(x1 - .06, -.27); neig = .06
    f.flaeche([(k + neig, 1.2), (-1.1, 1.2), (-1.1, .4), (k - neig, .4)], schild); f.linie([(k + neig + .010, 1.2), (k - neig + .010, .4)], akz, .012); f.linie([(k + neig - .010, 1.2), (k - neig - .010, .4)], misch(akz, schild, .5), .004)
    a = .60 * len(zahl) + .12; mx, my, h, w = passe(f.um, a / .80, (0, 8, 14), (-1, k - .015), .014, .15, f.loch); g = h / .80; w = math.radians(w)
    f.text(mx + math.sin(w) * g * .36, my - math.cos(w) * g * .36, g, zahl, zif, math.degrees(w), '#ffffff' if not hell(zif) else '#0c0d0f', g * .055, eng=-.05)


def tafel(f, F, zahl):
    f.flaeche([(-.12, -.12), (.12, -.12), (.12, .14), (-.12, .14)], F['schild']); f.flaeche([(-.12, .092), (.12, .092), (.12, .14), (-.12, .14)], F['farbe']); f.linie([(-.12, .088), (.12, .088)], F['akzent'], .006)
    f.text(0, .101, .0155, 'HUB RACING', '#f4f3ef' if not hell(F['farbe']) else '#121316', 0, gewicht=800, eng=.02); g = .078 if len(zahl) > 2 else .118; f.text(-.002, -.024, g, zahl, F['ziffer'], 0, '#ffffff' if not hell(F['ziffer']) else '#0c0d0f', .006, eng=-.05); f.text(0, -.078, .0135, WORTE[4], F['ziffer'], 0, gewicht=700, eng=.08)


UM_TAFEL = [(-.100, -.105), (.100, -.105), (.104, .13), (-.104, .13)]


def bild(bike, F, zahl, hoehe=False, name=None, kurz=None):
    lack, akz = F['farbe'], F['akzent']; o = []; w = '#f4f3ef'; n = name or NAMEN[bike][0]
    for s in 'rl':
        f = Feld('kuehler_' + s, umriss(bike, 'kuehler', 1 if s == 'r' else -1), hoehe); f.loch = LOCH[bike, 'kuehler', 1 if s == 'r' else -1]; f.grenze = GRENZE[BAU[bike][1]]; kuehler(f, bike, F, n, kurz or NAMEN[bike][1]); o.append(f.fertig(lack, .007)); f = Feld('seite_' + s, umriss(bike, 'seite', 1 if s == 'r' else -1), hoehe); f.loch = LOCH[bike, 'seite', 1 if s == 'r' else -1]; f.grenze = GRENZE[BAU[bike][1]]; seite(f, bike, F, zahl); o.append(f.fertig(lack, .008))
        f = Feld('holm_' + s, [(-.06, -.02), (.06, -.02), (.06, .25), (-.06, .25)], hoehe); f.flaeche([(-.06, .10), (.06, .16), (.06, .20), (-.06, .14)], akz); f.flaeche([(-.06, .08), (.06, .14), (.06, .150), (-.06, .090)], w if bike != 'wespe' else '#121316'); o.append(f.fertig(lack, .003))
        f = Feld('hand_' + s, [(-.12, -.07), (.10, -.07), (.10, .08), (-.12, .08)], hoehe); f.flaeche([(-.12, -.040), (.10, -.010), (.10, .004), (-.12, -.026)], akz); f.text(-.005, .012, .022, n, w if not hell(lack) else '#121316', 0); o.append(f.fertig(lack, .003))
    f = Feld('tafel', UM_TAFEL, hoehe); tafel(f, F, zahl); o.append(f.fertig(F['schild'], .002))
    f = Feld('vorne', [(-.110, -.02), (.110, -.02), (.110, .78), (-.110, .78)], hoehe)
    for s in (1, -1): f.flaeche([(s * .016, .40), (s * .052, .30), (s * .052, .37), (s * .016, .47)], akz); f.flaeche([(s * .016, .485), (s * .052, .385), (s * .052, .400), (s * .016, .500)], w if bike != 'wespe' else '#121316')
    f.text(0, .22, .030, n, w if not hell(lack) else '#121316', 90, gewicht=800); o.append(f.fertig(lack, .003))
    f = Feld('heck', [(-.11, -.02), (.11, -.02), (.11, .68), (-.11, .68)], hoehe); f.flaeche([(-.11, .34), (0, .42), (.11, .34), (.11, .39), (0, .47), (-.11, .39)], akz); f.flaeche([(-.11, .41), (0, .49), (.11, .41), (.11, .425), (0, .505), (-.11, .425)], w if bike != 'wespe' else '#121316'); o.append(f.fertig(lack, .003))
    f = Feld('polster', [(-.115, -.06), (.115, -.06), (.115, .06), (-.115, .06)], hoehe); schwarz = '#15171a'
    f.flaeche([(-.12, -.06), (.12, -.06), (.12, .06), (-.12, .06)], schwarz); f.flaeche([(-.12, -.06), (-.072, -.06), (-.052, .06), (-.12, .06)], lack); f.flaeche([(.12, -.06), (.052, -.06), (.072, .06), (.12, .06)], lack); f.flaeche([(-.068, -.06), (-.060, -.06), (-.040, .06), (-.048, .06)], akz); f.flaeche([(.044, -.06), (.036, -.06), (.056, .06), (.064, .06)][::-1], akz)
    f.text(0, .001, .0230 if len(n) < 6 else .0205 if len(n) < 7 else .0155, n, w, 0); f.text(0, -.0165, .0105, f'{kurz or NAMEN[bike][1]} · HUB', akz if hell(akz) else lack, 0, gewicht=700, eng=.03); o.append(f.fertig(schwarz, .0))
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{PX}" height="{PX}"><rect width="100%" height="100%" fill="{"#808080" if hoehe else lack}"/>{"".join(o)}</svg>'


def rausch(n, w, saat):
    """kachelbares Rauschen: Zufall, im Frequenzraum auf Breite w (Pixel) geglättet"""
    r = np.random.default_rng(saat).standard_normal((n, n)); f = np.fft.fftfreq(n); k = np.exp(-(f[:, None] ** 2 + f[None] ** 2) * (2 * math.pi * w) ** 2 / 2); a = np.fft.ifft2(np.fft.fft2(r) * k).real; return a / a.std()


def normalbild(h, st):
    dx, dy = (np.roll(h, 1, 1) - np.roll(h, -1, 1)) * st, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * st; l = np.sqrt(dx ** 2 + dy ** 2 + 1); return Image.fromarray((np.stack([dx / l, dy / l, 1 / l], -1) * 127.5 + 128).clip(0, 255).astype(np.uint8))


def kacheln():
    n = 256; y, x = np.mgrid[0:n, 0:n] / n
    normalbild(rausch(n, 1.2, 1) * .5 + rausch(n, 3.5, 2) * .8, .42).save(ZIEL / 'bike_guss_normal.png')
    z = np.random.default_rng(3).standard_normal((n, 1)); z = (z + np.roll(z, 1, 0) * .7 + np.roll(z, 2, 0) * .4); normalbild(np.repeat(z, n, 1) * .5 + rausch(n, 1, 4) * .15, .30).save(ZIEL / 'bike_gebuerstet_normal.png')
    # Schliff mit Kratzern und kleinen Dellen für Rahmen und Schwinge
    from PIL import ImageDraw
    m = 512; q = np.random.default_rng(11); b = Image.new('L', (m, m), 128); d = ImageDraw.Draw(b)
    for _ in range(150):
        px, py, w, l = q.random() * m, q.random() * m, q.normal(.1, .5), q.random() ** 2 * 120 + 8; e = (px + math.cos(w) * l, py + math.sin(w) * l)
        for ox in (-m, 0, m):
            for oy in (-m, 0, m): d.line([(px + ox, py + oy), (e[0] + ox, e[1] + oy)], fill=int(q.integers(40, 110)), width=1)
    z = q.standard_normal((m, 1)); z = z + np.roll(z, 1, 0) * .7; normalbild(np.repeat(z, m, 1) * .22 + rausch(m, 14, 12) * .8 + np.asarray(b.filter(ImageFilter.GaussianBlur(.6))).astype(float) / 40, .30).save(ZIEL / 'bike_schliff_normal.png')
    # Griff: Waffelmuster, 25 Kacheln je Meter = 40 mm Kachel, 10 Rauten
    a, b = (x * 10 + y * 5) % 1, (x * 10 - y * 5) % 1; r = np.minimum(np.minimum(a, 1 - a), np.minimum(b, 1 - b)); normalbild(np.clip(r * 7, 0, 1) * 4, .55).save(ZIEL / 'bike_griff_normal.png')
    # Sitz: kleine Noppen in versetzten Reihen
    u, w = (x * 14) % 1 - .5, (y * 14 + (np.floor(x * 14) % 2) * .5) % 1 - .5; normalbild(np.clip(1 - np.hypot(u, w) * 2.6, 0, 1) ** .6 * 3 + rausch(n, 1.2, 6) * .12, .5).save(ZIEL / 'bike_sitz_normal.png')
    a, b = (x + y) % 1, (x - y) % 1; r = np.minimum(np.minimum(a * 1, 1 - a), np.minimum(b, 1 - b)); normalbild(np.clip(r * 5, 0, 1) * 12, .5).save(ZIEL / 'bike_raendel_normal.png')
    k = 8; i, j = np.floor(x * k), np.floor(y * k); q = (i + j) % 4 < 2; fx, fy = x * k % 1 - .5, y * k % 1 - .5; normalbild(np.where(q, 1 - fx ** 2 * 3, 1 - fy ** 2 * 3) * 4 + np.where(q, np.sin(y * k * 40), np.sin(x * k * 40)) * .15, .5).save(ZIEL / 'bike_carbon_normal.png')
    # Anlassfarben des Krümmers, 1 m lang von unten nach oben
    st = [(0, (74, 66, 92)), (.06, (64, 74, 128)), (.13, (98, 74, 118)), (.22, (150, 104, 82)), (.34, (182, 148, 96)), (.52, (186, 172, 142)), (.75, (176, 172, 164)), (1, (172, 170, 166))]; t = np.linspace(0, 1, 512); s = np.stack([np.interp(t, [q[0] for q in st], [q[1][c] for q in st]) for c in range(3)], -1)[::-1]; g = np.random.default_rng(5).normal(0, 1.6, (512, 64, 1)); Image.fromarray((np.repeat(s[:, None], 64, 1) + g).clip(0, 255).astype(np.uint8)).save(ZIEL / 'bike_anlauf.png')


def reifen():
    """Flanke von Wulst zu Wulst (hoch) und ein Drittel Umfang (quer): Schrift, Ringe, Rippen. Rechts am Rad läuft u nach rechts und außen liegt unten, links umgekehrt"""
    from PIL import ImageDraw, ImageFont
    B, H = 2048, 768; b = Image.new('L', (B, H), 0); d = ImageDraw.Draw(b); O = '/usr/share/fonts/opentype/inter/'; gross, klein = ImageFont.truetype(O + 'InterDisplay-BlackItalic.otf', 74), ImageFont.truetype(O + 'Inter-Bold.otf', 24)
    d.text((60, 92), 'STAUBKORN', 235, gross); d.text((700, 92), 'MX-R', 235, gross); d.text((1010, 96), '80/100-21  51M', 200, klein); d.text((1010, 130), 'TUBE TYPE  NHS', 150, klein); d.polygon([(1290, 100), (1330, 100), (1310, 160), (1270, 160)], fill=200); d.polygon([(1350, 100), (1390, 100), (1370, 160), (1330, 160)], fill=200)
    d.text((1470, 96), 'SPORN COMPOUND 3', 200, klein); d.text((1470, 130), 'MAX LOAD 195 KG AT 280 KPA', 150, klein)
    for x in range(0, B, 16): d.line([(x, 196), (x + 10, 226)], fill=90, width=4)  # Rippen an der Schulter
    for y, s, w in ((60, 170, 5), (72, 110, 3), (188, 150, 4), (232, 130, 4), (46, 90, 3)): d.line([(0, y), (B, y)], fill=s, width=w)
    a = np.asarray(b.crop((0, 0, B, H // 2)).filter(ImageFilter.GaussianBlur(1.1))).astype(float) / 255  # oben im Bild = außen zum Wulst hin gedreht, siehe unten
    a[:240] = a[:240][::1]; innen = a[:H // 2]
    # Schrift steht mit dem Fuß zur Felge: im Bild liegt die linke Seite unten (v = 0 Wulst) und waagrecht gespiegelt, die rechte oben und senkrecht gespiegelt
    band = np.zeros((H // 2, B)); band[:240] = innen[:240]; band = np.roll(band, 90, 0); links = np.vstack([np.zeros((H // 2, B)), band[:, ::-1]]); rechts = np.vstack([band[::-1], np.zeros((H // 2, B))]); h = links + rechts
    r = np.random.default_rng(6); from scipy.ndimage import gaussian_filter; korn = gaussian_filter(r.standard_normal((H, B)), 1); normalbild(h * 3.2 + korn * .9, .5).save(ZIEL / 'bike_reifen_normal.png')


KNIPS = """const{chromium}=require('playwright');const fs=require('fs');(async()=>{const b=await chromium.launch();const p=await b.newPage({viewport:{width:2048,height:2048}});for(const f of process.argv.slice(2)){await p.setContent('<style>*{margin:0}</style>'+fs.readFileSync(f+'.svg','utf8'));await p.evaluate(()=>document.fonts.ready);await p.screenshot({path:f+'.png'});}await b.close()})()"""


def main(bikes):
    from schau import FARBEN
    kacheln(); reifen(); auf = {}
    for b in BIKES:
        if not bikes or b in bikes: auf['f_' + b] = bild(b, FARBEN[b], NUMMER[b]); auf.setdefault('h_fugen', bild(b, FARBEN[b], NUMMER[b], True))  # die Fugen sind bei allen Bikes gleich: ein Bild für alle
    if not bikes or 'gegner' in bikes:
        feld = (SPIEL / 'Laufzeit/Feld.cs').read_text()
        for m in re.finditer(r'name = "(\w+)", nummer = (\d+), farbe = "(#\w+)", akzent = "(#\w+)"', feld): h = hell(m[3]); auf['g_' + m[2]] = bild('donner', dict(farbe=m[3], akzent=m[4], schild='#f0efe9', ziffer='#101216', schrift='#121316' if h else '#f4f3ef'), m[2], name=m[1].upper(), kurz='450')
    for k, s in auf.items(): (TMP / f'{k}.svg').write_text(s)
    (TMP / 'knips.cjs').write_text(KNIPS); subprocess.run(['node', str(TMP / 'knips.cjs')] + [str(TMP / k) for k in auf], check=True, env=dict(os.environ, NODE_PATH=os.environ.get('NODE_PATH') or subprocess.run(['npm', 'root', '-g'], capture_output=True, text=True).stdout.strip()))
    fein_ = rausch(PX, 1.0, 7) * .5 + rausch(PX, 30, 8)
    for k in auf:
        i = Image.open(TMP / f'{k}.png').convert('RGB'); a = np.asarray(i).astype(float)
        if k[0] == 'h':
            h = np.asarray(i.convert('L').resize((1024, 1024), Image.LANCZOS).filter(ImageFilter.GaussianBlur(.8))).astype(float) / 255; normalbild(h * 6 + rausch(1024, 5, 9) * .035, 1).save(ZIEL / 'bike_fugen_normal.jpg', quality=93)
        else:
            a = (a * (1 + fein_[..., None] * .008)).clip(0, 255).astype(np.uint8); i = Image.fromarray(a)
            if k[0] == 'g': i.resize((1024, 1024), Image.LANCZOS).save(ZIEL / f'bike_gegner_{k[2:]}.jpg', quality=90)
            else: i.save(ZIEL / f'bike_{k[2:]}_farbe.jpg', quality=92)


if __name__ == '__main__': main(sys.argv[1:])
