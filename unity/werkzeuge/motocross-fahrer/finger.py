"""Zeigefinger der Ego-Hand gegen den Hebel: finger.py <folgen.json>. Kleinster Abstand der Haut zur Hebeloberfläche je Stellung in Millimetern (− = steckt drin) und der Weg der Fingerkuppe"""
import sys, json, numpy as np; from orte import *; from pose import qmat
P=json.load(open(sys.argv[1])); Z=np.load('fahrer_arme.npz'); rig=[str(k) for k in Z['rig']]; p,j,w=Z['p'],Z['j'],Z['w']; h=np.c_[p,np.ones(len(p))]; haupt=np.array(rig,dtype=object)[j[np.arange(len(j)),w.argmax(1)]]
import bpy

with bpy.data.libraries.load(os.path.abspath('donner.blend')) as (a,b): b.objects=[o for o in a.objects if o.startswith('BIKE')]
print([o.name for o in b.objects if 'enkung' in o.name])
import mathutils; from mathutils.bvhtree import BVHTree
V=[];F=[]
for o in b.objects:
    if 'enkung' in o.name:
        n=len(V); M=o.matrix_world; V+=[tuple(M@v.co) for v in o.data.vertices]; F+=[[i+n for i in f.vertices] for f in o.data.polygons]
V=np.array(V); print('Raum',V.min(0),V.max(0)); STEUER=np.array([0,.979,.30])
if V[:,1].max()<.9 or True: U=V[:,[0,2,1]]
if U[:,1].min()>.3: U=U-STEUER
r=(U[:,0]>.27)&(U[:,0]<.385)&(U[:,2]>-.022)&(np.abs(U[:,1]-.167)<.012); 
X=np.linspace(.275,.375,11); mitte=[]; halb=[]
for x in X: u=U[r&(np.abs(U[:,0]-x)<.012)]; mitte.append((u.min(0)+u.max(0))/2); halb.append((u.max(0)-u.min(0))/2)
mitte=np.array(mitte)[:,1:]; halb=np.array(halb)[:,1:]; print('Hebel y,z Mitte mm',(mitte[::5]*1000).round(1).tolist(),'halb',(halb[::5]*1000).round(1).tolist())
for k in range(8):
    M={}
    for n,v in P[f'{sys.argv[2] if len(sys.argv)>2 else "ego_hebel"}_{k}'].items(): m=np.eye(4); m[:3,:3]=qmat(v[3:7])*[1,v[7],1]; m[:3,3]=v[:3]; M[n]=m
    T=np.array([np.linalg.inv(M['Lenkung'])@M[n]@np.linalg.inv(b_) for n,b_ in zip(rig,Z['bind'])]); q=(np.einsum('nkij,nj->nki',T[j],h)*w[...,None]).sum(1)[:,:3]; z=[]
    for t in(1,2,3):
        x=q[haupt==f'Zeige{t} rechts']; x=x[(x[:,0]>.275)&(x[:,0]<.375)]; m=np.c_[[np.interp(x[:,0],X,mitte[:,i]) for i in(0,1)]].T; e=np.c_[[np.interp(x[:,0],X,halb[:,i]) for i in(0,1)]].T; v=(x[:,1:]-m)/e; l=np.linalg.norm(v,axis=1); z.append(((l-1)*np.linalg.norm(x[:,1:]-m,axis=1)/np.maximum(l,1e-6)).min()*1000 if len(x) else 99)
    L=np.linalg.inv(M['Lenkung'])@M['Zeige3 rechts']; print(k,'Glieder mm',np.round(z,1),'Gelenk',L[:3,3].round(4))
