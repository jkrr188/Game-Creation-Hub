#!/usr/bin/env python3
"""Schreibt Assets/Basis/Modelle/liste.md und den Abschnitt in CREDITS.md aus allen herkunft.json. Aufruf: python3 unity/werkzeuge/modell-liste.py"""
import json, pathlib, re
W = pathlib.Path(__file__).resolve().parents[2]; M = W / 'unity/GameCreationHub/Assets/Basis/Modelle'
G = {'waffen': 'Waffen', 'arme': 'Ego-Arme ohne Waffe', 'figuren': 'Figuren und Schilde', 'zubehoer': 'Granaten und Visiere', 'fahrzeuge': 'Fahrzeuge', 'wracks': 'Wracks'}
alle = {}
for f in sorted(M.glob('*/*/herkunft.json')): alle.setdefault(f.parts[-3], []).append((f.parent.name, json.loads(f.read_text())))
z = ['# Modelle für die Unity-Spiele', '', 'Alles GLB, Farbe/Normal höchstens 2K, Lizenz CC0 oder CC-BY 4.0. Genaue Teile, Animationen und Quelle stehen je Modell in `herkunft.json`. Bilder aller Modelle: `unity/modelle-uebersicht.jpg`. Diese Liste schreibt `unity/werkzeuge/modell-liste.py`.', '']
c = ['## Modelle für alle Unity-Spiele (`unity/GameCreationHub/Assets/Basis/Modelle/`)', '', 'Alle geändert: Texturen verkleinert, Teile umbenannt, meist auf Meter gebracht (Einzelheiten in `herkunft.json`).', '']
zahl = lambda n: f'{n:,}'.replace(',', '.'); text = lambda s: re.sub(r'[|\r\n]+', '/', s)
for g in [*G, *(k for k in alle if k not in G)]:
    if g not in alle: continue
    z += [f'## {G.get(g, g)} (`{g}/`)', '', '| Name | Dreiecke | MB | Maße x·y·z | Knochen | Animationen | Teile | Hinweis |', '|---|---|---|---|---|---|---|---|']
    for n, h in alle[g]:
        an = ', '.join(a['name'].split('|')[-1] for a in h['animationen'][:12]) or '–'; t = [k for k in h['teile']]
        z.append(f"| `{n}` | {zahl(h['dreiecke'])} | {h['mb']} | {' · '.join(f'{v:.2f}' for v in h['masse_xyz'])} | {h['knochenzahl'] or '–'} | {text(an)} | {len(t)} | {text(h.get('notiz', ''))} |")
        c.append(f"- `{g}/{n}` „{text(h['titel']).strip()}“ – {text(h['autor'])} – {h['lizenz']} – {h['link']}")
    z.append('')
s = sum(h['mb'] for l in alle.values() for _, h in l); z += [f'Zusammen {sum(map(len, alle.values()))} Modelle, {s:.0f} MB.', '']
(M / 'liste.md').write_text('\n'.join(z)); p = W / 'CREDITS.md'; t = p.read_text(); i = t.find(c[0])
if i >= 0: r = t.find('\n## ', i + 5); t = t[:i] + (t[r + 1:] if r >= 0 else '')
p.write_text(t.rstrip() + '\n\n' + '\n'.join(c) + '\n'); print(z[-2])
