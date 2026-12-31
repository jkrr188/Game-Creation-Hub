"""Kontaktbogen der Stürze: sturz_schau.py <film.json> <Größe> <Ziel.jpg> [Auslöser …]. Film aus: fahrertest -- sturzfilm film.json"""
import sys, os
FILM, GROSS, ZIEL = os.path.abspath(sys.argv[1]), int(sys.argv[2]), os.path.abspath(sys.argv[3])
import json; import schau; from schau import *; from PIL import Image
ALLES = json.load(open(FILM)); ARTEN = sys.argv[4:] or list(dict.fromkeys(k.split('_')[0] for k in ALLES))
def welt(p):
    r = {}
    for k, v in ALLES[p].items(): M = np.eye(4); M[:3, :3] = qmat(v[3:7]) * [1, v[7], 1]; M[:3, 3] = v[:3]; r[k] = M
    return r
schau.welt = welt
leer(); himmel(hdr=HIMMEL, staerke=.7, sonne=3, dreh=(50, 0, 40)); s = bpy.context.scene
erde = stoff('erde', '#6b5138', .95); bogen = Image.new('RGB', (GROSS * 8, GROSS * len(ARTEN)))
F = np.array([[j * 17 + i, j * 17 + i + 1, j * 17 + i + 18, j * 17 + i + 17] for j in range(16) for i in range(16)])
for z, a in enumerate(ARTEN):
    seite = None
    for k in range(8):
        M, obs = schau.fahrer(f'{a}_{k}', tex='koerper_werk.png'); g = np.array(ALLES[f'{a}_{k}_boden'])
        me = bpy.data.meshes.new('b'); me.from_pydata(g[:, [0, 2, 1]].tolist(), [], F.tolist()); o = bpy.data.objects.new('b', me); bpy.context.collection.objects.link(o); me.materials.append(erde); obs.append(o)
        m = (M['Becken'][:3, 3] + M['Brust'][:3, 3]) / 2
        if seite is None: v = M['Körper'][:3, 2] * [1, 0, 1]; v /= np.linalg.norm(v); seite = np.array([v[2], 0, -v[0]]) * 2.7 + v * 1.2 + [0, 1.5, 0]
        s.render.film_transparent = False; bild('_s.jpg', tuple((m + seite)[[0, 2, 1]]), tuple(m[[0, 2, 1]]), 38, GROSS, GROSS, 6)
        bogen.paste(Image.open('_s.jpg'), (k * GROSS, z * GROSS))
        for o in obs: bpy.data.objects.remove(o)
bogen.save(ZIEL, quality=88)
