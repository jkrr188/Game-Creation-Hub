"""Boss-Truck: Form → Modelle/bosstruck.glb, Bilder → Texturen/boss_*. Bauen: autos.py bosstruck"""
import gemeinsam
from gemeinsam import *  # noqa: F401,F403


def baue():
    d = Datei(QUELLE + '/truck.glb'); T = d.teile(); s = 1.1474; sy = 1.07
    wandel(T, lambda p, n: np.stack([(p[:, 0] + .0129) * s, p[:, 1] * sy + .02, (p[:, 2] + .2495) * s], 1)); K = {t['name']: t for t in T}
    for t in T: t['mat'] = {'truck_wheels_baked': 'raeder', 'truck_main_body_baked': 'lack', 'truck_chrome_pieces_baked': 'chrom'}[t['mat']]
    C = K['chrom']; B = K['karosserie']; sv = kasten(C, (-1.6, .35, 2.9), (1.6, .82, 3.5)); aus = [teil('karosse', [B, wahl(C, ~sv)]), teil('stoss_v', [wahl(C, sv)], (0, .6, 3.2))]
    for a, b in (('v', 'rad_vr'), ('h', 'rad_hr')):
        r = K[b]; c = (r['P'].min(0) + r['P'].max(0)) / 2; aus.append(teil('rad_' + a, [dict(r, P=(r['P'] - c) * [1, .62 / .5718 / sy, .62 / .5718 / s])]))
    modell('bosstruck', aus); fa, nb, ao, rh, me = bilder(d, 'truck_main_body_baked', gemeinsam.G); p, no, da = karte([B], gemeinsam.G); X, y, z = -p[..., 0], p[..., 1], p[..., 2]
    blau = (fa[..., 2] > fa[..., 0] * 1.08) & (fa.max(-1) > .08); l = fa.max(-1, keepdims=True); rot = np.array([.36, .022, .016]); schw = np.array([.035, .033, .032])
    fl = z - 1.7 + (rausch(p * np.array([1, 1, .35]), .28, 5, 3) - .5) * 3.0 - .35 * (y - 1.6); neu = np.zeros_like(fa) + rot * (.7 + 1.0 * l); neu = misch(neu, schw, weich(.35, .25, fl)); neu = misch(neu, np.array([.85, .42, .03]), weich(.18, .24, fl) * weich(.40, .32, fl)) # Flammen von der Front nach hinten
    k = np.array(blau, np.float32); fa = misch(fa, neu, k); weiss = np.array([.78, .74, .64]); seite = (np.abs(no[..., 0]) > .7) & blau
    rh = np.where(blau, .45, rh); me = np.where(blau, 0, me); fa, rh, me = altern(p, no, fa, rh, me, .32, .6, 41, 1.3); ab('boss_lack', fa, nb, ao, rh, me)
    for mat, q, neu, ro, dr in (('truck_chrome_pieces_baked', [C], 'boss_chrom', .35, .3), ('truck_wheels_baked', [K['rad_vr'], K['rad_hr']], 'boss_raeder', .35, .6)):
        fa, nb, ao, rh, me = bilder(d, mat, 1024); p, no, da = karte(q, 1024); fa, rh, me = altern(p, no, fa * .8, np.clip(rh + .1, 0, 1), me, ro, dr, 47); ab(neu, fa, nb, ao, rh, me, 1024)
