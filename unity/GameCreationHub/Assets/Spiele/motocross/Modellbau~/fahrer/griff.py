"""Legt die Hände der Außensicht um den Griff: griff.py <fahrer.glb> [ziel.glb] · Prüfen: griff.py --pruefen <fahrer.glb> <folgen.json aus fahrertest>

pose.py ballt die Faust ohne Griff: Die Handfläche läuft fast durch die Griffachse, der 18 mm dicke Griff steckt in der Hand und schaut hinten heraus.
Hier rückt die Hand auf den Griff, Mittel-, Ring- und kleiner Finger legen sich außen herum, der Daumen geht darunter vorbei. Knochen und Gewichte
bleiben, nur der Drehpunkt des Zeigefingers wandert mit. Braucht nur numpy und scipy, kein Blender. Läuft nach export.py (../fahrer.py)"""
import json, struct, sys
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components, dijkstra

GRIFF = .0180                 # Halbmesser des Gummis in Bike/bike.glb
HAUT = .0004                  # so weit bleibt das Leder davon weg
GUMMI = (-.066, .064)         # Gummi entlang der Achse, + = außen
HOCH = .0140                  # so weit rückt die Hand vom Griff weg (Handrücken = y)
ZURUECK = .018                # und so weit nach hinten, damit die Finger weiter herum reichen
ARMENDE = (-.085, -.040)      # zum Handgelenk hin läuft beides aus, dort hängt die Stulpe
BALLEN = .030                 # so weit wölbt sich der Handballen hinter dem Griff nach unten
FINGER_LANG = 1.6            # die Mittellinie der Hautringe kürzt in der Faust ab, dazu die Kuppen des Handschuhs
FINGER_AB = .110, .128        # Abstand vom Handgelenk über die Haut, ab dem ein Finger umgelegt wird (weicher Übergang)
FINGER_TRENNT = .130          # ab hier sind die fünf Finger einzelne Stücke
ORT = np.array([.325, 1.165, .225]) # Griffmitte, wie GRIFF in Laufzeit/Fahrer.cs


class Glb:
    def __init__(s, p):
        b = open(p, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]
        s.j = json.loads(b[20:20 + n]); s.b = bytearray(b[28 + n:])
    def acc(s, i):
        a = s.j['accessors'][i]; v = s.j['bufferViews'][a['bufferView']]
        k = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[a['type']]
        t = {5123: '<u2', 5125: '<u4', 5126: '<f4'}[a['componentType']]
        return np.frombuffer(s.b, t, k * a['count'], v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k)
    def setze(s, i, x):
        a = s.j['accessors'][i]; v = s.j['bufferViews'][a['bufferView']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); d = x.astype('<f4')
        s.b[o:o + d.nbytes] = d.tobytes()
        if 'min' in a: a['min'], a['max'] = d.min(0).tolist(), d.max(0).tolist()
    def schreibe(s, p):
        js = json.dumps(s.j, ensure_ascii=False, separators=(',', ':')).encode(); js += b' ' * (-len(js) % 4)
        open(p, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(js) + len(s.b)) + struct.pack('<I4s', len(js), b'JSON') + js + struct.pack('<I4s', len(s.b), b'BIN\0') + bytes(s.b))
    def arme(s):
        k = next(o for o in s.j['nodes'] if o['name'] == 'Arme'); p = s.j['meshes'][k['mesh']]['primitives'][0]; h = s.j['skins'][k['skin']]
        return p, [s.j['nodes'][i]['name'] for i in h['joints']], h['inverseBindMatrices']


def weich(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def einheit(v): return v / np.maximum(1e-12, np.linalg.norm(v, axis=-1, keepdims=True))
def normalen(p, t):
    n = np.zeros_like(p); f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    for i in range(3): np.add.at(n, t[:, i], f)
    return einheit(n)


def ringe(q, s, m, von, bis, schritt=.004):
    """Mittellinie eines Fingers: Schwerpunkte der Hautringe gleichen Abstands"""
    S = np.arange(von, bis, schritt); C = []
    for a in S: g = np.exp(-((s[m] - a) / (schritt * .9)) ** 2); C.append((q[m] * g[:, None]).sum(0) / g.sum())
    C = np.array(C)
    for _ in range(2): C[1:-1] = .25 * C[:-2] + .5 * C[1:-1] + .25 * C[2:]
    return S, C


def umlegen(q, t):
    """q = Ecken der Hand im Raum der Hand (x am Griff nach außen, y Handrücken, z nach vorn), t = Dreiecke. Gibt die neuen Orte zurück"""
    a = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]); a = a[a[:, 0] != a[:, 1]]; a = np.unique(np.sort(a, 1), axis=0); n = len(q)
    A = coo_matrix((np.linalg.norm(q[a[:, 0]] - q[a[:, 1]], axis=1), (a[:, 0], a[:, 1])), shape=(n, n)).tocsr(); A = A + A.T
    s = dijkstra(A, directed=False, indices=np.where(q[:, 2] < -.08)[0], min_only=True); s[np.isinf(s)] = 0
    for ab in FINGER_TRENNT + np.arange(0, .010, .002): # je nach Netz hängen zwei Finger an der Wurzel noch zusammen
        vorn = np.where(s > ab)[0]; c, L = connected_components(A[vorn][:, vorn], directed=False)
        stuecke = [vorn[L == i] for i in range(c) if (L == i).sum() > 20]
        if len(stuecke) == 5: break
    assert len(stuecke) == 5, f'{len(stuecke)} Finger statt 5'
    stuecke.sort(key=lambda m: q[m, 0].mean()); daumen, zeige, *rest = stuecke
    # jede Ecke zum nächsten Finger, gemessen über die Haut
    weg = np.stack([dijkstra(A, directed=False, indices=m, min_only=True) for m in stuecke], 1); welcher = weg.argmin(1)
    o = q.copy(); o[:, 1] += HOCH * weich(*ARMENDE, q[:, 2]); o[:, 2] -= ZURUECK * weich(-.085, .0, q[:, 2])
    # Handballen: Die Innenseite der Hand legt sich hinter dem Griff an, der Handrücken bleibt
    mitte = np.interp(q[:, 2], [-.09, -.03, .02], [.030, .022, .022]); innen = weich(0, .016, mitte - q[:, 1]) * (1 - weich(.100, .122, s)) * weich(-.004, .024, weg[:, 0] - weg[:, 1:].min(1))
    o[:, 1] -= BALLEN * innen * weich(-.075, -.034, q[:, 2]) * weich(-.002, -.014, q[:, 2]) * weich(-.055, -.030, q[:, 0])
    neu = o.copy()
    for i, m in enumerate(rest, 2):
        k = welcher == i; S, C = ringe(o, s, k, FINGER_AB[0], s[m].max()); d = np.gradient(C, axis=0); alt = np.unwrap(np.arctan2(-d[:, 1], d[:, 2])) # 0 = nach vorn, + = nach unten gebeugt
        dick = np.median([np.linalg.norm((o[k] - np.array([np.interp(s[k], S, C[:, j]) for j in range(3)]).T)[:, 1:], axis=1)]); bahn = GRIFF + HAUT + dick
        N, w = C[:1].copy(), [alt[0]]; ds = np.linalg.norm(np.diff(C[:, 1:], axis=0), axis=1) * FINGER_LANG
        for j in range(1, len(S)):
            y, z = N[-1][1:]; r = np.hypot(y, z); tang = np.arctan2(z, y); hin = tang + np.clip((r - bahn) / .012, -1, 1) * .9 # auf der Bahn außen herum, sonst hin oder weg
            w.append(w[-1] + np.clip((hin - w[-1] + np.pi) % (2 * np.pi) - np.pi, -.5, .5)); N = np.r_[N, [[C[j, 0], y - ds[j - 1] * np.sin(w[-1]), z + ds[j - 1] * np.cos(w[-1])]]]
        f = lambda X: np.stack([np.interp(s[k], S, X[:, j]) for j in range(3)], 1)
        v = o[k] - f(C); dreh = np.interp(s[k], S, np.array(w) - alt); co, si = np.cos(dreh), np.sin(dreh)
        v = np.stack([v[:, 0], co * v[:, 1] - si * v[:, 2], si * v[:, 1] + co * v[:, 2]], 1); g = weich(*FINGER_AB, s[k])[:, None]
        neu[k] = o[k] * (1 - g) + (f(N) + v) * g
    # Daumen: jeder Ring rückt so weit von der Achse weg, dass er unter dem Griff vorbeigeht
    k = welcher == 0; S, C = ringe(q, s, k, .095, s[daumen].max()); raus = []
    basis = q[k] + (o[k] - q[k]) * (1 - weich(.095, .125, s[k]))[:, None]
    for a, c_ in zip(S, C):
        nah = np.abs(s[k] - a) < .005; u = einheit(np.array([0, min(c_[1], -.004), c_[2]])); innen = (basis[nah] @ u).min(); raus.append(u * max(0, GRIFF + HAUT - innen))
    raus = np.array(raus); raus[1:-1] = .25 * raus[:-2] + .5 * raus[1:-1] + .25 * raus[2:]
    neu[k] = basis + np.stack([np.interp(s[k], S, raus[:, j]) for j in range(3)], 1) * weich(.095, .115, s[k])[:, None]
    # Rest: was noch im Gummi steckt, drückt sich an dessen Oberfläche
    r = np.hypot(neu[:, 1], neu[:, 2]); drin = (r < GRIFF + HAUT) & (neu[:, 0] > GUMMI[0]) & (neu[:, 0] < GUMMI[1]); print(f'  zuletzt herausgedrückt: {drin.sum()} von {n} Ecken, tiefste {(GRIFF - r[drin].min()) * 1000 if drin.any() else 0:.1f} mm')
    neu[drin, 1:] *= ((GRIFF + HAUT) / np.maximum(r[drin], 1e-6))[:, None]
    return neu


def baue(von, nach):
    g = Glb(von)
    if g.j['asset'].get('extras', {}).get('griff'): print('Hände liegen schon am Griff'); return
    p, N, ibi = g.arme(); a = p['attributes']; P, Nn = g.acc(a['POSITION']).astype(float), g.acc(a['NORMAL']).astype(float); J, W = g.acc(a['JOINTS_0']), g.acc(a['WEIGHTS_0']); T = g.acc(p['indices']).reshape(-1, 3).astype(int)
    ib = g.acc(ibi).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float).copy()
    for l, s in ((' links', 1), (' rechts', -1)): # Datei: x gespiegelt, links liegt bei +x
        h, f = N.index('Hand' + l), N.index('Finger' + l); X = np.diag([s, 1., 1.]); wo = np.where(np.isin(J, [h, f, N.index('Stulpe' + l)]), W, 0).sum(1) > .5
        q = (P @ ib[h][:3, :3].T + ib[h][:3, 3]) @ X; ecke, e = np.unique(q[wo].round(5), axis=0, return_inverse=True); e = e.ravel(); nr = np.full(len(P), -1); nr[wo] = e; t = nr[T]; t = t[(t >= 0).all(1)]
        t = t if s > 0 else t[:, ::-1]; print(l.strip(), len(ecke), 'Ecken'); neu = umlegen(ecke, t); na, nb = normalen(ecke, t), normalen(neu, t)
        # das Normalbild ist auf die alten Normalen gebacken: Sie drehen mit der Fläche mit
        n = (Nn[wo] @ ib[h][:3, :3].T) @ X; u, v = na[e], nb[e]; kr = np.cross(u, v); co = (u * v).sum(1, keepdims=True); n = n * co + np.cross(kr, n) + kr * (kr * n).sum(1, keepdims=True) / np.maximum(1 + co, .05); n = einheit(n)
        M = np.linalg.inv(ib[h]); P[wo] += ((neu - ecke)[e] @ X) @ M[:3, :3].T; Nn[wo] = np.where((np.linalg.norm(neu - ecke, axis=1) > 1e-6)[e][:, None], (n @ X) @ M[:3, :3].T, Nn[wo])
        D = np.eye(4); D[1:3, 3] = HOCH, -ZURUECK; ib[f] = np.linalg.inv(M @ D @ ib[h] @ np.linalg.inv(ib[f])); k = next(o for o in g.j['nodes'] if o['name'] == 'Finger' + l); k['translation'][1] += HOCH; k['translation'][2] -= ZURUECK
    g.setze(a['POSITION'], P); g.setze(a['NORMAL'], Nn); g.setze(ibi, ib.transpose(0, 2, 1).reshape(-1, 16)); g.j['asset'].setdefault('extras', {})['griff'] = GRIFF; g.schreibe(nach); print(nach)


def pruefe(datei, folgen):
    """Haut wie in Unity auf die Knochen jeder Haltung gelegt: Wie tief steckt sie im Gummi, wie weit ist die Handfläche davon weg, wie viel Umfang ist umfasst"""
    import os, re
    g = Glb(datei); p, N, ibi = g.arme(); a = p['attributes']; P = np.c_[g.acc(a['POSITION']), np.ones(g.j['accessors'][a['POSITION']]['count'])]; J, W = g.acc(a['JOINTS_0']), g.acc(a['WEIGHTS_0']); ib = g.acc(ibi).reshape(-1, 4, 4).transpose(0, 2, 1); X = np.diag([-1, 1, 1, 1.])
    steuer = np.array([float(x.strip().rstrip('f')) for x in re.search(r'STEUER = new\(([^)]*)\)', open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Laufzeit/Motorrad.cs')).read()).group(1).split(',')])
    def mat(v):
        x, y, z, w = v[3:7]; M = np.eye(4); M[:3, :3] = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * [1, v[7], 1]; M[:3, 3] = v[:3]; return M
    gruppen, ruhe = {}, {o['name']: o.get('translation') for o in g.j['nodes']}
    for n, h in json.load(open(folgen)).items():
        if n.startswith(('ego', 'sturz')): continue
        K = {k: mat(h[k]) for k in N}
        for l in (' links', ' rechts'): K['Finger' + l][:3, 3] = (K['Hand' + l] @ np.r_[np.array(ruhe['Finger' + l]) * [-1, 1, 1], 1])[:3] # fahrertest kennt den Drehpunkt des Zeigefingers nicht
        R = np.stack([K[k] @ X @ ib[i] for i, k in enumerate(N)]); V = np.einsum('nk,nkij,nj->ni', W, R[J], P)[:, :3]; L = mat(h['Lenkung'])
        for l, s in ((' links', -1), (' rechts', 1)):
            k = np.where(np.isin(J, [N.index('Hand' + l), N.index('Finger' + l)]), W, 0).sum(1) > .6; q = (V[k] - L[:3, 3]) @ L[:3, :3] + steuer - ORT * [s, 1, 1]; ax = einheit(np.array([s, .06, -.16])); x = q @ ax; rad = q - x[:, None] * ax; r = np.linalg.norm(rad, axis=1)
            am = (x > GUMMI[0]) & (x < GUMMI[1]); w = np.arctan2(rad[:, 1], rad[:, 2]); f = am & (r < GRIFF + .008) & (r > GRIFF - .001) & (x > -.02); um = len(np.unique(((w[f] + np.pi) / (2 * np.pi) * 24).astype(int) % 24)) / 24
            gruppen.setdefault(n.rsplit('_', 1)[0], {}).setdefault(l, []).append(((GRIFF - r[am].min()) * 1000, (am & (r < GRIFF - .001)).sum() / am.sum(), um))
    gut = True
    for n, o in gruppen.items():
        z = []
        for l, v in o.items(): t, d, u = np.array(v).T; gut &= t.max() < 1 and u.min() > .6; z.append(f'{l.strip()}: steckt {max(0, t.max()):4.1f} mm im Griff ({d.max():4.0%} der Ecken), umfasst {u.min():4.0%}')
        print(f'{n:10}', ' · '.join(z))
    print('GRIFF GRÜN' if gut else 'GRIFF ROT'); return gut


if __name__ == '__main__':
    a = sys.argv[1:]
    if a[0] == '--pruefen': sys.exit(0 if pruefe(a[1], a[2]) else 1)
    baue(a[0], a[-1])
