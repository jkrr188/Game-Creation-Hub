#!/usr/bin/env python3
"""Baut das Rallye-Auto „Vuk 17“: Assets/Spiele/rallye/Modelle/rallyeauto.glb.
Karosserie aus dem CC0-Kleinwagen von Nozich (haeuserkampf/CC0/autos/kleinwagen_a.glb): ohne Marken, verbreitert, mit
Backen, Flügel, Hutze, Lampenträger. Cockpit, Käfig, Räder und Fahrer sind eigene Formen.
Aufruf: python3 unity/werkzeuge/rallye/rallye-auto.py  (numpy, trimesh, shapely, mapbox_earcut)"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
from formen import Netz, V, dreh, einheit, glb_lesen, glb_schreiben, lage  # noqa: E402

SPIELE = Path(__file__).resolve().parents[2] / 'GameCreationHub/Assets/Spiele'
S, BREIT, HOCH = 1.06, 1.1236, 0.035
ACHSE, SPUR, RADIUS = 1.283, 0.835, 0.325  # wie Laufzeit/Wagen.cs
LENKRAD, NEIG = V(0.35, 0.945, 0.29), 20
AUGE = V(0.35, 1.18, -0.25)


# ---------- Karosserie ----------
def backen(P):
    """Verbreitert die Karosserie um die Räder (Gruppe-B-Backen) und zieht die Schweller etwas aus"""
    P = P.copy()
    x, y, z = P.T
    aussen = np.clip((np.abs(x) - 0.60) / 0.16, 0, 1)
    dazu = np.zeros(len(P))
    for rad, weit in ((ACHSE, 0.070), (-ACHSE, 0.086)):
        r = np.hypot(z - rad, (y - 0.36) * np.where(y > 0.36, 1.0, 0.75))
        w = np.clip((0.66 - r) / 0.17, 0, 1)
        w = w * w * (3 - 2 * w)
        # oben läuft die Backe unter der Gürtellinie aus
        w *= np.clip((0.93 - y) / 0.12, 0, 1)
        dazu = np.maximum(dazu, weit * w)
    schwelle = np.clip((0.44 - y) / 0.10, 0, 1) * 0.03 * (np.abs(z) < ACHSE)
    P[:, 0] += np.sign(x) * aussen * np.maximum(dazu, schwelle)
    return P


def biege(P, N):
    Q, e = backen(P), 1e-4
    J = np.stack([(backen(P + np.eye(3)[k] * e) - Q) / e for k in range(3)], 2)
    M = np.einsum('nij,nj->ni', np.linalg.inv(J).transpose(0, 2, 1), N)
    return Q, M / (np.linalg.norm(M, axis=1, keepdims=True) + 1e-12)


def feiner(P, N, I, weit):
    """Teilt lange Dreiecke, damit die Backen rund werden; Kanten werden auf beiden Seiten gleich geteilt"""
    for _ in range(6):
        E = np.stack([np.linalg.norm(P[I[:, k]] - P[I[:, (k + 1) % 3]], axis=1) for k in range(3)], 1)
        k, lang = E.argmax(1), E.max(1)
        nah = np.minimum(abs(P[I][:, :, 2].mean(1) - ACHSE), abs(P[I][:, :, 2].mean(1) + ACHSE)) < 0.9
        t = (lang > weit) & nah & (abs(P[I][:, :, 0].mean(1)) > 0.62) & (P[I][:, :, 1].mean(1) < 1.0)
        if not t.any():
            break
        r = np.arange(len(I))[t]
        a, b, c = I[r, k[t]], I[r, (k[t] + 1) % 3], I[r, (k[t] + 2) % 3]
        n = len(P)
        P = np.vstack([P, (P[a] + P[b]) / 2])
        m = N[a] + N[b]
        N = np.vstack([N, m / (np.linalg.norm(m, axis=1, keepdims=True) + 1e-12)])
        m = n + np.arange(len(r))
        I = np.vstack([I[~t], np.c_[a, m, c], np.c_[m, b, c]])
    return P, N, I


def lack_uv(P, N, I):
    """Bogen der Lackierung (siehe rallye-lack.py): links, rechts, oben, vorn, hinten je ein Feld"""
    f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
    f /= np.linalg.norm(f, axis=1, keepdims=True) + 1e-12
    a = np.abs(f) * [1.0, 1.15, 1.0]
    feld = np.where(a[:, 1] >= a.max(1), 2, np.where(a[:, 0] >= a[:, 2], np.where(f[:, 0] > 0, 0, 1), np.where(f[:, 2] > 0, 3, 4)))
    p, n = P[I].reshape(-1, 3), N[I].reshape(-1, 3)
    feld = np.repeat(feld, 3)
    x, y, z = p.T
    u, v = np.zeros(len(p)), np.zeros(len(p))
    for k, (pu, pv) in enumerate([(2.05 - z, y), (2.05 + z, y), (2.05 - z, 0.95 + x), (0.95 + x, y), (0.95 - x, y)]):
        m = feld == k
        x0, y0, s = LACK[k][:3]
        u[m], v[m] = x0 + pu[m] * s, (y0 + pv[m] * s if k == 2 else y0 + (LACK[k][3] - pv[m]) * s)
    return p, n, np.c_[u, 1 - v], np.arange(len(p)).reshape(-1, 3)


# Feld: Ecke links oben und Maßstab im Bild (Anteil je Meter), höchster Punkt in Metern
LACK = [(0.01, 0.0, 480 / 2048, 1.55), (0.01, 672 / 2048, 480 / 2048, 1.55), (0.0, 1346 / 2048, 340 / 2048, 0),
        (1410 / 2048, 1346 / 2048, 325 / 2048, 1.21), (1410 / 2048, 1698 / 2048, 325 / 2048, 1.21)]


def karosserie():
    k, scheiben, glas = Netz('karosse'), Netz('scheiben'), Netz('frontschmutz')
    innen = Netz('innenblech')
    weg = ('Badge', 'Letter', 'Plate', 'Seat', 'Dash', 'Interior', 'Carpet', 'Headliner', 'Steel', 'Wheel', 'Tire', 'Stripe', 'Knob')
    raus = {'Object_212', 'Object_210', 'Object_152', 'Object_164', 'Object_162'} | {f'Object_{n}' for n in range(166, 181, 2)}
    for name, mat, P, N, I in glb_lesen(SPIELE / 'haeuserkampf/CC0/autos/kleinwagen_a.glb'):
        if mat.startswith(weg) or name in raus or (mat == 'Bumper_Chrome' and name != 'Object_442'):
            continue
        if mat == 'Mirror_Glass' and P[:, 1].min() > 1:
            continue
        P = np.c_[P[:, 2] * BREIT, P[:, 1] * S + HOCH, -P[:, 0] * S]
        N = np.c_[N[:, 2], N[:, 1], -N[:, 0]]
        neu = {'Paint': 'lack', 'Auto_G': 'glas', 'Headlamp': 'streuglas', 'Reflector': 'chrom', 'Bulb': 'birne', 'Amber': 'blinker',
               'Taillamp': 'ruecklicht', 'Mirror': 'spiegel'}
        m = next((w for q, w in neu.items() if mat.startswith(q)), 'kunststoff')
        if name in ('Object_146', 'Object_314'):
            m = 'lack'  # Stoßfänger in Wagenfarbe
        P, N, I = feiner(P, N, I, 0.065) if m in ('lack', 'kunststoff') else (P, N, I)
        P, N = biege(P, N)
        if m == 'glas':
            mitte = P[I].mean(1)
            richtung = np.abs(einheit_n(P, I))
            vorn = (mitte[:, 2] > 0.27) & (richtung[:, 2] > 0.3) & (richtung[:, 1] > 0.4) & (np.abs(P[I][:, :, 0]).max(1) < 0.73)  # Kanten der Seitenscheiben sind steil
            for t, ziel in ((vorn, 'frontscheibe'), (~vorn, 'glas')):
                p, n, i = nur(P, N, I[t])
                u = np.c_[(p[:, 0] + 0.76) / 1.52, (p[:, 1] - 0.95) / 0.48]
                scheiben.tri(ziel, p, i, n, u)
                if ziel == 'frontscheibe':
                    q = p + n * 0.003
                    a = n[i].mean(1)[:, 2] > 0
                    glas.tri('scheibenschmutz', q, np.vstack([i[a], i[a][:, ::-1]]), n, u)
            continue
        if m == 'lack':
            drin = zeigt_nach_innen(P, I)
            p, n, i = nur(P, N, I[drin])
            if len(i):
                innen.tri('innenblech', p, i, n)
            p, n, u, i = lack_uv(P, N, I[~drin])
            k.tri('lack', p, i, n, u)
            continue
        k.tri(m, P, I, N)
    anbau(k)
    return [k, scheiben, glas, innen]


def zeigt_nach_innen(P, I):
    """Die Karosserie hat Außen- und Innenblech in einem Teil: Dreiecke, die zur Mitte der Kabine schauen, sind innen"""
    c = P[I].mean(1)
    mitte = np.c_[np.zeros(len(c)), np.full(len(c), 0.80), np.clip(c[:, 2], -1.2, 0.2)]
    return (np.einsum('ij,ij->i', einheit_n(P, I), c - mitte) < 0) & (c[:, 2] < 0.95) & (c[:, 2] > -1.95) & (c[:, 1] > 0.45)


def einheit_n(P, I):
    f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
    return f / (np.linalg.norm(f, axis=1, keepdims=True) + 1e-12)


def nur(P, N, I):
    g, neu = np.unique(I, return_inverse=True)
    return P[g], N[g], neu.reshape(-1, 3)


def kurz(P, N, U, I):
    g, neu = np.unique(I, return_inverse=True)
    return P[g], neu.reshape(-1, 3), N[g], None if U is None else U[g]


def anbau(k):

    # Heckflügel: Profil mit Endplatten und zwei Stützen, sitzt an der Dachkante
    f = Netz('x')
    prof = [(-1.98, 1.575), (-1.93, 1.592), (-1.80, 1.588), (-1.68, 1.560), (-1.66, 1.545), (-1.68, 1.538), (-1.80, 1.552), (-1.93, 1.565)]
    f.profil('lack', prof, -0.70, 0.70, 0.004)
    f.profil('lack', [(-2.02, 1.625), (-1.985, 1.64), (-1.90, 1.63), (-1.90, 1.622), (-1.985, 1.628)], -0.70, 0.70, 0.002)
    for s in (-1, 1):
        f.profil('lack', [(-2.04, 1.43), (-2.05, 1.66), (-1.92, 1.67), (-1.62, 1.57), (-1.62, 1.50), (-1.80, 1.44)], s * 0.70 - 0.008, s * 0.70 + 0.008, 0.003)
        k.profil('carbon', [(-1.86, 1.558), (-1.72, 1.555), (-1.44, 1.36), (-1.62, 1.30)], s * 0.40 - 0.009, s * 0.40 + 0.009, 0.003)
    lackteil(k, f)
    # Dachhutze, Luftauslässe in der Haube, Haubenhalter
    f = Netz('x')
    f.profil('lack', [(-0.42, 1.462), (-0.10, 1.535), (0.10, 1.548), (0.13, 1.54), (0.13, 1.44), (-0.42, 1.44)], -0.20, 0.20, 0.02)
    lackteil(k, f)
    k.kasten('schwarz', (0, 1.505, 0.128), (0.33, 0.05, 0.02), 0.008)
    for s in (-1, 1):
        for j in range(5):
            k.kasten('schwarz', (s * 0.33, 0.962 - j * 0.0095, 1.18 + j * 0.055), (0.27, 0.010, 0.038), 0.004, dreh(-6))
        k.drehteil('alu', [(-0.01, 0.0), (-0.01, 0.02), (0.006, 0.02), (0.008, 0.0)], (s * 0.50, 0.835, 1.77), (0, 1, 0.18), 16)
        # Spritzschutz
        for z in (ACHSE - 0.42, -ACHSE - 0.42):
            k.kasten('lappen', (s * 0.83, 0.27, z), (0.25, 0.30, 0.012), 0.004, dreh(6))
        # Abschlepphaken, Schwellerleiste
        k.rohr('haken', [(s * 0.42, 0.30, 1.98), (s * 0.42, 0.30, 2.05), (s * 0.42, 0.36, 2.05), (s * 0.42, 0.36, 1.98)], 0.011, 8, rund=0.03)
        k.rohr('haken', [(s * 0.42, 0.30, -1.93), (s * 0.42, 0.30, -2.0), (s * 0.42, 0.36, -2.0), (s * 0.42, 0.36, -1.93)], 0.011, 8, rund=0.03)
    # Frontschürze mit Kühleröffnung, Unterfahrschutz, Diffusor, Auspuff
    k.kasten('schwarz', (0, 0.665, 1.905), (0.86, 0.125, 0.05), 0.01)
    for j in range(4):
        k.kasten('chromdunkel', (0, 0.622 + j * 0.029, 1.933), (0.80, 0.007, 0.012), 0.002)
    k.kasten('schwarz', (0, 0.345, 2.0), (0.92, 0.12, 0.05), 0.01)
    k.gitter('alu', [[(x, 0.205 + 0.0 * x, 1.30), (x, 0.19, 1.75), (x, 0.235, 1.99), (x, 0.262, 2.025)] for x in (-0.62, 0, 0.62)], kante=30)
    k.gitter('alu', [[(x, 0.262, 2.025), (x, 0.235, 1.99), (x, 0.19, 1.75), (x, 0.205, 1.30)] for x in (-0.62, 0, 0.62)], kante=30)
    k.kasten('schwarz', (0, 0.225, 0), (1.42, 0.03, 3.3), 0.01)
    for j in range(5):
        k.kasten('carbon', ((j - 2) * 0.17, 0.27, -1.86), (0.010, 0.13, 0.28), 0.002)
    k.drehteil('auspuff', [(0, 0.040), (0.13, 0.043), (0.13, 0.036), (0.01, 0.034), (0.01, 0.0)], (-0.36, 0.30, -1.86), (0, 0, -1), 24)
    # Lampenträger: vier Zusatzscheinwerfer auf der Haube
    k.kasten('schwarz', (0, 0.80, 1.905), (1.02, 0.018, 0.045), 0.006)
    for x in (-0.39, -0.135, 0.135, 0.39):
        z = 1.955 - 0.10 * x * x
        k.drehteil('schwarz', [(-0.10, 0.0), (-0.10, 0.03), (-0.075, 0.066), (-0.01, 0.092), (0.012, 0.094), (0.016, 0.088), (0.004, 0.084)], (x, 0.868, z), (0, 0, 1), 28)
        k.drehteil('chrom', [(-0.055, 0.0), (-0.05, 0.035), (-0.03, 0.062), (0.004, 0.085)], (x, 0.868, z), (0, 0, 1), 28)
        k.drehteil('birne', [(-0.045, 0.012), (-0.02, 0.012), (-0.012, 0.0)], (x, 0.868, z), (0, 0, 1), 12)
        k.drehteil('streuglas', [(0.006, 0.086), (0.014, 0.05), (0.017, 0.0)], (x, 0.868, z), (0, 0, 1), 28)
        k.rohr('schwarz', [(x, 0.80, z - 0.05), (x, 0.775, z - 0.04)], 0.014, 8)
    # Antenne, Lufthutzen am Dach hinten
    k.rohr('schwarz', [(-0.25, 1.46, -0.55), (-0.25, 1.80, -0.78)], [0.006, 0.002], 6)
    # Heckleuchtenrahmen und drittes Bremslicht
    k.kasten('ruecklicht', (0, 1.36, -1.30), (0.30, 0.018, 0.012), 0.004)


def lackteil(k, f):
    """Anbauteile bekommen die Lackierung aus demselben Bogen"""
    for p, n, _, i in f.teile['lack']:
        p, n, u, i = lack_uv(p, n, i)
        k.tri('lack', p, i, n, u)


# ---------- Rad ----------
def rad():
    """Schotterrad, Achse = x, Außenseite bei +x (Weltmaß, Mitte im Ursprung)"""
    r = Netz('rad')
    b = 0.105
    # Reifen
    r.drehteil('reifen', [(-0.088, 0.196), (-0.100, 0.215), (-b, 0.255), (-0.099, 0.292), (-0.080, 0.309), (0, 0.313), (0.080, 0.309), (0.099, 0.292), (b, 0.255), (0.100, 0.215), (0.088, 0.196)], (0, 0, 0), (1, 0, 0), 56, 60)
    n = 34
    for i in range(n):
        for x, br, w0, lang in ((-0.081, 0.036, 0.0, 0.034), (-0.030, 0.046, 0.5, 0.036), (0.030, 0.046, 0.0, 0.036), (0.081, 0.036, 0.5, 0.034)):
            w = (i + w0) * 360 / n
            h = 0.3135 if abs(x) < 0.05 else 0.3085
            with r.mit(lage(R=dreh(w))):
                r.kasten('reifen', (x, h + 0.003, 0), (br, 0.021, lang), 0.003, dreh(0, 14 * np.sign(x), -10 * np.sign(x) * (abs(x) > 0.05)), 1)
    # Felge: Bett, Horn, acht breite Speichen, Mitte
    r.drehteil('felge', [(-0.092, 0.200), (-0.096, 0.207), (-0.100, 0.200), (-0.094, 0.188), (-0.02, 0.176), (0.055, 0.176), (0.086, 0.189), (0.099, 0.197), (0.100, 0.205), (0.094, 0.207), (0.088, 0.200)][::-1], (0, 0, 0), (-1, 0, 0), 48, 50)
    r.drehteil('felge', [(-0.092, 0.198), (-0.02, 0.172), (0.055, 0.172), (0.099, 0.197)][::-1], (0, 0, 0), (1, 0, 0), 48, 50)
    for i in range(8):
        with r.mit(lage(R=dreh(i * 45))):
            ringe = []
            for h, br, x, d in ((0.045, 0.028, 0.040, 0.020), (0.08, 0.022, 0.050, 0.018), (0.13, 0.021, 0.060, 0.016), (0.165, 0.027, 0.066, 0.015), (0.182, 0.036, 0.068, 0.016)):
                e = 0.004
                ringe.append([(x + d - e, h, -br), (x + d, h, -br + e), (x + d, h, br - e), (x + d - e, h, br), (x - d, h, br * 1.1), (x - d, h, -br * 1.1)])
            r.loft('felge', np.asarray(ringe)[:, ::-1], False, 35)
    r.drehteil('felge', [(0.0, 0.066), (0.052, 0.062), (0.060, 0.055), (0.060, 0.036), (0.050, 0.034), (0.050, 0.0)], (0, 0, 0), (1, 0, 0), 32, 30)
    r.drehteil('chromdunkel', [(0.045, 0.030), (0.074, 0.028), (0.078, 0.022), (0.078, 0.0)], (0, 0, 0), (1, 0, 0), 6, 20)
    for i in range(5):
        w = np.radians(i * 72)
        r.drehteil('chromdunkel', [(0.05, 0.0085), (0.070, 0.0085), (0.072, 0.0)], (0, np.cos(w) * 0.048, np.sin(w) * 0.048), (1, 0, 0), 6, 20)
    r.drehteil('bremse', [(-0.028, 0.03), (-0.028, 0.150), (-0.006, 0.150), (-0.006, 0.03)], (0, 0, 0), (1, 0, 0), 40, 30)
    s = Netz('sattel')
    ringe = []
    for w in np.radians(np.linspace(40, 100, 9)):
        c, q = np.cos(w), np.sin(w)
        ringe.append([(x, c * h, q * h) for x, h in ((0.020, 0.108), (0.020, 0.160), (-0.050, 0.160), (-0.050, 0.108))])
    s.loft('sattel', np.asarray(ringe)[:, ::-1], True, 30)
    s.rohr('schwarz', [(-0.05, 0, 0), (-0.30, -0.02, 0)], 0.022, 10)
    s.rohr('feder', [(-0.12, 0.02, -0.02), (-0.20, 0.42, -0.04)], 0.032, 12)
    return [r, s]


# ---------- Cockpit ----------
def cockpit():
    c = Netz('cockpit')
    # Käfig
    R = 0.021
    for s in (-1, 1):
        c.rohr('kaefig', [(s * 0.715, 0.30, 0.80), (s * 0.715, 0.90, 0.80), (s * 0.600, 1.375, 0.235), (s * 0.600, 1.385, -0.60)], R, 12, rund=0.10)
        c.rohr('kaefig', [(s * 0.71, 0.86, 0.79), (s * 0.70, 0.36, -0.60)], R * 0.9, 12)
        c.rohr('kaefig', [(s * 0.71, 0.36, 0.79), (s * 0.70, 0.86, -0.60)], R * 0.9, 12)
        c.rohr('kaefig', [(s * 0.60, 1.36, -0.62), (s * 0.55, 0.55, -1.55)], R, 12)
        # Polster in Kopfnähe
        c.rohr('polster', [(s * 0.606, 1.352, 0.262), (s * 0.600, 1.378, 0.10), (s * 0.600, 1.385, -0.52)], 0.034, 12, rund=0.08)
        # Knotenblech an der A-Säule
        c.profil('kaefig', [(0.40, 1.225), (0.05, 1.372), (0.06, 1.355), (0.24, 1.29), (0.385, 1.18)], s * 0.607 - 0.002, s * 0.607 + 0.002, 0)
    c.rohr('kaefig', [(-0.70, 0.25, -0.60), (-0.62, 1.10, -0.60), (-0.585, 1.385, -0.60), (0.585, 1.385, -0.60), (0.62, 1.10, -0.60), (0.70, 0.25, -0.60)], R, 12, rund=0.10)
    c.rohr('kaefig', [(-0.60, 1.375, 0.235), (0.60, 1.375, 0.235)], R, 12)
    c.rohr('kaefig', [(-0.59, 1.39, -0.58), (0.59, 1.39, 0.215)], R * 0.85, 10)
    c.rohr('kaefig', [(0.59, 1.39, -0.58), (-0.59, 1.39, 0.215)], R * 0.85, 10)
    c.rohr('kaefig', [(-0.62, 1.05, -0.60), (0.62, 1.05, -0.60)], R * 0.85, 10)
    c.rohr('kaefig', [(-0.715, 0.70, 0.79), (0.715, 0.70, 0.79)], R, 12)
    # Boden, Spritzwand, Türtafeln aus Kohlefaser, Rückwand
    c.kasten('boden', (0, 0.262, -0.45), (1.44, 0.02, 2.6), 0.004)
    c.kasten('boden', (0, 0.60, 0.90), (1.44, 0.70, 0.02), 0.004)
    c.kasten('flock', (0, 0.72, -1.55), (1.34, 0.03, 0.75), 0.004)
    for s in (-1, 1):
        c.kasten('carbon', (s * 0.752, 0.62, 0.13), (0.016, 0.56, 1.30), 0.008)
        c.kasten('flock', (s * 0.748, 0.905, 0.13), (0.05, 0.03, 1.30), 0.012)
        c.rohr('gurt', [(s * 0.735, 0.80, 0.36), (s * 0.70, 0.76, 0.28), (s * 0.735, 0.80, 0.20)], 0.012, 8, rund=0.03)
        c.kasten('alu', (s * 0.738, 0.70, 0.02), (0.02, 0.022, 0.16), 0.006)
    # Armaturenbrett: beflockt, flach unter der Scheibe
    c.profil('flock', [(0.955, 0.955), (0.955, 0.55), (0.64, 0.55), (0.60, 0.66), (0.555, 0.78), (0.50, 0.845), (0.47, 0.905), (0.485, 0.945), (0.53, 0.962), (0.72, 0.972)], -0.735, 0.735, 0.012, 35)
    c.rohr('flock', [(-0.73, 0.932, 0.488), (0.73, 0.932, 0.488)], 0.026, 14)
    # Instrumententräger vor dem Fahrer: Hutze mit Blende
    x = LENKRAD[0]
    c.profil('flock', [(0.72, 0.965), (0.44, 1.035), (0.405, 1.038), (0.398, 1.028), (0.43, 1.015), (0.455, 0.90), (0.72, 0.90)], x - 0.185, x + 0.185, 0.012, 35)
    for s in (-1, 1):
        c.profil('flock', [(0.72, 0.960), (0.44, 1.033), (0.402, 1.034), (0.43, 0.895), (0.72, 0.895)], x + s * 0.178 - 0.010, x + s * 0.178 + 0.010, 0.004)
    # Blendentafel, 18° nach hinten geneigt: Drehzahlmesser links, Digitalfeld rechts
    A = lage((x, 0.957, 0.438), dreh(16))
    teile = []
    with c.mit(A):
        c.kasten('carbon', (0, 0, 0.006), (0.336, 0.128, 0.008), 0.003)
        tafel(c, 'zifferblatt', 0.088, -0.004, 0.118, 0.118, -0.0015)
        c.drehteil('alu', [(0.0, 0.066), (0.007, 0.064), (0.008, 0.060), (0.002, 0.059)], (0.088, -0.004, 0.002), (0, 0, -1), 40)
        c.kasten('schwarz', (-0.072, -0.006, 0.0), (0.158, 0.098, 0.008), 0.004)
        tafel(c, 'display', -0.072, -0.006, 0.148, 0.088, -0.0052)
    M = c.M @ A
    q = lambda *p: (M @ V(*p, 1))[:3]
    z = Netz('zeiger')  # Ursprung = Achse, zeigt nach oben; sitzt bei Wagen.ZEIGER
    P = V((-0.0028, -0.012, 0), (0.0028, -0.012, 0), (0.0009, 0.050, 0), (-0.0009, 0.050, 0)).reshape(4, 3)
    z.tri('zeiger', P, [(0, 2, 1), (0, 3, 2)])
    z.drehteil('schwarz', [(-0.001, 0.0095), (0.004, 0.009), (0.005, 0.0)], (0, 0, 0), (0, 0, -1), 20)
    teile.append(z)
    # rechts im Bild ist -x: die höchste Stelle steht am weitesten links (+x)
    for n, (px, py, bx, by) in {'tempo0': (-0.020, -0.016, 0.026, 0.044), 'tempo1': (-0.044, -0.016, 0.026, 0.044),
                                'tempo2': (-0.068, -0.016, 0.026, 0.044), 'gang': (-0.118, -0.008, 0.040, 0.064)}.items():
        d = Netz(n, q(px, py, -0.0062))
        with d.mit(M):
            tafel(d, 'ziffern', px, py, bx, by, -0.0062)
        teile.append(d)
    for i in range(10):
        l = Netz(f'led{i}', q(0.142 - i * 0.0315, 0.052, -0.002))
        with l.mit(M):
            l.kasten('led', (0.142 - i * 0.0315, 0.0545, 0.0), (0.017, 0.0085, 0.007), 0.0025, None, 2)
        teile.append(l)
    # Mittelkonsole: Schalterfeld mit Kippschaltern und Leuchten, Tripmaster und Notizlampe für den Beifahrer
    with c.mit(lage((0.0, 0.80, 0.500), dreh(24))):
        c.kasten('carbon', (0, 0, 0.02), (0.27, 0.21, 0.03), 0.008)
        for j in range(3):
            for i in range(5):
                u, v = (i - 2) * 0.046, 0.066 - j * 0.052
                c.kasten('alu', (u, v, 0.0045), (0.030, 0.030, 0.004), 0.002, None, 1)
                hoch = 1 if (i * 3 + j) % 4 else -1
                c.rohr(['schalter_rot', 'alu', 'schalter_gelb', 'alu', 'alu'][(i + j * 2) % 5], [(u, v, 0.002), (u, v + hoch * 0.010, -0.018)], [0.0035, 0.005], 8)
        for i in range(5):
            c.kasten(['schalter_rot', 'schalter_gelb', 'schalter_gruen', 'schalter_gelb', 'schalter_rot'][i], ((i - 2) * 0.046, -0.088, 0.003), (0.024, 0.012, 0.010), 0.004)
    with c.mit(lage((-0.36, 0.985, 0.60), dreh(10))):
        c.kasten('schwarz', (0, 0, 0.03), (0.25, 0.082, 0.07), 0.010)
        tafel(c, 'trip', 0, 0.002, 0.225, 0.060, -0.0065)
    c.rohr('schwarz', [(-0.18, 0.955, 0.62), (-0.18, 1.03, 0.58), (-0.24, 1.09, 0.47), (-0.27, 1.06, 0.43)], 0.006, 8, rund=0.04)
    c.drehteil('schwarz', [(0, 0.008), (0.03, 0.017), (0.045, 0.018), (0.045, 0.0)], (-0.265, 1.066, 0.437), (-0.35, -0.75, -0.5), 14)
    # Schalthebel (sequentiell), hydraulische Handbremse, Tunnel
    c.profil('flock', [(0.64, 0.26), (0.64, 0.46), (0.40, 0.44), (-0.60, 0.40), (-0.60, 0.26)], -0.11, 0.11, 0.02)
    c.rohr('alu', [(0.05, 0.42, 0.16), (0.07, 0.66, 0.24), (0.075, 0.80, 0.215)], 0.011, 12, rund=0.08)
    c.drehteil('schalter_rot', [(0, 0.0), (0.004, 0.018), (0.02, 0.025), (0.045, 0.024), (0.058, 0.014), (0.062, 0.0)], (0.075, 0.795, 0.216), (0.03, 1, -0.16), 18, 60)
    c.rohr('alu', [(0.13, 0.42, 0.06), (0.14, 0.60, 0.14), (0.14, 0.70, 0.12)], 0.012, 12, rund=0.08)
    c.rohr('griff', [(0.14, 0.62, 0.137), (0.14, 0.77, 0.106)], 0.018, 14)
    # Lenksäule, Pedale, Feuerlöscher
    c.rohr('schwarz', [LENKRAD + V(0, 0, 0.02), LENKRAD + V(0, -0.095, 0.27)], [0.028, 0.034], 14)
    c.kasten('schwarz', LENKRAD + V(0, -0.045, 0.13), (0.10, 0.075, 0.09), 0.02, dreh(NEIG))
    for px in (0.22, 0.34, 0.46):
        c.rohr('alu', [(px, 0.62, 0.72), (px, 0.40, 0.66)], 0.010, 8)
        c.kasten('alu', (px, 0.38, 0.655), (0.06, 0.09, 0.012), 0.004, dreh(-20))
    c.drehteil('schalter_rot', [(0, 0.0), (0.0, 0.05), (0.02, 0.06), (0.26, 0.06), (0.30, 0.03), (0.33, 0.0)], (-0.52, 0.34, 0.42), (1, 0, 0), 20)
    # Sitze: Schalen mit Kopfohren und Gurten
    for sx in (0.35, -0.35):
        sitz(c, sx)
    # Innenspiegel, Sonnenblende
    c.rohr('schwarz', [(0, 1.395, 0.30), (0, 1.352, 0.262)], 0.007, 8)
    c.kasten('schwarz', (0, 1.335, 0.255), (0.27, 0.062, 0.018), 0.009, dreh(8, -6))
    with c.mit(lage((0, 1.335, 0.2445), dreh(8, -6))):
        tafel(c, 'spiegel', 0, 0, 0.25, 0.046, -0.0005)
    return [c] + teile


def tafel(n, mat, x, y, b, h, z):
    """Rechteck, das zum Fahrer (-z) zeigt; Bild richtig herum, wenn man nach vorn schaut (rechts = -x)"""
    P = V((x + b / 2, y - h / 2, z), (x - b / 2, y - h / 2, z), (x - b / 2, y + h / 2, z), (x + b / 2, y + h / 2, z)).reshape(4, 3)
    n.tri(mat, P, [(0, 1, 2), (0, 2, 3)], np.tile([0, 0, -1.0], (4, 1)), [(0, 0), (1, 0), (1, 1), (0, 1)])


def sitz(c, x):
    def quer(y, z, b, t, ohr):
        """offene Schale: Rücken mit Wangen nach vorn"""
        return [(x - b, y, z + ohr), (x - b * 0.96, y, z + ohr * 0.5), (x - b * 0.80, y, z + 0.02), (x, y, z), (x + b * 0.80, y, z + 0.02), (x + b * 0.96, y, z + ohr * 0.5), (x + b, y, z + ohr)]

    reihen = [(0.36, -0.40, 0.21, 0.12), (0.50, -0.43, 0.225, 0.20), (0.70, -0.47, 0.235, 0.20), (0.90, -0.51, 0.24, 0.13), (1.02, -0.53, 0.20, 0.10), (1.10, -0.54, 0.17, 0.16), (1.24, -0.555, 0.155, 0.16), (1.30, -0.56, 0.12, 0.10)]
    vorn = np.array([quer(y, z, b, 0, o) for y, z, b, o in reihen])
    c.gitter('sitzstoff', vorn, kante=60)
    c.gitter('carbon', vorn[:, ::-1] - [0, 0, 0.018], kante=60)
    c.profil('sitzstoff', [(-0.42, 0.33), (-0.42, 0.42), (-0.20, 0.385), (0.05, 0.44), (0.09, 0.42), (0.08, 0.33)], x - 0.20, x + 0.20, 0.025, 50)
    for s in (-1, 1):
        c.kasten('sitzstoff', (x + s * 0.205, 0.42, -0.17), (0.05, 0.17, 0.46), 0.022)
        if x < 0:  # Gurte des leeren Sitzes liegen auf der Schale
            c.gitter('gurt', [[(x + s * 0.075 + 0.028, y, z), (x + s * 0.075 - 0.028, y, z)] for y, z in ((1.08, -0.50), (0.90, -0.475), (0.70, -0.435), (0.48, -0.33), (0.425, -0.22))])


# ---------- Lenkrad mit Handschuhen, Arme, Fahrer ----------
def lenkrad():
    """Mitte im Ursprung der Nabe, Drehachse z, hier ungeneigt. Die Hände sind eigene Teile: Sie wandern weniger weit als das Rad"""
    l = Netz('lenkrad')
    R, r = 0.172, 0.0155
    ringe = []
    for w in np.linspace(0, 2 * np.pi, 65)[:-1]:
        flach = 1.0
        a = V(np.cos(w), np.sin(w), 0) * flach
        ringe.append([a * (R + r * np.cos(t)) + V(0, 0, r * 1.12 * np.sin(t)) for t in np.linspace(0, 2 * np.pi, 15)[:-1]])
    l.gitter('wildleder', np.asarray(ringe)[:, ::-1], zu_u=True, zu_v=True, kante=60)
    l.drehteil('mittelmarke', [(-0.012, r * 1.17), (0.012, r * 1.17)], (0, R, 0), (1, 0, 0), 16)
    for w in (0, 180, 270):
        with l.mit(lage(R=dreh(z=w))):
            for s in (-1, 1):
                l.rohr('carbon', [(0.040, s * 0.020, 0.030), (0.100, s * 0.014, 0.016), (0.160, s * 0.012, 0.003)], 0.0065, 8)
            l.gitter('carbon', [[(0.04, -0.02, 0.026), (0.04, 0.02, 0.026)], [(0.10, -0.013, 0.012), (0.10, 0.013, 0.012)], [(0.16, -0.012, 0.0), (0.16, 0.012, 0.0)]][::-1])
    l.drehteil('carbon', [(-0.045, 0.036), (-0.030, 0.052), (-0.012, 0.052), (-0.008, 0.046), (-0.008, 0.0)], (0, 0, 0), (0, 0, -1), 36)
    l.drehteil('nabe', [(0.0, 0.0), (-0.010, 0.036), (0.004, 0.034), (0.008, 0.028), (0.009, 0.0)], (0, 0, 0), (0, 0, -1), 28)
    for x, y, m in ((0.072, -0.030, 'schalter_rot'), (-0.072, -0.030, 'schalter_gelb')):
        l.drehteil('schwarz', [(-0.012, 0.012), (0.0, 0.012), (0.002, 0.009)], (x, y, 0.004), (0, 0, -1), 14)
        l.drehteil(m, [(0.0, 0.008), (0.006, 0.0075), (0.007, 0.0)], (x, y, 0.004), (0, 0, -1), 14)
    haende = [l]
    for s, name in ((1, 'hand_l'), (-1, 'hand_r')):
        n = Netz(name)
        with n.mit(lage(R=dreh(z=s * 14))):
            hand(n, s, R)
        haende.append(n)
    return haende


def hand(l, s, R):
    """Linke Hand (s = 1) bei 9 Uhr: x vom Lenkrad weg, y am Kranz entlang, -z zum Fahrer. Rechts gespiegelt"""
    with l.mit(lage((s * R, 0, 0), None, (s, 1, 1))):
        # Mittelhand: vom Handgelenk über den Handrücken zu den Knöcheln, oben breiter
        def ring(m, breit, dick, neig, unten=0.0):
            m, a = V(*m), np.radians(neig)
            laengs, aus = V(0, 1, 0), V(np.cos(a), 0, np.sin(a))  # aus = zum Handrücken
            o = []
            for w in np.linspace(0, 2 * np.pi, 21)[:-1]:
                c, q = np.cos(w), np.sin(w)
                c, q = np.sign(c) * abs(c) ** 0.72, np.sign(q) * abs(q) ** 0.8
                o.append(m + laengs * (c * breit + unten) + aus * q * dick * (1.0 if q > 0 else 0.85))
            return o

        body = [ring((0.050, -0.018, -0.128), 0.031, 0.024, 20), ring((0.048, -0.012, -0.108), 0.031, 0.022, 16), ring((0.044, -0.004, -0.082), 0.038, 0.021, 14),
                ring((0.038, 0.002, -0.052), 0.044, 0.020, 16), ring((0.034, 0.003, -0.026), 0.045, 0.018, 24), ring((0.034, 0.002, -0.004), 0.043, 0.014, 40), ring((0.034, 0.001, 0.010), 0.038, 0.008, 60)]
        l.loft('handschuh', body, True, 80)
        # Handrücken: Polster und Streifen
        for y in (-0.030, -0.010, 0.012, 0.033):
            l.kasten('handschuh_grau', (0.0535, y, -0.030), (0.007, 0.014, 0.030), 0.003, dreh(0, 14))
        l.kasten('handschuh_rot', (0.0625, -0.004, -0.076), (0.006, 0.050, 0.014), 0.003, dreh(0, 10))
        # vier Finger um den Kranz
        for i, (y, dick, lang) in enumerate(((0.036, 0.0103, 1.0), (0.0135, 0.0108, 1.05), (-0.009, 0.0103, 1.0), (-0.0305, 0.0092, 0.88))):
            p = []
            for w in np.radians(np.linspace(-5, 205 * lang, 9)):
                k = 0.0250 + 0.010 * max(0, np.cos(w))
                p.append((np.cos(w) * k, y * (1 - 0.06 * w / 3) + 0.0, np.sin(w) * k * 0.98 + 0.002))
            radien = [dick * f for f in (1.02, 1.05, 1.06, 1.0, 1.02, 0.99, 0.95, 0.9, 0.72)]
            l.rohr('handschuh', p, radien, 12)
        # Daumen liegt oben auf der Innenseite
        l.rohr('handschuh', [(0.036, 0.020, -0.066), (0.024, 0.042, -0.048), (0.006, 0.056, -0.032), (-0.012, 0.062, -0.024), (-0.022, 0.064, -0.019)], [0.016, 0.0155, 0.0135, 0.0125, 0.0085], 12)
        # Stulpe mit Bund
        l.loft('handschuh', [ring((0.054, -0.024, -0.168), 0.038, 0.034, 20), ring((0.052, -0.021, -0.150), 0.036, 0.031, 20), ring((0.050, -0.018, -0.126), 0.031, 0.025, 20)], True, 80)
        l.loft('handschuh_rot', [ring((0.0525, -0.022, -0.157), 0.0385, 0.0335, 20), ring((0.0518, -0.0205, -0.147), 0.0375, 0.0325, 20)], True, 60)


HANDGELENK = V(0.053, -0.023, -0.160)


def arme():
    """Beide Glieder liegen auf der y-Achse: Ursprung oben, Ende bei y = Länge. Falten als Wellen im Umfang"""
    def glied(name, laenge, radien, falten):
        n, ringe = Netz(name), []
        ys = np.linspace(-0.02, laenge + 0.015, 34)
        for y in ys:
            t = np.clip(y / laenge, 0, 1)
            r = np.interp(t, *zip(*radien))
            ring = []
            for w in np.linspace(0, 2 * np.pi, 25)[:-1]:
                f = sum(a * np.sin(y * k + w * m + p) for a, k, m, p in falten)
                e = 0.55 + 0.45 * np.sin(np.pi * np.clip(t, 0.0, 1.0)) if name == 'oberarm' else 0.8
                ring.append((np.cos(w) * (r + f * e), y, np.sin(w) * (r + f * e)))
            ringe.append(ring)
        # Streifen sind Teile derselben Form, damit nichts absteht
        ringe = np.asarray(ringe)[:, ::-1]
        a, b, c = (13, 16, 18) if name == 'oberarm' else (18, 21, 22)
        for von, bis, mat in ((0, a, 'anzug'), (a, b, 'anzug_weiss'), (b, c, 'anzug_rot'), (c, 33, 'anzug')):
            n.loft(mat, ringe[von:bis + 1], von == 0 or bis == 33, 85)
        return n

    o = glied('oberarm', 0.29, ((0, 0.062), (0.4, 0.057), (0.8, 0.050), (1, 0.049)), ((0.0045, 60, 1, 0), (0.0032, 95, 2, 1.3), (0.0022, 40, 3, 4)))
    u = glied('unterarm', 0.27, ((0, 0.049), (0.25, 0.049), (0.7, 0.041), (1, 0.037)), ((0.0040, 70, 1, 2), (0.0028, 120, 2, 0.4), (0.0018, 45, 3, 1)))
    return [o, u]


def fahrer():
    f = Netz('fahrer')
    x, z0 = AUGE[0], AUGE[2]

    def oval(y, b, t, z, e=0.85):
        o = []
        for w in np.linspace(0, 2 * np.pi, 29)[:-1]:
            c, s = np.cos(w), np.sin(w)
            o.append((x + np.sign(c) * abs(c) ** e * b, y, z + np.sign(s) * abs(s) ** e * t))
        return o[::-1]

    f.loft('anzug', [oval(0.42, 0.165, 0.13, -0.29), oval(0.55, 0.160, 0.115, -0.32), oval(0.72, 0.175, 0.115, -0.345), oval(0.86, 0.200, 0.115, -0.36), oval(0.94, 0.205, 0.100, -0.37), oval(0.99, 0.150, 0.080, -0.36), oval(1.02, 0.075, 0.065, -0.35)], True, 80)
    for s in (-1, 1):
        f.gitter('gurt', [[(x + s * 0.085 + 0.030, y, z), (x + s * 0.085 - 0.030, y, z)] for y, z in ((1.0, -0.30), (0.94, -0.262), (0.84, -0.238), (0.70, -0.226), (0.56, -0.20), (0.50, -0.17))])
        f.loft('anzug', [oval_z(x + s * 0.10, 0.50, -0.22, 0.085), oval_z(x + s * 0.13, 0.52, 0.05, 0.075), oval_z(x + s * 0.14, 0.55, 0.22, 0.062)], True, 80)
        f.rohr('anzug', [(x + s * 0.14, 0.55, 0.22), (x + s * 0.12, 0.36, 0.55)], [0.062, 0.045], 14)
        f.kasten('schwarz', (x + s * 0.12, 0.36, 0.62), (0.09, 0.09, 0.22), 0.03)
    # Helm mit Visieröffnung, Schirm und Streifen
    m = V(x, 1.175, z0 - 0.075)
    ringe = []
    for t in np.linspace(0.02, np.pi - 0.42, 18):
        y, r = np.cos(t) * 0.142, np.sin(t)
        ringe.append([(m[0] + np.cos(w) * r * 0.122, m[1] + y, m[2] + np.sin(w) * r * 0.142 * (1.04 if np.sin(w) > 0 else 1)) for w in np.linspace(0, 2 * np.pi, 33)[:-1]])
    f.loft('helm', np.asarray(ringe)[::-1][:, ::-1], True, 80)
    vis = []
    for y, r in ((-0.040, 0.139), (0.0, 0.1455), (0.042, 0.139)):
        vis.append([(m[0] + np.sin(w) * r * 0.90, m[1] + 0.012 + y, m[2] + np.cos(w) * r * 1.04) for w in np.radians(np.linspace(-78, 78, 17))])
    f.gitter('visier', np.asarray(vis), kante=80)
    f.gitter('visier', np.asarray(vis)[:, ::-1], kante=80)
    f.profil('helm', [(m[2] + 0.115, m[1] + 0.075), (m[2] + 0.205, m[1] + 0.082), (m[2] + 0.207, m[1] + 0.077), (m[2] + 0.115, m[1] + 0.064)], x - 0.085, x + 0.085, 0.002)
    return [f]


def oval_z(x, y, z, r):
    w = np.linspace(0, 2 * np.pi, 19)[:-1]
    return [(x + np.cos(a) * r, y + np.sin(a) * r, z) for a in w]


if __name__ == '__main__':
    netze = karosserie() + rad() + cockpit() + lenkrad() + arme() + fahrer()
    ziel = SPIELE / 'rallye/Modelle/rallyeauto.glb'
    ziel.parent.mkdir(parents=True, exist_ok=True)
    glb_schreiben(ziel, netze)
    for n in netze:
        if n.zahl() > 300:
            print(f'{n.name:14} {n.zahl():6} Dreiecke  {", ".join(n.teile)}')
    print(f'gesamt {sum(n.zahl() for n in netze)} (Rad und Sattel zählen im Spiel viermal), {ziel.stat().st_size / 1e6:.1f} MB')
