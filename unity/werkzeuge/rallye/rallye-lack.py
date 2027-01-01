#!/usr/bin/env python3
"""Zeichnet die Bilder zum Rallye-Auto nach Assets/Spiele/rallye/Texturen/: Lackierung (Bogen: lack_uv in schau.py),
Schmutzmaske dazu, Instrumente, Ziffern, Scheibenschmutz, Streckenschilder. Alle Namen sind erfunden.
python3 rallye-lack.py [lack schmutz instrumente scheibe schilder]   (ohne Angabe: lack und schmutz; zifferblatt, display, trip kommen inzwischen aus cockpit.py)"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

from schau import H, LACK_FELDER

ZIEL = Path(__file__).resolve().parents[2] / 'GameCreationHub/Assets/Spiele/rallye/Texturen'
SCHRIFT = '/usr/share/fonts/opentype/inter/Inter-%s.otf'
WEISS, BLAU, GOLD, ROT, SCHWARZ = (238, 236, 228), (20, 58, 158), (240, 168, 32), (206, 40, 24), (18, 20, 25)  # Schilder an der Strecke
PETROL, ORANGE, BEIN, TINTE = (7, 45, 48), (250, 70, 5), (240, 234, 218), (12, 17, 19)  # Lack
G, F = 4096, 2  # Größe, Überabtastung
# Rückseite des Serienflügels: freier Streifen u0, u1, v0, v1 im Bogen. Abbilden: u = .681 - (t · .038), t = 0 Unterkante … 1 Oberkante; v = .8345 + x · .215
FLUEGEL = (.643, .681, .695, .974)


def schrift(groesse, art='ExtraBoldItalic'):
    return ImageFont.truetype(SCHRIFT % art, int(groesse))


# ---------- Aufkleber: jeder ist ein RGBA-Bild, Maße in Metern ----------
M = LACK_FELDER['links'][2] * G * F  # Bildpunkte je Meter auf der Seite, zugleich Zeichengröße aller Aufkleber


def wort(t, h, farbe, art='BlackItalic', breit=1.0, sperr=0.0):
    """Schriftzug, h = Höhe der Großbuchstaben"""
    f = schrift(h * M * 1.375, art)
    x, teile = 0, []
    for c in (t if sperr else [t]):
        teile.append((x, c))
        x += f.getlength(c) + sperr * h * M
    l, o, r, n = f.getbbox(t)
    m = Image.new('L', (int(x + h * M * .4), int(n - o + 4)))
    for x, c in teile:
        ImageDraw.Draw(m).text((x + 2 - min(l, 0), 2 - o), c, font=f, fill=255)
    m = m.crop(m.getbbox())
    m = m.resize((int(m.width * breit), m.height), Image.LANCZOS)
    b = Image.new('RGBA', m.size, farbe + (0,))
    b.putalpha(m)
    return b


def form(b, h, farbe, *vielecke, loch=()):
    """Vielecke in Einheiten der Höhe h, y nach unten"""
    m = Image.new('L', (int(b * h * M) + 2, int(h * M) + 2))
    d = ImageDraw.Draw(m)
    for q, c in [(q, 255) for q in vielecke] + [(q, 0) for q in loch]:
        d.polygon([(x * h * M, y * h * M) for x, y in q], fill=c)
    i = Image.new('RGBA', m.size, farbe + (0,))
    i.putalpha(m)
    return i


def vuk(h, farbe):
    """Werkszeichen VUK: kantig, schräg gestellt, im V steckt ein Reißzahn"""
    k = lambda *q: [(x + (1 - y) * .24, y) for x, y in q]
    return form(3.62, h, farbe, k((0, 0), (.36, 0), (.56, .56), (.76, 0), (1.12, 0), (.72, 1), (.40, 1)),
                k((1.20, 0), (1.54, 0), (1.54, .70), (1.86, .70), (1.86, 0), (2.20, 0), (2.20, .82), (2.02, 1), (1.38, 1), (1.20, .82)),
                k((2.32, 0), (2.66, 0), (2.66, .36), (2.98, 0), (3.38, 0), (2.93, .48), (3.38, 1), (2.97, 1), (2.66, .64), (2.66, 1), (2.32, 1)))


def reihe(*teile, luft=.02, unten=False):
    b = Image.new('RGBA', (int(sum(t.width for t in teile) + luft * M * (len(teile) - 1)), max(t.height for t in teile)))
    x = 0
    for t in teile:
        b.alpha_composite(t, (int(x), b.height - t.height if unten else (b.height - t.height) // 2))
        x += t.width + luft * M
    return b


def stapel(*teile, luft=.01, mitte=True):
    b = Image.new('RGBA', (max(t.width for t in teile), int(sum(t.height for t in teile) + luft * M * (len(teile) - 1))))
    y = 0
    for t in teile:
        b.alpha_composite(t, ((b.width - t.width) // 2 if mitte else 0, int(y)))
        y += t.height + luft * M
    return b


def tafel(t, b, h, grund, rand=None, rund=.008, dick=.004):
    """Aufkleber mit Grund (und Rand), Inhalt mittig; zu große Inhalte werden eingepasst"""
    i = Image.new('RGBA', (int(b * M), int(h * M)))
    d = ImageDraw.Draw(i)
    d.rounded_rectangle((0, 0, i.width - 1, i.height - 1), rund * M, fill=grund, outline=rand, width=int(dick * M) if rand else 0)
    if t:
        k = min(1, i.width * .9 / t.width, i.height * .84 / t.height)
        t = t.resize((int(t.width * k), int(t.height * k)), Image.LANCZOS) if k < 1 else t
        i.alpha_composite(t, ((i.width - t.width) // 2, (i.height - t.height) // 2))
    return i


def bura(h, farbe, zusatz=True):
    """BURA reifen: breite Schrift, davor drei Windstriche"""
    wind = form(1.0, h, farbe, *[[(x + .18 * (1 - y), y), (1.0, y), (.96, y + .2), (x + .18 * (1 - y) - .04, y + .2)] for x, y in ((.28, .0), (.0, .4), (.42, .8))])
    t = reihe(wind, wort('BURA', h, farbe, breit=1.18), luft=h * .12)
    return reihe(t, wort('reifen', h * .72, farbe, 'BoldItalic'), luft=h * .3, unten=True) if zusatz else t


def karst(h, farbe, tropfen=ORANGE):
    berg = form(1.5, h, farbe, [(0, 1), (.52, .12), (.74, .46), (.90, .24), (1.45, 1)], loch=[[(.52, .36), (.66, .60), (.50, .74), (.38, .60)]])
    return reihe(berg, wort('KARST', h, farbe, 'Black', 1.06), wort('ÖL', h, tropfen, 'Black', 1.06), luft=h * .28, unten=True)


def plakette(h, farbe, akzent):
    """Rallye-Zeichen: Passstraße in zwei Gipfeln"""
    berg = form(1.7, h, farbe, [(0, 1), (.62, .05), (.88, .46), (1.06, .22), (1.68, 1)])
    weg = form(1.7, h, akzent, [(.70, 1), (1.02, .84), (.66, .68), (.86, .54), (.76, .52), (.48, .69), (.78, .84), (.36, 1)])
    berg.alpha_composite(weg)
    return berg


def klein(name, was, farbe, h=.030):
    return reihe(wort(name, h, farbe, 'Black'), wort(was, h * .62, farbe, 'SemiBold'), luft=h * .3, unten=True)


def warn(art, h=.06):
    """Vorgeschriebene Zeichen: Notaus-Blitz im blauen Dreieck, rotes E für den Feuerlöscher"""
    if art == 'E':
        i = Image.new('RGBA', (int(h * M),) * 2)
        d = ImageDraw.Draw(i)
        d.ellipse((0, 0, i.width - 1, i.height - 1), fill=(250, 250, 248), outline=(200, 22, 20), width=int(h * M * .1))
        d.text((i.width / 2, i.height / 2), 'E', font=schrift(h * M * .72, 'Black'), fill=(200, 22, 20), anchor='mm')
        return i
    i = form(1.16, h, (250, 250, 248), [(.58, 0), (1.16, 1), (0, 1)])
    i.alpha_composite(form(1.16, h, (18, 74, 190), [(.58, .10), (1.07, .955), (.09, .955)]))
    i.alpha_composite(form(1.16, h, (224, 30, 20), [(.66, .28), (.42, .62), (.56, .62), (.48, .90), (.76, .52), (.61, .52)]))
    return i


def pfeil(h, farbe, rechts):
    q = [(0, .3), (.9, .3), (.9, 0), (1.7, .5), (.9, 1), (.9, .7), (0, .7)]
    return form(1.7, h, farbe, q if rechts else [(1.7 - x, y) for x, y in q])


def abnahme():
    """Technische Abnahme: kleine Kleber mit Prüfnummer"""
    def eins(grund, oben, nr, farbe):
        return tafel(stapel(wort(oben, .009, farbe, 'Bold'), wort(nr, .022, farbe, 'Black'), wort('PASS 17 · 1992', .006, farbe, 'SemiBold'), luft=.005), .062, .050, grund, rund=.004)
    return reihe(eins((246, 205, 30), 'ABNAHME', 'A 17', TINTE), eins((32, 140, 84), 'REIFEN', '0417', (250, 250, 246)), eins(BEIN, 'GERÄUSCH', '103 dB', TINTE), luft=.008)


def startnummer(b=.66, h=.47, haube=False):
    """Türschild: Rallyename oben, Nummer, Sponsorenzeile unten"""
    i = tafel(None, b, h, BEIN, TINTE, .016, .006)
    d = ImageDraw.Draw(i)
    w, k, r = i.width, i.height, int(.006 * M)
    d.rectangle((r, int(k * .035), w - r - 1, int(k * .215)), fill=PETROL)
    d.rectangle((r, int(k * .215), w - r - 1, int(k * .232)), fill=ORANGE)
    d.rectangle((r, int(k * .87), w - r - 1, int(k * .965)), fill=TINTE)
    kopf = reihe(plakette(h * .125, BEIN, ORANGE), wort('PASS 17', h * .088, BEIN), wort('RALLYE', h * .088, ORANGE), luft=.016)
    fuss = reihe(bura(h * .045, BEIN), karst(h * .045, BEIN), klein('KOZJAK', 'licht', BEIN, h * .045), luft=.03)
    nr = wort('17', h * .54, TINTE, 'Black', 1.12)
    for t, y in ((kopf, .125), (nr, .55), (fuss, .918)):
        q = min(1, w * .93 / t.width)
        t = t.resize((int(t.width * q), int(t.height * q)), Image.LANCZOS) if q < 1 else t
        i.alpha_composite(t, ((w - t.width) // 2, int(k * y - t.height / 2)))
    return i


# ---------- Lack ----------
def linien(a, q, feld):
    """Abstand (m, längs) vor der vorderen und hinter der hinteren Kante des dunklen V. a = Meter ab Nase, q = Höhe (Seite) bzw. |x| (oben)"""
    if feld == 'seite':
        return 1.00 + (.95 - q) * .93 - a, a - (1.75 + (q - .2) * 1.07)
    vorn = np.where(q < .72, .20 + q * 1.11, 1.00 + (q - .72) * 1.1)
    hinten = np.where(q < .57, 2.42 + q * .96, 2.967 - (q - .57) * 1.75)
    return vorn - a, a - hinten


def flaechen(v, h, t):
    """Farbe aus den zwei Abständen; t läuft entlang der Kante und lässt die Krallenspuren spitz zulaufen"""
    o = np.empty(v.shape + (3,), np.uint8)
    o[:] = PETROL
    for d in (v, h):
        o[d > 0] = BEIN
        o[d > .075] = PETROL
        o[d > .092] = ORANGE
        for mitte, dick in ((.20, .050), (.315, .034), (.41, .020)):  # Krallenspuren
            o[np.abs(d - mitte) < dick * .5 * np.clip(t, 0, 1)] = PETROL
    return o


def hoehenkarte():
    """(a, |x|) → Höhe des Blechs unter der Dachkante, aus dem Delta gemessen"""
    from scipy.interpolate import RegularGridInterpolator
    from scipy.ndimage import distance_transform_edt, gaussian_filter
    from formen import glb_lesen
    from schau import quelle
    karte = np.full((212, 50), -1.0)  # 2 cm
    for name, _, P, N, I in glb_lesen(quelle()):
        if name.startswith('Body'):
            P = P * [1.13, 1.0366, 1.0366] + [0, .022, .013366]
            f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
            r = np.random.default_rng(1).dirichlet((1, 1, 1), 60)
            q = np.einsum('sk,nkj->nsj', r, P[I[np.abs(f[:, 1]) > 1e-9]]).reshape(-1, 3)
            q = q[q[:, 1] < 1.0]
            i, j = np.round((2.10 - q[:, 2]) / .02).astype(int), np.round(np.abs(q[:, 0]) / .02).astype(int)
            g = (i >= 0) & (i < 212) & (j < 50)
            np.maximum.at(karte, (i[g], j[g]), q[g, 1])
    leer = karte < 0
    karte = gaussian_filter(karte[tuple(distance_transform_edt(leer, return_indices=True)[1])], 1.0)
    k = RegularGridInterpolator((np.arange(212) * .02, np.arange(50) * .02), karte, bounds_error=False, fill_value=None)
    return lambda u, x: k(np.stack([np.clip(u, 0, 4.22), np.clip(x, 0, .98)], -1))


def lack():
    hoehe = hoehenkarte()
    b = Image.new('RGB', (G * F, G * F), PETROL)
    n = G * F

    def feld(name, x0, x1, y0, y1, malen):  # Ausschnitt in Metern des Feldes
        u0, v0, s = LACK_FELDER[name]
        i0, i1, j0, j1 = (int(round(c)) for c in ((u0 + x0 * s) * n, (u0 + x1 * s) * n, (v0 + y0 * s) * n, (v0 + y1 * s) * n))
        for j in range(max(j0, 0), min(j1, n), 512):
            J, I = np.mgrid[j:min(j + 512, j1, n), max(i0, 0):min(i1, n)].astype(np.float32)
            b.paste(Image.fromarray(malen((I / n - u0) / s, (J / n - v0) / s)), (max(i0, 0), j))

    def seite(u, v, rechts):
        a, y = (4.20 - u if rechts else u), H - v
        o = flaechen(*linien(a, y, 'seite'), (y - .22) / .55)
        o[y < .315] = BEIN
        o[y < .303] = PETROL
        m = a > 3.5
        o[m] = stossstange(o[m], y[m])
        return o

    def stossstange(o, y):  # läuft vom Heck um die Ecke bis zum Radlauf
        o[y < .605] = PETROL
        o[(y < .600) & (y > .588)] = BEIN
        o[(y < .405) & (y > .393)] = ORANGE
        return o

    def oben(u, v):
        x = np.abs(v - 1)
        # Zur Schulter hin gehen die Linien in die der Seite über: Dort wechselt das Blech zwischen beiden Feldern, die Streifen sollen trotzdem durchlaufen
        y = hoehe(u, x)
        w = np.clip((x - .52) / .18, 0, 1)
        w = np.where(np.isfinite(y), w * w * (3 - 2 * w), 0)
        y = np.where(np.isfinite(y), y, .8)
        (v0, h0), (v1, h1) = linien(u, x, 'oben'), linien(u, y, 'seite')
        t0, t1 = np.where(u < 1.6, (x + .1) / .5, (x + .25) / .5), (y - .22) / .55
        o = flaechen(v0 + (v1 - v0) * w, h0 + (h1 - h0) * w, np.clip(t0, 0, 1) * (1 - w) + np.clip(t1, 0, 1) * w)
        m = (u > 3.262) & (u < 3.50) & (x < .66)  # Serienflügel: spiegelgleich, denn Ober- und Unterseite teilen sich das Feld
        d = (x + (u - 3.262) * .55)[m]
        f = np.empty(d.shape + (3,), np.uint8)
        f[:] = PETROL
        for i0, i1, c in ((.44, .47, BEIN), (.49, 1, ORANGE), (.54, .56, PETROL), (.585, .597, PETROL)):
            f[(d > i0) & (d < i1)] = c
        o[m] = f
        return o

    def front(u, v):
        y = 1.05 - v
        o = np.empty(y.shape + (3,), np.uint8)
        o[:] = ORANGE
        o[y < .315] = BEIN
        o[y < .303] = PETROL
        return o

    def heck(u, v):
        o = np.empty(v.shape + (3,), np.uint8)
        o[:] = ORANGE
        return stossstange(o, 1.05 - v)

    feld('links', -.02, 4.25, -.02, 1.435, lambda u, v: seite(u, v, False))
    feld('rechts', -.02, 4.25, -.005, 1.43, lambda u, v: seite(u, v, True))
    feld('oben', -.03, 4.3, 0, 2.03, oben)
    feld('vorn', -.1, 2.1, 0, 1.08, front)
    feld('hinten', -.1, 2.1, -.02, 1.06, heck)

    def kleb(t, name, x, y, dreh=0):
        """Mitte in Feldmetern; dreh gegen den Uhrzeiger"""
        u0, v0, s = LACK_FELDER[name]
        k = s * n / M
        t = t.resize((max(1, round(t.width * k)), max(1, round(t.height * k))), Image.LANCZOS) if abs(k - 1) > 1e-6 else t
        t = t.rotate(dreh, expand=True, resample=Image.BICUBIC) if dreh else t
        b.paste(t, (round((u0 + x * s) * n - t.width / 2), round((v0 + y * s) * n - t.height / 2)), t)

    tuer = startnummer()
    for name in ('links', 'rechts'):
        re = name == 'rechts'

        def s(t, a, y, dreh=0):
            kleb(t, name, 4.20 - a if re else a, H - y, dreh)

        s(tuer, 1.76, .605)
        s(vuk(.145, BEIN), 2.745, .485)
        s(stapel(*[reihe(wort(t, .022, BEIN), wort(k, .013, BEIN, 'Bold'), luft=.010, unten=True) for t, k in (('J. VUK', 'PSK'), ('T. BREZAR', 'KLN'))], luft=.010, mitte=False), 2.975, .848)
        s(stapel(klein('OŠTRO', 'bremsen', TINTE, .030), klein('LEDEN', 'kühler', TINTE, .030), luft=.012, mitte=False), 2.838, .655)
        s(bura(.054, TINTE, False), 3.69, .975)
        s(karst(.033, TINTE, BEIN), .325, .700)
        s(bura(.034, TINTE), .27, .50)
        s(reihe(klein('KOZJAK', 'licht', BEIN), klein('SMREKA', 'zeit', ORANGE), klein('ZVUK', 'funk', BEIN), klein('KAMEN', 'filter', ORANGE), klein('TRESKA', 'werkzeug', BEIN), luft=.055), 2.10, .258)
        s(warn('blitz', .060), 1.245, .868)
        s(warn('E', .050), 1.245, .790)
        s(abnahme(), 2.235, .40)
        s(pfeil(.035, BEIN, re), .20, .40)
        s(wort('ABSCHLEPPEN', .010, BEIN, 'Bold'), .20, .368)
    # Haube liest man von vorn (-90), Dach und Flügel von hinten (+90)
    kleb(startnummer(.52, .33), 'oben', .675, 1, -90)
    kleb(wort('17', .34, BEIN, 'Black', 1.15), 'oben', 2.93, 1, 90)  # hinter der Dachhutze
    kleb(wort('PASS 17', .075, TINTE, 'Black', 1.1, ), 'hinten', 1, 1.05 - .782)  # Kennzeichenmulde
    kleb(warn('blitz', .07), 'oben', 1.10, 1.50, -90)
    kleb(vuk(.085, BEIN), 'hinten', 1, 1.05 - .497)
    kleb(karst(.045, BEIN), 'hinten', .46, 1.05 - .497)
    kleb(bura(.045, BEIN, False), 'hinten', 1.54, 1.05 - .497)
    kleb(reihe(plakette(.05, TINTE, BEIN), wort('PASS 17 RALLYE', .038, TINTE), luft=.02), 'hinten', 1, 1.05 - .955)
    kleb(wort('17', .11, TINTE, 'Black', 1.1), 'hinten', .50, 1.05 - .80)
    kleb(stapel(wort('VUK 17', .034, TINTE), wort('EVO', .034, BEIN), luft=.012), 'hinten', 1.50, 1.05 - .80)
    kleb(pfeil(.035, ORANGE, False), 'hinten', .55, 1.05 - .35)
    # Die schmale Türsicke (y = .60, |x| = .86 bis .90) schaut nach oben und liegt im Feld 'oben': dort die Farben der Tür fortsetzen
    for name, x0 in (('links', .857), ('rechts', -.900)):
        (u0, v0, s), (uo, vo, so) = LACK_FELDER[name], LACK_FELDER['oben']
        a0, a1, y = 1.25, 2.98, int((v0 + (H - .602) * s) * n)
        q = (a0, a1) if name == 'links' else (4.20 - a1, 4.20 - a0)
        z = b.crop((int((u0 + q[0] * s) * n), y, int((u0 + q[1] * s) * n), y + 1))
        z = z.transpose(Image.FLIP_LEFT_RIGHT) if name == 'rechts' else z
        b.paste(z.resize((int((a1 - a0) * so * n), int(.043 * so * n)), Image.BILINEAR), (int((uo + a0 * so) * n), int((vo + (1 + x0) * so) * n)))
    # Flügelrückseite (FLUEGEL): eigener Streifen, damit der Schriftzug von hinten richtig herum steht
    u0, u1, v0, v1 = (int(c * n) for c in FLUEGEL)
    b.paste(PETROL, (u0, v0, u1, v1))
    t = bura((u1 - u0) / M * .56, BEIN).rotate(90, expand=True, resample=Image.BICUBIC)
    b.paste(t, ((u0 + u1 - t.width) // 2, (v0 + v1 - t.height) // 2), t)
    for v in (v0, v1 - int(.02 * n)):
        b.paste(ORANGE, (u0, v, u1, v + int(.02 * n)))
    b = b.resize((G, G), Image.LANCZOS)
    b.save(ZIEL / 'lack.png', optimize=True)


def rausch(r, g, n, m=None):
    a = Image.fromarray(r.random((n, m or n)).astype(np.float32)).resize((g, g), Image.BICUBIC)
    return np.clip(np.asarray(a), 0, 1)


def schmutz():
    """255 = bei wenig Dreck schon da. Fahnen hinter den Rädern, Schweller, Heck; darüber Spritzer, die vom Rad weg fliegen"""
    g, r = 2048, np.random.default_rng(17)
    wolke = sum(rausch(r, g, k) * w for k, w in ((20, .3), (60, .28), (190, .22), (600, .2)))
    korn = rausch(r, g, 1400)
    o = np.zeros((g, g), np.float32)
    dichte = np.zeros((g, g), np.float32)
    Y, X = np.mgrid[0:g, 0:g].astype(np.float32) / g
    RAD = ((.822, .325), (3.372, .325))  # Meter ab Nase, Höhe
    weich = lambda x: np.clip(x, 0, 1) ** 2 * (3 - 2 * np.clip(x, 0, 1))
    for name, (u0, v0, s) in LACK_FELDER.items():
        hoch = {'links': 1.447, 'rechts': 1.44, 'oben': 2.03, 'vorn': 1.1, 'hinten': 1.06}[name]
        m = (X >= u0 - .005) & (X < u0 + (4.25 if name in ('links', 'rechts', 'oben') else 2.1) * s) & (Y >= v0 - .005) & (Y < v0 + hoch * s)
        u, v = (X[m] - u0) / s, (Y[m] - v0) / s
        if name in ('links', 'rechts'):
            a, y = (u if name == 'links' else 4.2 - u), H - v
            w = .80 * weich((.52 + .16 * (wolke[m] - .5) - y) / .32) + .10 * weich((.95 - y) / .6)
            for ra, ry in RAD:
                da, dy = a - ra, y - ry
                q = np.hypot(da, dy)
                wi = np.arctan2(dy, np.maximum(da, 1e-3))  # 0 = waagrecht nach hinten
                fahne = weich((da - .05) / .25) * np.exp(-np.maximum(q - .36, 0) / .52) * np.exp(-(np.maximum(wi - .25, 0) / .55) ** 2)
                strahl = .86 + .30 * np.interp(wi + .10 * (wolke[m] - .5), np.linspace(-1.7, 1.7, 46), r.random(46))  # Strähnen vom Rad weg
                kranz = .62 * np.exp(-(np.maximum(q - .35, 0) / .07) ** 2)  # Rand des Radlaufs
                w = np.maximum(w, np.maximum(.95 * fahne * strahl, kranz))
            w = np.maximum(w, .75 * weich((a - 3.55) / .6) * np.exp(-(np.maximum(y - .35, 0) / .5) ** 2))
        elif name == 'oben':
            x = np.abs(v - 1)
            w = .07 + .42 * weich((u - 3.35) / .7) + .20 * np.exp(-(u / .35) ** 2) + .22 * weich((x - .6) / .3)
        else:
            y = 1.05 - v
            w = (.80 * weich((.66 - y) / .50) + .12) if name == 'vorn' else (.46 + .40 * weich((.90 - y) / .6))
        k = wolke[m]
        o[m] = np.clip(w * (.42 + 1.05 * k) + (korn[m] - .5) * .22 * np.sqrt(w), 0, 1)
        dichte[m] = np.clip(w, 0, 1)
    # Spritzer: 2 Lagen, fein und grob, leicht länglich; Anzahl folgt der Dichte
    sp = Image.new('L', (g * 2, g * 2))
    d = ImageDraw.Draw(sp)
    for anzahl, gross in ((110000, .6), (18000, 1.7), (2600, 3.6)):
        x, y = r.integers(0, g, anzahl), r.integers(0, g, anzahl)
        ok = r.random(anzahl) < dichte[y, x] * .9 + .03 * (dichte[y, x] > 0)
        for px, py in zip(x[ok] * 2, y[ok] * 2):
            q = min(gross * (.6 + r.exponential(.6)), 11) * 2
            dx = q * r.uniform(.8, 1.5)
            d.ellipse((px - dx / 2, py - q / 2, px + dx / 2, py + q / 2), fill=int(r.integers(90, 255)))
    sp = np.asarray(sp.resize((g, g), Image.LANCZOS), np.float32) / 255
    o = np.clip(o + sp * (.30 + .45 * dichte) * (dichte > 0), 0, 1)
    Image.fromarray((o * 255).astype(np.uint8)).save(ZIEL / 'schmutz.png', optimize=True)


def instrumente():
    n = 512
    b = Image.new('RGB', (n, n), (9, 10, 12))
    d = ImageDraw.Draw(b)
    for u in range(0, 81):  # 0 … 8000 1/min über 270°
        w = np.radians(225 - u / 80 * 270)
        rot, gross = u >= 68, u % 10 == 0
        r0 = 196 if gross else 214 if u % 5 == 0 else 222
        c = (255, 60, 40) if rot else (240, 242, 240)
        d.line([(256 + np.cos(w) * r0, 256 - np.sin(w) * r0), (256 + np.cos(w) * 236, 256 - np.sin(w) * 236)], fill=c, width=8 if gross else 4)
        if gross:
            f = schrift(46, 'Bold')
            d.text((256 + np.cos(w) * 160, 256 - np.sin(w) * 160), str(u // 10), font=f, fill=c, anchor='mm')
    d.text((256, 330), '1/min × 1000', font=schrift(24, 'Bold'), fill=(150, 156, 160), anchor='mm')
    d.text((256, 190), 'VUK SPORT', font=schrift(26), fill=(240, 168, 32), anchor='mm')
    b.save(ZIEL / 'zifferblatt.png', optimize=True)
    b = Image.new('RGB', (512, 304), (6, 12, 14))
    d = ImageDraw.Draw(b)
    d.rectangle((8, 8, 503, 295), outline=(40, 62, 70), width=3)
    d.text((150, 262), 'km/h', font=schrift(34, 'Bold'), fill=(120, 170, 180), anchor='mm')
    d.text((416, 262), 'GANG', font=schrift(34, 'Bold'), fill=(120, 170, 180), anchor='mm')
    d.line((318, 24, 318, 280), fill=(40, 62, 70), width=3)
    d.text((40, 36), 'ÖL 4,2', font=schrift(28, 'Bold'), fill=(90, 200, 120), anchor='lm')
    d.text((180, 36), '88 °C', font=schrift(28, 'Bold'), fill=(90, 200, 120), anchor='lm')
    b.save(ZIEL / 'display.png', optimize=True)
    # 16 Felder: 0–9, R, N, leer …
    b = Image.new('RGB', (1024, 112), (6, 12, 14))
    d = ImageDraw.Draw(b)
    for i, t in enumerate('0123456789RN'):
        d.text((i * 64 + 32, 57), t, font=schrift(98, 'Bold'), fill=(226, 246, 250) if i < 10 else (255, 190, 60), anchor='mm')
    b.save(ZIEL / 'ziffern.png', optimize=True)
    b = Image.new('RGB', (512, 136), (8, 18, 10))
    d = ImageDraw.Draw(b)
    f = ImageFont.truetype('/usr/share/fonts/truetype/jetbrains-mono/JetBrainsMono-Bold.ttf', 76)
    d.text((26, 76), '02.45', font=f, fill=(130, 255, 160), anchor='lm')
    d.text((300, 76), '17.08', font=f, fill=(130, 255, 160), anchor='lm')
    d.text((26, 20), 'TRIP', font=schrift(20, 'Bold'), fill=(70, 150, 90), anchor='lm')
    d.text((300, 20), 'WP', font=schrift(20, 'Bold'), fill=(70, 150, 90), anchor='lm')
    b.save(ZIEL / 'trip.png', optimize=True)


def scheibe():
    """Frontscheibe: Deckung des Schmutzes. Zwei Wischer halten ihre Bögen frei, am Rand sammelt sich Dreck; oben Blendstreifen"""
    b, h = 1024, 512
    r = np.random.default_rng(3)
    Y, X = np.mgrid[0:h, 0:b].astype(np.float32)
    u, v = (X / b - .5) * 1.52, (1 - Y / h) * .62  # Meter auf der Scheibe
    frei = np.zeros((h, b), np.float32)
    for mx in (.10, -.55):  # Drehpunkte unten; Fahrer sieht +x links, im Bild ist u gespiegelt (siehe UV)
        q = np.hypot(u - mx, v + .03)
        w = np.degrees(np.arctan2(v + .03, u - mx))
        frei = np.maximum(frei, np.clip((.60 - q) / .012, 0, 1) * np.clip((q - .09) / .02, 0, 1) * np.clip((w - 4) / 3, 0, 1) * np.clip((172 - w) / 3, 0, 1))
    fein = np.asarray(Image.fromarray(r.random((64, 128)).astype(np.float32)).resize((b, h), Image.BICUBIC))
    korn = np.asarray(Image.fromarray(r.random((256, 512)).astype(np.float32)).resize((b, h), Image.BICUBIC))
    rand = np.exp(-np.minimum.reduce([X / b * 1.52, (1 - X / b) * 1.52, v, .62 - v]) / .07)
    a = (.26 + .20 * fein + .16 * korn + .40 * rand) * (1 - frei)
    q = np.hypot(u - .10, v + .03)
    a += np.exp(-((q - .605) / .010) ** 2) * .30 * fein + frei * (.020 + .02 * korn)
    m = Image.new('L', (b, h))
    d = ImageDraw.Draw(m)
    for _ in range(420):  # Spritzer und ein paar Fliegen
        x, y, g = r.integers(0, b), r.integers(0, h), r.exponential(.9) + .7
        d.ellipse((x - g, y - g, x + g, y + g), fill=int(r.integers(60, 170)))
    a = np.maximum(a, np.asarray(m.filter(ImageFilter.GaussianBlur(.6))) / 255 * .8)
    o = np.zeros((h, b, 4), np.uint8)
    o[..., :3] = 255
    o[..., 3] = np.clip(a, 0, .85) * 255
    Image.fromarray(o).save(ZIEL / 'scheibenschmutz.png', optimize=True)


def schilder():
    """Bogen 1024²: 0 Pfeil rechts, 1 Pfeil links (je 1/4), Banner Start/Ziel, Banden, Zuschauer-Absperrung"""
    b = Image.new('RGB', (1024, 1024), WEISS)
    d = ImageDraw.Draw(b)
    for k in (0, 1):  # Kurvenschild 256²
        x0 = k * 256
        d.rectangle((x0, 0, x0 + 255, 255), fill=ROT)
        for i in range(2):
            a = 40 + i * 92
            q = [(a, 30), (a + 44, 30), (a + 104, 128), (a + 44, 226), (a, 226), (a + 60, 128)]
            d.polygon([(x0 + (x if k == 0 else 255 - x), y) for x, y in q], fill=WEISS)
    d.rectangle((512, 0, 767, 255), fill=GOLD)  # Zuschauertafel
    d.text((640, 92), '17', font=schrift(130, 'ExtraBold'), fill=SCHWARZ, anchor='mm')
    d.text((640, 200), 'SPORT', font=schrift(56), fill=SCHWARZ, anchor='mm')
    for i in range(8):  # Absperrband 256 × 64, vier Zeilen übereinander
        d.polygon([(768 + i * 32, 0), (784 + i * 32, 0), (784 + i * 32, 255), (768 + i * 32, 255)], fill=ROT)
    for k, (t, bg, fg) in enumerate((('PASS 17   ·   START', SCHWARZ, GOLD), ('PASS 17   ·   ZIEL', SCHWARZ, WEISS))):
        d.rectangle((0, 256 + k * 128, 1023, 383 + k * 128), fill=bg)
        d.text((512, 322 + k * 128), t, font=schrift(92), fill=fg, anchor='mm')
        for i in range(64):
            d.rectangle((i * 16, 256 + k * 128 + (0 if i % 2 else 8), i * 16 + 15, 256 + k * 128 + (7 if i % 2 else 15)), fill=WEISS)
    for k, (t, bg, fg) in enumerate((('VUK SPORT', BLAU, WEISS), ('BURA REIFEN', GOLD, SCHWARZ), ('KARST ÖL', WEISS, ROT), ('KOZJI PASS', SCHWARZ, GOLD))):
        d.rectangle((0, 512 + k * 128, 1023, 639 + k * 128), fill=bg)
        for i in range(2):
            d.text((256 + i * 512, 578 + k * 128), t, font=schrift(66), fill=fg, anchor='mm')
    b.save(ZIEL / 'schilder.png', optimize=True)


if __name__ == '__main__':
    ZIEL.mkdir(parents=True, exist_ok=True)
    for name in sys.argv[1:] or ('lack', 'schmutz'):
        globals()[name]()
