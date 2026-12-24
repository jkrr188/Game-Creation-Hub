#!/usr/bin/env python3
"""Texturen für Motocross: Helm (CC-BY-Modell „Motocross Helmet (Final)“ von Sharpsterman, Markenaufkleber entfernt, umgefärbt), Trikot, Zielbanner.
Aufruf: python3 unity/werkzeuge/motocross-texturen.py [helm-original.glb]  (Original von Sketchfab nur nötig, um den Helm neu zu erzeugen)"""
import io, json, struct, sys, pathlib
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
O = pathlib.Path(__file__).resolve().parents[2] / 'unity/GameCreationHub/Assets/Spiele/motocross'; T = O / 'Texturen'; T.mkdir(exist_ok=True)
def schrift(g): return ImageFont.truetype(next(p for p in ('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', '/usr/share/fonts/truetype/ubuntu/UbuntuSans-Italic[wdth,wght].ttf') if pathlib.Path(p).exists()), g)
BLAU, OCKER, HELL, DUNKEL = (18, 62, 150), (245, 178, 24), (232, 234, 236), (20, 22, 27)

def helm(quelle):
    b = open(quelle, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; g = json.loads(b[20:20 + n]); B = b[28 + n:]; bild = lambda i: Image.open(io.BytesIO(B[g['bufferViews'][g['images'][i]['bufferView']].get('byteOffset', 0):][:g['bufferViews'][g['images'][i]['bufferView']]['byteLength']])).convert('RGB')
    f = bild(0); d = ImageDraw.Draw(f); k = f.width / 900
    for x0, y0, x1, y1 in ((45, 745, 112, 822), (82, 730, 152, 782), (140, 684, 194, 752), (446, 680, 504, 738), (494, 710, 544, 760), (526, 730, 582, 784)):  # Markenaufkleber übermalen
        d.rectangle([x0 * k, y0 * k, x1 * k, y1 * k], fill=(14, 28, 38))
    a = np.asarray(f).astype(float); r, gg, bl = a[..., 0], a[..., 1], a[..., 2]; hell = a.max(-1); gelb = (gg > 90) & (gg > bl * 1.8); blau = (bl > r * 1.35) & ~gelb & (hell < 110); o = a * 1.15
    o[gelb] = np.array(OCKER) * (hell[gelb, None] / 140).clip(.35, 1.1); o[blau] = np.array(BLAU) * (.75 + (hell[blau, None] - 30) / 70).clip(.45, 1.25)
    Image.fromarray(o.clip(0, 255).astype(np.uint8)).save(T / 'helm_farbe.jpg', quality=92); bild(2).save(T / 'helm_normal.jpg', quality=93); q = np.asarray(bild(1)); Image.fromarray(np.dstack([q[..., 2] * 0, q[..., 0] * 0 + 255, q[..., 0] * 0, 255 - (q[..., 1] * .55).astype(np.uint8)])).save(T / 'helm_maske.png')
    # Modell ohne Bilder ablegen
    benutzt = sorted({v for a in g['accessors'] for v in [a['bufferView']]}); D = bytearray(); neu = {}
    for i in benutzt:
        v = g['bufferViews'][i]; neu[i] = len(neu); s = B[v.get('byteOffset', 0):][:v['byteLength']]; v['byteOffset'] = len(D); D += s + b'\0' * (-len(s) % 4)
    g['bufferViews'] = [g['bufferViews'][i] for i in benutzt]
    for x in g['accessors']: x['bufferView'] = neu[x['bufferView']]
    for x in ('images', 'textures', 'samplers'): g.pop(x, None)
    g['materials'] = [dict(name='helm')]; g['buffers'] = [dict(byteLength=len(D))]; j = json.dumps(g).encode(); j += b' ' * (-len(j) % 4)
    (O / 'CCBY/helm.glb').write_bytes(struct.pack('<4sIIII', b'glTF', 2, 28 + len(j) + len(D), len(j), 0x4E4F534A) + j + struct.pack('<II', len(D), 0x004E4942) + bytes(D))

def trikot():  # u = Winkel (0,25 = vorn, 0,75 = hinten), v = Höhe (oben im Bild = Hals)
    G = 1024; i = Image.new('RGB', (G, G), BLAU); d = ImageDraw.Draw(i)
    for m in (256, 768, -256, 1280): d.polygon([(m - 256, 700), (m, 560), (m + 256, 700), (m + 256, 1024), (m - 256, 1024)], fill=DUNKEL); d.line([(m - 256, 700), (m, 560), (m + 256, 700)], fill=OCKER, width=34); d.line([(m - 256, 650), (m, 510), (m + 256, 650)], fill=HELL, width=12)
    d.rectangle([0, 0, G, 60], fill=OCKER)
    for m, g, y in ((256, 190, 330), (768, 400, 330)):
        t = Image.new('L', (520, 520)); q = ImageDraw.Draw(t); q.text((260, 260), '7', font=schrift(g), fill=255, anchor='mm'); i.paste(DUNKEL, (m - 260, y - 260), t.filter(ImageFilter.MaxFilter(15))); i.paste(HELL, (m - 260, y - 260), t)
    i.save(T / 'trikot.jpg', quality=92)
    i = Image.new('RGB', (512, 512), BLAU); d = ImageDraw.Draw(i); d.rectangle([0, 330, 512, 360], fill=OCKER); d.rectangle([0, 360, 512, 512], fill=DUNKEL); d.rectangle([200, 0, 312, 330], fill=(24, 74, 172)); i.save(T / 'aermel.jpg', quality=92)
    i = Image.new('RGB', (512, 512), DUNKEL); d = ImageDraw.Draw(i); d.polygon([(330, 0), (450, 0), (430, 512), (350, 512)], fill=BLAU); d.polygon([(62, 0), (182, 0), (162, 512), (82, 512)], fill=BLAU); d.rectangle([0, 60, 512, 78], fill=OCKER); i.save(T / 'hose.jpg', quality=92)

def banner():
    i = Image.new('RGB', (2048, 256), DUNKEL); d = ImageDraw.Draw(i); d.rectangle([0, 0, 2048, 22], fill=OCKER); d.rectangle([0, 234, 2048, 256], fill=OCKER); d.text((1024, 128), 'START  ·  ZIEL', font=schrift(150), fill=HELL, anchor='mm')
    for x in (0, 1): 
        for a in range(8):
            for b in range(5): d.rectangle([x * 1744 + a * 38, 24 + b * 42, x * 1744 + a * 38 + 38, 66 + b * 42], fill=HELL if (a + b) % 2 else DUNKEL)
    i.save(T / 'banner.jpg', quality=92)
def banden():  # vier Motive untereinander, je 3 × 0,8 m
    H = 546; i = Image.new('RGB', (2048, 4 * H)); d = ImageDraw.Draw(i)
    for k, (t, g, s, z) in enumerate((('GAME CREATION HUB', BLAU, HELL, OCKER), ('VOLLGAS', OCKER, DUNKEL, BLAU), ('MOTOCROSS', DUNKEL, OCKER, HELL), ('HOLESHOT', HELL, BLAU, OCKER))):
        y = k * H; d.rectangle([0, y, 2048, y + H], fill=g); d.polygon([(0, y + H), (150, y), (230, y), (80, y + H)], fill=z); d.polygon([(1818, y + H), (1968, y), (2048, y), (1898, y + H)], fill=z); f = 330
        while d.textlength(t, font=schrift(f)) > 1520: f -= 6
        d.text((1024, y + H // 2), t, font=schrift(f), fill=s, anchor='mm'); d.rectangle([0, y, 2048, y + 10], fill=DUNKEL); d.rectangle([0, y + H - 10, 2048, y + H], fill=DUNKEL)
    i.resize((2048, 2048), Image.LANCZOS).save(T / 'banden.jpg', quality=90)
def rausch(h, w, wx, wy, saat):  # kachelndes Rauschen mit wx × wy Wellen je Bild, Mittel 0, Streuung 1
    q = np.random.default_rng(saat); f = np.fft.fftfreq(h)[:, None] * h; g = np.fft.rfftfreq(w)[None] * w; s = np.exp(-(g / wx) ** 2 - (f / wy) ** 2); s[0, 0] = 0; a = np.fft.irfft2(np.fft.rfft2(q.standard_normal((h, w))) * s, (h, w)); return a / a.std()
def stufe(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def falten():  # Stofffalten quer zum Ärmel, an den Enden (Ellbogen, Knie, Bund) dichter; dazu Gewebe
    G = 1024; v = np.linspace(0, 1, G)[:, None]; zug = rausch(G, G, 3, 3, 1); y = np.arange(G)[:, None] + zug * 26 + np.sin(np.arange(G)[None] / G * 6.283 + 1) * 40
    grob = rausch(G, G, 7, 17, 2) + .5 * np.roll(rausch(G, G, 12, 12, 8), 9, 0); fein = rausch(G, G, 20, 42, 3); k = (.55 + .75 * (stufe(.62, 1, v) + stufe(.38, 0, v))); h = (1 - np.abs(np.tanh(grob * .9)) * 1.0) * 6 + (1 - np.abs(np.tanh(fein))) * 1.6; h = h * k + .16 * np.sin(np.arange(G)[None] * 1.57) * np.cos(y * 1.57 * 0 + np.arange(G)[:, None] * 1.57)
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2; dy = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) / 2; n = np.dstack([-dx, -dy, np.ones_like(dx) * 1.0]); n /= np.linalg.norm(n, axis=2, keepdims=True); Image.fromarray(((n * .5 + .5) * 255).astype(np.uint8)).save(T / 'falten_normal.jpg', quality=93)
    return stufe(-.2, 1.2, h / h.std() - (h / h.std()).mean())
def kleidung(tief):  # Gewebe, Schatten in den Falten und Dreck auf Trikot, Ärmel, Hose
    ERDE = np.array([92, 62, 40]); fl = rausch(1024, 1024, 26, 26, 5) * .6 + rausch(1024, 1024, 120, 120, 6) * .6
    for n, menge in (('trikot', 1.9), ('aermel', 1.75), ('oberarm', 2.1), ('hose', 1.35)):
        p = T / f'{n}.jpg'; b = Image.new('RGB', (1024, 1024), BLAU) if n == 'oberarm' else Image.open(p).convert('RGB').resize((1024, 1024), Image.LANCZOS)
        if n == 'oberarm': d = ImageDraw.Draw(b); d.rectangle([0, 700, 1024, 730], fill=HELL); d.rectangle([0, 740, 1024, 800], fill=OCKER)
        a = np.asarray(b).astype(float) * (.80 + .22 * tief)[..., None]; a = a * .93 + 14; m = stufe(menge, menge + .7, fl + .15)[..., None] * .8; Image.fromarray((a * (1 - m) + ERDE * m).clip(0, 255).astype(np.uint8)).save(p, quality=91)
def schmutz():  # Motorrad: 2 × 2 m, Höhe über dem Boden = Bildhöhe. Unten viel Dreck, oben Spritzer. Maske: R Metall, G Verdeckung, A Glätte
    G = 2048; h = np.linspace(2, 0, G)[:, None]; grob = rausch(G, G, 12, 12, 11) * .6 + rausch(G, G, 60, 60, 15) * .5 + rausch(G, G, 190, 190, 16) * .5; fein = rausch(G, G, 330, 330, 12); spritz = rausch(G, G, 110, 110, 13); dicht = 1.55 * stufe(.95, .25, h) - 1.35; staub = np.clip(.10 + .34 * stufe(1.05, .25, h) + .07 * grob, 0, .6)
    m = np.maximum(stufe(-.1, 1.0, dicht + grob * .55 + fein * .28), stufe(2.35, 2.7, spritz + .5 * stufe(1.2, .5, h))); ERDE = np.array([84, 57, 38]) * (1 + .16 * fein)[..., None]; kratz = 1 + .015 * rausch(G, G, 60, 400, 14)
    for n, f, staerke, g in (('plastik', (18, 62, 150), 1, 2048), ('weiss', (228, 229, 230), 1, 2048), ('alu', (141, 146, 150), .85, 1024), ('schwarzmetall', (24, 25, 29), .8, 1024), ('gummi', (24, 23, 21), .62, 1024), ('stiefel', (214, 215, 217), 1, 1024)):
        s = np.clip(m + staub * (.75 if n != 'gummi' else 1.1), 0, 1)[..., None] * staerke; a = np.array(f)[None, None] * kratz[..., None] * (1 - s) + ERDE * s; Image.fromarray(a.clip(0, 255).astype(np.uint8)).resize((g, g), Image.LANCZOS).save(T / f'schmutz_{n}.jpg', quality=88)
    o = 1 - np.clip(m + staub, 0, 1); Image.fromarray((np.dstack([o, np.ones_like(o), np.full_like(o, .5), .12 + .88 * o]) * 255).astype(np.uint8)).resize((1024, 1024), Image.LANCZOS).save(T / 'schmutz_maske.png')
if len(sys.argv) > 1: helm(sys.argv[1])
trikot(); banner(); banden(); kleidung(falten()); schmutz(); print('fertig:', *sorted(p.name for p in T.glob('*.*g')))
