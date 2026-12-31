"""MakeHuman-Grundkörper (CC0) einlesen: Ecken in Blender-Achsen (x rechts, y vorn, z hoch), Meter, Füße auf 0"""
import numpy as np, json, os
from orte import *
D=MENSCH
def ziel(n):
    i,d=[],[]
    for l in open(D+n+'.target'):
        if l[0]=='#' or not l.strip(): continue
        a=l.split(); i.append(int(a[0])); d.append([float(x) for x in a[1:4]])
    return np.array(i),np.array(d)
def lade(ziele, hoehe):
    v,fl,gr=[],[],[]; g=None; ge={}
    for l in open(D+'base.obj'):
        a=l.split()
        if not a: continue
        if a[0]=='v': v.append([float(x) for x in a[1:4]])
        elif a[0]=='g': g=a[1]
        elif a[0]=='f': fl.append([int(x.split('/')[0])-1 for x in a[1:]]); gr.append(g)
    v=np.array(v)
    for n,k in ziele: 
        i,d=ziel(n)
        if len(i): v[i]+=d*k
    koerper=sorted({i for f,g in zip(fl,gr) if g=='body' for i in f})
    y=v[koerper,1]; s=hoehe/(y.max()-y.min()); v=(v-[0,y.min(),0])*s
    v=np.stack([-v[:,0],v[:,2],v[:,1]],1)
    return v,fl,gr
def skelett(v):
    s=json.load(open(D+'default.mhskel')); J={k:v[i].mean(0) for k,i in s['joints'].items()}
    return {b:(J[x['head']],J[x['tail']],x['parent']) for b,x in s['bones'].items()}
def gewichte():
    return json.load(open(D+'default_weights.mhw'))['weights']
ZIELE=[('caucasian-male-young',1),('universal-male-young-averagemuscle-averageweight',.45),('universal-male-young-maxmuscle-averageweight',.55)]
