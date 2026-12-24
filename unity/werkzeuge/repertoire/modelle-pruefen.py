#!/usr/bin/env python3
"""Prüft die Requisiten-Auswahl fürs Unity-Repertoire und schreibt die gemessenen Felder hinein.

Von Hand gepflegt: id, gruppe, name, tags, wofuer, quellId, stufe in
tools/unity/repertoire/auswahl-modelle.json. Dieses Skript ergänzt masse, dreiecke, satz, teile,
plaetze, varianten, durchsicht, lods, fehlt und macht die Vorschau-Tafeln docs/bilder/repertoire/modelle-<gruppe>.jpg.

  python3 -I modelle-pruefen.py laden        FBX und kleine Texturen holen (Zwischenspeicher REP_CACHE)
  python3 -I modelle-pruefen.py blender      messen und Vorschau rendern (nur was noch fehlt)
  python3 -I modelle-pruefen.py schreiben    Messwerte in die Auswahl eintragen, Verstöße melden
  python3 -I modelle-pruefen.py tafeln       Vorschau-Tafeln schreiben

Felder: plaetze = Materialplatz im FBX -> Vorsatz der Bilder bei Poly Haven ('' = Diffuse/nor_gl/arm, 'glass' =
glass_diff/glass_nor_gl/glass_arm); leer, wenn alles auf '' liegt. teile[].name ist das größte Objekt, teile[].objekte
nennt alle, wenn mehrere FBX-Objekte ein Stück ergeben. fehlt = Bild, das es nicht gibt -> Ersatzbild oder null.
varianten = weitere Vorsätze, die denselben Platz anders färben. satz darf von Hand gesetzt werden,
massstab auch: empfohlene Verkleinerung/Vergrößerung für Modelle, die unnatürlich groß gebaut sind (masse bleibt ungeändert).

Umgebung: BLENDER (Standard /opt/blender/blender), REP_CACHE (Standard /tmp/rep-cache/modelle).
"""
import hashlib, json, os, re, subprocess, sys, urllib.request
from concurrent.futures import ThreadPoolExecutor

HIER = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HIER, '..', '..', '..'))
AUSWAHL = os.path.join(REPO, 'tools/unity/repertoire/auswahl-modelle.json')
TAFELN = os.path.join(REPO, 'docs/bilder/repertoire')
CACHE = os.environ.get('REP_CACHE', '/tmp/rep-cache/modelle')
BLENDER = os.environ.get('BLENDER', '/opt/blender/blender')
API = 'https://api.polyhaven.com/files/'
KOPF = {'User-Agent': 'asset-fetch/1.0'}
GRUPPEN = ['strasse', 'bau', 'industrie', 'behaelter', 'moebel', 'technik', 'licht', 'werkzeug', 'deko', 'essen', 'fahrzeug']
# Sätze, bei denen mehrere FBX-Objekte zusammen ein Stück ergeben (Hydrant mit Kappen, Koffer mit Griff).
HAUFEN = {'hydrant', 'muelltonne', 'koffer', 'kiste_militaer_b', 'flutlicht', 'laborsatz', 'teeservice', 'strommast_satz'}
# Bilder anderer Modelle, die bei Poly Haven versehentlich mit im Ordner liegen: keine Farbvarianten.
FREMD = {'industrial_wall_sconce', 'rusted_wheel_rim_02'}
LOD = re.compile(r'_LOD(\d+)$', re.I)
DURCHSICHT = re.compile(r'(?:^|_)(alpha|opacity)$', re.I)


def auswahl():
    with open(AUSWAHL, encoding='utf-8') as f:
        return json.load(f)


def hole(url):
    fehler = None
    for _ in range(4):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=KOPF), timeout=180) as r:
                return r.read()
        except Exception as e:  # Netz: noch einmal versuchen
            fehler = e
    raise fehler


def sichern(ziel, eintrag):
    if os.path.exists(ziel):
        return
    if not eintrag['url'].startswith('https://dl.polyhaven.org/'):
        raise ValueError('fremder Host: ' + eintrag['url'])
    daten = hole(eintrag['url'])
    if hashlib.md5(daten).hexdigest() != eintrag['md5']:
        raise ValueError('Prüfsumme falsch: ' + eintrag['url'])
    with open(ziel + '.teil', 'wb') as f:
        f.write(daten)
    os.replace(ziel + '.teil', ziel)


def dateien(qid):
    with open(os.path.join(CACHE, qid, 'dateien.json')) as f:
        return json.load(f)


def vorsaetze(f):
    """Schlüssel-Vorsätze mit Farbbild: 'Diffuse' -> '', 'brick_diff' -> 'brick'."""
    aus = {}
    for k in f:
        if k == 'Diffuse':
            aus[''] = k
        elif k.endswith('_diff'):
            aus[k[:-5]] = k
    return aus


def nur_glas(f):
    """Vorsätze ohne eigenes Farbbild, aber mit Durchsicht oder Rauheit, z. B. 'glass'."""
    return {k.rsplit('_', 1)[0] for k in f if re.search(r'^glass_(alpha|opacity|arm)$', k)} - set(vorsaetze(f))


def karte(vor, was):
    return f'{vor}_{was}' if vor else was


def jpg(f, k, stufe='2k'):
    return f.get(k, {}).get(stufe, {}).get('jpg') if k else None


def laden():
    def eins(e):
        q = e['quellId']
        ordner = os.path.join(CACHE, q)
        os.makedirs(ordner, exist_ok=True)
        d = os.path.join(ordner, 'dateien.json')
        if not os.path.exists(d):
            roh = hole(API + q)
            json.loads(roh)
            with open(d, 'wb') as f:
                f.write(roh)
        f = dateien(q)
        sichern(os.path.join(ordner, q + '.fbx'), f['fbx']['2k']['fbx'])
        for vor, k in vorsaetze(f).items():
            if jpg(f, k, '1k'):
                sichern(os.path.join(ordner, f'v_{vor}_diff.jpg'), jpg(f, k, '1k'))
        for k in f:
            if DURCHSICHT.search(k) and jpg(f, k, '1k'):
                sichern(os.path.join(ordner, f'v_{k.lower()}.jpg'), jpg(f, k, '1k'))
        return q

    def sicher(e):
        try:
            return eins(e)
        except Exception as x:
            print('FEHLER', e['quellId'], x)
    with ThreadPoolExecutor(8) as p:
        n = [x for x in p.map(sicher, auswahl()) if x]
    print('geladen', len(n))


# ---------------------------------------------------------------- in Blender

def zuordnen(slot, bilder, f, q):
    """Materialplatz im FBX -> Schlüssel-Vorsatz. Erst über den Bildnamen im FBX, dann über den Platznamen."""
    vs = vorsaetze(f)
    if 'glass' in nur_glas(f) and 'glass' in slot.lower():
        return 'glass'
    if len(vs) == 1:
        return next(iter(vs))
    for b in bilder:
        for vor, k in vs.items():
            url = (jpg(f, k) or {}).get('url', '')
            stamm = re.sub(r'_2k$', '', os.path.splitext(os.path.basename(url))[0]).lower()
            name = re.sub(r'_[1248]k$', '', os.path.splitext(os.path.basename(b))[0]).lower()
            if stamm and stamm == name:
                return vor
    s = re.sub(r'\.\d{3}$', '', slot).lower()
    rest = s.replace(q.lower(), '').strip('_ ')
    treffer = [v for v in vs if v and (v.lower() == rest or v.lower() in rest)]
    if treffer:
        return max(treffer, key=len)
    return '' if '' in vs else None


def in_blender(ids):
    import bpy, math
    from mathutils import Vector
    for e in auswahl():
        q = e['quellId']
        if q not in ids:
            continue
        ordner = os.path.join(CACHE, q)
        try:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            f = dateien(q)
            bpy.ops.import_scene.fbx(filepath=os.path.join(ordner, q + '.fbx'))
            bpy.context.view_layer.update()
            objekte = [o for o in bpy.context.scene.objects if o.type == 'MESH']
            teile, plaetze, unklar, lods = [], {}, [], []
            alle_lo, alle_hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
            for o in objekte:
                o.data.calc_loop_triangles()
                stufe = LOD.search(o.name)
                if stufe and stufe.group(1) != '0':
                    o.hide_render = True  # Unity macht aus _LOD0.._LODn selbst eine LOD-Gruppe
                    lods.append(o.name)
                    continue
                pk = [o.matrix_world @ v.co for v in o.data.vertices]
                if not pk or not len(o.data.loop_triangles):  # leere Hilfskurven
                    continue
                lo = Vector([min(p[i] for p in pk) for i in range(3)])
                hi = Vector([max(p[i] for p in pk) for i in range(3)])
                alle_lo = Vector(map(min, alle_lo, lo))
                alle_hi = Vector(map(max, alle_hi, hi))
                teile.append({'name': o.name, 'lo': list(lo), 'hi': list(hi), 'pivot': list(o.matrix_world.translation),
                              'dreiecke': len(o.data.loop_triangles), 'eltern': o.parent.name if o.parent else '',
                              'uv': len(o.data.uv_layers), 'plaetze': [s.material.name if s.material else '' for s in o.material_slots]})
            for m in [m for m in bpy.data.materials if m.users]:
                if not any(m.name in t['plaetze'] for t in teile):
                    continue
                bilder = []
                if m.node_tree:
                    bilder = [n.image.filepath or n.image.name for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image]
                bilder = [b.replace('\\', '/') for b in bilder]
                bilder.sort(key=lambda b: '_diff' not in b.lower())
                vor = zuordnen(m.name, bilder, f, q)
                if vor is None:
                    unklar.append([m.name, bilder])
                    vor = next(iter(vorsaetze(f)), '')
                plaetze[m.name] = vor
                m.use_nodes = True
                nt = m.node_tree
                nt.nodes.clear()
                aus = nt.nodes.new('ShaderNodeOutputMaterial')
                bs = nt.nodes.new('ShaderNodeBsdfPrincipled')
                bs.inputs['Roughness'].default_value = 0.6
                nt.links.new(bs.outputs[0], aus.inputs[0])
                if vor in nur_glas(f):
                    bs.inputs['Alpha'].default_value = 0.15
                    bs.inputs['Roughness'].default_value = 0.1
                    continue
                bild = os.path.join(ordner, f'v_{vor}_diff.jpg')
                if os.path.exists(bild):
                    t = nt.nodes.new('ShaderNodeTexImage')
                    t.image = bpy.data.images.load(bild)
                    nt.links.new(t.outputs[0], bs.inputs['Base Color'])
                for w in ('alpha', 'opacity'):
                    a = os.path.join(ordner, 'v_' + karte(vor, w).lower() + '.jpg')
                    if os.path.exists(a):
                        t = nt.nodes.new('ShaderNodeTexImage')
                        t.image = bpy.data.images.load(a)
                        t.image.colorspace_settings.name = 'Non-Color'
                        nt.links.new(t.outputs[0], bs.inputs['Alpha'])
                        break
            mass = {'lo': list(alle_lo), 'hi': list(alle_hi), 'teile': teile, 'plaetze': plaetze, 'unklar': unklar, 'lods': lods}
            with open(os.path.join(ordner, 'mass.json'), 'w') as g:
                json.dump(mass, g)

            sz = bpy.context.scene
            mitte = (alle_lo + alle_hi) / 2
            r = (alle_hi - alle_lo).length / 2
            w = bpy.data.worlds.new('w')
            sz.world = w
            w.use_nodes = True
            w.node_tree.nodes['Background'].inputs[0].default_value = (0.75, 0.8, 0.88, 1)
            w.node_tree.nodes['Background'].inputs[1].default_value = 0.7
            so = bpy.data.objects.new('so', bpy.data.lights.new('so', 'SUN'))
            so.data.energy = 3.2
            so.data.angle = 0.15
            so.rotation_euler = (math.radians(48), 0, math.radians(35))
            sz.collection.objects.link(so)
            ka = bpy.data.objects.new('ka', bpy.data.cameras.new('ka'))
            sz.collection.objects.link(ka)
            sz.camera = ka
            ka.data.angle = math.radians(30)
            ka.data.clip_start = r / 100
            ka.data.clip_end = r * 50
            blick = Vector((0.45, -1, 0.42)).normalized()
            ka.rotation_euler = blick.to_track_quat('Z', 'Y').to_euler()
            bpy.context.view_layer.update()
            ecken = [Vector((x, y, z)) for x in (alle_lo.x, alle_hi.x) for y in (alle_lo.y, alle_hi.y) for z in (alle_lo.z, alle_hi.z)]
            ort, _ = ka.camera_fit_coords(bpy.context.evaluated_depsgraph_get(), [k for p in ecken for k in p])
            ka.location = mitte + (ort - mitte) * 1.03
            sz.render.engine = 'CYCLES'
            sz.cycles.device = 'CPU'
            sz.cycles.samples = 12
            sz.cycles.use_denoising = True
            sz.cycles.max_bounces = 3
            sz.cycles.transparent_max_bounces = 12
            sz.render.resolution_x = sz.render.resolution_y = 420
            sz.render.film_transparent = True
            sz.view_settings.view_transform = 'Standard'
            sz.render.image_settings.file_format = 'PNG'
            sz.render.filepath = os.path.join(ordner, 'vorschau.png')
            bpy.ops.render.render(write_still=True)
            print('REP ok', q, len(teile), 'Teile', flush=True)
        except Exception as x:
            print('REP FEHLER', q, repr(x), flush=True)


def blender(menge=20):
    offen = [e['quellId'] for e in auswahl()
             if os.path.exists(os.path.join(CACHE, e['quellId'], e['quellId'] + '.fbx'))
             and not os.path.exists(os.path.join(CACHE, e['quellId'], 'vorschau.png'))]
    for i in range(0, len(offen), menge):
        # Häppchenweise, damit andere Helfer zwischendurch an den gemeinsamen Blender kommen.
        p = subprocess.run(['flock', '/tmp/blender.lock', BLENDER, '--background', '--factory-startup', '--python', os.path.abspath(__file__),
                            '--', *offen[i:i + menge]], capture_output=True, text=True)
        for z in p.stdout.splitlines():
            if z.startswith('REP'):
                print(z, flush=True)
        if p.returncode:
            print(p.stderr[-1500:])


# ---------------------------------------------------------------- eintragen

def rund(x):
    return round(x, 3) if x < 1 else round(x, 2)


def unity(lo, hi):
    """Blender (X, Y Tiefe, Z hoch) -> Unity [Breite, Höhe, Tiefe]."""
    return [rund(hi[0] - lo[0]), rund(hi[2] - lo[2]), rund(hi[1] - lo[1])]


def gruppen_nebeneinander(teile):
    """Zahl der Haufen aus sich berührenden Teilen: mehr als einer heißt, das FBX ist ein Satz."""
    n = len(teile)
    eltern = list(range(n))

    def find(i):
        while eltern[i] != i:
            i = eltern[i]
        return i
    for i in range(n):
        for j in range(i):
            a, b = teile[i], teile[j]
            if all(a['lo'][k] <= b['hi'][k] + .01 and b['lo'][k] <= a['hi'][k] + .01 for k in range(3)):
                eltern[find(i)] = find(j)
    return [find(i) for i in range(n)]


def stuecke(e, teile):
    if e['id'] not in HAUFEN:
        return [{'name': t['name'], 'masse': unity(t['lo'], t['hi']), 'dreiecke': t['dreiecke']} for t in teile]
    haufen = {}
    for t, h in zip(teile, gruppen_nebeneinander(teile)):
        vor = re.match(r'preset_\d+', t['name'])
        haufen.setdefault(vor.group(0) if vor else h, []).append(t)
    aus = []
    for ts in haufen.values():
        lo = [min(t['lo'][k] for t in ts) for k in range(3)]
        hi = [max(t['hi'][k] for t in ts) for k in range(3)]
        haupt = max(ts, key=lambda t: t['dreiecke'])
        s = {'name': haupt['name'], 'masse': unity(lo, hi), 'dreiecke': sum(t['dreiecke'] for t in ts)}
        if len(ts) > 1:
            s['objekte'] = [t['name'] for t in ts]
        aus.append(s)
    return aus


def schreiben():
    liste, probleme = auswahl(), []
    for e in liste:
        q = e['quellId']
        f = dateien(q)
        with open(os.path.join(CACHE, q, 'mass.json')) as g:
            m = json.load(g)
        for k in ('masse', 'dreiecke', 'teile', 'plaetze', 'varianten', 'durchsicht', 'lods', 'fehlt'):
            e.pop(k, None)
        von_hand = e.pop('satz', None)
        e['masse'] = unity(m['lo'], m['hi'])
        e['dreiecke'] = sum(t['dreiecke'] for t in m['teile'])
        satz = von_hand if von_hand is not None else len(set(gruppen_nebeneinander(m['teile']))) > 1
        if satz:
            e['satz'] = True
            e['teile'] = stuecke(e, m['teile'])
        elif von_hand is False:
            e['satz'] = False
        if m['lods']:
            e['lods'] = len(m['lods']) + 1
        vs = vorsaetze(f)
        benutzt = set(m['plaetze'].values())
        e['plaetze'] = {} if benutzt == {''} else dict(sorted(m['plaetze'].items()))
        rest = sorted(v for v in vs if v and v not in benutzt and v not in FREMD)
        if rest:
            e['varianten'] = rest
        durch = [k for k in f if DURCHSICHT.search(k) and jpg(f, k) and DURCHSICHT.sub('', k) in benutzt]
        if durch:
            e['durchsicht'] = sorted(durch)
        for v in sorted(benutzt):
            for w in (vs.get(v) or karte(v, 'diff'), karte(v, 'nor_gl'), karte(v, 'arm')):
                if not jpg(f, w, '2k') or (e['stufe'] == '4k' and not jpg(f, w, '4k')):
                    # Graffiti ist nur ein anderes Farbbild auf demselben Rollladen, der Rest kommt vom Grundmaterial.
                    ersatz = w[len(v) + 1:] if v == 'graffiti' else None
                    e.setdefault('fehlt', {})[w] = ersatz
                    if ersatz is None:
                        probleme.append(f"{e['id']}: {w} fehlt in {e['stufe']}, kein Ersatz")
        for name, bilder in m['unklar']:
            probleme.append(f"{e['id']}: Materialplatz {name} unklar {bilder}")
        if not all(t['uv'] for t in m['teile']):
            probleme.append(f"{e['id']}: Teil ohne UV")
        grenze = 200000 if max(e['masse']) > 6 else 60000
        groesstes = max(t['dreiecke'] for t in e['teile']) if satz else e['dreiecke']
        if groesstes > grenze:
            probleme.append(f"{e['id']}: {groesstes} Dreiecke")
    with open(AUSWAHL, 'w', encoding='utf-8') as g:
        # Ein Eintrag je Zeile hält Änderungen im Repo lesbar.
        g.write('[\n' + ',\n'.join('  ' + json.dumps(e, ensure_ascii=False) for e in liste) + '\n]\n')
    print(len(liste), 'Einträge;', len(probleme), 'Probleme')
    print('\n'.join(probleme))


def tafeln():
    from PIL import Image, ImageDraw, ImageFont
    os.makedirs(TAFELN, exist_ok=True)
    schrift = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf', 13)
    K, U, S = 212, 38, 6
    for g in GRUPPEN:
        es = [e for e in auswahl() if e['gruppe'] == g]
        if not es:
            continue
        zeilen = -(-len(es) // S)
        t = Image.new('RGB', (S * K, zeilen * (K + U)), (196, 198, 202))
        d = ImageDraw.Draw(t)
        for i, e in enumerate(es):
            x, y = i % S * K, i // S * (K + U)
            v = Image.open(os.path.join(CACHE, e['quellId'], 'vorschau.png')).convert('RGBA')
            v = v.crop(v.getbbox())
            v.thumbnail((K - 16, K - 16), Image.LANCZOS)
            t.paste(v, (x + (K - v.width) // 2, y + (K - v.height) // 2), v)
            d.text((x + K / 2, y + K + 8), e['id'], font=schrift, fill=(15, 15, 18), anchor='mm')
            if 'masse' in e:
                zusatz = f" · {len(e['teile'])} Teile" if e.get('teile') else ''
                d.text((x + K / 2, y + K + 25), ' × '.join(f'{m:g}' for m in e['masse']) + ' m' + zusatz, font=schrift.font_variant(size=11), fill=(70, 72, 78), anchor='mm')
        ziel = os.path.join(TAFELN, f'modelle-{g}.jpg')
        for guete in range(86, 40, -6):
            t.save(ziel, quality=guete, optimize=True)
            if os.path.getsize(ziel) < 480_000:
                break
        print(ziel, os.path.getsize(ziel) // 1024, 'KB')


if __name__ == '__main__':
    if '--' in sys.argv:
        in_blender(set(sys.argv[sys.argv.index('--') + 1:]))
    else:
        befehl = {'laden': laden, 'blender': blender, 'schreiben': schreiben, 'tafeln': tafeln}.get(sys.argv[1] if len(sys.argv) > 1 else '')
        if not befehl:
            sys.exit(__doc__)
        befehl()
