"""Umgebungsschatten der hohen Fassung je Ecke (Cycles), beide Körperseiten zusammen, damit sich Arme und Beine gegenseitig abdunkeln"""
from orte import *
import bpy, numpy as np, pickle
hoch,tief,Z,R,RIG=pickle.load(open('teile.pkl','rb')); bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=24; w=bpy.data.worlds.new('w'); s.world=w; w.light_settings.distance=.22
obs=[]
def netz(n,p,f):
    me=bpy.data.meshes.new(n); me.from_pydata(p[:,[0,2,1]].tolist(),[],f.tolist()); me.shade_smooth(); o=bpy.data.objects.new(n,me); s.collection.objects.link(o); me.materials.append(m); return o
m=bpy.data.materials.new('m')
for t in hoch:
    p,f=t['p'],t['f']; a,b,c=[p[f[:,i]] for i in range(3)]
    if (np.cross(b-a,c-a)*(a-p.mean(0))).sum()>0: f=f[:,::-1] # y/z getauscht dreht die Reihenfolge
    o=netz(t['id'],p,f); o.data.color_attributes.new('ao','FLOAT_COLOR','POINT'); obs.append((t['id'],o))
    if t['id'].startswith('stiefel') or t['id']=='handschuh': netz('sp',p*[-1,1,1],f[:,::-1])
r={}
for n,o in obs:
    if n in('stiefel_leder',): pass
    for q in bpy.context.selected_objects: q.select_set(False)
    o.select_set(True); bpy.context.view_layer.objects.active=o; bpy.ops.object.bake(type='AO',target='VERTEX_COLORS'); c=np.zeros(len(o.data.vertices)*4,np.float32); o.data.color_attributes['ao'].data.foreach_get('color',c); r[n]=c.reshape(-1,4)[:,0]; print(n,r[n].mean(),flush=True)
np.savez('ao.npz',**r)
