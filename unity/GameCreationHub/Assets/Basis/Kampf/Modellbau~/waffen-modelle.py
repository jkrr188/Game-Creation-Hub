"""Baut Ego-Waffen neu: waffen-modelle.py <gewehr pistole mp … | alle> [--netze]
Alle: gewehr pistole mp schrotflinte scharfschuetze mg dmr raketenwerfer granate → Modelle/netze/ + netze.json
Aus den Vorlagen in quellen.json (CC-BY), was wohin kommt, steht in waffen-modelle-liste.py. --netze lässt die Bilder, wie sie sind (Sekunden).
Die Bilder der gemeinsamen Teile (ar_*, rotpunkt) entstehen mit „gewehr“ oder „alle“.

Jede Waffe wird so gedreht und verschoben, dass Abzug und Griff dort sitzen, wo unsere Hand sie erwartet
(Ursprung = Griff der Schusshand, vorn = +Z, Meter). Animationen und fremde Hände fallen weg, unsere Bewegung bleibt.
Teile der alten, gerechneten Waffe (Laser, Bremse, Klappvisier …) bleiben erhalten, wo sie unter „alt“ stehen.
Schriften, Seriennummern und Firmenzeichen werden in Farbe, Normalen und Maske übermalt."""
import glob
import gzip
import io
import json
import os
import re
import struct
import sys

import numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation, distance_transform_edt, gaussian_filter
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

HIER = os.path.dirname(os.path.abspath(__file__))
KAMPF = os.path.join(HIER, '../Modelle')
ZIEL = os.path.join(KAMPF, 'netze')
LAGER = os.environ.get('MODELL_LAGER') or os.path.expanduser('~/.cache/game-creation-hub/basis-kampf')
QUELLE = {os.path.basename(f)[:-4]: f for f in glob.glob(LAGER + '/*.glb')}
ALT = json.load(open(os.path.join(KAMPF, 'waffen.json')))
ROH = gzip.decompress(open(os.path.join(KAMPF, 'waffen.bytes'), 'rb').read())
ALTW = {w['id']: w for w in ALT['waffen']}

# Achsen der Datei → Unity (rechts, oben, vorn)
VORN_MINUS_Z = np.diag([1., 1, -1])
VORN_PLUS_Z = np.diag([-1., 1, 1])
VORN_PLUS_X = np.array([[0., 0, 1], [0, 1, 0], [1, 0, 0]])


# ---------- GLB lesen und schreiben ----------
class Glb:
    def __init__(self, name):
        b = self.b = open(QUELLE[name], 'rb').read()
        n = struct.unpack('<I', b[12:16])[0]
        self.j = json.loads(b[20:20 + n])
        self.o = 28 + n
        self.teile = {}
        for r in self.j['scenes'][self.j.get('scene', 0)]['nodes']:
            self.geh(r, np.eye(4))

    def lies(self, i):
        a = self.j['accessors'][i]
        v = self.j['bufferViews'][a['bufferView']]
        k = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]
        d = np.dtype({5126: '<f4', 5125: '<u4', 5123: '<u2', 5121: 'u1'}[a['componentType']])
        g = k * d.itemsize
        s = v.get('byteStride') or g
        p = self.o + v.get('byteOffset', 0) + a.get('byteOffset', 0)
        roh = np.frombuffer(self.b, 'u1', s * (a['count'] - 1) + g, p)
        return np.lib.stride_tricks.as_strided(roh, (a['count'], g), (s, 1)).copy().view(d).reshape(-1, k)

    def geh(self, i, M):
        k = self.j['nodes'][i]
        if 'matrix' in k:
            L = np.array(k['matrix'], float).reshape(4, 4).T
        else:
            x, y, z, w = k.get('rotation', [0, 0, 0, 1])
            R = np.array([
                [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)],
            ])
            L = np.eye(4)
            L[:3, :3] = R * np.array(k.get('scale', [1, 1, 1]))
            L[:3, 3] = k.get('translation', [0, 0, 0])
        M = M @ L
        if 'mesh' in k:
            for p in self.j['meshes'][k['mesh']]['primitives']:
                a = p['attributes']
                P, N, U = (self.lies(a[n]).astype(float) for n in ('POSITION', 'NORMAL', 'TEXCOORD_0'))
                I = self.lies(p['indices']).astype(int).reshape(-1, 3)
                P = P @ M[:3, :3].T + M[:3, 3]
                N = N @ np.linalg.inv(M[:3, :3])
                if np.linalg.det(M[:3, :3]) < 0:
                    I = I[:, ::-1]
                self.teile[k['name']] = (P, N, U, I, p['material'])
        for c in k.get('children', []):
            self.geh(c, M)

    def bild(self, mat, art):
        m = self.j['materials'][mat]
        p = m.get('pbrMetallicRoughness', {})
        t = {'farbe': p.get('baseColorTexture'), 'mr': p.get('metallicRoughnessTexture'), 'normal': m.get('normalTexture'), 'ao': m.get('occlusionTexture')}[art]
        if t is None:
            return None
        v = self.j['bufferViews'][self.j['images'][self.j['textures'][t['index']]['source']]['bufferView']]
        o = self.o + v.get('byteOffset', 0)
        return np.asarray(Image.open(io.BytesIO(self.b[o:o + v['byteLength']])).convert('RGB')).astype(float)


def schreibe(pfad, netze):
    """netze: [(name, stoff, P, N, U, I)] in Unity-Achsen. Glb.cs spiegelt beim Lesen über X zurück"""
    j = {'asset': {'version': '2.0'}, 'scene': 0, 'scenes': [{'nodes': []}], 'nodes': [], 'meshes': [], 'accessors': [], 'bufferViews': [], 'materials': []}
    bin_ = bytearray()
    stoffe = []

    def ablage(a, typ, ct, grenzen=False):
        j['bufferViews'].append({'buffer': 0, 'byteOffset': len(bin_), 'byteLength': a.nbytes})
        x = {'bufferView': len(j['bufferViews']) - 1, 'componentType': ct, 'count': len(a), 'type': typ}
        if grenzen:
            x.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        j['accessors'].append(x)
        bin_.extend(a.tobytes())
        bin_.extend(b'\0' * (-len(bin_) % 4))
        return len(j['accessors']) - 1

    for name, stoff, P, N, U, I in netze:
        if stoff not in stoffe:
            stoffe.append(stoff)
            j['materials'].append({'name': stoff})
        # gleiche Ecken zusammenlegen
        N = N / (np.linalg.norm(N, axis=1, keepdims=True) + 1e-12)
        e = np.concatenate([P * [-1, 1, 1], N * [-1, 1, 1], U], 1)[I[:, ::-1].ravel()]
        _, eins, zu = np.unique(np.round(e * np.array([2e5] * 3 + [500] * 3 + [2e4] * 2)).astype(np.int64), axis=0, return_index=True, return_inverse=True)
        e = e[eins].astype('<f4')
        I = zu.reshape(-1, 3)
        I = I[(I[:, 0] != I[:, 1]) & (I[:, 1] != I[:, 2]) & (I[:, 0] != I[:, 2])]
        klein = len(e) < 65535
        p = {
            'attributes': {'POSITION': ablage(e[:, :3].copy(), 'VEC3', 5126, True), 'NORMAL': ablage(e[:, 3:6].copy(), 'VEC3', 5126), 'TEXCOORD_0': ablage(e[:, 6:].copy(), 'VEC2', 5126)},
            'indices': ablage(I.astype('<u2' if klein else '<u4').ravel(), 'SCALAR', 5123 if klein else 5125), 'material': stoffe.index(stoff),
        }
        j['meshes'].append({'name': name, 'primitives': [p]})
        j['nodes'].append({'name': name, 'mesh': len(j['meshes']) - 1})
        j['scenes'][0]['nodes'].append(len(j['nodes']) - 1)
    j['buffers'] = [{'byteLength': len(bin_)}]
    t = json.dumps(j, separators=(',', ':')).encode()
    t += b' ' * (-len(t) % 4)
    with open(pfad, 'wb') as f:
        f.write(struct.pack('<III', 0x46546C67, 2, 28 + len(t) + len(bin_)))
        f.write(struct.pack('<II', len(t), 0x4E4F534A) + t)
        f.write(struct.pack('<II', len(bin_), 0x004E4942) + bin_)


# ---------- Bilder ----------
def uebermale(a, maske):
    """Füllt die Maske mit den nächsten Punkten vom Rand und etwas Weichheit: Schrift weg, Körnung bleibt ungefähr"""
    if not maske.any():
        return a
    ix = distance_transform_edt(maske, return_distances=False, return_indices=True)
    f = a[ix[0], ix[1]]
    f = np.stack([gaussian_filter(f[..., k], 5) for k in range(3)], -1)
    r = np.random.default_rng(3).normal(0, 2.5, a.shape[:2])[..., None]
    w = gaussian_filter(maske.astype(float), 1.2)[..., None]
    w = np.where(maske[..., None], 1, w * 0)
    return a * (1 - w) + (f + r) * w


def rechteck(a, liste):
    m = np.zeros(a.shape[:2], bool)
    h, b = m.shape
    for x0, y0, x1, y1 in liste:
        m[int(y0 * h):int(y1 * h) + 1, int(x0 * b):int(x1 * b) + 1] = True
    return m


def groesse(a, n):
    im = Image.fromarray(np.clip(a, 0, 255).astype('u1'))
    return im if max(im.size) <= n else im.resize((n * im.width // max(im.size), n * im.height // max(im.size)), Image.LANCZOS)


def satz(name, glb, mat, farbe=2048, normal=2048, orm=1024, weg=(), schrift=None, wandel=None, rechne=False, guete=88):
    """Schreibt <name>_{farbe,normal,orm}.jpg. weg = Rechtecke (0…1) mit Schrift, schrift = Funktion Farbe → Maske"""
    if not BILDER:  # nur Formen und Griffe, Bilder bleiben
        return
    f = glb.bild(mat, 'farbe')
    n, mr, ao = (glb.bild(mat, k) for k in ('normal', 'mr', 'ao'))
    m = schrift(f) if schrift else None

    def sauber(a):
        q = rechteck(a, weg)
        if m is not None:
            q |= np.asarray(Image.fromarray(m).resize((a.shape[1], a.shape[0])))
        return uebermale(a, q)

    f = sauber(f)
    if rechne:  # kein PBR in der Vorlage: Metall aus der Sättigung, Relief aus der Helligkeit
        l = f.mean(-1)
        s = (f.max(-1) - f.min(-1)) / (f.max(-1) + 6)
        metall = np.clip((.30 - s) / .12, 0, 1) * (l > 14)
        h = gaussian_filter(l, .7) - gaussian_filter(l, 9)
        gy, gx = np.gradient(np.clip(h, -30, 30) * .035)
        k = 1 / np.sqrt(gx * gx + gy * gy + 1)
        n = np.stack([(-gx * k * .5 + .5) * 255, (gy * k * .5 + .5) * 255, (k * .5 + .5) * 255], -1)
        rau = 168 - 28 * metall - np.clip(h, -20, 20) * .8
        mr = np.stack([rau * 0 + 255, rau, metall * 110], -1)
        f = f * .82  # die Vorlage hat Licht mit eingemalt
    else:
        n, mr = sauber(n), sauber(mr)
    if ao is not None:
        ao = np.asarray(groesse(ao, max(mr.shape))).astype(float)
        mr = mr.copy()
        mr[..., 0] = ao[..., 0] if ao.shape == mr.shape else 255
    elif not rechne:
        mr = mr.copy()
        mr[..., 0] = 255
    if wandel:
        f, mr = wandel(f, mr)
    for art, a, g in (('farbe', f, farbe), ('normal', n, normal), ('orm', mr, orm)):
        groesse(a, g).save(os.path.join(ZIEL, f'{name}_{art}.jpg'), quality=guete, subsampling=0 if art != 'farbe' else 2, optimize=True)


# ---------- Waffen zusammensetzen ----------
aus = {'stoffe': {}, 'waffen': {}, 'geschosse': {}}


def stoff(name, bild=None, **mehr):
    aus['stoffe'][name] = {'bild': bild or name, **mehr}
    return name


def stuecke(P, I):
    """Zusammenhängende Stücke eines Netzes (Ecken an gleicher Stelle zählen als verbunden)"""
    _, k = np.unique(np.round(P * 1e5).astype(np.int64), axis=0, return_inverse=True)
    k = k.ravel()
    a = k[I]
    n = k.max() + 1
    g = coo_matrix((np.ones(len(a) * 2), (np.r_[a[:, 0], a[:, 1]], np.r_[a[:, 1], a[:, 2]])), (n, n))
    return connected_components(g, directed=False)[1][a[:, 0]]


def scheibe(mitte, r, n=24):
    w = np.linspace(0, 2 * np.pi, n, endpoint=False)
    P = np.r_[[[0, 0, 0]], np.stack([np.cos(w) * r[0], np.sin(w) * r[1], w * 0], -1)] + mitte
    I = np.array([[0, 1 + (i + 1) % n, 1 + i] for i in range(n)])
    return P, np.tile([0., 0, -1], (n + 1, 1)), np.c_[np.r_[0, np.cos(w)], np.r_[0, np.sin(w)]] * .5 + .5, I


class Waffe:
    def __init__(self, id, achsen, mass=1., ort=(0, 0, 0)):
        self.id, self.A, self.mass, self.ort = id, achsen, mass, np.array(ort, float)
        self.w = json.loads(json.dumps({k: v for k, v in ALTW[id].items() if k != 'netze'}))
        self.netze, self.teile, self.alte = [], {}, []

    def leg(self, n, stoff_, gruppe='base', an='', ohne='', A=None, mass=None, ort=None, nur=None, form=None):
        """n = Teil der Datei (P,N,U,I,…). nur = Auswahl der Dreiecke, form = Punkte nachträglich verschieben (Waffenlage)"""
        P, N, U, I = n[:4]
        A = self.A if A is None else A
        P = P @ A.T * (self.mass if mass is None else mass) + (self.ort if ort is None else np.array(ort, float))
        N = N @ A.T
        if np.linalg.det(A) < 0:
            I = I[:, ::-1]  # Unity ist linkshändig und zählt vorn im Uhrzeigersinn
        if nur is not None:
            I = I[nur(P, I)]
        if form is not None:
            P = form(P.copy())
        name = f'{gruppe}{"_" + an if an else ""}_{len(self.netze)}'
        self.netze.append((name, stoff_, P, N, U, I))
        self.teile[name] = {'gruppe': gruppe, 'an': an, 'ohne': ohne}
        b = P[np.unique(I)]
        return b.min(0), b.max(0)

    def glas(self, mitte, r, an, gruppe='base'):
        name = f'scheibe_{len(self.netze)}'
        self.netze.append((name, 'scheibe', *scheibe(np.array(mitte, float), r)))
        self.teile[name] = {'gruppe': gruppe, 'an': an, 'ohne': ''}

    def alt(self, an='', ohne='', ort=(0, 0, 0), lang=1., stoffe=None, gruppe=None):
        """Altes Teil behalten. ohne = Kennung des alten Teils (bei welchen Aufsätzen es fehlt)"""
        self.alte.append({'an': an, 'ohne': ohne, 'ort': [round(float(x), 5) for x in ort], 'lang': lang, 'stoffe': stoffe, 'gruppe': gruppe})

    def ausschnitt(self, an, ohne, von, bis, ort=(0, 0, 0)):
        """Stück eines alten Teils (nach Länge geschnitten) an neuer Stelle. Stoff „alt:<name>“"""
        for n in ALTW[self.id]['netze']:
            if n['an'] != an or n['ohne'] != ohne:
                continue
            e = n['ecken']
            P, N = np.frombuffer(ROH, '<f4', e * 3, n['ort']).reshape(-1, 3), np.frombuffer(ROH, 'i1', e * 3, n['normale']).reshape(-1, 3)
            U, I = np.frombuffer(ROH, '<f4', e * 2, n['uv']).reshape(-1, 2), np.frombuffer(ROH, '<u2', n['dreiecke'] * 3, n['index']).reshape(-1, 3)
            z = P[I][..., 2].mean(1)
            I = I[(z > von) & (z < bis)].astype(int)
            if not len(I):
                continue
            name = f'alt_{len(self.netze)}'
            self.netze.append((name, 'alt:' + n['stoff'], P + np.array(ort, float), N / 127., U, I))
            self.teile[name] = {'gruppe': n['gruppe'], 'an': an, 'ohne': ohne}

    # Griffe verschieben (und drehen, Grad um die Achsen der Waffe). Abgeleitete Griffe gehen mit
    MIT = {'links': ('aus', 'hoch', 'vor'), 'mag': ('unter',), 'spann': ('zug',), 'lade': ('vorlade',)}

    def griff(self, name, dx=0, dy=0, dz=0, dreh=(0, 0, 0), haltung=None, von=None, listen=None):
        for g in listen if listen is not None else [self.w['griffe']] + [a['griffe'] for a in self.w['aufsaetze']]:
            if von and name not in g:
                g[name] = json.loads(json.dumps(g.get(von) or self.w['griffe'][von]))
            for n in (name, *(self.MIT.get(name, ()) if not von else ())):
                if n not in g:
                    continue
                g[n]['ort'] = [round(a + b, 6) for a, b in zip(g[n]['ort'], (dx, dy, dz))]
                if any(dreh):
                    g[n]['dreh'] = [round(float(x), 6) for x in mal(euler(*dreh), g[n]['dreh'])]
                if haltung and n == name:
                    g[n]['haltung'] = haltung

    def drehe(self, name, winkel, um=(0, 0, 0)):
        """Griff um einen Punkt der Waffe drehen (Grad)"""
        q = euler(*winkel)
        for g in [self.w['griffe']] + [a['griffe'] for a in self.w['aufsaetze']]:
            v = [*(np.array(g[name]['ort']) - um), 0]
            v = mal(mal(q, v), [-q[0], -q[1], -q[2], q[3]])[:3]
            g[name]['ort'] = [round(float(x), 6) for x in np.array(v) + um]
            g[name]['dreh'] = [round(float(x), 6) for x in mal(q, g[name]['dreh'])]

    def anker(self, **k):
        """Für alle Fassungen gleich; Optik und Mündung der Aufsätze setzt aufsatz()"""
        for a in [self.w['anker']] + [x['anker'] for x in self.w['aufsaetze']]:
            for n, v in k.items():
                a[n] = [round(float(x), 5) for x in v] if hasattr(v, '__len__') else round(float(v), 5)

    def aufsatz(self, id, **k):
        a = next(x for x in self.w['aufsaetze'] if x['id'] == id)['anker']
        for n, v in k.items():
            a[n] = [round(float(x), 5) for x in v] if hasattr(v, '__len__') else round(float(v), 5)

    def fertig(self):
        schreibe(os.path.join(ZIEL, self.id + '.glb'), buendeln(self))
        gruppen = {t['gruppe'] for t in self.teile.values()}
        for n in ALTW[self.id]['netze']:
            for a in self.alte:
                if n['an'] == a['an'] and n['ohne'] == a['ohne'] and (not a['stoffe'] or n['stoff'] in a['stoffe']) and (not a['gruppe'] or n['gruppe'] == a['gruppe']):
                    gruppen.add(n['gruppe'])
        aus['waffen'][self.id] = {**self.w, 'gruppen': sorted(gruppen), 'teile': self.teile, 'alt': self.alte}
        d = sum(len(n[5]) for n in self.netze)
        print(f'{self.id:15} Dreiecke {d}, Netze {len(self.teile)}')


def buendeln(w):
    """Ein Netz je Gruppe, Aufsatz und Stoff"""
    je = {}
    for name, st, P, N, U, I in w.netze:
        t = w.teile[name]
        je.setdefault((t['gruppe'], t['an'], t['ohne'], st), []).append((P, N, U, I))
    w.teile = {}
    l = []
    for (g, an, ohne, st), n in je.items():
        name = f'{g}_{len(l)}'
        o = np.cumsum([0] + [len(x[0]) for x in n])
        l.append((name, st, *(np.concatenate([x[k] for x in n]) for k in range(3)), np.concatenate([x[3] + a for x, a in zip(n, o)])))
        w.teile[name] = {'gruppe': g, 'an': an, 'ohne': ohne}
    return l


def euler(x, y, z):
    """Unity-Winkel (Grad) → Quaternion: erst z, dann x, dann y"""
    def a(g, k):
        q = [0, 0, 0, np.cos(np.radians(g) / 2)]
        q[k] = np.sin(np.radians(g) / 2)
        return q
    return mal(mal(a(y, 1), a(x, 0)), a(z, 2))


def mal(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return [aw * bx + ax * bw + ay * bz - az * by, aw * by + ay * bw + az * bx - ax * bz, aw * bz + az * bw + ax * by - ay * bx, aw * bw - ax * bx - ay * by - az * bz]


def laenger(unter, um):
    """Zieht alles unterhalb einer Höhe nach unten (verlängertes Magazin). um = (x, y, z)"""
    def f(P):
        k = np.clip((unter - P[:, 1]) / .012, 0, 1)[:, None]
        return P + k * np.array(um)
    return f


os.makedirs(ZIEL, exist_ok=True)
# Die Liste hat je Waffe einen Abschnitt „# ---------- Name“; der erste (gemeinsame Aufsätze) läuft immer
kopf, *liste = re.split(r'(?m)^(?=# -{10} )', open(os.path.join(HIER, 'waffen-modelle-liste.py')).read())
liste = {re.search(r"w = Waffe\('(\w+)'", x)[1] if i else '': x for i, x in enumerate(liste)}
wahl = [a for a in sys.argv[1:] if not a.startswith('--')]
if not wahl or set(wahl) - {*liste, 'alle'}:
    sys.exit('Welche Waffe? ' + ' '.join(list(liste)[1:]) + ' oder alle')
for name, text in liste.items():
    BILDER = '--netze' not in sys.argv and ('alle' in wahl or name in wahl or not name and 'gewehr' in wahl)
    if not name or name in wahl or 'alle' in wahl:
        exec(text)

# nur die gebauten Waffen austauschen, der Rest der Datei bleibt
datei = os.path.join(KAMPF, 'netze.json')
alt = json.load(open(datei)) if 'alle' not in wahl and os.path.exists(datei) else {k: {} for k in aus}
for k, v in aus.items():
    alt[k].update(v)
json.dump(alt, open(datei, 'w'), ensure_ascii=False, indent=1)
print('zusammen %.1f MB' % (sum(os.path.getsize(f) for f in glob.glob(ZIEL + '/*') if not f.endswith('.meta')) / 1e6))
