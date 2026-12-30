"""Vorschau ohne Unity (Blender Cycles): python3 schau.py <bike> <blick,blick…> [Steck=art …]. Blicke: ego cockpit vorn hinten seite links nah_motor"""
import sys, os, json, pathlib, re, warnings; warnings.simplefilter("ignore"); sys.path.insert(0, str(pathlib.Path(__file__).parent))
from teile import *
HIER = pathlib.Path(__file__).resolve().parent; SPIEL = HIER.parents[1] / 'GameCreationHub/Assets/Spiele/motocross'; AUS = pathlib.Path(os.environ.get('BIKE_ARBEIT', '/tmp/motocross-bike')); AUS.mkdir(exist_ok=True)
S = json.loads((SPIEL / 'Bike/stoffe.json').read_text()); STOFFE = S['stoffe']
def farben():
    t = (SPIEL / 'Laufzeit/Bikes.cs').read_text(); o = {}
    for b in re.findall(r'id = "(\w+)".*?balken', t, re.S): pass
    for m in re.finditer(r'id = "(\w+)"(.*?)ziffer = "(#\w+)"', t, re.S): o[m[1]] = dict(re.findall(r'(\w+) = "(#\w+)"', m[2]), ziffer=m[3])
    return o
FARBEN = farben()
def lin(h): return tuple((c / 12.92 if c < .04045 else ((c + .055) / 1.055) ** 2.4) for c in (int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)))
def stoff(n, bike):
    m = bpy.data.materials.new(n); m.use_nodes = True; T = m.node_tree; b = T.nodes['Principled BSDF']; tex = SPIEL / 'Texturen'
    def bild(p, linear=False): i = T.nodes.new('ShaderNodeTexImage'); i.image = bpy.data.images.load(str(p)); i.image.colorspace_settings.name = 'Non-Color' if linear else 'sRGB'; return i
    def gekachelt(p, mal, linear): i = bild(p, linear); q = T.nodes.new('ShaderNodeUVMap'); s = T.nodes.new('ShaderNodeVectorMath'); s.operation = 'SCALE'; s.inputs[3].default_value = mal; T.links.new(q.outputs[0], s.inputs[0]); T.links.new(s.outputs[0], i.inputs[0]); return i
    def normal(p, st, mal=1):
        i = bild(p, True); k = T.nodes.new('ShaderNodeNormalMap'); k.inputs[0].default_value = st; T.links.new(i.outputs[0], k.inputs[1]); T.links.new(k.outputs[0], b.inputs['Normal']); q = T.nodes.new('ShaderNodeUVMap'); s = T.nodes.new('ShaderNodeVectorMath'); s.operation = 'SCALE'; s.inputs[3].default_value = mal; T.links.new(q.outputs[0], s.inputs[0]); T.links.new(s.outputs[0], i.inputs[0])
    if n == 'lack':
        p = tex / f'bike_{bike}_farbe.jpg'
        if p.exists():
            T.links.new(bild(p).outputs[0], b.inputs['Base Color']); normal(tex / f'bike_{bike}_normal.jpg', 1)
        else: b.inputs['Base Color'].default_value = (*lin(FARBEN[bike]['farbe']), 1)
        b.inputs['Roughness'].default_value = .30; return m
    f, gl, me, nb, ka, st, *mehr = STOFFE[n]
    if f.startswith('@'): f = FARBEN[bike][f[1:]]
    if f.startswith('bild:'):
        p = tex / f'bike_{f[5:]}' if '.' in f else tex / f'bike_{f[5:]}.png'
        if p.exists(): T.links.new(gekachelt(p, ka, False).outputs[0], b.inputs['Base Color'])
    else: b.inputs['Base Color'].default_value = (*lin(f), 1)
    b.inputs['Roughness'].default_value = 1 - gl; b.inputs['Metallic'].default_value = me  # HDRP: Rauheit = 1 − Glätte (wahrgenommen), wie Principled
    if n == 'leucht': b.inputs['Emission Color'].default_value = (*lin(f), 1); b.inputs['Emission Strength'].default_value = 3
    if mehr:  # HDRP-Maske: Metall, Verdeckung, –, Glätte
        i = gekachelt(tex / f'bike_{mehr[0]}', ka, True); i.image.alpha_mode = 'CHANNEL_PACKED'; q = T.nodes.new('ShaderNodeSeparateColor'); T.links.new(i.outputs[0], q.inputs[0]); T.links.new(q.outputs[0], b.inputs['Metallic']); z = T.nodes.new('ShaderNodeMath'); z.operation = 'SUBTRACT'; z.inputs[0].default_value = 1; T.links.new(i.outputs[1], z.inputs[1]); T.links.new(z.outputs[0], b.inputs['Roughness'])
    p = tex / (f'bike_{nb}' if '.' in nb else f'bike_{nb}_normal.png')
    if nb and p.exists(): normal(p, st, ka)
    return m
def szene(hell=.8, sonne=3.0, dreh=(48, 0, 150)):
    bpy.ops.wm.read_factory_settings(use_empty=True); w = bpy.data.worlds.new('w'); s = bpy.context.scene; s.world = w; w.use_nodes = True; n = w.node_tree.nodes; e = n.new('ShaderNodeTexEnvironment'); e.image = bpy.data.images.load(str(HIER.parents[2] / 'assets/library/himmel/mittag_wolken/sky.hdr')); w.node_tree.links.new(e.outputs[0], n['Background'].inputs[0]); n['Background'].inputs[1].default_value = hell
    l = bpy.data.lights.new('s', 'SUN'); l.energy = sonne; l.angle = .01; l.color = (1, .93, .82); o = bpy.data.objects.new('s', l); o.rotation_euler = [math.radians(a) for a in dreh]; bpy.context.collection.objects.link(o)
    bpy.ops.mesh.primitive_plane_add(size=60); m = bpy.data.materials.new('erde'); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (.16, .105, .065, 1); b.inputs['Roughness'].default_value = .95; bpy.context.object.data.materials.append(m)
def rueckseiten(m):
    """Prüfansicht (RUECK=1): was Unity wegließe, weil es falsch herum liegt, leuchtet rosa"""
    T = m.node_tree; a = T.nodes['Material Output'].inputs[0]; e = T.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = (1, 0, .6, 1); e.inputs[1].default_value = 3; x = T.nodes.new('ShaderNodeMixShader'); g = T.nodes.new('ShaderNodeNewGeometry'); v_ = a.links[0].from_socket; T.links.new(g.outputs['Backfacing'], x.inputs[0]); T.links.new(v_, x.inputs[1]); T.links.new(e.outputs[0], x.inputs[2]); T.links.new(x.outputs[0], a); return m
def zeige(liste, bike, wahl={}, lenk=0):
    sam = {}
    for wo, bs, st, ar, N in liste:
        if bs and bike not in bs or ar and wahl.get(st, 'serie') not in ar: continue
        for m, l in N.t.items(): sam.setdefault(m, []).extend(l)
    z = 0
    for a, b in S['gleich'].items():
        if a in sam: sam.setdefault(b, []).extend(sam.pop(a))
    for st, ar, a, b in S['tausch']:
        if wahl.get(st) == ar and a in sam: sam.setdefault(b, []).extend(sam.pop(a))
    for m, l in sam.items():
        P, Q, U = (np.concatenate([x[i] for x in l]) for i in range(3)); P, Q, U = (a.reshape(-1, 3, a.shape[1])[:, ::-1].reshape(-1, a.shape[1]) for a in (P, Q, U)); k = len(P) // 3; z += k
        me = bpy.data.meshes.new(m); me.from_pydata(P[:, [0, 2, 1]].tolist(), [], np.arange(k * 3).reshape(-1, 3).tolist()); me.polygons.foreach_set('use_smooth', [True] * k); me.normals_split_custom_set(Q[:, [0, 2, 1]].tolist()); uv = me.uv_layers.new(); uv.data.foreach_set('uv', U.astype(np.float32).ravel()); me.materials.append(rueckseiten(stoff(m, bike)) if os.environ.get('RUECK') else stoff(m, bike)); bpy.context.collection.objects.link(bpy.data.objects.new(m, me))
    return z
BLICK = dict(ego=((0, 1.60, -.50), (0, 1.60 - math.tan(math.radians(24)), .50), 72), cockpit=((.0, 1.50, -.22), (0, 1.10, .27), 46), griff=((.10, 1.42, -.10), (.27, 1.14, .27), 40), griffl=((-.10, 1.42, -.10), (-.27, 1.14, .27), 40), vorn=((1.75, 1.15, 1.75), (0, .60, .03), 40), hinten=((-1.65, 1.05, -1.9), (0, .60, 0), 40), hintenr=((1.65, 1.05, -1.9), (0, .60, 0), 40), seite=((3.1, .75, 0), (0, .60, 0), 40), links=((-3.1, .75, 0), (0, .60, 0), 40), motor=((1.0, .75, .45), (0, .58, .0), 40), motorl=((-1.0, .75, .45), (0, .58, .0), 40), rad=((.6, .7, -1.5), (0, .4, -.70), 40), front=((.9, 1.35, 1.35), (0, .95, .35), 40))
GROSS = float(os.environ.get('GROSS', 1))
def foto(datei, blick, b=int(1000 * GROSS), h=int(625 * GROSS), proben=10):
    s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.samples = proben; s.cycles.use_denoising = True; s.cycles.max_bounces = 3; s.view_settings.view_transform = 'AgX'; s.view_settings.look = 'AgX - Medium High Contrast'; von, auf, fov = BLICK[blick]; t = lambda p: Vector((p[0], p[2], p[1])); c = bpy.data.cameras.new('k'); c.sensor_fit = 'VERTICAL'; c.angle = math.radians(fov); c.clip_start = .02; o = bpy.data.objects.new('k', c); bpy.context.collection.objects.link(o); o.location = t(von); o.rotation_euler = (t(auf) - t(von)).to_track_quat('-Z', 'Y').to_euler(); s.camera = o; s.render.resolution_x = b; s.render.resolution_y = h; s.render.image_settings.file_format = 'JPEG'; s.render.image_settings.quality = 90; s.render.filepath = str(AUS / datei); bpy.ops.render.render(write_still=True)
if __name__ == '__main__':
    bike, blicke = sys.argv[1], sys.argv[2].split(','); wahl = dict(a.split('=') for a in sys.argv[3:] if '=' in a); stufe = 0 if 'fern' in sys.argv else .5 if 'mittel' in sys.argv else 1; l = motorrad(stufe); szene(); print(bike, zeige(l, bike, wahl), 'Dreiecke')
    for b in blicke:
        bpy.data.objects['s'].rotation_euler = [math.radians(a) for a in ((48, 0, 210) if b in ('links', 'motorl', 'hinten') else (48, 0, 150))]  # Licht von der Seite, die man sieht
        foto('_'.join([bike, b] + list(wahl.values()) + ([STUFE[stufe]] if stufe < 1 else [])) + '.jpg', b)
