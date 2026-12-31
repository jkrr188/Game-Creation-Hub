#!/bin/bash
# Baut den Motocross-Fahrer neu: Körper (MakeHuman, CC0) → Fahrhaltung aus Fahrer.cs → Tuch, Stiefel, Helmbrille → Bilder → CCBY/fahrer.glb.
# Nur nötig, wenn sich Körperbau, Grundhaltung oder Muster ändern. Rund 10 Minuten auf 4 Kernen.
# Vorher einmal: python3 -m venv v && v/bin/pip install bpy scipy pillow scikit-image, dann PYTHON=v/bin/python bauen.sh
set -e
hier="$(cd "$(dirname "$0")" && pwd)"; spiel="$hier/../../GameCreationHub/Assets/Spiele/motocross"
export FAHRER_ARBEIT="${FAHRER_ARBEIT:-/tmp/motocross-fahrer}"; py="${PYTHON:-python3}"
mkdir -p "$FAHRER_ARBEIT/mh" "$FAHRER_ARBEIT/tex"
quelle=https://raw.githubusercontent.com/makehumancommunity/makehuman/master/makehuman/data
holen() { [ -s "$FAHRER_ARBEIT/mh/$(basename "$1")" ] || curl -fsSL -o "$FAHRER_ARBEIT/mh/$(basename "$1")" "$quelle/$1"; }
holen 3dobjs/base.obj; holen rigs/default.mhskel; holen rigs/default_weights.mhw
holen targets/macrodetails/caucasian-male-young.target
holen targets/macrodetails/universal-male-young-averagemuscle-averageweight.target
holen targets/macrodetails/universal-male-young-maxmuscle-averageweight.target
(cd "$hier/../fahrertest" && dotnet run -c Release -- posen "$FAHRER_ARBEIT/posen.json")
cd "$hier"
"$py" kleid.py trikot 26; "$py" kleid.py hose 26; "$py" stiefel.py; "$py" teile.py; "$py" ao.py; "$py" malen.py 2048 ao
"$py" farbe.py tex muster gegner; "$py" kacheln.py tex
"$py" schau.py 640 # legt helm.npz ab, die Brille richtet sich danach
"$py" brille.py; "$py" export.py "$spiel/CCBY/fahrer.glb"
"$py" griff.py "$spiel/CCBY/fahrer.glb" # Hände der Außensicht um den 18-mm-Griff legen. Prüfen: griff.py --pruefen fahrer.glb folgen.json
"$py" ego_hand.py; "$py" ego_handschuh.py "${HANDSCHUH:?Pfad zu „Motorcycle Glove“ von yanix, CC-BY 4.0, model.glb, Link in CREDITS.md}"; "$py" ego_aermel.py 40; "$py" ego_bau.py tex # Arme der Ego-Sicht
"$py" zusatz.py # Panzer, Nackenschutz, Rucksack
cp "$FAHRER_ARBEIT/fahrer_arme.glb" "$FAHRER_ARBEIT/fahrer_zusatz.glb" "$spiel/CCBY/"
"$py" bikeblend.py donner "$FAHRER_ARBEIT/donner.blend"; "$py" ego_schau.py 330 ego_ruhe # mischt nebenbei die Vorgabe im Werksblau
"$py" -c "from PIL import Image; Image.open('$FAHRER_ARBEIT/tex/arme_werk.png').convert('RGB').save('$spiel/Texturen/fahrer_arme_werk.jpg', quality=90)"
cp "$FAHRER_ARBEIT"/tex/{fahrer*,helm_muster,helm_teile,plastik*,schlamm*}.{jpg,png} "$spiel/Texturen/" 2>/dev/null || true; cp "$FAHRER_ARBEIT"/tex/gegner/*.jpg "$spiel/Texturen/gegner/"
echo "fertig. Ansehen: $py posenbild.py verfolger 420 gas bremse kurve whip | ego_schau.py 330 ego_ruhe:retro | zschau.py 400 gas:enduro"
