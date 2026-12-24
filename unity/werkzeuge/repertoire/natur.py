"""Gemeinsame Helfer für die Natur-Modelle des Unity-Repertoires (läuft in Blender).

Aufruf der Skripte immer:  flock /tmp/blender.lock blender -b -Y --python <skript> -- <werte>
Rohdaten liegen in ROH/<polyhaven-id>/ (blend + textures), Zwischenstände in ARB, Ergebnisse in ZIEL/<id>/.
"""
import bpy, os, math, random
import numpy as np
from mathutils import Vector, Matrix

ROH = os.environ.get('NATUR_ROH', '/tmp/roh')
ARB = os.environ.get('NATUR_ARBEIT', '/tmp/natur')
HIER = os.path.dirname(os.path.abspath(__file__))
ZIEL = os.path.normpath(os.path.join(HIER, '../../GameCreationHub/Assets/Basis/Repertoire/Eigen'))


def leer():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def hole(quelle, namen):
    """Holt Netze aus einer Rohdatei, ohne die ganze Datei zu öffnen."""
    pfad = f'{ROH}/{quelle}/{quelle}.blend'
    with bpy.data.libraries.load(pfad, link=False) as (a, b):
        b.objects = [n for n in namen if n in a.objects]
    neu = []
    for o in b.objects:
        o.parent = None
        o.matrix_world = Matrix.Identity(4)
        o.modifiers.clear()
        bpy.context.scene.collection.objects.link(o)
        neu.append(o)
    return neu


def bild(pfad, daten=False):
    b = bpy.data.images.load(pfad, check_existing=True)
    if not (daten and pfad.endswith('_diff.png')): b.colorspace_settings.name = 'Non-Color' if daten else 'sRGB'
    b.alpha_mode = 'CHANNEL_PACKED'
    return b


def textur(quelle, platz, art):
    o = f'{ROH}/{quelle}/textures'
    for e in ('png', 'jpg', 'exr'):
        p = f'{o}/{platz}_{art}_2k.{e}'
        if os.path.exists(p):
            return p


def back_stoff(name, farbe=None, alpha=None, normal=None, grund=(.12, .08, .05), ton=(1, 1, 1)):
    """Leuchtender Stoff zum Backen. Schalter „modus“: 0 Farbe, 1 Normale im Kamerabild, 2 Schatten (AO)."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree; t.nodes.clear(); L = t.links
    aus = t.nodes.new('ShaderNodeOutputMaterial'); em = t.nodes.new('ShaderNodeEmission')
    f = t.nodes.new('ShaderNodeRGB'); f.outputs[0].default_value = (*grund, 1); f_aus = f.outputs[0]
    if farbe:
        i = t.nodes.new('ShaderNodeTexImage'); i.image = bild(farbe); f_aus = i.outputs[0]
    mt = t.nodes.new('ShaderNodeVectorMath'); mt.operation = 'MULTIPLY'; mt.inputs[1].default_value = ton
    L.new(f_aus, mt.inputs[0])
    ao = t.nodes.new('ShaderNodeAmbientOcclusion'); ao.samples = 4; ao.name = 'ao'; ao.inputs['Distance'].default_value = .5
    ab = t.nodes.new('ShaderNodeMapRange'); ab.inputs['To Min'].default_value = .5; L.new(ao.outputs['AO'], ab.inputs[0])
    fa = t.nodes.new('ShaderNodeVectorMath'); fa.operation = 'SCALE'; L.new(mt.outputs[0], fa.inputs[0]); L.new(ab.outputs[0], fa.inputs['Scale'])
    geo = t.nodes.new('ShaderNodeNewGeometry'); n_aus = geo.outputs['Normal']
    if normal:
        i = t.nodes.new('ShaderNodeTexImage'); i.image = bild(normal, True)
        nm = t.nodes.new('ShaderNodeNormalMap'); L.new(i.outputs[0], nm.inputs['Color']); n_aus = nm.outputs[0]
    # Weltrichtung → Kamerarichtung; was von der Kamera weg zeigt, wird umgeklappt.
    vt = t.nodes.new('ShaderNodeVectorTransform'); vt.vector_type = 'NORMAL'; vt.convert_from = 'WORLD'; vt.convert_to = 'CAMERA'; L.new(n_aus, vt.inputs[0])
    sx = t.nodes.new('ShaderNodeSeparateXYZ'); L.new(vt.outputs[0], sx.inputs[0])
    az = t.nodes.new('ShaderNodeMath'); az.operation = 'ABSOLUTE'; L.new(sx.outputs[2], az.inputs[0])
    cx = t.nodes.new('ShaderNodeCombineXYZ'); L.new(sx.outputs[0], cx.inputs[0]); L.new(sx.outputs[1], cx.inputs[1]); L.new(az.outputs[0], cx.inputs[2])
    nn = t.nodes.new('ShaderNodeVectorMath'); nn.operation = 'MULTIPLY_ADD'; nn.inputs[1].default_value = (.5,) * 3; nn.inputs[2].default_value = (.5,) * 3; L.new(cx.outputs[0], nn.inputs[0])
    for modus, q in enumerate((fa.outputs[0], nn.outputs[0], ao.outputs['AO'])):
        r = t.nodes.new('NodeReroute'); r.name = f'modus{modus}'; L.new(q, r.inputs[0])
    if alpha:
        i = t.nodes.new('ShaderNodeTexImage'); i.image = bild(alpha, True)
        tr = t.nodes.new('ShaderNodeBsdfTransparent'); mx = t.nodes.new('ShaderNodeMixShader')
        st = t.nodes.new('ShaderNodeMath'); st.operation = 'GREATER_THAN'; st.inputs[1].default_value = .35; L.new(i.outputs[1 if alpha.endswith('_diff.png') else 0], st.inputs[0])
        L.new(st.outputs[0], mx.inputs[0]); L.new(tr.outputs[0], mx.inputs[1]); L.new(em.outputs[0], mx.inputs[2]); L.new(mx.outputs[0], aus.inputs[0])
    else:
        L.new(em.outputs[0], aus.inputs[0])
    em.name = 'leucht'; m['back'] = 1
    return m


def backe(ordner, name, ort, blick, breite, hoehe, px, proben=32, ao_weite=.5):
    """Senkrechtes Kamerabild der Szene in drei Schichten: _farbe (mit Alpha), _normal, _ao."""
    s = bpy.context.scene; os.makedirs(ordner, exist_ok=True)
    c = bpy.data.objects.new('kam', bpy.data.cameras.new('kam')); s.collection.objects.link(c); s.camera = c
    c.data.type = 'ORTHO'; c.data.ortho_scale = max(breite, hoehe); c.data.clip_end = 500
    c.location = ort; c.rotation_euler = blick
    r = s.render; r.engine = 'CYCLES'; r.resolution_x, r.resolution_y = px; r.resolution_percentage = 100; r.film_transparent = True
    s.cycles.samples = proben; s.cycles.use_denoising = False; s.cycles.transparent_max_bounces = 64; s.cycles.max_bounces = 1; s.cycles.use_adaptive_sampling = False
    s.render.filter_size = .8
    r.image_settings.file_format = 'PNG'; r.image_settings.color_mode = 'RGBA'
    for modus, art in enumerate(('farbe', 'normal', 'ao')):
        s.view_settings.view_transform = 'Standard' if modus == 0 else 'Raw'
        s.cycles.samples = proben if modus != 1 else max(8, proben // 2)
        for m in bpy.data.materials:
            if m.get('back'):
                t = m.node_tree; t.links.new(t.nodes[f'modus{modus}'].outputs[0], t.nodes['leucht'].inputs[0]); t.nodes['ao'].inputs['Distance'].default_value = ao_weite
        r.filepath = f'{ordner}/{name}_{art}.png'; bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(c)


class Netz:
    """Sammelt Punkte, Flächen, Normalen und Bildstellen und macht daraus ein Blender-Objekt."""

    def __init__(self):
        self.p, self.n, self.u, self.f, self.m = [], [], [], [], []
        self.zahl = 0

    def dazu(self, p, n, uv, f, stoff):
        p = np.asarray(p, float); n = np.asarray(n, float); f = np.asarray(f, int)
        # Flächen so drehen, dass ihre Vorderseite zur Normale passt (sonst klappt HDRP sie falsch um).
        a, b, c = p[f[:, 0]], p[f[:, 1]], p[f[:, 2]]
        falsch = np.einsum('ij,ij->i', np.cross(b - a, c - a), n[f].mean(1)) < 0
        f = f.copy(); f[falsch] = f[falsch][:, ::-1]
        self.p.append(p); self.n.append(n); self.u.append(np.asarray(uv, float)); self.f.append(f + self.zahl); self.m.append(np.full(len(f), stoff)); self.zahl += len(p)

    def gitter(self, p, n, uv, stoff):
        """p, n: [i][j][3], uv: [i][j][2] → Dreiecke."""
        p = np.asarray(p, float); i, j = p.shape[:2]
        idx = np.arange(i * j).reshape(i, j)
        a, b, c, d = idx[:-1, :-1].ravel(), idx[1:, :-1].ravel(), idx[1:, 1:].ravel(), idx[:-1, 1:].ravel()
        self.dazu(p.reshape(-1, 3), np.asarray(n, float).reshape(-1, 3), np.asarray(uv, float).reshape(-1, 2), np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)]), stoff)

    def rohr(self, linie, radien, seiten, stoff, kachel=1., umf=1, drall=0., wurzel=None):
        """Ast oder Stamm entlang einer Linie. wurzel(winkel, i) = Faktor auf den Radius."""
        linie = np.asarray(linie, float); k = len(linie)
        t = np.gradient(linie, axis=0); t /= np.linalg.norm(t, axis=1)[:, None] + 1e-9
        hilf = np.array([1., 0, 0]) if abs(t[0][2]) > .7 else np.array([0, 0, 1.])
        lg = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(linie, axis=0), axis=1))])
        w = np.linspace(0, 2 * math.pi, seiten + 1)
        P, N, U = [], [], []
        for i in range(k):
            x = np.cross(hilf, t[i]); x /= np.linalg.norm(x); y = np.cross(t[i], x)
            fak = np.array([wurzel(a, i) if wurzel else 1. for a in w])
            r = np.outer(np.cos(w), x) + np.outer(np.sin(w), y)
            P.append(linie[i] + r * (radien[i] * fak)[:, None]); N.append(r); U.append(np.stack([w / (2 * math.pi) * umf, np.full(seiten + 1, lg[i] / kachel)], 1))
        self.gitter(P, N, U, stoff)

    def stelle(self, verschub=(0, 0, 0), boden=False):
        """Verschieben; boden=True drückt alles unter 0 auf den Boden (tiefe Äste liegen auf, der Lader stellt die Unterkante auf den Boden)."""
        for p in self.p:
            p += np.asarray(verschub, float)
            if boden: p[:, 2] = np.maximum(p[:, 2], 0)

    def mittig(self, stoff, uv):
        """Der Lader nimmt die Mitte der Hülle als Standpunkt. Zwei 1-mm-Dreiecke an einer durchsichtigen Bildstelle machen die Hülle gleich weit
        zu allen Seiten, damit der Stamm genau in der Mitte steht (Stamm-Säule, Drehung, Stufenwechsel)."""
        p = np.concatenate(self.p); w = np.abs(p[:, :2]).max(0); z = p[:, 2].max() * .5
        for s in (-1, 1):
            e = np.array([s * w[0], s * w[1], z]); self.dazu([e, e - [s * .001, 0, 0], e - [0, 0, .001]], [[0, 0, 1.]] * 3, [uv] * 3, [[0, 1, 2]], stoff)

    def objekt(self, name, stoffe):
        p = np.concatenate(self.p); n = np.concatenate(self.n); u = np.concatenate(self.u); f = np.concatenate(self.f); m = np.concatenate(self.m)
        n /= np.linalg.norm(n, axis=1)[:, None] + 1e-9
        da = sorted(set(m.tolist())); me = bpy.data.meshes.new(name)
        me.from_pydata(p.tolist(), [], f.tolist())
        for s in da: me.materials.append(stoffe[s])
        me.polygons.foreach_set('material_index', np.searchsorted(da, m).astype(np.int32))
        me.polygons.foreach_set('use_smooth', np.ones(len(f), bool))
        e = np.empty(len(me.loops), np.int32); me.loops.foreach_get('vertex_index', e)
        me.uv_layers.new(name='UVMap').data.foreach_set('uv', u[e].astype(np.float32).ravel())
        me.normals_split_custom_set_from_vertices(n.tolist())
        o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
        return o


def stoff(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


def dreiecke(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def speichere(id, obs):
    """Schreibt <id>.fbx mit Unity-Achsen, 1 Einheit = 1 m."""
    z = f'{ZIEL}/{id}'; os.makedirs(z + '/textures', exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.export_scene.fbx(filepath=f'{z}/{id}.fbx', use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, mesh_smooth_type='OFF', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
    for o in obs: print('NETZ', id, o.name, dreiecke(o), [round(x, 2) for x in o.dimensions], flush=True)


def verkleinere(o, ziel):
    """Dreiecke auf ziel verringern (Bildnähte bleiben erhalten)."""
    n = dreiecke(o)
    if n <= ziel: return o
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = ziel / n; m.use_collapse_triangulate = True
    bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.modifier_apply(modifier='d')
    return o


def zerlege(o):
    """Netz als Felder: Punkte, Normalen, Bildstellen, Dreiecke – an Bildnähten getrennt."""
    me = o.data; me.calc_loop_triangles(); k = len(me.loops)
    e = np.empty(k, np.int32); me.loops.foreach_get('vertex_index', e); u = np.empty(k * 2, np.float32); me.uv_layers[0].uv.foreach_get('vector', u); u = u.reshape(-1, 2)
    v = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', v); v = v.reshape(-1, 3); n = np.empty(k * 3, np.float32); me.corner_normals.foreach_get('vector', n); n = n.reshape(-1, 3)
    t = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get('loops', t)
    sch, inv = np.unique(np.column_stack([e, np.round(u * 8192), np.round(n * 6)]), axis=0, return_inverse=True); inv = inv.ravel(); ve = sch[:, 0].astype(int)
    uu = np.zeros((len(sch), 2)); uu[inv] = u; nn = np.zeros((len(sch), 3)); nn[inv] = n
    return v[ve].astype(float), nn, uu, inv[t.reshape(-1, 3)]
