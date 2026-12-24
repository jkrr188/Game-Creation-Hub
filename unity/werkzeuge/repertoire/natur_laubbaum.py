"""Laubbäume und Büsche: Kronenform und Stamm aus dem Poly-Haven-Baum, Blätter als gebogene Ast-Karten, Äste als kürzester Baum durch die Laubballen.

blender … natur_laubbaum.py -- <id>…     Zweig-Bild ARB/atlas/laub_* muss da sein.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from natur import *
from natur_nadelbaum import fernkarten, fernbild

# form = Streckung (x, y, z), ballen = Größe der Laubballen (m, nach Streckung), karte = Länge einer Ast-Karte, stamm = Dreiecke je Stufe
J = dict(q='jacaranda_tree', voll='jacaranda_tree_LOD1', stamm='jacaranda_tree_trunk_LOD1', holz=('jacaranda_tree', 'jacaranda_tree_trunk'))
S = dict(q='tree_small_02', voll='tree_small_02_LOD1', stamm='tree_small_02_trunk', holz=('tree_small_02', 'tree_small_02'))
SE = 'searsia_lucida'
ARTEN = {
    'laubbaum_gross': dict(sorten={
        'laubbaum_gross_a': dict(J, form=(.74, .78, .88), ballen=1.18, karte=2.0, dreh=0, stufen=(5200, 1500, 350), keim=1),
        'laubbaum_gross_b': dict(J, form=(-.56, .60, .98), ballen=1.05, karte=1.9, dreh=2.1, stufen=(5200, 1500, 350), keim=2)}),
    'laubbaum_schlank': dict(sorten={
        'laubbaum_schlank_a': dict(S, form=(2.9, 2.5, 2.75), ballen=.92, karte=1.55, dreh=0, stufen=(3000, 900, 220), keim=3),
        'laubbaum_schlank_b': dict(S, form=(-1.9, 2.0, 2.1), ballen=.68, karte=1.2, dreh=1.3, stufen=(3000, 900, 220), keim=4)}),
    'busch_laub': dict(busch=1, sorten={
        'busch_laub_a': dict(q=SE, voll=SE + '_a_LOD2', form=(1.1, 1.1, .95), ballen=.29, karte=.62, dreh=0, keim=5),
        'busch_laub_b': dict(q=SE, voll=SE + '_b_LOD2', form=(1.25, 1.25, .85), ballen=.29, karte=.6, dreh=0, keim=6),
        'busch_laub_c': dict(q=SE, voll=SE + '_d_LOD2', form=(1.25, 1.3, .8), ballen=.23, karte=.5, dreh=0, keim=7)}),
}
ZELLE = {'a': (0, 0), 'b': (1, 0), 'c': (0, 1), 'd': (1, 1)}
uv = lambda z, x, y: ((ZELLE[z][0] + x) / 2, 1 - (ZELLE[z][1] + 1 - y) / 2)


def ballen(s, busch):
    """Laubflächen des Vorbilds zu Ballen zusammenfassen, daraus den Ast-Baum bauen."""
    o = hole(s['q'], [s['voll']])[0]; me = o.data
    F = np.array(s['form']); c, si = math.cos(s['dreh']), math.sin(s['dreh']); R = np.array([[c, -si, 0], [si, c, 0], [0, 0, 1]])
    mi = np.empty(len(me.polygons), np.int32); me.polygons.foreach_get('material_index', mi)
    ce = np.empty(len(me.polygons) * 3); me.polygons.foreach_get('center', ce); ce = ce.reshape(-1, 3)
    blatt = [i for i, m in enumerate(me.materials) if m and 'leaves' in m.name]; p = (ce[np.isin(mi, blatt)] * F) @ R.T
    bpy.data.objects.remove(o); bpy.data.meshes.remove(me)
    rng = np.random.default_rng(s['keim']); g = s['ballen']
    schl = np.floor(p / g + rng.random(3)).astype(int); _, inv, zahl = np.unique(schl, axis=0, return_inverse=True, return_counts=True); inv = inv.ravel()
    m = np.stack([np.bincount(inv, p[:, i]) for i in range(3)], 1) / zahl[:, None]
    m = m[zahl > np.percentile(zahl, 22)]
    return m


def stammnetz(s, ziel):
    o = hole(s['q'], [s['stamm']])[0]; n = dreiecke(o); mod = o.modifiers.new('d', 'DECIMATE'); mod.ratio = min(1, ziel / n); mod.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.modifier_apply(modifier='d')
    me = o.data; F = np.array(s['form']); c, si = math.cos(s['dreh']), math.sin(s['dreh']); R = np.array([[c, -si, 0], [si, c, 0], [0, 0, 1]])
    e = np.array([l.vertex_index for l in me.loops]); u = np.array([d.uv for d in me.uv_layers[0].data]); v = (np.array([x.co for x in me.vertices]) * F) @ R.T
    no = (np.array([x.normal for x in me.vertices]) / F) @ R.T
    # Punkte an Bildnähten trennen
    sch, inv = np.unique(np.column_stack([e, np.round(u * 8192)]), axis=0, return_inverse=True); inv = inv.ravel(); ve = sch[:, 0].astype(int)
    uu = np.zeros((len(sch), 2)); uu[inv] = u
    f = np.array([[inv[i] for i in p.loop_indices] for p in me.polygons if len(p.vertices) == 3])
    bpy.data.objects.remove(o); return v[ve], no[ve], uu, f


def baue(id, s, busch, m, plan, stufe, stamm):
    N = Netz(); mitte, halb = plan['mitte'], plan['halb']; rnd = random.Random(s['keim'] * 7)
    if stamm: N.dazu(*stamm, 0)
    eltern, r, wurzeln = plan['eltern'], plan['r'], plan['wurzeln']
    grenze = {0: 0, 1: .03 if not busch else .012, 2: .06 if not busch else .02}[stufe]
    for i, e in enumerate(eltern):
        if r[i] < grenze: continue
        a = wurzeln[i] if e < 0 else m[e]; b = m[i]; lg = np.linalg.norm(b - a); k = 4 if stufe == 0 else 2
        mitt = (a + b) / 2 + np.array([rnd.uniform(-.09, .09), rnd.uniform(-.09, .09), rnd.uniform(-.02, .12)]) * lg
        l = [a * (1 - t) ** 2 + 2 * mitt * t * (1 - t) + b * t * t for t in np.linspace(0, 1, k)]; ra = r[i] * 1.0 if e < 0 else min(r[e], r[i] * 1.25)
        N.rohr(l, np.linspace(ra, r[i] * .8, k), 5 if r[i] > .05 and stufe == 0 else 3, 1, kachel=1.0 if not busch else .4)
    fak = {0: 1., 1: 1.06, 2: 1.32}[stufe]; anteil = {0: 1., 1: .92, 2: .95 if len(m) > 500 else .92}[stufe]
    for i, p in enumerate(m):
        rr = random.Random(s['keim'] * 1000 + i)
        if rr.random() > anteil: continue
        aussen = (p - mitte) / halb; tiefe = np.linalg.norm(aussen); aussen /= tiefe + 1e-6
        zwei = 2 if stufe < 2 and tiefe > .55 else 1
        for d in range(zwei):
            ri = aussen * np.array([1, 1, .65]) + np.array([rr.uniform(-.75, .75), rr.uniform(-.75, .75), rr.uniform(-.35, .55)]) + np.array([0, 0, .12]); ri /= np.linalg.norm(ri)
            L = s['karte'] * fak * rr.uniform(.78, 1.15); q = np.cross(ri, [0, 0, 1.]); q /= np.linalg.norm(q) + 1e-6; roll = rr.uniform(-.7, .7); o2 = np.cross(q, ri); q, o2 = q * math.cos(roll) + o2 * math.sin(roll), o2 * math.cos(roll) - q * math.sin(roll)
            a = p - ri * L * (.42 if d == 0 else .25); z = rr.choice('abcd')
            ts = np.linspace(0, 1, {0: 3, 1: 2, 2: 2}[stufe]); P, Nn, U = [], [], []
            for sx in ((-1, 0, 1) if stufe < 2 else (-1, 1)):
                zp, zn, zu = [], [], []
                for t in ts:
                    pt = a + ri * L * t + q * sx * L * .5 - o2 * (.16 * abs(sx) * L * (.3 + t)) - np.array([0, 0, .16 * L * t * t])
                    n = (pt - mitte - np.array([0, 0, -.25 * halb[2]])) / halb; n = n / (np.linalg.norm(n) + 1e-6) + .28 * o2 * (1 if o2[2] > 0 else -1)
                    zp.append(pt); zn.append(n); zu.append(uv(z, .5 + sx * .49, .01 + .98 * t))
                P.append(zp); Nn.append(zn); U.append(zu)
            N.gitter(P, Nn, U, 2)
    return N


def plane(m, busch, stammpunkte, s):
    """Prim-Baum: jeder Ballen hängt am nächsten schon verbundenen Punkt; Dicke nach Zahl der Nachfolger."""
    n = len(m); lo, hi = m.min(0), m.max(0); mitte = (lo + hi) / 2; halb = (hi - lo) / 2
    if busch:
        rng = np.random.default_rng(s['keim']); w = np.linspace(0, 2 * math.pi, 7)[:-1] + rng.random(6); start = np.stack([np.cos(w), np.sin(w), w * 0], 1) * .09 * (halb[0] + halb[1]) * rng.uniform(.3, 1.2, 6)[:, None]
    else: start = stammpunkte
    D = np.linalg.norm(m[:, None] - start[None], axis=2); beste = D.min(1); wq = start[D.argmin(1)].copy(); eltern = np.full(n, -1); weg = np.zeros(n); offen = np.ones(n, bool); reihe = []
    kosten = beste.copy()
    while offen.any():
        i = np.where(offen)[0][np.argmin(kosten[offen])]; offen[i] = False; reihe.append(i); weg[i] = beste[i] + (weg[eltern[i]] if eltern[i] >= 0 else 0)
        d = np.linalg.norm(m - m[i], axis=1); k = d + .35 * weg[i]; besser = offen & (k < kosten); kosten[besser] = k[besser]; beste[besser] = d[besser]; eltern[besser] = i
    last = np.ones(n)
    for i in reihe[::-1]:
        if eltern[i] >= 0: last[eltern[i]] += last[i]
    r = (.016 if not busch else .006) * last ** .45 * (1 if busch else max(halb) / 7 + .3)
    return dict(mitte=mitte, halb=halb, eltern=eltern, r=r, wurzeln=wq)


if __name__ == '__main__':
    for id in sys.argv[sys.argv.index('--') + 1:]:
        leer(); A = ARTEN[id]; busch = 'busch' in A; zb = f'{ARB}/atlas/laub'; obs = []; e = next(iter(A['sorten'].values()))
        ho = None if busch else textur(*e['holz'][:2], 'diff')
        q, pl = (e['holz'] if not busch else (None, None))
        if q == 'jacaranda_tree': pl = 'jacaranda_tree_trunk'
        rq, rp = ('jacaranda_tree', 'jacaranda_tree_branches')
        back = {f'{id}_stamm': None if busch else back_stoff('b0', textur(q, pl, 'diff'), None, textur(q, pl, 'nor_gl'), ton=(.72, .78, .8)),
                'laub_rinde': back_stoff('b1', textur(rq, rp, 'diff'), None, None, ton=(.8, .82, .8)), 'laub_zweige': back_stoff('b2', zb + '_diff.png', zb + '_diff.png', zb + '_nor_gl.jpg')}
        for name, s in A['sorten'].items():
            m = ballen(s, busch); st = None if busch else [stammnetz(s, z) for z in s['stufen']]
            plan = plane(m, busch, None if busch else st[1][0][st[1][0][:, 2] > .3 * st[1][0][:, 2].max()], s); print(name, 'Ballen', len(m), flush=True)
            netze = [baue(id, s, busch, m, plan, k, st and st[k]) for k in range(3)]
            # Fuß in die Mitte, Unterkante auf 0 (Wurzeln etwas im Boden)
            v = np.concatenate(netze[0].p); fu = v[v[:, 2] < v[:, 2].min() + .06 * np.ptp(v[:, 2])][:, :2]; mx = (fu.min(0) + fu.max(0)) / 2
            for N in netze: N.stelle((-mx[0], -mx[1], -min(0, v[:, 2].min()) if busch else -v[:, 2].min()), boden=True)
            netze[0].mittig(2, (.002, .998)); fertig = [N.objekt(f'{name}_LOD{k}', [stoff(f'{id}_stamm'), stoff('laub_rinde'), stoff('laub_zweige')]) for k, N in enumerate(netze)]
            v = np.array([p.co for p in fertig[0].data.vertices]); b = 2 * np.abs(v[:, :2]).max() * 1.01; H = v[:, 2].max() * 1.005; unten = .01 * H
            mats = list(fertig[0].data.materials)
            for i, mm in enumerate(mats): fertig[0].data.materials[i] = back[mm.name]
            px = 512 if busch else 1024; gr = max(b, H + unten); fernbild(id, name, fertig[0], H, b, 3, unten, (int(b / gr * px / 4) * 4, int((H + unten) / gr * px / 4) * 4))
            for i, mm in enumerate(mats): fertig[0].data.materials[i] = mm
            fertig.append(fernkarten(name, H, b, 3, unten).objekt(f'{name}_LOD3', [stoff(f'{name}_fern')])); obs += fertig
        speichere(id, obs)
