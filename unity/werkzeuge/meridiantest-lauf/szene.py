"""Zeichnet die Szenen aus Los.cs mit Blender (Cycles), damit man das Spiel vor dem Unity-Lauf sieht. Der Raum ist nur angedeutet, Erde, Figuren, Pfeile und Kamera kommen aus dem echten Programmcode.
Aufruf: dotnet run -c Release -- /tmp/szenen; python3 szene.py /tmp/szenen /tmp/szenen/bild [--nur=spiel,karte] [--proben=24] [--breit=1920]; node ../meridiantest-ui/bilder.cjs <Zielordner> --szenen=/tmp/szenen --jpg (legt die Anzeigen darüber)"""
import sys, os, struct, math, glob
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '../meridian'))
import bpy, figuren as F
from mathutils import Matrix, Vector
arg = lambda n, s: next((a.split('=')[1] for a in sys.argv if a.startswith(f'--{n}=')), s)
QUELLE, ZIEL = sys.argv[1], sys.argv[2]; TX = F.ZIEL + '/Texturen/'; NITS = 1 / 95
bl = lambda p: np.asarray(p)[..., [0, 2, 1]]  # Unity → Blender


class Leser:
    def __init__(s, pfad): s.d = open(pfad, 'rb').read(); s.i = 0
    def f(s, n=1): r = np.frombuffer(s.d, '<f4', n, s.i); s.i += 4 * n; return r if n > 1 else float(r[0])
    def z(s, n=1): r = np.frombuffer(s.d, '<i4', n, s.i); s.i += 4 * n; return int(r[0]) if n == 1 else r
    def t(s):
        n = k = 0
        while True:
            b = s.d[s.i]; s.i += 1; n |= (b & 127) << k; k += 7
            if b < 128: break
        s.i += n; return s.d[s.i - n:s.i].decode()
    def lage(s): return s.f(12).reshape(4, 3)


def matrix(l): m = np.eye(4); m[:3, 3] = bl(l[0]); m[:3, 0] = bl(l[1]); m[:3, 1] = bl(l[3]); m[:3, 2] = bl(l[2]); return Matrix(m)  # lokale Achsen: x, z, y wie die Punkte
MODELL = Matrix(((-1, 0, 0, 0), (0, -1, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
srgb = lambda c: [x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c]
def bild(t, pfad, roh=False): i = t.nodes.new('ShaderNodeTexImage'); i.image = bpy.data.images.load(pfad, check_existing=True); i.image.colorspace_settings.name = 'Non-Color' if roh else 'sRGB'; return i


def erdstoff(name, w):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; p = t.nodes['Principled BSDF']; farbe = srgb(w['basis'][:3]); L = t.links.new
    if name in ('land', 'meer'):
        i = bild(t, TX + f'erde/{name}_farbe.jpg'); x = t.nodes.new('ShaderNodeMix'); x.data_type = 'RGBA'; x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1; x.inputs[7].default_value = (*farbe, 1); L(i.outputs[0], x.inputs[6]); L(x.outputs[2], p.inputs['Base Color'])
        p.inputs['Roughness'].default_value = .64 if name == 'land' else .38
        if name == 'meer': p.inputs['Coat Weight'].default_value = .45; p.inputs['Coat Roughness'].default_value = .08
        else: n = bild(t, TX + 'erde/land_normal.jpg', True); k = t.nodes.new('ShaderNodeNormalMap'); L(n.outputs[0], k.inputs[1]); L(k.outputs[0], p.inputs['Normal'])
        p.inputs['Emission Color'].default_value = (*w['leucht'][:3], 1); p.inputs['Emission Strength'].default_value = NITS
    elif name == 'kante': p.inputs['Base Color'].default_value = (*srgb((.24, .185, .13)), 1); p.inputs['Roughness'].default_value = .55
    else:
        # Eigene Shader: Licht dazu, dahinter je nach Deckung dunkler. Beides steckt je Ecke in den Farben 'licht' und 'deckung'
        a = t.nodes.new('ShaderNodeEmission'); b = t.nodes.new('ShaderNodeBsdfTransparent'); s = t.nodes.new('ShaderNodeAddShader'); q = t.nodes.new('ShaderNodeVertexColor'); q.layer_name = 'licht'; d = t.nodes.new('ShaderNodeVertexColor'); d.layer_name = 'durch'
        L(d.outputs[0], b.inputs[0]); L(a.outputs[0], s.inputs[0]); L(b.outputs[0], s.inputs[1]); L(s.outputs[0], t.nodes['Material Output'].inputs[0]); L(q.outputs[0], a.inputs[0]); a.inputs[1].default_value = NITS
        if name == 'nacht':
            i = bild(t, TX + 'erde/staedte.jpg'); g = t.nodes.new('ShaderNodeGamma'); g.inputs[1].default_value = 3; L(i.outputs[0], g.inputs[0]); h = t.nodes.new('ShaderNodeVertexColor'); h.layer_name = 'stadt'
            x = t.nodes.new('ShaderNodeMix'); x.data_type = 'RGBA'; x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1; L(g.outputs[0], x.inputs[6]); L(h.outputs[0], x.inputs[7]); y = t.nodes.new('ShaderNodeMix'); y.data_type = 'RGBA'; y.blend_type = 'ADD'; y.inputs[0].default_value = 1; L(x.outputs[2], y.inputs[6]); L(q.outputs[0], y.inputs[7]); L(y.outputs[2], a.inputs[0])
    return m


stufe = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
def schein(name, w, uv, sonne):
    """Licht (Nits) und Durchlass je Ecke, wie in den Shadern."""
    if name == 'nacht':
        l = np.radians(uv[:, 0] * 360 - 169.5 - sonne); b = (uv[:, 1] - .5) * math.pi; hoch = np.cos(b) * np.cos(l); f = w['finster']; dunkel = np.maximum(stufe(.09, -.13, hoch), f); rand = np.exp(-hoch * hoch * 130) * (1 - f)
        return np.outer(dunkel, (.16 * 2.4, .3 * 2.4, 2.4)) + np.outer(rand, (4, 1.7, .56)), 1 - dunkel * .74, np.outer(stufe(.35, 1, dunkel) * 120, (1, .60, .26))
    c = w['farbe']; quer = np.abs(uv[:, 1] * 2 - 1); weg = uv[:, 0]
    if name == 'schatten': a = np.clip(1 - np.linalg.norm(uv * 2 - 1, axis=1), 0, 1) * c[3]; return np.outer(a * 0, (1, 1, 1)), 1 - a, None
    if name == 'wirbel':
        e = uv * 2 - 1; r = np.linalg.norm(e, axis=1); v = np.arctan2(e[:, 1], e[:, 0]) + 5.2 * np.log(r + .06); a = np.maximum(np.clip(.2 + .8 * np.cos(v * 2), 0, 1), stufe(.34, .16, r) * .8) * stufe(.035, .1, r) * stufe(1, .6, r) * .93; return np.outer(a * 95, (.9, .95, 1)), 1 - a, None
    if w['muster'] < .5: k = 1 - quer; a = stufe(0, .55, k) * (.55 + .45 * stufe(.45, 1, k))
    elif w['muster'] < 1.5: a = stufe(1, .62, np.hypot(((weg / .115) % 1 - .5) * .115 / .0375, quer))
    else: s = (weg / .26 + quer * .32) % 1; a = stufe(1, .8, quer) * (.42 + .58 * stufe(.4, .52, s) * stufe(1, .88, s))
    a = a * c[3]; return np.outer(a * w['nits'], c[:3]), 1 - a * .5, None


def netz(name, lage, p, n, uv, teile, sonne):
    for w, ecken in teile:
        if len(ecken) == 0 or w['name'] == 'funken' and w['farbe'][3] <= 0: continue
        f = ecken.reshape(-1, 3)[:, ::-1]; nutz, neu = np.unique(f, return_inverse=True); f = neu.reshape(-1, 3); q, u = p[nutz], uv[nutz]
        if w['name'] in ('nacht', 'band'): q = q + n[nutz] * (.004 if w['name'] == 'nacht' else 0)
        me = bpy.data.meshes.new(name)
        if w['name'] == 'band' or w['name'] == 'wirbel':  # feiner teilen, das Muster steht hier je Ecke
            for _ in range(2 if len(f) < 60000 else 1):
                a, b, c = f.T; k = len(q); q = np.vstack([q, (q[a] + q[b]) / 2, (q[b] + q[c]) / 2, (q[c] + q[a]) / 2]); u = np.vstack([u, (u[a] + u[b]) / 2, (u[b] + u[c]) / 2, (u[c] + u[a]) / 2]); m = len(f); i = np.arange(m); x, y, z = k + i, k + m + i, k + 2 * m + i; f = np.vstack([np.c_[a, x, z], np.c_[x, b, y], np.c_[z, y, c], np.c_[x, y, z]])
        me.vertices.add(len(q)); me.vertices.foreach_set('co', bl(q).astype('f').ravel()); me.loops.add(f.size); me.loops.foreach_set('vertex_index', f.ravel().astype('i')); me.polygons.add(len(f)); me.polygons.foreach_set('loop_start', np.arange(0, f.size, 3, 'i')); me.update(calc_edges=True); me.polygons.foreach_set('use_smooth', np.ones(len(f), bool)); me.uv_layers.new().data.foreach_set('uv', u[f.ravel()].astype('f').ravel())
        if w['name'] in ('nacht', 'band', 'wirbel', 'funken', 'schatten'):
            licht, durch, stadt = schein(w['name'], w, u, sonne)
            for k, v in (('licht', licht), ('durch', np.repeat(durch[:, None], 3, 1)), ('stadt', stadt)):
                if v is not None: me.color_attributes.new(k, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', np.c_[v, np.ones(len(v))].astype('f').ravel())
        me.materials.append(erdstoff(w['name'], w)); o = bpy.data.objects.new(name, me); o.matrix_world = matrix(lage); bpy.context.collection.objects.link(o)
        if w['name'] in ('nacht', 'band', 'wirbel', 'funken'): o.visible_shadow = False


vorlagen = {}
def figur(name, lack, lage):
    k = (name, lack)
    if k not in vorlagen:
        o = F.hole(name, max(lack, 0)); bpy.context.view_layer.update(); h = max((o.matrix_world @ v.co).z for v in o.data.vertices); s = (F.HOEHE[name] * (.5 if name == 'wuerfel' else 1)) / h if name in F.HOEHE else 1
        if lack < 0:
            for i, m in enumerate(o.data.materials):
                if m.name.startswith('Lack'): z = m.copy(); z.name = 'Zinn'; b = z.node_tree.nodes['Principled BSDF']; b.inputs['Metallic'].default_value = .7; [setattr(n.inputs[7], 'default_value', (.27, .27, .26, 1)) for n in z.node_tree.nodes if n.type == 'MIX']; o.data.materials[i] = z
        vorlagen[k] = (o.data, Matrix.Scale(s, 4) @ o.matrix_world.copy()); bpy.data.objects.remove(o)
    d, m = vorlagen[k]; o = bpy.data.objects.new(name, d); o.matrix_world = matrix(lage) @ MODELL @ m; bpy.context.collection.objects.link(o); return o


def raum():
    """Saal der Sternwarte in groben Zügen, Maße aus BauplanRaum.cs."""
    def dreh(name, profil, farbe=None, glatt=.4, metall=0, tex=None):
        w = np.linspace(0, 2 * math.pi, 145); p = [(r * math.sin(x), r * math.cos(x), y) for r, y in profil for x in w]; f = [(j * 145 + i, j * 145 + i + 1, (j + 1) * 145 + i + 1, (j + 1) * 145 + i) for j in range(len(profil) - 1) for i in range(144)]
        me = bpy.data.meshes.new(name); me.from_pydata(p, [], f); m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Roughness'].default_value = 1 - glatt; b.inputs['Metallic'].default_value = metall
        if farbe: b.inputs['Base Color'].default_value = (*srgb(farbe), 1)
        if tex:
            u = me.uv_layers.new(); r = [.4925 * (1 - math.atan2(y - 2.6, x) / (math.pi / 2)) for x, y in profil]
            for l in me.loops: j, i = divmod(l.vertex_index, 145); u.data[l.index].uv = (.5 + math.sin(w[i]) * r[j], .5 + math.cos(w[i]) * r[j])
            i1 = bild(m.node_tree, TX + 'kuppel/color.jpg'); i2 = bild(m.node_tree, TX + 'kuppel/leucht.jpg'); m.node_tree.links.new(i1.outputs[0], b.inputs['Base Color']); m.node_tree.links.new(i2.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = 42 * NITS
        me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool)); me.materials.append(m); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); o.visible_shadow = False
    B = -8.2; gold = (.93, .76, .5)
    dreh('Boden', [(.01, B), (30, B)], (.16, .11, .08), .6); dreh('Ring', [(11, B + .02), (11.25, B + .02)], gold, .7, 1); dreh('Ring2', [(14, B + .02), (14.25, B + .02)], gold, .7, 1); dreh('Marmor', [(11.25, B + .01), (14, B + .01)], (.13, .17, .19), .75)
    dreh('Wand', [(30, B), (30, 1.4), (29.6, 1.7), (28.9, 2.5)], (.13, .225, .255), .42); dreh('Leiste', [(28.9, 2.55), (28.8, 2.8)], gold, .7, 1); dreh('Kuppel', [(30 * math.cos(math.radians(g)), 2.6 + 30 * math.sin(math.radians(g))) for g in np.linspace(0, 89.8, 25)], tex=True)
    rund = lambda g, r, y: (r * math.sin(math.radians(g)), r * math.cos(math.radians(g)), y)
    def stell(name, g, r, y, w, s): o = F.hole(name); o.matrix_world = Matrix.Translation(rund(g, r, y)) @ Matrix.Rotation(-math.radians(w), 4, 'Z') @ MODELL @ Matrix.Scale(s, 4) @ o.matrix_world; o.visible_shadow = False
    stell('teleskop', 43, 23, B + .45, 66, 1); stell('armillar', -49, 21.5, B + 2.4, 25, 1.15)
    for g in (-64, -52, -40, -28, -16, -4, 8, 20): stell('regal', g, 29, B, g + 180, 1)
    for g in (-58, -34, -10, 14, 56): lampe(rund(g, 26.6, B + 7.6), 520, (1, .62, .32), 1.2, 'POINT')
    lampe(rund(38, 19, B + 3.4), 90, (1, .62, .32), 1, 'POINT'); lampe(rund(-42, 19, B + 6.4), 90, (1, .62, .32), 1, 'POINT')


def lampe(ort, watt, farbe, gross, art='AREA', ziel=(0, 0, 0)):
    l = bpy.data.lights.new('l', art); l.energy = watt; l.color = farbe
    if art == 'AREA': l.size = gross
    elif art == 'SUN': l.angle = gross
    else: l.shadow_soft_size = gross
    o = bpy.data.objects.new('l', l); bpy.context.collection.objects.link(o); o.location = ort; o.rotation_euler = (Vector(ziel) - Vector(ort)).to_track_quat('-Z', 'Y').to_euler(); return o


def zeichne(name):
    bpy.ops.wm.read_factory_settings(use_empty=True); vorlagen.clear(); s = Leser(f'{QUELLE}/{name}.szene'); sz = bpy.context.scene; kam = s.lage(); fov = s.f(); sonne = s.f(); gestell = s.lage(); arm = s.lage(); raum()
    for n, l in (('ring', gestell), ('sonne', arm)): o = F.hole(n); o.matrix_world = matrix(l) @ MODELL @ o.matrix_world; o.visible_shadow = n == 'ring'
    zahl = s.z()
    for _ in range(zahl): n = s.t(); m = s.t(); figur(n, int(m[4:]) if m.startswith('Lack') else 0, s.lage())
    for _ in range(s.z()):
        n = s.t(); l = s.lage(); k = s.z(); p, nn, uv = s.f(3 * k).reshape(-1, 3), s.f(3 * k).reshape(-1, 3), s.f(2 * k).reshape(-1, 2); teile = []
        for _ in range(s.z()): w = dict(name=s.t(), basis=s.f(4), leucht=s.f(4), farbe=s.f(4), nits=s.f(), muster=s.f(), finster=s.f()); e = s.z(); teile.append((w, s.z(e) if e > 1 else np.zeros(0, int)))
        netz(n, l, p, nn, uv, teile, sonne)
    richt = lambda hoehe, g: Vector((math.sin(math.radians(g)) * math.cos(math.radians(hoehe)), math.cos(math.radians(g)) * math.cos(math.radians(hoehe)), math.sin(math.radians(hoehe)))) * 40
    lampe(richt(31, 208), 350 * NITS, (1, .93, .85), math.radians(3), 'SUN'); lampe(richt(6, 146), 105 * NITS, (1, .95, .88), .1, 'SUN'); lampe((14.8, 18.9, 15), 5200, (.55, .72, 1), 2)
    lampe((-13, -25, 9), 900, (.8, .9, 1), 9); lampe((18, -20, 3), 500, (1, .8, .56), 6)
    w = bpy.data.worlds.new('w'); sz.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.24, .27, .32, 1)
    c = bpy.data.cameras.new('k'); k = bpy.data.objects.new('k', c); bpy.context.collection.objects.link(k); sz.camera = k; k.location = bl(kam[0]); r, u, v = bl(kam[1]), bl(kam[2]), bl(kam[3]); k.matrix_world = Matrix(((r[0], u[0], -v[0], k.location[0]), (r[1], u[1], -v[1], k.location[1]), (r[2], u[2], -v[2], k.location[2]), (0, 0, 0, 1)))
    c.sensor_fit = 'VERTICAL'; c.angle = math.radians(fov); c.dof.use_dof = True; c.dof.focus_distance = max(2, float(np.linalg.norm(kam[0])) - 5 if name not in ('karte', 'rollt') else float(np.linalg.norm(kam[0]))); c.dof.aperture_fstop = .35
    B = int(arg('breit', '1920')); sz.render.engine = 'CYCLES'; sz.cycles.samples = int(arg('proben', '24')); sz.cycles.use_denoising = True; sz.cycles.max_bounces = 5; sz.cycles.transparent_max_bounces = 16; sz.render.resolution_x, sz.render.resolution_y = B, B * 9 // 16; sz.view_settings.view_transform = 'AgX'; sz.view_settings.look = 'AgX - Medium High Contrast'; sz.view_settings.exposure = .35
    sz.render.image_settings.file_format = 'JPEG'; sz.render.image_settings.quality = 93; sz.render.filepath = os.path.join(ZIEL, name + '.jpg'); bpy.ops.render.render(write_still=True); print('FERTIG', name, zahl, 'Figuren', flush=True)


F.FARBE.update(Buchrot=(.055, .01, .008, 0, .6), Buchblau=(.01, .018, .036, 0, .6), Buchgruen=(.011, .027, .018, 0, .6), Buchbraun=(.06, .027, .011, 0, .6), Pergament=(.2, .14, .08, 0, .7))
if __name__ == '__main__':
    import addon_utils; bpy.ops.wm.read_factory_settings(use_empty=True); addon_utils.enable('io_scene_fbx'); os.makedirs(ZIEL, exist_ok=True)
    for p in sorted(glob.glob(QUELLE + '/*.szene')):
        n = os.path.basename(p)[:-6]
        if not arg('nur', '') or n in arg('nur', '').split(','): zeichne(n)
