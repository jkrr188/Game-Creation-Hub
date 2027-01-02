"""Modul: Vorlagen lesen, Körperbau, GLB schreiben
Achsen wie glTF: Meter, X = links der Figur, Y = oben, Z = Blick."""
import json
import os
import struct
import zipfile
from pathlib import Path
import numpy as np

HIER = Path(__file__).resolve().parent
LAGER = Path(os.environ.get('MODELL_LAGER', Path.home() / '.cache/game-creation-hub/basis-figuren'))  # was quellen.json lädt
ART = dict(Float32Array='<f4', Uint32Array='<u4', Uint16Array='<u2', Int16Array='<i2', Uint8Array='u1')


def vorlage(name):
    """Datei aus daten.zip (Soldaten, Mara, Infizierte) oder zivil.zip (Publikum), gepackt von daten.py"""
    for p in (HIER / 'daten.zip', HIER / 'zivil.zip', LAGER / 'zivil.zip'):
        if p.exists():
            with zipfile.ZipFile(p) as z:
                if name in z.namelist():
                    return z.read(name)
    raise SystemExit(f'Vorlage fehlt: {name}. Die Vorlagen der Zivilisten (zivil.zip) liegen nicht im Repo, siehe VERTRAG.md. '
                     'Ohne sie lassen sich nur die fertigen Dateien ändern.')


def pack(datei):
    """Ein Datenpaket: Kennung, Länge, JSON und die Zahlenfelder"""
    b = vorlage(datei)
    n = struct.unpack('<I', b[4:8])[0]
    kopf, d = json.loads(b[8:8 + n]), b[8 + n:]
    return kopf['meta'], {a['name']: np.frombuffer(d, ART[a['type']], a['length'], a['offset']) for a in kopf['arrays']}


META, BASIS = pack('base.pack')
ZMETA, ZIELE = pack('targets.pack')


def ziel(name):
    """Verschiebungen eines Formziels: Eckennummern und Vektoren (Dezimeter)"""
    a, n, skala = ZMETA['targets'][name]
    idx = np.cumsum(ZIELE['idx'][a:a + n].astype(np.int64))
    teile = []
    for k in 'xyz':
        w = ZIELE[k + 'lo'][a:a + n].astype(np.int64) | (ZIELE[k + 'hi'][a:a + n].astype(np.int64) << 8)
        teile.append((np.cumsum(w) & 65535).astype(np.uint16).view(np.int16).astype(np.float64) * skala)
    return idx, np.stack(teile, 1)


def form(muskel, gewicht, herkunft='caucasian', alter=0.0, mehr=None, art='male'):
    """Körper, art = male oder female. muskel und gewicht 0…1 (0,5 = Durchschnitt), alter 0 = jung … 1 = alt"""
    p = BASIS['positions'].reshape(-1, 3).astype(np.float64).copy()

    def dazu(name, k):
        if k > 1e-4 and name in ZMETA['targets']:
            i, d = ziel(name)
            np.add.at(p, i, d * k)

    def drei(w, namen):
        return [(namen[0], max(0, 1 - 2 * w)), (namen[1], 1 - abs(2 * w - 1)), (namen[2], max(0, 2 * w - 1))]
    for a, ka in (('young', 1 - alter), ('old', alter)):
        dazu(f'macrodetails/{herkunft}-{art}-{a}', ka)
        for m, km in drei(muskel, ('minmuscle', 'averagemuscle', 'maxmuscle')):
            for g, kg in drei(gewicht, ('minweight', 'averageweight', 'maxweight')):
                dazu(f'macrodetails/universal-{art}-{a}-{m}-{g}', ka * km * kg)
                dazu(f'macrodetails/proportions/{art}-{a}-{m}-{g}-idealproportions', ka * km * kg * 0.35)
    for name, k in (mehr or {}).items():
        dazu(name, k)
    return p


def gewichte():
    """Je Ecke des Grundkörpers bis zu vier Knochen (MakeHuman-Nummern) und Anteile, als dichte Matrix"""
    off, b, w = BASIS['wOff'], BASIS['wBone'], BASIS['wVal']
    n = META['vertexCount']
    g = np.zeros((n, len(META['bones'])))
    np.add.at(g, (np.repeat(np.arange(n), np.diff(off.astype(np.int64))), b), w)
    return g / np.maximum(g.sum(1, keepdims=True), 1e-9)


KNOCHEN = {b['name']: i for i, b in enumerate(META['bones'])}


def gelenk(p, name):
    return p[META['joints'][name]].mean(0)


def kleide(p, datei):
    """Kleidungsstück auf den geformten Körper legen: Orte, Flächen (Vierecke), UV je Flächenecke, Bezug für die Gewichte"""
    m, a = pack(datei)
    ref, w = a['refs'].reshape(-1, 3).astype(int), a['weights'].reshape(-1, 3).astype(float)
    skala = np.array([abs(p[i][k] - p[j][k]) / d for k, (i, j, d) in enumerate(m['scale'])])
    # Reihenfolge im Paket: x, y, z
    v = (p[ref] * w[..., None]).sum(1) + a['offsets'].reshape(-1, 3) * skala
    return dict(v=v, ref=ref, w=w, viereck=a['faceVerts'].reshape(-1, 4).astype(int), fuv=a['faceUVs'].reshape(-1, 4).astype(int),
                uv=a['uvs'].reshape(-1, 2).astype(float), weg=a['deleteVerts'].astype(int), meta=m)


def normalen(v, dreiecke):
    a, b, c = v[dreiecke[:, 0]], v[dreiecke[:, 1]], v[dreiecke[:, 2]]
    f = np.cross(b - a, c - a)
    n = np.zeros_like(v)
    for k in range(3):
        np.add.at(n, dreiecke[:, k], f)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


# ---------- GLB ----------
class Glb:
    """Kleiner GLB-Schreiber: Knoten, Knochen, Netze, Materialien ohne Bilder (die Bilder liegen als Dateien daneben)"""
    def __init__(self):
        self.b = bytearray()
        self.j = dict(asset=dict(version='2.0', generator='Basis/Figuren/Modellbau~'), scene=0, scenes=[dict(nodes=[])],
                      nodes=[], meshes=[], accessors=[], bufferViews=[], materials=[], skins=[])

    def feld(self, a, typ, grenzen=False, ziel=None):
        a = np.ascontiguousarray(a)
        while len(self.b) % 4:
            self.b.append(0)
        ct = {'f4': 5126, 'u2': 5123, 'u4': 5125, 'u1': 5121}[a.dtype.str[1:]]
        bv = dict(buffer=0, byteOffset=len(self.b), byteLength=a.nbytes)
        if ziel:
            bv['target'] = ziel
        self.j['bufferViews'].append(bv)
        self.b += a.tobytes()
        ac = dict(bufferView=len(self.j['bufferViews']) - 1, componentType=ct, count=len(a), type=typ)
        if grenzen:
            ac['min'], ac['max'] = a.min(0).tolist(), a.max(0).tolist()
        self.j['accessors'].append(ac)
        return len(self.j['accessors']) - 1

    def material(self, name, farbe=(1, 1, 1, 1)):
        for i, m in enumerate(self.j['materials']):
            if m['name'] == name:
                return i
        m = dict(name=name, pbrMetallicRoughness=dict(baseColorFactor=list(farbe), metallicFactor=0, roughnessFactor=.6))
        if farbe[3] < 1:
            m['alphaMode'] = 'BLEND'
        self.j['materials'].append(m)
        return len(self.j['materials']) - 1

    def knoten(self, name, eltern=None, ort=None, **rest):
        k = dict(name=name, **rest)
        if ort is not None:
            k['translation'] = [float(x) for x in ort]
        self.j['nodes'].append(k)
        i = len(self.j['nodes']) - 1
        if eltern is None:
            self.j['scenes'][0]['nodes'].append(i)
        else:
            self.j['nodes'][eltern].setdefault('children', []).append(i)
        return i

    def schreibe(self, pfad):
        if not self.j['skins']:
            del self.j['skins']
        self.j['buffers'] = [dict(byteLength=len(self.b))]
        t = json.dumps(self.j, separators=(',', ':')).encode()
        t += b' ' * (-len(t) % 4)
        self.b += b'\0' * (-len(self.b) % 4)
        with open(pfad, 'wb') as f:
            f.write(struct.pack('<III', 0x46546C67, 2, 28 + len(t) + len(self.b)))
            f.write(struct.pack('<II', len(t), 0x4E4F534A) + t)
            f.write(struct.pack('<II', len(self.b), 0x004E4942) + self.b)
