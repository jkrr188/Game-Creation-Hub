"""Bemalen: Schnittmuster, Nähte, Aufdrucke, Schmutz. Blau und Ocker sind Platzhalter, das Spiel färbt sie je Bike und Gegner um (MotocrossFuhrpark.Kleidung)"""
from orte import *
import numpy as np, pickle, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from scipy.ndimage import distance_transform_edt, gaussian_filter
B=pickle.load(open('back.pkl','rb')); K=B['K']; voll,pp,nn,mm,tt,bb,teil,hn,hao,hid,R=[B[k] for k in('voll','pp','nn','mm','tt','bb','teil','hn','hao','hid','R')]; NAMEN=B['NAMEN']
BLAU,OCKER,HELL,DUNKEL=[np.array(c)/255 for c in((22,72,165),(245,178,24),(226,228,230),(25,27,32))]
GRAU=np.array([58,61,68])/255; ERDE=np.array([104,76,52])/255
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
def male(nummer='7',blau=None,ocker=None):
    BLAU=globals()['BLAU'] if blau is None else blau; OCKER=globals()['OCKER'] if ocker is None else ocker; weiss=BLAU.min()>.6; ZAHL,RAND=(DUNKEL,HELL) if weiss else (HELL,DUNKEL) # heller Stoff: dunkle Schrift
    n=len(pp); C=np.zeros((n,3)); G=np.full(n,.3); M=np.zeros(n); H=np.zeros(n); S=np.zeros(n) # Farbe, Glätte, Metall, Höhe in Metern, Schlamm
    x,y,z=mm.T; NN=nn; fein=rausch(mm,.012,2); grob=rausch(mm,.09,3)
    def leg(m,c,a=1): a=(np.asarray(a)*np.ones(m.sum()) if np.ndim(a)==0 else a[m] if len(a)==n else a)[:,None]; C[m]=C[m]*(1-a)+c*a
    def naht(m,d,doppelt=True,laengs=None):
        """d = Abstand zur Naht in Metern"""
        d=np.where(m,d,1); H[:]-=.0011*np.exp(-(d/.0016)**2); q=laengs if laengs is not None else (x+y*1.3+z*.7); s=(np.sin(q*2*np.pi/.0042)>-.35)
        for o in((.0042,-.0042) if doppelt else (.0042,)): a=np.exp(-((d-o)/.0007)**2)*s; H[:]+=.0004*a; C[:]=C*(1-.35*a[:,None])+.35*a[:,None]*np.array([.75,.75,.78])
    # ---- Trikot ----
    m=teil==NAMEN.index('trikot'); C[m]=BLAU; G[m]=.28; arm=np.zeros(n,bool); tl=np.zeros(n); quer=np.zeros((n,3))
    for l,s in((' links',-1),(' rechts',1)):
        O,U_,H_=R['Oberarm'+l],R['Unterarm'+l],R['Hand'+l]; La=np.linalg.norm(U_[:3,3]-O[:3,3]); q=mm-O[:3,3]; a=q@O[:3,1]; k=m&(x*s>.165)&(a>-.03); ob=q@O[:3,:3]; un=(mm-U_[:3,3])@U_[:3,:3]; unten_=a>La; arm|=k; tl[k]=np.where(unten_,La+un[:,1],a)[k]; quer[k]=np.where(unten_[:,None],un,ob)[k]
    r=m&~arm; w=np.arctan2(quer[:,0],quer[:,2]); 
    v7=schrift(nummer,300); wort=schrift('HOLESHOT',200); wort2=schrift('VOLLGAS',200)
    vorn,hint=r&(z>.018),r&(z<=.018)
    # Seitenteile dunkel mit Netzlöchern, schräge Bänder, Schulterpasse
    seite=st(.118,.132,np.abs(x)-.22*np.maximum(0,y-1.22)); leg(r,DUNKEL,seite); loch=((np.sin(y*1500)*np.sin(z*1500))>.55)&(seite>.6)&r; C[loch]*=.35; H[loch]-=.0004
    diag=y-np.abs(x)*.75
    for mitte,b,c in((1.115,.017,OCKER),(1.081,.009,HELL),(1.045,.018,DUNKEL)): leg(r,c,(np.abs(diag-mitte)<b)*1.*(1-seite*.0))
    leg(r,DUNKEL,st(1.030,1.020,diag)); punkt=(np.sin((x+y)*420)*np.sin((x-y)*420)); leg(r,BLAU,((diag<1.022)&(punkt>1.1-(diag-.93)*9))*1.)
    pas=y-1.395+.35*np.abs(x)*0+.10*np.abs(x); leg(r,DUNKEL,st(-.001,.001,pas)); leg(r,OCKER,(np.abs(pas+.005)<.0045)*1.)
    naht(r,pas+.012); naht(r,np.abs(x)-.22*np.maximum(0,y-1.22)-.125); 
    a=druck(v7,x,y,0,1.265,.150 if len(nummer)==1 else .215,.215); rand=druck(np.asarray(Image.fromarray((v7*255).astype(np.uint8)).filter(ImageFilter.MaxFilter(21))).astype(np.float32)/255,x,y,0,1.265,.150 if len(nummer)==1 else .215,.215); leg(hint,RAND,rand); leg(hint,ZAHL,a); H[hint]+=.00035*a[hint]
    a=druck(wort,x,y,0,1.418,.17); leg(hint,HELL,a); a=druck(wort,-x,y,0,1.225,.205); leg(vorn,ZAHL,a); H[vorn]+=.00025*a[vorn]; a=druck(wort2,-x,y,.0,1.187,.095); leg(vorn,OCKER,a)
    # Ärmel: außen Streifen, unten dunkles Netz, Unterarm abgesetzt
    ow=np.where(arm,np.abs(w),9); leg(arm,DUNKEL,st(1.75,1.85,ow)); leg(arm,DUNKEL,st(-.003,.003,tl-.335+.05*np.cos(w))); leg(arm,OCKER,(np.abs(tl-.325+.05*np.cos(w))<.009)*1.); leg(arm,HELL,(np.abs(tl-.300+.05*np.cos(w))<.006)*1.)
    a=druck(wort2,tl,quer[:,0],.415,0,.115)*(np.cos(w)>.2); leg(arm,HELL,a); naht(arm,(ow-1.8)*.05); leg(arm,DUNKEL,st(.515,.520,tl)); H[arm&(tl>.518)]+=.0006*np.sin(w[arm&(tl>.518)]*60)
    kr=m&(y>1.462)&~arm; leg(kr,DUNKEL); H[kr]+=.0005*np.sin(np.arctan2(x,z)[kr]*110); naht(r,y-1.462); naht(r,y-.975)
    S[m]=.18+.35*st(1.2,.95,y)[m]+.18*(hint*st(-.02,-.10,z))[m]; S[arm]=.25+.3*st(.25,.5,tl[arm])
    # ---- Hose ----
    m=teil==NAMEN.index('hose'); C[m]=DUNKEL*1.25; G[m]=.33; s=np.sign(x); hx=np.interp(y,[.07,.514,.945,1.1],[.2,.154,.111,.10]); hz=np.interp(y,[.07,.514,.945,1.1],[.02,.031,.0,.0]); aus=(np.abs(x)-hx); w=np.arctan2(aus,z-hz) # 0 = vorn, π/2 = außen
    leg(m,GRAU,st(.02,-.02,z-hz)*st(.60,.62,y)*.75); # hinten Stretch
    ripp=m&(((y>.555)&(y<.640)&(np.abs(w)<1.3))|((z-hz<-.01)&(y>.92)&(y<1.0))); C[ripp]=DUNKEL; H[ripp]+=.0016*np.sin(y[ripp]*2*np.pi/.0125); 
    feld=m&(w>.55)&(w<2.2)&(y>.60)&(y<.985); kante=np.minimum(np.minimum(w-.55,2.2-w)*.07,np.minimum(y-.60-.10*(w-.55),.985-y)); leg(m,BLAU,feld*(kante>0)); leg(m,OCKER,feld*((kante>0)&(kante<.0065))); leg(m,HELL,feld*((kante>.0105)&(kante<.0135))); naht(feld,kante,False)
    a=druck(wort2,(.98-y)*1.,-s*(w-1.35)*.085,.19,0,.215)*feld; leg(m,ZAHL,a); H[m]+=.0003*a[m]
    knie=m&(np.abs(w)<1.25)&(y>.36)&(y<.560); leg(knie,DUNKEL*1.6); kk=np.minimum((1.25-np.abs(w))*.065,np.minimum(y-.36,.56-y)); leg(m,BLAU,knie*(kk>0)*(kk<.012)); H[m]+=.0012*(knie*st(0,.004,kk-.012))[m]; raute=(np.sin((x*s*1.+y)*300)*np.sin((x*s-y)*300)); H[knie&(kk>.014)]+=.0009*np.clip(raute[knie&(kk>.014)]*3,-1,1); naht(knie,kk-.012,False)
    inn=m&(w<-1.0)&(y<.60)&(y>.3); leg(inn,np.array([.115,.095,.080])); G[inn]=.42; H[inn]+=.0007*(rausch(mm,.004,2)[inn]-.5); naht(m&(np.abs(x)<.4),np.where(np.abs(np.abs(w)-np.pi/2)<.6,(np.abs(w)-np.pi/2)*.07,1)); naht(m&(z<0),np.abs(x)-.0); naht(m&(z<0),y-.905-.03*np.cos(x*14))
    S[m]=(.30+.55*st(.85,.40,y)+.25*st(0,-.08,z-hz))[m]
    # ---- Hals ----
    m=teil==NAMEN.index('hals'); C[m]=.035; G[m]=.2
    # ---- Handschuh ----
    m=teil==NAMEN.index('handschuh'); hf=np.linalg.inv(R['Hand rechts']); g=mm@hf[:3,:3].T+hf[:3,3]; ng=np.zeros((n,3)); hx,hy,hz_=g.T; C[m]=BLAU; G[m]=.34; ob=m&(hy>.012); 
    # Handinnenseite Leder: nach der Ruhelage der flachen Hand
    mitte=np.interp(hz_,[-.09,-.03,.02,.06,.11],[.030,.020,.020,.012,.0]); pal=m&(hy<mitte-.004); leg(pal,np.array([.055,.055,.062])); G[pal]=.42; H[pal]+=.0006*(rausch(mm,.0035,2)[pal]-.5); naht(m,(hy-mitte+.004),False)
    fi=m&(hz_>.028)&(hy>mitte); leg(fi,DUNKEL); 
    for i,(mx_,f) in enumerate(((-.030,'2'),(-.002,'3'),(.019,'4'),(.040,'5'))):
        P1,P2,P3=[(hf@R[f'F{f}{k} rechts'])[:3,3] for k in'123']; 
        for a_,b_,k0,k1 in((P1,P2,.30,.80),(P2,P3,.25,.80)):
            d=b_-a_; L=np.linalg.norm(d); t=((g-a_)@d)/L/L; e=g-a_-t[:,None]*d; q=np.abs(e[:,0]); po=fi&(t>k0)&(t<k1)&(q<.0062); H[po]+=.0016*np.minimum(1,np.minimum((.0062-q[po])/.0018,np.minimum(t[po]-k0,k1-t[po])*L/.0018)); C[po]=OCKER if k0>.27 else HELL; G[po]=.5
    kn=m&(hy>mitte+.006)&(np.abs(hz_-.018)<.011); H[kn]+=.0018*st(.011,.007,np.abs(hz_-.018))[kn]; leg(kn,DUNKEL*1.4); G[kn]=.5; bl=kn&(np.sin(hx*2*np.pi/.0105)>.75); H[bl]-=.0013
    a=druck(schrift('MXM',200),-hx,hz_*-1.,-.004,.022,.046)*(hy>mitte+.008); leg(m,ZAHL,a); H[m]+=.0004*a[m]
    cu=m&(hz_<-.085); leg(cu,DUNKEL); G[cu]=.3; H[cu]+=.0007*np.sin(hz_[cu]*2*np.pi/.0052); la=m&(np.abs(hz_+.098)<.0105)&(hy>-.002); leg(la,DUNKEL*1.5); H[la]+=.0014; a=m&(np.abs(hz_+.098)<.007)&(hx>-.006)&(hx<.020)&(hy>.01); leg(a,OCKER); S[m]=.30+.25*pal[m]
    # ---- Stiefel ----
    m=teil==NAMEN.index('stiefel'); fx,fy,fz=mm.T; F={'leder':(HELL*.97,.46,0),'schale':(BLAU,.60,0),'wade':(DUNKEL,.5,0),'gummi':(np.array([.05,.05,.055]),.28,0),'kappe':(HELL*.93,.55,0),'sohle':(np.array([.045,.045,.048]),.25,0),'riemen':(DUNKEL,.5,0),'schnalle':(np.array([.62,.63,.65]),.70,1),'bund':(np.array([.06,.06,.065]),.2,0)}
    for k,(c,gl,me) in F.items(): q=m&(hid=='stiefel_'+k); C[q]=c; G[q]=gl; M[q]=me
    le=m&(hid=='stiefel_leder'); H[le]+=.0005*(rausch(mm,.003,2)[le]-.5); band=le&(np.abs(fy-.300)<.009); C[band]=OCKER; a=druck(schrift('MXM',200),fz*np.sign(fx+1e-6),fy,-.012,.262,.05); leg(le&(np.abs(fx)>.03),DUNKEL,a)
    a=druck(schrift('KICK',200),fy,fx,.215,0,.13); leg(m&(hid=='stiefel_schale')&(fz>.02),ZAHL,a); schramme=(rausch(mm*[1,1,.25],.006,3)>.66)&m&~le; C[schramme]=C[schramme]*.75+.12; G[schramme]-=.12
    S[m]=.55+.45*st(.15,-.06,fy)[m]
    m=teil==NAMEN.index('stuetze'); C[m]=DUNKEL*1.2; G[m]=.45; k=m&(nn[:,1]>.6); leg(k,GRAU); tr=m&(np.abs(np.abs(x)-.075)<.010); leg(tr,OCKER); S[m]=.12
    return C,G,M,H,S
def bild(a,kan):
    o=np.zeros((K,K,kan),np.float32); o[voll]=a.reshape(len(a),-1); i=distance_transform_edt(~voll,return_distances=False,return_indices=True); return o[i[0],i[1]]
def fertig(C):
    # Tuch bleicht auf den Kanten aus, in Falten sitzt Staub. Beides nur ein Hauch
    fl=rausch(mm,.05,3)[:,None]; tief_=np.clip((.75-hao)/.5,0,1)[:,None]; C=C*(.90+.16*fl); C=C*(1-.22*tief_)+ERDE*.8*.22*tief_; return np.clip(C,0,1)
def sichern(a,datei,g,q=90):
    im=Image.fromarray((np.clip(a[::-1],0,1)*255+.5).astype(np.uint8)); 
    if im.width!=g: im=im.resize((g,g),Image.LANCZOS)
    im.save(datei,quality=q) if datei.endswith('jpg') else im.save(datei,optimize=True)
if __name__=='__main__':
    C,G,M,H,S=male(); col=fertig(C); sichern(bild(col,3),AUS+'/fahrer.jpg',K,91)
    # Normale: gebackene Falten plus gemalte Höhe
    Hb=bild(H,1)[...,0]; Pb=bild(pp,3); gx=np.gradient(Hb,axis=1); gy=np.gradient(Hb,axis=0); sx=np.linalg.norm(np.gradient(Pb,axis=1),axis=-1); sy=np.linalg.norm(np.gradient(Pb,axis=0),axis=-1); ns=np.stack([(hn*tt).sum(1),(hn*bb).sum(1),(hn*nn).sum(1)],1); ns[:,2]=np.maximum(ns[:,2],.15)
    dx=(gx/np.maximum(sx,1e-5))[voll]; dy=(gy/np.maximum(sy,1e-5))[voll]; ns[:,0]-=np.clip(dx,-1.2,1.2)*ns[:,2]; ns[:,1]-=np.clip(dy,-1.2,1.2)*ns[:,2]; ns/=np.linalg.norm(ns,axis=1,keepdims=True); sichern(bild(ns*.5+.5,3),AUS+'/fahrer_normal.jpg',K,92)
    ao=np.clip(.30+hao*.95,0,1); gl=np.clip(G+.10*(rausch(mm,.03,3)-.5),.05,.95)
    tuch=np.isin(teil,[NAMEN.index(k) for k in('trikot','hose','hals')])*1.+(teil==NAMEN.index('handschuh'))*.6 # B = wie stark das Gewebe (fahrer_gewebe.png) wirkt
    sichern(bild(np.stack([M,ao,tuch,gl],1),4),AUS+'/fahrer_maske.png',K//2)
    fleck=.55*rausch(mm+3,.055,4)+.45*rausch(mm+9,.012,3); fleck=(fleck-fleck.mean())/fleck.std() # Schlamm wächst fleckig, nicht als Kante
    sichern(bild(np.repeat(np.clip(S*.80+.10+.13*fleck,0,1)[:,None],3,1),3),AUS+'/fahrer_schlamm.jpg',K//2,88)
    if 'gegner' in sys.argv: # Fahrerfeld: Farben und Nummern aus Laufzeit/Feld.cs
        import re, os; os.makedirs(AUS+'/gegner',exist_ok=True); rgb=lambda h:np.array([int(h[i:i+2],16) for i in(1,3,5)])/255
        for n,f,a in re.findall(r'nummer = (\d+), farbe = "(#\w+)", akzent = "(#\w+)"',open(FELD).read()): sichern(bild(fertig(male(n,rgb(f),rgb(a))[0]),3),f'{AUS}/gegner/{n}_fahrer.jpg',K//2,87)
    print('Texturen',K)
