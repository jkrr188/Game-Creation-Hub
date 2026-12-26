#!/usr/bin/env python3
"""Zeichnet alle Bilder und Schriften der Anzeigen von Meridian nach Resources/MeridianUI.

Aufruf:  python3 unity/werkzeuge/meridian/oberflaeche.py [Ordner mit Geodaten und Schrift, sonst /tmp/erde] [schrift|zeichen|flaechen|welt|tafeln|alles]
Braucht: numpy scipy shapely pillow fonttools, dazu node mit playwright (zeichnet die SVG). Geodaten und gebiete.wkb legt erde.py an.
Schrift: Jost und Libre Caslon Text (OFL), im Ordner schrift/. Unity nimmt nur feste Schnitte, deshalb werden sie hier aus den variablen Dateien geschnitten.
Alle Maße sind Anzeigen-Einheiten bei 1920 x 1080, die Bilder haben die doppelte Auflösung. Zeichen sind weiß und werden im USS eingefärbt.
"""
import base64, io, json, math, os, struct, subprocess, sys, tempfile
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

HIER = os.path.dirname(os.path.abspath(__file__))
ZIEL = os.path.join(HIER, '..', '..', 'GameCreationHub', 'Assets', 'Spiele', 'meridian', 'Resources', 'MeridianUI')
GEO = sys.argv[1] if len(sys.argv) > 1 else '/tmp/erde'
WAS = sys.argv[2] if len(sys.argv) > 2 else 'alles'
PAPIER, PAPIER2, TINTE, TINTE2 = '#f2ead7', '#e6dbc1', '#1b2933', '#4b5860'
MEER, OCKER, SIEGEL, NACHT = '#c3d3cf', '#b9791c', '#a8321f', '#22305a'
# Druckfarben der Spieler, gleich wie Oberflaeche.Druck
SPIELER = ['#b52a22', '#23539f', '#1f7a47', '#e39a2b', '#6e3f9c', '#3a3f47']
AUF = [PAPIER, PAPIER, PAPIER, TINTE, PAPIER, PAPIER]
os.makedirs(ZIEL, exist_ok=True)
auftraege = []


def rgb(h): return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))
def male(name, w, h, svg, mass=2): auftraege.append({'name': name, 'w': w, 'h': h, 'mass': mass, 'svg': svg})
def daten(bild): b = io.BytesIO(); bild.save(b, 'PNG'); return 'data:image/png;base64,' + base64.b64encode(b.getvalue()).decode()
def sichere(name, bild): bild.save(os.path.join(ZIEL, name + '.png'), optimize=True); print(name, bild.size)


def zeichne():
    """Alle gesammelten SVG in einem Rutsch mit Chromium."""
    if not auftraege: return
    d = tempfile.mkdtemp()
    stil = ''.join(f"@font-face{{font-family:{n};src:url('file://{os.path.abspath(os.path.join(ZIEL, 'Meridian' + n + '.ttf'))}')}}" for n in ('Text', 'Fett', 'Kursiv'))
    json.dump({'liste': auftraege, 'stil': stil, 'ziel': os.path.abspath(ZIEL), 'ordner': d}, open(d + '/a.json', 'w'))
    open(d + '/male.cjs', 'w').write("""
const { chromium } = require(process.env.PLAYWRIGHT || '/opt/node22/lib/node_modules/playwright'), fs = require('fs')
const a = JSON.parse(fs.readFileSync(process.argv[2]))
;(async () => { const b = await chromium.launch()
  for (const m of [1, 1.5, 2]) { const l = a.liste.filter(x => x.mass === m); if (!l.length) continue
    const p = await b.newPage({ viewport: { width: 1200, height: 1100 }, deviceScaleFactor: m })
    for (const x of l) { fs.writeFileSync(a.ordner + '/s.html', `<style>${a.stil}body{margin:0}svg{display:block}</style><svg xmlns="http://www.w3.org/2000/svg" width="${x.w}" height="${x.h}" viewBox="0 0 ${x.w} ${x.h}">${x.svg}</svg>`)
      await p.goto('file://' + a.ordner + '/s.html'); await p.evaluate(() => document.fonts.ready)
      await p.screenshot({ path: `${a.ziel}/${x.name}.png`, clip: { x: 0, y: 0, width: x.w, height: x.h }, omitBackground: true }) } }
  await b.close(); console.log(a.liste.length + ' Bilder gezeichnet') })().catch(e => { console.error(e); process.exit(1) })""")
    subprocess.run(['node', d + '/male.cjs', d + '/a.json'], check=True)


# ---------- Schrift ----------
def schrift():
    from fontTools.ttLib import TTFont
    from fontTools.varLib import instancer
    o = os.path.join(GEO, 'schrift')
    for ziel, quelle, dicke in [('MeridianText', 'Jost%5Bwght%5D.ttf', 430), ('MeridianFett', 'Jost%5Bwght%5D.ttf', 600), ('MeridianKursiv', 'LibreCaslonText-Italic%5Bwght%5D.ttf', 430)]:
        f = instancer.instantiateVariableFont(TTFont(os.path.join(o, quelle)), {'wght': dicke}, inplace=False)
        for r in f['name'].names:
            if r.nameID in (1, 4, 16): r.string = ziel
            if r.nameID == 6: r.string = ziel
            if r.nameID in (2, 17): r.string = 'Regular'
        # Schmuckbögen (st, sp) aus der Kursiven nehmen: schlecht zu lesen, und Unity zeichnet sie nicht überall gleich
        if ziel == 'MeridianKursiv':
            for r in f['GSUB'].table.FeatureList.FeatureRecord:
                if r.FeatureTag in ('liga', 'dlig', 'hlig', 'calt', 'clig'): r.Feature.LookupListIndex = []; r.Feature.LookupCount = 0
        f['OS/2'].usWeightClass = 400
        f['OS/2'].fsSelection = f['OS/2'].fsSelection & ~0x21 | 0x40; f['head'].macStyle = 0
        f.save(os.path.join(ZIEL, ziel + '.ttf'))
        print(ziel, os.path.getsize(os.path.join(ZIEL, ziel + '.ttf')) // 1024, 'KB')
    text = open(os.path.join(o, 'OFL.txt')).read()
    open(os.path.join(ZIEL, 'Jost-OFL.txt'), 'w').write(text)
    open(os.path.join(ZIEL, 'LibreCaslon-OFL.txt'), 'w').write(text.replace(text.split('\n')[0], 'Copyright 2020 The Libre Caslon Text Project Authors (https://github.com/thundernixon/Libre-Caslon)'))


# ---------- Zeichen ----------
def stern(cx, cy, r, innen=0.42, n=5, dreh=-90):
    return ' '.join(f'{cx + (r if i % 2 == 0 else r * innen) * math.cos(math.radians(dreh + i * 180 / n)):.2f},{cy + (r if i % 2 == 0 else r * innen) * math.sin(math.radians(dreh + i * 180 / n)):.2f}' for i in range(2 * n))


def strahlen(cx, cy, a, b, n, breite, dreh=0):
    s = ''
    for i in range(n):
        w = math.radians(dreh + i * 360 / n); q = w + math.pi / 2
        s += f'<polygon points="{cx + a * math.cos(w) + breite * math.cos(q):.2f},{cy + a * math.sin(w) + breite * math.sin(q):.2f} {cx + b * math.cos(w):.2f},{cy + b * math.sin(w):.2f} {cx + a * math.cos(w) - breite * math.cos(q):.2f},{cy + a * math.sin(w) - breite * math.sin(q):.2f}"/>'
    return s


def blatt(x, y, w, l=10, b=4.6): return f'<path transform="translate({x} {y}) rotate({w})" d="M0 0C{l * .3} {-b},{l * .75} {-b},{l} 0C{l * .75} {b},{l * .3} {b},0 0Z"/>'


L = 'fill="none" stroke="#fff" stroke-linecap="round" stroke-linejoin="round" stroke-width='
ZWEIG = f'<path {L}"3.4" d="M10 54C22 50,40 38,52 14"/>' + ''.join(blatt(x, y, w, 15, 5.6) for x, y, w in [(18, 51, -118), (20, 50, 12), (28, 44, -128), (31, 42, 2), (37, 35, -140), (41, 31, -10), (45, 25, -155), (52, 15, -62)])
FIGUR = '<path d="M32 6c-8.500-15 6-15 14v3h-3v5h5c1 5 4 8.500 7 10.500C18 42 12 47 11 58h42c-1-11-7-16-15-19.500 3-2 6-5.500 7-10.500h5v-5h-3v-3C47 12 40.500 6 32 6Z"/>'.replace('c-8.500-15', 'c-8.500 0-15')
KUPPEL = '<path d="M30.500 5h3v6.500C42 12.500 48 18.500 49 26H15c1-7.500 7-13.500 15.500-14.500Z"/><path d="M11 28.500h42v5H11Z"/><path d="M15 36h6v13h-6zM25 36h5v13h-5zM34 36h5v13h-5zM43 36h6v13h-6z"/><path d="M9 51.500h46v6H9Z"/>'
MOND = '<path d="M40 7A26 26 0 1 0 57.500 44A22 22 0 0 1 40 7Z"/>'
BUNKER = '<path fill-rule="evenodd" d="M5 52V38C9 25 19 18 32 18s23 7 27 20v14ZM16 34v6h32v-6Z"/>'
VULKAN = '<path d="M4 57L23 28c2 3 4 1 6 3s4 1 6-1 4 0 6-2L60 57Z"/><path d="M33 24c-6-3-1-7-5-10 2-6 10-7 11-1 6 0 7 7 1 9-2 3-4 3-7 2Z"/>'
ZEICHEN = {
    'Gebiet': f'<path d="M14 6h5v52h-5Z"/><path d="M21.500 9C31 4 38 15 54 9v24C38 39 31 28 21.500 33Z"/>',
    'Truppe': FIGUR,
    'Riese': f'<g transform="translate(-3 -2) scale(.86 1.04)">{FIGUR}</g><g transform="translate(38 33) scale(.42 .42)">{FIGUR}</g>',
    'Stern': f'<polygon points="{stern(32, 34, 29)}" stroke="#fff" stroke-width="2" stroke-linejoin="round"/>',
    'Mond': MOND,
    'Sonne': '<circle cx="32" cy="32" r="13"/>' + strahlen(32, 32, 16.5, 30, 12, 3.1),
    'Bunker': BUNKER,
    'Hauptstadt': KUPPEL,
    'Vulkan': VULKAN,
    'Sturm': f'<circle cx="32" cy="32" r="8"/><path {L}"6" d="M32 17a15 15 0 0 1 15 15c0 14-12 23-27 23"/><path {L}"6" d="M32 47a15 15 0 0 1-15-15c0-14 12-23 27-23"/>',
    'Aufschwung': f'<path d="M7 46h10v12H7zM22 37h10v21H22zM37 28h10v30H37z"/><path {L}"5" d="M8 32L25 20l9 3L52 9"/><path d="M41 5h16v16Z"/>',
    'Finsternis': f'<circle cx="32" cy="32" r="16.500" {L}"3.4"/><path d="M32 17a15 15 0 0 0 0 30a19 19 0 0 1 0-30Z"/>' + strahlen(32, 32, 21, 30.5, 16, 1.9),
    'Ruhig': f'<path d="M16 32a16 16 0 0 1 32 0Z"/><path {L}"4.2" d="M6 40c5-4 8-4 13 0s8 4 13 0 8-4 13 0 8 4 13 0M14 51c4-3 7-3 12 0s8 3 12 0 8-3 12 0"/>' + ''.join(strahlen(32, 32, 19.5, 28, 1, 2.2, w) for w in (-160, -125, -90, -55, -20)),
    'Nachschub': '<path fill-rule="evenodd" d="M7 20L32 8l25 12v26L32 58 7 46ZM28 24v8h-8v7h8v8h8v-8h8v-7h-8v-8Z"/>',
    'Luftlandung': f'<path d="M5 28C5 14 17 5 32 5s27 9 27 23c-3-3-7-3-9 0-3-4-7-4-9 0-3-4-6-4-9 0-3-4-6-4-9 0-2-4-6-4-9 0-2-3-6-3-9 0Z"/><path {L}"2.4" d="M8 30l19 16M23 30l6 15M41 30l-6 15M56 30L37 46"/><path d="M24 45h16v14H24Z"/>',
    'Sabotage': f'<circle cx="27" cy="39" r="20"/><path d="M34 13l10 10-5 5-10-10Z"/><path {L}"3.6" d="M41 17c3-6 8-7 11-3"/>' + strahlen(54, 13, 3, 9, 8, 1.6),
    'Waffenruhe': ZWEIG,
    'Eilmarsch': '<path d="M5 10h11l15 22-15 22H5l14-22ZM25 10h11l15 22-15 22H25l14-22Z"/><path d="M45 10h5l12 22-12 22h-5l12-22Z"/>',
    'Verdunkelung': f'<path fill-rule="evenodd" d="M32 5c-11 0-19 8-19 18 0 7 4 11 7 15 1 2 2 4 2 6h20c0-2 1-4 2-6 3-4 7-8 7-15 0-10-8-18-19-18Zm0 6c-7 0-12 5-13 12h4c1-5 4-8 9-8Z"/><path d="M23 47h18v4H23zM25 53.500h14l-3 5h-8Z"/><path d="M6 10l4-4 48 48-4 4Z"/><path fill="none" stroke="#000" stroke-width="0" d="M0 0"/>',
    'Zurueck': f'<path {L}"6.500" d="M20 20h18a15 15 0 0 1 0 30H18"/><path d="M24 6v28L6 20Z"/>',
    'Menue': '<path d="M9 14h46v6H9zM9 29h46v6H9zM9 44h46v6H9z"/>',
    'Chronik': '<path d="M9 11h7v7H9zM21 11h34v7H21zM9 28.500h7v7H9zM21 28.500h34v7H21zM9 46h7v7H9zM21 46h24v7H21z"/>',
    'Karte': f'<path {L}"4" d="M18 12h28c7 5 13 12 13 20s-6 15-13 20H18C11 47 5 40 5 32s6-15 13-20ZM5 32h54M32 12v40M25 12c-5 13-5 27 0 40M39 12c5 13 5 27 0 40"/>',
    'Globus': f'<circle cx="32" cy="29" r="22" {L}"4"/><path {L}"3.600" d="M10 29h44M32 7c-13 13-13 31 0 44M32 7c13 13 13 31 0 44"/><path d="M20 55.500h24v4H20Z"/>',
    'Pole': f'<circle cx="32" cy="32" r="21" {L}"4"/><path d="M29 3h6v18h-6zM29 43h6v18h-6z"/><path {L}"3.600" d="M13 25c12 5 26 5 38 0M13 39c12-5 26-5 38 0"/>',
    'Computer': '<path fill-rule="evenodd" d="M7 9h50v35H7ZM13 15v23h38V15Z"/><path d="M27 46h10l2 6h8v5H17v-5h8Z"/><path d="M19 23h7v7h-7zM38 23h7v7h-7z"/>',
    'Kreuz': f'<path {L}"7" d="M14 14l36 36M50 14L14 50"/>',
    'Haken': f'<path {L}"8" d="M11 34l14 14 28-32"/>',
    'Pfeil': '<path d="M6 27h30V13l22 19-22 19V37H6Z"/>',
    'Kompass': f'<polygon points="{stern(32, 32, 30, .26, 4)}"/><polygon points="{stern(32, 32, 17, .45, 4, -45)}"/>',
    'Anker': f'<circle cx="32" cy="12" r="6" {L}"4.600"/><path {L}"5.400" d="M32 19v37M21 26h22"/><path {L}"5.400" d="M10 38c1 12 10 18 22 18s21-6 22-18"/><path d="M3 43l7-11 8 10ZM61 43l-7-11-8 10Z"/>',
    'Geheim': '<path fill-rule="evenodd" d="M5 13h54v38H5ZM10 17l22 17 22-17Z"/><path d="M5 0"/>',
    'Blitz': '<path d="M37 3L11 37h17l-6 24 31-37H35Z"/>',
    'Angriff': f'<path d="M8 6l7 1 26 28-6 6L9 14ZM56 6l-7 1-26 28 6 6 26-27Z"/><path {L}"5" d="M34 48l13-13M30 48L17 35"/><path d="M42 43l5-5 12 12-5 5ZM22 43l-5-5L5 50l5 5Z"/>',
    'Marsch': f'<circle cx="11" cy="48" r="7"/><path {L}"5.500" stroke-dasharray="7 9" d="M17 38C22 20 34 16 44 24"/><path d="M57 37L37 30 52 15Z"/><path d="M5 60"/>',
    'Regionen': '<path d="M5 14l18-7 8 12-5 14-15 4L4 27Z"/><path d="M36 27l12-6 12 10-3 19-17 7-11-13Z"/>',
    'Wuerfel': '<path fill-rule="evenodd" d="M14 7h36a7 7 0 0 1 7 7v36a7 7 0 0 1-7 7H14a7 7 0 0 1-7-7V14a7 7 0 0 1 7-7Zm6 8a5 5 0 1 0 0 10 5 5 0 0 0 0-10Zm24 0a5 5 0 1 0 0 10 5 5 0 0 0 0-10ZM32 27a5 5 0 1 0 0 10 5 5 0 0 0 0-10ZM20 39a5 5 0 1 0 0 10 5 5 0 0 0 0-10Zm24 0a5 5 0 1 0 0 10 5 5 0 0 0 0-10Z"/>',
    'Lorbeer': f'<g transform="translate(4 2) scale(.86 .96)">{ZWEIG}</g>',
    'Film': '<path fill-rule="evenodd" d="M5 11h54v42H5Zm4 5v6h7v-6Zm0 13v6h7v-6Zm0 13v6h7v-6Zm39-26v6h7v-6Zm0 13v6h7v-6Zm0 13v6h7v-6ZM26 21v22l17-11Z"/>',
}


def zeichen():
    for n, s in ZEICHEN.items(): male('Icon' + n, 64, 64, f'<g fill="#fff">{s}</g>')
    # Truppenmarken: fertig gefärbt, damit je Gebiet nur ein Bild und eine Zahl nötig sind
    for n, f, r in [(str(i), SPIELER[i], PAPIER) for i in range(6)] + [('Frei', '#efe6d0', TINTE2)]:
        male('Muenze' + n, 56, 56, f'<defs><filter id="s" x="-30%" y="-30%" width="160%" height="160%"><feGaussianBlur stdDeviation="2"/></filter></defs><circle cx="28" cy="30" r="23" fill="#050b10" opacity=".6" filter="url(#s)"/><circle cx="28" cy="28" r="23" fill="{TINTE}"/><circle cx="28" cy="28" r="22" fill="{r if n != "Frei" else PAPIER}"/><circle cx="28" cy="28" r="19.4" fill="{f}"/>' + (f'<circle cx="28" cy="28" r="19.4" fill="none" stroke="{TINTE2}" stroke-width="1.4"/>' if n == 'Frei' else ''))
    male('MuenzeWahl', 84, 84, f'<circle cx="42" cy="42" r="33" fill="none" stroke="{TINTE}" stroke-width="8" opacity=".55"/><circle cx="42" cy="42" r="33" fill="none" stroke="#fff6df" stroke-width="4"/><g fill="#fff6df">{strahlen(42, 42, 34, 41, 4, 5)}</g>')
    for n, z, f in [('Mond', MOND, NACHT), ('Bunker', BUNKER, TINTE), ('Haupt', KUPPEL, TINTE)]:
        male('Marke' + n, 28, 28, f'<circle cx="14" cy="14" r="13" fill="{PAPIER}"/><circle cx="14" cy="14" r="11.6" fill="{f}"/><g fill="{PAPIER}" transform="translate(6.200 {6.2 if n != "Haupt" else 5.8}) scale(.245)">{z}</g>')


# ---------- Flächen ----------
def papier(w, h, keim, hell=0):
    """Atlaspapier: warmes Weiß mit weichen Flecken und feinem Korn."""
    z = np.random.default_rng(keim)
    def wolke(g):
        n = z.normal(size=(h // g + 8, w // g + 8)); n = ndimage.gaussian_filter(n, 1.4); n = ndimage.zoom(n, g, order=3)[2 * g:2 * g + h, 2 * g:2 * g + w]; return n / n.std()
    a = wolke(max(16, min(w, h) // 5)) * 1.7 + wolke(max(8, min(w, h) // 14)) * .8 + z.normal(size=(h, w)) * .75
    b = np.zeros((h, w, 3)); b[:] = np.array(rgb(PAPIER)) + hell
    return np.clip(b + a[..., None] * np.array([1, 1.06, 1.25]), 0, 255).astype(np.uint8)


def flaechen():
    def bogen(name, n, rand, keim, linien, schatten=.5):
        """Blatt mit weichem Schatten ringsum. linien = [(Abstand vom Papierrand, Dicke, Deckung)] in Bildpunkten."""
        p = papier(n - 2 * rand, n - 2 * rand, keim).astype(float); m = p.shape[0]; t = np.array(rgb(TINTE), float)
        k = np.minimum.outer(np.minimum(np.arange(m), np.arange(m)[::-1]), np.full(m, 9999)); k = np.minimum(k, k.T)
        p *= (1 - .05 * np.exp(-k / 14.))[..., None]
        for ab, dick, deck in linien: q = ((k >= ab) & (k < ab + dick))[..., None] * deck; p = p * (1 - q) + t * q
        a = np.zeros((n, n)); a[rand:n - rand, rand:n - rand] = 1
        s = ndimage.gaussian_filter(np.roll(a, max(2, rand // 5), 0), rand / 2.8) * schatten
        aus = np.zeros((n, n, 4)); aus[..., :3] = np.array([6, 12, 17]); aus[..., 3] = s * 255
        aus[rand:n - rand, rand:n - rand, :3] = p; aus[rand:n - rand, rand:n - rand, 3] = 255
        sichere(name, Image.fromarray(aus.astype(np.uint8)))
    bogen('Blatt', 320, 24, 3, [(0, 2, .55), (9, 2, .8)])
    bogen('Bogen', 720, 40, 5, [(0, 2, .6), (14, 4, .95), (50, 2, .9)], .65)
    bogen('Zettel', 160, 16, 7, [(0, 2, .75)])
    # Leisten oben und unten: nur senkrecht veränderlich, damit sie sich ohne Schlieren dehnen
    for name, oben in [('LeisteOben', 1), ('LeisteUnten', 0)]:
        h, s = 200, 28; b = np.zeros((h, 64, 4)); b[..., :3] = rgb(PAPIER); b[..., 3] = 255
        y = np.arange(h); r = np.arange(s)
        b[h - s:, :, :3] = (6, 12, 17); b[h - s:, :, 3] = (np.exp(-r / 8.) * 120)[:, None]
        k = np.exp(-np.maximum(0, h - s - 1 - y) / 40.); b[:h - s, :, :3] *= (1 - .05 * k[:h - s])[:, None, None]
        if not oben: b = b[::-1]
        sichere(name, Image.fromarray(np.ascontiguousarray(b).astype(np.uint8)))
    # Kartenrand mit Gradstrichen: 32 Einheiten schwarz, 32 weiß, dazu feine Striche. Ohne Nähte wiederholbar.
    def rand(name, innen, farbe=TINTE):
        s = ''
        for i in range(8): s += f'<rect x="{i * 64}" y="1.5" width="32" height="5" fill="{farbe}"/>'
        s += f'<rect y="0" width="512" height="1.5" fill="{farbe}"/><rect y="6.500" width="512" height="1" fill="{farbe}"/>'
        for i in range(64): s += f'<rect x="{i * 8 - .5 if i else 0}" y="7.500" width="1" height="{6.5 if i % 4 == 0 else 3.5}" fill="{farbe}" opacity="{1 if i % 4 == 0 else .75}"/>'
        male(name, 512, 14, s if innen == 'unten' else f'<g transform="translate(0 14) scale(1 -1)">{s}</g>')
        male(name + 'Hoch', 14, 512, f'<g transform="{"matrix(0 1 1 0 0 0)" if innen == "unten" else "matrix(0 1 -1 0 14 0)"}">{s}</g>')
    rand('GradOben', 'unten'); rand('GradUnten', 'oben')
    # Messlatte 0 bis 100 für Chance, Regler und Fortschritt
    s = ''.join(f'<rect x="{2 + i * 9.92 - .7:.2f}" y="0" width="1.400" height="{16 if i % 10 == 0 else 11 if i % 5 == 0 else 6}" fill="#fff"/>' for i in range(51))
    male('Skala', 500, 18, s)
    male('Zeiger', 24, 30, '<path fill="#fff" d="M12 28L3 12V2h18v10Z"/>')
    male('Zierde', 360, 22, f'<g fill="#fff"><rect x="0" y="10.300" width="146" height="1.400"/><rect x="214" y="10.300" width="146" height="1.400"/><polygon points="{stern(180, 11, 11, .28, 4)}"/><polygon points="{stern(158, 11, 5, .5, 2)}"/><polygon points="{stern(202, 11, 5, .5, 2)}"/></g>')


# ---------- Welt ----------
_welt = None
def welt():
    """Land (0..1) und Gebiete (Nummer + 1) als Zylinderkarte, 20 Bildpunkte je Grad, Länge -180 bis 180."""
    global _welt
    if _welt: return _welt
    import shapely
    from shapely.geometry import shape
    m, B, H = 20, 7200, 3600
    land = Image.new('L', (B, H)); d = ImageDraw.Draw(land)
    def ringe(g, ziel, wert):
        for p in getattr(g, 'geoms', [g]):
            if p.geom_type != 'Polygon': continue
            ziel.polygon([((x + 180) * m, (90 - y) * m) for x, y in p.exterior.coords], fill=wert)
            for i in p.interiors: ziel.polygon([((x + 180) * m, (90 - y) * m) for x, y in i.coords], fill=0)
    for f in json.load(open(os.path.join(GEO, 'ne_50m_land.geojson')))['features']: ringe(shape(f['geometry']), d, 255)
    roh = open(os.path.join(GEO, 'gebiete.wkb'), 'rb').read(); i = nr = 0
    geb = np.zeros((H, B), np.uint8)
    while i < len(roh):
        n = struct.unpack_from('<I', roh, i)[0]; g = shapely.from_wkb(roh[i + 4:i + 4 + n]); i += 4 + n; nr += 1
        # erde.py rechnet von -169,5 bis 190,5: breit malen und den Überstand zurückklappen
        b = Image.new('L', (B + 400, H)); ringe(g, ImageDraw.Draw(b), 1); b = np.asarray(b).copy(); b[:, :400] |= b[:, B:]; geb[b[:, :B] > 0] = nr
    _welt = np.asarray(land).astype(np.float32) / 255, geb
    return _welt


def kugel(n, lon0, lat0, art='ortho', r=None, mitte=None):
    """Länge und Breite je Bildpunkt einer Halbkugel, dazu Abstand vom Rand (1 = Rand) und Tiefe."""
    r = r or n / 2 - 2; cx, cy = mitte or (n / 2, n / 2); h, w = (n, n) if np.isscalar(n) else n
    y, x = np.mgrid[0:h, 0:w]; x = (x + .5 - cx) / r; y = -(y + .5 - cy) / r; q = np.hypot(x, y)
    with np.errstate(invalid='ignore'):
        c = np.arcsin(np.clip(q, 0, 1)) if art == 'ortho' else 2 * np.arcsin(np.clip(q, 0, 1) / math.sqrt(2))
    s, k = np.sin(c), np.cos(c); b0 = math.radians(lat0); qq = np.where(q == 0, 1, q)
    lat = np.degrees(np.arcsin(np.clip(k * math.sin(b0) + y * s * math.cos(b0) / qq, -1, 1)))
    lon = lon0 + np.degrees(np.arctan2(x * s, qq * math.cos(b0) * k - y * math.sin(b0) * s))
    return (lon + 180) % 360 - 180, lat, q, k


def aus(karte, lon, lat): return karte[np.clip(((90 - lat) * 20).astype(int), 0, 3599), ((lon + 180) * 20).astype(int) % 7200]


def netz(lon, lat, schritt, dicke):
    """Gradnetz als Deckung: Abstand zur nächsten Linie, geteilt durch die Änderung je Bildpunkt."""
    def eins(v, periodisch):
        g = np.abs((v + schritt / 2) % schritt - schritt / 2); dy, dx = np.gradient(v)
        if periodisch: dy = (dy + 180) % 360 - 180; dx = (dx + 180) % 360 - 180
        return np.clip(dicke - g / np.maximum(np.hypot(dx, dy), 1e-6) + .5, 0, 1)
    l = eins(lon, True); l[np.abs(lat) > 89 - schritt / 3] = 0
    return np.maximum(l, eins(lat, False))


def halbe(bild, f=2): return bild.resize((bild.width // f, bild.height // f), Image.LANCZOS)


def globusbild(n, lon0, lat0, farben, nacht=None, fuge=2.2, art='ortho', r=None, mitte=None):
    """Kleiner Atlasglobus in Druckfarben, freigestellt. farben: Gebiet -> Farbe. nacht = Länge der Sonne. n in Bildpunkten, doppelt gerechnet."""
    groesse = (n * 2, n * 2) if np.isscalar(n) else (n[0] * 2, n[1] * 2)
    lon, lat, q, tiefe = kugel(groesse, lon0, lat0, art, r * 2 if r else n - 3, (mitte[0] * 2, mitte[1] * 2) if mitte else (n, n))
    land, geb = welt(); l, g = aus(land, lon, lat), aus(geb, lon, lat)
    b = np.zeros(groesse + (3,)); b[:] = rgb(MEER)
    ab = ndimage.distance_transform_edt(l < .5)
    for i, a in ((9 * fuge, .20), (16 * fuge, .12)): b = b * (1 - ((np.abs(ab - i) < fuge * .6) * a)[..., None]) + np.array(rgb(TINTE)) * ((np.abs(ab - i) < fuge * .6) * a)[..., None]
    t = netz(lon, lat, 15, fuge * .55)[..., None] * .22 * (l < .5)[..., None]; b = b * (1 - t) + np.array(rgb(TINTE)) * t
    for i in range(1, 52): b[g == i] = rgb(farben.get(i - 1, '#ece2ca'))
    gz = ndimage.maximum_filter(g, 3) != ndimage.minimum_filter(g, 3); kante = ndimage.gaussian_filter(ndimage.binary_dilation(gz & (l > .5) | (ndimage.maximum_filter(l, 3) != ndimage.minimum_filter(l, 3)), iterations=max(1, int(fuge))).astype(float), .8)
    b = b * (1 - kante[..., None] * .92) + np.array(rgb(TINTE)) * kante[..., None] * .92
    if nacht is not None:
        d = np.clip(-np.cos(np.radians(lon - nacht)) * np.cos(np.radians(lat)) * 7 + .5, 0, 1)[..., None] * .72; b = b * (1 - d) + np.array(rgb(NACHT)) * .55 * d
    innen = np.clip((1 - q) * (r * 2 if r else n) + .5, 0, 1)
    rand = np.clip(1 - np.abs(1 - q - 5 / (r * 2 if r else n)) * (r * 2 if r else n) / (fuge * 2.2), 0, 1)[..., None]; b = b * (1 - rand) + np.array(rgb(TINTE)) * rand
    a = np.dstack([b, innen * 255]).astype(np.uint8)
    return halbe(Image.fromarray(a))


def weltbilder():
    land, geb = welt()
    # Streifen der Tageszeiten: Zylinderkarte 384 x 144, Breite 78 bis -57
    w, h = 384, 144; B, H = w * 4, h * 4
    lon = (np.arange(B) + .5) / B * 360 - 180; lat = 78 - (np.arange(H) + .5) / H * 135; lo, la = np.meshgrid(lon, lat)
    l = aus(land, lo, la); b = np.zeros((H, B, 3)); b[:] = rgb('#d6ded6'); b[l > .5] = rgb('#a8986e')
    t = np.maximum((np.abs((lo + 15) % 30 - 15) < .28), (np.abs((la + 15) % 30 - 15) < .28))[..., None] * .28; b = b * (1 - t) + np.array(rgb(TINTE)) * t
    k = ndimage.binary_dilation(ndimage.maximum_filter(l, 3) != ndimage.minimum_filter(l, 3)).astype(float)[..., None] * .8; b = b * (1 - k) + np.array(rgb(TINTE)) * k
    sichere('Weltstreifen', halbe(Image.fromarray(b.astype(np.uint8))))
    x = (np.arange(w * 2) + .5) / (w * 2) * 360 - 180; d = np.clip(np.cos(np.radians(x)) * 6 + .5, 0, 1)
    n = np.zeros((h * 2, w * 2, 4), np.uint8); n[..., :3] = rgb('#182449'); n[..., 3] = (d * 205)[None, :]
    sichere('Nachtstreifen', Image.fromarray(n))
    # Zwei Halbkugeln wie auf alten Weltkarten, weiß und halb durchsichtig, wird eingefärbt
    N = 2000; teile = []
    for lon0 in (-100, 40):
        lon, lat, q, _ = kugel(N, lon0, 0, 'flaeche'); l = aus(land, lon, lat); r = N / 2 - 2
        ab = ndimage.distance_transform_edt(l < .5); a = np.zeros((N, N)) + .05
        a = np.maximum(a, (l > .5) * .30); a = np.maximum(a, netz(lon, lat, 15, 1.1) * .34)
        for i, s in ((9, .30), (18, .20), (28, .12)): a = np.maximum(a, (np.abs(ab - i) < 1.3) * s)
        a = np.maximum(a, ndimage.gaussian_filter(ndimage.binary_dilation(ndimage.maximum_filter(l, 3) != ndimage.minimum_filter(l, 3), iterations=2).astype(float), .8) * .95)
        a *= np.clip((1 - q) * r + .5, 0, 1)
        for i, s in ((0, 5.), (22, 1.6)): a = np.maximum(a, np.clip(s - np.abs((1 - q) * r - i - 5), 0, 1) * .95)
        w = np.degrees(np.arctan2(*(np.mgrid[0:N, 0:N] - N / 2 + .5))); g = np.abs((w + 5) % 10 - 5) < 5 / 2.
        a = np.maximum(a, (((1 - q) * r > 7) & ((1 - q) * r < 26) & g) * .8)
        teile.append(a)
    a = np.zeros((N, 2 * N + 40)); a[:, :N] = teile[0]; a[:, N + 40:] = teile[1]
    b = np.zeros(a.shape + (4,), np.uint8); b[..., :3] = 255; b[..., 3] = a * 255
    sichere('Halbkugeln', Image.fromarray(b).resize((2020, 1000), Image.LANCZOS))


# ---------- Regeltafeln ----------
def tafeln():
    import re
    n = {k: i for i, k in enumerate(re.findall(r'"(\w+)"', re.search(r'Kuerzel = \{(.*?)\}', open(os.path.join(ZIEL, '../../Skripte/Regeln/WeltDaten.cs')).read()).group(1)))}
    def F(**k): return {n[g]: SPIELER[int(s[1])] for s, l in k.items() for g in l.split()}
    B, H = 520, 640
    def bild(b, x, y, w): return f'<image href="{daten(b)}" x="{x}" y="{y}" width="{w}" height="{w * b.height / b.width}"/>'
    def muenze(x, y, s, t, g=1.): return f'<g transform="translate({x} {y}) scale({g})"><circle cy="3" r="25" fill="#050b10" opacity=".35"/><circle r="25" fill="{TINTE}"/><circle r="23.800" fill="{PAPIER}"/><circle r="20.500" fill="{SPIELER[s] if s >= 0 else "#efe6d0"}"/><text y="9.500" text-anchor="middle" font-family="Fett" font-size="27" fill="{AUF[s] if s >= 0 else TINTE}">{t}</text></g>'
    def ic(name, x, y, g, f): return f'<g transform="translate({x - g / 2} {y - g / 2}) scale({g / 64})" fill="{f}">' + ZEICHEN[name].replace('#fff', f) + '</g>'
    def text(x, y, t, g=22, art='Text', f=TINTE, a='middle', ab=0): return f'<text x="{x}" y="{y}" text-anchor="{a}" font-family="{art}" font-size="{g}" fill="{f}" letter-spacing="{ab}">{t}</text>'

    # 1 Ziel: Atlasglobus mit drei Sternen
    g = globusbild(960, 15, 22, F(s0='westeuropa britannien nordland mitteleuropa mittelmeer sahara', s1='westafrika kongo niltal ostafrika brasilien', s2='wolga dnjepr ural turkestan levante sibirien', s3='arabien persien indien suedafrika madagaskar'))
    s = bild(g, 30, 176, 460)
    for x, y, r, w in [(130, 112, 54, -14), (260, 80, 70, 0), (390, 112, 54, 14)]: s += f'<g transform="translate({x} {y}) rotate({w})"><polygon points="{stern(0, 0, r)}" fill="{OCKER}" stroke="{TINTE}" stroke-width="3" stroke-linejoin="round"/><polygon points="{stern(0, 0, r * .74)}" fill="none" stroke="{PAPIER}" stroke-width="1.600" stroke-linejoin="round"/></g>'
    male('Tafel1', B, H, s, 1.5)

    # 2 Zug: dreimal derselbe Ausschnitt
    s = ''
    def ausschnitt(farben): return globusbild((300, 780), 8, 38, farben, art='flaeche', r=1000, mitte=(390, 135))
    rot = 'westeuropa britannien mitteleuropa'
    for i, f in enumerate([F(s0=rot, s1='sahara mittelmeer levante', s2='wolga dnjepr nordland'), F(s0=rot, s1='sahara mittelmeer levante', s2='wolga dnjepr nordland'), F(s0=rot + ' sahara', s1='mittelmeer levante', s2='wolga dnjepr nordland')]):
        y = 4 + i * 214
        s += bild(ausschnitt(f), 0, y, B) + f'<rect x="1" y="{y}" width="{B - 2}" height="200" fill="none" stroke="{TINTE}" stroke-width="2"/><rect x="6" y="{y + 5}" width="{B - 12}" height="190" fill="none" stroke="{TINTE}" stroke-width="1" opacity=".6"/>'
        s += f'<rect x="6" y="{y + 5}" width="46" height="46" fill="{TINTE}"/>' + text(29, y + 39, str(i + 1), 32, 'Fett', PAPIER)
    def pfeil(x1, y1, x2, y2, f, strich=''):
        w = math.degrees(math.atan2(y2 - y1, x2 - x1)); l = math.hypot(x2 - x1, y2 - y1)
        d = f'M0 0H{l - 22}'
        return f'<g transform="translate({x1} {y1}) rotate({w})"><path d="{d}" stroke="{PAPIER}" stroke-width="15" stroke-linecap="round"/><path d="M{l + 5} 0L{l - 30} -21V21Z" fill="{PAPIER}"/><path d="{d}" stroke="{f}" stroke-width="8" {strich}/><path d="M{l} 0L{l - 25} -15V15Z" fill="{f}"/></g>'
    a, b, c = 4, 218, 432
    s += muenze(232, a + 62, 0, 7) + f'<g transform="translate(300 {a + 62})"><rect x="-22" y="-19" width="60" height="38" rx="3" fill="{PAPIER}" stroke="{TINTE}" stroke-width="1.500"/>{text(8, 10, "+3", 27, "Fett", SIEGEL)}</g>'
    s += pfeil(236, b + 78, 232, b + 154, SIEGEL) + muenze(238, b + 56, 0, 7) + muenze(232, b + 172, 1, 3)
    s += pfeil(306, c + 48, 250, c + 150, TINTE, 'stroke-dasharray="11 6"') + muenze(314, c + 38, 0, 4) + muenze(236, c + 166, 0, 5)
    male('Tafel2', B, H, s, 1.5)

    # 3 Kampf: derselbe Wurf bei Tag und bei Nacht
    augen = {1: [(0, 0)], 2: [(-1, -1), (1, 1)], 3: [(-1, -1), (0, 0), (1, 1)], 4: [(-1, -1), (1, -1), (-1, 1), (1, 1)], 5: [(-1, -1), (1, -1), (0, 0), (-1, 1), (1, 1)], 6: [(-1, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (1, 1)]}
    def wuerfel(x, y, z, sp, blass=0): return f'<g transform="translate({x} {y})" opacity="{.38 if blass else 1}"><rect x="-36" y="-32" width="72" height="72" rx="11" fill="#050b10" opacity=".28"/><rect x="-36" y="-36" width="72" height="72" rx="11" fill="{SPIELER[sp]}" stroke="{TINTE}" stroke-width="2"/><rect x="-31" y="-31" width="62" height="62" rx="8" fill="none" stroke="{AUF[sp]}" stroke-width="1.200" opacity=".55"/>' + ''.join(f'<circle cx="{a * 18}" cy="{b * 18}" r="6.600" fill="{AUF[sp]}"/>' for a, b in augen[z]) + '</g>'
    s = ''
    for i, (name, grund, schrift_, zeichen_) in enumerate([('BEI TAG', '#dfe6dc', TINTE, 'Sonne'), ('BEI NACHT', NACHT, PAPIER, 'Mond')]):
        y = 2 + i * 324
        s += f'<rect x="1" y="{y}" width="{B - 2}" height="312" fill="{grund}" stroke="{TINTE}" stroke-width="2"/><rect x="7" y="{y + 6}" width="{B - 14}" height="300" fill="none" stroke="{schrift_}" stroke-width="1" opacity=".5"/>'
        s += ic(zeichen_, 44, y + 42, 38, OCKER if i == 0 else PAPIER) + text(74, y + 51, name, 25, 'Fett', schrift_, 'start', 2.5)
        s += text(24, y + 119, 'Angriff', 23, 'Text', schrift_, 'start') + text(24, y + 249, 'Abwehr', 23, 'Text', schrift_, 'start')
        s += wuerfel(180, y + 111, 6, 0) + wuerfel(300, y + 111, 4, 0) + wuerfel(420, y + 111, 2, 0, 1) + wuerfel(180, y + 241, 6, 1) + wuerfel(300, y + 241, 3, 1)
        # Kranz um den Gewinner des Paars
        for x, oben in [(180, i == 1), (300, True)]:
            yy = y + (111 if oben else 241); s += f'<rect x="{x - 43}" y="{yy - 43}" width="86" height="86" rx="15" fill="none" stroke="{OCKER if i == 0 else "#f0b44a"}" stroke-width="5"/>'
        s += text(420, y + 236, 'zählt', 21, 'Kursiv', schrift_) + text(420, y + 260, 'nicht mit', 21, 'Kursiv', schrift_)
    male('Tafel3', B, H, s, 1.5)

    # 4 Nacht: Globus halb im Dunkeln
    g = globusbild(1000, -30, 12, F(s0='westafrika sahara niltal', s1='oststaaten ostkanada karibik', s2='brasilien amazonien anden', s4='westeuropa britannien nordland'), nacht=-110)
    s = bild(g, 20, 130, 480)
    s += ic('Sonne', 74, 74, 108, OCKER) + ic('Mond', 452, 76, 78, NACHT)
    s += f'<path d="M388 92C330 46 210 40 146 74" fill="none" stroke="{TINTE}" stroke-width="4" stroke-dasharray="12 8"/><path d="M126 86L158 54 164 88Z" fill="{TINTE}"/>' + text(268, 98, 'nach Westen', 26, 'Kursiv')
    male('Tafel4', B, H, s, 1.5)

    # 5 Karten: Fächer über dem Gradnetz
    s = ''
    for i, (name, titel, w, x, y, f) in enumerate([('Sabotage', 'SABOTAGE', -13, 158, 366, SPIELER[5]), ('Eilmarsch', 'EILMARSCH', 13, 362, 366, SPIELER[2]), ('Luftlandung', 'LUFTLANDUNG', 0, 260, 318, SPIELER[1])]):
        s += f'<g transform="translate({x} {y}) rotate({w}) scale(.88)"><rect x="-122" y="-184" width="252" height="376" rx="7" fill="#050b10" opacity=".28"/><rect x="-126" y="-190" width="252" height="376" rx="7" fill="{PAPIER}" stroke="{TINTE}" stroke-width="2.500"/><rect x="-116" y="-180" width="232" height="356" fill="none" stroke="{TINTE}" stroke-width="1.200"/><rect x="-108" y="-172" width="216" height="240" fill="{f}"/>'
        for j in range(1, 6): s += f'<ellipse cy="-52" rx="{j * 21.600}" ry="120" fill="none" stroke="{PAPIER}" stroke-width="1" opacity=".28"/><path d="M-108 {-172 + j * 40}H108" stroke="{PAPIER}" stroke-width="1" opacity=".28"/>'
        s += ic(name, 0, -52, 150, PAPIER) + text(0, 112, titel, 25, 'Fett', TINTE, 'middle', 2) + f'<rect x="-60" y="128" width="120" height="1.500" fill="{TINTE}"/>' + ic('Kompass', 0, 150, 26, TINTE) + '</g>'
    male('Tafel5', B, H, s, 1.5)


if WAS in ('schrift', 'alles'): schrift()
if WAS in ('zeichen', 'alles'): zeichen()
if WAS in ('flaechen', 'alles'): flaechen()
if WAS in ('welt', 'alles'): weltbilder()
if WAS in ('tafeln', 'alles'): tafeln()
zeichne()
