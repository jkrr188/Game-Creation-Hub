"""Vorschau: alle Stufen eines fertigen Modells nebeneinander bei tiefem Seitenlicht (liest das exportierte FBX samt Bildern).

blender … natur_tafel.py -- <ziel.jpg> <id> [muster] [breite-px]
"""
import sys, os, re, glob
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from natur import *
a = sys.argv[sys.argv.index('--') + 1:]; aus, id = a[0], a[1]; muster = a[2] if len(a) > 2 else '.'; W = int(a[3]) if len(a) > 3 else 1800
hoehe_max = float(a[4]) if len(a) > 4 else 0
leer(); s = bpy.context.scene
bpy.ops.import_scene.fbx(filepath=f'{ZIEL}/{id}/{id}.fbx')
for m in bpy.data.materials:
    m.use_nodes = True; t = m.node_tree; t.nodes.clear(); L = t.links; n = re.sub(r'\.\d+$', '', m.name); o = f'{ZIEL}/{id}/textures/{n}'
    au = t.nodes.new('ShaderNodeOutputMaterial'); b = t.nodes.new('ShaderNodeBsdfPrincipled'); L.new(b.outputs[0], au.inputs[0]); b.inputs['Specular IOR Level'].default_value = .3
    p = next((x for x in (o + '_diff.png', o + '_diff.jpg') if os.path.exists(x)), None)
    if not p: print('KEIN BILD', n); continue
    i = t.nodes.new('ShaderNodeTexImage'); i.image = bild(p); L.new(i.outputs[0], b.inputs['Base Color'])
    k = t.nodes.new('ShaderNodeTexImage'); k.image = bild(o + '_nor_gl.jpg', True); nm = t.nodes.new('ShaderNodeNormalMap'); L.new(k.outputs[0], nm.inputs['Color']); L.new(nm.outputs[0], b.inputs['Normal'])
    r = t.nodes.new('ShaderNodeTexImage'); r.image = bild(o + '_arm.jpg', True); sp = t.nodes.new('ShaderNodeSeparateColor'); L.new(r.outputs[0], sp.inputs[0]); L.new(sp.outputs[1], b.inputs['Roughness'])
    if p.endswith('.png'):
        g = t.nodes.new('ShaderNodeMath'); g.operation = 'GREATER_THAN'; g.inputs[1].default_value = .4; L.new(i.outputs[1], g.inputs[0])
        tl = t.nodes.new('ShaderNodeBsdfTranslucent'); L.new(i.outputs[0], tl.inputs[0]); L.new(nm.outputs[0], tl.inputs['Normal']); mi = t.nodes.new('ShaderNodeMixShader'); mi.inputs[0].default_value = .3; L.new(b.outputs[0], mi.inputs[1]); L.new(tl.outputs[0], mi.inputs[2])
        tr = t.nodes.new('ShaderNodeBsdfTransparent'); mx = t.nodes.new('ShaderNodeMixShader'); L.new(g.outputs[0], mx.inputs[0]); L.new(tr.outputs[0], mx.inputs[1]); L.new(mi.outputs[0], mx.inputs[2]); L.new(mx.outputs[0], au.inputs[0])
obs = sorted([o for o in s.objects if o.type == 'MESH'], key=lambda o: o.name)
x = 0; H = 0; D = 0; B = 0
for o in obs:
    if not re.search(muster, o.name): o.hide_render = True; continue
    v = [o.matrix_world @ Vector(c) for c in o.bound_box]; mn = [min(p[i] for p in v) for i in range(3)]; mx = [max(p[i] for p in v) for i in range(3)]
    b = mx[0] - mn[0]; o.location.x += x - mn[0]; o.location.y += (-mx[1] if b > 1e9 else 0); x += b * 1.06; H = max(H, mx[2]); D = max(D, mx[1]); B = max(B, b)
    print('MASS', o.name, [round(q, 2) for q in (mn + mx)])
bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, 0)); g = bpy.context.object; g.scale = (4000, 1, 1); g.scale[1] = max(8, H * 1.2); m = bpy.data.materials.new('b'); m.use_nodes = True; bs = m.node_tree.nodes.get('Principled BSDF'); bs.inputs[0].default_value = (.12, .12, .08, 1); bs.inputs['Roughness'].default_value = 1; g.data.materials.append(m)
c = bpy.data.objects.new('k', bpy.data.cameras.new('k')); s.collection.objects.link(c); s.camera = c; c.data.type = 'ORTHO'; c.data.clip_end = 5000; c.data.ortho_scale = x * 1.02
c.rotation_euler = (math.radians(86), 0, 0); c.location = (x / 2 - .03 * x, -max(60, H * 6), H * .5 + math.tan(math.radians(4)) * max(60, H * 6))
so = bpy.data.lights.new('s', 'SUN'); so.energy = 4.2; so.angle = .01; so.color = (1, .87, .7); q = bpy.data.objects.new('s', so); s.collection.objects.link(q); q.rotation_euler = (math.radians(62), 0, math.radians(-58))
w = bpy.data.worlds.new('w'); s.world = w; w.use_nodes = True; w.node_tree.nodes.clear(); bg = w.node_tree.nodes.new('ShaderNodeBackground'); wo = w.node_tree.nodes.new('ShaderNodeOutputWorld'); w.node_tree.links.new(bg.outputs[0], wo.inputs[0]); bg.inputs[0].default_value = (.55, .68, .9, 1); bg.inputs[1].default_value = .75
r = s.render; r.engine = 'CYCLES'; s.cycles.samples = 14; s.cycles.use_denoising = False; s.cycles.max_bounces = 4; s.cycles.transparent_max_bounces = 48; r.resolution_x = W; r.resolution_y = max(120, int(W * (H * 1.1) / (x * 1.02))); r.resolution_percentage = 100
s.view_settings.view_transform = 'Standard'; r.image_settings.file_format = 'JPEG'; r.image_settings.quality = 86; r.filepath = aus; bpy.ops.render.render(write_still=True)
