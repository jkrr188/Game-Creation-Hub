"""Erzeugt alle Modelle von Meridian und ihre gemeinsamen Bilder neu.

Aufruf (Blender als Python-Modul: pip install bpy numpy pillow, dauert etwa zwei Minuten):
    python3 unity/werkzeuge/meridian/figuren.py                 alles
    python3 unity/werkzeuge/meridian/figuren.py panzer ring     nur diese Modelle (fehlt der Zwischenstand der gemalten Bilder, entstehen alle Figuren neu)
    python3 unity/werkzeuge/meridian/figuren.py --bild <ziel.jpg> [--nur a,b] [--proben 48]    Vorschau aus den fertigen FBX

Schreibt nach unity/GameCreationHub/Assets/Spiele/meridian/:
    Modelle/<name>.fbx       Figuren (Höhe laut Mass in Vertrag.cs), Ring, Sonnenarm und Geräte der Sternwarte
    Texturen/figuren/        gemeinsames Bild aller Figuren: Schatten in den Ritzen, helle Kanten, Licht von oben (wie bemalte Miniaturen)
    Texturen/ring/           Gradskala des Meridianrings
    Texturen/messing/        Politur mit feinen Schlieren, kachelt
    Texturen/kuppel/         gemalter Sternenhimmel der Kuppel (color) und seine leuchtenden Sterne (leucht), von unten gesehen, Rand = Horizont
    Texturen/spalt/          Nachthimmel mit Milchstraße hinter dem Kuppelspalt
    Texturen/lichtkegel.png  weicher Kreis für das Hauptlicht
    Texturen/sternwarte.hdr  Umgebungslicht (Rundumbild, Mitte = +Z), so geeicht, dass es 1 lx auf den Boden wirft

Quellen: Der Soldat ist Assets/Basis/Figuren/Modelle/soldat.glb mit dem Gewehr aus waffen.glb (beide gehören zum Projekt, siehe
unity/werkzeuge/figuren), hier in Pose gebracht und vereinfacht. Alles andere entsteht in diesem Skript. Die Ziffern der Skala
sind mit DejaVu Serif gesetzt (freie Schrift, nur als Bild).

Achsen: In Blender schaut alles nach -Y und steht auf z = 0. Der Export dreht das so, dass es in Unity nach +Z schaut und auf y = 0 steht
(Unity x = -Blender x, y = Blender z, z = -Blender y). Material-Plätze heißen Lack (Spielerfarbe), Messing, Dunkel, Stein, Elfenbein,
Basalt, Licht, Lava, Augen; die großen Teile haben Raummessing, Raumdunkel, Holz, Skala, Sonne, Mond, Buch…, Pergament.
"""
import bpy, bmesh, math, os, sys, tempfile
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw, ImageFilter, ImageFont

WURZEL = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../..'))
ASSETS = WURZEL + '/unity/GameCreationHub/Assets'
ZIEL = ASSETS + '/Spiele/meridian'
BASIS = ASSETS + '/Basis/Figuren/Modelle'
SCHRIFT = '/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf'

# Höhen aus Vertrag.cs (Mass) und BauplanVorlagen.cs
HOEHE = dict(soldat=.26, panzer=.20, laeufer=.42, bunker=.16, hauptstadt=.46, flugzeug=.12, vulkan=.30, wuerfel=.62)
RING = 5.55
ARM = 7.4
# Kachel im gemeinsamen Bild: drei mal drei
KACHEL = ['soldat', 'panzer', 'laeufer', 'bunker', 'hauptstadt', 'flugzeug', 'vulkan', 'wuerfel']
BILD = 2048
ROH = os.path.join(tempfile.gettempdir(), 'meridian_figuren_roh.npy')  # Zwischenstand der gemalten Kacheln
RAUM = ('ring', 'sonne', 'teleskop', 'armillar', 'leuchte', 'regal')


# ---------- Formen ----------

def M(ort=(0, 0, 0), dreh=(0, 0, 0), gross=1.):
    """Lage: erst Größe, dann Drehung in Grad (x, y, z), dann Ort."""
    s = gross if hasattr(gross, '__len__') else (gross,) * 3
    r = Matrix.Rotation(math.radians(dreh[2]), 4, 'Z') @ Matrix.Rotation(math.radians(dreh[1]), 4, 'Y') @ Matrix.Rotation(math.radians(dreh[0]), 4, 'X')
    return Matrix.Translation(ort) @ r @ Matrix.Diagonal((*s, 1))


def netz(punkte, flaechen):
    bm = bmesh.new()
    v = [bm.verts.new(p) for p in punkte]
    for f in flaechen:
        try: bm.faces.new([v[i] for i in f])
        except ValueError: pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def stapel(schichten, zu=(True, True)):
    """Körper aus gleich langen Umrissen übereinander."""
    n = len(schichten[0])
    p = [q for s in schichten for q in s]
    f = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(schichten) - 1) for k in range(n)]
    if zu[0]: f.append(tuple(range(n)))
    if zu[1]: f.append(tuple(range(len(p) - n, len(p))))
    return netz(p, f)


def quader(x, y, z, oben=(1, 1), schub=(0, 0)):
    """Unterseite auf z = 0, oben verjüngt und verschoben."""
    e = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    return stapel([[(a * x / 2, b * y / 2, 0) for a, b in e], [(a * x / 2 * oben[0] + schub[0], b * y / 2 * oben[1] + schub[1], z) for a, b in e]])


def stumpf(plan, z0, z1, oben=1., schub=(0, 0)):
    """Grundriss (x, y) von z0 nach z1 gezogen."""
    ox, oy = oben if hasattr(oben, '__len__') else (oben, oben)
    return stapel([[(x, y, z0) for x, y in plan], [(x * ox + schub[0], y * oy + schub[1], z1) for x, y in plan]])


def seite(profil, breite, oben=None):
    """Seitenansicht (y, z) über die Breite x gezogen. oben = Breite am höchsten Punkt (schräge Wände)."""
    zs = [z for _, z in profil]; a, b = min(zs), max(zs)
    w = lambda z: (breite if oben is None else breite + (oben - breite) * (z - a) / (b - a)) / 2
    return stapel([[(-w(z), y, z) for y, z in profil], [(w(z), y, z) for y, z in profil]])


def scheiben(breit, z0, z1, spalten, reihen, fuell=(.42, .55)):
    """Leuchtende Fenster als flache Vierecke bei y = 0, schauen nach -y."""
    bm = bmesh.new(); a, b = breit / spalten * fuell[0] / 2, (z1 - z0) / reihen * fuell[1] / 2
    for i in range(spalten):
        for k in range(reihen):
            x, z = ((i + .5) / spalten - .5) * breit, z0 + (k + .5) / reihen * (z1 - z0)
            bm.faces.new([bm.verts.new(q) for q in ((x - a, 0, z - b), (x + a, 0, z - b), (x + a, 0, z + b), (x - a, 0, z + b))])
    return bm


def vieleck(n, r, dreh=0.):
    return [(math.cos(math.radians(dreh) + i * math.tau / n) * r, math.sin(math.radians(dreh) + i * math.tau / n) * r) for i in range(n)]


def walze(r, h, n=16, r2=None):
    return stumpf(vieleck(n, r), 0, h, 1. if r2 is None else max(r2, 1e-4) / r)


def drehteil(profil, n=32):
    """Profil (r, z) um die z-Achse gedreht. r = 0 schließt mit einer Spitze."""
    p, ringe = [], []
    for r, z in profil:
        if r <= 1e-6: ringe.append([len(p)]); p.append((0, 0, z))
        else: ringe.append(list(range(len(p), len(p) + n))); p += [(math.cos(i * math.tau / n) * r, math.sin(i * math.tau / n) * r, z) for i in range(n)]
    f = []
    for a, b in zip(ringe, ringe[1:]):
        for k in range(n):
            l = (k + 1) % n
            if len(a) == 1 and len(b) == 1: continue
            if len(a) == 1: f.append((a[0], b[k], b[l]))
            elif len(b) == 1: f.append((a[k], a[l], b[0]))
            else: f.append((a[k], a[l], b[l], b[k]))
    return netz(p, f)


def kugel(r, u=20, v=12):
    return drehteil([(r * math.sin(i * math.pi / v), -r * math.cos(i * math.pi / v)) for i in range(v + 1)], u)


def rohr(weg, r, n=10, zu=True):
    """Rohr entlang der Punkte, r = Zahl oder Liste."""
    weg = [Vector(p) for p in weg]
    rs = r if hasattr(r, '__len__') else [r] * len(weg)
    ringe, alt = [], None
    for i, p in enumerate(weg):
        t = (weg[min(i + 1, len(weg) - 1)] - weg[max(i - 1, 0)]).normalized()
        if alt is None:
            q = Vector((0, 0, 1)) if abs(t.z) < .9 else Vector((1, 0, 0))
            a = t.cross(q).normalized()
        else: a = (alt - t * alt.dot(t)).normalized()
        alt = a; b = t.cross(a)
        ringe.append([tuple(p + (a * math.cos(k * math.tau / n) + b * math.sin(k * math.tau / n)) * rs[i]) for k in range(n)])
    return stapel(ringe, (zu, zu))


def zwischen(p, q, b0, t0, b1=None, t1=None):
    """Kantiger Träger von p nach q. b = Breite in x, t = Tiefe quer dazu."""
    p, q = Vector(p), Vector(q); t = (q - p).normalized()
    x = Vector((1, 0, 0)); x = (x - t * x.dot(t)).normalized(); y = t.cross(x)
    e = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    s = lambda o, b, d: [tuple(o + x * (i * b / 2) + y * (j * d / 2)) for i, j in e]
    return stapel([s(p, b0, t0), s(q, b1 or b0, t1 or t0)])


class Figur:
    """Sammelt Teile mit Material-Plätzen zu einem Netz."""
    def __init__(self, name):
        self.name, self.bm, self.plaetze = name, bmesh.new(), []

    def dazu(self, bm, platz, lage=None, fase=0., stufen=1, winkel=28):
        if fase > 0:
            k = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(winkel)]
            bmesh.ops.bevel(bm, geom=k, offset=fase, offset_type='OFFSET', segments=stufen, profile=.5, affect='EDGES', clamp_overlap=True)
        if lage is not None: bmesh.ops.transform(bm, matrix=lage, verts=bm.verts)
        if lage is not None and lage.determinant() < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
        if platz not in self.plaetze: self.plaetze.append(platz)
        for f in bm.faces: f.material_index = self.plaetze.index(platz)
        m = bpy.data.meshes.new('t'); bm.to_mesh(m); bm.free(); self.bm.from_mesh(m); bpy.data.meshes.remove(m)
        return self

    def beide(self, macht, platz, lage, **k):
        """Teil links und rechts, gespiegelt an x = 0."""
        for s in (1, -1): self.dazu(macht(), platz, (Matrix.Diagonal((-1, 1, 1, 1)) if s < 0 else Matrix.Identity(4)) @ lage, **k)
        return self

    def sockel(self, r, h, seiten=36):
        """Runder Fuß: dunkler Körper, Wulst aus Messing, Teller in Spielerfarbe."""
        self.dazu(drehteil([(0, 0), (r * .965, 0), (r * .985, h * .18), (r * .985, h * .34)], seiten), 'Dunkel')
        w = h * .30
        self.dazu(drehteil([(r * .97, h * .30), (r, h * .36), (r + w * .30, h * .55), (r + w * .22, h * .80), (r - w * .25, h * .97), (r - w * .80, h * .99), (r - w * 1.05, h * .84)], seiten), 'Messing')
        self.dazu(drehteil([(r - w * 1.02, h * .80), (r - w * 1.5, h * .90), (0, h * .93)], seiten), 'Lack')
        return h * .93

    def fertig(self, hoehe=None):
        """Objekt im Ursprung, Höhe über z = 0 genau hoehe."""
        m = bpy.data.meshes.new(self.name)
        bmesh.ops.triangulate(self.bm, faces=self.bm.faces, quad_method='BEAUTY', ngon_method='BEAUTY')
        bmesh.ops.dissolve_degenerate(self.bm, edges=self.bm.edges, dist=1e-6)
        bmesh.ops.triangulate(self.bm, faces=self.bm.faces)
        self.bm.to_mesh(m); self.bm.free()
        for p in self.plaetze: m.materials.append(material(p))
        o = bpy.data.objects.new(self.name, m); bpy.context.scene.collection.objects.link(o)
        if hoehe:
            v = punkte(m); s = hoehe / v[:, 2].max(); m.vertices.foreach_set('co', (v * s).ravel())
        m.update()
        return o


def punkte(m):
    a = np.empty(len(m.vertices) * 3); m.vertices.foreach_get('co', a); return a.reshape(-1, 3)


def material(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


def nur(o):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o


def glaetten(o, winkel=52):
    """Weiche Flächen, große Flächen bestimmen die Normale (weighted normals), harte Kanten bleiben."""
    nur(o); bpy.ops.object.shade_smooth()
    bm = bmesh.new(); bm.from_mesh(o.data)
    for e in bm.edges: e.smooth = not (len(e.link_faces) != 2 or e.calc_face_angle(0) > math.radians(winkel) or e.link_faces[0].material_index != e.link_faces[1].material_index and e.calc_face_angle(0) > .3)
    bm.to_mesh(o.data); bm.free()
    m = o.modifiers.new('n', 'WEIGHTED_NORMAL'); m.mode = 'FACE_AREA_WITH_ANGLE'; m.weight = 60; m.keep_sharp = True
    bpy.ops.object.modifier_apply(modifier='n')


# ---------- Figuren ----------

def zwei_knochen(s, z, l1, l2, knick):
    """Gelenk zwischen Schulter s und Ziel z. knick = Richtung, in die das Gelenk zeigt. Gibt (Gelenk, erreichtes Ziel)."""
    d = z - s; n = min(d.length, (l1 + l2) * .995); d = d.normalized()
    a = (l1 * l1 - l2 * l2 + n * n) / (2 * n); h = math.sqrt(max(0, l1 * l1 - a * a))
    k = (knick - d * knick.dot(d)).normalized()
    return s + d * a + k * h, s + d * n


def soldat():
    """Vorwärts im Ausfallschritt, Gewehr an der Schulter. Kopf, Hände und Gewehr sind größer als in echt, das liest sich klein besser."""
    vorher = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=BASIS + '/soldat.glb')
    bpy.ops.import_scene.gltf(filepath=BASIS + '/waffen.glb')
    neu = [o for o in bpy.data.objects if o not in vorher]
    leib = next(o for o in neu if o.name == 'soldat_1'); ruest = next(o for o in neu if o.type == 'ARMATURE'); gewehr = next(o for o in neu if o.name == 'gewehr_1')
    kopf = {b.name: ruest.matrix_world @ b.head_local for b in ruest.data.bones}
    eltern = {b.name: b.parent.name if b.parent else None for b in ruest.data.bones}
    gruppen = {g.index: g.name for g in leib.vertex_groups}

    I = Matrix.Identity(4)
    um = lambda p, r: Matrix.Translation(p) @ r @ Matrix.Translation(-p)
    dreh = lambda x=0, y=0, z=0: M(dreh=(x, y, z))
    def hin(von, nach): return von.normalized().rotation_difference(nach.normalized()).to_matrix().to_4x4()
    D = {}
    D['becken'] = Matrix.Translation((0, .02, -.17)) @ um(kopf['becken'], dreh(10, 0, 14))
    D['bauch'] = D['becken'] @ um(kopf['bauch'], dreh(6, 0, -4))
    D['brust'] = D['bauch'] @ um(kopf['brust'], dreh(8, 0, -26))
    D['hals'] = D['brust'] @ um(kopf['hals'], dreh(-10, 0, 14))
    D['kopf'] = D['hals'] @ um(kopf['kopf'], dreh(-12, 4, 4) @ Matrix.Scale(1.26, 4))
    # Gewehr: Griff vor der rechten Schulter, Lauf nach vorn, etwas gesenkt
    G = Matrix.Translation((-.10, -.40, 1.235)) @ dreh(-2, 0, 5) @ Matrix.Scale(1.60, 4)
    ziel = {'R': G @ Vector((0, .02, -.055)), 'L': G @ Vector((0, -.25, -.045))}
    for s, x in (('L', 1), ('R', -1)):
        D['schulter' + s] = D['brust'] @ um(kopf['schulter' + s], dreh(0, 0, 10 * x if s == 'L' else 6))
        a, b, h = (kopf[n + s] for n in ('oberarm', 'unterarm', 'hand'))
        P = D['schulter' + s]; a1 = P @ a
        knie, ende = zwei_knochen(a1, ziel[s] - (ziel[s] - a1).normalized() * .05, (b - a).length, (h - b).length, Vector((x * .55, .15, -1)))
        R1 = hin(P.to_3x3() @ (b - a), knie - a1)
        D['oberarm' + s] = Matrix.Translation(a1) @ R1 @ Matrix.Translation(-a1) @ P
        Q = D['oberarm' + s]
        D['unterarm' + s] = Matrix.Translation(knie) @ hin(Q.to_3x3() @ (h - b), ende - knie) @ Matrix.Translation(-(Q @ b)) @ Q
        D['hand' + s] = D['unterarm' + s] @ um(h, Matrix.Scale(1.3, 4))
        hueft, k0, f0 = (kopf[n + s] for n in ('oberschenkel', 'unterschenkel', 'fuss'))
        fuss = Vector((.20, -.40, .096)) if s == 'L' else Vector((-.23, .47, .17))
        h1 = D['becken'] @ hueft
        knie, ende = zwei_knochen(h1, fuss, (k0 - hueft).length, (f0 - k0).length, Vector((x * .22, -1, .1)))
        D['oberschenkel' + s] = Matrix.Translation(h1) @ hin(k0 - hueft, knie - h1) @ Matrix.Translation(-hueft)
        D['unterschenkel' + s] = Matrix.Translation(knie) @ hin(f0 - k0, ende - knie) @ Matrix.Translation(-k0)
        D['fuss' + s] = Matrix.Translation(ende) @ (dreh(0, 0, 8) if s == 'L' else dreh(26, 0, -22)) @ Matrix.Scale(1.16, 4) @ Matrix.Translation(-f0)
        D['zehen' + s] = D['fuss' + s] @ (um(kopf['zehen' + s], dreh(-26)) if s == 'R' else I)

    m = leib.data; w = leib.matrix_world
    v = np.array([tuple(w @ q.co) for q in m.vertices]); n = np.array([tuple(q.normal) for q in m.vertices])
    aus = np.zeros_like(v); teil = []
    v4 = np.c_[v + n * .017, np.ones(len(v))]
    A = {k: np.array(x) for k, x in D.items()}
    for i, q in enumerate(m.vertices):
        g = [(gruppen[e.group], e.weight) for e in q.groups if gruppen[e.group] in A]
        s = sum(x for _, x in g) or 1
        aus[i] = sum((A[k] @ v4[i]) * x for k, x in g)[:3] / s
        teil.append(max(g, key=lambda e: e[1])[0])
    f = Figur('soldat')
    bm = bmesh.new()
    vs = [bm.verts.new(p) for p in aus]
    for p in m.polygons:
        try: bm.faces.new([vs[i] for i in p.vertices])
        except ValueError: pass
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.002)
    t = bpy.data.meshes.new('l'); bm.to_mesh(t); bm.free()
    o = bpy.data.objects.new('l', t); bpy.context.scene.collection.objects.link(o); nur(o)
    d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, 3300 / sum(len(p.vertices) - 2 for p in t.polygons)); bpy.ops.object.modifier_apply(modifier='d')
    # Stiefel und Handschuhe dunkel, alles andere trägt die Spielerfarbe
    baum = __import__('mathutils').kdtree.KDTree(len(aus))
    for i, p in enumerate(aus): baum.insert(p, i)
    baum.balance()
    for dunkel in (False, True):
        bm = bmesh.new(); bm.from_mesh(o.data)
        weg = []
        for q in bm.faces:
            k = teil[baum.find(q.calc_center_median())[1]]
            if (k[:4] in ('hand', 'fuss', 'zehe')) != dunkel: weg.append(q)
        bmesh.ops.delete(bm, geom=weg, context='FACES')
        f.dazu(bm, 'Dunkel' if dunkel else 'Lack')
    bpy.data.objects.remove(o)
    K = D['kopf']; mitte = Vector((0, -.045, 1.735))
    # Helm über dem Kopf, leuchtendes Visier, Rucksack mit Antenne
    f.dazu(drehteil([(.150, -.03), (.158, .01), (.152, .06), (.125, .105), (.075, .135), (0, .145)], 18), 'Lack', K @ M(mitte + Vector((0, .012, -.005)), (4, 0, 0), (.92, 1.08, 1)))
    f.dazu(drehteil([(.150, -.03), (.172, -.032), (.172, -.012), (.156, .012)], 18), 'Lack', K @ M(mitte + Vector((0, .012, -.005)), (4, 0, 0), (.92, 1.10, 1)))
    f.dazu(stapel([[(math.sin(w) * q * .92, -math.cos(w) * q * 1.06, z) for w, q in [(u, .158) for u in np.linspace(-1.15, 1.15, 9)] + [(u, .10) for u in np.linspace(1.15, -1.15, 9)]] for z in (-.092, -.030)]), 'Dunkel', K @ M(mitte + Vector((0, .012, .0)), (4, 0, 0)), fase=.008)
    for x in (.137, -.137): f.dazu(walze(.05, .035, 10), 'Dunkel', K @ M(mitte + Vector((x - .0175, .01, -.05)), (0, 90, 0)))
    B = D['brust']
    f.dazu(quader(.34, .17, .40, (.9, .85)), 'Lack', B @ M((0, .245, 1.09)), fase=.03)
    f.dazu(quader(.26, .07, .16), 'Dunkel', B @ M((0, .355, 1.13)), fase=.02)
    f.dazu(walze(.058, .36, 10), 'Dunkel', B @ M((-.18, .27, 1.545), (0, 90, 0)))
    f.dazu(rohr([(.12, .30, 1.45), (.13, .33, 1.62), (.135, .35, 1.76)], [.014, .012, .010], 5), 'Dunkel', B)
    f.dazu(kugel(.026, 6, 4), 'Messing', B @ M((.135, .35, 1.77)))
    bm = bmesh.new(); bm.from_mesh(gewehr.data); f.dazu(bm, 'Dunkel', G)
    f.dazu(walze(.024, .13, 8), 'Dunkel', G @ M((0, -.50, .032), (90, 0, 0)))
    fuesse = min(p[2] for p, k in zip(aus, teil) if k[:4] in ('fuss', 'zehe'))
    # Die ganze Figur vom Teller hoch, etwas gedreht: Gewehr zeigt nach vorn, Körper im Halbprofil
    bmesh.ops.transform(f.bm, matrix=M((.02, .02, .10 - fuesse)), verts=f.bm.verts)
    f.sockel(.60, .125, 32)
    f.dazu(stumpf([(-.30, .06), (-.10, -.02), (.02, .10), (-.05, .24), (-.24, .26)], .09, .17, .6, (-.05, .06)), 'Dunkel', M((-.12, .38, .0)), fase=.02)
    for q in neu: bpy.data.objects.remove(q)
    return f.fertig(HOEHE['soldat'])


def panzer():
    f = Figur('panzer'); h = f.sockel(1.32, .13)
    z = lambda o: M((0, 0, h)) @ o
    kette = [(-1.10, .36), (-.98, .56), (-.80, .62), (.86, .62), (1.04, .54), (1.12, .36), (.88, .06), (.78, 0), (-.74, 0), (-.86, .06)]
    def glieder(x):
        p = [Vector((0, a, b)) for a, b in kette]; n = len(p); lang = [(p[(i + 1) % n] - p[i]).length for i in range(n)]
        zahl = 34; schritt = sum(lang) / zahl
        for j in range(zahl):
            s, i = j * schritt, 0
            while s > lang[i]: s -= lang[i]; i += 1
            t = (p[(i + 1) % n] - p[i]).normalized(); q = p[i] + t * s
            f.dazu(quader(.41, .085, .045, (.94, .6)), 'Dunkel', z(M((x, q.y, q.z), (math.degrees(math.atan2(t.z, t.y)) + 180, 0, 0))))
    for x in (.66, -.66):
        f.dazu(seite(kette, .36), 'Dunkel', z(M((x, 0, 0))), fase=.012); glieder(x)
        for y, r in ((-.86, .15), (-.50, .20), (-.08, .20), (.34, .20), (.80, .17)):
            f.dazu(drehteil([(r, 0), (r, .05), (r * .72, .06), (r * .66, .02), (r * .34, .02), (r * .3, .08), (0, .08)], 14), 'Lack', z(M((x + math.copysign(.17, x), y, .22 if r == .20 else .33), (0, math.copysign(90, x), 0))))
    # Wanne, Kettenbleche, Schürzen
    f.dazu(seite([(-1.18, .40), (-.92, .16), (1.02, .16), (1.14, .42), (1.06, .74), (-.52, .76)], .98), 'Lack', z(M()), fase=.025)
    f.beide(lambda: seite([(-1.16, .52), (-1.0, .68), (-.60, .78), (1.12, .78), (1.18, .60), (1.10, .60), (1.04, .70), (-.62, .70), (-.98, .60)], .44), 'Lack', z(M((.66, 0, 0))), fase=.012)
    for i, y in enumerate((-.50, .02, .54)): f.beide(lambda: quader(.045, .48, .26, (1, .94)), 'Lack', z(M((.885, y, .45), (0, 4, 0))), fase=.012)
    f.dazu(quader(.80, .46, .05, (.95, .9)), 'Dunkel', z(M((0, .78, .74))), fase=.012)
    for i in range(5): f.dazu(quader(.70, .045, .03), 'Lack', z(M((0, .62 + i * .08, .785))))
    f.beide(lambda: quader(.17, .05, .075), 'Licht', z(M((.60, -1.115, .565), (-38, 0, 0))), fase=.012)
    f.dazu(quader(.62, .05, .12), 'Dunkel', z(M((0, -1.03, .36), (-42, 0, 0))), fase=.01)
    # Turm: flacher Keil mit Kanone, Raketenkasten, Kuppel
    f.dazu(walze(.52, .08, 24), 'Dunkel', z(M((0, .04, .74))))
    plan = [(-.22, -.74), (.22, -.74), (.60, -.18), (.60, .34), (.44, .66), (-.44, .66), (-.60, .34), (-.60, -.18)]
    f.dazu(stapel([[(x * .86, y * .92, .80) for x, y in plan], [(x, y, .93) for x, y in plan], [(x * .74, y * .70 + .06, 1.17) for x, y in plan]]), 'Lack', z(M()), fase=.022)
    f.dazu(quader(.30, .26, .22, (.9, .8)), 'Dunkel', z(M((0, -.70, .86))), fase=.03)
    f.dazu(drehteil([(0, 0), (.088, 0), (.088, .42), (.066, .46), (.060, 1.02), (.105, 1.04), (.105, 1.26), (.075, 1.28), (.05, 1.28), (.045, 1.18), (0, 1.18)], 14), 'Dunkel', z(M((0, -.76, .97), (90, 0, 0))))
    f.dazu(drehteil([(.088, .30), (.100, .31), (.100, .36), (.088, .37)], 14), 'Messing', z(M((0, -.76, .97), (90, 0, 0))))
    f.dazu(drehteil([(.210, 0), (.225, .03), (.19, .10), (.12, .14), (0, .15)], 18), 'Lack', z(M((-.18, .16, 1.16))))
    f.dazu(drehteil([(.225, 0), (.245, .015), (.225, .04)], 18), 'Messing', z(M((-.18, .16, 1.16))))
    f.dazu(quader(.15, .06, .07), 'Licht', z(M((-.18, -.035, 1.185))), fase=.012)
    f.dazu(quader(.24, .52, .20, (.94, .94)), 'Lack', z(M((.40, .22, 1.10))), fase=.02)
    for i in range(4): f.dazu(walze(.040, .03, 8), 'Dunkel', z(M((.35 + .10 * (i % 2), -.035, 1.155 + .09 * (i // 2)), (90, 0, 0))))
    f.dazu(quader(.70, .24, .16, (.94, .9)), 'Dunkel', z(M((0, .72, .88))), fase=.02)
    f.beide(lambda: walze(.032, .16, 8), 'Dunkel', z(M((.56, -.24, 1.02), (62, 0, 28))))
    return f.fertig(HOEHE['panzer'])


def laeufer():
    """Zweibeiniger Kampfläufer mitten im Schritt: geduckte Kanzel, Raketenkästen auf den Schultern, Zwillingskanonen als Arme."""
    f = Figur('laeufer'); h = f.sockel(.98, .15)
    O = M((0, .06, h))
    for s, vor in ((1, -.40), (-1, .36)):
        X = lambda x, y, z: (s * x, y, z)
        huefte, knie = X(.44, .0, 1.56), X(.56, -.40 + vor * .38, 1.12)
        knoechel, fuss = X(.56, .20 + vor * .85, .52), X(.56, vor * 1.0 - .06, .14)
        f.dazu(zwischen(huefte, knie, .24, .40, .20, .27), 'Lack', O, fase=.035)
        f.dazu(zwischen(knie, knoechel, .19, .25, .15, .17), 'Dunkel', O, fase=.03)
        mitte = [a + (b - a) * .5 for a, b in zip(knie, knoechel)]
        f.dazu(zwischen([a + (b - a) * .10 for a, b in zip(knie, knoechel)], [a + (b - a) * .78 for a, b in zip(knie, knoechel)], .27, .22, .22, .15), 'Lack', O @ M((0, -.075, .035)), fase=.03)
        f.dazu(zwischen(knoechel, fuss, .17, .20, .22, .24), 'Lack', O, fase=.03)
        f.dazu(rohr([[a + d for a, d in zip(mitte, (0, .16, .06))], [a + d for a, d in zip(knoechel, (0, .13, .10))]], .035, 8), 'Messing', O)
        for p, r, b in ((huefte, .20, .34), (knie, .155, .30), (knoechel, .125, .27)):
            f.dazu(drehteil([(0, 0), (r * .7, 0), (r, .03), (r, b - .03), (r * .7, b), (0, b)], 14), 'Dunkel', O @ M((p[0] - b / 2, p[1], p[2]), (0, 90, 0)))
            f.dazu(walze(r * .42, .03, 10), 'Messing', O @ M((p[0] + s * b / 2 - (.03 if s < 0 else 0), p[1], p[2]), (0, 90, 0)))
        F = O @ M((fuss[0], fuss[1], -.005))
        f.dazu(quader(.30, .36, .19, (.72, .62), (0, .02)), 'Dunkel', F, fase=.03)
        for w in (-24, 0, 24): f.dazu(quader(.13, .34, .13, (.7, .5), (0, .07)), 'Lack', F @ M((0, -.02, 0), (0, 0, w)) @ M((0, -.24, 0)), fase=.02)
        f.dazu(quader(.15, .20, .11, (.7, .6), (0, -.03)), 'Lack', F @ M((0, .24, 0)), fase=.02)
    # Hüfte, Drehkranz, Kanzel
    f.dazu(quader(.58, .50, .30, (.86, .86)), 'Dunkel', O @ M((0, 0, 1.44)), fase=.04)
    f.dazu(quader(.34, .16, .30, (.8, 1), (0, -.04)), 'Lack', O @ M((0, -.27, 1.42)), fase=.03)
    f.dazu(walze(.27, .16, 18), 'Dunkel', O @ M((0, .02, 1.70)))
    K = O @ M((0, .05, 1.84), (5, 0, 0))
    vorn = [(-.90, .20), (-.74, .03), (.30, -.05), (.62, .10), (.66, .46), (.40, .72), (-.22, .76), (-.70, .52), (-.88, .34)]
    f.dazu(seite(vorn, .86, .62), 'Lack', K, fase=.045)
    f.dazu(seite([(-.955, .27), (-.80, .485), (-.60, .60), (-.50, .52), (-.66, .30)], .56, .46), 'Dunkel', K, fase=.015)
    f.dazu(seite([(-.975, .325), (-.905, .43), (-.80, .43), (-.86, .325)], .50, .47), 'Licht', K, fase=.012)
    f.dazu(quader(.30, .30, .13, (.7, .8)), 'Dunkel', K @ M((0, -.62, -.06)), fase=.025)
    f.dazu(walze(.04, .26, 8), 'Dunkel', K @ M((0, -.72, .0), (90, 0, 0)))
    f.dazu(quader(.52, .24, .46, (.9, .8)), 'Dunkel', K @ M((0, .66, .14)), fase=.03)
    f.beide(lambda: drehteil([(.075, 0), (.095, .10), (.095, .20), (.07, .20), (.06, .10), (0, .10)], 10), 'Messing', K @ M((.15, .72, .56), (-28, 0, 0)))
    # Arme
    f.beide(lambda: drehteil([(0, 0), (.15, 0), (.19, .03), (.19, .22), (.15, .25), (0, .25)], 14), 'Dunkel', K @ M((.36, .02, .40), (0, 90, 0)))
    A = K @ M((.735, -.02, .26), (-3, 0, 0))
    f.beide(lambda: quader(.27, .66, .36, (.86, .92)), 'Lack', M((0, 0, 0)) @ A @ M((0, 0, -.10)), fase=.035)
    for z in (.02, .17):
        f.beide(lambda: drehteil([(0, 0), (.062, 0), (.062, .16), (.046, .18), (.046, .46), (.066, .47), (.066, .60), (.036, .60), (.034, .52), (0, .52)], 10), 'Dunkel', A @ M((0, -.32, z), (90, 0, 0)))
    f.beide(lambda: quader(.06, .30, .20), 'Messing', A @ M((.128, .06, -.02), (0, -4, 0)), fase=.015)
    # Raketenkästen
    R = K @ M((.44, .16, .80), (-9, 0, 0))
    f.beide(lambda: quader(.12, .22, .16), 'Dunkel', K @ M((.40, .16, .66)), fase=.02)
    f.beide(lambda: quader(.44, .58, .34, (.96, .96)), 'Lack', R, fase=.035)
    f.beide(lambda: quader(.38, .03, .28), 'Dunkel', R @ M((0, -.285, .03)), fase=.008)
    for i in range(6): f.beide(lambda: drehteil([(.052, .0), (.052, .03), (.036, .03), (.030, .01), (0, .01)], 8), 'Messing', R @ M(((i % 3 - 1) * .12, -.30, .105 + (i // 3) * .13), (90, 0, 0)))
    f.dazu(rohr([(.12, .46, .66), (.12, .49, .90), (.12, .52, 1.13)], [.022, .017, .012], 5), 'Dunkel', K)
    return f.fertig(HOEHE['laeufer'])


def bunker():
    f = Figur('bunker'); h = f.sockel(1.12, .09, 40)
    O = M((0, 0, h))
    sechs = lambda r: vieleck(6, r, 0)
    f.dazu(stapel([[(x, y, 0) for x, y in sechs(1.0)], [(x, y, .12) for x, y in sechs(.97)], [(x, y, .50) for x, y in sechs(.82)]]), 'Stein', O, fase=.03)
    # Drei Schießscharten vorn, eine Tür hinten. Die Wand zwischen zwei Ecken steht im Abstand r * cos 30.
    for w in (-60, 0, 60):
        S = O @ M((0, 0, 0), (0, 0, w)) @ M((0, -.80, .235), (-17, 0, 0))
        f.dazu(quader(.66, .13, .23, (.94, 1)), 'Stein', S, fase=.025)
        f.dazu(quader(.52, .05, .115), 'Dunkel', S @ M((0, -.055, .055)), fase=.01)
        f.dazu(quader(.46, .03, .035), 'Licht', S @ M((0, -.075, .095)))
    f.dazu(quader(.40, .10, .34, (.96, 1)), 'Dunkel', O @ M((0, .81, .02), (13, 0, 0)), fase=.02)
    for w in (120, 240): f.dazu(quader(.52, .08, .26, (.94, 1)), 'Stein', O @ M((0, 0, 0), (0, 0, w)) @ M((0, -.83, .14), (-19, 0, 0)), fase=.03)
    # Dachplatte und Kuppel in Spielerfarbe
    f.dazu(stapel([[(x, y, .50) for x, y in sechs(.90)], [(x, y, .55) for x, y in sechs(.95)], [(x, y, .62) for x, y in sechs(.92)], [(x, y, .68) for x, y in sechs(.78)]]), 'Lack', O, fase=.02)
    f.dazu(drehteil([(.46, 0), (.48, .02), (.46, .06)], 24), 'Messing', O @ M((0, .06, .67)))
    f.dazu(drehteil([(.44, 0), (.435, .10), (.38, .22), (.26, .31), (.12, .35), (0, .36)], 24), 'Lack', O @ M((0, .06, .67)))
    f.dazu(quader(.30, .24, .15, (.9, .9)), 'Dunkel', O @ M((0, -.30, .72)), fase=.025)
    f.dazu(drehteil([(0, 0), (.055, 0), (.050, .46), (.075, .47), (.075, .60), (.04, .60), (.036, .52), (0, .52)], 12), 'Dunkel', O @ M((0, -.38, .80), (90, 0, 0)))
    f.dazu(walze(.07, .08, 12), 'Dunkel', O @ M((.0, .10, 1.01))); f.dazu(quader(.09, .05, .05), 'Licht', O @ M((0, .035, 1.035)))
    f.dazu(rohr([(-.52, .42, .66), (-.52, .44, .92), (-.52, .46, 1.10)], [.018, .014, .010], 6), 'Dunkel', O)
    f.dazu(quader(.26, .22, .10, (.85, .85)), 'Dunkel', O @ M((.50, .36, .67), (0, 0, 25)), fase=.02)
    return f.fertig(HOEHE['bunker'])


def hauptstadt():
    """Kleine Skyline: Turm mit Absätzen, Messingspitze und Fahne in der Mitte, Kuppelbau davor, Häuser ringsum."""
    f = Figur('hauptstadt'); h = f.sockel(1.0, .13, 40)
    zufall = np.random.RandomState(7)
    O = M((0, 0, h))
    f.dazu(drehteil([(.86, -.01), (.86, .03), (.84, .045), (0, .045)], 40), 'Stein', O)
    def fenster(b, t, z0, z1, L, n):
        for w, breit, tief in ((0, b, t), (90, t, b), (180, b, t), (270, t, b)):
            f.dazu(scheiben(breit * .86, z0, z1, n, max(2, round((z1 - z0) / .105))), 'Licht', L @ M((0, 0, 0), (0, 0, w)) @ M((0, -tief / 2 - .004, 0)))
    def haus(x, y, b, t, z, dreh, platz, art=0):
        L = O @ M((x, y, .04), (0, 0, dreh))
        f.dazu(quader(b, t, z), platz, L, fase=.012)
        if art == 0: f.dazu(quader(b * .62, t * .62, .05), 'Dunkel', L @ M((0, 0, z - .005)), fase=.008)
        if art == 1: f.dazu(quader(b * .72, t * .72, z * .22), platz, L @ M((0, 0, z - .005)), fase=.012); f.dazu(quader(b * .76, t * .76, .022), 'Messing', L @ M((0, 0, z * 1.215)), fase=.005)
        if art == 2: f.dazu(stumpf([(-b * .5, -t * .5), (b * .5, -t * .5), (b * .5, t * .5), (-b * .5, t * .5)], 0, b * .55, .04), 'Messing', L @ M((0, 0, z - .004)))
        fenster(b, t, z * .14, z * .86, L, 3 if b > .16 else 2)
    # Hauptturm
    acht = lambda r: vieleck(8, r, 22.5)
    T = O @ M((0, .06, .04))
    for r, a, b in ((.300, 0, .16), (.245, .16, .92), (.180, .92, 1.32), (.115, 1.32, 1.58)):
        f.dazu(stumpf(acht(r), a, b, .955), 'Lack' if r != .3 else 'Stein', T, fase=.012)
        if r == .3: continue
        f.dazu(stumpf(acht(r * 1.05), b - .022, b + .018, .97), 'Messing', T, fase=.006)
        kante = r * math.cos(math.pi / 8)
        for i in range(8):
            f.dazu(scheiben(r * .66, a + (b - a) * .08, a + (b - a) * .90, 2, round((b - a) / .098), (.40, .50)), 'Licht', T @ M((0, 0, 0), (0, 0, i * 45)) @ M((0, -kante - .003, a)) @ M(dreh=(-math.degrees(math.atan2(kante * .045, b - a)), 0, 0)) @ M((0, 0, -a)))
    f.dazu(drehteil([(.095, 1.59), (.085, 1.66), (.045, 1.74), (.020, 1.80), (.012, 2.22), (.026, 2.235), (.026, 2.255), (0, 2.27)], 12), 'Messing', T)
    # Fahne: gewellt, hängt am Mast nach +x
    nx, nz = 12, 4; p = []
    for tief in (-.006, .006):
        for i in range(nx + 1):
            for k in range(nz + 1):
                u = i / nx; p.append((.012 + u * .50, math.sin(u * 7.2) * .045 * u ** .6 + tief + .02 * u, 1.92 + .27 * k / nz - .05 * u + .012 * math.sin(u * 6)))
    n1 = (nx + 1) * (nz + 1); g = lambda s, i, k: s * n1 + i * (nz + 1) + k; fl = []
    for i in range(nx):
        for k in range(nz): fl += [(g(0, i, k), g(0, i + 1, k), g(0, i + 1, k + 1), g(0, i, k + 1)), (g(1, i, k), g(1, i, k + 1), g(1, i + 1, k + 1), g(1, i + 1, k))]
        for k in (0, nz): fl.append((g(0, i, k), g(1, i, k), g(1, i + 1, k), g(0, i + 1, k)))
    for i in (0, nx):
        for k in range(nz): fl.append((g(0, i, k), g(0, i, k + 1), g(1, i, k + 1), g(1, i, k)))
    f.dazu(netz(p, fl), 'Lack', T)
    # Kuppelbau vorn mit Säulen
    P = O @ M((0, -.55, .04))
    f.dazu(quader(.46, .24, .05), 'Stein', P, fase=.01)
    f.dazu(quader(.40, .16, .15), 'Elfenbein', P @ M((0, .02, .045)), fase=.01)
    for i in range(7): f.dazu(walze(.014, .13, 6), 'Elfenbein', P @ M(((i - 3) * .058, -.088, .05)))
    f.dazu(quader(.42, .20, .028), 'Elfenbein', P @ M((0, 0, .185)), fase=.006)
    f.dazu(walze(.095, .06, 16), 'Elfenbein', P @ M((0, .02, .21)))
    f.dazu(drehteil([(.100, 0), (.096, .04), (.074, .080), (.036, .104), (.012, .112), (.010, .16), (0, .165)], 16), 'Messing', P @ M((0, .02, .268)))
    # Mittlere Türme und Häuser am Rand, von Hand verteilt: vorn niedrig, hinten hoch
    for x, y, b, t, z, d, platz, art in ((-.44, .10, .22, .22, .86, 8, 'Elfenbein', 1), (.45, .02, .21, .24, .70, -10, 'Lack', 1), (-.24, .50, .23, .20, 1.02, 18, 'Lack', 2), (.32, .47, .20, .20, 1.14, -16, 'Elfenbein', 1), (.04, .66, .20, .18, .62, 3, 'Elfenbein', 0), (.38, -.36, .19, .17, .40, 28, 'Elfenbein', 2), (-.40, -.33, .19, .18, .48, -30, 'Elfenbein', 0)):
        haus(x, y, b, t, z, d, platz, art)
    for i, w in enumerate((-62, -34, -6, 22, 50, 74, 106, 132, 158, 186, 214, 242)):
        r = .72; x, y = math.cos(math.radians(w)) * r, math.sin(math.radians(w)) * r
        if abs(x) < .27 and y < 0: continue
        haus(x, y, .135 + .04 * zufall.rand(), .12 + .03 * zufall.rand(), .18 + .16 * zufall.rand() + (.14 if y > 0 else 0), w + 90, ('Elfenbein', 'Stein', 'Lack')[i % 3], 0)
    return f.fertig(HOEHE['hauptstadt'])


def flugzeug():
    """Transportflugzeug: dicker Rumpf mit Heckrampe, hoher Flügel, vier Triebwerke, flaches T-Leitwerk."""
    f = Figur('flugzeug')
    def ring(y, z, b, h, n=18, eck=2.5):
        r = []
        for i in range(n):
            w = i * math.tau / n; c, s = math.cos(w), math.sin(w)
            r.append((b * math.copysign(abs(c) ** (2 / eck), c), y, z + h * math.copysign(abs(s) ** (2 / eck), s)))
        return r
    laenge = [(-1.72, .23, .035, .03), (-1.66, .235, .11, .09), (-1.52, .25, .17, .15), (-1.34, .275, .215, .20), (-1.10, .29, .235, .235), (.35, .29, .235, .235), (.75, .32, .215, .20), (1.15, .375, .165, .145), (1.50, .43, .105, .09), (1.72, .46, .05, .045)]
    f.dazu(stapel([ring(*q) for q in laenge]), 'Lack')
    f.dazu(stapel([[(x * 1.012, y, z) for x, y, z in ring(q[0] + d, q[1], q[2] * k, q[3] * k)] for q, d, k in ((laenge[4], .05, 1.012), (laenge[4], .13, 1.012))], (False, False)), 'Messing')
    # Kanzelfenster und Fensterreihe
    f.dazu(seite([(-1.565, .325), (-1.40, .435), (-1.32, .455), (-1.32, .36), (-1.52, .31)], .33, .20), 'Licht', M(), fase=.012)
    for i in range(7): f.beide(lambda: walze(.022, .02, 8), 'Licht', M((.222, -.86 + i * .24, .34), (0, 90, 0)))
    # Fahrwerksgondeln bis auf die Unterkante
    f.beide(lambda: drehteil([(0, -.52), (.05, -.48), (.085, -.36), (.095, -.1), (.095, .15), (.06, .38), (0, .46)], 12), 'Lack', M((.205, .02, .105), (90, 0, 0), (1, 1, 1)))
    f.dazu(quader(.26, .40, .03, (.9, .9)), 'Dunkel', M((0, 1.02, .175), (14, 0, 0)), fase=.008)
    # Flügel: Profil an drei Stellen, leicht nach unten geneigt
    def profil(x, y, z, t, d): return [(x, y + t * a, z + d * b) for a, b in ((-.5, 0), (-.38, .55), (-.12, .9), (.15, .7), (.5, .06), (.15, -.35), (-.2, -.5), (-.42, -.35))]
    f.beide(lambda: stapel([profil(0, -.16, .535, .62, .062), profil(.55, -.13, .53, .56, .055), profil(1.60, .02, .485, .28, .028), profil(1.68, .05, .482, .18, .016)]), 'Lack', M(), fase=0)
    f.beide(lambda: quader(.30, .035, .055, (1, 1)), 'Dunkel', M((1.05, .13, .475), (0, 2, 5)))
    f.dazu(quader(.40, .74, .10, (.6, .8)), 'Lack', M((0, -.14, .47)), fase=.03)
    for x, y in ((.60, -.43), (1.12, -.33)):
        z = .485 if x < 1 else .465
        f.beide(lambda: drehteil([(0, 0), (.035, .0), (.075, .06), (.085, .16), (.080, .34), (.045, .52), (0, .56)], 12), 'Dunkel', M((x, y, z), (-90, 0, 0)))
        f.beide(lambda: drehteil([(0, -.09), (.026, -.06), (.04, 0), (.04, .02), (0, .02)], 10), 'Messing', M((x, y, z), (-90, 0, 0)))
        for k in range(6): f.beide(lambda: quader(.038, .010, .235, (.7, 1), (.0, 0)), 'Messing', M((x, y - .03, z)) @ M(dreh=(0, 60 * k + 12, 0)) @ M((0, 0, .02), (0, 0, 24)))
    # Leitwerk
    f.dazu(stapel([[(-.028, 1.12, .44), (.028, 1.12, .44), (.028, 1.70, .47), (-.028, 1.70, .47)], [(-.018, 1.47, .775), (.018, 1.47, .775), (.018, 1.80, .775), (-.018, 1.80, .775)]]), 'Lack', M(), fase=.008)
    f.beide(lambda: stapel([[(0, 1.42, .775), (0, 1.80, .775), (0, 1.80, .800), (0, 1.46, .805)], [(.58, 1.62, .775), (.58, 1.82, .775), (.58, 1.82, .787), (.58, 1.64, .790)]]), 'Lack', M(), fase=.004)
    o = f.fertig()
    v = punkte(o.data); v[:, 2] -= v[:, 2].min(); v *= HOEHE['flugzeug'] / v[:, 2].max(); v[:, 1] -= .0
    o.data.vertices.foreach_set('co', v.ravel()); o.data.update()
    return o


def rauschen(x, y, keim=0):
    """Weiches Rauschen −1 bis 1."""
    from mathutils import noise
    return np.array([noise.noise(Vector((a, b, keim * 7.3))) for a, b in zip(np.ravel(x), np.ravel(y))]).reshape(np.shape(x))


def vulkan():
    """Kleiner Kegel mit Krater. Lava steht im Krater und läuft in vier zähen Bahnen herunter."""
    f = Figur('vulkan'); n = 96
    bahnen = [(math.radians(-72), .070, .88), (math.radians(30), .052, .62), (math.radians(160), .062, .78), (math.radians(-125), .045, .48)]
    winkel = lambda a, R: a + .22 * np.sin(R * 7 + a) + .10 * np.sin(R * 17 + 2 * a)
    def hoch(R, W):
        X, Y, t = np.cos(W) * R, np.sin(W) * R, np.clip((R - .2) / .8, 0, 1); hang = R > .22
        z = .98 * (1 - t) ** 1.75 + .02
        z = z + (rauschen(np.cos(W) * 2.6 + 4, np.sin(W) * 2.6, 1) * .6 + rauschen(np.cos(W) * 6, np.sin(W) * 6, 2) * .4) * .17 * np.sin(t * math.pi) ** .8
        z = z + (rauschen(X * 5, Y * 5, 3) * .045 + rauschen(X * 12, Y * 12, 4) * .024) * hang
        z = np.where(R < .205, np.where(R < .12, .70, .70 + (R - .12) / .08 * .28), z) + .055 * rauschen(np.cos(W) * 1.4, np.sin(W) * 1.4, 5) * np.exp(-((R - .21) / .08) ** 2)
        for a, b, weit in bahnen:
            d = ((W - winkel(a, R) + math.pi) % math.tau - math.pi) * R
            z = z - .035 * np.exp(-(d / b) ** 2) * (R > .15) * np.clip((weit + .05 - R) / .1, 0, 1)
        return np.where(R > .995, 0, np.maximum(z, .004))
    rad = np.r_[.0, .06, .105, .145, .175, .20, .235, np.linspace(.27, 1.0, 16)]; w = np.arange(n) * math.tau / n
    R, W = np.meshgrid(rad, w, indexing='ij'); Z = hoch(R, W); X, Y = np.cos(W) * R, np.sin(W) * R
    ecken = [tuple(q) for q in np.c_[X.ravel(), Y.ravel(), Z.ravel()]]
    fl = lambda i: [(i * n + k, (i + 1) * n + k, (i + 1) * n + (k + 1) % n, i * n + (k + 1) % n) if i else (0, n + k, n + (k + 1) % n) for k in range(n)]
    def offen(p, flaechen, platz):
        bm = bmesh.new(); v = [bm.verts.new(q) for q in p]
        for q in flaechen: bm.faces.new([v[i] for i in q])
        bmesh.ops.delete(bm, geom=[q for q in bm.verts if not q.link_faces], context='VERTS')
        for q in bm.faces: q.normal_update()
        if sum(q.normal.z for q in bm.faces) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
        f.dazu(bm, platz)
    offen(ecken, [q for i in range(3, len(rad) - 1) for q in fl(i)], 'Basalt')
    offen(ecken, [q for i in range(3) for q in fl(i)], 'Lava')
    quer = np.array([-1, -.93, -.55, 0, .55, .93, 1]); wulst = np.array([-.035, .006, .024, .031, .024, .006, -.035])
    for a, b, weit in bahnen:
        rs = np.linspace(.13, weit, 34); t = (rs - .13) / (weit - .13)
        breit = b * (.62 + .5 * t + .16 * np.sin(rs * 23 + a)) * np.sqrt(np.clip((1 - t) / .10, .02, 1))
        RR = np.repeat(rs[:, None], len(quer), 1); WW = winkel(a, RR) + quer[None] * breit[:, None] / RR
        ZZ = hoch(RR, WW) + wulst[None] * np.minimum(1, breit[:, None] / b * 1.2)
        m = len(quer); p = np.c_[(np.cos(WW) * RR).ravel(), (np.sin(WW) * RR).ravel(), np.maximum(ZZ, -.0).ravel()]
        offen([tuple(q) for q in p], [(i * m + k, (i + 1) * m + k, (i + 1) * m + k + 1, i * m + k + 1) for i in range(len(rs) - 1) for k in range(m - 1)], 'Lava')
    return f.fertig(HOEHE['vulkan'])


# Augen je Seite. Unity-Achsen laut Katalog.cs: +Y 1, +Z 2, +X 3, -X 4, -Z 5, -Y 6.
WUERFEL = {1: (0, 1, 0), 2: (0, 0, 1), 3: (1, 0, 0), 4: (-1, 0, 0), 5: (0, 0, -1), 6: (0, -1, 0)}
AUGEN = {1: [(0, 0)], 2: [(-1, -1), (1, 1)], 3: [(-1, -1), (0, 0), (1, 1)], 4: [(-1, -1), (-1, 1), (1, -1), (1, 1)], 5: [(-1, -1), (-1, 1), (0, 0), (1, -1), (1, 1)], 6: [(-1, -1), (-1, 0), (-1, 1), (1, -1), (1, 0), (1, 1)]}


def nach_blender(u):
    """Unity-Richtung → Blender vor dem Export."""
    return Vector((-u[0], -u[2], u[1]))


def wuerfel():
    k = HOEHE['wuerfel'] / 2; r = .064; ab = k * .50; tief = .030
    rk = (r * r + tief * tief) / (2 * tief)  # Kugel, die auf der Fläche einen Kreis mit Radius r schneidet
    f = Figur('wuerfel')
    f.dazu(quader(2 * k, 2 * k, 2 * k), 'Lack', M((0, 0, -k)), fase=.085, stufen=5)
    o = f.fertig(); werk = Figur('augen')
    for zahl, u in WUERFEL.items():
        n = nach_blender(u); a = Vector((0, 0, 1)) if abs(n.z) < .5 else Vector((0, 1, 0)); b = n.cross(a)
        for x, y in AUGEN[zahl]:
            q = n.to_track_quat('Z', 'Y').to_matrix().to_4x4()
            # Flache Mulde als Drehteil: außen über der Fläche, innen die Kugelkappe
            prof = [(0, -tief)] + [(rk * math.sin(w), -tief + rk * (1 - math.cos(w))) for w in np.linspace(0, math.asin(r / rk), 6)[1:]] + [(r + .004, .02), (0, .02)]
            werk.dazu(drehteil(prof, 28), 'Augen', Matrix.Translation(n * k + (a * x + b * y) * ab) @ q)
    s = werk.fertig()
    o.data.materials.append(material('Augen')); nur(o)
    m = o.modifiers.new('b', 'BOOLEAN'); m.operation = 'DIFFERENCE'; m.solver = 'EXACT'; m.object = s; m.material_mode = 'TRANSFER'
    bpy.ops.object.modifier_apply(modifier='b'); bpy.data.objects.remove(s)
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.dissolve_limit(bm, angle_limit=.002, verts=bm.verts, edges=bm.edges, delimit={'MATERIAL'})
    bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free()
    return o


# ---------- Große Teile ----------

def hals(f, platz, profil, lage=None, n=28): return f.dazu(drehteil(profil, n), platz, lage)


SKALA = (.13, .47)  # Lage der Gradskala auf dem Ring, vom Innenrand gemessen


def ring():
    """Meridianring in der Ebene z = 0 (Unity), Vorderseite zur Kamera. Vorn und hinten Gradskala, darunter Bügel und Säule bis zum Boden."""
    f = Figur('ring'); n = 288; a, b = SKALA
    # Querschnitt (vom Innenrand nach außen, Tiefe zur Kamera). Die Skala selbst kommt mit eigenem Bild.
    halb = [(0, 0), (0, .10), (.018, .145), (.05, .165), (.085, .165), (.11, .15), (a, .125)]
    aussen = [(b, .125), (.49, .15), (.515, .175), (.555, .175), (.585, .15), (.60, .10), (.60, 0)]
    def zug(profil, platz):
        p, fl = [], []
        for i in range(n):
            w = i * math.tau / n
            for r, t in profil: p.append((math.sin(w) * (RING + r), t, math.cos(w) * (RING + r)))
        m = len(profil)
        for i in range(n):
            for j in range(m - 1): fl.append((i * m + j, ((i + 1) % n) * m + j, ((i + 1) % n) * m + j + 1, i * m + j + 1))
        bm = netz(p, fl)
        # Außen ist, was vom Querschnitt weg zeigt
        for q in bm.faces: q.normal_update()
        falsch = 0
        for q in bm.faces:
            c = q.calc_center_median(); weg = Vector((c.x, 0, c.z)); mitte = weg.normalized() * (RING + .30)
            falsch += 1 if q.normal.dot(c - mitte) < 0 else -1
        if falsch > 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
        f.dazu(bm, platz)
    for s in (1, -1):
        zug([(r, t * s) for r, t in halb], 'Raummessing'); zug([(r, t * s) for r, t in aussen], 'Raummessing')
        zug([(a, .125 * s), (b, .125 * s)], 'Skala')
    # Zierschrauben und Lager
    for i in range(24):
        w = math.radians(i * 15); q = (math.sin(w) * (RING + .60), 0, math.cos(w) * (RING + .60))
        if i % 6: f.dazu(drehteil([(.045, -.02), (.055, .015), (.04, .05), (0, .06)], 10), 'Raummessing', M(q) @ M(dreh=(0, i * 15, 0)))
    for w in (90, 270):
        Q = M((math.sin(math.radians(w)) * (RING + .60), 0, 0), (0, w, 0))
        hals(f, 'Raummessing', [(.20, -.04), (.20, .03), (.16, .06), (.10, .10), (.10, .20), (.17, .23), (.17, .30), (.08, .36), (0, .38)], Q)
    # Kopf: Lager, auf dem sich der Sonnenarm dreht (bis zum Arm-Radius)
    T = M((0, 0, RING + .58))
    hals(f, 'Raummessing', [(.26, -.05), (.27, .04), (.20, .10), (.13, .18), (.11, .34), (.17, .38), (.17, .46), (.10, .52), (.085, .90), (.13, .94), (.13, 1.0), (.06, 1.04), (.055, ARM - RING - .58)], T)
    # Bügel: trägt den Ring links und rechts, läuft unten in der Säule zusammen
    r = RING + 1.06
    bogen = [(math.sin(w) * r, 0, -math.cos(w) * r) for w in np.linspace(math.radians(-90), math.radians(90), 73)]
    dick = [.075 + .075 * math.cos(w) ** 2 for w in np.linspace(math.radians(-90), math.radians(90), 73)]
    f.dazu(rohr(bogen, dick, 14), 'Raummessing')
    for s in (1, -1):
        f.dazu(kugel(.17, 18, 10), 'Raummessing', M((s * r, 0, .02)))
        f.dazu(rohr([(s * (r - .02), 0, 0), (s * (RING + .80), 0, 0)], .075, 12), 'Raummessing')
        for w in (28, 58): f.dazu(drehteil([(.13, -.07), (.17, -.05), (.17, .05), (.13, .07)], 16), 'Raummessing', M((s * math.sin(math.radians(w)) * r, 0, -math.cos(math.radians(w)) * r)) @ M(dreh=(0, 90 - s * w if s > 0 else 90 + w, 0)))
    f.dazu(rohr([(0, 0, -RING - .55), (0, 0, -r)], .11, 12), 'Raummessing')
    # Säule und Fuß bis zum Boden (Mass.Boden = -8,5)
    S = M((0, 0, -8.5))
    hals(f, 'Raummessing', [(.20, 1.96), (.30, 1.90), (.34, 1.80), (.24, 1.70), (.20, 1.62)], S, 32)
    hals(f, 'Raumdunkel', [(.19, 1.64), (.24, 1.45), (.30, 1.20), (.26, .98), (.20, .84)], S, 32)
    hals(f, 'Raummessing', [(.20, .86), (.30, .82), (.32, .74), (.26, .68), (.42, .52), (.80, .40), (1.35, .33), (1.42, .28), (1.42, .22)], S, 48)
    hals(f, 'Raumdunkel', [(1.42, .24), (1.60, .20), (1.66, .12), (1.66, 0)], S, 48)
    o = f.fertig(); rolle(o)
    # Skala: vier Zeilen im Bild, je ein Viertel des Kreises, von 90 Grad oben bis 0 an der Seite
    m = o.data; uv = m.uv_layers.active.data; platz = [q.name for q in m.materials].index('Skala')
    for p in m.polygons:
        if p.material_index != platz: continue
        c = p.center; vorn = c.y > 0; x, z = (c.x if not vorn else -c.x), c.z  # x so, wie es der Betrachter sieht
        viertel = (0 if x >= 0 else 3) if z >= 0 else (1 if x >= 0 else 2)
        for l in p.loop_indices:
            q = m.vertices[m.loops[l].vertex_index].co; qx = -q.x if vorn else q.x
            w = math.degrees(math.atan2(qx, q.z)) % 360; rad = math.hypot(q.x, q.z) - RING
            if viertel == 3 and w < 1: w = 360
            u = (w - viertel * 90) / 90; v = (rad - a) / (b - a)
            uv[l].uv = (u, 1 - (viertel + 1 - v) / 4)
    return o


def sonne():
    """Messingarm auf dem Lager über dem Pol. Bei Drehung 0 steht die Sonne in Unity bei +Z, 54 Grad vom Pol; so läuft sie vorn über dem Bild vorbei statt vor den Globus."""
    f = Figur('sonne'); weit = math.radians(54)
    P = lambda w, r=ARM: Vector((0, -math.sin(w) * r, math.cos(w) * r))
    ws = np.linspace(math.radians(-15), weit - .062, 40)
    f.dazu(rohr([P(w) for w in ws], [.045 + .03 * math.exp(-(w / .25) ** 2) for w in ws], 12), 'Raummessing')
    hals(f, 'Raummessing', [(.10, -.16), (.17, -.12), (.17, .10), (.12, .15), (.10, .20), (.055, .26), (.05, .40), (.085, .45), (.06, .53), (0, .58)], M((0, 0, ARM)))
    for w in (12, 30, 44): f.dazu(drehteil([(.06, -.05), (.095, -.035), (.095, .035), (.06, .05)], 14), 'Raummessing', M(P(math.radians(w)), (90 + w, 0, 0)))
    # Gegengewicht: kleiner Mond
    f.dazu(kugel(.20, 22, 14), 'Mond', M(P(math.radians(-17.5))))
    f.dazu(drehteil([(.205, -.02), (.225, 0), (.205, .02)], 28), 'Raummessing', M(P(math.radians(-17.5)), (-20, 0, 0)))
    # Sonne: leuchtende Kugel, Fassung und Strahlenkranz in der Ebene des Arms
    c = P(weit); f.dazu(kugel(.30, 32, 20), 'Sonne', M(c))
    f.dazu(drehteil([(.315, -.028), (.36, -.028), (.36, .028), (.315, .028), (.315, -.028)], 40), 'Raummessing', M(c, (0, 90, 0)), fase=.006)
    for i in range(16):
        lang = .30 if i % 2 == 0 else .19
        f.dazu(stumpf([(-.018, -.050), (.018, -.050), (.018, .050), (-.018, .050)], 0, lang, (.3, .06)), 'Raummessing', M(c, (i * 22.5, 0, 0)) @ M((0, 0, .345)))
    o = f.fertig(); rolle(o); return o


def teleskop():
    """Alter Refraktor auf gemauertem Pfeiler, etwa 13 Einheiten hoch. Schaut nach vorn oben."""
    f = Figur('teleskop')
    hals(f, 'Raumdunkel', [(1.55, 0), (1.55, .30), (1.35, .45), (1.05, .55), (.80, 2.6), (.78, 4.4), (.95, 4.6), (.95, 4.9), (0, 4.9)], None, 32)
    for z, r in ((.50, 1.12), (4.55, 1.0)): f.dazu(drehteil([(r - .1, z - .08), (r, z - .06), (r, z + .06), (r - .1, z + .08)], 32), 'Raummessing')
    hals(f, 'Raummessing', [(.55, 4.9), (.60, 5.05), (.50, 5.3), (.42, 5.9), (.55, 6.05), (.55, 6.3), (0, 6.3)], None, 24)
    A = M((0, 0, 6.6), (0, 0, 0))
    f.dazu(walze(.42, 1.9, 24), 'Raumdunkel', A @ M((-.95, 0, 0), (0, 90, 0)), fase=.05)
    for x in (-1.0, .92): f.dazu(drehteil([(0, 0), (.62, 0), (.68, .03), (.68, .09), (0, .12)], 40), 'Raummessing', A @ M((x, 0, 0), (0, 90, 0)))
    f.dazu(drehteil([(.80, -.03), (.86, -.03), (.86, .03), (.80, .03), (.80, -.03)], 40), 'Raummessing', A @ M((-1.12, 0, 0), (0, 90, 0)))
    for i in range(6): f.dazu(rohr([(0, 0, 0), (0, 0, .82)], .028, 6), 'Raummessing', A @ M((-1.12, 0, 0), (i * 60, 0, 0)))
    f.dazu(walze(.34, .9, 16), 'Raumdunkel', A @ M((-1.9, 0, 0), (0, 90, 0)), fase=.06)
    # Rohr: -y ist vorn, nach oben gekippt
    R = A @ M((1.42, 0, 0), (90 - 38, 0, 0))
    hals(f, 'Raumdunkel', [(.44, -4.2), (.46, -4.0), (.46, 1.6), (.58, 2.2), (.60, 5.2)], R, 36)
    for z, r in ((-4.15, .50), (-1.1, .52), (.9, .52), (1.7, .56), (2.3, .655), (4.9, .68)): f.dazu(drehteil([(r - .08, z - .10), (r, z - .08), (r, z + .08), (r - .08, z + .10)], 36), 'Raummessing', R)
    hals(f, 'Raummessing', [(.60, 5.0), (.74, 5.05), (.76, 5.9), (.72, 6.0), (.66, 5.95), (.64, 5.4), (0, 5.4)], R, 36)
    hals(f, 'Raummessing', [(.44, -4.15), (.36, -4.4), (.20, -4.5), (.18, -5.2), (.24, -5.25), (.24, -5.5), (.12, -5.6), (.12, -5.9), (.19, -6.0), (.17, -6.1), (0, -6.1)], R, 24)
    for x in (.62,):
        hals(f, 'Raummessing', [(.10, -3.2), (.13, -3.1), (.13, -.6), (.17, -.5), (.17, 0), (.12, .02), (0, .0)], R @ M((0, x, 0)), 14)
        for z in (-2.6, -1.1): f.dazu(quader(.10, .24, .10), 'Raummessing', R @ M((0, .52, z)))
    o = f.fertig(); rolle(o); return o


def armillar():
    """Armillarsphäre auf Holzfuß, 6 Einheiten hoch."""
    f = Figur('armillar'); c = (0, 0, 4.1)
    hals(f, 'Holz', [(1.25, 0), (1.25, .18), (1.05, .30), (.40, .42), (.22, .70), (.30, 1.0), (.18, 1.35), (.24, 1.75), (.14, 1.95), (0, 1.95)], None, 32)
    hals(f, 'Raummessing', [(.30, 1.70), (.32, 1.78), (.30, 1.86)], None, 24)
    def reif(r, b, t, lage): f.dazu(drehteil([(r, -b), (r + t, -b), (r + t, b), (r, b), (r, -b)], 64), 'Raummessing', M(c) @ lage)
    reif(1.95, .07, .10, M(dreh=(90, 0, 0))); reif(1.95, .07, .10, M(dreh=(90, 0, 90))); reif(1.80, .05, .08, M(dreh=(0, 0, 0)))
    reif(1.72, .16, .05, M(dreh=(23, 0, 0))); reif(1.60, .04, .06, M(dreh=(66, 0, 40)))
    f.dazu(rohr([(0, -.79 * 1.0, 4.1 - 1.86), (0, .79, 4.1 + 1.86)], .035, 8), 'Raummessing')
    f.dazu(kugel(.42, 28, 18), 'Raumdunkel', M(c)); f.dazu(kugel(.13, 14, 10), 'Raummessing', M((.98, .2, 4.35)))
    o = f.fertig(); rolle(o); return o


def leuchte():
    """Wandleuchte: Rückwand bei y = 0, ragt nach vorn, 2 Einheiten hoch. Glaskugel leuchtet."""
    f = Figur('leuchte')
    f.dazu(drehteil([(0, 0), (.34, 0), (.38, .05), (.30, .12), (.14, .16), (0, .18)], 24), 'Raummessing', M((0, 0, .55), (90, 0, 0), (.8, 1.5, 1)))
    f.dazu(rohr([(0, -.1, .55), (0, -.45, .35), (0, -.80, .38), (0, -.98, .62), (0, -1.0, .85)], [.07, .06, .055, .055, .06], 10), 'Raummessing')
    hals(f, 'Raummessing', [(.05, .80), (.22, .88), (.26, .96), (.20, 1.02)], M((0, -1.0, 0)), 20)
    hals(f, 'Licht', [(.18, 1.0), (.36, 1.14), (.44, 1.38), (.38, 1.62), (.22, 1.78), (0, 1.83)], M((0, -1.0, 0)), 24)
    hals(f, 'Raummessing', [(.16, 1.79), (.12, 1.88), (.04, 1.94), (.05, 2.0), (0, 2.05)], M((0, -1.0, 0)), 16)
    o = f.fertig(); rolle(o); return o


def regal():
    """Bücherschrank für die Rundwand: Rückwand bei y = 0, 6,4 breit, 9,6 hoch, gefüllt mit Büchern und Rollen."""
    f = Figur('regal'); z = np.random.RandomState(5); T = -2.1
    f.dazu(quader(6.4, .16, 9.3), 'Holz', M((0, -.08, 0)))
    f.beide(lambda: quader(.26, 2.1, 9.3), 'Holz', M((3.07, -1.05, 0)), fase=.03)
    f.dazu(quader(6.4, 2.2, .7), 'Holz', M((0, -1.1, 0)), fase=.04); f.dazu(quader(6.8, 2.4, .34, (.96, .94)), 'Holz', M((0, -1.15, 9.26)), fase=.05)
    f.dazu(quader(6.46, .05, .10), 'Raummessing', M((0, T - .02, 9.05)))
    boden = [.7, 2.55, 4.3, 5.95, 7.5]; hoch = [1.85, 1.75, 1.65, 1.55, 1.55]
    for b, h in zip(boden, hoch):
        if b > .7: f.dazu(quader(5.9, 1.95, .13), 'Holz', M((0, -1.05, b - .13)), fase=.015)
        x = -2.85
        while x < 2.75:
            if z.rand() < .09:
                x += .25 + .5 * z.rand(); continue
            if z.rand() < .07 and x < 1.9:
                for k in range(3): f.dazu(walze(.10, 1.2, 8), 'Pergament', M((x + .15 + .2 * (k % 2) + .1 * (k // 2), -.5, b + .11 + .17 * (k // 2)), (90, 0, 0)))
                x += .60; continue
            d = .15 + .20 * z.rand(); g = (h - .30) * (.68 + .30 * z.rand()); farbe = ('Buchrot', 'Buchblau', 'Buchgruen', 'Buchbraun', 'Buchbraun')[z.randint(5)]; v = .25 + .25 * z.rand()
            schief = 7 if z.rand() < .06 else 0
            f.dazu(quader(d * .94, 1.25, g), farbe, M((x + d / 2, T + v + .62, b), (0, schief, 0)))
            if z.rand() < .45:
                for q in (.16, .80): f.dazu(quader(d * .95, .02, .035), 'Raummessing', M((x + d / 2, T + v - .008, b), (0, schief, 0)) @ M((0, 0, g * q)))
            x += d + .008 + (.12 if schief else 0)
    o = f.fertig(); rolle(o); return o


def rolle(o):
    """Textur in echten Maßen: jede Fläche von der Seite, zu der sie am ehesten zeigt."""
    m = o.data; lage = m.uv_layers.new(name='UV').data
    for p in m.polygons:
        n = p.normal; k = max(range(3), key=lambda i: abs(n[i]))
        for l in p.loop_indices:
            c = m.vertices[m.loops[l].vertex_index].co
            lage[l].uv = (c.y, c.z) if k == 0 else (c.x, c.z) if k == 1 else (c.x, c.y)


# ---------- Bilder ----------

def ausrollen(o, kachel):
    """Eigene UV-Inseln in der Kachel des gemeinsamen Bilds."""
    nur(o); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    if not o.data.uv_layers: bpy.ops.mesh.uv_texture_add()
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.0035, area_weight=.2, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    u = o.data.uv_layers.active.data; a = np.empty(len(u) * 2); u.foreach_get('uv', a); a = a.reshape(-1, 2)
    a = (a - a.min(0)) / max(1e-6, (a.max(0) - a.min(0)).max())
    x, y = kachel % 3, kachel // 3
    a = (np.array([x, y]) + .006 + a * .988) / 3
    u.foreach_set('uv', a.ravel())


def malen(objekte):
    """Backt je Figur: Farbe (Schatten, Ritzen, helle Kanten, Licht von oben), Umgebungsschatten und Rauheit in ein Bild."""
    ordner = ZIEL + '/Texturen/figuren'; os.makedirs(ordner, exist_ok=True)
    s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.device = 'CPU'; s.cycles.samples = 6; s.cycles.use_denoising = False
    img = bpy.data.images.new('roh', BILD, BILD, alpha=True, float_buffer=True, is_data=True)
    feld = np.load(ROH) if os.path.exists(ROH) else np.zeros((BILD, BILD, 4), np.float32)
    for o in objekte:
        h = max(o.dimensions); mat = bpy.data.materials.new('backen'); mat.use_nodes = True; t = mat.node_tree; t.nodes.clear()
        N = lambda typ, **k: [setattr(x := t.nodes.new(typ), a, b) for a, b in k.items()] and x or t.nodes.new(typ)
        def ao(weit, innen=False):
            x = t.nodes.new('ShaderNodeAmbientOcclusion'); x.samples = 8; x.inside = innen; x.only_local = True; x.inputs['Distance'].default_value = weit * h; return x.outputs['AO']
        verb = t.nodes.new('ShaderNodeCombineColor'); em = t.nodes.new('ShaderNodeEmission'); aus = t.nodes.new('ShaderNodeOutputMaterial')
        t.links.new(ao(.28), verb.inputs[0]); t.links.new(ao(.05), verb.inputs[1]); t.links.new(ao(.016, True), verb.inputs[2])
        t.links.new(verb.outputs[0], em.inputs[0]); t.links.new(em.outputs[0], aus.inputs[0])
        geo = t.nodes.new('ShaderNodeNewGeometry')
        ziel = t.nodes.new('ShaderNodeTexImage'); ziel.image = img; t.nodes.active = ziel
        eigene = [q for q in o.data.materials]
        for i in range(len(eigene)): o.data.materials[i] = mat
        for q in s.objects: q.hide_render = q is not o
        nur(o); k = KACHEL.index(o.name); x, y = k % 3, k // 3; a, b = BILD // 3, BILD // 3
        teil = (slice(int(y * BILD / 3), int((y + 1) * BILD / 3)), slice(int(x * BILD / 3), int((x + 1) * BILD / 3)))
        img.pixels.foreach_set(np.zeros(BILD * BILD * 4, np.float32))
        bpy.ops.object.bake(type='EMIT', margin=0, use_clear=True)
        p = np.empty(BILD * BILD * 4, np.float32); img.pixels.foreach_get(p); p = p.reshape(BILD, BILD, 4)
        # Licht von oben: zweiter Durchgang mit der Normale
        t.links.new(geo.outputs['Normal'], em.inputs[0]); bpy.ops.object.bake(type='EMIT', margin=0, use_clear=True)
        q = np.empty(BILD * BILD * 4, np.float32); img.pixels.foreach_get(q); q = q.reshape(BILD, BILD, 4)
        neu = np.dstack([p[..., :3], q[..., 2]]); maske = p[..., 3] > .5
        neu[~maske] = -9; feld[teil] = neu[teil]
        for i, q in enumerate(eigene): o.data.materials[i] = q
        bpy.data.materials.remove(mat); print('GEMALT', o.name, round(float(maske[teil].mean()), 2), 'belegt', flush=True)
    for q in s.objects: q.hide_render = False
    np.save(ROH, feld)
    from scipy import ndimage
    leer = feld[..., 0] < -5
    idx = ndimage.distance_transform_edt(leer, return_distances=False, return_indices=True); d = feld[tuple(idx)]
    weit, ritze, kante, oben = (d[..., i] for i in range(4))
    weich = lambda x, a, b: np.clip((x - a) / (b - a), 0, 1)
    kante = 1 - weich(kante, .25, .92)
    farbe = (.40 + .60 * weich(weit, .12, .85)) * (.52 + .48 * weich(ritze, .25, .95)) * (.88 + .12 * np.clip(oben, -1, 1)) * .80 + .22 * kante * weich(ritze, .5, .95)
    farbe = np.clip(farbe, .06, 1); 
    rauh = np.clip(.36 + .34 * (1 - weich(ritze, .3, .95)) - .10 * kante, .2, .9)
    schatten = .25 + .75 * weich(weit, .08, .85)
    for name, a in (('color', srgb(farbe)), ('ao', schatten), ('rough', rauh)):
        g = Image.fromarray((np.flipud(a) * 255 + .5).astype(np.uint8)); Image.merge('RGB', (g, g, g)).save(f'{ordner}/{name}.jpg', quality=93, subsampling=0)


def skala():
    """Vier Zeilen (Viertelkreise) mit Teilstrichen je Grad und Zahlen alle 10 Grad, graviert und dunkel eingelassen."""
    ordner = ZIEL + '/Texturen/ring'; os.makedirs(ordner, exist_ok=True)
    B, H, z, ss = 4096, 1024, 256, 2
    bild = Image.new('L', (B * ss, H * ss), 0); d = ImageDraw.Draw(bild); zahl = ImageFont.truetype(SCHRIFT, 104 * ss)
    for k in range(4):
        oben = k * z * ss
        for g in range(0, 91):
            x = g / 90 * B * ss; lang, dick = (116, 12) if g % 10 == 0 else (84, 9) if g % 5 == 0 else (54, 6)
            y1 = oben + z * ss - 12 * ss; d.rectangle((x - dick * ss / 2, y1 - lang * ss, x + dick * ss / 2, y1), fill=255)
        d.rectangle((0, oben + (z - 12) * ss, B * ss, oben + (z - 7) * ss), fill=255); d.rectangle((0, oben + 7 * ss, B * ss, oben + 11 * ss), fill=255)
        for g in range(0, 91, 10):
            # Breitengrad: oben und unten 90, an den Seiten 0
            wert = 90 - g if k in (0, 2) else g
            x = g / 90 * B * ss; x = min(max(x, 70 * ss), (B - 70) * ss) if g in (0, 90) else x
            if g in (0, 90): continue
            d.text((x, oben + 72 * ss), str(wert), fill=255, font=zahl, anchor='mm')
    tief = np.asarray(bild.resize((B, H), Image.LANCZOS)).astype(float) / 255
    r = np.random.RandomState(3); fein = np.asarray(Image.fromarray((r.rand(H, B // 32) * 255).astype(np.uint8)).resize((B, H), Image.BICUBIC)).astype(float) / 255 - .5
    grund = np.array([.80, .585, .285]) * (1 + fein[..., None] * .014); dunkel = np.array([.055, .042, .030])
    rand = np.asarray(Image.fromarray((tief * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4))).astype(float) / 255
    f = grund * (1 - .35 * rand[..., None]) * (1 - tief[..., None]) + dunkel * tief[..., None]
    Image.fromarray((srgb(f) * 255).astype(np.uint8)).save(ordner + '/color.jpg', quality=92, subsampling=0)
    rau = np.clip(.24 + fein * .03 + .5 * tief, 0, 1); met = 1 - .85 * tief
    for n, a in (('rough', rau), ('metal', met)):
        g = Image.fromarray((a * 255).astype(np.uint8)).resize((B // 2, H // 2), Image.LANCZOS); Image.merge('RGB', (g, g, g)).save(f'{ordner}/{n}.jpg', quality=90)


def politur():
    """Messing: warme Farbe mit leichten Flecken und feinen Schlieren, kachelt nahtlos."""
    ordner = ZIEL + '/Texturen/messing'; os.makedirs(ordner, exist_ok=True); n = 1024; r = np.random.RandomState(11)
    def wolke(gross, streck=1):
        k = np.fft.fftfreq(n) * n; X, Y = np.meshgrid(k, k * streck); d = np.hypot(X, Y)
        s = np.fft.fft2(r.randn(n, n)) * np.exp(-(d / gross) ** 2) * (d > .5); a = np.real(np.fft.ifft2(s)); return a / a.std()
    fleck, fein, strich = wolke(5), wolke(40), wolke(160, .06)
    ton = 1 + .035 * fleck + .012 * fein + .004 * strich
    f = np.array([.80, .575, .27]) * ton[..., None] * np.stack([np.ones_like(fleck), 1 - .012 * fleck, 1 - .035 * fleck], -1)
    Image.fromarray((srgb(f) * 255).astype(np.uint8)).save(ordner + '/color.jpg', quality=91)
    rau = np.clip(.25 + .035 * fleck + .018 * fein + .010 * strich, .12, .6); g = Image.fromarray((rau * 255).astype(np.uint8)); Image.merge('RGB', (g, g, g)).save(ordner + '/rough.jpg', quality=91)


def srgb(a): return np.clip(np.where(a <= .0031308, a * 12.92, 1.055 * np.maximum(a, 1e-6) ** (1 / 2.4) - .055), 0, 1)


def wolken(h, b, gross, keim, oktaven=4):
    """Weiche Wolken 0 bis 1 ohne Kachel."""
    r = np.random.RandomState(keim); a = np.zeros((h, b))
    for i in range(oktaven):
        n = max(2, int(gross * 2 ** i)); m = max(2, int(n * h / b))
        a += np.asarray(Image.fromarray((r.rand(m + 3, n + 3) * 255).astype(np.uint8)).resize((b, h), Image.BICUBIC)).astype(float) / 255 / 1.8 ** i
    return (a - a.min()) / (a.max() - a.min())


def tupfen(feld, x, y, r, farbe):
    """Weicher Stern an (x, y) mit Radius r."""
    n = int(r * 3) + 2; x0, y0 = int(x) - n, int(y) - n
    if x0 < 0 or y0 < 0 or x0 + 2 * n >= feld.shape[1] or y0 + 2 * n >= feld.shape[0]: return
    Y, X = np.mgrid[y0:y0 + 2 * n, x0:x0 + 2 * n]; d = np.hypot(X - x, Y - y) / r
    feld[y0:y0 + 2 * n, x0:x0 + 2 * n] += (np.exp(-d ** 2 * 1.6) + .10 * np.exp(-d * 1.1))[..., None] * farbe


STERNFARBEN = np.array([[.80, .88, 1.], [1, .97, .92], [1, .86, .66], [.70, .82, 1.]])


def kuppel():
    """Gemalter Himmelsatlas: Nachtblau, goldene Sternbilder und Gradnetz, leuchtende Sterne. Bildmitte = Scheitel, Rand = Horizont, oben im Bild = +Z, rechts = +X."""
    ordner = ZIEL + '/Texturen/kuppel'; os.makedirs(ordner, exist_ok=True); n = 4096; r = np.random.RandomState(21); c = n / 2
    Y, X = np.mgrid[0:n, 0:n]; band = np.exp(-(((X - c) * .5 + (Y - c) * .86 + 420 * np.sin((X - Y) / 900)) / 420) ** 2)
    w = wolken(n, n, 7, 2, 5); grund = np.array([.010, .017, .042])[None, None] * (.75 + .6 * w[..., None]) + band[..., None] * (.25 + w[..., None]) * np.array([.012, .016, .030])
    gold = Image.new('L', (n, n), 0); d = ImageDraw.Draw(gold)
    ort = lambda hoehe, azimut: (c + (90 - hoehe) / 90 * c * .985 * math.sin(math.radians(azimut)), c - (90 - hoehe) / 90 * c * .985 * math.cos(math.radians(azimut)))
    for h in (15, 30, 45, 60, 75): q = (90 - h) / 90 * c * .985; d.ellipse((c - q, c - q, c + q, c + q), outline=60, width=2)
    for a in range(0, 360, 15): d.line([ort(0, a), ort(78, a)], fill=60, width=2)
    hell = []
    # Erfundene Sternbilder: Ketten benachbarter heller Sterne, am Rand dicht, weil man dort hinsieht
    for h0, zahl, versatz in ((9, 15, 4), (20, 13, 15), (33, 11, 2), (48, 8, 20), (66, 4, 0)):
        for i in range(zahl):
            a0 = i * 360 / zahl + versatz + r.uniform(-4, 4); m = r.randint(5, 8); spreiz = 7 / max(.35, math.cos(math.radians(h0)))
            p = [ort(np.clip(h0 + r.uniform(-5, 5), 2, 85), a0 + (k / (m - 1) - .5) * 1.5 * spreiz + r.uniform(-1.4, 1.4)) for k in range(m)]
            for q, t in zip(p, p[1:]): d.line([q, t], fill=170, width=4)
            if m > 5: d.line([p[1], ort(np.clip(h0 + r.choice([-7, 7]), 2, 85), a0 + r.uniform(-4, 4))], fill=170, width=4)
            for q in p: hell.append(q); d.ellipse((q[0] - 12, q[1] - 12, q[0] + 12, q[1] + 12), outline=170, width=3)
    g = np.asarray(gold.filter(ImageFilter.GaussianBlur(1.2))).astype(float)[..., None] / 255
    farbe = grund * (1 - g) + np.array([.46, .29, .095]) * g
    Image.fromarray((srgb(farbe) * 255).astype(np.uint8)).save(ordner + '/color.jpg', quality=88)
    licht = np.zeros((n, n, 3), np.float32)
    for x, y in hell: tupfen(licht, x, y, r.uniform(5, 8), STERNFARBEN[r.randint(4)] * r.uniform(.7, 1.2))
    for _ in range(5200):
        a, q = r.uniform(0, math.tau), math.sqrt(r.uniform(0, 1)) * c * .985; x, y = c + math.cos(a) * q, c + math.sin(a) * q
        if r.rand() > .35 + band[int(y) % n, int(x) % n]: continue
        tupfen(licht, x, y, r.uniform(2.2, 4.5), STERNFARBEN[r.randint(4)] * r.uniform(.15, .8) ** 1.4)
    licht += (band * w ** 2 * .035)[..., None] * np.array([.7, .8, 1.]) + g * np.array([.030, .018, .006])
    Image.fromarray((srgb(licht) * 255).astype(np.uint8)).resize((2048, 2048), Image.LANCZOS).save(ordner + '/leucht.jpg', quality=90)


def spalt():
    """Offener Himmel hinter dem Kuppelspalt: Milchstraße steigt vom Horizont auf."""
    ordner = ZIEL + '/Texturen/spalt'; os.makedirs(ordner, exist_ok=True); b, h = 1024, 4096; r = np.random.RandomState(9)
    Y, X = np.mgrid[0:h, 0:b]; mitte = b * .55 + 190 * np.sin(Y / 760) ; w, w2 = wolken(h, b, 3, 4, 6), wolken(h, b, 4, 8, 6); hoehe = 1 - Y / h
    band = np.exp(-((X - mitte) / (190 + 90 * w)) ** 2); staub = np.exp(-((X - mitte - 40 * (w2 - .5)) / 62) ** 2) * (w2 > .42) * np.clip((w2 - .42) * 4, 0, 1)
    f = (np.array([.012, .024, .060]) * (.7 + .5 * hoehe[..., None]) + np.exp(-hoehe / .10)[..., None] * np.array([.055, .075, .115]) + (band * (.35 + w) * (1 - .75 * staub))[..., None] * np.array([.115, .125, .175])).astype(np.float32)
    for _ in range(4200):
        x, y = r.uniform(0, b), r.uniform(0, h)
        if r.rand() > .3 + band[int(y), int(x)]: continue
        tupfen(f, x, y, r.uniform(1.3, 2.6), STERNFARBEN[r.randint(4)] * r.uniform(.1, .9) ** 1.6)
    for _ in range(60): tupfen(f, r.uniform(0, b), r.uniform(0, h), r.uniform(3.5, 6), STERNFARBEN[r.randint(4)] * r.uniform(.7, 1.4))
    Image.fromarray((srgb(f) * 255).astype(np.uint8)).save(ordner + '/leucht.jpg', quality=90)


def lichtkegel():
    n = 512; Y, X = np.mgrid[0:n, 0:n]; d = np.hypot(X - n / 2 + .5, Y - n / 2 + .5) / (n / 2); t = np.clip((.98 - d) / (.98 - .60), 0, 1); a = (t * t * (3 - 2 * t) * 255).astype(np.uint8)
    Image.fromarray(a).save(ZIEL + '/Texturen/lichtkegel.png')


def umgebung():
    """Rundumbild der Sternwarte für Umgebungslicht und Spiegelungen: großes weiches Licht oben links vorn, kühler Spalt hinten rechts, warme Lampen ringsum."""
    b, h = 1024, 512; Y, X = np.mgrid[0:h, 0:b]; az = ((X + .5) / b - .5) * math.tau; ho = (.5 - (Y + .5) / h) * math.pi
    r = np.stack([np.sin(az) * np.cos(ho), np.sin(ho), np.cos(az) * np.cos(ho)], -1)
    t = np.clip(r[..., 1] * .5 + .5, 0, 1)[..., None]
    f = np.array([.30, .235, .18]) * (1 - t) + np.array([.20, .26, .37]) * t
    def fleck(azimut, hoehe, weit, farbe, hart=3.):
        nonlocal f
        a, e = math.radians(azimut), math.radians(hoehe); q = np.array([math.sin(a) * math.cos(e), math.sin(e), math.cos(a) * math.cos(e)])
        w = np.degrees(np.arccos(np.clip(r @ q, -1, 1))); f = f + np.exp(-(w / weit) ** hart)[..., None] * np.array(farbe)
    fleck(207, 38, 26, (3.4, 3.3, 3.1), 6); fleck(135, 16, 22, (.9, .85, .78), 4); fleck(38, 28, 13, (1.3, 1.9, 3.0), 6)
    for a in range(0, 360, 30): fleck(a + 7.5, 1, 3.2, (9, 5.2, 2.2), 4)
    gewicht = np.sin(np.clip(ho, 0, None)) * np.cos(ho) * (math.pi / h) * (math.tau / b); lux = ((f @ np.array([.2126, .7152, .0722])) * gewicht).sum(); f /= lux
    i = bpy.data.images.new('umgebung', b, h, float_buffer=True, is_data=True); i.pixels.foreach_set(np.dstack([np.flipud(f), np.ones((h, b))]).astype(np.float32).ravel())
    i.file_format = 'HDR'; i.filepath_raw = ZIEL + '/Texturen/sternwarte.hdr'; i.save()


# ---------- Ausgabe ----------

def schreibe(o):
    nur(o); os.makedirs(ZIEL + '/Modelle', exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=f'{ZIEL}/Modelle/{o.name}.fbx', use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
                             bake_space_transform=True, mesh_smooth_type='OFF', use_tspace=False, use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, path_mode='STRIP')


def pruefe(name):
    """Liest die FBX roh wieder ein und meldet Maße in Unity-Achsen, Plätze und beim Würfel die Augen je Seite."""
    from io_scene_fbx import parse_fbx
    w, _ = parse_fbx.parse(f'{ZIEL}/Modelle/{name}.fbx'); geo = [e for t in w.elems if t.id == b'Objects' for e in t.elems if e.id == b'Geometry']
    lcl = [q.props[0] for t in w.elems if t.id == b'Objects' for e in t.elems if e.id == b'Model' for p in e.elems if p.id == b'Properties70' for q in p.elems if b'Lcl' in q.props[0]]
    namen = {e.props[0]: e.props[1].split(b'\x00')[0].decode() for t in w.elems if t.id == b'Objects' for e in t.elems if e.id == b'Material'}
    # Die Nummer eines Platzes folgt aus der Reihenfolge der Verbindungen, nicht aus der Reihenfolge in der Datei
    mats = [namen[e.props[1]] for t in w.elems if t.id == b'Connections' for e in t.elems if e.props[1] in namen]
    assert len(geo) == 1 and not lcl, (name, len(geo), lcl)
    v = next(np.array(e.props[0]).reshape(-1, 3) for e in geo[0].elems if e.id == b'Vertices') * (-1, 1, 1)
    ecken = next(np.array(e.props[0]) for e in geo[0].elems if e.id == b'PolygonVertexIndex'); ecken = np.where(ecken < 0, ~ecken, ecken).reshape(-1, 3)
    platz = next(np.array(q.props[0]) for e in geo[0].elems if e.id == b'LayerElementMaterial' for q in e.elems if q.id == b'Materials')
    if len(platz) == 1: platz = np.repeat(platz, len(ecken))
    print('FBX', name, len(ecken), 'Dreiecke, x', v[:, 0].min().round(3), v[:, 0].max().round(3), ' y', v[:, 1].min().round(3), v[:, 1].max().round(3), ' z', v[:, 2].min().round(3), v[:, 2].max().round(3), {m: int((platz == i).sum()) for i, m in enumerate(mats)}, flush=True)
    if name in KACHEL and name not in ('wuerfel',): assert abs(v[:, 1].min()) < 1e-4 and abs(v[:, 1].max() - HOEHE[name]) < 1e-4, name
    if name == 'wuerfel':
        # Jede Mulde hat genau einen tiefsten Punkt
        k = HOEHE['wuerfel'] / 2; m = v[np.unique(ecken[platz == mats.index('Augen')])]
        for zahl, u in WUERFEL.items():
            t = m @ np.array(u, float); n = int((np.abs(t - (k - .030)) < 1e-4).sum() if zahl else 0)
            assert n == zahl, (zahl, u, n)
        print('   Augen stimmen: +Y 1, +Z 2, +X 3, -X 4, -Z 5, -Y 6')


FARBE = dict(Messing=(.80, .56, .24, 1, .30), Dunkel=(.045, .048, .058, .55, .42), Stein=(.30, .28, .26, 0, .75), Basalt=(.085, .070, .062, 0, .8), Elfenbein=(.72, .65, .52, 0, .45), Augen=(.92, .88, .78, 0, .3), Raummessing=(.80, .56, .24, 1, .26), Raumdunkel=(.03, .032, .04, .2, .35), Holz=(.10, .045, .022, 0, .4), Mond=(.6, .62, .66, .5, .35))
SPIELER = [(.70, .07, .08), (.05, .23, .66), (.04, .42, .20), (.86, .46, .04), (.38, .13, .58), (.10, .11, .13)]
lin = lambda c: tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c)


def stoff(name, spieler=0, bild=None):
    """Vorschau-Material, ungefähr wie in Unity."""
    k = f'{name}_{spieler}' if name == 'Lack' else name + '_v'
    if k in bpy.data.materials: return bpy.data.materials[k]
    m = bpy.data.materials.new(k); m.use_nodes = True; t = m.node_tree; b = t.nodes['Principled BSDF']
    if name in ('Licht', 'Lava', 'Sonne'):
        b.inputs['Emission Color'].default_value = (*{'Licht': (1, .55, .2), 'Lava': (1, .05, .004), 'Sonne': (1, .6, .2)}[name], 1); b.inputs['Emission Strength'].default_value = 2.6 if name == 'Lava' else 5; return m
    c = (*lin(SPIELER[spieler]), 0, .34) if name == 'Lack' else FARBE.get(name, (.5, .5, .5, 0, .5))
    b.inputs['Metallic'].default_value = c[3]; b.inputs['Roughness'].default_value = c[4]
    if name == 'Lack': b.inputs['Coat Weight'].default_value = .5; b.inputs['Coat Roughness'].default_value = .1
    if name == 'Skala':
        x = t.nodes.new('ShaderNodeTexImage'); x.image = bpy.data.images.load(ZIEL + '/Texturen/ring/color.jpg', check_existing=True); b.inputs['Metallic'].default_value = 1; b.inputs['Roughness'].default_value = .3
        t.links.new(x.outputs[0], b.inputs['Base Color']); return m
    if name in ('Augen', 'Mond', 'Holz', 'Pergament') or name.startswith(('Raum', 'Buch')): b.inputs['Base Color'].default_value = (*c[:3], 1); return m
    x = t.nodes.new('ShaderNodeTexImage'); x.image = bpy.data.images.load(ZIEL + '/Texturen/figuren/color.jpg', check_existing=True)
    y = t.nodes.new('ShaderNodeMix'); y.data_type = 'RGBA'; y.blend_type = 'MULTIPLY'; y.inputs[0].default_value = 1; y.inputs[7].default_value = (*c[:3], 1)
    t.links.new(x.outputs[0], y.inputs[6]); t.links.new(y.outputs[2], b.inputs['Base Color'])
    return m


def hole(name, spieler=0):
    vor = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=f'{ZIEL}/Modelle/{name}.fbx'); o = next(q for q in bpy.data.objects if q not in vor)
    for i, m in enumerate(o.data.materials): o.data.materials[i] = stoff(m.name.split('.')[0].split('_')[0], spieler)
    return o


def buehne(breit, hoch, proben, licht=1.):
    s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.samples = proben; s.cycles.use_denoising = True; s.render.resolution_x, s.render.resolution_y = breit, hoch
    s.view_settings.view_transform = 'AgX'; s.view_settings.look = 'AgX - Medium High Contrast'
    s.world = bpy.data.worlds.new('w'); s.world.use_nodes = True; s.world.node_tree.nodes['Background'].inputs[0].default_value = (.35, .42, .55, 1); s.world.node_tree.nodes['Background'].inputs[1].default_value = .35 * licht
    def flaeche(ort, auf, gross, watt, farbe):
        l = bpy.data.lights.new('l', 'AREA'); l.size = gross; l.energy = watt * licht; l.color = farbe; o = bpy.data.objects.new('l', l); o.location = ort
        o.rotation_euler = (Vector(auf) - Vector(ort)).to_track_quat('-Z', 'Y').to_euler(); s.collection.objects.link(o)
    return s, flaeche


def bild_figuren(ziel, welche, proben):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    welche = welche or KACHEL; s, flaeche = buehne(2000, 1000 if len(welche) < 6 else 800, proben)
    flaeche((-1.6, -2.4, 2.6), (0, 0, .1), 1.4, 90, (1, .95, .86)); flaeche((2.6, 2.4, 1.6), (0, 0, .1), 1.2, 60, (.62, .78, 1)); flaeche((.5, -3, .7), (0, 0, .1), 2, 14, (1, 1, 1))
    boden = Figur('boden'); boden.dazu(quader(20, 20, .1), 'x', M((0, 0, -.1))); b = boden.fertig(); m = bpy.data.materials.new('b'); m.use_nodes = True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.055, .085, .10, 1); m.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = .35; b.data.materials[0] = m
    klein = lambda n: .42 if n == 'wuerfel' else 1.  # der Würfel ist in echt so groß wie eine Hauptstadt
    x = [0.]; orte = []
    for n in welche:
        q = hole(n); breite = q.dimensions.x * klein(n); bpy.data.objects.remove(q); orte.append(x[0] + breite / 2); x[0] += breite + .07
    mitte = (x[0] - .07) / 2
    for reihe, sp in ((0, 0), (1, 1)):
        for n, a in zip(welche, orte):
            o = hole(n, sp); o.scale = (klein(n),) * 3; o.location = (a - mitte, reihe * .50, .0 if n != 'wuerfel' else HOEHE['wuerfel'] / 2 * klein(n)); o.rotation_euler[2] = math.radians(24 if n not in ('wuerfel',) else 32)
            if n == 'flugzeug': o.location.z = .12
    k = bpy.data.objects.new('k', bpy.data.cameras.new('k')); s.collection.objects.link(k); s.camera = k; k.data.lens = 70 if len(welche) < 6 else 78
    weit = (x[0] + (.3 if len(welche) < 6 else .9)) * 70 / 36; k.location = (0, -weit * .92, weit * .40 + .1); k.rotation_euler = (Vector((0, .28, .12)) - k.location).to_track_quat('-Z', 'Y').to_euler()
    s.render.image_settings.file_format = 'JPEG'; s.render.image_settings.quality = 92; s.render.filepath = ziel; bpy.ops.render.render(write_still=True)


def main():
    a = sys.argv[1:]
    if '--bild' in a:
        w = a[a.index('--nur') + 1].split(',') if '--nur' in a else None
        return bild_figuren(a[a.index('--bild') + 1], w, int(a[a.index('--proben') + 1]) if '--proben' in a else 48)
    import addon_utils
    for m in ('io_scene_fbx', 'io_scene_gltf2'): addon_utils.enable(m)
    alle = [*KACHEL, *RAUM]; welche = [x for x in alle if x in a] or alle
    if any(x in KACHEL for x in welche) and not os.path.exists(ROH): welche = [x for x in alle if x in KACHEL or x in welche]  # sonst fehlten die anderen Kacheln im Bild
    if not a: [q() for q in (kuppel, spalt, lichtkegel, umgebung)]
    skala(); politur(); figuren = []
    for n in welche:
        o = globals()[n](); assert o.name == n, o.name; glaetten(o, 30 if n == 'wuerfel' else 60 if n in ('soldat', 'vulkan') else 52)
        if n in KACHEL: ausrollen(o, KACHEL.index(n)); figuren.append(o)
        print('NETZ', n, len(o.data.polygons), flush=True)
    if figuren: malen(figuren)
    for n in welche: schreibe(bpy.data.objects[n])
    for n in welche: pruefe(n)


if __name__ == '__main__': bpy.ops.wm.read_factory_settings(use_empty=True); main()
