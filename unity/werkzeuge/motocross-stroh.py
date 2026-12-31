#!/usr/bin/env python3
"""Rechnet das Stroh der Ballen für Motocross, ganz ohne Vorlage: tausende einzelne Halme übereinander, 1 × 1 m, kachelt.
  stroh_farbe.jpg, stroh_normal.jpg (Grün zeigt nach oben), stroh_maske.png (Metall, Schatten, frei, Glätte)
Quer zum Ballen liegen Lagen von rund 10 cm, wie sie der Kolben der Presse hinterlässt. u läuft am Ballen entlang.
Aufruf: python3 unity/werkzeuge/motocross-stroh.py [Zielordner]"""
import pathlib, sys
import numpy as np
from PIL import Image, ImageDraw
Z = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else pathlib.Path(__file__).resolve().parents[2] / 'unity/GameCreationHub/Assets/Spiele/motocross/Texturen'
N, FEIN, HALME = 1024, 2, 15000; G = N * FEIN; r = np.random.default_rng(11)

def weich(a, sigma):  # Unschärfe, die über den Rand kachelt
    f = np.fft.fftfreq(a.shape[0])[:, None]; g = np.fft.rfftfreq(a.shape[1])[None]; s = np.exp(-2 * (np.pi * sigma) ** 2 * (f * f + g * g)); return np.fft.irfft2(np.fft.rfft2(a) * s, a.shape)
def rausch(wellen, saat):
    f = np.fft.fftfreq(G)[:, None] * G; g = np.fft.rfftfreq(G)[None] * G; a = np.fft.irfft2(np.fft.rfft2(np.random.default_rng(saat).standard_normal((G, G))) * np.exp(-((f * f + g * g) / wellen ** 2)), (G, G)); return a / a.std()

farbe = Image.new('RGB', (G, G), (70, 50, 26)); hoch = Image.new('F', (G, G), 0.0); mf, mh = ImageDraw.Draw(farbe), ImageDraw.Draw(hoch)
TOENE = np.array([(212, 182, 124), (198, 164, 104), (224, 200, 148), (180, 146, 90), (160, 128, 78), (188, 170, 118)], float)
for i in range(HALME):
    t = i / HALME; x, y = r.uniform(0, G, 2); lang = r.uniform(.03, .20) * G; breit = r.uniform(.0022, .0052) * G
    w = np.pi / 2 + r.normal(0, .42) if r.random() < .72 else r.uniform(0, np.pi)  # meist quer zum Ballen
    bieg = r.normal(0, .10) * lang; dx, dy = np.cos(w), np.sin(w); s = np.linspace(-.5, .5, 7)
    px, py = x + dx * s * lang - dy * bieg * (1 - 4 * s * s), y + dy * s * lang + dx * bieg * (1 - 4 * s * s)
    ton = TOENE[r.choice(6, p=[.28, .24, .16, .14, .08, .10])] * r.uniform(.84, 1.08) * (.62 + .38 * t ** .7); h = 10 * t + r.uniform(0, 1.6)
    for ox in (-G, 0, G):
        for oy in (-G, 0, G):
            if px.max() + ox < -20 or px.min() + ox > G + 20 or py.max() + oy < -20 or py.min() + oy > G + 20: continue
            p = list(zip(px + ox, py + oy)); nx, ny = -dy * breit * .27, dx * breit * .27
            for q, hell, dh in ((1, .74, 0), (.72, 1, .9), (.34, 1.09, 1.3)):  # Rand, Halm, Glanzkante: ergibt die Rundung
                b = max(1, round(breit * q)); c = tuple(int(min(255, v)) for v in ton * hell); mf.line(p, fill=c, width=b, joint='curve'); mh.line(p, fill=float(h + dh), width=b)
f = np.asarray(farbe, float) / 255; h = np.asarray(hoch, float)

# Lagen der Presse: weiche Furchen quer, ungleich weit auseinander und leicht krumm
u = (np.arange(G)[None] + rausch(3, 5) * G * .006) / G; furche = np.zeros((G, G))
for m in (np.arange(10) + r.uniform(-.24, .24, 10)) / 10: d = (u - m + .5) % 1 - .5; furche += np.exp(-(d / .0075) ** 2) * r.uniform(.45, 1)
furche *= np.clip(.75 + .35 * rausch(7, 6), .15, 1.2)
tief = np.clip((weich(h, 9) - h) / 5, 0, 1.4); schatten = np.clip(1 - .62 * tief - .50 * furche, .25, 1)
f *= (.60 + .40 * schatten)[..., None]; f *= (1 + .055 * rausch(5, 7) + .03 * rausch(22, 8))[..., None]
gruen = np.clip(rausch(4, 9) - .7, 0, 1)[..., None]; f *= 1 - gruen * np.array([.045, .02, .05])  # einzelne grünliche und graue Stellen, Regen und Unkraut
H = weich(h, 1.1) * .00055 - furche * .007; m = 1 / G  # Meter
nx = (np.roll(H, -1, 1) - np.roll(H, 1, 1)) / (2 * m); ny = (np.roll(H, 1, 0) - np.roll(H, -1, 0)) / (2 * m); k = .55; n = np.dstack([-nx * k, -ny * k, np.ones_like(H)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
klein = lambda a: a.reshape(N, FEIN, N, FEIN, -1).mean((1, 3)); n = klein(n); n /= np.linalg.norm(n, axis=2, keepdims=True); f = klein(f); s = klein(schatten)[..., 0]
bild = lambda a: Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8))
bild(f).save(Z / 'stroh_farbe.jpg', quality=92); bild(n * .5 + .5).save(Z / 'stroh_normal.jpg', quality=93)
glatt = np.clip(.42 + .5 * (f.mean(2) - .5), .1, .7) * s; bild(np.dstack([0 * s, s, 0 * s + .5, glatt])).save(Z / 'stroh_maske.png')
print('fertig, mittlere Farbe', (f.mean((0, 1)) * 255).round(), 'Schatten', s.mean().round(2), 'Normale z', n[..., 2].mean().round(2), *(f'{p.name} {p.stat().st_size // 1000} kB' for p in sorted(Z.glob('stroh_*.*g'))))
