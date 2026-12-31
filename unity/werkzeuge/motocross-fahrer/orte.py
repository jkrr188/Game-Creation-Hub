"""Wo alles liegt. ARBEIT = Zwischenstände (nicht im Repo), über die Umgebungsvariable FAHRER_ARBEIT änderbar"""
import os, pathlib
BASIS=str(pathlib.Path(__file__).resolve().parents[3])
SPIEL=BASIS+'/unity/GameCreationHub/Assets/Spiele/motocross/'
ARBEIT=os.environ.get('FAHRER_ARBEIT','/tmp/motocross-fahrer'); os.makedirs(ARBEIT,exist_ok=True); os.chdir(ARBEIT)
MENSCH=ARBEIT+'/mh/'; POSEN=ARBEIT+'/posen.json'; HIMMEL=BASIS+'/assets/library/himmel/mittag_wolken/sky.hdr'
