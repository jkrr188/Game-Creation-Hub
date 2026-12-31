"""Trikot und Hose als echtes Tuch: über den Körper gelegt, dann geht der Körper in die Fahrhaltung und das Tuch wirft seine Falten selbst"""
from orte import *
import sys, time; from szene import *; from pose import *
from scipy.spatial import cKDTree
SCHRITTE=[0,1]
was=sys.argv[1]; v,aus,fl,gr,W,N,R,Z=koerper('ruhe',SCHRITTE); IX={n:i for i,n in enumerate(N)}
leer(); s=bpy.context.scene
def netz(n,p,f):
    me=bpy.data.meshes.new(n); me.from_pydata(p.tolist(),[],f); me.update(); o=bpy.data.objects.new(n,me); bpy.context.collection.objects.link(o); return o
def auszug(faces,V):
    k=sorted({i for f in faces for i in f}); m={a:b for b,a in enumerate(k)}; return V[k],[[m[i] for i in f] for f in faces],np.array(k)
def fein(p,f,stufe):
    o=netz('t',p,f); m=o.modifiers.new('s','SUBSURF'); m.levels=stufe; m.subdivision_type='CATMULL_CLARK'; e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    q=np.zeros(len(e.vertices)*3); e.vertices.foreach_get('co',q); g=[list(x.vertices) for x in e.polygons]; bpy.data.objects.remove(o); return q.reshape(-1,3),g
def normalen(p,f):
    me=bpy.data.meshes.new('x'); me.from_pydata(p.tolist(),[],f); me.update(); n=np.zeros(len(p)*3); me.vertices.foreach_get('normal',n); return n.reshape(-1,3)
def gew(p,basis,Wb,k=5):
    d,i=cKDTree(basis).query(p,k); w=1/(d+1e-5)**2; w/=w.sum(1,keepdims=True); return (Wb[i]*w[...,None]).sum(1)
tf=[x for x,g in zip(fl,gr) if g=='helper-tights']; T0,TF,tk=auszug(tf,v); WT=W[tk]; print('tights',len(T0),len(TF),T0.min(0),T0.max(0),'ohne Gewicht',(WT.sum(1)<.5).sum())
Um=lambda a:a[:,[0,2,1]]
def lagen(p,w,innen=None):
    """Ort je Schritt für beliebige Punkte mit Gewichten"""
    return LAG(Um(p),w)
import pose
from scipy.spatial.transform import Rotation as Ro, Slerp
def LAG(U,w):
    r=[]
    for M in MS: r.append(haut(U,w,M)[:,[0,2,1]])
    return r
# dieselben Knochenlagen wie in pose.koerper
def knochen():
    ELT={'Becken':None,'Torso':'Becken','Brust':'Torso','Kopf':'Brust'}
    for l in(' links',' rechts'):
        ELT.update({'Oberarm'+l:'Brust','Unterarm'+l:'Oberarm'+l,'Stulpe'+l:'Unterarm'+l,'Hand'+l:'Stulpe'+l,'Oberschenkel'+l:'Becken','Unterschenkel'+l:'Oberschenkel'+l,'Fuß'+l:'Unterschenkel'+l})
        for f in '12345':
            for g in '123': ELT[f'F{f}{g}'+l]=f'F{f}{int(g)-1}'+l if g!='1' else 'Hand'+l
    def ortho(M): A=M.copy(); q,r=np.linalg.qr(M[:3,:3]); A[:3,:3]=q*np.sign(np.diag(r)); return A
    alle=[]
    for t in SCHRITTE:
        G={}
        for n in N:
            e=ELT[n]; a=ortho(R[n]); z=ortho(Z[n])
            if e: a=np.linalg.inv(ortho(R[e]))@a; z=np.linalg.inv(ortho(Z[e]))@z
            q=Slerp([0,1],Ro.from_matrix([a[:3,:3],z[:3,:3]]))(t).as_matrix(); M=np.eye(4); M[:3,:3]=q; M[:3,3]=a[:3,3]*(1-t)+z[:3,3]*t; G[n]=G[e]@M if e else M
        alle.append([G[n]@np.linalg.inv(ortho(R[n])) for n in N])
    return alle
MS=knochen()
def bewegt(o,l,F=30):
    o.shape_key_add(name='b',from_mix=False); me=o.data; me.shape_keys.use_relative=False
    for i,p in enumerate(l[1:]):
        k=o.shape_key_add(name=f'k{i}',from_mix=False); k.data.foreach_set('co',p.ravel())
    kb=me.shape_keys; bpy.context.view_layer.objects.active=o; o.select_set(True); bpy.ops.object.shape_key_retime(); 
    a,b=kb.key_blocks[0].frame,kb.key_blocks[-1].frame; kb.eval_time=a; kb.keyframe_insert('eval_time',frame=1); kb.eval_time=b; kb.keyframe_insert('eval_time',frame=F); 
    try:
        for c in kb.animation_data.action.fcurves:
            for k in c.keyframe_points: k.interpolation='LINEAR'
    except AttributeError: pass
    o.select_set(False)
# Knieorthesen und Körper als Hindernis
kp,kf=fein(T0,TF,1); kw=gew(kp,T0,WT); 
def glatt(p,f,maske,n=30):
    from scipy.sparse import coo_matrix
    a=np.concatenate([[(q[i],q[(i+1)%len(q)]) for i in range(len(q))] for q in f]); a=np.concatenate([a,a[:,::-1]]); A=coo_matrix((np.ones(len(a)),(a[:,0],a[:,1])),shape=(len(p),)*2).tocsr(); A.data[:]=1; g=np.asarray(A.sum(1)); p=p.copy()
    for _ in range(n): p=p+maske[:,None]*.6*(A@p/g-p)
    return p
kp0=kp.copy(); arme_=kw[:,[IX[n+l] for l in(' links',' rechts') for n in('Oberarm','Unterarm','Stulpe','Hand')]].sum(1)
gl=np.clip((kp[:,2]-.80)/.06,0,1)*np.clip((1.47-kp[:,2])/.05,0,1)*np.clip(1-arme_*1.5,0,1); kp=glatt(kp,kf,gl,110); kp+=normalen(kp,kf)*(.016*gl*np.clip((kp0[:,2]-1.02)/.1,0,1))[:,None] # Brustpanzer unter dem Trikot: kein Rückgrat, keine Rippen
T1=kp[cKDTree(kp0).query(T0)[1]]
kn=normalen(kp,kf); dick=np.full(len(kp),.002)
J=skelett(v)
for l in 'LR':
    c=J['lowerleg01.'+l][0]; d=kp-(c+np.array([0,.025,0])); dick+=.020*np.exp(-(d[:,0]/.075)**2-(d[:,2]/.075)**2-(np.minimum(d[:,1],0)/.05)**2)*(d[:,1]>-.09)
kl=LAG(Um(kp+kn*dick[:,None]),kw); 
def ohne_falten(ruhe,lage,f,weit=.09,nah=.026):
    t=cKDTree(lage); weg=np.zeros(len(lage),bool)
    for i,n in enumerate(t.query_ball_point(lage,nah)):
        if len(n)>1 and (np.linalg.norm(ruhe[n]-ruhe[i],axis=1)>weit).any(): weg[i]=True
    print('Falten im Koerper',weg.sum()); return [q for q in f if not weg[q].any()]
kf2=ohne_falten(kp,kl[-1],kf); K=netz('koerper',kl[-1],kf2); K.modifiers.new('c','COLLISION'); K.collision.thickness_outer=.004; K.collision.thickness_inner=.02; K.collision.cloth_friction=8; K.collision.damping=.5
arm=[IX[n+l] for l in(' links',' rechts') for n in('Oberarm','Unterarm','Stulpe','Hand')]; bein=[IX[n+l] for l in(' links',' rechts') for n in('Oberschenkel','Unterschenkel','Fuß')]
zf=np.array([T0[f].mean(0) for f in TF]); wa=np.array([WT[f][:,arm].sum(1).mean() for f in TF]); hk={l:J['wrist.'+l][0] for l in 'LR'}
hd=np.array([min(np.linalg.norm(z-hk['L']),np.linalg.norm(z-hk['R'])) for z in zf]); jen=np.abs(zf[:,0])>np.abs(hk['R'][0])-.012
if was=='trikot': wahl=((zf[:,2]>.90)|(wa>.4))&~jen&(zf[:,2]<1.52)
else: wahl=(zf[:,2]<1.045)&(wa<.4)&(zf[:,2]>.24)
P0,F0,_=auszug([f for f,w in zip(TF,wahl) if w],T1); P0w=gew(P0,T0,WT)
n0=normalen(P0,F0)
if was=='trikot':
    a=P0w[:,arm].sum(1); ab=.016+.006*a+.014*np.exp(-((P0[:,2]-1.12)/.13)**2)*(1-a)
    # Ärmel zum Bündchen enger
    hd=np.minimum(np.linalg.norm(P0-hk['L'],axis=1),np.linalg.norm(P0-hk['R'],axis=1)); ab*=np.clip(hd/.09,.25,1); ab*=np.clip((1.52-P0[:,2])/.05,.3,1)
else:
    ab=np.full(len(P0),.014); 
    for l in 'LR':
        c=J['lowerleg01.'+l][0]; d=P0-c; ab+=.024*np.exp(-(d[:,2]/.10)**2)*np.where(d[:,1]>-.02,1,.35)
    ab+=.008*np.exp(-((P0[:,2]-.72)/.12)**2); ab*=np.clip((1.05-P0[:,2])/.06,.25,1); ab*=np.clip((P0[:,2]-.22)/.12,.3,1)
P1,F1=fein(P0+n0*ab[:,None],F0,2); w1=gew(P1,T0,WT); 
ruhe=P1.copy(); L=LAG(Um(P1),w1); C=netz('tuch',L[-1],F1); C.shape_key_add(name='start',from_mix=False); rk=C.shape_key_add(name='ruhe',from_mix=False); rk.data.foreach_set('co',ruhe.ravel()); rk.value=0; print(was,len(P1),'Ecken')
if was=='trikot': hd=np.minimum(np.linalg.norm(P1-hk['L'],axis=1),np.linalg.norm(P1-hk['R'],axis=1)); fest=(np.clip((1.005-P1[:,2])/.03,0,1)*(w1[:,arm].sum(1)<.3))+np.clip((P1[:,2]-1.475)/.02,0,1)+np.clip((.034-hd)/.02,0,1)
else: fest=np.clip((P1[:,2]-1.0)/.025,0,1)+np.clip((.34-P1[:,2])/.04,0,1)
g=C.vertex_groups.new(name='fest'); fest=np.clip(fest,0,1)
for q in np.unique(np.round(fest,2)):
    if q>0: g.add(np.where(np.round(fest,2)==q)[0].tolist(),float(q),'REPLACE')
m=C.modifiers.new('tuch','CLOTH'); c=m.settings; c.vertex_group_mass='fest'; c.quality=6; c.mass=.22 if was=='trikot' else .35
c.tension_stiffness=c.compression_stiffness=18 if was=='trikot' else 40; c.shear_stiffness=6 if was=='trikot' else 14; c.bending_stiffness=12 if was=='trikot' else 10; c.shrink_min=-.012 if was=='trikot' else -.03; c.tension_damping=c.compression_damping=6; c.shear_damping=5; c.bending_damping=.5; c.air_damping=3; c.pin_stiffness=1
c.rest_shape_key=rk
m.collision_settings.collision_quality=2; m.collision_settings.distance_min=.004; m.collision_settings.use_self_collision=True; m.collision_settings.self_distance_min=.003; m.collision_settings.self_friction=5
ENDE=int(sys.argv[2]) if len(sys.argv)>2 else 45; m.point_cache.frame_end=ENDE; s.frame_end=ENDE; t0=time.time()
wind=bpy.data.objects.new('wind',None); bpy.context.collection.objects.link(wind)
for f in range(1,ENDE+1):
    s.frame_set(f); 
    if f%5==0: print('Bild',f,round(time.time()-t0),'s',flush=True)
e=C.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); q=np.zeros(len(e.vertices)*3); e.vertices.foreach_get('co',q); q=q.reshape(-1,3); print('weitester Weg vom Skinning',np.linalg.norm(q-L[-1],axis=1).max())

def beruhige(p,f,maxl,n=80):
    from scipy.sparse import coo_matrix
    a=np.concatenate([[(q[i],q[(i+1)%len(q)]) for i in range(len(q))] for q in f]); a=np.concatenate([a,a[:,::-1]]); A=coo_matrix((np.ones(len(a)),(a[:,0],a[:,1])),shape=(len(p),)*2).tocsr(); A.data[:]=1; g=np.asarray(A.sum(1)).reshape(-1,1); p=p.copy()
    for i in range(n):
        l=A@p/g-p; k=np.linalg.norm(l,axis=1); m=np.clip((k-maxl)/maxl*2,0,1); m=np.asarray(A@m[:,None]/g).ravel()*.5+m*.5; p+=l*(m*.6)[:,None]
        if i%20==0: print('Knitter',(k>maxl).sum())
    return p
roh=q; q=beruhige(q,F1,.0016)
np.savez(was+'.npz',roh=roh,p=q,ruhe=ruhe,w=w1,f=np.array(F1),haut=L[-1]); print('fertig',was)
