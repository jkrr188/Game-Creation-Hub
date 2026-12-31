"""Finger am Hebel in acht Stellungen, zwei Blicke: hebel_schau.py <folgen.json> <Größe> [bilder]"""
import folge_schau as fs; from ego_schau import *; from PIL import Image
G=int(sys.argv[2]); N=[int(x) for x in (sys.argv[3] if len(sys.argv)>3 else '0,2,4,5,7').split(',')]
leer(); himmel(hdr=HIMMEL,staerke=.9,sonne=3,dreh=(50,0,40)); u=lambda q:tuple(np.asarray(q)[[0,2,1]]); o=Image.new('RGB',(G*len(N),G*2)); s=bpy.context.scene
for i,k in enumerate(N):
    M=fs.welt(f'ego_hebel_{k}'); fs.motorrad_(M) if hasattr(fs,'motorrad_') else motorrad(M); a=arme(M,'werk'); L=M['Lenkung']; h=(L@np.array([.318,.172,-.01,1]))[:3]; K=M['Körper'][:3,:3]
    for z,(d,w) in enumerate((([.12,.05,.40],20),([-.06,.34,.10],24))): bild(f'hb{z}{k}.jpg',u(h+K@np.array(d)),u(h),w,G,G,12); o.paste(Image.open(f'hb{z}{k}.jpg'),(i*G,z*G))
    bpy.data.objects.remove(a)
o.save('hebel.jpg',quality=92)
