"""Boss-Truck: Form → Modelle/bosstruck.glb, Bilder → Texturen/boss_*. Bauen: autos.py bosstruck. Anbauten und Flammen: boss_teile.py"""
import boss_teile as bt
import gemeinsam
import veredeln
from gemeinsam import *  # noqa: F401,F403

ALT = dict(kanten=.72, kratzer=.55, rost=.42, staub=.26, laeufer=.6, fugen=.7, abwechslung=.8)


def form(d):
    T = d.teile(); s = 1.1474; sy = 1.07
    wandel(T, lambda p, n: np.stack([(p[:, 0] + .0129) * s, p[:, 1] * sy + .02, (p[:, 2] + .2495) * s], 1)); K = {t['name']: t for t in T}
    for t in T: t['mat'] = {'truck_wheels_baked': 'raeder', 'truck_main_body_baked': 'lack', 'truck_chrome_pieces_baked': 'chrom'}[t['mat']]
    C, B = K['chrom'], K['karosserie']
    # Scheiben: eigene Stücke im Chrom, werden durchsichtig; die Sattelplatte weicht der Pritsche, die Rahmenenden dem Stoßbalken
    gl = kasten(C, (-1.40, 2.20, 1.7), (1.40, 3.08, 3.25)) & ~kasten(C, (-1.45, 2.85, 2.3), (1.45, 2.95, 2.55))
    weg = kasten(B, (-.66, 1.10, -3.5), (.66, 1.65, -1.85)) | kasten(B, (-.66, .40, -3.95), (.66, 1.10, -3.5))
    glas = dict(wahl(C, gl), mat='glas_hell'); C = wahl(C, ~gl); B = wahl(B, ~weg)
    k = veredeln.fasen([bt.als_netz('karosse', [B, C])], budget=1.17)[0]
    B, C = (next(t for t in bt.als_teile(k) if t['mat'] == m) for m in ('lack', 'chrom'))
    n = bt.heck(); i = bt.kabine()
    for m, q in i.teile.items(): n.teile.setdefault(m, []).extend(q)
    neu = veredeln.atlas([n])[0]
    return K, B, C, glas, neu


def baue():
    g = gemeinsam.G; d = Datei(QUELLE + '/truck.glb'); K, B, C, glas, neu = form(d)
    sv = kasten(C, (-1.6, .35, 2.9), (1.6, .82, 3.5))
    aus = [teil('karosse', [B, wahl(C, ~sv), *bt.als_teile(neu, 'teile')]), teil('glas', [glas]), teil('stoss_v', [wahl(C, sv)], (0, .6, 3.2))]
    for a, b in (('v', 'rad_vr'), ('h', 'rad_hr')):
        r = K[b]; c = (r['P'].min(0) + r['P'].max(0)) / 2; aus.append(teil('rad_' + a, [dict(r, P=(r['P'] - c) * [1, .62 / .5718 / 1.07, .62 / .5718 / 1.1474])]))
    modell('bosstruck', aus)
    wagen = [bt.als_netz('karosse', [B, C, glas]), bt.als_netz('rad_v', [K['rad_vr']]), bt.als_netz('rad_h', [K['rad_hr']])]; wagen[0].teile.update(neu.teile)

    # ---- Lack: schwarz mit Flammen, nur auf den Blechen (der Rahmen bleibt Stahl) ----
    fa, nb, ao, rh, me = bilder(d, 'truck_main_body_baked', g); p, no, tri, _ = bt.orte(B, g); l, c = stuecke(B); u = B['U'][B['I']].mean(1) % 1; f0 = fa[(u[:, 1] * g).astype(int) % g, (u[:, 0] * g).astype(int) % g]
    fl = np.linalg.norm(np.cross(*(B['P'][B['I'][:, k]] - B['P'][B['I'][:, 0]] for k in (1, 2))), axis=1); summe = lambda w: np.bincount(l, w * fl, c)
    blech = (summe(f0[:, 2]) > summe(f0[:, 0]) * 1.03)[l][tri]; X, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]; kab = blech & (z > .2)
    licht = (fa[..., 0] > .6) & (fa[..., 1] < .25); orig = fa
    grund = np.array([.052, .049, .048]) * (.8 + .4 * rausch(p, .5, 3, 4))[..., None]
    lack = np.where(kab[..., None], bt.flammenlack(p, no, grund), grund); fa = np.where(blech[..., None], lack, fa * .62 * (.8 + .5 * rausch(p, .4, 5, 3))[..., None]); rh = np.where(blech, .40 + .2 * rausch(p, .3, 6, 3), np.clip(rh + .1, 0, 1)); me = np.where(blech, 0, me * .7)
    # Ruß hinter den Auspuffrohren, Rost um die Radläufe
    russ = blech * weich(1.25, .25, z) * weich(.35, .95, X) * weich(1.2, 2.2, y) * (.35 + .9 * rausch(p * [1, .4, 1], .35, 8, 4)); fa = misch(fa, np.array([.022, .020, .019]), np.clip(russ, 0, .92) * (z > .2)); rh = rh + (.9 - rh) * np.clip(russ, 0, 1)
    rad = lambda zz: np.hypot(y - .62, z - zz); lauf = np.maximum(weich(1.02, .70, rad(2.30)), np.maximum(weich(.86, .66, rad(-1.63)), weich(.86, .66, rad(-2.97)))) * (X > .7)
    unten = np.maximum(weich(1.12, .80, y) * (z > .2), (~blech) * .30); fa, rh, me = bt.rosten(fa, rh, me, p, no, (rausch(p, .16, 11, 5) * .9 + .55 * np.maximum(lauf, unten * .9) - .12) * np.clip(np.maximum(lauf, unten) * 3, 0, 1) * (1 - licht)); fa = np.where(licht[..., None], orig * .8, fa)
    bt.altern_lassen('boss_lack', 'lack', wagen, fa, nb, ao, rh, me, ALT, 41)

    # ---- Chrom: Auspuff heiß und verrußt, Radläufe rostig ----
    h = g // 2; fa, nb, ao, rh, me = bilder(d, 'truck_chrome_pieces_baked', h); p, no, tri, _ = bt.orte(C, h); X, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
    fa = fa * .80; rh = np.clip(rh + .14 + .12 * rausch(p, .2, 4, 3), 0, 1); rohr = (X > .7) & (X < 1.2) & (y > 1.40) & (z > -.25) & (z < .26)
    heiss = rohr * rausch(p * [1, .5, 1], .30, 5, 3); fa = misch(fa, fa * np.array([.86, .60, .36]), weich(.25, .55, heiss)); fa = misch(fa, fa * np.array([.50, .46, .66]), weich(.55, .78, heiss) * .8)
    russ = rohr * np.clip(weich(3.15, 3.66, y) * 1.1 + weich(.50, .72, rausch(p * [1, .35, 1], .18, 7, 4)) * .75, 0, .95); fa = misch(fa, np.array([.028, .025, .024]), russ); rh = rh + (.92 - rh) * russ; me = me * (1 - .9 * russ)
    lauf = weich(1.0, .72, np.hypot(y - .62, z - 2.30)) * (X > 1.3) * (z < 3.1); m = np.maximum(np.maximum(lauf, rohr * weich(2.1, 1.5, y) * .8), weich(.75, .35, y) * .55); fa, rh, me = bt.rosten(fa, rh, me, p, no, (rausch(p, .13, 12, 5) * .9 + .42 * m - .10) * np.clip(m * 3, 0, 1))
    bt.altern_lassen('boss_chrom', 'chrom', wagen, fa, nb, ao, rh, me, dict(ALT, kanten=.4, rost=.38, staub=.24), 47, 'metall')
    fa, nb, ao, rh, me = bilder(d, 'truck_wheels_baked', h); bt.altern_lassen('boss_raeder', 'raeder', wagen, fa * .72, nb, ao, np.clip(rh + .1, 0, 1), me, dict(ALT, rost=.45, staub=.32, abwechslung=.4), 53, None)

    # ---- Anbauten: eigener Bogen, Farbe je Stoff ----
    bt.schreiben('boss_teile', veredeln.bilder(bt.ohne_verzerrte(wagen, list(neu.teile)), dict(ALT, rost=.55, staub=.28), g, 59, dict(bt.STOFFE, glas_hell=dict(art='glas')), gruppe=list(neu.teile)), g)
