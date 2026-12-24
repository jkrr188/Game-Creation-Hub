#!/usr/bin/env python3
"""Baut alle Klänge für Inselreiche: Töne, Wetterbetten, Kaminfeuer, Tischmusik und Kampfschicht (OGG Vorbis, 44,1 kHz).

Aufruf:  python3 -I unity/werkzeuge/inselreiche-klang.py <Ordner für Aufnahmen> [toene|betten|musik ...]
Braucht: numpy scipy soundfile, dazu ffmpeg. Die Aufnahmen (alle CC0) werden beim ersten Mal geladen, Quellen: QUELLEN.
Musik und Betten entstehen auf einem Kreis (Noten und Hall laufen über das Ende in den Anfang), die Naht ist deshalb unhörbar.
"""
import os, subprocess, sys, urllib.request
import numpy as np
import soundfile as sf
from scipy import signal

SR = 44100
QUELLEN = {  # Kürzel: Adresse, alle CC0 1.0
    'm': 'https://raw.githubusercontent.com/facebookincubator/Meta-open-sound/HEAD/corpora/oculus-audio-pack/ogg/{}.ogg',  # Oculus Audio Pack, Meta
    'k': 'https://raw.githubusercontent.com/pigdevstudio/assets/HEAD/sandbox/audio/cassino_sfx/{}.ogg',  # Casino Audio, Kenney
    'i': 'https://raw.githubusercontent.com/Boyquotes/kenney-impact-sounds-for-godot/HEAD/addons/kenney%20impact%20sounds/{}.ogg',  # Impact Sounds, Kenney
    'r': 'https://raw.githubusercontent.com/Robj1925/free-sfx-library/HEAD/sounds/lavender-cc0-sounds/{}.ogg',  # 80 CC0 RPG/Creature SFX, rubberduck
    'w': 'https://raw.githubusercontent.com/wyzowl/sfx-kit/HEAD/sounds/cinematic-hits/{}.wav',  # sfx-kit, Wyzowl
}
HIER = os.path.dirname(os.path.abspath(__file__))
ZIEL = os.path.join(HIER, '..', 'GameCreationHub', 'Assets', 'Spiele', 'inselreiche', 'Resources', 'InselTon')
AUFNAHMEN = sys.argv[1] if len(sys.argv) > 1 else '/tmp/insel-aufnahmen'
rng = np.random.default_rng(1224)


# ---------- Werkzeug ----------
def hole(kurz):
    """'m:Name' laden, auf 44,1 kHz Mono bringen, Stille vorn weg."""
    a, n = kurz.split(':'); p = os.path.join(AUFNAHMEN, a + '_' + n.replace('/', '_') + ('.wav' if a == 'w' else '.ogg'))
    if not os.path.exists(p):
        os.makedirs(AUFNAHMEN, exist_ok=True); urllib.request.urlretrieve(QUELLEN[a].format(n), p)
    x, r = sf.read(p, always_2d=True)
    if r != SR: x = signal.resample_poly(x, SR // 300, r // 300, axis=0)
    return x


def ton(kurz, tempo=1.0, hp=0, tp=0, von=0.0, dauer=None, aus=0.03):
    """Einzelton: Mono, Tonhöhe über Tempo, Filter, Ausschnitt, Pegel 1."""
    x = hole(kurz).mean(1); l = np.nonzero(abs(x) > 0.012 * abs(x).max())[0]; x = x[max(0, l[0] - 40):]
    x = x[int(von * SR):]
    if dauer: x = x[:int(dauer * SR)]
    if tempo != 1.0: n = int(len(x) / tempo); x = np.interp(np.arange(n) * tempo, np.arange(len(x)), x)
    if hp: x = signal.sosfilt(signal.butter(2, hp, 'hp', fs=SR, output='sos'), x)
    if tp: x = signal.sosfilt(signal.butter(2, tp, 'lp', fs=SR, output='sos'), x)
    x = x.copy(); n = min(len(x), int(aus * SR)); x[-n:] *= np.linspace(1, 0, n) ** 2; x[:20] *= np.linspace(0, 1, 20)
    return x / (abs(x).max() + 1e-9)


def leise(db): return 10 ** (db / 20)
def leer(s): return np.zeros(int(s * SR))
def zeit(s): return np.arange(int(s * SR)) / SR
def filt(x, art, f, o=2): return signal.sosfilt(signal.butter(o, f, art, fs=SR, output='sos'), x, axis=0)
def huell(s, *p):
    """Hüllkurve aus Punkten (Zeit, Wert)."""
    return np.interp(zeit(s), [a for a, _ in p], [b for _, b in p])


def lege(ziel, x, s, g=1.0):
    a = int(s * SR); n = min(len(x), len(ziel) - a)
    if n > 0: ziel[a:a + n] += g * x[:n]
    return ziel


def rausch(n, hang=0.0, tief=20):
    """Nahtloses farbiges Rauschen, hang = Abfall in dB je Oktave."""
    f = np.fft.rfftfreq(n, 1 / SR); s = rng.normal(size=len(f)) + 1j * rng.normal(size=len(f))
    s *= np.where(f > tief, (np.maximum(f, 1) / 200) ** (-hang / 6.02), 0); x = np.fft.irfft(s, n); return x / x.std()


def welle(n, langsam, tief=0.0, hoch=1.0):
    """Nahtlose langsame Zufallskurve zwischen tief und hoch, langsam = Schwankungen je Sekunde."""
    f = np.fft.rfftfreq(n, 1 / SR); s = (rng.normal(size=len(f)) + 1j * rng.normal(size=len(f))) * np.exp(-(f / langsam) ** 2); s[0] = 0
    x = np.fft.irfft(s, n); x /= abs(x).max(); return tief + (hoch - tief) * (x * .5 + .5)


def band(x, lo, hi):
    """Bandpass auf dem Kreis, damit die Naht heil bleibt."""
    f = np.fft.rfftfreq(len(x), 1 / SR); g = 1 / np.sqrt(1 + (lo / np.maximum(f, .1)) ** 6) / np.sqrt(1 + (f / hi) ** 6)
    return np.fft.irfft(np.fft.rfft(x, axis=0) * (g if x.ndim == 1 else g[:, None]), len(x), axis=0)


def raum(dauer=2.2, vor=0.018, hell=5200, saat=3):
    """Synthetischer Raum (Stereo): frühe Echos und Nachhall, Höhen klingen schneller ab."""
    r = np.random.default_rng(saat); n = int((dauer * 1.25 + vor) * SR); t = np.arange(n) / SR; ir = np.zeros((n, 2))
    for c in range(2):
        for lo, hi, k in ((60, 250, 1.1), (250, 900, 1.0), (900, 2500, .75), (2500, max(hell, 3500), .5), (max(hell, 3500), 12000, .28)):
            x = signal.sosfilt(signal.butter(2, (lo, hi), 'bp', fs=SR, output='sos'), r.normal(size=n)); ir[:, c] += x / x.std() * 10 ** (-3 * t / (dauer * k)) * (1 if lo < 2500 else .6 * min(1, hell / 5200))
        ir[:, c] = np.roll(ir[:, c], int(vor * SR)); ir[:int(vor * SR), c] = 0
        for _ in range(9): ir[int(r.uniform(.006, .06) * SR), c] += r.choice([-1, 1]) * r.uniform(8, 26)
    return ir / np.sqrt((ir ** 2).sum(0).mean())


def hall(x, nass, ir, kreis=False):
    """Hall dazu. kreis = Ausklang läuft in den Anfang."""
    x = x if x.ndim == 2 else np.stack([x, x], 1); n = len(x)
    y = np.stack([signal.fftconvolve(x[:, c], ir[:, c]) for c in range(2)], 1)
    if kreis: z = y[:n].copy(); m = len(y) - n; z[:m] += y[n:]; return x + nass * z
    return np.vstack([x, np.zeros((len(y) - n, 2))]) + nass * y


KLEIN = raum(.7, .008, 6000, 5); SAAL = raum(2.4, .02, 5200, 3); FERN = raum(3.8, .05, 2600, 9)


def sanft(x, k=1.0): return np.tanh(x * k) / np.tanh(k)


def schreibe(name, x, laut=-18.0, spitze=0.89, guete=4, mono=False):
    """Pegel nach dem lautesten halben Augenblick (150 ms), Spitzen weich begrenzt."""
    if mono and x.ndim == 2: x = x.mean(1)
    m = x if x.ndim == 1 else x.mean(1); f = max(1, int(.15 * SR)); w = np.sqrt(np.convolve(m ** 2, np.ones(f) / f, 'same').max()) + 1e-9
    x = x * leise(laut) / w; s = abs(x).max()
    if s > spitze: x = np.where(abs(x) > spitze * .7, np.sign(x) * (spitze * .7 + spitze * .3 * np.tanh((abs(x) - spitze * .7) / (spitze * .3))), x)
    ausgabe(name, x, guete)


def ausgabe(name, x, guete):
    p = os.path.join(ZIEL, name + '.ogg'); roh = (np.clip(x, -1, 1) * 32767 + rng.uniform(-.5, .5, x.shape)).astype('<i2').tobytes(); k = 1 if x.ndim == 1 else 2
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-f', 's16le', '-ar', str(SR), '-ac', str(k), '-i', '-', '-c:a', 'libvorbis', '-q:a', str(guete), '-map_metadata', '-1', p], input=roh, check=True)
    print(f'{name:20s} {len(x) / SR:7.2f} s  Spitze {abs(x).max():.2f}  {os.path.getsize(p) // 1024} KB')


def kreis(x, dauer, blende=3.0, von=0.0):
    """Aufnahme zur nahtlosen Schleife: Ende gleich laut in den Anfang geblendet."""
    a = int(von * SR); n = int(dauer * SR); b = int(blende * SR); y = x[a:a + n].copy(); rest = x[a + n:a + n + b]
    if len(rest) < b or len(y) < n: raise ValueError('Aufnahme zu kurz')
    r = np.linspace(0, np.pi / 2, b)[:, None]; y[:b] = y[:b] * np.sin(r) + rest * np.cos(r); return y


# ---------- Instrumente ----------
def hz(note):
    n = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}[note[0]] + (note[1] == '#') + 12 * (int(note[-1]) + 1); return 440 * 2 ** ((n - 69) / 12)


speicher = {}
def zupf(f, s=3.0, hart=.5, hell=.5, stelle=.18, koerper='harfe'):
    """Karplus-Strong mit Zupfstelle und Korpusfilter."""
    k = (round(f, 1), s, round(hart, 1), hell, koerper)
    if k in speicher: return speicher[k]
    n = int(s * SR); d = (.5 - .32 * hell) * min(1, (330 / f) ** .9); p = SR / f - d; N = int(p) ; b = p - N; g = 10 ** (-3 / (f * (5.5 if koerper == 'harfe' else 3.2) * (220 / f) ** .45))
    a = rng.uniform(-1, 1, N + 1); a -= a.mean(); a = signal.sosfiltfilt(signal.butter(1, min(1400 + 7000 * hart, 15000), fs=SR, output='sos'), np.tile(a, 3))[N + 1:2 * N + 2]
    e = np.zeros(n); e[:len(a)] = a; v = max(1, int(N * stelle)); e[v:] -= .9 * e[:-v].copy()
    r = np.convolve([1 - d, d], [1 - b, b]) * g; nenner = np.zeros(N + 4); nenner[0] = 1; nenner[N:N + 3] -= r
    y = signal.lfilter([1.0], nenner, e); y -= filt(y, 'lp', 30)
    res = ((110, 6, .5), (205, 7, .6), (410, 6, .35), (780, 5, .2)) if koerper == 'harfe' else ((105, 5, .9), (215, 6, 1.0), (450, 7, .6), (900, 5, .35), (2100, 4, .2))
    y2 = y * .7
    for fr, q, st in res: bb, aa = signal.iirpeak(fr, q, SR); y2 += st * signal.lfilter(bb, aa, y)
    y2[-2000:] *= np.linspace(1, 0, 2000); y2 *= np.minimum(1, np.arange(n) / 25); y2 = y2 / np.sqrt((y2[:SR // 2] ** 2).mean()) * .1; speicher[k] = y2; return y2


def streicher(f, s, laut=1.0, an=.9, ab=1.1, hell=1.0):
    """Weiche Streicher: sechs verstimmte Stimmen aus Teiltönen, langsames Vibrato."""
    t = zeit(s + ab); y = np.zeros((len(t), 2))
    for i in range(6):
        v = f * 2 ** (rng.normal(0, 5) / 1200); vib = rng.uniform(4.6, 5.6); tief = rng.uniform(.0012, .0026) * np.minimum(1, t / 1.2)
        ph = 2 * np.pi * np.cumsum(v * (1 + tief * np.sin(2 * np.pi * vib * t + rng.uniform(0, 6)) + .0008 * np.interp(t, np.linspace(0, t[-1], 9), rng.normal(size=9)))) / SR
        x = np.zeros_like(t)
        for h in range(1, 15):
            if f * h > 7500: break
            x += np.sin(ph * h + rng.uniform(0, 6)) / h * np.exp(-(f * h) / (1500 * hell)) * (1.35 if 380 < f * h < 620 else 1)
        w = rng.uniform(.25, .75); y += x[:, None] * [np.cos(w * np.pi / 2), np.sin(w * np.pi / 2)]
    h = np.clip(t / an, 0, 1); h = h * h * (3 - 2 * h) * np.clip((s + ab - t) / ab, 0, 1) ** 1.5; return y * h[:, None] * laut * .05


def floete(noten, laut=1.0):
    """Holzflöte, gebunden: noten = [(Beginn, Dauer, Hz)]. Gibt Mono ab Beginn 0 zurück."""
    ende = max(b + d for b, d, _ in noten) + .5; t = zeit(ende); f = np.zeros_like(t); a = np.zeros_like(t); vt = np.zeros_like(t)
    for b, d, h in noten:
        i, j = int(b * SR), int((b + d) * SR); f[i:] = h; k = np.arange(j - i) / SR; e = np.minimum(1, k / .055) * np.minimum(1, (d - k) / .07 + .25)
        a[i:j] = np.maximum(a[i:j], e * (.82 + .18 * np.sin(np.pi * np.minimum(1, k / d)))); vt[i:j] = np.clip((k - .28) / .5, 0, 1)
    f[f == 0] = noten[0][2]; g = signal.sosfiltfilt(signal.butter(1, 14, fs=SR, output='sos'), f); a = signal.sosfiltfilt(signal.butter(1, 16, fs=SR, output='sos'), a)
    vib = np.sin(2 * np.pi * 4.9 * t + .4 * np.sin(2 * np.pi * .31 * t)); ph = 2 * np.pi * np.cumsum(g * (1 + .0042 * vt * vib)) / SR; a2 = a * (1 + .09 * vt * vib)
    y = np.sin(ph) + .24 * a * np.sin(2 * ph + .3) + .13 * a ** 2 * np.sin(3 * ph + 1) + .035 * np.sin(4 * ph); luft = filt(rng.normal(size=len(t)), 'bp', (900, 4200), 1)
    st = np.zeros_like(t)
    for b, d, h in noten: lege(st, np.exp(-zeit(.12) / .022), b)
    return (y * a2 + luft * a * (.035 + .10 * st)) * laut * .16


def trommel(f=78, s=1.6, hart=.5, fell=.35):
    """Rahmentrommel: Teiltöne einer Membran, fallende Tonhöhe, Anschlag."""
    t = zeit(s); y = np.zeros_like(t)
    for r, g, d in ((1, 1, .42), (1.59, .5, .26), (2.14, .32, .18), (2.65, .2, .14), (3.5, .12, .09)):
        y += g * np.sin(2 * np.pi * np.cumsum(f * r * (1 + .22 * np.exp(-t / .03))) / SR + rng.uniform(0, 1)) * np.exp(-t / (d * s / 1.6))
    n = rng.normal(size=len(t)); y += fell * filt(n, 'bp', (300, 2600), 1) * np.exp(-t / .028) * (1 + hart); y += hart * .5 * filt(n, 'bp', (1800, 6500), 1) * np.exp(-t / .009)
    y[-900:] *= np.linspace(1, 0, 900); return sanft(y * .8, 1.2)


def glocke(f, s=4.0, hell=.6):
    """Glocke mit unharmonischen Teiltönen und Schwebung."""
    t = zeit(s); y = np.zeros_like(t)
    for r, g, d in ((.5, .35, 1.0), (1, 1, .72), (1.19, .55, .55), (1.5, .4, .45), (2, .75, .4), (2.74, .35, .24), (3.0, .22, .2), (3.76, .25, .14), (4.07, .18, .12), (5.4, .14, .08), (6.8, .09, .05)):
        g *= hell ** max(0, r - 2) ** .8 if r > 2 else 1
        for v in (-.6, .6): y += .5 * g * np.sin(2 * np.pi * (f * r + v) * t + rng.uniform(0, 6)) * np.exp(-t * 6.9 / (s * d))
    y += .12 * filt(rng.normal(size=len(t)), 'bp', (2500, 8000)) * np.exp(-t / .004); y *= np.minimum(1, t / .0015); y[-2000:] *= np.linspace(1, 0, 2000); return y / abs(y).max()


def horn(f, s, laut=1.0, an=.09, druck=1.0):
    """Horn/Blech: Teiltöne öffnen sich mit dem Druck, leichtes Schweben, Atem."""
    t = zeit(s); e = np.minimum(1, t / an) ** 1.3 * np.minimum(1, (s - t) / .28); schw = 1 + .05 * np.interp(t, np.linspace(0, s, 14), rng.normal(size=14)); e2 = e * schw
    g = f * (1 - .035 * np.exp(-t / .045)) * (1 + .0022 * np.sin(2 * np.pi * 4.4 * t) * np.clip(t - .5, 0, 1)); ph = 2 * np.pi * np.cumsum(g) / SR; y = np.zeros_like(t)
    for h in range(1, 22):
        if f * h > 9000: break
        y += np.sin(ph * h + h * .7) * e2 * np.exp(-h * f / (260 + 1150 * druck * e2 ** 1.6)) * (1.6 if 350 < f * h < 700 else 1) * (1 if h > 1 else .7)
    y += .05 * filt(rng.normal(size=len(t)), 'bp', (f * 2, f * 9), 1) * e; return y / abs(y).max() * laut


# ---------- Töne ----------
def schimmer(s, auf=True, grund=587.3, dichte=34):
    """Hologramm: aufsteigendes Glitzern über einer schwebenden Quinte mit Abtastzittern."""
    y = np.zeros((int(s * SR), 2)); t = zeit(s); q = t / s if auf else 1 - t / s
    for r in (1, 1.5, 2, 3, 4.01):
        for c in range(2): y[:, c] += .10 / r * np.sin(2 * np.pi * np.cumsum(grund * r * (.82 + .18 * q) * (1 + .0012 * (c - .5))) / SR) * (1 + .5 * np.sin(2 * np.pi * (23 + 9 * q) * t)) * np.sin(np.pi * np.clip(t / s, 0, 1)) ** .8
    for i in range(int(dichte * s)):
        b = rng.uniform(0, s * .8); h = (b / s if auf else 1 - b / s); f = grund * rng.choice([2, 3, 4, 4.5, 6, 8]) * (1 + .4 * h); k = zeit(.22)
        w = rng.uniform(.1, .9); x = np.sin(2 * np.pi * f * k) * np.exp(-k / .045) * np.minimum(1, k / .002) * rng.uniform(.03, .11)
        for c, g in ((0, 1 - w), (1, w)): lege(y[:, c], x, b, g)
    n = filt(rng.normal(size=len(t)), 'bp', (2500, 9000)); y += (n * .012 * np.sin(np.pi * t / s) ** 2)[:, None]; y[-600:] *= np.linspace(1, 0, 600)[:, None]; return y


def donner(s=6.0, nah=1.0, saat=0):
    """Donner: Riss, Schläge, langes Rollen aus geformtem Tiefenrauschen, dazu eine echte Aufnahme."""
    r = np.random.default_rng(saat); t = zeit(s); y = leer(s); roll = filt(rausch(len(t), 5.0, 22), 'lp', 260)
    h = np.zeros_like(t); b = .02
    while b < s * .7: h += r.uniform(.35, 1) * np.exp(-b / 2.2) * np.where(t > b, np.exp(-(t - b) / r.uniform(.25, .9)) * np.minimum(1, (t - b) / .03), 0); b += r.uniform(.12, .6)
    y += roll * h * .5; y += filt(rausch(len(t), 2, 60), 'lp', 1500) * np.exp(-t / .35) * .35 * nah
    for i in range(int(16 * nah)): c = zeit(.09); lege(y, filt(rng.normal(size=len(c)), 'bp', (700, 6500), 1) * np.exp(-c / r.uniform(.004, .02)), r.uniform(0, .32) ** 1.4, r.uniform(.2, .9) * nah)
    lege(y, ton('w:cinematic-thunder-massive' if saat % 2 else 'w:cinematic-thunder-big', r.uniform(.8, .95)), .01, .9); y[-SR:] *= np.linspace(1, 0, SR) ** 2
    return sanft(hall(y, .25, FERN)[:int((s + 1.5) * SR)] * .6, 1.3) * huell(s + 1.5, (0, 1), (s, 1), (s + 1.5, 0))[:, None]


def gebruell(s=3.4, saat=0):
    """Drache: rauer Kehlton mit wandernden Formanten, geschichtete Tieraufnahmen tief gestimmt, Subbass und Atem."""
    r = np.random.default_rng(saat); t = zeit(s); e = huell(s, (0, 0), (.10, .7), (.4, 1), (s * .55, .95), (s * .82, .45), (s, 0)) ** 1.2
    f0 = huell(s, (0, 62), (.35, 96), (s * .5, 84), (s, 44)) * (1 + .05 * np.interp(t, np.arange(0, s + .05, .03), r.normal(size=len(np.arange(0, s + .05, .03)))))
    ph = np.cumsum(f0) / SR; saege = (ph % 1) * 2 - 1; saege += .7 * ((ph * .5 + .2) % 1 * 2 - 1); rau = saege * (1 + .8 * np.sin(2 * np.pi * np.cumsum(f0 * .247) / SR)) + .75 * rng.normal(size=len(t)) * (.4 + .6 * (ph % 1))
    y = np.zeros_like(t); offen = huell(s, (0, 0), (.45, 1), (s * .6, .8), (s, .1)); stueck = 1024; fen = np.hanning(stueck * 2)
    for f1, f2, q, g in ((260, 520, 3.5, 1.0), (640, 1150, 4, .8), (1500, 2350, 5, .4), (2900, 3500, 5, .2)):  # Formanten wandern mit dem Maul
        for i in range(0, len(t) - 2 * stueck, stueck):
            f = f1 + (f2 - f1) * offen[i]; bb, aa = signal.iirpeak(f, q, SR); a0 = max(0, i - 2048); z = signal.lfilter(bb, aa, rau[a0:i + 2 * stueck])[i - a0:]; y[i:i + 2 * stueck] += g * z * fen
    y = y / y.std() * .22 * e
    lagen = (('r:80-CC0-RPG-SFX/creature_roar_03', .42, .0, .8), ('m:CREAHmn_GiantDeathScream_OS_01', .62, .05, .9), ('r:80-CC0-RPG-SFX/creature_roar_02', .36, .18, .6), ('m:CREAMnstr_CreatureCreepy_OS_03', .55, .1, .55))
    for n, v, b, g in lagen: x = ton(n, v * r.uniform(.94, 1.06), aus=.3); lege(y, x[:len(t)] * e[:len(x[:len(t)])] ** .5, b, g * .55)
    y += .32 * np.sin(2 * np.pi * np.cumsum(f0 * .5) / SR) * e; y += filt(rng.normal(size=len(t)), 'bp', (1200, 5200), 1) * .10 * huell(s, (0, 0), (.5, .5), (s * .7, 1), (s, 0)); k = SR // 2; y = sanft(y * 1.3, 1.6); y[-k:] *= np.linspace(1, 0, k) ** 1.5
    return hall(y, .16, FERN)[:int((s + 2.2) * SR)] * huell(s + 2.2, (0, 1), (s, 1), (s + 2.2, 0))[:, None]


def knistern(s, dichte=9, saat=1):
    """Feuerknacken: kurze Rauschstöße mit Eigenklang, auf dem Kreis."""
    r = np.random.default_rng(saat); n = int(s * SR); y = np.zeros((n, 2)); b = 0
    while True:
        b += r.exponential(1 / dichte) * (1 if r.random() < .85 else .15)
        if b >= s: return y
        k = zeit(r.uniform(.004, .03)); x = r.normal(size=len(k)) * np.exp(-k / r.uniform(.0008, .006)); x = np.pad(x, (0, 900)); f = r.uniform(900, 6500); bb, aa = signal.iirpeak(f, r.uniform(1, 4), SR)
        x = signal.lfilter(bb, aa, x) * r.pareto(2.2) * .12; w = r.uniform(.2, .8); i = (int(b * SR) + np.arange(len(x))) % n; np.add.at(y[:, 0], i, x * (1 - w)); np.add.at(y[:, 1], i, x * w)


def feuer(s=3.0):
    t = zeit(s); r = filt(rausch(len(t), 3.5, 35), 'lp', 900); zi = filt(rng.normal(size=len(t)), 'bp', (1500, 7000), 1); f = welle(len(t), 9, .35, 1); e = huell(s, (0, 0), (.12, 1), (s * .55, .8), (s, 0))
    y = (r * .5 + zi * .16) * f * e; lege(y, ton('r:80-CC0-RPG-SFX/spell_fire_07', .6), 0, .5); lege(y, ton('r:80-CC0-RPG-SFX/spell_fire_05', .55, aus=.3), .15, .5)
    return hall(np.stack([y, np.roll(y, 300)], 1) + knistern(s, 45, 4) * e[:, None] * 1.4, .1, SAAL)[:len(t) + SR // 2] * huell(s + .5, (0, 1), (s, 1), (s + .5, 0))[:, None]


def fluegel(v=1.0):
    y = leer(.95); lege(y, ton(f'm:SWSH_Swoosh_OS_0{rng.integers(1, 7)}', .52 * v, tp=1500, aus=.2), 0, .8); t = zeit(.9); e = huell(.9, (0, 0), (.16, 1), (.3, .5), (.9, 0))
    lege(y, filt(rausch(len(t), 4, 25), 'lp', 300) * e * .38, 0); lege(y, np.sin(2 * np.pi * np.cumsum(huell(.4, (0, 74), (.4, 38))) / SR) * np.exp(-zeit(.4) / .1), .12, .7); lege(y, ton('m:CLOTHFlp_FlagFlapping_LOOP_01', .7, von=1 + v, dauer=.4, aus=.2, tp=2500), .08, .3)
    return hall(y, .12, SAAL)[:int(1.5 * SR)] * huell(1.5, (0, 1), (1, .5), (1.5, 0))[:, None]


def harfe(noten, s=3.0, hart=.55):
    y = np.zeros((int(s * SR), 2))
    for b, n, g in noten: x = zupf(hz(n), 2.6, hart, .55); w = .5 + .12 * np.sin(b * 9); lege(y[:, 0], x, b, g * (1 - w) * 2); lege(y[:, 1], x, b, g * w * 2)
    return y


def st(x, w=.5): return np.stack([x * (1 - w) * 2, x * w * 2], 1)


def toene():
    s = schreibe
    for i, (n, v) in enumerate((('WoodConfirm', 1.0), ('WoodBack', 1.12), ('WoodOpen', 1.2))): y = leer(.35); lege(y, ton(f'm:UIClick_{n}_OS_01', v, 90, 6500), 0, 1); s(f'Klick{i + 1}', y, -23, mono=True)
    y = leer(.7); lege(y, ton('m:UIAlert_WoodError_OS_01', .85), 0); lege(y, trommel(92, .5, .2), .0, .5); s('Fehler', hall(y, .06, KLEIN), -21)
    for i, f in enumerate(('D5', 'A5')): y = np.zeros((int(.9 * SR), 2)); y += schimmer(.9, True, hz(f), 18) * .5; lege(y, st(ton('m:UIClick_WoodConfirm_OS_01', 1.3)), 0, .35); lege(y, st(glocke(hz(f), .8, .3)), 0, .2); s(f'Waehlen{i + 1}', hall(y, .12, KLEIN), -23)
    for i, (a, b, n) in enumerate((('chipLay1', '80-CC0-RPG-SFX/item_coins_01', 'A5'), ('chipsStack2', '80-CC0-RPG-SFX/item_coins_03', 'C5'), ('chipLay2', '80-CC0-RPG-SFX/item_gem_01', 'D5'))):
        y = leer(1.2); lege(y, ton('k:' + a, .8), 0, .6); lege(y, ton('r:' + b, .95), .05, .4); lege(y, zupf(hz(n), 2.6, .5, .55), .03, 1.6); y *= huell(1.2, (0, 1), (.5, .6), (1.2, 0)); s(f'Ware{i + 1}', hall(y, .1, KLEIN), -21)
    for i in range(2):
        y = np.zeros((int(2.4 * SR), 2)); lege(y, schimmer(1.5, True, hz('A4'), 26), 0, .7)
        for k in range(3): lege(y, st(ton(f'r:80-CC0-RPG-SFX/item_stone_0{(k + i) % 4 + 1}', .7), .35 + .15 * k), .45 + k * .17, .35)
        lege(y, st(ton(f'm:FEETHmn_ShoeGrassLand_OS_0{i + 1}', .7)), .95, .8); lege(y, st(trommel(66, 1.1, .1, .15)), .95, .7); s(f'Erschliessen{i + 1}', hall(y, .16, SAAL)[:int(3.2 * SR)] * huell(3.2, (0, 1), (2, .8), (3.2, 0))[:, None], -20)
    for i in range(3):
        y = np.zeros((int(1.3 * SR), 2))
        for k, b in enumerate((0, .23 + .02 * i, .47)): lege(y, st(ton(f'i:impact_wood_medium_00{(i + k * 2) % 5}', .92 + .05 * k), .35 + .15 * k), b, .7 + .15 * k); lege(y, st(ton('m:METLImpt_HammerAnvil_OS_01', 1.25 + .06 * i, 700, dauer=.3, aus=.2)), b, .13)
        lege(y, st(ton(f'i:impact_plank_medium_00{i}', .8)), .72, 1); s(f'Bauen{i + 1}', hall(y, .12, KLEIN), -20)
    for i in range(2): y = leer(1.4); lege(y, ton('m:DRWRWood_DrawerClose_OS_01', .8, dauer=.9, aus=.4), 0, .5); lege(y, ton(f'i:impact_soft_heavy_00{i + 1}', .8), .02, .6); lege(y, trommel(58, 1.2, .15, .2), .02, .9); lege(y, glocke(hz('D5'), 1.3, .3), .03, .12); s(f'Fest{i + 1}', hall(y, .14, SAAL)[:2 * SR] * huell(2, (0, 1), (1.2, .7), (2, 0))[:, None], -19)
    y = np.zeros((int(3.6 * SR), 2))
    for k, b in enumerate((0, .3, .58)): lege(y, st(ton(f'i:impact_mining_00{k}', .62), .3 + .2 * k), b, .6); lege(y, st(ton(f'r:80-CC0-RPG-SFX/stones_0{k + 1}', .75), .3 + .2 * k), b, .4)
    lege(y, st(trommel(48, 2.0, .3)), .92, 1.1); lege(y, st(ton('m:METLImpt_HammerAnvil_OS_01', .8)), .92, .25)
    for n, w in (('D3', .4), ('A3', .55), ('D4', .6)): lege(y, st(horn(hz(n), 2.0, .16, .12, .8), w), 1.0)
    s('Burg', hall(y, .2, SAAL), -18)
    y = np.zeros((int(5.5 * SR), 2)); lege(y, st(ton('m:UIMisc_BelltreeUp_OS_01', aus=1.0)), 0, .35); lege(y, schimmer(2.4, True, hz('D4'), 40), 0, .7); lege(y, st(trommel(46, 2.2, .2)), 1.15, 1)
    for n in ('D3', 'A3', 'D4', 'F#4', 'A4', 'E5'): lege(y, streicher(hz(n), 2.4, 1.5, .7, 1.6, 1.4), .7)
    y += harfe([(1.15 + k * .085, n, .8) for k, n in enumerate(('D4', 'F#4', 'A4', 'D5', 'E5', 'F#5', 'A5', 'D6'))], 5.5); s('Wunder', hall(y, .3, SAAL), -18)
    y = leer(3.2); lege(y, ton('m:BOATRow_RowboatOarRowing_OS_02', .85, dauer=2, aus=.6), 0, .5)
    for k, b in enumerate((.05, .3)): lege(y, ton(f'i:impact_wood_heavy_00{k}', .85), b, .7)
    for b in (.75, 1.05): lege(y, glocke(1318, 1.9, .5), b, .28)
    s('Hafen', hall(y, .16, SAAL)[:4 * SR] * huell(4, (0, 1), (3, .5), (4, 0))[:, None], -20)
    for i in range(2): y = leer(1.9); lege(y, ton(f'm:CLOTHMvmt_MovementWithGear_OS_0{i + 1}', .9, dauer=1, aus=.3), 0, .5); lege(y, ton(f'm:WEAPSwrd_SwordScrape_OS_0{i + 1}', .9), .22, .45); lege(y, trommel(74, .8, .3), .1, .4); s(f'Ritter{i + 1}', hall(y, .16, SAAL)[:int(2.4 * SR)] * huell(2.4, (0, 1), (1.6, .6), (2.4, 0))[:, None], -20)
    for i in range(3):
        y = np.zeros((int(1.75 * SR), 2)); lege(y, st(ton(f'm:CLOTHMvmt_MovementWithGear_OS_0{i + 1}', 1, dauer=1.4, aus=.4)), .05, .3)
        for k in range(8): b = (k // 2) * .37 + (k % 2) * rng.uniform(.03, .09); lege(y, st(ton(f'm:FEETHmn_ShoeDirtWalk_OS_0{(k + i) % 5 + 1}', rng.uniform(.8, .98)), rng.uniform(.25, .75)), b, rng.uniform(.45, .8)); lege(y, st(trommel(70, .4, .1, .2)), b, .16)
        s(f'Marsch{i + 1}', hall(y, .08, KLEIN), -21)
    for i in range(3):
        y = np.zeros((int(1.9 * SR), 2)); a = ton(f'k:dieShuffle{i + 1}', .92, dauer=.75, aus=.12); lege(y, st(a, .45), 0, .75)
        for k in range(3): b = .72 + k * rng.uniform(.04, .1); lege(y, st(ton(f'k:dieThrow{(i + k) % 3 + 1}', rng.uniform(.88, 1.05)), .25 + .25 * k), b, .75)
        lege(y, st(ton(f'k:diceThrow{i + 1}', .95), .55), .8, .6); s(f'WuerfelRollen{i + 1}', hall(y, .09, KLEIN), -20)
    for i in range(3): y = leer(.6); lege(y, ton('k:chipLay3', (.9, 1.0, .82)[i]), 0, .6); lege(y, ton(f'i:impact_wood_light_00{i}', .9), 0, .6); lege(y, trommel(110, .3, .1, .1), 0, .35); s(f'WuerfelLiegt{i + 1}', hall(y, .08, KLEIN), -20)
    for i, (n, v) in enumerate((('m:WEAPSwrd_SwordClash_OS_01', 1.0), ('m:WEAPSwrd_Sword_OS_02', .95), ('m:WEAPSwrd_SwordClash_OS_01', .84))):
        y = leer(1.5); lege(y, ton(f'r:80-CC0-RPG-SFX/blade_0{i + 1}', .9), 0, .4); lege(y, ton(n, v), .06, .75); lege(y, ton(f'i:impact_punch_heavy_00{i}', .8), .08, .6); lege(y, trommel(62, .8, .4), .08, .6); s(f'Treffer{i + 1}', hall(y, .13, SAAL)[:2 * SR] * huell(2, (0, 1), (1.4, .5), (2, 0))[:, None], -18)
    for i in range(3): y = leer(1.2); lege(y, ton(f'i:impact_plate_medium_00{i}', .82), 0, .6); lege(y, ton(f'i:impact_wood_heavy_00{i + 1}', .9), 0, .7); lege(y, ton(f'm:METLImpt_MetalHitSurface_OS_0{i + 1}', .9, dauer=.7, aus=.4), .01, .3); s(f'Block{i + 1}', hall(y, .1, KLEIN), -19)
    for i in range(2): y = leer(1.9); lege(y, ton(f'm:SWSH_Swoosh_OS_0{i + 1}', .7), 0, .3); lege(y, ton(f'm:METLImpt_MetalObjDrop_OS_0{i + 1}', .85, dauer=1.2, aus=.5), .32, .45); lege(y, ton(f'i:impact_soft_heavy_00{i}', .75), .3, .8); lege(y, ton(f'm:CLOTHMvmt_MovementWithGear_OS_0{i + 3}', .9, dauer=.8, aus=.3), .25, .5); s(f'Fallen{i + 1}', hall(y, .16, SAAL)[:int(2.5 * SR)] * huell(2.5, (0, 1), (1.6, .6), (2.5, 0))[:, None], -20)
    for i in range(2): s(f'HoloAuf{i + 1}', hall(schimmer(1.5, True, hz(('D4', 'A4')[i]), 36), .22, SAAL)[:int(2.8 * SR)] * huell(2.8, (0, 1), (1.5, 1), (2.8, 0))[:, None], -23)
    s('HoloZu1', hall(schimmer(.95, False, hz('D4'), 34), .16, SAAL)[:2 * SR] * huell(2, (0, 1), (1, .9), (2, 0))[:, None], -24)
    y = np.zeros((int(4.4 * SR), 2))
    for f, w, b, d in ((hz('D3'), .4, 0, 1.3), (hz('A3'), .45, 1.2, 2.9), (hz('D3'), .6, 1.25, 2.85), (hz('A2'), .55, 1.25, 2.8)): lege(y, st(horn(f, d, .5, .11, 1.1), w), b)
    s('Horn', hall(y, .3, FERN), -17)
    t = zeit(4.5); e = huell(4.5, (0, 0), (.8, 1), (2.4, .8), (4.5, 0)); y = filt(rausch(len(t), 5, 20), 'lp', 190) * e * .5 * welle(len(t), 7, .45, 1); lege(y, ton('r:80-CC0-RPG-SFX/creature_roar_01', .24, tp=700, aus=.5) , .5, .5); lege(y, ton('m:CREAMnstr_CreatureCreepy_OS_02', .38, tp=900, aus=.8), .4, .6)
    for k in range(7): lege(y, ton(f'r:80-CC0-RPG-SFX/stones_0{k % 4 + 1}', rng.uniform(.5, .8), tp=3500), rng.uniform(.4, 3.4), rng.uniform(.06, .2))
    y[-SR // 2:] *= np.linspace(1, 0, SR // 2); s('Grollen1', hall(y, .2, SAAL)[:int(5.3 * SR)] * huell(5.3, (0, 1), (4.5, 1), (5.3, 0))[:, None], -18)
    s('Bruellen1', gebruell(3.4, 2), -14); s('Bruellen2', gebruell(2.6, 5), -14); s('Feuer1', feuer(3.2), -17)
    for i, v in enumerate((1.0, 1.12, .9)): s(f'Fluegel{i + 1}', fluegel(v), -18)
    for i in range(3): s(f'Donner{i + 1}', donner((6.0, 5.0, 6.5)[i], (1.0, .75, .35)[i], i), -15)
    y = np.zeros((int(1.5 * SR), 2)); lege(y, st(ton('k:cardSlide3', .9), .3), 0, .5); lege(y, st(ton('r:80-CC0-RPG-SFX/item_coins_04', 1, dauer=1, aus=.4), .6), .16, .6); lege(y, st(ton('k:cardSlide1', 1), .7), .42, .5); lege(y, st(ton('k:chipLay3')), .6, .5); s('Tausch1', hall(y, .1, KLEIN), -20)
    y = np.zeros((int(2.6 * SR), 2)); lege(y, st(ton('m:OBJBook_BookOpen_OS_01', .9, dauer=.9, aus=.3)), 0, .55); lege(y, st(ton('i:impact_plank_medium_003', .75)), .5, .5); lege(y, st(trommel(66, 1.2, .1, .15)), .5, .6); y += harfe([(.52, 'D4', .7), (.6, 'A4', .6), (.68, 'D5', .6)], 2.6); s('ZugEnde1', hall(y, .16, SAAL)[:int(3.2 * SR)] * huell(3.2, (0, 1), (2.2, .6), (3.2, 0))[:, None], -20)
    s('Glocke1', hall(glocke(hz('D4') , 4.6, .55), .2, SAAL)[:int(5.4 * SR)] * huell(5.4, (0, 1), (4.4, .8), (5.4, 0))[:, None], -19)
    y = harfe([(k * .11, n, .9) for k, n in enumerate(('D5', 'E5', 'G5', 'A5', 'D6'))] + [(.62, 'A4', .7), (.62, 'D4', .7)], 3.4); lege(y, st(ton('k:cardFan1')), 0, .16)
    for b, f in ((.55, 'D6'), (.66, 'A5')): lege(y, st(glocke(hz(f), 2.4, .4)), b, .16)
    s('Auftrag1', hall(y, .22, SAAL), -19)
    y = np.zeros((int(9 * SR), 2))  # Fanfare in D: Hörner, Pauken, Streicher, Harfe, Glocken
    for b, d, ns in ((0, .34, ('D3', 'A3', 'D4')), (.36, .17, ('D3', 'A3', 'D4')), (.54, .17, ('D3', 'A3', 'D4')), (.72, .7, ('A3', 'D4', 'F#4')), (1.44, .7, ('G3', 'B3', 'G4')), (2.16, .7, ('A3', 'E4', 'A4')), (2.9, 4.2, ('D3', 'A3', 'D4', 'F#4', 'A4', 'D5'))):
        for k, n in enumerate(ns): lege(y, st(horn(hz(n), d + .12, .2, .05 if d < 1 else .09, 1.5), .3 + .4 * k / len(ns)), b)
        lege(y, st(trommel(55, 1.8, .4)), b, .55)
    for k in range(14): lege(y, st(trommel(52, .8, .2)), 2.2 + k * .05, .05 + .03 * k)
    for n in ('D2', 'D3', 'A3', 'D4', 'F#4', 'A4', 'D5'): lege(y, streicher(hz(n), 4.0, 1.7, .25, 1.9, 1.8), 2.9)
    y += harfe([(2.9 + k * .06, n, .9) for k, n in enumerate(('D4', 'F#4', 'A4', 'D5', 'F#5', 'A5', 'D6', 'F#6', 'A6'))], 9); lege(y, st(ton('m:UIMisc_BelltreeUp_OS_01', aus=1.2)), 2.3, .22)
    for k, n in enumerate(('D5', 'A5', 'F#5', 'D6')): lege(y, st(glocke(hz(n), 3.2, .5), .3 + .13 * k), 3.6 + k * .36, .16)
    s('Sieg1', hall(y, .26, SAAL), -15)


# ---------- Betten ----------
def wind(s, hoch=1.0, boen=.12, saat=0):
    """Wind auf dem Kreis: mehrere Bänder mit eigenen Böen, oben ein Pfeifen."""
    n = int(s * SR); y = np.zeros((n, 2)); b = welle(n, boen, .3, 1) ** 1.5
    for lo, hi, g in ((60, 220, .8), (220, 520, .7), (520, 1100, .4 * hoch), (1100, 2400, .22 * hoch), (2400, 5500, .07 * hoch)):
        for c in range(2): x = band(rausch(n, 1), lo, hi); y[:, c] += x / x.std() * g * (.35 * b + .65 * b * welle(n, boen * 3, .2, 1))
    for f in (430, 640, 910):
        for c in range(2): x = band(rausch(n, 0), f * .94, f * 1.07); y[:, c] += x / x.std() * .14 * hoch * b ** 2 * welle(n, .2, 0, 1)
    return y


def moewe(saat):
    """Ferne Möwe: Rufe mit steigender und fallender Tonhöhe."""
    r = np.random.default_rng(saat); y = leer(3.2); b = 0; h = r.uniform(.85, 1.1)
    for k in range(r.integers(3, 6)):
        d = r.uniform(.24, .42); t = zeit(d); u = t / d; f = h * (820 + 620 * np.sin(np.pi * np.clip(u * 1.15, 0, 1)) ** .7) * (1 + .012 * np.sin(2 * np.pi * 38 * t)); ph = 2 * np.pi * np.cumsum(f) / SR
        lege(y, (np.sin(ph) + .55 * np.sin(2 * ph) + .3 * np.sin(3 * ph) + .12 * np.sin(4 * ph)) * np.sin(np.pi * u) ** .6 * (1 + .25 * np.sin(2 * np.pi * 55 * t)), b, 1 - .12 * k); b += d + r.uniform(.05, .2)
    return filt(y, 'bp', (600, 4200), 1)


def rund(ziel, x, s, g=1.0):
    """Auf dem Kreis dazulegen."""
    x = x if x.ndim == 2 else st(x); i = (int(s * SR) + np.arange(len(x))) % len(ziel); np.add.at(ziel, i, x * g); return ziel


def bett(name, y, laut):
    """Gesamtpegel (Effektivwert) setzen, Spitzen sanft begrenzen."""
    y = band(y, 28, 15000); y = y * leise(laut) / np.sqrt((y ** 2).mean()); g = 4.5 * leise(laut); y = np.where(abs(y) > g, np.sign(y) * g * (1 + .6 * np.tanh((abs(y) / g - 1) / .6)), y); ausgabe(name, y, 3)


def betten():
    s = 32.0; n = int(s * SR); eins = lambda x: x / np.sqrt((x ** 2).mean())
    meer = eins(kreis(hole('m:AMBSea_BeachWavesStonesBirds_LOOP_01'), s, 4, 6)); wellen = eins(kreis(hole('m:WATRWave_OceanWaves_LOOP_01'), s, 4, 3)); regen = eins(kreis(hole('m:RAIN_CityRain_LOOP_01'), s, 4, 4)); blatt = eins(kreis(hole('m:RAINVege_ForestRain_LOOP_01'), s, 4, 4))
    y = band(wellen, 60, 5000) * .55 + band(meer, 60, 6000) * .5 + eins(wind(s, .5, .1)) * .16; m = np.zeros((n, 2))
    for k, (b, w) in enumerate(((3, .2), (12.5, .75), (19, .4), (27, .85))): rund(m, st(moewe(k + 3), w), b, (.09, .06, .05, .08)[k])
    bett('BettSonne', y + hall(m * .5, .9, FERN, True), -24)
    bett('BettRegen', regen * .75 + blatt * .8 + band(wellen, 50, 900) * .25, -24)
    y = eins(wind(s, 1.7, .13)) * .8; g = np.zeros((n, 2)); a = np.random.default_rng(8)
    for k in range(60): f = a.choice([2349, 2794, 3136, 3520, 4186, 4699, 5274]) * a.uniform(.996, 1.004); t = zeit(1.6); rund(g, st(np.sin(2 * np.pi * f * t) * np.exp(-t / a.uniform(.12, .45)) * np.minimum(1, t / .004), a.uniform(.1, .9)), a.uniform(0, s), a.uniform(.02, .10))
    bett('BettFrost', y + hall(g, .5, SAAL, True) * .8, -26)
    bett('BettSterne', eins(kreis(hole('m:AMBForst_Night_LOOP_01'), s, 4, 5)) * .7 + band(wellen, 50, 1200) * .5, -27)
    d = np.zeros((n, 2))
    for k, b in enumerate((6, 21.5)): rund(d, filt(donner(6, .1, k + 7), 'lp', 420), b, .9)
    bett('BettSturm', band(wellen, 40, 6000) * .6 + eins(wind(s, 1.25, .2)) * .75 + regen * .4 + d * 1.6, -21)
    h = np.zeros((n, 2))
    for b in (4, 20): rund(h, st(horn(92.5, 3.0, 1, .35, .35), .7), b, .30)
    bett('BettNebel', band(wellen, 40, 520) * .7 + band(eins(kreis(hole('m:WATRLap_WaterLapping_LOOP_01'), s, 4, 5)), 80, 1800) * .16 + eins(wind(s, .3, .08)) * .12 + band(hall(h * .25, 1.6, FERN, True), 50, 700), -25)
    glut = band(rausch(n, 3.5, 30), 40, 500) * welle(n, 3, .5, 1); fl = band(rausch(n, 0), 900, 5000) * welle(n, 6, 0, 1) ** 3
    bett('Kamin', st(glut * .22 + fl * .03) + knistern(s, 7, 11) * 1.5, -28)


# ---------- Musik: D dorisch, 6/8, 72 Takte ----------
ACHTEL = 60 / 168; TAKT = 6 * ACHTEL; TAKTE = 72; LANG = TAKTE * TAKT
AKKORD = {'Dm': 'D F A', 'C': 'C E G', 'G': 'G B D', 'F': 'F A C', 'Am': 'A C E', 'Em': 'E G B', 'Dsus': 'D G A'}
FOLGE = {'I': 'Dm Dm C Dm', 'A': 'Dm C G Dm F C G Dm', 'B': 'F G Am C F G Dm Dsus', 'Z': 'Am G Dm Dm F C Em Am', 'C': 'Am Em F C Dm G Am Am', 'O': 'F G Dsus Dm'}
LIED = {
    'A': 'A4:2 D5:1 E5:2 F5:1|E5:3 C5:2 D5:1|B4:2 G4:1 B4:2 D5:1|A4:6|A4:2 C5:1 F5:2 E5:1|G5:3 E5:2 C5:1|D5:2 C5:1 B4:2 C5:1|D5:6',
    'A2': 'A4:2 D5:1 E5:1 F5:1 G5:1|E5:3 C5:2 D5:1|B4:1 C5:1 D5:1 G5:2 D5:1|A4:5 -:1|C5:2 F5:1 A5:2 G5:1|E5:2 G5:1 E5:2 C5:1|D5:1 E5:1 D5:1 B4:2 C5:1|D5:6',
    'B': 'F5:3 A5:3|G5:2 F5:1 D5:3|E5:3 C5:2 E5:1|G5:5 -:1|A5:2 G5:1 F5:2 C5:1|D5:2 E5:1 B4:3|D5:3 F5:2 E5:1|D5:5 -:1',
    'C': 'E5:3 A4:3|G4:2 A4:1 B4:3|C5:2 A4:1 F4:3|G4:5 -:1|D5:2 E5:1 F5:2 A5:1|G5:3 D5:2 B4:1|C5:2 B4:1 G4:2 B4:1|A4:5 -:1',
    'Z': '-:6|D5:3 B4:3|A4:6|-:6|A4:2 C5:1 F5:3|E5:4 D5:2|B4:6|-:6'}
# Abschnitt, Melodie, Stimme der Melodie, Dichte der Harfe, Fläche, Laute
TEILE = [('I', None, '', .8, .5, 0), ('A', 'A', 'laute', .8, .5, 0), ('A', 'A2', 'floete', 1.0, .8, .0), ('B', 'B', 'geige', .75, .9, .6), ('A', 'A', 'floete', .55, .7, .8), ('Z', 'Z', 'glocke', .5, .75, 0),
         ('C', 'C', 'floete', .8, .8, .7), ('B', 'B', 'laute+geige', 1.0, 1.0, .3), ('A', 'A2', 'harfe', .6, .6, .4), ('O', None, '', .7, .6, 0)]


def stimmen(ak, vorher):
    """Vier Töne, die nah an den vorigen liegen (ruhige Stimmführung)."""
    pool = [hz(n + str(o)) for o in (3, 4) for n in AKKORD[ak].split()]; pool = [f for f in pool if 140 < f < 460]; out = []
    for v in vorher: f = min((f for f in pool if f not in out), key=lambda q: abs(np.log2(q / v))); out.append(f)
    return out


def noten(text):
    b = 0
    for takt in text.split('|'):
        for t in takt.split(): n, d = t.split(':'); yield b, int(d), n; b += int(d)


def musik():
    n = int(LANG * SR); trocken = np.zeros((n, 2)); weich = np.zeros((n, 2)); t0 = 0; vor = [hz('D3'), hz('A3'), hz('D4'), hz('F4')]; r = np.random.default_rng(77); mensch = lambda: r.normal(0, .009)
    for art, mel, wer, dichte, flaeche, laute in TEILE:
        ak = FOLGE[art].split()
        for i, a in enumerate(ak):
            b = t0 + i * TAKT; tn = AKKORD[a].split(); grund = hz(tn[0] + '2'); grund *= 2 if grund < 70 else 1; leiter = [grund, grund * 2 ** (7 / 12), grund * 2] + [hz(x + '4') for x in tn] + [hz(tn[0] + '5')]
            muster = ([0, 2, 3, 4, 5, 4], [0, 1, 2, 4, 3, 5], [0, 2, 4, 5, 4, 3], [0, 3, 5, 6, 5, 3])[(i + r.integers(0, 2)) % 4]
            for k, m in enumerate(muster):
                if k and r.random() > dichte * (1.0 if k in (3,) else .82): continue
                f = leiter[m]; g = (.85 if k == 0 else .62 if k == 3 else .42) * r.uniform(.8, 1.1); w = np.clip(.38 + .05 * m, 0, 1); rund(trocken, st(zupf(f, 3.0, .25 + .3 * g, .5), w), (b + k * ACHTEL + mensch()) % LANG, g)
            if laute:
                for k in (0, 3) if i % 2 else (0, 3, 5):
                    for j, x in enumerate(tn): rund(trocken, st(zupf(hz(x + '3'), 1.8, .35, .3, .12, 'laute'), .68), (b + k * ACHTEL + j * .022 + mensch()) % LANG, laute * (.42 if k == 0 else .25))
            vor = stimmen(a, vor)
            for f in vor[1:]: rund(weich, streicher(f, TAKT, .62 * flaeche, .8, 1.3), b - .25)
            if flaeche > .55: rund(weich, streicher(grund, TAKT, .75 * flaeche, .6, 1.0, .7), b - .15)
        if mel:
            ns = [(b * ACHTEL, d * ACHTEL, x) for b, d, x in noten(LIED[mel]) if x != '-']
            for w in wer.split('+'):
                if w == 'floete':
                    phr = [[]]
                    for b, d, x in ns:
                        if phr[-1] and (b - (phr[-1][-1][0] + phr[-1][-1][1]) > .05 or len(phr[-1]) and b >= 4 * TAKT > phr[-1][0][0]): phr.append([])
                        phr[-1].append((b, d, hz(x)))
                    for p in phr: z = p[0][0]; rund(trocken, st(floete([(b - z, d - .02, f) for b, d, f in p], .72), .58), t0 + z)
                elif w == 'geige':
                    for b, d, x in ns: rund(weich, streicher(hz(x), d - .04, 1.15, .16 + .1 * (d > 1), .35, 1.5), t0 + b - .05)
                else:
                    for b, d, x in ns:
                        f = hz(x); y = {'laute': lambda: zupf(f, 2.4, .6, .4, .13, 'laute') * 1.15, 'harfe': lambda: zupf(f, 3.0, .6, .6) * 1.15, 'glocke': lambda: glocke(f * 2, 3.0, .3) * .045 + np.pad(zupf(f, 3.0, .4, .6), (0, 0)) * .9}[w](); rund(trocken, st(y, .55), t0 + b + mensch(), 1.0)
                        if w == 'laute' and d >= 3 and r.random() < .5: rund(trocken, st(zupf(f * .75 if x[0] != 'B' else f * .8, 2.0, .3, .3, .13, 'laute'), .6), t0 + b + .5 * d, .4)
        t0 += len(ak) * TAKT
    assert abs(t0 - LANG) < .01, t0 / TAKT
    y = hall(trocken + weich * .75, .34, SAAL, True); fertig('MusikTisch', y, -21)
    # Kampfschicht: gleiche Takte, gleiche Harmonien
    y = np.zeros((n, 2)); w = np.zeros((n, 2)); t0 = 0
    M = ((0, 1, 'b'), (2, .35, 'k'), (3, .7, 'm'), (5, .45, 'k')), ((0, 1, 'b'), (1, .25, 'k'), (2, .4, 'k'), (3, .75, 'm'), (4, .3, 'k'), (5, .5, 'm')), ((0, 1, 'b'), (3, .9, 'b'), (4, .4, 'k'), (5, .55, 'm')), ((0, 1, 'b'), (1.5, .5, 'm'), (3, .8, 'b'), (4, .5, 'm'), (4.5, .4, 'm'), (5, .6, 'm'), (5.5, .5, 'm'))
    satz = {c: [trommel(f * v, s, .5, .4) for v in (.98, 1.0, 1.03)] for c, f, s in (('b', 54, 1.7), ('m', 88, .9), ('k', 150, .45))}; takt = 0
    for art, *_ in TEILE:
        ak = FOLGE[art].split()
        for i, a in enumerate(ak):
            b = t0 + i * TAKT
            for k, g, c in M[3 if i % 4 == 3 else (0, 1, 2, 1)[(i + takt // 16) % 4]]: rund(y, st(satz[c][r.integers(0, 3)], {'b': .5, 'm': .36, 'k': .66}[c]), (b + k * ACHTEL + mensch() * .6) % LANG, g * .34)
            f = hz(AKKORD[a].split()[0] + '2'); f *= 2 if f < 70 else 1
            for k in range(6): q = f * (2 if k in (2, 5) else 1); rund(w, streicher(q, ACHTEL * .62, 2.3 if k in (0, 3) else 1.4, .025, .12, 1.7), b + k * ACHTEL)
            rund(w, streicher(f / 2 if f > 90 else f, TAKT, 1.1, .3, .6, .8), b - .05)
            if i % 4 == 0 and art in 'ABC':
                for j, x in enumerate(AKKORD[a].split()[::2]): rund(w, st(horn(hz(x + '3'), TAKT * 1.6, .16, .5, .8), .3 + .4 * j), b)
            takt += 1
        t0 += len(ak) * TAKT
    fertig('MusikKampf', hall(y + w * .8, .22, SAAL, True), -20)


def fertig(name, y, laut):
    """Musik: Gesamtlautheit setzen, Spitzen weich fangen, tiefen Müll weg."""
    y = band(y, 32, 15500); k = signal.sosfilt(signal.butter(2, 90, 'hp', fs=SR, output='sos'), y, axis=0); y = y * leise(laut) / np.sqrt((k ** 2).mean()); y = np.where(abs(y) > .55, np.sign(y) * (.55 + .35 * np.tanh((abs(y) - .55) / .35)), y); ausgabe(name, y, 5)


if __name__ == '__main__':
    os.makedirs(ZIEL, exist_ok=True); was = sys.argv[2:] or ['toene', 'betten', 'musik']
    for w in was: {'toene': toene, 'betten': betten, 'musik': musik}[w]()
