#!/usr/bin/env python3
"""Rechnet zwei Texturen für Motocross aus dem CC0-Material in Assets/Spiele/motocross/Material/Boden (Poly Haven):
  spur_*    Fahrspur mit tiefen Rillen, 8 m entlang (u, kachelt) × 12 m quer (v, Rand läuft aus), Alpha = Deckkraft
  wipfel_*  Fichtenwald von oben für die fernen Hügel, 64 × 64 m, kachelt
Aufruf: python3 unity/werkzeuge/motocross-boden.py"""
import pathlib
import numpy as np
from PIL import Image
S = pathlib.Path(__file__).resolve().parents[2] / 'unity/GameCreationHub/Assets/Spiele/motocross'; Z = S / 'Texturen'; N = 2048; r = np.random.default_rng(7)
lade = lambda n, k, modus: np.asarray(Image.open(S / f'Material/Boden/{n}/{n}_{k}.jpg').convert(modus), np.float32) / 255
weich = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
def groesse(a, w, h): return np.asarray(Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).resize((w, h), Image.LANCZOS), np.float32) / 255
def kachel(a, w, h, nu, nv):  # Bild nu × nv mal nebeneinander, auf w × h gebracht
    b = groesse(a, round(w / nu), round(h / nv)); return np.tile(b, (int(np.ceil(nv)) + 1, int(np.ceil(nu)) + 1) + (1,) * (a.ndim - 2))[:h, :w]
def rausch(w, h, wellen, saat, falle=1.0):  # kachelndes Rauschen, Mittel 0, Streuung 1
    q = np.random.default_rng(saat); f = np.fft.fftfreq(h)[:, None] * h; g = np.fft.rfftfreq(w)[None] * w; k = np.hypot(f, g); s = np.exp(-(k / wellen) ** 2) * (k > 0) / np.maximum(k, 1) ** (falle - 1)
    a = np.fft.irfft2(np.fft.rfft2(q.standard_normal((h, w))) * s, (h, w)); return (a / a.std()).astype(np.float32)
def normal(hoehe, mu, mv, quer=True):  # Höhe in Metern, mu/mv = Meter je Bildpunkt; Grün zeigt nach oben (GL)
    dx = (np.roll(hoehe, -1, 1) - np.roll(hoehe, 1, 1)) / (2 * mu); dy = (np.roll(hoehe, 1, 0) - np.roll(hoehe, -1, 0)) / (2 * mv); n = np.dstack([-dx, -dy, np.ones_like(dx)]); return n / np.linalg.norm(n, axis=2, keepdims=True)
def ablegen(a, name, **k): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(Z / name, **k)

def spur():
    LU, LV = 8.0, 12.0; u = (np.arange(N) + .5) / N * LU; v = ((np.arange(N) + .5) / N - .5) * LV; U, V = np.meshgrid(u, v)
    hoch = np.zeros((N, N), np.float32); feucht = np.zeros_like(hoch); w = 2 * np.pi / LU  # Rillen kacheln entlang u; große Bögen macht das Netz
    for mitte, tief, breit in ((-3.2, .03, .12), (-2.05, .05, .15), (-1.7, .035, .10), (-.35, .07, .17), (.1, .04, .11), (1.35, .055, .15), (2.75, .035, .13), (3.05, .025, .10)):
        p = r.uniform(0, 6.28, 3); m = mitte + .07 * np.sin(w * U + p[0]) + .045 * np.sin(2 * w * U + p[1]) + .015 * np.sin(5 * w * U + p[2]); d = np.abs(V - m) / breit; k = .22 + .78 * weich(-.5, .75, np.sin(w * U + p[1] * 1.7) + .5 * np.sin(3 * w * U + p[2]))  # jede Rille läuft zwischendurch aus
        hoch += k * (-tief * np.exp(-d ** 2 * 1.1) + tief * .55 * np.exp(-((d - 1.55) / .5) ** 2)); feucht += k * np.exp(-d ** 2 * 1.4)  # Rille mit aufgeworfenem Rand
    feucht = np.clip(feucht, 0, 1); reifen = kachel(lade('reifenspuren', 'displacement', 'L'), N, N, 1, 1.5); klumpen = kachel(lade('lehm_locker', 'displacement', 'L'), N, N, 6, 9)
    hoch += (reifen - reifen.mean()) * .055 + (klumpen - klumpen.mean()) * .030 * (1 - .75 * feucht) + rausch(N, N, 60, 3) * .004
    fest = kachel(lade('lehm_fest', 'color', 'RGB'), N, N, 4, 6); locker = kachel(lade('lehm_locker', 'color', 'RGB'), N, N, 6, 9); q = weich(.42, .62, klumpen)[..., None] * (1 - feucht[..., None]) * .8
    farbe = fest * (1 - q) + locker * q; h = (hoch - hoch.mean()) / hoch.std(); farbe *= (1 + .13 * np.clip(h, -2, 2))[..., None]; farbe *= 1 - .34 * feucht[..., None] * np.array([.9, 1, 1.08], np.float32)
    fleck = rausch(N, N, 10, 5); rand = np.abs(V) + fleck * .28 + (klumpen - .5) * .8; a = (1 - weich(3.9, 5.2, rand)) * np.clip(.72 + .35 * feucht + .12 * h, 0, 1); a *= weich(0, .3, LV / 2 - np.abs(V))
    ao = np.clip(1 + .22 * np.minimum(h, .4), .45, 1); rauh = np.clip(.93 - .20 * feucht * (reifen < .5) - .05 * feucht, .4, 1)
    ablegen(np.dstack([farbe, a]), 'spur_farbe.png'); ablegen(normal(hoch, LU / N, LV / N) * .5 + .5, 'spur_normal.jpg', quality=93); ablegen(np.dstack([np.zeros_like(ao), ao, np.full_like(ao, .5), 1 - rauh]), 'spur_maske.png'); return hoch

def wipfel():
    M, L = 1024, 64.0; m = L / M; hoch = np.zeros((M, M), np.float32); art = np.zeros_like(hoch); g = 3.1; k = round(L / g)
    for j in range(k):
        for i in range(k):
            x, z = (i + r.uniform(.05, .95)) * L / k, (j + r.uniform(.05, .95)) * L / k; R, H, t, w0 = r.uniform(1.6, 2.9), r.uniform(9, 17), r.uniform(-1, 1), r.uniform(0, 6.28); n = int(R / m) + 2; cx, cz = int(x / m), int(z / m)
            jj, ii = np.mgrid[cz - n:cz + n + 1, cx - n:cx + n + 1]; dx, dz = ii * m - x, jj * m - z; d = np.hypot(dx, dz); aeste = 1 + .10 * np.cos(np.arctan2(dz, dx) * 9 + w0) + .08 * np.cos(np.arctan2(dz, dx) * 23 + 3 * w0 + 9 * np.sin(d * 3)); y = H * (1 - d / (R * aeste)); ja, ia = jj % M, ii % M; ueber = (y > hoch[ja, ia]) & (y > 0)
            hoch[ja[ueber], ia[ueber]] = y[ueber]; art[ja[ueber], ia[ueber]] = t
    h = np.clip(hoch / 15, 0, 1); f = np.array([.075, .105, .052])[None, None] * (1 + .22 * art[..., None]) * (.35 + 1.0 * h[..., None] ** .7) * (1 + .12 * rausch(M, M, 260, 9)[..., None]); f[..., 0] *= 1 + .18 * np.clip(art, 0, 1)
    ablegen(f * 2.0, 'wipfel_farbe.jpg', quality=90); ablegen(normal(np.minimum(hoch, 15) * .32, m, m) * .5 + .5, 'wipfel_normal.jpg', quality=90)
h = spur(); wipfel(); print(f'fertig, Rillen {h.min() * 100:.0f} bis {h.max() * 100:.0f} cm:', *(f'{p.name} {p.stat().st_size // 1000} kB' for p in sorted([*Z.glob('spur_*.*g'), *Z.glob('wipfel_*.*g')])))
