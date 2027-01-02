"""Oberfläche aus einem Abstandsfeld, nur mit numpy (ersetzt skimage.measure.marching_cubes, das es im Hub nicht gibt).
Ein Punkt je Zelle mit Vorzeichenwechsel, danach auf die Nullfläche geschoben; die Vierecke werden zu Dreiecken. Umlauf wie bei skimage"""
import numpy as np
def marching_cubes(d,grenze=0,spacing=(1,1,1)):
    d=np.asarray(d,np.float32)-grenze; d=np.pad(d,1,mode='edge'); n=d<0; form=np.array(d.shape); s_=slice
    # Mitte aller Kantenschnitte je Zelle
    P=np.zeros((*(form-1),3),np.float32); Z=np.zeros(form-1,np.float32); ecke=[(a,b,c) for a in(0,1) for b in(0,1) for c in(0,1)]
    for k in range(3):
        v,h=[s_(None)]*3,[s_(None)]*3; v[k],h[k]=s_(None,-1),s_(1,None); a,b=d[tuple(v)],d[tuple(h)]; I=np.array(np.nonzero(n[tuple(v)]!=n[tuple(h)])); x=a[tuple(I)]; t=x/(x-b[tuple(I)]); q=I.T.astype(np.float32); q[:,k]+=t
        for e in((0,0),(0,1),(1,0),(1,1)): # vier Zellen um jede Kante
            J=I.copy(); u=[i for i in range(3) if i!=k]; J[u[0]]-=e[0]; J[u[1]]-=e[1]; g=(J>=0).all(0)&(J<(form-1)[:,None]).all(0); j=tuple(J[:,g]); np.add.at(P,j,q[g]); np.add.at(Z,j,1)
    nr=-np.ones(form-1,np.int64); j=np.nonzero(Z); nr[j]=np.arange(len(j[0])); p=P[j]/Z[j][:,None]; c=np.array(j).T; F=[]
    for k in range(3):
        v,h=[s_(None)]*3,[s_(None)]*3; v[k],h[k]=s_(None,-1),s_(1,None); I=np.array(np.nonzero(n[tuple(v)]!=n[tuple(h)])); a,b=[(k+1)%3,(k+2)%3]; I=I[:,(I[a]>0)&(I[b]>0)&(I[a]<form[a]-1)&(I[b]<form[b]-1)]; Q=[]
        for da,db in((1,1),(0,1),(0,0),(1,0)): J=I.copy(); J[a]-=da; J[b]-=db; Q.append(nr[tuple(J)])
        Q=np.array(Q).T; innen=~n[tuple(I)]; Q[innen]=Q[innen][:,::-1]; F.append(Q)
    F=np.concatenate(F)
    for _ in range(2): # auf die Nullfläche, höchstens bis an den Rand der Zelle
        f=p-c; w=np.zeros(len(p),np.float32); G=np.zeros_like(p)
        for e in ecke:
            x=d[c[:,0]+e[0],c[:,1]+e[1],c[:,2]+e[2]]; m=[f[:,i] if e[i] else 1-f[:,i] for i in range(3)]; w+=x*m[0]*m[1]*m[2]
            for i in range(3): u=[q for q in range(3) if q!=i]; G[:,i]+=x*(1 if e[i] else -1)*m[u[0]]*m[u[1]]
        p=np.clip(p-G*(w/np.maximum((G*G).sum(1),1e-9))[:,None],c,c+1)
    # Viereck an der kürzeren Diagonale teilen
    k=np.linalg.norm(p[F[:,0]]-p[F[:,2]],axis=1)<np.linalg.norm(p[F[:,1]]-p[F[:,3]],axis=1); F=np.concatenate([F[k][:,[0,1,2]],F[k][:,[0,2,3]],F[~k][:,[0,1,3]],F[~k][:,[1,2,3]]])
    return ((p-1)*np.array(spacing)).astype(np.float64),F,None,None
