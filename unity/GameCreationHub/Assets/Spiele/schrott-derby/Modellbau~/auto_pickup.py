"""Rammer „Pickup“: Form → Modelle/pickup.glb, Bilder → Texturen/pickup_*. Bauen: autos.py pickup"""
import gemeinsam
from gemeinsam import *  # noqa: F401,F403
import pickup_teile as pt
from pickup_teile import Netz
from raeder import rad_teil


def baue():
    d = Datei(QUELLE + '/pickup.glb'); T = d.teile(); s = 1.06
    wandel(T, lambda p, n: np.stack([p[:, 0] * .97, p[:, 1] + .02, (p[:, 2] - .4795) * s], 1)); K = {t['name']: t for t in T}
    # Blech: runde Radläufe, gebrochene Kanten, Spalt um die Türen
    karosse, _ = pt.ohne(K['karosserie'], (164,))  # alte Scheinwerfer
    karosse, wischer = pt.ohne(karosse, (16, 19))
    leuchten = pt.ohne(K['karosserie'], (26,))[1]
    blech = [pt.zu_netz('karosse', pt.radlauf_rund(karosse))]
    for a, b, o in (('tuer_l', 'tuer_l', (.98, 1.2, .74)), ('tuer_r', 'tuer_r', (-.98, 1.2, .74)), ('stoss_v', 'stossstange_v', (0, .63, 2.33)), ('stoss_h', 'stossstange_h', (0, .62, -2.85)), ('klappe', 'heckklappe', (0, .82, -2.85))):
        t = K[b]
        if a[:4] == 'tuer': t['P'] = (t['P'] - [0, 1.2, .216]) * [1, .995, .9885] + [0, 1.2, .216]
        blech.append(pt.zu_netz(a, t, o))
    blech = pt.fasen(blech, .011, 1, 1.75)
    for n, m in zip(blech, pt.aussen(blech)): pt.teile_stoffe(n, m)
    karosse_n, tuer_l, tuer_r, *_ = blech
    karosse_n.teile['schwarz'] = pt.zu_netz('', wischer).teile[pt.ALT]
    for n in blech[3:5]: n.teile['chrom'] = [*n.teile.pop('lack', []), *n.teile.pop('neben', [])]  # Stoßstangen: blanker Stahl
    # Neue Teile
    haube = Netz('haube', (0, 1.42, 1.04)); pt.haube(haube)
    glas = Netz('glas'); pt.front(karosse_n, K['karosserie']); pt.heck(karosse_n, leuchten); pt.scheiben(karosse_n, glas, (tuer_l, tuer_r), K['karosserie'], (K['tuer_l'], K['tuer_r']))
    l = K['lenkrad']; innen = [pt.zu_netz(a, K[b], o, kante=0) for a, b, o in (('sitze', 'innenraum', (0, 0, 0)), ('motor', 'motor', (0, 0, 0)), ('lenkrad', 'lenkrad', (l['P'].min(0) + l['P'].max(0)) / 2))]
    # Neuer Bogen für alles, was man von außen sieht
    netze = [*blech, haube]; lack = []
    for n in netze:
        q = Netz(n.name, n.ort); q.teile = {m: n.teile.pop(m) for m in list(n.teile) if m in pt.LACK}; lack.append(q)
    lack = pt.bogen(lack)
    alle = [dict(pt.zu_teil(n)) for n in (*netze, *innen, glas)]
    for t, q in zip(alle, lack):
        q = [dict(x, rolle=x['mat'], mat='pickup') for x in pt.zu_teil(q)['netze']]
        t['netze'] = [pt.eins(q)] + t['netze']
    alle[0]['netze'] += next(t for t in alle if t['name'] == 'sitze')['netze']
    aus = [dict(t, netze=pt.sammeln(t['netze'])) for t in alle if t['name'] != 'sitze']
    for a in ('v', 'h'):
        aus.append(rad_teil('pickup', 'rad_' + a))
    modell('pickup', aus); G = gemeinsam.G
    # Lack malen und altern (pickup_*), innen die alten Bilder (pickup_innen_*)
    b = pt.lackbilder([*lack, *netze, *innen], G); Z = f'{ZIEL}/Texturen/pickup_'; m = b['maske']
    Image.fromarray(b['farbe']).save(Z + 'farbe_2k.jpg', quality=90, subsampling=0); Image.fromarray(b['normal']).save(Z + 'nor_gl_2k.jpg', quality=88, subsampling=0)
    Image.fromarray(np.dstack([m[..., 1], 255 - m[..., 3], m[..., 0]])).save(Z + 'arm_2k.jpg', quality=88, subsampling=0); pt.scheibenbild().save(Z + 'glas.png')
    k = min(G, 1024); f, nb, ao, rh, me = bilder(d, 'Material', k); p, no, _ = karte(T, k); f, rh, me = altern(p, no, np.clip(f * 1.35 + .012, 0, 1), rh, me, .05, .55, 12); ab('pickup_innen', f, nb, ao, rh, me)
