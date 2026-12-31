"""Stiefel, Handschuh-Aufbau, Nackenstütze und Brille als Abstandsfelder: harte Teile mit echten Kanten, Fugen und Schnallen"""
from orte import *
import numpy as np, sys
from skimage.measure import marching_cubes
def lang(v): return np.sqrt((v*v).sum(-1))
def kasten(p,m,h,r=.004,R=None):
    q=p-np.array(m,np.float32); 
    if R is not None: q=q@np.array(R,np.float32)
    q=np.abs(q)-(np.array(h,np.float32)-r); return lang(np.maximum(q,0))+np.minimum(q.max(-1),0)-r
def kapsel(p,a,b,ra,rb):
    a=np.array(a,np.float32); b=np.array(b,np.float32); ab=b-a; t=np.clip(((p-a)@ab)/(ab@ab),0,1)[...,None]; return lang(p-a-ab*t)-(ra+(rb-ra)*t[...,0])
def ell(p,m,r): q=(p-np.array(m,np.float32)); r=np.array(r,np.float32); k=lang(q/r); l=lang(q/(r*r)); return k*(k-1)/np.maximum(l,1e-6)
def sum_(a,b,k): h=np.clip(.5+.5*(b-a)/k,0,1); return b+(a-b)*h-k*h*(1-h)
def ab_(a,b,k): return -sum_(-a,b,k) # a ohne b, weich
def schnitt(a,b,k=.002): return -sum_(-a,-b,k)
def gitter(lo,hi,h):
    ax=[np.arange(l,u,h,dtype=np.float32) for l,u in zip(lo,hi)]; return np.stack(np.meshgrid(*ax,indexing='ij'),-1)
def netz(d,lo,h):
    v,f,n,_=marching_cubes(d,0,spacing=(h,)*3); return v+np.array(lo),f[:,::-1]
def ring(p,ringe,eckig=2.3):
    """Rohr entlang y aus Querschnitten (y, rx, rz, versatz z): ungefährer Abstand"""
    r=np.array(ringe,np.float32); y=p[...,1]; a=np.interp(y,r[:,0],r[:,1]); b=np.interp(y,r[:,0],r[:,2]); c=np.interp(y,r[:,0],r[:,3]); u=np.abs(p[...,0])/a; w=np.abs(p[...,2]-c)/b
    k=(u**eckig+w**eckig)**(1/eckig); d=(k-1)*np.minimum(a,b); return np.maximum(d,np.maximum(r[0,0]-y,y-r[-1,0]))
def weich(r,n=60):
    from scipy.interpolate import PchipInterpolator as Pc
    r=np.array(r,float); y=np.linspace(r[0,0],r[-1,0],n); return np.stack([y]+[Pc(r[:,0],r[:,i])(y) for i in(1,2,3)],1)
def dreh_x(g): a=np.radians(g); return np.array([[1,0,0],[0,np.cos(a),-np.sin(a)],[0,np.sin(a),np.cos(a)]])
# Stiefel in Fußachsen: Knöchel = 0, y hoch, z vorn, x > 0 außen (rechter Fuß). Der Schaft steht um „vor“ Grad nach vorn geneigt, wie in der Fahrhaltung
SOHLE=-.098
def stiefel(vor,h=.0024,huelle=False):
    lo,hi=np.array([-.085,-.108,-.115]),np.array([.095,.345,.215]); 
    if vor>0: hi[2]=max(hi[2],.12+.33*np.sin(np.radians(vor)))
    p=gitter(lo,hi,h); teile={}
    R=dreh_x(vor); q=p@R.astype(np.float32) # q = Schaftachsen (y entlang Unterschenkel)
    schaft=weich([(-.03,.044,.058,-.006),(.03,.043,.056,-.004),(.09,.047,.060,-.008),(.16,.056,.070,-.013),(.23,.062,.076,-.015),(.30,.064,.077,-.012),(.335,.065,.077,-.011)])
    d=ring(q,schaft,2.4)-.004
    # Fuß: Ferse, Mittelfuß, Zehenkappe
    zk=[(-.080,.028,.034,-.052),(-.060,.036,.046,-.046),(-.02,.040,.056,-.038),(.04,.041,.052,-.043),(.09,.045,.040,-.056),(.135,.047,.032,-.064),(.170,.041,.026,-.069),(.190,.028,.020,-.073)]
    f=p[...,[0,2,1]]; fu=ring(f,weich(zk),2.6)-.004; fu=sum_(np.maximum(fu,p[...,2]-.150),np.maximum(ell(p,[0,-.068,.140],[.0505,.043,.066]),SOHLE+.010-p[...,1]),.012); d=sum_(d,fu,.028)
    innen=d.copy()
    # Faltenbalg über dem Spann und hinten an der Ferse
    balg=np.exp(-((q[...,1]-.035)/.030)**2); d=d+balg*.0022*np.sin(q[...,1]*520)*np.clip(np.abs(q[...,2]+.005)*40,0,1)
    teile['leder']=d
    kr=d-.0  # Grundfläche, auf der alles aufsitzt
    def platte(maske,dick,k=.0022): return schnitt(kr-dick,maske,k)
    # Schienbeinschale vorn in zwei Stufen, mit Rippen
    sx=np.abs(q[...,0]); sch=np.maximum.reduce([.018-q[...,2]+sx*.55-.012,np.abs(q[...,1]-.205)-.112,sx-.046]); s1=platte(sch,.0085); rip=np.abs((q[...,1]-.205+.02*(sx/.04)**2)%.036-.018)-.0045; s1=ab_(s1,schnitt(-(kr-.0060),np.maximum(rip,np.maximum(sx-.026,np.abs(q[...,1]-.215)-.07)),.001),.0015); teile['schale']=s1
    # Wadenschale hinten und Innenseite glatt (Gummi zum Motorrad)
    wa=np.maximum.reduce([q[...,2]+.028+sx*.30,np.abs(q[...,1]-.215)-.080]); teile['wade']=platte(wa,.0055)
    inn=np.maximum.reduce([q[...,0]+.026,np.abs(q[...,1]-.185)-.115,np.abs(q[...,2]+.004)-.036]); teile['gummi']=platte(inn,.0042)
    # Knöchelscharnier außen und innen
    kn=np.minimum(kapsel(p,[.03,.004,-.012],[.075,.004,-.012],.021,.021),kapsel(p,[-.03,.004,-.012],[-.075,.004,-.012],.019,.019)); teile['schale']=sum_(teile['schale'],platte(kn,.0072),.002)
    steg=np.maximum(np.abs((q[...,2]+.018)-(q[...,1]-.03)*.10)-.011,np.maximum(np.abs(q[...,1]-.055)-.055,.02-sx)); teile['schale']=sum_(teile['schale'],platte(steg,.0060),.002)
    # Zehenkappe, Ferse, Schalthebelpolster
    ze=np.maximum(.128-p[...,2]-.10*np.maximum(0,-.05-p[...,1]),p[...,1]+.0); teile['kappe']=platte(ze,.0050); fe=np.maximum(p[...,2]+.052,p[...,1]-.012); teile['kappe']=sum_(teile['kappe'],platte(fe,.0050),.001)
    # Sohle mit Rand und Profil
    um=ring(f,weich([(-.092,.030,.03,-.09),(-.07,.043,.03,-.09),(0,.044,.03,-.09),(.07,.049,.03,-.09),(.13,.0545,.03,-.09),(.165,.050,.03,-.09),(.190,.040,.03,-.09),(.206,.024,.03,-.09)]),12); so=np.maximum(um,np.abs(p[...,1]-(SOHLE+.012))-.012); prof=np.maximum(np.abs((p[...,2])%.016-.008)-.003,p[...,1]-(SOHLE+.006)); prof=np.maximum(prof,-(np.abs(p[...,0])-.030)*0-1); teile['sohle']=ab_(so,np.maximum(prof,np.abs(p[...,2]-.03)*0+np.where((p[...,2]>-.02)&(p[...,2]<.045),1,-1)),.001)
    # vier Schnallen außen: Riemen läuft um die Vorderseite, Hebel und Bügel liegen auf
    rie=None; sn=None
    for y,b,z0 in ((.105,.0095,.0),(.170,.0095,-.002),(.235,.0095,-.004)):
        m=np.maximum(np.abs(q[...,1]-y-.10*(q[...,2]+.0))-b,-q[...,0]+(-.030)); m=np.maximum(m,-(q[...,2]+.050)); r=platte(m,.0112,.0012); rie=r if rie is None else np.minimum(rie,r)
        ox=np.interp(y,schaft[:,0],schaft[:,1])+.0155; k=kasten(q,[ox+.001,y+.001,.006],[.0050,.0125,.021],.0028); k=ab_(k,kasten(q,[ox+.005,y,.010],[.0025,.0065,.011],.001),.0008); bu=np.minimum(kapsel(q,[ox+.003,y-.007,-.016],[ox+.001,y-.007,-.036],.0022,.0022),kapsel(q,[ox+.003,y+.007,-.016],[ox+.001,y+.007,-.036],.0022,.0022)); k=np.minimum(k,bu); sn=k if sn is None else np.minimum(sn,k)
    m=np.maximum(np.abs((p[...,2]-.062)+(p[...,1]+.05)*.35)-.0095,np.maximum(-(p[...,1]+.083),np.maximum(p[...,1]-.0,-p[...,2]+.02))); r=platte(m,.0095,.0012); rie=np.minimum(rie,r); k=kasten(p,[.0505,-.052,.064],[.0055,.019,.0125],.0028); sn=np.minimum(sn,k)
    teile['riemen']=rie; teile['schnalle']=sn
    # Oberrand mit Polster
    teile['bund']=np.maximum(ring(q,weich([(.318,.0665,.0785,-.011),(.330,.070,.082,-.011),(.342,.068,.080,-.011),(.352,.062,.074,-.011)]),2.4),-(q[...,1]-.318))
    if huelle: return netz(np.minimum.reduce(list(teile.values())),lo,h)
    return {k:netz(x,lo,h) for k,x in teile.items()}
if __name__=='__main__':
    import time; t=time.time(); T=stiefel(float(sys.argv[1]) if len(sys.argv)>1 else 20); print({k:len(f) for k,(v,f) in T.items()},time.time()-t)
    np.savez('stiefel.npz',**{k+'_v':v for k,(v,f) in T.items()},**{k+'_f':f for k,(v,f) in T.items()})
