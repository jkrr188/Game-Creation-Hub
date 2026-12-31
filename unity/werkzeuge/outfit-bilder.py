"""Bilder der Outfits für die Karten in der Werkstatt (Texturen/Resources/outfit_<id>.png, 256 × 256, durchsichtig), „werk“ einmal je Bike (outfit_werk_<bike>.png):
Helm und Oberkörper, dreiviertel von vorn. Farben und Muster kommen aus Laufzeit/Outfits.cs und den Bildern in Texturen/, gemischt wie in Shader/Kleid.shader.
Nach Änderungen an Fahrer oder Outfits neu: FAHRER_ARBEIT=<Ordner von motocross-fahrer/bauen.sh> python3 unity/werkzeuge/outfit-bilder.py [outfit …]"""
import os, sys, re, math, tempfile, pathlib
HIER = pathlib.Path(__file__).resolve().parent
QUELLE = pathlib.Path(os.environ.get('FAHRER_ARBEIT', '/tmp/motocross-fahrer')).resolve()
# In einem eigenen Ordner arbeiten: Die Stände des Fahrers bleiben, wie sie sind
EIGEN = pathlib.Path(tempfile.mkdtemp(prefix='outfit-'))
for n in ('fahrer.npz', 'helm.npz', 'brille.npz', 'posen.json', 'zusatz.npz', 'mh'): (EIGEN / n).symlink_to((QUELLE / n).resolve())
(EIGEN / 'tex').mkdir()
for d in (HIER.parent / 'GameCreationHub/Assets/Spiele/motocross/Texturen').glob('fahrer*.*g'): (EIGEN / 'tex' / d.name).symlink_to(d)
os.environ['FAHRER_ARBEIT'] = str(EIGEN); sys.path.insert(0, str(HIER / 'motocross-fahrer'))
from zschau import *
import numpy as np
from PIL import Image

G, MAL = 256, 512
# Das Werksoutfit trägt die Farben des Bikes: Es wird für jedes Bike ein eigenes, als stünden sie alle in Outfits.cs
def alle_outfits():
    t = open(SPIEL + 'Laufzeit/Outfits.cs').read(); z = open(SPIEL + 'Laufzeit/Bikes.cs').read(); w = t[t.index('id = "werk"'):]; w = w[:w.index('            },')]; neu = []
    for b, f, a in re.findall(r'id = "(\w+)".*?farbe = "(#\w+)", akzent = "(#\w+)"', z, re.S):
        neu.append(w.replace('"werk"', f'"werk_{b}"').replace('(null, null', f'("{f}", "{a}"') + f'                band = "{a}",\n            }},\n')
    (EIGEN / 'spiel/Laufzeit').mkdir(parents=True); (EIGEN / 'spiel/Laufzeit/Outfits.cs').write_text(''.join(neu) + t); return str(EIGEN / 'spiel') + '/'
import ego_schau
ego_schau.SPIEL = QUELLTEXT = alle_outfits()
ZIEL = pathlib.Path(SPIEL) / 'Texturen/Resources'
VON, AUF, WINKEL = (1.35, 1.64, 1.75), (0, 1.545, .06), 17.5  # im Raum des Motorrads

def block(oid): t = open(QUELLTEXT + 'Laufzeit/Outfits.cs').read(); b = t[t.index(f'id = "{oid}"'):]; return b[:b.index('            },')]

def anziehen(oid):
    koerperbild(oid); M, obs = fahrer('sitzt', tex=f'koerper_{oid}.png'); b = block(oid); z = np.load('zusatz.npz')
    helm = outfit(oid, SPIEL + 'Texturen/helm_muster.png', SPIEL + 'Texturen/helm_teile.png', f'{TEX}/helm_{oid}.png')
    bpy.data.objects['helm'].data.materials[0] = bildstoff('helm_' + oid, helm, SPIEL + 'Texturen/helm_normal.jpg', SPIEL + 'Texturen/helm_maske.png')
    hol = lambda was, sonst: (re.search(was + r' = "(#\w+)"', b) or [0, sonst])[1]
    for o in obs:
        if o.name == 'b_band': o.data.materials[0] = stoff('band_' + oid, hol('band', '#f0a814'), .7)
        if o.name == 'b_glas': o.data.materials[0] = stoff('glas_' + oid, hol('glas', '#1a0d04'), .06, .6)
    for e, l in EX.items():
        if 'Extra.' + e in b:
            for mat, c, r in l: T = M['Brust']; obs.append(netz('x', z[f'{e}_{mat}_v'] @ T[:3, :3].T + T[:3, 3], z[f'{e}_{mat}_f'], None, stoff('x' + mat, c, r)))
    return M, obs

def schraeg(b, neig=.16):
    """Kanten schräg wie die Schilder (Zeichen.NEIGUNG), sonst stünden die Schultern über das Schild hinaus"""
    a = np.asarray(b).copy(); h, w = a.shape[:2]; y, x = np.mgrid[0:h, 0:w]; links = neig * w * (1 - (y + .5) / h); d = np.minimum(x + .5 - links, links + (1 - neig) * w - x - .5)
    a[..., 3] = (a[..., 3] * np.clip(d + .5, 0, 1)).astype('uint8'); return Image.fromarray(a)

def saum(b):
    """Durchsichtige Punkte bekommen die Farbe daneben, sonst entsteht beim Verkleinern ein dunkler Saum"""
    a = np.asarray(b).astype(float); d = a[..., 3:] / 255; f, s = a[..., :3] * d, d.copy()
    for _ in range(12):
        leer_ = s < .02
        if not leer_.any(): break
        n = sum(np.roll(f, k, x) for k in (-1, 1) for x in (0, 1)); m = sum(np.roll(s, k, x) for k in (-1, 1) for x in (0, 1)); f, s = np.where(leer_, n, f), np.where(leer_, m, s)
    return Image.fromarray(np.dstack([np.where(s > 0, f / np.maximum(s, 1e-4), 60).clip(0, 255), a[..., 3]]).astype('uint8'))

if __name__ == '__main__':
    ZIEL.mkdir(parents=True, exist_ok=True); alle = [x for x in re.findall(r'id = "(\w+)"', open(QUELLTEXT + 'Laufzeit/Outfits.cs').read()) if x != 'werk']
    leer(); himmel(hdr=HIMMEL, staerke=.9, sonne=2.6, dreh=(52, 0, 60)); s = bpy.context.scene
    # Kantenlicht von hinten: Dunkle Outfits stehen auf der dunklen Karte
    for ort, kraft in (((-1.6, -1.6, 2.6), 60), ((1.9, -1.2, 2.2), 34)):
        l = bpy.data.lights.new('kante', 'AREA'); l.energy = kraft; l.size = .8; o = bpy.data.objects.new('kante', l); bpy.context.collection.objects.link(o); o.location = ort; o.rotation_euler = (mathutils.Vector((0, 0, 1.5)) - mathutils.Vector(ort)).to_track_quat('-Z', 'Y').to_euler()
    c = bpy.data.cameras.new('k'); c.angle = math.radians(WINKEL); c.clip_start = .02; k = bpy.data.objects.new('k', c); bpy.context.collection.objects.link(k); s.camera = k
    s.render.engine = 'CYCLES'; s.cycles.samples = 32; s.cycles.use_denoising = True; s.cycles.max_bounces = 4; s.render.threads_mode = 'FIXED'; s.render.threads = 2; s.render.film_transparent = True
    s.view_settings.view_transform = 'Standard'; s.render.resolution_x = s.render.resolution_y = MAL; s.render.image_settings.file_format = 'PNG'; s.render.image_settings.color_mode = 'RGBA'
    for oid in sys.argv[1:] or alle:
        M, obs = anziehen(oid); K = M['Körper']; u = lambda p: mathutils.Vector((K[:3, :3] @ np.array(p) + K[:3, 3])[[0, 2, 1]].tolist())
        k.location = u(VON); k.rotation_euler = (u(AUF) - u(VON)).to_track_quat('-Z', 'Y').to_euler(); s.render.filepath = f'{EIGEN}/{oid}.png'; bpy.ops.render.render(write_still=True)
        z = ZIEL / f'outfit_{oid}.png'; saum(schraeg(Image.open(s.render.filepath).convert('RGBA')).resize((G, G), Image.LANCZOS)).save(z, optimize=True); print(z, os.path.getsize(z) // 1024, 'kB')
        for o in obs: bpy.data.objects.remove(o)
