"""Bilder der fünf Bikes für die Karten in der Werkstatt (Texturen/Resources/werkstatt_<bike>.png, 512 × 256, durchsichtig).
Nach jeder Änderung am Bike neu: python3 unity/werkzeuge/werkstatt-bilder.py [bike …]  (braucht bpy, numpy, pillow; je Bike etwa 10 s)"""
import os, sys, pathlib, uuid, math
HIER = pathlib.Path(__file__).resolve().parent
os.environ.setdefault('BIKE_ARBEIT', '/tmp/werkstatt-bilder')
sys.path.insert(0, str(HIER.parent / 'GameCreationHub/Assets/Spiele/motocross/Modellbau~'))
from schau import *
import schau
import numpy as np
from PIL import Image

ZIEL = SPIEL / 'Texturen/Resources'
B, H = 512, 256
VON, AUF = (3.6, 1.35, 1.9), (0, .60, .02)  # von schräg vorn rechts: Motor, Auspuff und Nummer sind zu sehen

def fertig(datei):
    """Zuschneiden auf das Bike, durchsichtige Punkte bekommen die Farbe daneben (sonst dunkler Saum beim Verkleinern)"""
    b = Image.open(datei).convert('RGBA'); l, o, r, u = b.getchannel('A').point(lambda a: 255 * (a > 8)).getbbox()
    k = min((B - 12) / (r - l), (H - 12) / (u - o)); b = b.crop((l, o, r, u)).resize((round((r - l) * k), round((u - o) * k)), Image.LANCZOS)
    z = Image.new('RGBA', (B, H)); z.paste(b, ((B - b.width) // 2, H - b.height - 6)); a = np.asarray(z).astype(float); deckt = a[..., 3:] / 255
    farbe, summe = a[..., :3] * deckt, deckt.copy()
    for _ in range(12):
        fehlt = summe < .02
        if not fehlt.any(): break
        n = sum(np.roll(farbe, s, x) for s in (-1, 1) for x in (0, 1)); m = sum(np.roll(summe, s, x) for s in (-1, 1) for x in (0, 1))
        farbe, summe = np.where(fehlt, n, farbe), np.where(fehlt, m, summe)
    rgb = np.where(summe > 0, farbe / np.maximum(summe, 1e-4), 60)
    return Image.fromarray(np.dstack([rgb.clip(0, 255), a[..., 3]]).astype('uint8'))

if __name__ == '__main__':
    ZIEL.mkdir(parents=True, exist_ok=True); l = motorrad(1)
    for bike in sys.argv[1:] or list(FARBEN):
        szene(.75, 2.2, (50, 0, 120)); s = bpy.context.scene; bpy.data.objects.remove(bpy.data.objects['Plane']); zeige(l, bike)
        t = lambda p: Vector((p[0], p[2], p[1])); c = bpy.data.cameras.new('k'); c.clip_start = .1; k = bpy.data.objects.new('k', c)
        bpy.context.collection.objects.link(k); k.location = t(VON); k.rotation_euler = (t(AUF) - t(VON)).to_track_quat('-Z', 'Y').to_euler(); s.camera = k; c.angle = math.radians(36)
        s.render.engine = 'CYCLES'; s.cycles.samples = 32; s.cycles.use_denoising = True; s.render.film_transparent = True
        s.view_settings.view_transform = 'Standard'  # AgX macht die Lackfarben blass
        s.render.resolution_x, s.render.resolution_y = 1000, 600; s.render.image_settings.file_format = 'PNG'; s.render.image_settings.color_mode = 'RGBA'
        s.render.filepath = str(AUS / f'karte_{bike}.png'); bpy.ops.render.render(write_still=True)
        z = ZIEL / f'werkstatt_{bike}.png'; fertig(s.render.filepath).save(z, optimize=True); print(z)
