"""Kontrollbilder: Fahrer mit Texturen in beliebigen Lagen auf dem Motorrad, Haut wie in Unity (lineares Skinning, 4 Knochen)"""
import sys, os; from szene import *; import numpy as np, json, pickle
from pose import qmat, POSEN
D=np.load('fahrer.npz'); RIG=[str(x) for x in D['rig']]; BI=np.linalg.inv(D['bind']); TEX=os.path.abspath('tex')
def welt(pose):
    r={}
    for k,v in json.load(open(POSEN))[pose].items(): M=np.eye(4); M[:3,:3]=qmat(v[3:7])*[1,v[7],1]; M[:3,3]=v[:3]; r[k]=M
    return r
def bildstoff(n,farbe,normal=None,maske=None,nst=1,rau=None):
    m=bpy.data.materials.get(n)
    if m: return m
    m=bpy.data.materials.new(n); m.use_nodes=True; t=m.node_tree; b=t.nodes['Principled BSDF']
    def img(f,nc=False): i=t.nodes.new('ShaderNodeTexImage'); i.image=bpy.data.images.load(f); 
    def I(f,nc):
        i=t.nodes.new('ShaderNodeTexImage'); i.image=bpy.data.images.load(f,check_existing=True); 
        if nc: i.image.colorspace_settings.name='Non-Color'
        i.image.alpha_mode='CHANNEL_PACKED'; return i
    f=I(farbe,False); t.links.new(f.outputs[0],b.inputs['Base Color'])
    if normal: x=I(normal,True); y=t.nodes.new('ShaderNodeNormalMap'); y.inputs[0].default_value=nst; t.links.new(x.outputs[0],y.inputs[1]); t.links.new(y.outputs[0],b.inputs['Normal'])
    if maske:
        x=I(maske,True); s=t.nodes.new('ShaderNodeSeparateColor'); t.links.new(x.outputs[0],s.inputs[0]); t.links.new(s.outputs[0],b.inputs['Metallic']); q=t.nodes.new('ShaderNodeMath'); q.operation='SUBTRACT'; q.inputs[0].default_value=1; t.links.new(x.outputs[1],q.inputs[1]); t.links.new(q.outputs[0],b.inputs['Roughness'])
        mi=t.nodes.new('ShaderNodeMix'); mi.data_type='RGBA'; mi.blend_type='MULTIPLY'; mi.inputs[0].default_value=.8; t.links.new(f.outputs[0],mi.inputs[6]); t.links.new(s.outputs[1],mi.inputs[7]); t.links.new(mi.outputs[2],b.inputs['Base Color'])
    if rau is not None: b.inputs['Roughness'].default_value=rau
    return m
def netz(n,p,f,uv,m,glatt=True):
    me=bpy.data.meshes.new(n); me.from_pydata(p[:,[0,2,1]].tolist(),[],f[:,::-1].tolist()); me.shade_smooth()
    if uv is not None: l=me.uv_layers.new(); l.data.foreach_set('uv',uv[f[:,::-1].ravel()].astype(np.float32).ravel())
    o=bpy.data.objects.new(n,me); bpy.context.collection.objects.link(o); me.materials.append(m); return o
def fahrer(pose,ego=False,tex='fahrer.jpg'):
    M=welt(pose); m=bildstoff('fahrer_'+tex,f'{TEX}/{tex}',TEX+'/fahrer_normal.jpg',TEX+'/fahrer_maske.png'); obs=[]
    B=np.array([M[k]@BI[i] for i,k in enumerate(RIG)])
    for g in(['Arme','Beine'] if ego else ['Rumpf','Arme','Beine']):
        p,j,w=D[g+'_p'],D[g+'_j'],D[g+'_w']; h=np.concatenate([p,np.ones((len(p),1))],1); q=(np.einsum('nkij,nj->nki',B[j],h)*w[...,None]).sum(1)[:,:3]; obs.append(netz(g,q,D[g+'_f'],D[g+'_uv'],m))
    if not ego: obs+=kopf(M['Kopf'])
    return M,obs
HELM=np.array([0,.166,.030]); KLEINER=.94; C=SPIEL
def kopf(M):
    import trimesh; h=trimesh.load(C+'CCBY/helm.glb',process=False); V,Q,U,o=[],[],[],0
    for n in h.graph.nodes_geometry:
        T,g=h.graph[n]
        if 'Object_4' in n or g=='Object_4': continue
        m=h.geometry[g]; V.append(m.vertices@T[:3,:3].T+T[:3,3]); Q.append(m.faces[:,::-1]+o); U.append(m.visual.uv); o+=len(m.vertices)
    V=np.concatenate(V)*[-1,1,1]; Q=np.concatenate(Q); U=np.concatenate(U); c=(V.min(0)+V.max(0))/2; V=(V-c)*.275/np.ptp(V[:,0]); np.savez('helm.npz',v=V,f=Q)
    m=bildstoff('helm',C+'Texturen/helm_farbe.jpg',C+'Texturen/helm_normal.jpg',C+'Texturen/helm_maske.png'); r=[netz('helm',(V*KLEINER+HELM)@M[:3,:3].T+M[:3,3],Q,U,m)]
    if os.path.exists('brille.npz'):
        z=np.load('brille.npz',allow_pickle=True)
        for k,c,ra,me in(('rahmen','#17181c',.45,0),('polster','#101012',.95,0),('glas','#2a1206',.06,.6),('band','#f0a814',.7,0),('gummi1','#17181c',.6,0),('gummi3','#17181c',.6,0),('gesicht','#9a6a50',.6,0)):
            if k+'_v' in z: r.append(netz('b_'+k,(z[k+'_v']*KLEINER+HELM)@M[:3,:3].T+M[:3,3],z[k+'_f'],None,stoff('b_'+k,c,ra,me)))
    return r
TEILE={'rahmen':('Körper',(0,0,0)),'schwinge':('Schwinge',(0,.486,-.16)),'hinterrad':('Hinterrad',(0,.33,-.74)),'lenkung':('Lenkung',(0,.979,.30)),'gabel':('Gabel',(0,.979,.30)),'vorderrad':('Vorderrad',(0,.339,.74))}
def motorrad(M):
    if 'rahmen' not in bpy.data.objects: rad(); hebel_runter()
    S=M4=np.array([[-1,0,0,0],[0,0,1,0],[0,-1,0,0],[0,0,0,1.]]); Y=np.array([[1,0,0,0],[0,0,1,0],[0,1,0,0],[0,0,0,1.]]) # Blender-Netz -> Unity, Unity -> Blender
    for n,(k,p) in TEILE.items():
        T=np.eye(4); T[:3,3]=[-x for x in p]; bpy.data.objects[n].matrix_world=M.__class__ and __import__('mathutils').Matrix((Y@M_[k]@T@S).tolist()) if (M_:=M) else None
def aufnahme(pose,ansichten,B=700,H=None,proben=16,hintergrund=True):
    M,obs=fahrer(pose); motorrad(M); K=M['Körper']; u=lambda p:tuple((K[:3,:3]@np.array(p)+K[:3,3])[[0,2,1]])
    for n,von,auf,fov in ansichten: bild(n,u(von),u(auf),fov,B,H or B,proben)
    for o in obs: bpy.data.objects.remove(o)
if __name__=='__main__':
    leer(); himmel(hdr=HIMMEL,staerke=.55,sonne=3,dreh=(50,0,70)); boden(0)
    if len(sys.argv)>2: aufnahme(sys.argv[2],[('g1.jpg',(1.0,1.75,1.3),(0,1.62,.1),24),('g2.jpg',(0,1.7,1.9),(0,1.62,0),18),('g3.jpg',(1.2,1.8,-1.0),(0,1.6,0),24),('g4.jpg',(1.6,1.65,.1),(0,1.6,.05),22)],int(sys.argv[1]))
    else: aufnahme('ruhe',[('g1.jpg',(2.0,1.35,.55),(0,1.02,0),40),('g2.jpg',(-.75,1.75,-1.9),(0,1.1,-.1),40),('g3.jpg',(1.0,1.5,1.6),(0,1.1,0),40),('g4.jpg',(.55,1.55,.75),(.28,1.18,.18),34)],int(sys.argv[1]) if len(sys.argv)>1 else 640)
