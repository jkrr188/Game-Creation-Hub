#!/bin/bash
# Alle Figuren und Waffen neu bauen: alles.sh [--klein]. Braucht numpy, Pillow, node, die npm-Pakete ara3d-data (CC0) und meshoptimizer (MIT)
cd "$(dirname "$0")"; Z=../../GameCreationHub/Assets/Basis/Figuren/Modelle
for t in soldat sturm schwer schild schuetze infiziert mara; do python3 -W ignore baue.py $t $1 && node stufen.mjs $Z/$t.glb 15000 5200 1500; done
python3 -W ignore waffen.py $1 && node stufen.mjs $Z/waffen.glb .55 .2 .07
for t in jacke hoodie karo shirt regen rucksack muetze grau; do python3 -W ignore zivil.py $t && node stufen.mjs $Z/Zivil/$t.glb 9500 2700 470; done
