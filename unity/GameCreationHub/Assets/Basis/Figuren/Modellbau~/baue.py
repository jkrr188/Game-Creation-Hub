"""Baut Soldaten und Mara neu: baue.py <soldat sturm schwer schild schuetze mara>
Schreibt Modelle/<typ>.glb mit drei Fernstufen und <typ>_{farbe,normal,orm,leucht}.jpg, je Figur rund 30 s"""
import json
import os
import sys
import time
import numpy as np
import figuren
from figuren import ELTERN, NAMEN, ZIEL, Figur, norm
from grund import Glb
from baukasten import Blatt
from stufen import vereinfache
from typen import TYPEN, ruesten


def rahmen(g):
    """Drehung (Quaternion x, y, z, w) mit Y = hoch, Z = vor"""
    z = norm(g['vor'])
    y = norm(g['hoch'] - z * (g['hoch'] @ z))
    x = np.cross(y, z)
    m = np.stack([x, y, z], 1)
    w = np.sqrt(max(0, 1 + m[0, 0] + m[1, 1] + m[2, 2])) / 2
    if w > 1e-3:
        return [(m[2, 1] - m[1, 2]) / (4 * w), (m[0, 2] - m[2, 0]) / (4 * w), (m[1, 0] - m[0, 1]) / (4 * w), w]
    a, v = np.linalg.eigh(np.array([[m[0, 0] - m[1, 1] - m[2, 2], 0, 0, 0], [m[0, 1] + m[1, 0], m[1, 1] - m[0, 0] - m[2, 2], 0, 0],
                                    [m[0, 2] + m[2, 0], m[1, 2] + m[2, 1], m[2, 2] - m[0, 0] - m[1, 1], 0], [m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], m.trace()]]) / 3)
    return v[:, 3].tolist()


def sammle(teile, stoff):
    """Alle Teile eines Materials zu einem Netz: Ecken nach Ort und UV vereinen, höchstens vier Knochen"""
    P, N, U, J, W, F, o = [], [], [], [], [], [], 0
    for t in teile:
        if t.stoff != stoff or not len(t.f):
            continue
        paar = np.stack([t.f.ravel(), t.fuv.ravel()], 1)
        e, i = np.unique(paar, axis=0, return_inverse=True)
        P.append(t.v[e[:, 0]]), N.append(t.n[e[:, 0]]), U.append(t.blatt[e[:, 1]])
        w = t.w[e[:, 0]]
        r = np.argsort(-w, 1)[:, :4]
        w = np.take_along_axis(w, r, 1)
        w[w < .02] = 0
        W.append(w / w.sum(1, keepdims=True)), J.append(np.where(w > 0, r, 0))
        F.append(i.reshape(-1, 3) + o)
        o += len(e)
    return [np.concatenate(x) if x else None for x in (P, N, U, J, W, F)]


def baue(typ, groesse=2048):
    t0 = time.time()
    F = Figur(typ, TYPEN[typ])
    ruesten(F)
    f = groesse / 2048
    fest = {n: (x * f, y * f, w * f, h * f, *uv) for n, (x, y, w, h, *uv) in F.fest.items()}
    B = Blatt(F.teile, groesse, fest, [tuple(int(a * f) for a in r) for r in ((0, 1536, 1536, 512), (0, 0, 540, 470), (1120, 0, 400, 290))], dichte_max=900 * f)
    B.raster()
    B.verdecke(richtungen=72 if groesse == 2048 else 32)  # Vorschau: gröberer Schatten
    # Verdeckte Flächen der Kleidung und Haut weglassen: spart Dreiecke und nichts sticht durch die Weste
    ao = B.flaeche(B.ao)
    vorher = sum(len(t.f) for t in F.teile)
    if typ != 'infiziert':
        for t in F.teile:
            if t.name in ('anzug', 'haut'):
                q = np.clip(t.blatt[t.fuv].mean(1).astype(int), 0, groesse - 1)
                e = np.clip(t.blatt[t.fuv].astype(int), 0, groesse - 1)
                w = np.maximum(ao[q[:, 1], q[:, 0]], ao[e[..., 1], e[..., 0]].max(1))
                s = w > .035
                t.f, t.fuv = t.f[s], t.fuv[s]
    B.male()
    os.makedirs(ZIEL, exist_ok=True)
    B.karten(ZIEL, typ)
    G = Glb()
    wurzel = G.knoten(typ, extras=dict(gross=F.gross, waffe=F.k.get('waffe', '')))
    ids = []
    for i, n in enumerate(NAMEN):
        e = ELTERN[i]
        ids.append(G.knoten(n, wurzel if e < 0 else ids[e], F.gelenke[n] - (0 if e < 0 else F.gelenke[NAMEN[e]])))
    for s in 'LR':
        g = getattr(F, 'griff' + s)
        G.knoten('griff' + s, ids[NAMEN.index('hand' + s)], g['ort'] - F.gelenke['hand' + s], rotation=[float(x) for x in rahmen(g)])
    G.knoten('augen', ids[4], np.array([0, F.augenhoehe, F.nase - .03]) - F.gelenke['kopf'])
    G.knoten('scheitel', ids[4], np.array([0, F.kopfpunkte[:, 1].max(), F.gelenke['kopf'][2]]) - F.gelenke['kopf'])
    ibm = np.tile(np.eye(4, dtype='<f4'), (21, 1, 1))
    for i, n in enumerate(NAMEN):
        ibm[i, :3, 3] = -F.gelenke[n]
    G.j['skins'].append(dict(inverseBindMatrices=G.feld(ibm.transpose(0, 2, 1).reshape(21, 16).astype('<f4'), 'MAT4'), joints=ids, skeleton=ids[0]))
    prim, zahl = [], {}
    for stoff_ in ('koerper', 'glas'):
        P, N, U, J, W, D = sammle(F.teile, stoff_)
        if P is None:
            continue
        zahl[stoff_] = len(D)
        prim.append(dict(attributes=dict(POSITION=G.feld(P.astype('<f4'), 'VEC3', True), NORMAL=G.feld(N.astype('<f4'), 'VEC3'), TEXCOORD_0=G.feld((U / groesse).astype('<f4'), 'VEC2'),
                                         JOINTS_0=G.feld(J.astype('<u2'), 'VEC4'), WEIGHTS_0=G.feld(W.astype('<f4'), 'VEC4')),
                         indices=G.feld(D.astype('<u4').ravel(), 'SCALAR'), material=G.material(typ if stoff_ == 'koerper' else 'glas', (1, 1, 1, 1) if stoff_ == 'koerper' else (.35, .5, .6, .32))))
    G.j['meshes'].append(dict(name=typ + '_0', primitives=prim))
    G.knoten(typ + '_0', None, mesh=0, skin=0)
    G.schreibe(f'{ZIEL}/{typ}.glb')
    vereinfache(f'{ZIEL}/{typ}.glb', (15000, 5200, 1500))
    print(f'{typ}: {zahl} Dreiecke (vor dem Weglassen {vorher}), Dichte {B.dichte:.0f} px/m, Höhe {F.kopfpunkte[:, 1].max():.3f} m, {time.time() - t0:.1f} s', flush=True)
    return F, B


if __name__ == '__main__':
    for n in sys.argv[1:] or sys.exit('Welche Figur? ' + ' '.join(TYPEN)):
        baue(n)
