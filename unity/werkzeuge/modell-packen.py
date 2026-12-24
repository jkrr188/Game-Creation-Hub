#!/usr/bin/env python3
"""Macht aus einem Sketchfab-Download (glTF-ZIP oder GLB) ein handliches GLB für Unity und schreibt herkunft.json.
Texturen höchstens 2K und als JPG (PNG nur bei Durchsicht), Spekular/Glanz wird zu Metall/Rauheit, „Object_7“ bekommt einen sprechenden Namen.
Aufruf: python3 unity/werkzeuge/modell-packen.py <quelle.zip|glb> <angaben.json> <gruppe>/<name> [--mb 15] [--ohne 'regex'] [--max 2048]
angaben.json: { titel, autor, lizenz, link }"""
import argparse, io, json, re, struct, zipfile, pathlib
import numpy as np
from PIL import Image
Image.MAX_IMAGE_PIXELS = 200_000_000
MODELLE = pathlib.Path(__file__).resolve().parents[1] / 'GameCreationHub/Assets/Basis/Modelle'
a = argparse.ArgumentParser(); a.add_argument('quelle'); a.add_argument('angaben'); a.add_argument('ziel'); a.add_argument('--mb', type=float, default=15); a.add_argument('--max', type=int, default=2048); a.add_argument('--ohne', default=''); a.add_argument('--notiz', default=''); a.add_argument('--laenge', type=float, default=0, help='längste Seite in echten Metern'); a.add_argument('--klein', default='', help='regex=faktor: Netzpunkte dieser Teile skalieren (falsche Einheit im Original)'); a.add_argument('--messteil', default='', help='regex: nur diese Teile messen'); a = a.parse_args()

# ---- lesen (ZIP nur im Speicher, nichts wird entpackt) ----
if a.quelle.endswith('.zip'):
    z = zipfile.ZipFile(a.quelle); wurzel = next(n for n in z.namelist() if n.endswith('.gltf')); ort = wurzel.rpartition('/')[0]; g = json.loads(z.read(wurzel)); datei = lambda u: z.read((ort + '/' if ort else '') + u.replace('%20', ' '))
    puffer = [datei(b['uri']) for b in g.get('buffers', [])]
else:
    b = open(a.quelle, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; g = json.loads(b[20:20 + n]); puffer = [b[28 + n:]]; datei = None
def sicht(i): v = g['bufferViews'][i]; o = v.get('byteOffset', 0); return puffer[v['buffer']][o:o + v['byteLength']]
def bild(i): x = g['images'][i]; return Image.open(io.BytesIO(sicht(x['bufferView']) if 'bufferView' in x else datei(x['uri'])))

# ---- Teile weglassen (Boden, Podest, doppelte Varianten) ----
mats = g.get('materials', []); namen = [m.get('name', '') for m in mats]
eltern = {c: i for i, x in enumerate(g['nodes']) for c in x.get('children', [])}
def kette(i):
    r = []
    while i is not None: r.append(g['nodes'][i].get('name', '')); i = eltern.get(i)
    return r
def name(i):
    x = g['nodes'][i]; n = x.get('name', '')
    if re.fullmatch(r'(Object|mesh|defaultMaterial|Mesh)[_\d]*', n) or not n:
        m = [namen[p['material']] for p in g['meshes'][x['mesh']]['primitives'] if 'material' in p]; el = next((k for k in kette(i)[1:] if k and not re.match(r'(Object|Sketchfab|RootNode|GLTF|root|_rootJoint|.*\.(fbx|obj))', k, re.I)), '')
        n = ('' if 'skin' in x else el) or (m[0] if m else '') or n
        if 'skin' not in x and el and m and m[0] and m[0].lower() not in el.lower(): n = f'{el}_{m[0]}'
    return re.sub(r'\s+', '_', n)
weg = 0
for i, x in enumerate(g['nodes']):
    if 'mesh' in x and a.ohne and re.search(a.ohne, '/'.join([name(i)] + kette(i)), re.I): del x['mesh']; x.pop('skin', None); weg += 1
teile = {}
for i, x in enumerate(g['nodes']):
    if 'mesh' not in x: continue
    n = name(i); k = n; c = 2
    while k in teile: k = f'{n}_{c}'; c += 1
    teile[k] = i
for k, i in teile.items(): g['nodes'][i]['name'] = k
netze = sorted({g['nodes'][i]['mesh'] for i in teile.values()})
nutzt = {p.get('material') for m in netze for p in g['meshes'][m]['primitives']}

# ---- Bilder ----
tex = g.get('textures', []); neu = []          # neu: (PIL-Bild, Rolle)
fertig = {}
def quelle(t): return tex[t['index']]['source']
def nimm(t, rolle):
    if not t: return
    k = (quelle(t), rolle)
    if k not in fertig: fertig[k] = len(neu); neu.append((bild(k[0]), rolle))
    s = tex[t['index']].get('sampler'); t['index'] = ('neu', fertig[k], s)
def zahl(im, gr, modus): return np.asarray(im.convert(modus).resize(gr, Image.LANCZOS), np.float32) / 255
umgebaut = 0
for i, m in enumerate(mats):
    if i not in nutzt: mats[i] = {'name': m.get('name', ''), 'pbrMetallicRoughness': {}}; continue
    e = m.get('extensions', {}); sg = e.pop('KHR_materials_pbrSpecularGlossiness', None); durch = m.get('alphaMode', 'OPAQUE') != 'OPAQUE'
    if sg is not None:
        umgebaut += 1; p = m['pbrMetallicRoughness'] = {'baseColorFactor': sg.get('diffuseFactor', [1, 1, 1, 1]), 'metallicFactor': 0, 'roughnessFactor': 1 - sg.get('glossinessFactor', 1)}
        df, sp = sg.get('diffuseTexture'), sg.get('specularGlossinessTexture')
        if sp:
            si = bild(quelle(sp)); gr = tuple(min(a.max, v) for v in si.size); S = zahl(si, gr, 'RGBA'); sf = np.array(sg.get('specularFactor', [1, 1, 1]), np.float32); spek = S[..., :3] * sf; metall = np.clip((spek.max(-1) - .30) / .25, 0, 1); rau = 1 - S[..., 3] * sg.get('glossinessFactor', 1)
            mr = np.stack([np.ones_like(rau), rau, metall], -1); neu.append((Image.fromarray((mr * 255).astype('uint8')), 'mr')); s = tex[sp['index']].get('sampler'); p['metallicRoughnessTexture'] = {'index': ('neu', len(neu) - 1, s), **{k: v for k, v in sp.items() if k != 'index'}}; p['metallicFactor'] = p['roughnessFactor'] = 1
            if df:
                D = zahl(bild(quelle(df)), gr, 'RGBA'); D[..., :3] = D[..., :3] * (1 - metall[..., None]) + np.maximum(spek, D[..., :3]) * metall[..., None]; neu.append((Image.fromarray((D * 255).astype('uint8')), 'farbe_a' if durch else 'farbe')); df['index'] = ('neu', len(neu) - 1, tex[df['index']].get('sampler')); p['baseColorTexture'] = df
        elif df: nimm(df, 'farbe_a' if durch else 'farbe'); p['baseColorTexture'] = df
    else:
        p = m.get('pbrMetallicRoughness', {}); nimm(p.get('baseColorTexture'), 'farbe_a' if durch else 'farbe'); nimm(p.get('metallicRoughnessTexture'), 'mr')
    nimm(m.get('normalTexture'), 'normal'); nimm(m.get('occlusionTexture'), 'ao'); nimm(m.get('emissiveTexture'), 'licht')
    for k in list(e):
        if k not in ('KHR_materials_transmission', 'KHR_materials_emissive_strength', 'KHR_materials_clearcoat', 'KHR_materials_unlit', 'KHR_materials_ior', 'KHR_materials_specular'): del e[k]
        elif isinstance(e[k], dict): e[k] = {x: y for x, y in e[k].items() if not x.endswith('Texture')}
    if not e: m.pop('extensions', None)

# ---- Geometrie: nur Benutztes, neu gepackt ----
brauch = set()
for m in netze:
    for p in g['meshes'][m]['primitives']:
        uv = set(map(int, re.findall(r"'texCoord': (\d)", str(mats[p['material']] if 'material' in p else '')))) | {0}
        for k in [k for k in p['attributes'] if k == 'TANGENT' or (k.startswith('TEXCOORD_') and int(k[9:]) not in uv)]: del p['attributes'][k]  # rechnet Unity selbst bzw. unbenutzt
        for t in p.get('targets', []): t.pop('TANGENT', None)
        brauch |= set(p['attributes'].values()) | ({p['indices']} if 'indices' in p else set())
        for t in p.get('targets', []): brauch |= set(t.values())
sk = sorted({g['nodes'][i]['skin'] for i in teile.values() if 'skin' in g['nodes'][i]}); brauch |= {g['skins'][s]['inverseBindMatrices'] for s in sk if 'inverseBindMatrices' in g['skins'][s]}
for x in g.get('animations', []): brauch |= {v for s in x['samplers'] for v in (s['input'], s['output'])}
g_acc = g['accessors']; roh = bytearray(); sichten = []; acc = []; wo = {}; GR = {5120: 1, 5121: 1, 5122: 2, 5123: 2, 5125: 4, 5126: 4}; NK = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
def ablegen(d, **k):
    while len(roh) % 4: roh.append(0)
    sichten.append({'buffer': 0, 'byteOffset': len(roh), 'byteLength': len(d), **k}); roh.extend(d); return len(sichten) - 1
kurven = {q['output'] for x in g.get('animations', []) for q in x['samplers'] if q.get('interpolation', 'LINEAR') != 'CUBICSPLINE'}; still = set()
for i in sorted(brauch):
    x = dict(g['accessors'][i])
    if 'bufferView' in x:
        v = g['bufferViews'][x['bufferView']]; n = GR[x['componentType']] * NK[x['type']]; s = v.get('byteStride') or n; o = v.get('byteOffset', 0) + x.get('byteOffset', 0); d = puffer[v['buffer']][o:o + s * (x['count'] - 1) + n]
        if s != n: d = np.lib.stride_tricks.as_strided(np.frombuffer(d, 'u1'), (x['count'], n), (s, 1)).tobytes()
        if x['type'] != 'SCALAR' and n % 4 and x['type'] != 'MAT4': pad = 4 - n % 4; d = np.pad(np.frombuffer(d, 'u1').reshape(-1, n), ((0, 0), (0, pad))).tobytes(); x['bufferView'] = ablegen(d, byteStride=n + pad)
        else: x['bufferView'] = ablegen(d)
        x.pop('byteOffset', None)
        if i in kurven and x['componentType'] == 5126:  # Spur ohne Bewegung: zwei gleiche Schlüssel reichen
            q = np.frombuffer(d, '<f4').reshape(x['count'], -1)
            if x['count'] > 2 and np.ptp(q, axis=0).max() < 1e-5: roh_neu = q[:2].tobytes(); del roh[sichten[-1]['byteOffset']:]; sichten.pop(); x['bufferView'] = ablegen(roh_neu); x['count'] = 2; still.add(i)
    wo[i] = len(acc); acc.append(x)
mneu = {m: k for k, m in enumerate(netze)}; sneu = {s: k for k, s in enumerate(sk)}; dreiecke = 0
g['meshes'] = [g['meshes'][m] for m in netze]
for m in g['meshes']:
    for p in m['primitives']:
        p['attributes'] = {k: wo[v] for k, v in p['attributes'].items()}
        if 'indices' in p: p['indices'] = wo[p['indices']]
        for t in p.get('targets', []): t.update({k: wo[v] for k, v in t.items()})
g['skins'] = [g['skins'][s] for s in sk]
for s in g['skins']:
    if 'inverseBindMatrices' in s: s['inverseBindMatrices'] = wo[s['inverseBindMatrices']]
for x in g['nodes']:
    if 'mesh' in x: x['mesh'] = mneu[x['mesh']]; 
    if 'skin' in x: x['skin'] = sneu[x['skin']]
for x in g.get('animations', []):
    for s in x['samplers']:
        i, o = s['input'], s['output']; s['input'] = wo[i]; s['output'] = wo[o]
        if o in still:
            if (i, 'kurz') not in wo: t = g_acc[i]; wo[i, 'kurz'] = len(acc); lo, hi = t['min'][0], t['max'][0]; acc.append({'componentType': 5126, 'type': 'SCALAR', 'count': 2, 'min': [lo], 'max': [hi], 'bufferView': ablegen(np.array([lo, hi], '<f4').tobytes())})
            s['input'] = wo[i, 'kurz']
def drei(i): return sum(acc[p['indices'] if 'indices' in p else p['attributes']['POSITION']]['count'] // 3 for p in g['meshes'][g['nodes'][i]['mesh']]['primitives'])
dreiecke = sum(map(drei, teile.values()))

if a.klein:
    r, _, q = a.klein.rpartition('='); fertig_a = set()
    for k, i in teile.items():
        for p in g['meshes'][g['nodes'][i]['mesh']]['primitives'] if re.search(r, k) else []:
            x = acc[p['attributes']['POSITION']]; v = sichten[x['bufferView']]
            if id(x) in fertig_a: continue
            fertig_a.add(id(x)); o = v['byteOffset']; n = 12 * x['count']; roh[o:o + n] = (np.frombuffer(bytes(roh[o:o + n]), '<f4') * float(q)).astype('<f4').tobytes(); x['min'] = [c * float(q) for c in x['min']]; x['max'] = [c * float(q) for c in x['max']]
# ---- Maße in Metern (Ruhelage) ----
def mat(x):
    if 'matrix' in x: return np.array(x['matrix'], float).reshape(4, 4).T
    M = np.eye(4); q = x.get('rotation', [0, 0, 0, 1]); X, Y, Z, W = q; M[:3, :3] = np.array([[1 - 2 * (Y * Y + Z * Z), 2 * (X * Y - Z * W), 2 * (X * Z + Y * W)], [2 * (X * Y + Z * W), 1 - 2 * (X * X + Z * Z), 2 * (Y * Z - X * W)], [2 * (X * Z - Y * W), 2 * (Y * Z + X * W), 1 - 2 * (X * X + Y * Y)]]) * np.array(x.get('scale', [1, 1, 1])); M[:3, 3] = x.get('translation', [0, 0, 0]); return M
def welt(i): M = mat(g['nodes'][i]); p = eltern.get(i); return welt(p) @ M if p is not None else M
def feld(i):
    x = acc[i]; v = sichten[x['bufferView']]; n = NK[x['type']]; d = {5120: 'i1', 5121: 'u1', 5122: '<i2', 5123: '<u2', 5125: '<u4', 5126: '<f4'}[x['componentType']]; w = np.dtype(d).itemsize * n; q = v.get('byteStride', w)
    f = np.lib.stride_tricks.as_strided(np.frombuffer(roh, 'u1', q * (x['count'] - 1) + w, v['byteOffset']), (x['count'], w), (q, 1)).copy().view(d).astype(np.float64)
    return f / {5121: 255, 5123: 65535}[x['componentType']] if x.get('normalized') and x['componentType'] in (5121, 5123) else f
def ecken(i):  # Hüllkasten eines Teils in der Ruhelage, Haut mit ihren Knochen gerechnet
    x = g['nodes'][i]; s = g['skins'][x['skin']] if 'skin' in x else None; M = welt(i); o = []
    if s: J = np.stack([welt(q) for q in s['joints']]) @ (feld(s['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1) if 'inverseBindMatrices' in s else np.eye(4))
    for p in g['meshes'][x['mesh']]['primitives']:
        P = feld(p['attributes']['POSITION']); P = np.c_[P, np.ones(len(P))]
        if s: w = feld(p['attributes']['WEIGHTS_0']); w /= np.maximum(1e-9, w.sum(1, keepdims=True)); Q = np.einsum('nj,njab,nb->na', w, J[feld(p['attributes']['JOINTS_0']).astype(int)], P)
        else: Q = P @ M.T
        o += [Q[:, :3].min(0), Q[:, :3].max(0)]
    return o
gemessen = [e for k, i in teile.items() if not a.messteil or re.search(a.messteil, k, re.I) for e in ecken(i)]; alles = [e for i in teile.values() for e in ecken(i)]; f = 1
if a.laenge:
    f = a.laenge / np.ptp(np.array(gemessen), axis=0).max(); w = g['scenes'][g.get('scene', 0)]; g['nodes'].append({'name': 'Meter', 'scale': [f] * 3, 'children': w['nodes']}); w['nodes'] = [len(g['nodes']) - 1]
masse = (np.ptp(np.array(alles), axis=0) * f).round(3).tolist()

# ---- Bilder so groß wie möglich, aber unter der Grenze ----
def packe(gross, neben, q):
    o = []
    for im, r in neu:
        m = min(a.max, gross if r.startswith('farbe') or r == 'normal' else neben); c = im.copy()
        if max(c.size) > m: f = m / max(c.size); c = c.resize((max(4, round(c.width * f)), max(4, round(c.height * f))), Image.LANCZOS)
        d = io.BytesIO(); png = r == 'farbe_a' and c.mode in ('RGBA', 'LA', 'P') and np.asarray(c.convert('RGBA'))[..., 3].min() < 250
        c.convert('RGBA').save(d, 'PNG', optimize=True) if png else c.convert('RGB').save(d, 'JPEG', quality=q, subsampling=0 if r == 'normal' else 2); o.append((d.getvalue(), 'image/png' if png else 'image/jpeg'))
    return o
for stufe in [(2048, 2048, 90), (2048, 1024, 88), (2048, 1024, 82), (1024, 1024, 90), (1024, 1024, 84), (1024, 512, 80), (512, 512, 85)]:
    p = packe(*stufe)
    if len(roh) + sum(len(d) for d, _ in p) < a.mb * 1e6: break
g['images'] = [{'mimeType': t, 'bufferView': ablegen(d), 'name': f'{r}_{k}'} for k, ((d, t), (_, r)) in enumerate(zip(p, neu))]
g['textures'] = []; tn = {}
def setze(o):
    if isinstance(o, dict):
        for k, v in o.items():
            if k == 'index' and isinstance(v, tuple):
                if v not in tn: tn[v] = len(g['textures']); g['textures'].append({'source': v[1], **({'sampler': v[2]} if v[2] is not None else {})})
                o[k] = tn[v]
            else: setze(v)
    elif isinstance(o, list): [setze(v) for v in o]
setze(mats)
while len(roh) % 4: roh.append(0)
g['accessors'] = acc; g['bufferViews'] = sichten; g['buffers'] = [{'byteLength': len(roh)}]
for k in ('images', 'textures', 'skins', 'samplers', 'animations', 'materials'):
    if not g.get(k): g.pop(k, None)
t = json.dumps(g); ext = sorted(set(re.findall(r'"(KHR_[a-z_A-Z]+)": \{', t))); g.pop('extensionsRequired', None); g.pop('extensionsUsed', None)
if ext: g['extensionsUsed'] = ext
j = json.dumps(g, separators=(',', ':'), ensure_ascii=False).encode(); j += b' ' * (-len(j) % 4)
ziel = MODELLE / a.ziel; ziel.mkdir(parents=True, exist_ok=True); nm = ziel.name; f = ziel / (nm + '.glb')
f.write_bytes(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(roh)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(roh), b'BIN\0') + roh)
h = json.load(open(a.angaben)); kn = [len(s['joints']) for s in g.get('skins', [])]
def dauer(x): return round(max(acc[s['input']].get('max', [0])[0] for s in x['samplers']), 2)
h = {k: h[k] for k in ('titel', 'autor', 'lizenz', 'link')} | {'geaendert': 'Texturen verkleinert, Teile umbenannt' + (f', auf Meter gebracht' if a.laenge else '') + (', Spekular/Glanz in Metall/Rauheit umgerechnet' if umgebaut else '') + (f', {weg} Teile weggelassen' if weg else ''), 'datei': f.name, 'mb': round(f.stat().st_size / 1e6, 1), 'dreiecke': dreiecke, 'masse_xyz': masse, 'texturen': f'{len(neu)} Bilder, Farbe/Normal bis {min(a.max, max([min(stufe[0], max(i.size)) for i, r in neu if r.startswith("farbe") or r == "normal"] or [0]))}', 'knochen': bool(kn), 'knochenzahl': max(kn, default=0), 'animationen': [{'name': x.get('name', ''), 'sek': dauer(x)} for x in g.get('animations', [])], 'teile': {k: drei(i) for k, i in teile.items()}} | ({'notiz': a.notiz} if a.notiz else {})
(ziel / 'herkunft.json').write_text(json.dumps(h, ensure_ascii=False, indent=1) + '\n')
print(f'{a.ziel}: {h["mb"]} MB, {dreiecke} Dreiecke, {len(teile)} Teile, Knochen {h["knochenzahl"]}, Animationen {len(h["animationen"])}, Maße {masse}, {h["texturen"]}, Stufe {stufe}')
