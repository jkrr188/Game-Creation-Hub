"""Stecken Arme oder Beine im Motorrad? Nächster Punkt des Rahmens je Ecke, tiefer als 15 mm hinter der Fläche zählt"""
from schau import *; from mathutils.bvhtree import BVHTree; from mathutils import Vector
leer(); rad(); hebel_runter(); S=np.array([[-1,0,0],[0,0,1],[0,-1,0]])
def baum(n): o=bpy.data.objects[n].data; v=np.array([x.co[:] for x in o.vertices])@S.T; f=[tuple(reversed(x.vertices)) for x in o.polygons]; return BVHTree.FromPolygons(v.tolist(),f)
T={n:baum(n) for n in('rahmen','lenkung')}
for pose in json.load(open(POSEN)):
    if pose.startswith('ego'): continue
    M=welt(pose); B=np.array([M[k]@BI[i] for i,k in enumerate(RIG)]); z=[]
    for g in('Arme','Beine'):
        p,j,w=D[g+'_p'],D[g+'_j'],D[g+'_w']; h=np.concatenate([p,np.ones((len(p),1))],1); q=(np.einsum('nkij,nj->nki',B[j],h)*w[...,None]).sum(1)
        for n,(kn,off) in TEILE.items():
            if n not in T: continue
            X=np.linalg.inv(M[kn]); r=(q@X.T)[:,:3]+np.array(off); tief=[]
            for a in r[::3]:
                x=T[n].find_nearest(Vector(a),.09)
                if x[0] is not None: k=-(Vector(a)-x[0]).dot(x[1]); tief.append((k if k>.8*x[3] else 0,*a))
            t=np.array(tief) if tief else np.zeros((1,4)); s=t[t[:,0]>.015]; 
            if len(s): z.append(f'{g}/{n}: {len(s)} Punkte bis {1000*s[:,0].max():.0f} mm bei {s[s[:,0].argmax(),1:].round(2)}')
    print(pose,'|',' ; '.join(z) or 'frei')
