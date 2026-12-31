# Lockert die Karten der Laubbäume auf: Aus 60 bis 200 m war die Krone eine geschlossene Fläche mit glattem Rand, wie ein einziges großes Blatt.
# Frisst Lücken in Rand und Krone, trennt helle von dunklen Zweiggruppen. Nur einmal auf frisch gebackene Karten anwenden: python3 auflockern.py <karte.png> <breit> …
import sys, numpy as np
from PIL import Image
from scipy import ndimage as nd
def rausch(form, gx, gy, saat):
    z = np.random.default_rng(saat).standard_normal(form); z = nd.gaussian_filter(z, (gy, gx), mode='wrap'); return z / z.std()
for pfad, breit in zip(sys.argv[1::2], sys.argv[2::2]):
    b = np.asarray(Image.open(pfad).convert('RGBA')).astype(float) / 255; H, B = b.shape[:2]; h, w = H // 2, B // 4; q = float(breit) * h / w  # q = Meter je Bildpunkt quer gegen hoch
    o = b.copy()
    for j in range(2):
        for i in range(4):
            f = o[j * h:(j + 1) * h, i * w:(i + 1) * w]; a = f[..., 3]; saat = 10 * j + i
            holz = (f[..., 0] > f[..., 1] * 1.02) & (a > .4); laub = (a > .4) & ~holz
            tief = nd.distance_transform_edt(a > .4, sampling=(1, q))
            fein = rausch(a.shape, 2.0 / q, 2.0, saat); mittel = rausch(a.shape, 5.5 / q, 5.0, saat + 50); gruppe = rausch(a.shape, 13 / q, 10, saat + 90)
            weg = fein * .62 + mittel * .62 + np.clip((9 - tief) / 9, 0, 1) * 1.15 - 1.28  # am Rand viel, innen kleine Durchblicke
            a[...] = np.where(laub, np.clip(a * np.clip(.5 - weg * 2.2, 0, 1), 0, 1), a)
            lum = f[..., :3].mean(2); maske = laub.astype(float); mitte = nd.gaussian_filter(lum * maske, (24, 24 / q)) / (nd.gaussian_filter(maske, (24, 24 / q)) + 1e-4)
            hoch = np.linspace(1.10, .84, h)[:, None]; licht = np.clip(1 + .9 * (lum / np.maximum(mitte, .02) - 1) + .13 * gruppe + .11 * mittel, .45, 1.6) * hoch
            f[..., :3] = np.where(laub[..., None], np.clip(f[..., :3] * licht[..., None], 0, 1), f[..., :3])
    m = b[..., 3] > .4; n = o[..., 3] > .4; faktor = (b[..., :3][m] ** 2.2).mean(0) / (o[..., :3][n] ** 2.2).mean(0); o[..., :3] = np.clip(o[..., :3] * faktor ** (1 / 2.2), 0, 1)
    print(pfad.split('/')[-1], 'gedeckt', m.mean().round(3), '->', n.mean().round(3)); Image.fromarray((o * 255 + .5).astype('u1')).save(pfad, optimize=True)
