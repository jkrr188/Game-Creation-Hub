#!/usr/bin/env python3
"""Baut die Derby-Autos neu (Form nach Modelle/, bemalte Bilder nach Texturen/): autos.py [muscle|buggy|pickup|bosstruck|wracks …] [--form] [--kante 2048]
Ohne Namen: alle. --form: nur die Form (Sekunden), Bilder bleiben. Je Auto eine eigene Datei auto_<name>.py, Gemeinsames in gemeinsam.py.
Quellmodelle (CC-BY) holt der Hub nach quellen.json in den Cache."""
import argparse
import importlib
import time

import gemeinsam

NAMEN = ('muscle', 'pickup', 'buggy', 'bosstruck', 'wracks')
a = argparse.ArgumentParser()
a.add_argument('namen', nargs='*')
a.add_argument('--form', action='store_true')
a.add_argument('--kante', type=int, default=2048)
a = a.parse_args()
falsch = [n for n in a.namen if n not in NAMEN]
if falsch:
    raise SystemExit(f'Unbekannt: {", ".join(falsch)}. Es gibt: {", ".join(NAMEN)}')
gemeinsam.G, gemeinsam.NUR_FORM = a.kante, a.form
for n in a.namen or NAMEN:
    t = time.time()
    try:
        importlib.import_module('auto_' + n).baue()
    except gemeinsam.Fertig:
        pass
    print(f'{n} fertig, {time.time() - t:.0f} s', flush=True)
