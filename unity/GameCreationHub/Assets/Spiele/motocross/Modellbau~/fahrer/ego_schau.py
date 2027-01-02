"""Ego-Bild wie im Spiel: Kamera aus Helmsicht.cs. Aufruf: ego_schau.py <Höhe> <Pose …> (roh = graue Hand)"""
import sys; from schau import *
def kamera(M,l=None):
    K=M['Körper']; o=(K[:3,:3]@np.array([0,1.60,-.50])+K[:3,3]); return o
def lehm(n,p,f,farbe='#8a8f98'): 
    return netz(n,p,f,None,stoff('lehm'+farbe,farbe,.6))

import re, mathutils
def motorrad(M,datei='donner.blend'):
    """Neues Motorrad aus bikeblend.py, jedes Teil in seiner Lage"""
    da=[o for o in bpy.data.objects if o.name.startswith('BIKE|')]
    if not da:
        with bpy.data.libraries.load(datei) as (a,b): b.objects=list(a.objects)
        da=[o for o in b.objects if o]; [bpy.context.collection.objects.link(o) for o in da]
    Y=np.eye(4)[[0,2,1,3]]
    for o in da: k,p=TEILE['rahmen' if '|koerper|' in o.name else o.name.split('|')[1]]; T=np.eye(4); T[:3,3]=[-x for x in p]; o.matrix_world=mathutils.Matrix((Y@M[k]@T@Y).tolist())
def outfit(oid,schnitt_datei,teile_datei,ziel):
    """Mischt das Farbbild wie Shader/Kleid.shader"""
    t=open(SPIEL+'Laufzeit/Outfits.cs').read(); b=t[t.index(f'id = "{oid}"'):]; b=b[:b.index('            },')]; lin=lambda h:np.array([(c/255/12.92 if c<10.3 else ((c/255+.055)/1.055)**2.4) for c in bytes.fromhex(h[1:])])
    F=[]; 
    for k in('trikot','hose','handschuh','stiefel','helm'):
        z=re.search(k+r' = new\((.*?)\)',b).group(1).split(', '); z=[{'null0':'#1a4aac','null1':'#f0a814'}[f'null{i}'] if c=='null' else c.strip('"') for i,c in enumerate(z)]; F.append([lin(c) for c in z])
    from PIL import Image
    w=np.asarray(Image.open(schnitt_datei)).astype(float)/255; g=w.shape[0]; T=np.clip(np.round(np.asarray(Image.open(teile_datei).convert('L').resize((g,g),0))/40.),0,4).astype(int); F=np.array(F)[T]; a=w[...,3:]; w=w[...,:3]/np.maximum(1,w[...,:3].sum(-1,keepdims=True)); c=(F[...,:3,:]*w[...,None]).sum(-2)+F[...,3,:]*(1-w.sum(-1,keepdims=True)); c=np.where(T[...,None]<3,(c+(c@np.array([.2126,.7152,.0722])[:,None]-c)*.18)*.86,c); c*=np.clip(.25+a*1.5,0,1); d=np.clip(a*2-1,0,1); c=c*(1-d)+np.array([.216,.133,.069])*d
    Image.fromarray((np.where(c<.0031308,c*12.92,1.055*c**(1/2.4)-.055)*255+.5).astype(np.uint8)).save(ziel); return ziel
def schnitt(oid): t=open(SPIEL+'Laufzeit/Outfits.cs').read(); b=t[t.index(f'id = "{oid}"'):]; b=b[:b.index('            },')]; return 'retro' if 'Stoffmuster.Retro' in b else 'karo' if 'Stoffmuster.Karo' in b else 'rennen'
def arme(M,oid='werk'):
    Z=np.load('fahrer_arme.npz'); B=np.array([M[str(k)]@np.linalg.inv(b) for k,b in zip(Z['rig'],Z['bind'])]); p,j,w=Z['p'],Z['j'],Z['w']; h=np.c_[p,np.ones(len(p))]; q=(np.einsum('nkij,nj->nki',B[j],h)*w[...,None]).sum(1)[:,:3]
    f=outfit(oid,f'{TEX}/fahrer_arme_{schnitt(oid)}.png',TEX+'/fahrer_arme_teile.png',f'{TEX}/arme_{oid}.png'); m=bildstoff('arme_'+oid,f,TEX+'/fahrer_arme_normal.jpg',TEX+'/fahrer_arme_maske.png'); return netz('arme',q,Z['f'],Z['uv'],m)
GEWEBE=72 # wie in Editor/MotocrossFahrer.cs
def gewebe(m,oft):
    """Fadenmuster wie _DetailMap im Spiel"""
    if m.get('gewebe'): return
    m['gewebe']=1; t=m.node_tree; b=t.nodes['Principled BSDF']; uv=t.nodes.new('ShaderNodeTexCoord'); k=t.nodes.new('ShaderNodeMapping'); k.inputs['Scale'].default_value=(oft,)*3; i=t.nodes.new('ShaderNodeTexImage'); i.image=bpy.data.images.load(SPIEL+'Texturen/fahrer_gewebe.png',check_existing=True); i.image.colorspace_settings.name='Non-Color'; i.image.alpha_mode='CHANNEL_PACKED'; s=t.nodes.new('ShaderNodeSeparateColor'); u=t.nodes.new('ShaderNodeBump'); u.inputs['Strength'].default_value=.3; u.inputs['Distance'].default_value=.0008
    t.links.new(uv.outputs['UV'],k.inputs[0]); t.links.new(k.outputs[0],i.inputs[0]); t.links.new(i.outputs[0],s.inputs[0]); t.links.new(s.outputs[0],u.inputs['Height']); alt=b.inputs['Normal'].links[0].from_socket; t.links.new(alt,u.inputs['Normal']); t.links.new(u.outputs[0],b.inputs['Normal'])
def beine(M,oid): # die Beine bleiben im Spiel auch aus dem Helm sichtbar
    f=outfit(oid,f'{TEX}/fahrer_{schnitt(oid)}.png',TEX+'/fahrer_teile.png',f'{TEX}/koerper_{oid}.png'); m=bildstoff('beine_'+oid,f,TEX+'/fahrer_normal.jpg',TEX+'/fahrer_maske.png'); gewebe(m,GEWEBE); B=np.array([M[k]@BI[i] for i,k in enumerate(RIG)]); p,j,w=D['Beine_p'],D['Beine_j'],D['Beine_w']; h=np.c_[p,np.ones(len(p))]; q=(np.einsum('nkij,nj->nki',B[j],h)*w[...,None]).sum(1)[:,:3]; return netz('beine',q,D['Beine_f'],D['Beine_uv'],m)
if __name__=='__main__':
    """ego_schau.py <Höhe> <pose[:outfit]> …"""
    B=int(sys.argv[1]); leer(); himmel(hdr=HIMMEL,staerke=.55,sonne=3,dreh=(50,0,40)); boden(0); u=lambda q:tuple(np.asarray(q)[[0,2,1]])
    for a in sys.argv[2:]:
        pose,_,oid=a.partition(':'); oid=oid or 'werk'; M=welt(pose); motorrad(M); K=M['Körper']; ob=arme(M,oid); beine_=beine(M,oid); R_=K[:3,:3]; o=kamera(M); H=M['Hand rechts'][:3,3]; n=pose+'_'+oid
        kipp=dict(ego_kurve=-.70,ego_anlieger=.6,ego_whip=-.75,ego_scrub=1.05).get(pose,0); o=R_@(np.array([0,1.60,-.50])+[np.clip(kipp,-1,1)*.16,0,0])+K[:3,3]; vor=R_@np.array([0,-.158,.98]); auf=R_@np.array([0,1.,0]); 
        import mathutils as mu
        c=bpy.data.cameras.new('k'); c.angle=math.radians(104.5); c.clip_start=.02; vor=R_@np.array([0,-.62,.78]) if os.environ.get('RUNTER') else vor; co=bpy.data.objects.new('k',c); bpy.context.collection.objects.link(co); r=np.cross(auf,vor); r/=np.linalg.norm(r); w=R_@np.array([np.sin(kipp*.6)*1.,np.cos(kipp*.6),0]); r=np.cross(w,vor); r/=np.linalg.norm(r); w=np.cross(vor,r); X=np.eye(4); X[:3,0]=r[[0,2,1]]; X[:3,1]=w[[0,2,1]]; X[:3,2]=-vor[[0,2,1]]; X[:3,3]=o[[0,2,1]]; co.matrix_world=mu.Matrix(X.tolist())
        s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=16; s.cycles.use_denoising=True; s.cycles.max_bounces=4; s.render.threads_mode='FIXED'; s.render.threads=2; s.view_settings.view_transform='AgX'; s.view_settings.look='AgX - Medium High Contrast'; s.camera=co; s.render.resolution_x=int(B*16/9); s.render.resolution_y=B; s.render.image_settings.file_format='JPEG'; s.render.filepath=os.path.abspath(f'e_{n}.jpg'); bpy.ops.render.render(write_still=True); bpy.data.objects.remove(co)
        if '-nah' in os.environ.get('NAH',''): bild(f'n_{n}.jpg',u(o),u(H+[.03,.03,-.13]),36,B,B,16)
        bpy.data.objects.remove(ob); bpy.data.objects.remove(beine_)
