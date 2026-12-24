"""Gras, Farn, Kräuter, Blumen, kleine Büsche.

blender … natur_kleines.py -- graszellen <gras>…      Grasstreifen backen (danach natur_bilder.py atlas gras_…)
blender … natur_kleines.py -- <id>…                   Gras aus Karten oder Pflanzen aus Poly-Haven-Teilen zusammensetzen
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from natur import *
from natur_nadelbaum import fernkarten, fernbild

G1 = [f'grass_medium_01_{x}_LOD0' for x in ('mid_a', 'mid_b', 'mid_c', 'small_a', 'small_b')]; T1 = [f'grass_medium_01_tall_{x}_LOD0' for x in 'abc']
G2 = [f'grass_medium_02_{x}' for x in 'cde']
# Grasstreifen: Breite × Höhe in Metern, vier Streifen übereinander
GRAS = {
    'gras_kurz': dict(q='grass_medium_01', teile=G1, bild='diff', b=.7, h=.26, gross=(1.0, 1.35), zahl=26, ton=(1.0, 1.08, .8)),
    'gras_hoch': dict(q='grass_medium_02', teile=G2, bild='diff', b=.9, h=.72, gross=(1.35, 1.9), zahl=13, ton=(1.05, 1.2, .8)),
    'gras_trocken': dict(q='grass_medium_02', teile=G2, bild='dry_diff', b=.9, h=.66, gross=(1.3, 1.75), zahl=12, ton=(1.1, 1.0, .8)),
}
R = lambda q, n: [f'{q}_{x}' for x in n]
# stufen: (Endung der Teile, höchstens Dreiecke der ganzen Pflanze, Anteil der Teile)
PFLANZEN = {
    'farn': dict(q='fern_02', stufen=[('', 2600, 1), ('', 800, 1), ('', 260, 1)], hoch=.35, sorten={
        'farn_a': dict(teile=['fern_02_b'], n=1, gross=(1, 1)), 'farn_b': dict(teile=['fern_02_c'], n=1, gross=(1.05, 1.05)), 'farn_c': dict(teile=['fern_02_a', 'fern_02_d', 'fern_02_b'], n=3, gross=(.75, 1), weit=.32)}),
    'brennnessel': dict(q='nettle_plant', stufen=[('_LOD2', 4600, 1), ('_LOD3', 1700, .8), ('_LOD3', 600, .5)], hoch=.35, sorten={
        'brennnessel_a': dict(teile=R('nettle_plant', ['tall_a', 'tall_b', 'medium_a']), n=7, gross=(3.4, 4.4), weit=.24), 'brennnessel_b': dict(teile=R('nettle_plant', ['tall_a', 'medium_a', 'medium_b']), n=5, gross=(2.8, 3.8), weit=.19)}),
    'loewenzahn': dict(q='dandelion_01', stufen=[('_LOD1', 1900, 1), ('_LOD2', 700, 1), ('_LOD3', 240, .7)], hoch=.4, sorten={
        'loewenzahn_a': dict(teile=R('dandelion_01', 'ab'), n=2, gross=(1.1, 1.4), weit=.1), 'loewenzahn_b': dict(teile=R('dandelion_01', 'ace'), n=3, gross=(1, 1.35), weit=.16), 'loewenzahn_c': dict(teile=R('dandelion_01', 'dbc'), n=3, gross=(1, 1.3), weit=.14)}),
    'scharbockskraut': dict(q='celandine_01', stufen=[('_LOD1', 1600, 1), ('_LOD2', 600, 1), ('_LOD2', 220, .7)], hoch=.4, sorten={
        'scharbockskraut_a': dict(teile=R('celandine_01', 'cda'), n=4, gross=(1, 1.35), weit=.17), 'scharbockskraut_b': dict(teile=R('celandine_01', 'dbe'), n=3, gross=(1, 1.3), weit=.13)}),
    'wegerich': dict(q='weed_plant_02', stufen=[('_LOD1', 1500, 1), ('_LOD2', 500, 1), ('_LOD3', 180, 1)], hoch=.3, sorten={
        'wegerich_a': dict(teile=['weed_plant_02_a'], n=1, gross=(1.3, 1.3)), 'wegerich_b': dict(teile=['weed_plant_02_b', 'weed_plant_02_c', 'weed_plant_02_e'], n=3, gross=(1.1, 1.3), weit=.13)}),
    'wildkraut': dict(q='shrub_03', stufen=[('_LOD2', 5200, 1), ('_LOD2', 1800, .8), ('_LOD2', 560, .6)], hoch=.3, sorten={
        'wildkraut_a': dict(teile=R('shrub_03', 'abcd'), n=6, gross=(1.9, 2.5), weit=.24), 'wildkraut_b': dict(teile=R('shrub_03', 'bcd'), n=4, gross=(1.7, 2.3), weit=.17)}),
    'busch_dunkel': dict(q='shrub_04', stufen=[('_LOD2', 9000, 1), ('_LOD2', 5400, .9)], hoch=.35, rund=1, sorten={
        'busch_dunkel_a': dict(teile=R('shrub_04', 'cdb'), n=8, gross=(4.2, 5.4), weit=.34, neig=.5), 'busch_dunkel_b': dict(teile=R('shrub_04', 'bac'), n=8, gross=(3.4, 4.4), weit=.24, neig=.6)}),
}


def graszellen(id):
    leer(); A = GRAS[id]; q = A['q']; m = back_stoff('g', textur(q, q, A['bild']), textur(q, q, 'alpha'), textur(q, q, 'nor_gl'), ton=A['ton'])
    teile = hole(q, A['teile'])
    for o in teile:
        o.hide_render = True
        for i in range(len(o.data.materials)): o.data.materials[i] = m
    for z in range(4):
        rnd = random.Random(z + 5); neu = []; n = A['zahl']
        for i in range(n):
            o = bpy.data.objects.new('h', rnd.choice(teile).data); bpy.context.scene.collection.objects.link(o); neu.append(o); s = rnd.uniform(*A['gross']); x = (i + .5 + rnd.uniform(-.4, .4)) / n - .5; rand = 1 - .45 * abs(2 * x) ** 2
            o.matrix_world = Matrix.Translation((x * A['b'] * .62, rnd.uniform(-.1, .1), 0)) @ Matrix.Rotation(x * .7, 4, 'Y') @ Matrix.Rotation(rnd.uniform(0, 6.28), 4, 'Z') @ Matrix.Diagonal((s * .8, s * .8, s * rand, 1))
        px = (1024, int(round(1024 * A['h'] / A['b'] / 4) * 4)) if id == 'gras_kurz' else (1024, 820)
        backe(f'{ARB}/zellen/{id}', 'abcd'[z], (0, -20, A['h'] / 2 - .004), (math.pi / 2, 0, 0), A['b'], A['h'], px, 32, .12)
        for o in neu: bpy.data.objects.remove(o)


def gras(id):
    """Büschel aus gebogenen Karten, die nach außen lehnen. Vier Streifen im Bild (2 × 2)."""
    leer(); A = GRAS[id]; obs = []; b, h = A['b'], A['h']
    for si, (name, n, k, weit) in enumerate(((f'{id}_a', 11, 1., .22), (f'{id}_b', 8, .82, .15), (f'{id}_c', 14, 1.12, .32))):
        rnd = random.Random(si * 11 + 3); karten = [((i + rnd.uniform(-.3, .3)) * 2.4, rnd.random() ** .6 * weit * (1 if i > 1 else 0), rnd.uniform(.75, 1.12) * k, rnd.uniform(.05, .32), rnd.randrange(4), rnd.choice((-1, 1))) for i in range(n)]
        for stufe, (zahl, sx, sy) in enumerate(((n, 2, 3), (round(n * .6), 1, 2), (3, 1, 1))):
            N = Netz()
            for w, r, s, lehn, z, sp in karten[:zahl]:
                aus = np.array([math.cos(w), math.sin(w), 0]); q = np.array([-aus[1], aus[0], 0]); f = 1.25 if stufe == 2 else 1.1 if stufe == 1 else 1
                P, Nn, U = [], [], []
                for x in np.linspace(-.5, .5, sx + 1):
                    zp, zn, zu = [], [], []
                    for y in np.linspace(0, 1, sy + 1):
                        zp.append(aus * (r + (lehn * y ** 1.7 - .22 * (1 - (2 * x) ** 2) * .3) * h * s) + q * x * b * s * f + np.array([0, 0, h * s * (y * (1 - .25 * lehn * y)) - .012])); zn.append(aus * .3 + q * x * .5 + np.array([0, 0, 1.]))
                        zu.append(((z % 2 + .5 + sp * x * .985) / 2, 1 - (z // 2 + 1 - .003 - y * .99) / 2))
                    P.append(zp); Nn.append(zn); U.append(zu)
                N.gitter(P, Nn, U, 0)
            obs.append(N.objekt(f'{name}_LOD{stufe}', [stoff(id)]))
    speichere(id, obs)


def pflanze(id):
    leer(); A = PFLANZEN[id]; q = A['q']; obs = []; ab = back_stoff('b', textur(q, q, 'diff'), textur(q, q, 'alpha'), textur(q, q, 'nor_gl'))
    for si, (name, s) in enumerate(A['sorten'].items()):
        rnd = random.Random(si * 7 + 2); n = s['n']; weit = s.get('weit', 0)
        plan = [(s['teile'][i % len(s['teile'])], (i * 2.4 + rnd.uniform(-.4, .4)), weit * math.sqrt((i + .15) / n) if n > 1 else 0, rnd.uniform(*s['gross']), rnd.uniform(0, 6.28)) for i in range(n)]; fertig = []
        for stufe, (endung, grenze, anteil) in enumerate(A['stufen']):
            da = plan[:max(1, round(n * anteil))]; N = Netz()
            for teil, w, r, g, dreh in da:
                o = hole(q, [teil + endung])[0]; verkleinere(o, grenze / len(da)); p, no, u, f = zerlege(o); bpy.data.objects.remove(o)
                aus = Vector((math.cos(w), math.sin(w), 0)); M = np.array((Matrix.Rotation(s.get('neig', .12) * r / (weit or 1), 3, Vector((-aus[1], aus[0], 0))) @ Matrix.Rotation(dreh, 3, 'Z')))
                p = p.copy(); p[:, 2] -= p[:, 2].min(); p = (p * g) @ M.T + np.array(aus) * r; no = no @ M.T
                no = no * (1 - A['hoch']) * np.sign(no[:, 2:3] + 1e-6) + np.array([0, 0, A['hoch'] * 1.4])
                if A.get('rund'): no = no * .5 + p / (np.linalg.norm(p, axis=1)[:, None] + 1e-6) * .6
                N.dazu(p, no, u, f, 0)
            fertig.append(N.objekt(f'{name}_LOD{stufe}', [stoff(id)]))
        v = np.array([p.co for p in fertig[0].data.vertices]); b = 2 * np.abs(v[:, :2]).max() * 1.01; H = v[:, 2].max() * 1.01; unten = .02 * H; gr = max(b, H + unten)
        fertig[0].data.materials[0] = ab; fernbild(id, name, fertig[0], H, b, 3, unten, (int(b / gr * 340 / 4) * 4, int((H + unten) / gr * 340 / 4) * 4)); fertig[0].data.materials[0] = stoff(id)
        fertig.append(fernkarten(name, H, b, 3, unten).objekt(f'{name}_LOD{len(fertig)}', [stoff(f'{name}_fern')])); obs += fertig
    speichere(id, obs)


if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--') + 1:]
    if a[0] == 'graszellen':
        for id in a[1:]: graszellen(id)
    else:
        for id in a: (gras if id in GRAS else pflanze)(id)
