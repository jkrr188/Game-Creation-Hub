"""Macht ein fertiges Modell echter: Fasen an harten Kanten, gebackener Schatten, Bilder mit Abrieb, Kratzern, Rost, Staub und Ablaufspuren.
veredeln.py <datei.glb|.fbx> [fasen] [bilder]   (ohne Angabe beides) → fertig/<name>.glb, <name>_farbe.png, _normal.png (+Y), _maske.png (R Metall, G Schatten, B Detail, A Glätte)
  --nach <Ordner im Spiel, z. B. Modelle>  (Bilder dann mit --bilder-nach Texturen)   sonst liegt alles nur im Bilder-Ordner des Aufrufs, nichts wird überschrieben
  --zustand neu|gebraucht|alt|schrott   Voreinstellung aller Regler; einzeln 0..1: --kanten --kratzer --rost --staub --laeufer --fugen --abwechslung
  --bilder Texturen/pickup  vorhandene Bilder als Grund (auch stoff=Anfang,…)   --stoff "lack=#7a1f1a,lack,.6;chrom=metall"  Farbe, Art, Glätte je Stoff
  --fase 0.008 (Meter, 0 = von selbst) --stufen 1 --budget 1.6 (höchstens 1,6-mal so viele Dreiecke) --groesse 2048 --atlas auto|neu|behalten --allein rad (dreht sich: Schatten ohne Nachbarn)
  --zeigen vorn,nah   rechnet gleich das Blatt Vorher/Nachher
Als Modul: fasen(netze, …) → netze; atlas(netze) → netze; bilder(netze, …) → {Stoffgruppe: {farbe, normal, maske}}"""
import argparse
import os
import sys
import time
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from einlesen import ACHSEN, aus_blender, bild_auf, bilder_wahl, dreiecke, finde, lies, verschweisst  # noqa: E402
from formen import Netz, glb_schreiben  # noqa: E402
from messen import harte_kanten, kanten  # noqa: E402

UHR = [time.time()]


def zeit(was):
    print(f'  {was}: {time.time() - UHR[0]:.1f} s')
    UHR[0] = time.time()


# Regler 0..1. gebraucht = gepflegt, aber benutzt: das passt fast immer
ZUSTAND = dict(
    neu=dict(kanten=.08, kratzer=.05, rost=0, staub=.08, laeufer=0, fugen=.25, abwechslung=.35),
    gebraucht=dict(kanten=.35, kratzer=.3, rost=.10, staub=.3, laeufer=.22, fugen=.45, abwechslung=.5),
    alt=dict(kanten=.6, kratzer=.5, rost=.4, staub=.5, laeufer=.5, fugen=.65, abwechslung=.7),
    schrott=dict(kanten=.85, kratzer=.8, rost=.8, staub=.7, laeufer=.8, fugen=.85, abwechslung=.9))
# Je Art: Farbe ohne Bild, Glätte, Metall | darunter (wo die Oberfläche weg ist): Farbe, Glätte, Metall | wie leicht Kanten leiden, Rost, Kratzer
ART = dict(
    lack=('#8c8f8e', .62, 0, '#85827d', .50, .85, 1, 1, 1),
    metall=('#a5a6a5', .58, 1, '#c6c6c3', .72, 1, .55, .7, .8),
    kunststoff=('#26272a', .40, 0, '#55565a', .28, 0, .55, 0, .6),
    gummi=('#161617', .20, 0, '#2b2a29', .14, 0, .3, 0, .15),
    holz=('#7c5a3a', .30, 0, '#b08e66', .18, 0, .8, 0, .6),
    stein=('#8b867d', .18, 0, '#a7a197', .12, 0, .8, 0, .15),
    stoff=('#4c4a47', .12, 0, '#6a6762', .10, 0, .4, 0, 0),
    glas=('#0c1113', .93, 0, '#0c1113', .93, 0, 0, 0, .1))
WOERTER = dict(
    glas=('glas', 'glass', 'scheibe', 'visier', 'window'), gummi=('gummi', 'reifen', 'rubber', 'tire', 'tyre', 'dichtung'),
    metall=('chrom', 'metall', 'metal', 'stahl', 'steel', 'alu', 'eisen', 'felge', 'auspuff', 'schraube', 'messing'),
    kunststoff=('kunststoff', 'plastik', 'plastic', 'schwarz'), holz=('holz', 'wood', 'planke', 'brett'),
    stein=('stein', 'beton', 'fels', 'ziegel', 'putz', 'mauer'), stoff=('stoff', 'leder', 'tuch', 'anzug', 'sitz', 'handschuh', 'polster'), lack=('lack', 'paint', 'blech'))


def rate(name):
    n = name.lower()
    return next((a for a, w in WOERTER.items() if any(x in n for x in w)), 'lack')


def hexfarbe(t):
    t = t.lstrip('#')
    return np.array([int(t[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255


glatt = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))


# ---------- Netze und Blender ----------
def nach_blender(n, stoffe, schub=(0, 0, 0)):
    """Netz → Blender-Objekt, gleiche Orte verschweißt, Bildkoordinaten und alte Normalen je Ecke (n0)"""
    import bpy
    P, N, U, _, S, namen = dreiecke([n])
    W, O = verschweisst(P)
    O = O + np.asarray(schub, float)
    gut = (W[:, 0] != W[:, 1]) & (W[:, 1] != W[:, 2]) & (W[:, 2] != W[:, 0])
    gut &= np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) > 1e-13
    P, N, U, S, W = P[gut], N[gut], U[gut], S[gut], W[gut]
    _, erst = np.unique(np.sort(W, 1), axis=0, return_index=True)  # doppelte Lagen (Blech mit Rückseite) behalten eigene Ecken
    doppelt = np.ones(len(W), bool)
    doppelt[erst] = False
    if doppelt.any():
        alt = W[doppelt].reshape(-1)
        e, i = np.unique(alt, return_inverse=True)
        W[doppelt] = len(O) + i.reshape(-1, 3)
        O = np.vstack([O, O[e]])
    d = bpy.data.meshes.new(n.name)
    t = len(W)
    d.vertices.add(len(O)), d.loops.add(3 * t), d.polygons.add(t)
    d.vertices.foreach_set('co', (O @ ACHSEN).astype(np.float32).reshape(-1))
    d.loops.foreach_set('vertex_index', W.reshape(-1).astype(np.int32))
    d.polygons.foreach_set('loop_start', np.arange(t, dtype=np.int32) * 3)
    d.polygons.foreach_set('material_index', np.array([stoffe.index(x) for x in namen])[S].astype(np.int32))
    d.uv_layers.new(name='uv').data.foreach_set('uv', U.astype(np.float32).reshape(-1))
    d.attributes.new('n0', 'FLOAT_VECTOR', 'CORNER').data.foreach_set('vector', (N @ ACHSEN).astype(np.float32).reshape(-1))
    d.update(calc_edges=True)
    o = bpy.data.objects.new(n.name, d)
    bpy.context.scene.collection.objects.link(o)
    return o


def leer():
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)


def fasen(netze, breite=0., stufen=1, budget=1.6, grad=38):
    """Bricht harte Außenkanten. Flächen behalten ihre Schattierung, die Fase verläuft dazwischen. breite 0 = nach Größe des Modells"""
    import bpy
    P, *_ = dreiecke(netze)
    gross = float(np.linalg.norm(np.ptp(P.reshape(-1, 3), 0)))
    breite = breite or float(np.clip(gross * .0016, .0006, .03))
    vorher = len(P)
    teile = []
    for n in netze:
        p, N, U, T, S, _ = dreiecke([n])
        W, O = verschweisst(p)
        F = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        A = np.linalg.norm(F, axis=1)
        F /= A[:, None] + 1e-20
        E, K, L, w = harte_kanten(p, N, W, O, F, grad)
        hoehe = (A[K] / np.maximum(L[:, None], 1e-9)).min(1)  # so weit reicht die schmalere Seite, Dreiecke auf ebenen Flächen sind oft nur halbe Vierecke
        # Nutzen = Länge mal Knick; winzige Kanten zuletzt
        teile.append([n, O[E], np.minimum(breite, hoehe * .30), L * np.minimum(w, 90) * np.minimum(1, hoehe * .30 / breite)])
    nutzen = np.concatenate([t[3] for t in teile]) if teile else np.zeros(0)
    if not len(nutzen):
        return netze
    wahl, aus = len(nutzen), netze
    for _ in range(4):
        grenze = np.sort(nutzen)[::-1][min(wahl, len(nutzen)) - 1]
        leer()
        aus = [_fase(n, k[(g >= grenze) & (b > breite * .08)], b[(g >= grenze) & (b > breite * .08)], breite, stufen) for n, k, b, g in teile]
        zahl = sum(n.zahl() for n in aus)
        if zahl <= vorher * budget:
            break
        wahl = max(1, int(min(wahl, len(nutzen)) * min(.9, (vorher * budget - vorher) / max(zahl - vorher, 1)) * .97))
    print(f'Fasen: {min(wahl, len(nutzen))} von {len(nutzen)} harten Kanten, {breite * 1000:.1f} mm, {vorher} → {sum(n.zahl() for n in aus)} Dreiecke')
    return aus


def _fase(n, orte, breiten, breite, stufen):
    import bmesh
    import bpy
    from scipy.spatial import cKDTree
    if not len(orte):
        return n
    stoffe = list(n.teile)
    o = nach_blender(n, stoffe)
    d = o.data
    b = bmesh.new()
    b.from_mesh(d)
    # ebene Dreiecke zu Flächen vereinen, sonst stoßen Fasen an Hilfskanten
    n0, uv = b.loops.layers.float_vector['n0'], b.loops.layers.uv.active
    eben = []
    for e in b.edges:
        if len(e.link_faces) != 2 or e.link_faces[0].material_index != e.link_faces[1].material_index or e.link_faces[0].normal.dot(e.link_faces[1].normal) < .99995:
            continue
        x, y = e.link_loops
        if x.vert is not y.vert and all((p[n0] - q[n0]).length < .01 and (p[uv].uv - q[uv].uv).length < 1e-5 for p, q in ((x, y.link_loop_next), (x.link_loop_next, y))):
            eben.append(e)
    bmesh.ops.dissolve_edges(b, edges=eben, use_verts=False, use_face_split=False)
    b.edges.ensure_lookup_table()
    gewicht = b.edges.layers.float.new('bevel_weight_edge')
    lage = np.array([[*e.verts[0].co, *e.verts[1].co] for e in b.edges]).reshape(-1, 2, 3) @ ACHSEN.T
    s = lambda k: np.c_[k.mean(1), np.abs(k[:, 1] - k[:, 0])]
    ab, i = cKDTree(s(lage)).query(s(orte))
    for k, (a, w) in enumerate(zip(ab, breiten)):
        e = b.edges[i[k]]
        if a < breite * .01 + 1e-5 and len(e.link_faces) == 2:
            # nie mehr als ein Drittel der Nachbarkanten wegnehmen
            nah = min((q.calc_length() for v in e.verts for q in v.link_edges if q is not e), default=w)
            e[gewicht] = min(1, min(w, nah * .30) / breite)
    b.to_mesh(d)
    b.free()
    for x in stoffe + ['fase']:
        d.materials.append(bpy.data.materials.get(x) or bpy.data.materials.new(x))
    m = o.modifiers.new('f', 'BEVEL')
    m.limit_method, m.width, m.segments, m.material, m.use_clamp_overlap, m.loop_slide, m.miter_outer = 'WEIGHT', breite, stufen, len(stoffe), False, True, 'MITER_SHARP'
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    x = e.to_mesh()
    return _lies_fase(x, n, stoffe)


def _lies_fase(d, alt, stoffe):
    """Ergebnis zurück ins Netz: Flächen behalten n0, Fasen übernehmen an jeder Ecke die Normale der Fläche, an die sie stoßen"""
    hol = lambda c, f, k, t=np.float32: (lambda a: (c.foreach_get(f, a), a.reshape(-1, k) if k > 1 else a)[1])(np.empty(len(c) * k, t))
    d.calc_loop_triangles()
    O = hol(d.vertices, 'co', 3).astype(float) @ ACHSEN.T
    LV, LT = hol(d.loops, 'vertex_index', 1, np.int32), hol(d.loop_triangles, 'loops', 3, np.int32)
    FL, FM = hol(d.loop_triangles, 'polygon_index', 1, np.int32), hol(d.polygons, 'material_index', 1, np.int32).copy()
    U = hol(d.uv_layers.active.data, 'uv', 2).astype(float)
    N = hol(d.attributes['n0'].data, 'vector', 3).astype(float) @ ACHSEN.T
    FN, FA = hol(d.polygons, 'normal', 3).astype(float) @ ACHSEN.T, hol(d.polygons, 'area', 1).astype(float)
    anf, zahl = hol(d.polygons, 'loop_start', 1, np.int32), hol(d.polygons, 'loop_total', 1, np.int32)
    LF = np.repeat(np.arange(len(anf)), zahl)
    N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
    fase = FM == len(stoffe)
    je = {}
    for l in np.flatnonzero(~fase[LF] & np.isin(LV, LV[fase[LF]])):
        je.setdefault(LV[l], []).append(l)
    neu, offen = N.copy(), []
    for f in np.flatnonzero(fase):
        stimmen = {}
        for l in range(anf[f], anf[f] + zahl[f]):
            q = je.get(LV[l])
            if q:
                k = max(q, key=lambda k: N[k] @ FN[f] + .02 * (FA[LF[k]] > FA[f]) - 5 * min(np.abs(U[k] - U[l]).sum(), 1))
                neu[l] = N[k] if N[k] @ FN[f] > .15 else FN[f]
                guete = np.abs(U[k] - U[l]).sum()
                s = stimmen.setdefault(FM[LF[k]], [0, 0])
                s[0] += 1
                s[1] += guete
            else:
                neu[l] = FN[f]
        if stimmen:
            FM[f] = min(stimmen, key=lambda s: (stimmen[s][1] / stimmen[s][0] > 1e-4, -stimmen[s][0]))
        else:
            offen.append(f)
    for f in offen:  # Flicken an Ecken: Stoff eines Nachbarn, Schattierung aus dem Mittel
        q = np.flatnonzero(np.isin(LV, LV[anf[f]:anf[f] + zahl[f]]) & (FM[LF] < len(stoffe)))
        FM[f] = FM[LF[q[0]]] if len(q) else 0
    r = Netz(alt.name, alt.ort)
    M = FM[FL]
    F = np.cross(O[LV[LT[:, 1]]] - O[LV[LT[:, 0]]], O[LV[LT[:, 2]]] - O[LV[LT[:, 0]]])
    Q = O[LV[LT]]
    lang, F = np.linalg.norm(Q - np.roll(Q, 1, 1), axis=2).max(1), np.linalg.norm(F, axis=1)
    gut = (F > 2e-12) & (F > lang ** 2 * 1e-4)
    for k in np.unique(M):
        e, i = np.unique(LT[(M == k) & gut], return_inverse=True)
        r.teile[stoffe[k]] = [(O[LV[e]], neu[e], U[e], i.reshape(-1, 3))]
    return r


def atlas(netze, rand=.0012, grad=66):
    """Neuer Bogen für alle Netze zusammen, nichts überlappt, Größe im Bild = Größe am Modell"""
    import bpy
    leer()
    alle = [nach_blender(n, list(n.teile)) for n in netze]
    for o, n in zip(alle, netze):
        for m in n.teile:
            o.data.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
        o.select_set(True)
    bpy.context.view_layer.objects.active = alle[0]
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=np.radians(grad), island_margin=0, area_weight=0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(udim_source='CLOSEST_UDIM', rotate=True, scale=True, margin_method='ADD', margin=rand, shape_method='CONVEX' if sum(n.zahl() for n in netze) < 60000 else 'AABB')
    bpy.ops.object.mode_set(mode='OBJECT')
    aus = []
    for o, n in zip(alle, netze):  # Normalen von vorher wiederholen
        o.data.normals_split_custom_set((lambda a: (o.data.attributes['n0'].data.foreach_get('vector', a), a.reshape(-1, 3))[1])(np.empty(len(o.data.loops) * 3, np.float32)))
        r = aus_blender(o)
        r.name, r.ort = n.name, n.ort
        aus.append(r)
    return aus


# ---------- Bogen in Bildpunkte ----------
def raster(U, g):
    """Je Bildpunkt Dreieck und Anteile der Ecken. U (t, 3, 2), v nach oben → tri (g, g; −1 = leer), ba (g, g, 2)"""
    q = np.stack([U[..., 0] * g - .5, (1 - U[..., 1]) * g - .5], -1)
    lo = np.clip(np.ceil(q.min(1) - .01), 0, g - 1).astype(np.int64)
    hi = np.clip(np.floor(q.max(1) + .01), -1, g - 1).astype(np.int64)
    w, h = np.maximum(hi[:, 0] - lo[:, 0] + 1, 0), np.maximum(hi[:, 1] - lo[:, 1] + 1, 0)
    a, b, c = q[:, 0], q[:, 1], q[:, 2]
    n = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1])
    zahl = w * h * (np.abs(n) > 1e-9)
    tri, ba = np.full(g * g, -1, np.int32), np.zeros((g * g, 2), np.float32)
    t = np.flatnonzero(zahl)
    summe, i = np.cumsum(zahl[t]), 0
    while i < len(t):
        j = max(i + 1, int(np.searchsorted(summe, (summe[i - 1] if i else 0) + 6_000_000, 'right')))
        s = t[i:j]
        k = np.repeat(s, zahl[s])
        r = np.arange(len(k)) - np.repeat(np.cumsum(zahl[s]) - zahl[s], zahl[s])
        x, y = lo[k, 0] + r % w[k], lo[k, 1] + r // w[k]
        dx, dy = x - a[k, 0], y - a[k, 1]
        u = (dx * (c[k, 1] - a[k, 1]) - dy * (c[k, 0] - a[k, 0])) / n[k]
        v = (dy * (b[k, 0] - a[k, 0]) - dx * (b[k, 1] - a[k, 1])) / n[k]
        m = (u > -1e-3) & (v > -1e-3) & (u + v < 1.001)
        o = y[m] * g + x[m]
        tri[o], ba[o] = k[m], np.c_[u[m], v[m]]
        i = j
    return tri.reshape(g, g), ba.reshape(g, g, 2)


def ueberlappung(P, U):
    """Anteil des Bogens, auf dem ganz verschiedene Stellen liegen (Spiegelbilder links/rechts und gleiche Räder zählen nicht)"""
    g = 512
    if (U < -.02).any() or (U > 1.02).any():
        return 1.
    F = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    F /= np.linalg.norm(F, axis=1, keepdims=True) + 1e-20
    eins, _ = raster(U, g)
    zwei, _ = raster(U[::-1], g)
    zwei = np.where(zwei >= 0, len(U) - 1 - zwei, -1)
    m = (eins >= 0) & (eins != zwei)
    a, b = eins[m], zwei[m]
    gross = np.linalg.norm(np.ptp(P.reshape(-1, 3), 0))
    hoehe = np.abs(P[a].mean(1)[:, 1] - P[b].mean(1)[:, 1]) > .12 * gross
    quer = (np.abs(F[a, 1] - F[b, 1]) > .5) | (np.abs(np.abs(F[a, 2]) - np.abs(F[b, 2])) > .5)
    return float((hoehe | quer).sum() / max((eins >= 0).sum(), 1))


class Rauschen:
    """Räumliches Rauschen 0..1, läuft über Nähte im Bogen durch. weite = Größe der Flecken in Metern"""

    def __init__(self, keim):
        r = np.random.default_rng(keim)
        self.g = r.random((48, 48, 48), np.float32)
        self.D = np.linalg.qr(r.normal(size=(3, 3)))[0].astype(np.float32)
        self.r = r

    def __call__(self, P, weite, lagen=3):
        from scipy.ndimage import map_coordinates
        s, summe, k = np.zeros(len(P), np.float32), 0, 1.
        for i in range(lagen):
            q = (P @ self.D) * (2 ** i * 1.03 / weite) + 7.3 * i + 100
            f = np.floor(q)
            t = q - f
            s += map_coordinates(self.g, (f + t * t * (3 - 2 * t)).T, order=1, mode='grid-wrap', prefilter=False) * k
            summe, k = summe + k, k * .55
        return glatt(.22, .78, s / summe)  # auf volle Spanne strecken


def backe(netze, gruppe, g, glas=(), allein=(), proben=12, U_neu=None):
    """Umgebungsschatten auf den Bogen → (weit, nah) je (g, g), 1 = frei. weit = ganze Umgebung, nah = Fugen und Ecken"""
    import bpy
    leer()
    s = bpy.context.scene
    from studio import geraet
    s.render.engine, s.cycles.samples, s.cycles.use_denoising, s.cycles.use_adaptive_sampling = 'CYCLES', 1, False, False
    geraet(s)
    P, *_ = dreiecke(netze)
    gross = float(np.linalg.norm(np.ptp(P.reshape(-1, 3), 0)))
    stoffe = list(dict.fromkeys(m for n in netze for m in n.teile))
    bild, rest = (bpy.data.images.new(x, k, k, float_buffer=True, is_data=True) for x, k in (('ziel', g), ('rest', 8)))
    for m in stoffe:
        x = bpy.data.materials.new('b_' + m)
        x.use_nodes = True
        k, v = x.node_tree.nodes, x.node_tree.links
        k.clear()
        aus, leucht, rgb, tex = k.new('ShaderNodeOutputMaterial'), k.new('ShaderNodeEmission'), k.new('ShaderNodeCombineColor'), k.new('ShaderNodeTexImage')
        for ein, weit in (('Red', gross * .08), ('Green', gross * .012)):
            ao = k.new('ShaderNodeAmbientOcclusion')
            ao.samples, ao.inputs['Distance'].default_value = proben, weit
            v.new(ao.outputs['AO'], rgb.inputs[ein])
        v.new(rgb.outputs[0], leucht.inputs[0])
        v.new(leucht.outputs[0], aus.inputs[0])
        tex.image = bild if m in gruppe else rest
        k.active = tex
    alle = []
    for i, n in enumerate(netze):
        q = Netz(n.name, n.ort)
        q.teile = {m: t for m, t in n.teile.items() if m not in glas or m in gruppe}
        if not q.teile:
            continue
        fern = (gross * 4 * (i + 1), 0, 0) if any(a and a in n.name.lower() for a in allein) else (0, 0, 0)
        o = nach_blender(q, stoffe, fern)
        for m in stoffe:
            o.data.materials.append(bpy.data.materials['b_' + m])
        o.data.normals_split_custom_set((lambda a: (o.data.attributes['n0'].data.foreach_get('vector', a), a.reshape(-1, 3))[1])(np.empty(len(o.data.loops) * 3, np.float32)))
        alle.append(o)
    for o in alle:
        o.select_set(True)
    bpy.context.view_layer.objects.active = alle[0]
    if len(alle) > 1:
        bpy.ops.object.join()  # einzeln gebacken löscht jedes Teil das Bild des vorigen
    bpy.ops.object.bake(type='EMIT', margin=6, use_clear=True)
    a = np.empty(g * g * 4, np.float32)
    bild.pixels.foreach_get(a)
    a = a.reshape(g, g, 4)[::-1]
    return a[..., 0].copy(), a[..., 1].copy()


def hole(M, x, y):
    """Bild M (h, w, k) an Bildkoordinaten ablesen (v nach oben), zwischen den Punkten gemischt"""
    from scipy.ndimage import map_coordinates
    h, w = M.shape[:2]
    return np.stack([map_coordinates(M[..., k], ((1 - y) * h - .5, x * w - .5), order=1, mode='grid-wrap') for k in range(M.shape[2])], 1)


def grund_lesen(mod, wahl, stoff):
    """Vorhandene Bilder eines Stoffs → farbe (h, w, 3 oder 4), normal, maske (Metall, Schatten, Glätte), je float 0..1 oder None"""
    f = lambda b, art='RGB': None if b is None else np.asarray(bild_auf(b).convert(art), np.float32) / 255
    if stoff in wahl:
        b = wahl[stoff]
        m = f(b['maske'], 'RGBA')[..., [0, 1, 3]] if 'maske' in b else None
        if m is None and 'arm' in b:
            m = f(b['arm'])[..., [2, 0, 1]]
            m[..., 2] = 1 - m[..., 2]
        return f(b.get('farbe')), f(b.get('normal')), m
    b = (mod.bilder if mod else {}).get(stoff)
    if not b or not b['farbe']:
        return None, None, None
    m = None
    if b['mr']:
        m = f(b['mr'][1])[..., [2, 0, 1]]
        m = np.stack([m[..., 0] * b['metall'], np.ones(m.shape[:2], np.float32), 1 - m[..., 2] * b['rau']], -1)
    return f(b['farbe'][1]), f(b['normal'][1]) if b['normal'] else None, m


def rahmen(P, N, U):
    """Je Dreieck die Richtungen von u und v am Modell (Einheitsvektoren) und Meter je Bildbreite"""
    e1, e2, a, b = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0], U[:, 1] - U[:, 0], U[:, 2] - U[:, 0]
    D = a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]
    D = np.where(np.abs(D) < 1e-14, 1e-14, D)[:, None]
    T, B = (e1 * b[:, 1:] - e2 * a[:, 1:]) / D, (e2 * a[:, :1] - e1 * b[:, :1]) / D
    lt, lb = np.linalg.norm(T, axis=1), np.linalg.norm(B, axis=1)
    return (T / (lt[:, None] + 1e-20)).astype(np.float32), (B / (lb[:, None] + 1e-20)).astype(np.float32), lt.astype(np.float32), lb.astype(np.float32)


def bilder(netze, regler=None, groesse=2048, keim=1, stoffwerte=None, mod=None, wahl=None, gruppe=None, allein=('rad', 'reifen', 'wheel'), alt_uv=None, staubfarbe='#9a8467', rostfarbe='#6b3a20'):
    """Rechnet Farbe, Normal und Maske für eine Stoffgruppe. alt_uv = Netze mit dem alten Bogen (gleiche Dreiecke), wenn es einen neuen gibt.
    stoffwerte = {Stoff: dict(farbe='#…', art='lack', glaette=.6, metall=0)} → dict(farbe, normal, maske als uint8, schatten)"""
    from scipy.ndimage import gaussian_filter
    from scipy.spatial import cKDTree
    R = {**ZUSTAND['gebraucht'], **(regler or {})}
    wahl, stoffwerte, g = wahl or {}, stoffwerte or {}, groesse
    P, N, U, T, S, stoffe = dreiecke(netze)
    gruppe = list(gruppe or stoffe)
    art = {m: stoffwerte.get(m, {}).get('art') or rate(m) for m in stoffe}
    gross = float(np.linalg.norm(np.ptp(P.reshape(-1, 3), 0)))
    y0, hoch = P[..., 1].min(), np.ptp(P[..., 1])
    UA = dreiecke(alt_uv)[2] if alt_uv else U
    mein = np.flatnonzero(np.isin(S, [stoffe.index(m) for m in gruppe]))
    tri, ba = raster(U[mein], g)
    da = tri >= 0
    t = mein[tri[da]]
    if not len(t):
        sys.exit('Der Bogen ist leer, mit --atlas neu versuchen')
    k = np.c_[1 - ba[da].sum(1), ba[da]].astype(np.float32)
    misch = lambda X: np.einsum('ij,ijk->ik', k, X[t].astype(np.float32))
    p, n, ua = misch(P), misch(N), misch(UA)
    n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-9
    Ta, Ba, lu, lv = rahmen(P, N, U)
    fein_an = np.sqrt(lu[t] * lv[t]) / g  # Meter je Bildpunkt an jeder Stelle
    q = np.sort(fein_an)
    punkt = float(q[np.searchsorted(np.cumsum(q.astype(np.float64) ** 2), .5 * (q.astype(np.float64) ** 2).sum())])  # … und in der Mitte der Fläche
    fein_an = np.clip(fein_an, punkt * .25, punkt * 3)
    zeit(f'Bogen {g}: {da.mean():.0%} belegt, {punkt * 1000:.1f} mm je Punkt')
    ideal = float(np.sqrt(np.linalg.norm(np.cross(P[mein, 1] - P[mein, 0], P[mein, 2] - P[mein, 0]), axis=1).sum() / 2 / .7)) / g
    if punkt > ideal * 1.5:
        print(f'  Hinweis: Der Bogen verschenkt Platz. --atlas neu gäbe etwa {ideal * 1000:.1f} mm je Punkt')

    # ---- Grund: vorhandene Bilder oder Farbe des Stoffs ----
    farbe, gl, me, rel = np.zeros((len(t), 3), np.float32), np.zeros(len(t), np.float32), np.zeros(len(t), np.float32), np.zeros((len(t), 3), np.float32)
    rel[:, 2] = 1
    alpha, dunkel, hell_gl, unter_me, leid, rostet, kratzt, ao_alt, mit_bild = (np.ones(len(t), np.float32) for _ in range(9))
    unter, mit_bild = np.zeros((len(t), 3), np.float32), np.zeros(len(t), bool)
    Tb = rahmen(P, N, UA)[:2] if alt_uv else (Ta, Ba)
    for m in gruppe:
        q = S[t] == stoffe.index(m)
        if not q.any():
            continue
        w, v = ART[art[m]], stoffwerte.get(m, {})
        F, NO, MA = grund_lesen(mod, wahl, m)
        ton = (mod.bilder.get(m) or {}).get('faktor') if mod else None
        eigen = v.get('farbe') or (None if F is not None or not ton else '#' + ''.join(f'{int(round(np.clip(c, 0, 1) ** (1 / 2.2) * 255)):02x}' for c in ton[:3])) or w[0]
        unter[q], hell_gl[q], unter_me[q], leid[q], rostet[q], kratzt[q] = hexfarbe(w[3]), w[4], w[5], w[6], w[7], w[8]
        gl[q], me[q] = v.get('glaette', w[1]), v.get('metall', w[2])
        x, y = ua[q].T
        if F is not None:
            farbe[q], mit_bild[q] = hole(F, x, y)[:, :3], True
        else:
            farbe[q] = hexfarbe(eigen)
        if MA is not None:
            z = hole(MA, x, y)
            me[q], ao_alt[q], gl[q] = z.T
        if NO is not None:
            z = hole(NO, x, y) * 2 - 1
            if alt_uv:  # alte Richtungen in den neuen Bogen drehen
                i = t[q]
                welt = z[:, :1] * Tb[0][i] + z[:, 1:2] * Tb[1][i]
                z = np.c_[(welt * Ta[i]).sum(1), (welt * Ba[i]).sum(1), z[:, 2]]
            rel[q] = z
        if F is not None and art[m] == 'lack' and not v.get('art'):  # ein Bild für alles: Reifen, Gummi und Innenraum erkennt man an dunkler, grauer Farbe
            c = farbe[q]
            grau = 1 - glatt(.10, .24, c.max(1) - c.min(1))
            d = (1 - glatt(.16, .30, c.max(1))) * grau
            blank = glatt(.4, .7, me[q])
            leid[q] *= 1 - .75 * d
            rostet[q] *= 1 - d
            kratzt[q] *= 1 - .7 * d
            unter[q] = unter[q] * (1 - d[:, None]) + (c * .6 + .14) * d[:, None]
            unter_me[q] *= 1 - d
            leid[q] *= 1 - .4 * blank

    # ---- Schatten ----
    import bpy  # noqa: F401
    glas = [m for m in stoffe if art[m] == 'glas']
    klein = max(256, g // 2)
    weit, nah = backe(netze, gruppe, klein, glas, allein)
    zeit('Schatten')
    i, j = np.nonzero(da)
    fuell = lambda M: np.asarray(M, np.float32)
    lese = lambda M: hole(fuell(M)[..., None], (j + .5) / g, 1 - (i + .5) / g)[:, 0]
    weich = lambda a, s: (lambda M, D: (gaussian_filter(M, s) / np.maximum(gaussian_filter(D, s), 1e-4))[da])(_bild(a, da), da.astype(np.float32))
    frei, fuge = weich(lese(weit), 1.5), weich(lese(nah), .8)
    ao = np.clip(.22 + .78 * frei, 0, 1)
    spalt = 1 - glatt(.45, .97, fuge)

    # ---- Nähe zu Außenkanten, auch zu schon gerundeten ----
    Rn = Rauschen(keim)
    W, O = verschweisst(P)
    F = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    A = np.linalg.norm(F, axis=1)
    F /= A[:, None] + 1e-20
    E, K, *_ = kanten(W, F)
    L = np.linalg.norm(O[E[:, 1]] - O[E[:, 0]], axis=1)
    w = np.arccos(np.clip((F[K[:, 0]] * F[K[:, 1]]).sum(1), -1, 1))
    mitte = P.mean(1)
    aussen = ((mitte[K[:, 1]] - mitte[K[:, 0]]) * F[K[:, 0]]).sum(1) < 0
    breit = (A[K] / np.maximum(L[:, None], 1e-9)).min(1) / 2
    radius = breit / np.maximum(w, 1e-3)
    eng = max(.006, gross * .0022)
    gut = aussen & (A[K].min(1) > 1e-12) & (w < 2.9) & ((w > .6) | ((w > .12) & (radius < eng)))
    schritt = max(punkt * .8, gross * .0006)
    zahl = np.minimum(np.ceil(L[gut] / schritt).astype(int) + 1, 400)
    kante, umkreis, ecke = np.zeros(len(t), np.float32), np.zeros(len(t), np.float32), None
    if gut.any():
        q = np.repeat(np.flatnonzero(gut), zahl)
        a = (np.arange(len(q)) - np.repeat(np.cumsum(zahl) - zahl, zahl)) / np.repeat(np.maximum(zahl - 1, 1), zahl)
        ecke = O[E[q, 0]] + (O[E[q, 1]] - O[E[q, 0]]) * a[:, None]
        rk = F[K[q, 0]] + F[K[q, 1]]
        rk /= np.linalg.norm(rk, axis=1, keepdims=True) + 1e-9
        kraft = np.clip(w[q] / 1.0, .35, 1)
        breite = np.maximum(fein_an * 1.9, min(.009, gross * .0025))
        ab, nr = cKDTree(ecke, balanced_tree=False, compact_nodes=False).query(p, distance_upper_bound=float(breite.max()) * 5, workers=2)
        ok = np.isfinite(ab)
        z = nr[ok]
        kraft = kraft[z] * ((rk[z] * n[ok]).sum(1) > .25)
        kante[ok], umkreis[ok] = np.exp(-(ab[ok] / breite[ok]) ** 2) * kraft, np.exp(-(ab[ok] / breite[ok] / 2.8) ** 2) * kraft  # große Abplatzer reichen weiter hinein
    zeit('Kanten')

    grob, mittel = Rn(p, max(.5, punkt * 60), 3), Rn(p + 3.7, max(.07, punkt * 12), 3)
    fein = Rn(p + 9.1, max(.014, punkt * 3.2), 2)
    unten = 1 - glatt(0, .5, (p[:, 1] - y0) / max(hoch, 1e-6))
    oben, steil = np.clip(n[:, 1], 0, 1), 1 - np.abs(n[:, 1])
    relief = np.zeros(len(t), np.float32)  # Höhe in Bildpunkten

    # große, leise Unterschiede: nichts ist ganz gleichmäßig
    a = R['abwechslung']
    farbe *= (1 + a * (.20 * (grob - .5) + .12 * (mittel - .5) + .05 * (fein - .5)))[:, None]
    gl += a * (.22 * (mittel - .5) + .16 * (grob - .5)) * (.4 + gl)
    relief += a * .05 * (fein - .5)

    # Abrieb: erst matter und heller Rand, dann Abplatzer bis aufs Blech
    a = R['kanten'] * leid
    rand = kante * np.clip(a * 1.6, 0, 1) * (.45 + .55 * mittel)
    farbe += (np.minimum(farbe * 1.25 + .05, 1) - farbe) * (rand * .4)[:, None]
    gl -= rand * .12
    wert = kante * .50 + umkreis * .45 + (fein - .5) * .40 + (mittel - .5) * .30 + (grob - .5) * .62 + spalt * -.3
    schwelle = 1.17 - .74 * a
    platt = glatt(schwelle, schwelle + .07, wert) * (a > .01) * np.clip(umkreis * 3, 0, 1)
    # Steinschlag: kleine Punkte, unten und vorn mehr
    punkte = Rn(p * 1.0 + 31, max(.02, punkt * 4.5), 1)
    stein = glatt(.975, .995, punkte - .035 * (1 - a) + .03 * unten * a - .05 * (1 - unten)) * (a > .1) * np.clip(a * 1.5, 0, 1)
    platt = np.maximum(platt, stein)
    saum = np.clip(platt * 2.2, 0, 1)

    # Kratzer und Ablaufspuren laufen am Modell entlang, nicht im Bogen
    baum = cKDTree(p, balanced_tree=False, compact_nodes=False) if max(R['kratzer'], R['laeufer']) > 0 else None
    flaeche = A[mein].sum() / 2
    kratz = np.zeros(len(t), np.float32)
    if R['kratzer'] > 0:
        zahl = int(np.clip(60 + 1500 * R['kratzer'] * (flaeche / max(gross ** 2, 1e-9)) ** .5, 30, 2500))
        kratz = np.clip(_striche(p, n, baum, Rn.r, zahl, gross, fein_an, np.linspace(0, 1, zahl) ** 3, glatt(.25, .8, frei) * (.3 + .7 * grob)) * kratzt * (.35 + .65 * R['kratzer']), 0, 1)

    # ---- Rost: wo der Lack fehlt, in Fugen und unten ----
    a = R['rost'] * rostet
    rost = np.zeros(len(t), np.float32)
    if R['rost'] > 0 and rostet.max() > 0:
        nass = np.clip(.55 * spalt + .5 * unten * (.3 + .7 * (1 - frei)) + .85 * platt + .25 * kante, 0, 1.3)
        wert = nass * .75 + (mittel - .5) * .55 + (grob - .5) * .55 + (fein - .5) * .22
        schwelle = 1.12 - .85 * a
        rost = glatt(schwelle, schwelle + .16, wert) * (a > .01)
    unter_farbe = unter * (.82 + .36 * fein)[:, None]
    farbe += (unter_farbe - farbe) * (platt * .9)[:, None]
    gl += (hell_gl - gl) * platt
    me += (unter_me - me) * platt
    strich = kratz * (1 - platt)
    farbe += (unter * .55 + .45 * np.minimum(farbe * 1.4 + .09, 1) - farbe) * (strich * .75)[:, None]
    gl -= strich * .22
    relief -= .40 * saum * np.clip(leid, .2, 1) + .18 * strich
    if R['rost'] > 0:
        hof = np.clip(weich(rost, max(2, .012 / punkt)) * 1.3, 0, 1) * (1 - rost) * np.clip(rostet, 0, 1)
        rf = hexfarbe(rostfarbe) * (.45 + .50 * fein + .25 * mittel)[:, None]
        rf = rf + np.array([.16, .07, .01], np.float32) * (glatt(.6, .95, fein) * .6)[:, None]
        farbe += (farbe * np.array([.80, .62, .45], np.float32) - farbe) * (hof * .6)[:, None]
        farbe += (rf - farbe) * (rost * .94)[:, None]
        gl += (.14 + .10 * fein - gl) * rost
        me *= 1 - rost * .96
        relief += rost * (.25 + .55 * (fein - .5))

    # ---- Ablaufspuren ----
    if R['laeufer'] > 0:
        a = R['laeufer']
        quelle = (.1 + frei) * np.clip(rost * 1.1 + .55 * spalt * steil + .28 * platt + .22 * kante * (n[:, 1] > -.3), 0, 1) * (steil > .55) * (np.maximum(rostet, .35))
        s = quelle.sum()
        if s > 50:
            zahl = int(np.clip(1800 * a * (flaeche / max(gross ** 2, 1e-9)) ** .5, 40, 1600))
            st = Rn.r.choice(len(t), zahl, p=quelle / s)
            lauf = _laeufer(p, n, baum, Rn.r, st, gross, fein_an)
            rostig = np.clip(weich(rost, max(3, .03 / punkt)) * 3, 0, 1) * np.clip(rostet, 0, 1)
            lauf = np.clip(lauf * (.35 + .65 * a), 0, 1) * (1 - rost)
            ton = np.array([.30, .26, .21], np.float32) * (1 - rostig)[:, None] + np.array([.42, .24, .13], np.float32) * rostig[:, None]
            farbe += (farbe * .45 + ton * .55 - farbe) * (lauf * .8)[:, None]
            gl -= lauf * .22 * gl

    # ---- Dreck in Fugen, Staub von unten und auf Waagerechtem ----
    a = R['fugen'] * np.clip(spalt * (.55 + .6 * mittel), 0, 1)
    farbe += (farbe * .38 + np.array([.05, .042, .034], np.float32) - farbe) * (a * .8)[:, None]
    gl -= a * .45 * gl
    a = R['staub']
    if a > 0:
        ho = (p[:, 1] - y0) / max(hoch, 1e-6)
        spritz = 1 - glatt(.06, .34 + .45 * a, ho + (mittel - .5) * .12 + (grob - .5) * .14)
        liegt = glatt(.6, 1, oben) * (.22 + .5 * (1 - frei)) * (.35 + .65 * grob)
        staub = np.clip(a * (2.3 * spritz * (.35 + .4 * fein + .5 * mittel) + 1.3 * liegt + .5 * spalt * (1 - .5 * steil) + .16 * mittel), 0, .9)
        staub *= np.where(np.abs(n[:, 1] + .85) < .2, .8, 1)
        farbe += (hexfarbe(staubfarbe) * (.82 + .3 * mittel)[:, None] - farbe) * (staub * .82)[:, None]
        gl += (.10 - gl) * np.minimum(staub * 1.25, .92)
        me *= 1 - .9 * staub
        relief += staub * .10 * (fein - .5)
    zeit('Gebrauchsspuren')

    # ---- Relief in die Normalkarte ----
    H = _bild(relief, da)
    o = _naechste(da, 6)
    H = H[o] if o is not None else H
    dx, dy = (np.roll(H, -1, 1) - np.roll(H, 1, 1)) / 2, -(np.roll(H, -1, 0) - np.roll(H, 1, 0)) / 2
    fest = punkt * g
    rel[:, 0] = rel[:, 0] / np.maximum(rel[:, 2], .2) - dx[da] * np.clip(fest / np.maximum(lu[t], 1e-9), .3, 3)
    rel[:, 1] = rel[:, 1] / np.maximum(rel[:, 2], .2) - dy[da] * np.clip(fest / np.maximum(lv[t], 1e-9), .3, 3)
    rel[:, 2] = 1
    rel /= np.linalg.norm(rel, axis=1, keepdims=True)
    o = _naechste(da, 24)

    def fertig(a, leer):
        M = np.empty((g, g, a.shape[1]), np.float32)
        M[:] = leer
        M[da] = a
        return np.round(np.clip(M[o] if o is not None else M, 0, 1) * 255).astype(np.uint8)
    ao = np.minimum(ao, ao_alt)
    aus = dict(farbe=fertig(farbe, farbe.mean(0)), normal=fertig(rel * .5 + .5, (.5, .5, 1)),
               maske=fertig(np.c_[me, ao, np.ones(len(t), np.float32), np.clip(gl, .02, .97)], (0, 1, 1, .4)))
    zeit('Normalen und Ränder')
    print('  Flächenanteile: ' + ', '.join(f'{n} {v.mean():.1%}' for n, v in (('Abplatzer', platt), ('Rost', rost), ('Kratzer', kratz))) + f', Schatten im Mittel {ao.mean():.2f}')
    return aus


def _bild(a, da):
    M = np.zeros(da.shape, np.float32)
    M[da] = a
    return M


def _naechste(da, weit):
    """Leere Punkte neben dem Bogen nehmen den nächsten belegten (sonst scheinen in der Ferne Nähte durch)"""
    from scipy.ndimage import distance_transform_edt
    if da.all():
        return None
    return tuple(distance_transform_edt(~da, return_distances=False, return_indices=True))


def _tupfe(ziel, p, baum, orte, kraft, dick):
    """Punkte einer Spur weich auf die Bildpunkte ringsum verteilen; die stärkste zählt"""
    ab, nr = baum.query(orte, k=6, distance_upper_bound=float(np.max(dick)) * 2.2, workers=2)
    ok = np.isfinite(ab)
    w = np.exp(-(ab / np.asarray(dick).reshape(-1, 1)) ** 2) * np.asarray(kraft).reshape(-1, 1)
    np.maximum.at(ziel, nr[ok], w[ok].astype(np.float32))


def _striche(p, n, baum, r, zahl, gross, punkt, rang, wo):
    """Kratzer: kurze, fast gerade Striche; viele zarte, wenige tiefe"""
    aus = np.zeros(len(p), np.float32)
    st = np.searchsorted(np.cumsum(wo + 1e-6, dtype=np.float64) / (wo + 1e-6).sum(dtype=np.float64), r.random(zahl) * .999999)  # wo man es sieht
    richt = r.normal(size=(zahl, 3))
    richt[:, 1] *= .35  # eher waagerecht, so streift man vorbei
    N = n[st]
    richt -= N * (richt * N).sum(1, keepdims=True)
    richt /= np.linalg.norm(richt, axis=1, keepdims=True) + 1e-9
    lang = gross * (.008 + .05 * r.random(zahl) ** 2.5)
    punkt = punkt[st]
    schritte = np.minimum(np.ceil(lang / (punkt * .8)).astype(int), 300)
    q = np.repeat(np.arange(zahl), schritte)
    s = (np.arange(len(q)) - np.repeat(np.cumsum(schritte) - schritte, schritte)) / np.repeat(schritte, schritte)
    quer = np.cross(N, richt)
    bogen = r.normal(size=zahl) * .05
    orte = p[st][q] + richt[q] * ((s - .5) * lang[q])[:, None] + quer[q] * (bogen[q] * lang[q] * (s - .5) ** 2 * 4)[:, None]
    _tupfe(aus, p, baum, orte, (.22 + .78 * rang[q]) * np.sin(np.pi * np.clip(s, .02, .98)) ** .5, punkt[q] * .62)
    return aus


def _laeufer(p, n, baum, r, st, gross, punkt):
    """Von den Startpunkten bergab am Modell entlang, unten laufen sie aus"""
    aus = np.zeros(len(p), np.float32)
    zahl = len(st)
    lang = gross * (.012 + .06 * r.random(zahl) ** 2)
    punkt = punkt[st]
    schritt = punkt * 1.2
    kraft, dick = .25 + .75 * r.random(zahl) ** 1.5, punkt * (.7 + 1.0 * r.random(zahl))
    ort, wo, lebt = p[st].copy(), st.copy(), np.ones(zahl, bool)
    for i in range(int(min((lang / schritt).max(), 220))):
        weg = i * schritt / lang
        lebt &= weg < 1
        if not lebt.any():
            break
        k = np.flatnonzero(lebt)
        _tupfe(aus, p, baum, ort[k], kraft[k] * (1 - weg[k]) ** .8, dick[k])
        ab = np.zeros((len(k), 3), np.float32)
        ab[:, 1] = -1
        ab -= n[wo[k]] * (ab * n[wo[k]]).sum(1, keepdims=True)
        l = np.linalg.norm(ab, axis=1)
        ab[:, [0, 2]] += r.normal(size=(len(k), 2)) * .05
        ziel = ort[k] + ab / np.maximum(l, .3)[:, None] * schritt[k][:, None]
        d, nr = baum.query(ziel, distance_upper_bound=float(punkt[k].max()) * 3, workers=2)
        ok = (d < punkt[k] * 3) & (l > .45)
        lebt[k[~ok]] = False
        ort[k[ok]] = .5 * ziel[ok] + .5 * p[nr[ok]]
        wo[k[ok]] = nr[ok]
    return aus


def gruppen(netze, mod, wahl, art='auto'):
    """Welche Stoffe teilen sich einen Bogen, und braucht es einen neuen? → ([[Stoff, …]], neu)"""
    P, N, U, T, S, stoffe = dreiecke(netze)
    if art == 'neu':
        return [stoffe], True
    if mod and mod.ohne_uv and art == 'auto':
        return [stoffe], True
    quelle = {}
    for m in stoffe:
        b = wahl.get(m)
        b = str(b.get('farbe')) if b else ((mod.bilder.get(m) or {}).get('farbe') or (None,))[0] if mod else None
        quelle.setdefault(b, []).append(m)
    belegt = (raster(U, 512)[0] >= 0).mean() if art == 'auto' and U.min() > -.02 and U.max() < 1.02 else 1
    if belegt < .1:
        print(f'Bogen: Das Modell nutzt nur {belegt:.1%} eines gemeinsamen Bilds → eigener Bogen (--atlas behalten lässt es dabei)')
        return [stoffe], True
    if art == 'behalten' or None not in quelle:
        return list(quelle.values()), False
    alle = ueberlappung(P, U)
    if alle < .08:
        return list(quelle.values()), False
    einzeln = [ueberlappung(P[S == k], U[S == k]) for k in range(len(stoffe))]
    if len(stoffe) <= 6 and max(einzeln) < .08:
        return [[m] for m in stoffe], False
    print(f'Bogen: {alle:.0%} doppelt belegt → neuer')
    return [stoffe], True


def stoffe_lesen(text):
    """„lack=#7a1f1a,lack,.6;chrom=metall“ → {lack: {farbe, art, glaette}, …}"""
    aus = {}
    for t in (text or '').split(';'):
        if '=' not in t:
            continue
        k, v = t.split('=', 1)
        d = aus.setdefault(k.strip(), {})
        for x in (x.strip() for x in v.split(',')):
            if x in ART:
                d['art'] = x
            elif x.startswith('#'):
                d['farbe'] = x
            elif x:
                d['metall' if 'glaette' in d else 'glaette'] = float(x)
    return aus


def main():
    from PIL import Image
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument('datei')
    a.add_argument('was', nargs='*', default=[])
    a.add_argument('--nach'), a.add_argument('--bilder-nach'), a.add_argument('--name')
    a.add_argument('--zustand', default='gebraucht', choices=list(ZUSTAND))
    for r in ZUSTAND['neu']:
        a.add_argument('--' + r, type=float)
    a.add_argument('--bilder', default=''), a.add_argument('--stoff', default='')
    a.add_argument('--fase', type=float, default=0), a.add_argument('--stufen', type=int, default=1), a.add_argument('--budget', type=float, default=1.6)
    a.add_argument('--groesse', type=int, default=2048), a.add_argument('--keim', type=int, default=1)
    a.add_argument('--atlas', default='auto', choices=['auto', 'neu', 'behalten']), a.add_argument('--allein', default='rad,reifen,wheel')
    a.add_argument('--staubfarbe', default='#9a8467'), a.add_argument('--rostfarbe', default='#6b3a20')
    a.add_argument('--zeigen', default=''), a.add_argument('--breite', type=int, default=800)
    a = a.parse_args()
    was = a.was or ['fasen', 'bilder']
    if set(was) - {'fasen', 'bilder'}:
        sys.exit('Es gibt: fasen, bilder')
    datei, beginn = finde(a.datei), time.time()
    m = lies(datei)
    netze, name = [n for n in m.netze if n.teile], a.name or m.name
    spiel = Path(os.environ.get('MODELL_SPIEL', '.'))
    ordner = spiel / a.nach if a.nach else Path(os.environ.get('MODELL_AUS', '/tmp')) / 'fertig'
    bildordner = spiel / a.bilder_nach if a.bilder_nach else ordner
    ordner.mkdir(parents=True, exist_ok=True), bildordner.mkdir(parents=True, exist_ok=True)
    wahl = bilder_wahl(a.bilder, list(dict.fromkeys(s for n in netze for s in n.teile)))
    fertig, geaendert = {}, False
    zeit('Lesen')
    if m.haut and 'fasen' in was:
        print('Figur mit Knochen: Netz bleibt, es gibt nur Bilder')
        was = [w for w in was if w != 'fasen']
    if 'fasen' in was:
        netze, geaendert = fasen(netze, a.fase, a.stufen, a.budget), True
        zeit('Fasen')
    if 'bilder' in was:
        teams, neu = gruppen(netze, m, wahl, 'behalten' if m.haut else a.atlas)
        alt = None
        if neu:
            alt, netze, geaendert = netze, atlas(netze), True
            alt = _gleiche_folge(alt, netze)
            zeit('Neuer Bogen')
        werte, regler = stoffe_lesen(a.stoff), {**ZUSTAND[a.zustand], **{r: getattr(a, r) for r in ZUSTAND['neu'] if getattr(a, r) is not None}}
        for team in teams:
            if all((werte.get(s, {}).get('art') or rate(s)) == 'glas' for s in team):
                print('Glas bleibt, wie es ist: ' + ', '.join(team))
                continue
            kurz = name if len(teams) == 1 or team is max(teams, key=lambda x: sum(len(q[3]) for n in netze for m in x for q in n.teile.get(m, []))) else f'{name}_{team[0]}'
            b = bilder(netze, regler, a.groesse, a.keim, werte, m, wahl, team, [x.strip().lower() for x in a.allein.split(',')], alt, a.staubfarbe, a.rostfarbe)
            pfade = {}
            for art, x in b.items():
                pfade[art] = bildordner / f'{kurz}_{art}.png'
                Image.fromarray(x).save(pfade[art], compress_level=4)
            fertig.update({s: pfade for s in team})
            print(f'{kurz}_farbe/_normal/_maske.png ({a.groesse}) für: ' + ', '.join(team))
            zeit('Speichern')
    ziel = datei
    if geaendert:
        ziel = ordner / f'{name}.glb'
        glb_schreiben(str(ziel), netze)
        print(f'{ziel.name}: {sum(n.zahl() for n in netze)} Dreiecke, {ziel.stat().st_size // 1024} KB')
    print('Liegt in', ordner, *([] if bildordner == ordner else [bildordner]), f'({time.time() - beginn:.0f} s)')
    if a.zeigen:
        from zeig import zeige
        zeige(ziel, a.zeigen.split(','), breite=a.breite, probe=12, bilder={**wahl, **fertig}, vergleich=datei, vergleich_bilder=wahl, blatt=True)
        zeit('Blatt')


def _gleiche_folge(alt, neu):
    """Alte Bildkoordinaten in der Reihenfolge der Dreiecke des neuen Bogens"""
    from scipy.spatial import cKDTree
    aus = []
    for a, b in zip(alt, neu):
        r = Netz(b.name, b.ort)
        for mat in b.teile:
            (p, n, u, i), = b.teile[mat]
            PA, NA, UA, *_ = dreiecke([_nur(a, mat)])
            m, mb = PA.mean(1), p[i].mean(1)
            fa, fb = (np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]) for q in (PA, p[i]))
            fa, fb = (f / (np.linalg.norm(f, axis=1, keepdims=True) + 1e-20) * 1e-3 for f in (fa, fb))
            nr = cKDTree(np.c_[m, fa]).query(np.c_[mb, fb])[1]
            ab = np.linalg.norm(p[i][:, :, None] - PA[nr][:, None], axis=3).argmin(2)
            r.teile[mat] = [(p[i].reshape(-1, 3), n[i].reshape(-1, 3), np.take_along_axis(UA[nr], ab[:, :, None].repeat(2, 2), 1).reshape(-1, 2), np.arange(3 * len(i)).reshape(-1, 3))]
        aus.append(r)
    return aus


def _nur(n, mat):
    r = Netz(n.name, n.ort)
    r.teile = {mat: n.teile[mat]}
    return r


if __name__ == '__main__':
    main()
