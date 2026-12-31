"""Brille mit Rahmen, Polster, gewölbtem Glas und Band rund um den Helm, dazu das Gesicht darunter. Schreibt brille.npz in Achsen des Helms (Gesicht ebenso)"""
from orte import *
import bpy, numpy as np
from mathutils.bvhtree import BVHTree
from mathutils import Vector
from pose import koerper
h=np.load('helm.npz'); HELM=np.array([0,.170,.030]); helm=BVHTree.FromPolygons(h['v'].tolist(),h['f'].tolist())
MITTE_Y,RX,RZ,ZC,HB,HH=-.004,.090,.090,.020,.084,.041; N=44 # Mitte, Wölbung, halbe Breite (Bogen), halbe Höhe
aus={}
def leg(n,v,f): v,f=np.asarray(v,float),np.asarray(f,int); aus[n+'_v'],aus[n+'_f']=v,f; print(n,len(f))
def gitter(l,zu=True,deckel=None):
    n=len(l[0]); V=np.concatenate(l); F=[]
    for i in range(len(l)-1):
        for j in range(n if zu else n-1): a,b=i*n+j,i*n+(j+1)%n; F+=[[a,b,a+n],[b,b+n,a+n]]
    return V,np.array(F)
w=np.arange(N)*2*np.pi/N; e=2/3.2; sx=np.sign(np.cos(w))*abs(np.cos(w))**e; sy=np.sign(np.sin(w))*abs(np.sin(w))**e
def ring(innen,vor):
    s=sx*(HB-innen); y=sy*(HH-innen); y=y+np.where(sy<0,.019*np.exp(-(s/.017)**2),0)*(1-innen/HH) # Nasenausschnitt
    a=s/RX; r=np.array([np.sin(a)*(RX+vor),y+MITTE_Y,ZC+np.cos(a)*(RZ+vor)]).T; return r
V,F=gitter([ring(.006,-.018),ring(.001,-.014),ring(0,.001),ring(.0015,.0055),ring(.005,.0075),ring(.0085,.0068),ring(.0105,.002)]); leg('rahmen',V,F)
V,F=gitter([ring(.012,-.034),ring(.004,-.033),ring(.003,-.016),ring(.008,-.014)]); leg('polster',V,F)
l=[ring(HH*(1-k)+.0102*k,.003+.0015*(1-k)) for k in(1,.75,.5,.25,.02)]; leg('glas',*gitter(l))
# ---- Band: außen um den Helm, 2 mm über der Schale, Löcher der Schale werden überspannt ----
grad=np.arange(50,311,5.); zeilen=np.linspace(-.019,.019,5)
def halb(g,y):
    d=Vector((np.sin(np.radians(g)),0,np.cos(np.radians(g)))); t=helm.ray_cast(Vector((0,y,0))+d*.5,-d); return 0 if t[0] is None else np.hypot(t[0][0],t[0][2])
r=np.array([[max(halb(g+d,y+q) for d in(-3,0,3) for q in(-.006,.006)) for g in grad] for y in zeilen+MITTE_Y])
r=r.max(0)[None]*.75+r*.25; r[:,[0,-1]]=.100; r[:,[1,-2]]=np.maximum(r[:,[1,-2]],.108)
for _ in range(2): r[:,1:-1]=np.maximum(r[:,1:-1],.5*r[:,1:-1]+.25*(r[:,:-2]+r[:,2:]))
r+=.0025
def reihe(q,dazu,y): return np.array([np.sin(np.radians(grad))*(r[q]+dazu),np.full(len(grad),MITTE_Y+y),np.cos(np.radians(grad))*(r[q]+dazu)]).T
V,F=gitter([reihe(0,-.003,-.0195)]+[reihe(i,0,y) for i,y in enumerate(zeilen)]+[reihe(4,-.003,.0195)],False); leg('band',V,F)
for k,y in((1,-.0115),(3,.0115)): V,F=gitter([reihe(k,.0002,y-.0022),reihe(k,.0011,y-.0012),reihe(k,.0011,y+.0012),reihe(k,.0002,y+.0022)],False); leg('gummi%d'%k,V,F) # Silikonstreifen
# ---- Gesicht aus dem Körpernetz, sichtbar zwischen Brille und Kinnbügel ----
v,lagen,fl,gr,W,NN,R,Z=koerper('ruhe',(1,)); P=lagen[-1]; f=np.array([[a,b,c] for q,g in zip(fl,gr) if g=='body' for a,b,c in((q[0],q[1],q[2]),(q[0],q[2],q[3] if len(q)>3 else q[2])) if a!=c and b!=c])
U=P[:,[0,2,1]] if abs(P[:,2]).max()>1.2 else P; M=np.linalg.inv(Z['Kopf']); q=U@M[:3,:3].T+M[:3,3]-HELM; c=q[f].mean(1); print('Kopf im Helm',q[np.unique(f[abs(c[:,1])<.1])].min(0).round(3),q[np.unique(f[abs(c[:,1])<.1])].max(0).round(3))
k=(c[:,1]>-.105)&(c[:,1]<.03)&(c[:,2]>.0)&(abs(c[:,0])<.075); f=f[k]; i,j=np.unique(f,return_inverse=True); f=j.reshape(-1,3); g=q[i]; n=np.cross(g[f[:,1]]-g[f[:,0]],g[f[:,2]]-g[f[:,0]])
if (n*(g[f].mean(1)-g.mean(0))).sum()<0: f=f[:,::-1]
from teile import weniger
g,f=weniger(g*.97,f,1000); leg('gesicht',g,f)
# Außenseiten nach außen drehen
for n,m in(('rahmen',None),('polster',None),('glas',None),('band',None),('gummi1',None),('gummi3',None)):
    v_,f_=aus[n+'_v'],aus[n+'_f']; k=np.cross(v_[f_[:,1]]-v_[f_[:,0]],v_[f_[:,2]]-v_[f_[:,0]]); c=v_[f_].mean(1); z=c-np.array([0,MITTE_Y,ZC-.05]) if n!='rahmen' and n!='polster' else None
    if n in('rahmen','polster'): a=np.arctan2(c[:,0],c[:,2]-ZC); z=np.stack([c[:,0]*0+np.sin(a)*(np.hypot(c[:,0],c[:,2]-ZC)-RX+.004),(c[:,1]-MITTE_Y)*.6,np.cos(a)*(np.hypot(c[:,0],c[:,2]-ZC)-RX+.004)],1)
    if (k*z).sum()<0: aus[n+'_f']=f_[:,::-1]; print('gedreht',n)
np.savez('brille.npz',**aus)
