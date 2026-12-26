#!/usr/bin/env python3
"""Baut alle Klänge für Meridian: Töne, Raumton der Sternwarte, Weltmusik, Kampfschicht und Siegesmusik (OGG Vorbis, 44,1 kHz).

Aufruf:  python3 -I unity/werkzeuge/meridian/klang.py <Ordner für Aufnahmen> [toene|raumton|welt|kampf|sieg|messen ...]
Braucht: numpy scipy soundfile, dazu ffmpeg. Aufnahmen (alle CC0 1.0) werden beim ersten Mal geladen, Quellen: QUELLEN.
Die Musik spielt ein echtes Orchester aus Einzeltönen (Versilian Studios), die Komposition steht unten als Noten.
Musik und Raumton entstehen auf einem Kreis (Töne und Hall laufen über das Ende in den Anfang), deshalb gibt es keine Naht.
MusikWelt und MusikKampf haben auf die Probe genau dieselbe Länge, dasselbe Tempo und dieselben Harmonien.
"""
import os, re, subprocess, sys, urllib.parse, urllib.request
import numpy as np
import soundfile as sf
from scipy import signal
from scipy.fft import next_fast_len

SR = 44100
QUELLEN = {  # Kürzel: Adresse, alle CC0 1.0
    'o': 'sgossner/VSCO-2-CE/440300901dfe9275fd84e0b7763af1f8443ae62e/{}.wav',  # VSCO 2 Community Edition, Versilian Studios
    'v': 'sgossner/VCSL/c1ea7bcc3c7309650ab0da9d15c9cd1fbc4a4c7e/{}.wav',  # Versilian Community Sample Library
    'm': 'facebookincubator/Meta-open-sound/a35af6ccc89efbb119778d41d12db03ecafb3889/corpora/oculus-audio-pack/ogg/{}.ogg',  # Oculus Audio Pack, Meta
    'k': 'pigdevstudio/assets/65228c9234b16ae842597b239a6f284ad7ce6a4a/sandbox/audio/cassino_sfx/{}.ogg',  # Casino Audio, Kenney
    'i': 'Boyquotes/kenney-impact-sounds-for-godot/999dd1684873f8b020a3aa5b26e713da21688924/addons/kenney impact sounds/{}.ogg',  # Impact Sounds, Kenney
    'r': 'Robj1925/free-sfx-library/813cc8a0956de622a273504a2d173e1462894e3b/sounds/lavender-cc0-sounds/{}.ogg',  # rubberduck (80 RPG, 25 Bang, 75 Breaking, 100 Wood/Metal) und RPG Audio, Kenney
    'w': 'wyzowl/sfx-kit/92780e7ab0cdfb557497a988089c47f46e8c7412/sounds/{}.wav',  # sfx-kit, Wyzowl
}
HIER = os.path.dirname(os.path.abspath(__file__))
ZIEL = os.path.join(HIER, '..', '..', 'GameCreationHub', 'Assets', 'Spiele', 'meridian', 'Resources', 'MeridianTon')
AUFNAHMEN = sys.argv[1] if len(sys.argv) > 1 else '/tmp/meridian-aufnahmen'
rng = np.random.default_rng(1225)


# ---------- Werkzeug ----------
def hole(kurz):
    """'m:Name' laden, auf 44,1 kHz Stereo bringen."""
    a, n = kurz.split(':', 1); adresse = QUELLEN[a].format(n); p = os.path.join(AUFNAHMEN, a + '_' + re.sub(r'[^\w#.,-]+', '_', n) + adresse[-4:])
    if not os.path.exists(p):
        os.makedirs(AUFNAHMEN, exist_ok=True); urllib.request.urlretrieve('https://raw.githubusercontent.com/' + urllib.parse.quote(adresse), p + '.teil'); os.replace(p + '.teil', p)
    x, r = sf.read(p, always_2d=True); x = x[:, :2] if x.shape[1] > 1 else np.repeat(x, 2, 1)
    return x if r == SR else stimme(x, r / SR)


def stimme(x, tempo):
    """Tonhöhe über das Tempo ändern (tempo > 1 = höher und kürzer), ohne Spiegeltöne."""
    if abs(tempo - 1) < 1e-6: return x
    n = len(x); m = next_fast_len(n + 2048); z = max(1, int(round(m / tempo))); f = np.fft.rfft(np.concatenate([x, np.zeros((m - n,) + x.shape[1:])]), axis=0); k = z // 2 + 1
    f = f[:k] if len(f) >= k else np.concatenate([f, np.zeros((k - len(f),) + f.shape[1:])]); return np.fft.irfft(f, z, axis=0)[:int(n / tempo)] * (z / m)


def vorn(x, schwelle=0.012, vor=40):
    """Stille am Anfang weg."""
    a = abs(x).max(1) if x.ndim == 2 else abs(x); return x[max(0, int(np.argmax(a > schwelle * a.max())) - vor):]


def ton(kurz, tempo=1.0, hp=0, tp=0, von=0.0, dauer=None, aus=0.03):
    """Einzelton: Mono, Tonhöhe über Tempo, Filter, Ausschnitt, Pegel 1."""
    x = vorn(hole(kurz).mean(1))[int(von * SR):]
    if dauer: x = x[:int(dauer * SR * tempo)]
    x = stimme(x, tempo)
    if hp: x = filt(x, 'hp', hp)
    if tp: x = filt(x, 'lp', tp)
    x = x.copy(); n = min(len(x), int(aus * SR)); x[-n:] *= np.linspace(1, 0, n) ** 2; x[:20] *= np.linspace(0, 1, 20); return x / (abs(x).max() + 1e-9)


def leise(db): return 10 ** (db / 20)
def zeit(s): return np.arange(int(s * SR)) / SR
def filt(x, art, f, o=2): return signal.sosfilt(signal.butter(o, f, art, fs=SR, output='sos'), x, axis=0)
def huell(s, *p): return np.interp(zeit(s), [a for a, _ in p], [b for _, b in p])
def st(x, w=.5): return x if x.ndim == 2 else np.stack([x * np.cos(w * np.pi / 2), x * np.sin(w * np.pi / 2)], 1) * 1.414
def buehne(s): return np.zeros((int(s * SR), 2))


def lege(ziel, x, s=0.0, g=1.0, w=.5):
    """Dazulegen: Beginn s, Lautstärke g, Richtung w (0 links, 1 rechts)."""
    a = int(s * SR); x = st(x, w); n = min(len(x), len(ziel) - a)
    if n > 0: ziel[a:a + n] += g * x[:n]
    return ziel


def rund(ziel, x, s, g=1.0, w=.5):
    """Auf dem Kreis dazulegen: Was hinten übersteht, klingt vorn weiter."""
    x = st(x, w); n = len(ziel); a = int(round(s * SR)) % n; i = 0
    while i < len(x): k = min(n - a, len(x) - i); ziel[a:a + k] += g * x[i:i + k]; i += k; a = 0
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


def kreis(x, dauer, blende=3.0, von=0.0):
    """Aufnahme zur nahtlosen Schleife: Ende gleich laut in den Anfang geblendet."""
    a = int(von * SR); n = int(dauer * SR); b = int(blende * SR); y = x[a:a + n].copy(); rest = x[a + n:a + n + b]
    if len(rest) < b: raise ValueError('Aufnahme zu kurz')
    r = np.linspace(0, np.pi / 2, b)[:, None]; y[:b] = y[:b] * np.sin(r) + rest * np.cos(r); return y


def raum(dauer=2.2, vor=0.018, hell=5200, saat=3):
    """Synthetischer Raum (Stereo): frühe Echos und Nachhall, Höhen klingen schneller ab. Energie 1."""
    r = np.random.default_rng(saat); n = int((dauer * 1.25 + vor) * SR); t = np.arange(n) / SR; ir = np.zeros((n, 2)); an = np.minimum(1, t / .012)
    for c in range(2):
        for lo, hi, k in ((60, 250, 1.1), (250, 900, 1.0), (900, 2500, .78), (2500, max(hell, 3500), .52), (max(hell, 3500), 12000, .28)):
            x = signal.sosfilt(signal.butter(2, (lo, hi), 'bp', fs=SR, output='sos'), r.normal(size=n)); ir[:, c] += x / x.std() * 10 ** (-3 * t / (dauer * k)) * an * (1 if lo < 2500 else .6 * min(1, hell / 5200))
        ir[:, c] = np.roll(ir[:, c], int(vor * SR)); ir[:int(vor * SR), c] = 0
        for _ in range(9): ir[int(r.uniform(.006, .06) * SR), c] += r.choice([-1, 1]) * r.uniform(5, 18)
    return ir / np.sqrt((ir ** 2).sum(0).mean())


KLEIN = raum(.55, .006, 6500, 5); SAAL = raum(2.3, .022, 5200, 3); KUPPEL = raum(3.4, .034, 4200, 9)  # Tisch, Saal, Kuppel der Sternwarte


def hall(x, nass, ir, rund=False):
    """Hall dazu. rund = Ausklang läuft in den Anfang."""
    x = st(x); n = len(x); y = np.stack([signal.fftconvolve(x[:, c], ir[:, c]) for c in range(2)], 1)
    if rund: z = y[:n].copy(); z[:len(y) - n] += y[n:]; return x + nass * z
    return np.vstack([x, np.zeros((len(y) - n, 2))]) + nass * y


# ---------- Lautheit (ITU-R BS.1770) und Ausgabe ----------
def bewertet(x):
    """K-Bewertung wie bei LUFS."""
    def filter1(f0, q, g):
        k = np.tan(np.pi * f0 / SR); v = 10 ** (g / 20); vb = v ** .4996667741545416; a = 1 + k / q + k * k
        return [(v + vb * k / q + k * k) / a, 2 * (k * k - v) / a, (v - vb * k / q + k * k) / a, 1, 2 * (k * k - 1) / a, (1 - k / q + k * k) / a]
    k = np.tan(np.pi * 38.13547087602444 / SR); q = .5003270373238773; a = 1 + k / q + k * k
    return signal.sosfilt([filter1(1681.974450955533, .7071752369554196, 3.999843853973347), [1, -2, 1, 1, 2 * (k * k - 1) / a, (1 - k / q + k * k) / a]], x, axis=0)


def lufs(x, fenster=None):
    """Gesamtlautheit mit Tor (LUFS) oder, mit fenster in Sekunden, der lauteste Augenblick."""
    y = bewertet(st(x) if x.ndim == 1 else x); e = (y ** 2).sum(1); b = int((fenster or .4) * SR); e = np.pad(e, (0, max(0, b - len(e)))); s = np.concatenate([[0], np.cumsum(e)])
    p = (s[b:][::max(1, b // 4)] - s[:-b][::max(1, b // 4)]) / b; l = lambda v: -.691 + 10 * np.log10(v + 1e-12)
    if fenster: return l(p.max())
    p = p[l(p) > -70]; p = p[l(p) > l(p.mean()) - 10]; return l(p.mean())


def begrenze(x, spitze=0.84):
    """Spitzen unhörbar abfangen: vorausschauende Verstärkungsregelung statt Verzerren."""
    a = abs(x).max(1) if x.ndim == 2 else abs(x)
    if a.max() <= spitze: return x
    from scipy.ndimage import minimum_filter1d, uniform_filter1d
    g = np.minimum(1, spitze / np.maximum(a, 1e-9)); b = int(.004 * SR) | 1; g = uniform_filter1d(minimum_filter1d(g, b * 2 + 1, mode='wrap'), b, mode='wrap'); return x * (g[:, None] if x.ndim == 2 else g)


def ausgabe(name, x, guete):
    os.makedirs(ZIEL, exist_ok=True); p = os.path.join(ZIEL, name + '.ogg'); k = 1 if x.ndim == 1 else 2; roh = x.astype('<f4').tobytes()
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'f32le', '-ar', str(SR), '-ac', str(k), '-i', '-', '-c:a', 'libvorbis', '-q:a', str(guete), '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact', p], input=roh, check=True)
    print(f'{name:18s} {len(x) / SR:7.2f} s  Spitze {abs(x).max():.2f}  {os.path.getsize(p) // 1024} KB', flush=True)


def schreibe(name, x, laut, ende=None, guete=4, mono=False):
    """Ton fertig machen: lautester Augenblick (0,2 s, K-bewertet) auf laut + 3 LUFS (3 = gemeinsame Anhebung aller Töne), Stille hinten ab, kein Übersteuern."""
    x = filt(x, 'hp', 32); x = x.mean(1) if mono and x.ndim == 2 else x
    if ende: x = x[:int(ende * SR)]
    a = abs(x).max(1) if x.ndim == 2 else abs(x); x = x[:len(a) - int(np.argmax(a[::-1] > a.max() * .0012))].copy(); n = min(len(x) // 3, int(.35 * SR)); f = np.linspace(1, 0, n) ** 1.6; x[-n:] *= f[:, None] if x.ndim == 2 else f; x[:16] *= np.linspace(0, 1, 16)[:, None] if x.ndim == 2 else np.linspace(0, 1, 16)
    ausgabe(name, begrenze(x * leise(laut + 3 - lufs(x, .2))), guete)


# ---------- Orchester ----------
NAMEN = {'C': 0, 'C#': 1, 'D': 2, 'D#': 3, 'E': 4, 'F': 5, 'F#': 6, 'G': 7, 'G#': 8, 'A': 9, 'A#': 10, 'B': 11}
def midi(n): return NAMEN[n[:-1]] + 12 * (int(n[-1]) + 1)
def hz(m): return 440 * 2 ** ((m - 69) / 12)


# Name: Muster ({n} = Notenname, {v} = Anschlag leise|laut, {r} = Wechsel), Anschläge, Wechsel, Grundtöne, Versatz der Oktave in den Dateinamen
INSTRUMENTE = {
    'klavier': ('v:Chordophones/Zithers/Grand Piano, Steinway B/Sus/JHPiano_Sus_Close_{n}_{v}_rr1', ('vl2', 'vl3'), ('',), 'E1 G#1 C2 E2 G#2 C3 E3 G#3 C4 E4 G#4 C5 E5 G#5 C6 E6', 0),
    'geigen': ('o:Strings/Violin Section/susVib/VlnEns_susVib_{n}_{v}', ('v1', 'v2'), ('',), 'G2 A2 B2 D3 F#3 A3 C4 E4 G4 B4 D5', 1),
    'geigen_trem': ('o:Strings/Violin Section/Trem/VlnEns_Trem_{n}_{v}', ('v1', 'v2'), ('',), 'G2 A2 B2 D3 A3 C4 E4 G4 B4 D5', 1),
    'geigen_spic': ('o:Strings/Violin Section/Spic/VlnEns_Spic_{n}_{v}_{r}', ('v1', 'v2'), ('rr1', 'rr2'), 'G2 A2 B2 D3 F#3 A3 C4 E4 G4 B4 D5', 1),
    'bratschen': ('o:Strings/Viola Section/susvib/ViolaEns_susvib_{n}_{v}_1', ('v1', 'v2'), ('',), 'C2 D2 E2 G2 B2 D3 F3 A3 C4 E4 G4 B4 D5', 1),
    'bratschen_spic': ('o:Strings/Viola Section/spic/Violas_spic_{n}_{v}_{r}', ('v1', 'v2'), ('rr1', 'rr2'), 'C2 E2 G2 B2 D3 F3 A3 C4 E4', 1),
    'celli': ('o:Strings/Cello Section/susvib/susvib_{n}_{v}_1', ('v1', 'v3'), ('',), 'C1 E1 G1 B1 D2 F2 A2 C3 E3 G3 B3 D4 F4', 1),
    'celli_spic': ('o:Strings/Cello Section/spic/spic_{n}_{v}_{r}', ('v1', 'v2'), ('RR1', 'RR2'), 'C1 E1 G1 B1 D2 F2 A2 C3 E3 G3 B3', 1),
    'bass': ('o:Strings/Solo Contrabass/SusVib/BKCtbss_SusVib_{n}_{v}_rr1', ('v1', 'v3'), ('',), 'F#0 G0 A#0 C1 D1 E1 F#1 G#1 A1 C#2 E2', 1),
    'bass_spic': ('o:Strings/Solo Contrabass/Spic/BKCtbss_Spic_{n}_{v}_{r}', ('v1', 'v1'), ('rr1', 'rr2'), 'E0 F#0 G0 A#0 C1 D1 E1 F#1 G#1 A1', 1),
    'horn': ('o:Brass/F Horn/sus/MOHorn_sus_{n}_{v}_1', ('v1', 'v3'), ('',), 'C1 D#1 G1 A#1 D2 F2 A2 C3', 1),
    'trompete': ('o:Brass/Trumpet/sus/Sum_SHTrumpet_sus_{n}_{v}_rr1', ('v1', 'v3'), ('',), 'F2 A2 C3 D#3 G3 A#3 D4 F4', 1),
    'posaune': ('o:Brass/Tenor Trombone/sus/tenortbn_sus_{n}_{v}_1', ('v1', 'v3'), ('',), 'D#1 F1 A#1 D2 F2 C3 D#3 F3', 1),
    'tuba': ('o:Brass/Tuba/sus/Tuba3_sus_{n}_{v}_rr1_Mid', ('v1', 'v3'), ('',), 'A#0 D#1 F1 A#1 D2', 1),
    'harfe': ('v:Chordophones/Composite Chordophones/Concert Harp/KSHarp_{n}_{v}1', ('mf', 'f'), ('',), 'D2 F2 A2 E3 G3 B3 D4 F4 A4 C5 E5 G5 B5 D6 F6', 0),
    'glocken': ('v:Idiophones/Struck Idiophones/Glockenspiel/glock_{v}_{n}_01', ('medium', 'loud'), ('',), 'G4 C5 G5 C6 C7', 1),
    'vibra': ('v:Idiophones/Struck Idiophones/Vibraphone/Soft Mallets/Vibes_soft_{n}_{v}_rr1_Main', ('v2', 'v2'), ('',), 'F2 A2 C3 E3 G3 B3 D4 F4 A4 C5 E5', 1),
    'vibra_bogen': ('v:Idiophones/Struck Idiophones/Vibraphone/Bowed/Vibes_bowed_{n}_rr1_Main', ('', ''), ('',), 'A2 E3 G3 D4 A4 E5', 1),
    'roehren': ('v:Idiophones/Struck Idiophones/Tubular Bells 1/chimes_{n}_{v}', ('', 'ff'), ('',), 'D3 E3 G#3 A#3 C4 D4 E4', 1),
}
PAUKEN = {46.82: 'Timpani2', 49.48: 'Timpani3', 52.42: 'Timpani4', 54.58: 'Timpani5'}  # nachgemessen, die Aufnahmen liegen zwischen den Tasten (Timpani1 schwebt unsauber, deshalb nicht dabei)
gestimmt, roh_ton = {}, {}


def messe_hoehe(x, f):
    """Verstimmung in Cent (± 45) gegen f: Raster aus den ersten Obertönen über das Spektrum schieben."""
    y = x.mean(1)[int(.1 * SR):int(2.1 * SR)]; n = 1 << 19; s = abs(np.fft.rfft(y * np.hanning(len(y)), n)); c = np.arange(-45, 45.5, .5); w = np.zeros(len(c))
    for h in range(1, 9):
        if f * h > 9000: break
        i = f * h * 2 ** (c / 1200) * n / SR; lo = int(i[0]); z = s[lo:int(i[-1]) + 2]; w += np.interp(i, np.arange(lo, lo + len(z)), z / (s.max() * .02 + z.max())) * z.max() ** .5
    return c[int(np.argmax(w))]


def probe(inst, m, laut=0, wechsel=0):
    """Ein Orchesterton: nächste Aufnahme laden, Stille weg, Lautheit angleichen, auf Tonhöhe m stimmen."""
    muster, anschlag, rr, toene, versatz = INSTRUMENTE[inst]; wechsel %= len(rr); k = (inst, m, laut, wechsel)
    if k in gestimmt: return gestimmt[k]
    n = min(toene.split(), key=lambda q: abs(midi(q) + 12 * versatz - m)); kr = (inst, n, laut, wechsel)
    if kr not in roh_ton:
        v = {'D3': 'pp_rr3', 'E3': 'pp_rr1', 'G#3': 'p_rr2', 'A#3': 'pp_rr1', 'C4': 'p_rr1', 'D4': 'p_rr1', 'E4': 'pp_rr3'}[n] if inst == 'roehren' else anschlag[laut]
        kurz = 'spic' in inst; x = vorn(hole(muster.format(n=n, v=v, r=rr[wechsel])), .10 if kurz else .03, 60 if kurz else 200); grund = midi(n) + 12 * versatz
        cent = 0 if inst == 'roehren' else messe_hoehe(x, hz(grund))
        if inst.split('_')[0] in ('geigen', 'bratschen', 'celli', 'bass', 'horn'):  # Bogenstrich schwillt bis 0,4 s: so kürzen, dass jeder Ton pünktlich da ist
            e = np.sqrt(np.convolve(x.mean(1) ** 2, np.ones(882) / 882, 'same')); x = x[max(0, int(np.argmax(e > .5 * (e.max() if kurz else np.median(e[int(.3 * SR):int(1.2 * SR)])))) - int((.025 if kurz else .06) * SR)):]
        x = x * leise(-20 - lufs(x[:int(3 * SR)], .3)); x[:30] *= np.linspace(0, 1, 30)[:, None]; roh_ton[kr] = x, grund + cent / 100
    x, grund = roh_ton[kr]; y = stimme(x, 2 ** ((m - grund) / 12)); gestimmt[k] = y; return y


def spiel(inst, m, dauer, laut=0, an=.0, ab=.25, wechsel=0):
    """Ton auf Länge bringen: gehaltene Aufnahmen notfalls in der Mitte überblendet verlängern, ein- und ausblenden."""
    x = probe(inst, m, laut, wechsel); n = int((dauer + ab) * SR)
    if inst.split('_')[0] in ('geigen', 'bratschen', 'celli', 'bass', 'horn', 'trompete', 'posaune', 'tuba') and 'spic' not in inst and len(x) < n + int(.3 * SR):
        a, e = int(min(.9 * SR, len(x) * .3)), len(x) - int(.45 * SR); b = min(int(.35 * SR), (e - a) // 3); stueck = x[a:e]; y = x[:e].copy(); r = np.linspace(0, np.pi / 2, b)[:, None]
        while len(y) < n: y[-b:] = y[-b:] * np.cos(r) + stueck[:b] * np.sin(r); y = np.concatenate([y, stueck[b:]])
        x = y
    x = x[:n].copy()
    if an > 0: k = min(len(x), int(an * SR)); x[:k] *= (np.sin(np.linspace(0, np.pi / 2, k)) ** 2)[:, None]
    k = min(len(x), int(ab * SR)); x[-k:] *= (np.cos(np.linspace(0, np.pi / 2, k)) ** 2)[:, None]; return x


def pauke(m, laut=1.0, wechsel=0, wirbel=False):
    g = min(PAUKEN, key=lambda q: abs(q - m)); s = 'v3' if laut > .5 else 'v1'; n = f'Rolls/{PAUKEN[g]}_Roll_v3_rr1_Sum' if wirbel else f'{PAUKEN[g]}_Hit_{s}_rr{wechsel % 2 + 1}_Sum'; k = ('pauke', m, n)
    if k not in gestimmt: x = vorn(hole('o:Percussion/Timpani/' + n), .05, 60); gestimmt[k] = stimme(x * leise(-18 - lufs(x[:3 * SR], .3)), 2 ** ((m - g - .5 * wirbel) / 12))
    return gestimmt[k] * laut


def celesta(m, s=2.6, hart=.4):
    """Celesta: Stahlplatte über Holzresonator. Grundton trägt, kurze unharmonische Obertöne, weicher Filzhammer."""
    k = ('celesta', m, round(hart, 1))
    if k in gestimmt: return gestimmt[k]
    f = hz(m); t = zeit(s); y = np.zeros_like(t); d = 1.15 * (523 / f) ** .55
    for r, g, z in ((1, 1, 1), (2.003, .10, .55), (2.76, .22 * hart, .20), (4.01, .16 * hart, .22), (5.40, .14 * hart, .09), (8.93, .07 * hart, .04)):
        if f * r > 15000: continue
        for v in (-.35, .35): y += .5 * g * np.sin(2 * np.pi * (f * r + v) * t + r) * np.exp(-t / (d * z))
    klopf = filt(np.random.default_rng(m).normal(size=len(t)), 'bp', (500, 2600)) * np.exp(-t / .006) * .10; y = (y + klopf) * np.minimum(1, t / .0018); y[-3000:] *= np.linspace(1, 0, 3000)
    gestimmt[k] = st(y * leise(-20 - lufs(y, .3))); return gestimmt[k]


# ---------- Musik: e-Moll mit dorischen und lydischen Farben, 4/4, 40 Takte, 76 Schläge ----------
SCHLAG_N = 34800; SCHLAG = SCHLAG_N / SR; TAKT = 4 * SCHLAG; TAKTE = 40; LANG_N = TAKTE * 4 * SCHLAG_N; LANG = LANG_N / SR
AKKORD = {'Em9': 'E G B F#', 'Em': 'E G B', 'C7': 'C E G B', 'C': 'C E G', 'G': 'G B D', 'D/F#': 'F# A D', 'D': 'D F# A', 'Dsus': 'D G A', 'Am7': 'A C E G', 'Am': 'A C E', 'Bsus': 'B E F#', 'B': 'B D# F#', 'B7': 'B D# F# A',
          'Bm/F#': 'F# B D', 'Bm': 'B D F#', 'G/B': 'B D G', 'Em/G': 'G B E', 'F#o': 'F# A C E', 'Bsus7': 'B E F# A'}
# Teil: Harmonien (je Takt, '+' = zwei halbe Takte)
FORM = [('I', 'Em9 C7 Em9 C7+D'), ('A', 'Em9 C7 G D/F# Em9 C7 Am7 Bsus+B'), ('V', 'Em C7 G D/F# Am C7 Dsus+D Em9'), ('B', 'G Bm/F# C7 G/B Am Em/G F#o B7'), ('H', 'C D Bm Em C G/B Am7 Bsus7'), ('O', 'Em9 C7 Am7 Bsus+B')]
# Das Meridian-Thema: Quinte hinauf, None darüber, in Bögen zurück. Note:Schläge, | = Takt
LIED = {
    'A': 'E4:1 B4:2 F#5:1|E5:3 D5:.5 B4:.5|D5:1.5 B4:.5 G4:1 A4:1|A4:3 -:1|E4:1 B4:2 G5:1|F#5:2 E5:1 B4:1|C5:1.5 B4:.5 A4:1 G4:1|F#4:2 E4:1 D#4:1',
    'V': 'E4:1 B4:2 F#5:1|E5:2 G5:1 F#5:1|D5:1.5 B4:.5 D5:2|A5:3 F#5:1|E5:1.5 C5:.5 A4:1 C5:1|B4:1 E5:2 F#5:1|G5:2 F#5:1 D5:1|E5:4',
    'B': 'B4:3 D5:1|F#5:2 D5:2|E5:3 C5:1|D5:3 B4:1|C5:1 E5:1 A5:2|G5:2 F#5:1 E5:1|E5:1 C5:1 A4:2|B4:2 D#5:2',
    'H': 'E5:1 G5:2 B5:1|A5:3 F#5:1|F#5:1.5 D5:.5 B4:2|E5:1 B5:2 G5:1|E5:2 D5:1 B4:1|D5:2 B4:1 G4:1|C5:1 B4:1 A4:1 E4:1|F#4:2 E4:2',
    'O': 'E4:1 B4:3|-:4|E4:1 B4:3|F#4:2 D#4:2'}
# Gegenstimme der Celli unter der Wiederholung und dem Höhepunkt
GEGEN = {'V': 'G3:4|E3:2 G3:2|B3:3 A3:1|F#3:4|C4:3 B3:1|G3:2 E3:2|A3:4|G3:2 B3:2', 'H': 'G3:2 E3:2|F#3:2 A3:2|D3:2 F#3:2|G3:4|G3:2 E3:2|G3:2 D3:2|C4:2 G3:2|A3:2 E3:2'}


def takte():
    """Alle Harmonien der Reihe nach: Teil, Takt im Teil, Beginn (s), Dauer (s), Töne."""
    b = 0
    for teil, folge in FORM:
        for i, t in enumerate(folge.split()):
            h = t.split('+')
            for j, a in enumerate(h): yield teil, i, (b + i) * TAKT + j * TAKT / 2, TAKT / len(h), AKKORD[a].split()
        b += len(folge.split())
    assert b == TAKTE, b


def zweite(b): return round(b / TAKT * 2) % 2  # 1 = zweite Takthälfte
def beginn(teil): return sum(len(f.split()) for t, f in FORM[:[t for t, _ in FORM].index(teil)]) * TAKT


def noten(text, start):
    b = 0
    for t in text.replace('|', ' ').split():
        n, d = t.split(':'); d = float(d)
        if n != '-': yield start + b * SCHLAG, d * SCHLAG, midi(n)
        b += d


def stimmen(tn, vorher, tief, hoch):
    """Ruhige Stimmführung: jede Stimme geht zum nächsten freien Akkordton."""
    pool = [m for m in range(tief, hoch + 1) if m % 12 in {NAMEN[n] for n in tn}]; out = []
    for v in vorher: m = min((m for m in pool if m not in out), key=lambda q: (abs(q - v), q)); out.append(m)
    return out


def grundton(tn, tief): return tief + (NAMEN[tn[0]] - tief) % 12


def fertig(name, y, laut, guete=5):
    """Musik: Gesamtlautheit setzen, Spitzen unhörbar fangen, tiefen Müll weg, etwas Luft in die Höhen."""
    f = np.fft.rfftfreq(len(y), 1 / SR); y = np.fft.irfft(np.fft.rfft(band(y, 34, 16000), axis=0) * (1 + .45 / (1 + (3200 / np.maximum(f, 1)) ** 2))[:, None], len(y), axis=0); ausgabe(name, begrenze(y * leise(laut - lufs(y))), guete)


def welt():
    n = LANG_N; nah = np.zeros((n, 2)); fern = np.zeros((n, 2)); r = np.random.default_rng(76); mensch = lambda s=.007: r.normal(0, s)
    db = leise; vor = [52, 59, 64, 67]; hoch = [71, 76]
    # Dichte je Teil: Fläche der Streicher, Klavierbegleitung, Celesta-Uhrwerk
    MISCH = {'I': (-15.5, None, -12), 'A': (-17, -13.5, None), 'V': (-15, -14, -18), 'B': (-16, -14.5, -14.5), 'H': (-11.5, -11.5, -16), 'O': (-15, None, -12.5)}
    for teil, i, b, d, tn in takte():
        fl, kl, ce = MISCH[teil]; tz = [NAMEN[x] for x in tn]; schwell = 1 + .12 * np.sin(np.pi * i / 4)
        # Streicherfläche: vier Stimmen, dazu Kontrabass
        vor = stimmen(tn, vor, 48, 70)
        for k, m in enumerate(vor): rund(fern, spiel(('celli', 'celli', 'bratschen', 'bratschen')[k], m, d + .15, int(teil == 'H'), .55, .9), b - .30 + mensch(.02), db(fl - (0, 1, 1, 0)[k]) * schwell, (.72, .62, .42, .30)[k])
        g = grundton(tn, 28); g += 12 if g < 31 else 0
        rund(fern, spiel('bass', g, d, 0, .35, .7), b - .12, db(fl + 1.5), .6)
        if teil in 'BH': hoch = stimmen(tn, hoch, 69, 83); [rund(fern, spiel('geigen', m, d + .1, 0, .7, .9), b - .3, db(fl - 7), w) for m, w in zip(hoch, (.25, .4)) if teil == 'B']
        # Klavier: gebrochene Akkorde in Achteln, linke Hand trägt den Grundton
        if kl is not None:
            leiter = sorted(m for m in range(43, 72) if m % 12 in tz); tief = grundton(tn, 33 if teil == 'H' else 36); rund(nah, spiel('klavier', tief, d, int(teil == 'H'), 0, .5), b + mensch(), db(kl + 3.5), .36)
            if teil == 'H': rund(nah, spiel('klavier', tief + 12, d, 0, 0, .5), b + mensch(), db(kl + 1), .4)
            a = [m for m in leiter if m > tief + 5][:6]; muster = ((0, 1, 2, 3, 4, 3, 2, 1), (0, 2, 1, 3, 4, 2, 3, 1))[i % 2]
            for k in range(int(round(d / SCHLAG * 2))):
                if k == 0 and teil != 'H' or teil == 'A' and k in (3, 7) and i % 2 == 0: continue
                m = a[min(muster[k % 8], len(a) - 1)]; rund(nah, spiel('klavier', m, max(.4, d - k * SCHLAG / 2), 0, 0, .45), b + k * SCHLAG / 2 + mensch(), db(kl + (0 if k % 4 == 0 else -3.5 if k % 2 == 0 else -5) + r.uniform(-1, 1)), .30 + .012 * (m - 43))
        # Celesta: Uhrwerk aus 3+3+2 Achteln, dreht sich wie ein Planetengetriebe über dem Akkord
        if ce is not None:
            f = sorted(m for m in range(74, 92) if m % 12 in tz); muster = (0, 2, 4, 1, 3, 4, 2, 3)
            for k in range(int(round(d / SCHLAG * 2))):
                kk = k + 4 * zweite(b); laut = (0 if kk in (0, 3, 6) else -5) + r.uniform(-1.2, 1.2)
                if teil in 'VH' and kk not in (0, 3, 6): continue
                m = f[min(muster[(kk + (i % 2)) % 8], len(f) - 1)]; rund(nah, celesta(m, 2.6, .35 + .03 * laut), b + k * SCHLAG / 2 + mensch(.005), db(ce + laut), .66 + .05 * np.sin(k))
        if teil in 'IO' and i in (0, 2): rund(fern, spiel('vibra_bogen', 76 if i else 71, TAKT * 1.8, 0, .5, 1.5), b, db(-12), .3)
        if teil in 'BH' and i % 4 == 0:  # Harfe streicht den Akkord hinauf
            for k, m in enumerate([m for m in range(47, 84) if m % 12 in tz][:9]): rund(fern, spiel('harfe', m, 2.6), b - .34 + k * .042, db(-19 + .5 * k), .75 - .02 * k)
    # Thema
    def linie(inst, text, start, laut, okt=0, w=.5, schicht=0, an=.07, ziel=None):
        ziel = fern if ziel is None else ziel
        for b, d, m in noten(text, start): rund(ziel, spiel(inst, m + okt, d + .04, schicht, an, .28), b - .05, db(laut) * (1.12 if d >= 1.5 * SCHLAG else .96), w)
    def tasten(text, start, laut, okt=0, w=.48, schicht=1):
        for b, d, m in noten(text, start): rund(nah, spiel('klavier', m + okt, d + .1, schicht, 0, .4), b + mensch(.009), db(laut + (1 if d > SCHLAG else 0) + r.uniform(-.7, .7)), w)
    tasten(LIED['A'], beginn('A'), -6); tasten(LIED['A'].split('|')[1] + '|' + LIED['A'].split('|')[2], beginn('A') + TAKT, -18, 12, .55, 0)
    linie('geigen', LIED['V'], beginn('V'), -5, 0, .34); linie('bratschen', LIED['V'], beginn('V'), -13, -12, .5); linie('celli', GEGEN['V'], beginn('V'), -12, 0, .7, 0, .14)
    linie('celli', LIED['B'], beginn('B'), -6.5, -12, .62, 0, .09); tasten(LIED['B'], beginn('B'), -13, 0, .45, 0); linie('geigen', '|'.join(LIED['B'].split('|')[4:]), beginn('B') + 4 * TAKT, -10.5, 0, .32)
    linie('geigen', LIED['H'], beginn('H'), -4, 0, .32, 1); linie('bratschen', LIED['H'], beginn('H'), -11, -12, .55, 1); linie('horn', '|'.join(LIED['H'].split('|')[:4]), beginn('H'), -14.5, -24, .7, 0, .12); linie('celli', GEGEN['H'], beginn('H'), -11, 0, .68, 1, .12)
    tasten(LIED['O'], beginn('O'), -11, 0, .5, 0)
    # Farben: Glockenspiel als Sterne auf langen Tönen, ferne Hörner, Beckenschwellen, leise Pauke
    for t, takt, schlag, ns in (('A', 3, 1, 'A5 D6 F#6'), ('A', 7, 2.5, 'F#6 B5'), ('V', 3, 1, 'D6 A6'), ('V', 7, 1, 'B5 E6 F#6 B6'), ('B', 3, 1, 'D6 G6'), ('H', 3, 1.5, 'E6 B6'), ('O', 1, 1, 'E6 G6 B6'), ('O', 3, 0, 'F#6')):
        for k, x in enumerate(ns.split()): rund(fern, spiel('glocken', midi(x), 3.0, 0, 0, 1), beginn(t) + takt * TAKT + (schlag + k * .5) * SCHLAG, db(-18 - k), .7 - .1 * k)
    for t, takt, ns in (('V', 4, 'A2 E3'), ('V', 6, 'D3 A3'), ('B', 0, 'G2 D3'), ('B', 4, 'A2 E3'), ('H', 4, 'C3 G3'), ('O', 0, 'E3 B3')):
        for k, x in enumerate(ns.split()): rund(fern, spiel('horn', midi(x), TAKT - .3, 0, .6, .8), beginn(t) + takt * TAKT - .1, db(-15), .64 + .1 * k)
    becken = hole('v:Idiophones/Struck Idiophones/Suspended Cymbal 2/susCymb2_cresc_4s'); becken = becken / abs(becken).max(); spitze = np.argmax(np.convolve((becken ** 2).sum(1), np.ones(4410), 'same')) / SR
    for t, g in (('B', -29), ('H', -22), ('A', -31)): rund(fern, becken, beginn(t) - spitze, db(g), .45)
    for t, m in (('H', 48), ('H', 50), ('B', 43)): rund(fern, pauke(m, .5), beginn(t) + (TAKT if m == 50 else 0), db(-9), .55)
    y = hall(nah, .16, SAAL, True) + hall(fern, .34, KUPPEL, True); fertig('MusikWelt', y, -18)


def kampf():
    n = LANG_N; nah = np.zeros((n, 2)); fern = np.zeros((n, 2)); r = np.random.default_rng(77); mensch = lambda s=.004: r.normal(0, s); db = leise; S = SCHLAG / 4
    KRAFT = {'I': -4, 'A': -2.5, 'V': -1, 'B': -1.5, 'H': 0, 'O': -3}; hoch = [76, 79]
    betont = (0, 3, 6, 8, 11, 14)  # 3+3+2, zweimal je Takt
    snare = [stimme(vorn(hole(f'v:Membranophones/Struck Membranophones/Snare Drum, Rope Tension/Low/RopeSnare_low_ns_Main_{q}')), .82) for q in ('vl1_rr2', 'vl1_rr3', 'vl2_rr1', 'vl2_rr2')]; snare = [x * leise(-20 - lufs(x, .2)) for x in snare]
    gross = [vorn(hole(f'v:Membranophones/Struck Membranophones/Bass Drum 2/bassdrum_hit_{q}')) for q in ('mf1', 'mf2', 'mp1')]; gross = [x * leise(-18 - lufs(x, .3)) for x in gross]
    for teil, i, b, d, tn in takte():
        k0 = db(KRAFT[teil]); tz = [NAMEN[x] for x in tn]; g = grundton(tn, 36); quinte = min((m for m in range(g + 5, g + 11) if m % 12 in tz), key=lambda m: abs(m - g - 7), default=g + 12); slots = int(round(d / S)); ab = 8 * zweite(b)
        for q in range(slots):
            s = q + ab; stark = s in betont; m = {3: g + 12, 6: quinte, 11: g + 12, 14: quinte}.get(s, g); laut = (0 if s in (0, 8) else -1.5 if stark else -8.5) + r.uniform(-.8, .8)
            rund(nah, spiel('celli_spic', m, .55, int(stark), 0, .12, q), b + q * S + mensch(), db(-9 + laut) * k0, .66)
            if stark: rund(nah, spiel('bass_spic', g - 12 if g - 12 >= 28 else g, .6, 0, 0, .2, q), b + q * S + mensch(), db(-8 + laut) * k0, .58)
            if teil in 'VBH' and s % 2 == 0:  # Bratschen: Akkordtöne in Achteln
                a = [x for x in range(55, 72) if x % 12 in tz]; rund(nah, spiel('bratschen_spic', a[(0, 1, 2, 1, 3, 1, 2, 1)[s // 2] % len(a)], .5, 0, 0, .15, q // 2), b + q * S + mensch(), db(-15 + (0 if stark else -4)) * k0, .40)
            wirbel = i % 4 == 3 and s >= 8; tupf = (-20 + (s - 8) * 1.1) if wirbel else (-20.5 if stark else -28)
            rund(nah, snare[(q % 2) + (2 if stark or wirbel else 0)], b + q * S + mensch(), db(tupf) * k0, .46)
        gp = 45 + (tz[0] - 9) % 12  # Pauke auf dem Grundton
        for s, l in ((0, 0), (6, -6), (14, -5)) if i % 2 == 0 else ((0, -1), (8, -4), (11, -6), (14, -3)):
            if ab <= s < ab + slots: rund(fern, pauke(gp, .9 if s == 0 else .7, i + s), b + (s - ab) * S + mensch(), db(-6 + l) * k0, .5)
        if ab == 0: rund(fern, gross[i % 3], b + mensch(), db(-7 if i % 4 == 0 else -11) * k0, .5)
        # Tiefes Blech: Quinten, die jeden zweiten Takt anschwellen
        if i % 2 == 0 or ab:
            for m, w, inst, l in ((g if g > 38 else g + 12, .7, 'posaune', -15), (quinte + (12 if g <= 38 else 0), .78, 'posaune', -17), (g - 12 if g - 12 >= 34 else g, .62, 'tuba', -14)): rund(fern, spiel(inst, m, d - .15, 0, TAKT * .45, .35), b, db(l) * k0, w)
        # Geigen: Tremolo über den Dächern, im Höhepunkt das Thema in Staccato-Achteln
        if teil in 'BHO': hoch = stimmen(tn, hoch, 71, 86); [rund(fern, spiel('geigen_trem', m, d + .1, 0, .5, .6), b - .1, db(-16) * k0, w) for m, w in zip(hoch, (.25, .38))]
    for t, okt, laut in (('V', 0, -14.5), ('H', 0, -9)):
        for b, d, m in noten(LIED[t], beginn(t)):
            for q in range(max(1, int(round(d / (SCHLAG / 2))))): rund(nah, spiel('geigen_spic', m + okt, .5, int(t == 'H'), 0, .15, q), b + q * SCHLAG / 2 + mensch(), db(laut - (0 if q == 0 else 4)), .3)
    for takt, m, w in ((0, 'C3 G3', .6), (1, 'D3 A3', .6), (2, 'B2 F#3', .6), (3, 'E3 B3', .6), (4, 'C3 G3', .6), (5, 'G2 D3', .6)):
        for x in m.split():
            for s, l in ((0, 0), (3, -3), (6, -2)): rund(fern, spiel('horn', midi(x), .22, 1, 0, .16), beginn('H') + takt * TAKT + s * S, db(-9.5 + l), w)
    becken = hole('v:Idiophones/Struck Idiophones/Suspended Cymbal 2/susCymb2_cresc_2.5s2'); becken = becken / abs(becken).max(); spitze = np.argmax(np.convolve((becken ** 2).sum(1), np.ones(4410), 'same')) / SR
    for t, g in (('A', -25), ('V', -22), ('B', -23), ('H', -17), ('O', -26), ('I', -26)): rund(fern, becken, beginn(t) - spitze, db(g), .55)
    for t, m in (('H', 47), ('I', 47)):  # Paukenwirbel führt in den Höhepunkt und zurück an den Anfang
        x = spiel_wirbel(m, 1.5 * TAKT); rund(fern, x, beginn(t) - 1.5 * TAKT, db(-9))
    y = hall(nah, .14, SAAL, True) + hall(fern, .30, KUPPEL, True) * .9; fertig('MusikKampf', y, -18)


def spiel_wirbel(m, d):
    """Paukenwirbel mit Schwellung, genau d Sekunden bis zum Schlag."""
    x = pauke(m, 1, 0, True); n = int(d * SR)
    while len(x) < n: b = SR // 2; r = np.linspace(0, np.pi / 2, b)[:, None]; x = np.concatenate([x[:-b], x[-b:] * np.cos(r) + x[SR:SR + b] * np.sin(r), x[SR + b:]])
    x = x[:n + SR // 3].copy(); x[:n] *= (np.linspace(.03, 1, n) ** 1.7)[:, None]; x[n:] *= np.linspace(1, 0, len(x) - n)[:, None]; return x


def sieg():
    """Siegesmusik: C, D, E-Dur. Das Thema steht im Blech und leuchtet am Ende in Dur."""
    s = 11.4; nah = buehne(s); fern = buehne(s); T = .5; db = leise
    def satz(b, d, ns, laut, an=.02, ab=.3, schicht=1):
        for inst, x, w in ns: lege(fern, spiel(inst, midi(x), d, schicht, an, ab), b, db(laut), w)
    # Auftakt: Quinte hinauf wie im Thema
    satz(.0, T * .9, (('trompete', 'E4', .4), ('horn', 'E3', .65), ('posaune', 'E3', .72)), -10); satz(T, T * 2.4, (('trompete', 'B4', .4), ('horn', 'B3', .65), ('posaune', 'G3', .72), ('tuba', 'E2', .6)), -9)
    satz(T * 3.5, T * .45, (('trompete', 'B4', .4), ('horn', 'G3', .6)), -11)
    satz(T * 4, T * 1.9, (('trompete', 'E5', .4), ('trompete', 'G4', .32), ('horn', 'C4', .65), ('horn', 'G3', .6), ('posaune', 'C3', .72), ('tuba', 'C2', .6)), -9)
    satz(T * 6, T * 1.9, (('trompete', 'F#5', .4), ('trompete', 'A4', .32), ('horn', 'D4', .65), ('horn', 'A3', .6), ('posaune', 'D3', .72), ('tuba', 'D2', .6)), -8.5)
    satz(T * 8, 3.6, (('trompete', 'G#5', .42), ('trompete', 'B4', .32), ('trompete', 'E5', .37), ('horn', 'E4', .65), ('horn', 'B3', .6), ('posaune', 'E3', .72), ('posaune', 'G#3', .75), ('tuba', 'E2', .6)), -8.5, .02, 1.6)
    for b, d, ns in ((0, T * 3.9, 'E2 E3 B3 G4'), (T * 4, T * 1.95, 'C2 G3 E4 C5'), (T * 6, T * 1.95, 'D2 A3 F#4 D5'), (T * 8, 4.4, 'E2 B2 E3 B3 G#4 B4 E5 G#5')):
        for k, x in enumerate(ns.split()): m = midi(x); lege(fern, spiel('bass' if m < 41 else 'celli' if m < 57 else 'bratschen' if m < 66 else 'geigen', m, d, 1, .06, 2.2 if d > 4 else .3), b, db(-11), .7 - .055 * k)
    for b, m, l in ((0, 40, -9), (T, 40, -5), (T * 4, 48, -5), (T * 6, 50, -4), (T * 7.5, 47, -9), (T * 8, 40, -1)): lege(fern, pauke(m, 1, int(b * 9)), b, db(l))
    lege(fern, spiel_wirbel(47, T * 2), T * 6, db(-9))
    x = hole('v:Idiophones/Struck Idiophones/Clash Cymbals 1/cymbal_crash1_mf1'); lege(fern, vorn(x) / abs(x).max(), T * 8, db(-15))
    for k, x in enumerate('E4 G#4 B4 E5 G#5 B5 E6 G#6 B6'.split()): lege(nah, spiel('harfe', midi(x), 3.5), T * 8 + k * .055, db(-12), .3 + .05 * k)
    for k, x in enumerate('B5 E6 F#6 B6 G#6 E6 B6'.split()): lege(nah, celesta(midi(x), 3.0, .4), T * 8 + .5 + k * T / 2, db(-13 - .8 * k), .6 - .05 * k); lege(nah, spiel('glocken', midi(x), 3.0, 0, 0, 1), T * 8 + .5 + k * T / 2, db(-19 - .8 * k), .6 - .05 * k)
    for b, x, l in ((T * 8, 'E4', -13), (T * 10, 'B4', -16)): lege(fern, spiel('roehren', midi(x), 6, 1, 0, 2), b, db(l), .35)
    y = hall(nah, .2, SAAL)[:int(s * SR)] + hall(fern, .4, KUPPEL)[:int(s * SR)]; y *= huell(s, (0, 1), (7.6, 1), (s, 0))[:, None] ** 1.5; schreibe('MusikSieg', y, -16.5, guete=5)


# ---------- Töne: eine Schlacht aus Zinnfiguren auf einem Atlas, klein und edel ----------
BD = 'v:Membranophones/Struck Membranophones/Bass Drum 1/BDrumNew_hit_{}_Sum'
SN = 'v:Membranophones/Struck Membranophones/Snare Drum, Rope Tension/Low/RopeSnare_low_{}'
IDIO = 'v:Idiophones/Struck Idiophones/'


def knall(kopf, bauch, f0, f1, hell, r):
    """Pulverknall im Kleinen: Riss, fallender Druckton, Rauchfahne. kopf und bauch = Abklingzeiten in Sekunden."""
    t = zeit(max(.4, bauch * 7)); n = r.normal(size=len(t)); druck = np.sin(2 * np.pi * np.cumsum(f1 + (f0 - f1) * np.exp(-t / (bauch * .5))) / SR) * np.exp(-t / bauch)
    riss = filt(n, 'bp', (900, hell), 1) * np.exp(-t / kopf); rauch = filt(r.normal(size=len(t)), 'bp', (180, hell * .35), 1) * np.exp(-t / (bauch * 1.3)) * np.minimum(1, t / .004)
    return np.tanh((druck * .8 + riss * .75 + rauch * .5) * 1.1) * np.minimum(1, t / .0004)


def flug(s, f, r, nah=.5):
    """Kleiner Propeller im Vorbeiflug: Zündungen mit Obertönen, Doppler, Wandern von links nach rechts."""
    t = zeit(s); x = (t - s * nah) * 2.6; ab = np.sqrt(1 + x ** 2); tempo = 1 - .16 * x / ab; ph = np.cumsum(f * tempo * (1 + .004 * np.sin(2 * np.pi * 5.3 * t))) / SR; y = np.zeros_like(t)
    for h in range(1, 26): y += np.sin(2 * np.pi * h * ph + h * h * .7) / h ** .75 * (1.5 if h % 3 == 0 else 1) * np.exp(-h * f / 1900) * (1 + .25 * np.sin(2 * np.pi * ph / 3 + h))
    luft = filt(r.normal(size=len(t)), 'bp', (300, 3200), 1) * (.6 + .4 * np.sin(2 * np.pi * ph)); y = (y * .5 + luft * .45) / ab ** 1.5; dumpf = filt(y, 'lp', 700); hell = np.clip(1.25 / ab, 0, 1); y = dumpf + (y - dumpf) * hell
    w = .5 + .42 * x / ab; return np.stack([y * np.cos(w * np.pi / 2), y * np.sin(w * np.pi / 2)], 1) * huell(s, (0, 0), (.35, 1), (s - .7, 1), (s, 0))[:, None]


def wind(s, r, boe=(.35, .6)):
    """Windstoß: Bänder schwellen nacheinander, oben ein Pfeifen."""
    n = int(s * SR); t = zeit(s); y = np.zeros((n, 2)); e = np.exp(-((t - s * boe[0]) / (s * .24)) ** 2) + .8 * np.exp(-((t - s * boe[1]) / (s * .18)) ** 2)
    for lo, hi, g in ((70, 240, .8), (240, 600, .8), (600, 1300, .5), (1300, 3000, .26), (3000, 7000, .08)):
        for c in range(2): y[:, c] += filt(r.normal(size=n), 'bp', (lo, hi), 1) * 2.2 * g * e ** (1 + lo / 1500) * welle(n, 2.5, .5, 1)
    for f in (520, 790): p = 2 * np.pi * np.cumsum(f * (.85 + .3 * e) * welle(n, 3, .97, 1.03)) / SR; y += st(np.sin(p) * e ** 3 * .05, .35 if f < 600 else .65)
    return y


def spieler(r):
    """Kurzform für Orchestertöne in einem Ton: (Ziel, Instrument, Note, Beginn, Dauer, dB, Richtung)."""
    def p(y, inst, note, b, d, laut, w=.5, schicht=0, an=.0, ab=.4): lege(y, celesta(midi(note), 2.6, .4) if inst == 'celesta' else spiel(inst, midi(note), d, schicht, an, ab), b, leise(laut), w)
    return p


def toene(nur=None):
    r = np.random.default_rng(1870); p = spieler(r); s = lambda name, *a, **k: schreibe(name, *a, **k) if not nur or name.rstrip('123') in nur else None; will = lambda *n: not nur or any(x in nur for x in n)
    u = lambda a, b: r.uniform(a, b)
    # Bedienung: Messing, Papier, Holz
    for i, (n, v) in enumerate((('click-latch-soft', 1.0), ('click-toggle-soft', .92), ('click-latch-soft', 1.12))):
        if will('Klick'): y = buehne(.3); lege(y, ton('w:interface/' + n, v, 120, 9000), 0, .8); lege(y, ton(f'i:impact_wood_light_00{i}', 1.5, 200, 5000, dauer=.12, aus=.08), 0, .35); s(f'Klick{i + 1}', y, -25, mono=True)
    if will('Fehler'):
        y = buehne(1.2)
        for b, n in ((0, 'B2'), (.13, 'B2')): lege(y, ton(f'{IDIO}Marimba/Marimba_hit_Outrigger_{n}_med_01', .5 ** (1 / 12) if b else 1, tp=2600, aus=.3, dauer=.6), b, .9 if b else .7); lege(y, ton('i:impact_wood_light_001', .8), b, .25)
        s('Fehler', hall(y, .10, KLEIN), -22, 1.1, mono=True)
    for i, n in enumerate(('B5', 'F#5')):
        if will('Waehlen'): y = buehne(1.1); p(y, 'celesta', n, .01, 1, -2); p(y, 'glocken', n, .01, .8, -14); lege(y, ton('k:cardPlace1', 1.2, 300), 0, .16); s(f'Waehlen{i + 1}', hall(y, .12, KLEIN), -24, .9)
    for i, (n, v) in enumerate((('r:kenney_rpgaudio/Audio/bookFlip1', .95), ('r:kenney_rpgaudio/Audio/bookFlip3', 1.0))):
        if will('Papier'): y = buehne(1.2); lege(y, ton(n, v, 120, 11000), 0, .8, .42); lege(y, ton(f'k:cardSlide{i + 2}', .85), .05, .35, .6); s(f'Papier{i + 1}', hall(y, .06, KLEIN), -24, 1.1)
    # Figuren
    for i in range(3):  # Zinnfuß auf Pappe und Holz
        if will('Truppe'):
            y = buehne(.7); lege(y, ton('k:chipLay' + str(i + 1), (.95, 1.05, .88)[i], 150), 0, .55); lege(y, ton(f'i:impact_wood_light_00{i + 1}', 1.05), .002, .6); lege(y, ton(f'i:impact_tin_medium_00{i}', 1.55, 900, dauer=.3, aus=.2), .001, .16); lege(y, ton(f'i:impact_soft_medium_00{i}', 1.0), 0, .35); s(f'Truppe{i + 1}', hall(y, .09, KLEIN), -22, .6, mono=True)
        if will('Marsch'):  # kleine Kolonne im Gleichschritt, Landsknechtstrommel nur gehaucht
            y = buehne(2.2); T = .235 + .01 * i
            for k in range(8):
                for m in range(4): lege(y, ton(f'i:footstep_concrete_00{(k + m + i) % 5}', u(1.35, 1.75), 180, 7000), .02 + k * T + abs(u(-.004, .028)), u(.16, .30) * (1 if k % 2 == 0 else .8), .2 + .6 * (k / 8) * .5 + .12 * m)
                lege(y, ton(f'r:80-CC0-RPG-SFX/chain_0{k % 3 + 1}', 1.6, 1500, dauer=.1, aus=.08), .02 + k * T, .035)
                for q, g in ((0, .30 if k % 4 == 0 else .16),) + (((.5, .10), (.75, .13)) if k % 4 == 3 else ()): lege(y, ton(SN.format(f'ns_Main_vl1_rr{2 + k % 2}'), 1.12), .02 + (k + q) * T, g, .5)
            s(f'Marsch{i + 1}', hall(y, .10, KLEIN), -23, 2.1)
    # Würfel: echte Würfel auf Holz
    for i in range(3):
        if will('WuerfelRollen'):
            y = buehne(1.8); lege(y, ton(f'k:dieShuffle{i + 1}', 1, 90, dauer=.55, aus=.12), 0, .85, .42); lege(y, ton(f'k:diceThrow{i + 1}', .96, 80), .52, .85, .5)
            for k in range(3): lege(y, ton(f'k:dieThrow{(i + k) % 3 + 1}', u(.9, 1.06), 80), .55 + k * u(.05, .10), .42, .25 + .25 * k)
            for k in range(5): lege(y, ton(f'i:impact_wood_light_00{(k + i) % 5}', u(1.1, 1.35), 150), .60 + .34 * (1 - .72 ** k) / .28 * .42 + u(0, .02), .32 * .74 ** k, u(.3, .7))
            s(f'WuerfelRollen{i + 1}', hall(y, .08, KLEIN), -20, 1.7)
        if will('WuerfelLiegt'): y = buehne(.6); lege(y, ton(f'i:impact_wood_light_00{i + 2}', (1.0, .92, 1.08)[i], 90), 0, .75); lege(y, ton(f'i:impact_soft_medium_00{i + 1}', .95), 0, .4); lege(y, ton(f'k:dieThrow{i + 1}', 1.05, 200, dauer=.12, aus=.06), .035, .28); s(f'WuerfelLiegt{i + 1}', hall(y, .08, KLEIN), -20, .5, mono=True)
        # Gefecht
        if will('Schuss'): y = buehne(.8); lege(y, knall(.011 + .003 * i, .038, 420 + 40 * i, 130, 5200 - 400 * i, r), .0, .9); lege(y, ton(SN.format(f'ns_Main_vl2_rr{i % 2 + 1}'), 1.5, 400, 6000, dauer=.12, aus=.08), 0, .28); lege(y, ton('i:impact_tin_medium_003', 2.1, 1800, dauer=.15, aus=.1), .004, .05); s(f'Schuss{i + 1}', hall(y, .22, KLEIN), -20, .75)
        if will('Kanone'): y = buehne(1.6); lege(y, knall(.02, .10, 190 - 15 * i, 52 + 3 * i, 3000, r), 0, .85); lege(y, ton(BD.format(f'v3_rr{i % 2 + 1}'), 1.15 + .06 * i, 35, aus=.4, dauer=1.0), 0, .6); lege(y, ton(f'r:25-CC0-bang-sfx/cannon_0{i + 1}', 1.35, 60, 3800, dauer=.8, aus=.4), 0, .22); s(f'Kanone{i + 1}', hall(y, .11, SAAL), -18, 1.7)
        if will('Einschlag'):
            y = buehne(1.2); lege(y, ton(f'i:impact_soft_heavy_00{i}', .85), 0, .75); lege(y, ton(f'i:impact_mining_00{i + 1}', .95, tp=6500), .002, .38)
            for k in range(6): lege(y, ton(f'r:80-CC0-RPG-SFX/stones_0{k % 4 + 1}', u(1.2, 1.8), 350, 8000, dauer=.25, aus=.15), .05 + .07 * k + u(0, .04), .20 * .75 ** k, u(.2, .8))
            s(f'Einschlag{i + 1}', hall(y, .12, KLEIN), -20, 1.1)
        if will('Explosion'):
            y = buehne(2.2); lege(y, knall(.03, .16, 150, 42 + 3 * i, 2600, r), 0, .9); t = zeit(1.6); gr = filt(r.normal(size=len(t)), 'lp', 420, 1) * np.exp(-t / .32) * np.minimum(1, t / .01); lege(y, gr * 1.6, .01, .8); lege(y, ton(BD.format(f'v5_rr{i % 2 + 1}'), 1.0, 32, dauer=1.4, aus=.7), 0, .5)
            for k in range(11): lege(y, ton(f'r:80-CC0-RPG-SFX/stones_0{(k + i) % 4 + 1}', u(1.0, 1.9), 300, 7500, dauer=.3, aus=.2), .12 + .85 * u(0, 1) ** 1.5, .15 * u(.4, 1), u(.1, .9))
            for k in range(3): lege(y, ton(f'i:impact_tin_medium_00{(k + i) % 5}', u(1.5, 2.0), 900, dauer=.3, aus=.2), .35 + .2 * k + u(0, .1), .07, u(.2, .8))
            s(f'Explosion{i + 1}', hall(y, .14, SAAL), -17, 2.4)
        if will('Fallen'):  # Zinnfigur kippt, schlägt auf und schaukelt sich aus
            y = buehne(1.2); lege(y, ton(f'i:impact_wood_light_00{i}', 1.15), 0, .5); lege(y, ton(f'i:impact_tin_medium_00{i + 1}', 1.35 + .1 * i, 500, dauer=.4, aus=.3), 0, .45); lege(y, ton('k:chipLay' + str(i + 1), .9), 0, .3); b = 0; d = .155 + .02 * i; g = .34
            for k in range(8): b += d; d *= .74; g *= .76; lege(y, ton(f'i:impact_tin_medium_00{(i + k) % 5}', u(1.5, 1.7), 700, dauer=.16, aus=.12), b, g * .5); lege(y, ton('i:impact_wood_light_003', u(1.4, 1.6)), b, g * .55)
            s(f'Fallen{i + 1}', hall(y, .11, KLEIN), -22, 1.1, mono=True)
    # Ereignisse: alles in e-Moll / G-Dur, passt zur Musik
    if will('Erobert'):
        y = buehne(3.4)
        for b, d, ns in ((0, .16, 'G3 D4'), (.19, .16, 'G3 D4'), (.38, 1.25, 'D3 G3 B3 D4 G4')):
            for k, n in enumerate(ns.split()): p(y, 'horn' if midi(n) < 62 else 'trompete', n, b, d, -8 if d < 1 else -9, .65 - .07 * k, 1, .01, .12 if d < 1 else .9)
        for b, m, l in ((0, 43, -9), (.38, 43, -3)): lege(y, pauke(m, 1, int(b * 9)), b, leise(l))
        for k in range(7): lege(y, ton(SN.format(f'sn_Main_vl2_rr{k % 2 + 1}')), .10 + k * .04, .05 + .022 * k, .45)
        for k, n in enumerate('G4 B4 D5 G5 B5 D6'.split()): p(y, 'harfe', n, .38 + k * .045, 2, -14, .35 + .05 * k)
        s('Erobert', hall(y, .22, SAAL), -18, 3.4)
    if will('Verloren'):
        y = buehne(3.8)
        for b, d, ns, l in ((0, .55, 'B3 G3 E3', -10), (.6, .55, 'A3 F#3 D3', -11), (1.2, 1.5, 'G3 E3 B2 E2', -10)):
            for k, n in enumerate(ns.split()): p(y, 'celli', n, b, d, l, .4 + .08 * k, 0, .06, .4 if d < 1 else 1.0); p(y, 'horn', n, b, d, l - 6, .7, 0, .05, .4 if d < 1 else 1.0) if k == 0 else None
        for b, m, l in ((1.2, 40, -5), (1.62, 40, -11)): lege(y, pauke(m, .5), b, leise(l))
        y = hall(y, .26, SAAL)[:4 * SR]; s('Verloren', y * huell(4, (0, 1), (1.5, 1), (2.6, .6), (4, 0))[:, None], -20, 4.0)
    if will('Hauptstadt'):  # Röhrenglocke, Blech C-D-e, Pauken
        y = buehne(5.6); p(y, 'roehren', 'E4', 0, 5, -5, .4, 1, 0, 2); p(y, 'roehren', 'B4', .9, 4, -10, .6, 1, 0, 2)
        for b, d, ns in ((0, .42, 'C3 G3 C4 E4'), (.45, .42, 'D3 A3 D4 F#4'), (.9, 1.9, 'E2 E3 B3 E4 G4 B4')):
            for k, n in enumerate(ns.split()): p(y, 'tuba' if midi(n) < 45 else 'posaune' if midi(n) < 55 else 'horn' if midi(n) < 62 else 'trompete', n, b, d, -9, .7 - .07 * k, 1, .015, .15 if d < 1 else 1.1)
        for b, m, l in ((0, 48, -7), (.45, 50, -6), (.9, 40, -2)): lege(y, pauke(m, 1, int(b * 9)), b, leise(l))
        x = vorn(hole(IDIO + 'Clash Cymbals 1/cymbal_crash1_mp1')); lege(y, x / abs(x).max(), .9, .10); s('Hauptstadt', hall(y, .28, KUPPEL), -16.5, 5.6)
    if will('Bunker'):  # Beton setzt sich, Riegel fällt
        y = buehne(1.8); lege(y, ton('r:80-CC0-RPG-SFX/stones_02', .6, tp=5000), 0, .4); lege(y, ton('i:impact_mining_002', .65), .13, .7); lege(y, ton('i:impact_soft_heavy_002', .7), .13, .8); lege(y, ton('w:mechanical/mechanical-lock-heavy', .85), .48, .5); lege(y, ton('i:impact_metal_heavy_001', .7, 80, 4500, dauer=.7, aus=.5), .50, .30); s('Bunker', hall(y, .10, SAAL), -20, 1.8)
    if will('Karte'): y = buehne(1.0); lege(y, ton('k:cardTakeOutPackage1', 1, 100, dauer=.4, aus=.1), 0, .35, .4); lege(y, ton('k:cardSlide5', 1), .10, .75, .5); lege(y, ton('k:cardPlace2', .95), .36, .6, .55); s('Karte', hall(y, .07, KLEIN), -22, .9)
    if will('KarteSpielen'):
        y = buehne(2.4); lege(y, ton('w:whooshes/whoosh-fast-soft', .9), 0, .22, .4); lege(y, ton('k:cardShove2', .95), .05, .4); lege(y, ton('k:cardPlace4', .8), .24, .9); lege(y, ton('i:impact_soft_medium_002', .8), .24, .5)
        for k, n in enumerate(('E4', 'B4', 'F#5', 'B5')): p(y, 'harfe', n, .25 + k * .035, 1.6, -9 - k, .4 + .07 * k)
        s('KarteSpielen', hall(y, .16, SAAL), -20, 2.4)
    if will('Flugzeug'): y = flug(3.8, 78, r, .46); lege(y, flug(3.4, 84, r, .5) * .5, .25); s('Flugzeug', hall(y, .10, SAAL), -20, 4.2)
    if will('Sabotage'):  # Uhr tickt, Lunte zischt, Metall reißt
        y = buehne(3.0); t = zeit(1.25); z = filt(r.normal(size=len(t)), 'bp', (2600, 8500), 1) * huell(1.25, (0, .1), (.15, .8), (1.15, 1), (1.25, 0)) * (.55 + .45 * welle(len(t), 40)); lege(y, z, 0, .16, .6)
        for k in range(6): lege(y, ton(f'i:impact_tin_medium_00{k % 2}', 2.6, 2000, dauer=.05, aus=.04), .04 + .2 * k, .28, .4)
        lege(y, knall(.014, .07, 260, 70, 4200, r), 1.27, .55); lege(y, ton('r:100-CC0-wood-metal-SFX/metal_falling_01', 1.1, 200, 7000, dauer=1.0, aus=.5), 1.31, .30, .55); lege(y, ton('i:impact_metal_heavy_002', .85, 90, 5000, dauer=.6, aus=.4), 1.27, .28)
        for n, l in (('C3', -8), ('F#3', -9), ('B3', -12)): p(y, 'celli_spic', n, 1.27, .6, l, .6, 1)
        s('Sabotage', hall(y, .12, SAAL), -20, 3.0)
    if will('Sturm'):
        y = wind(4.6, r); x = kreis(hole('m:RAIN_CityRain_LOOP_01'), 4.6, .5, 5); y += filt(x / x.std(), 'hp', 500) * huell(4.6, (0, 0), (1.6, 1), (3.2, .8), (4.6, 0))[:, None] * .10; d = filt(st(ton('w:cinematic-hits/cinematic-thunder-big', .9, 35)), 'lp', 3500); lege(y, d, 1.35, 2.2, .42)
        s('Sturm', hall(y, .12, KUPPEL) , -18, 5.4)
    if will('Vulkan'):  # Grollen steigt an, Ausbruch, Lavabrocken
        s1 = 5.2; y = buehne(s1); t = zeit(s1); e = huell(s1, (0, 0), (1.2, .7), (1.35, 1), (2.2, .6), (s1, 0)); lege(y, filt(rausch(len(t), 5, 26), 'lp', 220) * e * welle(len(t), 9, .45, 1), 0, .42)
        w = ton(BD.format('v7_rr1'), .85, 28, dauer=2.4, aus=1.2); lege(y, w, 1.3, .8); lege(y, knall(.06, .28, 120, 36, 2200, r), 1.3, .8)
        f = filt(rausch(len(t), 1.5, 60), 'bp', (150, 3800), 1) * huell(s1, (0, 0), (1.29, 0), (1.36, 1), (2.4, .45), (s1, 0)) * welle(len(t), 14, .3, 1); lege(y, f, 0, .30, .42); lege(y, np.roll(f, 900), 0, .30, .62)
        for k in range(22): b = 1.5 + 2.9 * u(0, 1) ** 1.4; lege(y, ton(f'r:80-CC0-RPG-SFX/stones_0{k % 4 + 1}', u(.7, 1.4), 200, 6000, dauer=.5, aus=.3), b, .20 * u(.3, 1), u(.1, .9))
        s('Vulkan', hall(y, .14, SAAL), -16.5, 5.6)
    if will('Finsternis'):  # Das Licht geht: Gong, gestrichenes Vibraphon, dunkle Streicher
        y = buehne(6.2); g = vorn(hole(IDIO + 'Gong 1/gong_p')); lege(y, g / abs(g).max(), .02, .30)
        for n, b, l in (('E2', 0, -9), ('B2', .1, -11), ('F3', .5, -13), ('C3', .5, -13)): p(y, 'celli' if n != 'E2' else 'bass', n, b, 3.6, l, .6, 0, 1.4, 1.8)
        for n, b, w in (('B4', .2, .3), ('F5', 1.0, .7), ('E5', 1.7, .5)): p(y, 'vibra_bogen', n, b, 3.0, -13, w, 0, .5, 1.8)
        c = hole(IDIO + 'Suspended Cymbal 2/susCymb2_bowed_4'); lege(y, c[:int(4 * SR)] / abs(c).max() * huell(4, (0, 0), (1, 1), (4, 0))[:min(len(c), int(4 * SR)), None], .4, .10); y = hall(y, .34, KUPPEL)[:int(6.6 * SR)]; s('Finsternis', y * huell(6.6, (0, 1), (3.4, 1), (6.6, 0))[:, None] ** 1.4, -19, 6.6)
    if will('Aufschwung'):  # Münzen, Harfe hinauf in G-Dur
        y = buehne(3.2); lege(y, ton('r:80-CC0-RPG-SFX/item_coins_03', 1.0, 300, dauer=.8, aus=.4), 0, .30, .4); lege(y, ton('r:80-CC0-RPG-SFX/item_coins_01', 1.1, 300), .28, .22, .6)
        for k, n in enumerate('G3 B3 D4 E4 G4 B4 D5 E5 G5 B5 D6'.split()): p(y, 'harfe', n, .06 + k * .055, 1.8, -10 + .3 * k, .3 + .04 * k)
        for b, n in ((.68, 'G6'), (.80, 'B6')): p(y, 'celesta', n, b, 2, -9, .6); p(y, 'glocken', n, b, 2, -15, .6)
        for n in ('G3', 'D4', 'B4'): p(y, 'bratschen', n, .3, 1.4, -15, .45, 0, .4, .9)
        s('Aufschwung', hall(y, .22, SAAL), -20, 3.4)
    for name, auf in (('Ausrollen', True), ('Einrollen', False)):  # Globus rollt zur Karte aus: Getriebe, großes Papier, Leiter
        if will(name):
            y = buehne(2.6); x = ton(IDIO + 'Ratchet/Ratchet1_Slow_rr1_Mid', 1.5 if auf else 1.7, 400, 6000, dauer=1.3, aus=.3); lege(y, x, .05, .16, .35)
            t = zeit(1.7); q = t / 1.7 if auf else 1 - t / 1.7; n = r.normal(size=len(t)); pap = np.zeros_like(t)
            for k in range(6): f = 500 * 1.7 ** k; pap += filt(n, 'bp', (f * .8, f * 1.3), 1) * np.exp(-((q * 5 - k) / 1.5) ** 2)
            lege(y, pap * np.sin(np.pi * np.clip(t / 1.7, 0, 1)) ** 1.2 * (.6 + .4 * welle(len(t), 22)), 0, .30, .5)
            for k, b in enumerate((.1, .55, 1.0)): lege(y, ton(f'r:kenney_rpgaudio/Audio/bookFlip{k + 1}', .7 + .08 * k if auf else .86 - .08 * k, 90, 8000), b, .30, .3 + .2 * k)
            lege(y, ton('i:impact_soft_medium_003', .7), 1.55, .5); lege(y, ton('w:mechanical/mechanical-latch-light', .9), 1.56, .25)
            ns = 'E4 F#4 B4 C#5 E5 F#5 B5'.split(); ns = ns if auf else ns[::-1]
            for k, n in enumerate(ns): p(y, 'vibra' if midi(n) < 84 else 'celesta', n, .15 + k * .2, 1.2, -12, .3 + .06 * k if auf else .7 - .06 * k)
            s(name, hall(y, .18, SAAL), -21, 2.9)
    if will('ZugEnde'):  # Messingriegel und zwei Schläge der Sternwarten-Uhr
        y = buehne(2.8); lege(y, ton('w:mechanical/mechanical-latch-light', .85), 0, .5); lege(y, ton('i:impact_soft_medium_001', .75), .02, .4)
        for b, n, l in ((.12, 'B4', -6), (.42, 'E4', -5)): p(y, 'vibra', n, b, 1.6, l, .45); p(y, 'celesta', n[:-1] + '5', b, 1.6, l - 6, .55)
        s('ZugEnde', hall(y, .18, SAAL), -21, 2.8)
    if will('Glocke'): y = buehne(6); p(y, 'roehren', 'E4', 0, 5.2, -3, .5, 0, 0, 2.5); p(y, 'vibra', 'E4', 0, 4, -12); s('Glocke', hall(y, .22, KUPPEL), -20, 6)
    if will('Stern'):  # Ein Stern ist gewonnen: das Thema in der Celesta, Glitzern hinauf
        y = buehne(4.6); x = vorn(hole(IDIO + 'Mark Trees/Legacy/windchimes_asc1')); x = x[:int(2.6 * SR)] * huell(2.6, (0, 1), (1.4, .8), (2.6, 0))[:len(x[:int(2.6 * SR)]), None]; lege(y, x / abs(x).max(), .1, .10)
        for b, n in ((0, 'G5'), (.16, 'D6'), (.32, 'A6'), (.48, 'B6')): p(y, 'celesta', n, b, 2.5, -4, .45 + .3 * b); p(y, 'glocken', n, b, 2.5, -10, .5)
        for k, n in enumerate('G3 D4 G4 B4 D5 F#5 A5 B5'.split()): p(y, 'harfe', n, .48 + k * .045, 2.4, -11, .3 + .05 * k)
        for n in ('G3', 'D4', 'B4', 'A5'): p(y, 'bratschen' if midi(n) < 65 else 'geigen', n, .4, 1.8, -14, .4, 0, .25, 1.4)
        lege(y, pauke(43, .5), .48, leise(-9)); s('Stern', hall(y, .28, KUPPEL), -17.5, 4.8)
    if will('Geheim'):  # Umschlag öffnet sich, lydischer Schimmer
        y = buehne(4.2); lege(y, ton('k:cardOpenPackage1', .8, 120, dauer=.7, aus=.2), 0, .7, .45); lege(y, ton('r:kenney_rpgaudio/Audio/bookFlip2', .85), .45, .5, .55)
        for k, n in enumerate(('E4', 'B4', 'F#5', 'A#5', 'B5')): p(y, 'harfe', n, .55 + k * .11, 2.4, -9 - k * .7, .35 + .07 * k)
        for n, b, w in (('B4', .4, .3), ('F#5', .9, .7)): p(y, 'vibra_bogen', n, b, 1.8, -13, w, 0, .4, 1.4)
        p(y, 'celli', 'E3', .4, 2, -14, .6, 0, .6, 1.2); s('Geheim', hall(y, .30, KUPPEL), -21, 4.4)
    if will('Aufstand'):  # Trommeln schwellen an, Hornruf in der offenen Quinte
        y = buehne(4.0)
        for k in range(26): b = k * .058; lege(y, ton(SN.format(f'sn_Main_vl{1 + k // 9}_rr{1 + k % 2}' if k % 2 == 0 or k // 9 != 2 else 'sn_Main_vl3_rr3'), 1.0), b, .06 + .014 * k * (1.25 if k % 4 == 0 else .8), .4 + .2 * (k % 2))
        for b, l in ((0, -13), (.46, -11), (.93, -8), (1.51, -3), (2.1, -8)): lege(y, pauke(40, .9, int(b * 7)), b, leise(l))
        for b, d, ns in ((.93, .26, 'E3 B3'), (1.22, .26, 'E3 B3'), (1.51, 1.3, 'E3 B3 E4')):
            for k, n in enumerate(ns.split()): p(y, 'horn' if n != 'E4' else 'trompete', n, b, d, -7, .6 - .1 * k, 1, .01, .1 if d < 1 else .8)
        s('Aufstand', hall(y, .22, SAAL), -18, 4.0)
    if will('Sieg'):  # Unter der Siegesmusik: Konfetti, kleines Feuerwerk, Beckenschimmer
        y = buehne(5.0); x = vorn(hole(IDIO + 'Mark Trees/Legacy/windchimes_asc1'))[:int(3 * SR)]; lege(y, x / abs(x).max(), .1, .09)
        for k, b in enumerate((0, .55, .85, 1.5, 2.0, 2.35, 3.0)):
            w = .2 + .6 * ((k * .37) % 1); lege(y, knall(.012, .05, 340 + 30 * k, 90, 4600, r), b, .34, w)
            for m in range(26): t = zeit(.03); lege(y, filt(r.normal(size=len(t)), 'hp', 2500) * np.exp(-t / u(.002, .007)), b + .10 + .7 * u(0, 1) ** 1.3, .07 * u(.2, 1), w + u(-.18, .18))
        s('Sieg', hall(y, .18, SAAL), -21, 4.8)


def raumton():
    """Leise Sternwarte bei Nacht: großes Pendel im Sekundentakt, Hemmung, Luft in der Kuppel, Messing arbeitet. 40 s auf dem Kreis."""
    s = 40; n = s * SR; r = np.random.default_rng(1609); uhr = np.zeros((n, 2)); y = np.zeros((n, 2)); eins = lambda x: x / np.sqrt((x ** 2).mean())
    tick = [ton('w:mechanical/mechanical-switch-light', v, 250, 5200, dauer=.12, aus=.09) for v in (.80, .72)]; holz = [ton(f'i:impact_wood_light_00{k}', v, 120, 3000) for k, v in ((1, .72), (3, .62))]; rad = ton('i:impact_tin_medium_002', 2.4, 2200, 9000, dauer=.04, aus=.03)
    for k in range(s): rund(uhr, tick[k % 2], k + .5 + r.normal(0, .0015), .55 * r.uniform(.9, 1.1), .40 + .06 * (k % 2)); rund(uhr, holz[k % 2], k + .5, .5 * r.uniform(.9, 1.1), .42)
    for k in range(s * 5): rund(uhr, rad, k / 5 + .1 + .004 * (k % 2), .05 * r.uniform(.6, 1.2), .60)
    for b, v, g, w in ((7.3, .5, .28, .75), (18.6, .42, .22, .2), (29.4, .46, .26, .62)): rund(uhr, ton('r:kenney_rpgaudio/Audio/creak' + str(1 + int(b) % 3), v, 120, 1800, aus=.3), b, g, w)
    for b, m, g in ((12.0, 64, -22), (33.0, 71, -24)): rund(uhr, spiel('vibra_bogen', m, 3, 0, .8, 1.5), b, leise(g), .3)
    for c in range(2): y[:, c] = eins(band(rausch(n, 5, 40), 45, 260)) * welle(n, .12, .6, 1) + eins(band(rausch(n, 3), 260, 1100)) * .22 * welle(n, .15, .3, 1) + eins(band(rausch(n, 1), 1100, 6000)) * .035 * welle(n, .2, .4, 1)
    luft = eins(kreis(hole('m:AMBHome_RoomTone_LOOP_01'), s, 4, 1)) if len(hole('m:AMBHome_RoomTone_LOOP_01')) > (s + 5) * SR else 0
    z = band(hall(uhr, .5, KUPPEL, True) * .30 + (y + luft * .5) * .016, 40, 14000); ausgabe('Raumton', begrenze(z * leise(-27 - lufs(z))), 3)


def messen():
    """Prüft alle fertigen Dateien: Lautheit, wahre Spitze, Gleichanteil, Stille am Anfang, Naht der Schleifen, Gleichlauf der Musik, Größe."""
    summe = 0; laengen = {}; print(f"{'Datei':17s}{'Dauer':>8s}{'LUFS':>7s}{'Augenbl.':>9s}{'Spitze':>8s}{'Anfang':>8s}{'KB':>6s}")
    for d in sorted(os.listdir(ZIEL)):
        if not d.endswith('.ogg'): continue
        p = os.path.join(ZIEL, d); x, _ = sf.read(p, always_2d=True); k = os.path.getsize(p); summe += k; laengen[d] = len(x); y = x if x.shape[1] == 2 else np.repeat(x, 2, 1)
        spitze = 20 * np.log10(max(abs(signal.resample_poly(x[i:i + 20 * SR], 4, 1, axis=0)).max() for i in range(0, len(x), 20 * SR))); a = abs(x).max(1); start = np.argmax(a > .1 * a.max()) / SR * 1000
        naht = ''
        if d in ('MusikWelt.ogg', 'MusikKampf.ogg', 'Raumton.ogg'):
            z = np.concatenate([x[-SR:], x[:SR]]); sprung = abs(np.diff(z, axis=0)).max(1); hf = filt(z, 'hp', 6000); lauf = np.convolve((hf ** 2).sum(1), np.ones(64) / 64, 'same') ** .5
            naht = f'  Naht: Sprung {sprung[SR - 1] / np.quantile(sprung, .99):.2f} x üblich, Knack {lauf[SR - 64:SR + 64].max() / np.quantile(lauf, .99):.2f} x üblich, Pegel {lufs(x[-SR:], .4) - lufs(x[:SR], .4):+.1f} dB'
        print(f'{d[:-4]:17s}{len(x) / SR:8.2f}{lufs(y):7.1f}{lufs(y, .2):9.1f}{spitze:8.1f}{start:8.0f}{k // 1024:6d}{naht}')
    print(f'Gesamt {summe / 1e6:.2f} MB, Welt und Kampf gleich lang: {laengen.get("MusikWelt.ogg")} / {laengen.get("MusikKampf.ogg")} (Soll {LANG_N})')


if __name__ == '__main__':
    for w in sys.argv[2:] or ['toene', 'raumton', 'welt', 'kampf', 'sieg', 'messen']: globals()[w]()
