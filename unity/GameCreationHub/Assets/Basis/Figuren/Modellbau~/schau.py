"""Zeigt eine Figur, still und beim Zielen: schau.py soldat --blick vorn,gesicht,haende [--neu]
Links Grundhaltung, rechts Spielhaltung (Zielen, Greifen oder Arme hängen) mit Waffe und ihren echten Bildern.
schau.py <soldat|sturm|schwer|schild|schuetze|mara|infiziert|laeufer|brocken|jacke|hoodie|karo|…> [--blick vorn,hinten,seite,gesicht,haende] [--neu] [--stufe 0|1|2] [--fassung a|b|c|0|1|2] [--probe 16] [--breite 800]
--neu baut die Figur erst frisch aus den Skripten (Bilder in halber Größe) und zeigt sie, ohne Modelle/ zu ändern. Rückseiten sind unsichtbar wie in Unity."""
import argparse
import math
import os
import sys
import tempfile
from pathlib import Path

import numpy as np

HIER = Path(__file__).resolve().parent
sys.path[:0] = [str(HIER), str(HIER.parents[1] / 'Modellbau~')]
import studio  # noqa: E402
from stufen import Datei  # noqa: E402

MODELLE = HIER.parent / 'Modelle'
NAMEN = ['becken', 'bauch', 'brust', 'hals', 'kopf', 'schulterL', 'oberarmL', 'unterarmL', 'handL', 'schulterR', 'oberarmR', 'unterarmR', 'handR',
         'oberschenkelL', 'unterschenkelL', 'fussL', 'zehenL', 'oberschenkelR', 'unterschenkelR', 'fussR', 'zehenR']
ELTERN = [-1, 0, 1, 2, 3, 2, 5, 6, 7, 2, 9, 10, 11, 0, 13, 14, 15, 0, 17, 18, 19]
NR = {n: i for i, n in enumerate(NAMEN)}
# wie Editor/FigurenBau.cs (Masse): Stütze und Visier der Waffe
MASS = dict(mp=(-.268, .098), mg=(-.283, .100), langgewehr=(-.310, .112), gewehr=(-.260, .098))
INFIZIERT = ('infiziert', 'laeufer', 'brocken')


# ---------- Rechnen wie Unity (x rechts, y hoch, z vorn), Drehungen als 3×3 ----------
def V(*a):
    return np.array(a, float)


def einheit(v):
    return v / max(np.linalg.norm(v), 1e-9)


def achse(a, w):
    x, y, z = einheit(a)
    c, s, k = math.cos(w), math.sin(w), 1 - math.cos(w)
    return np.array([[c + x * x * k, x * y * k - z * s, x * z * k + y * s], [y * x * k + z * s, c + y * y * k, y * z * k - x * s], [z * x * k - y * s, z * y * k + x * s, c + z * z * k]])


def euler(x, y, z):
    return achse((0, 1, 0), math.radians(y)) @ achse((1, 0, 0), math.radians(x)) @ achse((0, 0, 1), math.radians(z))


def blick_nach(vor, hoch):
    z = einheit(np.asarray(vor, float))
    x = einheit(np.cross(np.asarray(hoch, float), z))
    return np.stack([x, np.cross(z, x), z], 1)


def von_nach(a, b):
    a, b = einheit(a), einheit(b)
    n = np.cross(a, b)
    return np.eye(3) if np.linalg.norm(n) < 1e-7 else achse(n, math.atan2(np.linalg.norm(n), a @ b))


def quat(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


X = np.diag([-1., 1, 1])  # glTF ↔ Unity


class Gestell:
    """Die 21 Knochen mit Ort und Drehung, Regeln aus Haltung.cs (Griffe, Hand, ZweiArm) für den Stand"""

    def __init__(self, d):
        k = {n['name']: n for n in d.j['nodes']}
        self.ab = [V(*k[n]['translation']) @ X for n in NAMEN]
        self.ruhe = []
        for i, e in enumerate(ELTERN):
            self.ruhe.append(self.ab[i] + (self.ruhe[e] if e >= 0 else 0))
        self.griff = {s: (V(*k['griff' + s]['translation']) @ X, X @ quat(k['griff' + s]['rotation']) @ X) for s in 'LR'}
        self.augen = V(*k['augen']['translation']) @ X
        self.ort, self.dreh = [v.copy() for v in self.ruhe], [np.eye(3) for _ in NAMEN]

    def haenge(self, n, R):
        i = NR[n]
        e = ELTERN[i]
        self.dreh[i] = R
        if e >= 0:
            self.ort[i] = self.ort[e] + self.dreh[e] @ self.ab[i]

    def hand(self, s, griff, griffdreh, pol):
        g = [NR[n + s] for n in ('schulter', 'oberarm', 'unterarm', 'hand')]
        hq = griffdreh @ self.griff[s][1].T
        b = griff - hq @ self.griff[s][0]
        r1, r2 = self.ab[g[2]], self.ab[g[3]]
        a = self.ort[g[0]] + self.dreh[g[0]] @ self.ab[g[1]]
        l1, l2 = np.linalg.norm(r1), np.linalg.norm(r2)
        w = np.linalg.norm(b - a)
        if w > (l1 + l2) * .97:  # Schulter geht mit
            soll = a + (b - a) / w * min(.075, w - (l1 + l2) * .97) - self.ort[g[0]]
            self.dreh[g[0]] = von_nach(self.dreh[g[0]] @ self.ab[g[1]], soll) @ self.dreh[g[0]]
            a = self.ort[g[0]] + self.dreh[g[0]] @ self.ab[g[1]]
        w = np.linalg.norm(b - a)
        n = (b - a) / w
        w = min(max(w, .12), (l1 + l2) * .998)
        b = a + n * w
        x = (l1 * l1 - l2 * l2 + w * w) / (2 * w)
        pol = np.asarray(pol, float)
        ell = a + n * x + einheit(pol - n * (pol @ n)) * math.sqrt(max(0, l1 * l1 - x * x))
        C = self.dreh[NR['brust']]
        q1 = von_nach(C @ r1, ell - a) @ C
        q2 = von_nach(q1 @ r2, b - ell) @ q1
        # halbe Verdrehung der Hand auf den Unterarm
        u = einheit(b - ell)
        r = hq @ q2.T
        spur = math.sqrt(max(0, 1 + np.trace(r))) / 2
        teil = V(r[2, 1] - r[1, 2], r[0, 2] - r[2, 0], r[1, 0] - r[0, 1]) @ u / max(4 * spur, 1e-6)
        grad = (2 * math.atan2(teil, spur) + math.pi) % (2 * math.pi) - math.pi
        q2 = achse(u, grad * .55) @ q2
        for i, o, q in zip(g[1:], (a, ell, b), (q1, q2, hq)):
            self.ort[i], self.dreh[i] = o, q

    def stand(self, zielen):
        """Körper und Beine: im Anschlag ein Schritt, leicht gebeugt"""
        z = 1. if zielen else 0.
        self.ort[0] = self.ruhe[0] - V(0, .035, 0) * z
        self.haenge('becken', euler(0, 14 * z, 0))
        self.haenge('bauch', euler(3 * z, 12 * z, 0))
        self.haenge('brust', euler(7 * z, 10 * z, 0))
        self.haenge('hals', euler(6 * z, 4 * z, 0))
        self.haenge('kopf', euler(3 * z, 0, -5 * z))
        for s, v in (('L', 1), ('R', -1)):
            self.haenge('schulter' + s, self.dreh[NR['brust']])
            h, k, f = (NR[n + s] for n in ('oberschenkel', 'unterschenkel', 'fuss'))
            self.haenge('oberschenkel' + s, np.eye(3))
            a, b = self.ort[h], self.ruhe[f] + V(-.03 * v, 0, .17 * v) * z
            l1, l2 = np.linalg.norm(self.ab[k]), np.linalg.norm(self.ab[f])
            w = min(np.linalg.norm(b - a), (l1 + l2) * .9985)
            n = einheit(b - a)
            x = (l1 * l1 - l2 * l2 + w * w) / (2 * w)
            p = V(-.1 * v, 0, 1)
            knie = a + n * x + einheit(p - n * (p @ n)) * math.sqrt(max(0, l1 * l1 - x * x))
            if z:
                R = lambda v_: blick_nach(v_, p)
                self.dreh[h] = R(knie - a) @ blick_nach(self.ab[k], (0, 0, 1)).T
                self.ort[k], self.dreh[k] = knie, R(a + n * w - knie) @ blick_nach(self.ab[f], (0, 0, 1)).T
                self.ort[f], self.dreh[f] = a + n * w, euler(0, -12 * v if v > 0 else 25, 0)
                self.haenge('zehen' + s, self.dreh[f])

    def spiele(self, art, d_waffen):
        """→ [(Name des Dings, Ort, Drehung)]"""
        self.stand(art not in ('zivil', 'greifen'))
        B = self.dreh[NR['brust']]
        if art in ('zivil', 'greifen'):
            for s, v in (('L', -1), ('R', 1)):
                i = NR['schulter' + s]
                sch = self.ort[i] + self.dreh[i] @ self.ab[i + 1]
                if art == 'zivil':
                    self.hand(s, sch + V(v * .07, -.49, .06), blick_nach((0, -1, .2), (-v, .3, 0)), (v * .5, -.8, -.6))
                else:
                    self.hand(s, sch + V(-v * .05, .03 if v < 0 else -.07, .47 if v < 0 else .40), blick_nach((0, .25, 1), (-v, .3, 0)), (v * .8, -.7, -.5))
            return []
        k = NR['schulterR']
        auge = self.ort[NR['kopf']] + self.dreh[NR['kopf']] @ self.augen
        tasche = self.ort[k] + self.dreh[k] @ (self.ab[NR['oberarmR']] + V(-.055, -.005, .085))
        vorn = V(*next(d_waffen.j['nodes'][c] for n in d_waffen.j['nodes'] if n['name'] == art for c in n['children'] if d_waffen.j['nodes'][c]['name'] == 'vorn')['translation']) @ X
        if art == 'pistole':
            ort = tasche + V(-.06 if 'schild' not in art else .115, .03, .36)
        else:
            stuetze, visier = MASS[art]
            ort = (tasche - V(0, -.012, stuetze)) * .55 + (auge - V(0, visier + .004, -.145)) * .45
        self.hand('R', ort + V(0, -.045, -.012), euler(-15, 0, 0), B @ V(.75, -.75, -.45) + V(.2, 0, 0))
        dinge = [(art, ort, np.eye(3))]
        if art == 'pistole':  # Schildträger: linke Hand am Schild, Pistole daneben
            o, R = V(-.095, 1.12, .47), euler(-3, 0, 0)
            self.hand('L', o + R @ V(0, .02, -.075), R @ euler(0, 62, 0) @ euler(0, 0, 8), (-.75, -.65, -.2))
            dinge.append(('schild', o, R))
        else:
            self.hand('L', ort + vorn, blick_nach((.80, .42, .42), (-.45, .02, .89)), B @ V(-.45, -1, -.05))
        return dinge

    def haut(self, t):
        """Ecken und Normalen (glTF) in die Haltung bringen"""
        P, N = t['P'].astype(float) @ X, t['N'].astype(float) @ X
        p, n = np.zeros_like(P), np.zeros_like(N)
        for q in range(4):
            w = t['W'][:, q:q + 1]
            for b in np.unique(t['J'][:, q]):
                s = (t['J'][:, q] == b) & (w[:, 0] > 0)
                p[s] += w[s] * ((P[s] - self.ruhe[b]) @ self.dreh[b].T + self.ort[b])
                n[s] += w[s] * (N[s] @ self.dreh[b].T)
        return p @ X, n @ X


# ---------- Bild ----------
def stoff(name, ordner, farbe=None):
    """Material aus <name>_{farbe,normal,orm,leucht}.jpg, Rückseiten durchsichtig"""
    import bpy
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    b = next(k for k in t.nodes if k.type == 'BSDF_PRINCIPLED')

    def bild(p, linear=True):
        if not Path(p).exists():
            return None
        k = t.nodes.new('ShaderNodeTexImage')
        k.image = bpy.data.images.load(str(p))
        if linear:
            k.image.colorspace_settings.name = 'Non-Color'
        return k
    haar = name == 'haar'
    f = bild(farbe or ordner / f'{name}_farbe.jpg', False)
    if f:
        t.links.new(f.outputs[0], b.inputs['Base Color'])
        if haar:
            t.links.new(f.outputs[1], b.inputs['Alpha'])
    if haar:
        b.inputs['Roughness'].default_value = .6
        return m
    n, o, l = (bild(ordner / f'{name}_{x}.jpg') for x in ('normal', 'orm', 'leucht'))
    if n:
        q = t.nodes.new('ShaderNodeNormalMap')
        t.links.new(n.outputs[0], q.inputs['Color'])
        t.links.new(q.outputs[0], b.inputs['Normal'])
    if o:
        q = t.nodes.new('ShaderNodeSeparateColor')
        t.links.new(o.outputs[0], q.inputs[0])
        t.links.new(q.outputs[1], b.inputs['Roughness'])
        t.links.new(q.outputs[2], b.inputs['Metallic'])
    if l:
        t.links.new(l.outputs[0], b.inputs['Emission Color'])
        b.inputs['Emission Strength'].default_value = 1.5
    return einseitig(m)


def einseitig(m):
    t = m.node_tree
    aus = next(k for k in t.nodes if k.type == 'OUTPUT_MATERIAL')
    b = next(k for k in t.nodes if k.type == 'BSDF_PRINCIPLED')
    g, d, x = (t.nodes.new(k) for k in ('ShaderNodeNewGeometry', 'ShaderNodeBsdfTransparent', 'ShaderNodeMixShader'))
    t.links.new(g.outputs['Backfacing'], x.inputs[0])
    t.links.new(b.outputs[0], x.inputs[1])
    t.links.new(d.outputs[0], x.inputs[2])
    t.links.new(x.outputs[0], aus.inputs['Surface'])
    return m


def netz(name, P, N, U, I, material):
    """P, N in glTF-Achsen → Objekt"""
    import bpy
    me = bpy.data.meshes.new(name)
    me.from_pydata(np.c_[P[:, 0], -P[:, 2], P[:, 1]].tolist(), [], np.asarray(I).tolist())
    me.uv_layers.new().data.foreach_set('uv', np.c_[U[:, 0], 1 - U[:, 1]][np.asarray(I).ravel()].astype('f4').ravel())
    N = np.c_[N[:, 0], -N[:, 2], N[:, 1]]
    me.normals_split_custom_set_from_vertices((N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)).tolist())
    me.materials.append(material)
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def zeige(typ, ordner, blicke, aus, probe, breite, stufe=0, fassung=''):
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    zivil = (ordner / 'Zivil' / f'{typ}.glb').exists()
    alt = typ == 'infiziert' and not (ordner / 'Infizierte/infiziert.glb').exists()
    wo = ordner / ('Zivil' if zivil else 'Infizierte' if typ in INFIZIERT and not alt else '.')
    d = Datei(wo / f'{typ}.glb')
    dw = Datei((ordner if (ordner / 'waffen.glb').exists() else MODELLE) / 'waffen.glb')
    farbe = wo / (f'{typ}_farbe{fassung if fassung != "0" else ""}.jpg' if zivil else f'{typ}_{fassung or "a"}_farbe.jpg' if wo.name == 'Infizierte' else f'{typ}_farbe.jpg')
    koerper = stoff(typ, wo, farbe)
    stoffe = {'haar': lambda: stoff('haar', wo, wo / f'{typ}_haar.png'), 'glas': lambda: glas()}

    def glas():
        m = bpy.data.materials.new('glas')
        m.use_nodes = True
        b = next(k for k in m.node_tree.nodes if k.type == 'BSDF_PRINCIPLED')
        b.inputs['Base Color'].default_value, b.inputs['Alpha'].default_value, b.inputs['Roughness'].default_value = (.1, .2, .26, 1), .3, .06
        return m
    wurzel = next(n for n in d.j['nodes'] if n['name'] == typ)
    art = wurzel.get('extras', {}).get('waffe') or ('greifen' if typ in INFIZIERT else 'zivil')
    m = next(x for x in d.j['meshes'] if x['name'] == f'{typ}_{stufe}')
    teile = [(d.j['materials'][p['material']]['name'], d.teil(p)) for p in m['primitives']]
    print(f'{typ}, Stufe {stufe}:', ', '.join(f'{n} {len(t["I"])}' for n, t in teile), 'Dreiecke')
    waffenstoff, figur = None, {}
    for seit, spiel in ((-.62, False), (.62, True)):
        g = Gestell(d)
        dinge = g.spiele(art, dw) if spiel else []
        for n, t in teile:
            P, N = g.haut(t)
            uv = t['U'] if n != 'haar' else (t['U'] * 1024 - (0, 804)) / 220  # Haarplatz im Blatt, wie in PublikumBau.Haar
            figur.setdefault(spiel, []).append(netz(n, P + V(seit, 0, 0), N, uv, t['I'], stoffe[n]() if n in stoffe else koerper))
        for ding, o, R in dinge:
            waffenstoff = waffenstoff or stoff('waffen', ordner if (ordner / 'waffen_farbe.jpg').exists() else MODELLE)
            i = next(x for x in dw.j['meshes'] if x['name'] == f'{ding}_{stufe}')
            t = dw.teil(i['primitives'][0])
            M = X @ R @ X
            figur[spiel].append(netz(ding, t['P'] @ M.T + o @ X + V(seit, 0, 0), t['N'] @ M.T, t['U'], t['I'], waffenstoff))
    h = g.ruhe[NR['kopf']][1]
    hr = g.ort[NR['handR']] @ X + V(.62, 0, 0)
    sicht = {'vorn': ((.5, 1.45, 5.2), (0, h * .58, 0), 54), 'hinten': ((-.5, 1.6, -5.2), (0, h * .58, 0), 54), 'seite': ((5.2, 1.4, 3.1), (0, h * .58, .1), 60),
             'gesicht': ((-.62 + .28, h + .10, .95), (-.62, h + .05, .02), 62), 'haende': ((hr[0] + .75, hr[1] + .28, .95), (hr[0] + .08, hr[1] + .02, hr[2] + .10), 48),
             'nah': ((.25, h - .1, 2.1), (-.1, h - .28, 0), 42)}
    s = studio.aufbau(probe, breite)
    for b in blicke:
        for spiel, l in figur.items():  # Nahaufnahmen zeigen nur eine der beiden
            for o in l:
                o.hide_render = b == 'gesicht' and spiel or b in ('haende', 'nah') and not spiel
        studio.foto(s, *sicht[b], f'{aus}_{b}.jpg')


if __name__ == '__main__':
    a = argparse.ArgumentParser()
    a.add_argument('typ')
    a.add_argument('--blick', default='vorn,gesicht')
    a.add_argument('--neu', action='store_true')
    a.add_argument('--stufe', type=int, default=0)
    a.add_argument('--fassung', default='')
    a.add_argument('--probe', type=int, default=16)
    a.add_argument('--breite', type=int, default=800)
    a = a.parse_args()
    ordner = MODELLE
    if a.neu:
        ordner = Path(os.environ['FIGUREN_ZIEL']) if 'FIGUREN_ZIEL' in os.environ else Path(tempfile.mkdtemp())
        os.environ['FIGUREN_ZIEL'] = str(ordner)
        if a.typ in INFIZIERT:
            import infizierte as bau
        elif (MODELLE / 'Zivil' / f'{a.typ}.glb').exists():
            import zivil as bau
        else:
            import baue as bau
        bau.baue(a.typ, 1024)
    zeige(a.typ, ordner, a.blick.split(','), studio.aus(a.typ), a.probe, a.breite, a.stufe, a.fassung)
