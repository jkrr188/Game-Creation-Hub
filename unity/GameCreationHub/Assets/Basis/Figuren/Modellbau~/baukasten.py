"""Modul: Platten, Taschen, Rohre am Körper, Texturblatt, gebackene Karten
Jedes Teil hat eine Karte (Rechteck im Blatt). mal(o) bekommt je Bildpunkt Ort, Normale und Maße in Metern und füllt
Farbe, Rauheit, Metall, Höhe und Leuchten."""
import io
import math
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from grund import HIER, vorlage

SCHRIFT = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
AILERON = str(HIER.parents[1] / 'Kampf/Anzeige/Resources/Schrift/Aileron-Heavy.ttf')
if not os.path.exists(SCHRIFT):
    SCHRIFT = AILERON


def hexf(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])


def stufe(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# ---------- Rauschen ----------
_r = np.random.default_rng(7)
_V = _r.random((32, 32, 32)).astype(np.float32)


def rausch(p, weite, oktaven=3):
    """Weiches 3D-Rauschen 0…1, weite = Größe der gröbsten Flecken in Metern; ohne Nähte, weil es am Ort hängt"""
    s, g, k = 0, 0, 1.0
    q = np.asarray(p, np.float32) / weite
    for o in range(oktaven):
        i = np.floor(q)
        f = q - i
        f = f * f * (3 - 2 * f)
        i = i.astype(np.int32) & 31
        j = (i + 1) & 31
        a = _V[i[:, 0], i[:, 1], i[:, 2]] * (1 - f[:, 0]) + _V[j[:, 0], i[:, 1], i[:, 2]] * f[:, 0]
        b = _V[i[:, 0], j[:, 1], i[:, 2]] * (1 - f[:, 0]) + _V[j[:, 0], j[:, 1], i[:, 2]] * f[:, 0]
        c = _V[i[:, 0], i[:, 1], j[:, 2]] * (1 - f[:, 0]) + _V[j[:, 0], i[:, 1], j[:, 2]] * f[:, 0]
        d = _V[i[:, 0], j[:, 1], j[:, 2]] * (1 - f[:, 0]) + _V[j[:, 0], j[:, 1], j[:, 2]] * f[:, 0]
        s = s + k * ((a * (1 - f[:, 1]) + b * f[:, 1]) * (1 - f[:, 2]) + (c * (1 - f[:, 1]) + d * f[:, 1]) * f[:, 2])
        g, k, q = g + k, k * .55, q * 2.03 + 5.7
    return s / g


def _kratzer():
    b = Image.new('L', (1024, 1024), 0)
    d = ImageDraw.Draw(b)
    r = np.random.default_rng(3)
    for _ in range(420):
        x, y, w, l = r.random() * 1024, r.random() * 1024, r.normal(.6, .7), 6 + r.random() ** 3 * 130
        d.line([x, y, x + math.cos(w) * l, y + math.sin(w) * l], fill=int(60 + r.random() * 195), width=1 if r.random() < .85 else 2)
    return np.asarray(b.filter(ImageFilter.GaussianBlur(.6)), np.float32) / 255


KRATZER = _kratzer()


def kratzer(x, y, meter=.45):
    return KRATZER[(np.asarray(y / meter * 1024).astype(int)) & 1023, (np.asarray(x / meter * 1024).astype(int)) & 1023]


def schrift(text, w=512, h=128, rand=10):
    b = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(b)
    g = 8
    while True:
        f = ImageFont.truetype(SCHRIFT, g + 2)
        k = d.textbbox((0, 0), text, font=f)
        if k[2] - k[0] > w - 2 * rand or k[3] - k[1] > h - 2 * rand:
            break
        g += 2
    f = ImageFont.truetype(SCHRIFT, g)
    k = d.textbbox((0, 0), text, font=f)
    d.text(((w - k[2] - k[0]) / 2, (h - k[3] - k[1]) / 2), text, fill=255, font=f)
    return np.asarray(b, np.float32) / 255


def stempel(bild, x, y, mitte, groesse):
    """Bild (0…1) an den Punkten x, y; Mitte und Größe in Metern, außerhalb −1"""
    h, w = bild.shape
    u, v = (x - mitte[0]) / groesse[0] + .5, .5 - (y - mitte[1]) / groesse[1]
    drin = (u > 0) & (u < 1) & (v > 0) & (v < 1)
    i, j = np.clip((v * h).astype(int), 0, h - 1), np.clip((u * w).astype(int), 0, w - 1)
    return np.where(drin, bild[i, j], -1)


class Bild:
    """Quelltextur mit weichem Ablesen (u, v wie in OBJ: v = 0 unten)"""
    lager = {}

    def __new__(cls, name):
        if name not in cls.lager:
            o = object.__new__(cls)
            o.a = np.asarray(Image.open(io.BytesIO(vorlage(f'textures/{os.path.splitext(name)[0]}.webp'))).convert('RGB'), np.float32) / 255
            cls.lager[name] = o
        return cls.lager[name]

    def hol(self, u, v):
        h, w, _ = self.a.shape
        x, y = np.clip(u * w - .5, 0, w - 1.001), np.clip((1 - v) * h - .5, 0, h - 1.001)
        i, j = y.astype(int), x.astype(int)
        fx, fy = (x - j)[:, None], (y - i)[:, None]
        a = self.a
        return (a[i, j] * (1 - fx) + a[i, j + 1] * fx) * (1 - fy) + (a[i + 1, j] * (1 - fx) + a[i + 1, j + 1] * fx) * fy


# ---------- Hülle um ein Körperteil ----------
class Mantel:
    """Abstand der Oberfläche von einer Achse, je Winkel und Höhe. Winkel 0 = vorn, + = links der Figur"""
    def __init__(self, punkte, a, b, vorn=(0, 0, 1), na=96, nt=64, rand=.0, glatt=2):
        self.a, self.L = np.asarray(a, float), float(np.linalg.norm(np.subtract(b, a)))
        self.y = np.subtract(b, a) / self.L
        z = np.asarray(vorn, float)
        self.z = z - self.y * (z @ self.y)
        self.z /= np.linalg.norm(self.z)
        self.x = np.cross(self.y, self.z)
        self.na, self.nt, self.rand = na, nt, rand
        q = punkte - self.a
        t, u, v = q @ self.y, q @ self.x, q @ self.z
        ok = (t > -rand) & (t < self.L + rand)
        t, u, v = t[ok], u[ok], v[ok]
        r, w = np.hypot(u, v), np.arctan2(u, v)
        i = ((w / (2 * np.pi) + .5) * na).astype(int) % na
        j = np.clip(((t + rand) / (self.L + 2 * rand) * nt).astype(int), 0, nt - 1)
        R = np.zeros((nt, na))
        np.maximum.at(R, (j, i), r)
        for _ in range(60):
            leer = R <= 0
            if not leer.any():
                break
            n = np.stack([np.roll(R, 1, 1), np.roll(R, -1, 1), np.vstack([R[:1], R[:-1]]), np.vstack([R[1:], R[-1:]])])
            m = (n > 0).sum(0)
            R = np.where(leer & (m > 0), n.sum(0) / np.maximum(m, 1), R)
        R = np.maximum.reduce([R, np.roll(R, 1, 1), np.roll(R, -1, 1), np.vstack([R[1:], R[-1:]]), np.vstack([R[:1], R[:-1]])])
        for _ in range(glatt):
            R = (np.roll(R, 1, 1) + 2 * R + np.roll(R, -1, 1)) / 4
            R = (np.vstack([R[:1], R[:-1]]) + 2 * R + np.vstack([R[1:], R[-1:]])) / 4
        self.R = R

    def r(self, w, t):
        x = ((np.asarray(w, float) / (2 * np.pi) + .5) * self.na - .5)
        y = np.clip((np.asarray(t, float) + self.rand) / (self.L + 2 * self.rand) * self.nt - .5, 0, self.nt - 1.001)
        i, j = np.floor(x).astype(int), y.astype(int)
        fx, fy = x - i, y - j
        i0, i1 = i % self.na, (i + 1) % self.na
        R = self.R
        return (R[j, i0] * (1 - fx) + R[j, i1] * fx) * (1 - fy) + (R[j + 1, i0] * (1 - fx) + R[j + 1, i1] * fx) * fy

    def ort(self, w, t, ab=0):
        r = self.r(w, t) + ab
        w, t = np.asarray(w, float), np.asarray(t, float)
        return self.a + t[..., None] * self.y + (r * np.sin(w))[..., None] * self.x + (r * np.cos(w))[..., None] * self.z


# ---------- Teile ----------
class Teil:
    def __init__(self, name, v, f, uv, fuv, w, mal, dichte=1.0, karte=None, stoff='koerper', innen=False, um=None):
        """uv in Metern (eigene Karten) oder Quell-UV mit quelle=True über Karte.quelle; f, fuv = Dreiecke"""
        self.name, self.v, self.f, self.uv, self.fuv, self.w, self.mal = name, v, f, uv, fuv, w, mal
        self.dichte, self.karte, self.stoff, self.innen, self.um = dichte, karte or name, stoff, innen, um

    def spiegel(self, tausch):
        """Rechte Seite aus der linken: gleiche Karte"""
        v = self.v * [-1, 1, 1]
        return Teil(self.name + '_r', v, self.f[:, ::-1], self.uv, self.fuv[:, ::-1], self.w[:, tausch], self.mal, self.dichte, self.karte, self.stoff)


def gitter(n, m, rund=False):
    """Dreiecke eines Gitters aus m Reihen zu n Punkten, Vorderseite nach außen bei x nach rechts, y nach oben"""
    f = []
    for j in range(m - 1):
        for i in range(n - 1 + (1 if rund else 0)):
            a, b, c, d = j * n + i, j * n + (i + 1) % n, (j + 1) * n + i, (j + 1) * n + (i + 1) % n
            f += [(a, b, d), (a, d, c)]
    return np.array(f)


def bogenlaenge(P, achse):
    d = np.linalg.norm(np.diff(P, axis=achse), axis=-1)
    z = np.zeros_like(np.take(P[..., 0], [0], axis=achse))
    return np.concatenate([z, np.cumsum(d, axis=achse)], axis=achse)


def schale(P, dicke, kante=.004):
    """Aus einem Punktgitter (Reihen von unten nach oben, Spalten in +X der Karte) wird eine Platte mit gerundetem Rand.
    Gibt Ecken, Dreiecke und Karten-Orte in Metern zurück; nach innen bleibt sie offen (dort liegt der Körper)"""
    m, n, _ = P.shape
    du = np.gradient(P, axis=1)
    dv = np.gradient(P, axis=0)
    N = np.cross(du, dv)
    N /= np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-9)
    # zwei Randringe: der äußere sinkt um die Dicke, der innere rundet die Kante
    u = np.concatenate([[0, 0], np.arange(n), [n - 1, n - 1]]).astype(int)
    r = np.concatenate([[0, 0], np.arange(m), [m - 1, m - 1]]).astype(int)
    Q = P[r][:, u].copy()
    M = N[r][:, u]
    X, Y = bogenlaenge(P, 1), bogenlaenge(P, 0)
    X = X + (X[:, -1:].max() - X[:, -1:]) / 2
    x, y = X[r][:, u].copy(), Y[r][:, u].copy()
    tx = du / np.maximum(np.linalg.norm(du, axis=-1, keepdims=True), 1e-9)
    ty = dv / np.maximum(np.linalg.norm(dv, axis=-1, keepdims=True), 1e-9)
    tx, ty = tx[r][:, u], ty[r][:, u]
    a = np.zeros(Q.shape[:2])
    tief = np.zeros(Q.shape[:2])
    ii, jj = np.meshgrid(np.arange(len(u)), np.arange(len(r)))
    ring = np.minimum(np.minimum(ii, len(u) - 1 - ii), np.minimum(jj, len(r) - 1 - jj))
    tief[ring == 0] = dicke
    tief[ring == 1] = kante * .35
    raus = np.where(ring == 0, kante, np.where(ring == 1, kante * .75, 0))
    sx = np.where(ii <= 1, -1, np.where(ii >= len(u) - 2, 1, 0))
    sy = np.where(jj <= 1, -1, np.where(jj >= len(r) - 2, 1, 0))
    # Karte wächst um Kante und Seitenfläche, damit nichts verzerrt
    wx = np.where(ii == 0, -1, np.where(ii == len(u) - 1, 1, 0)) * (dicke + kante) + np.where(ii == 1, -1, np.where(ii == len(u) - 2, 1, 0)) * kante
    wy = np.where(jj == 0, -1, np.where(jj == len(r) - 1, 1, 0)) * (dicke + kante) + np.where(jj == 1, -1, np.where(jj == len(r) - 2, 1, 0)) * kante
    Q = Q + tx * (sx * raus)[..., None] + ty * (sy * raus)[..., None] - M * tief[..., None]
    uv = np.stack([x + wx, y + wy], -1)
    del a
    return Q.reshape(-1, 3), gitter(len(u), len(r)), uv.reshape(-1, 2)


def kissen(rahmen, w, h, d, kante=.01, nx=4, ny=4, biege=None):
    """Tasche oder Kasten auf einer Fläche: rahmen = (Ort, rechts, hoch, raus); biege(x, y) = Zusatztiefe nach innen"""
    o, rx, ry, rz = [np.asarray(q, float) for q in rahmen]
    xs = np.linspace(-w / 2 + kante, w / 2 - kante, nx)
    ys = np.linspace(-h / 2 + kante, h / 2 - kante, ny)
    X, Y = np.meshgrid(xs, ys)
    Z = np.full_like(X, d)
    if biege is not None:
        Z = Z - biege(X, Y)
    P = o + X[..., None] * rx + Y[..., None] * ry + Z[..., None] * rz
    return schale(P, d, kante)


def quader(m, g, dreh=None, fase=.003, dazu=0):
    """Gefaster Kasten: sechs Seiten als eigene Felder in einer Karte. Gibt v, f, uv, fuv; uv trägt die Lage auf der Seite"""
    h = np.asarray(g, float) / 2
    k = min(fase, h.min() * .8)
    V, F, U, FU = [], [], [], []
    ox = 0.0
    R = np.eye(3) if dreh is None else dreh
    for a in range(3):
        for s in (-1, 1):
            b, c = (a + 1) % 3, (a + 2) % 3
            if s < 0:
                b, c = c, b
            hb, hc = h[b], h[c]
            xs, ys = [-hb, -hb + k, hb - k, hb], [-hc, -hc + k, hc - k, hc]
            o = len(V)
            for j, y in enumerate(ys):
                for i, x in enumerate(xs):
                    p = np.zeros(3)
                    p[b], p[c] = x, y
                    rand = (i in (0, 3)) + (j in (0, 3))
                    p[a] = s * (h[a] - (k * .5 if rand == 1 else k * .667 if rand == 2 else 0))
                    if rand == 1:
                        if i in (0, 3):
                            p[b] = np.sign(x) * (hb - k * .5)
                        else:
                            p[c] = np.sign(y) * (hc - k * .5)
                    if rand == 2:
                        p[b], p[c] = np.sign(x) * (hb - k * .667 / 2), np.sign(y) * (hc - k * .667 / 2)
                    V.append(p)
                    U.append((ox + x + hb, y + hc))
            g4 = gitter(4, 4) + o
            F.append(g4)
            FU.append(g4)
            ox += 2 * hb + .004 + dazu
    V = np.array(V) @ R.T + np.asarray(m, float)
    return V, np.concatenate(F), np.array(U), np.concatenate(FU)


def rohr(a, b, r0, r1=None, seg=12, kappen=True, stationen=None):
    """Rohr mit gebrochenen Enden; stationen = Liste (Anteil, Halbmesser) für gestufte Rohre"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    r1 = r0 if r1 is None else r1
    d = b - a
    L = np.linalg.norm(d)
    d /= L
    s = np.cross(d, [1, 0, 0] if abs(d[1]) > .9 else [0, 1, 0])
    s /= np.linalg.norm(s)
    t = np.cross(d, s)
    st = stationen or [(0, r0), (1, r1)]
    k = min(.0015 / L, .1)
    ringe = [(st[0][0], .0005)] * bool(kappen) + [(st[0][0], st[0][1] * .82)] * bool(kappen)
    for i, (q, r) in enumerate(st):
        ringe.append((q + (k if i == 0 and kappen else 0) - (k if i == len(st) - 1 and kappen else 0), r))
    if kappen:
        ringe += [(st[-1][0], st[-1][1] * .82), (st[-1][0], .0005)]
    V, U, y = [], [], 0
    letzter = None
    rm = max(r for _, r in ringe)
    for q, r in ringe:
        if letzter:
            y += math.hypot((q - letzter[0]) * L, r - letzter[1])
        letzter = (q, r)
        for i in range(seg + 1):
            w = i * 2 * math.pi / seg
            V.append(a + d * q * L + (s * math.cos(w) + t * math.sin(w)) * r)
            U.append((i / seg * 2 * math.pi * rm, y))
    f = gitter(seg + 1, len(ringe))
    return np.array(V), f, np.array(U), f


# ---------- Texturblatt ----------
def packe(karten, groesse, dichte, rand=5):
    """karten: name → (Breite, Höhe) in Metern × Dichtefaktor. Regalpacker; gibt name → (x, y) in Bildpunkten"""
    folge = sorted(karten, key=lambda k: -karten[k][1])
    x = y = zeile = 0
    lage = {}
    for k in folge:
        w, h = (int(math.ceil(q * dichte)) + 2 * rand for q in karten[k])
        if x + w > groesse[0]:
            x, y, zeile = 0, y + zeile, 0
        if y + h > groesse[1] or w > groesse[0]:
            return None
        lage[k] = (x + rand, y + rand)
        x, zeile = x + w, max(zeile, h)
    return lage


class Punkte:
    pass


class Blatt:
    """Ein Texturblatt mit allen Karten einer Figur oder der Waffen"""
    def __init__(self, teile, groesse=2048, fest=None, rest=None, dichte_max=900):
        """fest: Karte → (x, y, Breite, Höhe, u0, v0, u1, v1) für Teile mit Quelltextur; rest = freies Rechteck(e) für alle anderen"""
        self.g, self.teile = groesse, teile
        fest = fest or {}
        masse, ecke = {}, {}
        for t in teile:
            if t.stoff != 'koerper' or t.karte in fest or t.karte in masse:
                continue
            lo, hi = t.uv.min(0), t.uv.max(0)
            masse[t.karte], ecke[t.karte] = (hi - lo) * t.dichte, lo
        gebiete = rest or [(0, 0, groesse, groesse)]
        d = dichte_max
        while True:
            lage, offen = {}, dict(masse)
            for gx, gy, gw, gh in gebiete:
                # möglichst viel in dieses Gebiet
                namen = sorted(offen, key=lambda k: -offen[k][1])
                drin = {}
                for k in namen:
                    probe = dict(drin)
                    probe[k] = offen[k]
                    if packe(probe, (gw, gh), d):
                        drin = probe
                l = packe(drin, (gw, gh), d) if drin else {}
                for k, (x, y) in l.items():
                    lage[k] = (gx + x, gy + y)
                    del offen[k]
            if not offen:
                break
            d *= .94
        self.dichte = d
        for t in teile:
            if t.stoff != 'koerper':
                t.blatt = np.zeros((len(t.uv), 2))
                continue
            if t.karte in fest:
                x, y, w, h, u0, v0, u1, v1 = fest[t.karte]
                t.blatt = np.stack([x + (t.uv[:, 0] - u0) / (u1 - u0) * w, y + (v1 - t.uv[:, 1]) / (v1 - v0) * h], 1)
                t.fest = True
            else:
                x, y = lage[t.karte]
                s = d * t.dichte
                h = masse[t.karte][1] * d
                q = (t.uv - ecke[t.karte]) * s
                t.blatt = np.stack([x + q[:, 0], y + h - q[:, 1]], 1)
                t.fest = False

    def raster(self):
        g = self.g
        wer = np.full((g, g), -1, np.int32)
        bary = np.zeros((g, g, 2), np.float32)
        self.dreieck = []
        nr = 0
        gemacht = set()
        ort, nrm, uvm, teilnr, fmasse = [], [], [], [], []
        for ti, t in enumerate(self.teile):
            if t.stoff != 'koerper' or (t.karte in gemacht):
                continue
            gemacht.add(t.karte)
            A = t.blatt[t.fuv]
            n = t.n[t.f]
            ort.append(t.v[t.f]), nrm.append(n), uvm.append(t.uv[t.fuv]), teilnr.append(np.full(len(t.f), ti))
            for k in range(len(A)):
                (x0, y0), (x1, y1), (x2, y2) = A[k]
                D = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
                if abs(D) < 1e-6:
                    nr += 1
                    continue
                xa, xb = int(max(0, min(x0, x1, x2) - 1)), int(min(g - 1, max(x0, x1, x2) + 1))
                ya, yb = int(max(0, min(y0, y1, y2) - 1)), int(min(g - 1, max(y0, y1, y2) + 1))
                X, Y = np.meshgrid(np.arange(xa, xb + 1) + .5, np.arange(ya, yb + 1) + .5)
                b1 = ((X - x0) * (y2 - y0) - (x2 - x0) * (Y - y0)) / D
                b2 = ((x1 - x0) * (Y - y0) - (X - x0) * (y1 - y0)) / D
                e = .7 / math.sqrt(abs(D)) + 1e-4
                ok = (b1 >= -e) & (b2 >= -e) & (b1 + b2 <= 1 + e)
                fein = (b1 >= 0) & (b2 >= 0) & (b1 + b2 <= 1)
                teil = wer[ya:yb + 1, xa:xb + 1]
                setz = ok & ((teil < 0) | fein)
                teil[setz] = nr
                bb = bary[ya:yb + 1, xa:xb + 1]
                bb[setz] = np.stack([b1, b2], -1)[setz]
                nr += 1
        ort, nrm, uvm, teilnr = (np.concatenate(q) for q in (ort, nrm, uvm, teilnr))
        o = Punkte()
        o.y, o.x = np.nonzero(wer >= 0)
        i = wer[o.y, o.x]
        b = np.clip(bary[o.y, o.x], 0, 1)
        b0 = np.clip(1 - b.sum(1), 0, 1)
        B = np.stack([b0, b[:, 0], b[:, 1]], 1)
        B /= B.sum(1, keepdims=True)
        o.p = (ort[i] * B[..., None]).sum(1)
        n = (nrm[i] * B[..., None]).sum(1)
        o.n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        o.uv = (uvm[i] * B[..., None]).sum(1)
        o.teil = teilnr[i]
        self.o, self.wer = o, wer
        return o

    def male(self):
        o = self.o
        k = len(o.x)
        self.farbe, self.rau, self.met = np.ones((k, 3)) * .5, np.ones(k) * .8, np.zeros(k)
        self.hoehe, self.leucht, self.nq, self.skala = np.zeros(k), np.zeros(k), np.zeros((k, 2)), np.ones(k) * self.dichte
        for ti, t in enumerate(self.teile):
            s = o.teil == ti
            if not s.any():
                continue
            q = Punkte()
            q.p, q.n, q.u, q.v = o.p[s], o.n[s], o.uv[s, 0], o.uv[s, 1]
            q.x, q.y = q.u, q.v
            m = len(q.u)
            q.farbe, q.rau, q.met, q.hoehe, q.leucht, q.nq = np.ones((m, 3)) * .5, np.ones(m) * .8, np.zeros(m), np.zeros(m), np.zeros(m), np.zeros((m, 2))
            q.lo, q.hi = t.uv.min(0), t.uv.max(0)
            q.ao = self.ao[s]
            t.mal(q)
            self.farbe[s], self.rau[s], self.met[s], self.hoehe[s], self.leucht[s], self.nq[s] = q.farbe, q.rau, q.met, q.hoehe, q.leucht, q.nq
            self.skala[s] = self.dichte * t.dichte if not t.fest else 700

    def verdecke(self, extra=None, richtungen=72, zelle=.006, vorsprung=.012):
        """Schatten in Ritzen: Punkte in viele Richtungen auf ein Tiefenbild werfen; sichtbar ist, was vorn liegt"""
        o = self.o
        P = o.p if extra is None else np.concatenate([o.p, extra])
        ao, g = np.zeros(len(o.p)), np.zeros(len(o.p))
        gold = math.pi * (3 - math.sqrt(5))
        for i in range(richtungen):
            y = 1 - (i + .5) * 1.75 / richtungen
            r = math.sqrt(max(0, 1 - y * y))
            d = np.array([math.cos(gold * i) * r, y, math.sin(gold * i) * r])
            s = np.cross(d, [0, 1, 0] if abs(d[1]) < .9 else [1, 0, 0])
            s /= np.linalg.norm(s)
            t = np.cross(d, s)
            a, b, z = P @ s, P @ t, P @ d
            ia, ib = ((a - a.min()) / zelle).astype(int), ((b - b.min()) / zelle).astype(int)
            w = ib.max() + 1
            key = ia * w + ib
            tief = np.full(key.max() + 1, -1e9)
            np.maximum.at(tief, key, z)
            m = len(o.p)
            cosw = np.maximum(0, o.n @ d)
            frei = z[:m] > tief[key[:m]] - vorsprung - zelle * 1.2 * np.sqrt(1 - np.minimum(cosw, 1) ** 2) / np.maximum(cosw, .2)
            ao += cosw * frei
            g += cosw
        self.ao = ao / np.maximum(g, 1e-6)
        # Körnigkeit wegbügeln
        b = self.flaeche(self.ao)
        self.ao = weich(b, self.wer >= 0, 2)[o.y, o.x]
        return self.ao

    def flaeche(self, w):
        a = np.zeros((self.g, self.g) + w.shape[1:], np.float32)
        a[self.o.y, self.o.x] = w
        return a

    def karten(self, pfad, name, ao_farbe=.45):
        """Farbe, Normale, ORM (R Schatten, G Rauheit, B Metall wie glTF) und Leuchten schreiben"""
        voll = self.wer >= 0
        H = fuelle(self.flaeche(self.hoehe * self.skala), voll, 3)
        gx = (np.roll(H, -1, 1) - np.roll(H, 1, 1)) / 2
        gy = (np.roll(H, -1, 0) - np.roll(H, 1, 0)) / 2
        N = np.stack([-gx, gy], -1) + self.flaeche(self.nq)
        N = np.concatenate([N, np.ones((self.g, self.g, 1), np.float32)], -1)
        N[~voll] = [0, 0, 1]
        N /= np.linalg.norm(N, axis=-1, keepdims=True)
        ao = self.ao
        f = self.farbe * (1 - ao_farbe * (1 - np.clip(ao * 1.1, 0, 1)))[:, None]
        F = fuelle(self.flaeche(np.clip(f, 0, 1)), voll, 8, rest=True)
        O = fuelle(self.flaeche(np.stack([np.clip(ao * 1.05, 0, 1), np.clip(self.rau, .05, 1), np.clip(self.met, 0, 1)], 1)), voll, 8, rest=True)
        N = fuelle(N, voll, 8)

        def weg(a, n, q):
            Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(f'{pfad}/{name}_{n}.jpg', quality=q, subsampling=0 if n == 'normal' else 2)
        weg(F, 'farbe', 90)
        weg(N * .5 + .5, 'normal', 90)
        weg(O, 'orm', 88)
        if self.leucht.max() > 0:
            L = fuelle(self.flaeche(self.farbe * self.leucht[:, None]), voll, 4)
            Image.fromarray((np.clip(L, 0, 1) * 255).astype(np.uint8)).resize((512, 512), Image.BOX).save(f'{pfad}/{name}_leucht.jpg', quality=88)


def fuelle(a, voll, n, rest=False):
    """Ränder der Karten nach außen verlängern, sonst laufen dunkle Säume in die kleinen Mipmaps"""
    a, voll = a.copy(), voll.copy()
    mittel = a[voll].mean(0)
    for _ in range(n):
        s, k = np.zeros_like(a), np.zeros(voll.shape, np.float32)
        for d, ax in ((1, 0), (-1, 0), (1, 1), (-1, 1)):
            r = np.roll(voll, d, ax)
            s += np.roll(a, d, ax) * (r[..., None] if a.ndim == 3 else r)
            k += r
        neu = ~voll & (k > 0)
        a[neu] = s[neu] / (k[neu][:, None] if a.ndim == 3 else k[neu])
        voll |= neu
    if rest:
        a[~voll] = mittel
    return a


def weich(a, voll, n):
    v = voll.astype(np.float32)
    a = a * v
    for _ in range(n):
        for ax in (0, 1):
            s = np.roll(a, 1, ax) + 2 * a + np.roll(a, -1, ax)
            k = np.roll(v, 1, ax) + 2 * v + np.roll(v, -1, ax)
            a = np.where(voll, s / np.maximum(k, 1), 0)
    return a
