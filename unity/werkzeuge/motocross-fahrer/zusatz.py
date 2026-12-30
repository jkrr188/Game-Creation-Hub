"""Extras der Outfits: Brustpanzer, Nackenschutz, Rucksack. Glatte Formen aus Abständen zum Trikot (Marching Cubes), im Raum des Knochens „Brust“. Schreibt fahrer_zusatz.glb"""
from orte import *
import numpy as np, json, struct
from skimage.measure import marching_cubes
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter
from teile import weniger, normalen
Z=np.load('fahrer.npz'); rig=[str(x) for x in Z['rig']]; I=np.linalg.inv(Z['bind'][rig.index('Brust')]); P=Z['Rumpf_p']@I[:3,:3].T+I[:3,3]; N=Z['Rumpf_n']@I[:3,:3].T; baum=cKDTree(P)
S=.0045; ax=[np.arange(a,b,S) for a,b in((-.24,.24),(-.33,.40),(-.32,.30))]; G=np.stack(np.meshgrid(*ax,indexing='ij'),-1); X,Y,Zz=G[...,0],G[...,1],G[...,2]
d,i=baum.query(G.reshape(-1,3),6,workers=2); q=G.reshape(-1,3)[:,None]-P[i]; w=1/(d+.002)**2; w/=w.sum(1,keepdims=True); D=gaussian_filter(((q*N[i]).sum(-1)*w).sum(1).reshape(X.shape),1.2) # Abstand zum Stoff, innen negativ
def kasten(m,h,r): a=np.abs(G-np.array(m))-np.array(h)+r; return np.linalg.norm(np.maximum(a,0),axis=-1)+np.minimum(a.max(-1),0)-r
def weich(a,b,k=.012): h=np.clip(.5+.5*(b-a)/k,0,1); return b*(1-h)+a*h-k*h*(1-h)
schale=lambda innen,aussen:np.maximum(innen-D,D-aussen)
def netz(f,ziel):
    v,t,_,_=marching_cubes(f,0,spacing=(S,)*3); v+=[a[0] for a in ax]; 
    n=normalen(v,t); 
    c=v.mean(0)
    if ((np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]])).sum(1)*0+np.einsum('ij,ij->i',np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]),v[t].mean(1)-0)).sum()<0: t=t[:,::-1]
    g,h=weniger(v,t,min(ziel,len(t))); return g,normalen(g,h),h
platte=lambda y0,y1,b0,b1,m=0:np.maximum(np.abs(X)-np.interp(Y,[y0,y1],[b0,b1]),np.maximum(y0-Y,Y-y1))
vorn,hint=.05-Zz,Zz-.02
rippe=.0022*np.cos(Y*2*np.pi/.052)
brust=np.maximum(np.maximum(schale(.001,.015),platte(-.13,.17,.105,.150)),vorn)-.002+rippe
rueck=np.maximum(np.maximum(schale(.001,.016),platte(-.16,.17,.090,.150)),hint)-.002+rippe
gurt=np.maximum(np.maximum(schale(.001,.007),np.abs(np.abs(X)-.115)-.017),np.abs(Y-.20)-.085)
schulter=np.minimum(*[np.maximum(schale(.002,.017),np.sqrt((X-s*.168)**2+(Y-.225)**2+(Zz-.03)**2)-.070) for s in(-1,1)])
ring=lambda y,rx,rz,b,h,kip:(lambda e:np.sqrt((e/b)**2+((Y-y-kip*(Zz-.05))/h)**2)-1)((np.sqrt((X/rx)**2+((Zz-.045)/rz)**2)-1)*min(rx,rz))*min(b,h)
hals=weich(ring(.262,.128,.128,.026,.0135,-.25),np.minimum(np.maximum(np.maximum(schale(.001,.013),np.abs(X)-.026),np.maximum(np.abs(Y-.17)-.10,hint)),np.maximum(np.maximum(schale(.001,.012),np.abs(X)-.045),np.maximum(np.abs(Y-.20)-.06,vorn))),.012)
rz=P[(np.abs(P[:,0])<.05)&(np.abs(P[:,1]-.02)<.12)][:,2].min(); print('Rücken bei',rz)
sack=weich(kasten((0,-.030,rz-.036),(.108,.150,.046),.036),kasten((0,-.075,rz-.078),(.085,.075,.026),.022),.006); sack=np.maximum(sack,.002-D)
nut=np.minimum(np.abs(Y-.070),np.abs(Y+.120)); sack=sack+.0035*np.exp(-(nut/.0045)**2)*(Zz<rz-.02)
riemen=np.maximum(np.maximum(schale(.0005,.0075),np.abs(np.abs(X)-np.interp(Y,[-.15,.05,.22],[.125,.098,.085]))-.0175),np.where(Zz<.02,-.09-Y,-.16-Y)); riemen=np.maximum(riemen,np.where(Zz>.0,Y-.30,Y-.30)); quer=np.maximum(np.maximum(schale(.0005,.0055),np.abs(Y-.09)-.009),np.maximum(np.abs(X)-.09,vorn))
teile_=[('Panzer',[('panzer',np.minimum(np.minimum(brust,rueck),schulter),6000),('gurt',gurt,1200)]),('Nackenschutz',[('panzer',hals,3000)]),('Rucksack',[('rucksack',sack,3200),('gurt',np.minimum(riemen,quer),2400)])]
if __name__=='__main__':
    bin_=bytearray(); J=dict(asset=dict(version='2.0',generator='unity/werkzeuge/motocross-fahrer/zusatz.py',copyright='CC0'),scene=0,scenes=[dict(nodes=[])],nodes=[],meshes=[],accessors=[],bufferViews=[],buffers=[],materials=[dict(name=n) for n in('panzer','gurt','rucksack')]); MN=['panzer','gurt','rucksack']; alles={}
    def acc(a,typ,ct,mm=False):
        while len(bin_)%4: bin_.append(0)
        J['bufferViews'].append(dict(buffer=0,byteOffset=len(bin_),byteLength=a.nbytes)); bin_.extend(a.tobytes()); d=dict(bufferView=len(J['bufferViews'])-1,componentType=ct,count=len(a),type=typ)
        if mm: d['min']=a.min(0).tolist(); d['max']=a.max(0).tolist()
        J['accessors'].append(d); return len(J['accessors'])-1
    for n,l in teile_:
        pr=[]
        for mat,f,z in l:
            v,nn,t=netz(f,z); 
            if np.einsum('ij,ij->i',np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]),nn[t[:,0]]).mean()<0: t=t[:,::-1]
            g_=f[tuple(np.clip(np.round((v+nn*.006-[a[0] for a in ax])/S).astype(int),0,np.array(f.shape)-1).T)]
            if (g_>0).mean()<.5: t=t[:,::-1]; nn=-nn
            print(n,mat,len(t),'Dreiecke'); alles[f'{n}_{mat}_v'],alles[f'{n}_{mat}_f']=v,t
            u=np.where(np.abs(nn[:,2:3])>.6,v[:,:2],v[:,[2,1]]); pr.append(dict(attributes=dict(POSITION=acc((v*[-1,1,1]).astype('<f4'),'VEC3',5126,True),NORMAL=acc((nn*[-1,1,1]).astype('<f4'),'VEC3',5126),TEXCOORD_0=acc(u.astype('<f4'),'VEC2',5126)),indices=acc(t[:,::-1].astype('<u4').ravel(),'SCALAR',5125),material=MN.index(mat)))
        J['meshes'].append(dict(name=n,primitives=pr)); J['nodes'].append(dict(name=n,mesh=len(J['meshes'])-1)); J['scenes'][0]['nodes'].append(len(J['nodes'])-1)
    while len(bin_)%4: bin_.append(0)
    np.savez('zusatz.npz',**alles); J['buffers']=[dict(byteLength=len(bin_))]; js=json.dumps(J,ensure_ascii=False,separators=(',',':')).encode(); js+=b' '*(-len(js)%4)
    open('fahrer_zusatz.glb','wb').write(struct.pack('<4sII',b'glTF',2,20+len(js)+8+len(bin_))+struct.pack('<I4s',len(js),b'JSON')+js+struct.pack('<I4s',len(bin_),b'BIN\0')+bytes(bin_)); print(len(bin_)//1024,'kB')
