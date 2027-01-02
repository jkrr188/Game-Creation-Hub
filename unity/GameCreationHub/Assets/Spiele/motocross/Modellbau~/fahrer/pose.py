"""Bringt den Grundkörper in die Fahrhaltung, die Fahrer.cs ausrechnet (posen.json). Dual-Quaternionen, damit Gelenke nicht einknicken"""
import numpy as np, json
from mensch import *
from orte import BAU,POSEN
def norm(v): return v/np.linalg.norm(v)
def frame(o,y,z):
    y=norm(y); z=norm(z-y*(z@y)); x=np.cross(y,z); M=np.eye(4); M[:3,0]=x; M[:3,1]=y; M[:3,2]=z; M[:3,3]=o; return M
S=np.array([[1,0,0,0],[0,0,1,0],[0,1,0,0],[0,0,0,1.]]) # Unity <-> Blender (y und z getauscht)
def qmat(q):
    x,y,z,w=q; return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def lies(name, relativ='Körper'):
    """Knochen einer Lage als 4x4 in Unity-Achsen, bezogen auf den Körper des Motorrads. „bau“ = Haltung, in der das Netz entsteht (aus fahrer.glb gelesen, Fahrer.cs hat seine Grundhaltung danach geändert)"""
    p=json.load(open(BAU)) if name=='bau' else json.load(open(POSEN))[name]; r={}
    for k,v in p.items(): M=np.eye(4); M[:3,:3]=qmat(v[3:7]); M[:3,3]=v[:3]; r[k]=M
    if relativ:
        i=np.linalg.inv(r[relativ]); r={k:i@M for k,M in r.items()}
    return r
# Rechnen in „Unity-Achsen“: x rechts, y hoch, z vorn. Rechtshändige Rahmen gibt es dort nicht: x = y × z gilt linkshändig wie in Unity
def lframe(o,y,z):
    y=norm(y); z=norm(z-y*(z@y)); x=np.cross(y,z); M=np.eye(4); M[:3,0]=x; M[:3,1]=y; M[:3,2]=z; M[:3,3]=o; return M

FINGER=['2','3','4','5']
def koerper(lage='ruhe', schritte=(1,), hoehe=1.77):
    """gibt Ecken in Ruhe, Liste der Ecken je Schritt (Blender-Achsen, bezogen auf das Motorrad), Flächen, Gruppen, Gewichte (n x k), Knochennamen, Rahmen in Ruhe und Lage"""
    v,fl,gr=lade(ZIELE,hoehe); J=skelett(v); W0=gewichte()
    U=v[:,[0,2,1]]; J={k:(a[[0,2,1]],b[[0,2,1]],p) for k,(a,b,p) in J.items()}
    P=lies(lage); R={}; ELT={}
    O=np.array([0,.955,.0])
    def setz(n,M,e): R[n]=M; ELT[n]=e
    E=np.eye(4)
    def bei(o): M=E.copy(); M[:3,3]=o; return M
    LENDE=P['Torso'][:3,3]; 
    setz('Becken',bei(O),None); setz('Torso',bei(O+[0,.085,-.015]),'Becken'); setz('Brust',bei(O+[0,.250,-.020]),'Torso'); setz('Kopf',bei(O+[0,.535,.035]),'Brust')
    Z={k:P[k].copy() for k in ['Becken','Torso','Brust','Kopf']}
    for s,mh,l in ((-1,'L',' links'),(1,'R',' rechts')):
        sh=J['upperarm01.'+mh][0]; el=J['lowerarm01.'+mh][0]; ha=J['wrist.'+mh][0]; kn=J['finger3-1.'+mh][0]
        pol=el-(sh+ha)/2; setz('Oberarm'+l,lframe(sh,el-sh,pol),'Brust'); setz('Unterarm'+l,lframe(el,ha-el,pol),'Oberarm'+l)
        quer=J['finger5-1.'+mh][0]-J['finger2-1.'+mh][0]; vor=norm(kn-ha); rauf=norm(np.cross(vor,quer*s)); 
        if rauf@np.array([-0.0,1,0])<0 : rauf=-rauf
        H=lframe(ha-rauf*.030+vor*.085,rauf,vor); hu=H.copy(); hu[:3,3]=ha; setz('Stulpe'+l,hu,'Unterarm'+l); setz('Hand'+l,H,'Stulpe'+l)
        for k in ['Oberarm','Unterarm','Hand','Stulpe']: Z[k+l]=P[k+l].copy()
        for f in '12345':
            for g in '123':
                h,t,_=J[f'finger{f}-{g}.{mh}']; setz(f'F{f}{g}'+l,lframe(h,rauf if f!='1' else np.cross(t-h,quer),t-h),f'F{f}{int(g)-1}'+l if g!='1' else 'Hand'+l)
        hz=Z['Hand'+l]
        def dreh(M,g): a=np.radians(g); X=np.eye(4); X[1:3,1:3]=[[np.cos(a),-np.sin(a)],[np.sin(a),np.cos(a)]]; return M@X
        for f,wk in (('2',(-17,24,34)),('3',(50,72,50)),('4',(52,74,50)),('5',(54,70,46))):
            e=np.linalg.inv(R['Hand'+l])
            for g in '123':
                n=f'F{f}{g}'+l; loc=np.linalg.inv(R[ELT[n]])@R[n]; 
                # gerade ausrichten, dann beugen: Fingerrichtung in der Ebene der Hand
                if g=='1': o=(e@R[n])[:3,3]; loc=np.eye(4); loc[:3,3]=[o[0]*.94,o[1]+.003,o[2]]; Z[n]=dreh(hz@loc,wk[0])
                else:
                    L=np.linalg.norm(R[n][:3,3]-R[ELT[n]][:3,3]); loc=np.eye(4); loc[2,3]=L; Z[n]=dreh(Z[ELT[n]]@loc,wk[int(g)-1])
        weg=[np.array(p) for p in ((.024,.012,-.058),(.050,-.016,-.030),(.050,-.034,.006),(.034,-.030,.032))]
        for i,g in enumerate('123'):
            n=f'F1{g}'+l; a=weg[i]*[-s,1,1]; b=weg[i+1]*[-s,1,1]; M=lframe(a,np.array([-s*.9,.5,-.2]) if i<2 else np.array([-s*.6,-.9,0.]),b-a); Z[n]=hz@M
        hu=J['upperleg01.'+mh][0]; kn=J['lowerleg01.'+mh][0]; an=J['foot.'+mh][0]; hu=hu+np.array([0,0,0.]); vz=np.array([0,0,1.])
        setz('Oberschenkel'+l,lframe(hu,kn-hu,vz),'Becken'); setz('Unterschenkel'+l,lframe(kn,an-kn,vz),'Oberschenkel'+l)
        z=J['toe3-1.'+mh][0]-an; z[1]=0; setz('Fuß'+l,lframe(an,np.array([0,1.,0]),z),'Unterschenkel'+l)
        for k in ['Oberschenkel','Unterschenkel','Fuß']: Z[k+l]=P[k+l].copy()
    # Gewichte zusammenfassen
    N=list(R); idx={n:i for i,n in enumerate(N)}; W=np.zeros((len(v),len(N)))
    for b,l in W0.items():
        s=' links' if b.endswith('.L') else ' rechts'; n=b.split('.')[0]; ziel=None
        if n in('root','pelvis','spine05'): ziel=[('Becken',1)]
        elif n in('spine04','spine03'): ziel=[('Torso',1)]
        elif n in('spine02','spine01','clavicle','breast'): ziel=[('Brust',1)]
        elif n=='shoulder01': ziel=[('Brust',.35),('Oberarm'+s,.65)]
        elif n.startswith('upperarm'): ziel=[('Oberarm'+s,1)]
        elif n=='lowerarm01': ziel=[('Unterarm'+s,1)]
        elif n=='lowerarm02': ziel=[('Unterarm'+s,.5),('Stulpe'+s,.5)]
        elif n=='wrist': ziel=[('Hand'+s,1)]
        elif n.startswith('metacarpal'): ziel=[('Hand'+s,1)]
        elif n.startswith('finger'): ziel=[('F'+n[6]+n[8]+s,1)]
        elif n=='upperleg01': ziel=[('Oberschenkel'+s,.75),('Becken',.25)]
        elif n=='upperleg02': ziel=[('Oberschenkel'+s,1)]
        elif n.startswith('lowerleg'): ziel=[('Unterschenkel'+s,1)]
        elif n.startswith('foot') or n.startswith('toe'): ziel=[('Fuß'+s,1)]
        else: ziel=[('Kopf',1)]
        for i,w in l:
            for z,k in ziel: W[i,idx[z]]+=w*k
    W/=np.maximum(1e-9,W.sum(1,keepdims=True))
    # Zwischenlagen: jedes Gelenk dreht sich gegenüber seinem Elternteil
    from scipy.spatial.transform import Rotation as Ro, Slerp
    def ortho(M): A=M.copy(); A[:3,:3]=np.linalg.qr(M[:3,:3])[0]*np.sign(np.diag(np.linalg.qr(M[:3,:3])[1])); return A
    aus=[]; 
    for t in schritte:
        G={}
        for n in N:
            e=ELT[n]; a=ortho(R[n]); z=ortho(Z[n])
            if e: a=np.linalg.inv(ortho(R[e]))@a; z=np.linalg.inv(ortho(Z[e]))@z
            q=Slerp([0,1],Ro.from_matrix([a[:3,:3],z[:3,:3]]))(t).as_matrix(); M=np.eye(4); M[:3,:3]=q; M[:3,3]=a[:3,3]*(1-t)+z[:3,3]*t; G[n]=G[e]@M if e else M
        aus.append(haut(U,W,[G[n]@np.linalg.inv(ortho(R[n])) for n in N])[:,[0,2,1]])
    return v,aus,fl,gr,W,N,R,Z
def haut(U,W,Ms):
    """Dual-Quaternionen-Skinning"""
    from scipy.spatial.transform import Rotation as Ro
    q=np.array([Ro.from_matrix(M[:3,:3]).as_quat() for M in Ms]); t=np.array([M[:3,3] for M in Ms]); q*=np.sign((q@q[0]))[:,None]+1e-12*0
    def mul(a,b): x,y,z,w=a.T; X,Y,Z,Q=b.T; return np.stack([w*X+x*Q+y*Z-z*Y,w*Y+y*Q+z*X-x*Z,w*Z+z*Q+x*Y-y*X,w*Q-x*X-y*Y-z*Z],1)
    d=.5*mul(np.concatenate([t,np.zeros((len(t),1))],1),q)
    # Vorzeichen je Punkt nach dem stärksten Knochen
    st=W.argmax(1); vz=np.sign((q[st]@q.T)); vz[vz==0]=1; WW=W*vz
    Q=WW@q; D=WW@d; l=np.linalg.norm(Q,axis=1,keepdims=True); Q/=l; D/=l; D-=Q*(Q*D).sum(1,keepdims=True)
    k=Q*[-1,-1,-1,1]; T=2*mul(D,k)[:,:3]; return Ro.from_quat(Q).apply(U)+T
