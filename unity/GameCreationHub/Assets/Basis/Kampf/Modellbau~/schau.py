"""Zeigt eine Ego-Waffe in der Hand und von außen: schau.py gewehr --blick ego,visier,seite,nah
In der Hand wie im Spiel, mit Handschuhen und Ärmeln.
schau.py <gewehr|pistole|mp|schrotflinte|scharfschuetze|mg|dmr|raketenwerfer|granate> [--blick ego,visier,seite,links,nah,hinten] [--an rotpunkt,schalldaempfer,…] [--probe 16] [--breite 800]
Maße, Griffe und Teile aus Modelle/netze.json, Rückseiten unsichtbar wie in Unity. Lack und Stoffe der gerechneten Teile sind vereinfacht, maßgeblich ist Editor/WaffenBau.cs."""
import argparse
import gzip
import json
import math
import struct
import sys
from pathlib import Path

import numpy as np

HIER = Path(__file__).resolve().parent
sys.path[:0] = [str(HIER), str(HIER.parents[1] / 'Modellbau~')]
import studio  # noqa: E402

KAMPF = HIER.parent
NETZE, TEX = KAMPF / 'Modelle/netze', KAMPF / 'Texturen'
V = lambda *a: np.array(a, float)
AUGE = V(0, 1.6, 0)  # Kamera der Ego-Sicht im Raum
ABSEITS = V(8, 1.6, 0)  # dort liegt die Waffe allein, für die Blicke von außen
UNTERARM, OBERARM = .29, .34

# Stoffe der gerechneten Teile: Farbe, Rauheit, Metall, Bild, Normale, Kachel in Metern (wie BaueStoffe in WaffenBau.cs)
STOFF = dict(stahl=('#36383a', .5, .75, 'lack.jpg', 'lack_normal.png', .09), schwarz=('#202224', .55, .45, 'lack.jpg', 'lack_normal.png', .09), kunst=('#25272a', .7, 0, 'lack.jpg', 'korn_normal.png', .05),
             sand=('#7d6a4b', .75, 0, 'lack.jpg', 'korn_normal.png', .05), olivb=('#4b5236', .62, .25, 'lack.jpg', 'lack_normal.png', .09), gummi=('#151618', .88, 0, 'lack.jpg', 'korn_normal.png', .04),
             blank=('#a2a5a9', .35, 1, 'lack.jpg', 'lack_normal.png', .09), holz=('#6b4a30', .6, 0, None, None, 1), kupfer=('#b06a3c', .35, 1, None, None, 1), brass=('#c9a14a', .35, 1, None, None, 1),
             klebeband=('#6b6960', .7, 0, 'stoff.jpg', 'gewebe_normal.png', .03), isolier=('#17181a', .55, 0, None, 'korn_normal.png', .05), rot=('#9a1f18', .55, 0, None, None, 1), gelb=('#c99a1c', .65, 0, None, None, 1),
             stoff=('#7f3a22', .8, 0, 'stoff.jpg', 'gewebe_normal.png', .045), stoffoliv=('#4c4f36', .8, 0, 'stoff.jpg', 'gewebe_normal.png', .045), handruecken=('#3c3f3b', .75, 0, 'stoff.jpg', 'gewebe_normal.png', .05),
             handfinger=('#33352f', .75, 0, 'stoff.jpg', 'gewebe_normal.png', .05), handband=('#1f2122', .78, 0, 'stoff.jpg', 'gewebe_normal.png', .03), handleder=('#2e2823', .55, 0, 'leder.jpg', 'leder_normal.png', .035),
             handplatte=('#17181a', .6, 0, None, 'korn_normal.png', .04), aermel=('#ffffff', .8, 0, 'tarn.jpg', 'gewebe_normal.png', .30), lens=('#0c1a22', .05, .6, None, None, 1), sight=('#8dff5a', .6, 0, None, None, 1),
             beschlag=('#a8a498', .7, 0, None, None, 1), laser=('#ff2a1a', .5, 0, None, None, 1), zeichen=('#ffffff', .85, 0, 'zeichen.png', None, 1), scheibe=('#9fb4bd', .05, 0, None, None, 1))


# ---------- Rechnen wie Unity (x rechts, y hoch, z vorn), Drehungen als 3×3 ----------
def einheit(v):
    return v / max(np.linalg.norm(v), 1e-9)


def quat(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def achse(a, w):
    a = einheit(np.asarray(a, float)) * math.sin(w / 2)
    return quat((*a, math.cos(w / 2)))


def von_nach(a, b):
    a, b = einheit(a), einheit(b)
    n = np.cross(a, b)
    return np.eye(3) if np.linalg.norm(n) < 1e-7 else achse(n, math.atan2(np.linalg.norm(n), a @ b))


def blick_nach(vor, hoch):
    z = einheit(vor)
    x = einheit(np.cross(hoch, z))
    return np.stack([x, np.cross(z, x), z], 1)


# ---------- Dateien ----------
DATEN = json.loads((KAMPF / 'Modelle/waffen.json').read_text())
ROH = gzip.decompress((KAMPF / 'Modelle/waffen.bytes').read_bytes())


def lies_alt(n):
    """Gerechnetes Teil aus waffen.bytes, schon in Unity-Achsen → dict P N U I (J W)"""
    e, f = n['ecken'], lambda t, k, o: np.frombuffer(ROH, t, n['ecken'] * k, n[o]).reshape(-1, k)
    t = dict(P=f('<f4', 3, 'ort').astype(float), N=f('i1', 3, 'normale') / 127., U=f('<f4', 2, 'uv').astype(float), I=np.frombuffer(ROH, '<u2', n['dreiecke'] * 3, n['index']).reshape(-1, 3).astype(int), stoff=n['stoff'])
    if 'knochen' in n:
        t['J'], t['W'] = np.frombuffer(ROH, 'u1', e * 4, n['knochen']).reshape(-1, 4), np.frombuffer(ROH, '<f4', e * 4, n['gewicht']).reshape(-1, 4)
    return t


def lies_glb(pfad):
    """Netze aus waffen-modelle.py → {Name: Teil}, von glTF nach Unity gespiegelt"""
    b = pfad.read_bytes()
    n = struct.unpack('<I', b[12:16])[0]
    j = json.loads(b[20:20 + n])

    def feld(i, k):
        a = j['accessors'][i]
        d = {5126: '<f4', 5125: '<u4', 5123: '<u2'}[a['componentType']]
        return np.frombuffer(b, d, a['count'] * k, 28 + n + j['bufferViews'][a['bufferView']]['byteOffset']).reshape(-1, k)
    aus = {}
    for m in j['meshes']:
        p = m['primitives'][0]
        a = p['attributes']
        aus[m['name']] = dict(P=feld(a['POSITION'], 3) * V(-1, 1, 1), N=feld(a['NORMAL'], 3) * V(-1, 1, 1), U=feld(a['TEXCOORD_0'], 2) * V(1, -1) + V(0, 1), I=feld(p['indices'], 1).reshape(-1, 3)[:, ::-1].astype(int), stoff=j['materials'][p['material']]['name'])
    return aus


def waffe(id_, an):
    """Alle sichtbaren Teile in Waffenlage (Ursprung = Griff der Schusshand) und der Eintrag aus netze.json"""
    w = json.loads((KAMPF / 'Modelle/netze.json').read_text())['waffen'][id_]
    da = lambda t: (t['an'] == '' or t['an'] in an) and not (t['ohne'] and set(t['ohne'].split(',')) & set(an))
    teile, zahl = [], {}
    for name, t in lies_glb(NETZE / f'{id_}.glb').items():
        e = w['teile'][name]
        t['stoff'] = t['stoff'][4:] if t['stoff'].startswith('alt:') else t['stoff']
        zahl[name + (f' ({e["an"]})' if e['an'] else '')] = len(t['I'])
        if da(e):
            teile.append(t)
    for n in next(x for x in DATEN['waffen'] if x['id'] == id_)['netze']:
        a = next((a for a in w['alt'] if a['an'] == n['an'] and a['ohne'] == n['ohne'] and a['gruppe'] in (None, n['gruppe']) and (a['stoffe'] is None or n['stoff'] in a['stoffe'])), None)
        if a and da(n) and n['gruppe'] != 'patrone':
            t = lies_alt(n)
            t['P'] = t['P'] * V(1, 1, a['lang']) + V(*a['ort'])
            teile.append(t)
    print(f'{id_}:', sum(zahl.values()), 'Dreiecke,', zahl)
    print('Aufsätze:', ', '.join(a['id'] for a in w['aufsaetze']) or 'keine', '· gezeigt:', ', '.join(an) or 'ohne')
    return w, teile


def haut(t, lage):
    """lage = je Knochen (Drehung, Ort) von der Ruhelage aus"""
    P, N = np.zeros_like(t['P']), np.zeros_like(t['P'])
    for k in range(4):
        for b in np.unique(t['J'][:, k]):
            s = (t['J'][:, k] == b) & (t['W'][:, k] > 0)
            R, o = lage[b]
            P[s] += t['W'][s, k:k + 1] * (t['P'][s] @ R.T + o)
            N[s] += t['W'][s, k:k + 1] * (t['N'][s] @ R.T)
    return dict(t, P=P, N=N)


def setz(t, R, o):
    return dict(t, P=t['P'] @ R.T + o, N=t['N'] @ R.T)


def arm(links, ort, dreh, griff):
    """Handschuh und Ärmel an einem Griff der Waffe, gerechnet wie EgoRechnung.Arm"""
    a = next(x for x in DATEN['arme'] if x['links'] == links)
    q = DATEN['haltungen'][griff['haltung']]['links' if links else 'rechts']
    welt, ruhe = [], []
    for l, zeigt in ((ruhe, False), (welt, True)):
        for i, g in enumerate(a['gelenke']):
            R, o = quat(q[i] if zeigt and i else g['dreh']), V(*g['ort'])
            if g['eltern'] >= 0:
                E, p = l[g['eltern']]
                R, o = E @ R, E @ o + p
            l.append((R, o))
    haende = [(W @ R.T, p - W @ R.T @ o) for (W, p), (R, o) in zip(welt, ruhe)]
    H, h = dreh @ quat(griff['dreh']), ort + dreh @ V(*griff['ort'])
    teile = [setz(haut(lies_alt(n), haende), H, h) for n in a['hand']]
    w = h + H @ V(0, -.004, -.018)
    schulter = V(-.2, -.42, -.06) if links else V(.25, -.33, -.14)
    zu = schulter - w
    l, lang = np.linalg.norm(zu), (UNTERARM + OBERARM) * .985
    if l > lang:
        schulter, l = w + zu * lang / l, lang
    l = max(l, .1)
    zu = (schulter - w) / l
    x = (UNTERARM ** 2 - OBERARM ** 2 + l * l) / (2 * l)
    pol = V(-.75 if links else .75, -1, -.15)
    e = w + zu * x + einheit(pol - zu * (pol @ zu)) * math.sqrt(max(0, UNTERARM ** 2 - x * x))
    A = blick_nach(w - e, H @ V(0, 1, 0))
    B = von_nach(V(0, 0, -1), A.T @ einheit(schulter - e))
    knick = V(0, 0, -UNTERARM)
    teile += [setz(haut(lies_alt(n), [(np.eye(3), V(0, 0, 0)), (B, knick - B @ knick)]), A, w) for n in a['aermel']]
    return teile + [setz(lies_alt(n), A, w) for n in a['anbauten']]


# ---------- Bild ----------
def material(name):
    import bpy
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    b = next(k for k in t.nodes if k.type == 'BSDF_PRINCIPLED')

    def bild(p, linear, kachel=1.):
        k = t.nodes.new('ShaderNodeTexImage')
        k.image = bpy.data.images.load(str(p), check_existing=True)
        k.image.colorspace_settings.name = 'Non-Color' if linear else 'sRGB'
        if kachel != 1:
            u, s = t.nodes.new('ShaderNodeTexCoord'), t.nodes.new('ShaderNodeVectorMath')
            s.operation, s.inputs[1].default_value = 'SCALE', (0, 0, 0)
            s.inputs['Scale'].default_value = 1 / kachel
            t.links.new(u.outputs['UV'], s.inputs[0])
            t.links.new(s.outputs[0], k.inputs[0])
        return k

    def mal(k, f):
        """Bild × Farbton"""
        x = t.nodes.new('ShaderNodeVectorMath')
        x.operation, x.inputs[1].default_value = 'MULTIPLY', f
        t.links.new(k.outputs[0], x.inputs[0])
        t.links.new(x.outputs[0], b.inputs['Base Color'])

    def relief(k):
        q = t.nodes.new('ShaderNodeNormalMap')
        t.links.new(k.outputs[0], q.inputs['Color'])
        t.links.new(q.outputs[0], b.inputs['Normal'])
    if (NETZE / f'{name}_farbe.jpg').exists():
        # Ton() in WaffenNetze.cs, Unity rechnet die Farbe linear
        ton = (.92, 1, 1) if name.startswith(('ar_', 'dmr')) else (1.1, 1.1, 1.12) if name.startswith('mp') else (1.8, 1.8, 1.8)
        mal(bild(NETZE / f'{name}_farbe.jpg', False), [c ** 2.2 for c in ton])
        relief(bild(NETZE / f'{name}_normal.jpg', True))
        q = t.nodes.new('ShaderNodeSeparateColor')
        t.links.new(bild(NETZE / f'{name}_orm.jpg', True).outputs[0], q.inputs[0])
        t.links.new(q.outputs[1], b.inputs['Roughness'])
        t.links.new(q.outputs[2], b.inputs['Metallic'])
    else:
        if name not in STOFF:
            print('Unbekannter Stoff (rosa):', name)
        hex_, rau, metall, f, n, kachel = STOFF.get(name, ('#ff00ff', .5, 0, None, None, 1))
        c = [min(1, int(hex_[i:i + 2], 16) / 255 * (1.3 if f and name not in ('aermel', 'zeichen') else 1)) ** 2.2 for i in (1, 3, 5)]
        b.inputs['Base Color'].default_value, b.inputs['Roughness'].default_value, b.inputs['Metallic'].default_value = (*c, 1), rau, metall
        if f:
            mal(bild(TEX / f, False, kachel), c)
        if n:
            relief(bild(TEX / n, True, kachel))
        if name in ('scheibe', 'lens'):
            b.inputs['Alpha'].default_value = .08 if name == 'scheibe' else 1
        if name in ('sight', 'laser'):
            b.inputs['Emission Color'].default_value, b.inputs['Emission Strength'].default_value = (*c, 1), 3
    aus = next(k for k in t.nodes if k.type == 'OUTPUT_MATERIAL')
    g, d, x = (t.nodes.new(k) for k in ('ShaderNodeNewGeometry', 'ShaderNodeBsdfTransparent', 'ShaderNodeMixShader'))
    t.links.new(g.outputs['Backfacing'], x.inputs[0])
    t.links.new(b.outputs[0], x.inputs[1])
    t.links.new(d.outputs[0], x.inputs[2])
    t.links.new(x.outputs[0], aus.inputs['Surface'])
    return m


def netz(t, ort):
    """Unity-Achsen → Blender"""
    import bpy
    P, N = t['P'] + ort, t['N']
    I = t['I'][:, ::-1]
    me = bpy.data.meshes.new(t['stoff'])
    me.from_pydata(np.c_[-P[:, 0], -P[:, 2], P[:, 1]].tolist(), [], I.tolist())
    me.uv_layers.new().data.foreach_set('uv', t['U'][I.ravel()].astype('f4').ravel())
    N = np.c_[-N[:, 0], -N[:, 2], N[:, 1]]
    me.normals_split_custom_set_from_vertices((N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)).tolist())
    me.materials.append(material(t['stoff']))
    o = bpy.data.objects.new(t['stoff'], me)
    bpy.context.scene.collection.objects.link(o)
    return o


def zeige(id_, an, blicke, aus, probe, breite):
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    w, teile = waffe(id_, an)
    auf = [a for a in w['aufsaetze'] if a['id'] in an]
    # wie WaffenModell.Setze: Griffe vom Aufsatz am Vorderschaft, Visier von der Optik
    griffe = {k: v for g in (w['griffe'], *(a['griffe'] for a in auf if a['platz'] == 'Vorderschaft')) for k, v in g.items()}
    anker = next((a['anker'] for a in auf if a['platz'] == 'Optik'), w['anker'])
    lagen = {}
    for name in ('ego', 'visier'):
        if name in blicke:
            e = name == 'visier'
            ort = V(-anker['sichtX'], -anker['sichtY'], anker['zielZ']) if e else V(*w['huefte'])
            dreh = np.eye(3) if e else achse((1, 0, 0), -.046) @ achse((0, 1, 0), -.026) @ achse((0, 0, 1), -.045)
            l = [setz(t, dreh, ort) for t in teile]
            for links in (True, False):
                l += arm(links, ort, dreh, griffe['links' if links else 'rechts'])
            lagen[name] = [netz(t, AUGE) for t in l]
    for t in teile:
        netz(t, ABSEITS)
    P = np.concatenate([t['P'][np.unique(t['I'])] for t in teile])
    lo, hi = P.min(0), P.max(0)
    m, r = (lo + hi) / 2 + ABSEITS, np.linalg.norm(hi - lo) / 2
    print('Größe (breit × hoch × lang): ' + ' × '.join(f'{v:.3f}' for v in hi - lo), 'm, hinten', round(lo[2], 3), 'vorn', round(hi[2], 3))
    s = studio.aufbau(probe, breite)
    s.camera.data.clip_start = .005
    gl = lambda p: (-p[0], p[1], p[2])
    weg = r * 50 / 18 * 1.12
    sicht = {'seite': V(1, .12, 0), 'links': V(-1, .12, 0), 'hinten': V(-.45, .45, -1)}
    for b in blicke:
        for n, l in lagen.items():
            for o in l:
                o.hide_render = n != b
        datei = f'{aus}_{b}.jpg'
        if b in lagen:  # 60° Blickwinkel in der Höhe wie EgoAnsicht.SICHT
            studio.foto(s, gl(AUGE), gl(AUGE + V(0, 0, 1)), 10.125 / math.tan(math.radians(30)), datei)
        elif b == 'nah':  # Kasten und Abzug aus einer Handlänge
            z = ABSEITS + V(0, .03, min(.09, m[2]))
            studio.foto(s, gl(z + V(.20, .10, -.16) * 1.35), gl(z), 42, datei)
        else:
            studio.foto(s, gl(m + einheit(sicht[b]) * weg), gl(m), 50, datei)


if __name__ == '__main__':
    a = argparse.ArgumentParser()
    a.add_argument('waffe')
    a.add_argument('--blick', default='ego,seite')
    a.add_argument('--an', default='')
    a.add_argument('--probe', type=int, default=16)
    a.add_argument('--breite', type=int, default=800)
    a = a.parse_args()
    zeige(a.waffe, [x for x in a.an.split(',') if x], a.blick.split(','), studio.aus(a.waffe), a.probe, a.breite)
