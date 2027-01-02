"""Stecken Knie oder Schenkel im Motorrad? knie.py <posen.json> [filter]. Vergleicht das gehäutete Bein mit der halben Breite aller fünf Motorräder (breite.py). Zentimeter Eintauchtiefe (kürzester Weg raus, seitlich oder nach oben), links/rechts"""
import sys, json, numpy as np; from orte import *; from pose import qmat
D=np.load('fahrer.npz'); RIG=[str(x) for x in D['rig']]; BI=np.linalg.inv(D['bind']); B=np.load('breite.npz'); S,Y0,Z0=float(B['s']),float(B['y0']),float(B['z0']); P=json.load(open(sys.argv[1])); namen=[k for k in P if not k.startswith('ego_') and 'sturz' not in k and (len(sys.argv)<3 or sys.argv[2] in k)]
p,j,w=D['Beine_p'],D['Beine_j'],D['Beine_w']; h=np.c_[p,np.ones(len(p))]; bein=np.array([RIG[i].split(' ')[0] for i in j[np.arange(len(j)),w.argmax(1)]]); weich=np.isin(bein,['Oberschenkel','Unterschenkel','Becken']); schuh=(bein=='Unterschenkel')&(p[:,1]<.78)
ganz={}; 
for n in namen:
    M={}
    for k,v in P[n].items(): m=np.eye(4); m[:3,:3]=qmat(v[3:7])*[1,v[7],1]; m[:3,3]=v[:3]; M[k]=m
    K=np.linalg.inv(M['Körper']); T=np.array([K@M[k]@BI[i] for i,k in enumerate(RIG)]); q=(np.einsum('nkij,nj->nki',T[j],h)*w[...,None]).sum(1)[:,:3]; z=[]
    for b in('wespe','luchs','donner','furie','volt'):
        W=B[b+'_serie']; i=((q[:,1]-Y0)/S).astype(int); k=((q[:,2]-Z0)/S).astype(int); ok=weich&(i>=0)&(i<W.shape[0])&(k>=0)&(k<W.shape[1])&(q[:,1]>.55); s=np.where(p[:,0]>0,1,-1); t=np.zeros(len(q)); I=np.nonzero(ok)[0]; tief=W[i[I],k[I]]-np.abs(q[I,0]); hoehe=((W[:,k[I]]>np.abs(q[I,0]))*(Y0+S*(np.arange(W.shape[0])+1))[:,None]).max(0)-q[I,1]; t[I]=np.where(W[i[I],k[I]]>.02,np.minimum(tief,hoehe),0); 
        l=[]
        for sei in(-1,1): u=t*(s==sei); a=u.argmax(); l.append((u[a]*100,q[a].round(2).tolist()))
        z.append(l); 
        for x in l: ganz[b]=max(ganz.get(b,(0,'')),(x[0],n))
    print(f'{n:14s}',' '.join(f'{a[0][0]:4.1f}/{a[1][0]:4.1f}' for a in z),'  donner bei',z[2][0][1],z[2][1][1])
print({k:(round(float(v[0]),1),v[1]) for k,v in ganz.items()})
