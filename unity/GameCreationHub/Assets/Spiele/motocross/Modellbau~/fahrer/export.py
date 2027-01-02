"""Setzt beide Körperseiten zusammen und schreibt fahrer.glb: drei Netze (Rumpf, Arme, Beine) mit Haut an den Knochen aus Fahrer.cs"""
from orte import *
import numpy as np, pickle, json, struct, sys
B=pickle.load(open('back.pkl','rb')); E,F,RIG,Z,R,NAMEN=[B[k] for k in('E','F','RIG','Z','R','NAMEN')]; RI={n:i for i,n in enumerate(RIG)}
hf=np.linalg.inv(R['Hand rechts']); MCP=(np.linalg.inv(Z['Hand rechts'])@Z['F21 rechts'])[:3,3]
def binde():
    M={}
    for n in RIG:
        if n.startswith('Finger'): l=n[6:]; X=np.eye(4); X[:3,3]=MCP*([1,1,1] if 'rechts' in n else [-1,1,1]); M[n]=Z['Hand'+l]@X
        else: M[n]=Z[n]
    return M
BM=binde()
p,n,m,w,uv,teil=[E[k] for k in('p','n','m','w','uv','teil')]; ft=teil[F[:,0]]; paar=np.isin(ft,[NAMEN.index('handschuh'),NAMEN.index('stiefel')])
def spiegel():
    k=np.unique(F[paar]); nr=-np.ones(len(p),int); nr[k]=np.arange(len(k)); q,nn=np.zeros((len(k),3)),np.zeros((len(k),3)); W=np.zeros((len(k),len(RIG))); X=np.diag([-1,1,1,1.])
    for b in RIG:
        if 'rechts' not in b: continue
        l=b.replace('rechts','links'); T=BM[l]@X@np.linalg.inv(BM[b]); g=w[k,RI[b]][:,None]; q+=g*(p[k]@T[:3,:3].T+T[:3,3]); nn+=g*(n[k]@T[:3,:3].T); W[:,RI[l]]=g[:,0]
    print('Spiegelgewicht',W.sum(1).min()); return q/W.sum(1)[:,None],nn/np.linalg.norm(nn,axis=1)[:,None],m[k],W,uv[k],teil[k],nr[F[paar]][:,::-1]
# ---- Gewichte weich verlaufen lassen: springen sie von Ecke zu Ecke, verzieht jede andere Haltung den Stoff und Streifen fransen aus ----
def weiche_gewichte(w,runden=30):
    from scipy.sparse import coo_matrix
    k=np.isin(teil,[NAMEN.index('trikot'),NAMEN.index('hose')]); _,e=np.unique(np.c_[p.round(5),k],axis=0,return_inverse=True); e=e.ravel(); g=e.max()+1; a=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); a=np.concatenate([a,a[:,::-1]]); A=coo_matrix((np.ones(len(a)),(e[a[:,0]],e[a[:,1]])),shape=(g,g)).tocsr(); A.data[:]=1; z=np.maximum(1,np.asarray(A.sum(1)).ravel())[:,None]
    q=np.stack([np.bincount(e,w[:,i])/np.bincount(e) for i in range(w.shape[1])],1)
    for _ in range(runden): q=.4*q+.6*(A@q/z)
    q=q[e]; q/=q.sum(1,keepdims=True); return np.where(k[:,None],q,w)
w=weiche_gewichte(w)
# ---- Rumpf: Beulen aus der Tuchberechnung herausziehen, Schnitt und Falten bleiben ----
def ruhiger_rumpf(p):
    from scipy.sparse import coo_matrix
    _,e=np.unique(p.round(5),axis=0,return_inverse=True); e=e.ravel(); k_=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); k_=np.concatenate([k_,k_[:,::-1]]); g=e.max()+1; A=coo_matrix((np.ones(len(k_)),(e[k_[:,0]],e[k_[:,1]])),shape=(g,g)).tocsr(); A.data[:]=1; z=np.asarray(A.sum(1)).ravel()[:,None]
    q=np.stack([np.bincount(e,p[:,i])/np.bincount(e) for i in range(3)],1); a=q.copy(); rand=np.zeros(g,bool); u,c_=np.unique(np.sort(e[np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]])],1),axis=0,return_counts=True); rand[u[c_==1].ravel()]=True
    for i in range(16): q=q+np.where(rand[:,None],0,(.6 if i%2==0 else -.55)*(A@q/z-q))
    st=lambda a,b,v:(lambda t:t*t*(3-2*t))(np.clip((v-a)/(b-a),0,1)); an=((teil==NAMEN.index('trikot'))*st(.24,.17,np.abs(m[:,0]))*st(.955,.99,m[:,1])*st(1.46,1.43,m[:,1]))[:,None]; ns=np.zeros((g,3)); f_=e[F]; d_=np.cross(q[f_[:,1]]-q[f_[:,0]],q[f_[:,2]]-q[f_[:,0]]); [np.add.at(ns,f_[:,i],d_) for i in range(3)]; ns/=np.maximum(1e-12,np.linalg.norm(ns,axis=1,keepdims=True)); ns=ns[e]; ns*=np.sign((ns*n).sum(1,keepdims=True)); ns[(teil!=NAMEN.index('trikot'))]=n[teil!=NAMEN.index('trikot')]; v_=q[e]-p; o=p+ns*(v_*ns).sum(1,keepdims=True)*an # nur längs der Normalen, sonst verzieht es den Aufdruck
    f=np.cross(o[F[:,1]]-o[F[:,0]],o[F[:,2]]-o[F[:,0]]); w_=np.zeros((g,3)); [np.add.at(w_,e[F[:,i]],f) for i in range(3)]; w_=w_[e]; w_/=np.maximum(1e-12,np.linalg.norm(w_,axis=1,keepdims=True)); w_*=np.sign((w_*n).sum(1,keepdims=True)); N_=n*(1-an)+w_*an; return o,N_/np.linalg.norm(N_,axis=1,keepdims=True),ns
p,n,weit=ruhiger_rumpf(p)
# ---- Lockerer Schnitt: Trikot steht vom Körper ab (Brustpanzer darunter), im Ärmel echte Falten auch im Umriss. Feine Falten macht das Normalbild ----
from farbe import falten
def locker():
    k=teil==NAMEN.index('trikot'); x,y,z=m.T; st=lambda a,b,v:(lambda t:t*t*(3-2*t))(np.clip((v-a)/(b-a),0,1)); d=.006*st(.965,1.05,y)*st(1.46,1.36,y); tl=np.full(len(p),-9.); q=np.zeros((len(p),3))
    for l,v in((' links',-1),(' rechts',1)): O,U,Ha=R['Oberarm'+l],R['Unterarm'+l],R['Hand'+l]; La=np.linalg.norm(U[:3,3]-O[:3,3]); a=(m-O[:3,3])@O[:3,1]; j=k&(x*v>.15); ob,un=(m-O[:3,3])@O[:3,:3],(m-U[:3,3])@U[:3,:3]; w_=a>La; tl[j]=np.where(w_,La+un[:,1],a)[j]; q[j]=np.where(w_[:,None],un,ob)[j]
    j=tl>-1; an=st(-.05,.05,tl)*st(.52,.44,tl)*j; d=d*(1-an)+an*(-.003+.017*falten(tl,q,.048,.20,.45,21)*(.40+np.exp(-((tl-.28)/.10)**2))); return np.where(k,d,0)-.0013*(teil==NAMEN.index('handschuh'))
p=p+weit*locker()[:,None] # längs der geglätteten Normalen, die echte zittert von Ecke zu Ecke
s=spiegel(); o=len(p); P=np.concatenate([p,s[0]]); N=np.concatenate([n,s[1]]); W=np.concatenate([w,s[3]]); UV=np.concatenate([uv,s[4]]); MM=np.concatenate([m,s[2]]); T=np.concatenate([teil,s[5]]); FF=np.concatenate([F,s[6]+o])
c=MM[FF].mean(1); t=T[FF[:,0]]; tr=t==NAMEN.index('trikot'); arm=np.zeros(len(FF),bool)
for l,z in((' links',-1),(' rechts',1)): O=R['Oberarm'+l]; arm|=tr&(c[:,0]*z>.155)&((c-O[:3,3])@O[:3,1]>-.030)
arm|=t==NAMEN.index('handschuh'); bein=np.isin(t,[NAMEN.index('hose'),NAMEN.index('stiefel')]); gruppen=dict(Rumpf=~arm&~bein,Arme=arm,Beine=bein)
aus={}
for g,k in gruppen.items():
    f=FF[k]; i,j=np.unique(f,return_inverse=True); w4=W[i]; r=np.argsort(-w4,1)[:,:4]; v=np.take_along_axis(w4,r,1); v[v<.015]=0; v/=v.sum(1,keepdims=True); aus[g]=dict(p=P[i],n=N[i],uv=UV[i],j=r,w=v,f=j.reshape(-1,3)); print(g,len(i),'Ecken',len(f),'Dreiecke')
np.savez('fahrer.npz',**{f'{g}_{k}':x for g,d in aus.items() for k,x in d.items()},bind=np.array([BM[n] for n in RIG]),rig=np.array(RIG),mcp=MCP)
# ---- GLB: gleiche Achsen wie Unity, nur x gespiegelt (so erwartet es Glb.Haut) ----
bin_=bytearray(); J=dict(asset=dict(version='2.0',generator='Spiele/motocross/Modellbau~/fahrer/export.py',copyright='CC0. Körperform aus MakeHuman (CC0)'),scene=0,scenes=[dict(nodes=[])],nodes=[],meshes=[],skins=[],accessors=[],bufferViews=[],buffers=[],materials=[dict(name='fahrer')])
def acc(a,typ,ct,minmax=False):
    while len(bin_)%4: bin_.append(0)
    J['bufferViews'].append(dict(buffer=0,byteOffset=len(bin_),byteLength=a.nbytes)); bin_.extend(a.tobytes()); d=dict(bufferView=len(J['bufferViews'])-1,componentType=ct,count=len(a),type=typ)
    if minmax: d['min']=a.min(0).tolist(); d['max']=a.max(0).tolist()
    J['accessors'].append(d); return len(J['accessors'])-1
X=np.diag([-1,1,1,1.])
def quat(M):
    from scipy.spatial.transform import Rotation as Ro; return Ro.from_matrix(M[:3,:3]).as_quat()
for b in RIG:
    M=X@BM[b]@X; 
    if b.startswith('Finger'): M=np.eye(4); M[:3,3]=MCP*([-1,1,1] if 'rechts' in b else [1,1,1])
    J['nodes'].append(dict(name=b,translation=[float(x) for x in M[:3,3]],rotation=[float(x) for x in quat(M)])); J['scenes'][0]['nodes'].append(len(J['nodes'])-1)
ibm=np.array([(X@np.linalg.inv(BM[b])@X).T for b in RIG],'<f4').reshape(-1,16); J['skins']=[dict(joints=list(range(len(RIG))),inverseBindMatrices=acc(ibm,'MAT4',5126))]
for g,d in aus.items():
    a=dict(POSITION=acc((d['p']*[-1,1,1]).astype('<f4'),'VEC3',5126,True),NORMAL=acc((d['n']*[-1,1,1]).astype('<f4'),'VEC3',5126),TEXCOORD_0=acc((np.stack([d['uv'][:,0],1-d['uv'][:,1]],1)).astype('<f4'),'VEC2',5126),JOINTS_0=acc(d['j'].astype('<u2'),'VEC4',5123),WEIGHTS_0=acc(d['w'].astype('<f4'),'VEC4',5126))
    # Reihenfolge: in der Datei gegen den Uhrzeigersinn, Glb.Haut dreht sie für Unity zurück
    J['meshes'].append(dict(name=g,primitives=[dict(attributes=a,indices=acc(d['f'][:,::-1].astype('<u4').ravel(),'SCALAR',5125),material=0)])); J['nodes'].append(dict(name=g,mesh=len(J['meshes'])-1,skin=0)); J['scenes'][0]['nodes'].append(len(J['nodes'])-1)
# ---- Brille, Band und Gesicht: ohne Haut, in Achsen des Helms, jedes Material ein Teilnetz ----
Z_=np.load('brille.npz'); prim=[]
for mat,teile in(('brillenrahmen',('rahmen','polster','gummi1','gummi3')),('brille',('glas',)),('ocker',('band',)),('gesicht',('gesicht',))):
    v,f,o=[],[],0
    for k in teile: v.append(Z_[k+'_v']); f.append(Z_[k+'_f']+o); o+=len(v[-1])
    v,f=np.concatenate(v),np.concatenate(f); k_=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]); nn=np.zeros_like(v)
    for i in range(3): np.add.at(nn,f[:,i],k_)
    nn/=np.maximum(1e-12,np.linalg.norm(nn,axis=1,keepdims=True)); u=np.stack([np.arctan2(v[:,0],v[:,2])*.1,v[:,1]],1)
    J['materials'].append(dict(name=mat)); prim.append(dict(attributes=dict(POSITION=acc((v*[-1,1,1]).astype('<f4'),'VEC3',5126,True),NORMAL=acc((nn*[-1,1,1]).astype('<f4'),'VEC3',5126),TEXCOORD_0=acc(u.astype('<f4'),'VEC2',5126)),indices=acc(f[:,::-1].astype('<u4').ravel(),'SCALAR',5125),material=len(J['materials'])-1)); print(mat,len(f))
J['meshes'].append(dict(name='Brille',primitives=prim)); J['nodes'].append(dict(name='Brille',mesh=len(J['meshes'])-1)); J['scenes'][0]['nodes'].append(len(J['nodes'])-1)
while len(bin_)%4: bin_.append(0)
J['buffers']=[dict(byteLength=len(bin_))]; js=json.dumps(J,ensure_ascii=False,separators=(',',':')).encode(); js+=b' '*(-len(js)%4)
ziel=sys.argv[1] if len(sys.argv)>1 else 'fahrer.glb'; open(ziel,'wb').write(struct.pack('<4sII',b'glTF',2,20+len(js)+8+len(bin_))+struct.pack('<I4s',len(js),b'JSON')+js+struct.pack('<I4s',len(bin_),b'BIN\0')+bytes(bin_)); print(ziel,len(bin_)//1024,'kB')
