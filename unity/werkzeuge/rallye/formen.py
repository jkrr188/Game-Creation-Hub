"""Kleiner Netz-Baukasten für rallye-auto.py: Rohre, Lofts, Drehteile, runde Kästen, dazu GLB lesen und schreiben.
Achsen wie glTF: x = links, y = hoch, z = vorn (Meter). Assets/Basis/Editor/Glb.cs spiegelt x beim Einlesen."""
import json
import struct

import numpy as np

V = lambda *a: np.array(a, float)


class Netz:
    """Dreiecke je Material; Normalen entstehen am Ende aus den Flächen (Kanten über `kante` Grad bleiben hart)."""

    def __init__(self, name, ort=(0, 0, 0)):
        self.name, self.ort, self.teile = name, V(*ort), {}
        self.M = np.eye(4)

    def tri(self, mat, P, I, N=None, U=None, kante=38):
        P = np.asarray(P, float) @ self.M[:3, :3].T + self.M[:3, 3]
        I = np.asarray(I, int).reshape(-1, 3)
        if np.linalg.det(self.M[:3, :3]) < 0:
            I = I[:, ::-1]
        if N is not None:
            N = np.asarray(N, float) @ np.linalg.inv(self.M[:3, :3])
        p, n, i = (P, N, I) if N is not None else glaette(P, I, kante)
        if U is None or len(U) != len(p):
            U = kasten_uv(p, n)
        self.teile.setdefault(mat, []).append((p, n, np.asarray(U, float), i))

    def mit(self, M):
        return _Lage(self, M)

    def zahl(self):
        return sum(len(i) for t in self.teile.values() for *_, i in t)

    # ---------- Formen ----------
    def gitter(self, mat, R, zu_u=False, zu_v=False, kante=38):
        """R[j][i] = Punkte, j entlang, i rundum"""
        R = np.asarray(R, float)
        m, n = R.shape[:2]
        P, I = R.reshape(-1, 3), []
        for j in range(m if zu_v else m - 1):
            for i in range(n if zu_u else n - 1):
                a, b = j * n + i, j * n + (i + 1) % n
                c, d = ((j + 1) % m) * n + i, ((j + 1) % m) * n + (i + 1) % n
                I += [(a, b, c), (b, d, c)]
        self.tri(mat, P, I, kante=kante)

    def loft(self, mat, ringe, deckel=True, kante=50):
        """Ringe mit gleich vielen Punkten, gegen den Uhrzeigersinn um die Laufrichtung"""
        R = np.asarray(ringe, float)
        self.gitter(mat, R, zu_u=True, kante=kante)
        if deckel:
            for r, um in ((R[0], True), (R[-1], False)):
                n = len(r)
                P = np.vstack([r, r.mean(0)])
                self.tri(mat, P, [((i + 1) % n, i, n) if um else (i, (i + 1) % n, n) for i in range(n)], kante=20)

    def rohr(self, mat, punkte, r, n=10, deckel=True, rund=0.0):
        """Rohr durch Punkte; rund = Biegeradius an den Ecken; r = Zahl oder Liste je Punkt"""
        p = [V(*q) for q in punkte]
        r = [r] * len(p) if np.isscalar(r) else list(r)
        if rund > 0:
            q, s = [p[0]], [r[0]]
            for i in range(1, len(p) - 1):
                a, b = p[i - 1] - p[i], p[i + 1] - p[i]
                k = min(rund, np.linalg.norm(a) * 0.45, np.linalg.norm(b) * 0.45)
                a, b = p[i] + a / np.linalg.norm(a) * k, p[i] + b / np.linalg.norm(b) * k
                for t in np.linspace(0, 1, 6):
                    q.append((1 - t) ** 2 * a + 2 * t * (1 - t) * p[i] + t * t * b)
                    s.append(r[i])
            p, r = q + [p[-1]], s + [r[-1]]
        R, quer = [], None
        for i in range(len(p)):
            d = einheit(p[min(i + 1, len(p) - 1)] - p[max(i - 1, 0)])
            if quer is None:
                quer = einheit(np.cross(d, V(0, 1, 0) if abs(d[1]) < 0.9 else V(1, 0, 0)))
            quer = einheit(quer - d * (quer @ d))
            h = np.cross(d, quer)
            w = np.arange(n) * 2 * np.pi / n
            R.append(p[i] + r[i] * (np.cos(w)[:, None] * quer + np.sin(w)[:, None] * h))
        self.loft(mat, R, deckel)

    def kasten(self, mat, m, g, f=0.006, dreh=None, n=3):
        """Kasten mit runden Kanten (Radius f). dreh = 3×3"""
        m, h = V(*m), V(*g) / 2
        f = min(f, h.min() * 0.95)
        D = np.eye(3) if dreh is None else dreh
        ringe = []
        prof = [(0, 1)] if f <= 0 else [(np.sin(t), np.cos(t)) for t in np.linspace(0, np.pi / 2, n + 1)]
        for vz in (-1, 1):
            lagen = [(vz * (h[1] - f + f * s), f * c) for s, c in prof]
            for y, a in lagen if vz > 0 else lagen[::-1]:
                ring = []
                for sx, sz, w0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
                    for t in np.linspace(0, np.pi / 2, n + 1):
                        w = np.radians(w0) + t
                        ring.append((sx * (h[0] - f) + a * np.cos(w), y, sz * (h[2] - f) + a * np.sin(w)))
                ringe.append(ring)
        R = np.asarray(ringe)[:, ::-1] @ D.T + m
        self.loft(mat, R, True, 40)

    def drehteil(self, mat, profil, ort, achse, n=32, kante=38, von=0, bis=360):
        """Profil [(entlang Achse, Radius)] um die Achse gedreht"""
        a = einheit(V(*achse))
        s = einheit(np.cross(a, V(0, 1, 0) if abs(a[1]) < 0.9 else V(1, 0, 0)))
        t = np.cross(a, s)
        w = np.radians(np.linspace(von, bis, n + 1))
        w = w[:-1] if bis - von == 360 else w
        R = [V(*ort) + a * l + r * (np.cos(w)[:, None] * s + np.sin(w)[:, None] * t) for l, r in profil]
        self.gitter(mat, R, zu_u=bis - von == 360, kante=kante)

    def profil(self, mat, zy, x0, x1, f=0.012, kante=30):
        """Seitenprofil (z, y), über die Breite gezogen, mit Fase"""
        import trimesh
        from shapely.geometry import Polygon

        zy = np.asarray(zy, float)
        g = Polygon(zy)
        if g.exterior.is_ccw:
            zy = zy[::-1]
        innen = np.asarray(g.buffer(-f, join_style=2).exterior.coords)[:-1] if f else zy
        if len(innen) != len(zy):
            innen, f = zy, 0
        else:
            k = np.argmin(((innen - zy[0]) ** 2).sum(1))
            innen = np.roll(innen, -k, 0)
            if ((innen[1] - zy[1]) ** 2).sum() > ((innen[-1] - zy[1]) ** 2).sum():
                innen = np.roll(innen[::-1], 1, 0)
        R = [[(x, y, z) for z, y in q] for x, q in ((x0, innen), (x0 + f, zy), (x1 - f, zy), (x1, innen))]
        self.gitter(mat, R, zu_u=True, kante=kante)
        v, i = trimesh.creation.triangulate_polygon(Polygon(innen), engine='earcut')
        for x, s in ((x0, -1), (x1, 1)):
            P = np.c_[np.full(len(v), x), v[:, 1], v[:, 0]]
            t = i[0]
            nx = np.cross(P[t[1]] - P[t[0]], P[t[2]] - P[t[0]])[0]
            self.tri(mat, P, i if nx * s > 0 else i[:, ::-1], kante=20)


class _Lage:
    def __init__(self, n, M):
        self.n, self.M = n, M

    def __enter__(self):
        self.alt = self.n.M
        self.n.M = self.alt @ self.M
        return self.n

    def __exit__(self, *a):
        self.n.M = self.alt


def einheit(v):
    return v / (np.linalg.norm(v) + 1e-12)


def dreh(x=0, y=0, z=0):
    x, y, z = np.radians([x, y, z])
    X = np.array([[1, 0, 0], [0, np.cos(x), -np.sin(x)], [0, np.sin(x), np.cos(x)]])
    Y = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]])
    Z = np.array([[np.cos(z), -np.sin(z), 0], [np.sin(z), np.cos(z), 0], [0, 0, 1]])
    return Y @ X @ Z


def lage(ort=(0, 0, 0), R=None, skala=(1, 1, 1)):
    M = np.eye(4)
    M[:3, :3] = (np.eye(3) if R is None else R) @ np.diag(skala)
    M[:3, 3] = ort
    return M


def kasten_uv(p, n):
    a = np.abs(n)
    oben, seite = a[:, 1] > 0.7, a[:, 0] >= a[:, 2]
    return np.where(oben[:, None], p[:, [0, 2]], np.where(seite[:, None], p[:, [2, 1]], p[:, [0, 1]]))


def glaette(P, I, kante):
    F = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
    gut = np.linalg.norm(F, axis=1) > 1e-12
    I, F = I[gut], F[gut]
    E = F / np.linalg.norm(F, axis=1, keepdims=True)
    _, nr = np.unique(np.round(P * 20000).astype(np.int64), axis=0, return_inverse=True)
    nr = nr.reshape(-1)
    ecke, seite = nr[I].reshape(-1), np.repeat(np.arange(len(I)), 3)
    ord_ = np.argsort(ecke, kind='stable')
    grenzen = np.flatnonzero(np.diff(ecke[ord_])) + 1
    N = np.zeros((len(ecke), 3))
    c = np.cos(np.radians(kante))
    for g in np.split(ord_, grenzen):
        f = seite[g]
        w = (E[f] @ E[f].T) > c
        N[g] = w @ F[f]
    N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-20
    schl = np.c_[I.reshape(-1), np.round(N * 500).astype(int)]
    _, erst, neu = np.unique(schl, axis=0, return_index=True, return_inverse=True)
    return P[I.reshape(-1)[erst]], N[erst], neu.reshape(-1, 3)


def glb_lesen(p):
    """[(Knoten, Material, Punkte, Normalen, Dreiecke)] in Weltachsen"""
    b = open(p, 'rb').read()
    nj = struct.unpack('<I', b[12:16])[0]
    j = json.loads(b[20:20 + nj])
    start = 20 + nj + 8

    def zahlen(i, k):
        a = j['accessors'][i]
        v = j['bufferViews'][a['bufferView']]
        dt = np.dtype({5126: '<f4', 5125: '<u4', 5123: '<u2', 5121: 'u1'}[a['componentType']])
        o, s, n = start + v.get('byteOffset', 0) + a.get('byteOffset', 0), v.get('byteStride', k * dt.itemsize), a['count']
        r = np.frombuffer(b, np.uint8, (n - 1) * s + k * dt.itemsize, o)
        return r[np.arange(n)[:, None] * s + np.arange(k * dt.itemsize)[None]].copy().view(dt).reshape(n, k)

    out = []

    def knoten(i, M):
        k, L = j['nodes'][i], np.eye(4)
        if 'matrix' in k:
            L = np.array(k['matrix']).reshape(4, 4).T
        else:
            x, y, z, w = k.get('rotation', (0, 0, 0, 1))
            R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                          [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                          [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
            L = lage(k.get('translation', (0, 0, 0)), R, k.get('scale', (1, 1, 1)))
        M = M @ L
        if 'mesh' in k:
            for q in j['meshes'][k['mesh']]['primitives']:
                P = zahlen(q['attributes']['POSITION'], 3).astype(float) @ M[:3, :3].T + M[:3, 3]
                N = zahlen(q['attributes']['NORMAL'], 3).astype(float) @ np.linalg.inv(M[:3, :3])
                N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
                out.append((k.get('name'), j['materials'][q['material']]['name'], P, N, zahlen(q['indices'], 1).reshape(-1, 3).astype(int)))
        for c in k.get('children', []):
            knoten(c, M)

    for i in j['scenes'][j.get('scene', 0)]['nodes']:
        knoten(i, np.eye(4))
    return out


def glb_schreiben(pfad, netze):
    puffer, sichten, acc, mats, meshes, knoten = bytearray(), [], [], [], [], []

    def lege(a, typ, ct, ziel):
        while len(puffer) % 4:
            puffer.append(0)
        sichten.append(dict(buffer=0, byteOffset=len(puffer), byteLength=a.nbytes, target=ziel))
        puffer.extend(a.tobytes())
        e = dict(bufferView=len(sichten) - 1, componentType=ct, count=len(a), type=typ)
        if typ == 'VEC3':
            e['min'], e['max'] = a.min(0).tolist(), a.max(0).tolist()
        acc.append(e)
        return len(acc) - 1

    for n in netze:
        prim = []
        for mat, teile in n.teile.items():
            if mat not in mats:
                mats.append(mat)
            o, P, N, U, I = 0, [], [], [], []
            for p, q, u, i in teile:
                P.append(p), N.append(q), U.append(u), I.append(i + o)
                o += len(p)
            P, N, U, I = np.vstack(P) - n.ort, np.vstack(N), np.vstack(U), np.vstack(I)
            _, erst, neu = np.unique(np.round(np.c_[P * 50000, N * 250, U * 20000]).astype(np.int64), axis=0, return_index=True, return_inverse=True)
            P, N, U, I = P[erst], N[erst], U[erst], neu.reshape(-1)[I]  # gleiche Ecken nur einmal
            U = np.c_[U[:, 0], 1 - U[:, 1]]  # glTF: v zählt von oben
            prim.append(dict(material=mats.index(mat), indices=lege(I.astype('<u4').reshape(-1), 'SCALAR', 5125, 34963),
                             attributes=dict(POSITION=lege(P.astype('<f4'), 'VEC3', 5126, 34962),
                                             NORMAL=lege(N.astype('<f4'), 'VEC3', 5126, 34962),
                                             TEXCOORD_0=lege(U.astype('<f4'), 'VEC2', 5126, 34962))))
        meshes.append(dict(name=n.name, primitives=prim))
        knoten.append(dict(name=n.name, mesh=len(meshes) - 1, translation=n.ort.tolist()))
    j = json.dumps(dict(asset=dict(version='2.0', generator='rallye-auto.py'), scene=0, scenes=[dict(nodes=list(range(len(knoten))))], nodes=knoten,
                        meshes=meshes, materials=[dict(name=m) for m in mats], accessors=acc, bufferViews=sichten, buffers=[dict(byteLength=len(puffer))])).encode()
    j += b' ' * (-len(j) % 4)
    puffer += b'\0' * (-len(puffer) % 4)
    with open(pfad, 'wb') as f:
        f.write(struct.pack('<III', 0x46546C67, 2, 28 + len(j) + len(puffer)))
        f.write(struct.pack('<II', len(j), 0x4E4F534A) + j)
        f.write(struct.pack('<II', len(puffer), 0x004E4942) + bytes(puffer))
