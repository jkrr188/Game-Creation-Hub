"""Wo alles liegt. ARBEIT = Zwischenstände (nicht im Repo), setzt fahrer.py bzw. fahrer_schau.py über FAHRER_ARBEIT"""
import os, pathlib
_HIER=pathlib.Path(__file__).resolve().parent
BASIS=str(_HIER.parents[6]); SPIEL=str(_HIER.parents[1])+'/'
ARBEIT=os.environ.get('FAHRER_ARBEIT') or os.path.expanduser('~/.cache/game-creation-hub/motocross/fahrer'); os.makedirs(ARBEIT,exist_ok=True); os.chdir(ARBEIT)
MENSCH=str(_HIER/'mensch.npz'); BAU=str(_HIER/'bauhaltung.json'); POSEN=str(_HIER/'posen.json') # Knochen je Lage, aus Fahrer.cs gerechnet (unity/werkzeuge/fahrertest)
HIMMEL=BASIS+'/assets/library/himmel/mittag_wolken/sky.hdr'
def schriftdatei(name):
    import sys; sys.path.append(str(_HIER.parents[3]/'Basis/Modellbau~')); import studio; sys.path.pop(); return studio.schrift(name)
