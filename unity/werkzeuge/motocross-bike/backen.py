"""Motor, Anbauteile und Rahmenplatten als ein Netz mit gebackenen Bildern: Form grob, Kanten, Schrauben und Rippen kommen aus dem hochaufgelösten Modell.
Aufgerufen von vorlagen.py. Schreibt Texturen/bike_motor_<name>.jpg, …_normal.jpg und …_maske.png (HDRP: Metall, Verdeckung, –, Glätte)"""
import math, pathlib, bpy, bmesh, numpy as np
from PIL import Image, ImageFilter
TEX = pathlib.Path(__file__).resolve().parents[2] / 'GameCreationHub/Assets/Spiele/motocross/Texturen'; PX = 2048
# Farbe, Metall, Glätte, Korn
STOFF = dict(dunkel=('#1c1d1f', 0, .40, 1), guss=('#75777a', .95, .50, 1), alu=('#a9acaf', 1, .60, .3), stahl=('#b9bbbe', 1, .72, 0), lamelle=('#45474a', .85, .45, 0), leitung=('#131416', 0, .46, 0), akku=('#555c64', .9, .56, .6))
hexa = lambda h: np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)]) / 255
DREIECKE = dict(nah=dict(ktm=15500, yz=14500, stark=14500), mittel=dict(ktm=5600, yz=5600, stark=5200), fern=dict(ktm=1500, yz=1400, stark=1200))
KLEIN = dict(nah=.016, mittel=.045, fern=.17)  # kleinere Teile stecken nur im Bild


def objekt(name, V, T): m = bpy.data.meshes.new(name); m.from_pydata(V[:, [0, 2, 1]].tolist(), [], T.tolist()); o = bpy.data.objects.new(name, m); bpy.context.collection.objects.link(o); m.polygons.foreach_set('use_smooth', [True] * len(m.polygons)); return o


def grob(o, zahl):
    d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, zahl / max(1, len(o.data.polygons))); aktiv(o); bpy.ops.object.modifier_apply(modifier='d'); return o


def aktiv(o, *mit): [x.select_set(False) for x in bpy.context.view_layer.objects]; [x.select_set(True) for x in (o, *mit)]; bpy.context.view_layer.objects.active = o


def ecken(o):
    """→ P, N, U je Ecke, Unity-Achsen, Kreuzprodukt zeigt nach außen"""
    m = o.data; m.calc_loop_triangles(); k = len(m.loop_triangles) * 3; L = np.zeros(k, int); m.loop_triangles.foreach_get('loops', L); E = np.zeros(k, int); m.loop_triangles.foreach_get('vertices', E); L, E = (a.reshape(-1, 3)[:, ::-1].ravel() for a in (L, E))
    V = np.zeros(len(m.vertices) * 3); m.vertices.foreach_get('co', V); N = np.zeros(len(m.loops) * 3); m.corner_normals.foreach_get('vector', N); U = np.zeros(len(m.loops) * 2); m.uv_layers[0].data.foreach_get('uv', U)
    P, N, U = V.reshape(-1, 3)[E][:, [0, 2, 1]], N.reshape(-1, 3)[L][:, [0, 2, 1]], U.reshape(-1, 2)[L]; q = P.reshape(-1, 3, 3); gut = np.repeat(np.linalg.norm(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]), axis=1) > 1e-8, 3); return P[gut], N[gut], U[gut]


def rausch(w, saat): r = np.random.default_rng(saat).standard_normal((PX, PX)); f = np.fft.fftfreq(PX); a = np.fft.ifft2(np.fft.fft2(r) * np.exp(-(f[:, None] ** 2 + f[None] ** 2) * (2 * math.pi * w) ** 2 / 2)).real; return a / a.std()


def backe(name, voll, sichtbar):
    """voll = {stoff: [(V, T)…]} ganzes Vorbild, sichtbar(V, T, stufe) = Maske der Dreiecke, die man je sieht → {stufe: (P, N, U)}, Meter je Bildkante"""
    bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; s.render.engine = 'CYCLES'; s.render.threads_mode = 'FIXED'; s.render.threads = 3; s.cycles.samples = 16; w = bpy.data.worlds.new('w'); s.world = w; w.light_settings.distance = .05
    def eins(l): k = np.cumsum([0] + [len(v) for v, _ in l]); return np.vstack([v for v, _ in l]), np.vstack([t + a for (_, t), a in zip(l, k)])
    gross = lambda a: np.linalg.norm(a[0].max(0) - a[0].min(0)); alle = [(a, st) for st, l in voll.items() for a in l]
    # Vorbild mit Stoffwerten je Ecke
    V, T = eins([a for a, _ in alle]); hoch = objekt('hoch', V, T); r = np.random.default_rng(4); C = []; W = []
    for (v_, t), st in alle: f, me, gl, korn = STOFF[st]; C.append(np.repeat([[*(hexa(f) * r.uniform(.88, 1.12)), 1]], len(t) * 3, 0)); W.append(np.repeat([[me, np.clip(gl + r.normal(0, .035), 0, 1), korn, 1]], len(t) * 3, 0))
    hoch.data.set_sharp_from_angle(angle=math.radians(38))
    for n_, a in (('farbe', C), ('werte', W)): q = hoch.data.color_attributes.new(n_, 'FLOAT_COLOR', 'CORNER'); q.data.foreach_set('color', np.vstack(a).astype(np.float32).ravel())
    mh = bpy.data.materials.new('h'); mh.use_nodes = True; hoch.data.materials.append(mh); K = mh.node_tree.nodes; att = K.new('ShaderNodeVertexColor'); geo = K.new('ShaderNodeNewGeometry'); em = K.new('ShaderNodeEmission'); mh.node_tree.links.new(em.outputs[0], K['Material Output'].inputs[0])
    # Spielnetz
    l = [a for a, _ in alle if gross(a) > KLEIN['nah']]; V, T = eins(l); T = T[sichtbar(V, T, 'nah')]; u, j = np.unique(T, return_inverse=True); o = grob(objekt('nah', V[u], j.reshape(-1, 3)), DREIECKE['nah'][name]); aktiv(o)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(64), island_margin=0, margin_method='FRACTION'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(rotate=True, margin_method='FRACTION', margin=.0011, shape_method='CONCAVE'); bpy.ops.uv.seams_from_islands(mark_seams=True, mark_sharp=True); bpy.ops.object.mode_set(mode='OBJECT')
    ml = bpy.data.materials.new('l'); ml.use_nodes = True; o.data.materials.append(ml); t = ml.node_tree.nodes.new('ShaderNodeTexImage'); ml.node_tree.nodes.active = t; B = {}
    def lauf(was, art, proben=1):
        b = bpy.data.images.new(was, PX, PX, float_buffer=True, alpha=True); b.colorspace_settings.name = 'Non-Color'; t.image = b; s.cycles.samples = proben; aktiv(o, hoch)
        bpy.ops.object.bake(type=art, use_selected_to_active=True, cage_extrusion=.004, max_ray_distance=.011, margin=3, use_clear=True); a = np.zeros(PX * PX * 4, np.float32); b.pixels.foreach_get(a); B[was] = a.reshape(PX, PX, 4)[::-1].copy()
    s.render.bake.normal_space = 'TANGENT'; lauf('normal', 'NORMAL', 4)
    for n_ in ('farbe', 'werte'): att.layer_name = n_; mh.node_tree.links.new(att.outputs[0], em.inputs[0]); lauf(n_, 'EMIT', 2)
    mh.node_tree.links.new(geo.outputs['Pointiness'], em.inputs[0]); lauf('kante', 'EMIT', 2); lauf('ao', 'AO', 20)
    leer = B['farbe'][..., 3] < .5; N = B['normal'][..., :3]; fehlt = (N.sum(-1) < .2) | leer; N[fehlt] = (.5, .5, 1); f = B['farbe'][..., :3]; daneben = f.sum(-1) < .02; f[daneben] = hexa('#26272a'); me, gl, korn = (B['werte'][..., k] for k in range(3)); gl[daneben] = .4
    ao = np.asarray(Image.fromarray((B['ao'][..., 0].clip(0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))) / 255.; ao[leer | daneben] = 1; ka = B['kante'][..., 0]; rand = np.clip((ka - .525) / .07, 0, 1) * ~daneben; fl = rausch(14, 1); fein = rausch(.8, 2)
    rand = rand * np.clip(.65 + .45 * fl, 0, 1); f = f * (1 + .05 * fl + .025 * fein * korn)[..., None]; f = f * (.42 + .58 * ao ** .9)[..., None]; hell = np.where(me[..., None] > .5, np.minimum(1, f * 1.45 + .05), f + .11); f = f + (hell - f) * rand[..., None] * .7
    erde = hexa('#6b563f'); d = np.clip((1 - ao) * 1.3 - .35 + .16 * fl, 0, .42)[..., None]; f = f * (1 - d) + erde * d * .75; me = me * (1 - d[..., 0]); gl = np.clip(gl + rand * .10 - d[..., 0] * .5 + .035 * fl, .05, .95)
    dx = np.roll(fein, 1, 1) - fein; dy = np.roll(fein, -1, 0) - fein; N[..., 0] += dx * korn * .022; N[..., 1] += dy * korn * .022
    ab = lambda a: (a.clip(0, 1) * 255 + .5).astype(np.uint8); Image.fromarray(ab(f)).save(TEX / f'bike_motor_{name}.jpg', quality=92); Image.fromarray(ab(N)).save(TEX / f'bike_motor_{name}_normal.jpg', quality=94, subsampling=0)
    Image.fromarray(np.dstack([ab(me), ab(ao), ab(ao * 0 + .5), ab(gl)]), 'RGBA').resize((1024, 1024), Image.BOX).save(TEX / f'bike_motor_{name}_maske.png', optimize=True)
    # Weitere Stufen aus dem fertigen Netz: gleiches Bild, weniger Dreiecke, ohne Kleinteile
    P, _, U = (a.reshape(-1, 3, a.shape[1]) for a in ecken(o)); wahr = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1).sum() / 2; e1, e2 = U[:, 1] - U[:, 0], U[:, 2] - U[:, 0]; bild = np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]).sum() / 2; meter = math.sqrt(wahr / bild)
    aus = dict(nah=ecken(o)); print(name, 'Motor', len(P), 'Dreiecke,', round(wahr, 2), 'm²,', f'{bild:.0%} belegt,', f'{meter:.2f} m je Kante,', f'{(fehlt & ~leer).sum() / (~leer).sum():.1%} ohne Treffer')
    for st in ('mittel', 'fern'):
        k = o.copy(); k.data = o.data.copy(); bpy.context.collection.objects.link(k); b = bmesh.new(); b.from_mesh(k.data); b.verts.ensure_lookup_table(); offen = set(b.verts)
        while offen:
            z = [offen.pop()]; g = [z[0]]
            while z:
                for e in z.pop().link_edges:
                    for x in e.verts:
                        if x in offen: offen.discard(x); z.append(x); g.append(x)
            c = np.array([x.co for x in g])
            if np.linalg.norm(c.max(0) - c.min(0)) < KLEIN[st]: [b.verts.remove(x) for x in g]
        b.to_mesh(k.data); b.free(); aus[st] = ecken(grob(k, DREIECKE[st][name]))
    return aus, meter
