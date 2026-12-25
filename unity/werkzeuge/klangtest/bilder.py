#!/usr/bin/env python3
"""Malt zu jeder WAV eines Ordners Wellenform und Spektrogramm auf Übersichtsblätter: bilder.py Ordner [Filter]"""
import glob, os, sys, wave
import numpy as np
from PIL import Image, ImageDraw

ordner, filt = sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else ""
B, HW, HS, SP, ZE = 460, 70, 170, 4, 4
F = np.geomspace(30, 20000, HS)[::-1]


def farbe(v):
    k = np.array([[0, 0, 4], [60, 15, 110], [180, 50, 90], [250, 140, 40], [252, 253, 190]], float)
    p = np.clip(v, 0, 1) * 4
    i = np.minimum(p.astype(int), 3)
    return (k[i] + (k[i + 1] - k[i]) * (p - i)[..., None]).astype(np.uint8)


def feld(pfad):
    with wave.open(pfad) as w:
        rate, kan, n = w.getframerate(), w.getnchannels(), w.getnframes()
        x = np.frombuffer(w.readframes(n), np.int16).reshape(-1, kan).mean(1) / 32768
    bild = Image.new("RGB", (B, HW + HS + 16), (20, 20, 24))
    d = ImageDraw.Draw(bild)
    d.text((4, 2), f"{os.path.basename(pfad)[:-4]}   {n / rate:.2f} s   Spitze {np.abs(x).max():.2f}", fill=(235, 235, 235))
    r = np.linspace(0, n, B + 1).astype(int)
    for i in range(B):
        t = x[r[i]:max(r[i] + 1, r[i + 1])]
        if len(t):
            d.line((i, 16 + HW / 2 * (1 - t.max()), i, 16 + HW / 2 * (1 - t.min())), fill=(120, 200, 255))
    N = 2048 if n > rate else 1024
    xx = np.pad(x, N)
    fen = np.hanning(N)
    mitte = np.linspace(0, n, B).astype(int) + N // 2
    s = np.abs(np.fft.rfft(np.stack([xx[m:m + N] * fen for m in mitte]), 8192)) / (N / 4)
    idx = np.clip((F * 8192 / rate).astype(int), 0, s.shape[1] - 1)
    db = 20 * np.log10(s[:, idx].T + 1e-9)
    bild.paste(Image.fromarray(farbe((db + 85) / 80)), (0, 16 + HW))
    for hz in (100, 1000, 10000):
        y = 16 + HW + int(np.argmin(abs(F - hz)))
        d.line((0, y, 6, y), fill=(255, 255, 255))
        d.text((8, y - 6), f"{hz}", fill=(200, 200, 200))
    return bild


alle = sorted(p for p in glob.glob(os.path.join(ordner, "*.wav")) if filt in os.path.basename(p))
for s in range(0, len(alle), SP * ZE):
    teil = alle[s:s + SP * ZE]
    h = HW + HS + 16
    blatt = Image.new("RGB", (SP * (B + 6), -(-len(teil) // SP) * (h + 6)), (0, 0, 0))
    for i, p in enumerate(teil):
        blatt.paste(feld(p), (i % SP * (B + 6), i // SP * (h + 6)))
    name = os.path.join(ordner, f"blatt_{filt or 'alles'}_{s // (SP * ZE):02d}.png")
    blatt.save(name)
    print(name)
