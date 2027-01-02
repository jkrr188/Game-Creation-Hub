"""Nicht im Hub: packt die Vorlagen daten.zip und zivil.zip
daten.zip = MakeHuman (CC0) für Soldaten, Mara und Infizierte, zivil.zip = Publikum. Nur nötig, wenn eine Vorlage fehlt.
daten.py <Ordner assets des npm-Pakets ara3d-data 1.4.0> <Zielordner>   (läuft nicht im Hub, dort gibt es kein npm)
Bilder werden WebP, von den Formzielen bleiben Körperbau (Erwachsene), Kopf, Hals und Bauch."""
import gzip
import io
import json
import re
import struct
import sys
import zipfile
from pathlib import Path

import numpy as np
from PIL import Image

INHALT = {
    'daten.zip': ('outfit_male_casualsuit01 shoes_shoes03 eyes_low-poly eyebrows_eyebrow001 outfit_male_casualsuit03 outfit_male_casualsuit04 outfit_male_worksuit01',
                  'skin_middleage_caucasian_male skin_young_caucasian_male skin_young_caucasian_female skin_old_caucasian_male skin_old_caucasian_male_bare outfit_male_casualsuit01 outfit_male_casualsuit01_normal '
                  'outfit_male_casualsuit03 outfit_male_casualsuit03_normal outfit_male_casualsuit04 outfit_male_casualsuit04_normal outfit_male_worksuit01 outfit_male_worksuit01_normal outfit_shoes03 eyes_brown eyes_ice'),
    'zivil.zip': ('outfit_male_casualsuit02 outfit_male_casualsuit05 outfit_female_casualsuit01 shoes_shoes01 shoes_shoes02 shoes_shoes04 shoes_shoes05 '
                  'hair_afro01 hair_ponytail01 hair_short02 hair_short04 hair_toigo_blunt_bob hair_toigo_curled_under_bob',
                  'skin_middleage_african_female skin_middleage_caucasian_female skin_old_asian_female skin_young_african_male skin_young_asian_male outfit_female_casualsuit01 outfit_female_casualsuit01_normal '
                  'outfit_male_casualsuit02 outfit_male_casualsuit02_normal outfit_male_casualsuit05 outfit_male_casualsuit05_normal outfit_shoes01 outfit_shoes02 outfit_shoes04 outfit_shoes05 '
                  'hair_afro01 hair_ponytail01 hair_short02 hair_short04 hair_toigo_blunt_bob hair_toigo_curled_under_bob')}


def ziele(b):
    """targets.pack auf das Nötige kürzen; die Felder sind je Ziel für sich kodiert"""
    n = struct.unpack('<I', b[4:8])[0]
    kopf, d = json.loads(b[8:8 + n]), b[8 + n:]
    T = kopf['meta']['targets']
    gut = [k for k in T if (not re.search('child|height/|uncommon', k) if k.startswith('macrodetails') else k.split('/')[0] in ('head', 'nose', 'chin', 'mouth', 'cheek', 'forehead', 'eyes', 'eyebrows', 'ears', 'neck', 'stomach'))]
    i = np.concatenate([np.arange(T[k][0], T[k][0] + T[k][1]) for k in gut])
    neu, aus, o = {}, b'', 0
    for k in gut:
        neu[k] = [o, *T[k][1:]]
        o += T[k][1]
    felder = []
    for a in kopf['arrays']:
        x = np.frombuffer(d, {'Uint16Array': '<u2', 'Uint8Array': 'u1'}[a['type']], a['length'], a['offset'])[i]
        felder.append(dict(a, length=len(x), offset=len(aus)))
        aus += x.tobytes() + b'\0' * (-x.nbytes % 4)
    t = json.dumps({'meta': {**kopf['meta'], 'targets': neu}, 'arrays': felder}, separators=(',', ':')).encode()
    return b[:4] + struct.pack('<I', len(t)) + t + aus


if __name__ == '__main__':
    von, nach = Path(sys.argv[1]), Path(sys.argv[2])
    for name, (netze, bilder) in INHALT.items():
        with zipfile.ZipFile(nach / name, 'w', zipfile.ZIP_LZMA) as z:
            def lege(n, b, **k):
                z.writestr(zipfile.ZipInfo(n, (2027, 1, 1, 0, 0, 0)), b, **k)
            if name == 'daten.zip':
                lege('base.pack', gzip.decompress((von / 'base.pack').read_bytes()), compress_type=zipfile.ZIP_LZMA)
                lege('targets.pack', ziele(gzip.decompress((von / 'targets.pack').read_bytes())), compress_type=zipfile.ZIP_LZMA)
            for n in netze.split():
                lege(f'proxies/{n}.pack', gzip.decompress((von / f'proxies/{n}.pack').read_bytes()), compress_type=zipfile.ZIP_LZMA)
            for n in bilder.split():
                b = Image.open(next((von / 'textures').glob(n + '.*')))
                b = b.convert('RGBA').resize((512, 512), Image.LANCZOS) if n.startswith('hair') else b.convert('RGB')
                if re.match('skin_(middleage_caucasian_male|young_caucasian)', n):  # davon braucht es nur Kopf und Hände, den Rest verdeckt Stoff
                    w = np.asarray(b).copy()
                    weg = np.ones(w.shape[:2], bool)
                    weg[230:1800, 1380:] = weg[1600:, 700:1600] = False
                    w[weg] = w[~weg].mean(0)
                    b = Image.fromarray(w)
                a = io.BytesIO()
                b.save(a, 'WEBP', quality=60 if n.endswith('_normal') else 74, method=6)
                lege(f'textures/{n}.webp', a.getvalue(), compress_type=zipfile.ZIP_STORED)
        print(name, (nach / name).stat().st_size)
