"""Gemeinsames für die Derby-Autos: Quellen, Bilder lesen und schreiben, Alterung (Rost, Dreck), Teile trennen. Änderungen treffen alle Autos."""
import os
from pathlib import Path

import numpy as np
from PIL import Image

from glb import Datei, schreibe, stuecke  # noqa: F401  (für die auto_*.py)
from malen import *  # noqa: F401,F403
from malen import dreiseitig, misch, rausch, weich

HIER = Path(__file__).resolve().parent
SPIEL = Path(os.environ.get('MODELL_SPIEL') or HIER.parent)
QUELLE = str(Path.home() / '.cache/game-creation-hub/schrott-derby')  # füllt der Hub nach quellen.json
ZIEL = str(SPIEL)
G = 2048  # Kante der Lackbilder, setzt autos.py --kante
NUR_FORM = False  # autos.py --form: nur das .glb, Bilder bleiben
BIB = str(HIER.parents[5] / 'assets/library') + '/'


class Fertig(Exception):
    """Abbruch nach dem .glb (--form)"""


def modell(name, teile):
    """Schreibt Modelle/<name>.glb und nennt die Dreiecke"""
    schreibe(f'{ZIEL}/Modelle/{name}.glb', teile)
    print(name, {t['name']: sum(len(n['I']) for n in t['netze']) for t in teile}, 'zusammen', sum(len(n['I']) for t in teile for n in t['netze']))
    if NUR_FORM:
        raise Fertig


lin = lambda pfad, g: np.asarray(Image.open(pfad).convert('RGB').resize((g, g), Image.LANCZOS)).astype(np.float32) / 255
ROST = lin(BIB + 'aussen/rost/color.jpg', 1024); LEHM = np.array([.46, .36, .26], np.float32)

def bilder(d, mat, g):
    m = next(q for q in d.j['materials'] if q['name'] == mat); pb = m['pbrMetallicRoughness']; f = lambda t: np.asarray(d.bild(t['index']).resize((g, g), Image.LANCZOS)).astype(np.float32) / 255
    farbe = f(pb['baseColorTexture']); mr = f(pb['metallicRoughnessTexture']); ao = f(m['occlusionTexture'])[..., 0] if 'occlusionTexture' in m else np.ones((g, g), np.float32)
    return farbe, d.bild(m['normalTexture']['index']), ao, mr[..., 1] * pb.get('roughnessFactor', 1), mr[..., 2] * pb.get('metallicFactor', 1)
def ab(name, farbe, normal, ao, rauh, metall, g=None, ng=None):
    g = g or farbe.shape[0]; z = f'{ZIEL}/Texturen/{name}_'; Image.fromarray((np.clip(farbe, 0, 1) * 255).astype(np.uint8)).resize((g, g), Image.LANCZOS).save(z + 'farbe_2k.jpg', quality=84)
    arm = np.stack([ao, rauh, metall], -1); Image.fromarray((np.clip(arm, 0, 1) * 255).astype(np.uint8)).resize((min(g, 1024),) * 2, Image.LANCZOS).save(z + 'arm_2k.jpg', quality=82)
    if normal is not None: normal.resize((ng or min(g, normal.size[0]),) * 2, Image.LANCZOS).save(z + 'nor_gl_2k.jpg', quality=84)

def altern(p, n, farbe, rauh, metall, rost=.5, dreck=.5, saat=1, unten=.75):
    """Rost frisst sich von unten und an Flecken durch den Lack, Dreck spritzt von den Rädern hoch"""
    y = p[..., 1]; gross = rausch(p, .42, saat, 5); fein = rausch(p, .035, saat + 5, 3)
    kante = gross * .62 + fein * .38 + .16 * weich(unten, .25, y) + .05 * weich(.7, 1, n[..., 1]) - .30 + rost * .22
    r = weich(.42, .47, kante); rand = weich(.36, .42, kante) * (1 - r)
    f = misch(farbe, farbe * .45 + np.array([.10, .05, .03]), rand * .8); rt = dreiseitig(ROST, p, n, .8); rt = (rt * .72 + rt.mean(-1, keepdims=True) * .28) * (.34 + .52 * gross[..., None]); f = misch(f, rt, r); rauh = rauh + (.86 - rauh) * r + .15 * rand; metall = metall * (1 - r) + .25 * r
    kratz = weich(.72, .78, rausch(p * np.array([1, 1, .10]), .025, saat + 9, 2)) * .35 * (1 - r); f = misch(f, f * .5 + .28, kratz)
    d = np.clip(dreck * (weich(.95, .15, y) * .95 + .35 * weich(.5, 1, n[..., 1])) * weich(.25, .75, rausch(p, .22, saat + 13, 4) + .25 * weich(.8, .2, y)), 0, .92); f = misch(f, LEHM * (.7 + .5 * fein[..., None]), d); rauh = rauh + (.95 - rauh) * d; metall = metall * (1 - d)
    return f, np.clip(rauh, .12, 1), np.clip(metall, 0, 1)

def teil(name, netze, ort=(0, 0, 0)): return dict(name=name, ort=np.array(ort, float), netze=netze)
def wahl(n, m): return dict(n, I=n['I'][m])
def mitte(n): return n['P'][n['I']].mean(1)
def normale(n): return n['N'][n['I']].mean(1)
def kasten(n, a, b):
    """Zusammenhängende Stücke, die ganz im Kasten liegen → Auswahl je Dreieck"""
    l, c = stuecke(n); m = np.zeros(len(l), bool); ecken = n['P'][n['I']]; lo = np.full((c, 3), 1e9); hi = -lo; np.minimum.at(lo, l, ecken.min(1)); np.maximum.at(hi, l, ecken.max(1)); ok = (lo >= np.array(a)).all(1) & (hi <= np.array(b)).all(1); return ok[l]
def wandel(teile, f):
    for t in teile:
        v = t['P'] + t['N'] * 1e-3; t['P'], w = f(t['P'], t['name']), f(v, t['name']); q = w - t['P']; t['N'] = q / (np.linalg.norm(q, axis=1, keepdims=True) + 1e-12)
def spiegeln_noetig(t):  # Reihenfolge der Ecken an die Normalen anpassen
    P = t['P'][t['I']]; k = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); s = (k * t['N'][t['I']].sum(1)).sum(1); return (s < 0).mean() > .5
