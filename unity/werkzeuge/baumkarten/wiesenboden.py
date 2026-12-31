# Malt das Bodenbild der Wiese (Material/Boden/wiese) neu: Halme, Horste und trockene Stellen über dem alten Bild. Das alte war Waldstreu mit etwas Moos, deshalb sah jede Wiese aus der Ferne glatt aus.
# Mittlere Farbe, Höhe, Rauheit bleiben genau gleich, sonst passten Gras (Laufzeit/Gras.cs), Ton und Höhenmischung nicht mehr. Nichts ist größer als ein Achtel der Kachel, sonst sieht man sie von oben als Rillen.
# Aufruf: python3 unity/werkzeuge/baumkarten/wiesenboden.py <Ordner mit dem alten Bild> <Zielordner>
import sys, numpy as np
from PIL import Image, ImageDraw
A, Z = sys.argv[1], sys.argv[2]; N = 2048; G = 2; r = np.random.default_rng(7)
def lies(art): a = np.asarray(Image.open(f'{A}/wiese_{art}.jpg')).astype(float) / 255; return a
def band(lo, hi):
    f = np.fft.fftfreq(N) * N; k = np.hypot(*np.meshgrid(f, f)); q = np.real(np.fft.ifft2(np.fft.fft2(r.standard_normal((N, N))) * ((k >= lo) & (k < hi)) / np.maximum(k, 1) ** .7)); return q / q.std()
horst, dreh, trocken = band(9, 20), band(8, 14), band(8, 16)
W = N * G; farbe = Image.new('RGB', (W, W), (0, 0, 0)); hoch = Image.new('L', (W, W), 0); df, dh = ImageDraw.Draw(farbe), ImageDraw.Draw(hoch); n = 105000
x, y = r.random(n) * N, r.random(n) * N; i, j = y.astype(int), x.astype(int); h = horst[i, j]; ord_ = np.argsort(np.linspace(0, 1, n) * .75 + .045 * h + .14 * r.random(n))
for q, m in enumerate(ord_):
    t = q / n; w = dreh[i[m], j[m]] * 1.3 + r.normal(0, .75); l = r.uniform(18, 58) * (1 + .15 * h[m]); dx, dy = np.cos(w) * l, np.sin(w) * l; b = r.uniform(-.25, .25) * l
    halm = r.random() < .07 + .10 * max(0, trocken[i[m], j[m]]); g = (.42 + .66 * t) * (1 + .055 * h[m]) * r.uniform(.8, 1.2); c = np.array([.50, .40, .20] if halm else [.25 + .10 * r.random(), .36, .085]) * g; c = tuple((np.clip(c, 0, 1) ** (1 / 2.2) * 255).astype(int))
    p = [(x[m], y[m]), (x[m] + dx * .55 - dy / l * b * .5, y[m] + dy * .55 + dx / l * b * .5), (x[m] + dx, y[m] + dy)]; dick = int(r.integers(3, 6)); hell = int(40 + 210 * t)
    ox = [0] + ([N] if min(a[0] for a in p) < 4 else []) + ([-N] if max(a[0] for a in p) > N - 4 else []); oy = [0] + ([N] if min(a[1] for a in p) < 4 else []) + ([-N] if max(a[1] for a in p) > N - 4 else [])
    for a in ox:
        for e in oy: s = [((u + a) * G, (v + e) * G) for u, v in p]; df.line(s[:2], c, dick); df.line(s[1:], c, max(1, dick - 2)); dh.line(s[:2], hell, dick); dh.line(s[1:], hell, max(1, dick - 2))
f = (np.asarray(farbe.resize((N, N), Image.BOX)).astype(float) / 255) ** 2.2; d = np.asarray(hoch.resize((N, N), Image.BOX)).astype(float) / 255; deck = np.clip(d * 6, 0, 1)[..., None]
alt = lies('color') ** 2.2; ziel = alt.mean((0, 1)); grund = (alt @ [.21, .72, .07])[..., None] / (ziel @ [.21, .72, .07]) * ziel * [.95, 1, .7]; neu = grund * .55 * (1 - deck) + f * deck; neu = np.clip(neu * ziel / neu.mean((0, 1)), 0, 1); neu = neu * ziel / neu.mean((0, 1))
# Was größer als ein Vierzehntel der Kachel ist, nur halb so stark: Von oben erkennt man sonst die Kachel wieder
l = neu @ [.21, .72, .07]; fr = np.fft.fftfreq(N) * N; k = np.hypot(*np.meshgrid(fr, fr)); tief = np.real(np.fft.ifft2(np.fft.fft2(l) * np.where(k == 0, 0, np.where(k < 6, 1, np.where(k < 14, .5, 0))))) / l.mean(); neu = neu / (1 + tief)[..., None]; neu = neu * ziel / neu.mean((0, 1))
def ab(a, name, q=90): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype('u1')).save(f'{Z}/wiese_{name}.jpg', quality=q)
ab(neu ** (1 / 2.2), 'color', 91); hd = lies('displacement'); m = hd if hd.ndim == 2 else hd[..., 0]; v = (d - d.mean()) / d.std() * .95 + (m - m.mean()) / m.std() * .2; v = v * m.std() + m.mean(); ab(v if hd.ndim == 2 else np.dstack([v] * 3), 'displacement')
o = lies('ao'); e = o if o.ndim == 2 else o[..., 0]; s = (d - d.mean()) / d.std() * e.std() + e.mean(); ab(s if o.ndim == 2 else np.dstack([s] * 3), 'ao')
nn = lies('normal_gl'); alt_n = nn * 2 - 1; gx, gy = (np.roll(d, 1, 1) - np.roll(d, -1, 1)), (np.roll(d, -1, 0) - np.roll(d, 1, 0)); k = alt_n[..., :2].std() / np.sqrt((gx.std() ** 2 + gy.std() ** 2) / 2); nx, ny = gx * k * .85 + alt_n[..., 0] * .15, gy * k * .85 + alt_n[..., 1] * .15; nz = np.sqrt(np.clip(1 - nx ** 2 - ny ** 2, .1, 1)); ab(np.dstack([nx, ny, nz]) * .5 + .5, 'normal_gl', 90)
print('Mittel alt', ziel.round(3), 'neu', ((np.asarray(Image.open(f'{Z}/wiese_color.jpg')) / 255.) ** 2.2).mean((0, 1)).round(3))
