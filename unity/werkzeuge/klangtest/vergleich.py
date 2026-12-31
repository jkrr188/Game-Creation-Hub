#!/usr/bin/env python3
"""Hält man die fünf Bikes auseinander? vergleich.py Ordner: Kennzahlen je Lage und Abstand der Terzspektren (dB, Lautstärke herausgerechnet)"""
import os, sys, wave
import numpy as np

O = sys.argv[1]
BIKES = ["wespe", "luchs", "donner", "furie", "volt"]
MITTEN = 50 * 2 ** (np.arange(26) / 3)


def lies(n):
    with wave.open(os.path.join(O, f"bike_{n}.wav")) as w:
        return np.frombuffer(w.readframes(w.getnframes()), np.int16).reshape(-1, w.getnchannels()).mean(1) / 32768


def spektrum(x):
    n = 8192
    s = np.zeros(n // 2 + 1)
    for i in range(0, len(x) - n, n // 2):
        s += np.abs(np.fft.rfft(x[i:i + n] * np.hanning(n))) ** 2
    return s / max(1, (len(x) - n) // (n // 2)), np.fft.rfftfreq(n, 1 / 48000)


def terzen(x):
    s, f = spektrum(x)
    t = np.array([s[(f >= m / 2 ** (1 / 6)) & (f < m * 2 ** (1 / 6))].sum() + 1e-12 for m in MITTEN])
    return 10 * np.log10(t / t.sum())


def werte(x):
    s, f = spektrum(x)
    hell = (s * f).sum() / s.sum()
    # A-Bewertung: so hell, wie das Ohr es hört
    a = 12194 ** 2 * f ** 4 / ((f ** 2 + 20.6 ** 2) * np.sqrt((f ** 2 + 107.7 ** 2) * (f ** 2 + 737.9 ** 2)) * (f ** 2 + 12194 ** 2) + 1e-9)
    ohr = (s * a ** 2 * f).sum() / (s * a ** 2).sum()
    b = np.argmax(np.where((f > 25) & (f < 5000), s, 0))
    # Pumpen der Lautstärke zwischen 5 und 20 Hz: Begrenzer, Schalten, Leiern
    h = np.sqrt(np.convolve(x ** 2, np.ones(480) / 480, "same"))[::480]
    k = np.abs(np.fft.rfft((h - h.mean()) * np.hanning(len(h))))
    kf = np.fft.rfftfreq(len(h), .01)
    puls = kf[(kf > 4) & (kf < 30)][np.argmax(k[(kf > 4) & (kf < 30)])]
    return hell, ohr, f[b], 20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-9), h.std() / (h.mean() + 1e-9), puls


for lage in ["leer", "mitte", "voll", "schub", "begrenzer", "luft", "voll_titan", "voll_leise", "schub_titan", "schub_leise"]:
    da = [b for b in BIKES if os.path.exists(os.path.join(O, f"bike_{b}_{lage}.wav"))]
    t = {b: terzen(lies(f"{b}_{lage}")) for b in da}
    print(f"\n{lage:12}{'Hz':>6}{'Ohr':>6}{'Ton':>6}{'dB':>7}{'Puls':>6}{'Takt':>6}   Abstand zu " + " ".join(f"{b:>6}" for b in da))
    for b in da:
        hell, ohr, ton, db, puls, takt = werte(lies(f"{b}_{lage}"))
        print(f"{b:12}{hell:6.0f}{ohr:6.0f}{ton:6.0f}{db:7.1f}{puls:6.2f}{takt:6.1f}              " + " ".join(f"{np.sqrt(((np.maximum(t[b], -45) - np.maximum(t[c], -45)) ** 2).mean()):6.1f}" for c in da))
print("\nAuspuff gegen Serie (Terzen, dB)")
for b in BIKES[:4]:
    s = terzen(lies(b + "_voll"))
    print(f"{b:12}" + "  ".join(f"{a}: {np.sqrt(((np.maximum(terzen(lies(f'{b}_voll_{a}')), -45) - np.maximum(s, -45)) ** 2).mean()):.1f}, {werte(lies(f'{b}_voll_{a}'))[3] - werte(lies(b + '_voll'))[3]:+.1f} dB laut, {werte(lies(f'{b}_voll_{a}'))[1] - werte(lies(b + '_voll'))[1]:+.0f} Hz Ohr" for a in ("titan", "leise")))
