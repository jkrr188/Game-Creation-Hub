"""Fotostudio für Modelle, ohne Unity (Blender als Python-Paket, holt tools/unity/modellbau.mjs).
Himmel, Sonne, Boden, Kamera; rechnet auf der Grafikkarte, sonst auf dem Prozessor. Benutzt von zeig.py und den Modellen der Spiele."""
import os
from pathlib import Path

ASSETS = Path(__file__).resolve().parents[2]
WURZEL = ASSETS.parents[2]


def aus(name='bild'):
    """Anfang der Bildnamen: im Hub der Bilder-Ordner dieses Aufrufs"""
    return str(Path(os.environ.get('MODELL_AUS', '/tmp')) / name)


def schrift(art='Bold'):
    """Pfad zur Schrift Inter, art z. B. 'ExtraBoldItalic' oder 'InterDisplay-Black'"""
    name = (art if art.startswith('Inter') else 'Inter-' + art) + '.otf'
    for o in (os.environ.get('MODELL_SCHRIFT', ''), '/usr/share/fonts/opentype/inter'):
        if o and (Path(o) / name).exists():
            return str(Path(o) / name)
    raise FileNotFoundError('Schrift fehlt: ' + name)


def geraet(s):
    """Grafikkarte einschalten, wenn es eine gibt. MODELL_GERAET=cpu erzwingt den Prozessor (dann bleibt die Karte für das Spiel frei)"""
    import bpy
    if os.environ.get('MODELL_GERAET') != 'cpu':
        try:
            p = bpy.context.preferences.addons['cycles'].preferences
            for art in ('OPTIX', 'CUDA'):
                try:
                    p.compute_device_type = art
                except TypeError:
                    continue
                karten = [d for d in p.get_devices_for_type(art) if d.type == art]
                if karten:
                    for d in p.devices:
                        d.use = d.type == art
                    s.cycles.device = 'GPU'
                    return art
        except (KeyError, AttributeError):
            pass
    return 'CPU'


def aufbau(probe=16, breite=960, himmel=None, boden=True, drehung=0.0):
    """Nach dem Leeren der Szene aufrufen. himmel = Pfad zu einem .hdr"""
    import bpy
    s = bpy.context.scene
    s.render.engine, s.cycles.samples, s.cycles.use_denoising = 'CYCLES', probe, True
    s.cycles.use_adaptive_sampling, s.cycles.adaptive_threshold = True, .05
    s.render.use_persistent_data = True  # mehrere Blicke: Szene nur einmal vorbereiten
    print('Rechnet auf:', geraet(s))
    s.view_settings.view_transform = 'AgX'
    s.render.resolution_x, s.render.resolution_y = breite, int(breite * 9 / 16)
    s.render.image_settings.file_format, s.render.image_settings.quality = 'JPEG', 90
    w = s.world = bpy.data.worlds.new('w')
    w.use_nodes = True
    bg = next(k for k in w.node_tree.nodes if k.type == 'BACKGROUND')
    env = w.node_tree.nodes.new('ShaderNodeTexEnvironment')
    env.image = bpy.data.images.load(str(himmel or WURZEL / 'assets/library/himmel/mittag_wolken/sky.hdr'))
    w.node_tree.links.new(env.outputs[0], bg.inputs[0])
    so = bpy.data.objects.new('sonne', bpy.data.lights.new('sonne', 'SUN'))
    so.data.energy, so.data.angle, so.rotation_euler = 3.5, .01, (.85, .1, .7 + drehung)
    s.collection.objects.link(so)
    if boden:
        bpy.ops.mesh.primitive_plane_add(size=80)
        b = bpy.data.materials.new('grund')
        b.use_nodes = True
        k = next(k for k in b.node_tree.nodes if k.type == 'BSDF_PRINCIPLED')
        k.inputs['Base Color'].default_value, k.inputs['Roughness'].default_value = (.16, .145, .125, 1), .9
        bpy.context.object.data.materials.append(b)
    c = bpy.data.objects.new('kamera', bpy.data.cameras.new('kamera'))
    s.collection.objects.link(c)
    s.camera, c.data.clip_start = c, .02
    return s


def foto(s, von, auf, brennweite, datei):
    """von, auf: Kamera und Ziel in glTF-Achsen (x links, y hoch, z vorn), Meter"""
    import bpy
    from mathutils import Vector
    v, z = (Vector((p[0], -p[2], p[1])) for p in (von, auf))
    c = s.camera
    c.location, c.rotation_euler, c.data.lens = v, (z - v).to_track_quat('-Z', 'Y').to_euler(), brennweite
    s.render.filepath = datei
    bpy.ops.render.render(write_still=True)
    print('Bild', datei)
