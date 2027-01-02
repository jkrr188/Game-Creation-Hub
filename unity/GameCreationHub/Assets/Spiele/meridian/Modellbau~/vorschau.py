"""Vorschau des Globus und der ausgerollten Karte ohne Unity (erde.bytes und die Bilder aus Texturen/erde).
Aufruf im Hub: node tools/unity/hub.mjs modell meridian vorschau.py [Länge=20] [Breite=25] [t=0 (Globus) bis 1 (Karte)] [Proben=24]
Die Erde selbst rechnet unity/werkzeuge/meridian/erde.py aus Geodaten, das geht nicht im Hub."""
import sys, math, os
from pathlib import Path
import numpy as np
import bpy
HIER = Path(__file__).resolve().parent; sys.path += [str(HIER.parents[5] / 'unity/werkzeuge/meridian'), str(HIER.parents[2] / 'Basis/Modellbau~')]
A = [float(x) for x in sys.argv[1:]]; sys.argv = sys.argv[:1]  # erde.py liest sonst den Ordner für Geodaten daraus
import erde as E, studio
from erdbilder import lade
L0, B0, T, PROBEN = [*A, *[20, 25, 0, 24][len(A):]]; ziel = studio.aus('globus' if T < .5 else 'karte') + '.jpg'
R = 5.0; G = math.pi / 180
KARTE = [(.86, .24, .20), (.22, .47, .86), (.24, .66, .36), (.96, .66, .18), (.60, .34, .80), (.30, .32, .37)]; FREI = (.90, .85, .74)


def flaeche(lon, lat, h, t):
    """Dieselbe Formel wie Erde.Ort im Spiel: Krümmung c = 1 - t, Breitenkreise werden zur Karte hin kürzer. Unity-Achsen, Kamera bei -Z."""
    l = (np.asarray(lon) - 10.5) * G; b = np.asarray(lat) * G; c = max(1e-4, 1 - t); s = 1 - 0.2 * t
    w = 1 + (-(0.47 * np.abs(np.asarray(lat) / 90) ** 2.18)) * t; l = l * w
    r = R / c; q = r + h
    x = q * np.cos(b * c) * np.sin(l * c); y = q * np.sin(b * c); z = r - q * np.cos(b * c) * np.cos(l * c) - R * (1 - t)
    return np.stack([x * s, y * s, z * s], -1)


def dreh(p):
    if T < .5:
        a, b = -(L0 - 10.5) * G, (B0 - 18) * G
        x, y, z = p.T; x, z = x * math.cos(a) - z * math.sin(a) * -1 * -1, x * math.sin(a) * 1 + z * math.cos(a)
        y, z = y * math.cos(b) + z * math.sin(b), -y * math.sin(b) + z * math.cos(b); return np.c_[x, y, z]
    a = 30 * G; x, y, z = p.T; return np.c_[x, y * math.cos(a) - z * -math.sin(a) * -1, y * math.sin(a) + z * math.cos(a)]


def bl(p): return np.c_[p[:, 0], p[:, 2], p[:, 1]]  # Unity → Blender
def stoff(name, farbe=None, bild=None, normal=None, glatt=.5, tint=(1, 1, 1), leucht=None):
    m = bpy.data.materials.new(name); n = m.node_tree if m.node_tree else (setattr(m, 'use_nodes', True) or m.node_tree); p = n.nodes['Principled BSDF']; p.inputs['Roughness'].default_value = 1 - glatt
    if bild:
        i = n.nodes.new('ShaderNodeTexImage'); i.image = bpy.data.images.load(bild, check_existing=True); mi = n.nodes.new('ShaderNodeMix'); mi.data_type = 'RGBA'; mi.blend_type = 'MULTIPLY'; mi.inputs[0].default_value = 1; mi.inputs[7].default_value = (*[c ** 2.2 for c in tint], 1)
        n.links.new(i.outputs[0], mi.inputs[6]); n.links.new(mi.outputs[2], p.inputs['Base Color'])
    else: p.inputs['Base Color'].default_value = (*farbe, 1)
    if normal:
        i = n.nodes.new('ShaderNodeTexImage'); i.image = bpy.data.images.load(normal, check_existing=True); i.image.colorspace_settings.name = 'Non-Color'; k = n.nodes.new('ShaderNodeNormalMap'); k.inputs[0].default_value = 1; n.links.new(i.outputs[0], k.inputs[1]); n.links.new(k.outputs[0], p.inputs['Normal'])
    return m


def netz(name, p, f, uv, m):
    me = bpy.data.meshes.new(name); me.from_pydata(p.tolist(), [], f.tolist()); u = me.uv_layers.new(); idx = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', idx); u.data.foreach_set('uv', uv[idx].ravel())
    me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool)); o = bpy.data.objects.new(name, me); me.materials.append(m); bpy.context.collection.objects.link(o); return o


bpy.ops.wm.read_factory_settings(use_empty=True); sz = bpy.context.scene; TX = os.path.abspath(os.path.join(E.SPIEL, 'Texturen', 'erde')) + '/'
daten = lade(); rng = np.random.default_rng(5); namen = [g[0] for g in E.GEBIETE]
mat = [stoff('l%d' % i, bild=TX + 'land_farbe.jpg', normal=TX + 'land_normal.jpg', glatt=.35, tint=c) for i, c in enumerate(KARTE + [FREI])]; kante = stoff('kante', farbe=(.10, .075, .05), glatt=.5)
for i, d in enumerate(daten):
    p = d['p']; heb = .16 if namen[i] == 'sahara' else 0; o = bl(dreh(flaeche(p[:, 0], p[:, 1], .05 + p[:, 2] + heb, T))); f = d['f'].astype(int)
    netz(namen[i], o, f[:, ::1] if True else f, p[:, 3:5], mat[rng.integers(0, 7)])
    for u in d['umr']:
        n = len(u); a = bl(dreh(flaeche(u[:, 0], u[:, 1], .05 + heb, T))); b = bl(dreh(flaeche(u[:, 0], u[:, 1], -.03, T))); k = np.arange(n); j = (k + 1) % n
        netz('k', np.vstack([a, b]), np.vstack([np.c_[k, k + n, j + n], np.c_[k, j + n, j]]), np.zeros((2 * n, 2)), kante)
nx, ny = 240, 120; U, V = np.meshgrid(np.linspace(0, 1, nx + 1), np.linspace(0, 1, ny + 1)); g = np.arange((nx + 1) * (ny + 1)).reshape(ny + 1, nx + 1)
f = np.vstack([np.c_[g[:-1, :-1].ravel(), g[1:, :-1].ravel(), g[1:, 1:].ravel()], np.c_[g[:-1, :-1].ravel(), g[1:, 1:].ravel(), g[:-1, 1:].ravel()]])
netz('meer', bl(dreh(flaeche(E.SCHNITT + U.ravel() * 360, V.ravel() * 180 - 90, 0, T))), f[:, ::-1], np.c_[U.ravel(), V.ravel()], stoff('meer', bild=TX + 'meer_farbe.jpg', glatt=.72))
c = bpy.data.cameras.new('c'); c.angle = 2 * math.atan(math.tan(20 * G) * 16 / 9); k = bpy.data.objects.new('c', c); bpy.context.collection.objects.link(k); k.location = (0, -15 if T < .5 else -19.5, 0); k.rotation_euler = (math.pi / 2, 0, 0); sz.camera = k
def lampe(ort, staerke, farbe, gross): l = bpy.data.lights.new('l', 'AREA'); l.energy = staerke; l.color = farbe; l.size = gross; o = bpy.data.objects.new('l', l); bpy.context.collection.objects.link(o); o.location = ort; import mathutils; o.rotation_euler = (-mathutils.Vector(ort)).to_track_quat('-Z', 'Y').to_euler()
lampe((-9, -12, 12), 2300, (1, .95, .87), 5); lampe((10, 6, 6), 900, (.6, .75, 1), 5)
w = bpy.data.worlds.new('w'); sz.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.10, .12, .16, 1)
sz.render.engine = 'CYCLES'; sz.cycles.samples = int(PROBEN); sz.cycles.use_denoising = True; studio.geraet(sz); sz.render.resolution_x, sz.render.resolution_y = 1280, 720; sz.view_settings.view_transform = 'Standard'; sz.render.image_settings.file_format = 'JPEG'; sz.render.filepath = os.path.abspath(ziel); bpy.ops.render.render(write_still=True)
