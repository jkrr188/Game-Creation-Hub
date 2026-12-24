#!/usr/bin/env python3
"""Zerlegt „2 stroke dirt-bike“ (moto man 135, CC-BY 4.0) in bewegliche Baugruppen und schreibt motorrad.glb.
Baugruppen (Knoten): rahmen, lenkung, gabel, vorderrad, schwinge, hinterrad. Meter, +Z vorn, Boden = 0, Mitte zwischen den Achsen.
Winzige eingravierte Schriftzüge fallen weg. Aufruf: python3 unity/werkzeuge/motorrad-zerlegen.py"""
import json, struct, pathlib
import numpy as np
W = pathlib.Path(__file__).resolve().parents[2]
QUELLE = W / 'games/dreckflug-mx/assets/2-stroke-dirt-bike/model.glb'
ZIEL = W / 'unity/GameCreationHub/Assets/Spiele/motocross/CCBY/motorrad.glb'
STOFF = ['schwarzmetall', 'chrom', 'gold', 'kruemmer', 'kette', 'weiss', 'gummi', 'dunkelgrau', 'plastik', 'alu']
b = QUELLE.read_bytes(); n = struct.unpack('<I', b[12:16])[0]; g = json.loads(b[20:20 + n]); B = b[28 + n:]

def acc(i):
    a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]; d = {5126: '<f4', 5125: '<u4', 5123: '<u2'}[a['componentType']]
    c = {'SCALAR': 1, 'VEC3': 3}[a['type']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); s = v.get('byteStride') or c * np.dtype(d).itemsize
    if s != c * np.dtype(d).itemsize: return np.stack([np.frombuffer(B, d, c, o + k * s) for k in range(a['count'])])
    return np.frombuffer(B, d, a['count'] * c, o).reshape(-1, c)

netze = []
def lauf(i, M):
    x = g['nodes'][i]; M = M @ (np.array(x['matrix']).reshape(4, 4).T if 'matrix' in x else np.eye(4))
    if 'mesh' in x:
        for p in g['meshes'][x['mesh']]['primitives']:
            N = acc(p['attributes']['NORMAL']) @ M[:3, :3].T
            netze.append((p['material'], acc(p['attributes']['POSITION']) @ M[:3, :3].T + M[:3, 3], N / np.maximum(1e-9, np.linalg.norm(N, axis=1))[:, None], acc(p['indices']).reshape(-1, 3).astype(int)))
    for c in x.get('children', []): lauf(c, M)
for r in g['scenes'][0]['nodes']: lauf(r, np.eye(4))
groesse = np.ptp(np.concatenate([x[1] for x in netze]), axis=0).max()

def zusammenhaengend(P, T):
    _, inv = np.unique(np.round(P * 1e4 / groesse).astype(np.int64), axis=0, return_inverse=True); inv = inv.ravel(); par = np.arange(inv.max() + 1); t = inv[T]; e = np.concatenate([t[:, :2], t[:, 1:]])
    while True:
        m = np.minimum(par[e[:, 0]], par[e[:, 1]]); q = par.copy(); np.minimum.at(q, par[e[:, 0]], m); np.minimum.at(q, par[e[:, 1]], m); q = q[q]
        if (q == par).all(): return par[t[:, 0]]
        par = q

Z0, VA, HA, S = 44.03, np.array([53.97, -14.25]), np.array([-54.5, -14.9]), 1.48 / 108.5
def gruppe(m, P, T):
    v = P[np.unique(T)]; lo, hi = v.min(0), v.max(0); s = hi - lo; mi = (lo + hi) / 2; wz = max(abs(lo[2] - Z0), abs(hi[2] - Z0)); r = lambda A: np.linalg.norm(v[:, :2] - A, axis=1).max(); d = np.linalg.norm(mi[:2] - VA)
    if len(T) > 1000 and s.max() < 2.6: return None
    if r(VA) < 25.5: return 'gabel' if wz >= 4.4 or (3 < d < 12 and mi[2] < 43 and s.max() < 7) else 'vorderrad'
    if r(HA) < 25.5 and lo[0] < -33: return 'schwinge' if (39 < mi[2] < 40.4 and s[2] < .8 and s.max() < 7.5) or (wz >= 4.4 and np.linalg.norm(mi[:2] - HA) >= 2) else 'hinterrad'
    if lo[0] > 14 + (30 - mi[1]) * .42 and (hi[1] > 36 or wz > 3 and lo[0] > 26 or lo[0] > 30): return 'lenkung'
    if hi[0] < -8 and hi[1] < -4 and wz < 8 and mi[0] < -16: return 'schwinge'
    return 'rahmen'

sammel = {}
def dazu(name, m, P, N, T):
    if not len(T): return
    k, i = np.unique(T, return_inverse=True); sammel.setdefault(name, {}).setdefault(m, []).append((P[k], N[k], i.reshape(-1, 3)))
for m, P, N, T in netze:
    lab = zusammenhaengend(P, T)
    for l in np.unique(lab):
        t = T[lab == l]; name = gruppe(m, P, t)
        if name == 'rahmen' and len(t) > 30000:  # Rahmen und Schwinge hängen im Modell zusammen → an der Schwingenachse trennen
            c = P[t].mean(1); w = (c[:, 0] < -14) & (c[:, 1] < -4.6 + .205 * (c[:, 0] + 23)); dazu('schwinge', m, P, N, t[w]); t = t[~w]
        if name: dazu(name, m, P, N, t)

J = dict(asset=dict(version='2.0', generator='motorrad-zerlegen.py', copyright='2 stroke dirt-bike von moto man 135 (CC-BY 4.0), zerlegt und umgerechnet'), scene=0, scenes=[dict(nodes=[])], nodes=[], meshes=[], accessors=[], bufferViews=[], buffers=[], materials=[dict(name=s, pbrMetallicRoughness=g['materials'][i].get('pbrMetallicRoughness', {})) for i, s in enumerate(STOFF)])
D = bytearray()
def leg(a, typ, ziel):
    while len(D) % 4: D.append(0)
    J['bufferViews'].append(dict(buffer=0, byteOffset=len(D), byteLength=a.nbytes, target=ziel)); D.extend(a.tobytes()); q = dict(bufferView=len(J['bufferViews']) - 1, componentType=5126 if a.dtype == np.float32 else 5125, count=len(a) if a.ndim > 1 else a.size, type=typ)
    if typ == 'VEC3' and ziel == 34962: q.update(min=a.min(0).tolist(), max=a.max(0).tolist())
    J['accessors'].append(q); return len(J['accessors']) - 1
for name, mats in sorted(sammel.items()):
    pr = []
    for m, l in sorted(mats.items()):
        o = 0; Ps, Ns, Ts = [], [], []
        for P, N, T in l: Ps.append(P); Ns.append(N); Ts.append(T + o); o += len(P)
        P = np.concatenate(Ps); N = np.concatenate(Ns); T = np.concatenate(Ts); drehe = lambda a: np.stack([-a[:, 2], a[:, 1], a[:, 0]], 1)
        P = drehe((P - [(VA[0] + HA[0]) / 2, -39.1, Z0]) * S).astype(np.float32); N = drehe(N).astype(np.float32)
        q, i = np.unique(np.concatenate([np.round(P, 5), np.round(N, 2)], 1), axis=0, return_inverse=True); P = q[:, :3].astype(np.float32); N = q[:, 3:].astype(np.float32); T = i.ravel()[T]
        pr.append(dict(attributes=dict(POSITION=leg(P, 'VEC3', 34962), NORMAL=leg(N, 'VEC3', 34962)), indices=leg(T.astype(np.uint32).ravel(), 'SCALAR', 34963), material=int(m)))
    J['meshes'].append(dict(name=name, primitives=pr)); J['scenes'][0]['nodes'].append(len(J['nodes'])); J['nodes'].append(dict(name=name, mesh=len(J['meshes']) - 1)); print(name, sum(len(T) for l in mats.values() for *_, T in l), 'Dreiecke')
while len(D) % 4: D.append(0)
J['buffers'] = [dict(byteLength=len(D))]; j = json.dumps(J).encode(); j += b' ' * (-len(j) % 4)
ZIEL.parent.mkdir(parents=True, exist_ok=True); ZIEL.write_bytes(struct.pack('<4sIIII', b'glTF', 2, 28 + len(j) + len(D), len(j), 0x4E4F534A) + j + struct.pack('<II', len(D), 0x004E4942) + bytes(D)); print(ZIEL.stat().st_size // 1000, 'KB')
