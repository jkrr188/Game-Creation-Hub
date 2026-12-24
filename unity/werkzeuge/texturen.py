#!/usr/bin/env python3
"""Rechnet die eigenen Texturen der Häuserkampf-Straße (Masken, Fenster, Schilder, Decals, Rauch, Feuer).
   python3 unity/werkzeuge/texturen.py [abschnitt …]   → unity/GameCreationHub/Assets/Spiele/haeuserkampf/Texturen/   (eigene Arbeit, CC0)"""
import os
import subprocess
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ZIEL = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../unity/GameCreationHub/Assets/Spiele/haeuserkampf/Texturen')
os.makedirs(ZIEL, exist_ok=True)
rng = np.random.default_rng(7)
ALLE = ['wand', 'strasse', 'fenster', 'einschuss', 'russ', 'strich', 'riss', 'spuren', 'jute', 'schilder', 'rauch', 'feuer']
if len(sys.argv) < 2:  # alle Abschnitte gleichzeitig, jeder in einem eigenen Prozess mit eigenem festen Zufall
    laeuft = [subprocess.Popen([sys.executable, __file__, a]) for a in ALLE]; sys.exit(max(q.wait() for q in laeuft))
def dran(name):
    global rng, r2
    rng, r2 = np.random.default_rng(7 + ALLE.index(name)), np.random.default_rng(3 + ALLE.index(name)); return name in sys.argv[1:]

def rauschen(form, exp=1.8, lo=1, hi=1e9, rng=None):
    """Kachelbares Rauschen (Spektrum 1/f^exp), Ergebnis gleichverteilt 0..1"""
    f = np.sqrt(sum(g * g for g in np.meshgrid(*[np.fft.fftfreq(n) * n for n in form], indexing='ij')))
    s = np.fft.fftn((rng or globals()['rng']).standard_normal(form)); f[f == 0] = 1e9
    a = np.where((f >= lo) & (f <= hi), f ** -exp, 0)
    x = np.fft.ifftn(s * a).real; x = (x - x.mean()) / x.std()
    return 1 / (1 + np.exp(-1.7 * x))
def stufe(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def bild(name, *kan, q=None):
    a = np.clip(np.stack(kan, -1) if len(kan) > 1 else kan[0], 0, 1); im = Image.fromarray((a * 255 + .5).astype(np.uint8))
    p = os.path.join(ZIEL, name); im.save(p, quality=q or 92) if name.endswith('.jpg') else im.save(p, optimize=True)
    print(name, im.size, im.mode, os.path.getsize(p) // 1024, 'KB')
def weich(a, r): return np.fft.ifft2(np.fft.fft2(a) * np.exp(-2 * (np.pi * r) ** 2 * (np.fft.fftfreq(a.shape[0])[:, None] ** 2 + np.fft.fftfreq(a.shape[1])[None] ** 2))).real
srgb = lambda a: np.clip(a, 0, 1) ** (1 / 2.2)
def normal(h, st):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * st; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * st
    n = np.stack([-dx, dy, np.ones_like(h)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); return n * .5 + .5

# 1) Wand, 16 × 16 m, drei Stufen a (kaum) bis c (stark beschädigt): R = Ziegel liegt frei, G = Schmutz und Laufspuren,
#    B = Rand der Bruchstelle, wo nur der Unterputz noch hält. Unten (Spritzwasser) und unter der Traufe bricht mehr ab.
N = 2048
if dran('wand'):
    hoch = (1 - (np.arange(N)[:, None] + .5) / N) * 16; mehr = .13 * np.exp(-((hoch - .6) / 1.4) ** 2) + .06 * np.exp(-((hoch - 15) / 1.5) ** 2)
    n = rauschen((N, N), 1.75, 2) * .80 + rauschen((N, N), 1.35, 9) * .15 + rauschen((N, N), 1.0, 60) * .05 + mehr
    lauf = np.fft.ifft2(np.fft.fft2(rauschen((N, N), .5, 8)) * np.exp(-((np.fft.fftfreq(N)[:, None] * 260) ** 2))).real; lauf = (lauf - lauf.min()) / (lauf.max() - lauf.min())
    schmutz = np.clip(stufe(lauf, .52, .9) * .9 * rauschen((N, N), 1.6, 2) + stufe(rauschen((N, N), 1.6, 1), .5, .95) * .65 + .95 * np.exp(-(hoch / 1.1) ** 2) * rauschen((N, N), 1.3, 4), 0, 1)
    for name, anteil in (('a', .035), ('b', .10), ('c', .21)):
        t = np.quantile(n, 1 - anteil)
        frei = stufe(n, t, t + .004); bild(f'wand_maske_{name}.png', frei, schmutz, stufe(n + .05 * rauschen((N, N), 1.5, 8), t - .022, t - .017) * (1 - frei))

# 2) Fahrbahn: R = Pflaster unter weggebrochenem Asphalt, G = Pfützen, B = Staub und Schutt (24 × 24 m)
if dran('strasse'):
    p = rauschen((N, N), 1.9, 2) * .9 + rauschen((N, N), 1.1, 30) * .1
    bild('strasse_maske.png', p > .80, stufe(rauschen((N, N), 2.1, 2) * .95 + rauschen((N, N), 1.2, 20) * .05, .66, .74), stufe(rauschen((N, N), 1.5, 2), .45, .95))
# 3) Fenster: 4 × 2 Zellen, was man hinter der Scheibe sieht. Zelle 3 und 7 leuchten.
if dran('fenster'):
    Z = 512; atlas = np.zeros((2 * Z, 4 * Z, 3)); licht = np.zeros_like(atlas); r2 = np.random.default_rng(3)
    yy, xx = np.mgrid[0:Z, 0:Z] / Z
    def vorhang(breit, ton, falten, seite):
        kante = breit + .03 * np.sin(yy * 9 + seite * 2) + .05 * yy ** 2
        u = xx if seite < 0 else 1 - xx
        f = .55 + .45 * np.sin(u * falten * 2 * np.pi + np.sin(yy * 3 + seite) * .8) * np.sin(u * falten * .37 * 2 * np.pi + 1) ** 2
        m = u < kante; return m, np.array(ton) * (f * (.62 + .38 * (1 - yy)))[..., None]
    def zelle(i, art):
        x0, y0 = i % 4 * Z, i // 4 * Z
        raum = np.array([.030, .028, .027]) * (1.4 - yy)[..., None] * (1 + .5 * np.exp(-((xx - .5) ** 2) * 6))[..., None]
        raum += (.012 * (rauschen((Z, Z), 1.6, 1, rng=r2) - .5))[..., None]
        for _ in range(3):  # Möbel als dunkle Schatten
            a, b = r2.uniform(0, .8), r2.uniform(.45, .8); raum[(xx > a) & (xx < a + r2.uniform(.12, .3)) & (yy > b)] *= .45
        e = np.zeros((Z, Z, 3))
        if art.get('an'):
            l = np.exp(-(((xx - .55) ** 2) * 3 + ((yy - .22) ** 2) * 2.2)); e = np.array([1, .62, .27]) * (l * .85 + .10)[..., None]; e[(xx > .1) & (xx < .3) & (yy > .5)] *= .3; e[(xx > .72) & (yy > .62)] *= .35
        if 'v' in art:
            for s in (-1, 1):
                m, c = vorhang(art['v'], art['ton'], art.get('f', 9), s); raum[m] = c[m]; e[m] = e[m] * .0 + (c[m] * np.array([1.2, .62, .25]) * .9 if art.get('an') else 0)
        if 'rollo' in art:
            m = yy < art['rollo']; lam = .72 + .28 * np.abs(np.sin(yy * 46 * np.pi)); raum[m] = (np.array(art['ton']) * lam[..., None])[m]; e[m] *= .04
        atlas[y0:y0 + Z, x0:x0 + Z], licht[y0:y0 + Z, x0:x0 + Z] = raum, e
    zelle(0, dict(v=.24, ton=(.46, .44, .39))); zelle(1, dict(v=.52, ton=(.42, .40, .36), f=12)); zelle(2, dict()); zelle(3, dict(v=.2, ton=(.44, .36, .24), an=1))
    zelle(4, dict(rollo=.55, ton=(.30, .28, .24))); zelle(5, dict(v=.17, ton=(.26, .13, .10))); zelle(6, dict(v=.32, ton=(.5, .48, .45), rollo=.2)); zelle(7, dict(rollo=.35, ton=(.4, .33, .22), an=1))
    bild('fenster_farbe.jpg', *np.moveaxis(srgb(atlas), -1, 0)); bild('fenster_licht.jpg', *np.moveaxis(srgb(licht), -1, 0))
    # Staub auf der Scheibe → Glätte der Klarlackschicht bleibt, die Grundschicht wird matter
# 4) Einschläge 4 × 4: Farbe+Deckkraft und Normalen
if dran('einschuss'):
    Z = 256; A, H = np.zeros((4 * Z, 4 * Z, 4)), np.zeros((4 * Z, 4 * Z)); yy, xx = np.mgrid[0:Z, 0:Z] / Z * 2 - 1
    for i in range(16):
        w = np.arctan2(yy, xx); rr = np.hypot(xx, yy); g = rauschen((Z, Z), 1.4, 3); zack = sum(np.sin(w * k + r2.uniform(0, 6.3)) / k for k in range(2, 11)) * .5
        R = r2.uniform(.32, .52); d = rr / (R * (1 + .32 * zack) + .10 * (g - .5)); loch = 1 - stufe(rr, .07, .10); krater = 1 - stufe(d, .86, 1.0); staub = (1 - stufe(rr, R, .95)) * g * .5
        c = np.stack([.60 - .06 * g, .55 - .06 * g, .49 - .05 * g], -1) * (1 - .35 * (1 - stufe(d, .2, .9)))[..., None]; c = c * (1 - loch)[..., None] + .02 * loch[..., None]
        y0, x0 = i // 4 * Z, i % 4 * Z; A[y0:y0 + Z, x0:x0 + Z, :3] = c; A[y0:y0 + Z, x0:x0 + Z, 3] = np.maximum(krater, staub * (1 - krater)); H[y0:y0 + Z, x0:x0 + Z] = -(1 - stufe(d, .1, 1)) * .7 + .12 * g * krater
    bild('einschuss.png', *np.moveaxis(A, -1, 0)); bild('einschuss_normal.png', *np.moveaxis(normal(weich(H, 1), 9), -1, 0))
# 5) Ruß (von unten nach oben ausgewaschen), Ölfleck/Brandfleck
if dran('russ'):
    Z = 512; yy, xx = np.mgrid[0:Z, 0:Z] / Z
    g = rauschen((Z, Z), 1.7, 2); br = .20 + .22 * (1 - yy); a = np.exp(-(((xx - .5 + (g - .5) * .25) / br) ** 2)) * stufe(yy, .02, .55) * (1 - stufe(yy, .92, 1)) * (.55 + .6 * g)
    bild('russ.png', *[np.full((Z, Z), v) for v in (.018, .016, .014)], np.clip(a, 0, 1) * .93)
    r = np.hypot(xx - .5, yy - .5) * 2; a = (1 - stufe(r + (g - .5) * .75, .45, .82)) * (.75 + .3 * rauschen((Z, Z), 1.1, 12))
    bild('brandfleck.png', *[np.full((Z, Z), v) for v in (.022, .020, .019)], np.clip(a, 0, 1) * (1 - stufe(r, .9, 1)))
# 6) Abgefahrene weiße Farbe für Fahrbahnstriche
if dran('strich'):
    Z = 512
    a = stufe(rauschen((Z, Z), 1.0, 8) * .55 + rauschen((Z, Z), 1.6, 2) * .45, .36, .52); bild('strich.png', *[np.full((Z, Z), v) for v in (.62, .60, .55)], a * .8)
# 7) Risse: Zufallswege mit Ästen
if dran('riss'):
    Z = 1024; im = Image.new('L', (Z, Z)); d = ImageDraw.Draw(im)
    def riss(x, y, w, l, b, t=0):
        for _ in range(int(l)):
            w += r2.normal(0, .32); x2, y2 = x + np.cos(w) * 9, y + np.sin(w) * 9; d.line([x, y, x2, y2], fill=255, width=max(1, int(b))); x, y = x2, y2; b *= .985
            if t < 3 and r2.random() < .06: riss(x, y, w + r2.choice([-1, 1]) * r2.uniform(.5, 1.2), l * .5, b * .7, t + 1)
    for i in range(5): riss(Z / 2, Z / 2, i * 1.26 + r2.uniform(0, .6), 52, 6)
    c = np.asarray(im.filter(ImageFilter.GaussianBlur(.8))) / 255.; rand = 1 - stufe(np.hypot(*(np.mgrid[0:Z, 0:Z] / Z * 2 - 1)), .8, 1)
    bild('riss.png', *[np.full((Z, Z), v) for v in (.03, .028, .025)], c * rand); bild('riss_normal.png', *np.moveaxis(normal(-weich(c * rand, 1.5), 5), -1, 0))
# 7b) Laufspuren unter Fenstern und Gesimsen, Reifenspur, ausgebrochene Asphaltstelle
if dran('spuren'):
    Z = 512; yy, xx = np.mgrid[0:Z, 0:Z] / Z; a = np.zeros((Z, Z))
    for _ in range(46):
        x, b, l = r2.uniform(.05, .95), r2.uniform(.002, .016), r2.uniform(.25, 1); a = np.maximum(a, np.exp(-(((xx - x - .006 * np.sin(yy * 9 + x * 40)) / b) ** 2)) * (1 - stufe(yy, l * .35, l)) * r2.uniform(.25, .9))
    a = np.maximum(a, (1 - stufe(yy, 0, .30)) * .5 * rauschen((Z, Z), 1.4, 3)) * stufe(yy, 0, .02) * stufe(.5 - np.abs(xx - .5), 0, .12) * (.55 + .6 * rauschen((Z, Z), 1.2, 8))
    bild('laufspur.png', *[np.full((Z, Z), v) for v in (.075, .062, .048)], a * .85)
    kurve = .5 + .05 * np.sin(yy * 3.1); a = sum(stufe(.055 - np.abs(xx - kurve - s * .30), 0, .02) for s in (-1, 1)) * (.35 + .65 * rauschen((Z, Z), 1.0, 10)) * stufe(yy, 0, .2) * (1 - stufe(yy, .7, 1)) * (.7 + .3 * np.sin(xx * 2 * np.pi * 85))
    bild('reifenspur.png', *[np.full((Z, Z), v) for v in (.02, .02, .02)], a * .8)
    from PIL import Image as I
    q = np.asarray(I.open(os.path.join(ZIEL, '../CC0/AsphaltDamage001/AsphaltDamage001_Color.png')).convert('RGB').resize((1024, 1024))) / 255.; Z = 1024; yy, xx = np.mgrid[0:Z, 0:Z] / Z * 2 - 1
    w = np.arctan2(yy, xx); d = np.hypot(xx, yy) + (rauschen((Z, Z), 1.7, 2) - .5) * .55 + (rauschen((Z, Z), 1.1, 20) - .5) * .06; a = (1 - stufe(d, .60, .63)) * (1 - stufe(np.hypot(xx, yy), .92, 1)); rand = stufe(d, .50, .60)
    bild('ausbruch.png', *np.moveaxis(np.clip(q * np.array([.60, .56, .51]) * (1 - .45 * rand)[..., None], 0, 1), -1, 0), a); bild('ausbruch_normal.png', *np.moveaxis(normal(weich(-a * .8 + (q.mean(-1) - .5) * .5, 1.2), 5), -1, 0))
# 7c) Jute für Sandsäcke (0,5 m)
if dran('jute'):
    Z = 512; yy, xx = np.mgrid[0:Z, 0:Z] / Z; w = (rauschen((Z, Z), 1.4, 4) - .5) * .5; n = 48; u, v = np.sin((xx * n + w) * np.pi * 2), np.sin((yy * n + w) * np.pi * 2); ueber = np.sin((xx * n / 2 + w / 2) * np.pi * 2) * np.sin((yy * n / 2 + w / 2) * np.pi * 2) > 0
    h = np.where(ueber, .5 + .5 * u, .5 + .5 * v) ** .7; f = rauschen((Z, Z), 1.6, 2); k = (.42 + .58 * h) * (.72 + .5 * f)
    bild('jute_farbe.jpg', *[srgb(k * c) for c in (.46, .37, .24)]); bild('jute_normal.png', *np.moveaxis(normal(weich(h, .8), 1.6), -1, 0))
# 8) Ladenschilder (2 × 8 Felder) und Plakate (4 Felder)
if dran('schilder'):
    def schrift(px, fett=True):
        for p in ('/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf', '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', '/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf'):
            if os.path.exists(p): return ImageFont.truetype(p, px)
        raise SystemExit('Keine Schrift gefunden')
    im = Image.new('RGB', (2048, 2048))
    d = ImageDraw.Draw(im); namen = ['BÄCKEREI', 'APOTHEKE', 'KIOSK', 'FRISEUR', 'BLUMEN', 'CAFÉ KESSEL', 'ELEKTRO', 'LEBENSMITTEL', 'BÜCHER', 'SCHUHE', 'UHREN', 'METZGEREI', 'FOTO', 'DROGERIE', 'WÄSCHEREI', 'RADIO']
    gr = [('#5a2a20', '#e6d6b0'), ('#1f4a38', '#e9e4cf'), ('#20364f', '#e8dcc0'), ('#d2c4a0', '#3a2418'), ('#3b3b38', '#d9b45a'), ('#6d1d1d', '#efe6d2'), ('#c9c2ae', '#1d3350'), ('#44502c', '#ece2c4')]
    for i, n in enumerate(namen):
        x, y, (g1, g2) = i % 2 * 1024, i // 2 * 256, gr[(i * 5) % 8]; d.rectangle([x, y, x + 1023, y + 255], fill=g1); d.rectangle([x + 12, y + 12, x + 1011, y + 243], outline=g2, width=5)
        s = 150
        while d.textlength(n, font=schrift(s)) > 880: s -= 6
        d.text((x + 512, y + 128), n, font=schrift(s), fill=g2, anchor='mm')
    def altern(im, st):
        a = np.asarray(im).astype(float) / 255; h, w = a.shape[:2]; m = rauschen((h, w), 1.5, 3)[..., None]; f = rauschen((h, w), 1.0, 30)[..., None]
        return np.clip(a * (1 - st * .6 * m) * (1 - .18 * f) + (.16 * st) * stufe(m, .75, .9), 0, 1)
    bild('schilder.jpg', *np.moveaxis(altern(im, .8), -1, 0))
    im = Image.new('RGB', (2048, 1024), '#cfc6b0'); d = ImageDraw.Draw(im)
    for i, (kopf, text, g1, g2) in enumerate([('AUSGANGS-\nSPERRE', 'ab 19 Uhr\n\nDER KORDON', '#d9d0ba', '#1a1a1a'), ('KESSEL-\nWEHR', 'Halt die\nStraße!', '#8c1f1a', '#efe4c8'), ('GESUCHT', 'Hinweise an den\nKORDON', '#d2c7a8', '#1f1b16'), ('RUHE\nUND\nORDNUNG', 'KORDON', '#1d2c40', '#e4dcc6')]):
        x = i * 512; d.rectangle([x + 14, 14, x + 497, 1009], fill=g1); d.rectangle([x + 34, 34, x + 477, 989], outline=g2, width=6)
        s = 96
        while max(d.textlength(z, font=schrift(s)) for z in kopf.split('\n')) > 410: s -= 4
        d.multiline_text((x + 256, 230), kopf, font=schrift(s), fill=g2, anchor='mm', align='center', spacing=10)
        if i == 2: d.ellipse([x + 176, 400, x + 336, 590], fill=g2); d.pieslice([x + 116, 570, x + 396, 850], 180, 360, fill=g2)
        d.multiline_text((x + 256, 820 if i != 2 else 850), text, font=schrift(46), fill=g2, anchor='mm', align='center', spacing=8)
    a = altern(im, 1); riss_m = stufe(rauschen((1024, 2048), 1.6, 4) * .8 + rauschen((1024, 2048), 1, 40) * .2, .15, .17); xx = np.arange(2048) % 512; rand = ((xx > 13) & (xx < 498))[None] * ((np.arange(1024) > 13) & (np.arange(1024) < 1010))[:, None]
    bild('plakate.png', *np.moveaxis(a, -1, 0), riss_m * rand)
# 9) Rauch: 64 Bilder, echtes Volumen durchleuchtet. RGB: Licht von oben / von hinten / Dichte-Detail, A = Deckkraft
if dran('rauch'):
    V = rauschen((96, 96, 96), 1.75, 2); V2 = rauschen((96, 96, 96), 1.4, 7); n = 128; g = np.linspace(-1, 1, n); D = 48; gz = np.linspace(-1, 1, D)
    y, x, z = np.meshgrid(-g, g, gz, indexing='ij'); aus = np.zeros((8 * n, 8 * n, 4))
    def hol(V, a, b, c): return V[(a % 96).astype(int), (b % 96).astype(int), (c % 96).astype(int)]
    for i in range(64):
        t = i / 64; s = 26; w = (hol(V, y * s - t * 34, x * s, z * s + t * 18) - .5); w2 = hol(V2, y * 40 - t * 60, x * 40 + 13, z * 40) - .5
        rr = np.sqrt(x * x + y * y + z * z) + w * 1.05 + w2 * .32; di = stufe(.62 - rr, 0, .34) * stufe(1 - np.sqrt(x * x + y * y), .02, .25)
        si = 16. / D; oben = np.exp(-np.cumsum(di, 0) * 5.5 / n * 2.2); hint = np.exp(-np.cumsum(di[..., ::-1], 2)[..., ::-1] * si * .55); T = np.exp(-np.cumsum(di, 2) * si); dT = np.concatenate([np.ones((n, n, 1)), T[..., :-1]], 2) - T
        al = 1 - T[..., -1]; q = np.maximum(al, 1e-3); r0, c0 = i // 8 * n, i % 8 * n
        aus[r0:r0 + n, c0:c0 + n] = np.stack([(dT * oben).sum(2) / q, (dT * hint).sum(2) / q, (dT * (.5 + w)).sum(2) / q, al], -1)
    im = Image.fromarray((np.clip(aus, 0, 1) * 255).astype(np.uint8)).resize((2048, 2048), Image.LANCZOS); im.save(os.path.join(ZIEL, 'rauch.png'), optimize=True); print('rauch.png', os.path.getsize(os.path.join(ZIEL, 'rauch.png')) // 1024, 'KB')
# 10) Feuer: 64 Bilder in Schleife. R = Hitze, A = Deckkraft
if dran('feuer'):
    n = 128
    P = rauschen((128, 64, 64), 1.55, 2); P2 = rauschen((128, 64, 64), 1.2, 6); aus = np.zeros((8 * n, 8 * n, 2)); yy, xx = np.mgrid[0:n, 0:n] / n
    def hol3(P, a, b, c):
        a, b = a % P.shape[0], b % P.shape[1]; a0, b0 = a.astype(int), b.astype(int); fa, fb = a - a0, b - b0; L = P[..., c]; a1, b1 = (a0 + 1) % P.shape[0], (b0 + 1) % P.shape[1]
        return (L[a0, b0] * (1 - fb) + L[a0, b1] * fb) * (1 - fa) + (L[a1, b0] * (1 - fb) + L[a1, b1] * fb) * fa
    for i in range(64):
        h = 1 - yy; w = hol3(P, yy * 48 + i * 4, xx * 30, i % 64) - .5; w2 = hol3(P2, yy * 80 + i * 6, xx * 60, i % 64) - .5
        u = (xx - .5) + w * .42 * h; hitze = 1.18 - (np.abs(u) / (.30 * (1 - h * .62) + .02)) ** 2 - h * 1.12 + w * 1.15 + w2 * .55; hitze *= stufe(h, 0, .06)
        a = stufe(hitze, .05, .45) * stufe(.5 - np.abs(xx - .5), 0, .08) * stufe(yy, 0, .08); aus[i // 8 * n:i // 8 * n + n, i % 8 * n:i % 8 * n + n] = np.stack([np.clip(hitze, 0, 1), a], -1)
    k = aus[..., 0]; im = Image.fromarray((np.clip(np.stack([k, k, k, aus[..., 1]], -1), 0, 1) * 255).astype(np.uint8)).resize((2048, 2048), Image.BICUBIC); im.save(os.path.join(ZIEL, 'feuer.png'), optimize=True); print('feuer.png', os.path.getsize(os.path.join(ZIEL, 'feuer.png')) // 1024, 'KB')
