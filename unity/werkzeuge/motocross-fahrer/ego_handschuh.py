"""Handschuh der Ego-Sicht: flach fotografierter Motorradhandschuh (CC-BY, siehe CREDITS.md) wird in Glieder zerlegt und an die Griffhaltung aus ego_hand.py gelegt.
Aufruf: ego_handschuh.py <model.glb>. Schreibt ego_handschuh.npz: Netz im Raum der Hand, Gewichte, UV im unteren Bildstreifen, dazu die Farbanteile, Normalen und Masken des Streifens. Schriftzüge der Vorlage werden entfernt"""
from orte import *
import bpy, sys, pickle, os
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter, zoom
from scipy.sparse import coo_matrix
E=pickle.load(open('ego_hand.pkl','rb')); ZL,KN=E['ZL'],E['KN']; h0,h1=E['hebel']
DREIECKE=9000; K=2048; STREIFEN=.46; UNTEN=.862  # Höhe des Streifens im Bild der Arme · so weit reicht das Vorlagenbild nach unten
GRIFF=.0180; LAENGS=.104; QUER=.101; HOCH=.094; FINGER=.086
st=lambda a,b,v:(lambda q:q*q*(3-2*q))(np.clip((v-a)/(b-a),0,1)); nrm=lambda v:v/np.maximum(1e-12,np.linalg.norm(v,axis=-1,keepdims=True))
# ---- Vorlage lesen, verkleinern ----
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=sys.argv[1]); o=next(o for o in bpy.data.objects if o.type=='MESH' and len(o.data.vertices)>1000)
bpy.context.view_layer.objects.active=o; o.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT')
m=o.modifiers.new('d','DECIMATE'); m.ratio=DREIECKE/sum(len(p.vertices)-2 for p in o.data.polygons); me=o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); me.calc_loop_triangles(); W_=np.array(o.matrix_world)
p=np.array([v.co for v in me.vertices])@W_[:3,:3].T+W_[:3,3]; p=p*[1,-1,1]; f=np.array([t.vertices for t in me.loop_triangles]); l=np.array([t.loops for t in me.loop_triangles]); uv=np.zeros(len(me.loops)*2); me.uv_layers[0].data.foreach_get('uv',uv); uv=uv.reshape(-1,2)[l]
def bild_(n): # nach Aufgabe im Material
    for x in bpy.data.materials[0].node_tree.nodes:
        if x.type=='TEX_IMAGE' and any(L.to_node.bl_idname==n[0] and (n[1] is None or L.to_socket.name==n[1]) for k in x.outputs for L in k.links): a=np.zeros(x.image.size[0]*x.image.size[1]*4,np.float32); x.image.pixels.foreach_get(a); return a.reshape(x.image.size[1],-1,4)[::-1]
FA,OR,NO=bild_(('ShaderNodeBsdfPrincipled','Base Color')),bild_(('ShaderNodeSeparateColor',None)),bild_(('ShaderNodeNormalMap',None))
print('Netz',len(p),len(f),'Bild',FA.shape,'Glätte',(1-OR[...,1]).min(),(1-OR[...,1]).max())
# ---- Gelenke der offenen Hand (Einheiten der Vorlage) ----
G={'2':[(-.33,1.04),(-.385,1.38),(-.42,1.70),(-.44,1.87)],'3':[(-.05,1.12),(-.06,1.47),(-.075,1.79),(-.08,1.955)],'4':[(.21,1.09),(.245,1.42),(.245,1.75),(.235,1.92)],'5':[(.42,1.00),(.52,1.32),(.555,1.50),(.56,1.66)]}
KE={}
for k,l_ in G.items():
    r=[]
    for x,z in l_: q=p[(np.abs(p[:,0]-x)<.13)&(np.abs(p[:,2]-min(z,l_[3][1]-.10))<.05)]; r.append([x,(q[:,1].min()+q[:,1].max())/2 if len(q)>4 else .05,z])
    KE[k]=np.array(r); KE[k][0,1]=KE[k][1,1]+.02
KE['1']=np.array([(-.30,-.02,.42),(-.46,-.17,.72),(-.515,-.30,.99),(-.535,-.41,1.25)])
print({k:v.round(2).tolist() for k,v in KE.items()})
def rahmen(a,b,ob): z=nrm(b-a); y=nrm(ob-z*(ob@z)); M=np.eye(4); M[:3,0]=np.cross(y,z); M[:3,1]=y; M[:3,2]=z; M[:3,3]=a; return M
# ---- Lage je Glied: Quelle → Griffhaltung ----
T={}; mz=np.mean([ZL[f'F{k}1'][:3,3] for k in'2345'],0); ms=np.mean([KE[k][0] for k in'2345'],0)
hand=np.diag([QUER,HOCH,LAENGS*1.06,1]); hand[:3,3]=mz+[0,-.002,-.004]-hand[:3,:3]@ms; T['Hand']=hand
for k in'12345':
    for i in range(3):
        a,b=KE[k][i],KE[k][i+1]; Z=ZL[f'F{k}{i+1}']; ob=np.array([0,1,0.]) if k!='1' else np.array([-.55,.70,-.1]) # Daumennagel
        L=np.linalg.norm(b-a); zl=np.linalg.norm(ZL[f'F{k}{i+2}'][:3,3]-Z[:3,3]) if i<2 else L*LAENGS*(1.05 if k!='1' else .98); q=FINGER*(1.04 if k=='1' else .96 if k=='5' else 1); Q=rahmen(a,b,ob)
        Zr=np.eye(4); Zr[:3,:3]=nrm(Z[:3,:3].T).T; Zr[:3,3]=Z[:3,3]; T[f'F{k}{i+1}']=Zr@np.diag([q,q,zl/L,1])@np.linalg.inv(Q)
# ---- Gewichte: nächste Fingerkette, entlang der Kette weich ----
def kette(q,K_): # Abstand, Lauf entlang in Gliedern (0…3)
    best=np.full(len(q),9e9); wo=np.zeros(len(q))
    for i in range(3):
        d=K_[i+1]-K_[i]; t=(q-K_[i])@d/(d@d); c=np.clip(t,0 if i else -9,1 if i<2 else 9); e=np.linalg.norm(q-K_[i]-np.clip(c,0,1)[:,None]*d,axis=1); m_=e<best; best[m_]=e[m_]; wo[m_]=i+c[m_]
    return best,wo
namen=['1','2','3','4','5']; D,S=map(np.array,zip(*[kette(p,KE[k]) for k in namen])); steg=st(1.30,1.46,p[:,2])*.0+.045*(1-st(1.25,1.45,p[:,2]))+.004; A_=np.exp(-(D-D.min(0))/steg); 
A_[0]*=(D[0]<.30)|(p[:,0]<-.42); A_/=A_.sum(0); W=np.zeros((len(p),len(KN)))
for j,k in enumerate(namen):
    s=S[j]; b=.30 if k!='1' else .28; h=[st(-b,b*.8,s),st(1-b,1+b,s),st(2-b,2+b,s)]; g=[1-h[0],h[0]*(1-h[1]),h[1]*(1-h[2]),h[2]]
    if k=='1': g[1]=g[1]+0; 
    for n,x in zip(('Hand',f'F{k}1',f'F{k}2',f'F{k}3'),g): W[:,KN.index(n)]+=A_[j]*x
nb=np.concatenate([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]); nb=np.concatenate([nb,nb[:,::-1]]); _,ein=np.unique(p.round(5),axis=0,return_inverse=True); ein=ein.ravel(); N_=ein.max()+1; AD=coo_matrix((np.ones(len(nb)),(ein[nb[:,0]],ein[nb[:,1]])),shape=(N_,)*2).tocsr(); AD.data[:]=1; gr=np.asarray(AD.sum(1)).reshape(-1,1)
mitt=lambda x:(lambda s:(AD@s/gr)[ein])(np.stack([np.bincount(ein,x[:,i],N_)/np.bincount(ein,minlength=N_) for i in range(x.shape[1])],1))
for _ in range(4): W=.5*W+.5*mitt(W)
W/=W.sum(1,keepdims=True)
q=np.zeros_like(p)
for j,n in enumerate(KN):
    if n in T: M=T[n]; q+=W[:,j:j+1]*(p@M[:3,:3].T+M[:3,3])
def normalen(q):
    n=np.zeros((N_,3)); g=ein[f]; e=np.stack([np.bincount(ein,q[:,i],N_)/np.bincount(ein,minlength=N_) for i in range(3)],1); d=np.cross(e[g[:,1]]-e[g[:,0]],e[g[:,2]]-e[g[:,0]])
    for i in range(3): np.add.at(n,g[:,i],d)
    return nrm(n)[ein]
hebel=lambda x:h0+(h1-h0)*((x-h0[0])/(h1[0]-h0[0]))[...,None]
def frei(q,g=GRIFF+.0003):
    q=q.copy(); r=np.hypot(q[:,1],q[:,2]); k=(r<g)&(q[:,0]>-.070)&(q[:,0]<.066); q[k,1:]*=(g/np.maximum(r[k],1e-5))[:,None]
    d=q-hebel(q[:,0]); e=np.hypot(d[:,1]/.0064,d[:,2]/.0084); k=(e<1)&(d[:,1]>-.003); q[k,1]+=(np.sqrt(np.maximum(0,1-(d[k,2]/.0084)**2))*.0064-d[k,1]); return q
r0=np.hypot(q[:,1],q[:,2]); print('im Griff vorher',((r0<GRIFF)&(np.abs(q[:,0])<.06)).mean(),'tiefster Punkt',r0[np.abs(q[:,0])<.06].min())
for _ in range(4): v=q; q=frei(q); d=mitt(q-v)-(q-v); q=q+.5*d
q=frei(q); n=normalen(q)
if ((q-q.mean(0))*n).sum()<0: f=f[:,::-1]; uv=uv[:,::-1]; n=-n; print('gedreht')
# ---- Bildstreifen: Farbanteile statt Farben, Schriftzüge der Vorlage weg ----
lum=FA[...,:3].mean(-1); B=lum.shape[0]; poly=lambda *P:(lambda im:(ImageDraw.Draw(im).polygon([(x*B/1000,y*B/1000) for x,y in P],fill=255),gaussian_filter(np.asarray(im).astype(float)/255,1.2))[1])(Image.new('L',(B,B)))
riemen=poly((52,428),(110,428),(140,470),(205,590),(250,645),(292,785),(262,800),(205,690),(130,628),(22,552),(40,500)); marke=poly((875,690),(960,680),(970,790),(880,812)); weisz=poly((0,100),(60,100),(60,200),(0,200))
platte=poly((112,345),(135,312),(190,305),(270,335),(345,385),(366,425),(352,478),(310,494),(230,465),(150,412),(118,372)); ruecken=poly((62,300),(120,262),(200,256),(300,268),(350,310),(392,365),(425,470),(405,520),(330,575),(262,600),(205,560),(150,450),(60,420),(50,360))
hell_=st(.30,.44,lum); licht=gaussian_filter(lum,B*.02); 
C=np.zeros((B,B,3)); leg=lambda c,a:C.__setitem__(slice(None),C*(1-a[...,None])+np.array(c,float)*a[...,None])
leg((1,0,0),ruecken*(1-platte)); polster=hell_*(1-riemen)*(1-weisz)*(1-platte); finger=np.zeros((B,B)); finger[:int(.46*B),:int(.62*B)]=1; leg((0,1,0),polster*finger); leg((0,0,.5),polster*(1-finger)); leg((0,0,1),platte*hell_); leg((1,0,0),platte*(1-hell_)*0+0*lum)
kissen=np.zeros((B,B))
for x,y,b,h,w in((276,84,17,25,12),(250,185,24,38,8),(487,201,26,18,-28),(415,256,31,24,-38),(465,408,30,22,-8),(552,395,24,16,-14),(93,222,23,36,-28)): # Polster auf den Fingern: farbig, damit man die Finger aus dem Helm liest
    a=np.radians(w); kissen=np.maximum(kissen,poly(*[(x+b*u*np.cos(a)-h*v*np.sin(a),y+b*u*np.sin(a)+h*v*np.cos(a)) for u,v in((-1,-.7),(-.7,-1),(.7,-1),(1,-.7),(1,.7),(.7,1),(-.7,1),(-1,.7))]))
leg((0,1,0),kissen*(1-hell_)); leg((0,0,1),kissen*hell_)
band=poly((78,470),(100,462),(268,742),(262,772)); leg((0,1,0),band*riemen*.9) # schlichter Streifen statt des Schriftzugs
ruhig=np.maximum(np.maximum(riemen,marke),weisz); s=np.clip(lum/np.maximum(licht,.02),.25,1.6); A=.5*np.clip(.86*np.where(hell_>.5,np.clip(lum/.55,.6,1.1),s),.22,1); A=A*(1-ruhig)+.44*ruhig
NO=NO[...,:3]*2-1; weich=np.stack([gaussian_filter(NO[...,i],B*.004) for i in range(3)],-1)*[.35,.35,1]; NO=NO*(1-ruhig[...,None])+weich*ruhig[...,None]; NO=nrm(NO*[1.25,1.25,1])
gl=np.clip(1-OR[...,1],0,1); gl=np.clip(.16+.55*(gl-np.median(gl)),.08,.5)*(1-platte)+.52*platte; gl=np.maximum(gl,riemen*.38)
H_=int(round(K*STREIFEN)); hin=lambda a:np.stack([zoom(a[:int(B*UNTEN),:,i],(H_/int(B*UNTEN),K/B),order=1) for i in range(a.shape[2])],-1)[::-1] # unterste Zeile zuerst, wie ego_bau
np.savez('ego_handschuh.npz',p=q,n=n,w=W,f=f,uv=np.stack([uv[...,0],(uv[...,1]-(1-UNTEN))/UNTEN*STREIFEN],-1),anteile=hin(np.concatenate([C,A[...,None]],-1)).astype(np.float32),normal=hin(NO).astype(np.float32),glatt=hin(gl[...,None])[...,0].astype(np.float32),streifen=STREIFEN)
print('Handschuh',len(q),'Ecken',len(f),'Dreiecke',q.min(0).round(3),q.max(0).round(3))
