"""Fahrer von außen aus 3 bis 5 m: aussen.py <folgen.json> <Breite> <outfit> <bild:seite …>, seite = hinten, vorn, quer. Schreibt a_<bild>_<seite>.jpg"""
import folge_schau as fs, ego_schau, schau; from ego_schau import *
B=int(sys.argv[2]); AN=sys.argv[3]; VON=dict(hinten=(1.9,.55,-3.6),vorn=(1.7,.35,3.6),quer=(3.6,.3,.3)); leer(); himmel(hdr=HIMMEL,staerke=.8,sonne=3.2,dreh=(50,0,40)); boden(0); s=bpy.context.scene; f=outfit(AN,f'{TEX}/fahrer_{schnitt(AN)}.png',TEX+'/fahrer_teile.png',f'{TEX}/koerper_{AN}.png')
for a in sys.argv[4:]:
    n,se=a.split(':'); M=fs.welt(n); ego_schau.motorrad(M); M,obs=schau.fahrer(n,tex=f'koerper_{AN}.png'); K=M['Körper']; m=(M['Brust'][:3,3]*.6+K[:3,3]*.4)+[0,.06,0]; v=m+K[:3,:3]@np.array(VON[se]); v[1]=max(v[1],.4); u=lambda q:tuple(np.asarray(q)[[0,2,1]])
    s.render.threads_mode='FIXED'; s.render.threads=3; bild(f'a_{n}_{se}.jpg',u(v),u(m),46,B,B*9//16,20); [bpy.data.objects.remove(o) for o in obs]
