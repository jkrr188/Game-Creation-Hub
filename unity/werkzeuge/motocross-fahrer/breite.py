"""Halbe Breite der fünf Motorräder (Rahmen, Tank, Verkleidung, Sitz) als Karte über Höhe und Länge: breite.py <ziel.npz>. Eigener Lauf wie bikeblend.py"""
import sys, pathlib
hier=pathlib.Path(__file__).resolve(); q=hier.parents[2]/'GameCreationHub/Assets/Spiele/motocross/Modellbau~'; sys.path.insert(0,str(q)); sys.path[:]=[p for p in sys.path if pathlib.Path(p or '.').resolve()!=hier.parent]
from teile import *
import numpy as np
S=.01; Y0,Z0=.35,-1.0; NY,NZ=90,180; l=motorrad(1); o={}
for b in BIKES:
  for art in('serie','enduro'):
    W=np.zeros((NY,NZ))
    for wo,bs,st,ar,N in l:
        if wo!='koerper' or (bs and b not in bs) or (ar and art not in ar and 'serie' not in ar) or (ar and art=='serie' and 'serie' not in ar): continue
        for m,t in N.t.items():
            P=np.concatenate([x[0] for x in t]).reshape(-1,3,3)
            for w in np.array([[1,0,0],[0,1,0],[0,0,1],[.5,.5,0],[0,.5,.5],[.5,0,.5],[.34,.33,.33],[.7,.15,.15],[.15,.7,.15],[.15,.15,.7]]):
                p=(P*w[None,:,None]).sum(1); i=((p[:,1]-Y0)/S).astype(int); j=((p[:,2]-Z0)/S).astype(int); k=(i>=0)&(i<NY)&(j>=0)&(j<NZ); np.maximum.at(W,(i[k],j[k]),np.abs(p[k,0]))
    o[f'{b}_{art}']=W; print(b,art,'breiteste Stelle Tank',W[50:75,85:125].max().round(3),'Sitz',W[55:70,55:80].max().round(3))
np.savez(sys.argv[1],**o,s=S,y0=Y0,z0=Z0)
