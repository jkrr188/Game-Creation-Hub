"""Schnittmuster wie beim Schneider: wenige große Teile (Vorder- und Rückenteil, Ärmel oben/unten, Hosenbeine vorn/hinten), abgewickelt und gepackt mit Blender"""
import bpy, numpy as np
def etiketten(t,R,RIG):
    m,f,w=t['m'],t['f'],t['w']; c=m[f].mean(1); a,b,d=[m[f[:,i]] for i in range(3)]; n=np.cross(b-a,d-a); n/=np.maximum(1e-12,np.linalg.norm(n,axis=1,keepdims=True)); i=t['id']; wf=w[f].mean(1); z=lambda k:RIG.index(k)
    if i in('trikot','hose'):
        L=np.zeros(len(f),int)
        if i=='trikot':
            for s,l in((-1,' links'),(1,' rechts')):
                O=R['Oberarm'+l]; U_=R['Unterarm'+l]; arm=(np.abs(c[:,0])>.165)&(c[:,0]*s>0)&(((c-O[:3,3])@O[:3,1])>-.02); q=np.where((((c-O[:3,3])@O[:3,1])<np.linalg.norm(U_[:3,3]-O[:3,3]))[:,None],(c-O[:3,3])@O[:3,:3],(c-U_[:3,3])@U_[:3,:3])
                # Naht unten am Arm (zum Körper hin) und eine zweite oben
                L[arm]=np.where(q[arm][:,2]>0,2,3)+(2 if s>0 else 0)
            T=L==0; L[T]=np.where(c[T][:,2]>.018,0,1)
        else:
            for s in(-1,1): k=c[:,0]*s>=0; ly=np.interp(c[k][:,1],[.0,.073,.5,.945,1.2],[.02,.02,.028,.0,.0]); L[k]=(c[k][:,2]>ly).astype(int)*2+(s>0)
        return L
    if i=='handschuh':
        H=R['Hand rechts']; q=n@H[:3,:3]; return (q[:,1]>-.05).astype(int)
    if i=='stiefel': return np.where(n[:,1]<-.75,2,(c[:,0]>.002).astype(int))*(c[:,1]<.36)
    if i=='hals': return (c[:,2]>.03).astype(int)
    if i=='stuetze': return (n[:,1]>0).astype(int)
def glaette(f,L,n=4):
    from collections import defaultdict
    e=defaultdict(list)
    for i,q in enumerate(f):
        for a,b in((q[0],q[1]),(q[1],q[2]),(q[2],q[0])): e[(min(a,b),max(a,b))].append(i)
    nb=[[] for _ in f]
    for v in e.values():
        if len(v)==2: nb[v[0]].append(v[1]); nb[v[1]].append(v[0])
    for _ in range(n):
        M=L.copy()
        for i,k in enumerate(nb):
            if len(k)>=2:
                x=[L[j] for j in k]; g=max(set(x),key=x.count)
                if x.count(g)>=2: M[i]=g
        L=M
    return L,e
def abwickeln(tief,R,RIG,dichte,rand):
    bpy.ops.wm.read_factory_settings(use_empty=True); P,F,S,o=[],[],[],0; teil=[]; 
    for ti,t in enumerate(tief):
        L=etiketten(t,R,RIG); L,e=glaette(t['f'],L,8); P.append(t['glatt']); F.append(t['f']+o); teil+= [ti]*len(t['f'])
        S+=[(a+o,b+o) for (a,b),v in e.items() if len(v)==2 and L[v[0]]!=L[v[1]]]; o+=len(t['p'])
    P=np.concatenate(P); F=np.concatenate(F); me=bpy.data.meshes.new('t'); me.from_pydata(P.tolist(),[],F.tolist()); ob=bpy.data.objects.new('t',me); bpy.context.scene.collection.objects.link(ob); bpy.context.view_layer.objects.active=ob; ob.select_set(True)
    s={(min(a,b),max(a,b)) for a,b in S}
    for e in me.edges:
        a,b=e.vertices
        if (min(a,b),max(a,b)) in s: e.use_seam=True
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='ANGLE_BASED',margin=.001); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
    uv=np.zeros(len(me.loops)*2,np.float32); me.uv_layers.active.data.foreach_get('uv',uv); uv=uv.reshape(-1,3,2); teil=np.array(teil)
    for i,t in enumerate(tief): uv[teil==i]*=dichte[t['id']]
    me.uv_layers.active.data.foreach_set('uv',uv.ravel()); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True,scale=True,margin_method='FRACTION',margin=rand,shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT')
    me.uv_layers.active.data.foreach_get('uv',(u:=np.zeros(len(me.loops)*2,np.float32))); return u.reshape(-1,3,2),teil
