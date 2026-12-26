#!/usr/bin/env python3
"""Baut die Welt von Meridian aus echten Geodaten.

Aufruf:  python3 unity/werkzeuge/meridian/erde.py <Ordner für Geodaten> [form|bilder|alles]
Braucht: numpy scipy shapely triangle pillow. Lädt beim ersten Mal rund 160 MB.
Quellen: Natural Earth (gemeinfrei, Staaten und Orte), Terrain Tiles auf AWS (Höhen: ETOPO1, GMTED2010, SRTM, gemeinfrei).

form   → Resources/Meridian/erde.bytes (Netze, Umrisse, Standplätze, Seewege) und Skripte/Regeln/WeltDaten.cs (Namen, Nachbarn)
bilder → Texturen/erde/*.jpg (Land-Relief, Normalen, Meer mit Beschriftung, Stadtlichter)

Alles in Grad. Länge läuft von -169,5 (Schnitt in der Beringstraße) bis 190,5.
Format erde.bytes (little endian): siehe schreibe().
"""
import concurrent.futures as cf, io, json, os, struct, sys, time, urllib.request
import numpy as np
from scipy import ndimage
from PIL import Image, ImageDraw, ImageFont
import shapely
from shapely.geometry import shape, Polygon, MultiPolygon, LineString, Point, box
from shapely.ops import unary_union
from gebiete import REGIONEN, GEBIETE, STAATEN, PROVINZEN, SEEWEGE, GROESSER

HIER = os.path.dirname(os.path.abspath(__file__))
SPIEL = os.path.join(HIER, '..', '..', 'GameCreationHub', 'Assets', 'Spiele', 'meridian')
GEO = sys.argv[1] if len(sys.argv) > 1 else '/tmp/erde'
SCHNITT = -169.5
R = 5.0          # Radius des Globus in Einheiten, siehe Mass.Radius
GRAD = np.pi / 180
FUGE = 0.17      # halbe Fuge zwischen zwei Gebieten in Grad
NR = {g[0]: i for i, g in enumerate(GEBIETE)}


# ---------- Laden ----------
def geojson(name):
    p = os.path.join(GEO, name + '.geojson')
    if not os.path.exists(p):
        os.makedirs(GEO, exist_ok=True)
        urllib.request.urlretrieve('https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/' + name + '.geojson', p)
    return json.load(open(p))['features']


def hoehen(z=5):
    """Höhen der Erde in Metern, Merkator, 8192 x 8192. Meer negativ."""
    p = os.path.join(GEO, 'merkator.npy')
    if not os.path.exists(p):
        n = 2 ** z; gross = np.zeros((n * 256, n * 256), np.float32)
        def hol(t):
            x, y = t
            for v in range(5):
                try:
                    b = urllib.request.urlopen(f'https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{x}/{y}.png', timeout=30).read(); break
                except OSError: time.sleep(1 + v)
            a = np.asarray(Image.open(io.BytesIO(b)).convert('RGB')).astype(np.float32)
            gross[y * 256:y * 256 + 256, x * 256:x * 256 + 256] = a[..., 0] * 256 + a[..., 1] + a[..., 2] / 256 - 32768
        with cf.ThreadPoolExecutor(32) as t: list(t.map(hol, [(x, y) for x in range(n) for y in range(n)]))
        np.save(p, gross)
    return np.load(p)


def netzgitter(b, h):
    """Höhen als Plattkarte b x h, Spalte 0 beginnt am Schnitt, Zeile 0 = Nordpol."""
    m = hoehen(); n = m.shape[0]
    lon = SCHNITT + (np.arange(b) + 0.5) * 360 / b; lat = 90 - (np.arange(h) + 0.5) * 180 / h
    x = ((lon + 180) / 360 % 1) * n - 0.5
    la = np.clip(lat, -85, 85) * GRAD
    y = (1 - np.arcsinh(np.tan(la)) / np.pi) / 2 * n - 0.5
    weich = ndimage.gaussian_filter(m, 0.6, mode=('nearest', 'wrap')) if b >= 4096 else ndimage.gaussian_filter(m, n / b * 0.5, mode=('nearest', 'wrap'))
    Y, X = np.meshgrid(y, x, indexing='ij')
    out = ndimage.map_coordinates(weich, [Y, X], order=1, mode='grid-wrap')
    # Jenseits von 84 Grad hat die Quelle nichts: sanft auf glattes Meer (Norden) und Eis (Süden) übergehen
    n = np.clip((lat - 80.5) / 3, 0, 1)[:, None]; s = np.clip((-lat - 79) / 5, 0, 1)[:, None]
    return (out * (1 - n) * (1 - s) - 3600 * n + 2700 * s).astype(np.float32)


# ---------- Flächentreue Ansicht je Gebiet (Grad als Einheit) ----------
def hin(lon, lat, m):
    l, b, l0, b0 = np.asarray(lon) * GRAD, np.asarray(lat) * GRAD, m[0] * GRAD, m[1] * GRAD
    k = np.sqrt(2 / np.maximum(1e-9, 1 + np.sin(b0) * np.sin(b) + np.cos(b0) * np.cos(b) * np.cos(l - l0)))
    return k * np.cos(b) * np.sin(l - l0) / GRAD, k * (np.cos(b0) * np.sin(b) - np.sin(b0) * np.cos(b) * np.cos(l - l0)) / GRAD


def her(x, y, m):
    x, y, l0, b0 = np.asarray(x) * GRAD, np.asarray(y) * GRAD, m[0] * GRAD, m[1] * GRAD
    r = np.hypot(x, y) + 1e-12; c = 2 * np.arcsin(np.clip(r / 2, -1, 1))
    b = np.arcsin(np.clip(np.cos(c) * np.sin(b0) + y * np.sin(c) * np.cos(b0) / r, -1, 1))
    l = l0 + np.arctan2(x * np.sin(c), r * np.cos(b0) * np.cos(c) - y * np.sin(b0) * np.sin(c))
    lon = l / GRAD
    return (lon - SCHNITT) % 360 + SCHNITT, b / GRAD


def um(poly, f, m):
    def ring(r): x, y = f(*np.asarray(r.coords)[:, :2].T, m); return np.c_[x, y]
    return unary_union([Polygon(ring(p.exterior), [ring(i) for i in p.interiors]).buffer(0) for p in teile(poly)])


def teile(g): return [p for p in (g.geoms if hasattr(g, 'geoms') else [g]) if isinstance(p, Polygon) and not p.is_empty]


# ---------- Zuschnitt ----------
def zuordnung(p, g):
    a, n = p['adm0_a3'], p['name'] or ''
    c = g.representative_point()
    if a == 'ATA': return None
    if a == 'FRA' and c.x < -30: return 'orinoko' if c.y < 8 else None
    if a == 'FRA' and (c.y < 30): return None
    if a in ('ESP', 'PRT') and (c.y < 34 or c.x < -12): return None
    if a == 'NOR' and c.y > 72: return None
    if a == 'NLD' and c.x < -10: return None
    if a == 'ECU' and c.x < -85: return None
    if a == 'RUS':
        if n in ('Crimea', 'Sevastopol'): return 'dnjepr'
        return 'wolga' if c.x < 58.5 and c.x > 0 else 'ural' if 0 < c.x < 88 else 'sibirien' if 0 < c.x < 124 else 'kamtschatka'
    if a in PROVINZEN:
        rest = None
        for g_, liste in PROVINZEN[a].items():
            if liste == '*': rest = g_
            elif n in liste.split('|'): return None if g_ == '-' else g_
        return rest
    for g_, liste in STAATEN.items():
        if a in liste.split(): return g_
    return None


def zuschnitt():
    """Gebiete als Vielecke in Länge/Breite, einfache Umrisse mit gemeinsamen Grenzen."""
    lager = os.path.join(GEO, 'gebiete.wkb')
    if os.path.exists(lager) and os.path.getmtime(lager) > os.path.getmtime(os.path.join(HIER, 'gebiete.py')):
        roh = open(lager, 'rb').read(); out, i = [], 0
        while i < len(roh): n = struct.unpack_from('<I', roh, i)[0]; out.append(shapely.from_wkb(roh[i + 4:i + 4 + n])); i += 4 + n
        return out
    sammel = {g[0]: [] for g in GEBIETE}; ohne = set()
    antarktis = []
    for f in geojson('ne_10m_admin_1_states_provinces'):
        g = shape(f['geometry'])
        if f['properties']['adm0_a3'] == 'ATA': antarktis.append(g.buffer(0)); continue
        z = zuordnung(f['properties'], g)
        if z is None: ohne.add(f['properties']['adm0_a3']); continue
        # über den Schnitt nach rechts legen: alles westlich von -169,5 bekommt +360
        for q in teile(shapely.make_valid(g)):
            if q.bounds[2] < SCHNITT: q = shapely.transform(q, lambda c: c + [360, 0])
            sammel[z].append(q)
    print('ohne Gebiet:', ' '.join(sorted(ohne)))
    polys = [unary_union([shapely.set_precision(q, 1e-5) for q in sammel[g[0]]]) if sammel[g[0]] else Polygon() for g in GEBIETE]
    # große Seen ausschneiden
    seen = [shape(f['geometry']) for f in geojson('ne_50m_lakes') if (f['properties'].get('scalerank') or 9) <= 1]
    seen = unary_union([s for s in seen if s.area > 1.0])
    # vereinfachen, ohne dass Nachbarn auseinanderlaufen
    polys = list(shapely.coverage_simplify(np.array([shapely.make_valid(p) for p in polys], object), 0.10))
    polys = [p.difference(seen) for p in polys]
    ant = unary_union(antarktis)
    ant = unary_union([ant, shapely.transform(ant, lambda c: c + [360, 0])]).intersection(box(SCHNITT, -89.9, SCHNITT + 360, -60)).simplify(0.12)
    for name, a, b in (('westantarktis', SCHNITT, -52), ('koeniginmaud', -52, 58), ('wilkesland', 58, 190.5)):
        polys[NR[name]] = ant.intersection(box(a, -89.9, b, -60))
    out = []
    for g, p in zip(GEBIETE, polys):
        # kleine Inseln weg, nur was man auf dem Brett sieht
        t = sorted(teile(p), key=lambda q: -flaeche(q)); s = [q for q in t if flaeche(q) > (0.9 if g[0] not in ('karibik', 'neuseeland', 'philippinen', 'island', 'japan', 'sundainseln') else 0.35)] or t[:1]
        out.append(MultiPolygon(s))
    with open(lager, 'wb') as f:
        for q in out: w = shapely.to_wkb(q); f.write(struct.pack('<I', len(w)) + w)
    return out


def flaeche(q): x, y = q.representative_point().coords[0]; return q.area * np.cos(y * GRAD)


def mitte(p):
    """Schwerpunkt auf der Kugel."""
    v = np.zeros(3)
    for q in teile(p):
        c = np.asarray(shapely.segmentize(q.exterior, 1).coords); xs, ys = np.meshgrid(np.arange(q.bounds[0], q.bounds[2], 0.7), np.arange(q.bounds[1], q.bounds[3], 0.7))
        d = shapely.contains_xy(q, xs.ravel(), ys.ravel()); x, y = xs.ravel()[d], ys.ravel()[d]
        if len(x) == 0: x, y = c[:, 0], c[:, 1]
        w = np.cos(y * GRAD) * (0.49 if d.any() else 0.05); v += [np.sum(w * np.cos(y * GRAD) * np.cos(x * GRAD)), np.sum(w * np.cos(y * GRAD) * np.sin(x * GRAD)), np.sum(w * np.sin(y * GRAD))]
    v /= np.linalg.norm(v); l = np.degrees(np.arctan2(v[1], v[0]))
    return (l - SCHNITT) % 360 + SCHNITT, np.degrees(np.arcsin(v[2]))


# ---------- Netze ----------
def rand_punkte(r, abstand):
    c = np.asarray(shapely.segmentize(r, abstand).coords)[:-1, :2]
    return c


def platte(poly, m, hoehe, groesser=(1, 0, 0)):
    """Ein Gebiet als dicke Platte: Oberseite mit Relief, Seitenwände. Liefert Netz und Umrisse."""
    import triangle
    s_, dx, dy = groesser
    innen = shapely.transform(um(poly, hin, m), lambda c: c * s_ + [dx, dy]).buffer(-FUGE - 0.10, join_style='round').buffer(0.10, join_style='round')
    innen = MultiPolygon([p for p in teile(innen) if p.area > 0.25] or [max(teile(innen), key=lambda p: p.area)]).simplify(0.05)
    orte, dreiecke, waende, umrisse, n0 = [], [], [], [], 0
    for p in teile(innen):
        ringe = [rand_punkte(p.exterior, 0.55)] + [rand_punkte(i, 0.55) for i in p.interiors if Polygon(i).area > 0.15]
        pkt, seg, loch, k = [], [], [], 0
        for i, r in enumerate(ringe):
            if (Polygon(r).exterior.is_ccw) != (i == 0): r = r[::-1]; ringe[i] = r
            pkt.append(r); seg.append(np.c_[np.arange(len(r)), np.roll(np.arange(len(r)), -1)] + k); k += len(r)
            if i: loch.append(Polygon(r).representative_point().coords[0])
        d = dict(vertices=np.vstack(pkt), segments=np.vstack(seg))
        if loch: d['holes'] = np.array(loch)
        t = triangle.triangulate(d, 'pqYYa0.16')
        orte.append(t['vertices']); dreiecke.append(t['triangles'] + n0); n0 += len(t['vertices'])
        for r in ringe: umrisse.append(r)
    v = np.vstack(orte); f = np.vstack(dreiecke)
    lon, lat = her(v[:, 0], v[:, 1], m); echt = her((v[:, 0] - dx) / s_, (v[:, 1] - dy) / s_, m); h = hoehe(*echt)
    # Beim Versetzen nie um die ganze Welt springen
    uv = np.c_[(np.where(echt[0] - lon > 180, echt[0] - 360, np.where(echt[0] - lon < -180, echt[0] + 360, echt[0])) - SCHNITT) / 360, (echt[1] + 90) / 180]
    # Am Rand flach auslaufen, damit die Platte eine saubere Kante hat
    rand = shapely.distance(shapely.points(v), unary_union([p.boundary for p in teile(innen)])); h *= np.clip(rand / 0.7, 0, 1) ** 0.7
    return innen, lon, lat, h, uv, f, umrisse


def standplaetze(innen, m):
    """Bis zu zwölf Plätze für Figuren: zuerst der freieste Punkt, dann dicht darum. Dazu der Abstand in Grad."""
    haupt = max(teile(innen), key=lambda p: p.area); g = innen if haupt.area < 25 else haupt
    x0, y0, x1, y1 = haupt.bounds; s = max(0.15, min(x1 - x0, y1 - y0) / 60)
    X, Y = np.meshgrid(np.arange(x0, x1, s), np.arange(y0, y1, s)); d = shapely.contains_xy(haupt, X, Y); P = np.c_[X[d], Y[d]]
    abst = shapely.distance(shapely.points(P), haupt.boundary); c = np.array(haupt.centroid.coords[0])
    mitte_ = P[np.argmax(abst - 0.12 * np.hypot(*(P - c).T))]
    weit = 5.4  # Grad, etwa 0,47 Einheiten
    while True:
        a = np.arange(-9, 10); I, J = np.meshgrid(a, a); H = np.c_[(I + J * 0.5).ravel(), (J * 0.8660254).ravel()] * weit + mitte_
        ok = shapely.contains_xy(g, H[:, 0], H[:, 1]) & (shapely.distance(shapely.points(H), g.boundary) > weit * 0.30); H = H[ok]
        H = H[np.argsort(np.hypot(*(H - mitte_).T) * (1 + 1e-3 * np.arange(len(H))))]
        if len(H) >= 9 or weit < 2.3: break
        weit *= 0.94
    if len(H) < 4:
        # Kleine Insel: dicht stehen, notfalls mit einem Fuß im Wasser
        weit = 2.5; H = np.c_[(I + J * 0.5).ravel(), (J * 0.8660254).ravel()] * weit + mitte_
        H = H[shapely.contains_xy(innen.buffer(0.9), H[:, 0], H[:, 1])]; H = H[np.argsort(np.hypot(*(H - mitte_).T) * (1 + 1e-3 * np.arange(len(H))))][:7]
    return H[:12], weit


# ---------- Ausgabe ----------
def form():
    t0 = time.time(); polys = zuschnitt(); print('Zuschnitt', round(time.time() - t0, 1))
    b, h = 2048, 1024; dem = np.maximum(0, netzgitter(b, h))
    def hoehe(lon, lat):
        x = (np.asarray(lon) - SCHNITT) / 360 * b - 0.5; y = (90 - np.asarray(lat)) / 180 * h - 0.5
        m = ndimage.map_coordinates(dem, [y, x], order=1, mode='nearest')
        m = np.where(np.asarray(lat) < -60, m * 0.35, m)
        return 0.20 * (np.clip(m, 0, 6000) / 5000) ** 0.8
    daten = []
    for g, p in zip(GEBIETE, polys):
        m = mitte(p); innen, lon, lat, hh, uv, f, umr = platte(p, m, hoehe, GROESSER.get(g[0], (1, 0, 0))); H, weit = standplaetze(innen, m)
        pl, pb = her(H[:, 0], H[:, 1], m)
        daten.append(dict(m=m, lon=lon, lat=lat, h=hh, uv=uv, f=f, umr=[her(r[:, 0], r[:, 1], m) for r in umr], plaetze=np.c_[pl, pb], weit=weit, flaeche=innen.area))
        print(f"{g[0]:15s} Punkte {len(lon):5d} Plätze {len(H):2d} Abstand {weit:.1f} Fläche {innen.area:.0f}")
    print('Punkte gesamt', sum(len(d['lon']) for d in daten), 'Dreiecke', sum(len(d['f']) for d in daten))
    nachbarn = {i: set() for i in range(len(GEBIETE))}
    B = [shapely.boundary(p) for p in polys]; baum = shapely.STRtree(polys)
    for i, p in enumerate(polys):
        for j in baum.query(p.buffer(0.3)):
            if j <= i: continue
            l = B[i].intersection(polys[j].buffer(0.06)).length * np.cos(daten[i]['m'][1] * GRAD)
            if l > 1.2: nachbarn[i].add(int(j)); nachbarn[int(j)].add(i)
    land = [(i, j) for i in nachbarn for j in nachbarn[i] if i < j]
    see = []
    for a, z, w in SEEWEGE:
        a, z = NR[a], NR[z]
        if (min(a, z), max(a, z)) in land: print('Seeweg überflüssig:', GEBIETE[a][0], GEBIETE[z][0]); continue
        see.append((a, z, seeweg(daten[a], daten[z], w)))
    # Zusammenhang
    alle = {i: set(n) for i, n in nachbarn.items()}
    for a, z, _ in see: alle[a].add(z); alle[z].add(a)
    da, rand = {0}, [0]
    while rand:
        for n in alle[rand.pop()]:
            if n not in da: da.add(n); rand.append(n)
    print('zusammenhängend:', len(da) == len(GEBIETE), 'Landgrenzen', len(land), 'Seewege', len(see))
    for i, g in enumerate(GEBIETE): print(f"{g[1]:18s}", ', '.join(GEBIETE[n][1] for n in sorted(alle[i])))
    schreibe(daten, see); weltdaten(daten, land, see)


def kugel(lon, lat): l, b = np.asarray(lon) * GRAD, np.asarray(lat) * GRAD; return np.stack([np.cos(b) * np.cos(l), np.cos(b) * np.sin(l), np.sin(b)], -1)


def seeweg(a, z, weg):
    """Punkte der Linie von Küste zu Küste entlang von Großkreisen, alle 1,5 Grad."""
    pa = np.vstack([np.c_[u[0], u[1]] for u in a['umr']]); pz = np.vstack([np.c_[u[0], u[1]] for u in z['umr']])
    ka, kz = kugel(*pa.T), kugel(*pz.T)
    if weg:
        s = pa[np.argmax(ka @ kugel(*weg[0]))]; e = pz[np.argmax(kz @ kugel(*weg[-1]))]
    else:
        # kürzester Weg, aber eher zwischen den Mitten als an einem Zipfel
        ma, mz = kugel(*a['m']), kugel(*z['m']); d = np.arccos(np.clip(ka @ kz.T, -1, 1)) + 0.10 * np.arccos(np.clip(ka @ ma, -1, 1))[:, None] + 0.10 * np.arccos(np.clip(kz @ mz, -1, 1))[None]
        i, j = np.unravel_index(np.argmin(d), d.shape); s, e = pa[i], pz[j]
    stuetz = [kugel(*s)] + [kugel(*w) for w in weg] + [kugel(*e)]; out = []
    if weg:
        from scipy.interpolate import CubicSpline
        k = np.array(stuetz); t = np.r_[0, np.cumsum(np.linalg.norm(np.diff(k, axis=0), axis=1))]; c = CubicSpline(t, k); n = int(t[-1] / GRAD / 1.5) + 2; k = c(np.linspace(0, t[-1], n))
    else:
        w = np.arccos(np.clip(stuetz[0] @ stuetz[1], -1, 1)); n = max(3, int(w / GRAD / 1.0) + 2); u = np.linspace(0, 1, n)[:, None]
        k = stuetz[0] * np.sin((1 - u) * w) / np.sin(w) + stuetz[1] * np.sin(u * w) / np.sin(w)
    k /= np.linalg.norm(k, axis=1)[:, None]; lon = np.degrees(np.arctan2(k[:, 1], k[:, 0]))
    return np.c_[(lon - SCHNITT) % 360 + SCHNITT, np.degrees(np.arcsin(k[:, 2]))]


def schreibe(daten, see):
    """erde.bytes: 'MER1', Zahl der Gebiete; je Gebiet: Mitte (2f), Platzabstand (f), Zahl Plätze + Plätze (2f), Zahl Umrisse, je Umriss Zahl + Punkte (2f),
    Zahl Punkte, Punkte (5f: Länge, Breite, Höhe, Bild u, Bild v), Zahl Indizes (Drehsinn: im Uhrzeigersinn von außen, wie Unity), Indizes (u16);
    dann Zahl der Seewege, je Weg: von, nach (i32), Zahl + Punkte (2f)."""
    b = io.BytesIO(); w = lambda f, *a: b.write(struct.pack('<' + f, *a)); fl = lambda a: b.write(np.asarray(a, '<f4').tobytes())
    b.write(b'MER1'); w('i', len(daten))
    for d in daten:
        w('3f', *d['m'], d['weit']); w('i', len(d['plaetze'])); fl(d['plaetze']); w('i', len(d['umr']))
        for u in d['umr']: w('i', len(u[0])); fl(np.c_[u[0], u[1]])
        assert len(d['lon']) < 65536
        w('i', len(d['lon'])); fl(np.c_[d['lon'], d['lat'], d['h'], d['uv']]); w('i', d['f'].size); b.write(d['f'][:, ::-1].astype('<u2').tobytes())
    w('i', len(see))
    for a, z, p in see: w('3i', a, z, len(p)); fl(p)
    ziel = os.path.join(SPIEL, 'Resources', 'Meridian', 'erde.bytes'); os.makedirs(os.path.dirname(ziel), exist_ok=True); open(ziel, 'wb').write(b.getvalue()); print('erde.bytes', len(b.getvalue()) // 1024, 'KB')


def weltdaten(daten, land, see):
    f = lambda x: ('%.2f' % x) + 'f'; rn = {r[0]: i for i, r in enumerate(REGIONEN)}
    z = ['// Erzeugt von unity/werkzeuge/meridian/erde.py. Nicht von Hand ändern, Zuschnitt und Seewege stehen in gebiete.py.', 'namespace Spiele.Meridian.Regeln', '{', '    /// <summary>Die Weltkarte: Regionen, Gebiete, Grenzen, Seewege.</summary>', '    public static class WeltDaten', '    {']
    z.append('        public static readonly string[] Region = { ' + ', '.join(f'"{r[1]}"' for r in REGIONEN) + ' };')
    z.append('        public static readonly int[] Bonus = { ' + ', '.join(str(r[2]) for r in REGIONEN) + ' };')
    z.append('        public static readonly string[] Kuerzel = { ' + ', '.join(f'"{g[0]}"' for g in GEBIETE) + ' };')
    z.append('        public static readonly string[] Name = { ' + ', '.join(f'"{g[1]}"' for g in GEBIETE) + ' };')
    z.append('        public static readonly int[] InRegion = { ' + ', '.join(str(rn[g[2]]) for g in GEBIETE) + ' };')
    z.append('        /// <summary>Mitte je Gebiet in Grad.</summary>')
    z.append('        public static readonly float[] Laenge = { ' + ', '.join(f(d['m'][0]) for d in daten) + ' };')
    z.append('        public static readonly float[] Breite = { ' + ', '.join(f(d['m'][1]) for d in daten) + ' };')
    z.append('        /// <summary>Gebiete mit einem Vulkan und sein Ort (Länge, Breite).</summary>')
    z.append('        public static readonly int[] Vulkan = { ' + ', '.join(str(i) for i, g in enumerate(GEBIETE) if g[3]) + ' };')
    z.append('        public static readonly float[] VulkanOrt = { ' + ', '.join(f(g[3][0]) + ', ' + f(g[3][1]) for g in GEBIETE if g[3]) + ' };')
    z.append('        /// <summary>Taugt als Hauptstadt.</summary>')
    z.append('        public static readonly int[] Hauptstadt = { ' + ', '.join(str(i) for i, g in enumerate(GEBIETE) if g[4]) + ' };')
    z.append('        /// <summary>Landgrenzen, immer zwei Zahlen.</summary>')
    z.append('        public static readonly int[] Grenze = { ' + ', '.join(f'{a},{b}' for a, b in land) + ' };')
    z.append('        /// <summary>Seewege, immer zwei Zahlen. Gleiche Reihenfolge wie in erde.bytes.</summary>')
    z.append('        public static readonly int[] Seeweg = { ' + ', '.join(f'{a},{b}' for a, b, _ in see) + ' };')
    z += ['    }', '}', '']
    open(os.path.join(SPIEL, 'Skripte', 'Regeln', 'WeltDaten.cs'), 'w').write('\n'.join(z))


if __name__ == '__main__':
    was = sys.argv[2] if len(sys.argv) > 2 else 'alles'
    if was in ('form', 'alles'): form()
    if was in ('bilder', 'alles'):
        from erdbilder import bilder
        bilder()
