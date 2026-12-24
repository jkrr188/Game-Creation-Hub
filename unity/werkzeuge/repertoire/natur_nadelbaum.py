"""Fichten und Kiefern: Stamm mit Wurzelanlauf, Astquirle, ganze Äste als gebogene Karten, 4 Stufen, Fernbild gebacken.

blender … natur_nadelbaum.py -- <id> [netz|fern]   erst „netz“ (backt auch die Fernbilder), Zweig-Bild muss in ARB/atlas liegen.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from natur import *

FA = {'a': (0, 0, 960, 1440), 'b': (960, 0, 960, 1440), 's': (0, 1440, 1920, 576)}   # Zellen im Zweig-Bild (px), Bild 1920 × 2016


def uv(zelle, x, y):
    """x, y in 0..1 innerhalb der Zelle, y nach oben."""
    a, b, w, h = FA[zelle]
    return ((a + x * w) / 1920, 1 - (b + (1 - y) * h) / 2016)


F, K = 'fichte', 'kiefer'
# h Höhe, r Kronenbreite (halb), kahl = Anteil Stamm ohne grüne Äste, dichte = Äste je Quirl, quirl = Abstand unten (m), neig = Astneigung unten/oben (Grad), luecke 0–1, d = Stammdicke
ARTEN = {
    'fichte_gross': dict(art=F, sorten={
        'fichte_gross_a': dict(h=24, r=4.4, kahl=.05, dichte=7.2, quirl=.44, neig=(-20, 42), luecke=.16, d=.46, keim=3),
        'fichte_gross_b': dict(h=20.5, r=3.2, kahl=.09, dichte=6.8, quirl=.4, neig=(-30, 35), luecke=.12, d=.38, keim=11),
        'fichte_gross_c': dict(h=27.5, r=4.9, kahl=.17, dichte=6.4, quirl=.5, neig=(-24, 38), luecke=.34, d=.54, keim=23)}),
    'fichte_mittel': dict(art=F, sorten={
        'fichte_mittel_a': dict(h=11.5, r=2.6, kahl=.035, dichte=6.6, quirl=.34, neig=(-12, 45), luecke=.14, d=.21, keim=5),
        'fichte_mittel_b': dict(h=8.6, r=1.95, kahl=.05, dichte=6.2, quirl=.32, neig=(-6, 48), luecke=.22, d=.16, keim=17)}),
    'fichte_jung': dict(art=F, sorten={
        'fichte_jung_a': dict(h=3.6, r=1.05, kahl=.03, dichte=6, quirl=.2, neig=(4, 50), luecke=.12, d=.07, keim=8),
        'fichte_jung_b': dict(h=2.1, r=.78, kahl=.03, dichte=5.5, quirl=.15, neig=(10, 52), luecke=.2, d=.045, keim=29)}),
    'kiefer_gross': dict(art=K, sorten={
        'kiefer_gross_a': dict(h=22, r=3.6, kahl=.46, dichte=4.2, quirl=.78, neig=(-2, 40), luecke=.22, d=.44, keim=4),
        'kiefer_gross_b': dict(h=18, r=3.9, kahl=.36, dichte=4, quirl=.84, neig=(-8, 36), luecke=.3, d=.42, keim=31)}),
}


def astlinie(a, art, mitte, faktor=1.):
    """Astlinie: geht mit seiner Neigung los, hängt durch, die Spitze zieht wieder nach oben."""
    L = a['L'] * faktor; fuss = a['fuss'] if 'fuss' in a else mitte(a['z']); aus = np.array([math.cos(a['w']), math.sin(a['w']), 0]); hoch = np.array([0, 0, 1.])
    hang = (.17 if art == F else .06) * L * a['biege'] * (1 - .8 * a['k']); spitz = (.075 + .05 * a['k'] if art == F else .05) * L * a['biege']
    return lambda t: fuss + aus * (L * t * math.cos(a['ng'])) + hoch * (L * t * math.sin(a['ng']) - hang * math.sin(math.pi * min(1, t * .9)) + spitz * t ** 3)


def plane_baum(s, art):
    """Alle Äste einmal auswürfeln, damit jede Stufe denselben Baum zeigt."""
    r = random.Random(s['keim']); H = s['h']
    schief = (r.uniform(-.012, .012) * H, r.uniform(-.012, .012) * H); ph = r.uniform(0, 6)
    mitte = lambda z: np.array([schief[0] * (z / H) ** 1.6 + .006 * H * math.sin(z / H * 5 + ph) * z / H, schief[1] * (z / H) ** 1.6 + .005 * H * math.cos(z / H * 4 + ph) * z / H, z])
    dick = lambda z: max(.006, s['d'] * .5 * ((1 - z / H) ** .85 * .93 + .012))
    loch = [(r.uniform(s['kahl'], .85), r.uniform(0, 6.28), r.uniform(.05, .11), r.uniform(.5, 1.1)) for _ in range(int(22 * s['luecke']))]
    aeste = []; z = s['kahl'] * H + .02 * H; dreh = 0
    while z < H * .985:
        t = z / H; k = max(0, (t - s['kahl']) / (1 - s['kahl']))
        if art == F: rad = s['r'] * min(1, .62 + 3.2 * k) * (1 - k) ** .74 * (1 + .1 * math.sin(k * 17 + s['keim'])) + .008 * H * (1 - k * .5)
        else: rad = s['r'] * (math.sin(math.pi * min(1, .16 + .84 * k) ** .72) ** .75 * .95 + .13)
        rad *= r.uniform(.84, 1.1)
        n = max(3, round(s['dichte'] * r.uniform(.85, 1.2) * (1 if k < .8 else .75))); dreh += r.uniform(.4, 1.0)
        for i in range(n):
            w = dreh + (i + r.uniform(-.28, .28)) * 2 * math.pi / n
            zz = z + r.uniform(-.35, .35) * s['quirl'] * (1 - .6 * k)
            if any(abs(zz / H - a) < c and abs((w - b + math.pi) % (2 * math.pi) - math.pi) < d for a, b, c, d in loch) and r.random() < .85: continue
            if r.random() < s['luecke'] * .35: continue
            L = rad * r.uniform(.55, 1.2) * (1.12 if r.random() < .08 else 1)
            ng = math.radians(s['neig'][0] + (s['neig'][1] - s['neig'][0]) * k ** (1.15 if art == F else .8) + r.uniform(-14, 12))
            aeste.append(dict(z=min(zz, H * .985), w=w, L=max(L, .035 * H * .5), ng=ng, k=k, zelle=r.choice('ab'), sp=r.random() < .5, roll=r.uniform(-.25, .25), rang=r.random(), biege=r.uniform(.7, 1.3)))
        if art == K:  # Kiefer: Seitenäste am äußeren Astdrittel ergeben die typischen Nadelwolken
            for a in [a for a in aeste if a['z'] >= z - s['quirl'] and 'fuss' not in a and a['L'] > 1.1 and not a.get('kinder')]:
                a['kinder'] = 1; h = astlinie(a, art, mitte)
                for t, sp in ((.42, -1), (.58, 1), (.74, -1)):
                    if r.random() < .22: continue
                    aeste.append(dict(a, fuss=h(t), w=a['w'] + sp * r.uniform(.5, 1.0), L=a['L'] * r.uniform(.38, .56), ng=a['ng'] * .5 + r.uniform(0, .45), zelle=r.choice('ab'), rang=r.random(), roll=r.uniform(-.3, .3), biege=r.uniform(.7, 1.3)))
        z += s['quirl'] * (1 - .62 * k) * r.uniform(.8, 1.2)
    tot = []
    for i in range(int((s['kahl'] * 60 if art == F else s['kahl'] * 34)) if H > 6 else 0):
        tot.append(dict(z=r.uniform(.08, max(s['kahl'], .1) + .04) * H, w=r.uniform(0, 6.28), L=r.uniform(.3, 1.5) * (1 if art == F else .8), ng=math.radians(r.uniform(-30, 5))))
    return dict(mitte=mitte, dick=dick, aeste=aeste, tot=tot, wurzel=[(r.uniform(-.25, .25) + i * 2 * math.pi / 6, r.uniform(.5, 1.1)) for i in range(6)])


def baue(name, s, art, plan, stufe):
    H = s['h']; N = Netz(); mitte, dick = plan['mitte'], plan['dick']
    kl = np.clip(H / 14, .25, 1)
    # Stamm
    ringe, seiten = {0: (26, 18), 1: (12, 9), 2: (6, 5)}[stufe]
    if H < 5: ringe, seiten = {0: (12, 8), 1: (7, 5), 2: (4, 3)}[stufe]
    zs = np.concatenate([[-.03 * H * .5], np.linspace(0, 1, ringe) ** 1.5 * H * .995])
    def wz(a, i):
        zz = max(0, zs[i]); fuss = math.exp(-zz / (s['d'] * 1.1))
        return 1 + fuss * (.35 + .75 * sum(st * max(0, math.cos(a - w0)) ** 7 for w0, st in plan['wurzel'])) + .035 * math.sin(3 * a + zz * 1.7) * (stufe == 0)
    N.rohr([mitte(max(z, 0)) + np.array([0, 0, min(z, 0)]) for z in zs], [dick(max(z, 0)) for z in zs], seiten, 0, kachel=1.6 if H > 6 else .8, umf=max(1, round(s['d'] * 3.1416 / .8)), wurzel=wz)
    aeste = plan['aeste']; faktor = 1.
    if stufe == 1: aeste = [a for a in aeste if a['rang'] < .86 or a['k'] > .9]; faktor = 1.05
    if stufe == 2: aeste = [a for a in aeste if a['rang'] < .66 or a['k'] > .93]; faktor = 1.2
    schnitt = {0: 4, 1: 2, 2: 2}[stufe]
    zmitte = (s['kahl'] * .7 + .3) * H
    for a in aeste:
        L = a['L'] * faktor; aus = np.array([math.cos(a['w']), math.sin(a['w']), 0]); quer = np.array([-aus[1], aus[0], 0]); hoch = np.array([0, 0, 1.])
        linie = astlinie(a, art, mitte, faktor)
        # Karte von oben: zwei Hälften, zum Rand hin hängend (Dach).
        breit = L * (.36 if art == F else .37) * (1.12 if L < 1.2 else 1); dach = (.34 if art == F else .1) * breit * (1.15 - a['k'])
        ts = np.linspace(.0, 1, schnitt + 1); P, Nn, U = [], [], []
        for q in (-1, 0, 1):
            zp, zn, zu = [], [], []
            for t in ts:
                p = linie(t) + quer * (q * breit) - hoch * (abs(q) * dach * (.4 + .9 * t)) + hoch * (q * a['roll'] * breit)
                rad = p - mitte(min(max(p[2], 0), H)); rad[2] = 0; rad /= np.linalg.norm(rad) + 1e-6
                n = rad * (.75 if art == F else .55) + hoch * (.62 + .5 * a['k']) + quer * q * .25
                if art == K: n = n * .6 + .5 * (p - np.array([0, 0, zmitte])) / (.4 * H)
                zp.append(p); zn.append(n); zu.append(uv(a['zelle'], .5 + q * .485, .01 + .98 * t))
            P.append(zp); Nn.append(zn); U.append(zu)
        N.gitter(P, Nn, U, 1)
        # Seitenkarte: hängende Zweige unter dem Ast.
        if stufe < 2 or a['rang'] < .34:
            h = L * (.37 if art == F else .28); teil = {0: 3, 1: 2, 2: 1}[stufe]; ts = np.linspace(0, 1, teil + 1); s2 = 1 if a['sp'] else -1
            oben, unten = (.24, .80) if art == F else (.9, .28)
            P, Nn, U = [], [], []
            for v in (0, 1):
                zp, zn, zu = [], [], []
                for t in ts:
                    p = linie(t) + hoch * h * (-unten if v == 0 else oben * .8) + quer * (s2 * .12 * h * (1 - v))
                    zp.append(p); zn.append(quer * s2 * .45 + hoch * .65 + aus * .45); zu.append(uv('s', .01 + .98 * t, .03 + .94 * v))
                P.append(zp); Nn.append(zn); U.append(zu)
            N.gitter(P, Nn, U, 1)
        # Holz des Astes
        if stufe < 2 and L > (.9 if stufe == 0 else 1.6) and (art == K or stufe == 0):
            n = 4 if stufe == 0 else 3
            r0 = min(dick(a['z']) * .55, .0165 * L + .006); N.rohr([linie(t) for t in np.linspace(0, .72, n)], [r0 * (1 - .8 * i / (n - 1)) for i in range(n)], 4 if stufe == 0 and art == K else 3, 0, kachel=.8)
    if stufe < 2:
        for a in plan['tot'][::1 + stufe]:
            aus = np.array([math.cos(a['w']), math.sin(a['w']), 0]); f = mitte(a['z']); l = [f + aus * a['L'] * t * math.cos(a['ng']) + np.array([0, 0, a['L'] * (t * math.sin(a['ng']) - .15 * t * t)]) for t in (0, .5, 1)]
            N.rohr(l, [.016, .01, .003], 3, 0, kachel=.8)
        # Wipfeltrieb
    if art == F or stufe < 2:
        top = mitte(H * (.955 if art == F else .93)); lg = .062 * H if art == F else .06 * H
        for i in range(3 if stufe < 2 else 2):
            w = i * math.pi / (3 if stufe < 2 else 2); q = np.array([math.cos(w), math.sin(w), 0]); b = lg * .33
            P = [[top + q * sx * b + np.array([0, 0, t * lg]) for t in (0, 1)] for sx in (-1, 1)]; n0 = np.array([-q[1], q[0], 0])
            N.gitter(P, [[n0 * .5 + np.array([0, 0, .8])] * 2] * 2, [[uv('a', .5 + sx * .48, .02 + .96 * t) for t in (0, 1)] for sx in (-1, 1)], 1)
    return N


def fernkarten(name, H, b, ansichten, unten):
    """Gekreuzte Karten, jede mit ihrem eigenen Bild; Normalen leicht nach oben."""
    N = Netz()
    for i in range(ansichten):
        w = math.pi * i / ansichten; q = np.array([math.cos(w), math.sin(w), 0]); n = np.array([math.sin(w), -math.cos(w), 0]) * .12 + np.array([0, 0, 1.])  # fast gleich für alle Karten, sonst sieht man die Kreuzung
        zz = np.linspace(-unten, H, 3)
        N.gitter([[q * sx * b / 2 + np.array([0, 0, z]) for z in zz] for sx in (-1, 1)], [[n] * 3] * 2, [[((i + .5 + sx * .5) / ansichten, (z + unten) / (H + unten)) for z in zz] for sx in (-1, 1)], 0)
    return N


def fernbild(id, name, o, H, b, ansichten, unten, px):
    if os.environ.get('NATUR_OHNE_FERN'): return  # Fernbilder von vorher behalten, nur Netze neu schreiben
    for x in bpy.context.scene.objects: x.hide_render = x is not o
    for i in range(ansichten):
        w = math.pi * i / ansichten; n = Vector((math.sin(w), -math.cos(w), 0))
        ort = n * 60 + Vector((0, 0, (H - unten) / 2)); backe(f'{ARB}/fern/{id}', f'{name}_{i}', ort, (math.pi / 2, 0, w), b, H + unten, px, 16, .8)


if __name__ == '__main__':
    for id in sys.argv[sys.argv.index('--') + 1:]:
        leer(); A = ARTEN[id]; art = A['art']; obs = []
        q, pl = {F: ('fir_tree_01', 'fir_tree_01_bark'), K: ('pine_tree_01', 'pine_tree_01_bark')}[art]
        zb = f'{ARB}/atlas/{art}'
        back = [back_stoff('b0', textur(q, pl, 'diff'), None, textur(q, pl, 'nor_gl')), back_stoff('b1', zb + '_diff.png', zb + '_diff.png', zb + '_nor_gl.jpg')]
        for name, s in A['sorten'].items():
            plan = plane_baum(s, art); H = s['h']; fertig = []
            for stufe in range(3):
                N = baue(name, s, art, plan, stufe); N.stelle(boden=True)
                if stufe == 0: N.mittig(1, (.002, .998))
                o = N.objekt(f'{name}_LOD{stufe}', [stoff(f'{art}_rinde'), stoff(f'{art}_zweige')]); fertig.append(o)
            v = np.array([p.co for p in fertig[0].data.vertices]); b = 2 * np.abs(v[:, :2]).max() * 1.02; top = v[:, 2].max() * 1.004; unten = .01 * H
            mats = list(fertig[0].data.materials)
            for i, m in enumerate(mats): fertig[0].data.materials[i] = back[0 if 'rinde' in m.name else 1]
            hoch = 1024; fernbild(id, name, fertig[0], top, b, 3, unten, (int(round(b / (top + unten) * hoch / 4) * 4), hoch))
            for i, m in enumerate(mats): fertig[0].data.materials[i] = m
            fertig.append(fernkarten(name, top, b, 3, unten).objekt(f'{name}_LOD3', [stoff(f'{name}_fern')])); obs += fertig
        speichere(id, obs)
