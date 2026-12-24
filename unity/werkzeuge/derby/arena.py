"""Texturen der Arena: Bodenmaske, Reifenspuren und Öl, Banner, Containerlack, Warnstreifen, Anzeigen. Aufruf: arena.py <Spiele/schrott-derby>"""
import sys, json, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from scipy import ndimage
from malen import rausch, weich, schrift
Z = sys.argv[1]; T = Z + '/Texturen/'; A = json.load(open(Z + '/arena.json')); rng = np.random.default_rng(7); F = '/usr/share/fonts/opentype/inter/Inter-Black.otf'; FI = '/usr/share/fonts/opentype/inter/Inter-BlackItalic.otf'
def feld(g, m): x = (np.arange(g) + .5) / g * m - m / 2; X, Zz = np.meshgrid(x, x[::-1]); return X, Zz, np.stack([X, X * 0, Zz], -1)   # Zeile 0 = Norden
def bild(a): return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))

def maske(g=1024, m=140):
    """R = Sand, G = dunkler, nasser Asphalt (Öl), B = grober Kies; Kante m Meter, Mitte = Arenamitte"""
    X, Q, p = feld(g, m); r = np.hypot(X, Q); a = rausch(p, 9, 1, 4); b = rausch(p, 2.2, 5, 4); c = rausch(p, .7, 8, 2)
    sand = weich(.48, .74, a * .50 + b * .28 + c * .22 + .34 * weich(46, 61, r)) ; kies = weich(.60, .70, rausch(p, 6, 11, 4) * .7 + c * .3 + .22 * weich(52, 60, r))
    oel = weich(.70, .80, rausch(p, 2.6, 15, 4) + .10 * (c - .5)) * weich(56, 44, r) * .8
    for q in A['rampen'] + A['felsen']:
        w = np.hypot(X - q['x'], Q - q['z']); sand = np.maximum(sand, weich(q.get('laenge', 4) * .85, q.get('laenge', 4) * .35, w + 3 * (b - .5)) * .9)
    for q in A['faesser'][::3]: oel = np.maximum(oel, weich(2.4, .8, np.hypot(X - q['x'], Q - q['z']) + 2.6 * (b - .5) + 1.4 * (c - .5)) * .85)
    ring = weich(3.2, 0, np.abs(r - 47 + 5 * (a - .5))) * .55 + weich(3, 0, np.abs(r - 24 + 7 * (rausch(p, 14, 21, 2) - .5))) * .5; sand *= 1 - ring   # wo dauernd gefahren wird, ist der Sand weg
    o = np.stack([sand * (1 - oel), oel, kies * (1 - oel)], -1); bild(o).save(T + 'arena_maske.png')

def spuren(g=2048):
    """Vier Decals zu je 1024: Kreisel, zwei Bremsspuren, S-Kurve, Ölfleck. Schwarz mit Deckung"""
    h = g // 2; alle = np.zeros((g, g), np.float32)
    def linie(pkt, breit, staerke, aus):
        im = Image.new('L', (h * 2, h * 2)); d = ImageDraw.Draw(im); q = [(x * h * 2, y * h * 2) for x, y in pkt]; d.line(q, 255, int(breit * h * 2), 'curve'); a = np.asarray(im.resize((h, h), Image.LANCZOS)).astype(np.float32) / 255; return np.maximum(aus, a * staerke)
    P = np.stack(np.meshgrid(np.arange(h), np.zeros(1), np.arange(h)), -1)[0].reshape(h, h, 3) / h * 14.; korn = .55 + .45 * weich(.25, .7, rausch(P, .22, 3, 4))
    a = np.zeros((h, h), np.float32)
    for k in range(7):   # Kreisel
        cx, cy = .5 + rng.normal(0, .035, 2); r = .17 + .035 * k + rng.normal(0, .012); w0 = rng.uniform(0, 6.3); w = np.linspace(w0, w0 + rng.uniform(3, 6.1), 90); r = r * (1 + .25 * np.linspace(0, 1, 90) ** 3)
        for s in (0, .072): a = linie(list(zip(cx + np.cos(w) * (r + s), cy + np.sin(w) * (r + s))), .0155, rng.uniform(.35, .85), a)
    alle[:h, :h] = a * korn
    a = np.zeros((h, h), np.float32)
    for k in range(3):   # Bremsspuren
        x = .3 + .17 * k + rng.normal(0, .02); s = rng.normal(0, .08); y = np.linspace(.06 + .1 * rng.random(), .95 - .3 * rng.random(), 40)
        for q in (0, .105): a = linie(list(zip(x + q + s * (y - .5) ** 2 * 3, y)), .017, rng.uniform(.45, .9), a)
    Y = np.linspace(0, 1, h)[:, None]; alle[:h, h:] = a * korn * weich(.02, .25, Y) * weich(.98, .8, Y)
    a = np.zeros((h, h), np.float32)
    for k in range(3):   # S-Kurve
        y = np.linspace(.04, .96, 80); x = .42 + .22 * np.sin(y * 5.6 + k * .35) + rng.normal(0, .03)
        for q in (0, .09): a = linie(list(zip(x + q, y)), .016, rng.uniform(.4, .8), a)
    alle[h:, :h] = a * korn * weich(.03, .2, Y) * weich(.97, .8, Y)
    X = np.linspace(-1, 1, h); R = np.hypot(*np.meshgrid(X, X)); n = rausch(P, 3.2, 9, 4); alle[h:, h:] = weich(.62, .30, R + 1.1 * (n - .5)) * .8 + .8 * weich(.77, .80, rausch(P, .5, 12, 2)) * weich(.95, .5, R)
    f = np.zeros((g, g, 4), np.uint8); f[..., :3] = (17, 15, 14); f[..., 3] = np.clip(alle, 0, 1) * 235; Image.fromarray(f).save(T + 'spuren.png')

TAFELN = [('SCHROTT-DERBY', '#c9301c', '#f2e3c2'), ('BLECH & BRUCH', '#1d1d1f', '#f0a81c'), ('REIFEN-RUDI', '#e8b21e', '#17171a'), ('OKTAN 110', '#0f5a4c', '#f4efe0'), ('KRÄHE MOTORÖL', '#17233f', '#e9dfc4'), ('WELLE UM WELLE', '#e9e0cd', '#b3271a'),
          ('PRESSWERK NORD', '#5b2b1a', '#f0c169'), ('KEINE GNADE', '#17171a', '#d8351f'), ('ROST & SOHN', '#a4501c', '#fbefd7'), ('HIER ENDET JEDE GARANTIE', '#efe6d2', '#1c1c1e'), ('ACHTUNG FASS!', '#d8a712', '#19191a'), ('DAS ABENDROT-RUND', '#7a1f2c', '#f3c884'), ('SCHWEISSNAHT TV', '#24394a', '#f2f2ee'), ('TOR', '#17171a', '#f3b21c'), ('SCHROTTKÖNIG', '#5a0f0c', '#f5e3bd'), ('BUMM', '#e4551a', '#fff3da')]
def banner():
    B, H = 1024, 256; g = Image.new('RGB', (B * 2, H * 8))
    for i, (t, a, b) in enumerate(TAFELN):
        im = Image.new('RGB', (B, H), a); d = ImageDraw.Draw(im); s = 210
        while ImageFont.truetype(FI, s).getbbox(t)[2] > B - 110: s -= 4
        f = ImageFont.truetype(FI, s); bb = f.getbbox(t); d.text(((B - bb[2] + bb[0]) / 2 - bb[0], (H - bb[3] + bb[1]) / 2 - bb[1]), t, b, f); d.rectangle((10, 10, B - 11, H - 11), outline=b, width=7)
        if i % 3 == 1:
            for k in range(-2, 40): d.polygon([(k * 60, H), (k * 60 + 30, H), (k * 60 + 54, H - 26), (k * 60 + 24, H - 26)], b)
        g.paste(im, ((i % 2) * B, (i // 2) * H))
    a = np.asarray(g).astype(np.float32) / 255; h, w = a.shape[:2]; X, Y = np.meshgrid(np.arange(w) / 100., np.arange(h) / 100.); p = np.stack([X, Y, X * 0], -1); n = rausch(p, 1.6, 2, 4); lauf = rausch(np.stack([X, Y * .06, X * 0], -1), .12, 7, 3)
    dreck = np.clip(weich(.45, .75, n) * .55 + weich(.55, .8, lauf) * .5, 0, .8)[..., None]; a = a * (1 - dreck) + np.array([.23, .16, .10]) * dreck; riss = weich(.70, .73, rausch(p, .5, 11, 3))[..., None]; a = a * (1 - riss) + np.array([.30, .17, .09]) * riss; bild(a).save(T + 'banner.jpg', quality=86)

def blech(g=1024):
    """Containerlack, fast weiß (der Farbton kommt vom Material), mit Rostläufern. Kachel 4 m"""
    x = np.arange(g) / g * 4; X, Y = np.meshgrid(x, x); w = 2 * np.pi / 4   # nahtlos über einen Zylinder
    def r(mx, my, s, o=3): p = np.stack([np.cos(X * w) * .64 / mx, np.sin(X * w) * .64 / mx, Y / my + 0 * X], -1); q = np.stack([np.cos(X * w) * .64 / mx, np.sin(X * w) * .64 / mx, (Y - 4) / my], -1); t = (Y / 4); return rausch(p, 1, s, o) * (1 - t) + rausch(q, 1, s, o) * t
    fleck = r(.5, .5, 1, 4); lauf = r(.05, 1.2, 5, 3); fein = r(.07, .07, 9, 2); rost = weich(.58, .68, fleck * .6 + lauf * .4 + .06 * (fein - .5)); rand = weich(.50, .58, fleck * .6 + lauf * .4)
    lack = (.78 + .22 * fein)[..., None] * np.ones(3); f = lack * (1 - .45 * rand[..., None]); rt = np.stack([.42 + .22 * fein, .20 + .13 * fein, .11 + .06 * fein], -1); f = f * (1 - rost[..., None]) + rt * rost[..., None]; bild(f).save(T + 'blech_farbe_2k.jpg', quality=86)
    hoehe = (1 - rost) * .5 + fein * .25; gy, gx = np.gradient(ndimage.gaussian_filter(hoehe, .8, mode='wrap')); n = np.stack([-gx * 5, gy * 5, np.ones_like(gx)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); bild(n * .5 + .5).save(T + 'blech_nor_gl_2k.jpg', quality=88); bild(np.stack([1 - .3 * rost, .42 + .45 * np.maximum(rost, rand * .6), .1 * (1 - rost)], -1)).save(T + 'blech_arm_2k.jpg', quality=84)

def klein():
    g = 512; X, Y = np.meshgrid(np.arange(g), np.arange(g)); s = ((X + Y) % 256) < 128; p = np.stack([X, Y, X * 0], -1) / 100.; a = np.where(s[..., None], [.86, .60, .05], [.05, .05, .05]); k = weich(.55, .7, rausch(p, .5, 3, 4))[..., None]; bild(a * (1 - k * .75) + np.array([.28, .15, .08]) * k * .75).save(T + 'warn.jpg', quality=84)
    im = Image.new('RGB', (1024, 512), '#0b0b0c'); d = ImageDraw.Draw(im)
    for k, (t, n, rot) in enumerate((('km/h', 9, 7), ('x1000', 9, 7))):
        c = 256 + 512 * k; d.ellipse((c - 246, 10, c + 246, 502), fill='#e9dfc6' if k == 0 else '#17181a', outline='#77736a', width=10); fb = '#17181a' if k == 0 else '#efe6cf'
        for i in range(n * 5 - 4):
            w = np.radians(135 + 270 * i / ((n - 1) * 5)); r0 = 190 if i % 5 == 0 else 208; f = '#c4261a' if i >= rot * 5 else fb; d.line((c + np.cos(w) * r0, 256 + np.sin(w) * r0, c + np.cos(w) * 228, 256 + np.sin(w) * 228), f, 9 if i % 5 == 0 else 4)
            if i % 5 == 0: z = str(i // 5 * 30 if k == 0 else i // 5); fo = ImageFont.truetype(F, 40); b = fo.getbbox(z); d.text((c + np.cos(w) * 150 - b[2] / 2, 256 + np.sin(w) * 150 - (b[1] + b[3]) / 2), z, f, fo)
        fo = ImageFont.truetype(F, 34); b = fo.getbbox(t); d.text((c - b[2] / 2, 340), t, fb, fo)
    im.save(T + 'anzeigen.jpg', quality=90)
    from malen import schrift as sch
    im = Image.new('RGB', (512, 512), '#a51c12'); d = ImageDraw.Draw(im); d.rectangle((0, 0, 512, 40), '#2a2523'); d.rectangle((0, 472, 512, 512), '#2a2523'); d.rectangle((0, 200, 512, 312), '#e2b01c')
    for c in (128, 384): d.polygon([(c, 130), (c - 105, 330), (c + 105, 330)], '#e8c81e', '#1a1a1a'); d.polygon([(c, 170), (c + 30, 235), (c + 42, 270), (c + 18, 312), (c - 18, 312), (c - 42, 270), (c - 18, 232), (c - 6, 250)], '#1a1a1a')
    a = np.asarray(im).astype(np.float32) / 255; w = rausch(np.stack([X, Y, X * 0], -1) / 100., .6, 5, 4); k = weich(.55, .66, w)[..., None]; a = a * (.8 + .3 * w[..., None]) * (1 - k) + np.array([.27, .13, .07]) * k; bild(a).save(T + 'fass.jpg', quality=86)
for f in sys.argv[2].split(',') if len(sys.argv) > 2 else ('maske', 'spuren', 'banner', 'blech', 'klein'): globals()[f]()
