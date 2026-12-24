"""Felsen, Felswände, Stümpfe, Totholz: Vorbild verkleinern, Normalen vom feinen Netz auf die grobe Stufe backen.

blender … natur_felsen.py -- <id>…      Normalen landen in ARB/normal/<materialplatz>.png
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from natur import *

E = lambda q, n=None, ziele=(5000, 1700, 500, 140), px=2048, gross=1., stoff=None, rueck=False: dict(q=q, n=n or q + '_LOD0', ziele=ziele, px=px, gross=gross, stoff=stoff, rueck=rueck)
M1, M2, W = (5200, 1700, 500, 140), (2600, 900, 300, 90), (13000, 4500, 1300, 350)
ARTEN = {
    'fels_moos': {f'fels_moos_{c}': E('rock_moss_set_01', f'rock_moss_set_01_rock0{i}', M1, stoff='fels_moos') for i, c in enumerate('abcdef', 1)},
    'fels_moos_klein': {f'fels_moos_klein_{c}': E('rock_moss_set_02', f'rock_moss_set_02_rock{i:02d}', M2, stoff='fels_moos_klein') for i, c in enumerate('abcdefg', 7)},
    'fels_trocken': {'fels_trocken_a': E('boulder_01'), 'fels_trocken_b': E('namaqualand_boulder_02'), 'fels_trocken_c': E('namaqualand_boulder_03'), 'fels_trocken_d': E('namaqualand_boulder_04')},
    'felswand_hoch': {'felswand_hoch': E('mountainside', ziele=W)},
    'felswand_breit': {'felswand_breit': E('namaqualand_cliff_02', ziele=W)},
    'baumstumpf': {'baumstumpf_a': E('tree_stump_01', 'tree_stump_01', (5200, 1700, 500, 140)), 'baumstumpf_b': E('tree_stump_02', 'tree_stump_02', (5200, 1700, 500, 140))},
    'totholz': {'totholz_a': E('dead_tree_trunk', 'dead_tree_trunk', (4000, 1300, 400, 90)), 'totholz_b': E('dead_tree_trunk_02', None, (5500, 1800, 500, 120))},
    'wurzelstock': {'wurzelstock': E('root_cluster_01', 'root_cluster_01', (6500, 2200, 650, 190), rueck=True)},
    'aeste_boden': {f'aeste_boden_{c}': E('dry_branches_medium_01', f'dry_branches_medium_01_{c}', (2600, 900, 260, 70), stoff='aeste_boden') for c in 'abc'},
}

def rueckseite(o):
    """Offene Schale (Vorderseite nach -y) schließen: Rand bis zur Rückebene verlängern, dann an der Ebene spiegeln. So stimmt sie von allen Seiten.
    Das Bild läuft auf der Verlängerung gespiegelt weiter, damit keine Streifen entstehen."""
    import bmesh
    b = bmesh.new(); b.from_mesh(o.data); U = b.loops.layers.uv.active; hinten = max(v.co.y for v in b.verts)
    # Am Rand doppelte Punkte (Bildnähte) zusammenlegen, sonst zählt jede Naht als Rand
    bmesh.ops.remove_doubles(b, verts=b.verts, dist=1e-4)
    rand = [e for e in b.edges if e.is_boundary and not all(v.co.z < .14 and v.co.y < 0 for v in e.verts)]
    neu = {}
    def punkt(v):
        if v not in neu: neu[v] = b.verts.new((v.co.x, hinten, v.co.z)) if hinten - v.co.y > .004 else v
        return neu[v]
    for e in rand:
        l = e.link_loops[0]; f = l.face; a, c = l.vert, l.link_loop_next.vert; ua, uc = l[U].uv.copy(), l.link_loop_next[U].uv.copy()
        d = next(x for x in f.loops if x.vert not in (a, c)); k = (uc - ua); lg = (c.co - a.co).length + 1e-6
        innen = Vector((-k.y, k.x)); innen = innen.normalized() if innen.length else Vector((0, 1)); innen *= 1 if innen.dot(d[U].uv - ua) > 0 else -1
        mass = k.length / lg; na, nc = punkt(a), punkt(c)
        ecken = [(c, uc), (a, ua)] + ([(na, ua + innen * mass * (hinten - a.co.y))] if na is not a else []) + ([(nc, uc + innen * mass * (hinten - c.co.y))] if nc is not c else [])
        if len(ecken) < 3: continue
        try: g = b.faces.new([x[0] for x in ecken])
        except ValueError: continue
        g.smooth = True; g.material_index = f.material_index
        for x, (_, u) in zip(g.loops, ecken): x[U].uv = u
    bmesh.ops.triangulate(b, faces=[f for f in b.faces if len(f.verts) > 3])
    for v in b.verts:
        if hinten - v.co.y < .004: v.co.y = hinten
    alt = list(b.verts) + list(b.edges) + list(b.faces)
    kopie = [x for x in bmesh.ops.duplicate(b, geom=alt)['geom']]
    for x in kopie:
        if isinstance(x, bmesh.types.BMVert): x.co.y = 2 * hinten - x.co.y
    bmesh.ops.reverse_faces(b, faces=[x for x in kopie if isinstance(x, bmesh.types.BMFace)])
    bmesh.ops.remove_doubles(b, verts=[v for v in b.verts if abs(v.co.y - hinten) < 1e-5], dist=1e-4)
    bmesh.ops.translate(b, verts=b.verts, vec=(0, -hinten, 0)); b.to_mesh(o.data); b.free(); o.data.update()


if __name__ == '__main__':
    for id in sys.argv[sys.argv.index('--') + 1:]:
        leer(); s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.samples = 2; s.cycles.use_denoising = False; obs = []; bilder = {}
        for name, a in ARTEN[id].items():
            fein = hole(a['q'], [a['n']])[0]; platz = a['stoff'] or name; mn = np.array([v.co for v in fein.data.vertices]); lo, hi = mn.min(0), mn.max(0)
            fein.data.transform(Matrix.Scale(a['gross'], 4) @ Matrix.Translation((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2])))
            fm = bpy.data.materials.new('fein'); fm.use_nodes = True; t = fm.node_tree; b = t.nodes.get('Principled BSDF'); i = t.nodes.new('ShaderNodeTexImage'); i.image = bild(textur(a['q'], a['q'], 'nor_gl'), True)
            k = t.nodes.new('ShaderNodeNormalMap'); t.links.new(i.outputs[0], k.inputs['Color']); t.links.new(k.outputs[0], b.inputs['Normal'])
            for x in range(len(fein.data.materials)): fein.data.materials[x] = fm
            for p in fein.data.polygons: p.use_smooth = True
            stufen = []
            for st, ziel in enumerate(a['ziele']):
                o = fein.copy(); o.data = fein.data.copy(); s.collection.objects.link(o); o.name = f'{name}_LOD{st}'; o.data.name = o.name; verkleinere(o, ziel)
                try: o.data.attributes.remove(o.data.attributes['sharp_face'])
                except KeyError: pass
                o.data.materials.clear(); stufen.append(o)
            grob = stufen[0]; gm = bpy.data.materials.new('grob'); gm.use_nodes = True; t = gm.node_tree; i = t.nodes.new('ShaderNodeTexImage'); t.nodes.active = i
            if platz not in bilder:
                bilder[platz] = bpy.data.images.new(platz, a['px'], a['px'], float_buffer=False); bilder[platz].generated_color = (.5, .5, 1, 1); bilder[platz].colorspace_settings.name = 'Non-Color'
            i.image = bilder[platz]; grob.data.materials.append(gm); d = float(max(hi - lo)) * a['gross']
            bpy.ops.object.select_all(action='DESELECT'); fein.select_set(True); grob.select_set(True); bpy.context.view_layer.objects.active = grob
            bpy.ops.object.bake(type='NORMAL', use_selected_to_active=True, cage_extrusion=.02 * d, max_ray_distance=.05 * d, use_clear=False, margin=12, normal_space='TANGENT')
            if 'moos' in id:  # wo zeigt der Stein nach oben? Dort wächst Moos (natur_bilder.py moos)
                mp = platz + '_oben'
                if mp not in bilder: bilder[mp] = bpy.data.images.new(mp, 1024, 1024); bilder[mp].generated_color = (0, 0, 0, 1); bilder[mp].colorspace_settings.name = 'Non-Color'
                i.image = bilder[mp]; t = fm.node_tree; g = t.nodes.new('ShaderNodeNewGeometry'); z = t.nodes.new('ShaderNodeSeparateXYZ'); em = t.nodes.new('ShaderNodeEmission')
                t.links.new(g.outputs['Normal'], z.inputs[0]); t.links.new(z.outputs[2], em.inputs[0]); t.links.new(em.outputs[0], next(n for n in t.nodes if n.type == 'OUTPUT_MATERIAL').inputs[0])
                bpy.ops.object.bake(type='EMIT', use_selected_to_active=True, cage_extrusion=.02 * d, max_ray_distance=.05 * d, use_clear=False, margin=12)
            grob.data.materials.clear()
            for o in stufen:
                o.data.materials.append(stoff(platz))
                if a['rueck']: rueckseite(o)
            bpy.data.objects.remove(fein); obs += stufen
        os.makedirs(f'{ARB}/normal', exist_ok=True)
        for platz, b in bilder.items(): b.filepath_raw = f'{ARB}/normal/{platz}.png'; b.file_format = 'PNG'; b.save()
        speichere(id, obs)
