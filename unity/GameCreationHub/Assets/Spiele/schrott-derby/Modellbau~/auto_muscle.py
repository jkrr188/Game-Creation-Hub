"""Spielerauto „Muscle“ (13, Haifischmaul): Form → Modelle/muscle.glb, Bilder → Texturen/muscle_*. Bauen: autos.py muscle"""
import gemeinsam
from gemeinsam import *  # noqa: F401,F403


def baue():
    d = Datei(QUELLE + '/muscle_car.glb'); T = d.teile(); rot = lambda p: np.stack([-p[:, 2], p[:, 1], p[:, 0]], 1)
    for t in T: t['P'] = rot(t['P']); t['N'] = rot(t['N'])   # vorn war +X; rechts bleibt rechts
    for t in T:
        rad = t['name'].startswith('rad'); t['P'] = t['P'] - [0, 0, .0897]; t['P'][:, 1] += .72 if not rad else .7006
    for t in T: t['mat'] = {'05___Default': 'lack', 'chrome': 'chrom', 'insidebasis': 'innen', 'tires': 'reifen', 'underhull': 'unten', 'windshield': 'glas', 'colorglass': 'lampen', 'plate': 'weg'}[t['mat']]
    raeder = [t for t in T if t['name'].startswith('rad')]; rest = [t for t in T if not t['name'].startswith('rad') and t['mat'] != 'weg']; aus = []; K = {t['mat']: t for t in rest}; L = K['lack']; m = mitte(L); n = normale(L); X = -m[:, 0]
    haube = (np.abs(X) < .70) & (m[:, 2] > .70) & (m[:, 2] < 2.10) & (n[:, 1] > .45) & (m[:, 1] > .72); tuer = lambda s: (X * s > .72) & (m[:, 2] > -.80) & (m[:, 2] < .66) & (m[:, 1] > .26) & (m[:, 1] < 1.0) & (n[:, 0] * -s > .3)
    tr, tl = tuer(1), tuer(-1); C = K['chrom']; sv = kasten(C, (-1.2, .45, 2.05), (1.2, .72, 2.5)); sh = kasten(C, (-1.2, .45, -2.65), (1.2, .74, -2.3))
    def lenk(q): return kasten(q, (.18, .68, .06), (.68, 1.16, .28))
    lr = lenk(C); li = lenk(K['innen']); o = (.42, .93, .16)
    aus += [teil('karosse', [wahl(L, ~(haube | tr | tl)), wahl(C, ~(sv | sh | lr)), wahl(K['innen'], ~li), K['reifen'], K['unten']]), teil('glas', [K['glas'], K['lampen']]), teil('haube', [wahl(L, haube)], (0, .98, .72)), teil('tuer_r', [wahl(L, tr)], (-.95, .65, .66)), teil('tuer_l', [wahl(L, tl)], (.95, .65, .66)), teil('stoss_v', [wahl(C, sv)], (0, .58, 2.3)), teil('stoss_h', [wahl(C, sh)], (0, .6, -2.4)), teil('lenkrad', [wahl(C, lr), wahl(K['innen'], li)], o)]
    rad = [t for t in raeder if t['name'] == 'rad_vr']; z = np.concatenate([t['P'] for t in rad]); c = (z.min(0) + z.max(0)) / 2
    for t in rad: t['P'] = (t['P'] - c) * [1.3 * .36 / .34, .36 / .34, .36 / .34]  # breite Schlappen
    aus.append(teil('rad', rad)); modell('muscle', aus)
    # Lack
    p, no, da = karte([L], gemeinsam.G); X = -p[..., 0]; y, zz = p[..., 1], p[..., 2]; f0, nb, ao, rh, me = bilder(d, '05___Default', gemeinsam.G); lum = f0.max(-1); schwarz = lum < .2
    lack = np.zeros_like(f0) + np.array([.70, .235, .035]); lack = misch(lack, np.zeros_like(lack) + .045, schwarz * 1.); lack *= (.86 + .28 * rausch(p, .8, 3, 3))[..., None]
    seite = np.abs(no[..., 0]) > .55
    grund = ((X > 0) & seite & (zz > -.80) & (zz < .66) & (y < 1.02)) | ((X < 0) & seite & (zz > 1.05) & (y > .3)); lack = misch(lack, np.zeros_like(lack) + np.array([.30, .31, .30]), grund * weich(.30, .38, rausch(p, .3, 8, 3)))   # Türen und Kotflügel vom Schrottplatz, nur grundiert
    zahl = schrift('13'); kreis = lambda u, v, mu, mv, r: weich(r, r - .008, np.hypot(u - mu, v - mv)); weiss = np.array([.80, .77, .68])
    for s in (1, -1):
        u = zz * s; w = seite & (X * s > 0); lack = misch(lack, weiss, w * kreis(u, y, -.07 * s, .66, .31) * weich(.25, .33, rausch(p, .1, 21, 3))); lack = misch(lack, np.array([.03, .03, .03]), w * stempel(zahl, u, y, -.07 * s, .66, .42, .36))
        zahn = np.abs(((zz - 1.55) * 5.2) % 1 - .5) * 2; maul = w * (zz > 1.52) * (zz < 2.42) * weich(.40, .41, y) * weich(.66, .65, y)
        lack = misch(lack, np.array([.36, .02, .015]), maul); lack = misch(lack, weiss, maul * np.maximum(weich(.0, .05, (y - .53) - .12 * zahn), weich(.0, .05, .53 - y - .10 * (1 - zahn)))) # Haifischmaul an der Front
    oben = no[..., 1] > .6; dach = oben & (zz > -.75) & (zz < .35) & (y > 1.15); lack = misch(lack, weiss, dach * kreis(X, zz, 0, -.18, .42) * weich(.25, .33, rausch(p, .1, 22, 3))); lack = misch(lack, np.array([.03, .03, .03]), dach * stempel(zahl, X, zz, 0, -.18, .60, .50))
    strich = seite & (zz < -1.72) & (zz > -2.2) & (y > .72) & (y < .90) & (((zz * 14) % 1) < .35); lack = misch(lack, weiss, strich * 1.)   # Abschuss-Striche
    f, r, mm = altern(p, no, lack, np.full(y.shape, .38), np.zeros(y.shape), .42, .7, 4); ab('muscle_lack', f, nb, ao, r, mm)
    for mat, neu, g, rost, dr in (('chrome', 'muscle_chrom', 1024, .55, .5), ('insidebasis', 'muscle_innen', 1024, .2, .3), ('tires', 'muscle_reifen', 512, .0, .55), ('underhull', 'muscle_unten', 512, .7, .7)):
        q = {'chrome': 'chrom', 'insidebasis': 'innen', 'tires': 'reifen', 'underhull': 'unten'}[mat]; f, nb, ao, rh, me = bilder(d, mat, g); netze = [t for t in rest if t['mat'] == q] + ([dict(t, P=t['P'] + [0, .36, 0]) for t in rad if t['mat'] == q]); p, no, da = karte(netze, g)
        f, rh, me = altern(p, no, f * (.75 if q == 'chrom' else 1.25) + (.02 if q != 'chrom' else 0), np.clip(rh + (.12 if q == 'chrom' else 0), 0, 1), me, rost, dr, 31); ab(neu, f, nb, ao, rh, me, g)
