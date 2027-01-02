"""GLB lesen (Datei) und schreiben (schreibe), zusammenhängende Stücke finden. Nur Geometrie, die Bilder liegen als Dateien daneben."""
import json,struct,io,numpy as np
from PIL import Image
def quat(q):
    x,y,z,w=q; return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
class Datei:
    def __init__(s,f):
        b=open(f,'rb').read(); l=struct.unpack('<I',b[12:16])[0]; s.j=json.loads(b[20:20+l]); s.b=b; s.o=20+l+8
    def acc(s,i):
        a=s.j['accessors'][i]; bv=s.j['bufferViews'][a['bufferView']]; t={5126:'<f4',5125:'<u4',5123:'<u2',5121:'u1'}[a['componentType']]; k={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[a['type']]
        dt=np.dtype(t); st=bv.get('byteStride',dt.itemsize*k); o=s.o+bv.get('byteOffset',0)+a.get('byteOffset',0)
        r=np.ndarray((a['count'],k),dt,s.b,o,(st,dt.itemsize)).copy(); return r if k>1 else r[:,0]
    def bild(s,tex):
        im=s.j['images'][s.j['textures'][tex]['source']]; bv=s.j['bufferViews'][im['bufferView']]; o=s.o+bv.get('byteOffset',0); return Image.open(io.BytesIO(s.b[o:o+bv['byteLength']])).convert('RGB')
    def teile(s):
        out=[]
        def rec(n,M):
            x=s.j['nodes'][n]; L=np.eye(4)
            if 'matrix' in x: L=np.array(x['matrix']).reshape(4,4).T
            else:
                L[:3,:3]=quat(x.get('rotation',[0,0,0,1]))*np.array(x.get('scale',[1,1,1])); L[:3,3]=x.get('translation',[0,0,0])
            M=M@L
            if 'mesh' in x:
                for p in s.j['meshes'][x['mesh']]['primitives']:
                    a=p['attributes']; P=s.acc(a['POSITION']).astype(float)@M[:3,:3].T+M[:3,3]; N=s.acc(a['NORMAL']).astype(float)@np.linalg.inv(M[:3,:3]); N/=np.linalg.norm(N,axis=1,keepdims=True)+1e-9
                    I=s.acc(p['indices']).astype(int).reshape(-1,3); 
                    if np.linalg.det(M[:3,:3])<0: I=I[:,[0,2,1]]
                    out.append(dict(name=x.get('name'),mat=s.j['materials'][p['material']]['name'],P=P,N=N,U=s.acc(a['TEXCOORD_0']).astype(float),I=I))
            for c in x.get('children',[]): rec(c,M)
        for r in s.j['scenes'][0]['nodes']: rec(r,np.eye(4))
        return out
def stuecke(t,eps=1e-3):
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    k=np.round(t['P']/eps).astype(np.int64); _,w=np.unique(k,axis=0,return_inverse=True); w=w.ravel(); n=w.max()+1; I=w[t['I']]
    g=coo_matrix((np.ones(len(I)*2),(np.r_[I[:,0],I[:,1]],np.r_[I[:,1],I[:,2]])),(n,n)); c,l=connected_components(g,False); return l[I[:,0]],c

def schreibe(pfad, teile):
    """teile: Liste aus dict(name, ort, netze=[dict(mat,P,N,U,I)]). Nur Geometrie, Bilder liegen als Dateien daneben."""
    bin_ = bytearray(); j = dict(asset=dict(version='2.0', generator='derby/autos.py'), scene=0, scenes=[dict(nodes=[])], nodes=[], meshes=[], materials=[], accessors=[], bufferViews=[])
    mats = {}
    def acc(a, typ, ziel):
        while len(bin_) % 4: bin_.append(0)
        ct = {'float32': 5126, 'uint16': 5123, 'uint32': 5125}[a.dtype.name]
        j['bufferViews'].append(dict(buffer=0, byteOffset=len(bin_), byteLength=a.nbytes, target=ziel))
        q = dict(bufferView=len(j['bufferViews']) - 1, componentType=ct, count=len(a), type=typ)
        if typ == 'VEC3': q['min'] = a.min(0).tolist(); q['max'] = a.max(0).tolist()
        bin_.extend(a.tobytes()); j['accessors'].append(q); return len(j['accessors']) - 1
    for t in teile:
        pr = []
        for n in t['netze']:
            if not len(n['I']): continue
            m = mats.setdefault(n['mat'], len(mats)); w, inv = np.unique(n['I'].ravel(), return_inverse=True); P, N, U = n['P'][w], n['N'][w], n['U'][w]
            I = inv.astype(np.uint16 if len(w) < 65536 else np.uint32)
            pr.append(dict(material=m, attributes=dict(POSITION=acc((P - t['ort']).astype(np.float32), 'VEC3', 34962), NORMAL=acc(N.astype(np.float32), 'VEC3', 34962), TEXCOORD_0=acc(U.astype(np.float32), 'VEC2', 34962)), indices=acc(I, 'SCALAR', 34963)))
        j['meshes'].append(dict(name=t['name'], primitives=pr)); j['scenes'][0]['nodes'].append(len(j['nodes'])); j['nodes'].append(dict(name=t['name'], mesh=len(j['meshes']) - 1, translation=[float(x) for x in t['ort']]))
    j['materials'] = [dict(name=n, doubleSided=True) for n in mats]; j['buffers'] = [dict(byteLength=len(bin_))]
    k = json.dumps(j, separators=(',', ':')).encode(); k += b' ' * (-len(k) % 4)
    while len(bin_) % 4: bin_.append(0)
    open(pfad, 'wb').write(struct.pack('<III', 0x46546C67, 2, 28 + len(k) + len(bin_)) + struct.pack('<II', len(k), 0x4E4F534A) + k + struct.pack('<II', len(bin_), 0x4E4942) + bin_)
