#!/usr/bin/env python3
"""Baut den Fahrer neu (Körper, Tuch mit Falten, Stiefel, Handschuhe, Brille, Bilder). Nur was sich geändert hat, der Rest bleibt liegen.
Aufruf im Hub: node tools/unity/hub.mjs modell motocross fahrer.py [stand | <stufe> …] [einbauen]
Ohne Angabe: alle Stufen. Eine Stufe holt fehlende oder veraltete Vorstufen selbst nach. Ansehen: fahrer_schau.py --neu. Erst „einbauen“ schreibt ins Spiel.
Stufen: trikot, hose (Tuch rechnen) · teile · schatten · malen (abwickeln) · bilder (Farben, Muster, Gegner) · netz (Brille, fahrer.glb, Hände am Griff) · zusatz (Panzer, Nackenschutz, Rucksack) · kacheln
Die Arme der Ego-Sicht (fahrer_arme*) baut und ändert dieses Skript nie: Joni hat sie selbst eingestellt."""
import filecmp
import hashlib
import os
import runpy
import shutil
import sys
import time
from pathlib import Path

HIER = Path(__file__).resolve().parent
CODE, SPIEL = HIER / 'fahrer', HIER.parent
ARBEIT = Path(os.environ.get('FAHRER_ARBEIT') or Path.home() / '.cache/game-creation-hub/motocross/fahrer')
KOERPER = ('mensch.py', 'mensch.npz', 'pose.py', 'bauhaltung.json')
TEILE = ('teile.py', 'stiefel.py', 'flaeche.py')
# Stufe: Vorstufen, Dateien, von denen sie abhängt, Skripte mit Angaben
STUFEN = {
    'trikot': ((), ('kleid.py', *KOERPER), [('kleid.py', 'trikot', '26')]),
    'hose': ((), ('kleid.py', *KOERPER), [('kleid.py', 'hose', '26')]),
    'teile': (('trikot', 'hose'), (*TEILE, *KOERPER), [('teile.py',)]),
    'schatten': (('teile',), ('ao.py',), [('ao.py',)]),
    'malen': (('teile', 'schatten'), ('malen.py', 'uv.py'), [('malen.py', '2048', 'ao')]),
    'bilder': (('malen',), ('farbe.py', '../../Laufzeit/Feld.cs', '../../Texturen/helm_farbe.jpg'), [('farbe.py', 'tex', 'muster', 'gegner')]),
    'netz': (('malen',), ('brille.py', 'export.py', 'griff.py', 'farbe.py', 'teile.py', *KOERPER), [('brille.py',), ('export.py', 'fahrer.glb'), ('griff.py', 'fahrer.glb')]),
    'zusatz': (('netz',), ('zusatz.py', 'flaeche.py', 'bauhaltung.json'), [('zusatz.py',)]),
    'kacheln': ((), ('kacheln.py',), [('kacheln.py', 'tex')])}


def stempel(stufe):
    """Prüfsumme über alles, wovon eine Stufe abhängt, auch über ihre Vorstufen"""
    vor, dateien, skripte = STUFEN[stufe]
    h = hashlib.sha256(repr(skripte).encode())
    for d in dateien:
        h.update((CODE / d).read_bytes())
    for v in vor:
        h.update(stempel(v).encode())
    return h.hexdigest()


def aktuell(stufe):
    f = ARBEIT / f'{stufe}.stand'
    return f.exists() and f.read_text() == stempel(stufe)


def starte(skript, *angaben):
    """Skript aus fahrer/ wie von der Befehlszeile, aber in diesem Prozess. Die Module dort heißen zum Teil wie die des Motorrads, deshalb jedes Mal frisch"""
    for n, m in list(sys.modules.items()):
        d = getattr(m, '__file__', None)
        if n != '__main__' and d and HIER in Path(d).parents:
            del sys.modules[n]
    pfad, argv = sys.path[:], sys.argv
    sys.path[:] = [str(CODE)] + [p for p in sys.path if Path(p or '.').resolve() != HIER]
    sys.argv = [str(CODE / skript), *map(str, angaben)]
    os.environ.setdefault('FAHRER_ARBEIT', str(ARBEIT))  # fahrer/orte.py
    os.chdir(ARBEIT)
    try:
        return runpy.run_path(sys.argv[0], run_name='__main__')
    finally:
        sys.path[:], sys.argv = pfad, argv


def baue(stufe):
    for v in STUFEN[stufe][0]:
        baue(v)
    if aktuell(stufe):
        return
    (ARBEIT / f'{stufe}.stand').unlink(missing_ok=True)
    print(f'== {stufe} …', flush=True)
    t, soll = time.time(), stempel(stufe)
    if stufe == 'netz':  # die Brille richtet sich nach dem Helm
        import numpy as np
        sys.path.insert(0, str(CODE))
        import aus_glb
        v, f, _ = aus_glb.helm(SPIEL / 'CCBY/helm.glb')
        np.savez(ARBEIT / 'helm.npz', v=v, f=f)
    for s in STUFEN[stufe][2]:
        starte(*s)
    (ARBEIT / f'{stufe}.stand').write_text(soll)
    print(f'== {stufe} fertig, {time.time() - t:.0f} s', flush=True)


def fertige():
    """Was ins Spiel gehört: (Zwischenstand, Ziel). Netz und Bilder passen nur zusammen, deshalb immer alles. Arme der Ego-Sicht nie"""
    o = [(ARBEIT / n, SPIEL / 'CCBY' / n) for n in ('fahrer.glb', 'fahrer_zusatz.glb')]
    for d in sorted((ARBEIT / 'tex').rglob('*')):
        if d.suffix in ('.jpg', '.png') and not d.name.startswith('fahrer_arme') and (SPIEL / 'Texturen' / d.relative_to(ARBEIT / 'tex')).exists():
            o.append((d, SPIEL / 'Texturen' / d.relative_to(ARBEIT / 'tex')))
    return o


if __name__ == '__main__':
    wahl = sys.argv[1:]
    (ARBEIT / 'tex/gegner').mkdir(parents=True, exist_ok=True)
    falsch = [w for w in wahl if w not in STUFEN and w not in ('stand', 'einbauen')]
    if falsch:
        sys.exit(f'Unbekannt: {", ".join(falsch)}. Es gibt: {", ".join(STUFEN)}, stand, einbauen')
    if wahl != ['stand']:
        for s in STUFEN if 'einbauen' in wahl or not set(wahl) - {'stand'} else [w for w in wahl if w in STUFEN]:
            baue(s)
    print('Stand:', ', '.join(f'{s} {"fertig" if aktuell(s) else "offen"}' for s in STUFEN))
    if 'einbauen' in wahl:
        for von, nach in fertige():
            if not filecmp.cmp(von, nach, False):
                shutil.copyfile(von, nach)
                print('geschrieben:', nach.relative_to(SPIEL))
