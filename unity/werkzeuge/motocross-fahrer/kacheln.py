"""Kleine kachelnde Bilder: Gewebe für die Kleidung, Kratzer für Plastik (HDRP-Detailkarte: R Farbe, G Normale y, B Glätte, A Normale x), Flecken für den Schlamm am Motorrad"""
from orte import *
import numpy as np, sys
from PIL import Image
from scipy.ndimage import gaussian_filter
AUS=sys.argv[1]; r=np.random.default_rng(3)
def welle(n,s): a=gaussian_filter(r.standard_normal((n,n)),s,mode='wrap'); return (a-a.mean())/a.std()
def detail(h,farbe,glatt,staerke,datei): gx=(np.roll(h,-1,1)-np.roll(h,1,1))/2*staerke; gy=(np.roll(h,-1,0)-np.roll(h,1,0))/2*staerke; b=lambda a:(np.clip(a*.5+.5,0,1)*255).round().astype(np.uint8); Image.fromarray(np.stack([b(farbe),b(-gy),b(glatt),b(-gx)],-1)[::-1],'RGBA').save(AUS+'/'+datei,optimize=True)
N=256; y,x=np.mgrid[0:N,0:N]*2*np.pi/N; k=16; kette=np.maximum(0,np.cos(x*k+np.pi*(np.floor(y*k/np.pi)%2)))*abs(np.sin(y*k)); faden=kette+.12*welle(N,1.2) # versetzte Maschen wie Sportnetz
detail(faden,(faden-faden.mean())*.35+.05*welle(N,6),(faden-faden.mean())*.15,1.1,'fahrer_gewebe.png')
N=512; h=np.zeros((N,N))
for _ in range(420): # Kratzer in Fahrtrichtung, dazu wenige quer
    a=r.normal(0,.28) if r.random()<.75 else r.uniform(0,np.pi); l=int(r.exponential(60)+12); t=np.arange(l*2)/2; px,py=r.uniform(0,N,2); b=r.normal(0,.002); X=(px+t*np.cos(a+b*t)).astype(int)%N; Y=(py+t*np.sin(a+b*t)).astype(int)%N; h[Y,X]=np.maximum(h[Y,X],r.uniform(.25,1)*np.sin(np.pi*np.linspace(0,1,len(t)))**.5)
w=gaussian_filter(h,.6,mode='wrap'); detail(-w,w*.55+.03*welle(N,14),-w*1.3-.10*welle(N,20),1.6,'plastik_kratzer.png')
# Schlamm am Motorrad: Grundton plus Spritzer (wird mit der Eckfarbe malgenommen)
f=.5*welle(N,30)+.35*welle(N,10)+.25*welle(N,3); f=(f-f.mean())/f.std(); m=.60+.09*f
yy,xx=np.mgrid[0:N,0:N]
for _ in range(420): px,py=r.uniform(0,N,2); a=min(9,1.1+r.exponential(1.5)); dx=(xx-px+N/2)%N-N/2; dy=(yy-py+N/2)%N-N/2; d=np.hypot(dx,dy*r.uniform(.6,1.4)); m=np.maximum(m,np.clip((a-d)/1.2+.5,0,1)*r.uniform(.75,1))
Image.fromarray((np.clip(m,0,1)*255).astype(np.uint8)).convert('RGB').save(AUS+'/schlamm_flecken.jpg',quality=90)
# Höhe der Erdschicht: Hier fängt sie zuerst an zu decken
h=.45*welle(N,34)+.40*welle(N,12)+.30*welle(N,4)+.18*welle(N,1.3); h=(h-h.mean())/h.std(); Image.fromarray((np.clip(.5+.14*h,0,1)*255).astype(np.uint8)).convert('RGB').save(AUS+'/schlamm_hoehe.jpg',quality=90)
