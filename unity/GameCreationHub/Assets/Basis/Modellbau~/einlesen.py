"""Liest Modelle samt Bildkoordinaten und Bildern (.glb, .fbx) für veredeln.py, messen.py und zeig.py, auch alte Stände aus git (`git:HEAD`).
Achsen wie formen.py: x = links, y = hoch, z = vorn. Bildkoordinaten: v zählt nach oben."""
import io
import json
import os
import struct
import sys
import zlib
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import studio  # noqa: E402
from formen import Netz, lage  # noqa: E402

PLAETZE = lambda d: [Path(d), Path(os.environ.get('MODELL_SPIEL', '.')) / d, studio.ASSETS.parent / d, studio.WURZEL / d]


def finde(datei):
    """Pfad ab Spielordner, Unity-Projekt oder Repo"""
    p = next((p for p in PLAETZE(datei) if p.is_file()), None)
    if not p:
        sys.exit('Datei nicht gefunden: ' + str(datei))
    return p.resolve()


class Modell:
    """netze = [Netz]; bilder = {Stoff: {farbe, normal, mr, ao: (Nummer, Bytes), faktor, metall, rau}}; ohne_uv = Stoffe ohne Bildkoordinaten; haut = hat Knochen"""

    def __init__(self, name):
        self.name, self.netze, self.bilder, self.ohne_uv, self.haut = name, [], {}, set(), False


def lies(pfad, roh=None):
    p = Path(pfad)
    return _fbx(p) if p.suffix.lower() == '.fbx' else _glb(roh or p.read_bytes(), p.stem)


def _glb(b, name):
    if b[:4] != b'glTF':
        sys.exit(f'{name}: keine GLB-Datei')
    m, nj = Modell(name), struct.unpack('<I', b[12:16])[0]
    j = json.loads(b[20:20 + nj])
    start, sichten = 20 + nj + 8, j.get('bufferViews', [])

    def zahlen(i, k):
        a = j['accessors'][i]
        v = sichten[a['bufferView']]
        dt = np.dtype({5126: '<f4', 5125: '<u4', 5123: '<u2', 5121: 'u1', 5122: '<i2', 5120: 'i1'}[a['componentType']])
        o, n = start + v.get('byteOffset', 0) + a.get('byteOffset', 0), a['count']
        s = v.get('byteStride', k * dt.itemsize)
        r = np.frombuffer(b, np.uint8, (n - 1) * s + k * dt.itemsize, o)
        r = r[np.arange(n)[:, None] * s + np.arange(k * dt.itemsize)[None]].copy().view(dt).reshape(n, k)
        return r / np.iinfo(dt).max if a.get('normalized') else r

    def bild(t):
        if not t:
            return None
        i = j['textures'][t['index']].get('source')
        if i is None or 'bufferView' not in j['images'][i]:
            return None
        v = sichten[j['images'][i]['bufferView']]
        o = start + v.get('byteOffset', 0)
        return i, b[o:o + v['byteLength']]

    for k in j.get('materials', []):
        q = k.get('pbrMetallicRoughness', {})
        m.bilder[k.get('name', 'fehlt')] = dict(
            farbe=bild(q.get('baseColorTexture')), normal=bild(k.get('normalTexture')), mr=bild(q.get('metallicRoughnessTexture')), ao=bild(k.get('occlusionTexture')),
            faktor=q.get('baseColorFactor'), metall=q.get('metallicFactor', 1), rau=q.get('roughnessFactor', 1))
    m.haut = bool(j.get('skins'))

    def knoten(i, M):
        k, L = j['nodes'][i], np.eye(4)
        if 'matrix' in k:
            L = np.array(k['matrix'], float).reshape(4, 4).T
        else:
            x, y, z, w = k.get('rotation', (0, 0, 0, 1))
            R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                          [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                          [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
            L = lage(k.get('translation', (0, 0, 0)), R, k.get('scale', (1, 1, 1)))
        M = M @ L
        if 'mesh' in k:
            n = Netz(k.get('name') or f'teil_{i}', M[:3, 3])
            for q in j['meshes'][k['mesh']]['primitives']:
                mat = j['materials'][q['material']].get('name', 'fehlt') if 'material' in q else 'fehlt'
                P = zahlen(q['attributes']['POSITION'], 3).astype(float) @ M[:3, :3].T + M[:3, 3]
                I = zahlen(q['indices'], 1).reshape(-1, 3).astype(int) if 'indices' in q else np.arange(len(P)).reshape(-1, 3)
                if np.linalg.det(M[:3, :3]) < 0:
                    I = I[:, ::-1]
                if 'NORMAL' in q['attributes']:
                    N = zahlen(q['attributes']['NORMAL'], 3).astype(float) @ np.linalg.inv(M[:3, :3])
                else:
                    N = np.zeros_like(P)
                    np.add.at(N, I.reshape(-1), np.repeat(np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]), 3, 0))
                N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
                if 'TEXCOORD_0' in q['attributes']:
                    U = zahlen(q['attributes']['TEXCOORD_0'], 2).astype(float)
                    U = np.c_[U[:, 0], 1 - U[:, 1]]
                else:
                    U = np.zeros((len(P), 2))
                    m.ohne_uv.add(mat)
                n.teile.setdefault(mat, []).append((P, N, U, I))
            m.netze.append(n)
        for c in k.get('children', []):
            knoten(c, M)

    for i in j['scenes'][j.get('scene', 0)]['nodes']:
        knoten(i, np.eye(4))
    return m


def _fbx(p):
    """Über Blender; Bilder stecken bei uns nie in der .fbx"""
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(p))
    m = Modell(p.stem)
    for o in bpy.context.scene.objects:
        if o.type == 'MESH':
            m.netze.append(aus_blender(o, m.ohne_uv))
    return m


ACHSEN = np.array([[1., 0, 0], [0, 0, 1], [0, -1, 0]])  # Blender → glTF


def aus_blender(o, ohne_uv=None):
    d, A = o.data, ACHSEN @ np.array(o.matrix_world)[:3, :3]
    d.calc_loop_triangles()
    hol = lambda c, f, k, t=float: (lambda a: (c.foreach_get(f, a), a.reshape(-1, k) if k > 1 else a)[1])(np.empty(len(c) * k, t))
    P = hol(d.vertices, 'co', 3) @ A.T + ACHSEN @ np.array(o.matrix_world.translation)
    N = hol(d.corner_normals, 'vector', 3) @ np.linalg.inv(A)
    N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
    U = hol(d.uv_layers.active.data, 'uv', 2) if d.uv_layers.active else np.zeros((len(d.loops), 2))
    L, I, K = hol(d.loops, 'vertex_index', 1, int), hol(d.loop_triangles, 'loops', 3, int), hol(d.loop_triangles, 'material_index', 1, int)
    if np.linalg.det(A) < 0:
        I = I[:, ::-1]
    n = Netz(o.name, ACHSEN @ np.array(o.matrix_world.translation))
    for k in np.unique(K):
        mat = d.materials[k].name if k < len(d.materials) and d.materials[k] else 'fehlt'
        e, i = np.unique(I[K == k], return_inverse=True)
        n.teile.setdefault(mat, []).append((P[L[e]], N[e], U[e], i.reshape(-1, 3)))
        if ohne_uv is not None and not d.uv_layers.active:
            ohne_uv.add(mat)
    return n


def dreiecke(netze):
    """Alles in einem Feld → P, N, U je Ecke (t, 3, k), Teilnummer, Stoffnummer, Stoffnamen"""
    P, N, U, T, S, namen = [], [], [], [], [], []
    for t, n in enumerate(netze):
        for mat, teile in n.teile.items():
            if mat not in namen:
                namen.append(mat)
            for p, q, u, i in teile:
                i = np.asarray(i, int).reshape(-1, 3)
                P.append(np.asarray(p, float)[i]), N.append(np.asarray(q, float)[i]), U.append(np.asarray(u, float)[i])
                T.append(np.full(len(i), t)), S.append(np.full(len(i), namen.index(mat)))
    return (*map(np.concatenate, (P, N, U, T, S)), namen)


def verschweisst(P):
    """Gleiche Orte → gleiche Nummer. P (t, 3, 3) → Nummern (t, 3), Orte"""
    g = max(1e-5, np.ptp(P.reshape(-1, 3), 0).max() * 2e-6)
    _, erst, nr = np.unique(np.round(P.reshape(-1, 3) / g).astype(np.int64), axis=0, return_index=True, return_inverse=True)
    return nr.reshape(-1, 3), P.reshape(-1, 3)[erst]


# ---------- Bilder zu einem Modell ----------
ENDEN = dict(farbe=('farbe', 'diff', 'albedo'), normal=('normal', 'nor_gl'), maske=('maske',), arm=('arm',))


def bilder_zu(anfang):
    """„Texturen/pickup“ → {farbe, normal, maske oder arm: Pfad}, mit oder ohne _1k/_2k/_4k"""
    aus = {}
    for d in PLAETZE(anfang):
        if d.parent.is_dir():
            da = sorted(f for f in d.parent.iterdir() if f.name.startswith(d.name + '_') and f.suffix.lower() in ('.png', '.jpg'))
            for art, enden in ENDEN.items():
                f = next((f for e in enden for f in da if f.stem[len(d.name) + 1:] in (e, e + '_1k', e + '_2k', e + '_4k')), None)
                if f:
                    aus[art] = f
        if aus:
            return aus
    sys.exit(f'Keine Bilder gefunden: {anfang}_farbe.png (auch _normal, _maske, _nor_gl, _arm)')


def bilder_wahl(text, stoffe):
    """--bilder „Texturen/pickup“ (für alle) oder „lack=Texturen/a,gummi=Texturen/b“ → {Stoff: {…}}"""
    aus = {}
    for t in (text or '').split(','):
        if '=' in t:
            k, v = t.split('=', 1)
            aus[k.strip()] = bilder_zu(v.strip())
        elif t.strip():
            b = bilder_zu(t.strip())
            aus.update({s: b for s in stoffe if s not in aus})
    return aus


# ---------- git ohne das Programm git (Modell-Skripte dürfen keins starten) ----------
def _gitordner(pfad):
    for d in Path(pfad).resolve().parents:
        g = d / '.git'
        if g.is_dir():
            return d, g, g
        if g.is_file():  # Arbeitsordner (worktree)
            e = (d / g.read_text().split(':', 1)[1].strip()).resolve()
            c = e / 'commondir'
            return d, e, (e / c.read_text().strip()).resolve() if c.exists() else e
    sys.exit('Kein git-Ordner über ' + str(pfad))


def _packung(f, o, hol):
    """Ein Eintrag aus einer .pack-Datei, Deltas aufgelöst"""
    f.seek(o)
    c = f.read(1)[0]
    art = c >> 4 & 7
    while c & 128:
        c = f.read(1)[0]
    grund = None
    if art == 6:
        c = f.read(1)[0]
        z = c & 127
        while c & 128:
            c = f.read(1)[0]
            z = (z + 1 << 7) | c & 127
        hier = f.tell()
        grund = _packung(f, o - z, hol)
        f.seek(hier)
    elif art == 7:
        h = f.read(20).hex()
        hier = f.tell()
        grund = hol(h)
        f.seek(hier)
    d, teile = zlib.decompressobj(), []
    while not d.eof:
        b = f.read(1 << 16)
        if not b:
            break
        teile.append(d.decompress(b))
    b = b''.join(teile)
    if grund is None:
        return b
    p = 0
    for _ in range(2):  # Längen von Quelle und Ziel
        while b[p] & 128:
            p += 1
        p += 1
    aus = bytearray()
    while p < len(b):
        c = b[p]
        p += 1
        if c & 128:
            a = n = 0
            for k in range(4):
                if c >> k & 1:
                    a |= b[p] << 8 * k
                    p += 1
            for k in range(3):
                if c >> 4 + k & 1:
                    n |= b[p] << 8 * k
                    p += 1
            aus += grund[a:a + (n or 0x10000)]
        else:
            aus += b[p:p + c]
            p += c
    return bytes(aus)


def aus_git(pfad, stand='HEAD'):
    """Inhalt der Datei in einem Commit (HEAD, Zweig oder volle Nummer)"""
    wurzel, eigen, gemein = _gitordner(pfad)

    def hol(h):
        f = gemein / 'objects' / h[:2] / h[2:]
        if f.exists():
            return zlib.decompress(f.read_bytes()).split(b'\0', 1)[1]
        k = bytes.fromhex(h)
        for idx in (gemein / 'objects/pack').glob('*.idx'):
            b = np.memmap(idx, np.uint8, 'r')
            fan = np.frombuffer(b[8:8 + 1024].tobytes(), '>u4')
            n, a, e = int(fan[255]), int(fan[k[0] - 1]) if k[0] else 0, int(fan[k[0]])
            namen = b[1032 + a * 20:1032 + e * 20].tobytes()
            i = next((i for i in range(e - a) if namen[i * 20:i * 20 + 20] == k), None)
            if i is None:
                continue
            i += a
            o = struct.unpack('>I', b[1032 + n * 24 + i * 4:][:4].tobytes())[0]
            if o >> 31:
                o = struct.unpack('>Q', b[1032 + n * 28 + (o & 0x7fffffff) * 8:][:8].tobytes())[0]
            with open(idx.with_suffix('.pack'), 'rb') as g:
                return _packung(g, o, hol)
        sys.exit(f'Stand {stand}: Objekt {h[:10]} liegt nicht auf diesem Rechner')

    def nummer(r, tief=0):
        if len(r) == 40 and all(c in '0123456789abcdef' for c in r):
            return r
        for d in (eigen, gemein):
            for q in (r, 'refs/heads/' + r, 'refs/remotes/' + r, 'refs/tags/' + r):
                if (d / q).is_file():
                    t = (d / q).read_text().strip()
                    return nummer(t[5:] if t.startswith('ref: ') else t, tief + 1)
        gepackt = gemein / 'packed-refs'
        for z in gepackt.read_text().splitlines() if gepackt.exists() else ():
            if z[41:] in (r, 'refs/heads/' + r, 'refs/remotes/' + r, 'refs/tags/' + r):
                return z[:40]
        sys.exit('Diesen git-Stand gibt es hier nicht: ' + r)

    b = hol(nummer(stand))
    if b.startswith(b'object '):  # beschriftete Marke
        b = hol(b[7:47].decode())
    h = b.split(b'\n', 1)[0][5:].decode()
    for teil in Path(pfad).resolve().relative_to(wurzel).parts:
        b, h = hol(h), None
        while b:
            kopf, rest = b.split(b'\0', 1)
            if kopf.split(b' ', 1)[1].decode() == teil:
                h = rest[:20].hex()
                break
            b = rest[20:]
        if not h:
            raise FileNotFoundError(f'{pfad} gibt es im Stand {stand} nicht')
    return hol(h)


def bild_auf(b):
    from PIL import Image
    return Image.open(io.BytesIO(b) if isinstance(b, bytes) else b)
