"""Rammer „Pickup“: Form → Modelle/pickup.glb, Bilder → Texturen/pickup_*. Bauen: autos.py pickup"""
import gemeinsam
from gemeinsam import *  # noqa: F401,F403


def baue():
    d = Datei(QUELLE + '/pickup.glb'); T = d.teile(); s = 1.06
    wandel(T, lambda p, n: np.stack([p[:, 0] * .97, p[:, 1] + .02, (p[:, 2] - .4795) * s], 1)); K = {t['name']: t for t in T}
    for t in T: t['mat'] = 'pickup'
    aus = [teil('karosse', [K['karosserie'], K['innenraum']]), teil('motor', [K['motor']])]
    for a, b, o in (('haube', 'motorhaube', (0, 1.42, 1.04)), ('tuer_l', 'tuer_l', (.98, 1.2, .74)), ('tuer_r', 'tuer_r', (-.98, 1.2, .74)), ('stoss_v', 'stossstange_v', (0, .63, 2.33)), ('stoss_h', 'stossstange_h', (0, .62, -2.85)), ('klappe', 'heckklappe', (0, .82, -2.85))): aus.append(teil(a, [K[b]], o))
    l = K['lenkrad']; aus.append(teil('lenkrad', [l], (l['P'].min(0) + l['P'].max(0)) / 2))
    for a in ('v', 'h'):
        r = K[f'rad_{a}r']; c = (r['P'].min(0) + r['P'].max(0)) / 2; r = dict(r, P=(r['P'] - c) * [1.15, 1.02, 1.02 / s]); aus.append(teil('rad_' + a, [r]))
    modell('pickup', aus); f, nb, ao, rh, me = bilder(d, 'Material', gemeinsam.G); p, no, da = karte(T, gemeinsam.G); X, y, z = -p[..., 0], p[..., 1], p[..., 2]; seite = np.abs(no[..., 0]) > .6
    rad = np.zeros_like(da)
    for t in T:
        if t['name'].startswith('rad'): _, _, q = karte([t], 512); rad |= np.asarray(Image.fromarray(q).resize((gemeinsam.G, gemeinsam.G)))
    f = f * 1.35; weiss = np.array([.74, .70, .60]); rot = np.array([.50, .035, .02]); aussen = (np.abs(X) > .85) & seite & ~rad
    band = aussen & (np.abs(y - .93) < .16) & (np.abs(z) < 2.3); f = misch(f, rot, band * weich(.38, .46, rausch(p, .16, 5, 4)) * .9)
    for q in (1, -1): f = misch(f, weiss, aussen * (X * q > 0) * stempel(schrift('SCHROTT ODER TOT'), z * q, y, -1.75 * q, .94, 1.7, .17) * weich(.3, .4, rausch(p, .07, 9, 3)))
    haube = (no[..., 1] > .5) & (z > .95) & (y > 1.2); a = np.abs(np.abs(X) - np.abs(z - 1.7) * 1.05); f = misch(f, rot, haube * weich(.12, .09, a) * (np.abs(z - 1.7) < .5) * weich(.33, .42, rausch(p, .12, 6, 3)))   # großes X auf der Haube
    f, rh, me = altern(p, no, f, rh, me, .15, .55, 12); ab('pickup', f, nb, ao, rh, me)
