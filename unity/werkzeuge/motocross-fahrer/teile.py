"""Alle Teile des Fahrers in der Fahrhaltung: hohe Fassung (zum Backen) und niedrige Fassung (fürs Spiel). Alles in Unity-Achsen, bezogen auf das Motorrad.
Ein Teil = dict(p, f, m = Malort (Ruhelage), w = Gewichte, id). Farben und Nähte malt malen.py"""
from orte import *
import bpy, numpy as np, pickle, sys
from pose import *; from scipy.spatial import cKDTree; from scipy.ndimage import gaussian_filter
from stiefel import *
U=lambda a:np.asarray(a)[:,[0,2,1]]
RIG=['Becken','Torso','Brust','Kopf']+[k+l for l in(' links',' rechts') for k in('Oberarm','Unterarm','Stulpe','Hand','Finger')]+[k+l for l in(' links',' rechts') for k in('Oberschenkel','Unterschenkel','Fuß')]
RI={n:i for i,n in enumerate(RIG)}
def dreiecke(f):
    o=[]
    for q in f:
        for i in range(1,len(q)-1): o.append((q[0],q[i],q[i+1]))
    return np.array(o)
def weniger(p,f,ziel):
    me=bpy.data.meshes.new('d'); me.from_pydata(p.tolist(),[],[list(map(int,q)) for q in f]); o=bpy.data.objects.new('d',me); bpy.context.scene.collection.objects.link(o)
    n=len(dreiecke(f)); m=o.modifiers.new('d','DECIMATE'); m.ratio=min(1,ziel/n); m.use_collapse_triangulate=True
    e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); q=np.zeros(len(e.vertices)*3); e.vertices.foreach_get('co',q); g=[list(x.vertices) for x in e.polygons]; bpy.data.objects.remove(o); return q.reshape(-1,3),dreiecke(g)
def unterteile(p,f,k,at):
    """Catmull-Clark mit mitgeführten Punktwerten"""
    me=bpy.data.meshes.new('s'); me.from_pydata(p.tolist(),[],[list(map(int,q)) for q in f]); n=at.shape[1]
    for i in range(n): a=me.attributes.new(f'a{i}','FLOAT','POINT'); a.data.foreach_set('value',at[:,i].astype(np.float32))
    o=bpy.data.objects.new('s',me); bpy.context.scene.collection.objects.link(o); m=o.modifiers.new('s','SUBSURF'); m.levels=k; e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    q=np.zeros(len(e.vertices)*3); e.vertices.foreach_get('co',q); r=np.zeros((len(e.vertices),n),np.float32)
    for i in range(n): t=np.zeros(len(e.vertices),np.float32); e.attributes[f'a{i}'].data.foreach_get('value',t); r[:,i]=t
    g=[list(x.vertices) for x in e.polygons]; bpy.data.objects.remove(o); return q.reshape(-1,3),g,r
def normalen(p,f):
    n=np.zeros_like(p); a,b,c=p[f[:,0]],p[f[:,1]],p[f[:,2]]; k=np.cross(b-a,c-a)
    for i in range(3): np.add.at(n,f[:,i],k)
    return n/np.maximum(1e-12,np.linalg.norm(n,axis=1,keepdims=True))
def rigw(W,N):
    o=np.zeros((len(W),len(RIG)))
    for i,n in enumerate(N):
        z=n if n in RI else ('Finger' if n[0]=='F' and n[1]=='2' else 'Hand')+n[3:]; o[:,RI[z]]+=W[:,i]
    return o
def nah(q,p,k=1):
    d,i=cKDTree(p).query(q,k); return i
def enge(haut_,r,v,LAGE,tk,luft):
    """Ort auf dem Körper mit etwas Luft, aus den nächsten Punkten der Ruhelage"""
    d,i=cKDTree(v[tk]).query(r,4); w=1/(d+1e-4)**2; w/=w.sum(1,keepdims=True); q=(LAGE[tk][i]*w[...,None]).sum(1); n=haut_-q; return q+n/np.maximum(1e-6,np.linalg.norm(n,axis=1,keepdims=True))*luft
def saum(p,r,w,t,h,innen=.014):
    """Ausgefranste Ränder glatt ziehen und den Stoff nach innen umschlagen"""
    from collections import defaultdict
    e=defaultdict(int)
    for q in t:
        for a,b in((q[0],q[1]),(q[1],q[2]),(q[2],q[0])): e[(a,b)]+=1
    rand=[(a,b) for a,b in e if (b,a) not in e]; vor=dict(rand); nach={b:a for a,b in rand}; B=np.array(sorted(vor)); X=np.array([[nach.get(b,b),vor[b]] for b in B]); nr={b:i for i,b in enumerate(B)}
    for _ in range(60):
        for q in (p,r,h): q[B]=q[B]*.4+.3*(q[X[:,0]]+q[X[:,1]])
    # Nachbarringe mitziehen, damit am Rand keine langen Dreiecke stehen
    nb=defaultdict(set)
    for q in t:
        for a in q: nb[a].update(q)
    ring=set(B); 
    for k in range(3):
        neu=set().union(*[nb[a] for a in ring])-ring-set(B)
        for _ in range(6):
            for a in neu: j=list(nb[a]); p[a]=p[j].mean(0); r[a]=r[j].mean(0); h[a]=h[j].mean(0)
        ring=neu
    # Umschlag je Randschlaufe
    seen=set(); P,R_,W_,H_,T=[p],[r],[w],[h],[t]; o=len(p)
    for s in B:
        if s in seen: continue
        l=[s]; seen.add(s); c=vor[s]
        while c!=s and c not in seen: l.append(c); seen.add(c); c=vor.get(c,s)
        if len(l)<12: continue
        l=np.array(l); m=p[l].mean(0); d=m-p[l]; dl=np.linalg.norm(d,axis=1,keepdims=True); inn=p[l]+d/dl*np.minimum(innen,dl*.45); P.append(inn); R_.append(r[l]); W_.append(w[l]); H_.append(h[l]+(h[l].mean(0)-h[l])*.12); n=len(l); j=np.arange(n); k=(j+1)%n
        T.append(np.concatenate([np.stack([l[k],l[j],o+j],1),np.stack([l[k],o+j,o+k],1)])); o+=n
    print('Saum',len(P)-1); return np.concatenate(P),np.concatenate(R_),np.concatenate(W_),np.concatenate(T),np.concatenate(H_)
def bau():
    v,aus,fl,gr,W,N,R,Z=koerper('ruhe',(1,)); LAGE=aus[-1]; hoch,tief=[],[]
    JJ=skelett(v); tk_=np.array(sorted({i for q,g in zip(fl,gr) if g=='helper-tights' for i in q}))
    # ---- Tuch ----
    for n,ziel in (('trikot',10500),('hose',8600)):
        z=np.load(n+'.npz'); p,r,w,f=z['p'],z['ruhe'],rigw(z['w'],N),z['f']; t=dreiecke(f)
        # was unter dem anderen Stoff oder im Stiefel steckt, fällt weg
        if n=='trikot': weg=(r[:,2]<.955)
        else: weg=(r[:,2]<.345)
        behalt=~weg[t].all(1); 
        t=t[behalt]; k=np.unique(t); m=-np.ones(len(p),int); m[k]=np.arange(len(k)); t=m[t]; p,r,w=p[k],r[k],w[k]; haut_=z['haut'][k]
        # im Stiefel und am Bündchen liegt der Stoff eng an
        if n=='hose': t_=np.clip((.475-r[:,2])/.05,0,1)[:,None]; t_=t_*t_*(3-2*t_); ec=enge(haut_,r,v,LAGE,tk_,.004); p=p*(1-t_)+ec*t_
        else:
            hk=np.minimum(np.linalg.norm(r-JJ['wrist.L'][0],axis=1),np.linalg.norm(r-JJ['wrist.R'][0],axis=1)); t_=np.clip((.075-hk)/.05,0,1)[:,None]; t_=t_*t_*(3-2*t_); ec=enge(haut_,r,v,LAGE,tk_,.007); p=p*(1-t_)+ec*t_
        p,r,w,t,haut_=saum(p,r,w,t,haut_); hoch.append(dict(id=n,p=U(p),m=U(r),w=w,f=t[:,::-1]))
        q,g=weniger(p,t,ziel); i=nah(q,p); tief.append(dict(id=n,p=U(q),m=U(r)[i],w=w[i],glatt=U(haut_)[i],f=g[:,::-1]))
    # ---- Hals (Sturmhaube) ----
    ko=[q for q,g in zip(fl,gr) if g=='body']; c=np.array([v[q].mean(0) for q in ko]); wk=[q for q,x in zip(ko,c) if 1.41<x[2]<1.60 and abs(x[0])<.13]
    k=np.unique(np.concatenate(wk)); m={a:i for i,a in enumerate(k)}; f=dreiecke([[m[i] for i in q] for q in wk]); n=normalen(U(LAGE[k]),f[:,::-1]); T=dict(id='hals',p=U(LAGE[k])+n*.003,m=U(v[k]),w=rigw(W[k],N),f=f[:,::-1],glatt=U(LAGE[k])); hoch.append(T); tief.append(dict(T))
    # ---- Handschuh rechts ----
    J=skelett(v); hk=J['wrist.R'][0]; el=J['lowerarm01.R'][0]; ax=norm(hk-el); wk=[q for q in ko if v[q][:,0].min()>.35 and ((v[q].mean(0)-hk)@ax)>-.062]
    k=np.unique(np.concatenate(wk)); m={a:i for i,a in enumerate(k)}; f=[[m[i] for i in q] for q in wk]; p=U(LAGE[k]); r=U(v[k]); w=rigw(W[k],N); f=[q[::-1] for q in f]
    # Nägel und Adern weg: glätten, dann um den Verlust und die Lederdicke aufblasen
    from scipy.sparse import coo_matrix
    a=np.concatenate([[(q[i],q[(i+1)%len(q)]) for i in range(len(q))] for q in f]); a=np.concatenate([a,a[:,::-1]]); A=coo_matrix((np.ones(len(a)),(a[:,0],a[:,1])),shape=(len(p),)*2).tocsr(); A.data[:]=1; g=np.asarray(A.sum(1)).reshape(-1,1); p0=p.copy()
    for _ in range(3): p+=.5*(A@p/g-p); p-=.52*(A@p/g-p)
    n=normalen(p,dreiecke(f)); lang_=(r-U(hk[None]))@U(ax[None])[0]; dick=.0019+.0045*np.clip((-lang_-.012)/.025,0,1); p=p+n*dick[:,None]
    B=np.concatenate([r,w,p],1); q,g,b=unterteile(p,f,2,B); hoch.append(dict(id='handschuh',p=q,m=b[:,:3],w=b[:,3:3+len(RIG)],f=dreiecke(g)))
    q,g,b=unterteile(p,f,1,B); g=dreiecke(g); q2,g2=weniger(q,g,3600); i=nah(q2,q); tief.append(dict(id='handschuh',p=q2,m=b[i,:3],w=b[i,3:3+len(RIG)],f=g2,glatt=q2))
    # ---- Stiefel rechts ----
    F=Z['Fuß rechts']; S=np.linalg.inv(F)@Z['Unterschenkel rechts']; ach=-S[:3,1]; vor=np.degrees(np.arctan2(ach[2],ach[1])); print('Schaft',ach,vor)
    D=stiefel(vor); alle=[]; 
    kipp=np.arcsin(np.clip(ach[0],-1,1))
    def lege(q): # seitliche Neigung des Schafts oberhalb des Knöchels
        t=np.clip((q[:,1]-.0)/.08,0,1); t=t*t*(3-2*t); o=q.copy(); o[:,0]+=np.tan(kipp)*np.maximum(q[:,1]-.02,0)*t; return o
    def gw(q): t=np.clip((q[:,1]-q[:,2]*.25-.012)/.055,0,1); t=t*t*(3-2*t); w=np.zeros((len(q),len(RIG))); w[:,RI['Fuß rechts']]=1-t; w[:,RI['Unterschenkel rechts']]=t; return w
    zu=lambda q:lege(q)@F[:3,:3].T+F[:3,3]
    for n,(q,g) in D.items(): alle.append(dict(id='stiefel_'+n,p=zu(q),m=q,w=gw(q),f=g))
    hoch+=alle
    from skimage.measure import marching_cubes as mc
    # niedrig: gemeinsame Hülle aus dem Abstandsfeld
    d=stiefel(vor,.0034,huelle=True); q,g=d; q2,g2=weniger(q,g,5200); tief.append(dict(id='stiefel',p=zu(q2),m=q2,w=gw(q2),f=g2,glatt=q2))
    # ---- Nackenstütze ----
    B=Z['Brust']; ob=np.linalg.inv(R['Brust']); T=hoch[0]; q=(T['p']-B[:3,3])@B[:3,:3]; q=(q-ob[:3,3])@np.linalg.inv(ob[:3,:3]).T; n=normalen(q,T['f']); n*=np.sign(((q-q.mean(0))*n).sum(1).mean()); k=q[:,1]>1.25; st_=(q[k],n[k]); q,g=stuetze(.0024,st_); q3,g3=stuetze(.0034,st_); wb=lambda q:np.eye(len(RIG))[np.full(len(q),RI['Brust'])]
    zb=lambda q:(q@ob[:3,:3].T+ob[:3,3])@B[:3,:3].T+B[:3,3]
    hoch.append(dict(id='stuetze',p=zb(q),m=q,w=wb(q),f=g)); q2,g2=weniger(q3,g3,1500); tief.append(dict(id='stuetze',p=zb(q2),m=q2,w=wb(q2),f=g2,glatt=q2))
    return hoch,tief,Z,R
def stuetze(h,stoff_):
    """Nackenschutz als flacher Kragen: liegt auf den Schultern, folgt dem Trikot (stoff_ = Punkte und Normalen in Ruhelage) und hat eine Kante statt eines Rohrs"""
    lo,hi=np.array([-.19,1.30,-.20]),np.array([.19,1.57,.20]); p=gitter(lo,hi,h); x,y,z=p[...,0],p[...,1],p[...,2]
    d,i=cKDTree(stoff_[0]).query(p.reshape(-1,3),8,workers=2); w=1/(d+.004)**2; w/=w.sum(1,keepdims=True); D=((p.reshape(-1,3)[:,None]-stoff_[0][i])*stoff_[1][i]).sum(-1); D=gaussian_filter((D*w).sum(1).reshape(x.shape),2.5)
    a=np.arctan2(x,z); r=np.sqrt((x/.128)**2+((z-.004)/.130)**2); breit=.026+.010*np.cos(2*a)**2; e=np.abs((r-1)*.129)-breit; dick=np.abs(D-.0125)-.0065
    d=np.maximum(e,dick); d=np.where((e>-.006)&(dick>-.006),np.sqrt(np.maximum(e+.006,0)**2+np.maximum(dick+.006,0)**2)-.006,d); d=np.maximum(d,1.33-y); q,g=netz(d,lo,h); return q,g
if __name__=='__main__':
    bpy.ops.wm.read_factory_settings(use_empty=True); hoch,tief,Z,R=bau(); pickle.dump((hoch,tief,Z,R,RIG),open('teile.pkl','wb')); print({t['id']:len(t['f']) for t in hoch}); print({t['id']:len(t['f']) for t in tief})
