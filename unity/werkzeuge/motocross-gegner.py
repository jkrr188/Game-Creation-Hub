#!/usr/bin/env python3
"""Kleidung, Helm, Plastik und Nummernschild der fünf Gegner in ihrer Farbe (je 256–512 Pixel).
Nimmt die Muster aus motocross-texturen.py und die Fahrerfarben aus Laufzeit/Feld.cs. Aufruf: python3 unity/werkzeuge/motocross-gegner.py"""
import pathlib, re
import numpy as np
from PIL import Image, ImageDraw
HIER = pathlib.Path(__file__).resolve().parent
quelle = (HIER / 'motocross-texturen.py').read_text().split('if len(sys.argv) > 1')[0]
# Das Original malt fest eine 7 in Hell mit dunklem Rand
quelle = quelle.replace("'7'", 'NUMMER').replace('i.paste(DUNKEL, (m - 260', 'i.paste(RAND, (m - 260').replace('i.paste(HELL, (m - 260', 'i.paste(ZAHL, (m - 260').replace('fill=(24, 74, 172)', 'fill=OCKER').replace('font=schrift(g), fill=255', 'font=schrift(int(g * (1 if len(NUMMER) == 1 else .72))), fill=255')
g = dict(__file__=str(HIER / 'motocross-texturen.py')); exec(quelle, g)
ALT, ZIEL = g['T'], g['T'] / 'gegner'; ZIEL.mkdir(exist_ok=True); KLEIN = pathlib.Path('/tmp/gegner-texturen'); KLEIN.mkdir(exist_ok=True); g['T'] = KLEIN
def rgb(h): return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))
feld = (ALT.parent / 'Laufzeit/Feld.cs').read_text(); fahrer = [(int(n), rgb(f), rgb(a)) for n, f, a in re.findall(r'nummer = (\d+), farbe = "(#\w+)", akzent = "(#\w+)"', feld)]; assert len(fahrer) == 5
tief = g['falten']()
helm = np.asarray(Image.open(ALT / 'helm_farbe.jpg').convert('RGB')).astype(float); hr, hg, hb = helm[..., 0], helm[..., 1], helm[..., 2]
blau = np.clip((hb - np.maximum(hr, hg)) / 60, 0, 1)[..., None]; ocker = np.clip((np.minimum(hr, hg) - hb) / 90, 0, 1)[..., None]
plastik = np.asarray(Image.open(ALT / 'schmutz_plastik.jpg').convert('RGB').resize((512, 512), Image.LANCZOS)).astype(float); schmutz = np.clip((plastik[..., 0] - plastik[..., 2] + 125) / 150, 0, 1)[..., None]
for nr, farbe, akzent in fahrer:
    hell = sum(farbe) > 560; g.update(NUMMER=str(nr), BLAU=farbe, OCKER=akzent, ZAHL=g['DUNKEL'] if hell else g['HELL'], RAND=g['HELL'] if hell else g['DUNKEL'])
    g['trikot'](); g['kleidung'](tief)
    for n, k in (('trikot', 512), ('aermel', 256), ('oberarm', 256), ('hose', 256)): Image.open(KLEIN / f'{n}.jpg').resize((k, k), Image.LANCZOS).save(ZIEL / f'{nr}_{n}.jpg', quality=88)
    f = np.array(farbe, float); a = np.array(akzent, float)
    o = helm * (1 - blau) + f * (hb[..., None] / 150).clip(.35, 1.25) * blau; o = o * (1 - ocker) + a * (hr[..., None] / 245).clip(.35, 1.05) * ocker
    Image.fromarray(o.clip(0, 255).astype(np.uint8)).resize((512, 512), Image.LANCZOS).save(ZIEL / f'{nr}_helm.jpg', quality=88)
    o = f * .94 * (1 - schmutz) + np.array([84, 57, 38]) * schmutz; Image.fromarray(o.clip(0, 255).astype(np.uint8)).save(ZIEL / f'{nr}_plastik.jpg', quality=86)
    s = Image.new('RGB', (256, 256), (222, 223, 224)); d = ImageDraw.Draw(s); d.text((128, 128), str(nr), font=g['schrift'](150 if nr < 10 else 116), fill=(16, 17, 20), anchor='mm')
    weiss = np.asarray(Image.open(ALT / 'schmutz_weiss.jpg').convert('RGB').crop((300, 700, 1100, 1500)).resize((256, 256), Image.LANCZOS)).astype(float) / 228; Image.fromarray((np.asarray(s) * weiss).clip(0, 255).astype(np.uint8)).save(ZIEL / f'{nr}_nummer.jpg', quality=88)
print('fertig:', sum(p.stat().st_size for p in ZIEL.glob('*.jpg')) // 1024, 'kB')
