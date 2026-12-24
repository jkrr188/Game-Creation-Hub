"""Legt die Einzelbilder aus natur_tafel.py zu Vorschau-Tafeln zusammen: natur_vorschau.py <ordner mit <id>.jpg>"""
import sys, os
from PIL import Image, ImageDraw, ImageFont
Z = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../../docs/bilder/repertoire')); os.makedirs(Z, exist_ok=True)
T = {'natur-nadelbaeume': 'fichte_gross fichte_mittel fichte_jung kiefer_gross', 'natur-laubbaeume': 'laubbaum_gross laubbaum_schlank busch_laub busch_dunkel',
     'natur-gras-kraeuter': 'gras_kurz gras_hoch gras_trocken farn brennnessel wildkraut loewenzahn scharbockskraut wegerich', 'natur-felsen': 'fels_moos fels_moos_klein fels_trocken felswand_hoch felswand_breit', 'natur-totholz': 'baumstumpf totholz wurzelstock aeste_boden'}
f = ImageFont.load_default(20)
for name, ids in T.items():
    b = [(i, Image.open(f'{sys.argv[1]}/{i}.jpg').convert('RGB')) for i in ids.split() if os.path.exists(f'{sys.argv[1]}/{i}.jpg')]
    if not b: continue
    B = 1600; b = [(i, x.resize((B, round(x.height * B / x.width)))) for i, x in b]; S = Image.new('RGB', (B, sum(x.height + 30 for _, x in b)), (24, 26, 30)); y = 0
    for i, x in b: ImageDraw.Draw(S).text((10, y + 3), i, fill=(235, 235, 235), font=f); S.paste(x, (0, y + 30)); y += x.height + 30
    q = 88
    while True:
        S.save(f'{Z}/{name}.jpg', quality=q, optimize=True)
        if os.path.getsize(f'{Z}/{name}.jpg') < 490000: break
        q -= 6
    print(name, S.size, q)
