"""Kontaktbogen eines Bewegungsablaufs: folge_schau.py <folgen.json> <Größe> <folge …>. ego_<folge> zeigt den Blick aus dem Helm. Schreibt f_<folge>.jpg"""
import sys, json; import schau, ego_schau; from ego_schau import *; from PIL import Image
ALLES=json.load(open(sys.argv[1])); G=int(sys.argv[2]); TH=int(os.environ.get('FAEDEN','2'))
def welt(p):
    r={}
    for k,v in ALLES[p].items(): M=np.eye(4); M[:3,:3]=qmat(v[3:7])*[1,v[7],1]; M[:3,3]=v[:3]; r[k]=M
    return schau.finger_am_griff(r)
schau.welt=welt; SEITE=dict(whip=(-2.2,1.5,-3.0),scrub=(2.4,1.6,-2.6),anlieger=(2.6,1.3,2.8),sturz=(3.8,1.6,1.5)); AN=os.environ.get('OUTFIT','werk')
if __name__=='__main__':
    leer(); himmel(hdr=HIMMEL,staerke=.7,sonne=3,dreh=(50,0,40)); boden(0); ebene=bpy.context.object; f=outfit(AN,f'{TEX}/fahrer_{schnitt(AN)}.png',TEX+'/fahrer_teile.png',f'{TEX}/koerper_{AN}.png'); s=bpy.context.scene; motorrad_=ego_schau.motorrad
    schau.motorrad=motorrad_
    for n in sys.argv[3:]:
        ego=n.startswith('ego_'); B,H=(int(G*16/9),G) if ego else (G,G); bogen=Image.new('RGB',(B*4,H*2)); a=n.replace('ego_','')
        for k in range(8):
            M=welt(f'{n}_{k}'); K=M['Körper']; motorrad_(M); boden_=min(M['Hinterrad'][1,3],M['Vorderrad'][1,3])-.335 if a in('whoops','sprung','whip','scrub') else 0; 
            for o in bpy.data.objects:
                if o.type=='MESH' and len(o.data.vertices)==4 and not o.name.startswith('BIKE'): o.location=(K[0,3],K[2,3],min(boden_,0) if a not in('sprung','whip','scrub') else -.02)
            if ego:
                obs=[arme(M,AN),beine(M,AN)]; R_=K[:3,:3]; o=R_@np.array([0,1.60,-.50])+K[:3,3]; v=R_@np.array([0,0,1.]); v/=np.linalg.norm(v); nick=np.arcsin(v[1]); flach=np.array([v[0],0,v[2]]); flach/=np.linalg.norm(flach); w=max(min(nick-np.radians(9),nick-np.radians(4)),-9); ziel=o+flach*np.cos(w)+np.array([0,np.sin(w),0]); auf=R_@np.array([0,1.,0]); auf=auf*.4+np.array([0,1.,0])*.6
                import mathutils as mu; c=bpy.data.cameras.new('k'); c.angle=math.radians(104.5); c.clip_start=.02; co=bpy.data.objects.new('k',c); bpy.context.collection.objects.link(co); vor=ziel-o; r=np.cross(auf,vor); r/=np.linalg.norm(r); w_=np.cross(vor,r); X=np.eye(4); X[:3,0]=r[[0,2,1]]; X[:3,1]=w_[[0,2,1]]; X[:3,2]=-vor[[0,2,1]]; X[:3,3]=o[[0,2,1]]; co.matrix_world=mu.Matrix(X.tolist()); s.camera=co
                s.render.engine='CYCLES'; s.cycles.samples=8; s.cycles.use_denoising=True; s.cycles.max_bounces=3; s.render.resolution_x=B; s.render.resolution_y=H; s.render.image_settings.file_format='JPEG'
            else:
                M,obs=schau.fahrer(f'{n}_{k}',tex=f'koerper_{AN}.png'); mitte=(M['Brust'][:3,3]+K[:3,3])*.5 if a!='sturz' else M['Becken'][:3,3]*.6+K[:3,3]*.4; mitte=mitte+[0,.05,0]; von=mitte+np.array(SEITE.get(a,(3.6,.5,.4))); von[1]=max(von[1],.4); c=bpy.data.cameras.new('k'); c.angle=math.radians(36 if a!='sturz' else 46); co=bpy.data.objects.new('k',c); bpy.context.collection.objects.link(co); d=mathutils.Vector((mitte-von)[[0,2,1]].tolist()); co.location=von[[0,2,1]].tolist(); co.rotation_euler=d.to_track_quat('-Z','Y').to_euler(); s.camera=co
                s.render.engine='CYCLES'; s.cycles.samples=8; s.cycles.use_denoising=True; s.cycles.max_bounces=3; s.render.resolution_x=B; s.render.resolution_y=H; s.render.image_settings.file_format='JPEG'
            s.view_settings.view_transform='AgX'; s.view_settings.look='AgX - Medium High Contrast'; s.render.threads_mode='FIXED'; s.render.threads=TH; s.render.use_persistent_data=True; s.render.filepath=os.path.abspath(f'_f_{n}.jpg'); bpy.ops.render.render(write_still=True); bogen.paste(Image.open(f'_f_{n}.jpg'),(k%4*B,k//4*H)); [bpy.data.objects.remove(o) for o in obs]; bpy.data.objects.remove(co)
        bogen.save(f'f_{n}.jpg',quality=88); print('BOGEN',n,flush=True)
