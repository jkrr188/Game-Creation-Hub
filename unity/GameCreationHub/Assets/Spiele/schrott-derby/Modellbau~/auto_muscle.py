"""Spielerauto „Muscle“ (13, Haifischmaul): Form → Modelle/muscle.glb, Bilder → Texturen/muscle_*. Bauen: autos.py muscle"""
import gemeinsam
import muscle_teile
from gemeinsam import *  # noqa: F401,F403
from raeder import ohne_trommeln, rad_teil


# Alter des Lacks (Regler von Basis/Modellbau~/veredeln.py, 0..1)
REGLER = dict(kanten=.82, kratzer=1, rost=.66, staub=.38, laeufer=.95, fugen=1, abwechslung=.6)


def baue():
    d = Datei(QUELLE + '/muscle_car.glb'); T = d.teile(); rot = lambda p: np.stack([-p[:, 2], p[:, 1], p[:, 0]], 1)
    for t in T: t['P'] = rot(t['P']); t['N'] = rot(t['N'])   # vorn war +X; rechts bleibt rechts
    for t in T:
        rad = t['name'].startswith('rad'); t['P'] = t['P'] - [0, 0, .0897]; t['P'][:, 1] += .72 if not rad else .7006
    for t in T: t['mat'] = {'05___Default': 'lack', 'chrome': 'chrom', 'insidebasis': 'innen', 'tires': 'reifen', 'underhull': 'unten', 'windshield': 'glas', 'colorglass': 'lampen', 'plate': 'weg'}[t['mat']]
    raeder = [t for t in T if t['name'].startswith('rad')]; rest = [t for t in T if not t['name'].startswith('rad') and t['mat'] != 'weg']; aus = []; K = {t['mat']: t for t in rest}; L = K['lack']; K, neu = muscle_teile.umbau(K, muscle_teile.strahl(L)); m = mitte(L); n = normale(L); X = -m[:, 0]
    haube = (np.abs(X) < .70) & (m[:, 2] > .70) & (m[:, 2] < 2.10) & (n[:, 1] > .45) & (m[:, 1] > .72); tuer = lambda s: (X * s > .72) & (m[:, 2] > -.80) & (m[:, 2] < .66) & (m[:, 1] > .26) & (m[:, 1] < 1.0) & (n[:, 0] * -s > .3)
    tr, tl = tuer(1), tuer(-1); C = K['chrom']; sv = kasten(C, (-1.2, .45, 2.05), (1.2, .72, 2.5)); sh = kasten(C, (-1.2, .45, -2.65), (1.2, .74, -2.3))
    def lenk(q): return kasten(q, (.18, .68, .06), (.68, 1.16, .28))
    lr = lenk(C); li = lenk(K['innen']); o = (.42, .93, .16)
    aus += [teil('karosse', [wahl(L, ~(haube | tr | tl)), wahl(C, ~(sv | sh | lr)), wahl(K['innen'], ~li), K['reifen'], ohne_trommeln(K['unten']), *neu['karosse']]), teil('glas', [K['glas'], *neu['glas']]), teil('haube', [wahl(L, haube)], (0, .98, .72)), teil('tuer_r', [wahl(L, tr), *neu['tuer_r']], (-.95, .65, .66)), teil('tuer_l', [wahl(L, tl), *neu['tuer_l']], (.95, .65, .66)), teil('stoss_v', [wahl(C, sv)], (0, .58, 2.3)), teil('stoss_h', [wahl(C, sh)], (0, .6, -2.4)), teil('lenkrad', [wahl(C, lr), wahl(K['innen'], li)], o)]
    rad = [t for t in raeder if t['name'] == 'rad_vr']; z = np.concatenate([t['P'] for t in rad]); c = (z.min(0) + z.max(0)) / 2
    for t in rad: t['P'] = (t['P'] - c) * [1.3 * .36 / .34, .36 / .34, .36 / .34]  # breite Schlappen
    aus.append(rad_teil('muscle')); modell('muscle', aus)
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
    # Sonne bleicht oben aus, Radläufe rosten von der Kante her; Kanten, Fugen, Läufer, Staub und Kratzer rechnet veredeln.py
    sonne = weich(.55, .95, no[..., 1]) * (.35 + .5 * rausch(p, .7, 6, 3)) * np.where(schwarz, .35, 1); lack = misch(lack, lack * .80 + lack.mean(-1, keepdims=True) * .13 + .065, sonne)
    bogen = np.abs(np.hypot(np.abs(zz) - 1.42, y - .36) - .415); fein = rausch(p, .05, 14, 3); spalt = muscle_teile.spaltmass(L, p); fuge = weich(.0058, .0026, spalt); rost = dreiseitig(ROST, p, no, .5) * np.array([1, .74, .56]) * (.30 + .42 * fein[..., None])
    rb = seite * weich(.47, .56, .62 * rausch(p, .16, 12, 3) + .38 * fein + .24 * weich(.055, .0, bogen) - .17) * weich(.075, .03, bogen)
    lack = misch(lack, rost, rb); r = np.where(schwarz, .46, .34) + .14 * sonne; r = r + (.88 - r) * rb
    # Rost quillt aus den Fugen, die Fuge selbst ist dunkel; Steinschlag vorn
    nah = weich(.045, .004, spalt); rf = weich(.54, .66, .6 * rausch(p, .11, 15, 3) + .4 * fein + .16 * nah) * weich(.05, .4, nah); rb = np.maximum(rb, rf); lack = misch(lack, rost, rf); r = r + (.88 - r) * rf
    stein = weich(.755, .79, rausch(p, .020, 18, 2)) * weich(1.55, 2.25, zz) * (weich(.1, .6, no[..., 2]) + .55 * (no[..., 1] > .5)).clip(0, 1); lack = misch(lack, np.zeros_like(lack) + np.array([.24, .15, .11]), stein); r = r + (.7 - r) * stein
    lack *= (1 - .88 * fuge)[..., None]; r = r + (.9 - r) * fuge
    muscle_teile.lack([t for t in aus if t['name'] != 'rad'], lack, nb, ao, r, np.zeros(y.shape), REGLER, gemeinsam.G); muscle_teile.atlas()
    for mat, neu, g, rost, dr in (('chrome', 'muscle_chrom', 1024, .30, .35), ('insidebasis', 'muscle_innen', 1024, .05, .2), ('tires', 'muscle_reifen', 512, .0, .55), ('underhull', 'muscle_unten', 512, .7, .7)):
        q = {'chrome': 'chrom', 'insidebasis': 'innen', 'tires': 'reifen', 'underhull': 'unten'}[mat]; f, nb, ao, rh, me = bilder(d, mat, g); netze = [t for t in rest if t['mat'] == q] + ([dict(t, P=t['P'] + [0, .36, 0]) for t in rad if t['mat'] == q]); p, no, da = karte(netze, g)
        f, rh, me = altern(p, no, f * dict(chrom=.95, innen=1.9).get(q, 1.25) + dict(chrom=0, innen=.13).get(q, .02), np.clip(rh + (.12 if q == 'chrom' else 0), 0, 1), me, rost, dr, 31); ab(neu, f, nb, ao, rh, me, g)
