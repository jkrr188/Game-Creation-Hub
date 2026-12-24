"""Wandelt alle EXR-Bilder der Rohdaten in PNG (8 Bit, ohne Farbraum), damit natur_bilder.py sie lesen kann."""
import sys, os, glob
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from natur import *
leer()
for p in glob.glob(ROH + '/*/textures/*.exr'):
    z = p[:-4] + '.png'
    if os.path.exists(z): continue
    b = bpy.data.images.load(p); b.colorspace_settings.name = 'Non-Color'; x = np.empty(len(b.pixels), np.float32); b.pixels.foreach_get(x)
    n = bpy.data.images.new('n', *b.size, alpha=False, float_buffer=False); n.colorspace_settings.name = 'Non-Color'; n.pixels.foreach_set(x if b.channels == 4 else x); n.filepath_raw = z; n.file_format = 'PNG'; n.save()
    bpy.data.images.remove(b); bpy.data.images.remove(n); print('PNG', z)
