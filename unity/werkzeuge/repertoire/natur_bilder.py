"""Bilder für die Natur-Modelle (normales Python: numpy, Pillow, scipy).

  python3 natur_bilder.py atlas <art>                       Zellen → Zweig-Bild (diff.png, nor_gl, arm) in ARB/atlas/
  python3 natur_bilder.py fern <id> <sorte,sorte> <n>         Fernbilder mit n Ansichten → <sorte>_fern_*
  python3 natur_bilder.py normal <id> <platz>…               gebackene Normalen aus natur_felsen.py übernehmen
  python3 natur_bilder.py moos <id> <platz>                   Moos auf die Oberseiten der Steine
  python3 natur_bilder.py kopie <quelle> <platz> <id> <neuer-platz> <px> [blatt] [r,g,b]
"""
import sys, os, json
import numpy as np
from PIL import Image, ImageFile
ImageFile.MAXBLOCK = 1 << 27  # große JPEGs mit hoher Güte
Image.MAX_IMAGE_PIXELS = None
ROH = os.environ.get('NATUR_ROH', '/tmp/roh'); ARB = os.environ.get('NATUR_ARBEIT', '/tmp/natur')
ZIEL = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../GameCreationHub/Assets/Basis/Repertoire/Eigen'))


def fuelle(rgb, a):
    """Farbe unter durchsichtigen Stellen auffüllen (Bildpyramide), damit es keine hellen oder schwarzen Säume gibt."""
    g = np.where(a > .6, a, 0).astype(np.float32)
    stufen = [(rgb.astype(np.float32) * g[..., None], g)]
    while min(stufen[-1][1].shape) > 2:
        f, w = stufen[-1]; h, b = (f.shape[0] + 1) // 2 * 2, (f.shape[1] + 1) // 2 * 2
        f = np.pad(f, ((0, h - f.shape[0]), (0, b - f.shape[1]), (0, 0)), 'edge'); w = np.pad(w, ((0, h - w.shape[0]), (0, b - w.shape[1])), 'edge')
        stufen.append((f.reshape(h // 2, 2, b // 2, 2, 3).mean((1, 3)), w.reshape(h // 2, 2, b // 2, 2).mean((1, 3))))
    f, w = stufen[-1]; voll = f / np.maximum(w, 1e-6)[..., None]
    for f, w in stufen[-2::-1]:
        gross = voll.repeat(2, 0).repeat(2, 1)[:f.shape[0], :f.shape[1]]
        k = np.clip(w * 4, 0, 1)[..., None]
        voll = np.where(w[..., None] > 1e-6, f / np.maximum(w, 1e-6)[..., None], 0) * k + gross * (1 - k)
    return voll


def lies(p, modus=None):
    return np.asarray(Image.open(p).convert(modus) if modus else Image.open(p)).astype(np.float32) / 255


def jpg(x, p, q=84):
    i = Image.fromarray((np.clip(x, 0, 1) * 255 + .5).astype(np.uint8))
    if p.endswith('_arm.jpg') and i.width >= 1500: i = i.resize((i.width // 2, i.height // 2), Image.BOX)  # Rauheit und Schatten sind weich, halbe Größe reicht
    i.save(p, quality=q, optimize=True, subsampling=0 if 'nor' in p else 2)


def png(rgb, a, p):
    # Farben auf 6 bis 7 Bit runden: kaum sichtbar, macht die Datei deutlich kleiner.
    x = (np.clip(rgb, 0, 1) * 255 + .5).astype(np.uint8); x = np.where((a > .02)[..., None], x & 0xFC | 2, x & 0xF0 | 8)
    Image.fromarray(np.dstack([x, (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)])).save(p, optimize=True)


def schicht(ordner, n):
    """Farbe, Alpha, Normale, AO einer gebackenen Zelle."""
    f = lies(f'{ordner}/{n}_farbe.png', 'RGBA'); no = lies(f'{ordner}/{n}_normal.png', 'RGBA'); ao = lies(f'{ordner}/{n}_ao.png', 'RGBA')
    return f[..., :3], f[..., 3], no[..., :3], ao[..., 0]


def lege(teile, gross, ziel, flach=.55, rau=.72, hell=1., q=84, matt=0., hoch=0, mass=None, schatten=.55, dicht=.78):
    """teile: [(ordner, name, x, y)] auf ein Bild gross=(b, h)."""
    b, h = gross
    F = np.zeros((h, b, 3), np.float32); A = np.zeros((h, b), np.float32); N = np.zeros((h, b, 3), np.float32); O = np.ones((h, b), np.float32)
    for o, n, x, y in teile:
        f, a, no, ao = schicht(o, n); s = np.s_[y:y + a.shape[0], x:x + a.shape[1]]
        F[s], A[s], N[s], O[s] = f, a, no, ao
    F = fuelle(F, A) * hell; F = F * (1 - matt) + F.mean(2, keepdims=True) * matt; v = fuelle(N, A) * 2 - 1; v[..., :2] *= flach; v[..., 2] = np.maximum(v[..., 2], .3); v /= np.linalg.norm(v, axis=2, keepdims=True)
    O3 = 1 - schatten * (1 - fuelle(np.repeat(O[..., None], 3, 2), A))  # gebackener Schatten nur teilweise, sonst wird die Krone im Schatten schwarz
    g = mass or tuple(min((256, 512, 1024, 2048), key=lambda p: abs(p - x * hoch / h) + (p < .8 * x * hoch / h) * 999) for x in (b, h))
    if g != (b, h):  # Zweierpotenzen, sonst rechnet Unity die Bilder selbst um; erst nach dem Auffüllen, damit die Ränder sauber bleiben
        kl = lambda x: np.asarray(Image.fromarray(np.ascontiguousarray(x, np.float32)).resize(g, Image.LANCZOS))
        F, v, O3 = (np.dstack([kl(x[..., k]) for k in range(3)]) for x in (F, v, O3)); A = kl(A); v = v / np.linalg.norm(v, axis=2, keepdims=True)
    # Alpha leicht verstärken: feine Nadeln sollen beim Ausstanzen mit 0,4 stehen bleiben; Fernbilder dünner, weil sich drei Karten überdecken.
    png(F, np.clip(A * (dicht if hoch else 1.25), 0, 1), ziel + '_diff.png'); jpg(v * .5 + .5, ziel + '_nor_gl.jpg', q); jpg(np.dstack([O3[..., 0], np.full_like(A, rau), np.zeros_like(A)]), ziel + '_arm.jpg', q)


ATLAS = {
    'fichte': ((1920, 2016), [('a', 0, 0), ('b', 960, 0), ('s', 0, 1440)]),
    'kiefer': ((1920, 2016), [('a', 0, 0), ('b', 960, 0), ('s', 0, 1440)]),
    'gras_kurz': ((2048, 760), [('a', 0, 0), ('b', 1024, 0), ('c', 0, 380), ('d', 1024, 380)]),
    'gras_hoch': ((2048, 1640), [('a', 0, 0), ('b', 1024, 0), ('c', 0, 820), ('d', 1024, 820)]),
    'gras_trocken': ((2048, 1640), [('a', 0, 0), ('b', 1024, 0), ('c', 0, 820), ('d', 1024, 820)]),
    'laub': ((2016, 2016), [('a', 0, 0), ('b', 1008, 0), ('c', 0, 1008), ('d', 1008, 1008)]),
}


def main(a):
    if a[0] == 'atlas':
        os.makedirs(f'{ARB}/atlas', exist_ok=True)
        g, z = ATLAS[a[1]]; lege([(f'{ARB}/zellen/{a[1]}', *t) for t in z], g, f'{ARB}/atlas/{a[1]}', mass=(2048, 1024 if a[1] in ('gras_kurz', 'gras_trocken') else 2048), matt={'laub': .18, 'gras_trocken': .28}.get(a[1], 0))
    elif a[0] == 'zweige':  # Zweig-Bild übernehmen: zweige <art> <id> <platz> <teiler>
        o = f'{ARB}/atlas/{a[1]}'; z = f'{ZIEL}/{a[2]}/textures/{a[3]}'; os.makedirs(os.path.dirname(z), exist_ok=True); t = int(a[4]); f = Image.open(o + '_diff.png'); g = tuple(x // t for x in f.size)
        kl = lambda i: np.asarray(i.resize(g, Image.LANCZOS) if t > 1 else i).astype(np.float32) / 255
        png(kl(f.convert('RGB')), kl(f.getchannel('A')), z + '_diff.png'); jpg(kl(Image.open(o + '_nor_gl.jpg')), z + '_nor_gl.jpg', 80); jpg(kl(Image.open(o + '_arm.jpg')), z + '_arm.jpg', 80)
    elif a[0] == 'normal':  # gebackene Normalen als jpg übernehmen: normal <id> <platz>…
        for p in a[2:]:
            z = f'{ZIEL}/{a[1]}/textures/{p}'; i = Image.open(f'{ARB}/normal/{p}.png').convert('RGB'); g = Image.open(z + '_diff.jpg').size
            jpg(np.asarray(i.resize(g, Image.BOX) if i.size != g else i).astype(np.float32) / 255, z + '_nor_gl.jpg', 78)
    elif a[0] == 'moos':  # Moos auf die Oberseiten: moos <id> <platz>
        from scipy.ndimage import gaussian_filter, zoom
        z = f'{ZIEL}/{a[1]}/textures/{a[2]}'; d, n, r = lies(z + '_diff.jpg'), lies(z + '_nor_gl.jpg'), lies(z + '_arm.jpg'); px = d.shape[0]; r = r.repeat(px // r.shape[0], 0).repeat(px // r.shape[1], 1).copy(); rng = np.random.default_rng(3)
        oben = zoom(lies(f'{ARB}/normal/{a[2]}_oben.png', 'L'), px / 1024, order=1)
        rausch = lambda s: (lambda x: x / x.std())(gaussian_filter(rng.standard_normal((px, px)).astype(np.float32), s, mode='wrap'))
        l = d.mean(2); fein = rausch(1.1); poren = (l - gaussian_filter(l, 9)) * 3
        m = np.clip((gaussian_filter(oben, 3) - .5 + .13 * rausch(26) + .07 * rausch(7) - .5 * poren) / .16, 0, 1); m = m * m * (3 - 2 * m)
        ton = np.clip(.5 + .22 * fein + .2 * rausch(40), 0, 1)[..., None]; moos = np.array([.17, .20, .055]) * (1 - ton) + np.array([.38, .41, .13]) * ton
        gy, gx = np.gradient(gaussian_filter(fein, .8) + .8 * rausch(4)); hub = np.dstack([.5 - gx * .28, .5 + gy * .28, np.full_like(gx, .95)]); M = m[..., None]
        jpg(d * (1 - M) + moos * M, z + '_diff.jpg', 90); jpg(n * (1 - M) + (n * .5 + hub * .5) * M, z + '_nor_gl.jpg', 78)
        r[..., 1] = r[..., 1] * (1 - m) + .95 * m; r[..., 0] *= 1 - m * np.clip(.35 - .2 * fein, 0, .6); jpg(r, z + '_arm.jpg', 85)
    elif a[0] == 'fern':
        id, sorten, ansichten = a[1], a[2].split(','), int(a[3]); o = f'{ARB}/fern/{id}'
        # Beim Backen werden die Farben rund ein Viertel dunkler als auf den Zweigen der Stufe davor. Das Laub ist im Zweig-Bild schon entsättigt, hier nicht noch einmal.
        # Werte in echtem Unity gegen die Stufe davor gemessen (Schaukasten -nur fern, Mittel aus beiden Seiten).
        baum = {'laubb': (1., .3, .74), 'busch_laub': (1.07, .3, .74), 'kiefe': (1.12, .3, .56), 'ficht': (1.14, .4, .78), 'fichte_jung': (1.2, .4, .78)}
        baum = baum.get(id) or baum.get(id[:5], (1.1, .55, .78))
        for s in sorten:
            w, h = Image.open(f'{o}/{s}_0_farbe.png').size
            lege([(o, f'{s}_{i}', i * w, 0) for i in range(ansichten)], (w * ansichten, h), f'{ZIEL}/{id}/textures/{s}_fern', flach=.45, rau=.8, hell=baum[0], schatten=baum[1], dicht=baum[2], q=80, hoch=512 if h > 600 else 256)
    elif a[0] == 'kopie':
        q, platz, id, neu, px = a[1:6]; blatt = 'blatt' in a[6:]; ton = next((np.array([float(v) for v in t.split(',')], np.float32) for t in a[6:] if ',' in t), 1)
        o = f'{ROH}/{q}/textures/{platz}'; z = f'{ZIEL}/{id}/textures/{neu}'; os.makedirs(os.path.dirname(z), exist_ok=True); px = int(px)

        def bild(art, modus):
            for e in ('png', 'jpg'):  # EXR vorher mit natur_exr.py umwandeln
                p = f'{o}_{art}_2k.{e}'
                if not os.path.exists(p): continue
                i = Image.open(p)
                if i.mode.startswith('I'): i = Image.fromarray((np.asarray(i).astype(np.float32) / 257).astype(np.uint8))
                i = i.convert(modus); i = i.resize((px, px), Image.LANCZOS) if px < i.width else i
                return np.asarray(i).astype(np.float32) / 255
        d, n, r = bild('diff', 'RGB') * ton, bild('nor_gl', 'RGB'), bild('rough', 'L')
        ao = bild('ao', 'L')
        if ao is None:  # kein Schattenbild in der Quelle: Vertiefungen aus der Farbe schätzen
            from scipy.ndimage import gaussian_filter
            l = d.mean(2); ao = np.clip(1 + 1.2 * (l - gaussian_filter(l, px / 60)), .45, 1)
        if blatt:
            al = bild('alpha', 'L'); png(fuelle(d, al), al, z + '_diff.png')
            if n is not None: jpg(fuelle(n, al), z + '_nor_gl.jpg')
        else:
            jpg(d, z + '_diff.jpg', 84); jpg(n, z + '_nor_gl.jpg', 80)
        jpg(np.dstack([ao, r, np.zeros_like(r)]), z + '_arm.jpg', 85)


if __name__ == '__main__': main(sys.argv[1:])
