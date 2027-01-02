import sys; from schau import *
leer(); himmel(hdr=HIMMEL,staerke=.55,sonne=3,dreh=(50,0,70)); boden(-3)
ego=sys.argv[1]=='ego'; B=int(sys.argv[2])
for n in sys.argv[3:]:
    M,obs=fahrer(n,ego=ego); motorrad(M); K=M['Körper']
    u=lambda p:tuple((K[:3,:3]@np.array(p)+K[:3,3])[[0,2,1]])
    if ego:
        # Auge wie Helmsicht: vor dem Kopf, Blick nach vorn unten
        bild(n+'_e.jpg',u((0,1.62,-.42)),u((0,1.62-.231,.58)),98.6,int(B*1.6),B,14)
    else: bild(n+'_v.jpg',u((-1.1,1.75,-2.5)),u((0,.95,0)),42,B,B,12); bild(n+'_s.jpg',u((2.5,1.2,.9)),u((0,.95,0)),42,B,B,12)
    for o in obs: bpy.data.objects.remove(o)
