from orte import *
import bpy, math, mathutils, os
M=mathutils
def leer():
    bpy.ops.wm.read_factory_settings(use_empty=True)
def himmel(staerke=.9, sonne=3.2, dreh=(50,0,130), hdr=None):
    w=bpy.data.worlds.new('w'); bpy.context.scene.world=w; w.use_nodes=True; n=w.node_tree.nodes; bg=n['Background']
    if hdr:
        e=n.new('ShaderNodeTexEnvironment'); e.image=bpy.data.images.load(hdr); w.node_tree.links.new(e.outputs[0],bg.inputs[0]); bg.inputs[1].default_value=staerke
    else:
        bg.inputs[0].default_value=(.55,.68,.9,1); bg.inputs[1].default_value=staerke
    l=bpy.data.lights.new('s','SUN'); l.energy=sonne; l.angle=.01; l.color=(1,.93,.82); o=bpy.data.objects.new('s',l); o.rotation_euler=[math.radians(a) for a in dreh]; bpy.context.collection.objects.link(o)
def boden(z=0):
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,z)); o=bpy.context.object; m=bpy.data.materials.new('erde'); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(.13,.085,.05,1); b.inputs['Roughness'].default_value=.95; o.data.materials.append(m)
def bild(datei, von, auf, fov=40, b=1280, h=720, proben=40):
    s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=proben; s.cycles.use_denoising=True; s.cycles.max_bounces=5; s.render.threads_mode='FIXED'; s.render.threads=4
    s.view_settings.view_transform='AgX'; s.view_settings.look='AgX - Medium High Contrast'
    c=bpy.data.cameras.new('k'); c.angle=math.radians(fov); c.clip_start=.02; o=bpy.data.objects.new('k',c); bpy.context.collection.objects.link(o); o.location=von; o.rotation_euler=(M.Vector(auf)-M.Vector(von)).to_track_quat('-Z','Y').to_euler(); s.camera=o
    s.render.resolution_x=b; s.render.resolution_y=h; s.render.image_settings.file_format='JPEG'; s.render.filepath=os.path.abspath(datei); bpy.ops.render.render(write_still=True); bpy.data.objects.remove(o)
def stoff(n,farbe,rau=.5,metall=0,mantel=0):
    m=bpy.data.materials.get(n) or bpy.data.materials.new(n); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value=(*[((c/255)/12.92 if c/255<.04045 else ((c/255+.055)/1.055)**2.4) for c in bytes.fromhex(farbe[1:])],1); b.inputs['Roughness'].default_value=rau; b.inputs['Metallic'].default_value=metall; b.inputs['Coat Weight'].default_value=mantel; return m
STOFFE=dict(schwarzmetall=('#22242a',.45,.3),chrom=('#b9bbbd',.28,1),gold=('#c08a2c',.26,1),kruemmer=('#b98a52',.34,1),kette=('#2a2a2c',.5,.8),weiss=('#e8e8e8',.32,0),gummi=('#17181a',.8,0),dunkelgrau=('#26282b',.6,0),plastik=('#1746b8',.26,0),alu=('#a8aaac',.4,1))
def rad(pfad=SPIEL+'CCBY/motorrad.glb'):
    bpy.ops.import_scene.gltf(filepath=pfad)
    for m in bpy.data.materials:
        k=m.name.split('.')[0]
        if k in STOFFE: stoff(m.name,*STOFFE[k])

def hebel_runter(grad=17):
    """Kupplungs- und Bremshebel stehen beim Motocross schräg nach unten (macht im Spiel MotocrossFuhrpark.Hebel)"""
    import numpy as np
    for o in bpy.data.objects:
        if o.name!='lenkung': continue
        for v in o.data.vertices:
            x,y,z=-v.co.x,v.co.z,-v.co.y; s=1 if x>0 else -1 # Unity-Achsen
            if abs(x)<.2: continue
            a=np.array([1,s*.06,-s*.16]); a/=np.linalg.norm(a); d=np.array([x-s*.325,y-1.165,z-.225]); l=a*(d@a); r=d-l; k=np.linalg.norm(r); t=min(1,max(0,(k-.0185)/.004))
            if t==0: continue
            w=math.radians(grad)*t; r=r*math.cos(w)+np.cross(a,r)*math.sin(w); q=l+r+np.array([s*.325,1.165,.225]); v.co=(-q[0],-q[2],q[1])
