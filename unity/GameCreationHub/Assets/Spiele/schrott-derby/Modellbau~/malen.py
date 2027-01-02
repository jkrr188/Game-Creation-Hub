"""Bemalt Modelle im Raum: rechnet für jeden Bildpunkt der Textur aus, wo er am Auto liegt, und malt dort Lack, Schrift, Rost und Dreck."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

sys.path.append(str(Path(__file__).resolve().parents[3] / 'Basis/Modellbau~'))
import studio  # noqa: E402

def karte(netze, g):
    """Ort und Normale je Bildpunkt (g × g). Zeile 0 = oben im Bild (glTF-UV)."""
    ort = np.zeros((g, g, 3), np.float32); nor = np.zeros((g, g, 3), np.float32); da = np.zeros((g, g), bool)
    for n in netze:
        for t in n['I']:
            u = (n['U'][t] % 1.0000001) * g; p = n['P'][t]; q = n['N'][t]
            x0, y0 = np.floor(u.min(0) - 1).astype(int); x1, y1 = np.ceil(u.max(0) + 1).astype(int); x0 = max(x0, 0); y0 = max(y0, 0); x1 = min(x1, g); y1 = min(y1, g)
            if x1 <= x0 or y1 <= y0: continue
            a, b, c = u; d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
            if abs(d) < 1e-9: continue
            X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
            w1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; w2 = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d; w0 = 1 - w1 - w2
            e = -.02; m = (w0 >= e) & (w1 >= e) & (w2 >= e)
            if not m.any(): continue
            yy, xx = np.nonzero(m); W = np.stack([w0[m], w1[m], w2[m]], 1); ort[y0 + yy, x0 + xx] = W @ p; nor[y0 + yy, x0 + xx] = W @ q; da[y0 + yy, x0 + xx] = True
    i = ndimage.distance_transform_edt(~da, return_distances=False, return_indices=True)
    return ort[i[0], i[1]], nor[i[0], i[1]], da

def _wuerfel(p, saat):
    q = np.floor(p).astype(np.int64); f = p - q; f = f * f * (3 - 2 * f); r = 0
    for i in range(8):
        o = np.array([i & 1, i >> 1 & 1, i >> 2 & 1]); k = q + o
        h = (k[..., 0] * 374761393 + k[..., 1] * 668265263 + k[..., 2] * 2147483647 + saat * 1274126177) & 0xffffffff; h = ((h ^ (h >> 13)) * 1274126177) & 0xffffffff; h = ((h ^ (h >> 16)) & 0xffff) / 65535.
        w = 1
        for a in range(3): w = w * (f[..., a] if o[a] else 1 - f[..., a])
        r = r + h * w
    return r
def rausch(p, mass, saat=0, okt=4):
    r = 0; s = 0
    for o in range(okt): a = .55 ** o; r = r + a * _wuerfel(p / mass * 2 ** o + o * 17.3, saat + o); s += a
    return r / s
def weich(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def misch(a, b, t): return a + (b - a) * t[..., None]

def dreiseitig(bild, p, n, m):
    """Textur (Zahlen 0…1) von drei Seiten auf den Ort gelegt, m = Meter je Kachel"""
    h, w = bild.shape[:2]; a = np.abs(n) ** 4; a = a / (a.sum(-1, keepdims=True) + 1e-9); r = 0
    for i, (u, v) in enumerate(((2, 1), (0, 2), (0, 1))): r = r + bild[(p[..., v] / m * h).astype(int) % h, (p[..., u] / m * w).astype(int) % w] * a[..., i:i + 1]
    return r
def schrift(text, hoehe=256, font=None, strich=0):
    f = ImageFont.truetype(font or studio.schrift('Black'), hoehe); b = f.getbbox(text); im = Image.new('L', (b[2] - b[0] + 20, b[3] - b[1] + 20)); ImageDraw.Draw(im).text((10 - b[0], 10 - b[1]), text, 255, f); return np.asarray(im).astype(np.float32) / 255
def stempel(bild, u, v, mu, mv, breite, hoehe):
    """Bild an (mu, mv) in der Ebene u (nach rechts), v (nach oben)"""
    h, w = bild.shape; x = ((u - mu) / breite + .5) * w; y = (.5 - (v - mv) / hoehe) * h; m = (x >= 0) & (x < w - 1) & (y >= 0) & (y < h - 1); r = np.zeros(u.shape, np.float32); r[m] = bild[y[m].astype(int), x[m].astype(int)]; return r
def speichere(a, pfad, q=86): Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save(pfad, quality=q, subsampling=0 if q > 88 else 2)
