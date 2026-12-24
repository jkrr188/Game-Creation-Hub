#!/usr/bin/env python3
"""Misst Poly-Haven-Himmel (CC0) aus und malt Vorschau-Tafeln.
   python3 unity/werkzeuge/repertoire/himmel.py messen [hdriId …]        Sonne, Lux, Farbe als JSON-Zeilen (ohne Angabe: alle der Auswahl)
   python3 unity/werkzeuge/repertoire/himmel.py bogen <ziel.jpg> <id> …  Kontaktbogen zum Aussuchen
   python3 unity/werkzeuge/repertoire/himmel.py tafel                    docs/bilder/repertoire/himmel.jpg aus auswahl-himmel.json
   python3 unity/werkzeuge/repertoire/himmel.py pruefen                  Sonnenstand der Auswahl gegen die 4k-Bilder prüfen
Die Bilder liegen in /tmp/rep-cache/himmel/hdr1k/ und hdr4k/ und werden bei Bedarf geladen.

u = Stelle der Sonne im Bild (0 links, 1 rechts, Bildmitte 0,5 liegt in Unity nach +Z), hoehe = Grad über dem Horizont.
bildLux = Beleuchtungsstärke einer waagrechten Fläche, wenn das Bild unverändert leuchtet (Himmel und Sonne), himmelRest = davon ohne Sonnenscheibe,
kappe = Leuchtdichte, auf die man die eingebaute Sonne begrenzt (None = keine), luxGekappt = bildLux danach."""
import json
import os
import sys
import urllib.request
import numpy as np
from PIL import Image, ImageDraw, ImageFont

WURZEL = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../..')
AUSWAHL = os.path.join(WURZEL, 'tools/unity/repertoire/auswahl-himmel.json')
TAFEL = os.path.join(WURZEL, 'docs/bilder/repertoire/himmel.jpg')
CACHE = '/tmp/rep-cache/himmel/hdr'  # + 1k oder 4k
HELL = np.array([.2126, .7152, .0722], np.float32)


def hole(name, stufe='1k'):
    pfad = os.path.join(CACHE + stufe, name + '.hdr')
    if not os.path.exists(pfad) or not os.path.getsize(pfad):
        os.makedirs(CACHE + stufe, exist_ok=True)
        r = urllib.request.Request(f'https://dl.polyhaven.org/file/ph-assets/HDRIs/hdr/{stufe}/{name}_{stufe}.hdr', headers={'User-Agent': 'asset-fetch/1.0'})
        with urllib.request.urlopen(r, timeout=120) as q: daten = q.read()
        with open(pfad, 'wb') as f: f.write(daten)
    return pfad


def lies_hdr(pfad):
    """Radiance-Bild (RGBE, neue Lauflängen-Kodierung) → float32 [h, w, 3]"""
    b = open(pfad, 'rb').read(); o = 0
    while True:
        e = b.index(b'\n', o); zeile = b[o:e]; o = e + 1
        if zeile.startswith(b'-Y'): break
        if o > 4096: raise ValueError('kein -Y im Kopf: ' + pfad)
    t = zeile.split(); h, w = int(t[1]), int(t[3]); aus = np.zeros((h, 4, w), np.uint8)
    for y in range(h):
        if b[o] != 2 or b[o + 1] != 2: raise ValueError('alte Kodierung: ' + pfad)
        o += 4
        for k in range(4):
            x = 0
            while x < w:
                n = b[o]; o += 1
                if n > 128: aus[y, k, x:x + n - 128] = b[o]; o += 1; x += n - 128
                else: aus[y, k, x:x + n] = np.frombuffer(b, np.uint8, n, o); o += n; x += n
    f = np.ldexp(1.0, aus[:, 3].astype(int) - 136) * (aus[:, 3] > 0)
    return (aus[:, :3].astype(np.float32) * f[:, None]).transpose(0, 2, 1).astype(np.float32)


def kelvin(rgb):
    """Farbtemperatur (McCamy) aus linearem sRGB"""
    X, Y, Z = np.array([[.4124, .3576, .1805], [.2126, .7152, .0722], [.0193, .1192, .9505]]) @ np.asarray(rgb, float)
    s = X + Y + Z; x, y = X / s, Y / s; n = (x - .3320) / (.1858 - y)
    return float(449 * n ** 3 + 3525 * n ** 2 + 6823.3 * n + 5520.33)


def messen(name, stufe='1k'):
    a = lies_hdr(hole(name, stufe)); h, w, _ = a.shape; L = a @ HELL; o = h // 2
    hoehe = np.radians(90 - (np.arange(h) + .5) / h * 180)[:, None]; winkel = (np.arange(w) + .5) / w * 2 * np.pi
    raum = np.cos(hoehe) * (np.pi / h) * (2 * np.pi / w)
    richtung = np.stack([np.cos(hoehe) * np.sin(winkel), np.sin(hoehe) * np.ones_like(winkel), np.cos(hoehe) * np.cos(winkel)], -1)
    def schwerpunkt(gewicht):
        v = (richtung * gewicht[..., None]).sum((0, 1)); v /= np.linalg.norm(v) or 1
        return float(np.degrees(np.arcsin(v[1]))), float(np.arctan2(v[0], v[2]) / (2 * np.pi) % 1), v
    oben = L.copy(); oben[o + int(h * 2 / 180):] = 0  # bis 2° unter dem Horizont, tiefer steht keine Sonne
    oben_glatt = (oben + np.roll(oben, 1, 1) + np.roll(oben, -1, 1)) / 3
    spitze = float(oben_glatt.max()); y, x = np.unravel_index(oben_glatt.argmax(), L.shape)
    nah = (richtung @ richtung[y, x]) > np.cos(np.radians(4))
    sh, su, sv = schwerpunkt(np.where(nah & (oben > spitze * .35), oben, 0) * raum)
    kreis = (richtung @ sv) > np.cos(np.radians(3)); rand = ((richtung @ sv) > np.cos(np.radians(7))) & ~kreis & (oben > 0)
    kos = np.maximum(np.sin(hoehe), 0) * raum; grund = a[rand].mean(0) if rand.any() else 0
    ueber = np.maximum(a - grund, 0) * kreis[..., None] * (oben > 0)[..., None]; senk = (ueber * raum[..., None]).sum((0, 1))
    gesamt = float((L * kos).sum()); sonne = float(((ueber @ HELL) * kos).sum()); median = float(np.median(oben[:o]))
    # Deckel für die eingebaute Sonne: höher leuchtende Bildpunkte so weit kappen, dass sie höchstens 8 % zum Himmelslicht beiträgt (das Richtungslicht ist die Sonne)
    rest, kappe, gekappt = gesamt - sonne, None, gesamt
    if sonne > .08 * rest:
        lo, hi = median, spitze
        for _ in range(40):
            c = (lo * hi) ** .5; g = float((np.minimum(L, c) * kos).sum())
            if g > 1.08 * rest: hi = c
            else: lo = c
        kappe, gekappt = float(f'{lo:.3g}'), float((np.minimum(L, lo) * kos).sum())
    # weiche Lichtrichtung: hellste Gegend des Himmels (oberste 8 % der Helligkeit, nach Raumwinkel gewichtet)
    grenze = np.quantile(L[:o], .92); wh, wu, wv = schwerpunkt(np.where(oben > grenze, np.minimum(oben, grenze * 4), 0) * raum)
    himmelfarbe = (a * kos[..., None]).sum((0, 1)) - (ueber * kos[..., None]).sum((0, 1)); horizont = a[o - int(h * 8 / 180):o - 2].mean((0, 1))
    return dict(id=name, hoehe=round(sh, 2), u=round(su, 4), spitze=round(spitze / max(median, 1e-9)), senkrecht=round(float(senk @ HELL), 3), bildLux=round(gesamt, 4),
                himmelRest=round(rest, 4), kappe=kappe, luxGekappt=round(gekappt, 4), verhaeltnis=round(float(senk @ HELL) / max(gesamt - sonne, 1e-9), 2), kelvinSonne=round(kelvin(senk)) if senk.sum() > 0 else None,
                kelvinHimmel=round(kelvin(himmelfarbe)), horizont=[round(float(c), 3) for c in horizont / horizont.max()], weich=[round(wh, 1), round(wu, 3)])


def anzeige(name, breite, punkt=None, ganz=True, hell=1):
    a = lies_hdr(hole(name)); h = a.shape[0]; L = a @ HELL
    a = a * .32 * hell / max(np.exp(np.log(L[:h // 2] + 1e-5).mean()), 1e-5)
    a = np.clip(a * (2.51 * a + .03) / (a * (2.43 * a + .59) + .14), 0, 1) ** (1 / 2.2)
    b = Image.fromarray((a[:h if ganz else int(h * .56)] * 255).astype(np.uint8)); b = b.resize((breite, round(breite * b.height / b.width)), Image.LANCZOS)
    if punkt:
        z = ImageDraw.Draw(b); x, y = punkt[1] * breite, (90 - punkt[0]) / 180 * h * breite / a.shape[1]
        z.ellipse([x - 9, y - 9, x + 9, y + 9], outline=(255, 40, 40), width=2)
    return b


def schrift(g):
    for n in ('LiberationSans-Regular.ttf', 'DejaVuSans.ttf', 'Ubuntu-R.ttf'):  # die eingebaute Schrift kennt keine Umlaute
        try: return ImageFont.truetype(n, g)
        except OSError: pass
    return ImageFont.load_default(size=g)


def bogen(ziel, liste, spalten, breite, ganz=True, q=88):
    """liste: (hdriId, Zeile 1, Zeile 2, Sonnenpunkt oder None, wenn gewünscht Helligkeit)"""
    s1, s2 = schrift(17), schrift(13); rand, text = 8, 42
    kacheln = [anzeige(n, breite, p, ganz, h[0] if h else 1) for n, _, _, p, *h in liste]; hoch = kacheln[0].height + text
    b = Image.new('RGB', (rand + spalten * (breite + rand), rand + -(-len(liste) // spalten) * (hoch + rand)), (18, 20, 24)); z = ImageDraw.Draw(b)
    for i, (k, (_, a, c, *_)) in enumerate(zip(kacheln, liste)):
        x, y = rand + i % spalten * (breite + rand), rand + i // spalten * (hoch + rand); b.paste(k, (x, y))
        z.text((x + 2, y + k.height + 2), a, font=s1, fill=(240, 240, 240)); z.text((x + 2, y + k.height + 23), c, font=s2, fill=(165, 172, 182))
    os.makedirs(os.path.dirname(os.path.abspath(ziel)), exist_ok=True); b.save(ziel, quality=q, optimize=True)


def auswahl():
    with open(AUSWAHL, encoding='utf-8') as f: return json.load(f)


def main():
    was, rest = (sys.argv[1] if len(sys.argv) > 1 else ''), sys.argv[2:]
    if was == 'messen':
        for n in rest or [e['quellId'] for e in auswahl()]: print(json.dumps(messen(n, '4k'), ensure_ascii=False), flush=True)
    elif was == 'bogen':
        def zeile(n): m = messen(n); return n, n, f"{m['hoehe']}° u {m['u']} | Sp {m['spitze']} | S/H {m['verhaeltnis']} | {m['kelvinSonne']} K | {m['bildLux']}", (m['hoehe'], m['u'])
        bogen(rest[0], [zeile(n) for n in rest[1:]], 4, 480)
    elif was == 'tafel':
        l = [(e['quellId'], e['id'], f"{e['name']} · Sonne {e['sonne']['hoehe']:g}° · {e['sonnenLux']:g} / {e['himmelLux']:g} lx", None, .1 if e['stimmung'] == 'nacht' else .3 if e['himmelLux'] < 1000 and e['stimmung'] == 'abend' else .6) for e in auswahl()]
        q = 84
        while True:
            bogen(TAFEL, l, 4, 400, q=q); gross = os.path.getsize(TAFEL)
            if gross < 690_000 or q < 50: break
            q -= 6
        print(TAFEL, gross, 'Bytes')
    elif was == 'pruefen':
        fehler = 0
        for e in auswahl():
            m = messen(e['quellId'], '4k'); s = e['sonne']; weich = e.get('weich'); soll = m['weich'] if weich else [m['hoehe'], m['u']]
            du = abs((s['u'] - soll[1] + .5) % 1 - .5); dh = abs(s['hoehe'] - soll[0]); ok = weich or (du <= .001 and dh <= .15); fehler += not ok
            print('ok    ' if ok else 'FEHLER', e['id'], s, 'gemessen', soll, 'weich' if weich else '')
        sys.exit(1 if fehler else 0)
    else: print(__doc__); sys.exit(2)


if __name__ == '__main__': main()
