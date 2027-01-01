"""Texturen für Waffen, Handschuhe, Ärmel, Einschläge und Mündungsfeuer – alles gerechnet, fester Startwert.
Aufruf: python3 unity/werkzeuge/waffen-texturen.py [lache]  →  Assets/Basis/Kampf/Texturen
Mit „lache“ entsteht nur die Blutlache, alle anderen Bilder bleiben unberührt"""
import os
import sys
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt, gaussian_filter
from scipy.spatial import cKDTree

ZIEL = os.path.join(os.path.dirname(__file__), '../GameCreationHub/Assets/Basis/Kampf/Texturen')
os.makedirs(ZIEL, exist_ok=True)
r = np.random.default_rng(11)


def stufe(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def rauschen(n, fx, fy=None, oktaven=4, rau=.5):
    """Kachelbares Rauschen −1…1: gefiltertes weißes Rauschen im Frequenzraum"""
    fy = fy or fx
    aus = np.zeros((n, n))
    k = 1.
    for _ in range(oktaven):
        u, v = np.meshgrid(np.fft.fftfreq(n) * n, np.fft.fftfreq(n) * n)
        d = np.sqrt((u / fx) ** 2 + (v / fy) ** 2)
        f = np.fft.fft2(r.standard_normal((n, n))) * np.exp(-((d - 1) * 1.6) ** 2)
        g = np.real(np.fft.ifft2(f))
        aus += k * g / g.std()
        k *= rau
        fx *= 2
        fy *= 2
    return aus / aus.std() / 2.5


def speichere(name, a, **k):
    a = np.clip(a, 0, 1)
    Image.fromarray((a * 255 + .5).astype('uint8')).save(os.path.join(ZIEL, name), **k)


def normal(name, h, staerke, rand=True):
    """Höhe → Normalenkarte (OpenGL, Y nach oben)"""
    if rand:
        dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * staerke
        dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * staerke
    else:
        dy, dx = np.gradient(h)
        dx, dy = dx * 2 * staerke, dy * 2 * staerke
    l = np.sqrt(dx * dx + dy * dy + 1)
    speichere(name, np.dstack([.5 - dx / l / 2, .5 + dy / l / 2, .5 + .5 / l]), optimize=True)


# ---------- Blutlache unter einem Liegenden ----------
def lache():
    """Zusammengelaufene Pfütze: Zungen und Buchten, am Rand hochgewölbt, dort dünner und röter. Eigener Startwert, darum bleibt alles andere gleich"""
    w, g = np.random.default_rng(41), 512
    v, u = (np.mgrid[0:g, 0:g] + .5) / g * 2 - 1

    def wolke(f, oktaven):  # weiches Rauschen −1…1, nicht kachelbar
        s = np.zeros((g, g))
        for o in range(oktaven):
            k = gaussian_filter(w.standard_normal((g, g)), g / (f * 2 ** o) / 2.2, mode='reflect')
            s += (k - k.mean()) / k.std() * .5 ** o
        return s / s.std() / 2.2

    x, y = u, v
    u, v = u + wolke(3, 4) * .11, v + wolke(3, 4) * .11
    # mehrere Tropfen, die ineinanderlaufen
    feld = np.exp(-(u ** 2 + (v * 1.05) ** 2) / .30) * 1.5
    for k in range(15):
        a, l, b = (k + w.uniform(0, .9)) / 15 * 2 * np.pi, w.uniform(.45, .74), w.uniform(.09, .20)
        feld += np.exp(-((u - np.cos(a) * l) ** 2 + (v - np.sin(a) * l) ** 2) / b ** 2) * w.uniform(.45, 1)
    feld += wolke(8, 4) * .10
    q = np.hypot(x, y)
    feld *= 1 - stufe(.70, 1.02, q)
    innen = feld > .42
    tief = distance_transform_edt(innen) / g * 2  # Abstand zum Rand
    dick = 1 - np.exp(-tief / .045)
    al = gaussian_filter(innen.astype(float), 1.1) * (.80 + .20 * dick) * (1 - stufe(.96, .99, q))
    c = np.array([.150, .010, .008]) * (1 - dick[..., None]) + np.array([.080, .006, .005]) * dick[..., None]
    c *= (1 + wolke(6, 3) * .10)[..., None]
    speichere('loch_lache.png', np.dstack([c, al]), optimize=True)
    # Oberflächenspannung: Rand gewölbt, innen glatt wie ein Spiegel
    normal('loch_lache_normal.png', gaussian_filter(1 - np.exp(-tief / .022), 1.4), 2.2, rand=False)


if sys.argv[1:] == ['lache']:
    lache()
    sys.exit()

# ---------- Stoffe der Waffe ----------
n = 512
grob, fein = rauschen(n, 5), rauschen(n, 40, oktaven=3)
kratzer = Image.new('L', (n * 2, n * 2), 0)
z = ImageDraw.Draw(kratzer)
for _ in range(260):
    x, y = r.uniform(0, n * 2, 2)
    w, l = r.normal(0, .5) + (r.random() < .25) * 1.4, r.uniform(8, 90)
    for ox in (-n * 2, 0, n * 2):
        z.line([x + ox, y, x + ox + np.cos(w) * l, y + np.sin(w) * l], fill=int(r.uniform(60, 255)), width=1 + (r.random() < .15))
kratzer = np.asarray(kratzer.resize((n, n), Image.LANCZOS)) / 255.
# R = wo Kanten blank gescheuert sind (mal Eckenfarbe), G = wo Dreck in den Fugen sitzt, B = freie Kratzer
kante = np.clip(stufe(-.35, .35, grob + fein * .55) * .9 + kratzer * .5, 0, 1)
dreck = np.clip(.55 + grob * .4 + fein * .3, 0, 1)
speichere('abnutzung.png', np.dstack([kante, dreck, kratzer, np.ones((n, n))]), optimize=True)
# Farbe: feine Flecken und Kratzer, wird mit dem Grundton malgenommen (um 0,8)
fleck = np.clip(.80 + grob * .07 + fein * .06 + kratzer * .16, 0, 1)
speichere('lack.jpg', np.dstack([fleck, fleck * .995, fleck * .98]), quality=92)
# Maske für HDRP: Metall 1, Schatten 1, –, Glätte (Finger und Öl machen Flecken)
speichere('lack_maske.png', np.dstack([np.ones((n, n)), np.ones((n, n)), np.zeros((n, n)), np.clip(.62 + grob * .22 - fein * .12 + kratzer * .2, 0, 1)]), optimize=True)
normal('lack_normal.png', fein * .25 - kratzer * .8, 1.2)
normal('korn_normal.png', rauschen(n, 90, oktaven=2), 1.1)

# Gewebe (Ripstop) für Ärmel, Handschuh, Klebeband: Fäden über Kreuz, jede achte Reihe dicker
y, x = np.mgrid[0:n, 0:n] / n
fx, fy = x * 64, y * 64
kette, schuss = np.abs(np.sin(np.pi * fx)), np.abs(np.sin(np.pi * fy))
oben = (np.floor(fx) + np.floor(fy)) % 2
gewebe = np.where(oben > 0, kette * (.75 + .25 * schuss), schuss * (.75 + .25 * kette)) + ((np.floor(fx) % 8 == 0) | (np.floor(fy) % 8 == 0)) * .35
normal('gewebe_normal.png', gewebe + rauschen(n, 7) * .5, .9)
speichere('gewebe_maske.png', np.dstack([np.zeros((n, n)), np.clip(.72 + gewebe * .22, 0, 1), np.zeros((n, n)), np.clip(.18 + rauschen(n, 6) * .1 + gewebe * .06, 0, 1)]), optimize=True)
abrieb = np.clip(.80 + rauschen(n, 6) * .10 + gewebe * .06 + rauschen(n, 60, oktaven=2) * .05, 0, 1)
speichere('stoff.jpg', np.dstack([abrieb, abrieb * .985, abrieb * .95]), quality=92)

# Leder: kleine Zellen, Falten
p = r.random((900, 2)) * n
p = np.vstack([p + [ox, oy] for ox in (-n, 0, n) for oy in (-n, 0, n)])
gy, gx = np.mgrid[0:n, 0:n]
d, _ = cKDTree(p).query(np.dstack([gx, gy]).reshape(-1, 2), k=2)
zelle = np.clip((d[:, 1] - d[:, 0]).reshape(n, n) / 7, 0, 1)
normal('leder_normal.png', zelle ** .5 + rauschen(n, 8) * .5, 1.3)
ton = np.clip(.62 + zelle * .22 + rauschen(n, 5) * .12, 0, 1)
speichere('leder.jpg', np.dstack([ton, ton * .97, ton * .92]), quality=92)

# Tarnstoff der Kesselwehr: vier Farben, harte Kanten, große liegende Flecken, eine Kachel = 30 cm
N = 1024
hexf = lambda h: np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)]) / 255
farben = [hexf(h) for h in ('6b6b4e', '444b33', '4a3a2a', '23241d')]
kanten = lambda: rauschen(N, 42, oktaven=3) * .16
bild = np.ones((N, N, 3)) * farben[0]
for f, (fx_, fy_, ab) in zip(farben[1:], [(3, 5, .02), (4, 7, .42), (6, 10, .78)]):
    maske = stufe(ab - .02, ab + .02, rauschen(N, fx_, fy_, 2, .35) + kanten())[..., None]
    bild = bild * (1 - maske) + f * maske
faden = np.tile(gewebe, (2, 2))
bild *= np.clip(.86 + faden * .14 + rauschen(N, 5) * .07, .5, 1.2)[..., None]
bild = bild * .93 + np.array([.42, .38, .30]) * .07 * (1 + rauschen(N, 9)[..., None])  # Staub
speichere('tarn.jpg', bild, quality=93)

# ---------- Einschläge ----------
M = 256


def wellen(anzahl, f0, f1):
    w = [(round(r.uniform(f0, f1)), r.uniform(0, 6.28), r.uniform(.4, 1)) for _ in range(anzahl)]
    return lambda a: sum(np.sin(a * f + p) * k for f, p, k in w) / anzahl


def loch(art):
    v, u = (np.mgrid[0:M, 0:M] + .5) / M * 2 - 1
    q, a, k = np.hypot(u, v), np.arctan2(v, u), r.random((M, M))
    kk = gaussian_filter(k, 1.6)
    kk = (kk - kk.mean()) / kk.std() * .5
    w1, w2, w3 = wellen(9, 2, 23), wellen(6, 3, 17), wellen(5, 2, 9)
    c = np.zeros((M, M, 3))
    if art in ('putz', 'ziegel', 'asphalt'):
        R1, R2 = .13 + w2(a) * .05, {'putz': .52, 'ziegel': .42, 'asphalt': .34}[art] + w1(a) * .26
        innen, bruch = 1 - stufe(R1 * .7, R1 * 1.3, q), 1 - stufe(R2 * .92, R2 * 1.03, q)
        hof = (1 - stufe(R2, .97, q)) * .45
        tief = 1 - q / np.maximum(R2, .01)
        grund = {'putz': (.66, .62, .55), 'ziegel': (.55, .27, .18), 'asphalt': (.36, .35, .34)}[art]
        h = -innen * 1.2 - bruch * (.65 * tief + .3 + kk * .16)
        hell = (.95 + kk * .22) * (.55 + .45 * stufe(R1, R2, q))
        for i in range(3):
            c[..., i] = grund[i] * hell * (1 - innen) + .025 * innen
        if art == 'putz':  # unter dem Putz kommt der Ziegel zum Vorschein
            t = (stufe(.25, .45, tief) * (1 - innen))[..., None] * .7
            c = c * (1 - t) + np.array([.45, .24, .17]) * hell[..., None] * t
        al = np.maximum(np.maximum(innen, bruch * .98), hof)
        c = np.where((al <= hof + 1e-6)[..., None], np.array([.30, .27, .24]) if art != 'asphalt' else np.array([.5, .48, .45]), c)
    elif art == 'metall':
        R1, R2 = .24 + w2(a) * .025, .44 + w1(a) * .16
        innen, rand = 1 - stufe(R1 * .9, R1 * 1.06, q), 1 - stufe(R2 * .94, R2 * 1.03, q)
        hof = (1 - stufe(R2, .85, q)) * .35
        blank = .62 + kk * .12 + np.sin(a * 27) * .07
        for i, g in enumerate((1, 1, 1.03)):
            c[..., i] = np.where(rand > .5, blank * g, .10) * (1 - innen) + .012 * innen
        al, h = np.maximum(np.maximum(innen, rand), hof), -innen + rand * .5 * np.exp(-((q - R1 * 1.25) / .07) ** 2)
    elif art == 'holz':
        e, faser = np.hypot(u * .5, v * 1.6), np.sin(v * 60 + np.sin(u * 5) * 1.2)
        R1, R2 = .17 + w3(a) * .04, .42 + faser * .16 + w1(a) * .1
        innen, bruch = 1 - stufe(R1 * .85, R1 * 1.2, e), 1 - stufe(R2 * .92, R2 * 1.04, e)
        g = .6 + faser * .13 + kk * .14
        for i, f in enumerate((1.12, .84, .55)):
            c[..., i] = g * f * (1 - innen) + .03 * innen
        al, h = np.maximum(innen, bruch * .96), -innen - bruch * (.35 + faser * .25)
    elif art == 'glas':
        riss = np.zeros((M, M))
        for i in range(13):
            w, l = (i + r.random() * .8) / 13 * 2 * np.pi - np.pi, r.uniform(.45, 1)
            d = np.abs((a - w + np.sin(q * 9 + w * 3) * .07 + np.pi) % (2 * np.pi) - np.pi) * q
            riss = np.maximum(riss, (q < l) * (1 - stufe(.004, .018, d)) * (1 - q / l * .6))
        for R in (.26, .45, .66):
            riss = np.maximum(riss, (1 - stufe(.003, .016, np.abs(q - R - w2(a) * .06))) * .6 * (np.sin(a * 7 + R * 20) > -.1))
        innen, matt = 1 - stufe(.06, .09, q), (1 - stufe(.09, .24 + w1(a) * .06, q)) * .85
        c[:] = np.array([.86, .93, .95])
        c *= (1 - innen * .98)[..., None]
        al, h = np.maximum(np.maximum(innen, matt), riss * .9), -innen * .3 - riss * .3
    elif art == 'blut':
        R1 = .30 + w1(a) * .24
        al = (1 - stufe(R1 * .85, R1 * 1.05, q)) * .95
        for _ in range(42):  # Spritzer nach außen
            w, l, s = r.uniform(0, 6.28), r.uniform(.3, .9), r.uniform(.008, .035)
            du, dv = u - np.cos(w) * l, v - np.sin(w) * l
            laengs, quer = du * np.cos(w) + dv * np.sin(w), -du * np.sin(w) + dv * np.cos(w)
            al = np.maximum(al, .9 * (1 - stufe(.8, 1.1, np.hypot(laengs / (s * 2.4), quer / s))))
        c[:] = np.array([.17, .012, .010])
        c *= (.8 + kk * .3)[..., None]
        h = al * .3
    al = al * (1 - stufe(.90, .99, q))
    speichere(f'loch_{art}.png', np.dstack([c, al]), optimize=True)
    normal(f'loch_{art}_normal.png', gaussian_filter(h, .8), 5, rand=False)


for art in ('putz', 'ziegel', 'asphalt', 'metall', 'holz', 'glas', 'blut'):
    loch(art)
lache()

# ---------- Mündungsfeuer (nur Helligkeit, die Farbe macht der Shader) ----------
v, u = (np.mgrid[0:M, 0:M] + .5) / M * 2 - 1
q, a = np.hypot(u, v), np.arctan2(v, u)
rau = rauschen(M, 9, oktaven=4)
k = np.zeros((M, M))
for i in range(11):
    w, l, b = (i + r.random() * .7) / 11 * 2 * np.pi, r.uniform(.45, .98), r.uniform(.10, .26)
    d = np.abs((a - w + rau * .10 * q + np.pi) % (2 * np.pi) - np.pi)
    s = b * np.clip(1 - q / l, 1e-4, 1)
    k += np.clip(1 - d * (.35 + q) / s, 0, 1) ** 1.8 * np.clip(1 - q / l, 0, 1) ** 1.4
k += np.exp(-q * q * 26) * 1.6 + np.exp(-q * q * 7) * .25 * np.clip(1 - q, 0, 1)
stern = np.clip(k * (1 + rau * .25), 0, 1.6) / 1.6
t = (1 + u) / 2
breite = .5 * np.sin(np.minimum(1, t * 2.4 + .18) * np.pi / 2) * (1 - t) ** .7
zunge = np.clip(1 - np.abs(v + rau * .14 * t) / np.maximum(.02, breite * (1 + rau * .5)), 0, 1) ** 1.2 * (1 - t) ** .8 * 1.2
rand = np.clip(1 - np.maximum(np.abs(u), np.abs(v)) ** 8, 0, 1)
schein = np.clip(1 - q, 0, 1) ** 2.4
speichere('blitz.png', np.dstack([stern * rand, np.clip(zunge * rand, 0, 1), schein]), optimize=True)

# Zeichen der Kesselwehr: Pinselstriche wie im Browser, Deckung im Alphakanal
b = Image.new('L', (512, 512), 0)
z = ImageDraw.Draw(b)
for zug in ([(12, 66), (62, 18), (114, 62)], [(24, 92), (56, 88)], [(70, 100), (106, 95)], [(57, 74), (70, 112)]):
    z.line([(x * 4, y * 4) for x, y in zug], fill=255, width=60, joint='curve')
for x, y, l in ((30, 98, 14), (88, 102, 18), (40, 46, 12)):
    z.rectangle([x * 4, y * 4, x * 4 + 12, (y + l) * 4], fill=255)
for _ in range(420):
    x, y = r.uniform(0, 512, 2)
    z.rectangle([x, y, x + r.uniform(4, 24), y + r.uniform(1, 6)], fill=0)
al = np.asarray(b.resize((256, 256), Image.LANCZOS)) / 255.
speichere('zeichen.png', np.dstack([np.full((256, 256), .82), np.full((256, 256), .78), np.full((256, 256), .68), al]), optimize=True)
