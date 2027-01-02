"""Die fünf Wracks am Rand (nah und fern): Form → Modelle/wracks.glb, Bilder → Texturen/wrack1…5_*. Bauen: autos.py wracks"""
import gemeinsam
from gemeinsam import *  # noqa: F401,F403


def grob(n, e):
    """Fernstufe: Ecken im Raster e zusammenlegen"""
    P = n['P']; k = np.round(P / e).astype(np.int64); u = np.round(n['U'] * 6).astype(np.int64); q = np.concatenate([k, u], 1); _, erst, w = np.unique(q, axis=0, return_index=True, return_inverse=True); w = w.ravel(); I = w[n['I']]
    _, ke, kw = np.unique(k, axis=0, return_index=True, return_inverse=True); kw = kw.ravel(); zahl = np.bincount(kw); M = np.stack([np.bincount(kw, P[:, a]) / zahl for a in range(3)], 1); Q = M[kw[erst]]; ecke = kw[erst][I]; ok = (ecke[:, 0] != ecke[:, 1]) & (ecke[:, 1] != ecke[:, 2]) & (ecke[:, 0] != ecke[:, 2]); I = I[ok]
    return dict(n, P=Q, N=n['N'][erst], U=n['U'][erst], I=I)
def baue():
    aus = []; nr = 0
    for datei, namen in (('ausgebrannt', ['auto_1', 'auto_2']), ('kombi', None), ('limousine_blau', None), ('limousine', None)):
        d = Datei(f'{QUELLE}/{datei}.glb'); T = d.teile()
        for name in namen or [None]:
            nr += 1; t = [q for q in T if name is None or q['name'] == name]; o = np.cumsum([0] + [len(q['P']) for q in t]); n = dict(mat=f'wrack{nr}', P=np.concatenate([q['P'] for q in t]), N=np.concatenate([q['N'] for q in t]), U=np.concatenate([q['U'] for q in t]), I=np.concatenate([q['I'] + a for q, a in zip(t, o)]))
            g = n['P'].max(0) - n['P'].min(0)
            if g[0] > g[2]: n['P'] = np.stack([-n['P'][:, 2], n['P'][:, 1], n['P'][:, 0]], 1); n['N'] = np.stack([-n['N'][:, 2], n['N'][:, 1], n['N'][:, 0]], 1)
            lo, hi = n['P'].min(0), n['P'].max(0); n['P'] = n['P'] - [(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]; f1 = grob(n, .05) if len(n['I']) > 6000 else n; f2 = grob(n, .16); aus += [teil(f'wrack{nr}', [f1]), teil(f'wrack{nr}_fern', [f2])]; print(nr, datei, name, (hi - lo).round(2), len(n['I']), len(f1['I']), len(f2['I']))
            fa, nb, ao, rh, me = bilder(d, t[0].get('roh', d.j['materials'][0 if name != 'auto_2' else 1]['name']), 1024); ab(f'wrack{nr}', fa * 1.1, nb, ao, rh, me, 1024, 1024)
    modell('wracks', aus)
