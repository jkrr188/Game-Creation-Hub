"""Bilder der Erde für Meridian, siehe erde.py. Alles Plattkarte, linke Kante = Schnitt bei -169,5 Grad."""
import os, sys, urllib.request
import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree
from PIL import Image, ImageDraw, ImageFont
import erde as E

B, H = 8192, 4096
rng = np.random.default_rng(26)
SCHRIFT = {'kursiv': 'librecaslontext/LibreCaslonText-Italic%5Bwght%5D.ttf', 'jost': 'jost/Jost%5Bwght%5D.ttf'}


def schrift(name, gross):
    p = os.path.join(E.GEO, 'schrift', os.path.basename(SCHRIFT[name]))
    if not os.path.exists(p):
        os.makedirs(os.path.dirname(p), exist_ok=True); urllib.request.urlretrieve('https://raw.githubusercontent.com/google/fonts/main/ofl/' + SCHRIFT[name], p)
    return ImageFont.truetype(p, gross)


def sichere(a, name, q=92):
    ziel = os.path.join(E.SPIEL, 'Texturen', 'erde'); os.makedirs(ziel, exist_ok=True); p = os.path.join(ziel, name)
    Image.fromarray(np.clip(a * 255 + 0.5, 0, 255).astype(np.uint8)).save(p, quality=q, subsampling=0); print(name, os.path.getsize(p) // 1024, 'KB')


def px(lon, lat): return ((np.asarray(lon) - E.SCHNITT) % 360) / 360 * B, (90 - np.asarray(lat)) / 180 * H


def rauschen(b, h, zellen, keim):
    r = np.random.default_rng(keim).random((max(2, zellen // 2), zellen)).astype(np.float32)
    return ndimage.zoom(np.pad(r, ((1, 1), (2, 2)), mode='wrap'), (h / (zellen // 2), b / zellen), order=1, mode='grid-wrap')[int(h / (zellen // 2)):][:h, int(2 * b / zellen):][:, :b]


def bilder():
    dem = E.netzgitter(B, H).astype(np.float32); land_h = np.maximum(dem, 0); lat = (90 - (np.arange(H) + 0.5) * 180 / H).astype(np.float32); cosb = np.maximum(np.cos(lat * E.GRAD), 0.08)[:, None]
    m_px = 40030000 / B
    dx = (np.roll(land_h, -1, 1) - np.roll(land_h, 1, 1)) / (2 * m_px * cosb); dy = (np.roll(land_h, 1, 0) - np.roll(land_h, -1, 0)) / (2 * m_px); dy[0] = dy[-1] = 0
    sued = np.clip((lat + 60) / 4 + 1, 0.25, 1)[:, None]; dx *= sued; dy *= sued
    # Normalen: Berge stark überhöht, flaches Land bleibt nicht leer
    k = 46; nx, ny = -dx * k, -dy * k; st = np.sqrt(nx * nx + ny * ny); st2 = st / (1 + st * 0.55); f = st2 / (st + 1e-6); nx *= f; ny *= f
    l = np.sqrt(nx * nx + ny * ny + 1); sichere(np.stack([nx / l * .5 + .5, ny / l * .5 + .5, 1 / l * .5 + .5], -1), 'land_normal.jpg', 93)
    # Farbe des Landes: hell, damit die Farbe des Besitzers sauber darüber liegt
    schraeg = np.clip((-nx * 0.7 + ny * 0.7), -1.4, 1.4); licht = 0.86 + 0.20 * schraeg / (1 + np.abs(schraeg) * 0.6)
    fein = ndimage.gaussian_filter(land_h, 14, mode=('nearest', 'wrap')); tal = np.clip((fein - land_h) / 900, -1, 1); licht -= 0.10 * np.clip(tal, 0, 1); licht += 0.06 * np.clip(-tal, 0, 1)
    hoch = np.clip(land_h / 4500, 0, 1) ** 0.7; korn = rng.standard_normal((H, B)).astype(np.float32); korn = ndimage.gaussian_filter(korn, 0.8) * 1.6
    wolkig = rauschen(B, H, 96, 1) * .5 + rauschen(B, H, 256, 2) * .3 + rauschen(B, H, 640, 3) * .2 - .5
    licht = licht + 0.012 * korn + 0.07 * wolkig - 0.05 * hoch
    warm = np.stack([licht * (1.0 + .02 * hoch), licht * (0.985 - .01 * hoch), licht * (0.955 - .05 * hoch)], -1); sichere(warm, 'land_farbe.jpg', 91); del warm, licht, fein, schraeg, nx, ny, dx, dy
    # ---------- Meer ----------
    daten = lade(); pkt = np.vstack([np.c_[u[:, 0], u[:, 1]] for d in daten for u in d['umr']]); baum = cKDTree(E.kugel(pkt[:, 0], pkt[:, 1]))
    b2, h2 = 2048, 1024; lo = E.SCHNITT + (np.arange(b2) + .5) * 360 / b2; la = 90 - (np.arange(h2) + .5) * 180 / h2; LO, LA = np.meshgrid(lo, la)
    d, _ = baum.query(E.kugel(LO, LA).reshape(-1, 3), workers=4, distance_upper_bound=0.4); d = np.minimum(np.degrees(d.reshape(h2, b2)), 25).astype(np.float32)
    kueste = np.clip(ndimage.zoom(np.pad(d, 2, mode='wrap'), 4, order=1)[8:8 + H, 8:8 + B], 0, 25)
    tief = np.clip(-dem / 6500, 0, 1); tief = ndimage.gaussian_filter(tief, 2.2, mode=('nearest', 'wrap')); relief = tief - ndimage.gaussian_filter(tief, 10, mode=('nearest', 'wrap'))
    flach, mittel, unten = np.array([.115, .42, .45]), np.array([.035, .235, .30]), np.array([.012, .105, .165])
    t = tief[..., None]; meer = np.where(t < .35, flach + (mittel - flach) * (t / .35), mittel + (unten - mittel) * ((t - .35) / .65)).astype(np.float32)
    meer *= (1 - 1.1 * np.clip(relief, -.25, .25))[..., None]; meer *= (1 + 0.10 * wolkig)[..., None]
    # Tiefenlinien und Küstensaum wie in einem gestochenen Atlas
    for z in (1000, 3000, 5000):
        s = ndimage.gaussian_filter(-dem, 3, mode=('nearest', 'wrap')); g = np.hypot(np.gradient(s, axis=0), np.gradient(s, axis=1)) + 2; meer += (np.exp(-((s - z) / g / 0.9) ** 2) * 0.022)[..., None]
    for i, w in enumerate((0.55, 1.05, 1.65, 2.4, 3.3)): meer += (np.exp(-((kueste - w) / 0.045) ** 2) * (0.17 - i * 0.03))[..., None] * np.array([.75, 1, .95])
    meer += (np.exp(-kueste / 0.9) * 0.10)[..., None] * np.array([.6, 1, .95])
    gold = np.array([.86, .74, .48], np.float32); linie = Image.new('L', (B, H), 0); z = ImageDraw.Draw(linie)
    for g in range(-165, 195, 15): x = px(g, 0)[0]; z.line([(x, px(0, 84)[1]), (x, px(0, -84)[1])], fill=70, width=3)
    for b in range(-75, 90, 15): y = px(0, b)[1]; z.line([(0, y), (B, y)], fill=62 if b else 150, width=3 if b else 5)
    for b in (23.44, -23.44, 66.56, -66.56):
        y = px(0, b)[1]
        for x in range(0, B, 48): z.line([(x, y), (x + 26, y)], fill=110, width=3)
    for g in np.arange(E.SCHNITT + .5, 190, 1):
        x = px(g, 0)[0]; y = px(0, 0)[1]; z.line([(x, y - (14 if round(g) % 5 == 0 else 7)), (x, y)], fill=120, width=3)
    # Schrift: quer gestreckt, damit sie auf der Kugel richtig aussieht
    def text(lon, lat_, zeilen, gross, sperr=0.12, hell=235, art='kursiv', dreh=0):
        f = schrift(art, gross); dicht = 1 / max(.3, np.cos(lat_ * E.GRAD)); b_ = Image.new('L', (int(max(sum(f.getlength(c) + gross * sperr for c in s) for s in zeilen)) + 60, int(gross * 1.35 * len(zeilen)) + 60), 0); zz = ImageDraw.Draw(b_)
        for i, s in enumerate(zeilen):
            x = (b_.width - sum(f.getlength(c) + gross * sperr for c in s)) / 2
            for c in s: zz.text((x, 20 + i * gross * 1.3), c, font=f, fill=hell); x += f.getlength(c) + gross * sperr
        if dreh: b_ = b_.rotate(dreh, expand=True, resample=Image.BICUBIC)
        b_ = b_.resize((int(b_.width * dicht), b_.height), Image.LANCZOS); X, Y = px(lon, lat_); X, Y = int(X - b_.width / 2), int(Y - b_.height / 2)
        a = np.asarray(linie).copy(); u = np.asarray(b_)
        for y in range(u.shape[0]):
            if 0 <= Y + y < H: idx = (X + np.arange(u.shape[1])) % B; a[Y + y, idx] = np.maximum(a[Y + y, idx] * (1 - (u[y] > 0) * 0.0), u[y])
        linie.paste(Image.fromarray(a)); 
    text(-143, 27, ['Pazifischer', 'Ozean'], 150, .16); text(-118, -30, ['Südpazifik'], 130, .3); text(-42, 28, ['Atlantischer', 'Ozean'], 120, .2); text(-16, -28, ['Südatlantik'], 105, .24)
    text(78, -14, ['Indischer', 'Ozean'], 125, .22); text(165, 18, ['Philippinensee'], 60, .12); text(158, 32, ['Nordpazifik'], 95, .22); text(15, -57, ['Südliches Eismeer'], 74, .18); text(-125, -60, ['Südliches Eismeer'], 74, .18); text(112, -52, ['Südliches Eismeer'], 74, .18)
    text(152, 78, ['Nordpolarmeer'], 58, .12); text(-140, 77, ['Beaufortsee'], 46, .06); text(5, 70, ['Nordmeer'], 48, .12); text(66, 13, ['Arabisches', 'Meer'], 52, .1); text(88, 13, ['Golf von', 'Bengalen'], 48, .1)
    text(-85, 60, ['Hudson-', 'Bai'], 42, .08); text(-90, 25, ['Golf von', 'Mexiko'], 44, .08); text(18, 34.4, ['Mittelmeer'], 34, .08); text(114, 14, ['Süd-', 'chine-', 'sisches', 'Meer'], 30, .05); text(160, -38, ['Tasmansee'], 58, .15); text(3.2, 56.5, ['Nordsee'], 26, .05); text(57, 74, ['Barentssee'], 44, .1)
    # Windrosen
    for lon, lat_, r in ((-150, -8, 330), (62, -40, 230), (-28, 5, 0)):
        if not r: continue
        X, Y = px(lon, lat_); q = 1 / np.cos(lat_ * E.GRAD)
        for i in range(16):
            w = i * np.pi / 8; l_ = r * (1 if i % 4 == 0 else .66 if i % 2 == 0 else .42); n = lambda a, rr: (X + np.sin(a) * rr * q, Y - np.cos(a) * rr); s_ = r * .13
            z.polygon([n(w, l_), n(w + .39, s_), (X, Y)], fill=150 if i % 2 == 0 else 90); z.polygon([n(w, l_), n(w - .39, s_), (X, Y)], outline=130, fill=40)
        for rr in (.72, .76): z.ellipse([X - r * rr * q, Y - r * rr, X + r * rr * q, Y + r * rr], outline=120, width=3)
    li = np.asarray(linie).astype(np.float32)[..., None] / 255; meer = meer * (1 - li * .72) + gold * li * .72; meer += (0.006 * korn)[..., None]; sichere(meer, 'meer_farbe.jpg', 91)
    # ---------- Stadtlichter ----------
    b3, h3 = 4096, 2048; nacht = np.zeros((h3, b3), np.float32)
    orte = [(f['geometry']['coordinates'], f['properties'].get('pop_max') or f['properties'].get('POP_MAX') or 1000) for f in E.geojson('ne_10m_populated_places')]
    for (lon, lat_), pop in orte:
        x, y = int(((lon - E.SCHNITT) % 360) / 360 * b3) % b3, min(h3 - 1, int((90 - lat_) / 180 * h3)); p = (max(pop, 5000) / 1e6) ** 0.62
        n = int(6 + 26 * p); q = 1 / max(.25, np.cos(lat_ * E.GRAD)); s = 1.6 + 3.2 * p ** .5
        X = (x + rng.standard_normal(n) * s * q).astype(int) % b3; Y = np.clip(y + rng.standard_normal(n) * s, 0, h3 - 1).astype(int); np.add.at(nacht, (Y, X), rng.random(n) ** 2 * (0.5 + .5 * min(p, 3)) * 1.6); nacht[y, x] += 1.2 * min(3, p + .3)
    maske = ndimage.zoom(np.pad((d > 0).astype(np.float32), 0), 2, order=0); schein = ndimage.gaussian_filter(nacht, 5, mode=('nearest', 'wrap')) * 4 + ndimage.gaussian_filter(nacht, 1.1, mode=('nearest', 'wrap')) * 2.4 + nacht * .8
    sichere(1 - np.exp(-schein * .9), 'staedte.jpg', 90)


def lade():
    """erde.bytes wieder einlesen (Test für das Format, das auch das Spiel liest)."""
    import struct
    b = open(os.path.join(E.SPIEL, 'Resources', 'Meridian', 'erde.bytes'), 'rb').read(); i = 8; assert b[:4] == b'MER1'; n = struct.unpack_from('<i', b, 4)[0]; out = []
    def z():
        nonlocal i; v = struct.unpack_from('<i', b, i)[0]; i += 4; return v
    def fl(k, breit):
        nonlocal i; a = np.frombuffer(b, '<f4', k * breit, i).reshape(k, breit); i += k * breit * 4; return a
    for _ in range(n):
        d = dict(kopf=fl(1, 3)[0]); d['plaetze'] = fl(z(), 2); d['umr'] = [fl(z(), 2) for _ in range(z())]; d['p'] = fl(z(), 5); k = z(); d['f'] = np.frombuffer(b, '<u2', k, i).reshape(-1, 3); i += k * 2; out.append(d)
    lade.see = []
    for _ in range(z()): a, e, k = z(), z(), z(); lade.see.append((a, e, fl(k, 2)))
    assert i == len(b), (i, len(b)); return out
