"""Prüft ein Modell (.glb, .fbx) in Sekunden auf typische Fehler: falsch herum, entartet, Bildkoordinaten, harte Kanten, Schwebendes, Dreiecke.
messen.py <datei.glb ab Spielordner oder Assets/…> [--teil name,name] [--liste]
Meldet ok oder Achtung je Punkt, mit Teil und Ort. Als Modul: pruefe(netze) → (Zeilen, Zahl der Achtungen)."""
import argparse
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from einlesen import dreiecke, finde, lies, verschweisst  # noqa: E402

ort = lambda p: '(' + ', '.join(f'{v:.2f}' for v in p) + ')'
SCHUB = 1e-4


def kugel(n):
    """n gleichmäßig verteilte Richtungen"""
    i = np.arange(n) + .5
    h, w = 1 - 2 * i / n, np.pi * (1 + 5 ** .5) * i
    r = np.sqrt(1 - h * h)
    return np.c_[r * np.cos(w), h, r * np.sin(w)]


def kanten(W, F):
    """Kanten mit genau zwei Dreiecken → Ecken (k, 2), Dreiecke (k, 2); dazu Zahl der offenen, der mehrfachen und der gegenläufigen Kanten"""
    a = np.concatenate([W[:, [0, 1]], W[:, [1, 2]], W[:, [2, 0]]])
    f = np.tile(np.arange(len(W)), 3)
    s = np.sort(a, 1)
    o = np.lexsort((s[:, 1], s[:, 0]))
    s, a, f = s[o], a[o], f[o]
    neu = np.r_[True, (np.diff(s, axis=0) != 0).any(1)]
    anf = np.flatnonzero(neu)
    zahl = np.diff(np.r_[anf, len(s)])
    z = anf[zahl == 2]
    falsch = a[z, 0] == a[z + 1, 0]  # beide laufen in dieselbe Richtung
    return s[z], np.c_[f[z], f[z + 1]], int((zahl == 1).sum()), int((zahl > 2).sum()), falsch


def harte_kanten(P, N, W, O, F, grad=40):
    """Außenkanten ohne Fase: beide Seiten treffen sich mit mehr als `grad` und die Schattierung springt → Ecken, Dreiecke, Länge, Winkel (Grad)"""
    E, T, *_ = kanten(W, F)
    L = np.linalg.norm(O[E[:, 1]] - O[E[:, 0]], axis=1)
    w = np.degrees(np.arccos(np.clip((F[T[:, 0]] * F[T[:, 1]]).sum(1), -1, 1)))
    mitte = P.mean(1)
    aussen = ((mitte[T[:, 1]] - mitte[T[:, 0]]) * F[T[:, 0]]).sum(1) < 0
    n = [np.take_along_axis(N[T[:, k]], (W[T[:, k]] == E[:, :1]).argmax(1)[:, None, None].repeat(3, 2), 1)[:, 0] for k in (0, 1)]
    sprung = (n[0] * n[1]).sum(1) < np.cos(np.radians(25))
    g = aussen & sprung & (w > grad) & (w < 170) & (L > 1e-6)
    return E[g], T[g], L[g], w[g]


def pruefe(netze, ohne_uv=(), liste=False):
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    P, N, U, T, S, stoffe = dreiecke(netze)
    name = lambda t: netze[t].name
    lo, hi = P.reshape(-1, 3).min(0), P.reshape(-1, 3).max(0)
    gross = float(np.linalg.norm(hi - lo))
    Z, achtung = [], 0

    def sag(gut, text):
        nonlocal achtung
        achtung += not gut
        Z.append(('ok       ' if gut else 'Achtung  ') + text)

    def wo(maske, gewicht=None):
        """Die drei am stärksten betroffenen Teile mit einem Ort"""
        g = np.ones(len(T)) if gewicht is None else gewicht
        s = np.bincount(T[maske], g[maske], len(netze))
        return ', '.join(f'{name(t)} bei {ort(P[maske & (T == t)][0].mean(0))}' for t in np.argsort(-s)[:3] if s[t] > 0)

    Z.append(f'{len(netze)} Teile, {len(stoffe)} Stoffe, {len(P)} Dreiecke, Größe {" x ".join(f"{v:.2f}" for v in hi - lo)} m (Breite x Höhe x Länge)')
    F = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    A = np.linalg.norm(F, axis=1) / 2
    lang = np.linalg.norm(P - np.roll(P, 1, 1), axis=2).max(1)
    leer = (A < 1e-12) | (2 * A / np.maximum(lang, 1e-12) < lang * 1e-4)
    F = F / (np.linalg.norm(F, axis=1, keepdims=True) + 1e-20)
    gut = leer.sum() <= max(2, len(P) * .002)
    sag(gut, f'entartete Dreiecke (ohne Fläche): {leer.sum()}' + ('' if gut else '; ' + wo(leer)))
    W, O = verschweisst(P)

    # ---- falsch herum: Schattierung gegen Fläche, dazu Strahlen: von vorn nie ins Freie, von hinten schon ----
    gegen = ((N.mean(1) * F).sum(1) < -.2) & ~leer
    baum = BVHTree.FromPolygons(O.tolist(), W.tolist())
    R, rng = kugel(26), np.random.default_rng(1)
    frei = lambda p, r: baum.ray_cast(Vector(p), Vector(r), gross * 2)[0] is None
    wahl = np.flatnonzero(~leer)
    if len(wahl) > 2500:
        wahl = rng.choice(wahl, 2500, False, A[wahl] / A[wahl].sum())
    um = np.zeros(len(P), bool)
    for t in wahl:
        m, d = P[t].mean(0), R @ F[t]
        if not any(frei(m + F[t] * gross * SCHUB, r) for r in R[d > .25]):
            um[t] = sum(frei(m - F[t] * gross * SCHUB, r) for r in R[d < -.25]) >= 2
    anteil = A[um].sum() / max(A[wahl].sum(), 1e-12)
    sag(gegen.mean() < .002, f'Schattierung gegen die Fläche: {gegen.sum()} Dreiecke' + ('; ' + wo(gegen, A) if gegen.mean() >= .002 else ''))
    sag(anteil < .004, f'umgestülpte Flächen (in Unity von außen unsichtbar): {anteil:.1%} der Fläche' + ('; ' + wo(um, A) if anteil >= .004 else ''))
    offen, mehrfach, quer = [*kanten(W, F)][2:]
    sag(quer.mean() < .01 if len(quer) else True, f'Nachbarn mit verschiedenem Umlauf: {int(quer.sum())} Kanten; offene Kanten {offen}, mehrfach belegte {mehrfach}')

    # ---- Bildkoordinaten ----
    a, b = U[:, 1] - U[:, 0], U[:, 2] - U[:, 0]
    D = a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]
    e1, e2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]
    x = e1 / (np.linalg.norm(e1, axis=1, keepdims=True) + 1e-20)
    y = np.cross(F, x)
    J = np.stack([np.stack([(e1 * x).sum(1), (e2 * x).sum(1)], 1), np.stack([(e1 * y).sum(1), (e2 * y).sum(1)], 1)], 1)
    null = (np.abs(D) < 1e-11) & ~leer
    fehlt = np.isin(S, [stoffe.index(s) for s in ohne_uv if s in stoffe])
    sag(not fehlt.any(), f'ohne Bildkoordinaten: {fehlt.sum()} Dreiecke' + (f' (Stoffe {", ".join(ohne_uv)})' if fehlt.any() else ''))
    ok = ~null & ~leer & ~fehlt
    if ok.any():
        G = A[ok] / A[ok].sum()
        s = np.linalg.svd(J[ok] @ np.linalg.inv(np.stack([a[ok], b[ok]], 2)), compute_uv=False)
        zug = np.zeros(len(P), bool)
        zug[np.flatnonzero(ok)[s[:, 0] / np.maximum(s[:, 1], 1e-12) > 4]] = True
        punkt = A[null & ~fehlt].sum() / A.sum()
        v = A[zug].sum() / A.sum()
        sag(punkt < .005, f'Bildkoordinaten auf einen Punkt oder Strich gedrückt: {punkt:.1%} der Fläche' + ('; ' + wo(null & ~fehlt, A) if punkt >= .005 else ''))
        sag(v < .05, f'verzerrt (über 4:1 gestreckt): {v:.1%} der Fläche' + ('; ' + wo(zug, A) if v >= .05 else ''))
        dichte = np.sqrt(s[:, 0] * s[:, 1])
        o = np.argsort(dichte)
        q = np.interp([.05, .5, .95], np.cumsum(G[o]), dichte[o])
        sag(q[2] / q[0] < 15, f'Bilddichte: bei 2048 Bildpunkten {q[1] / 2.048:.1f} mm je Punkt, Spanne {q[2] / q[0]:.0f}-fach')
        kachel = ((U[ok] < -.01) | (U[ok] > 1.01)).any((1, 2)).mean()
        Z.append(f'         Atlas: {"nein, Bilder wiederholen sich" if kachel > .02 else "liegt in 0..1"}')

    # ---- harte Kanten, nur was man sehen kann ----
    E, K, L, w = harte_kanten(P, N, W, O, F)
    alle = harte_kanten(P, N, W, O, F, 12)[2].sum()
    if len(E):
        k = np.arange(len(E)) if len(E) < 2500 else np.sort(rng.choice(len(E), 2500, False, L / L.sum()))
        r = F[K[k, 0]] + F[K[k, 1]]
        r /= np.linalg.norm(r, axis=1, keepdims=True) + 1e-12
        m = O[E[k]].mean(1) + r * gross * SCHUB
        sicht = np.array([sum(frei(p, d) for d in R[R @ q > .3]) >= 2 for p, q in zip(m, r)])
        gewicht = L[k] if len(k) == len(E) else np.full(len(k), L.sum() / len(k))
        summe, recht = gewicht[sicht].sum(), gewicht[sicht & (np.abs(w[k] - 90) < 20)].sum()
        je = np.bincount(T[K[k, 0]][sicht], gewicht[sicht], len(netze))
        gut = summe < max(gross * .5, alle * .3)
        sag(gut, f'harte Außenkanten ohne Fase: {summe:.1f} m sichtbar, davon {recht:.1f} m um 90 Grad (von {alle:.0f} m Außenknicken insgesamt)'
            + ('' if gut else '; ' + ', '.join(f'{name(t)} {je[t]:.1f} m' for t in np.argsort(-je)[:4] if je[t] > 0) + '. Abhilfe: veredeln.py'))
    else:
        sag(True, 'harte Außenkanten ohne Fase: keine')

    # ---- Schwebendes ----
    n = len(O)
    c = connected_components(coo_matrix((np.ones(3 * len(W)), (W.reshape(-1), np.roll(W, 1, 1).reshape(-1))), (n, n)), False)[1]
    C = c[W[:, 0]]
    zahl = C.max() + 1
    cl, ch = np.full((zahl, 3), np.inf), np.full((zahl, 3), -np.inf)
    np.minimum.at(cl, C, P.min(1)), np.maximum.at(ch, C, P.max(1))
    mass, naehe, fliegt = np.linalg.norm(ch - cl, axis=1), max(.002, gross * .0015), []
    reihe = np.argsort(C, kind='stable')
    grenzen = np.searchsorted(C[reihe], np.arange(zahl + 1))
    kandidaten = [q for q in np.argsort(-mass) if 1e-6 < mass[q] < gross * .3][:4000]
    for q in kandidaten if zahl > 1 else ():
        t = reihe[grenzen[q]:grenzen[q + 1]]
        t = t if len(t) < 40 else t[np.linspace(0, len(t) - 1, 40).astype(int)]
        p = np.concatenate([P[t].reshape(-1, 3), (P[t] + np.roll(P[t], 1, 1)).reshape(-1, 3) / 2])
        if any(C[i] != q for v in p for _, _, i, _ in baum.find_nearest_range(Vector(v), naehe)):
            continue
        haengt = False
        for x0, x1 in zip(P[t].reshape(-1, 3), np.roll(P[t], 1, 1).reshape(-1, 3)):  # steckt es in etwas?
            d = Vector(x1 - x0)
            l, v = d.length, Vector(x0)
            i = baum.ray_cast(v, d, l)[2] if l > 1e-9 else None
            if i is not None and C[i] != q:
                haengt = True
                break
        if not haengt:
            fliegt.append(q)
    wer = [f'{name(T[reihe[grenzen[q]]])} {mass[q] * 100:.0f} cm bei {ort((cl[q] + ch[q]) / 2)}' for q in fliegt[:5]]
    sag(not fliegt, f'schwebende Kleinteile (über {naehe * 1000:.0f} mm Luft ringsum): {len(fliegt)} von {zahl} Stücken' + ('; ' + ', '.join(wer) if wer else ''))

    # ---- Dreiecke ----
    je = np.zeros((len(netze), len(stoffe)), int)
    np.add.at(je, (T, S), 1)
    Z.append('Dreiecke je Stoff: ' + ', '.join(f'{stoffe[k]} {je[:, k].sum()}' for k in np.argsort(-je.sum(0))[:None if liste else 12]))
    Z.append('Dreiecke je Teil:  ' + ', '.join(f'{name(t)} {je[t].sum()}' for t in np.argsort(-je.sum(1))[:None if liste else 12]))
    return Z, achtung


if __name__ == '__main__':
    a = argparse.ArgumentParser()
    a.add_argument('datei')
    a.add_argument('--teil', default='')
    a.add_argument('--liste', action='store_true')
    a = a.parse_args()
    import bpy  # noqa: F401  (bringt mathutils mit)
    m = lies(finde(a.datei))
    netze = [n for n in m.netze if n.teile and (not a.teil or any(t in n.name for t in a.teil.split(',')))]
    if not netze:
        sys.exit('Kein Teil heißt so')
    z, n = pruefe(netze, m.ohne_uv, a.liste)
    print('\n'.join([m.name + ':'] + z + [f'{n} Punkte ansehen' if n else 'Alles in Ordnung']))
