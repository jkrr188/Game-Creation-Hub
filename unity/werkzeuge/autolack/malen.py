#!/usr/bin/env python3
"""Malt Lack, Schmutz, Polizei-Beklebung und Räder für die Autos im Häuserkampf (alles selbst gerechnet, keine fremden Bilder).
Aufruf: python3 unity/werkzeuge/autolack/malen.py
Aufteilung (v von unten): linke Seite 0-1,6 m · rechte Seite 1,6-3,2 m · oben 3,2-5 m · Front und Heck 5-6 m. u = Länge, Räder immer bei .2 und .8"""
import re, os, numpy as np
from PIL import Image, ImageDraw, ImageFont
W = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../GameCreationHub/Assets')
AUS = W + '/Spiele/haeuserkampf/Texturen/'; N = 2048; M = N / 6; LANG = 4.3
rng = np.random.default_rng(5)

def rausch(h, w, fy, fx, okt=5):
    r = np.zeros((h, w)); a = 1; s = 0
    for _ in range(okt):
        g = rng.random((max(2, int(fy) + 1), max(2, int(fx) + 1))).astype('f4')
        r += a * np.asarray(Image.fromarray(g).resize((w, h), Image.BICUBIC)); s += a; a *= .55; fy *= 2.1; fx *= 2.1
    r /= s; return np.clip((r - r.mean()) / (r.std() * 4) + .5, 0, 1)
def weich(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def hexe(h): return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)]) / 255.

dreck = np.zeros((N, N)); rost = np.zeros((N, N)); dunkel = np.zeros((N, N)); kratz = np.zeros((N, N))
def zeilen(v0, v1): return slice(int(round(N - v1 * M)), int(round(N - v0 * M)))   # Meter von unten → Bildzeilen
def seite(v0):
    z = zeilen(v0, v0 + 1.6); h = z.stop - z.start
    y = (1.6 * (1 - (np.arange(h) + .5) / h))[:, None]; x = (np.arange(N) + .5)[None] / N
    n1, n2, fein = rausch(h, N, 5, 14), rausch(h, N, 12, 40), rausch(h, N, 60, 200, 3)
    d = .95 * weich(.62, .16, y + (n1 - .5) * .35)                                      # Schmutz steigt vom Schweller auf
    for r in (.2, .8):
        dx = (x - r) * LANG; ab = np.hypot(dx, y - .3)
        d = np.maximum(d, weich(.62, .34, ab + (n2 - .5) * .3) * .9)                     # um die Radläufe
        for hin in (-1, 1): d = np.maximum(d, .7 * weich(.0, .35, dx * hin) * weich(1.0, .35, dx * hin) * weich(.75, .3, y + (n2 - .5) * .5))
        rost[z] = np.maximum(rost[z], weich(.47, .39, ab) * weich(.6, .78, n2) * weich(.1, .4, y))
    laeufer = rausch(h, N, 2, 170, 3)                                                    # Regen zieht den Staub in Streifen nach unten
    d = np.maximum(d, weich(.55, .85, laeufer) * weich(1.0, .8, y) * .45 * weich(.35, .6, n1)); d = np.maximum(d, .16 + .22 * n1)
    dreck[z] = np.clip(d * (.72 + .5 * fein), 0, 1); rost[z] = np.maximum(rost[z], weich(.24, .15, y) * weich(.5, .66, n2))
    rost[z] = np.maximum(rost[z], weich(.95, .99, n2) * .8); dunkel[z] = weich(.2, .08, y) * .6
def flaeche(z, sp, staerke):
    h, w = z.stop - z.start, sp.stop - sp.start; n1, n2, fein = rausch(h, w, 6, 14), rausch(h, w, 16, 40), rausch(h, w, 90, 220, 3)
    dreck[z, sp] = np.clip((.18 + staerke * weich(.3, .8, n1)) * (.6 + .75 * fein), 0, 1); rost[z, sp] = weich(.96, 1, n2) * .8
seite(0); seite(1.6); flaeche(zeilen(3.2, 5), slice(0, N), .4)
for s in (slice(0, N // 2), slice(N // 2, N)):
    z = zeilen(5, 6); flaeche(z, s, .3); h = z.stop - z.start; y = (1 - (np.arange(h) + .5) / h)[:, None]; dreck[z, s] = np.maximum(dreck[z, s], weich(.75, .3, y + (rausch(h, N // 2, 4, 9) - .5) * .4) * .8)
b = Image.new('L', (N, N)); D = ImageDraw.Draw(b)
for _ in range(260):
    x, y = rng.integers(0, N, 2); l = rng.exponential(60) + 8; a = rng.normal(0, .25); D.line((x, y, x + l * np.cos(a), y + l * np.sin(a)), fill=int(rng.integers(60, 200)), width=int(rng.integers(1, 3)))
kratz = np.asarray(b) / 255. * weich(.4, .6, rausch(N, N, 9, 9))

korn = rausch(N, N, 200, 200, 3)[..., None]
ERDE, ROST1, ROST2 = np.array([.44, .37, .28]), np.array([.30, .13, .06]), np.array([.50, .27, .13])
def lack(name, farbe, bild=None, alt=1):
    c = np.broadcast_to(farbe, (N, N, 3)).copy() if bild is None else bild
    c = c * (1 - .06 * korn); grau = c.mean(2, keepdims=True); c = c * .9 + grau * .1          # ausgeblichen
    c += (.62 - c) * .5 * kratz[..., None]
    c = c + (ROST1 + (ROST2 - ROST1) * korn - c) * rost[..., None] * alt; c = c + (ERDE * (.75 + .5 * korn) - c) * (dreck * .82 * alt)[..., None]; c = c * (1 - dunkel[..., None])
    Image.fromarray((np.clip(c, 0, 1) * 255).astype('u1')).resize((1024, 1024) if bild is None else (N, N), Image.LANCZOS).save(AUS + name + '.jpg', quality=88)
farben = re.search(r'Lacke = \{(.*?)\}', open(W + '/Spiele/haeuserkampf/Editor/Materialien.cs').read()).group(1)
for i, f in enumerate(re.findall(r'#\w{6}', farben)): lack(f'auto_lack{i}', hexe(f))

# Streifenwagen des KORDON: weiß, blau-gelbes Karoband, Schrift auf Türen, Haube und Dach
schrift = next(os.path.join(d, f) for d, _, fs in os.walk(W + '/Basis/Kampf') for f in fs if f.endswith('.ttf') and ('Heavy' in f)) if any(f.endswith('.ttf') and ('Heavy' in f) for _, _, fs in os.walk(W + '/Basis/Kampf') for f in fs) else '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
bild = Image.new('RGB', (N, N), (205, 205, 200)); D = ImageDraw.Draw(bild); BLAU, GELB = (22, 42, 92), (205, 178, 40); PX = N / LANG
def wort(t, mx, my, hoch, farbe, dreh=0, breit=None):   # Mitte in Pixeln, Höhe in Metern; x ist gestreckt, weil u und v verschieden dicht sind
    f = ImageFont.truetype(schrift, 200); k = f.getbbox(t); z = Image.new('L', (k[2] - k[0] + 8, k[3] - k[1] + 8)); ImageDraw.Draw(z).text((4 - k[0], 4 - k[1]), t, 255, f)
    h = hoch; w = hoch * z.width / z.height
    if dreh: z = z.rotate(dreh, expand=True); h, w = w, h
    z = z.resize((int(w * PX), int(h * M)), Image.LANCZOS); bild.paste(farbe, (int(mx - z.width / 2), int(my - z.height / 2)), z)
for v0 in (0, 1.6):
    def Y(m): return N - (v0 + m) * M
    D.rectangle((0, Y(.86), N, Y(.52)), fill=BLAU)
    for i in range(16):
        for r in (0, 1):
            if (i + r) % 2: D.rectangle((i * N / 16, Y(.86 - .17 * r), (i + 1) * N / 16, Y(.69 - .17 * r)), fill=GELB)
    D.rectangle((N * .33, Y(.88), N * .67, Y(.50)), fill=BLAU); wort('KORDON', N * .5, Y(.69), .2, (235, 235, 230)); D.rectangle((0, Y(.90), N, Y(.88)), fill=(235, 235, 230))
mitte = N - 4.1 * M; wort('K7', N * .46, mitte, .5, BLAU, 90); wort('KORDON', N * .86, mitte, .2, BLAU, 90)
lack('auto_streife', None, np.asarray(bild) / 255., .55)

glatt = np.clip(1 - .72 * dreck - .8 * rost - .3 * kratz, .08, 1); mads = np.zeros((N, N, 4)); mads[..., 0] = (1 - rost) * (1 - dreck); mads[..., 1] = 1 - .5 * dunkel; mads[..., 3] = glatt
Image.fromarray((mads * 255).astype('u1')).resize((1024, 1024), Image.LANCZOS).save(AUS + 'auto_maske.png')
def normal(h, stark, name, groesse):
    gy, gx = np.gradient(h); n = np.dstack((-gx * stark, gy * stark, np.ones_like(h))); n /= np.linalg.norm(n, axis=2, keepdims=True)
    Image.fromarray(((n * .5 + .5) * 255).astype('u1')).resize((groesse, groesse), Image.LANCZOS).save(AUS + name + '.png')
normal(rausch(N, N, 14, 14, 2) * 10 + rausch(N, N, 60, 60, 2) * 1.2 - rost * .9 + dreck * korn[..., 0] * 1.4, .9, 'auto_normal', 1024)

# Rad von der Seite: Reifenflanke mit Rippen, Stahlfelge mit Löchern, Nabenkappe und Muttern
R = 1024; g = (np.arange(R) + .5) / R * 2 - 1; X, Y = np.meshgrid(g, -g); r = np.hypot(X, Y); w = np.arctan2(Y, X); k1, k2 = rausch(R, R, 8, 8), rausch(R, R, 90, 90, 3)
felge = weich(.655, .645, r); hoch = np.where(r > .65, .5 + .10 * weich(.66, .72, r) - .1 * weich(.9, 1, r), 0)
for q in (.74, .80, .90): hoch = hoch + .03 * np.exp(-((r - q) / .006) ** 2)
hoch += (r > .82) * (r < .88) * .02 * (np.sin(w * 90) > .2)
schuessel = .5 - .22 * weich(.62, .54, r) + .16 * weich(.50, .36, r) - .06 * weich(.22, .18, r) + .1 * weich(.17, .13, r); schuessel += .1 * np.exp(-((r - .635) / .012) ** 2)
loch = np.zeros((R, R))
for i in range(10): a = i * np.pi / 5; loch = np.maximum(loch, weich(.062, .052, np.hypot((X - .455 * np.cos(a)), (Y - .455 * np.sin(a)))))
mutter = np.zeros((R, R))
for i in range(4): a = i * np.pi / 2 + .4; mutter = np.maximum(mutter, weich(.036, .028, np.hypot(X - .27 * np.cos(a), Y - .27 * np.sin(a))))
hoch = hoch + felge * (schuessel - .3 * loch + .06 * mutter)
c = np.full((R, R, 3), .055) * (1 + .5 * k2[..., None]); stahl = np.array([.40, .40, .39]) * (.75 + .4 * k1[..., None]); c = c + (stahl - c) * felge[..., None]
rf = np.clip(weich(.62, .8, k1 * .6 + k2 * .5) + .8 * weich(.02, .0, np.abs(r - .64)) * k2 + .5 * mutter, 0, 1) * felge; c = c + (ROST1 + (ROST2 - ROST1) * k2[..., None] - c) * rf[..., None]
staub = np.clip(.3 + .6 * weich(.35, .95, k1) + .4 * weich(.52, .62, r) * felge + .25 * weich(.94, 1, r), 0, 1) * .62; c = c + (ERDE * .8 - c) * staub[..., None]; c *= (1 - .93 * loch[..., None]); c *= (1 - .55 * np.exp(-((r - .655) / .01) ** 2))[..., None]
Image.fromarray((np.clip(c, 0, 1) * 255).astype('u1')).save(AUS + 'rad.jpg', quality=90)
m = np.zeros((R, R, 4)); m[..., 0] = felge * (1 - rf) * (1 - staub) * (1 - loch) * .8; m[..., 1] = 1 - .8 * loch; m[..., 3] = np.clip(.25 + .4 * felge - .4 * staub - .3 * rf, .05, 1); Image.fromarray((m * 255).astype('u1')).save(AUS + 'rad_maske.png'); normal(hoch * 40, .8, 'rad_normal', R)
q = np.tile(np.abs(np.sin(np.arange(256) / 256 * np.pi * 4))[None], (256, 1)) * 9; normal(q, .8, 'riffel_normal', 256)

# Alte Matratze: Streifendrell mit Steppung und Flecken, wiederholt sich nach 90 cm
Q = 512; x = np.arange(Q) / Q; streif = ((x * 18) % 1 < .22) | (np.abs((x * 18) % 1 - .42) < .03); c = np.where(streif[None, :, None], np.array([.36, .42, .52]), np.array([.72, .68, .58])) * np.ones((Q, Q, 1))
sx, sy = np.meshgrid(x, x); step = np.minimum(np.abs((sx * 4 + sy * 4) % 1 - .5), np.abs((sx * 4 - sy * 4) % 1 - .5)); c *= (1 - .35 * weich(.05, 0, step))[..., None]
fl = rausch(Q, Q, 5, 5); c = c * (1 - .45 * (weich(.55, .8, fl) + .6 * weich(.04, 0, np.abs(fl - .55))))[..., None] * np.array([1, .95, .84]); Image.fromarray((np.clip(c, 0, 1) * 255).astype('u1')).save(AUS + 'matratze.jpg', quality=90)
