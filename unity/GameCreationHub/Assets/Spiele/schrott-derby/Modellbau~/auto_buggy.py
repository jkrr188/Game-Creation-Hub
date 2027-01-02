"""Schütze „Buggy“: Form → Modelle/buggy.glb, Bilder → Texturen/buggy_*. Bauen: autos.py buggy"""
import gemeinsam
from gemeinsam import *  # noqa: F401,F403


def baue():
    d = Datei(QUELLE + '/buggy.glb'); T = d.teile(); s = 1.117
    def f(p, name):
        x = p[:, 0] + .1294; z = p[:, 2] - .0359; t = np.clip((z + 1.09) / 2.18, 0, 1); T_ = 1.3707 + (1.0687 - 1.3707) * t; w0 = .52; k = (.84 - .13 - w0) / (T_ - .13 - w0); a = np.abs(x); a = np.where(a > w0, w0 + (a - w0) * k, a)
        return np.stack([np.sign(x) * a if not name.startswith('rad') else x, p[:, 1] + .392, z * s], 1)
    wandel(T, f); K = {t['name']: t for t in T}
    for t in T: t['mat'] = 'buggy'
    l = K['lenkrad']; B = K['karosserie']; m = mitte(B); n = normale(B); haube = (m[:, 2] > .58) & (n[:, 1] > .6) & (np.abs(m[:, 0]) < .36) & (m[:, 1] > .85)
    aus = [teil('karosse', [wahl(B, ~haube)]), teil('haube', [wahl(B, haube)], (0, 1.1, .6)), teil('lenkrad', [l], (l['P'].min(0) + l['P'].max(0)) / 2)]
    for a in ('v', 'h'):
        r = K[f'rad_{a}r']; c = (r['P'].min(0) + r['P'].max(0)) / 2; r = dict(r, P=(r['P'] - c) * [1.25, .99, .99 / s]); aus.append(teil('rad_' + a, [r]))
    modell('buggy', aus); fa, nb, ao, rh, me = bilder(d, 'material_0', gemeinsam.G); p, no, da = karte(T, gemeinsam.G); X, y, z = -p[..., 0], p[..., 1], p[..., 2]
    rotton = (fa[..., 0] > fa[..., 1] * 1.6) & (fa[..., 0] > .08); from scipy import ndimage; blech = ndimage.binary_closing(rotton, iterations=5) # nur die dunkelroten Bleche werden umlackiert
    gelb = np.array([.74, .47, .03]); schw = np.array([.03, .03, .032]); streif = (((z * .9 + y * 1.0 + np.abs(X) * .9) * 3.1) % 1) < .5; neu = np.where(streif[..., None], gelb, schw); fa = misch(fa * 1.15, neu, blech * weich(.30, .38, rausch(p, .13, 3, 4))); rh = rh * (1 - blech) + .5 * blech; me = me * (1 - blech)
    fa, rh, me = altern(p, no, fa, rh, me, .30, .7, 23, .6); ab('buggy', fa, nb, ao, rh, me)
