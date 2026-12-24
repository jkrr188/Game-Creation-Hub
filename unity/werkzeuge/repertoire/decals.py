#!/usr/bin/env python3
"""Baut die Decals (Schmutz, Schäden, Spuren) und Detailkarten des Unity-Repertoires aus CC0-Scans von Poly Haven.

  python3 decals.py                 alles bauen, dazu Tafel und auswahl-decals.json
  python3 decals.py riss_ pfuetze_  nur Ids mit diesem Anfang (Tafel danach neu)
  python3 decals.py --tafel         nur Tafel und Auswahl

Braucht numpy, scipy, opencv-python-headless. Scans landen in $REP_CACHE (Standard /tmp/dt/src), nie im Repo.
Farben rechnen in sRGB 0..1, Höhen in Pixeln, Normalen OpenGL (Grün = oben).
"""
import json, math, os, subprocess, sys, threading, zlib
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import cv2
import numpy as np
from scipy import ndimage as nd

REPO = Path(__file__).resolve().parents[3]
EIGEN = REPO / 'unity/GameCreationHub/Assets/Basis/Repertoire/Eigen'
CACHE = Path(os.environ.get('REP_CACHE', '/tmp/dt/src'))
AUSWAHL = REPO / 'tools/unity/repertoire/auswahl-decals.json'
TAFEL = REPO / 'docs/bilder/repertoire/decals.jpg'
cv2.setNumThreads(2)

# ---------------------------------------------------------------- Scans holen und lesen
KARTEN = {'diff': ['Diffuse'], 'nor': ['nor_gl'], 'rough': ['Rough'], 'disp': ['Displacement'], 'arm': ['arm']}
METER = {'asphalt_02': 3, 'blue_metal_plate': 2.5, 'broken_brick_wall': 1.8, 'brown_mud': 1.3, 'brown_mud_03': 1.3, 'burned_ground_01': 1,
         'church_bricks_02': 2, 'clean_asphalt': 2.1, 'concrete_debris': 2, 'concrete_floor_painted': 2, 'concrete_moss': 3, 'concrete_wall_003': 3,
         'concrete_wall_006': 2, 'concrete_wall_007': 2.16, 'cracked_concrete': 2, 'cracked_concrete_wall': 1, 'cracked_concrete_02': 2, 'damaged_concrete_floor_03': 2,
         'dirty_concrete': 3, 'dry_decay_leaves': 2, 'gravel_floor': 2.25, 'hacked_concrete': 1.5, 'hessian_230': .27, 'leaves_forest_ground': 1.26,
         'peeling_painted_wall': 1.8, 'rebar_reinforced_concrete': 2, 'red_brick_03': 1, 'red_plaster_weathered': 2, 'road_damaged_2': 2.2,
         'rough_concrete': 1.23, 'rough_wood': .5, 'rubble': 2, 'rusty_metal_03': 1.35, 'rusty_metal_04': 2, 'rusty_painted_metal': 2.2,
         'sandy_gravel': 2.1, 'white_plaster_rough_01': 1, 'worn_mossy_plasterwall': 1.8, 'worn_plaster_wall': 1.8, 'rust_coarse_01': 2.2,
         'rough_plaster_broken': 1.5}


def lade_url(url, ziel):
    if ziel.exists() and ziel.stat().st_size > 200: return
    ziel.parent.mkdir(parents=True, exist_ok=True)
    t = f'{ziel}.{os.getpid()}.{threading.get_ident()}'
    subprocess.run(['curl', '-sf', '--retry', '3', '-A', 'asset-fetch/1.0', '-o', t, url], check=True)
    os.replace(t, ziel)


def datei(scan, karte, stufe='2k'):
    """Pfad zum Scan-Bild, lädt es beim ersten Mal."""
    for e in ('jpg', 'png'):
        p = CACHE / f'{scan}_{karte}_{stufe}.{e}'
        if p.exists(): return p
    api = CACHE.parent / 'api' / f'{scan}.json'
    lade_url(f'https://api.polyhaven.com/files/{scan}', api)
    j = json.loads(api.read_text())
    n = next(n for n in KARTEN[karte] if n in j)
    e = 'png' if karte == 'disp' else 'jpg'
    p = CACHE / f'{scan}_{karte}_{stufe}.{e}'
    lade_url(j[n][stufe][e]['url'], p)
    return p


_speicher = {}
def bild(scan, karte, stufe='2k'):
    k = (scan, karte, stufe)
    if k not in _speicher:
        a = cv2.imread(str(datei(*k)), cv2.IMREAD_UNCHANGED)
        a = a.astype('f4') / (65535 if a.dtype == np.uint16 else 255)
        if karte in ('disp', 'rough'):
            if a.ndim == 3: a = a[..., 0]
            if karte == 'disp':
                lo, hi = np.percentile(a[::4, ::4], [.5, 99.5]); a = np.clip((a - lo) / max(hi - lo, 1e-6), 0, 1)
        else: a = a[..., 2::-1]
        _speicher[k] = a.copy()
    return _speicher[k]


class Scan:
    """Ausschnitt aus einem (kachelbaren) Scan: W x H Pixel, breite Meter breit, gedreht um dreh Grad."""
    def __init__(s, scan, W, H, breite, x=0., y=0., dreh=0., stufe='2k', perioden=None):
        s.id, s.stufe, s.dreh = scan, stufe, math.radians(dreh)
        n = bild(scan, 'diff', stufe).shape[0]
        f = n * perioden / W if perioden else breite / W / METER[scan] * n
        i, j = np.meshgrid(np.arange(W, dtype='f4'), np.arange(H, dtype='f4'))
        c, q = math.cos(s.dreh), math.sin(s.dreh)
        s.u, s.v = (i * c - j * q) * f + x * n, (i * q + j * c) * f + y * n
        s.f = f
    def __call__(s, karte):
        a = bild(s.id, karte, s.stufe)
        if s.f > 1.4: a = cv2.GaussianBlur(a, (0, 0), s.f * .42, borderType=cv2.BORDER_REFLECT)
        n = a.shape[0]
        r = cv2.remap(a, np.mod(s.u, n).astype('f4'), np.mod(s.v, n).astype('f4'), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
        if karte == 'nor':
            r = r * 2 - 1; c, q = math.cos(s.dreh), math.sin(s.dreh)
            r = np.dstack([r[..., 0] * c - r[..., 1] * q, r[..., 0] * q + r[..., 1] * c, r[..., 2]])
        return r
    farbe = property(lambda s: s('diff'))
    hoehe = property(lambda s: s('disp'))
    normal = property(lambda s: s('nor'))


# ---------------------------------------------------------------- Rechnen
def zufall(id): return np.random.default_rng(zlib.crc32(id.encode()))
def weich(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def misch(a, b, t): t = t[..., None] if np.ndim(t) == 2 and {np.ndim(a), np.ndim(b)} & {1, 3} else t; return a * (1 - t) + b * t
def grau(c): return c @ np.array([.3, .59, .11], 'f4')
def unscharf(a, s, rund=False):
    if not rund: return cv2.GaussianBlur(a.astype('f4'), (0, 0), s, borderType=cv2.BORDER_REFLECT)
    p = int(s * 3) + 2  # rund = links/rechts herum
    b = np.concatenate([a[:, -p:], a, a[:, :p]], 1).astype('f4')
    return cv2.GaussianBlur(b, (0, 0), s, borderType=cv2.BORDER_REFLECT)[:, p:-p]
def eins(a): a = a - a.mean(); return a / (a.std() + 1e-6)
def band(a, fein, grob, rund=False): return eins(unscharf(a, fein, rund) - unscharf(a, grob, rund))
def norm_aus(h, s=1., rund=False):
    if rund: h = np.pad(h, ((0, 0), (1, 1)), 'wrap')
    dy, dx = np.gradient(h.astype('f4'))
    if rund: dx, dy = dx[:, 1:-1], dy[:, 1:-1]
    n = np.dstack([-dx * s, dy * s, np.ones_like(dx)])
    return n / np.linalg.norm(n, axis=2, keepdims=True)
def nplus(a, b): n = np.dstack([a[..., 0] + b[..., 0], a[..., 1] + b[..., 1], a[..., 2] * b[..., 2]]); return n / np.linalg.norm(n, axis=2, keepdims=True)
def nstark(n, s): return nplus(np.dstack([n[..., 0] * s, n[..., 1] * s, n[..., 2]]), flach(*n.shape[:2]))
def flach(H, W): n = np.zeros((H, W, 3), 'f4'); n[..., 2] = 1; return n
def ton(c, rgb, staerke=1.): # Scan auf eine Zielfarbe ziehen, Struktur bleibt
    return np.clip(c * misch(np.ones(3, 'f4'), np.array(rgb, 'f4') / c.reshape(-1, 3).mean(0), np.float32(staerke)), 0, 1)
def achsen(W, H): return np.meshgrid((np.arange(W) + .5) / W, (np.arange(H) + .5) / H)
def rand(W, H, px=40, x=True, y=True):
    i, j = np.meshgrid(np.arange(W), np.arange(H)); r = np.ones((H, W), 'f4')
    if x: r = r * weich(2, px, np.minimum(i, W - 1 - i))
    if y: r = r * weich(2, px, np.minimum(j, H - 1 - j))
    return r.astype('f4')

FELDER = ['damaged_concrete_floor_03', 'concrete_wall_003', 'dirty_concrete', 'cracked_concrete_wall', 'road_damaged_2', 'worn_mossy_plasterwall']
def feld(W, H, breite, rng, fein=1.5, grob=60, scan=None, karte=None, rund=False):
    """Unregelmäßigkeit aus einem echten Scan (Mittel 0, Streuung 1) statt aus Rauschen."""
    q = scan or FELDER[rng.integers(len(FELDER))]
    p = max(1, round(breite / METER[q])) if rund else None
    s = Scan(q, W, H, breite, rng.random(), rng.random(), 0 if rund else rng.random() * 360, perioden=p)
    a = s('diff') if (karte or 'diff') == 'diff' else s(karte)
    return np.clip(band(grau(a) if a.ndim == 3 else a, fein, grob, rund), -3, 3)
def wolke(W, H, rng, groesse, rund=False):
    """Große weiche Form (nur für die grobe Umrisslinie)."""
    n = nd.gaussian_filter(rng.normal(size=(H // 8 + 1, W // 8)).astype('f4'), groesse / 8, mode=('nearest', 'wrap') if rund else 'nearest')
    if rund: g = cv2.resize(np.concatenate([n[:, -2:], n, n[:, :2]], 1), (W + 32, H), interpolation=cv2.INTER_CUBIC)[:, 16:-16]
    else: g = cv2.resize(n, (W, H), interpolation=cv2.INTER_CUBIC)
    return eins(g)
def verzerr(a, dx, dy):
    H, W = a.shape[:2]; i, j = np.meshgrid(np.arange(W, dtype='f4'), np.arange(H, dtype='f4'))
    return cv2.remap(a.astype('f4'), i + dx.astype('f4'), j + dy.astype('f4'), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
def risslinie(leinwand, p, winkel, laenge, dicke, rng, zitter=.35, aeste=.05):
    n = int(laenge / 5)
    for k in range(n):
        d = dicke * (1 - k / n) ** .8
        winkel += rng.normal(0, zitter * .5); q = p + 5 * np.array([math.cos(winkel), math.sin(winkel)])
        cv2.line(leinwand, tuple(int(v * 16) for v in p), tuple(int(v * 16) for v in q), float(min(1, d)), max(1, round(d)), cv2.LINE_AA, 4)
        if rng.random() < aeste and n - k > 8: risslinie(leinwand, q, winkel + rng.choice([-1, 1]) * rng.uniform(.5, 1.1), (laenge - k * 5) * .5, d * .6, rng, zitter, aeste * .5)
        p = q


DECALS, DETAILS, GEBAUT = {}, {}, {}
def decal(id, name, masse, flaeche, tags, wofuer, quellen, **mehr):
    def d(f): DECALS[id] = dict(f=f, name=name, masse=masse, flaeche=flaeche, tags=tags, wofuer=wofuer, quellen=quellen, mehr=mehr); return f
    return d

def png(pfad, a):
    pfad.parent.mkdir(parents=True, exist_ok=True)
    b = np.clip(a * 255 + .5, 0, 255).astype('u1')
    b = b[..., [2, 1, 0, 3]] if b.shape[2] == 4 else b[..., ::-1]
    cv2.imwrite(str(pfad), b, [cv2.IMWRITE_PNG_COMPRESSION, 9, cv2.IMWRITE_PNG_STRATEGY, 1])

def speichere(id, farbe, alpha, normal=None, arm=None, kachel=''):
    """Farbe unter Alpha 0 wird ruhig (kleine Datei, keine Säume in den Mip-Stufen), Normale läuft auf flach."""
    H, W = alpha.shape
    alpha = np.where(alpha < .012, 0, np.clip(alpha, 0, 1)).astype('f4')
    if 'x' not in kachel: alpha[:, [0, -1]] = 0
    if 'y' not in kachel: alpha[[0, -1]] = 0
    da = nd.binary_dilation(alpha > 0, iterations=6)
    mittel = (farbe * alpha[..., None]).reshape(-1, 3).sum(0) / max(alpha.sum(), 1)
    f = np.where(da[..., None], np.clip(farbe, 0, 1), mittel)
    f = np.round(f * 51) / 51
    png(EIGEN / id / f'{id}_color.png', np.dstack([f, np.round(alpha * 127.5) / 127.5]))
    if normal is not None:
        n = np.where(da[..., None], normal, flach(H, W))
        if W * H > 1.5e6: n = cv2.resize(n.astype('f4'), (W // 2, H // 2), interpolation=cv2.INTER_AREA); n /= np.linalg.norm(n, axis=2, keepdims=True)  # Datei klein halten
        n = np.round((n * .5 + .5) * 63.75) / 63.75
        png(EIGEN / id / f'{id}_normal.png', n)
    if arm is not None:
        a = np.dstack([np.broadcast_to(np.asarray(k, 'f4'), (H, W)) for k in arm])
        a = np.where(da[..., None], a, a[da].mean(0) if da.any() else 1); a = np.round(a * 63.75) / 63.75
        if max(W, H) >= 1024: a = cv2.resize(a.astype('f4'), (W // 2, H // 2), interpolation=cv2.INTER_AREA)
        png(EIGEN / id / f'{id}_arm.png', a)


# ---------------------------------------------------------------- Läufer (Wand)
def laeufer(id, scan, breite, hoehe, farbe, deck, W=1024, H=2048, kanal=None, streng=0., rost=0.):
    W, H = 768, 1536
    rng = zufall(id); X, Y = achsen(W, H)
    s = Scan(scan, W, H, breite, rng.random(), rng.random())
    c = s.farbe; w = (c[..., 0] - c[..., 2]) if kanal == 'rost' else -grau(c)
    fein = eins(w - unscharf(w, 90))
    streif = eins(cv2.blur(fein.astype('f4'), (3, 301)))                       # senkrechte Bahnen aus dem Scan
    streif = streif + .5 * eins(cv2.blur(fein.astype('f4'), (1, 61)))
    k = nd.gaussian_filter1d(rng.normal(size=W), 5) * 5; g = nd.gaussian_filter1d(rng.normal(size=W), 40) * 11
    lang = np.clip(.52 + .16 * k + .2 * g, .12, .97)[None]                     # jede Bahn endet woanders
    lauf = np.clip(1 - Y / lang, 0, 1) ** .7
    oben = weich(.004, .03, Y) * (1 + 1.1 * np.exp(-Y * 16))
    breit = nd.gaussian_filter1d(nd.gaussian_filter1d(streif, 3, axis=1), 25, axis=0); schleier = weich(-1.6, 2.2, nd.gaussian_filter1d(streif, 26, axis=1) * 2.4 + g[None] + 1.2 * np.exp(-Y * 7))
    a = np.clip(.62 * weich(-1.1 + streng, 2.4 + streng, breit + .3 * fein + .7 * k[None] * (1 - np.exp(-Y * 9)) + .9 * np.exp(-Y * 9)) + .55 * schleier * (1 + .13 * fein), 0, 1) * lauf * oben
    a = a * rand(W, H, 90, y=False) * (1 - weich(.9, 1, Y))
    f = np.ones((H, W, 3), 'f4') * np.array(farbe, 'f4') * (1 + .13 * np.clip(fein, -2, 2))[..., None]
    if rost: f = misch(f, np.array([.52, .27, .11], 'f4'), weich(.75, .15, a) * .6)
    speichere(id, f, np.clip(a * deck, 0, .95), None, (1, .82 - .25 * a, 0))

R = 'regen wasser streifen läufer rain streak leak runoff wand wall'.split()
@decal('laeufer_regen_01', 'Regenläufer dunkel', [1.2, 2.4], 'wand', R, 'Unter Fensterbänken, Gesimsen und Balkonen; Oberkante bündig an die Kante setzen. Nicht für waagerechte Flächen.', ['concrete_wall_006'])
def _(id): laeufer(id, 'concrete_wall_006', 1.2, 2.4, [.15, .128, .1], .8)
@decal('laeufer_regen_02', 'Regenläufer fein, grau', [1.0, 2.0], 'wand', R, 'Feine Schmutzfahnen auf hellem Putz unter Gesimsen. Nicht auf dunklem Beton, dort fällt er kaum auf.', ['red_plaster_weathered'])
def _(id): laeufer(id, 'red_plaster_weathered', 1.0, 2.0, [.21, .185, .15], .8, streng=.3)
@decal('laeufer_rost_01', 'Rostläufer breit', [.8, 1.6], 'wand', R + ['rost', 'rust'], 'Unter Balkongittern, Trägern und Blechen auf Putz oder Beton. Nicht unter Holz.', ['rusty_metal_03'])
def _(id): laeufer(id, 'rusty_metal_03', .8, 1.6, [.36, .175, .07], .92, kanal='rost', streng=.1, rost=1)
@decal('laeufer_rost_02', 'Rostnase schmal', [.3, 1.2], 'wand', R + ['rost', 'rust', 'schraube'], 'Unter einzelnen Bolzen, Haken, Rohrschellen. Nicht als breite Fläche ziehen.', ['rusty_metal_04'])
def _(id):
    W, H = 512, 2048; rng = zufall(id); X, Y = achsen(W, H); a = np.zeros((H, W), 'f4')
    f0 = feld(W, H, .3, rng, 1, 30, 'rusty_metal_04')
    for _ in range(9):
        x0 = .5 + rng.normal(0, .06); l = rng.uniform(.35, .95); b = rng.uniform(.008, .03)
        x = x0 + .012 * np.sin(Y * rng.uniform(6, 14) + rng.random() * 6) + rng.normal(0, .02) * Y
        a = np.maximum(a, np.exp(-((X - x) / (b * (1 + 1.2 * Y))) ** 2) * np.clip(1 - Y / l, 0, 1) ** .6 * rng.uniform(.5, 1))
    a = np.maximum(a, np.exp(-(((X - .5) / .13) ** 2 + ((Y - .035) / .022) ** 2)) * 1.1)
    a = np.clip(a * (1 + .28 * f0), 0, 1) * weich(.002, .02, Y) * rand(W, H, 60)
    f = misch(np.array([.5, .27, .12], 'f4'), np.array([.26, .11, .045], 'f4'), weich(.2, .9, a)) * (1 + .1 * f0)[..., None]
    speichere(id, f, a * .88, None, (1, .85, 0))

# ---------------------------------------------------------------- Fuß der Wand, läuft waagerecht durch
def fuss(id, W, H, breite, hoch, struktur, kraft, exp=1., weite=.22):
    """Deckung: unten dicht, nach oben ausgefranst; struktur = Felder, die nahtlos herumlaufen."""
    rng = zufall(id); X, Y = achsen(W, H); y = 1 - Y
    s = hoch + kraft * struktur + .1 * wolke(W, H, rng, 60, True)
    return np.clip((s - y) / weite, 0, 1) ** exp * (1 - weich(.86, .98, y))

@decal('schmutzkante_wand', 'Schmutzkante am Wandfuß', [3.6, .9], 'wand', 'schmutz kante sockel fuß übergang dirt edge base wall grunge'.split(), 'Macht den Übergang Wand/Boden weich; Unterkante auf den Boden setzen, waagerecht endlos.', ['worn_mossy_plasterwall', 'concrete_wall_003'], kachelt='x')
def _(id):
    W, H = 2048, 512; rng = zufall(id)
    q = Scan('worn_mossy_plasterwall', W, H, 0, 0, .2, perioden=2); d = -grau(q.farbe)
    s1, s2 = band(d, 1, 14, True), band(d, 5, 70, True); v = eins(cv2.blur(np.pad(s1, ((0, 0), (0, 0))), (1, 91)))
    a = fuss(id, W, H, 3.6, .5, .05 * unscharf(s1, 1, True) + .085 * s2 + .035 * v, 1, 1.5, .62)
    f = ton(q.farbe, [.17, .15, .125], .92)
    speichere(id, f, a * .9, None, (1, .9, 0), 'x')
@decal('schlammkante_wand', 'Schlammspritzer am Sockel', [2.6, .65], 'wand', 'schlamm spritzer sockel mud splash base wall rallye'.split(), 'Angespritzter Dreck an Sockel, Bordstein, Leitplanke; waagerecht endlos.', ['brown_mud'], kachelt='x')
def _(id):
    W, H = 2048, 512; rng = zufall(id); q = Scan('brown_mud', W, H, 0, .1, .3, perioden=2); h = np.zeros((H, W), 'f4')
    for _ in range(2600):
        y = 1 - min(.97, rng.exponential(.2)); r = rng.lognormal(.75, .62) * (1.6 if y > .85 else 1); x = rng.random() * W; s = rng.uniform(1, 1.9)
        for o in (-W, 0, W): cv2.ellipse(h, (int((x + o) * 8), int(y * H * 8)), (int(r * 8), int(r * s * 8)), rng.normal(0, 25), 0, 360, 1., -1, cv2.LINE_AA, 3)
    t = band(grau(q.farbe), 1, 20, True); g = fuss(id, W, H, 2.6, .17, .06 * t, 1)
    h = np.maximum(h, g); h = unscharf(h, 1.1, True) * (1 + .15 * t); a = weich(.3, .62, h) * (1 - weich(.9, .99, 1 - achsen(W, H)[1]))
    speichere(id, ton(q.farbe, [.235, .175, .12], .8), a * .96, nplus(norm_aus(unscharf(h, 1, True), 1.6, True), nstark(q.normal, .6)), (1, .88, 0), 'x')
@decal('moos_fuss', 'Moos am Wandfuß', [3., .75], 'wand', 'moos algen feucht moss algae base wall sockel'.split(), 'Feuchte Nordseiten, Mauerfüße, Brücken. Nicht auf frisch verputzten oder verbrannten Wänden.', ['concrete_moss'], kachelt='x')
def _(id):
    W, H = 2048, 512; rng = zufall(id); q = Scan('concrete_moss', W, H, 0, 0, .35, perioden=1)
    h = q.hoehe; g = q.farbe[..., 1] - q.farbe[..., 0]
    s1, s2 = band(h, 1, 10, True), band(grau(q.farbe), 6, 80, True); s3 = band(Scan('worn_mossy_plasterwall', W, H, 0, .4, .1, perioden=2)('diff')[..., 0], 1.5, 40, True)
    a = fuss(id, W, H, 3, .33, .035 * s1 + .1 * s2 - .06 * s3, 1, .9, .3)
    f = ton(q.farbe, [.2, .215, .075], .75) * (1 + .16 * s1)[..., None]
    speichere(id, f, a * .97, nplus(nstark(q.normal, 1.3), norm_aus(unscharf(a, 2, True) * 5 + h * 3, 1., True)), (.9, .95, 0), 'x')

# ---------------------------------------------------------------- Ruß, Brand, Explosion
def russ(id, W, H, breite, form, deck=.94):
    rng = zufall(id); m = W / 1024
    dx = 34 * wolke(W, H, rng, 60) + 12 * wolke(W, H, rng, 18); fest = weich(.97, .8, achsen(W, H)[1]); dy = fest * 60 * wolke(W, H, rng, 70) + fest * 18 * wolke(W, H, rng, 20)
    a = verzerr(form(*achsen(W, H)).astype('f4'), dx * m, dy * m)
    putz = feld(W, H, breite, rng, 1, 14, 'white_plaster_rough_01', 'disp'); fl = feld(W, H, breite, rng, 4, 90)
    a = np.clip(a, 0, 1.2); a = a * (1 + .22 * fl * (1 - a * .7)) + .1 * putz * weich(.05, .35, a) * (1 - weich(.75, 1, a))
    a = np.clip(a, 0, 1) * rand(W, H, 30)
    f = misch(np.array([.115, .098, .085], 'f4'), np.array([.028, .026, .025], 'f4'), weich(.2, .8, a))
    speichere(id, f * (1 + .08 * putz)[..., None], a * deck, None, (1, .96, 0))
S = 'ruß rauch brand feuer soot smoke fire fenster window'.split()
@decal('russ_fenster_01', 'Rußfahne über Fenster', [2., 2.6], 'wand', S, 'Über ausgebrannten Fenstern und Türen: Unterkante an den Sturz, Breite etwa Fensterbreite + 0,6 m.', ['white_plaster_rough_01'])
def _(id): russ(id, 1024, 1331, 2, lambda X, Y: weich(1.0, .25, np.abs(X - .5) / (.3 + .12 * np.sin(np.clip((1 - Y) * 1.1, 0, 1) * 3.14))) * weich(.02, .97, Y) ** .85 * weich(.975, .955, Y) * 1.08)
@decal('russ_fenster_02', 'Rußfahne schräg verweht', [2.4, 2.4], 'wand', S + ['wind'], 'Zweite Form gegen Wiederholung, vom Wind nach rechts gezogen; spiegeln erlaubt.', ['white_plaster_rough_01'])
def _(id): russ(id, 1024, 1024, 2.4, lambda X, Y: weich(1.0, .35, np.abs(X - .36 - .34 * (1 - Y) ** 1.6) / (.21 + .1 * (1 - Y))) * weich(.03, .97, Y) ** .85 * weich(.975, .955, Y) * 1.05)
@decal('brandfleck_boden', 'Brandfleck mit Asche', [2.4, 2.4], 'boden', 'brand asche feuer verkohlt burn scorch ash boden ground'.split(), 'Unter Wracks, Feuertonnen, Barrikaden. Nicht auf Wänden.', ['burned_ground_01', 'dirty_concrete'])
def _(id):
    W = H = 1280; rng = zufall(id); X, Y = achsen(W, H); r = np.hypot(X - .5, Y - .5) * 2
    q = Scan('burned_ground_01', W, H, 2.4, .2, .3, 20); h = q.hoehe
    s = .62 + .09 * wolke(W, H, rng, 110) + .035 * feld(W, H, 2.4, rng, 2, 40) - r
    kern = weich(-.06, .1, s + .12 * (h - .5)); hof = weich(-.36, .06, s + .03 * feld(W, H, 2.4, rng, 2, 20, 'clean_asphalt')) ** 1.8
    asche = weich(.3, 1.6, feld(W, H, 2.4, rng, 3, 50, 'dirty_concrete')) * weich(-.02, .15, s) * .75
    f = misch(np.array([.05, .046, .042], 'f4') * np.ones((H, W, 1), 'f4'), ton(q.farbe, [.115, .1, .09], .8), kern); f = misch(f, np.array([.42, .405, .39], 'f4') * (.8 + .4 * grau(q.farbe))[..., None], asche)
    speichere(id, f, np.maximum(kern * .96, hof * .82) * rand(W, H, 60), nstark(q.normal, 1.) * kern[..., None] + flach(H, W) * (1 - kern[..., None]), (1, .95, 0))
@decal('explosionsspur_boden', 'Explosionsspur mit Trichter', [3.2, 3.2], 'boden', 'explosion krater granate trichter blast crater scorch grenade'.split(), 'Einschlag von Granate oder Mine auf Asphalt/Pflaster. Mit losen Brocken und Schutt darum am besten.', ['rubble', 'burned_ground_01', 'clean_asphalt'])
def _(id):
    W = H = 2048; rng = zufall(id); X, Y = achsen(W, H); dx, dy = X - .5, Y - .5; r = np.hypot(dx, dy) * 2; th = np.arctan2(dy, dx)
    # Strahlen: Scan-Zeile als Winkel gelesen, nach außen verwischt
    q0 = bild('burned_ground_01', 'diff'); z = grau(q0); z = z - unscharf(z, 40)
    u = np.mod(th / (2 * np.pi) * 2048, 2047).astype('f4'); st = 0
    for k, (y0, g) in enumerate([(100, 1), (700, 1.), (1300, 1.)]):
        zz = nd.gaussian_filter1d(cv2.blur(z, (1 + 6 * k, 1))[y0:y0 + 420].astype('f4'), 45, axis=0)
        st = st + eins(cv2.remap(zz, u, (r * 300).astype('f4'), cv2.INTER_LINEAR))
    st = eins(nd.gaussian_filter1d(st, 1.5, axis=1) + 1.3 * feld(W, H, 3.2, rng, 6, 90)); staub = Scan('concrete_debris', W, H, 3.2, .1, .6, 35)
    l = .74 + .2 * st + .05 * wolke(W, H, rng, 150)
    strahl = weich(1, .12, r / np.clip(l + .2, .3, 1.02)) ** 1.25
    kr = .235 + .03 * wolke(W, H, rng, 60) + .012 * feld(W, H, 3.2, rng, 3, 40); innen = weich(-.015, .015, kr - r)
    b = Scan('rubble', W, H, 1.6 * 1.6, .3, .2, 50); bruch = b.hoehe
    tief = -np.clip(1 - (r / kr) ** 2, 0, 1) * 46 + bruch * 14; h = np.where(r < kr, tief, 0) + 10 * np.exp(-((r - kr) / .035) ** 2) * (.6 + bruch) * (r > kr)
    kruem = weich(.62, .8, bruch + .5 * np.exp(-((r - kr) / .09) ** 2) * (r > kr) - .0) * weich(.7, .3, r) * (r > kr)
    russf = np.array([.045, .042, .04], 'f4') * np.ones((H, W, 1), 'f4')
    f = misch(russf, ton(b.farbe, [.17, .155, .14], .85), innen); f = misch(f, np.array([.05, .047, .045], 'f4'), innen * weich(.12, .0, r) * .7)
    hell = weich(.4, 1.8, st) * weich(.3, .55, r) * .55; f = misch(f, ton(staub.farbe, [.4, .37, .33], .8), hell); f = misch(f, ton(b.farbe, [.27, .25, .23], .7), kruem)
    ao = 1 - .5 * innen * weich(kr - .09, kr, r)
    a = np.maximum(np.maximum(innen * .99, strahl * .8), kruem * .95) * rand(W, H, 80)
    speichere(id, f * ao[..., None], a, nplus(norm_aus(unscharf(h, 1.2), .55), nstark(b.normal, .8 ) * innen[..., None] + flach(H, W) * (1 - innen[..., None])), (ao, .96, 0))

# ---------------------------------------------------------------- Einschüsse
def krater(H, W, cx, cy, r, rng, rauh, ecken=9, tief=1.):
    """Muschelförmig ausgeplatzt: eckiger Rand, rauer Bruch, enges Loch. Gibt (innen 0..1, Höhe px, Loch 0..1, Abstand/Radius)."""
    i, j = np.meshgrid(np.arange(W, dtype='f4') - cx, np.arange(H, dtype='f4') - cy)
    d = np.hypot(i, j); th = np.mod(np.arctan2(j, i), 2 * np.pi)
    wi = np.sort((np.arange(ecken) + rng.uniform(-.42, .42, ecken)) / ecken * 2 * np.pi); ra = r * np.clip(rng.lognormal(0, .17, ecken), .72, 1.35)
    R1 = 1 / np.interp(th, np.r_[wi[-1] - 2 * np.pi, wi, wi[0] + 2 * np.pi], np.r_[1 / ra[-1], 1 / ra, 1 / ra[0]])
    R1 = R1 * (1 + .05 * rauh); t = d / R1
    innen = weich(1.02, .97, t); stufe = weich(.62 + .1 * rauh, .5 + .1 * rauh, t)
    lo = r * .15 * (1 + .12 * rauh); loch = weich(lo * 1.15, lo * .8, d)
    h = -(innen * .30 + stufe * .3 + np.clip(1 - t, 0, 1) * .55) * r * tief * .55 + innen * rauh * r * .045 - loch * r * .5
    return innen, h, loch, t

def einschuesse(id, W, breite, treffer, hell, tiefton, staubton, bruchscan='hacked_concrete', risse=3, matt=.95, deck_staub=.5):
    H = W; rng = zufall(id); ppm = W / breite
    b = Scan('rubble', W, H, breite * 2.2, rng.random(), rng.random(), rng.random() * 360, '2k'); c = Scan('rough_concrete', W, H, breite * 1.5, rng.random(), rng.random(), 40)
    rauh = np.clip(.75 * band(b.hoehe, 1.5, 30) + .45 * band(c.hoehe, 1, 9), -2.5, 2.5)
    innen = np.zeros((H, W), 'f4'); h = innen.copy(); loch = innen.copy(); staub = innen.copy(); ri = innen.copy(); tm = innen + 9
    for x, y, r in treffer:
        i_, h_, l_, t = krater(H, W, x * W, y * H, r * ppm, rng, rauh, rng.integers(7, 12)); innen = np.maximum(innen, i_); h = np.minimum(h, h_) + np.maximum(h_, 0) * 0; loch = np.maximum(loch, l_); tm = np.minimum(tm, t)
        staub = np.maximum(staub, np.exp(-np.clip(t - .9, 0, 9) * 2.4))
        for _ in range(rng.poisson(risse)):
            w = rng.random() * 6.28; p = np.array([x * W, y * H]) + .8 * r * ppm * np.array([math.cos(w), math.sin(w)]); risslinie(ri, p, w, r * ppm * rng.uniform(.5, 1.5), max(1.6, r * ppm * .02), rng, .5)
    ri = np.clip(ri, 0, 1) * (1 - innen); staub = staub * (1 + .22 * feld(W, H, breite, rng, 1.5, 20, 'white_plaster_rough_01', 'disp')) * weich(3.2, 1.2, tm)
    ao = np.clip(1 - .5 * np.clip(unscharf(h, 14) - h, 0, None) / 10, .35, 1)
    f = np.ones((H, W, 3), 'f4') * np.array(staubton, 'f4')
    g = np.array(hell, 'f4') * (.86 + .09 * rauh + .5 * (grau(c.farbe) - grau(c.farbe).mean()))[..., None]; g = misch(g, np.array(tiefton, 'f4') * (.9 + .1 * rauh)[..., None], weich(.62, .35, tm + .07 * rauh))
    f = misch(f, g, innen) * ao[..., None]; f = misch(f, np.array([.035, .03, .027], 'f4'), np.maximum(loch, ri))
    a = np.maximum(np.maximum(innen * .99, staub * deck_staub * (1 - innen)), ri * .85) * rand(W, H, 30)
    n = norm_aus(unscharf(h - ri * 3, .8), .8)
    speichere(id, f, a, n, (ao, matt, 0))
def streuung(id, n, rmin, rmax, breite):
    rng = zufall(id + 's'); p = []
    for _ in range(4000):
        r = rng.uniform(rmin, rmax); x, y = np.clip(rng.normal(.5, .2, 2), 0, 1); m = r * 2.6 / breite
        if m < x < 1 - m and m < y < 1 - m and all(math.hypot(x - a, y - b) > (r + c) * 1.5 / breite for a, b, c in p): p.append((x, y, r))
        if len(p) == n: break
    return p
E_ = 'einschuss einschussloch kugel treffer bullet hole impact'.split()
PUTZ = dict(hell=[.66, .61, .54], tiefton=[.45, .3, .22], staubton=[.68, .64, .58]); BET = dict(hell=[.56, .55, .53], tiefton=[.4, .39, .375], staubton=[.6, .59, .57])
QB = ['rubble', 'rough_concrete', 'white_plaster_rough_01']
@decal('einschuss_putz_01', 'Einschuss Putz, groß', [.4, .4], 'wand', E_ + ['putz', 'plaster'], 'Einzelner Treffer auf Putzfassade, Ziegel schimmert im Grund. Nicht auf Metall oder Holz.', QB)
def _(id): einschuesse(id, 1024, .4, [(.5, .5, .075)], **PUTZ)
@decal('einschuss_putz_02', 'Einschuss Putz, klein', [.24, .24], 'wand', E_ + ['putz', 'plaster'], 'Kleinkaliber-Treffer auf Putz; mit einschuss_putz_01 mischen und drehen.', QB)
def _(id): einschuesse(id, 1024, .24, [(.5, .5, .036)], risse=4, **PUTZ)
@decal('einschuss_putz_salve', 'Salve auf Putz', [1.6, 1.6], 'wand', E_ + ['putz', 'plaster', 'salve', 'burst'], 'Streuung um Fenster und Deckungen in einem Decal, spart viele einzelne.', QB)
def _(id): einschuesse(id, 2048, 1.6, streuung(id, 14, .02, .062, 1.6), risse=1, **PUTZ)
@decal('einschuss_beton_01', 'Einschuss Beton', [.35, .35], 'wand', E_ + ['beton', 'concrete'], 'Treffer auf Beton, Bordstein, Betonsperren.', QB)
def _(id): einschuesse(id, 1024, .35, [(.5, .5, .055)], risse=5, **BET)
@decal('einschuss_beton_salve', 'Salve auf Beton', [1.4, 1.4], 'wand', E_ + ['beton', 'concrete', 'salve', 'burst'], 'Streuung auf Betonsperren und Pfeilern.', QB)
def _(id): einschuesse(id, 2048, 1.4, streuung(id, 11, .018, .05, 1.4), risse=2, **BET)

def metall(id, W, breite, treffer):
    H = W; rng = zufall(id); ppm = W / breite; i, j = np.meshgrid(np.arange(W, dtype='f4'), np.arange(H, dtype='f4'))
    q = Scan('rusty_metal_04', W, H, breite * 2, .2, .2, 30); fe = feld(W, H, breite * 2, rng, 1, 14, 'rusty_metal_04'); fg = feld(W, H, breite * 2, rng, 3, 40, 'rusty_metal_03')
    h = np.zeros((H, W), 'f4'); loch = h.copy(); blank = h.copy(); rost = h.copy(); schm = h.copy()
    for x, y, r in treffer:
        d = np.hypot(i - x * W, j - y * H) / (r * ppm); th = np.arctan2(j - y * H, i - x * W); k = sum(rng.uniform(.03, .09) * np.cos(n * th + rng.random() * 6.28) for n in (2, 3, 5, 8, 13)); d = d * (1 + k)
        z = sum(rng.uniform(.05, .1) * np.cos(n * th + rng.random() * 6.28) for n in (5, 7, 11))
        l = weich(1.03, .96, d); loch = np.maximum(loch, l); lippe = np.exp(-((d - 1.22) / .16) ** 2) * (1 + 2 * z); delle = -np.exp(-(np.clip(d - 1, 0, 9) / 1.1) ** 2)
        h += (lippe * .34 + delle * .5) * r * ppm * (1 - l) - l * r * ppm
        blank = np.maximum(blank, weich(.0, .2, 1.95 + .22 * fg + .1 * fe + 1.2 * k - d) * (1 - l)); rost = np.maximum(rost, weich(-.35, .5, 1.95 + .3 * fg + .15 * fe - d) * (1 - l)); schm = np.maximum(schm, np.exp(-np.clip(d - 1, 0, 9) * .75))
    kr = feld(W, H, breite, rng, .8, 6, 'rusty_metal_04')
    f = misch(np.array([.06, .055, .05], 'f4') * np.ones((H, W, 1), 'f4'), np.array([.33, .16, .075], 'f4') * (1 + .2 * fe)[..., None], rost); f = misch(f, np.array([.56, .55, .53], 'f4') * (1 + .06 * kr)[..., None], blank * .92); f = misch(f, np.array([.012, .011, .01], 'f4'), loch)
    a = np.maximum.reduce([loch, blank, rost * .9, schm * .4 * (1 + .2 * fg)]) * rand(W, H, 40)
    speichere(id, f, a, norm_aus(unscharf(h, 1.2), .8), (1 - .5 * loch, np.clip(.38 + .1 * kr + .45 * rost * (1 - blank), .2, 1) + .6 * loch, blank * .95))
@decal('einschuss_metall_01', 'Durchschuss Blech', [.12, .12], 'wand', E_ + ['metall', 'blech', 'metal', 'auto'], 'Karosserie, Tore, Fässer, Schilder: blanker Kragen und dunkles Loch.', ['rusty_metal_04', 'rusty_metal_03'])
def _(id): metall(id, 1024, .12, [(.5, .5, .0095)])
@decal('einschuss_metall_salve', 'Durchschüsse Blech, Streuung', [.9, .9], 'wand', E_ + ['metall', 'blech', 'metal', 'auto', 'salve'], 'Autotüren und Rolltore mit mehreren Treffern.', ['rusty_metal_04', 'rusty_metal_03'])
def _(id): metall(id, 2048, .9, [(x, y, r / 4.5) for x, y, r in streuung(id, 13, .034, .046, .9)])

def glas(id, W, treffer, breite, ringe):
    H = W; rng = zufall(id); li = np.zeros((H, W), 'f4'); mat = li.copy(); loch = li.copy(); i, j = np.meshgrid(np.arange(W, dtype='f4'), np.arange(H, dtype='f4')); rad = li.copy()
    for x, y, r in treffer:
        P = np.array([x * W, y * H]); R0 = r * W / breite; n = int(rng.integers(17, 26)); wi = np.sort((np.arange(n) + rng.uniform(-.4, .4, n)) / n * 6.283); la = R0 * rng.uniform(5, 17, n) * (1 + (rng.random(n) < .25) * .6)
        for w, l in zip(wi, la):
            risslinie(li, P + R0 * np.array([math.cos(w), math.sin(w)]), w, l, 2.6, rng, .07, .018)
        for k in range(ringe):   # Ringe laufen nur von Riss zu Riss, gerade und lückenhaft
            rr = R0 * (1.7 + k ** 1.25 * 1.35)
            for a_, b_, la_, lb_ in zip(wi, np.r_[wi[1:], wi[0] + 6.283], la, np.r_[la[1:], la[0]]):
                if rng.random() < .82 - k * .1 and rr < min(la_, lb_):
                    q1, q2 = (P + rr * rng.uniform(.9, 1.1) * np.array([math.cos(w), math.sin(w)]) for w in (a_, b_)); cv2.line(li, tuple(int(v * 16) for v in q1), tuple(int(v * 16) for v in q2), .8, 1 + (k < 2), cv2.LINE_AA, 4)
                    if rng.random() < .3: cv2.fillPoly(rad, [np.array([q1, q2, P + (rr * .75) * np.array([math.cos((a_ + b_) / 2), math.sin((a_ + b_) / 2)])]).astype(int)], float(rng.uniform(.15, .5)))
        d = np.hypot(i - P[0], j - P[1]) / R0; fe = feld(W, H, breite, rng, 1, 12, 'rubble', 'disp'); mat = np.maximum(mat, weich(1.9, 1., d * (1 + .1 * fe)) * (.75 + .15 * fe)); loch = np.maximum(loch, weich(1.02, .9, d * (1 + .09 * fe)))
    li = np.clip(li, 0, 1); glow = unscharf(li, 2.2) * .5
    a = np.maximum.reduce([li * .92, glow, mat * .85, rad * .35, loch]) * rand(W, H, 60)
    f = misch(np.array([.8, .84, .83], 'f4') * np.ones((H, W, 1), 'f4'), np.array([.02, .022, .022], 'f4'), loch)
    speichere(id, f, a, norm_aus(unscharf(li, 1) * 3 + rad * 6 + mat * 4, .7), (1, .22 + .5 * mat, 0))
@decal('einschuss_glas_01', 'Durchschuss Scheibe', [.5, .5], 'wand', E_ + ['glas', 'scheibe', 'glass', 'crack'], 'Fenster und Autoscheiben, Sprungnetz strahlt aus. Rissbild gezeichnet, Bruchkorn aus Scan.', ['rubble'])
def _(id): glas(id, 1024, [(.5, .5, .012)], .5, 6)
@decal('einschuss_glas_02', 'Drei Durchschüsse Scheibe', [.9, .9], 'wand', E_ + ['glas', 'scheibe', 'glass', 'crack'], 'Windschutzscheiben und Schaufenster mit Salve.', ['rubble'])
def _(id): glas(id, 1536, [(.34, .38, .012), (.6, .52, .014), (.45, .7, .011)], .9, 5)

# ---------------------------------------------------------------- Putz ab
def putz_ab(id, W, H, breite, form, ziegel, x, y, putzton, unterputz=.05):
    """form(X, Y) > 0 = Putz fehlt. Drei Lagen: Oberputz-Bruchkante, Unterputz, Ziegel."""
    rng = zufall(id); ppm = W / breite; X, Y = achsen(W, H)
    s1 = feld(W, H, breite, rng, 6, 60, 'cracked_concrete_wall'); s2 = feld(W, H, breite, rng, 1.2, 9, 'white_plaster_rough_01', 'disp')
    dx, dy = 26 * wolke(W, H, rng, 34), 26 * wolke(W, H, rng, 34)
    S = verzerr(form(X, Y).astype('f4'), dx, dy) + .030 * s1 + .006 * s2                      # in Bildbreiten
    weg = weich(-.004, .004, S); u = unterputz * (1.0 + .75 * wolke(W, H, rng, 45)) + .02 * feld(W, H, breite, rng, 3, 40, 'concrete_wall_003')
    offen = weich(-.004, .006, S - np.clip(u, .008, 1))
    z = Scan(ziegel, W, H, breite, x, y); p = Scan('rough_concrete', W, H, breite, .3, .1, 0)
    h = -weg * 13 - offen * 15 + offen * z.hoehe * 9 + weg * (1 - offen) * (p.hoehe * 5 + s2)
    ao = np.clip(1 - np.clip(unscharf(h, 16) - h, 0, None) / 17, .3, 1) * np.clip(1 - np.clip(unscharf(h, 5) - h, 0, None) / 24, .5, 1)
    unter = ton(p.farbe, putzton, .9) * (1 + .07 * s2 + .05 * s1)[..., None]
    f = misch(unter, z.farbe * .92, offen); staub = weich(.2, 1.8, feld(W, H, breite, rng, 2, 50, 'dirty_concrete')) * offen * .4; f = misch(f, np.array(putzton, 'f4') * .92, staub)
    kante = weich(-.014, -.002, S) * (1 - weg); f = misch(f, np.array(putzton, 'f4') * 1.28, kante)   # heller Bruch des Oberputzes
    n = nplus(norm_aus(unscharf(h, .9), .42), nstark(z.normal, 1.) * offen[..., None] + nstark(p.normal, .9) * (1 - offen[..., None]))
    speichere(id, f * misch(np.ones((H, W), 'f4'), ao, weg)[..., None], np.maximum(weg, kante * .85) * rand(W, H, 12), n, (ao, .93, 0))
def el(X, Y, x, y, a, b, w=0):   # vorzeichenbehafteter Abstand (grob) einer Ellipse
    c, s = math.cos(w), math.sin(w); u, v = (X - x) * c + (Y - y) * s, -(X - x) * s + (Y - y) * c
    return (1 - np.sqrt((u / a) ** 2 + (v / b) ** 2)) * min(a, b)
P_ = 'putz abgeplatzt ziegel schaden plaster broken brick damage wand wall'.split()
@decal('putz_ab_gross', 'Putz großflächig ab, Ziegel frei', [2., 2.], 'wand', P_, 'Große Fehlstelle auf Gründerzeitfassaden. Ziegellagen müssen waagerecht bleiben: nicht drehen, nur spiegeln.', ['church_bricks_02', 'rough_concrete', 'cracked_concrete_wall'], drehen=False)
def _(id): putz_ab(id, 1536, 1536, 2, lambda X, Y: np.maximum.reduce([el(X, Y, .45, .42, .26, .24), el(X, Y, .62, .6, .2, .22, .4), el(X, Y, .3, .62, .1, .09), el(X, Y, .7, .24, .07, .06)]), 'church_bricks_02', .1, .2, [.56, .5, .42])
@decal('putz_ab_ecke', 'Putz senkrecht abgeplatzt', [1., 2.], 'wand', P_ + ['kante', 'ecke'], 'Neben Fenstern, an Hausecken und Fallrohren. Nicht drehen.', ['red_brick_03', 'rough_concrete', 'cracked_concrete_wall'], drehen=False)
def _(id): putz_ab(id, 1024, 2048, 1, lambda X, Y: np.maximum.reduce([el(X, Y * 2, .5, .62, .2, .42, .1), el(X, Y * 2, .56, 1.3, .23, .34, -.2), el(X, Y * 2, .33, 1.72, .08, .07)]), 'red_brick_03', .4, .1, [.52, .48, .42], .04)
@decal('putz_ab_klein', 'Putzflecken klein', [1.1, 1.1], 'wand', P_ + ['flecken'], 'Kleine Fehlstellen zum Verteilen zwischen den großen; meist nur bis zum Unterputz.', ['red_brick_03', 'rough_concrete', 'cracked_concrete_wall'], drehen=False)
def _(id): putz_ab(id, 1024, 1024, 1.1, lambda X, Y: np.maximum.reduce([el(X, Y, .38, .42, .19, .13, .3), el(X, Y, .7, .62, .11, .14), el(X, Y, .27, .75, .06, .05), el(X, Y, .74, .27, .05, .06), el(X, Y, .5, .83, .035, .03)]), 'red_brick_03', .7, .6, [.55, .51, .45], .075)
@decal('beton_ab_bewehrung', 'Beton abgeplatzt, Stahl frei', [1.5, 1.5], 'wand', 'beton bewehrung stahl abgeplatzt rebar concrete spall wand'.split(), 'Echte Fehlstelle aus dem Scan: Pfeiler, Brücken, Balkonunterseiten, Betonsperren. Nicht auf Ziegelwänden.', ['rebar_reinforced_concrete'])
def _(id):
    W = H = 1536; q = Scan('rebar_reinforced_concrete', W, H, 1.5, -.1, .1); c = q.farbe; rosa = unscharf(c[..., 0] - c[..., 1], 2)
    m = (rosa < .13).astype('u1'); m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, cv2.getStructuringElement(2, (31, 31))); m = cv2.morphologyEx(m, cv2.MORPH_OPEN, cv2.getStructuringElement(2, (15, 15)))
    rng = zufall(id); X, Y = achsen(W, H)   # der Scan reicht über den Rand hinaus: mit unregelmäßigem Umriss schließen
    m = m * (el(X, Y, .56, .46, .4, .4) + .05 * wolke(W, H, rng, 70) + .022 * feld(W, H, 1.5, rng, 4, 50, 'rubble') > 0); lab, n = nd.label(m); gr = nd.sum(m, lab, range(n + 1)); ok = np.array([k > 0 and gr[k] > 5000 for k in range(n + 1)])
    w = unscharf(ok[lab].astype('f4'), 1.5); a = weich(.25, .7, w); g = grau(c)[..., None] * np.array([1.03, 1, .95], 'f4'); f = misch(c, g, weich(.02, .1, rosa) * .95)
    speichere(id, f, a * rand(W, H, 30), nstark(q.normal, 1.15), (q('arm')[..., 0], q('arm')[..., 1], 0))

# ---------------------------------------------------------------- Risse
def riss(id, scan, W, H, breite, x, y, dreh, farbe, schwelle, dicke=1., huelle=None, luma=True, weite=25, mindest=250, rand_px=90, saum=.35):
    """Riss aus dem Scan: dunkle, tiefe, dünne Stellen; kleine Punkte fliegen raus."""
    q = Scan(scan, W, H, breite, x, y, dreh); g, h = grau(q.farbe), q.hoehe
    t = np.clip(unscharf(g, weite) - g, 0, None) / .12 * (1 if luma else .3) + np.clip(unscharf(h, weite) - h, 0, None) / .2
    t = unscharf(t, 1.0); m = t > schwelle; lab, n = nd.label(nd.binary_dilation(m, iterations=2)); gr = nd.sum(m, lab, range(n + 1)); ob = nd.find_objects(lab)
    ok = np.array([False] + [gr[k + 1] > mindest and max(o[0].stop - o[0].start, o[1].stop - o[1].start) > W * .08 for k, o in enumerate(ob)])
    halt = unscharf(ok[lab].astype('f4'), 2); a = weich(schwelle * .55, schwelle * 1.5, t) * np.clip(halt * 1.6, 0, 1)
    X, Y = achsen(W, H); hu = rand(W, H, rand_px) if huelle is None else huelle(X, Y) * rand(W, H, 40)
    s = np.clip(unscharf(a, 9) * 1.6, 0, 1) * saum
    f = misch(np.array(farbe, 'f4') * 1.7 * np.ones((H, W, 1), 'f4'), np.array(farbe, 'f4'), a) * (.75 + .5 * np.clip(g / g.mean(), .5, 1.5))[..., None]
    speichere(id, f, np.maximum(a * .95, s) * np.clip(hu, 0, 1), nplus(norm_aus(-unscharf(a, 1.1) * 7 * dicke, .8), flach(H, W)), (1 - .5 * a, .95, 0))
RI = 'riss sprung crack fracture'.split()
@decal('riss_asphalt_lang', 'Langer Riss im Asphalt', [.75, 3.], 'boden', RI + ['asphalt', 'straße'], 'Längs- oder Querriss über die Fahrbahn; mehrere aneinander setzen und drehen.', ['asphalt_02'])
def _(id): riss(id, 'asphalt_02', 512, 2048, .75, -.02, .02, 0, [.06, .055, .05], .75, mindest=1500, huelle=lambda X, Y: weich(0, .06, Y) * weich(1, .94, Y) * weich(.02, .15, X) * weich(.98, .85, X))
@decal('riss_asphalt_netz', 'Rissnetz im Belag', [1.8, 1.8], 'boden', RI + ['asphalt', 'beton', 'netz'], 'Ermüdeter Belag an Fahrbahnrändern und unter Kettenspuren, auch auf Betonböden.', ['cracked_concrete'])
def _(id): riss(id, 'cracked_concrete', 1536, 1536, 1.8, .05, .0, 0, [.09, .08, .07], .5, 1.4, lambda X, Y: weich(1., .62, np.hypot(X - .5, Y - .5) * 2 + .16 * wolke(1536, 1536, zufall(id), 120)), weite=30)
@decal('riss_asphalt_fein', 'Feiner Riss im Asphalt', [.7, 2.8], 'boden', RI + ['asphalt', 'straße', 'fein'], 'Dünner, unterbrochener Riss zwischen den großen.', ['asphalt_02'])
def _(id): riss(id, 'asphalt_02', 512, 2048, .7, .6, .5, 0, [.07, .063, .057], .8, mindest=1300, huelle=lambda X, Y: weich(0, .06, Y) * weich(1, .94, Y) * weich(.02, .15, X) * weich(.98, .85, X))
@decal('riss_wand_02', 'Setzriss, verzweigt', [1., 2.5], 'wand', RI + ['putz', 'setzriss', 'wand'], 'Von Fensterecken schräg nach oben oder unten. Linienverlauf gezeichnet, Bruchkante aus Scan.', ['rough_concrete', 'white_plaster_rough_01'])
def _(id):
    W, H = 820, 2048; rng = zufall(id); li = np.zeros((H, W), 'f4'); p = np.array([W * .5, 30.]); w = 1.45
    # Der Riss springt: in Knicken um die Steine herum
    dk = 9.
    while p[1] < H - 60:
        w = np.clip(1.5 + rng.normal(0, .55) - (p[0] / W - .5) * -1.6, .2, 2.9); l = rng.uniform(18, 70); q = p + l * np.array([math.cos(w), abs(math.sin(w)) + .1]); q[0] = np.clip(q[0], W * .2, W * .8)
        cv2.line(li, tuple(int(v * 16) for v in p), tuple(int(v * 16) for v in q), 1., max(1, round(dk * rng.uniform(.6, 1.15))), cv2.LINE_AA, 4)
        if rng.random() < .17: risslinie(li, q, w + rng.choice([-1, 1]) * rng.uniform(.6, 1.2), rng.uniform(80, 420), dk * .5, rng, .45, .05)
        dk = 9 * (1 - (q[1] / H) ** 1.5) + 1.2; p = q
    fe, gr_ = feld(W, H, 1, rng, 1, 8, 'white_plaster_rough_01', 'disp'), feld(W, H, 1, rng, 4, 30, 'rubble', 'disp')
    li = verzerr(li, 4 * fe + 7 * gr_, 4 * np.roll(fe, 91) + 7 * np.roll(gr_, 57)); d = nd.distance_transform_edt(li < .4)
    a = weich(.25, .7, li); br = weich(9 + 5 * gr_, 3, d) * (gr_ > -.2) * (1 - a)
    f = misch(np.array([.63, .59, .52], 'f4') * (1 + .06 * fe)[..., None], np.array([.07, .06, .05], 'f4'), a); s = np.exp(-d / 12) * .3 * (1 - a); f = misch(f, np.array([.25, .22, .19], 'f4'), (s > br) * 1.)
    speichere(id, f, np.maximum.reduce([a * .96, br * .8, s]) * weich(1, .9, achsen(W, H)[1]) * rand(W, H, 24), norm_aus(-unscharf(a, 1) * 8 - unscharf(br, 1) * 2.5, .8), (1 - .5 * a, .95, 0))

# ---------------------------------------------------------------- Nässe, Öl
def senke(id, W, H, breite, scan, x, y, dreh, form, grob=.34):
    """Pfütze steht dort, wo der Scan tief liegt."""
    rng = zufall(id); q = Scan(scan, W, H, breite, x, y, dreh); X, Y = achsen(W, H); h = eins(unscharf(q.hoehe, 7) - unscharf(q.hoehe, W * .16))
    return form(X, Y) - grob * .32 * np.clip(h, -2.5, 2.5) + .13 * wolke(W, H, rng, W * .055) + .012 * feld(W, H, breite, rng, 1, 12, 'clean_asphalt', 'disp')
def pfuetze(id, W, H, breite, *a, truebe=(.075, .066, .055), **k):
    s = senke(id, W, H, breite, *a, **k); wasser = weich(0, .045, s); feucht = weich(-.24, .02, s) ** 1.3; tiefe = weich(0, .7, s)
    ra = rand(W, H, 50); schlick = np.exp(-(s / .035) ** 2) * .5
    f = misch(np.array([.1, .088, .075], 'f4') * np.ones((H, W, 1), 'f4'), np.array(truebe, 'f4'), wasser); f = misch(f, np.array([.24, .21, .175], 'f4'), schlick * (1 - wasser))
    speichere(id, f, np.maximum(feucht * .5, wasser * (.62 + .3 * tiefe)) * ra, flach(H, W), (1, misch(np.full((H, W), .5, 'f4'), np.float32(.03), wasser), 0))
PF = 'pfütze wasser nass regen puddle water wet boden ground'.split()
@decal('pfuetze_01', 'Pfütze groß', [3., 3.], 'boden', PF, 'Senken in Asphalt und Pflaster, spiegelt über die Glätte. Nur auf waagerechten Flächen.', ['road_damaged_2'])
def _(id): pfuetze(id, 1536, 1536, 3, 'road_damaged_2', .1, .3, 25, lambda X, Y: .5 - np.hypot((X - .5) * 1.05, (Y - .5) * 1.35) * 1.3)
@decal('pfuetze_02', 'Pfützen klein, mehrere', [2.4, 2.4], 'boden', PF, 'Mehrere kleine Lachen, zum Verteilen zwischen großen.', ['damaged_concrete_floor_03'])
def _(id): pfuetze(id, 1024, 1024, 2.4, 'damaged_concrete_floor_03', .4, .1, 60, lambda X, Y: np.maximum.reduce([el(X, Y, .36, .4, .22, .15, .4), el(X, Y, .7, .62, .14, .17), el(X, Y, .34, .74, .1, .06)]) * 2.1 - .04, grob=.4)
@decal('pfuetze_bordstein', 'Rinnsal am Bordstein', [4., 1.], 'boden', PF + ['bordstein', 'rinne', 'curb'], 'Lang und schmal für Rinnstein und Spurrillen; auch in Reifenspuren.', ['dirty_concrete', 'road_damaged_2'])
def _(id): pfuetze(id, 2048, 512, 4, 'road_damaged_2', .6, .2, 0, lambda X, Y: .52 - np.maximum(np.abs(Y - .56) * 1.75, (np.abs(X - .5) * 2) ** 3 * .62), grob=.42)

def oel(id, W, breite, form, tropfen):
    rng = zufall(id); X, Y = achsen(W, W); q = Scan('dirty_concrete', W, W, breite * 1.4, .3, .1, 15); po = feld(W, W, breite, rng, .8, 8, 'clean_asphalt', 'disp')
    s = form(X, Y) + .05 * wolke(W, W, rng, W * .05) + .012 * feld(W, W, breite, rng, 2, 25, 'dirty_concrete')
    for _ in range(tropfen):
        w, r = rng.random() * 6.28, .16 + rng.exponential(.11); s = np.maximum(s, el(X, Y, .5 + r * math.cos(w), .5 + r * math.sin(w), *(rng.uniform(.004, .022) * np.array([1, rng.uniform(.8, 1.2)]))) * 6)
    satt = weich(-.004, .03, s); hof = weich(-.09, .0, s + .012 * po) ** 1.6; glanz = weich(.03, .12, s + .02 * wolke(W, W, rng, W * .03))
    f = misch(np.array([.085, .07, .055], 'f4') * np.ones((W, W, 1), 'f4'), np.array([.022, .02, .019], 'f4'), satt) * (1 + .1 * po)[..., None]
    speichere(id, f, np.maximum(satt * (.86 + .1 * glanz), hof * .55) * rand(W, W, 40), None, (1, np.clip(misch(np.full((W, W), .62, 'f4'), np.float32(.1), glanz) + .04 * po, .05, 1), 0))
OE = 'öl ölfleck werkstatt oil stain leak boden ground'.split()
@decal('oelfleck_01', 'Ölfleck frisch', [1.2, 1.2], 'boden', OE, 'Unter Motoren, in Werkstätten, Tankstellen; die Mitte glänzt noch.', ['dirty_concrete', 'clean_asphalt'])
def _(id): oel(id, 1024, 1.2, lambda X, Y: np.maximum(el(X, Y, .48, .5, .2, .15, .3), el(X, Y, .62, .58, .1, .09)), 34)
@decal('oelfleck_02', 'Öltropfen, eingetrocknet', [1.4, 1.4], 'boden', OE + ['tropfen', 'drops'], 'Parkplätze und Boxengasse: viele kleine alte Tropfen.', ['dirty_concrete', 'clean_asphalt'])
def _(id): oel(id, 1024, 1.4, lambda X, Y: np.maximum(el(X, Y, .5, .47, .05, .06), el(X, Y, .42, .56, .03, .03)) - .015, 85)

# ---------------------------------------------------------------- Reifen
def gummi(u, l, rng, W, H, breite, blockiert=0.):
    """u = quer im Reifen -1..1, l = Meter längs. Gummi bleibt auf den Kornspitzen des Asphalts."""
    ri = np.ones_like(u)
    for m in (-.52, 0, .52): ri = ri * (1 - .55 * np.exp(-((u - m) / .055) ** 2) * (1 - .3 * blockiert))
    quer = .86 + .14 * np.sign(np.sin((l / .034 + np.abs(u) * 1.6) * 6.283)) * (1 - blockiert)
    schulter = 1 + .35 * np.exp(-((np.abs(u) - .82) / .13) ** 2)
    korn = band(Scan('clean_asphalt', W, H, breite, .2, .3, 0)('disp'), .7, 9); gr = feld(W, H, breite, rng, 5, 70, 'dirty_concrete')
    a = weich(1.02, .88, np.abs(u) + .03 * korn) * ri * quer * schulter
    return np.clip(a * (.84 + .16 * korn + .1 * gr), 0, 1)
RE = 'reifen reifenspur spur gummi tire tyre track skid asphalt straße rallye'.split()
@decal('reifen_gerade', 'Reifenspur gerade', [.5, 4.], 'boden', RE, 'Eine Radspur auf Asphalt, längs endlos; für Autos doppelt mit etwa 1,45 m Abstand.', ['clean_asphalt', 'dirty_concrete'], kachelt='y')
def _(id):
    W, H = 256, 2048; rng = zufall(id); X, Y = achsen(W, H); a = gummi((X - .5) * .5 / .1, Y * 4.08, rng, W, H, .5)
    n = 200; t = np.linspace(0, 1, n)[:, None]; a[-n:] = a[-n:] * (1 - t) + a[:n][::-1] * t  # Ende spiegelt den Anfang, die Naht passt
    speichere(id, np.ones((H, W, 3), 'f4') * np.array([.05, .048, .046], 'f4'), a * .72 * rand(W, H, 20, y=False), None, (1, .78, 0), 'y')
@decal('bremsspur', 'Bremsspur blockiert', [.5, 5.], 'boden', RE + ['bremsspur', 'brake'], 'Vollbremsung vor Kurven und Unfallstellen; Anfang zart, Ende hart. Paarweise setzen.', ['clean_asphalt', 'dirty_concrete'])
def _(id):
    W, H = 256, 2048; rng = zufall(id); X, Y = achsen(W, H); v = .02 * np.sin(Y * 5) + .008 * np.sin(Y * 17)
    a = gummi((X - .5 + v) * .5 / .105, Y * 5, rng, W, H, .5, 1.); st = 1 - .25 * weich(.2, .9, np.sin(Y * 150) * .5 + .5) * weich(.5, .1, Y)
    speichere(id, np.ones((H, W, 3), 'f4') * np.array([.032, .031, .03], 'f4'), a * st * weich(0, .4, Y) * weich(1, .985, Y) * .92 * rand(W, H, 14, y=False), None, (1, .66, 0))
@decal('reifen_kurve', 'Driftspur Kurve, zwei Räder', [5., 5.], 'boden', RE + ['drift', 'kurve', 'donut'], 'Viertelkreis mit 3,7 m Außenradius, Kurveninneres unten links. Rallye-Kehren, Straßenkampf mit Autos.', ['clean_asphalt', 'dirty_concrete'])
def _(id):
    W = H = 2048; rng = zufall(id); X, Y = achsen(W, H); x, y = X * 5, (1 - Y) * 5; r = np.hypot(x, y); th = np.arctan2(y, x); a = np.zeros((H, W), 'f4')
    for R_, b, s0, s1, d in ((3.55, .13, .1, 1.45, .95), (2.2, .1, .3, 1.2, .62)):
        rr = R_ + .13 * np.sin(th * 2.3 + .4); k = gummi((r - rr) / b, th * R_, rng, W, H, 5, .8); a = np.maximum(a, k * weich(s0, s0 + .4, th) * weich(s1, s1 - .3, th) * d)
    speichere(id, np.ones((H, W, 3), 'f4') * np.array([.035, .034, .033], 'f4'), a * .9 * rand(W, H, 40), None, (1, .7, 0))
@decal('reifen_erde', 'Reifenspur in Erde', [.6, 2.4], 'boden', 'reifen reifenspur schlamm erde profil tire track mud dirt offroad motocross rallye'.split(), 'Stollenprofil in weichem Boden, längs endlos. Nicht auf Asphalt (dort reifen_gerade).', ['brown_mud'], kachelt='y')
def _(id):
    W, H = 512, 2048; X, Y = achsen(W, H); q = Scan('brown_mud', W, H, .6, .1, .2); n = 260; t = np.linspace(0, 1, n)[:, None]
    def rund_y(a): a = a.copy(); k = t if a.ndim == 2 else t[..., None]; a[-n:] = a[-n:] * (1 - k) + a[:n][::-1] * k; return a
    g = band(rund_y(q.hoehe), 1, 22); gg = band(rund_y(q.hoehe), 5, 60); u = (X - .5) * .6 / .125 + .035 * gg
    l = Y * 2.4 / .08; vers = np.where(u > 0, .5, 0.); fr = np.mod(l + vers - np.abs(u) * .55, 1)     # Stollen im Pfeil
    st = weich(.0, .1, fr) * weich(.56, .46, fr) * weich(.05, .13, np.abs(u)) * weich(.98, .88, np.abs(u))
    boden = weich(1.12, .92, np.abs(u)); wall = np.exp(-((np.abs(u) - 1.22) / .16) ** 2) * (1 + .5 * gg)
    h = -boden * 9 - unscharf(st, 1.5) * 11 + wall * 9 + g * 2.6 + gg * 1.12
    ao = np.clip(1 - np.clip(unscharf(h, 12) - h, 0, None) / 18, .45, 1.1); f = ton(rund_y(q.farbe), [.2, .15, .105], .85) * ao[..., None]
    a = weich(1.85, 1.2, np.abs(u) + .16 * gg) * rand(W, H, 26, y=False)
    speichere(id, f, a * .98, nplus(norm_aus(unscharf(h, .8), .5), nstark(rund_y(q.normal), .6)), (ao.clip(0, 1), misch(np.full((H, W), .92, 'f4'), np.float32(.62), st), 0), 'y')

@decal('schlammspritzer', 'Schlammspritzer', [1.4, 1.4], 'wand', 'schlamm spritzer dreck mud splash splatter rallye motocross auto'.split(), 'Auf Banden, Autos, Mauern neben der Strecke; frei drehen.', ['brown_mud'])
def _(id):
    W = H = 1024; rng = zufall(id); h = np.zeros((H, W), 'f4'); q = Scan('brown_mud', W, H, 1.4, .3, .5, 10); t = band(q.hoehe, 1, 16)
    for _ in range(950):
        w = rng.random() * 6.283; r = min(.47, abs(rng.normal(0, .17)) + .02); gr = rng.lognormal(.95, .7) * (1.7 - 2.6 * r); s = 1 + 5 * r * rng.random()
        p = (int((.5 + r * math.cos(w)) * W * 8), int((.52 + r * math.sin(w)) * H * 8)); cv2.ellipse(h, p, (int(gr * s * 8), int(gr * 8)), math.degrees(w), 0, 360, 1., -1, cv2.LINE_AA, 3)
    h = verzerr(unscharf(h, 2.4), 3 * t, 3 * np.roll(t, 77)); a = weich(.34, .5, h); rel = unscharf(a, 3) * 7 * (1 + .16 * t)
    f = ton(q.farbe, [.225, .165, .11], .85) * (.82 + .25 * unscharf(a, 5))[..., None]
    speichere(id, f, a * .97 * rand(W, H, 20), nplus(norm_aus(rel, .9), nstark(q.normal, .5)), (1, .8, 0))

# ---------------------------------------------------------------- Laub, Kies, Staub, Markierung
_blaetter = []
def blaetter():
    """Einzelne Blätter aus dem Scan ausschneiden: helle, farbige, geschlossene Flächen."""
    if _blaetter: return _blaetter
    c = bild('leaves_forest_ground', 'diff', '4k'); n = bild('leaves_forest_ground', 'nor', '4k'); g = unscharf(c.max(2), 2.0); kante = np.hypot(*np.gradient(unscharf(grau(c), 1.6)))
    m = (g > .5) & (kante < .028); m = cv2.morphologyEx(m.astype('u1'), cv2.MORPH_OPEN, cv2.getStructuringElement(2, (13, 13))); m = nd.binary_fill_holes(m)
    lab, k = nd.label(m)
    for i, o in enumerate(nd.find_objects(lab)):
        t = lab[o] == i + 1; fl = t.sum()
        if not 3500 < fl < 42000: continue
        cs, _ = cv2.findContours(t.astype('u1'), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE); hu = cv2.contourArea(cv2.convexHull(cs[0]))
        if fl / hu < .86: continue
        t = nd.binary_dilation(np.pad(t, 8), iterations=3); y, x = max(0, o[0].start - 8), max(0, o[1].start - 8); s = (slice(y, y + t.shape[0]), slice(x, x + t.shape[1]))
        if c[s].shape[:2] == t.shape: _blaetter.append(np.dstack([c[s], n[s], unscharf(t.astype('f4'), 1.2)]).astype('f4'))
    print('   Blätter gefunden:', len(_blaetter)); return _blaetter
def laub(id, W, H, breite, orte):
    rng = zufall(id); L = blaetter(); ppm = W / breite; f = np.zeros((H, W, 3), 'f4'); n = flach(H, W); a = np.zeros((H, W), 'f4'); sch = a.copy(); ha = np.array([.24, .2, .15], 'f4')
    for x, y in orte(rng):
        b = L[rng.integers(len(L))]; hh, ww = b.shape[:2]; s = ppm / (4096 / 1.26) * rng.uniform(.85, 1.35); w = rng.random() * 360; g = int(math.hypot(hh, ww) * s) + 4; M = cv2.getRotationMatrix2D((ww / 2, hh / 2), w, s); M[:, 2] += g / 2 - np.array([ww, hh]) / 2
        r = np.dstack([cv2.warpAffine(b[..., k:k + 3], M, (g, g), flags=cv2.INTER_AREA) for k in (0, 3)] + [cv2.warpAffine(b[..., 6], M, (g, g), flags=cv2.INTER_AREA)])
        px, py = int(x * W - g / 2), int(y * H - g / 2)
        if px < 6 or py < 6 or px + g + 6 >= W or py + g + 6 >= H: continue
        S = (slice(py, py + g), slice(px, px + g)); m = r[..., 6]; S2 = (slice(py + 4, py + 4 + g), slice(px + 3, px + 3 + g))
        weich_ = cv2.GaussianBlur(m, (0, 0), 3); f[S2] *= (1 - .6 * weich_ * a[S2])[..., None]; sch[S2] = np.maximum(sch[S2], weich_ * .6)
        bg = grau(r[..., :3])[..., None]; far = misch(r[..., :3], bg, np.float32(rng.uniform(.0, .45))) * np.array(rng.uniform([.68, .56, .5], [1., .9, .82]), 'f4')
        wr = math.radians(w); v = r[..., 3:6] * 2 - 1; v = np.dstack([v[..., 0] * math.cos(wr) + v[..., 1] * -math.sin(wr), v[..., 0] * math.sin(wr) + v[..., 1] * math.cos(wr), np.maximum(v[..., 2], .2)])
        f[S] = misch(f[S], far, m); n[S] = misch(n[S], v, m); a[S] = np.maximum(a[S], m); sch[S] *= 1 - m
    n = n / np.linalg.norm(n, axis=2, keepdims=True); tot = np.maximum(a, sch * .75); f = misch(np.array([.05, .042, .034], 'f4') * np.ones((H, W, 1), 'f4'), f / np.maximum(a, .15)[..., None] * np.minimum(1, a / .15)[..., None], a)
    speichere(id, f, tot, nstark(n, .8), (1, .74, 0))
LA = 'laub blätter herbst leaves autumn fall boden'.split()
@decal('laub_01', 'Laub verstreut', [1.6, 1.6], 'boden', LA, 'Einzelne Blätter auf Gehweg und Waldweg; drehen und mit laub_02 mischen.', ['leaves_forest_ground'])
def _(id): laub(id, 1536, 1536, 1.6, lambda r: np.clip(r.normal(.5, .22, (150, 2)), .03, .97))
@decal('laub_02', 'Laub angehäuft, länglich', [2.4, .8], 'boden', LA + ['bordstein', 'verwehung'], 'Angewehtes Laub entlang Bordstein und Mauern.', ['leaves_forest_ground'])
def _(id): laub(id, 2048, 682, 2.4, lambda r: np.c_[np.clip(r.beta(1.6, 1.6, 520), .02, .98), np.clip(.93 - r.exponential(.17, 520), .04, .95)])

def verwehung(id, W, H, scan, perioden, zielton, kraft, korn, dichte, rau=.95, zweit=None):
    rng = zufall(id); q = Scan(scan, W, H, 0, 0, .15, perioden=perioden); h = q.hoehe; c = ton(q.farbe, zielton, .8); y = 1 - achsen(W, H)[1]
    s = dichte - y + .075 * wolke(W, H, rng, 45, True) + .03 * wolke(W, H, rng, 14, True) + korn * eins(h - unscharf(h, 14, True)) * .1 + kraft * band(grau(q.farbe), 3, 40, True)
    a = weich(-.05, .17 if korn > .5 else .42, s) * (1 - weich(.88, .99, y)); a = a if korn > .5 else a ** 1.2
    n = nplus(nstark(q.normal, 1.), norm_aus(unscharf(a, 2, True) * 6, .8, True)) if korn > .5 else None   # Staub ist weich, der Boden darunter zeichnet durch
    speichere(id, c, a * .97, n, (np.clip(.75 + .3 * h, 0, 1), rau, 0), 'x')
KI = 'kante rand verwehung bordstein edge drift boden ground'.split()
@decal('kies_kante', 'Kies- und Schuttkante', [4., 1.], 'boden', KI + ['kies', 'schutt', 'gravel'], 'Entlang von Mauern, Bordsteinen, Streckenrändern; dichte Seite an die Wand, waagerecht endlos.', ['concrete_debris'], kachelt='x')
def _(id): verwehung(id, 2048, 512, 'concrete_debris', 2, [.37, .33, .29], .02, 1.2, .42)
@decal('staub_kante', 'Staubverwehung', [4.2, 1.05], 'boden', KI + ['staub', 'sand', 'dust'], 'Weicher Sand- und Staubsaum am Übergang Wand/Boden oder Fahrbahnrand, waagerecht endlos.', ['sandy_gravel'], kachelt='x')
def _(id): verwehung(id, 2048, 512, 'sandy_gravel', 2, [.43, .385, .32], .012, .25, .5)

def markierung(id, W, H, breite, halb, kachel, strich=False):
    rng = zufall(id); X, Y = achsen(W, H); ho = breite * H / W; q = Scan('clean_asphalt', W, H, breite, .3, .6); korn = band(q.hoehe, .8, 10)
    p = grau(Scan('concrete_floor_painted', W, H, breite * 1.0, .1, .2, 90)('diff')); p = eins(unscharf(p, 1.2)); w = eins(cv2.blur(feld(W, H, breite, rng, 3, 90, 'dirty_concrete').astype('f4'), (9, 41)))
    ab = .9 - .34 * p * 1. + .16 * korn - .24 * w; u = np.abs(X - .5) * breite / halb
    m = weich(.42, .7, ab) * weich(1.03, .97, u + .02 * korn + .012 * w)
    if 'y' in kachel: n = 220; t = np.linspace(0, 1, n)[:, None]; m[-n:] = m[-n:] * (1 - t) + m[:n][::-1] * t
    else: m = m * weich(.012, .02, Y + .002 * korn) * weich(.988, .98, Y + .002 * korn)
    sch = np.clip(.2 + .16 * feld(W, H, breite, rng, 2, 60, 'dirty_concrete'), 0, .6); f = misch(np.array([.66, .65, .615], 'f4') * (1 + .05 * korn)[..., None], np.array([.24, .225, .2], 'f4'), sch)
    speichere(id, f, m * .94, norm_aus(unscharf(m, 1) * 2.2, .6), (1, .62, 0), kachel)
MA = 'markierung fahrbahn straße linie farbe road marking line paint'.split()
@decal('markierung_linie', 'Fahrbahnlinie abgenutzt', [.25, 2.], 'boden', MA, 'Rand- und Mittellinie 12 cm breit, längs endlos.', ['concrete_floor_painted', 'clean_asphalt'], kachelt='y')
def _(id): markierung(id, 256, 2048, .25, .06, 'y')
@decal('markierung_balken', 'Zebrabalken abgenutzt', [.62, 3.1], 'boden', MA + ['zebrastreifen', 'crosswalk'], 'Ein Balken eines Zebrastreifens (50 cm) oder Haltelinie; Abstand 50 cm.', ['concrete_floor_painted', 'clean_asphalt'])
def _(id): markierung(id, 512, 2048, .62, .25, '')

# ---------------------------------------------------------------- Detailkarten
def detail(id, name, meter, tags, wofuer, scan, **k): DETAILS[id] = dict(name=name, meter=meter, tags=tags, wofuer=wofuer, quellen=[scan], scan=scan, **k)
detail('beton_fein', 'Detail Beton fein', .3, 'beton concrete fein pore'.split(), 'Für Beton, Estrich, Bordstein; Kachelmaß etwa 30 cm.', 'rough_concrete', stufe='4k', hoch=26)
detail('putz_koernig', 'Detail Putz körnig', .3, 'putz plaster korn wand'.split(), 'Für Fassadenputz und Innenwände.', 'white_plaster_rough_01', stufe='4k', hoch=26)
detail('ziegel_poren', 'Detail Ziegel Poren', .15, 'ziegel brick poren ton'.split(), 'Für Ziegel und Dachziegel; nur Steinflächen, keine Fugen.', 'red_brick_03', stufe='8k', hoch=20, masken='ziegel', fleck=192)
detail('asphalt_korn', 'Detail Asphalt Korn', .4, 'asphalt straße road korn splitt'.split(), 'Für Straßen und Rennstrecken.', 'clean_asphalt', stufe='4k', hoch=24)
detail('metall_kratzer', 'Detail Metall Kratzer', .3, 'metall metal kratzer scratches lack'.split(), 'Für Blech, Lack, Waffen, Geländer. Kratzer gezeichnet, Grundkorn aus Scan.', 'blue_metal_plate', stufe='4k', hoch=20, kratzer=True)
detail('holz_faser', 'Detail Holzfaser', .15, 'holz wood faser maserung'.split(), 'Für Bretter und Balken; Faser läuft senkrecht (V).', 'rough_wood', stufe='4k', hoch=16, fleck=512)
detail('stoff_gewebe', 'Detail Gewebe', .09, 'stoff gewebe fabric leinen jute sack'.split(), 'Für Kleidung, Planen, Sandsäcke, Vorhänge.', 'hessian_230', stufe='2k', hoch=30, ganz=3)
detail('erde_krume', 'Detail Erde krümelig', .4, 'erde boden soil dirt krume motocross'.split(), 'Für Erde, Schlamm, Feldwege.', 'brown_mud', stufe='4k', hoch=30)

def baue_detail(id):
    d = DETAILS[id]; N = 1024; rng = zufall(id); sc, st = d['scan'], d['stufe']
    g, n, r = grau(bild(sc, 'diff', st)), bild(sc, 'nor', st) * 2 - 1, bild(sc, 'rough', st)
    if 'ganz' in d:       # regelmäßiges Gewebe: ganzer Scan-Ausschnitt mit nahtloser Bildbreite
        k = N; F = np.dstack([g, n[..., 0], n[..., 1], r]); F = np.dstack([cv2.resize(F[..., i], (N, N), interpolation=cv2.INTER_AREA) for i in range(4)]); F = np.tile(F, (3, 3, 1)); F = np.dstack([F[..., i] - cv2.GaussianBlur(F[..., i], (0, 0), d['hoch']) for i in range(4)])[N:2 * N, N:2 * N]
    else:                 # Flicken aus dem Scan mit weichen Fenstern auf einen Torus legen, Streuung bleibt erhalten
        F = np.dstack([a - cv2.GaussianBlur(a, (0, 0), d['hoch']) for a in (g, n[..., 0], n[..., 1], r)]); gut = np.ones(g.shape, 'f4')
        if d.get('masken') == 'ziegel':
            c = bild(sc, 'diff', st); c = np.dstack([unscharf(c[..., i], 6) for i in range(3)]); m = ((c[..., 0] - c[..., 2]) > .07).astype('u1'); m = cv2.erode(cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((41, 41), 'u1')), np.ones((15, 15), 'u1')); gut = m.astype('f4')
        P = d.get('fleck', 384); S = P // 2; w1 = np.sin((np.arange(P) + .5) / P * np.pi); w = np.outer(w1, w1).astype('f4'); A = np.zeros((N, N, 4), 'f4'); B = np.zeros((N, N), 'f4'); I = cv2.boxFilter(gut, -1, (P, P)); S = N // round(N / S)
        kl = (np.abs(F[..., :3]) / F[..., :3].std((0, 1))).sum(2) ** 3; ruhig = cv2.boxFilter(kl, -1, (P, P)); lim = np.percentile(ruhig[P:-P:16, P:-P:16][I[P:-P:16, P:-P:16] > .9], 25)  # auffällige Einzelstellen meiden, sie fallen beim Kacheln auf
        for y in range(0, N, S):
            for x in range(0, N, S):
                best = None
                for _ in range(400):
                    v, u = rng.integers(0, g.shape[0] - P), rng.integers(0, g.shape[1] - P); q = I[v + P // 2, u + P // 2]
                    if best is None or q > best[0]: best = (q, v, u)
                    if q > .985 and ruhig[v + P // 2, u + P // 2] < lim: break
                _, v, u = best; iy, ix = np.ix_(np.arange(y, y + P) % N, np.arange(x, x + P) % N); A[iy, ix] += F[v:v + P, u:u + P] * w[..., None]; B[iy, ix] += w * w
        F = A / np.sqrt(B)[..., None]
    F = np.clip(F / F.reshape(-1, 4).std(0), -4, 4); f, nx, ny, r = (F[..., i] for i in range(4)); z = [.085, .15, .15, .07]
    if d.get('kratzer'):
        k = np.zeros((N * 2, N * 2), 'f4')
        for _ in range(520):
            p = rng.random(2) * N * 2; w = rng.normal(.5, .5) if rng.random() < .6 else rng.random() * 3.14; l = rng.lognormal(4.6, .8); kr = rng.normal(0, .0012); pt = [p]
            for _ in range(int(l / 12) + 2): w += kr * 12; p = p + 12 * np.array([math.cos(w), math.sin(w)]); pt.append(p)
            for ox in (-2 * N, 0, 2 * N):
                for oy in (-2 * N, 0, 2 * N): cv2.polylines(k, [((np.array(pt) + [ox, oy]) * 16).astype('i4')], False, float(rng.uniform(.25, 1)), int(rng.choice([1, 2, 2, 3])), cv2.LINE_AA, 4)
        k = cv2.resize(k, (N, N), interpolation=cv2.INTER_AREA); kn = norm_aus(-np.pad(k, 4, 'wrap'), 1.)[4:-4, 4:-4]; f = f * .5 + k * 3.2; nx, ny = nx * .45 + kn[..., 0] * 6, ny * .45 + kn[..., 1] * 6; r = r * .5 + k * 3.2; f, r = f - f.mean(), r - r.mean()
    b = np.dstack([.5 + f * z[0], .5 + ny * z[2], .5 - r * z[3], .5 + nx * z[1]])
    png(EIGEN / id / f'{id}_detail.png', np.dstack([np.round(np.clip(b[..., i], 0, 1) * q) / q for i, q in enumerate((28, 42.5, 28, 42.5))]))

# ---------------------------------------------------------------- Tafel und Auswahl
def lies(p): a = cv2.imread(str(p), -1).astype('f4') / 255; return a[..., [2, 1, 0, 3]] if a.shape[2] == 4 else a[..., ::-1]
def vorschau(id, G=300):
    """Decal auf Putz oder Asphalt, einfaches Streiflicht von links oben und Himmelsspiegelung, damit Alpha, Normale und Glätte sichtbar sind."""
    d = DECALS[id]; o = EIGEN / id; c = lies(o / f'{id}_color.png'); H, W = c.shape[:2]; b, h = d['masse']; ks = d['mehr'].get('kachelt', ''); m = 1.12
    seite = max(b, h) * m; ppm = G / seite; w_, h_ = round(b * ppm), round(h * ppm); g = Scan('white_plaster_rough_01' if d['flaeche'] == 'wand' else 'clean_asphalt', G, G, seite * (1 if seite > 1 else 1), .1, .1)
    gf = ton(g.farbe, [.62, .56, .46], .9) if d['flaeche'] == 'wand' else ton(g.farbe, [.25, .245, .24], .9); gn = nstark(g.normal, .8); ro = np.full((G, G), .85, 'f4'); me = np.zeros((G, G), 'f4')
    if 'metall' in id: gf = ton(gf, [.2, .3, .36], 1) * .3 + np.array([.2, .3, .36], 'f4') * .7; gn = flach(G, G); ro[:] = .4
    if 'glas' in id: gf = np.ones_like(gf) * np.array([.11, .14, .155], 'f4'); gn = flach(G, G); ro[:] = .15
    kl = lambda a: cv2.resize(a, (w_, h_), interpolation=cv2.INTER_AREA); x0, y0 = (G - w_) // 2, (G - h_) // 2 if d['flaeche'] == 'boden' or 'x' not in ks else G - h_
    S = (slice(y0, y0 + h_), slice(x0, x0 + w_)); a = kl(c[..., 3]); vor = kl(c[..., :3] * c[..., 3:]); 
    gf[S] = gf[S] * (1 - a[..., None]) + vor
    if (o / f'{id}_normal.png').exists(): n = kl(lies(o / f'{id}_normal.png')) * 2 - 1; gn[S] = misch(gn[S], n, a)
    if (o / f'{id}_arm.png').exists(): ar = kl(lies(o / f'{id}_arm.png')); ro[S] = misch(ro[S], ar[..., 1], a); me[S] = misch(me[S], ar[..., 2], a)
    gn = gn / np.linalg.norm(gn, axis=2, keepdims=True); L = np.array([-.55, .5, .67]); L = L / np.linalg.norm(L); hv = L + [0, 0, 1]; hv = hv / np.linalg.norm(hv)
    li = np.clip(gn @ L, 0, 1); sp = np.clip(gn @ hv, 0, 1) ** (2 / np.clip(ro, .05, 1) ** 3) * (1 - ro) ** 2; j = achsen(G, G)[1]
    him = (1 - ro) ** 4 * (.5 - .3 * j + .6 * np.clip(gn[..., 1], -.5, .5)); aus = (gf ** 2.2) * (.35 + 1.15 * li)[..., None] * (1 - .5 * me)[..., None] + (sp * .5 + him * (.45 + .4 * me))[..., None] * np.array([.8, .9, 1.], 'f4')
    return np.clip(aus, 0, 1) ** (1 / 2.2)
def detailbild(id, G=300):
    a = lies(EIGEN / id / f'{id}_detail.png')[:G * 2, :G * 2]; a = cv2.resize(a, (G, G), interpolation=cv2.INTER_AREA)
    x, y = (a[..., 3] * 2 - 1) * 1.3, (a[..., 1] * 2 - 1) * 1.3; li = np.clip((-.5 * x + .5 * y + .7) / np.sqrt(1 + x * x + y * y), 0, 1); v = np.clip(a[..., 0] * 1.05 * (.3 + li), 0, 1); return np.dstack([v] * 3)

def tafel(ziel=TAFEL, ids=None, spalten=8, G=260):
    ids = ids or [i for i in [*DECALS, *DETAILS] if (EIGEN / i).exists()]; z = math.ceil(len(ids) / spalten); T = np.full((z * (G + 24), spalten * (G + 6), 3), 23, 'u1')
    for k, i in enumerate(ids):
        b = vorschau(i, G) if i in DECALS else detailbild(i, G); y, x = k // spalten * (G + 24), k % spalten * (G + 6); T[y:y + G, x:x + G] = (b * 255).astype('u1')
        cv2.putText(T, i, (x + 4, y + G + 16), cv2.FONT_HERSHEY_SIMPLEX, .46, (235, 235, 235), 1, cv2.LINE_AA)
    ziel = Path(ziel); ziel.parent.mkdir(parents=True, exist_ok=True); q = 86
    while True:
        cv2.imwrite(str(ziel), T[..., ::-1], [cv2.IMWRITE_JPEG_QUALITY, q])
        if ziel.stat().st_size < 590e3 or q < 45: break
        q -= 5

def auswahl():
    def qu(l): return [{'id': q, 'link': f'https://polyhaven.com/a/{q}', 'lizenz': 'CC0'} for q in l]
    grund = lambda i, d, art, gr: {'id': i, 'art': art, 'gruppe': gr, 'name': d['name'], 'tags': d['tags'], 'wofuer': d['wofuer'], 'quelle': 'eigen', 'quellId': i}
    ende = lambda d: {'autoren': ['Spielwerk (eigene Arbeit aus Poly-Haven-Scans)'], 'lizenz': 'CC0', 'quellen': qu(d['quellen'])}
    liste = [{**grund(i, d, 'decal', 'decals'), 'masse': d['masse'], 'flaeche': d['flaeche'], **d['mehr'], **ende(d)} for i, d in DECALS.items() if (EIGEN / i).exists()]
    liste += [{**grund(i, d, 'detail', 'detail'), 'kachelMeter': d['meter'], **ende(d)} for i, d in DETAILS.items() if (EIGEN / i).exists()]
    AUSWAHL.parent.mkdir(parents=True, exist_ok=True); AUSWAHL.write_text(json.dumps(liste, ensure_ascii=False, indent=2) + '\n')

def baue(id):
    try: (DECALS[id]['f'] if id in DECALS else baue_detail)(id); return id, sum(f.stat().st_size for f in (EIGEN / id).iterdir()) / 1e6, None
    except Exception:
        import traceback; return id, 0, traceback.format_exc()

if __name__ == '__main__':
    arg = [a for a in sys.argv[1:] if not a.startswith('--')]
    if '--tafel' not in sys.argv:
        ids = [i for i in [*DECALS, *DETAILS] if not arg or any(i.startswith(a) for a in arg)]
        from multiprocessing import Pool
        with Pool(3, maxtasksperchild=3) as p:
            for i, mb, f in p.imap_unordered(baue, ids, chunksize=1): print(f'{i:26s} {mb:5.1f} MB' if not f else f'FEHLER {i}\n{f}', flush=True)
    tafel(); auswahl()
