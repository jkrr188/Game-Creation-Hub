"""Modul: Fernstufen rechnen, fertige .glb lesen und schreiben
Vereinfacht jedes Netz und schreibt <name>_0, _1, _2 zurück, Gewichte, UV und Normalen bleiben. Die Bau-Skripte rufen es von selbst auf.
stufen.py <datei.glb ab Basis/Figuren> <d0> <d1> <d2>   Dreiecke je Stufe, für Waffen als Anteil 0…1; --neu rechnet die Stufen einer fertigen Datei aus Stufe 0 neu"""
import json
import struct
import sys

import numpy as np

KOMP = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
ART = {5126: '<f4', 5125: '<u4', 5123: '<u2', 5121: 'u1'}


class Datei:
    """Eine GLB ohne Umwege: Kopf als j, Felder mit lies(i); neue Felder mit lege() und dann schreibe()"""

    def __init__(self, pfad):
        b = open(pfad, 'rb').read()
        n = struct.unpack('<I', b[12:16])[0]
        self.pfad, self.j, self.bin = pfad, json.loads(b[20:20 + n]), b[28 + n:]
        self.alt, self.sicht = self.j['accessors'], self.j['bufferViews']
        self.neu, self.neusicht, self.aus = [], [], bytearray()

    def lies(self, i):
        a = self.alt[i]
        v, k = self.sicht[a['bufferView']], KOMP[a['type']]
        d = np.frombuffer(self.bin, ART[a['componentType']], a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0))
        return d.copy() if k == 1 else d.reshape(-1, k).copy()

    def lege(self, a, typ, grenzen=False):
        a = np.ascontiguousarray(a)
        self.neusicht.append(dict(buffer=0, byteOffset=len(self.aus), byteLength=a.nbytes))
        x = dict(bufferView=len(self.neusicht) - 1, componentType={'f4': 5126, 'u2': 5123, 'u4': 5125, 'u1': 5121}[a.dtype.str[1:]], count=len(a), type=typ)
        if grenzen:
            x['min'], x['max'] = a.min(0).tolist(), a.max(0).tolist()
        self.neu.append(x)
        self.aus += a.tobytes() + b'\0' * (-a.nbytes % 4)
        return len(self.neu) - 1

    def teil(self, prim):
        """Ein Teilnetz → dict P, N, U, J, W (J, W nur mit Knochen) und I (Dreiecke)"""
        a = prim['attributes']
        t = {k: self.lies(a[n]) for k, n in (('P', 'POSITION'), ('N', 'NORMAL'), ('U', 'TEXCOORD_0'), ('J', 'JOINTS_0'), ('W', 'WEIGHTS_0')) if n in a}
        t['I'] = self.lies(prim['indices']).astype(np.int64).reshape(-1, 3)
        return t

    def lege_teil(self, t, material):
        a = dict(POSITION=self.lege(t['P'].astype('<f4'), 'VEC3', True), NORMAL=self.lege(t['N'].astype('<f4'), 'VEC3'), TEXCOORD_0=self.lege(t['U'].astype('<f4'), 'VEC2'))
        if 'J' in t:
            a.update(JOINTS_0=self.lege(t['J'].astype('<u2'), 'VEC4'), WEIGHTS_0=self.lege(t['W'].astype('<f4'), 'VEC4'))
        return dict(attributes=a, indices=self.lege(t['I'].astype('<u2' if len(t['P']) < 65535 else '<u4').ravel(), 'SCALAR'), material=material)

    def schreibe(self, pfad=None):
        for s in self.j.get('skins', []):
            s['inverseBindMatrices'] = self.lege(self.lies(s['inverseBindMatrices']), 'MAT4')
        self.j.update(accessors=self.neu, bufferViews=self.neusicht, buffers=[dict(byteLength=len(self.aus))])
        t = json.dumps(self.j, separators=(',', ':')).encode()
        t += b' ' * (-len(t) % 4)
        with open(pfad or self.pfad, 'wb') as f:
            f.write(struct.pack('<III', 0x46546C67, 2, 28 + len(t) + len(self.aus)) + struct.pack('<II', len(t), 0x4E4F534A) + t + struct.pack('<II', len(self.aus), 0x004E4942) + self.aus)


def dehne(P, W, mal, mitten=None, zurueck=False):
    """Körperteile um ihre Mitte vergrößern (oder zurück): Wer größer ist, behält beim Vereinfachen mehr Dreiecke. mal = Knochen → Faktor"""
    if mitten is None:
        mitten = {b: P[W[:, b] > .5].mean(0) for b in mal if b < W.shape[1] and (W[:, b] > .5).any()}
    k = sum(W[:, b:b + 1] * (mal[b] - 1) for b in mitten)
    v = sum(W[:, b:b + 1] * (mal[b] - 1) * m for b, m in mitten.items())
    return ((P + v) / (1 + k) if zurueck else P + P * k - v), mitten


def kleiner(t, soll, mal=None):
    """Wie zieh(). Kommt Blender nicht bis soll, hat es große Flächen schon zerdrückt: dann mit höherem Ziel neu"""
    while True:
        k = zieh(t, soll, mal)
        if len(k['I']) <= soll:
            return k
        soll = int(soll * 1.2) + 1


def zieh(t, soll, mal=None):
    """Netz auf höchstens soll Dreiecke bringen (Blender, Kanten zusammenziehen). UV-Nähte und offene Ränder halten. mal = siehe dehne"""
    import bpy
    I = t['I']
    if len(I) <= soll:
        return t
    # gleiche Orte verbinden, UV und Normalen hängen an den Dreiecksecken
    _, eins, zu = np.unique(np.round(t['P'] * 2e5).astype(np.int64), axis=0, return_index=True, return_inverse=True)
    zu = zu.ravel()
    F = zu[I]
    gut = (F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])
    F, I = F[gut], I[gut]
    E = I.ravel()
    knochen, ort = int(t['J'].max()) + 1 if 'J' in t else 0, t['P'][eins].astype(float)
    if knochen:
        W = np.zeros((len(t['P']), knochen))
        np.add.at(W, (np.arange(len(W))[:, None], t['J'].astype(int)), t['W'])
        W = W[eins]
    if mal:
        ort, mitten = dehne(ort, W, mal)
    me = bpy.data.meshes.new('n')
    me.from_pydata(ort.tolist(), [], F.tolist())
    for name, w in (('uv', t['U']), ('n1', t['N'][:, :2]), ('n2', np.c_[t['N'][:, 2], t['N'][:, 2] * 0])):
        me.uv_layers.new(name=name).data.foreach_set('uv', w[E].astype('f4').ravel())
    o = bpy.data.objects.new('n', me)
    bpy.context.scene.collection.objects.link(o)
    if knochen:
        for b in range(knochen):
            g = o.vertex_groups.new(name=f'k{b}')
            for w in np.unique(np.round(W[:, b], 3)):
                if w > 0:
                    g.add(np.nonzero(np.round(W[:, b], 3) == w)[0].tolist(), float(w), 'REPLACE')
    m = o.modifiers.new('d', 'DECIMATE')
    m.ratio, m.use_collapse_triangulate = min(1, soll / len(F)), True
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    q = e.to_mesh()
    n, k = len(q.vertices), len(q.loops)
    P, L = np.empty(n * 3, 'f4'), np.empty(k, 'i4')
    q.vertices.foreach_get('co', P), q.loops.foreach_get('vertex_index', L)
    P = P.reshape(-1, 3)

    def uv(name):
        a = np.empty(k * 2, 'f4')
        q.uv_layers[name].data.foreach_get('uv', a)
        return a.reshape(-1, 2)
    U, N = uv('uv'), np.c_[uv('n1'), uv('n2')[:, 0]]
    N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
    aus = {}
    if knochen:
        W = np.zeros((n, knochen))
        for i, v in enumerate(q.vertices):
            for g in v.groups:
                if g.group < knochen:
                    W[i, g.group] = g.weight
        if mal:
            P = dehne(P, W, mal, mitten, True)[0]
        J = np.argsort(-W, 1)[:, :4]
        w = np.take_along_axis(W, J, 1)
        w[w < .02] = 0
        aus = dict(J=np.where(w > 0, J, 0), W=w / np.maximum(w.sum(1, keepdims=True), 1e-9))
    e.to_mesh_clear()
    bpy.data.objects.remove(o), bpy.data.meshes.remove(me)
    _, eins, zu = np.unique(np.c_[L, np.round(U * 16384), np.round(N * 64)].astype(np.int64), axis=0, return_index=True, return_inverse=True)
    v = L[eins]
    return dict(P=P[v], N=N[eins], U=U[eins], I=zu.reshape(-1, 3), **{a: b[v] for a, b in aus.items()})


def vereinfache(pfad, ziele, neu=False):
    """Teilnetze mit Stoff „…fest“ kommen nur in die Fernstufen, „koerper“/„haar“ daneben nur in die Nahstufe (zivil.py)"""
    d = Datei(pfad)
    j = d.j
    fertig = any(m['name'].endswith('_1') for m in j['meshes'])
    if fertig and not neu:
        return print('hat schon Stufen:', pfad)
    if fertig:  # nur Stufe 0 behalten, sie bleibt Bit für Bit gleich
        weg = {i for i, k in enumerate(j['nodes']) if k['name'][-2:] in ('_1', '_2') and 'mesh' in k}
        stand = [i for i in range(len(j['nodes'])) if i not in weg]
        um = {a: b for b, a in enumerate(stand)}
        for k in j['nodes'] + j['scenes']:
            for n in ('children', 'nodes'):
                if n in k:
                    k[n] = [um[x] for x in k[n] if x in um]
        for s in j.get('skins', []):
            s['joints'], s['skeleton'] = [um[x] for x in s['joints']], um[s['skeleton']]
        j['nodes'] = [j['nodes'][i] for i in stand]
        netze = [j['meshes'][k['mesh']] for k in j['nodes'] if 'mesh' in k]
        for i, k in enumerate(k for k in j['nodes'] if 'mesh' in k):
            k['mesh'] = i
        j['meshes'] = netze
    netze, n = [], len(ziele)
    for m in j['meshes']:
        name = m['name'][:-2] if m['name'].endswith('_0') else m['name']
        stoff = [j['materials'][p['material']]['name'] for p in m['primitives']]
        teile = [d.teil(p) for p in m['primitives']]
        leute, zahlen = 'koerperfest' in stoff, []
        for s, z in enumerate(ziele):
            dran = [i for i in range(len(teile)) if not leute or (s > 0) == stoff[i].endswith('fest')]
            menge, prim, summe = sum(len(teile[i]['I']) for i in dran), [], 0
            for i in dran:
                t = teile[i]
                anteil = 1 if fertig and s == 0 else min(1, z / menge if z > 1 else z)
                # Leute in der Ferne: Kopf (4) bleibt am längsten glatt, Hände (8, 12) zählen weniger
                t = kleiner(t, max(12, int(len(t['I']) * anteil)), {4: 2.2, 8: .6, 12: .6} if leute and s else None)
                prim.append(d.lege_teil(t, m['primitives'][i]['material']))
                summe += len(t['I'])
            netze.append(dict(name=f'{name}_{s}', primitives=prim))
            zahlen.append(summe)
        print(name, sum(len(t['I']) for t in teile), '→', ' / '.join(map(str, zahlen)))
    for k in [k for k in j['nodes'] if 'mesh' in k]:
        i, name = k['mesh'] * n, k['name'][:-2] if k['name'].endswith('_0') else k['name']
        k['mesh'], k['name'] = i, name + '_0' if 'skin' in k else name
        for s in range(1, n):
            q = dict(name=f'{name}_{s}', mesh=i + s)
            if 'skin' in k:
                q['skin'] = k['skin']
                j['scenes'][0]['nodes'].append(len(j['nodes']))
            else:
                k.setdefault('children', []).append(len(j['nodes']))
            j['nodes'].append(q)
    j['meshes'] = netze
    d.schreibe()


if __name__ == '__main__':
    a = [x for x in sys.argv[1:] if not x.startswith('--')]
    vereinfache(a[0], [float(x) for x in a[1:]], '--neu' in sys.argv)
