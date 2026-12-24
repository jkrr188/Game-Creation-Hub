#!/usr/bin/env python3
"""Baut die Trümmer des Unity-Repertoires: Ziegel- und Betonbrocken, Schutthaufen, Platte, Balken, Bretter, Glas, Blech.

  python3 truemmer.py [id ...]   Formen als Abstandsfelder rechnen -> Netz -> Blender (Detailstufen, UVs, FBX, Vorschau) -> Tafel, Auswahl

Bruchflächen sind echte Geometrie: jedes Stück ist ein Abstandsfeld (Quader, geschnitten mit rauen Bruchebenen),
marching cubes macht daraus das Netz. Jede Fläche weiß, von welcher Ebene sie stammt; danach richten sich UV und Bildbereich.
Bildbereiche je Satz: ein 2k-Atlas, PX_M Pixel je Meter, alle Stücke in echtem Maßstab. Braucht numpy, scipy, scikit-image, opencv, Blender.
"""
import json, math, os, pickle, subprocess, sys, zlib
from pathlib import Path
import numpy as np

HIER = Path(__file__).resolve(); REPO = HIER.parents[3]
EIGEN = REPO / 'unity/GameCreationHub/Assets/Basis/Repertoire/Eigen'
TMP = Path(os.environ.get('TRUEMMER_TMP', '/tmp/dt/truemmer'))
BLENDER = os.environ.get('BLENDER', '/opt/blender/blender')

# Atlas je Satz: Bereich -> (x0, y0, x1, y1) in UV (v nach oben), Meter je UV-Einheit
SAETZE = {
    'ziegelbrocken': dict(m=1.0, b={'haut': (0, .5, 1, 1), 'bruch': (0, 0, .62, .5), 'moertel': (.62, 0, 1, .5)}),
    'betonbrocken': dict(m=1.4, b={'haut': (0, .55, 1, 1), 'bruch': (0, .06, 1, .55), 'stahl': (0, 0, 1, .06)}),
    'schutthaufen': dict(m=2.0, b={'haut': (0, 0, .25, .5), 'bruch': (.25, 0, .5, .5), 'betonhaut': (.5, 0, .75, .5), 'beton': (.75, 0, 1, .5), 'staub': (0, .5, 1, 1)}),
    'betonplatte_gebrochen': dict(m=2.0, b={'haut': (0, .4, 1, 1), 'bruch': (0, .06, 1, .4), 'stahl': (0, 0, 1, .06)}),
    'dachbalken_verkohlt': dict(m=1.4, b={'haut': (0, 0, .75, 1), 'bruch': (.75, 0, 1, 1)}),
    'bretter_zersplittert': dict(m=1.8, b={'haut': (0, 0, .8, 1), 'bruch': (.8, 0, 1, 1)}),
    'glasscherben': dict(m=.6, b={'haut': (0, .1, 1, 1), 'bruch': (0, 0, 1, .1)}),
    'blech_verbogen': dict(m=1.6, b={'haut': (0, 0, 1, 1)}),
}
INFO = {
    'ziegelbrocken': ('Ziegelbrocken', 'ziegel stein brocken trümmer schutt brick rubble debris chunk', 'Lose Ziegel, Hälften und Stücke mit Mörtel zum Streuen vor Einschusslöchern und Ruinen. Für dichte Haufen schutthaufen nehmen.', ['red_brick_03', 'brown_mud_03', 'rough_concrete', 'rubble'], 25.),
    'betonbrocken': ('Betonbrocken', 'beton stein brocken trümmer schutt bewehrung concrete rubble debris chunk rebar', 'Raue Brocken, drei davon mit verbogenem Stahl. Neben Kratern, Betonsperren, Brücken. Nicht für Ziegelruinen allein.', ['concrete_wall_007', 'rubble', 'concrete_debris', 'rusty_metal_04'], 35.),
    'schutthaufen': ('Schutthaufen klein, mittel, groß', 'schutt haufen trümmer ziegel beton rubble pile heap debris', 'Fertige Kegel aus Staub, Ziegeln und Beton (1,2 / 2,4 / 4 m) an Hauswänden und als Deckung. Rand mit kies_kante und losen Brocken weich machen.', ['red_brick_03', 'brown_mud_03', 'concrete_wall_007', 'rubble', 'concrete_debris'], 90.),
    'betonplatte_gebrochen': ('Betonplatte gebrochen', 'beton platte decke bruch bewehrung concrete slab broken rebar', 'Zwei gegeneinander verkippte Deckenstücke mit heraushängendem Stahl; Deckung, Straßensperre, eingestürzte Decke.', ['concrete_wall_007', 'rubble', 'rusty_metal_04'], 90.),
    'dachbalken_verkohlt': ('Dachbalken verkohlt', 'balken holz verkohlt verbrannt dach charred burned beam timber', 'Drei angebrannte Balken für Brandruinen und Barrikaden; schräg an Haufen lehnen. Nicht für heile Dachstühle.', ['rough_wood', 'burned_ground_01'], 60.),
    'bretter_zersplittert': ('Bretter zersplittert', 'brett bretter holz splitter kaputt planks wood broken splinter', 'Fünf gebrochene Bretter für vernagelte Fenster, Barrikaden, Zäune.', ['weathered_brown_planks', 'rough_wood'], 40.),
    'glasscherben': ('Glasscherben', 'glas scherben fenster splitter glass shards broken', 'Scherben zum Streuen unter kaputten Fenstern. Undurchsichtig gerechnet (dunkles, glänzendes Fensterglas), nicht als stehende Scheibe.', ['dirty_concrete', 'worn_mossy_plasterwall'], 14.),
    'blech_verbogen': ('Blech verbogen', 'blech wellblech metall rost verbogen sheet metal bent corrugated', 'Zwei Wellbleche und ein Glattblech, zerknittert und rostig; Barrikaden, Dachreste, Hinterhöfe.', ['rusty_metal_04', 'rusty_metal_sheet'], 60.),
}


# ================================================================= Stufe 1: Formen (System-Python)
def formen(ids):
    sys.path.insert(0, str(HIER.parent)); import decals as D, cv2
    from skimage.measure import marching_cubes
    from scipy import ndimage as nd
    TMP.mkdir(parents=True, exist_ok=True)
    relief = {k: cv2.GaussianBlur(D.bild(k, 'disp'), (0, 0), 2.) for k in ('rubble', 'brown_mud_03', 'rough_concrete', 'burned_ground_01')}
    def rl(k, u, v, meter):   # Relief aus dem Scan auf der Ebene, Mittel 0
        a = relief[k]; n = a.shape[0]; f = n / D.METER[k] / meter; x, y = np.mod(u * f, n), np.mod(v * f, n); i, j = np.floor(x).astype('i4'), np.floor(y).astype('i4'); x, y = (x - i).astype('f4'), (y - j).astype('f4'); i %= n; j %= n; i1, j1 = (i + 1) % n, (j + 1) % n
        return (a[j, i] * (1 - x) + a[j, i1] * x) * (1 - y) + (a[j1, i] * (1 - x) + a[j1, i1] * x) * y - .5
    def basis(n):
        n = np.array(n, float); n /= np.linalg.norm(n); h = np.array([0, 0, 1.]) if abs(n[2]) < .8 else np.array([1., 0, 0]); t = np.cross(h, n); t /= np.linalg.norm(t); return n, t, np.cross(n, t)

    def huelle(F, sp):   # Rand immer außen (keine Löcher), Flächen zeigen immer nach außen
        for i in range(3):
            for k in (0, -1): z = [slice(None)] * 3; z[i] = k; F[tuple(z)] = np.maximum(F[tuple(z)], sp[1] * .5)
        v, f, _, _ = marching_cubes(F, 0, spacing=sp); a, b, c = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]
        return v, (f if np.einsum('ij,ij->i', a - v.mean(0), np.cross(b - v.mean(0), c - v.mean(0))).sum() > 0 else f[:, ::-1])
    def netz(ebenen, lo, hi, vox, kerben=(), glatt=.0):
        """ebenen: (Normale, Abstand, Bereich, Rauheit m, Scan, Scanmaß). Schnittmenge aller Halbräume."""
        g = [np.arange(l - 3 * vox, h + 4 * vox, vox, dtype='f4') for l, h in zip(lo, hi)]; P = np.stack(np.meshgrid(*g, indexing='ij'), -1); F = np.full(P.shape[:3], -9., 'f4'); tab = []
        rng = np.random.default_rng(len(ebenen) + int(1000 * abs(sum(e[1] for e in ebenen))))
        def feldwert(e, Q):
            n, t, b = basis(e[0]); w = Q @ n - e[1]
            if e[3]: o = e[6] if len(e) > 6 else (0, 0); u, v = Q @ t + o[0], Q @ b + o[1]; r = rl(e[4], u, v, e[5]) + .45 * rl(e[4], v * 2.7 + 3, u * 2.7, e[5]); w = w + 2 * e[3] * r
            return w
        for e in ebenen: F = np.maximum(F, feldwert(e, P))
        if glatt: F = nd.gaussian_filter(F, glatt / vox)
        for m, r in kerben: F = np.maximum(F, r - np.linalg.norm((P - m) * [1, 1, 1.4], axis=-1) + .25 * r * rl('rubble', P[..., 0] * 1. + P[..., 2], P[..., 1] + .3, .6))
        v, f = huelle(F, (vox,) * 3); v += [a[0] for a in g]
        c = v[f].mean(1); W = np.stack([feldwert(e, c) for e in ebenen], 1)
        if kerben: K = np.stack([r - np.linalg.norm((c - m) * [1, 1, 1.4], axis=-1) + .0 for m, r in kerben], 1).max(1); kerb = K > W.max(1) - vox * .3
        art = W.argmax(1)
        tab = [(basis(e[0]), e[2]) for e in ebenen]
        if kerben: k0 = len(tab); tab += [(basis(b), 'bruch' if any(e[2] == 'bruch' for e in ebenen) or True else 'haut') for b in ((1, .3, .2), (-.3, 1, .2), (.1, .2, 1))]; art = np.where(kerb, k0 + 2, art)
        # größte zusammenhängende Insel behalten
        return dict(v=v.astype('f4'), f=f.astype('i4'), art=art.astype('i4'), tab=tab)
    def quader(a, b, c, haut='haut', rauh=.0012, scan='rough_concrete'):
        return [((s if i == 0 else 0, s if i == 1 else 0, s if i == 2 else 0), m, haut, rauh, scan, .8, (i * .3 + s, i * .7)) for i, m in enumerate((a / 2, b / 2, c / 2)) for s in (1, -1)]
    T = {}
    def rohr(p, r, ecken=6, bereich='stahl'):   # Stahlstab entlang Punkten
        p = np.array(p, float); n = len(p); t = np.gradient(p, axis=0); t /= np.linalg.norm(t, axis=1, keepdims=True); h = np.array([.3, .2, 1.]); a = np.cross(t, h); a /= np.linalg.norm(a, axis=1, keepdims=True); b = np.cross(t, a)
        w = np.arange(ecken) / ecken * 2 * np.pi; v = (p[:, None] + r * (np.cos(w)[None, :, None] * a[:, None] + np.sin(w)[None, :, None] * b[:, None])).reshape(-1, 3); v = np.r_[v, p[:1], p[-1:]]
        f, uv = [], []; l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
        for i in range(n - 1):
            for k in range(ecken):
                q = [i * ecken + k, i * ecken + (k + 1) % ecken, (i + 1) * ecken + (k + 1) % ecken, (i + 1) * ecken + k]; u = [(l[i], k), (l[i], k + 1), (l[i + 1], k + 1), (l[i + 1], k)]
                for z in ((0, 1, 2), (0, 2, 3)): f.append([q[x] for x in z]); uv.append([(u[x][0], u[x][1] / ecken * 2 * np.pi * r) for x in z])
        for e, i in ((n * ecken, 0), (n * ecken + 1, n - 1)):
            for k in range(ecken): q = [i * ecken + k, i * ecken + (k + 1) % ecken]; f.append([e, *(q if i else q[::-1])]); uv.append([(0, 0), (r, 0), (0, r)])
        return dict(v=v.astype('f4'), f=np.array(f, 'i4'), uv=np.array(uv, 'f4'), bereich=bereich)
    def stab(rng, start, richtung, l, r, knick=.5, n=9):
        p = [np.array(start, float)]; d = np.array(richtung, float); d /= np.linalg.norm(d); kr = rng.normal(0, knick, 3) / n
        for i in range(n): d = d + kr * (1 + .5 * (i > n // 2)); d /= np.linalg.norm(d); p.append(p[-1] + d * l / n)
        return rohr(p, r)

    # ---- Ziegel: Reichsformat 250 x 120 x 65
    Z = {}
    def ziegel(name, schnitte, kerben=(), moertel=(), mass=(.25, .12, .065), vox=.0026):
        rng = np.random.default_rng(zlib.crc32(name.encode())); e = quader(*mass, rauh=.0016)
        for n, d in schnitte: e.append((n, d, 'bruch', .007, 'brown_mud_03', .5, tuple(rng.random(2))))
        teile = [netz(e, [-m / 2 for m in mass], [m / 2 for m in mass], vox, [(np.array(m), r) for m, r in kerben], .0016)]
        for (x0, x1), (y0, y1), dick, seite in moertel:   # Mörtelplacken auf Lagerfläche
            z = mass[2] / 2; mx, my = (x0 + x1) / 2, (y0 + y1) / 2; m = [((s if i == 0 else 0, s if i == 1 else 0, 0), s * o + h, 'moertel', .012, 'rubble', .5, tuple(rng.random(2))) for i, (o, h) in enumerate((((mx), (x1 - x0) / 2), ((my), (y1 - y0) / 2))) for s in (1, -1)]
            m += [((0, 0, 1), z + dick if seite > 0 else -z + .004, 'moertel', .006, 'rubble', .5, tuple(rng.random(2))), ((0, 0, -1), -z + .004 if seite > 0 else z + dick, 'moertel', .006, 'rubble', .5, tuple(rng.random(2)))]
            for n, d in schnitte: m.append((n, d + .003, 'moertel', .008, 'rubble', .5, tuple(rng.random(2))))
            teile.append(netz(m, (x0 - .01, y0 - .01, z - .01 if seite > 0 else -z - dick - .01), (x1 + .01, y1 + .01, z + dick + .01 if seite > 0 else -z + .01), vox, (), .0012))
        Z[name] = teile
    if {'ziegelbrocken', 'schutthaufen'} & set(ids):
        ziegel('ziegel_ganz_a', [], [((.125, .06, .033), .022), ((-.12, -.06, .03), .016), ((.02, .063, -.034), .015)])
        ziegel('ziegel_ganz_b', [((.8, .5, .35), .137)], [((-.125, .05, -.03), .02)], [((-.11, .06), (-.055, .058), .012, 1)])
        ziegel('ziegel_halb_a', [((1, .22, .1), .012)], [((-.12, .06, .03), .02)])
        ziegel('ziegel_halb_b', [((-1, .35, -.25), .022)], [((.124, -.06, -.03), .018)], [((.0, .12), (-.058, .05), .013, -1)])
        ziegel('ziegel_dreiviertel', [((1, -.4, .3), .062)], [((-.1, .06, .03), .014)], [((-.12, .0), (-.05, .055), .01, 1)])
        ziegel('ziegel_ecke', [((1, .5, .2), -.03), ((-.2, 1, .3), .028)], [])
        ziegel('ziegel_keil', [((1, .1, .75), .012), ((-.9, .3, .5), .055)], [])
        ziegel('ziegel_splitter_a', [((1, .3, .2), -.045), ((.1, 1, -.3), -.005), ((-.15, .2, 1), .012)], [], vox=.0021)
        ziegel('ziegel_splitter_b', [((-1, .5, .1), -.05), ((-.2, -1, .4), .012), ((-.3, .2, -1), -.006)], [], vox=.0021)
        # zwei vermörtelte Steine
        v = [dict(t, v=t['v'].copy()) for t in Z['ziegel_halb_a'] + Z['ziegel_dreiviertel']]; v[1]['v'][:, 2] += .076; v[1]['v'][:, 0] += .004; v[2]['v'][:, 2] += .076; v[2]['v'][:, 0] += .004
        rng = np.random.default_rng(5); m = [((1, 0, 0), .045, 'moertel', .014, 'rubble', .5, (.1, .2)), ((-1, 0, 0), .118, 'moertel', .01, 'rubble', .5, (.4, .2)), ((0, 1, 0), .056, 'moertel', .006, 'rubble', .5, (.7, .2)), ((0, -1, 0), .056, 'moertel', .006, 'rubble', .5, (.1, .9)), ((0, 0, 1), .046, 'moertel', .001, 'rubble', .5), ((0, 0, -1), -.03, 'moertel', .001, 'rubble', .5)]
        Z['ziegel_verbund'] = v + [netz(m, (-.13, -.07, .028), (.07, .07, .05), .0026, (), .001)]
    if 'ziegelbrocken' in ids: T['ziegelbrocken'] = {k: dict(teile=t, lod=(1300, 380, 90), vor=1) for k, t in Z.items()}

    # ---- Beton
    B = {}
    def beton(name, gr, haut, stahl=0, vox=None, lang=1.):
        rng = np.random.default_rng(zlib.crc32(name.encode())); mass = np.array(gr); e = []; k = 0; n_ = 13
        for i in range(n_):   # Richtungen gleichmäßig auf der Kugel, verwackelt
            ph = math.acos(1 - 2 * (i + .5) / n_); th = i * 2.39996; n = np.array([math.sin(ph) * math.cos(th), math.sin(ph) * math.sin(th), math.cos(ph)]) + rng.normal(0, .22, 3); n /= np.linalg.norm(n)
            e.append((n, np.linalg.norm(n * mass / 2) * rng.uniform(.74, 1.0), 'bruch', .032 * mass.max(), 'rubble', .9, tuple(rng.random(2))))
        for n, d in haut: n = np.array(n, float); n /= np.linalg.norm(n); e.append((n, np.linalg.norm(n * mass / 2) * d, 'haut', .0015, 'rough_concrete', .8, tuple(rng.random(2))))
        t = [netz(e, -mass * .62, mass * .62, vox or mass.max() / 95, (), mass.max() * .004)]
        for i in range(stahl):
            s = rng.choice([-1, 1]); y = (i - (stahl - 1) / 2) * mass[1] * .33; t.append(stab(rng, (-mass[0] * .2 * s, y, rng.normal(0, .02)), (s, rng.normal(0, .12), rng.normal(.05, .15)), mass[0] * rng.uniform(.95, 1.3), .0055, .75))
        B[name] = t
    if {'betonbrocken', 'schutthaufen'} & set(ids):
        beton('beton_gross_a', (.52, .4, .3), [((0, 0, 1), .72), ((0, 1, .02), .7)], 3)
        beton('beton_gross_b', (.46, .42, .24), [((0, 0, 1), .75), ((0, 0, -1), .75)], 2)
        beton('beton_mittel_a', (.32, .24, .2), [((0, 0, 1), .7)])
        beton('beton_mittel_b', (.3, .27, .16), [((0, 0, 1), .74), ((1, .1, 0), .72)], 1)
        beton('beton_mittel_c', (.26, .2, .22), [])
        beton('beton_flach', (.36, .26, .09), [((0, 0, 1), .8)])
        beton('beton_klein_a', (.16, .12, .1), [((0, 0, 1), .72)])
        beton('beton_klein_b', (.13, .11, .07), [])
        beton('beton_splitter', (.17, .07, .05), [])
    if 'betonbrocken' in ids: T['betonbrocken'] = {k: dict(teile=t, lod=(1300, 380, 100) if 'gross' in k or 'mittel' in k else (700, 220, 70), vor=1) for k, t in B.items()}

    # ---- Haufen: Staubkegel mit Scanrelief, Brocken nach Größe geschichtet
    if 'schutthaufen' in ids:
        for name, R, H, nz, nb, ns, ziel in (('haufen_klein', .62, .3, 24, 6, 95, 8000), ('haufen_mittel', 1.2, .62, 62, 15, 190, 16000), ('haufen_gross', 2.0, 1.15, 125, 32, 320, 24500)):
            rng = np.random.default_rng(zlib.crc32(name.encode())); S = 36 if R < 1 else 42 if R < 1.5 else 48; w = np.linspace(0, 2 * np.pi, 5)[:-1]; ph = rng.random(4) * 6.28
            def hoehe(x, y):
                r = np.hypot(x, y); th = np.arctan2(y, x); rr = R * (1 + .09 * np.cos(2 * th + ph[0]) + .07 * np.cos(3 * th + ph[1]) + .04 * np.cos(5 * th + ph[2])); t = np.clip(1 - r / rr, 0, 1)
                return H * (.8 * t ** .95 + .2 * t * t) * (1 + .2 * np.sin(3.1 * x / R + ph[3]) * np.cos(2.7 * y / R)), t, rr / np.maximum(r, 1e-6)
            a = np.linspace(-1.15 * R, 1.15 * R, S + 1); X, Y = np.meshgrid(a, a, indexing='ij'); h, t, zu = hoehe(X, Y); rel = rl('rubble', X + 9, Y + 9, 1.); fein = rl('rubble', X * 2.3 + 5, Y * 2.3, 1.)
            Zf = h + np.clip(t * 6, 0, 1) * (rel * .13 * min(1, R) + fein * .05) ; Zf = np.where(t > 0, np.maximum(Zf, 0), 0); zu = np.minimum(zu, 1); V = np.c_[(X * zu).ravel(), (Y * zu).ravel(), Zf.ravel()]   # Rand liegt glatt auf dem Boden
            F = []; id_ = lambda i, j: i * (S + 1) + j
            for i in range(S):
                for j in range(S):
                    if max(t[i, j], t[i + 1, j], t[i, j + 1], t[i + 1, j + 1]) <= 0: continue
                    q = [id_(i, j), id_(i + 1, j), id_(i + 1, j + 1), id_(i, j + 1)]
                    for z in (((0, 1, 2), (0, 2, 3)) if (i + j) % 2 else ((0, 1, 3), (1, 2, 3))): F.append([q[x] for x in z])
            # UV je Dreieck; Spiegelung nur an Zellgrenzen, darum Achsen erst auf das Gitter runden
            zx = (S // max(1, round(2.3 * R))); G = np.stack(np.meshgrid(np.arange(S + 1) / zx, np.arange(S + 1) / zx, indexing='ij'), -1).reshape(-1, 2); G = np.abs(np.mod(G + 1, 2) - 1); F = np.array(F, 'i4')
            teile = [dict(v=V.astype('f4'), f=F, uv=(G[F] * [1.96, .96] + .02).astype('f4'), bereich='staub', fest=True)]
            stein = []
            def setz(quell, n, kls, gmin, gmax, aussen):
                for i in range(n):
                    k = kls[rng.integers(len(kls))]; r = R * (rng.random() ** .6) * aussen; th = rng.random() * 6.28; x, y = r * math.cos(th), r * math.sin(th); hh, tt, _ = hoehe(np.array(x), np.array(y)); q = rng.normal(size=4); q[0] += .9; q /= np.linalg.norm(q)
                    A = np.array([[1 - 2 * (q[2] ** 2 + q[3] ** 2), 2 * (q[1] * q[2] - q[0] * q[3]), 2 * (q[1] * q[3] + q[0] * q[2])], [2 * (q[1] * q[2] + q[0] * q[3]), 1 - 2 * (q[1] ** 2 + q[3] ** 2), 2 * (q[2] * q[3] - q[0] * q[1])], [2 * (q[1] * q[3] - q[0] * q[2]), 2 * (q[2] * q[3] + q[0] * q[1]), 1 - 2 * (q[1] ** 2 + q[2] ** 2)]])
                    s = rng.uniform(gmin, gmax); stein.append(dict(quelle=k, A=A * s, o=np.array([x, y, float(hh)]), art=quell, u=rng.random(2)))
            gb = ['beton_gross_a', 'beton_gross_b'] if R > 1 else []; setz('b', nb, gb + ['beton_mittel_a', 'beton_mittel_b', 'beton_mittel_c', 'beton_flach'], .8, 1.15, .75)
            setz('z', nz, ['ziegel_ganz_a', 'ziegel_ganz_b', 'ziegel_halb_a', 'ziegel_halb_b', 'ziegel_dreiviertel', 'ziegel_verbund', 'ziegel_keil'], 1, 1, .95); setz('s', ns, ['ziegel_ecke', 'ziegel_splitter_a', 'ziegel_splitter_b', 'beton_klein_a', 'beton_klein_b', 'beton_splitter', 'ziegel_keil'], .45, 1.05, 1.12)
            T.setdefault('schutthaufen', {})[name] = dict(teile=teile, steine=stein, lod=(ziel, ziel // 4, ziel // 16), vor=1)
        T['schutthaufen_quellen'] = {**{k: v for k, v in Z.items()}, **{k: v for k, v in B.items()}}

    # ---- Platte: zwei Stücke, an der Bruchlinie geknickt
    if 'betonplatte_gebrochen' in ids:
        rng = np.random.default_rng(77); teile = []; L_, B_, D_ = 1.9, 1.25, .16
        def stueck(e0, lo, hi, k): return netz(quader(L_, B_, D_, 'haut', .0015)[4:] + e0, lo, hi, .0085, k, .004)
        br = lambda n, d, o: (n, d, 'bruch', .03, 'rubble', 1.1, o)
        a = stueck([br((1, .25, .12), .06, (.1, .2)), ((-1, 0, 0), .95, 'haut', .0015, 'rough_concrete', .8), br((.15, 1, .1), .56, (.4, .7)), ((0, -1, 0), .62, 'haut', .0015, 'rough_concrete', .8), br((-.7, .8, 0), 1.0, (.3, .3))], (-.98, -.66, -.09), (.35, .66, .09), [(np.array([-.5, -.64, .08]), .09)])
        b = stueck([br((-1, -.25, -.12), -.06, (.1, .2)), br((1, -.15, .2), .82, (.6, .1)), ((0, 1, 0), .62, 'haut', .0015, 'rough_concrete', .8), br((.1, -1, .1), .5, (.8, .5)), br((.75, .8, .1), 1.02, (.2, .9))], (-.2, -.66, -.09), (1., .66, .09), [])
        def dreh(t, w, w2, o):
            c, s = math.cos(w), math.sin(w); A = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]); c, s = math.cos(w2), math.sin(w2); A = np.array([[1, 0, 0], [0, c, -s], [0, s, c]]) @ A
            t = dict(t, v=(t['v'] @ A.T + o).astype('f4'))
            if 'tab' in t: t['tab'] = [((A @ n, A @ a_, A @ b_), r) for (n, a_, b_), r in t['tab']]
            return t
        def seite(st, x0, d, n): return [stab(rng, (x0, y, rng.normal(.0, .015)), (d, rng.normal(0, .06), rng.normal(.1, .1)), rng.uniform(.28, .5), .007, 1.0) for y in np.linspace(-.42, .42, n) + rng.normal(0, .03, n)]
        for t in [a] + seite(a, -.06, 1, 5): teile.append(dreh(t, -.42, .03, (-.0, 0, .47)))
        for t in [b] + seite(b, .62, 1, 4): teile.append(dreh(t, .3, -.07, (.09, 0, .30)))
        T['betonplatte_gebrochen'] = {'betonplatte': dict(teile=teile, lod=(5200, 1500, 400), vor=1)}

    # ---- Holz: Balken und Bretter, Faser längs X
    from scipy.ndimage import gaussian_filter1d
    def holz(name, L_, B_, D_, bruch, verkohlt, vox, seed):
        rng = np.random.default_rng(seed); g = [np.arange(-L_ / 2 - .06, L_ / 2 + .06, vox * 2.2, dtype='f4'), np.arange(-B_ / 2 - 3 * vox, B_ / 2 + 4 * vox, vox, dtype='f4'), np.arange(-D_ / 2 - 3 * vox, D_ / 2 + 4 * vox, vox, dtype='f4')]; X, Y, Zz = np.meshgrid(*g, indexing='ij')
        W = np.stack([Y - B_ / 2, -Y - B_ / 2, Zz - D_ / 2, -Zz - D_ / 2])
        if verkohlt:   # Würfelbruch der Holzkohle: Rissgitter in die Oberfläche geschnitten, stärker zum verbrannten Ende
            st = np.clip((X / L_ + .5) * 1.5 - .1, .12, 1); q = .055; zx = X / q + .35 * np.sin(Y * 60 + Zz * 45) + .3 * np.sin(X * 9); zy = (Y + Zz) / .038 + .25 * np.sin(X * 31)
            ri = np.maximum(np.exp(-((zx - np.round(zx)) * q / .0045) ** 2), .8 * np.exp(-((zy - np.round(zy)) * .038 / .004) ** 2)); W = W + ri * .008 * st + st ** 2 * .02 + .012 * st * rl('burned_ground_01', X, Y + Zz * 1.7, .8)
        else: W = W + .0012 * rl('rough_concrete', X * .3, (Y + Zz) * 2, .6)
        E = []
        for s, art in ((1, bruch[1]), (-1, bruch[0])):   # Splitterenden: jede Faser reißt woanders
            fy, fz = np.meshgrid(g[1], g[2], indexing='ij'); n = rng.normal(size=fy.shape)
            from scipy.ndimage import gaussian_filter
            t = .5 * gaussian_filter(n, .7) / .32 + 1.1 * (lambda q: q / q.std())(gaussian_filter(rng.normal(size=fy.shape), (3.2, 2.0))); t = np.where(t > 0, t, t * .6)
            kante = L_ / 2 - (art * (1.4 - t) * .5 if art else 0 * t); E.append((s * X - kante[None]) * (.22 if art else 1.))
        W = np.concatenate([W, np.stack(E)]); F = W.max(0); v, f = huelle(F, (g[0][1] - g[0][0], vox, vox)); v += [a[0] for a in g]
        from scipy.ndimage import map_coordinates; c = v[f].mean(1); k = [(c[:, i] - g[i][0]) / (g[i][1] - g[i][0]) for i in range(3)]; art = np.stack([map_coordinates(w, k, order=1) for w in W]).argmax(0)
        ax = lambda n, a_, b_: (np.array(n, float), np.array(a_, float), np.array(b_, float)); o = rng.random() * 10
        tab = [(ax((0, 1, 0), (0, 0, 1), (1, 0, 0)), 'haut'), (ax((0, -1, 0), (0, 0, 1), (1, 0, 0)), 'haut'), (ax((0, 0, 1), (0, 1, 0), (1, 0, 0)), 'haut'), (ax((0, 0, -1), (0, 1, 0), (1, 0, 0)), 'haut')] + [(ax((s, 0, 0), (0, 1, 0), (1, 0, .6)), 'bruch') for s in (1, -1)]
        # Inseln ohne Verbindung (lose Splitterspitzen) weg
        from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
        m = coo_matrix((np.ones(len(f)), (f[:, 0], f[:, 1])), shape=(len(v),) * 2) + coo_matrix((np.ones(len(f)), (f[:, 1], f[:, 2])), shape=(len(v),) * 2); _, l = connected_components(m, False); gut = l[f[:, 0]] == np.bincount(l).argmax()
        return dict(v=v.astype('f4'), f=f[gut].astype('i4'), art=art[gut].astype('i4'), tab=tab)
    def biegen(t, k, dreh=0.):
        v = t['v'].copy(); v[:, 2] += k * v[:, 0] ** 2; w = dreh * v[:, 0]; y, z = v[:, 1].copy(), v[:, 2].copy(); v[:, 1], v[:, 2] = y * np.cos(w) - z * np.sin(w), y * np.sin(w) + z * np.cos(w); return dict(t, v=v)
    if 'dachbalken_verkohlt' in ids:
        T['dachbalken_verkohlt'] = {f'balken_{n}': dict(teile=[holz(n, *a, True, .0055, 11 + i)], lod=(4200, 1200, 300), vor=1) for i, (n, a) in enumerate((('lang', (2.6, .16, .2, (0, .55))), ('kurz', (1.5, .14, .18, (.25, .5))), ('stumpf', (.8, .16, .16, (.2, .35)))))}
    if 'bretter_zersplittert' in ids:
        T['bretter_zersplittert'] = {f'brett_{n}': dict(teile=[biegen(holz(n, *a, False, .0032, 31 + i), k, w)], lod=(1500, 450, 110), vor=1) for i, (n, a, k, w) in enumerate((('lang', (1.7, .14, .024, (0, .3)), .012, .05), ('mittel', (1.1, .16, .024, (.25, .35)), -.02, -.1), ('kurz', (.7, .12, .022, (0, .4)), .0, .1), ('splitter_a', (.55, .05, .022, (.3, .35)), .03, .2), ('splitter_b', (.34, .035, .02, (.2, .25)), .0, .3)))}

    # ---- Glas: Vielecke mit gebrochenen Kanten; Blech: gebogenes Gitter
    if 'glasscherben' in ids:
        T['glasscherben'] = {}
        for i, (n, r, st) in enumerate((('scherbe_gross_a', .17, 2.2), ('scherbe_gross_b', .14, 1.5), ('scherbe_dolch', .16, 4.), ('scherbe_mittel_a', .09, 1.6), ('scherbe_mittel_b', .08, 2.4), ('scherbe_klein_a', .045, 1.4), ('scherbe_klein_b', .035, 2.), ('scherbe_klein_c', .03, 1.2))):
            rng = np.random.default_rng(100 + i); k = rng.integers(3, 6); w = np.sort((np.arange(k) + rng.uniform(-.3, .3, k)) / k * 6.283); p = np.c_[np.cos(w), np.sin(w) / st] * r * rng.uniform(.75, 1.1, (k, 1)); q = []
            for a, b in zip(p, np.roll(p, -1, 0)):   # Kanten leicht geschwungen (Muschelbruch)
                nn = np.array([b[1] - a[1], a[0] - b[0]]); bo = rng.normal(0, .045)
                for s in np.linspace(0, 1, 7)[:-1]: q.append(a + (b - a) * s + nn * (bo * 4 * s * (1 - s) + rng.normal(0, .004) * (s > 0)))
            T['glasscherben'][n] = dict(vieleck=np.array(q), dicke=.004, lod=(1, .5, .25), vor=1)
    if 'blech_verbogen' in ids:
        T['blech_verbogen'] = {}
        for i, (n, L_, B_, wel, nx, ny) in enumerate((('wellblech_gross', 1.5, .84, .009, 44, 44), ('wellblech_fetzen', .8, .6, .009, 30, 32), ('blech_glatt', .9, .6, 0, 34, 24))):
            rng = np.random.default_rng(200 + i); u, w = np.meshgrid(np.linspace(-.5, .5, nx + 1) * L_, np.linspace(-.5, .5, ny + 1) * B_, indexing='ij'); z = wel * np.cos(w / .076 * 6.283); x, y = u.copy(), w.copy()
            for _ in range(5):   # Knicke: Ebene kippt hinter einer Linie weg
                th = rng.normal(0, .5) if rng.random() < .75 else rng.normal(1.5, .3); d = u * math.cos(th) + w * math.sin(th) - rng.uniform(-.3, .3) * L_; k = rng.normal(0, .2) * (1.5 if wel == 0 else 1); s = np.log1p(np.exp(np.clip(d / .016, -40, 40))) * .016; z = z + k * s; x = x - (1 - 1 / math.sqrt(1 + k * k)) * s * math.cos(th); y = y - (1 - 1 / math.sqrt(1 + k * k)) * s * math.sin(th)
            z = z + .035 * rl('rubble', u, w, 2.2) + .05 * rl('brown_mud_03', u * .4, w * .4, 1.)
            ecke = (np.abs(u) / L_ * 2) ** 8 * rng.normal(0, .06, 1) * np.sin(w * 12); z = z + ecke
            f = [t for a in range(nx) for b in range(ny) for t in ((a * (ny + 1) + b, (a + 1) * (ny + 1) + b, (a + 1) * (ny + 1) + b + 1), (a * (ny + 1) + b, (a + 1) * (ny + 1) + b + 1, a * (ny + 1) + b + 1))]; f = np.array(f)
            # Riss am Rand: Dreiecke hinter einer gezackten Linie fehlen
            rs = L_ * (.5 - np.abs(rl('rubble', w * 1.3 + i, w * 0 + .2, 1.)) * (.45 if 'fetzen' in n else .13)) ; m = (u < rs).ravel() ; f = f[m[f].all(1)]
            v = np.stack([x, y, z], -1).reshape(-1, 3); g = np.stack([w + B_ / 2 + .03, u + L_ / 2 + .03], -1).reshape(-1, 2)
            T['blech_verbogen'][n] = dict(teile=[dict(v=v.astype('f4'), f=f.astype('i4'), uv=g[f].astype('f4'), bereich='haut', blech=True)], lod=(3200, 900, 220), vor=1)
    for k, v in T.items(): pickle.dump(v, open(TMP / f'{k}.pkl', 'wb'))
    print('Formen:', {k: len(v) for k, v in T.items()})


# ================================================================= Bilder (System-Python)
def bilder(ids):
    sys.path.insert(0, str(HIER.parent)); import decals as D, cv2
    N = 2048
    def lage(satz, b): x0, y0, x1, y1 = SAETZE[satz]['b'][b]; return round(x0 * N), round((1 - y1) * N), round(x1 * N), round((1 - y0) * N)
    for id in ids:
        S = SAETZE[id]; C, Nn, A = np.zeros((N, N, 3), 'f4'), D.flach(N, N), np.ones((N, N, 3), 'f4')
        def leg(ber, scan, ton=None, st=.8, m=1., dreh=0, x=.1, y=.1, rau=None, metall=0., nst=1., f=None, stufe='2k'):
            x0, y0, x1, y1 = lage(id, ber); w, h = x1 - x0, y1 - y0; q = D.Scan(scan, w, h, w / N * S['m'] / m, x, y, dreh, stufe); c = q.farbe; c = D.ton(c, ton, st) if ton else c; n = D.nstark(q.normal, nst)
            try: a = q('arm'); ao, r = a[..., 0], a[..., 1]
            except Exception: ao, r = np.ones((h, w), 'f4'), np.full((h, w), .85, 'f4')
            if rau is not None: r = np.clip(r * rau, 0, 1)
            me = np.full((h, w), metall, 'f4')
            if f: c, n, ao, r, me = f(c, n, ao, r, me, q, w, h)
            C[y0:y1, x0:x1], Nn[y0:y1, x0:x1], A[y0:y1, x0:x1] = c, n, np.dstack([ao, r, me])
        def steinhaut(ber, ton):   # Ziegelfläche ohne Fugen: Flicken nur aus dem Stein
            x0, y0, x1, y1 = lage(id, ber); w, h = x1 - x0, y1 - y0; g = D.Scan('brown_mud_03', w, h, w / N * S['m'] * 2.2, .2, .4); k = D.Scan('rough_concrete', w, h, w / N * S['m'] * 1.0, .5, .2); rng = np.random.default_rng(3)
            fl = D.band(D.grau(D.Scan('dirty_concrete', w, h, w / N * S['m'] * 2, .1, .7).farbe), 4, 90); fe = D.band(k.hoehe, .8, 12); mo = D.weich(1.0, 1.9, D.band(D.Scan('concrete_wall_003', w, h, w / N * S['m'] * 1.6, .3, .1, 0).hoehe, 2, 45) + .3 * fe); br = D.wolke(w, h, rng, 80)
            c = np.array(ton, 'f4') * (1 + .08 * fe + .09 * fl)[..., None] * (1 + br[..., None] * np.array([.07, .05, .04], 'f4')); c = D.misch(c, np.array([.60, .56, .5], 'f4') * (1 + .06 * fe)[..., None], mo * .85); c = D.misch(c, np.array([.16, .11, .09], 'f4'), D.weich(1.1, 2.6, -fl) * .3)
            n = D.nplus(D.nstark(k.normal, .55), D.norm_aus(D.unscharf(mo, 1.2) * 2.5 + fe * .15, .6)); C[y0:y1, x0:x1], Nn[y0:y1, x0:x1], A[y0:y1, x0:x1] = c, n, np.dstack([1 - .15 * D.weich(0, 2, -fe), np.full((h, w), .9, 'f4'), np.zeros((h, w), 'f4')])
        def stahl(ber): leg(ber, 'rusty_metal_04', [.23, .125, .08], .9, .5, rau=1.0, f=lambda c, n, ao, r, me, q, w, h: (c, D.nplus(n, D.norm_aus(3 * np.abs(np.sin(np.arange(w) / 11.))[None].repeat(h, 0).astype('f4'), .6)), ao, np.full((h, w), .8, 'f4'), me + .1))
        ZT, ZB, BH, BB = [.475, .262, .19], [.51, .275, .19], [.5, .485, .455], [.47, .455, .43]
        if id == 'ziegelbrocken': steinhaut('haut', ZT); leg('bruch', 'brown_mud_03', ZB, .93, 1.6, nst=.8); leg('moertel', 'rubble', [.6, .57, .52], .9, .45, nst=.6)
        if id == 'betonbrocken': leg('haut', 'concrete_wall_007', BH, .9); leg('bruch', 'concrete_debris', BB, .85, .8, nst=.85); stahl('stahl')
        if id == 'betonplatte_gebrochen': leg('haut', 'concrete_wall_007', BH, .9, 1.); leg('bruch', 'concrete_debris', BB, .85, .8, nst=.85); stahl('stahl')
        if id == 'schutthaufen': steinhaut('haut', ZT); leg('bruch', 'brown_mud_03', ZB, .93, 1.6, nst=.8); leg('betonhaut', 'concrete_wall_007', BH, .9); leg('beton', 'concrete_debris', BB, .85, .8, nst=.85); leg('staub', 'concrete_debris', [.47, .425, .375], .75, 1., nst=1.4)
        if id == 'dachbalken_verkohlt':
            def kohle(c, n, ao, r, me, q, w, h):
                X, Y = D.achsen(w, h); f = D.band(q.hoehe, 1.5, 30); st = D.weich(.05, .5, 1 - Y + .08 * D.band(q.hoehe, 5, 90)); g = D.weich(1.0, 2.3, D.band(D.Scan('dirty_concrete', w, h, 1.4, .3, .3).farbe[..., 0], 3, 60)); k = np.array([.05, .047, .045], 'f4') * (1 + .35 * f)[..., None]
                c = D.misch(c * np.array([.62, .5, .42], 'f4'), k, st); c = D.misch(c, np.array([.3, .29, .28], 'f4'), g * st * .5); return c, n, ao, D.misch(r, np.clip(.62 - .12 * f, .35, .9), st), me
            leg('haut', 'rough_wood', None, m=2.2, stufe='4k', f=kohle, nst=1.4, dreh=0); leg('bruch', 'rough_wood', [.05, .042, .038], .9, .6, nst=1.4)
        if id == 'bretter_zersplittert':
            leg('haut', 'rough_wood', [.4, .315, .235], .7, 1.8, stufe='4k', nst=1.1); leg('bruch', 'rough_wood', [.64, .49, .32], .9, .8, y=.4, nst=1.2)
        if id == 'glasscherben':
            def gl(c, n, ao, r, me, q, w, h): s = D.weich(.2, 2.2, D.band(D.grau(q.farbe), 3, 70)); f = D.misch(np.array([.075, .105, .1], 'f4'), np.array([.34, .32, .28], 'f4'), s * .55); return f, D.nstark(n, .06), ao * 0 + 1, .06 + .5 * s, me
            leg('haut', 'dirty_concrete', m=.35, f=gl); leg('bruch', 'dirty_concrete', [.42, .6, .55], .95, .3, nst=.3, f=lambda c, n, ao, r, me, q, w, h: (c, n, ao * 0 + 1, r * 0 + .12, me))
        if id == 'blech_verbogen':
            def bl(c, n, ao, r, me, q, w, h): rost = D.weich(-.02, .12, c[..., 0] - c[..., 2]); return c, D.nstark(n, .8), ao, D.misch(np.full((h, w), .42, 'f4'), np.float32(.88), rost), .75 * (1 - rost)
            leg('haut', 'rusty_metal_04', f=bl, x=.0, y=.05)
        o = EIGEN / id / 'textures'; o.mkdir(parents=True, exist_ok=True); s = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype('u1')[..., ::-1]; G = 1024 if id == 'glasscherben' else N
        r = lambda a, g: cv2.resize(a.astype('f4'), (g, g), interpolation=cv2.INTER_AREA)
        cv2.imwrite(str(o / f'{id}_diff.jpg'), s(r(C, G)), [1, 80]); cv2.imwrite(str(o / f'{id}_nor_gl.jpg'), s(r(Nn, G) * .5 + .5), [1, 80]); cv2.imwrite(str(o / f'{id}_arm.jpg'), s(r(A, 1024)), [1, 80])
    print('Bilder fertig')


# ================================================================= Stufe 2: Blender
def in_blender(ids):
    import bpy, bmesh
    from mathutils import Matrix, Vector
    from mathutils.bvhtree import BVHTree
    bericht = {}
    def leer():
        bpy.ops.wm.read_factory_settings(use_empty=True)
    def objekt(name, v, f, mat):
        m = bpy.data.meshes.new(name); m.from_pydata(v.tolist(), [], f.tolist()); m.validate(); o = bpy.data.objects.new(name, m); bpy.context.collection.objects.link(o)
        if mat: m.materials.append(mat)
        return o
    def material(id):
        m = bpy.data.materials.new(id); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; o = EIGEN / id / 'textures'
        def bild(k, farbe): n = nt.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(str(o / f'{id}_{k}.jpg')); n.image.colorspace_settings.name = 'sRGB' if farbe else 'Non-Color'; return n
        d, n, a = bild('diff', True), bild('nor_gl', False), bild('arm', False); nt.links.new(d.outputs[0], b.inputs['Base Color']); s = nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(a.outputs[0], s.inputs[0]); nt.links.new(s.outputs[1], b.inputs['Roughness']); nt.links.new(s.outputs[2], b.inputs['Metallic'])
        nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(n.outputs[0], nm.inputs['Color']); nt.links.new(nm.outputs[0], b.inputs['Normal']); return m
    def verkleinern(v, f, ziel):
        """Kanten zusammenziehen bis zur Zielzahl, gibt neues Netz (v, f) zurück."""
        o = objekt('tmp', v, f, None); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, ziel / max(1, len(f))); d.use_collapse_triangulate = True; dg = bpy.context.evaluated_depsgraph_get(); m = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); m.calc_loop_triangles()
        V = np.empty(len(m.vertices) * 3, 'f4'); m.vertices.foreach_get('co', V); F = np.empty(len(m.loop_triangles) * 3, 'i4'); m.loop_triangles.foreach_get('vertices', F); bpy.data.objects.remove(o); bpy.data.meshes.remove(m); return V.reshape(-1, 3), F.reshape(-1, 3)
    def uv_in(satz, ber, uv):     # Meter -> Atlas; Insel wird in den Bereich geschoben, notfalls verkleinert
        x0, y0, x1, y1 = SAETZE[satz]['b'][ber]; r = .004; uv = uv / SAETZE[satz]['m']; lo = uv.reshape(-1, 2).min(0); gr = uv.reshape(-1, 2).max(0) - lo; pl = np.array([x1 - x0, y1 - y0]) - 2 * r; return uv, lo, gr, pl, np.array([x0 + r, y0 + r])
    def packe(satz, ber, uv, z):
        uv, lo, gr, pl, o = uv_in(satz, ber, uv); s = min(1, *(pl / np.maximum(gr, 1e-6))); return (uv - lo) * s + o + (pl - gr * s) * z
    def fein(teil, ziel, satz, rng, um=None):
        """Teil mit Zielzahl Dreiecken: (v, f, uv je Ecke). Ebene und Bereich je Fläche kommen vom feinen Netz."""
        if 'uv' in teil and 'art' not in teil:
            v, f, uv = teil['v'], teil['f'], teil['uv']
            if teil['bereich'] == 'staub': return v, f, uv / SAETZE[satz]['m'] * 1. + np.array(SAETZE[satz]['b']['staub'][:2])
            return v, f, packe(satz, teil['bereich'], uv, rng.random(2) * [1, .0])
        v, f = verkleinern(teil['v'], teil['f'], ziel) if len(teil['f']) > ziel else (teil['v'], teil['f'])
        if '_bvh' not in teil: teil['_bvh'] = BVHTree.FromPolygons(teil['v'].tolist(), teil['f'].tolist())
        c = v[f].mean(1); art = np.array([teil['art'][teil['_bvh'].find_nearest(Vector(p))[2]] for p in c]); n = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]); n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12
        N = np.array([t[0][0] for t in teil['tab']])
        # Fläche steht quer zu ihrer Ebene (tiefe Zacke): passendste Ebene mit demselben Bereich nehmen, sonst verzerrt die UV
        ber = np.array([t[1] for t in teil['tab']]); s = np.einsum('ij,ij->i', n, N[art]); quer = s < .35
        if quer.any():
            for i in np.nonzero(quer)[0]:
                k = np.nonzero(ber == ber[art[i]])[0]; art[i] = k[np.argmax(N[k] @ n[i])]
        uv = np.zeros((len(f), 3, 2), 'f4')
        for k in np.unique(art):
            m = art == k; (nn, a, b), r = teil['tab'][k]; r = um.get(r, r) if um else r; p = v[f[m]]; uv[m] = packe(satz, r, np.stack([p @ a, p @ b], -1), np.random.default_rng(int(k) * 7 + teil.get('keim', 0)).random(2))
        return v, f, uv
    def zusammen(L):
        V, F, U, o = [], [], [], 0
        for v, f, u in L: V.append(v); F.append(f + o); U.append(u); o += len(v)
        return np.concatenate(V), np.concatenate(F), np.concatenate(U)
    def fertig(name, v, f, uv, mat, blech=False, winkel=38):
        m = bpy.data.meshes.new(name); m.from_pydata(v.tolist(), [], f.tolist()); l = m.uv_layers.new(name='UVMap'); l.data.foreach_set('uv', uv.astype('f4').ravel()); m.materials.append(mat); m.validate(); o = bpy.data.objects.new(name, m); bpy.context.collection.objects.link(o)
        if blech: s = o.modifiers.new('s', 'SOLIDIFY'); s.thickness = .0025; s.offset = 0
        if blech:
            dg = bpy.context.evaluated_depsgraph_get(); m2 = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); m2.name = name + '_n'; o.modifiers.clear(); o.data = m2; m = m2
        m.shade_smooth(); m.set_sharp_from_angle(angle=math.radians(winkel)); return o
    def deck(v, f, uv, ziel):   # verkleinert mit UV (für Haufen, Blech, fertige Stücke)
        o = objekt('t', v, f, None); l = o.data.uv_layers.new(name='UVMap'); l.data.foreach_set('uv', uv.astype('f4').ravel()); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, ziel / len(f)); d.use_collapse_triangulate = True; dg = bpy.context.evaluated_depsgraph_get(); m = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); m.calc_loop_triangles()
        V = np.empty(len(m.vertices) * 3, 'f4'); m.vertices.foreach_get('co', V); F = np.empty(len(m.loop_triangles) * 3, 'i4'); m.loop_triangles.foreach_get('vertices', F); Li = np.empty(len(m.loop_triangles) * 3, 'i4'); m.loop_triangles.foreach_get('loops', Li); W = np.empty(len(m.loops) * 2, 'f4'); m.uv_layers[0].data.foreach_get('uv', W); bpy.data.objects.remove(o); return V.reshape(-1, 3), F.reshape(-1, 3), W.reshape(-1, 2)[Li].reshape(-1, 3, 2)

    for id in ids:
        leer(); daten = pickle.load(open(TMP / f'{id}.pkl', 'rb')); mat = material(id); objs = []; spielarten = []; quellen = pickle.load(open(TMP / 'schutthaufen_quellen.pkl', 'rb')) if id == 'schutthaufen' else {}
        cache = {}
        for nr, (name, d) in enumerate(daten.items()):
            rng = np.random.default_rng(nr); stufen = []
            for stufe, ziel in enumerate(d['lod']):
                if 'vieleck' in d:
                    p = d['vieleck'][::[1, 2, 6][stufe]]; dk = d['dicke']; k = len(p); c = p.mean(0); fase = .0012; pi = c + (p - c) * (1 - fase / np.linalg.norm(p - c, axis=1, keepdims=True)); ringe = [(p, dk / 2 - fase * .6), (p, -dk / 2 + fase * .6)] ; V = np.r_[np.c_[pi, np.full(k, dk / 2)], np.c_[p, np.full(k, dk * .2)], np.c_[p, np.full(k, -dk * .2)], np.c_[pi, np.full(k, -dk / 2)], [[*c, dk / 2], [*c, -dk / 2]]]; F, U = [], []
                    z = rng.random(2) if stufe == 0 else z; fl = packe(id, 'haut', np.r_[V[:, :2]], z)
                    for i in range(k):
                        j = (i + 1) % k; F += [[4 * k, i, j], [4 * k + 1, 3 * k + j, 3 * k + i]]; U += [fl[F[-2]], fl[F[-1]]]
                        for r in range(3):
                            q = [r * k + i, (r + 1) * k + i, (r + 1) * k + j, r * k + j]; e = [(i * .01, r * .0015), (i * .01, (r + 1) * .0015), (i * .01 + .01, (r + 1) * .0015), (i * .01 + .01, r * .0015)]
                            for t in ((0, 1, 2), (0, 2, 3)): F.append([q[x] for x in t]); U.append(np.array([e[x] for x in t]) / .6 + [.02, .03])
                    v, f, uv = V, np.array(F), np.array(U)
                elif 'steine' in d:
                    if stufe == 0:
                        klein = [s for s in d['steine'] if s['art'] == 's']; gross = [s for s in d['steine'] if s['art'] != 's']; rest = ziel * .97 - len(d['teile'][0]['f']); zk = max(26, int(rest * .33 / len(klein))); zg = int(rest * .67 / len(gross)); L = [fein(d['teile'][0], 0, id, rng)]
                        for s in d['steine']:
                            z = zk if s['art'] == 's' else zg; schl = (s['quelle'], z)
                            if schl not in cache:
                                t = [q for q in quellen[s['quelle']]]; ges = sum(len(q['f']) for q in t if 'art' in q); um = {'haut': 'betonhaut', 'bruch': 'beton', 'stahl': 'beton'} if s['quelle'].startswith('beton') else {'moertel': 'beton'}
                                cache[schl] = zusammen([fein(q, max(12, int(z * len(q['f']) / ges)), id, rng, um) for q in t if 'art' in q])
                            v, f, uv = cache[schl]; v = v @ s['A'].T; v = v - [0, 0, v[:, 2].min()] ; hoch = v[:, 2].max(); v = v + s['o'] - [0, 0, hoch * (.22 if s['art'] == 's' else .34)]; v[:, 2] = np.maximum(v[:, 2], 0); L.append((v.astype('f4'), f, uv))
                        voll = zusammen(L); v, f, uv = voll
                        if len(f) > ziel: v, f, uv = deck(*voll, ziel)
                    else: v, f, uv = deck(*voll, ziel)
                else:
                    st = [t for t in d['teile'] if 'art' not in t]; bl = any(t.get('blech') for t in st); nst = 0 if bl else sum(len(t['f']) for t in st); ges = sum(len(t['f']) for t in d['teile'] if 'art' in t); rest = max(ziel - nst if stufe == 0 else ziel * .7, 40)
                    for i, t in enumerate(d['teile']): t['keim'] = nr * 13 + i
                    L = []
                    for t in d['teile']:
                        if 'art' in t: L.append(fein(t, max(12, int(rest * len(t['f']) / ges)), id, np.random.default_rng(1)))
                        else:
                            q = fein(t, 0, id, np.random.default_rng(1)); z = (ziel / 2.1 if bl else [len(q[1]), len(q[1]) * .4, 14][stufe]); L.append(deck(*q, z) if z < len(q[1]) else q)
                    v, f, uv = zusammen(L)
                if stufe == 0: mi = np.array([(v[:, 0].min() + v[:, 0].max()) / 2, (v[:, 1].min() + v[:, 1].max()) / 2, v[:, 2].min()])
                stufen.append(fertig(f'{name}_LOD{stufe}', v - mi, f, uv, mat, any(t.get('blech') for t in d.get('teile', [])), 50 if 'steine' in d else 38))
            anz = [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in stufen]; gm = stufen[0].dimensions; spielarten.append({'name': name, 'masse': [round(gm.x, 3), round(gm.z, 3), round(gm.y, 3)], 'dreiecke': anz}); objs += stufen; print('  ', name, anz, [round(x, 2) for x in gm], flush=True)
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.ops.export_scene.fbx(filepath=str(EIGEN / id / f'{id}.fbx'), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='OFF', use_tspace=False, add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
        bericht[id] = spielarten; json.dump(spielarten, open(TMP / f'{id}.json', 'w')); schau(id, objs)

def schau(id, objs):
    """Vorschau mit Cycles auf Asphalt, Stücke in Reihen."""
    import bpy; from mathutils import Vector
    lod0 = [o for o in objs if o.name.endswith('_LOD0')]
    for o in objs: o.hide_render = not o.name.endswith('_LOD0')
    x = y = 0.; zeile = 0.; breite = {'schutthaufen': 9., 'ziegelbrocken': 1.45, 'betonbrocken': 1.75, 'glasscherben': 1.0, 'dachbalken_verkohlt': 2.9, 'bretter_zersplittert': 1.9, 'blech_verbogen': 2.7, 'betonplatte_gebrochen': 3.}[id]; rx = ry = 0
    for o in lod0:
        d = o.dimensions; l = d.x * 1.0 + .06 * breite ** .5
        if x + l > breite and x: x = 0; y -= zeile; zeile = 0
        o.location = (x + l / 2, y - d.y / 2, 0); x += l; zeile = max(zeile, d.y + .07 * breite ** .5); rx = max(rx, x); ry = min(ry, y - zeile)
    w = bpy.data.worlds.new('w'); bpy.context.scene.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.55, .65, .8, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .55
    s = bpy.data.lights.new('s', 'SUN'); s.energy = 5; s.angle = .02; s.color = (1, .92, .8); so = bpy.data.objects.new('s', s); so.rotation_euler = (.85, .15, -.7); bpy.context.collection.objects.link(so)
    bpy.ops.mesh.primitive_plane_add(size=60); p = bpy.context.object; m = bpy.data.materials.new('boden'); m.use_nodes = True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.075, .073, .07, 1); m.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = .9; p.data.materials.append(m)
    c = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', c); bpy.context.collection.objects.link(co); bpy.context.scene.camera = co; richt = Vector((0, -.8, .75)).normalized(); c.lens = 60; co.rotation_euler = richt.to_track_quat('Z', 'Y').to_euler(); bpy.context.scene.render.resolution_x, bpy.context.scene.render.resolution_y = 1200, 800
    bpy.context.view_layer.update(); ecken = [k for o in lod0 for e in o.bound_box for k in (o.matrix_world @ Vector(e))]; co.location = co.camera_fit_coords(bpy.context.evaluated_depsgraph_get(), ecken)[0] + richt * .06 * breite
    r = bpy.context.scene.render; r.engine = 'CYCLES'; bpy.context.scene.cycles.samples = 40; bpy.context.scene.cycles.use_denoising = True; bpy.context.scene.cycles.device = 'CPU'; r.threads_mode = 'FIXED'; r.threads = 4; r.resolution_x, r.resolution_y = 1200, 800; bpy.context.scene.view_settings.view_transform = 'AgX'; r.image_settings.file_format = 'JPEG'; r.image_settings.quality = 92; r.filepath = str(TMP / f'{id}.jpg'); bpy.ops.render.render(write_still=True)


def tafel_auswahl():
    import cv2
    ids = [i for i in SAETZE if (TMP / f'{i}.jpg').exists() and (EIGEN / i / f'{i}.fbx').exists()]; G = (900, 600); T = np.full((math.ceil(len(ids) / 2) * (G[1] + 34), 2 * (G[0] + 8), 3), 23, 'u1')
    for k, i in enumerate(ids): y, x = k // 2 * (G[1] + 34), k % 2 * (G[0] + 8); T[y:y + G[1], x:x + G[0]] = cv2.resize(cv2.imread(str(TMP / f'{i}.jpg')), G, interpolation=cv2.INTER_AREA); cv2.putText(T, i, (x + 6, y + G[1] + 23), cv2.FONT_HERSHEY_SIMPLEX, .7, (235,) * 3, 1, cv2.LINE_AA)
    z = REPO / 'docs/bilder/repertoire/truemmer.jpg'; z.parent.mkdir(parents=True, exist_ok=True)
    for q in range(88, 40, -6):
        cv2.imwrite(str(z), T, [1, q])
        if z.stat().st_size < 590e3: break
    L = []
    for i in ids:
        n, tags, wofuer, qu, weite = INFO[i]; sp = json.load(open(TMP / f'{i}.json')); gr = max(sp, key=lambda s: s['masse'][0] * s['masse'][2])
        L.append({'id': i, 'art': 'modell', 'gruppe': 'truemmer', 'name': n, 'tags': tags.split(), 'wofuer': wofuer, 'quelle': 'eigen', 'quellId': i, 'masse': gr['masse'], 'dreiecke': max(s['dreiecke'][0] for s in sp), 'stufe': '1k' if i == 'glasscherben' else '2k', 'weite': weite, 'sorten': sp, 'autoren': ['Spielwerk (eigene Arbeit, Oberflächen aus Poly-Haven-Scans)'], 'lizenz': 'CC0', 'quellen': [{'id': q, 'link': f'https://polyhaven.com/a/{q}', 'lizenz': 'CC0'} for q in qu]})
    a = REPO / 'tools/unity/repertoire/auswahl-truemmer.json'; a.parent.mkdir(parents=True, exist_ok=True); a.write_text(json.dumps(L, ensure_ascii=False, indent=2) + '\n')


if __name__ == '__main__':
    if '--blender' in sys.argv: in_blender(sys.argv[sys.argv.index('--blender') + 1:]); sys.exit()
    ids = [a for a in sys.argv[1:] if not a.startswith('--')] or list(SAETZE)
    if '--tafel' not in sys.argv:
        if '--nurblender' not in sys.argv: formen(ids); bilder(ids)
        subprocess.run(['flock', '/tmp/blender.lock', BLENDER, '--background', '--python-exit-code', '1', '--python', str(HIER), '--', '--blender', *ids], check=True, stdout=None)
    tafel_auswahl()
