"""Liest ein Vorlagenmodell (GLB) und zerlegt es in Inseln mit Farbe je Fläche → <aus>/<name>.pkl für vorlagen.py. Unity-Achsen, Meter wie im Original.
Aufruf: python3 vorlagen_lesen.py <ktm|yz|stark> <model.glb> <aus-ordner>"""
import sys, pickle, pathlib, bpy, numpy as np
from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components


def flaechen(o):
    m = o.data; m.calc_loop_triangles(); V = np.zeros(len(m.vertices) * 3); m.vertices.foreach_get('co', V); M = np.array(o.matrix_world); V = V.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
    k = len(m.loop_triangles) * 3; T = np.zeros(k, int); m.loop_triangles.foreach_get('vertices', T); L = np.zeros(k, int); m.loop_triangles.foreach_get('loops', L); uv = None
    if m.uv_layers: U = np.zeros(len(m.loops) * 2); m.uv_layers[0].data.foreach_get('uv', U); uv = U.reshape(-1, 2)[L].reshape(-1, 3, 2).mean(1)
    return V, T.reshape(-1, 3), uv


def main(name, glb, aus):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=glb); O = []; bild = {}
    def pixel(i):
        if i.name not in bild: i.scale(512, 512); a = np.zeros(512 * 512 * 4, np.float32); i.pixels.foreach_get(a); bild[i.name] = a.reshape(512, 512, 4)[:, :, :3]
        return bild[i.name]
    def quelle(s):
        while True:
            l = s.links[0].from_node
            if l.type == 'TEX_IMAGE': return pixel(l.image)
            s = [i for i in l.inputs if i.is_linked][0]
    for o in [o for o in bpy.data.objects if o.type == 'MESH']:
        V, T, uv = flaechen(o); mat = o.data.materials[0]; b = [q for q in mat.node_tree.nodes if q.type == 'BSDF_PRINCIPLED'][0]; col = np.zeros((len(T), 3)); mr = np.zeros((len(T), 2))
        if name != 'stark':
            p = lambda a: a[np.clip((uv[:, 1] % 1 * 512).astype(int), 0, 511), np.clip((uv[:, 0] % 1 * 512).astype(int), 0, 511)]; col = p(quelle(b.inputs['Base Color'])); mr = p(quelle(b.inputs['Roughness']))[:, [2, 1]]; V = np.c_[-V[:, 1], V[:, 2], V[:, 0]]
        else: col[:] = np.array(b.inputs['Base Color'].default_value[:3]) ** (1 / 2.2); mr[:] = (b.inputs['Metallic'].default_value, b.inputs['Roughness'].default_value); V = V[:, [0, 2, 1]]
        _, i, j = np.unique(np.round(V, 5), axis=0, return_index=True, return_inverse=True); V = V[i]; T = j.ravel()[T]; ok = (T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2]); T, col, mr = T[ok], col[ok], mr[ok]
        l = connected_components(coo_matrix((np.ones(len(T) * 2), (np.r_[T[:, 0], T[:, 1]], np.r_[T[:, 1], T[:, 2]])), shape=(len(V), len(V))), False)[1]
        O.append(dict(name=o.parent.name if name != 'stark' else mat.name, obj=o.name, mat=mat.name, V=V, T=T, insel=l[T[:, 0]], col=col, mr=mr))
    pathlib.Path(aus).mkdir(parents=True, exist_ok=True); pickle.dump(O, open(pathlib.Path(aus) / f'{name}.pkl', 'wb'))


if __name__ == '__main__': main(*sys.argv[1:4])
