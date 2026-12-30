"""Rechter Ärmel der Ego-Sicht als echtes Tuch: gerade zugeschnitten, über den gebeugten Arm gelegt, Fahrtwind von vorn. Falten entstehen von selbst.
Netz ist ein Gitter: t = vom Bündchen (0) zur Schulter (1), a = einmal herum, Naht unten. Schreibt ego_aermel.npz im Raum der Hand"""
from orte import *
import sys, time, pickle; from szene import *; from pose import *
from scipy.interpolate import CubicSpline
E=pickle.load(open('ego_hand.pkl','rb')); ZL=E['ZL']; HZ=E['rahmen']
NT,NA=140,84; ENDE=int(sys.argv[1]) if len(sys.argv)>1 else 40
bike=lambda p:p@HZ[:3,:3].T+HZ[:3,3]
S,EL,HG=[ZL[k][:3,3] for k in('Oberarm','Unterarm','Stulpe')]; VOR=.004 # so weit reicht das Bündchen über das Handgelenk
def achse():
    """Mittellinie mit rundem Ellbogen, nach Länge abgetastet"""
    a=norm(HG-EL); o=np.array([HG+a*VOR,HG,EL+a*.075,EL,EL-norm(EL-S)*.075,S]); ab=.055; P=[]
    for q in np.linspace(0,1,40): P.append(o[0]*(1-q)+(EL+a*ab)*q)
    A,B,C=EL+a*ab,EL,EL-norm(EL-S)*ab
    for q in np.linspace(0,1,24)[1:]: P.append((1-q)**2*A+2*q*(1-q)*B+q*q*C)
    for q in np.linspace(0,1,40)[1:]: P.append(C*(1-q)+S*q)
    P=np.array(P); l=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; return P,l
P,l=achse(); LANG=l[-1]; CS=CubicSpline(l,P)
def rohr(radius,nt,na,t0=0,t1=1):
    """radius(t in m, winkel) → Ecken nt x na"""
    t=np.linspace(t0,t1,nt)*LANG; c=np.stack([np.interp(t,l,P[:,i]) for i in range(3)],1)
    from scipy.ndimage import gaussian_filter1d
    d=np.gradient(c,axis=0); d=gaussian_filter1d(d,nt*.02,axis=0); d/=np.linalg.norm(d,axis=1)[:,None]
    auf=HZ[:3,:3].T@np.array([-.30,1,-.30]) # im Rad: zur Kamera hin, damit Aufdrucke im Bild liegen
    x=auf-d*(d@auf)[:,None]; x/=np.linalg.norm(x,axis=1)[:,None]; y=np.cross(d,x); a=np.linspace(-np.pi,np.pi,na,endpoint=False); r=radius(t[:,None],a[None]); return c[:,None]+x[:,None]*(r*np.cos(a))[...,None]+y[:,None]*(r*np.sin(a))[...,None],(c,x,y,d,t,a)
st=lambda a,b,v:(lambda q:q*q*(3-2*q))(np.clip((v-a)/(b-a),0,1))
elle=VOR+np.linalg.norm(HG-EL)
# Bündchen sitzt auf dem Handschuh: dessen Umfang messen
_,(c,x,y,d,t,a)=rohr(lambda t,a:t*0+.03,40,72); H_=np.load('ego_handschuh.npz'); hp=H_['p']; bund=np.full(72,.030); q=hp-c[0]; h=q@d[0]; k=np.abs(h-.012)<.012; w=np.arctan2(q[k]@y[0],q[k]@x[0]); r=np.hypot(q[k]@y[0],q[k]@x[0])
for i,z in enumerate(a): m=np.abs((w-z+np.pi)%(2*np.pi)-np.pi)<.16; bund[i]=r[m].max() if m.any() else np.nan
bund=np.where(np.isnan(bund),np.nanmean(bund),bund); from scipy.ndimage import gaussian_filter1d; bund=gaussian_filter1d(bund,2.5,mode='wrap')+.0022; print('Bündchen',bund.min().round(4),bund.max().round(4),'Länge',LANG)
Bund=lambda A:np.interp((A+np.pi)%(2*np.pi),np.linspace(0,2*np.pi,73),np.r_[bund,bund[0]])
def arm(t,a): # Körper darunter: Unterarm mit Muskel, Ellbogenschoner, Oberarm
    q=t-VOR; r=np.interp(q,[-.03,0,.05,.13,.20,elle-VOR,.36,.46,.60],[.027,.028,.032,.040,.041,.038,.040,.044,.048]); return r+.007*np.exp(-((q-(elle-VOR))/.055)**2)*(np.cos(a-.5)>0)*np.cos(a-.5)
def tuch(t,a):
    q=t-VOR; r=np.interp(q,[-.02,.02,.06,.14,.22,.30,.40,.60],[.037,.041,.047,.054,.055,.054,.058,.066]); f=st(.030,.055,t); return Bund(a)*(1-f)+r*f
leer(); s=bpy.context.scene; B=lambda p:bike(p.reshape(-1,3))[:,[0,2,1]]
def gitter(nt,na): i=np.arange(nt*na).reshape(nt,na); j=np.roll(i,-1,1); return np.stack([i[:-1],j[:-1],j[1:],i[1:]],-1).reshape(-1,4)
def netz(n,p,f): me=bpy.data.meshes.new(n); me.from_pydata(p.tolist(),[],f.tolist()); me.update(); o=bpy.data.objects.new(n,me); bpy.context.collection.objects.link(o); return o
K,_=rohr(arm,90,48,.0,1); k=netz('arm',B(K),gitter(90,48)[:,::-1]); k.modifiers.new('c','COLLISION'); k.collision.thickness_outer=.003; k.collision.thickness_inner=.03; k.collision.cloth_friction=6
V,(c,x,y,d,t,a)=rohr(tuch,NT,NA); F=gitter(NT,NA)
# Zuschnitt: gerades Rohr, länger als der Arm. Der Überschuss legt sich in Falten
RR=np.broadcast_to(tuch(t[:,None],a[None]),(NT,NA)); mehr=1.31; g=np.stack([RR*np.cos(a),RR*np.sin(a),np.broadcast_to((t*mehr)[:,None],(NT,NA))],-1)
C=netz('tuch',B(V),F); C.shape_key_add(name='start',from_mix=False); rk=C.shape_key_add(name='ruhe',from_mix=False); rk.data.foreach_set('co',g.reshape(-1,3).ravel()); rk.value=0
fest=np.maximum(st(.030,.018,t),st(LANG-.03,LANG-.004,t)); gr=C.vertex_groups.new(name='fest')
for i in range(NT):
    if fest[i]>0: gr.add(list(range(i*NA,(i+1)*NA)),float(fest[i]),'REPLACE')
m=C.modifiers.new('tuch','CLOTH'); q=m.settings; q.vertex_group_mass='fest'; q.quality=5; q.mass=.16; q.tension_stiffness=q.compression_stiffness=16; q.shear_stiffness=7; q.bending_stiffness=.12; q.tension_damping=q.compression_damping=6; q.bending_damping=.6; q.air_damping=1.2; q.rest_shape_key=rk
m.collision_settings.collision_quality=2; m.collision_settings.distance_min=.003; m.collision_settings.use_self_collision=False; m.collision_settings.self_distance_min=.0025
w=bpy.data.objects.new('wind',None); bpy.context.collection.objects.link(w); w.rotation_euler=(math.radians(100),0,0); w.location=(.4,2,1.2); bpy.context.view_layer.objects.active=w; w.select_set(True); bpy.ops.object.forcefield_toggle() if w.field is None or w.field.type=='NONE' else None; w.field.type='WIND'; w.field.strength=1.6; w.field.noise=1.2; w.field.flow=.4
m.point_cache.frame_end=ENDE; s.frame_end=ENDE; t0=time.time()
for f in range(1,ENDE+1):
    s.frame_set(f)
    if f%5==0: print('Bild',f,round(time.time()-t0),'s',flush=True)
e=C.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); q=np.zeros(len(e.vertices)*3); e.vertices.foreach_get('co',q); q=q.reshape(-1,3)[:,[0,2,1]]; iHZ=np.linalg.inv(HZ); q=q@iHZ[:3,:3].T+iHZ[:3,3]
rest=gaussian_filter1d(gaussian_filter1d((q-V.reshape(-1,3)).reshape(NT,NA,3),1.1,axis=0),1.0,axis=1,mode='wrap'); q=(V.reshape(NT,NA,3)+rest).reshape(-1,3) # das Karo der Maschen glätten, die Falten bleiben
# Große Falten dazu: gestaucht in der Armbeuge, Zug schräg über den Unterarm, gerafft vor dem Bündchen
from farbe import falten
A2,T2=np.meshgrid(a,t); q3=np.stack([np.cos(A2)*.05,0*A2,np.sin(A2)*.05],-1).reshape(-1,3); f_=lambda w,lang,schraeg,saat:gaussian_filter1d(falten(T2.ravel(),q3,w,lang,schraeg,saat).reshape(NT,NA),.8,axis=1,mode='wrap')
innen=norm(norm(S-EL)+norm(HG-EL)); ne=np.argmin(np.abs(t-elle)); zu=(np.cos(A2)*(x[ne]@innen)+np.sin(A2)*(y[ne]@innen)); beuge=np.exp(-((T2-elle)/.075)**2)
hoehe=f_(.030,.15,.30,3)*(.0026+.0095*beuge*(.45+.55*zu))+f_(.055,.11,-.75,11)*.0055*st(.08,.16,T2)+f_(.024,.07,.25,19)*.0046*st(.17,.07,T2)
hoehe*=st(.036,.060,T2)*st(LANG,LANG-.05,T2); aus=np.cos(A2)[...,None]*x[:,None]+np.sin(A2)[...,None]*y[:,None]; q=(q.reshape(NT,NA,3)+aus*hoehe[...,None]).reshape(-1,3); print('Faltenhöhe',hoehe.min(),hoehe.max())
np.savez('ego_aermel.npz',p=q.reshape(NT,NA,3),glatt=V,t=t,a=a,mitte=c,x=x,y=y,d=d,elle=elle,lang=LANG,radius=RR); print('Ärmel fertig, Weg',np.linalg.norm(q-V.reshape(-1,3),axis=1).max())
