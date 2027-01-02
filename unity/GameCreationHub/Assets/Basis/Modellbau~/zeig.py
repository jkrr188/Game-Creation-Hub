"""Zeigt irgendein Modell (.glb, .fbx) ohne Unity, Kamera stellt sich selbst auf.
zeig.py <datei.glb ab Spielordner oder Assets/…> [--teil name,name] [--blick vorn,hinten,seite,front,heck,oben,nah] [--probe 24] [--breite 960] [--liste]
  --blatt                     alle Blicke in einem Bild, ein Read reicht (ohne --blick: vorn, hinten, seite, nah)
  --vergleich <alte.glb>      Vorher | Nachher nebeneinander, gleiche Kamera; git:HEAD (auch git:<Zweig>) nimmt den gespeicherten Stand derselben Datei
  --bilder Texturen/pickup    Farbe, Normal und Maske auflegen (_farbe, _normal/_nor_gl, _maske/_arm), auch stoff=Anfang,…; --bilder-alt für die Vergleichsseite
  --rueckseiten               Rückseiten zeigen (sonst unsichtbar wie in Unity)
Ohne Bilder bekommt jedes Material eine eigene Farbe: Hier zählt die Form, den Stoff gibt erst Unity dazu."""
import argparse
import colorsys
import os
import sys
import tempfile
import zlib
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import studio  # noqa: E402

RICHTUNG = {'vorn': (.62, .32, .9), 'hinten': (-.62, .36, -.9), 'seite': (1, .12, .02), 'rechts': (-1, .12, .02), 'front': (0, .12, 1), 'heck': (0, .15, -1), 'oben': (.15, 1, .1), 'nah': (.75, .25, .7)}


def laden(datei):
    import bpy
    vorher, stoffe = set(bpy.data.objects), set(bpy.data.materials)
    (bpy.ops.import_scene.fbx if str(datei).lower().endswith('.fbx') else bpy.ops.import_scene.gltf)(filepath=str(datei))
    neu = set(bpy.data.objects) - vorher
    return [o for o in bpy.context.scene.objects if o in neu and o.type == 'MESH'], [m for m in bpy.data.materials if m not in stoffe]


def rein(name):
    """Zweiter Import heißt „lack.001“"""
    return name[:-4] if name[-4:-3] == '.' and name[-3:].isdigit() else name


def belegt(m):
    return bool(m.node_tree) and any(k.type == 'TEX_IMAGE' for k in m.node_tree.nodes)


def bespannen(m, b):
    """Farbe, Normal (+Y) und Maske (R Metall, A Glätte) oder arm (G Rauheit, B Metall) wie in HDRP"""
    import bpy
    m.use_nodes = True
    k, v = m.node_tree.nodes, m.node_tree.links
    k.clear()
    aus, p = k.new('ShaderNodeOutputMaterial'), k.new('ShaderNodeBsdfPrincipled')
    v.new(p.outputs[0], aus.inputs[0])

    def bild(art, daten=True):
        t = k.new('ShaderNodeTexImage')
        t.image = bpy.data.images.load(str(b[art]), check_existing=True)
        if daten:
            t.image.colorspace_settings.name = 'Non-Color'
            t.image.alpha_mode = 'CHANNEL_PACKED'
        return t
    if 'farbe' in b:
        v.new(bild('farbe', False).outputs[0], p.inputs['Base Color'])
    if 'normal' in b:
        n = k.new('ShaderNodeNormalMap')
        v.new(bild('normal').outputs[0], n.inputs['Color'])
        v.new(n.outputs[0], p.inputs['Normal'])
    if 'maske' in b or 'arm' in b:
        t, s = bild('maske' if 'maske' in b else 'arm'), k.new('ShaderNodeSeparateColor')
        v.new(t.outputs[0], s.inputs[0])
        if 'maske' in b:
            u = k.new('ShaderNodeMath')
            u.operation, u.inputs[0].default_value = 'SUBTRACT', 1
            v.new(t.outputs[1], u.inputs[1])
            v.new(s.outputs[0], p.inputs['Metallic']), v.new(u.outputs[0], p.inputs['Roughness'])
        else:
            v.new(s.outputs[2], p.inputs['Metallic']), v.new(s.outputs[1], p.inputs['Roughness'])


def merkfarbe(m):
    b = next((k for k in m.node_tree.nodes if k.type == 'BSDF_PRINCIPLED'), None) if m.node_tree else None
    if b:
        b.inputs['Base Color'].default_value = (*colorsys.hsv_to_rgb(zlib.crc32(rein(m.name).encode()) % 360 / 360, .3, .45), 1)
        b.inputs['Roughness'].default_value, b.inputs['Metallic'].default_value = .45, 0


def einseitig(m):
    k, v = m.node_tree.nodes, m.node_tree.links
    aus = next((x for x in k if x.type == 'OUTPUT_MATERIAL' and x.inputs[0].links), None)
    if aus:
        g, d, x = k.new('ShaderNodeNewGeometry'), k.new('ShaderNodeBsdfTransparent'), k.new('ShaderNodeMixShader')
        v.new(aus.inputs[0].links[0].from_socket, x.inputs[1])
        v.new(g.outputs['Backfacing'], x.inputs[0]), v.new(d.outputs[0], x.inputs[2]), v.new(x.outputs[0], aus.inputs[0])


def zusammen(reihen, ziel, titel=()):
    """Bilder (Zeilen mit Pfaden) in ein Bild, höchstens 2000 breit"""
    from PIL import Image, ImageDraw, ImageFont
    B = [[Image.open(p).convert('RGB') for p in r] for r in reihen]
    b, h = B[0][0].size
    f = min(1, 2000 / (b * max(map(len, B))))
    b, h = int(b * f), int(h * f)
    A = Image.new('RGB', (b * max(map(len, B)) + 4 * (max(map(len, B)) - 1), h * len(B) + 4 * (len(B) - 1)), (20, 20, 20))
    try:
        s = ImageFont.truetype(studio.schrift('Bold'), max(14, b // 42))
    except OSError:
        s = ImageFont.load_default()
    for y, r in enumerate(B):
        for x, i in enumerate(r):
            A.paste(i.resize((b, h), Image.LANCZOS), (x * (b + 4), y * (h + 4)))
            if titel:
                ImageDraw.Draw(A).text((x * (b + 4) + 10, y * (h + 4) + 8), titel[y][x], (255, 255, 255), s, stroke_width=2, stroke_fill=(0, 0, 0))
    A.save(ziel, quality=90)
    print('Bild', ziel)


def zeige(datei, blicke, teil='', probe=24, breite=960, liste=False, blatt=False, vergleich=None, bilder=None, vergleich_bilder=None, rueckseiten=False):
    """bilder = {Stoff: {farbe, normal, maske oder arm: Pfad}}"""
    import bpy
    from mathutils import Vector
    datei = Path(datei)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    alt, alt_stoffe = laden(vergleich) if vergleich else ([], [])
    netze, stoffe = laden(datei)
    summe = 0
    for o in netze:
        n = sum(len(p.vertices) - 2 for p in o.data.polygons)
        summe += n
        if liste:
            print(f'{o.name:28} {n:7} Dreiecke  {", ".join(rein(m.name) for m in o.data.materials if m)}')
    print(f'{datei.name}: {len(netze)} Teile, {summe} Dreiecke' + (f' (vorher {sum(len(p.vertices) - 2 for o in alt for p in o.data.polygons)})' if alt else ''))
    if teil:
        for l in (alt, netze):
            for o in [o for o in l if not any(t in o.name for t in teil.split(','))]:
                l.remove(o)
                bpy.data.objects.remove(o)
        if not netze:
            sys.exit('Kein Teil heißt so, Namen zeigt --liste')
    frueher = {rein(m.name): m for m in alt_stoffe if belegt(m)}
    for l, objekte, b in ((alt_stoffe, alt, vergleich_bilder or {}), (stoffe, netze, bilder or {})):
        for m in l:
            if rein(m.name) in b:
                bespannen(m, b[rein(m.name)])
            elif not belegt(m):
                if l is stoffe and rein(m.name) in frueher:  # veredelte Dateien tragen keine Bilder: Stoff vom alten Stand nehmen
                    for o in objekte:
                        for i, x in enumerate(o.data.materials):
                            if x == m:
                                o.data.materials[i] = frueher[rein(m.name)]
                else:
                    merkfarbe(m)
    for m in [] if rueckseiten else {*alt_stoffe, *stoffe}:
        if m.node_tree:
            einseitig(m)
    bpy.context.view_layer.update()
    E = [o.matrix_world @ Vector(c) for o in netze for c in o.bound_box]
    lo, hi = (Vector([f(e[i] for e in E) for i in range(3)]) for f in (min, max))
    m, r = (lo + hi) / 2, (hi - lo).length / 2
    print('Größe (Breite x Höhe x Länge):', ' x '.join(f'{v:.2f}' for v in (hi.x - lo.x, hi.z - lo.z, hi.y - lo.y)), 'm')
    davor = set(bpy.data.objects)
    s = studio.aufbau(probe, breite)
    next(o for o in s.objects if o not in davor and o.type == 'MESH').location.z = lo.z
    s.camera.data.clip_start = min(.02, r * .02)
    ziel = (m.x, m.z, -m.y)
    seiten = [('vorher', alt), ('nachher', netze)] if vergleich else [('', netze)]
    zwischen, reihen = Path(tempfile.mkdtemp()) if vergleich or blatt else None, []
    for b in blicke:
        d = Vector(RICHTUNG[b]).normalized()
        weg = r * (2.0 if b == 'nah' else 3.1)
        if b != 'nah':  # Gedrungenes ganz ins Bild: weiter weg, bis jede Ecke des Kastens hineinpasst
            w = Vector((d.x, -d.z, d.y))
            x = w.cross(Vector((0, 0, 1))).normalized()
            y = x.cross(w)
            weg = max([weg] + [(c - m).dot(w) + max(abs((c - m).dot(x)) / .34, abs((c - m).dot(y)) / .19) for c in E])
        d *= weg
        reihe = []
        for wann, objekte in seiten:
            for o in {*alt, *netze}:
                o.hide_render = o not in objekte
            f = str(zwischen / f'{b}_{wann}.jpg') if zwischen else studio.aus(f'{datei.stem}_{b}.jpg')
            studio.foto(s, tuple(z + k for z, k in zip(ziel, d)), ziel, 50, f)
            reihe.append((f, f'{b} {wann}'))
        reihen.append(reihe)
    if blatt and not vergleich:
        reihen = [sum(reihen[i:i + 2], []) for i in range(0, len(reihen), 2)]
    if blatt:
        zusammen([[f for f, _ in r] for r in reihen], studio.aus(f'{datei.stem}_blatt.jpg'), [[t for _, t in r] for r in reihen])
    elif vergleich:
        for b, r in zip(blicke, reihen):
            zusammen([[f for f, _ in r]], studio.aus(f'{datei.stem}_{b}.jpg'), [[t for _, t in r]])


if __name__ == '__main__':
    from einlesen import aus_git, bilder_wahl, finde, lies
    a = argparse.ArgumentParser()
    a.add_argument('datei')
    a.add_argument('--teil', default='')
    a.add_argument('--blick', default='')
    a.add_argument('--probe', type=int, default=24)
    a.add_argument('--breite', type=int, default=960)
    a.add_argument('--liste', action='store_true')
    a.add_argument('--blatt', action='store_true')
    a.add_argument('--vergleich', default='')
    a.add_argument('--bilder', default='')
    a.add_argument('--bilder-alt', default='')
    a.add_argument('--rueckseiten', action='store_true')
    a = a.parse_args()
    datei, alt = finde(a.datei), None
    if a.vergleich.startswith('git:'):
        alt = Path(tempfile.mkdtemp()) / datei.name
        alt.write_bytes(aus_git(datei, a.vergleich[4:] or 'HEAD'))
    elif a.vergleich:
        alt = finde(a.vergleich)
    namen = lambda d, t: bilder_wahl(t, [s for n in lies(d).netze for s in n.teile]) if t else None
    try:
        neu, frueher = namen(datei, a.bilder), namen(alt, a.bilder_alt or (a.bilder if a.vergleich.startswith('git:') else '')) if alt else None
    except FileNotFoundError as e:
        sys.exit(str(e))
    blicke = (a.blick or ('vorn,hinten,seite,nah' if a.blatt else 'vorn,hinten')).split(',')
    falsch = [b for b in blicke if b not in RICHTUNG]
    if falsch:
        sys.exit(f'Blick {", ".join(falsch)} gibt es nicht, es gibt: {", ".join(RICHTUNG)}')
    zeige(datei, blicke, a.teil, a.probe, a.breite, a.liste, a.blatt, alt, neu, frueher, a.rueckseiten)
