#!/usr/bin/env python3
"""Löst Räder, Lenkrad usw. aus einem gepackten GLB als eigene Teile mit Drehpunkt in der Mitte (nur Modelle ohne Knochen, nach modell-packen.py).
Aufruf: modell-teilen.py <modell.glb> [--zeige 'regex'] [--raeder 'reifen-regex@teile-regex' --vorn +z] [--loese 'name=regex[@x0,y0,z0,x1,y1,z1]' ...]
Räder: rad_vl, rad_vr, rad_hl, rad_hr. Name „weg“ löscht. Gelöst werden nur ganze zusammenhängende Stücke, die im Kasten (Meter, Modellraum) liegen."""
import argparse, json, pathlib, re, struct, subprocess, tempfile, numpy as np
from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
a = argparse.ArgumentParser(); a.add_argument('glb'); a.add_argument('--zeige'); a.add_argument('--raeder'); a.add_argument('--vorn', default='+z'); a.add_argument('--dreiecke', type=int, help='Netz auf so viele Dreiecke vereinfachen (braucht g++)'); a.add_argument('--loese', action='append', default=[]); a = a.parse_args()
f = pathlib.Path(a.glb); b = f.read_bytes(); n = struct.unpack('<I', b[12:16])[0]; g = json.loads(b[20:20 + n]); roh = bytearray(b[28 + n:]); acc, sichten = g['accessors'], g['bufferViews']
NK = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}; T = {5120: 'i1', 5121: 'u1', 5122: '<i2', 5123: '<u2', 5125: '<u4', 5126: '<f4'}
def lies(i): x = acc[i]; v = sichten[x['bufferView']]; w = np.dtype(T[x['componentType']]).itemsize * NK[x['type']]; q = v.get('byteStride', w); o = v.get('byteOffset', 0) + x.get('byteOffset', 0); return np.lib.stride_tricks.as_strided(np.frombuffer(bytes(roh[o:o + q * (x['count'] - 1) + w]), 'u1'), (x['count'], w), (q, 1)).copy().view(T[x['componentType']])
def schreib(d, alt=None, ziel=None):
    while len(roh) % 4: roh.append(0)
    w = d.dtype.itemsize * d.shape[1]; v = {'buffer': 0, 'byteOffset': len(roh)}; e = d.tobytes()
    if w % 4 and alt['type'] != 'SCALAR': p = 4 - w % 4; e = np.pad(np.frombuffer(e, 'u1').reshape(-1, w), ((0, 0), (0, p))).tobytes(); v['byteStride'] = w + p
    v['byteLength'] = len(e); roh.extend(e); sichten.append(v); x = {k: q for k, q in alt.items() if k in ('componentType', 'type', 'normalized')}; x |= {'bufferView': len(sichten) - 1, 'count': len(d)}
    if ziel == 'POSITION': x['min'] = d.min(0).tolist(); x['max'] = d.max(0).tolist()
    acc.append(x); return len(acc) - 1
def mat(x):
    if 'matrix' in x: return np.array(x['matrix'], float).reshape(4, 4).T
    M = np.eye(4); X, Y, Z, W = x.get('rotation', [0, 0, 0, 1]); M[:3, :3] = np.array([[1 - 2 * (Y * Y + Z * Z), 2 * (X * Y - Z * W), 2 * (X * Z + Y * W)], [2 * (X * Y + Z * W), 1 - 2 * (X * X + Z * Z), 2 * (Y * Z - X * W)], [2 * (X * Z - Y * W), 2 * (Y * Z + X * W), 1 - 2 * (X * X + Y * Y)]]) * np.array(x.get('scale', [1, 1, 1])); M[:3, 3] = x.get('translation', [0, 0, 0]); return M
eltern = {c: i for i, x in enumerate(g['nodes']) for c in x.get('children', [])}
def welt(i): M = mat(g['nodes'][i]); return welt(eltern[i]) @ M if i in eltern else M
stuecke = []  # je Netzteil: Punkte (Welt), Dreiecke, Stück-Nummer je Dreieck, Kästen je Stück
for i, x in enumerate(g['nodes']):
    if 'mesh' not in x or 'skin' in x: continue
    M = welt(i)
    for p in g['meshes'][x['mesh']]['primitives']:
        P = lies(p['attributes']['POSITION']).astype(float); I = lies(p['indices']).astype(np.int64).ravel() if 'indices' in p else np.arange(len(P)); I = I[:len(I) // 3 * 3].reshape(-1, 3); Q = P @ M[:3, :3].T + M[:3, 3]
        _, w = np.unique((Q * 1e4).round().astype(np.int64), axis=0, return_inverse=True); w = w.ravel(); J = w[I]; k = w.max() + 1
        c = connected_components(coo_matrix((np.ones(2 * len(J)), (np.r_[J[:, 0], J[:, 1]], np.r_[J[:, 1], J[:, 2]])), shape=(k, k)), directed=False)[1]; cv = c[w]; m = cv.max() + 1; lo = np.full((m, 3), np.inf); hi = -lo; np.minimum.at(lo, cv, Q); np.maximum.at(hi, cv, Q)
        stuecke.append(dict(node=i, name=x['name'], prim=p, Q=Q, I=I, c=cv[I[:, 0]], lo=lo, hi=hi, N=M[:3, :3]))
if a.zeige:
    for s in stuecke:
        if not re.search(a.zeige, s['name'], re.I): continue
        n = np.bincount(s['c'], minlength=len(s['lo'])); print('#', s['name'], len(s['I']), 'Dreiecke,', (n > 0).sum(), 'Stücke, Kasten', s['Q'].min(0).round(3), s['Q'].max(0).round(3))
        for k in np.argsort(-n)[:14]: print('  ', n[k], s['lo'][k].round(2), s['hi'][k].round(2))
    raise SystemExit
if a.dreiecke:
    with tempfile.TemporaryDirectory() as t:
        subprocess.run(['g++', '-O2', '-o', t + '/v', str(pathlib.Path(__file__).with_name('netz-vereinfachen.cpp'))], check=True); ort = []; dr = []; o = v = 0
        for s in stuecke: _, w = np.unique(np.c_[(s['Q'] * 1e5).round()].astype(np.int64), axis=0, return_inverse=True); w = w.ravel(); ort.append(w + o); o += w.max() + 1; dr.append(s['I'] + v); v += len(s['Q'])
        n = sum(map(len, dr)); e = struct.pack('<III', v, n, a.dreiecke) + np.concatenate([s['Q'] for s in stuecke]).astype('<f8').tobytes() + np.concatenate(ort).astype('<u4').tobytes() + np.concatenate(dr).astype('<u4').tobytes()
        D = np.frombuffer(subprocess.run([t + '/v'], input=e, stdout=subprocess.PIPE, check=True).stdout, '<u4')[1:].reshape(-1, 3); da = D[:, 0] != 0xffffffff; k = v = 0
        for s in stuecke: m = da[k:k + len(s['I'])]; s['I'], s['c'], k, v = D[k:k + len(s['I'])][m].astype(np.int64) - v, s['c'][m], k + len(s['I']), v + len(s['Q']); s['neu'] = True
        print('vereinfacht:', n, '->', da.sum())
auftrag = []
if a.raeder:
    r, t = a.raeder.split('@'); R = [s for s in stuecke if re.search(r, s['name'], re.I)]; lo = np.concatenate([s['lo'][np.unique(s['c'])] for s in R]); hi = np.concatenate([s['hi'][np.unique(s['c'])] for s in R]); alle = np.concatenate([s['Q'] for s in stuecke]); mitte = (alle.min(0) + alle.max(0)) / 2; mi = (lo + hi) / 2 - mitte; v = 'xyz'.index(a.vorn[1]); vz = 1 if a.vorn[0] == '+' else -1; q = 2 - v; links = vz if v == 2 else -vz
    for n, x, y in (('rad_vl', 1, 1), ('rad_vr', 1, -1), ('rad_hl', -1, 1), ('rad_hr', -1, -1)):
        k = (mi[:, v] * vz * x > 0) & (mi[:, q] * links * y > 0)
        if k.any(): auftrag.append((n, t, lo[k].min(0) - .015, hi[k].max(0) + .015))
for x in a.loese: n, _, r = x.partition('='); r, _, k = r.partition('@'); k = k or '-99,-99,-99,99,99,99'; k = np.array(list(map(float, k.split(',')))); auftrag.append((n, r, k[:3], k[3:]))
wurzel = g['scenes'][g.get('scene', 0)]['nodes']; neu = {}
for n, r, lo, hi in auftrag:
    treffer = []
    for s in stuecke:
        if not re.search(r, s['name'], re.I) or not len(s['I']): continue
        k = ((s['lo'] >= lo) & (s['hi'] <= hi)).all(1)[s['c']]
        if k.any(): treffer.append((s, s['I'][k])); s['I'], s['c'] = s['I'][~k], s['c'][~k]; s['neu'] = True
    if not treffer: print('nichts gefunden für', n); continue
    if n == 'weg': continue
    W = np.concatenate([s['Q'][I.ravel()] for s, I in treffer]); mitte = (W.min(0) + W.max(0)) / 2; prims = []
    gleich = {}  # gleiche Oberfläche = ein Netzstück, spart Zeichenaufrufe
    for s, I in treffer:
        u, J = np.unique(I, return_inverse=True); at = {}
        for k, v in s['prim']['attributes'].items():
            d = (s['Q'][u] - mitte).astype('<f4') if k == 'POSITION' else lies(v)[u]
            if k == 'NORMAL': d = d @ np.linalg.inv(s['N']); d = (d / np.maximum(1e-9, np.linalg.norm(d, axis=1, keepdims=True))).astype('<f4')
            at[k] = np.ascontiguousarray(d)
        gleich.setdefault((s['prim'].get('material'), tuple(sorted((k, acc[v]['componentType'], acc[v]['type']) for k, v in s['prim']['attributes'].items()))), []).append((s, at, J.ravel()))
    for (m, _), l in gleich.items():
        o = np.cumsum([0] + [len(at['POSITION']) for _, at, _ in l]); vor = l[0][0]['prim']['attributes']
        prims.append({'attributes': {k: schreib(np.concatenate([at[k] for _, at, _ in l]), acc[vor[k]], k) for k in vor}, 'indices': schreib(np.concatenate([J + v for (_, _, J), v in zip(l, o)]).reshape(-1, 1).astype('<u4'), {'componentType': 5125, 'type': 'SCALAR'}), **({'material': m} if m is not None else {})})
    g['meshes'].append({'name': n, 'primitives': prims}); g['nodes'].append({'name': n, 'mesh': len(g['meshes']) - 1, 'translation': mitte.tolist()}); wurzel.append(len(g['nodes']) - 1); neu[n] = sum(len(I) for _, I in treffer); print(n, neu[n], 'Dreiecke, Mitte', mitte.round(3), 'Größe', np.ptp(W, axis=0).round(3))
for s in stuecke:
    if not s.get('neu'): continue
    if len(s['I']):
        u, J = np.unique(s['I'], return_inverse=True); s['prim']['attributes'] = {k: schreib(np.ascontiguousarray(lies(v)[u]), acc[v], k) for k, v in s['prim']['attributes'].items()}; s['prim']['indices'] = schreib(J.reshape(-1, 1).astype('<u4'), {'componentType': 5125, 'type': 'SCALAR'})
    else: s['prim']['weg'] = True
for x in g['nodes']:
    if 'mesh' in x:
        m = g['meshes'][x['mesh']]; m['primitives'] = [p for p in m['primitives'] if 'weg' not in p]
        if not m['primitives']: del x['mesh']
leer = [i for i, m in enumerate(g['meshes']) if not m['primitives']]; um = {}; k = 0
for i, m in enumerate(g['meshes']):
    if i not in leer: um[i] = k; k += 1
g['meshes'] = [m for m in g['meshes'] if m['primitives']]
for x in g['nodes']:
    if 'mesh' in x: x['mesh'] = um[x['mesh']]
# Unbenutztes hinauswerfen
nutz = sorted({v for m in g['meshes'] for p in m['primitives'] for v in [*p['attributes'].values(), *([p['indices']] if 'indices' in p else [])]} | {v for x in g.get('animations', []) for s in x['samplers'] for v in (s['input'], s['output'])} | {s['inverseBindMatrices'] for s in g.get('skins', []) if 'inverseBindMatrices' in s}); an = {v: k for k, v in enumerate(nutz)}
for m in g['meshes']:
    for p in m['primitives']:
        p['attributes'] = {k: an[v] for k, v in p['attributes'].items()}
        if 'indices' in p: p['indices'] = an[p['indices']]
for x in g.get('animations', []):
    for s in x['samplers']: s['input'] = an[s['input']]; s['output'] = an[s['output']]
for s in g.get('skins', []):
    if 'inverseBindMatrices' in s: s['inverseBindMatrices'] = an[s['inverseBindMatrices']]
g['accessors'] = [acc[i] for i in nutz]; aus = bytearray(); sn = {}; neue = []
for x in [*g['accessors'], *g.get('images', [])]:
    if 'bufferView' not in x: continue
    o = x['bufferView']
    if o not in sn:
        v = dict(sichten[o]); e = roh[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']]
        while len(aus) % 4: aus.append(0)
        v['byteOffset'] = len(aus); aus += e; sn[o] = len(neue); neue.append(v)
    x['bufferView'] = sn[o]
while len(aus) % 4: aus.append(0)
g['bufferViews'] = neue; g['buffers'] = [{'byteLength': len(aus)}]; j = json.dumps(g, separators=(',', ':'), ensure_ascii=False).encode(); j += b' ' * (-len(j) % 4)
f.write_bytes(struct.pack('<III', 0x46546C67, 2, 28 + len(j) + len(aus)) + struct.pack('<II', len(j), 0x4E4F534A) + j + struct.pack('<II', len(aus), 0x4E4942) + aus)
h = f.with_name('herkunft.json')
if h.exists():
    d = json.loads(h.read_text()); d['mb'] = round(f.stat().st_size / 1e6, 1); d['teile'] = {x['name']: sum(g['accessors'][p['indices'] if 'indices' in p else p['attributes']['POSITION']]['count'] // 3 for p in g['meshes'][x['mesh']]['primitives']) for x in g['nodes'] if 'mesh' in x}
    d['dreiecke'] = sum(d['teile'].values())
    if a.dreiecke: d['geaendert'] += ', Dreiecke verringert'
    if auftrag and 'einzeln drehbar' not in d['geaendert']: d['geaendert'] += ', Teile gelöst und einzeln drehbar'
    h.write_text(json.dumps(d, ensure_ascii=False, indent=1) + '\n')
