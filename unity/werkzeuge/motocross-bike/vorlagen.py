"""Macht aus drei CC-BY-Modellen (siehe CREDITS.md) kleine Baugruppen ohne Aufkleber, Schriftzüge und Unsichtbares → vorlagen/<name>.npz.
Aufruf: python3 vorlagen.py <Ordner mit ktm.pkl/yz.pkl/stark.pkl aus vorlagen_lesen.py>. Nur nötig, wenn sich Auswahl oder Dreieckszahl ändern."""
import sys, pickle, pathlib, math, re, bpy, bmesh, numpy as np
from mathutils import Vector; from mathutils.bvhtree import BVHTree
import backen
HIER = pathlib.Path(__file__).resolve().parent; AUS = HIER / 'vorlagen'
weich = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))
# Lage: Radstand, Schwingenlager und Lenkkopf auf unsere Maße (teile.py)
ORT = dict(ktm=lambda V: V + np.c_[V[:, 0] * 0, V[:, 0] * 0 + .012, .010 - .086 * weich((V[:, 2] - .02) / .36)], yz=lambda V: V + [0, .022, -.004], stark=lambda V: V + np.c_[V[:, 0] * 0, V[:, 0] * 0 + .0, .006 - .050 * weich((V[:, 2] - .0) / .30)])
ZAHL = dict(nah=dict(hebel=600, kasten=1200, heck=900, schwinge=3000, feder=1700, sitz=900, tank=800, lack=3500, fluegel=1300), mittel=dict(hebel=260, kasten=600, heck=600, schwinge=1500, feder=800, sitz=500, tank=450, lack=1900, fluegel=750), fern=dict(hebel=60, kasten=200, heck=220, schwinge=350, feder=160, sitz=160, tank=170, lack=560, fluegel=260))
GLATT = dict(anlauf=2300, birne=2000, rahmen=2400, deckel=300)  # eigene Stoffe im Rumpf, alles andere dort wird gebacken (backen.py)
ANTEIL = dict(nah=1, mittel=.40, fern=.13); MOTOR = tuple(backen.STOFF)
FLUEGEL = dict(ktm=(-.085, -.045), yz=(-.045, 0), stark=(-.085, -.02))  # Schutzblech sitzt unter der unteren Gabelbrücke


def wahl(n, q, i, z, lo, hi, f, me, ro):
    """→ (Gruppe, Stoff) oder None"""
    m = (lo + hi) / 2; g = np.linalg.norm(hi - lo); hell = f.mean(); bunt = f.max() - f.min(); nm, ob = q['name'], q['obj']
    if n == 'stark':
        if nm == 'Body': return ('lack', 'lack') if i == 0 else ('fluegel', 'lack')
        if nm == 'Sproket' and i == 2: return 'koerper', 'dunkel'
        if nm in ('Rubber', 'Rim-Alloy', 'Disc', 'Sproket', 'Chain', 'Grips', 'Livers', 'Wire', 'Chrom', 'Chrome', 'Body-white', 'material') : return None
        if nm == 'Subframe' and i == 0: return 'schwinge', 'rahmen'
        if nm == 'Black-Seals' and i in (2, 241): return None
        if nm == 'Black-Seals' and i == 4: return 'sitz', 'sitz'
        if m[1] > 1.02 or m[2] > .33 or m[2] < -.45 or g < .012 or hi[2] > .40: return None
        if nm == 'Spring': return ('feder', 'feder') if i == 2 else ('feder', 'schwarz')
        if nm.startswith('Shock-b'): return 'feder', 'gabel'
        if nm == 'Shock-sliver': return 'koerper', 'akku' if i == 11 else 'alu'
        if nm in ('Aluminium', 'Subframe'): return 'koerper', 'rahmen'
        if nm == 'Main-Frame': return 'koerper', 'rahmen' if g > .28 else 'dunkel'
        if nm == 'Nuts-Bolts': return 'koerper', 'stahl'
        return 'koerper', 'dunkel'
    if 'Factory' in q['mat'] or g < .010: return None
    if n == 'ktm' and g < .05 and abs(m[0]) < .04 and .67 < m[1] < .70 and -.375 < m[2] < -.36: return None  # Schriftzug auf dem Spritzlappen
    if 'Spring' in nm and hi[0] - lo[0] < .0015 and lo[0] > .08: return None  # Schriftzug auf dem Ausgleichsbehälter
    if 'Spring' in nm: return 'feder', 'feder' if (ob, i) in (('Object_66', 5), ('Object_58', 0)) else 'gabel' if (ob, i) in (('Object_58', 4), ('Object_58', 5), ('Object_65', 10)) else 'alu' if me > .5 and hell > .45 else 'schwarz'
    if 'Swing' in nm:
        if bunt > .3 or (me < .5 and g < .03): return None
        return 'schwinge', 'dunkel' if me < .5 else 'rahmen' if g > .12 else 'stahl'
    if 'Shifter' in nm or 'Pedal' in nm: return 'hebel', 'alu'
    if 'Tail' in nm: return ('heck', 'lack') if 'Plastics' in q['mat'] and g > .08 else None
    if 'Shroud' in nm and n == 'ktm' and me < .5 and hell < .4 and m[2] < -.10 and 'Plastics' not in q['mat']: return None
    if 'Shroud' in nm: return ('lack', 'lack') if 'Plastics' in q['mat'] and g > .08 else ('lack', 'dunkel') if n == 'ktm' and me < .5 and hell < .4 and g > .03 else None
    if 'Fender' in nm: return 'fluegel', 'lack' if 'Plastics' in q['mat'] else 'dunkel'
    if 'Body' not in nm or abs(m[0]) > .13 and .33 < m[1] < .47 and -.3 < m[2] < -.02: return None  # Rasten sind eigene Teile
    if n == 'ktm':
        if m[2] < -.40 and m[0] > .08 and .62 < m[1] < .95 and ob in ('Object_11', 'Object_12'): return None  # Endtopf
        if m[2] < -.52 and m[0] > .08 and m[1] < .96: return None
        if ob == 'Object_10':
            if i in (98, 101, 103): return 'sitz', 'sitz'
            if i in (1, 306): return 'tank', 'tank'
        if ob == 'Object_9' and i in (43, 185, 105, 189, 160): return 'koerper', 'rahmen'
        if m[1] > 1.02 and me < .5: return None  # Tankdeckel und Entlüftung sind eigene Teile
    else:
        if ob == 'Object_11': return ('lack', 'lack') if i in (17, 0) else ('heck', 'lack') if i == 6 else None
        if ob == 'Object_12' and i == 45: return 'sitz', 'sitz'
        if ob == 'Object_12' and i == 17: return 'tank', 'tank'
        if ob == 'Object_12' and i in (258, 18, 20): return 'kasten', 'dunkel'
        if ob == 'Object_15' and i == 110: return 'koerper', 'birne'
        if hi[0] > .155 and .6 < m[1] < .72 and m[2] > .2: return None  # Schraube, die durch die Verkleidung stößt
        if m[0] > .07 and m[1] > .60 and m[2] < -.40 and ob in ('Object_14', 'Object_15', 'Object_16', 'Object_17') and i not in (159, 129): return None
        if ob == 'Object_14' and g > .13 : return 'koerper', 'rahmen'
        if m[1] > 1.0 and g < .22 and ob != 'Object_14': return None
    if me < .5:
        if g < .030 or hell > .5: return None
        return 'koerper', 'leitung' if bunt > .25 and hell > .3 and n == 'yz' else 'dunkel'
    if n == 'ktm' and f[0] - f[2] > .045 and g > .05: return 'koerper', 'anlauf'
    if hell < .32: return 'koerper', 'deckel' if g > .06 else 'dunkel'
    if .60 < m[1] < .95 and m[2] > .14 and g > .15: return 'koerper', 'lamelle' if hell < .45 else 'alu'
    return 'koerper', 'stahl' if g < .035 else 'guss' if n == 'ktm' or hell < .62 else 'alu'


def sicht(V, T, B, mind=1):
    """Behalten, was von außen irgendwie zu sehen ist"""
    a, b, c = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]; m = (a + b + c) / 3; N = np.cross(b - a, c - a); N = -N / np.maximum(1e-12, np.linalg.norm(N, axis=1))[:, None]  # Unity-Achsen, Umlauf noch wie in Blender
    r = np.random.default_rng(2).normal(size=(44, 3)); r /= np.linalg.norm(r, axis=1)[:, None]; r[:, 1] = np.abs(r[:, 1]) * np.where(np.arange(44) % 3 == 0, -1, .9); ok = np.zeros(len(T), int)
    for i in range(len(T)):
        o, n = m[i], N[i]; start = Vector(o + n * 4e-4)
        for d in r:
            if d @ n > .05 and B.ray_cast(start, Vector(d), 3)[0] is None:
                ok[i] += 1
                if ok[i] == mind: break
    P = np.zeros(len(V), bool); P[T[ok >= mind]] = True; return P[T].any(1)  # ein Ring Nachbarn dazu, sonst bleiben Löcher


def richten(V, T, B):
    """Umlaufsinn prüfen: manche Teile der Vorlagen sind umgestülpt (dort beidseitig gezeichnet, in Unity unsichtbar) → T, einfache Haut?"""
    e = np.sort(np.r_[T[:, :2], T[:, 1:], T[:, [2, 0]]], 1); offen = (np.unique(e, axis=0, return_counts=True)[1] == 1).mean() > .008
    a, b, c = (V[T[:, k]] for k in range(3)); m = V[np.unique(T)].mean(0); N = -np.cross(b - a, c - a); teil = np.einsum('ij,ij->i', (a + b + c) / 3 - m, N); vol = teil.sum()
    A = np.linalg.norm(N, axis=1); haut = offen and np.linalg.norm(N.sum(0)) > .3 * A.sum()
    if not offen or abs(vol) > .6 * np.abs(teil).sum() and np.ptp(V[np.unique(T)], 0).max() < .12: return T if vol >= 0 else T[:, ::-1], haut
    w = np.random.default_rng(3).choice(len(T), min(60, len(T)), p=A / A.sum()) if A.sum() > 0 else []; stimme = 0
    for i in w:
        n = N[i] / A[i]; o = (a[i] + b[i] + c[i]) / 3; u = np.cross(n, [.3, .5, .8]); u /= np.linalg.norm(u); q = np.cross(n, u)
        for s in (1, -1):
            for k in range(6): d = s * n + .75 * (u * math.cos(k * 1.05) + q * math.sin(k * 1.05)); stimme += s * (B.ray_cast(Vector(o + s * n * 4e-4), Vector(d), 3)[0] is None)
    return T if stimme >= 0 else T[:, ::-1], haut


def rueckseiten(o, stufe):
    """Wo man durch ein Loch auf die Rückseite eines Teils sieht, kommt sie als eigene Fläche dazu. Unity zeichnet sonst nichts"""
    k = [a[2:] for a in o if a.startswith('V|' + stufe) and 'haut' not in a and 'schwinge' not in a]; z = np.cumsum([0] + [len(o['V|' + a]) for a in k]); V = np.vstack([o['V|' + a] for a in k]).astype(float); T = np.vstack([o['F|' + a].astype(int) + b for a, b in zip(k, z)]); wo = np.concatenate([np.full(len(o['F|' + a]), i) for i, a in enumerate(k)]); nr = np.concatenate([np.arange(len(o['F|' + a])) for a in k])
    B = BVHTree.FromPolygons(V.tolist(), T.tolist()); r = np.random.default_rng(5); N = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); hin = set()
    for i in range(90000):
        a = V[T[i * 7919 % len(T), 0]] + r.normal(0, .01, 3); w = r.uniform(0, 2 * math.pi); d = np.array([math.cos(w), r.uniform(-.8, .15), math.sin(w)]); d /= np.linalg.norm(d); x = B.ray_cast(Vector(a - d * 2), Vector(d), 4)[2]
        if x is not None and N[x] @ d > 0: hin.add(x)
    hin = np.array(sorted(hin), int)
    for i, a in enumerate(k): q = nr[hin[wo[hin] == i]]; F = o['F|' + a]; X = o['V|' + a]; f3 = X[F[q]].astype(float); hin3 = np.cross(f3[:, 1] - f3[:, 0], f3[:, 2] - f3[:, 0]); hin3 /= np.maximum(1e-12, np.linalg.norm(hin3, axis=1))[:, None]; o['V|' + a] = np.vstack([X, (f3 - hin3[:, None] * 4e-4).reshape(-1, 3).astype(X.dtype)]); [o.update({c + a: np.vstack([o[c + a], o[c + a][F[q].ravel()] * f_])}) for c, f_ in (('N|', -1), ('U|', 1)) if c + a in o]; o['F|' + a] = np.vstack([F, (np.arange(len(q) * 3).reshape(-1, 3)[:, ::-1] + len(X)).astype(np.uint16 if len(X) + len(q) * 3 < 65000 else np.uint32)])  # eigene Ecken, sonst mischen sich die Normalen
    return len(hin)


def main(ordner, n):
    O = pickle.load(open(pathlib.Path(ordner) / f'{n}.pkl', 'rb')); S = {}; alle = []; z0 = 0
    for q in O:
        V = q['V'] if n != 'stark' else (q['V'] - [0, 0, .03]) * .523
        for i in np.unique(q['insel']):
            m = q['insel'] == i; T = q['T'][m]; P = V[T].reshape(-1, 3); lo, hi = P.min(0), P.max(0); w = wahl(n, q, int(i), m.sum(), lo, hi, q['col'][m].mean(0), q['mr'][m, 0].mean(), q['mr'][m, 1].mean())
            if not w or w[0] == 'schwinge' and (hi - lo).min() < .0015: continue
            u, j = np.unique(T, return_inverse=True); S.setdefault(w, []).append((V[u], j.reshape(-1, 3)))
            if w[0] in ('koerper', 'tank', 'sitz'): alle.append((V[u], j.reshape(-1, 3)))
    def eins(l):
        k = np.cumsum([0] + [len(v) for v, _ in l]); return np.vstack([v for v, _ in l]), np.vstack([t + a for (_, t), a in zip(l, k)])
    alles = [a for l in S.values() for a in l]; V, T = eins(alles); A = BVHTree.FromPolygons(V.tolist(), T.tolist()); V, T = eins(alle); B = BVHTree.FromPolygons(V.tolist(), T.tolist()); o = {}; G = {}; S2 = {}
    for w, l in S.items():
        for V, T in l: T, haut = richten(V, T, A); S2.setdefault((w[0], 'haut') if haut and w[1] == 'lack' else w, []).append((V, T))
    S = S2
    motor, meter = backen.backe(n, {w[1]: S[w] for w in list(S) if w[0] == 'koerper' and w[1] in MOTOR}, lambda V, T, st: sicht(V, T, B, 4)); sj = HIER.parents[1] / 'GameCreationHub/Assets/Spiele/motocross/Bike/stoffe.json'; sj.write_text(re.sub(rf'("motor_{n}_normal.jpg", )[\d.]+', lambda a: f'{a[1]}{1 / meter:.5f}', sj.read_text()))  # UV in Metern, das Bild deckt meter ab
    S = {w: l for w, l in S.items() if w[0] != 'koerper' or w[1] not in MOTOR}
    for w, l in S.items():
        V, T = eins(l); G[w] = (V, T[sicht(V, T, B)] if w[0] == 'koerper' else T)
    for stufe, zahl in ZAHL.items():
        if n != 'ktm': zahl = dict(zahl, lack=int(zahl['lack'] * .72), heck=int(zahl['heck'] * .7))  # einfache Häute bekommen noch eine Rückseite
        P, N, U = motor[stufe]; k = f'{stufe}|koerper|motor_{n}'; o['V|' + k] = ORT[n](P).astype(np.float32); o['N|' + k] = N.astype(np.float32); o['U|' + k] = (U * meter).astype(np.float32); o['F|' + k] = np.arange(len(P)).reshape(-1, 3).astype(np.uint16 if len(P) < 60000 else np.uint32); summe = len(P) // 3
        if stufe != 'nah':  # Schrauben und Krümel weglassen
            G = {}
            for w, l in S.items():
                l = [a for a in l if np.linalg.norm(a[0].max(0) - a[0].min(0)) > ((.09 if stufe == 'fern' else .04) if w[0] in ('koerper', 'schwinge', 'hebel') else .03)]
                if not l: continue
                V, T = eins(l); G[w] = (V, T[sicht(V, T, B)] if w[0] == 'koerper' else T)
        for w, (V, T) in G.items():
            ges = sum(len(t) for a, (_, t) in G.items() if a[0] == w[0]); teil = min(1, GLATT[w[1]] * ANTEIL[stufe] / len(T) if w[0] == 'koerper' else zahl[w[0]] / ges)
            me = bpy.data.meshes.new('m'); me.from_pydata(V.tolist(), [], T.tolist()); b = bmesh.new(); b.from_mesh(me); bmesh.ops.delete(b, geom=[x for x in b.verts if not x.link_faces], context='VERTS'); b.to_mesh(me); b.free()
            ob = bpy.data.objects.new('o', me); bpy.context.collection.objects.link(ob); d = ob.modifiers.new('d', 'DECIMATE'); d.ratio = teil; e = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); e.calc_loop_triangles()
            X = np.zeros(len(e.vertices) * 3); e.vertices.foreach_get('co', X); F = np.zeros(len(e.loop_triangles) * 3, int); e.loop_triangles.foreach_get('vertices', F); X = X.reshape(-1, 3); F = F.reshape(-1, 3)[:, ::-1]
            if stufe == 'fern':  # Krümel weg
                f = np.linalg.norm(np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]), axis=1); F = F[f > 2e-6]
            X = X if w[0] == 'schwinge' else X + [0, .035, .060] if w[0] == 'hebel' else X + [0, *FLUEGEL[n]] if w[0] == 'fluegel' else ORT[n](X); k = '|'.join((stufe,) + w); o['V|' + k] = X.astype(np.float32); o['F|' + k] = F.astype(np.uint16); summe += len(F)
        print(n, stufe, summe, '+', rueckseiten(o, stufe) if stufe == 'nah' else 0)
    AUS.mkdir(exist_ok=True); np.savez_compressed(AUS / f'{n}.npz', **o)


if __name__ == '__main__': main(sys.argv[1], sys.argv[2])
