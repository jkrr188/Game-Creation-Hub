"""Schütze „Buggy“: Form → Modelle/buggy.glb, Bilder → Texturen/buggy_*. Bauen: autos.py buggy. Lack und Nähte: buggy_teile.py"""
import boss_teile as bt
import buggy_teile as bu
import gemeinsam
from gemeinsam import *  # noqa: F401,F403


def baue():
    d = Datei(QUELLE + '/buggy.glb'); T = d.teile(); s = 1.117
    def f(p, name):
        x = p[:, 0] + .1294; z = p[:, 2] - .0359; t = np.clip((z + 1.09) / 2.18, 0, 1); T_ = 1.3707 + (1.0687 - 1.3707) * t; w0 = .52; k = (.84 - .13 - w0) / (T_ - .13 - w0); a = np.abs(x); a = np.where(a > w0, w0 + (a - w0) * k, a)
        return np.stack([np.sign(x) * a if not name.startswith('rad') else x, p[:, 1] + .392, z * s], 1)
    wandel(T, f); K = {t['name']: t for t in T}
    for t in T: t['mat'] = 'buggy'
    B = K['karosserie']; spitze = (np.linalg.norm(np.stack([np.abs(B['P'][:, 0]) - .44, B['P'][:, 1] - .58, B['P'][:, 2] - .53], 1), axis=1) < .02) & (B['N'][:, 0] * B['P'][:, 0] < 0); B['P'][spitze, 0] *= .86  # inneres Blech stach durch die Seitenwand
    l = K['lenkrad']; B = K['karosserie']; m = mitte(B); n = normale(B); haube = (m[:, 2] > .58) & (n[:, 1] > .6) & (np.abs(m[:, 0]) < .36) & (m[:, 1] > .85)
    aus = [teil('karosse', [wahl(B, ~haube)]), teil('haube', [wahl(B, haube)], (0, 1.1, .6)), teil('lenkrad', [l], (l['P'].min(0) + l['P'].max(0)) / 2)]
    for a in ('v', 'h'):
        r = K[f'rad_{a}r']; c = (r['P'].min(0) + r['P'].max(0)) / 2; r = dict(r, P=(r['P'] - c) * [1.25, .99, .99 / s]); aus.append(teil('rad_' + a, [r]))
    modell('buggy', aus)

    g = gemeinsam.G; fa, nb, ao, rh, me = bilder(d, 'material_0', g); wagen = [bt.als_netz('karosse', [B, l])] + [bt.als_netz('rad_' + a, [K[f'rad_{a}r']]) for a in 'vh']
    ganz = dict(B, P=np.concatenate([t['P'] for t in T]), N=np.concatenate([t['N'] for t in T]), U=np.concatenate([t['U'] for t in T]), I=np.concatenate([t['I'] + o for t, o in zip(T, np.cumsum([0] + [len(t['P']) for t in T]))]))
    st, zahl = stuecke(B); nr = np.full(len(ganz['I']), -1); v = sum(len(t['I']) for t in T[:[t['name'] for t in T].index('karosserie')]); nr[v:v + len(st)] = st  # welches Stück liegt auf welchem Bildpunkt
    m3 = mitte(B); gross = lambda w: np.bincount(st[w], minlength=zahl); q = B['P'][B['I']].reshape(-1, 3); ausmass = np.array([np.ptp(B['P'][B['I'][st == i]].reshape(-1, 3), axis=0) for i in range(zahl)]); lang = np.argsort(-ausmass[:, 2])[:2]  # Rohrrahmen und Bleche sind die beiden längsten Stücke
    rohr, blech = sorted(lang, key=lambda i: -(st == i).sum())
    p, no, tri, _ = bt.orte(ganz, g); nr = nr[tri]; auto = nr >= 0; rahmen, platte = nr == rohr, nr == blech; x, y, z = p[..., 0], p[..., 1], p[..., 2]
    aussen = (no * (p - np.stack([x * 0, x * 0 + .85, np.clip(z, -1.1, 1.2)], -1))).sum(-1) > -.14  # Außenseite der Bleche

    # ---- Bleche: Farbschichten und Nummer; innen nur graue Grundierung ----
    f, hoch, blank = bu.lack(p, no, aussen); innen = np.array([.17, .165, .155]) * (.8 + .4 * rausch(p, .3, 5, 4))[..., None]; a = platte & aussen
    fa = np.where(a[..., None], f, np.where(platte[..., None], innen, fa)); rh = np.where(platte, .46 + .25 * rausch(p, .2, 6, 3), rh); me = np.where(platte, 0, me); rost = np.where(a, blank * .9, 0)
    # ---- Rohre: dunkler Stahl, Raupen an den Stößen, dort angelaufen und rostig ----
    D, schuppe = bu.naehte(p, rahmen, *bu.nahtpunkte(B, rohr)); fleck = rausch(p, .07, 31, 4); raupe = weich(.0085, .0055, D); heiss = weich(.045, .012, D) * (1 - raupe)
    fa = np.where(rahmen[..., None], fa * np.array([.62, .60, .58]) * (.75 + .5 * rausch(p, .25, 33, 4))[..., None], fa); fa = misch(fa, np.array([.15, .115, .13]), heiss * .6); fa = misch(fa, np.array([.50, .46, .41]) * (.55 + .6 * schuppe)[..., None], raupe)
    rost = np.maximum(rost, rahmen * weich(.16, .02, D) * weich(.30, .62, fleck) * .8 * (1 - .6 * raupe)); rost = np.maximum(rost, rahmen * weich(.64, .76, fleck + .10 * weich(.8, .4, y)) * .8)
    # ---- Öl: Motor und Wanne darunter ----
    motor = auto & ~rahmen & ~a & (z < -.80) & (z > -1.66) & (np.abs(x) < .56) & (y < 1.30); oel = motor * weich(.38, .60, rausch(p * [1, .35, 1], .16, 41, 4) + .12 * weich(1.1, .6, y)); oel = np.maximum(oel, (rahmen & (z < -.9) & (y < .55)) * weich(.52, .66, rausch(p, .15, 43, 3)))
    rost = np.maximum(rost, motor * weich(.55, .70, rausch(p, .12, 45, 4)) * .8) * (1 - oel)
    fa, rh, me = bt.rosten(fa, rh, me, p, no, rost); fa = misch(fa, np.array([.030, .024, .018]), oel * .88); rh = rh + (.16 - rh) * oel * .9
    nb = bu.erhaben(nb, (a * hoch * .9 + raupe * (1.1 + .9 * schuppe)).astype(np.float32) * g / 2048, 1.3)
    bt.altern_lassen('buggy', 'buggy', wagen, fa, nb, ao, rh, me, dict(kanten=.38, kratzer=.75, rost=.22, staub=.42, laeufer=.5, fugen=.7, abwechslung=.6), 23, None)
