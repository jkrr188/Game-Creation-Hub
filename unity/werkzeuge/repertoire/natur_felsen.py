"""Felsen, Felswände, Stümpfe, Totholz: Vorbild verkleinern, Normalen vom feinen Netz auf die grobe Stufe backen.

blender … natur_felsen.py -- <id>…      Normalen landen in ARB/normal/<materialplatz>.png
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from natur import *

E = lambda q, n=None, ziele=(5000, 1700, 500, 140), px=2048, gross=1., stoff=None: dict(q=q, n=n or q + '_LOD0', ziele=ziele, px=px, gross=gross, stoff=stoff)
M1, M2, W = (5200, 1700, 500, 140), (2600, 900, 300, 90), (13000, 4500, 1300, 350)
ARTEN = {
    'fels_moos': {f'fels_moos_{c}': E('rock_moss_set_01', f'rock_moss_set_01_rock0{i}', M1, stoff='fels_moos') for i, c in enumerate('abcdef', 1)},
    'fels_moos_klein': {f'fels_moos_klein_{c}': E('rock_moss_set_02', f'rock_moss_set_02_rock{i:02d}', M2, stoff='fels_moos_klein') for i, c in enumerate('abcdefg', 7)},
    'fels_trocken': {'fels_trocken_a': E('boulder_01'), 'fels_trocken_b': E('namaqualand_boulder_02'), 'fels_trocken_c': E('namaqualand_boulder_03'), 'fels_trocken_d': E('namaqualand_boulder_04')},
    'felswand_hoch': {'felswand_hoch': E('mountainside', ziele=W)},
    'felswand_breit': {'felswand_breit': E('namaqualand_cliff_02', ziele=W)},
    'baumstumpf': {'baumstumpf_a': E('tree_stump_01', 'tree_stump_01', (5200, 1700, 500, 140)), 'baumstumpf_b': E('tree_stump_02', 'tree_stump_02', (5200, 1700, 500, 140))},
    'totholz': {'totholz_a': E('dead_tree_trunk', 'dead_tree_trunk', (4000, 1300, 400, 90)), 'totholz_b': E('dead_tree_trunk_02', None, (5500, 1800, 500, 120))},
    'wurzelstock': {'wurzelstock': E('root_cluster_01', 'root_cluster_01', (9000, 3000, 900, 260))},
    'aeste_boden': {f'aeste_boden_{c}': E('dry_branches_medium_01', f'dry_branches_medium_01_{c}', (2600, 900, 260, 70), stoff='aeste_boden') for c in 'abc'},
}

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
            for o in stufen: o.data.materials.append(stoff(platz))
            bpy.data.objects.remove(fein); obs += stufen
        os.makedirs(f'{ARB}/normal', exist_ok=True)
        for platz, b in bilder.items(): b.filepath_raw = f'{ARB}/normal/{platz}.png'; b.file_format = 'PNG'; b.save()
        speichere(id, obs)
