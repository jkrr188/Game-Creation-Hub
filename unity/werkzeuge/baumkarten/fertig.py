# Macht aus den Zwischenbildern von backe.cjs die Karten für Unity: Farbe unter durchsichtige Stellen gezogen, Deckung auf die echte Fläche gebracht, dazu karten.json mit dem Verhältnis Breite zu Höhe.
# Aufruf: python3 unity/werkzeuge/baumkarten/fertig.py <Ordner der Zwischenbilder>
import sys, os, json, glob, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter as G, distance_transform_edt as D
Z = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../GameCreationHub/Assets/Spiele/motocross/Material/Modelle/baumkarten/'); liste = []
SCHNITT = .4  # wie Stoffe.SCHNITT
# Mittlere Helligkeit der Nadelbäume (linear). In den ersten Unity-Bildern waren ihre Karten viermal so dunkel wie die der eigenen Fichten und Kiefern, nahe Bäume unterscheiden sich nur um ein Drittel
ZIEL = {'fichte_gross': .043, 'fichte_mittel': .041, 'fichte_jung': .043, 'fichte_a': .042, 'fichte_b': .042, 'kiefer': .042}
def genau(al):
    # Gleiche Fläche wie der echte Baum: Die Schwelle, über der genau so viel stehen bleibt, wie die Zweige im Mittel verdecken, landet auf SCHNITT. Früher blieb fast die Hälfte zu viel stehen, die Lücken liefen zu
    ziel = al.mean(); s = np.sort(al.ravel())[::-1]; t = float(np.clip(s[int(ziel * s.size)], .2, .8)); return np.where(al < t, al / t * SCHNITT, SCHNITT + (al - t) / (1 - t) * (1 - SCHNITT))
for f in sorted(glob.glob(sys.argv[1] + '/*.png')):
    n = os.path.basename(f)[:-4]
    if n in ('hasel',) or n.endswith(('_1', '_2')): continue
    a = np.asarray(Image.open(f)).astype(float); al = a[..., 3] / 255; fest = al > .5; ort = D(~fest, return_distances=False, return_indices=True); c = a[..., :3][ort[0], ort[1]]
    if fest.mean() < .02: print(n, 'LEER, nochmal backen'); continue
    for art, soll in ZIEL.items():
        if n.replace('rep_', '').startswith(art) and (n.startswith('rep_') or art != 'fichte_jung'):
            lin = (c / 255) ** 2.2; ist = float((lin[fest] @ [.21, .72, .07]).mean()); c = (lin * soll / ist).clip(0, 1) ** (1 / 2.2) * 255; print(n, 'Helligkeit mal', round(soll / ist, 2))
    weich = np.dstack([G(c[..., i], 2) for i in range(3)]); c = np.where(fest[..., None], c, weich); al = genau(al)
    for y in (0, 512): al[y:y + 2] = 0
    c = (c // 4 * 4 + 2).clip(0, 255); al = np.round(al * 31) / 31 * 255; Image.fromarray(np.dstack([c, al]).astype('u1')).save(f'{Z}{n}_karte.png', optimize=True)
    m = fest; print(n, 'Deckung', round(float(m.mean()), 2), 'linear', ((a[..., :3][m] / 255) ** 2.2).mean(0).round(3), os.path.getsize(f'{Z}{n}_karte.png') // 1024, 'KB'); liste.append({'id': n, 'breit': json.load(open(f[:-3] + 'json'))['breit']})
json.dump({'karten': liste}, open(Z + 'karten.json', 'w'), indent=1)
