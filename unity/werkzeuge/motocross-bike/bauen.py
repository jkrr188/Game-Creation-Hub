"""Baut Bike/bike.glb (Formen aller Bikes und Tuning-Teile, nah, mittel und fern) aus teile.py. Bilder malt dekor.py, Vorschau macht schau.py.
Braucht Python mit bpy (Blender), numpy, scipy, pillow, dazu für das Dekor node mit playwright und die Schrift Inter.
Aufruf: python3 bauen.py; danach zählt es Dreiecke und Zeichenaufrufe je Bike"""
import sys, pathlib, json; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from teile import *
BIKE = pathlib.Path(__file__).resolve().parents[2] / 'GameCreationHub/Assets/Spiele/motocross/Bike'; GLEICH = json.loads((BIKE / 'stoffe.json').read_text())['gleich']

# In der Ferne genügen wenige Stoffe
FERN = {m: 'dunkel' for m in 'leitung russ griff sitz deckel kappe schwarz glas knopf_rot knopf_gruen akku felge lamelle'.split()} | {m: 'alu' for m in 'stahl chrom guss topf anlauf birne kette glied feder titan'.split()}

MITTEL = {m: 'dunkel' for m in 'leitung russ griff kappe glas knopf_rot knopf_gruen schwarz deckel gummi_'.split()} | {m: 'stahl' for m in 'chrom titan kette glied alu'.split()}


def fasse(liste, stufe):
    """Was immer zusammen zu sehen ist, wird je Bike ein Netz: weniger Zeichenaufrufe"""
    o = {}
    for wo, bikes, steck, arten, N in liste:
        extra = getattr(N, 'extra', ''); ziele = [((b,), N) for b in (bikes or BIKES)] if wo == 'koerper' and not arten else [(bikes, N)]
        for b, n in ziele:
            k = (wo, b, steck if arten else '', arten, extra); z = o.setdefault(k, Netz('')); z.dazu(n); z.namen = getattr(z, 'namen', []) + [n.name]
    r = []
    for (wo, b, steck, arten, extra), n in o.items():
        t = {}
        for m, l in n.t.items(): m = GLEICH.get(m, m); t.setdefault({1: {}, .5: MITTEL, 0: FERN}[stufe].get(m, m), []).extend(l)
        n.t = t; name = wo if len(n.namen) > 3 else '+'.join(dict.fromkeys(n.namen)); n.name = '|'.join([wo, ','.join(b), steck, ','.join(arten), STUFE[stufe], name] + [extra] * bool(extra)); r.append(n)
    return r


if __name__ == '__main__':
    alle = [n for st in STUFE for n in fasse(motorrad(st), st)]; glb(BIKE / 'bike.glb', alle); print((BIKE / 'bike.glb').stat().st_size // 1000, 'KB,', len(alle), 'Netze')
    for b in BIKES:
        for st in STUFE.values():
            q = [n for n in alle for w in [n.name.split('|')] if w[4] == st and (not w[1] or b in w[1].split(',')) and (not w[3] or 'serie' in w[3].split(',')) and w[-1][:7] not in ('kette:1', 'kette:2')]; print(b, st, sum(n.dreiecke() for n in q), 'Dreiecke,', sum(len(n.t) for n in q), 'Zeichenaufrufe')
