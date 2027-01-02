"""Fahrer von außen im Outfit: zschau.py <Größe> <pose:outfit> …"""
import sys; from ego_schau import *
def koerperbild(oid): return outfit(oid,f'{TEX}/fahrer_{schnitt(oid)}.png',TEX+'/fahrer_teile.png',f'{TEX}/koerper_{oid}.png')
EX=dict(Panzer=[('panzer','#1d1f23',.55),('gurt','#101114',.8)],Nackenschutz=[('panzer','#1d1f23',.55)],Rucksack=[('rucksack','#2c2f27',.85),('gurt','#101114',.8)])
def block(oid): t=open(SPIEL+'Laufzeit/Outfits.cs').read(); b=t[t.index(f'id = "{oid}"'):]; return b[:b.index('            },')]
def anziehen(pose,oid):
    """Ganzer Fahrer im Outfit, mit Helm und Extras. Gibt (Knochen, Objekte)"""
    koerperbild(oid); M,obs=fahrer(pose,tex=f'koerper_{oid}.png'); b=block(oid); h=next(o for o in obs if o.name.startswith('helm')); z=np.load('zusatz.npz')
    h.data.materials[0]=bildstoff('helm_'+oid,outfit(oid,TEX+'/helm_muster.png',TEX+'/helm_teile.png',f'{TEX}/helm_{oid}.png'),SPIEL+'Texturen/helm_normal.jpg',SPIEL+'Texturen/helm_maske.png')
    for e,l in EX.items():
        if 'Extra.'+e not in b: continue
        for mat,c,r in l: v=z[f'{e}_{mat}_v']; T=M['Brust']; obs.append(netz('x',v@T[:3,:3].T+T[:3,3],z[f'{e}_{mat}_f'],None,stoff('x'+mat,c,r)))
    return M,obs
if __name__=='__main__':
    B=int(sys.argv[1]); leer(); himmel(hdr=HIMMEL,staerke=.55,sonne=3,dreh=(50,0,40)); boden(0)
    for a in sys.argv[2:]:
        pose,_,oid=a.partition(':'); M,obs=anziehen(pose,oid); motorrad(M); K=M['Körper']
        u=lambda p:tuple((K[:3,:3]@np.array(p)+K[:3,3])[[0,2,1]])
        bild(f'o_{oid}_h.jpg',u((-1.1,1.75,-2.1)),u((0,1.1,0)),33,B,B,12); bild(f'o_{oid}_v.jpg',u((1.7,1.35,1.5)),u((0,1.05,0)),36,B,B,12)
        for o in obs: bpy.data.objects.remove(o)
