"""Vorschau des Schlamms am Fahrer, gerechnet wie LayeredLitData.hlsl (_DENSITY_MODE): Gewicht = 20·(Menge − (1 − Maske))"""
import numpy as np; from PIL import Image; from schau import *
f=np.asarray(Image.open(TEX+'/fahrer.jpg')).astype(float); m=np.asarray(Image.open(TEX+'/fahrer_schlamm.jpg').convert('L').resize(f.shape[1::-1],Image.BILINEAR))[...,None]/255.; e=np.asarray(Image.open(BASIS+'/assets/library/gelaende/schlamm_nass/color.jpg').convert('RGB').resize((420,420))).astype(float)*[1.05,.99,.93]; e=np.tile(e,(5,5,1))[:f.shape[0],:f.shape[1]]
leer(); himmel(hdr=HIMMEL,staerke=.55,sonne=3,dreh=(50,0,70)); boden(-3)
for g in(.22,.5,.74):
    w=np.clip(20*(g-(1-m)),0,1); print(g,'bedeckt',w.mean().round(2)); Image.fromarray((f*(1-w)+e*w).clip(0,255).astype(np.uint8)).save(f'{TEX}/matsch{g}.jpg',quality=90)
    M,obs=fahrer('ruhe',tex=f'matsch{g}.jpg'); motorrad(M); K=M['Körper']; u=lambda p:tuple((K[:3,:3]@np.array(p)+K[:3,3])[[0,2,1]]); bild(f'm{g}.jpg',u((1.9,1.3,-1.6)),u((0,.95,0)),40,600,700,12)
    for o in obs: bpy.data.objects.remove(o)
