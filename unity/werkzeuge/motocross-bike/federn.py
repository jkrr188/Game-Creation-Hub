"""Prüft rechnerisch das volle Einfedern (Bewegung wie in Laufzeit/Motorrad.cs): Dringt ein Reifen in Rumpf, Auspuff, Schutzblech oder Krümmer ein?
Aufruf: python3 federn.py [gabel dämpfer]  (Meter ab Ruhelage, sonst .23 und .24 = Anschlag in FahrwerkRaeder.cs)"""
import sys, pathlib; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from teile import *
from shapely import contains_xy; from shapely.geometry import Polygon, Point
import shapely
G = v(0, .899, -.438)


def punkte(N, dichte=2.5e-5):
    """Oberfläche gleichmäßig abgetastet"""
    o = [N_P for l in N.t.values() for N_P, _, _ in l]
    if not o: return np.zeros((0, 3))
    q = np.concatenate(o).reshape(-1, 3, 3); A = np.linalg.norm(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]), axis=1) / 2; r = np.random.default_rng(1); i = r.choice(len(q), int(A.sum() / dichte), p=A / A.sum()); a, b = r.random((2, len(i))); f = a + b > 1; a[f], b[f] = 1 - a[f], 1 - b[f]; q = q[i]; return q[:, 0] + (q[:, 1] - q[:, 0]) * a[:, None] + (q[:, 2] - q[:, 0]) * b[:, None]


def quer(vorn):
    """Umriss des Reifens samt Stollen: (x, Abstand von der Achse)"""
    FEIN[0] = 1; P = np.concatenate([p for l in reifen('serie', vorn).t.values() for p, _, _ in l]); o = VORN if vorn else HINTEN; q = np.c_[P[:, 0], np.hypot(P[:, 1] - o[1], P[:, 2] - o[2])]; return shapely.convex_hull(shapely.multipoints(q))


def tief(P, profil, mitte):
    """größte Eindringtiefe in Metern und wo"""
    q = np.c_[P[:, 0], np.hypot(P[:, 1] - mitte[1], P[:, 2] - mitte[2])]; d = contains_xy(profil, q[:, 0], q[:, 1])
    if not d.any(): return 0, None, shapely.distance(shapely.points(q), profil).min()
    t = shapely.distance(shapely.points(q[d]), profil.exterior); return t.max(), P[d][t.argmax()].round(2), 0


if __name__ == '__main__':
    gab, dae = (float(a) for a in sys.argv[1:3]) if len(sys.argv) > 2 else (.23, .24); pv, ph = quer(True), quer(False); FEIN[0] = 1; alle = motorrad(1)
    for bike in BIKES:
        t = {}
        for wo, bs, st, ar, N in alle:
            if bs and bike not in bs or ar and 'serie' not in ar and st != 'Auspuff': continue
            if wo in ('koerper', 'lenkung'): t.setdefault('Auspuff ' + ar[0] if st == 'Auspuff' else wo, []).append(punkte(N))
        t = {k: np.vstack(l) for k, l in t.items()}
        for g, r in ((gab, dae),):
            vorn = VORN + G * (g / G[1]); w = math.asin(min(.6, r / .58)); d = HINTEN - SCHWINGE; hinten = SCHWINGE + v(0, d[1] * math.cos(w) - d[2] * math.sin(w), d[1] * math.sin(w) + d[2] * math.cos(w))
            for k, P in t.items():
                for name, prof, m in (('vorn', pv, vorn), ('hinten', ph, hinten)):
                    a, wo, frei = tief(P, prof, m)
                    if a > 0 or frei < .03: print(bike, 'Rad', name, 'gegen', k, f'dringt {a * 1000:.0f} mm ein bei {wo}' if a > 0 else f'frei {frei * 1000:.0f} mm')
