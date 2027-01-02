"""MakeHuman-Grundkörper (CC0) aus mensch.npz lesen: Ecken in Blender-Achsen (x rechts, y vorn, z hoch), Meter, Füße auf 0.
mensch.npz = base.obj (nur Körper und Hilfshülle für die Kleidung), drei Formziele, Skelett und Gewichte aus github.com/makehumancommunity/makehuman, gepackt"""
import numpy as np, json
from orte import *
D=np.load(MENSCH)
def lade(ziele, hoehe):
    v=D['v'].copy(); fl=[x.tolist() for x in np.split(D['f'],np.cumsum(D['laenge'])[:-1])]; gr=['body' if k else 'helper-tights' for k in D['koerper']]
    for n,k in ziele:
        i=D[f'ziel_{n}_i']
        if len(i): v[i]+=D[f'ziel_{n}_d']*k
    koerper=sorted({i for f,g in zip(fl,gr) if g=='body' for i in f})
    y=v[koerper,1]; s=hoehe/(y.max()-y.min()); v=(v-[0,y.min(),0])*s
    v=np.stack([-v[:,0],v[:,2],v[:,1]],1)
    return v,fl,gr
def skelett(v):
    s=json.loads(str(D['skelett'])); J={k:v[i].mean(0) for k,i in s['joints'].items()}
    return {b:(J[x['head']],J[x['tail']],x['parent']) for b,x in s['bones'].items()}
def gewichte():
    g=np.cumsum(D['knochen_zahl'])[:-1]; return {str(b):list(zip(i.tolist(),w.tolist())) for b,i,w in zip(D['knochen'],np.split(D['gewicht_i'],g),np.split(D['gewicht'],g))}
# Körperbau: Anteil jedes Formziels (0…1). Mehr Muskeln = letzte Zahl höher
ZIELE=[('caucasian-male-young',1),('universal-male-young-averagemuscle-averageweight',.45),('universal-male-young-maxmuscle-averageweight',.55)]
