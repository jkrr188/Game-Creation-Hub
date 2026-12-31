"""Bemalen: Schnittmuster, Nähte, Aufdrucke, Schmutz. Blau und Ocker sind Platzhalter, das Spiel färbt sie je Bike und Gegner um (MotocrossFuhrpark.Kleidung)"""
from orte import *
import numpy as np, pickle, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from scipy.ndimage import distance_transform_edt, gaussian_filter
B=pickle.load(open('back.pkl','rb')); K=B['K']; voll,pp,nn,mm,tt,bb,teil,hn,hao,hid,R=[B[k] for k in('voll','pp','nn','mm','tt','bb','teil','hn','hao','hid','R')]; NAMEN=B['NAMEN']
def ruhige_vorlage():
    """Malort von Trikot und Hose aus dem groben Netz, über die Nachbarn geglättet: Im gefalteten Tuch springt er, dann fransen Streifen und Felder aus"""
    from scipy.sparse import coo_matrix
    E,F,ti=B['E'],B['F'],B['tri'][voll]; _,e=np.unique(E['p'].round(5),axis=0,return_inverse=True); e=e.ravel(); n=e.max()+1; k=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); k=np.concatenate([k,k[:,::-1]])
    A=coo_matrix((np.ones(len(k)),(e[k[:,0]],e[k[:,1]])),shape=(n,n)).tocsr(); A.data[:]=1; g=np.maximum(1,np.asarray(A.sum(1)).ravel())[:,None]; z=np.maximum(1,np.bincount(e))[:,None]; q=np.stack([np.bincount(e,E['m'][:,i]) for i in range(3)],1)/z
    rand=np.zeros(n,bool); u,c=np.unique(np.sort(e[np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]])],1),axis=0,return_counts=True); rand[u[c==1].ravel()]=True
    # Malort: die Fahrhaltung mit weich verlaufenden Gewichten zurück in die Ruhelage gerechnet. So hängt er nur vom Ort ab und nicht davon, wie sich die Maschen im Tuch zusammenschieben
    G_=np.stack([np.bincount(e,E['w'][:,i]) for i in range(E['w'].shape[1])],1)/z; P_=np.stack([np.bincount(e,E['p'][:,i]) for i in range(3)],1)/z
    for i in range(40): G_=.4*G_+.6*(A@G_/g)
    G_/=G_.sum(1,keepdims=True); h_=np.c_[P_,np.ones(n)]; t_=B['RIG']; q=np.zeros((n,3))
    for i,b_ in enumerate(t_):
        if b_ in R and b_ in B['Z']: M_=R[b_]@np.linalg.inv(B['Z'][b_]); q+=G_[:,i:i+1]*(h_@M_.T)[:,:3]
    fehlt=[b_ for i,b_ in enumerate(t_) if not(b_ in R and b_ in B['Z'])]; print('ohne Ruhelage',fehlt)
    q=q[e]; a,b,c=[E['p'][F[ti][:,i]] for i in range(3)]; u,v,w=b-a,c-a,pp-a; uu,uv,vv,wu,wv=[(x*y).sum(1) for x,y in((u,u),(u,v),(v,v),(w,u),(w,v))]; t=np.maximum(uu*vv-uv*uv,1e-18); s_=(vv*wu-uv*wv)/t; r=(uu*wv-uv*wu)/t; r=np.clip(r,-.1,1.1); s_=np.clip(s_,-.1,1.1)
    b3=np.stack([1-s_-r,s_,r],1); aw=G_[:,[i for i,b_ in enumerate(t_) if b_.split(' ')[0] in('Oberarm','Unterarm','Stulpe','Hand','Finger')]].sum(1)[e]; globals()['ARMANTEIL']=(aw[F[ti]]*b3).sum(1) # wo der Ärmel anfängt, sagt der Anteil der Armknochen
    x=(q[F[ti]]*b3[...,None]).sum(1); k=np.isin(teil,[NAMEN.index('trikot'),NAMEN.index('hose')]); return np.where(k[:,None],x,mm)
mm=ruhige_vorlage()
_t=teil==NAMEN.index('trikot'); hn=np.where(_t[:,None],hn+nn*.55*np.clip((.24-np.abs(mm[:,:1]))/.05,0,1),hn); hn/=np.linalg.norm(hn,axis=1,keepdims=True) # Rumpf ruhiger: Beulen des Tuchs halb so stark
BLAU,OCKER,HELL,DUNKEL=[np.array(c)/255 for c in((20,60,136),(228,164,32),(212,210,202),(25,27,32))]
GRAU=np.array([58,61,68])/255; ERDE=np.array([104,76,52])/255; STAUB=np.array([128,102,74])/255
AUS=sys.argv[1] if len(sys.argv)>1 else '.'; FELD=SPIEL+'Laufzeit/Feld.cs'
def st(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
_r=np.random.default_rng(5); _V=_r.random((48,48,48)).astype(np.float32)
def rausch(p,weit,okt=3):
    s=0;g=0;k=1.;q=p/weit
    for _ in range(okt):
        i=np.floor(q).astype(int); f=q-i; f=f*f*(3-2*f); r=0
        for a in(0,1):
            for b in(0,1):
                for c in(0,1): r=r+_V[(i[...,0]+a)%48,(i[...,1]+b)%48,(i[...,2]+c)%48]*(f[...,0] if a else 1-f[...,0])*(f[...,1] if b else 1-f[...,1])*(f[...,2] if c else 1-f[...,2])
        s+=r*k; g+=k; k*=.5; q=q*2.03+7.1
    return s/g
def schrift(text,h=220,name='/usr/share/fonts/opentype/inter/InterDisplay-BoldItalic.otf'):
    f=ImageFont.truetype(name,h); b=f.getbbox(text); i=Image.new('L',(b[2]-b[0]+40,b[3]-b[1]+40),0); ImageDraw.Draw(i).text((20-b[0],20-b[1]),text,font=f,fill=255); return np.asarray(i).astype(np.float32)/255
def druck(bild,u,v,mu,mv,breite,hoehe=None):
    """Deckung eines Schriftbilds an (u nach rechts, v nach oben), Mitte und Breite in Metern"""
    h,w=bild.shape; hoehe=hoehe or breite*h/w; x=((u-mu)/breite+.5)*w; y=(.5-(v-mv)/hoehe)*h; m=(x>0)&(x<w-1)&(y>0)&(y<h-1); o=np.zeros_like(u,dtype=np.float32); xi,yi=x[m].astype(int),y[m].astype(int); fx,fy=x[m]-xi,y[m]-yi
    o[m]=(bild[yi,xi]*(1-fx)+bild[yi,xi+1]*fx)*(1-fy)+(bild[yi+1,xi]*(1-fx)+bild[yi+1,xi+1]*fx)*fy; return o
def glaette_muster(feld,teile_,sigma):
    """Schnittmuster-Lage je Insel weich ziehen: Die Lage springt im Zentimeterabstand der Tuchecken, davon wurden Streifen zackig. Der Rand wird mit der Steigung ausgeglichen"""
    from scipy.ndimage import label, find_objects
    L,n=label(voll); bild_=np.zeros((K,K,3),np.float32); bild_[voll]=feld; m=np.zeros((K,K),bool); m[voll]=np.isin(teil,[NAMEN.index(k) for k in teile_]); aus=bild_.copy()
    for i,o in enumerate(find_objects(L)):
        q=(L[o]==i+1)&m[o]; 
        if q.sum()<400: continue
        g=q.astype(np.float32); Y,X=np.mgrid[0:g.shape[0],0:g.shape[1]].astype(np.float32); w=np.maximum(gaussian_filter(g,sigma,mode='constant'),1e-4); B_=lambda a:gaussian_filter(a*g,sigma,mode='constant')/w; mx,my,xx,yy,xy=B_(X),B_(Y),B_(X*X),B_(Y*Y),B_(X*Y); vx,vy,c=xx-mx*mx+.05,yy-my*my+.05,xy-mx*my; det=vx*vy-c*c
        for k in range(3): # örtlich eine Ebene anpassen, damit am Rand nichts nach innen wandert
            a=bild_[o][...,k]; ma=B_(a); cx,cy=B_(a*X)-ma*mx,B_(a*Y)-ma*my; sx,sy=(cx*vy-cy*c)/det,(cy*vx-cx*c)/det; e=ma+sx*(X-mx)+sy*(Y-my); aus[o][...,k][q]=e[q]
    return aus[voll]
mm=glaette_muster(mm,('handschuh',),3); mm=glaette_muster(mm,('hose','trikot'),9)
def falten(t,q,w,lang,schraeg,saat):
    """Stofffalten quer zum Ärmel in Metern: t = längs, q = quer. Grate laufen schräg herum, verzweigen und brechen ab"""
    warp=(rausch(np.stack([t,q[:,0],q[:,2]],1)+saat,.07,2)-.5)*.05; p=np.stack([(t+warp+schraeg*q[:,0]+.35*schraeg*q[:,2])/w,q[:,0]/lang,q[:,2]/lang+saat],1); a=rausch(p,1.,2); g=1-np.abs(2*np.clip((a-.25)/.5,0,1)-1); return g*g*(3-2*g)-.35
NAHT_STARK=.45 # Deckung des Fadens
SOHLE=.105 # Höhe des Knöchels über der Sohle in Metern
NUMMER_Y,NUMMER_HOCH=1.243,.190 # Rückennummer in Metern: Mitte und Höhe, frei unter dem Kragen
def grau(c,anteile): c=np.array(c); return np.array([0,0,c.mean()*.30]) if anteile else c # im Muster sind die drei Zahlen Haupt/Akzent/hell, ein Lederbraun würde dort fleckig bunt
def male(nummer='7',blau=None,ocker=None,schnitt=0,anteile=False):
    """schnitt 0 = Rennen, 1 = Retro, 2 = Karo. anteile: statt Farben die Anteile Hauptfarbe/Akzent/hell (Rest dunkel) für Laufzeit/Kleidung.cs"""
    HELL,DUNKEL,GRAU=[globals()[k] for k in('HELL','DUNKEL','GRAU')]
    if anteile: blau,ocker,HELL,DUNKEL,GRAU=np.array([1.,0,0]),np.array([0,1.,0]),np.array([0,0,1.]),np.zeros(3),np.array([0,0,.12])
    BLAU=globals()['BLAU'] if blau is None else blau; OCKER=globals()['OCKER'] if ocker is None else ocker; weiss=BLAU.min()>.6; ZAHL,RAND=(DUNKEL,HELL) if weiss else (HELL,DUNKEL) # heller Stoff: dunkle Schrift
    n=len(pp); C=np.zeros((n,3)); G=np.full(n,.3); M=np.zeros(n); H=np.zeros(n); S=np.zeros(n) # Farbe, Glätte, Metall, Höhe in Metern, Schlamm
    TON=np.ones(n); NAHT=np.array([0,0,.95]) if anteile else np.array([.75,.75,.78]) # TON = Helligkeit unabhängig von der Farbe: Fugen und Nähte sieht man so auch auf dunklem Stoff
    x,y,z=mm.T; NN=nn; fein=rausch(mm,.012,2); grob=rausch(mm,.09,3)
    def leg(m,c,a=1): a=(np.asarray(a)*np.ones(m.sum()) if np.ndim(a)==0 else a[m] if len(a)==n else a)[:,None]; C[m]=C[m]*(1-a)+c*a
    def naht(m,d,doppelt=True,laengs=None):
        """d = Abstand zur Naht in Metern"""
        d=np.where(m,d,1); H[:]-=.0014*np.exp(-(d/.0017)**2); TON[:]*=1-.62*np.exp(-(d/.0019)**2); q=laengs if laengs is not None else (x+y*1.3+z*.7); s=(np.sin(q*2*np.pi/.0042)>-.35)
        for o in((.0042,-.0042) if doppelt else (.0042,)): a=np.exp(-((d-o)/.0007)**2)*s; H[:]+=.0004*a; C[:]=C*(1-NAHT_STARK*a[:,None])+NAHT_STARK*a[:,None]*NAHT
    # ---- Trikot ----
    m=teil==NAMEN.index('trikot'); C[m]=BLAU; G[m]=.15; arm=np.zeros(n,bool); tl=np.zeros(n); quer=np.zeros((n,3))
    for l,s in((' links',-1),(' rechts',1)):
        O,U_,H_=R['Oberarm'+l],R['Unterarm'+l],R['Hand'+l]; La=np.linalg.norm(U_[:3,3]-O[:3,3]); q=mm-O[:3,3]; a=q@O[:3,1]; k=m&(x*s>.12)&(ARMANTEIL>.36); ob=q@O[:3,:3]; un=(mm-U_[:3,3])@U_[:3,:3]; unten_=a>La; arm|=k; tl[k]=np.where(unten_,La+un[:,1],a)[k]; quer[k]=np.where(unten_[:,None],un,ob)[k]
    r=m&~arm; w=np.arctan2(quer[:,0],quer[:,2]); 
    v7=schrift(nummer,300); wort=schrift('HOLESHOT',200); wort2=schrift('VOLLGAS',200)
    vorn,hint=r&(z>.018),r&(z<=.018)
    # Seitenteile dunkel mit Netzlöchern, schräge Bänder, Schulterpasse
    seite=st(.118,.132,np.abs(x)-.22*np.maximum(0,y-1.22)); leg(r,DUNKEL,seite); loch=((np.sin(y*1500)*np.sin(z*1500))>.55)&(seite>.6)&r; C[loch]*=.35; H[loch]-=.0004
    diag=y-np.abs(x)*.75
    for mitte,b,c in((1.115,.017,OCKER),(1.081,.009,HELL),(1.045,.018,DUNKEL)): leg(r,c,(np.abs(diag-mitte)<b)*1.*(1-seite*.0))
    leg(r,DUNKEL,st(1.030,1.020,diag)); punkt=(np.sin((x+y)*420)*np.sin((x-y)*420)); leg(r,BLAU,((diag<1.022)&(punkt>1.1-(diag-.93)*9))*st(.60,.42,np.abs(nn[:,0]))*st(.125,.085,np.abs(x))) # nur auf Brust und Rücken, an der Flanke verzerrt das Raster
    pas=y-1.395+.35*np.abs(x)*0+.10*np.abs(x); leg(r,DUNKEL,st(-.001,.001,pas)); leg(r,OCKER,(np.abs(pas+.005)<.0045)*1.)
    naht(r,pas+.012); 
    a=druck(v7,x,y,0,NUMMER_Y,.150 if len(nummer)==1 else .215,NUMMER_HOCH); rand=druck(np.asarray(Image.fromarray((v7*255).astype(np.uint8)).filter(ImageFilter.MaxFilter(21))).astype(np.float32)/255,x,y,0,NUMMER_Y,.150 if len(nummer)==1 else .215,NUMMER_HOCH); leg(hint,RAND,rand); leg(hint,ZAHL,a); H[hint]+=.00035*a[hint]
    a=druck(wort,x,y,0,1.418,.17); leg(hint,HELL,a); a=druck(wort,-x,y,0,1.225,.205); leg(vorn,ZAHL,a); H[vorn]+=.00025*a[vorn]; a=druck(wort2,-x,y,.0,1.187,.095); leg(vorn,OCKER,a)
    # Ärmel: außen Streifen, unten dunkles Netz, Unterarm abgesetzt
    ow=np.where(arm,np.abs(w),9); leg(arm,DUNKEL,st(1.75,1.85,ow)); pf=(.262-.095*(1-np.abs(w)/1.9)-tl)*.75; leg(arm,DUNKEL,st(.0015,-.0015,pf)); leg(arm,OCKER,(np.abs(pf-.0085)<.0065)*1.); leg(arm,HELL,(np.abs(pf-.0210)<.0026)*1.) # dunkler Pfeil den Oberarm hinauf, gleich in ego_bau.py
    a=druck(wort2,tl,quer[:,0],.400,0,.125)*(np.cos(w)>.1)*np.clip(.75+2.2*(rausch(mm+3,.009,3)-.36),.55,1); leg(arm,HELL,a); leg(arm,OCKER,(np.abs(tl-.512)<.0022)*1.); naht(arm,(ow-1.8)*.05); leg(arm,DUNKEL,st(.515,.520,tl)); H[arm&(tl>.518)]+=.0006*np.sin(w[arm&(tl>.518)]*60)
    if schnitt:
        C[m]=BLAU; rings=np.where(arm,quer[:,0]*0+tl,y); um=np.where(arm,w*.055,np.arctan2(x,z-.0)*.16)
        if schnitt==1:
            for mitte_,b,c in((1.300,.062,HELL),(1.300,.034,OCKER),(1.205,.014,HELL),(1.090,.030,DUNKEL)): leg(r,c,(np.abs(y-mitte_)<b)*1.)
            for b,c in((.028,HELL),(.0155,OCKER),(.0026,HELL)): leg(arm,c,(np.abs(um)<b)*1.) # Streifen den Arm entlang
            leg(arm,DUNKEL,st(.488,.491,tl))
            a=druck(v7,x,y,0,NUMMER_Y,.15,NUMMER_HOCH); rd=druck(np.asarray(Image.fromarray((v7*255).astype(np.uint8)).filter(ImageFilter.MaxFilter(21))).astype(np.float32)/255,x,y,0,NUMMER_Y,.15,NUMMER_HOCH); leg(hint,HELL,rd); leg(hint,DUNKEL,a)
        else:
            band=lambda v,p_,b:(np.abs((v+p_/2)%p_-p_/2)<b/2)*1.
            for v in(rings,um): leg(m,DUNKEL,band(v,.052,.021)*.52)
            for v in(rings-.026,um-.026): leg(m,HELL,band(v,.052,.0026)*.8)
            for v in(rings-.013,um-.013): leg(m,OCKER,band(v,.052,.0020)*.45)
            leiste=vorn&(np.abs(x)<.016); C[leiste]*=.8; naht(vorn,np.abs(x)-.016,False)
    # Falten im Ärmel: in der Armbeuge gestaucht, am Unterarm vor dem Bund zusammengeschoben, am Oberarm lange Züge
    beuge=np.exp(-((tl-.285)/.075)**2)*(.55+.45*np.cos(w-np.pi)); bund=st(.36,.50,tl)*st(.525,.505,tl); ober=st(.0,.06,tl)*st(.27,.18,tl); fa=np.zeros(n); q_=quer[arm]; t_=tl[arm]
    fa[arm]=.0050*(beuge+.25)[arm]*falten(t_,q_,.026,.11,.30,2)+.0042*(bund+.30)[arm]*falten(t_,q_,.021,.09,-.35,7)+.0052*ober[arm]*falten(t_,q_,.042,.16,.75,4)+.0009*(rausch(mm[arm],.010,2)-.5)
    H+=fa; TAL=np.clip(-fa/.0032,-.6,1); C[arm]*=(1-.34*TAL[arm])[:,None]; TON[arm]*=1-.30*np.clip(TAL[arm],0,1); G[arm]-=.05*np.clip(TAL[arm],0,1)
    r_=st(.06,.16,np.abs(x))*.7+.3; ft=np.zeros(n); ft[r]=.0026*r_[r]*falten(y[r],np.stack([x[r],y[r]*0,z[r]],1),.036,.15,.55,11); H+=ft; C[r]*=(1-.22*np.clip(-ft[r]/.0024,-.5,1))[:,None]
    # Naht des Ellbogenbesatzes, Lüftungsband am Unterarm
    bes=arm&(tl>.235)&(tl<.40)&(np.abs(w)>2.0); naht(arm,np.where((tl>.22)&(tl<.415),np.minimum(np.minimum(tl-.235,.40-tl),(np.abs(w)-2.0)*.05),1),False); H[bes]+=.0005; G[bes]+=.10
    kr=m&(y>1.462)&~arm; leg(kr,DUNKEL); H[kr]+=.0005*np.sin(np.arctan2(x,z)[kr]*110); naht(r,y-1.462); naht(r,y-.975)
    S[m]=.10+.22*st(1.25,.95,y)[m]+.12*(hint*st(-.02,-.10,z))[m]; S[arm]=.10+.12*st(.25,.5,tl[arm])
    # ---- Hose ----
    m=teil==NAMEN.index('hose'); C[m]=DUNKEL*1.25; G[m]=.20; s=np.sign(x); hx=np.interp(y,[.07,.514,.945,1.1],[.2,.154,.111,.10]); hz=np.interp(y,[.07,.514,.945,1.1],[.02,.031,.0,.0]); aus=(np.abs(x)-hx); w=np.arctan2(aus,z-hz) # 0 = vorn, π/2 = außen
    leg(m,GRAU,st(.02,-.02,z-hz)*st(.60,.62,y)*.75); # hinten Stretch
    ripp=m&(z-hz<-.01)&(y>.945)&(y<.995); C[ripp]=DUNKEL; H[ripp]+=.0006*np.sin(y[ripp]*2*np.pi/.0110) # Stretch nur am Bund
    knick=m&(y>.565)&(y<.635)&(np.abs(w)<1.15); C[knick]=DUNKEL*1.1; H[knick]+=.0011*(st(-.55,.2,np.cos((y-.600)*2*np.pi/.0235))*st(1.15,.95,np.abs(w)))[knick] # drei flache Stege über dem Knie
    zz=z-hz; feld=m&(aus>.0)&(y>.60)&(y<.985); kante=np.minimum(np.minimum(.056-zz,zz+.052),np.minimum(y-.625-.55*(.056-zz)*.5,.975-y)); leg(m,BLAU,feld*(kante>0)); leg(m,OCKER,feld*((kante>0)&(kante<.0065))); leg(m,HELL,feld*((kante>.0105)&(kante<.0135))); naht(feld,kante,False)
    a=druck(wort2,s*((.98-y)-.19)+.19,(w-1.35)*.085*-1.,.19,0,.215)*feld; leg(m,ZAHL,a); H[m]+=.0003*a[m] # auf beiden Beinen aufrecht: rechts läuft sie nach unten, links nach oben
    # Vorderseite des Oberschenkels: Das sieht der Fahrer selbst. Helleres Feld aus Stretch (kein gemaltes Lochmuster: es verzerrt sich hier zu Flecken, das Gewebe macht die Detailkarte), farbige Paspel, Abnäher über dem Knie
    vo=m&(y>.60)&(y<.95); sp=np.abs(w)-np.interp(y,[.60,.70,.95],[.62,.50,.42]); dq=sp*.085; pas=np.abs(dq)<.0032; leg(m,BLAU,vo*pas); H[vo&pas]+=.0011; naht(vo,dq-.0075,False); naht(vo,dq+.0075,False)
    netz_=vo&(dq<-.014)&(y>.690)&(y<.880); leg(m,GRAU,netz_*(.0 if anteile else .35)); C[netz_]+=np.array([0,0,.035]) if anteile else 0
    for hoch_ in(.682,.888): naht(m&(dq<-.0075),y-hoch_,True)
    win=m&(dq<-.010); wy=y-.648-.30*np.abs(w*.085); leg(m,BLAU,win*(np.abs(wy)<.0075)); leg(m,HELL,win*(np.abs(wy-.0125)<.0021)) # Winkel über dem Knie
    # Knieschutz: gerundeter Schild unter dem Stoff, abgesteppter Umriss, vier Wülste. Matt, sonst brennt er in der Sonne aus
    kx,ky=np.abs(w)*.078-.062,np.abs(y-.468)-.092; r_=.036; kk=-(np.hypot(np.maximum(kx+r_,0),np.maximum(ky+r_,0))+np.minimum(np.maximum(kx,ky)+r_,0)-r_); kk=np.where(m&(zz>-.02),kk,-1.); knie=m&(kk>0); steg=np.abs((y-.468+.022)%.044-.022+.10*np.abs(w)**2*.078)
    leg(m,BLAU,knie*(np.abs(kk-.0030)<.0022)); innen_=st(.0085,.0125,kk); wulst=innen_*st(.0012,.0085,steg); H[m]+=(.0016*st(.0,.004,kk)+.0030*wulst)[m]; G[m]+=.07*wulst[m]; leg(m,np.array([0,0,.022]) if anteile else DUNKEL*1.55,wulst); TON[m]*=(1-.55*innen_*(1-st(.0,.0040,steg)))[m]*(1-.55*np.exp(-((kk-.0085)/.0016)**2))[m]
    naht(knie,kk-.0085,False)
    # Falten der Hose: über dem Knie gestaucht, in der Kniekehle eng, am Oberschenkel lange schräge Züge
    q_=np.stack([aus[m],0*aus[m],zz[m]],1); um_=.35+.65*st(.018,-.004,kk[m]); hf=(.0036*np.exp(-((y[m]-.600)/.040)**2)*falten(y[m],q_,.024,.12,.25,3)+.0040*np.exp(-((y[m]-.47)/.07)**2)*st(.0,-.03,zz[m])*falten(y[m],q_,.024,.10,.20,9)+.0034*st(.64,.72,y[m])*falten(y[m],q_,.048,.17,.60,6))*um_
    H[m]+=hf; TON[m]*=1-.34*np.clip(-hf/.0014,-.25,1)
    inn=m&(w<-1.0)&(y<.60)&(y>.3); leg(inn,grau([.060,.054,.050],anteile)); G[inn]=.30; H[inn]+=.0007*(rausch(mm,.004,2)[inn]-.5); naht(m&(np.abs(x)<.4),np.where(np.abs(np.abs(w)-np.pi/2)<.6,(np.abs(w)-np.pi/2)*.07,1)); naht(m&(z<0),np.abs(x)-.0); naht(m&(z<0),y-.905-.03*np.cos(x*14))
    S[m]=(.07+.36*st(.72,.38,y)+.20*st(0,-.08,z-hz))[m]
    # ---- Hals ----
    m=teil==NAMEN.index('hals'); C[m]=.035; G[m]=.2
    # ---- Handschuh ----
    m=teil==NAMEN.index('handschuh'); hf=np.linalg.inv(R['Hand rechts']); g=mm@hf[:3,:3].T+hf[:3,3]; ng=np.zeros((n,3)); hx,hy,hz_=g.T; C[m]=DUNKEL*1.15; G[m]=.16; ob=m&(hy>.012); 
    # Handinnenseite Leder: nach der Ruhelage der flachen Hand
    mitte=np.interp(hz_,[-.09,-.03,.02,.06,.11],[.030,.020,.020,.012,.0]); pal=m&(hy<mitte-.004); leg(pal,grau([.055,.055,.062],anteile)); G[pal]=.42; H[pal]+=.0006*(rausch(mm,.0035,2)[pal]-.5); naht(m,(hy-mitte+.004),False)
    fi=m&(hz_>.028)&(hy>mitte); leg(fi,DUNKEL); 
    for i,(mx_,f) in enumerate(((-.030,'2'),(-.002,'3'),(.019,'4'),(.040,'5'))):
        P1,P2,P3=[(hf@R[f'F{f}{k} rechts'])[:3,3] for k in'123']; 
        for a_,b_,k0,k1 in((P1,P2,.30,.80),(P2,P3,.25,.80)):
            d=b_-a_; L=np.linalg.norm(d); t=((g-a_)@d)/L/L; e=g-a_-t[:,None]*d; q=np.abs(e[:,0]); po=fi&(t>k0)&(t<k1)&(q<.0062); H[po]+=.0016*np.minimum(1,np.minimum((.0062-q[po])/.0018,np.minimum(t[po]-k0,k1-t[po])*L/.0018)); C[po]=OCKER if k0>.27 else HELL; G[po]=.5
    kn=m&(hy>mitte+.006)&(np.abs(hz_-.018)<.011); H[kn]+=.0018*st(.011,.007,np.abs(hz_-.018))[kn]; leg(kn,DUNKEL*1.4); G[kn]=.5; bl=kn&(np.sin(hx*2*np.pi/.0105)>.75); H[bl]-=.0013
        # Handrücken: farbiges Feld mit heller Kante auf dunklem Netz, Silikonstreifen, Beugefalten am Handgelenk und zwischen den Knöcheln
    fd=np.minimum(np.minimum(hz_+.070,.022-hz_)*1.,.040-.10*np.abs(hz_+.03)-np.abs(hx-.004)); feld=m&(hy>mitte+.004); leg(feld,BLAU,(fd[:]>0)*1.*(feld)); leg(feld,HELL*.8,((fd>.0012)&(fd<.0040))*1.); naht(feld,fd,False); H[feld]+=.0010*st(0,.003,fd)[feld]
    lo=feld&(fd<-.002)&(hz_<.006)&(np.sin(hx*1650)*np.sin(hz_*1650)>.35); C[lo]*=.45; H[lo]-=.0005
    for k in(-.017,-.0105): d=np.abs(hx-k-.004-.25*(hz_+.03)); q=feld&(fd>.005)&(d<.0017)&(np.sin(hz_*1400)>-.3); H[q]+=.0012; C[q]=ZAHL*.9; G[q]=.40
    gk=m&(hz_<-.050); gf=np.zeros(n); gf[m]=.0019*(st(-.045,-.075,hz_)+.22)[m]*falten(hz_[m],g[m],.011,.05,.18,3)+.0009*falten(hx[m],g[m][:,[2,1,0]],.013,.05,.2,8); H+=gf; C[m]*=(1-.30*np.clip(-gf[m]/.0011,-.4,1))[:,None]
    G[m]+=.10*(rausch(mm,.012,3)[m]-.5)
    a=druck(schrift('MXM',200),-hx,hz_*-1.,-.012,.030,.030)*(hy>mitte+.008); leg(m,ZAHL,a); H[m]+=.0006*a[m]
    cu=m&(hz_<-.085); leg(cu,DUNKEL); G[cu]=.3; H[cu]+=.0007*np.sin(hz_[cu]*2*np.pi/.0052); la=m&(np.abs(hz_+.098)<.0105)&(hy>-.002); leg(la,DUNKEL*1.5); H[la]+=.0014; a=m&(np.abs(hz_+.098)<.007)&(hx>-.006)&(hx<.020)&(hy>.01); leg(a,OCKER); S[m]=.16+.18*pal[m]
    # ---- Stiefel ----
    m=teil==NAMEN.index('stiefel'); fx,fy,fz=mm.T; fs=fy+SOHLE # fy zählt ab dem Knöchel, fs ab der Sohle
    F={'leder':(HELL*[.74,.72,.68],.30,0),'schale':(BLAU,.48,0),'wade':(DUNKEL,.5,0),'gummi':(grau([.05,.05,.055],anteile),.28,0),'kappe':(np.array([0,0,.07]) if anteile else DUNKEL*1.7,.40,0),'sohle':(grau([.045,.045,.048],anteile),.22,0),'riemen':(DUNKEL,.5,0),'schnalle':(np.array([.62,.63,.65]),.70,1),'bund':(grau([.06,.06,.065],anteile),.2,0)}
    for k,(c,gl,me) in F.items(): q=m&(hid=='stiefel_'+k); C[q]=c; G[q]=gl; M[q]=me
    le=m&(hid=='stiefel_leder'); H[le]+=.0005*(rausch(mm,.003,2)[le]-.5); band=le&(np.abs(fy-.300)<.009); C[band]=OCKER; a=druck(schrift('MXM',200),fz*np.sign(fx+1e-6),fy,-.012,.262,.05); leg(le&(np.abs(fx)>.03),DUNKEL,a)
    a=druck(schrift('KICK',200),fy,fx,.215,0,.13); leg(m&(hid=='stiefel_schale')&(fz>.02),ZAHL,a); schramme=(rausch(mm*[1,1,.25],.006,3)>.66)&m&~le; C[schramme]=C[schramme]*.92+.022; G[schramme]-=.10
    # Schuh: Rippen auf der Zehenkappe, dunkler Rahmen über der Sohle, Knickfalten auf dem Spann, eingetrocknete Erde vom letzten Lauf
    ka=m&(hid=='stiefel_kappe'); H[ka]+=.0009*st(-.2,.5,np.sin(fz[ka]*2*np.pi/.011)); rahm=le&(fs<.046); leg(rahm,DUNKEL*1.4); spann=le&(fz>.0)&(fs<.20)&(fs>.05); kn=np.sin((fz-fy*.7)*2*np.pi/.017+2.5*rausch(mm,.03,2)); H[spann]-=.0011*st(.45,1,kn[spann]); C[spann]*=(1-.30*st(.45,1,kn[spann]))[:,None]; TON[spann]*=1-.30*st(.45,1,kn[spann])
    hinten=le&(fz<-.035)&(fy>.05); leg(hinten,DUNKEL*1.5,st(-.035,-.041,fz)) # Fersenteil: von hinten kein weißer Block
    unt=m&(nn[:,1]<-.45)&(fs<.045); so_=(m&(hid=='stiefel_sohle'))|unt; C[unt]=F['sohle'][0]; G[unt]=.22; M[unt]=0; quer_s=np.abs((fz+.30*np.abs(fx-fx[so_].mean()))%.0150-.0075); rille=np.maximum(st(.0020,.0010,quer_s),st(.0035,.0022,np.abs(fx-fx[so_].mean()))); H[unt]-=.0032*rille[unt]; hn[unt]=nn[unt]; TON[unt]*=(1-.62*rille)[unt]; kant=so_&~unt; ri=np.abs((fs-.004)%.0090-.0045); TON[kant]*=(1-.45*st(.0012,.0004,ri))[kant]; H[kant]-=.0012*st(.0012,.0004,ri)[kant]
    w_=rausch(mm+4,.035,4); alt_=np.clip(st(.095,.010,fs)*.42+(w_-.62)*.6,0,.32)*(m&(hid!='stiefel_schnalle'))*np.where(hid=='stiefel_schale',.45,1.)*np.where(so_,.35+.65*np.where(unt,rille,0),1.); globals().__setitem__('ALT',alt_); C[:]=C if anteile else C*(1-alt_[:,None])+STAUB*(.72+.5*rausch(mm,.008,2)[:,None])*alt_[:,None]; G[:]=G*(1-alt_)+.08*alt_
    S[m]=(.10+.58*st(.17,.015,fs))[m]; S[so_]=(.34+.40*np.where(unt,rille,0))[so_]; fuge_=m&(hao<.62); TON[fuge_]*=.72; ke=m&np.isin(hid,['stiefel_schale','stiefel_wade','stiefel_kappe']); G[ke]+=.08
    m=teil==NAMEN.index('stuetze'); C[m]=DUNKEL*1.2; G[m]=.42; r_k=np.sqrt((x/.128)**2+((z-.004)/.130)**2); re=(r_k-1)*.129; wk=np.arctan2(x,z); breit_=.026+.010*np.cos(2*wk)**2; tr=m&(np.abs(re-breit_+.0095)<.0020); leg(tr,OCKER); fu=m&(np.abs(np.abs(np.abs(wk)-1.57)-.80)<.030); TON[fu]*=.35; H[fu]-=.002; S[m]=.10 # flacher Kragen: farbige Linie am Außenrand, vier Fugen zwischen den Platten
    globals().__setitem__('TON',TON); C[:]=C if anteile else C*TON[:,None]
    global UNTERARM; UNTERARM=st(.24,.42,tl)*arm
    return C,G,M,H,S
def bild(a,kan):
    o=np.zeros((K,K,kan),np.float32); o[voll]=a.reshape(len(a),-1); i=distance_transform_edt(~voll,return_distances=False,return_indices=True); return o[i[0],i[1]]
def fertig(C):
    # Tuch bleicht auf den Kanten aus, in Falten sitzt Staub. Beides nur ein Hauch
    fl=rausch(mm,.05,3)[:,None]; tief_=np.clip((.75-hao)/.5,0,1)[:,None]; C=C*(.90+.16*fl); C=C*(1-.22*tief_)+ERDE*.8*.22*tief_
    # getragen: grauer Staubschleier auf Stoff und Handschuhen, am Unterarm und Knie dichter
    s_=(np.isin(teil,[NAMEN.index(k) for k in('trikot','hose','handschuh')])*np.where(teil==NAMEN.index('hose'),.45,1.)*(.05+.34*np.clip(rausch(mm+11,.10,4)-.38,0,1)+UNTERARM*.55*np.clip(rausch(mm+2,.045,4)-.36,0,1)))[:,None]; C=C*(1-s_)+STAUB*s_; return np.clip(C,0,1)
def sichern(a,datei,g,q=90):
    im=Image.fromarray((np.clip(a[::-1],0,1)*255+.5).astype(np.uint8)); 
    if im.width!=g: im=im.resize((g,g),Image.LANCZOS)
    im.save(datei,quality=q) if datei.endswith('jpg') else im.save(datei,optimize=True)
if __name__=='__main__':
    C,G,M,H,S=male(); col=fertig(C); sichern(bild(col,3),AUS+'/fahrer.jpg',K,91)
    # Normale: gebackene Falten plus gemalte Höhe
    Hb=bild(H,1)[...,0]; Pb=bild(pp,3); gx=np.gradient(Hb,axis=1); gy=np.gradient(Hb,axis=0); sx=np.linalg.norm(np.gradient(Pb,axis=1),axis=-1); sy=np.linalg.norm(np.gradient(Pb,axis=0),axis=-1); ns=np.stack([(hn*tt).sum(1),(hn*bb).sum(1),(hn*nn).sum(1)],1); ns[:,2]=np.maximum(ns[:,2],.15)
    dx=(gx/np.maximum(sx,1e-5))[voll]; dy=(gy/np.maximum(sy,1e-5))[voll]; ns[:,0]-=np.clip(dx,-1.2,1.2)*ns[:,2]; ns[:,1]-=np.clip(dy,-1.2,1.2)*ns[:,2]; ns/=np.linalg.norm(ns,axis=1,keepdims=True); sichern(bild(ns*.5+.5,3),AUS+'/fahrer_normal.jpg',K,92)
    ao=np.clip(.30+hao*.95,0,1); gl=np.clip(G+(.16*(rausch(mm,.03,3)-.5)+.14*(rausch(mm+5,.11,2)-.5))*np.where(M>.5,.4,1)-.05*np.clip((.75-hao)/.5,0,1),.04,.95)
    tuch=np.isin(teil,[NAMEN.index(k) for k in('trikot','hose','hals')])*1.+(teil==NAMEN.index('handschuh'))*.6 # B = wie stark das Gewebe (fahrer_gewebe.png) wirkt
    sichern(bild(np.stack([M,ao,tuch,gl],1),4),AUS+'/fahrer_maske.png',K//2)
    # Schlammkarte: weiche Zone, dazu kleine Spritzer (2–12 mm), die nach oben seltener werden. Wie weit sie gerade deckt, rechnet die Schicht im Spiel (MotocrossSchlamm)
    P=mm.copy(); wolke=.6*rausch(P+3,.075,3)+.4*rausch(P+9,.022,3); wolke=(wolke-wolke.mean())/wolke.std(); zone=np.clip(S*(1+.22*wolke),0,1); spr=np.zeros(len(P))
    for weit,saat in((.011,3.),(.006,8.),(.021,5.)): # ein Tropfen je Zelle, Dichte nach Zone
        q=P/weit+saat; i=np.floor(q).astype(int); zf=lambda k:_V[(i[:,0]*7+k)%48,(i[:,1]*3+k*5)%48,(i[:,2]*11+k*2)%48]; m_=np.stack([.3+.4*zf(k) for k in(1,2,3)],1); d=np.linalg.norm(q-i-m_,axis=1); gr=.10+.20*zf(4)**2; an=zf(5)<(.04+.42*S); spr=np.maximum(spr,an*st(gr,gr*.55,d)*(.55+.45*zf(6)))
    karte=np.maximum(zone,np.clip(zone+.55*spr,0,.95)); sichern(bild(np.repeat(karte[:,None],3,1),3),AUS+'/fahrer_schlamm.jpg',K//2,90)
    if 'muster' in sys.argv: # Outfits: Anteile je Schnitt, dazu welches Stück wo liegt
        for i_,name_ in enumerate(('rennen','retro','karo')[:1 if 'probe' in sys.argv else 3]):
            C,G_,M_,_,_=male('7',schnitt=i_,anteile=True); C[M_>.5]=[0,0,.9]; fl=rausch(mm,.05,3); tief_=np.clip((.75-hao)/.5,0,1); hell_=np.clip((.93+.14*fl)*(1-.30*tief_)*TON,0,1)
            s_=np.isin(teil,[NAMEN.index(k) for k in('trikot','hose','handschuh')])*np.where(teil==NAMEN.index('hose'),.45,1.)*(.05+.34*np.clip(rausch(mm+11,.10,4)-.38,0,1)+UNTERARM*.55*np.clip(rausch(mm+2,.045,4)-.36,0,1)); dr=1-(1-s_)*(1-ALT); q=np.where(dr>.5*(1-hell_),.5+.5*dr,.5*hell_); sichern(bild(np.concatenate([C,q[:,None]],1),4),AUS+f'/fahrer_{name_}.png',K)
        nr_={'trikot':0,'hals':0,'hose':1,'stuetze':1,'handschuh':2,'stiefel':3}; t_=np.array([nr_[k] for k in NAMEN])[teil]*40/255.; Image.fromarray((bild(t_,1)[::-1][::4,::4,0]*255+.5).astype(np.uint8)).save(AUS+'/fahrer_teile.png')
        h_=np.asarray(Image.open(SPIEL+'Texturen/helm_farbe.jpg').convert('RGB').resize((1024,1024),Image.LANCZOS)).astype(float)/255; r_,g_,b_=h_[...,0],h_[...,1],h_[...,2]; bl=np.clip((b_-np.maximum(r_,g_))*4.25,0,1); ge=np.clip((np.minimum(r_,g_)-b_)*2.83,0,1)*(1-bl); he=np.clip((h_.min(-1)-.12)/.6,0,1)*(1-bl)*(1-ge); hl=np.where(bl>.5,np.clip(b_/.62,.4,1),np.where(ge>.5,np.clip(r_/.9,.4,1),1.)); Image.fromarray((np.stack([bl,ge,he,.5*hl],-1)*255+.5).astype(np.uint8)).save(AUS+'/helm_muster.png'); Image.fromarray(np.full((8,8),160,np.uint8)).save(AUS+'/helm_teile.png')
    if 'gegner' in sys.argv: # Fahrerfeld: Farben und Nummern aus Laufzeit/Feld.cs
        import re, os; os.makedirs(AUS+'/gegner',exist_ok=True); rgb=lambda h:np.array([int(h[i:i+2],16) for i in(1,3,5)])/255
        for n,f,a in re.findall(r'nummer = (\d+), farbe = "(#\w+)", akzent = "(#\w+)"',open(FELD).read()): sichern(bild(fertig(male(n,rgb(f),rgb(a))[0]),3),f'{AUS}/gegner/{n}_fahrer.jpg',K//2,87)
    print('Texturen',K)
