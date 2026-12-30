"""Bausteine für das Motorrad: Rohre, Drehteile, Frästeile, gewölbte Kunststoffschalen. Alles in Unity-Achsen und Metern
(x rechts, y oben, z vorn, Boden = 0). Geschrieben wird GLB, das Assets/Basis/Editor/Glb.cs liest (x gespiegelt)."""
import bpy, bmesh, json, math, struct
import numpy as np
from mathutils import Vector, geometry
from scipy.interpolate import RBFInterpolator

FEIN = [1]  # 1 = nah, .5 = mittlere Stufe (Gegner), 0 = Stufe für die Ferne


def v(*a): return np.array(a, float)
def norm(a): a = np.asarray(a, float); return a / max(1e-12, np.linalg.norm(a))
def seg(n): return max(min(n, 6), int(n * (.75 if n < 30 else .62))) if FEIN[0] == 1 else max(6, int(n * .4)) if FEIN[0] else max(5, n // 3)


def kurve(p, fein):
    """Catmull-Rom durch die Punkte"""
    p = np.asarray(p, float)
    if fein <= 1 or len(p) < 3: return p
    q = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    o = []
    for i in range(1, len(q) - 2):
        a, b, c, d = q[i - 1:i + 3]
        for t in np.arange(fein) / fein:
            o.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array(o + [p[-1]])


def rund(p, r, n=4):
    """Vieleck mit runden Ecken. r = Halbmesser, einer für alle oder je Ecke"""
    p = np.asarray(p, float); m = len(p); r = np.broadcast_to(r, m); o = []
    if FEIN[0] < 1: n = 2 if FEIN[0] else 1
    for i in range(m):
        a, b, c = p[i - 1], p[i], p[(i + 1) % m]; u, w = a - b, c - b; lu, lw = np.linalg.norm(u), np.linalg.norm(w)
        cw = np.clip(u @ w / (lu * lw), -1, 1); halb = math.acos(cw) / 2
        k = min(r[i] / math.tan(max(.05, halb)), lu * .48, lw * .48)
        if r[i] <= 0 or k < 1e-5: o.append(b); continue
        s, e = b + u / lu * k, b + w / lw * k
        for t in np.linspace(0, 1, n + 1): o.append((1 - t) ** 2 * s + 2 * t * (1 - t) * b + t * t * e)
    return np.array(o)


def enger(p, d):
    """Umriss um d nach innen setzen (d < 0 nach außen). Spitzen werden begrenzt, sonst wachsen dort Dornen"""
    p = np.asarray(p, float)
    if not d: return p
    f = np.sign(np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1])); a, b = p - np.roll(p, 1, 0), np.roll(p, -1, 0) - p
    n = [f * np.c_[-q[:, 1], q[:, 0]] / np.maximum(1e-9, np.linalg.norm(q, axis=1))[:, None] for q in (a, b)]; m = n[0] + n[1]; m /= np.maximum(1e-9, np.linalg.norm(m, axis=1))[:, None]
    return p + m * d / np.maximum(.7, np.sum(m * n[0], 1))[:, None]


def kreis(r, n=24, m=(0, 0)): w = np.arange(seg(n)) * 2 * math.pi / seg(n); return np.c_[m[0] + r * np.cos(w), m[1] + r * np.sin(w)]


def basis(d, hoch=(0, 1, 0)):
    d = norm(d); h = np.asarray(hoch, float)
    if abs(d @ norm(h)) > .97: h = v(1, 0, 0) if abs(d[0]) < .9 else v(0, 0, 1)
    s = norm(np.cross(h, d)); return s, np.cross(d, s), d


class Netz:
    """Sammelt Dreiecke je Stoff: Ort, Richtung und UV je Ecke"""
    def __init__(s, name): s.name = name; s.t = {}

    def roh(s, mat, V, F, uv=None, winkel=32):
        """V Punkte, F Flächen (Kreuzprodukt zeigt nach außen), uv je Punkt oder Funktion oder None = Meter auf die nächste Achse"""
        V = np.asarray(V, float)
        if len(F) == 0: return
        B = V[:, [0, 2, 1]]  # Blender: z oben
        m = bpy.data.meshes.new('t'); m.from_pydata(B.tolist(), [], [list(map(int, f))[::-1] for f in F]); m.update()  # Achsen getauscht = gespiegelt, also Umlauf drehen
        m.polygons.foreach_set('use_smooth', [True] * len(m.polygons))
        m.set_sharp_from_angle(angle=math.radians(winkel)); m.calc_loop_triangles()
        n = len(m.loop_triangles)
        if n == 0: bpy.data.meshes.remove(m); return
        L = np.zeros(n * 3, int); m.loop_triangles.foreach_get('loops', L)
        E = np.zeros(n * 3, int); m.loop_triangles.foreach_get('vertices', E); L, E = (q.reshape(-1, 3)[:, ::-1].ravel() for q in (L, E))
        N = np.zeros(len(m.loops) * 3); m.corner_normals.foreach_get('vector', N)
        N = N.reshape(-1, 3)[L][:, [0, 2, 1]]; P = V[E]; bpy.data.meshes.remove(m)
        if uv is None:
            q = P.reshape(-1, 3, 3); f = np.abs(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])); a = np.repeat(f.argmax(1), 3)
            U = np.where((a == 0)[:, None], P[:, [2, 1]], np.where((a == 1)[:, None], P[:, [0, 2]], P[:, [0, 1]]))
        else: U = np.asarray(uv, float)[E]
        s.t.setdefault(mat, []).append((P, N, U))

    def flaeche(s, mat, M, zu=False, winkel=40, uv=None, um=False, deckel=(0, 0)):
        """Gitter M[i][j] aus Punkten. zu = in j geschlossen. um = andere Seite ist außen"""
        M = np.asarray(M, float); a, b = M.shape[:2]; F = []
        for i in range(a - 1):
            for j in range(b if zu else b - 1):
                k = (j + 1) % b; q = [i * b + j, i * b + k, (i + 1) * b + k, (i + 1) * b + j]; F.append(q[::-1] if um else q)
        if deckel[0]: q = list(range(b)); F.append(q if um else q[::-1])
        if deckel[1]: q = [(a - 1) * b + j for j in range(b)]; F.append(q[::-1] if um else q)
        s.roh(mat, M.reshape(-1, 3), F, None if uv is None else np.asarray(uv, float).reshape(-1, 2), winkel)

    def zug(s, mat, p, r, n=12, fein=6, enden=True, form=None, hoch=(0, 1, 0), kachel=None, winkel=40):
        """Rohr entlang p. r Zahl oder je Punkt; form = eigenes Profil (Punkte um 0, mal r), r dann auch (breit, hoch) je Punkt"""
        p = np.asarray(p, float); fein = max(min(fein, 2), int(fein * .7)) if FEIN[0] == 1 else max(1, fein // 3); r = np.asarray(r, float)
        R = np.broadcast_to(r if r.ndim == 2 else np.repeat(np.atleast_1d(r)[:, None], 2, 1), (len(p), 2))
        q = kurve(p, fein); R = kurve(R, fein) if fein > 1 and len(p) > 2 else R
        if fein > 1 and len(p) > 2: R = np.maximum(R, 1e-4)
        n = seg(n); w = np.arange(n) * 2 * math.pi / n; form = np.c_[np.cos(w), np.sin(w)] if form is None else np.asarray(form, float)
        ring = []; uv = []; a = None; lang = 0; um = np.r_[0, np.cumsum(np.linalg.norm(np.diff(form, axis=0), axis=1))]
        for i in range(len(q)):
            d = norm(q[min(i + 1, len(q) - 1)] - q[max(i - 1, 0)])
            if a is None: a, b, _ = basis(d, hoch)
            else: a = norm(a - d * (a @ d)); b = np.cross(d, a)
            if i: lang += np.linalg.norm(q[i] - q[i - 1])
            ring.append(q[i] + form[:, :1] * R[i, 0] * a + form[:, 1:] * R[i, 1] * b); uv.append(np.c_[um * R[i].max(), np.full(len(form), lang)])
        ring = np.array(ring); uv = np.array(uv)
        # Naht der UV: letzte Spalte doppelt
        ring = np.concatenate([ring, ring[:, :1]], 1); e = uv[:, :1].copy(); e[:, 0, 0] = uv[:, -1, 0] + np.linalg.norm(form[0] - form[-1]) * R.max(1); uv = np.concatenate([uv, e], 1)
        if kachel: uv = uv * kachel
        s.gitter_naht(mat, ring, uv, winkel)
        if enden:
            for i, um_ in ((0, True), (-1, False)):
                k = ring[i][:-1]; s.roh(mat, k, [list(range(len(k)))[::-1 if um_ else 1]], None, winkel)

    def gitter_naht(s, mat, M, uv, winkel=40):
        """Wie flaeche, aber die erste und letzte Spalte liegen aufeinander und bekommen dieselbe Richtung"""
        a, b = M.shape[:2]; P = M.reshape(-1, 3); g = np.arange(a * b).reshape(a, b); z = g.copy(); z[:, -1] = z[:, 0]
        q = lambda h: np.stack([h[:-1, :-1], h[:-1, 1:], h[1:, 1:], h[1:, :-1]], -1).reshape(-1, 4)
        F, U = q(z), q(g); s.ecken(mat, P, F, uv.reshape(-1, 2), U, winkel)

    def ecken(s, mat, V, F, uv, FU, winkel):
        """Flächen mit eigenen UV-Nummern je Ecke"""
        V = np.asarray(V, float); m = bpy.data.meshes.new('t'); m.from_pydata(V[:, [0, 2, 1]].tolist(), [], F[:, ::-1].tolist()); m.update(); FU = FU[:, ::-1]
        m.polygons.foreach_set('use_smooth', [True] * len(m.polygons)); m.set_sharp_from_angle(angle=math.radians(winkel)); m.calc_loop_triangles()
        n = len(m.loop_triangles); L = np.zeros(n * 3, int); m.loop_triangles.foreach_get('loops', L); E = np.zeros(n * 3, int); m.loop_triangles.foreach_get('vertices', E)
        L, E = (q.reshape(-1, 3)[:, ::-1].ravel() for q in (L, E)); N = np.zeros(len(m.loops) * 3); m.corner_normals.foreach_get('vector', N)
        s.t.setdefault(mat, []).append((V[E], N.reshape(-1, 3)[L][:, [0, 2, 1]], np.asarray(uv)[FU.reshape(-1)[L]])); bpy.data.meshes.remove(m)

    def dreh(s, mat, o, d, prof, n=32, winkel=35, hoch=(0, 1, 0), bogen=None):
        """Drehteil: o Ursprung, d Achse, prof = [(entlang, Halbmesser)…]. bogen = (von, bis) in Grad für ein Stück"""
        a, b, d = basis(d, hoch); n = seg(n); prof = np.asarray(prof, float)
        w = np.arange(n + 1) * 2 * math.pi / n if bogen is None else np.radians(np.linspace(*bogen, n + 1))
        M = np.array([o + d * l + r * (np.cos(w)[:, None] * a + np.sin(w)[:, None] * b) for l, r in prof]); l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(prof, axis=0), axis=1))]
        rm = max(.004, prof[:, 1].mean()); uv = np.array([np.c_[w * rm, np.full(n + 1, k)] for k in l])
        if prof[-1, 0] < prof[0, 0] and False: M = M[::-1]
        if bogen is None: s.gitter_naht(mat, M, uv, winkel)
        else: s.flaeche(mat, M, winkel=winkel, uv=uv)

    def kasten(s, mat, o, g, fase=.002, ax=None, stufen=2):
        """Quader mit Fase. ax = (rechts, oben, vorn) als Zeilen"""
        A = np.eye(3) if ax is None else np.array([norm(a) for a in ax]); b = bmesh.new(); bmesh.ops.create_cube(b, size=1)
        for q in b.verts: q.co = Vector((q.co.x * g[0], q.co.y * g[2], q.co.z * g[1]))
        fase = min(fase, min(g) * .49)
        if FEIN[0] == 1 and fase > 0: bmesh.ops.bevel(b, geom=b.edges[:], offset=fase, segments=stufen, profile=.5, affect='EDGES')
        V = np.array([(q.co.x, q.co.z, q.co.y) for q in b.verts]); F = [[q.index for q in f.verts][::-1 if np.linalg.det(A) > 0 else 1] for f in b.faces]; b.free()
        s.roh(mat, np.asarray(o) + V @ A, F, None, 50)

    def platte(s, mat, o, ax, ringe, dicke, fase=.0008, stufen=1, winkel=35):
        """Frästeil: 2D-Umrisse (erster außen, weitere = Löcher) in der Ebene ax[0], ax[1], dicke entlang ax[2], mittig um o"""
        A = np.array([norm(a) for a in ax]); c = bpy.data.curves.new('p', 'CURVE'); c.dimensions = '2D'; c.fill_mode = 'BOTH'
        if FEIN[0] < 1: fase = 0; ringe = ringe[:2 if FEIN[0] else 1]
        c.extrude = max(1e-5, dicke / 2 - fase); c.bevel_depth = fase; c.bevel_resolution = max(0, stufen - 1)
        for nr, r in enumerate(ringe):
            r = enger(r, fase if nr == 0 else -fase); p = c.splines.new('POLY'); p.points.add(len(r) - 1); p.use_cyclic_u = True
            for q, (x, y) in zip(p.points, np.asarray(r, float)): q.co = (x, y, 0, 1)
        ob = bpy.data.objects.new('p', c); m = bpy.data.meshes.new_from_object(ob)
        b = bmesh.new(); b.from_mesh(m); bmesh.ops.remove_doubles(b, verts=b.verts[:], dist=1e-6); bmesh.ops.recalc_face_normals(b, faces=b.faces[:])
        V = np.array([tuple(q.co) for q in b.verts]); F = [[q.index for q in f.verts] for f in b.faces]; b.free(); bpy.data.objects.remove(ob); bpy.data.curves.remove(c); bpy.data.meshes.remove(m)
        if np.linalg.det(A) < 0: F = [f[::-1] for f in F]
        s.roh(mat, np.asarray(o) + V @ A, F, None, winkel)

    def blech(s, mat, V, F, uv, dicke, innen=None, winkel=32, rund_=2):
        """Schale mit echter Dicke: Außenfläche V/F, Innenseite dicke darunter, Rand rund. innen = Stoff der Rückseite"""
        V = np.asarray(V, float); F = np.asarray(F, int); f = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
        N = np.zeros_like(V)
        for k in range(3): np.add.at(N, F[:, k], f)
        N /= np.maximum(1e-12, np.linalg.norm(N, axis=1))[:, None]
        k = {}
        for t in F:
            for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])): k[(a, b)] = 1
        rand = [(a, b) for a, b in k if (b, a) not in k]; weiter = dict(rand); n = len(V)
        # Rand nach außen gerundet: Halbkreis zwischen Ober- und Unterseite
        aus = {}
        for a, b in rand:
            t = norm(V[b] - V[a]); q = np.cross(t, N[a]);
            m = V[np.array([x for x in F[np.any(F == a, 1)].ravel()])].mean(0)
            if q @ (V[a] - m) < 0: q = -q
            for e in (a, b): aus[e] = aus.get(e, 0) + q
        st = max(1, rund_) if FEIN[0] == 1 else 1; P = [V, V - N * dicke]; U = [uv, uv]; nr = {}; z = 2 * n
        for e, q in aus.items():
            q = norm(q); l = []
            for i in range(1, st):
                w = math.pi * i / st; l.append(z); z += 1
                P.append((V[e] - N[e] * dicke / 2 + (N[e] * math.cos(w) + q * math.sin(w)) * dicke / 2)[None]); U.append(uv[e][None])
            nr[e] = [e] + l + [e + n]
        P = np.vstack(P); U = np.vstack(U); R = []
        for a, b in rand:
            for i in range(st): R += [[b, a, nr[a][i + 1]] if i == 0 else [nr[b][i], nr[a][i], nr[a][i + 1]], [nr[b][i], nr[a][i + 1], nr[b][i + 1]]]
        aussen = np.vstack([F, np.array(R)]) if R else F
        if innen is None or innen == mat: s.roh(mat, P, np.vstack([aussen, F[:, ::-1] + n]), U, winkel)
        else: s.roh(mat, P, aussen, U, winkel); s.roh(innen, V - N * dicke, F[:, ::-1], None, winkel)

    def dazu(s, o):
        for m, l in o.t.items(): s.t.setdefault(m, []).extend(l)
        return s

    def spiegel(s):
        """Dieselben Teile auf der anderen Seite (x → −x)"""
        o = Netz(s.name)
        for m, l in s.t.items():
            for P, N, U in l:
                n = len(P) // 3; i = np.arange(len(P)).reshape(n, 3)[:, ::-1].ravel(); f = v(-1, 1, 1); o.t.setdefault(m, []).append(((P * f)[i], (N * f)[i], U[i]))
        return o

    def dreiecke(s): return sum(len(P) for l in s.t.values() for P, _, _ in l) // 3


def aussen_pruefen(P, N):
    """Anteil der Dreiecke, deren Umlaufsinn zur Richtung passt (Unity: linkshändig)"""
    q = P.reshape(-1, 3, 3); f = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]); return np.mean(np.einsum('ij,ij->i', f, N.reshape(-1, 3, 3).sum(1)) >= 0)


def fuelle(umriss, falten=(), raster=.012):
    """Dreiecke im Vieleck: Rand, Faltlinien als feste Kanten, dazwischen ein versetztes Gitter. → Punkte 2D, Flächen (gegen den Uhrzeiger)"""
    if FEIN[0] < 1: raster = .05; falten = ()
    p = [tuple(q) for q in umriss]; n = len(p); kant = [(i, (i + 1) % n) for i in range(n)]; u = np.asarray(umriss)
    # langer Rand wird unterteilt
    pp, kk = [], []
    for i in range(n):
        a, b = u[i], u[(i + 1) % n]; k = max(1, int(np.linalg.norm(b - a) / raster)); pp += [a + (b - a) * j / k for j in range(k)]
    u = np.array(pp); n = len(u); kant = [(i, (i + 1) % n) for i in range(n)]; pkt = list(u)
    for l in falten:
        l = np.asarray(l, float); q = []
        for a, b in zip(l[:-1], l[1:]): k = max(1, int(np.linalg.norm(b - a) / raster)); q += [a + (b - a) * j / k for j in range(k)]
        q.append(l[-1]); s = len(pkt); pkt += q; kant += [(s + i, s + i + 1) for i in range(len(q) - 1)]
    fest = np.array(pkt); lo, hi = u.min(0), u.max(0); g = []
    for j, y in enumerate(np.arange(lo[1], hi[1], raster * .87)):
        for x in np.arange(lo[0] + (j % 2) * raster / 2, hi[0], raster): g.append((x, y))
    g = np.array(g).reshape(-1, 2)
    if len(g):
        d = np.sqrt(((g[:, None] - fest[None]) ** 2).sum(-1)).min(1); g = g[(d > raster * .55) & innen(g, u)]
    alle = np.vstack([fest, g]) if len(g) else fest
    r = geometry.delaunay_2d_cdt([Vector(q) for q in alle], kant, [list(range(n))], 1, 1e-6)
    P = np.array([tuple(q) for q in r[0]]); F = np.array([f for f in r[2]]); a = P[F]
    e, g = a[:, 1] - a[:, 0], a[:, 2] - a[:, 0]; fl = e[:, 0] * g[:, 1] - e[:, 1] * g[:, 0]; F[fl < 0] = F[fl < 0][:, ::-1]
    m = P[F].mean(1); return P, F[innen(m, u)]


def innen(q, u):
    x, y = q[:, 0:1], q[:, 1:2]; a, b = u, np.roll(u, -1, 0); c = ((a[:, 1] > y) != (b[:, 1] > y)) & (x < (b[:, 0] - a[:, 0]) * (y - a[:, 1]) / np.where(b[:, 1] == a[:, 1], 1e-12, b[:, 1] - a[:, 1]) + a[:, 0]); return c.sum(1) % 2 == 1


def woelbung(stuetzen, glatt=0):
    """x(z, y) weich durch Stützpunkte (z, y, x)"""
    s = np.asarray(stuetzen, float); f = RBFInterpolator(s[:, :2], s[:, 2], kernel='thin_plate_spline', smoothing=glatt); return lambda q: f(np.asarray(q))


# ---------- Ausgabe ----------
def glb(pfad, netze):
    J = dict(asset=dict(version='2.0', generator='motocross-bike/bauen.py'), scene=0, scenes=[dict(nodes=[])], nodes=[], meshes=[], accessors=[], bufferViews=[], buffers=[], materials=[])
    D = bytearray(); mats = {}
    def leg(a, typ, ziel):
        J['bufferViews'].append(dict(buffer=0, byteOffset=len(D), byteLength=a.nbytes, target=ziel)); D.extend(a.tobytes())
        q = dict(bufferView=len(J['bufferViews']) - 1, componentType=5126 if a.dtype == np.float32 else 5123 if a.dtype == np.uint16 else 5125, count=len(a), type=typ)
        while len(D) % 4: D.append(0)
        if typ == 'VEC3': q.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        J['accessors'].append(q); return len(J['accessors']) - 1
    for o in netze:
        pr = []
        for m, l in sorted(o.t.items()):
            P, N, U = (np.concatenate([x[i] for x in l]) for i in range(3)); q = np.concatenate([np.round(P, 5), np.round(N, 2), np.round(U, 4)], 1)
            q, i = np.unique(q, axis=0, return_inverse=True); i = i.ravel().reshape(-1, 3); i = i[(i[:, 0] != i[:, 1]) & (i[:, 1] != i[:, 2]) & (i[:, 0] != i[:, 2])]
            q = q * v(-1, 1, 1, -1, 1, 1, 1, -1); q[:, 7] += 1; i = i[:, ::-1].ravel()  # Glb.cs spiegelt x zurück und liest v von oben
            q = q.astype(np.float32); i = i.astype(np.uint16 if len(q) < 65535 else np.uint32); mats.setdefault(m, len(mats))
            pr.append(dict(attributes=dict(POSITION=leg(q[:, :3].copy(), 'VEC3', 34962), NORMAL=leg(q[:, 3:6].copy(), 'VEC3', 34962), TEXCOORD_0=leg(q[:, 6:].copy(), 'VEC2', 34962)), indices=leg(i, 'SCALAR', 34963), material=mats[m]))
        if not pr: continue
        J['meshes'].append(dict(name=o.name, primitives=pr)); J['scenes'][0]['nodes'].append(len(J['nodes'])); J['nodes'].append(dict(name=o.name, mesh=len(J['meshes']) - 1))
    J['materials'] = [dict(name=m) for m in mats]; J['buffers'] = [dict(byteLength=len(D))]; j = json.dumps(J).encode(); j += b' ' * (-len(j) % 4)
    open(pfad, 'wb').write(struct.pack('<4sIIII', b'glTF', 2, 28 + len(j) + len(D), len(j), 0x4E4F534A) + j + struct.pack('<II', len(D), 0x004E4942) + bytes(D))
