#!/bin/sh
# Alle Natur-Modelle neu bauen. Rohdaten (blend, 2k) vorher von Poly Haven nach $NATUR_ROH/<id>/ laden.
#   natur_alles.sh bilder <id>    Bilder eines fertigen Modells zusammenstellen
#   natur_alles.sh                alles der Reihe nach
W=$(cd "$(dirname "$0")" && pwd); Z=$(cd "$W/../../GameCreationHub/Assets/Basis" && pwd)/Repertoire/Eigen; A=${NATUR_ARBEIT:-/tmp/natur}
BL="flock /tmp/blender.lock ${BLENDER:-/opt/blender/blender} -b -Y --log-level error --python-exit-code 1 --python"
B="python3 $W/natur_bilder.py"
zweige() { $B zweige $1 $2 $3 ${4:-1}; }
bilder() {
  case $1 in
    fichte_*) case $1 in *gross) s=abc; p=2048; t=1;; *mittel) s=ab; p=1024; t=2;; *) s=ab; p=1024; t=2;; esac; zweige fichte $1 fichte_zweige $t; $B kopie fir_tree_01 fir_tree_01_bark $1 fichte_rinde $p .82,.82,.85;;
    kiefer_*) zweige kiefer $1 kiefer_zweige; $B kopie pine_tree_01 pine_tree_01_bark $1 kiefer_rinde 2048; s=ab;;
    laubbaum_gross) zweige laub $1 laub_zweige; $B kopie jacaranda_tree jacaranda_tree_trunk $1 $1_stamm 2048 .72,.78,.8; $B kopie jacaranda_tree jacaranda_tree_branches $1 laub_rinde 1024 .8,.82,.8; s=ab;;
    laubbaum_schlank) zweige laub $1 laub_zweige 2; $B kopie tree_small_02 tree_small_02 $1 $1_stamm 1024 .8,.84,.84; $B kopie jacaranda_tree jacaranda_tree_branches $1 laub_rinde 1024 .8,.82,.8; s=ab;;
    busch_laub) zweige laub $1 laub_zweige 2; $B kopie jacaranda_tree jacaranda_tree_branches $1 laub_rinde 512 .8,.82,.8; s=abc;;
    gras_*) zweige $1 $1 $1; return;;
    farn) $B kopie fern_02 fern_02 $1 $1 2048 blatt .95,1,.8; s=abc;;
    brennnessel) $B kopie nettle_plant nettle_plant $1 $1 1024 blatt; s=ab;;
    loewenzahn) $B kopie dandelion_01 dandelion_01 $1 $1 1024 blatt; s=abc;;
    scharbockskraut) $B kopie celandine_01 celandine_01 $1 $1 1024 blatt; s=ab;;
    wegerich) $B kopie weed_plant_02 weed_plant_02 $1 $1 1024 blatt; s=ab;;
    wildkraut) $B kopie shrub_03 shrub_03 $1 $1 2048 blatt; s=ab;;
    busch_dunkel) $B kopie shrub_04 shrub_04 $1 $1 2048 blatt; s=ab;;
    fels_moos) $B kopie rock_moss_set_01 rock_moss_set_01 $1 $1 2048; $B normal $1 $1; $B moos $1 $1; return;;
    fels_moos_klein) $B kopie rock_moss_set_02 rock_moss_set_02 $1 $1 2048; $B normal $1 $1; $B moos $1 $1; return;;
    fels_trocken) i=0; for q in boulder_01 namaqualand_boulder_02 namaqualand_boulder_03 namaqualand_boulder_04; do i=$((i+1)); p=$1_$(echo abcd | cut -c$i); g=2048; [ $i = 1 ] && g=1024; $B kopie $q $q $1 $p $g .84,.9,.96; $B normal $1 $p; done; return;;
    felswand_hoch) $B kopie mountainside mountainside $1 $1 2048; $B normal $1 $1; return;;
    felswand_breit) $B kopie namaqualand_cliff_02 namaqualand_cliff_02 $1 $1 2048; $B normal $1 $1; return;;
    baumstumpf) for x in a:tree_stump_01 b:tree_stump_02; do $B kopie ${x#*:} ${x#*:} $1 $1_${x%%:*} 2048; $B normal $1 $1_${x%%:*}; done; return;;
    totholz) for x in a:dead_tree_trunk:1024 b:dead_tree_trunk_02:2048; do g=${x##*:}; x=${x%:*}; $B kopie ${x#*:} ${x#*:} $1 $1_${x%%:*} $g; $B normal $1 $1_${x%%:*}; done; return;;
    wurzelstock) $B kopie root_cluster_01 root_cluster_01 $1 $1 2048; $B normal $1 $1; return;;
    aeste_boden) $B kopie dry_branches_medium_01 dry_branches_medium_01 $1 $1 1024; $B normal $1 $1; return;;
  esac
  $B fern $1 $(for x in $(echo $s | sed 's/./& /g'); do printf "%s," $1_$x; done | sed 's/,$//') 3
}
[ "$1" = bilder ] && { shift; bilder "$@"; exit; }
$BL $W/natur_exr.py; $BL $W/natur_zweige.py -- fichte kiefer laub; $BL $W/natur_kleines.py -- graszellen gras_kurz gras_hoch gras_trocken
for a in fichte kiefer laub gras_kurz gras_hoch gras_trocken; do $B atlas $a; done
N="fichte_gross fichte_mittel fichte_jung kiefer_gross"; L="laubbaum_gross laubbaum_schlank busch_laub"
K="gras_kurz gras_hoch gras_trocken farn brennnessel loewenzahn scharbockskraut wegerich wildkraut busch_dunkel"
F="fels_moos fels_moos_klein fels_trocken felswand_hoch felswand_breit baumstumpf totholz wurzelstock aeste_boden"
$BL $W/natur_nadelbaum.py -- $N; $BL $W/natur_laubbaum.py -- $L; $BL $W/natur_kleines.py -- $K; $BL $W/natur_felsen.py -- $F
for i in $N $L $K $F; do bilder $i; done
# gras_kurz ist im Katalog schon ein Bodenmaterial, die Büschel heißen dort grasbueschel_*
for g in kurz hoch trocken; do rm -rf "$Z/grasbueschel_$g"; mv "$Z/gras_$g" "$Z/grasbueschel_$g"; mv "$Z/grasbueschel_$g/gras_$g.fbx" "$Z/grasbueschel_$g/grasbueschel_$g.fbx"; done
$BL $W/natur_eintraege.py -- "${MODELS_JSON:-/tmp/ph/models.json}"
