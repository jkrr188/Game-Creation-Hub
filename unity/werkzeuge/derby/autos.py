"""Macht aus den Laptop-Modellen (Assets/Basis/Modelle/fahrzeuge|wracks, CC-BY) die Wagen des Schrott-Derbys:
Geometrie als .glb ohne Bilder (Teile einzeln, vorn = +Z, Boden = 0), dazu neu bemalte Texturen. Aufruf: autos.py <ordner mit glb> <Spiele/schrott-derby> [Kante] [nur]"""
import sys, os, numpy as np
from PIL import Image
from glb import Datei, stuecke, schreibe
from malen import *
QUELLE, ZIEL = sys.argv[1], sys.argv[2]; G = int(sys.argv[3]) if len(sys.argv) > 3 else 2048; NUR = sys.argv[4].split(',') if len(sys.argv) > 4 else None
BIB = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../../assets/library/')
os.makedirs(ZIEL + '/Modelle', exist_ok=True); os.makedirs(ZIEL + '/Texturen', exist_ok=True)
lin = lambda pfad, g: np.asarray(Image.open(pfad).convert('RGB').resize((g, g), Image.LANCZOS)).astype(np.float32) / 255
ROST = lin(BIB + 'aussen/rost/color.jpg', 1024); LEHM = np.array([.46, .36, .26], np.float32)

def bilder(d, mat, g):
    m = next(q for q in d.j['materials'] if q['name'] == mat); pb = m['pbrMetallicRoughness']; f = lambda t: np.asarray(d.bild(t['index']).resize((g, g), Image.LANCZOS)).astype(np.float32) / 255
    farbe = f(pb['baseColorTexture']); mr = f(pb['metallicRoughnessTexture']); ao = f(m['occlusionTexture'])[..., 0] if 'occlusionTexture' in m else np.ones((g, g), np.float32)
    return farbe, d.bild(m['normalTexture']['index']), ao, mr[..., 1] * pb.get('roughnessFactor', 1), mr[..., 2] * pb.get('metallicFactor', 1)
def ab(name, farbe, normal, ao, rauh, metall, g=None, ng=None):
    g = g or farbe.shape[0]; z = f'{ZIEL}/Texturen/{name}_'; Image.fromarray((np.clip(farbe, 0, 1) * 255).astype(np.uint8)).resize((g, g), Image.LANCZOS).save(z + 'farbe_2k.jpg', quality=84)
    arm = np.stack([ao, rauh, metall], -1); Image.fromarray((np.clip(arm, 0, 1) * 255).astype(np.uint8)).resize((min(g, 1024),) * 2, Image.LANCZOS).save(z + 'arm_2k.jpg', quality=82)
    if normal is not None: normal.resize((ng or min(g, normal.size[0]),) * 2, Image.LANCZOS).save(z + 'nor_gl_2k.jpg', quality=84)

def altern(p, n, farbe, rauh, metall, rost=.5, dreck=.5, saat=1, unten=.75):
    """Rost frisst sich von unten und an Flecken durch den Lack, Dreck spritzt von den Rädern hoch"""
    y = p[..., 1]; gross = rausch(p, .55, saat, 3); fein = rausch(p, .06, saat + 5, 3)
    kante = gross * .62 + fein * .38 + .16 * weich(unten, .25, y) + .05 * weich(.7, 1, n[..., 1]) - .30 + rost * .22
    r = weich(.42, .47, kante); rand = weich(.36, .42, kante) * (1 - r)
    f = misch(farbe, farbe * .45 + np.array([.10, .05, .03]), rand * .8); rt = dreiseitig(ROST, p, n, 1.3) * (.75 + .5 * gross[..., None]); f = misch(f, rt, r); rauh = rauh + (.86 - rauh) * r + .15 * rand; metall = metall * (1 - r) + .25 * r
    kratz = weich(.72, .78, rausch(p * np.array([1, 1, .10]), .025, saat + 9, 2)) * .35 * (1 - r); f = misch(f, f * .5 + .28, kratz)
    d = np.clip(dreck * (weich(.95, .15, y) * .95 + .35 * weich(.5, 1, n[..., 1])) * weich(.25, .75, rausch(p, .22, saat + 13, 4) + .25 * weich(.8, .2, y)), 0, .92); f = misch(f, LEHM * (.7 + .5 * fein[..., None]), d); rauh = rauh + (.95 - rauh) * d; metall = metall * (1 - d)
    return f, np.clip(rauh, .12, 1), np.clip(metall, 0, 1)

def teil(name, netze, ort=(0, 0, 0)): return dict(name=name, ort=np.array(ort, float), netze=netze)
def wahl(n, m): return dict(n, I=n['I'][m])
def mitte(n): return n['P'][n['I']].mean(1)
def normale(n): return n['N'][n['I']].mean(1)
def kasten(n, a, b):
    """Zusammenhängende Stücke, die ganz im Kasten liegen → Auswahl je Dreieck"""
    l, c = stuecke(n); m = np.zeros(len(l), bool); ecken = n['P'][n['I']]; lo = np.full((c, 3), 1e9); hi = -lo; np.minimum.at(lo, l, ecken.min(1)); np.maximum.at(hi, l, ecken.max(1)); ok = (lo >= np.array(a)).all(1) & (hi <= np.array(b)).all(1); return ok[l]
def wandel(teile, f):
    for t in teile:
        v = t['P'] + t['N'] * 1e-3; t['P'], w = f(t['P'], t['name']), f(v, t['name']); q = w - t['P']; t['N'] = q / (np.linalg.norm(q, axis=1, keepdims=True) + 1e-12)
def spiegeln_noetig(t):  # Reihenfolge der Ecken an die Normalen anpassen
    P = t['P'][t['I']]; k = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); s = (k * t['N'][t['I']].sum(1)).sum(1); return (s < 0).mean() > .5

def muscle():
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
    for t in rad: t['P'] = (t['P'] - c) * .36 / .34
    aus.append(teil('rad', rad)); schreibe(ZIEL + '/Modelle/muscle.glb', aus)
    # Lack
    p, no, da = karte([L], G); X = -p[..., 0]; y, zz = p[..., 1], p[..., 2]; f0, nb, ao, rh, me = bilder(d, '05___Default', G); lum = f0.max(-1); schwarz = lum < .2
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
    f, r, mm = altern(p, no, lack, np.full(y.shape, .38), np.zeros(y.shape), .55, .75, 4); ab('muscle_lack', f, nb, ao, r, mm)
    for mat, neu, g, rost, dr in (('chrome', 'muscle_chrom', 1024, .55, .5), ('insidebasis', 'muscle_innen', 1024, .2, .3), ('tires', 'muscle_reifen', 512, .0, .55), ('underhull', 'muscle_unten', 512, .7, .7)):
        q = {'chrome': 'chrom', 'insidebasis': 'innen', 'tires': 'reifen', 'underhull': 'unten'}[mat]; f, nb, ao, rh, me = bilder(d, mat, g); netze = [t for t in rest if t['mat'] == q] + ([dict(t, P=t['P'] + [0, .36, 0]) for t in rad if t['mat'] == q]); p, no, da = karte(netze, g)
        f, rh, me = altern(p, no, f * (.75 if q == 'chrom' else 1.25) + (.02 if q != 'chrom' else 0), np.clip(rh + (.12 if q == 'chrom' else 0), 0, 1), me, rost, dr, 31); ab(neu, f, nb, ao, rh, me, g)

def pickup():
    d = Datei(QUELLE + '/pickup.glb'); T = d.teile(); s = 1.06
    wandel(T, lambda p, n: np.stack([p[:, 0] * .97, p[:, 1] + .02, (p[:, 2] - .4795) * s], 1)); K = {t['name']: t for t in T}
    for t in T: t['mat'] = 'pickup'
    aus = [teil('karosse', [K['karosserie'], K['innenraum']]), teil('motor', [K['motor']])]
    for a, b, o in (('haube', 'motorhaube', (0, 1.42, 1.04)), ('tuer_l', 'tuer_l', (.98, 1.2, .74)), ('tuer_r', 'tuer_r', (-.98, 1.2, .74)), ('stoss_v', 'stossstange_v', (0, .63, 2.33)), ('stoss_h', 'stossstange_h', (0, .62, -2.85)), ('klappe', 'heckklappe', (0, .82, -2.85))): aus.append(teil(a, [K[b]], o))
    l = K['lenkrad']; aus.append(teil('lenkrad', [l], (l['P'].min(0) + l['P'].max(0)) / 2))
    for a in ('v', 'h'):
        r = K[f'rad_{a}r']; c = (r['P'].min(0) + r['P'].max(0)) / 2; r = dict(r, P=(r['P'] - c) * [1.15, 1.02, 1.02 / s]); aus.append(teil('rad_' + a, [r]))
    schreibe(ZIEL + '/Modelle/pickup.glb', aus); f, nb, ao, rh, me = bilder(d, 'Material', G); p, no, da = karte(T, G); X, y, z = -p[..., 0], p[..., 1], p[..., 2]; seite = np.abs(no[..., 0]) > .6
    rad = np.zeros_like(da)
    for t in T:
        if t['name'].startswith('rad'): _, _, q = karte([t], 512); rad |= np.asarray(Image.fromarray(q).resize((G, G)))
    f = f * 1.35; weiss = np.array([.74, .70, .60]); rot = np.array([.50, .035, .02]); aussen = (np.abs(X) > .85) & seite & ~rad
    band = aussen & (np.abs(y - .93) < .16) & (np.abs(z) < 2.3); f = misch(f, rot, band * weich(.38, .46, rausch(p, .16, 5, 4)) * .9)
    for q in (1, -1): f = misch(f, weiss, aussen * (X * q > 0) * stempel(schrift('SCHROTT ODER TOT'), z * q, y, -1.75 * q, .94, 1.7, .17) * weich(.3, .4, rausch(p, .07, 9, 3)))
    haube = (no[..., 1] > .5) & (z > .95) & (y > 1.2); a = np.abs(np.abs(X) - np.abs(z - 1.7) * 1.05); f = misch(f, rot, haube * weich(.12, .09, a) * (np.abs(z - 1.7) < .5) * weich(.33, .42, rausch(p, .12, 6, 3)))   # großes X auf der Haube
    f, rh, me = altern(p, no, f, rh, me, .15, .55, 12); ab('pickup', f, nb, ao, rh, me)

def buggy():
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
    schreibe(ZIEL + '/Modelle/buggy.glb', aus); fa, nb, ao, rh, me = bilder(d, 'material_0', G); p, no, da = karte(T, G); X, y, z = -p[..., 0], p[..., 1], p[..., 2]
    rotton = (fa[..., 0] > fa[..., 1] * 1.6) & (fa[..., 0] > .08); from scipy import ndimage; blech = ndimage.binary_closing(rotton, iterations=5) # nur die dunkelroten Bleche werden umlackiert
    gelb = np.array([.74, .47, .03]); schw = np.array([.03, .03, .032]); streif = (((z * .9 + y * 1.0 + np.abs(X) * .9) * 3.1) % 1) < .5; neu = np.where(streif[..., None], gelb, schw); fa = misch(fa * 1.15, neu, blech * weich(.30, .38, rausch(p, .13, 3, 4))); rh = rh * (1 - blech) + .5 * blech; me = me * (1 - blech)
    fa, rh, me = altern(p, no, fa, rh, me, .30, .7, 23, .6); ab('buggy', fa, nb, ao, rh, me)

def bosstruck():
    d = Datei(QUELLE + '/truck.glb'); T = d.teile(); s = 1.1474; sy = 1.07
    wandel(T, lambda p, n: np.stack([(p[:, 0] + .0129) * s, p[:, 1] * sy + .02, (p[:, 2] + .2495) * s], 1)); K = {t['name']: t for t in T}
    for t in T: t['mat'] = {'truck_wheels_baked': 'raeder', 'truck_main_body_baked': 'lack', 'truck_chrome_pieces_baked': 'chrom'}[t['mat']]
    C = K['chrom']; B = K['karosserie']; sv = kasten(C, (-1.6, .35, 2.9), (1.6, .82, 3.5)); aus = [teil('karosse', [B, wahl(C, ~sv)]), teil('stoss_v', [wahl(C, sv)], (0, .6, 3.2))]
    for a, b in (('v', 'rad_vr'), ('h', 'rad_hr')):
        r = K[b]; c = (r['P'].min(0) + r['P'].max(0)) / 2; aus.append(teil('rad_' + a, [dict(r, P=(r['P'] - c) * [1, .62 / .5718 / sy, .62 / .5718 / s])]))
    schreibe(ZIEL + '/Modelle/bosstruck.glb', aus); fa, nb, ao, rh, me = bilder(d, 'truck_main_body_baked', G); p, no, da = karte([B], G); X, y, z = -p[..., 0], p[..., 1], p[..., 2]
    blau = (fa[..., 2] > fa[..., 0] * 1.08) & (fa.max(-1) > .08); l = fa.max(-1, keepdims=True); rot = np.array([.36, .022, .016]); schw = np.array([.035, .033, .032])
    fl = z - 1.7 + (rausch(p * np.array([1, 1, .35]), .28, 5, 3) - .5) * 3.0 - .35 * (y - 1.6); neu = np.zeros_like(fa) + rot * (.7 + 1.0 * l); neu = misch(neu, schw, weich(.35, .25, fl)); neu = misch(neu, np.array([.85, .42, .03]), weich(.18, .24, fl) * weich(.40, .32, fl)) # Flammen von der Front nach hinten
    k = np.array(blau, np.float32); fa = misch(fa, neu, k); weiss = np.array([.78, .74, .64]); seite = (np.abs(no[..., 0]) > .7) & blau
    for q in (1, -1): fa = misch(fa, weiss, seite * (X * q > 0) * stempel(schrift('SCHROTTKÖNIG'), z * q, y, 1.45 * q, 1.62, 2.3, .34) * weich(.28, .36, rausch(p, .1, 9, 3)))
    rh = np.where(blau, .45, rh); me = np.where(blau, 0, me); fa, rh, me = altern(p, no, fa, rh, me, .32, .6, 41, 1.3); ab('boss_lack', fa, nb, ao, rh, me)
    for mat, q, neu, ro, dr in (('truck_chrome_pieces_baked', [C], 'boss_chrom', .35, .3), ('truck_wheels_baked', [K['rad_vr'], K['rad_hr']], 'boss_raeder', .35, .6)):
        fa, nb, ao, rh, me = bilder(d, mat, 1024); p, no, da = karte(q, 1024); fa, rh, me = altern(p, no, fa * .8, np.clip(rh + .1, 0, 1), me, ro, dr, 47); ab(neu, fa, nb, ao, rh, me, 1024)

def grob(n, e):
    """Fernstufe: Ecken im Raster e zusammenlegen"""
    P = n['P']; k = np.round(P / e).astype(np.int64); u = np.round(n['U'] * 6).astype(np.int64); q = np.concatenate([k, u], 1); _, erst, w = np.unique(q, axis=0, return_index=True, return_inverse=True); w = w.ravel(); I = w[n['I']]
    _, ke, kw = np.unique(k, axis=0, return_index=True, return_inverse=True); kw = kw.ravel(); zahl = np.bincount(kw); M = np.stack([np.bincount(kw, P[:, a]) / zahl for a in range(3)], 1); Q = M[kw[erst]]; ecke = kw[erst][I]; ok = (ecke[:, 0] != ecke[:, 1]) & (ecke[:, 1] != ecke[:, 2]) & (ecke[:, 0] != ecke[:, 2]); I = I[ok]
    return dict(n, P=Q, N=n['N'][erst], U=n['U'][erst], I=I)
def wracks():
    aus = []; nr = 0
    for datei, namen in (('ausgebrannt', ['auto_1', 'auto_2']), ('kombi', None), ('limousine_blau', None), ('limousine', None)):
        d = Datei(f'{QUELLE}/{datei}.glb'); T = d.teile()
        for name in namen or [None]:
            nr += 1; t = [q for q in T if name is None or q['name'] == name]; o = np.cumsum([0] + [len(q['P']) for q in t]); n = dict(mat=f'wrack{nr}', P=np.concatenate([q['P'] for q in t]), N=np.concatenate([q['N'] for q in t]), U=np.concatenate([q['U'] for q in t]), I=np.concatenate([q['I'] + a for q, a in zip(t, o)]))
            g = n['P'].max(0) - n['P'].min(0)
            if g[0] > g[2]: n['P'] = np.stack([-n['P'][:, 2], n['P'][:, 1], n['P'][:, 0]], 1); n['N'] = np.stack([-n['N'][:, 2], n['N'][:, 1], n['N'][:, 0]], 1)
            lo, hi = n['P'].min(0), n['P'].max(0); n['P'] = n['P'] - [(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]; f1 = grob(n, .05) if len(n['I']) > 6000 else n; f2 = grob(n, .16); aus += [teil(f'wrack{nr}', [f1]), teil(f'wrack{nr}_fern', [f2])]; print(nr, datei, name, (hi - lo).round(2), len(n['I']), len(f1['I']), len(f2['I']))
            fa, nb, ao, rh, me = bilder(d, t[0].get('roh', d.j['materials'][0 if name != 'auto_2' else 1]['name']), 1024); ab(f'wrack{nr}', fa * 1.1, nb, ao, rh, me, 1024, 1024)
    schreibe(ZIEL + '/Modelle/wracks.glb', aus)
for f in (muscle, pickup, buggy, bosstruck, wracks):
    if not NUR or f.__name__ in NUR: f(); print(f.__name__, 'fertig', flush=True)
