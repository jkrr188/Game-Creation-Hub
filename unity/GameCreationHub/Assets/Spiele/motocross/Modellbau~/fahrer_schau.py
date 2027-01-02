#!/usr/bin/env python3
"""Vorschau des Fahrers auf dem Motorrad, ohne Unity: Modelle und Bilder aus dem Spiel, Farben der Outfits wie im Spiel gemischt.
Aufruf im Hub: node tools/unity/hub.mjs modell motocross fahrer_schau.py [--lage ruhe,sitzt] [--blick vorn,hinten,helm,ego,…] [--outfit werk] [--bike donner] [--probe 12] [--breite 800] [--neu]
Lagen: ruhe (stehend) sitzt gas bremse kurve anlieger rampe flug whip scrub tief hinten wheelie geduckt
Blicke: vorn hinten seite links nah ruecken helm helmseite hand stiefel · ego (Blick aus dem Helm) egonah (rechte Hand) egotief (Beine)
--neu zeigt den Zwischenstand aus fahrer.py statt dem Spiel (die Arme der Ego-Sicht immer aus dem Spiel). Outfits: ids in Laufzeit/Outfits.cs"""
import argparse
import hashlib
import os
import sys
import tempfile
from pathlib import Path

import numpy as np

HIER = Path(__file__).resolve().parent
CODE, SPIEL = HIER / 'fahrer', HIER.parent
CACHE = Path.home() / '.cache/game-creation-hub/motocross/fahrer'
BLICK = {  # Kamera, Ziel (Meter am Motorrad, Unity-Achsen: x rechts, y hoch, z vorn), Blickwinkel
    'vorn': ((1.75, 1.45, 2.0), (0, 1.0, .05), 47), 'hinten': ((1.3, 1.75, -2.5), (0, .98, -.05), 40), 'seite': ((3.1, 1.25, .25), (0, .98, 0), 40), 'links': ((-3.1, 1.25, .25), (0, .98, 0), 40),
    'nah': ((1.15, 1.75, 1.25), (0, 1.38, .0), 38), 'ruecken': ((.55, 1.85, -1.75), (0, 1.32, -.1), 36)}
AM_KNOCHEN = {  # dasselbe, aber um einen Knochen herum
    'helm': ('Kopf', (.42, .22, .85), (0, .14, .03), 28), 'helmseite': ('Kopf', (.95, .2, .1), (0, .14, .03), 28),
    'hand': ('Hand rechts', (.32, .22, .42), (-.03, 0, 0), 32), 'stiefel': ('Fuß rechts', (.75, .2, .45), (0, .09, .03), 34)}
EGO = {'ego': ((0, -.158, .98), 104.5), 'egonah': (None, 36), 'egotief': ((0, -.62, .78), 104.5)}


def vorbereiten(neu):
    """Arbeitsordner für diesen Aufruf: Modelle ausgelesen, Bilder verknüpft"""
    ordner = Path(tempfile.mkdtemp(prefix='fahrer-'))
    os.environ['FAHRER_ARBEIT'] = str(ordner)
    (ordner / 'tex').mkdir()
    for d in (SPIEL / 'Texturen').iterdir():
        if d.name.startswith(('fahrer', 'helm_')) and d.suffix in ('.jpg', '.png'):
            q = CACHE / 'tex' / d.name
            (ordner / 'tex' / d.name).symlink_to(q if neu and q.exists() and not d.name.startswith('fahrer_arme') else d)
    sys.path[:] = [str(CODE)] + [p for p in sys.path if Path(p or '.').resolve() != HIER]
    import aus_glb
    import orte  # noqa: F401  wechselt in den Arbeitsordner
    glb = lambda n: CACHE / n if neu and (CACHE / n).exists() else SPIEL / 'CCBY' / n
    aus_glb.ablegen(glb('fahrer.glb'), SPIEL / 'CCBY/fahrer_arme.glb', glb('fahrer_zusatz.glb'))


def motorrad_datei(bike):
    """Das Motorrad als .blend, einmal gebaut und gemerkt, bis sich an seinen Skripten oder Stoffen etwas ändert"""
    h = hashlib.sha256()
    for d in (*sorted(HIER.glob('*.py')), *sorted((HIER / 'vorlagen').glob('*')), SPIEL / 'Bike/stoffe.json', SPIEL / 'Laufzeit/Bikes.cs', *sorted((SPIEL / 'Texturen').glob('bike_*.*g'))):
        if not d.name.startswith('fahrer'):
            h.update(d.read_bytes())
    ziel = CACHE / f'bike_{bike}_{h.hexdigest()[:12]}.blend'
    if not ziel.exists():
        CACHE.mkdir(parents=True, exist_ok=True)
        for alt in CACHE.glob(f'bike_{bike}_*.blend'):
            alt.unlink()
        sys.path.insert(0, str(HIER))
        import fahrer
        neu = ziel.with_name(f'{ziel.stem}.{os.getpid()}.neu.blend')  # erst fertig umbenennen: andere Aufrufe laufen gleichzeitig
        fahrer.starte('bikeblend.py', bike, neu)
        sys.path.remove(str(HIER))
        for n, m in list(sys.modules.items()):
            d = getattr(m, '__file__', None)
            if n != '__main__' and d and HIER in Path(d).parents:
                del sys.modules[n]
        neu.rename(ziel)
    return ziel


def kamera(bpy, von, ziel, winkel, auf=(0, 1, 0)):
    """von, ziel, auf: Welt in Unity-Achsen"""
    import mathutils
    v = np.asarray(ziel, float) - von
    v /= np.linalg.norm(v)
    r = np.cross(auf, v)
    r /= np.linalg.norm(r)
    w, m = np.cross(v, r), np.eye(4)
    for i, a in enumerate((r, w, -v, np.asarray(von, float))):
        m[:3, i] = a[[0, 2, 1]]
    c = bpy.data.cameras.new('k')
    c.angle, c.clip_start = np.radians(winkel), .02
    o = bpy.data.objects.new('k', c)
    bpy.context.collection.objects.link(o)
    o.matrix_world = mathutils.Matrix(m.tolist())
    bpy.context.scene.camera = o
    return o


def main(a):
    vorbereiten(a.neu)
    bike = motorrad_datei(a.bike)
    os.chdir(os.environ['FAHRER_ARBEIT'])
    sys.path.append(str(SPIEL.parents[1] / 'Basis/Modellbau~'))
    import studio
    import ego_schau as e
    import zschau as z
    bpy = e.bpy
    e.leer()
    e.himmel(hdr=e.HIMMEL, staerke=.8, sonne=3, dreh=(50, 0, 40))
    e.boden(0)
    s = bpy.context.scene
    s.render.engine, s.cycles.samples, s.cycles.use_denoising, s.cycles.max_bounces = 'CYCLES', a.probe, True, 4
    s.cycles.use_adaptive_sampling, s.cycles.adaptive_threshold, s.render.use_persistent_data = True, .05, True
    print('Rechnet auf:', studio.geraet(s))
    s.view_settings.view_transform, s.view_settings.look = 'AgX', 'AgX - Medium High Contrast'
    s.render.image_settings.file_format, s.render.image_settings.quality = 'JPEG', 90
    sonne = bpy.data.objects['s']
    for lage in a.lage.split(','):
        for ego in (False, True):
            blicke = [b for b in a.blick.split(',') if (b in EGO) == ego]
            if not blicke:
                continue
            M = e.welt(('ego_' if ego else '') + lage)
            e.motorrad(M, str(bike))
            K = M['Körper']
            if ego:
                obs = [e.arme(M, a.outfit), e.beine(M, a.outfit)]
            else:
                M, obs = z.anziehen(('ego_' if ego else '') + lage, a.outfit)
            for b in blicke:
                sonne.rotation_euler[2] = np.radians(150 if b in ('hinten', 'ruecken') else 40)
                hoch = 9 / 16 if ego else .8
                if b in BLICK:
                    von, ziel, w = BLICK[b]
                    von, ziel = (K[:3, :3] @ np.array(p) + K[:3, 3] for p in (von, ziel))
                elif b in AM_KNOCHEN:
                    n, von, ziel, w = AM_KNOCHEN[b]
                    von, ziel = (K[:3, :3] @ np.array(p) + M[n][:3, 3] for p in (von, ziel))
                else:
                    vor, w = EGO[b]
                    von = K[:3, :3] @ np.array([0, 1.60, -.50]) + K[:3, 3]
                    ziel = von + K[:3, :3] @ np.array(vor) if vor else M['Hand rechts'][:3, 3] + [.03, .03, -.13]
                k = kamera(bpy, von, ziel, w, K[:3, 1] if ego else (0, 1, 0))
                s.render.resolution_x, s.render.resolution_y = a.breite, int(a.breite * hoch)
                s.render.filepath = studio.aus(f'fahrer_{lage}_{b}' + ('' if a.outfit == 'werk' else '_' + a.outfit)) + '.jpg'
                bpy.ops.render.render(write_still=True)
                print('Bild', s.render.filepath)
                bpy.data.objects.remove(k)
            for o in obs:
                bpy.data.objects.remove(o)


if __name__ == '__main__':
    p = argparse.ArgumentParser()
    p.add_argument('--lage', default='ruhe')
    p.add_argument('--blick', default='vorn,hinten')
    p.add_argument('--outfit', default='werk')
    p.add_argument('--bike', default='donner')
    p.add_argument('--probe', type=int, default=12)
    p.add_argument('--breite', type=int, default=800)
    p.add_argument('--neu', action='store_true')
    a = p.parse_args()
    alle = {*BLICK, *AM_KNOCHEN, *EGO}
    if set(a.blick.split(',')) - alle:
        sys.exit('Blicke: ' + ' '.join(sorted(alle)))
    main(a)
