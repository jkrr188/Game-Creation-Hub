"""Backt ganze Äste (Fichte, Kiefer, Laub) aus den kleinen Poly-Haven-Zweigen zu Zellen, die natur_bilder.py zu einem Bild legt."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from natur import *

ART = {
    'fichte': dict(q='fir_tree_01', platz='fir_tree_01_twig', teile=[f'fir_tree_01_twig_{x}_LOD1' for x in ('main_a', 'main_b', 'main_c', 'tip_d')], ton=(.95, 1.05, .95)),
    'kiefer': dict(q='pine_tree_01', platz='pine_tree_01_twig', teile=[f'pine_tree_01_twig_{x}_LOD1' for x in 'abcfg'], ton=(.95, 1.25, 1.15)),
    'laub': dict(q='tree_small_02', platz='tree_small_02_leaves', teile=[f'tree_small_02_leaves_{x}_LOD1' for x in 'abc'], ton=(1.05, 1.05, .8)),
}


def ast(z, art, teile, rinde, mitte, seite, laenge, breite, hoehe, keim):
    """Ein Ast in der Bildebene. seite = hängende Zweige von der Seite gesehen."""
    rnd = random.Random(keim); cx, cy = mitte

    def zweig(x, y, winkel, lg, zz):
        o = rnd.choice(teile); k = bpy.data.objects.new('z', o.data); z.append(k); bpy.context.scene.collection.objects.link(k)
        s = lg / o['lang']
        k.matrix_world = Matrix.Translation((x, y, zz)) @ Matrix.Rotation(winkel, 4, 'Z') @ Matrix.Rotation(rnd.uniform(-.35, .35), 4, 'Y') @ Matrix.Rotation(rnd.uniform(-.15, .25), 4, 'X') @ Matrix.Diagonal((s * rnd.choice((-1, 1)), s, s, 1)) @ Matrix.Translation(-Vector(o['fuss']))

    def holz(l, r0):
        n = Netz(); k = len(l); n.rohr([(a, b, -.02) for a, b in l], [r0 * (1 - .85 * i / (k - 1)) for i in range(k)], 5, 0); z.append(n.objekt('holz', [rinde]))

    if art == 'laub':
        # Hauptast mit Seitenästen, daran die kleinen Blattzweige.
        L = laenge; bieg = rnd.uniform(-.08, .08)
        achse = lambda t: (cx + bieg * L * math.sin(t * 3), cy - L / 2 + t * L * .7)
        holz([achse(t / 8) for t in range(9)], .011 * L)
        seiten = 9
        for i in range(seiten):
            t = .16 + .8 * i / (seiten - 1); x, y = achse(t); w = (1 if i % 2 else -1) * rnd.uniform(.65, 1.0) * (1 - .35 * t)
            lg = breite * .46 * (1 - .8 * abs(t - .4)) * rnd.uniform(.7, 1.05)
            pkt = [(x - math.sin(w) * lg * s, y + math.cos(w) * lg * s) for s in (0, .35, .7)]
            holz(pkt, .005 * L)
            for s, w2 in ((.25, .7), (.3, -.7), (.5, .8), (.55, -.8), (.72, 0.35), (.75, -.35)):
                zweig(x - math.sin(w) * lg * s, y + math.cos(w) * lg * s, w + w2 * rnd.uniform(.7, 1.2), L * rnd.uniform(.2, .27), rnd.uniform(-.1, .1))
        for w in (-.5, 0, .5): zweig(*achse(.93), w, L * .22, .1)
    elif seite:
        # Seitenansicht: Ast läuft nach rechts, die Zweige hängen wie ein Vorhang.
        lage = .40 if art == 'fichte' else -.2
        l = [(cx - breite / 2 + breite * .98 * t, cy + hoehe * (lage - .12 * math.sin(t * 2.2))) for t in np.linspace(0, 1, 10)]
        holz(l, .022 * breite / 3)
        n = 17 if art == 'fichte' else 15
        for i in range(n):
            t = .08 + .88 * i / (n - 1); x = cx - breite / 2 + breite * .97 * t; y = cy + hoehe * (lage - .12 * math.sin(t * 2.2))
            if art == 'fichte':
                zweig(x, y, math.pi - rnd.uniform(-.1, .55), hoehe * rnd.uniform(.5, .82) * (1 - .35 * t), rnd.uniform(-.1, .1))
                if i % 2: zweig(x, y, -math.pi / 2 - rnd.uniform(-.3, .3), hoehe * .42, .1)
            elif t > .3:
                zweig(x, y - .1 * hoehe, -rnd.uniform(-.2, 1.2), hoehe * rnd.uniform(.45, .62), rnd.uniform(-.1, .1))
                zweig(x, y, -math.pi / 2 - rnd.uniform(-.2, .8), hoehe * rnd.uniform(.4, .5), rnd.uniform(-.1, .1))
        zweig(*l[-2], -math.pi / 2, hoehe * .4, .05)
    else:
        L = laenge; bieg = rnd.uniform(-.05, .05); achse = lambda t: (cx + bieg * L * math.sin(t * 3.1), cy - L / 2 + t * L * (.9 if art == 'fichte' else .8))
        holz([achse(t / 8) for t in range(9)], .008 * L)
        n = 15 if art == 'fichte' else 12
        for i in range(n):
            t = (.12 if art == 'fichte' else .3) + (.8 if art == 'fichte' else .62) * i / (n - 1); x, y = achse(t)
            for s in (-1, 1):
                if rnd.random() < (.06 if art == 'fichte' else .2): continue
                if art == 'kiefer': x, y = achse(min(.95, t + rnd.uniform(-.05, .05)))
                w = s * rnd.uniform(.75, 1.15) * (1.05 - .45 * t)
                lg = breite * .56 * min(1, .55 + 2.2 * (t - .1)) * (1.08 - .72 * t) * rnd.uniform(.78, 1.08)
                if art == 'kiefer':
                    lg = breite * .5 * (1.05 - .45 * t) * rnd.uniform(.8, 1.1)
                    a, b = x - math.sin(w) * lg * .45, y + math.cos(w) * lg * .45; holz([(x, y), (a, b)], .004 * L)
                    for w2 in (-.6, .1, .7): zweig(a, b, w + w2, lg * rnd.uniform(.5, .68), rnd.uniform(-.1, .12))
                    if rnd.random() < .5: zweig((x + a) / 2, (y + b) / 2, w + rnd.choice((-.7, .7)), lg * .5, .08)
                else: zweig(x, y, w, lg, rnd.uniform(-.12, .1))
        for w in (-.45, 0, .45): zweig(*achse(.9), w, L * (.17 if art == 'fichte' else .2), .1)


for art in sys.argv[sys.argv.index('--') + 1:]:
    leer(); A = ART[art]; q = A['q']; T = lambda a: textur(q, A['platz'], a)
    m = back_stoff('blatt', T('diff'), T('alpha'), T('nor_gl'), ton=A['ton']); rinde = back_stoff('rinde', grund=(.07, .05, .035) if art != 'laub' else (.1, .085, .06))
    teile = hole(q, A['teile'])
    for o in teile:
        for i in range(len(o.data.materials)): o.data.materials[i] = m if 'branch' not in o.data.materials[i].name else rinde
        v = np.array([p.co for p in o.data.vertices]); u = v[v[:, 1] < v[:, 1].min() + .03 * np.ptp(v[:, 1])].mean(0)
        o['fuss'] = u.tolist(); o['lang'] = float(np.ptp(v[:, 1])); o.hide_render = True; print(o.name, o['lang'], u)
    # Zellen: Name, Seitenansicht, Länge, Breite, Höhe (m), Bildpunkte
    zellen = {'fichte': [('a', 0, 3.0, 2.0, 3.0, (960, 1440)), ('b', 0, 3.0, 2.0, 3.0, (960, 1440)), ('s', 1, 3.0, 3.0, .9, (1920, 576))],
              'kiefer': [('a', 0, 2.4, 1.6, 2.4, (960, 1440)), ('b', 0, 2.4, 1.6, 2.4, (960, 1440)), ('s', 1, 3.0, 3.0, .9, (1920, 576))],
              'laub': [(c, 0, 1.5, 1.5, 1.5, (1008, 1008)) for c in 'abcd']}[art]
    for i, (n, seite, L, b, h, px) in enumerate(zellen):
        z = []; ast(z, art, teile, rinde, (0, 0), seite, L, b, h, 7 + i * 13)
        if os.path.exists(f'{ARB}/zellen/{art}/{n}_ao.png'):
            for o in z: bpy.data.objects.remove(o)
            continue
        for o in z: o.hide_render = False
        backe(f'{ARB}/zellen/{art}', n, (0, 0, 20), (0, 0, 0), b * 1.0, h * 1.0, px, 12, .12)
        for o in z: bpy.data.objects.remove(o)
