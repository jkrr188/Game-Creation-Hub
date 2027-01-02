"""Liest die Modelle, die im Spiel liegen (CCBY/fahrer*.glb, helm.glb), und legt sie so ab, wie die Kontrollbilder sie brauchen: fahrer.npz, fahrer_arme.npz, brille.npz, zusatz.npz.
Damit geht jede Vorschau ohne Neubau, und sie zeigt genau das, was Unity lädt. Achsen der Datei: wie Unity, nur x gespiegelt"""
import json, struct
import numpy as np
SP=np.array([-1,1,1]); X=np.diag([-1,1,1,1.])
class Datei:
    def __init__(s,pfad): b=open(pfad,'rb').read(); n=struct.unpack('<I',b[12:16])[0]; s.j=json.loads(b[20:20+n]); s.b=b[28+n:]
    def acc(s,i):
        a=s.j['accessors'][i]; v=s.j['bufferViews'][a['bufferView']]; k={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']]; t={5123:'<u2',5125:'<u4',5126:'<f4'}[a['componentType']]
        return np.frombuffer(s.b,t,k*a['count'],v.get('byteOffset',0)+a.get('byteOffset',0)).reshape(-1,k)
    def teil(s,p):
        a=p['attributes']; o=dict(p=s.acc(a['POSITION'])*SP,n=s.acc(a['NORMAL'])*SP,uv=s.acc(a['TEXCOORD_0'])*[1,-1]+[0,1],f=s.acc(p['indices']).reshape(-1,3)[:,::-1].astype(int))
        if 'JOINTS_0' in a: o['j'],o['w']=s.acc(a['JOINTS_0']).astype(int),s.acc(a['WEIGHTS_0']).astype(float)
        return o
    def knoten(s,n): return next(k for k in s.j['nodes'] if k['name']==n)
    def haut(s): h=s.j['skins'][0]; B=s.acc(h['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1).astype(float); return [s.j['nodes'][i]['name'] for i in h['joints']],np.array([np.linalg.inv(X@b@X) for b in B])
def helm(pfad):
    """Helmschale ohne Aufsatz, mittig, 27,5 cm breit (Achsen des Helms, Unity)"""
    import trimesh; h=trimesh.load(pfad,process=False); V,Q,U,o=[],[],[],0
    for n in h.graph.nodes_geometry:
        T,g=h.graph[n]
        if 'Object_4' in n or g=='Object_4': continue
        m=h.geometry[g]; V.append(m.vertices@T[:3,:3].T+T[:3,3]); Q.append(m.faces[:,::-1]+o); U.append(m.visual.uv); o+=len(m.vertices)
    V=np.concatenate(V)*SP; c=(V.min(0)+V.max(0))/2; return (V-c)*.275/np.ptp(V[:,0]),np.concatenate(Q),np.concatenate(U)
def ablegen(fahrer,arme,zusatz):
    """schreibt in den Arbeitsordner (orte.py)"""
    d=Datei(fahrer); rig,bind=d.haut(); o=dict(rig=np.array(rig),bind=bind,**{'finger'+l:np.array(d.knoten('Finger'+l)['translation'])*SP for l in(' links',' rechts')})
    for g in('Rumpf','Arme','Beine'): o.update({f'{g}_{k}':x for k,x in d.teil(d.j['meshes'][d.knoten(g)['mesh']]['primitives'][0]).items()})
    np.savez('fahrer.npz',**o); z={}; namen=dict(brillenrahmen='rahmen',brille='glas',ocker='band',gesicht='gesicht')
    for p in d.j['meshes'][d.knoten('Brille')['mesh']]['primitives']: t=d.teil(p); n=namen[d.j['materials'][p['material']]['name']]; z[n+'_v'],z[n+'_f']=t['p'],t['f']
    np.savez('brille.npz',**z)
    d=Datei(arme); rig,bind=d.haut(); np.savez('fahrer_arme.npz',rig=np.array(rig),bind=bind,**d.teil(d.j['meshes'][d.knoten('Ego-Arme')['mesh']]['primitives'][0]))
    d=Datei(zusatz); z={}
    for n in d.j['nodes']:
        for p in d.j['meshes'][n['mesh']]['primitives']: t=d.teil(p); m=d.j['materials'][p['material']]['name']; z[f"{n['name']}_{m}_v"],z[f"{n['name']}_{m}_f"]=t['p'],t['f']
    np.savez('zusatz.npz',**z)
