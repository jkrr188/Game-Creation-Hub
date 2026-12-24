"""Misst alle fertigen Natur-Modelle, prüft Materialplatz ↔ Bilder und schreibt tools/unity/repertoire/auswahl-natur.json.

Achtung: Die Skripte nennen die Grasbüschel gras_kurz/hoch/trocken; im Katalog heißen sie grasbueschel_* (gras_kurz ist dort ein Bodenmaterial).
natur_alles.sh benennt Ordner und .fbx vor diesem Schritt um.

blender … natur_eintraege.py -- <models.json von api.polyhaven.com/assets?t=models>
"""
import sys, os, re, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from natur import *

T = 'fir_tree_01'
# id: (gruppe, Name, Suchwörter, wofür, Quellen, weite m, Stamm-Halbmesser, streuen)
E = {
    'fichte_gross': ('baeume', 'Fichte, groß', 'fichte tanne nadelbaum baum wald groß spruce fir conifer tree forest', 'Ausgewachsene Fichten mit hängenden Ästen und grüner Krone fast bis zum Boden, für Wald, Waldrand und Einzelstand; für Vorgärten zu hoch.', [T], 420, .26),
    'fichte_mittel': ('baeume', 'Fichte, mittel', 'fichte tanne nadelbaum baum wald mittel spruce fir conifer tree', 'Halbhohe Fichten zum Auflockern zwischen großen Bäumen, für Waldrand und Garten.', [T], 260, .13),
    'fichte_jung': ('baeume', 'Fichte, jung', 'fichte tanne weihnachtsbaum schonung unterholz jung sapling christmas spruce fir', 'Junge Fichten für Unterholz, Schonung und Weihnachtsbaum; nicht als Fernwald.', [T], 120, .05),
    'kiefer_gross': ('baeume', 'Kiefer, groß', 'kiefer föhre nadelbaum baum wald pine conifer tree forest', 'Kiefern mit hohem freiem Stamm und lockerer Schirmkrone, für sandige Wälder und Hügel; als Sichtschutz am Boden zu offen.', ['pine_tree_01'], 380, .24),
    'laubbaum_gross': ('baeume', 'Laubbaum, groß', 'laubbaum eiche linde baum park allee groß broadleaf oak tree park', 'Breite alte Laubbäume für Park, Dorfplatz, Allee und Waldrand im Sommer; nicht für Winter oder Herbst.', ['jacaranda_tree', 'tree_small_02'], 380, .55),
    'laubbaum_schlank': ('baeume', 'Laubbaum, schlank', 'laubbaum straßenbaum esche erle baum stadt garten street tree broadleaf slender', 'Schlanke Laubbäume für Straßenrand, Hof und Mischwald.', ['tree_small_02', 'jacaranda_tree'], 300, .2),
    'busch_laub': ('buesche', 'Busch, belaubt', 'busch strauch hecke gebüsch unterholz bush shrub hedge', 'Dichte Sträucher von 1,5 bis 2,6 m für Hecken, Waldrand und Garten.', ['searsia_lucida', 'tree_small_02', 'jacaranda_tree'], 110, 0),
    'busch_dunkel': ('buesche', 'Busch, großblättrig', 'busch strauch rhododendron lorbeer vorgarten bush shrub evergreen', 'Kniehohe bis hüfthohe Sträucher mit festen Blättern für Vorgarten, Park und Waldboden aus der Nähe.', ['shrub_04'], 80, 0),
    'grasbueschel_kurz': ('gras', 'Gras, kurz', 'gras wiese rasen büschel kurz grass lawn meadow short tuft', 'Kurzes Wiesengras zum dichten Streuen (Abstand 0,3 bis 0,5 m); braucht einen passenden Grasboden darunter.', ['grass_medium_01'], 45, 0),
    'grasbueschel_hoch': ('gras', 'Gras, hoch', 'gras wiese hoch wild büschel tall grass meadow wild tuft', 'Kniehohes wildes Gras für Waldrand, Böschung und Streckenrand; nicht für gemähten Rasen.', ['grass_medium_02'], 70, 0),
    'grasbueschel_trocken': ('gras', 'Gras, trocken', 'gras trocken dürr steppe herbst büschel dry grass dead steppe tuft', 'Vertrocknetes hohes Gras für Sommer, Steppe, Brache und Ruinen.', ['grass_medium_02'], 70, 0),
    'farn': ('kraeuter', 'Farn', 'farn waldboden unterholz fern forest undergrowth', 'Farnbüschel für schattigen Waldboden und Mauerfüße; nicht für offene Wiese.', ['fern_02'], 55, 0),
    'brennnessel': ('kraeuter', 'Brennnessel', 'brennnessel unkraut wildwuchs nettle weed overgrown', 'Brennnessel-Gruppen für Mauern, Ruinen, Waldränder und verwilderte Höfe.', ['nettle_plant'], 55, 0),
    'wegerich': ('kraeuter', 'Unkraut, breitblättrig', 'unkraut wegerich ritze gehweg weed plantain sidewalk', 'Flaches Unkraut für Gehwegritzen, Hofkanten und lückige Wiesen.', ['weed_plant_02'], 25, 0),
    'wildkraut': ('kraeuter', 'Wildkraut, blühend', 'wildkraut staude blüte wiese böschung wildflower herb meadow', 'Hohe blühende Stauden für Böschungen und wilde Wiesen.', ['shrub_03'], 60, 0),
    'loewenzahn': ('kraeuter', 'Löwenzahn', 'löwenzahn blume gelb wiese dandelion flower yellow', 'Gelbe Blüten als Farbtupfer in Wiese, Rasen und Pflasterrand.', ['dandelion_01'], 28, 0),
    'scharbockskraut': ('kraeuter', 'Scharbockskraut', 'blume gelb frühling waldboden celandine flower spring', 'Niedrige gelbe Frühlingsblumen für Waldboden und Wiese.', ['celandine_01'], 28, 0),
    'fels_moos': ('felsen', 'Felsen, moosig', 'fels felsen stein findling moos wald rock boulder moss forest', 'Sechs bemooste Felsen von 2 bis 3 m für Wald und Bachrand; das Moos sitzt oben, daher nicht kopfüber drehen.', ['rock_moss_set_01'], 220, 0),
    'fels_moos_klein': ('felsen', 'Steine, moosig', 'stein steine brocken moos wald stone rock moss small', 'Sieben kleinere bemooste Steine zum Streuen im Wald.', ['rock_moss_set_02'], 130, 0),
    'fels_trocken': ('felsen', 'Felsen, trocken', 'fels felsen stein findling trocken wüste berg rock boulder dry desert mountain', 'Vier trockene Felsen für Berg, Steppe, Strecke und Baustelle.', ['boulder_01', 'namaqualand_boulder_02', 'namaqualand_boulder_03', 'namaqualand_boulder_04'], 200, 0),
    'felswand_hoch': ('felsen', 'Felswand, hoch', 'felswand klippe berg steilwand cliff rock wall mountain', 'Etwa 10 m hohe Steilwand als Kulisse, mehrere gedreht nebeneinander setzen; die Rückseite ist offen.', ['mountainside'], 700, 0),
    'felswand_breit': ('felsen', 'Felswand, breit', 'felswand klippe schlucht abbruch cliff canyon rock wall', 'Etwa 20 m breite Felskante für Schlucht, Steinbruch und Hang; Ränder und Rückseite im Hang verstecken.', ['namaqualand_cliff_02'], 700, 0),
    'baumstumpf': ('totholz', 'Baumstumpf', 'baumstumpf stumpf stubben wald holz tree stump forest', 'Zwei verwitterte Stümpfe auf eigenem Erdhügel für Waldboden und Lichtung; etwas in den Boden einsenken.', ['tree_stump_01', 'tree_stump_02'], 90, 0),
    'totholz': ('totholz', 'Toter Stamm', 'totholz baumstamm stamm liegend wald log fallen trunk dead tree', 'Zwei liegende Stämme als Hindernis oder Deckung im Wald; der große liegt auf einem Aststumpf auf.', ['dead_tree_trunk', 'dead_tree_trunk_02'], 130, 0),
    'wurzelstock': ('totholz', 'Erdböschung mit Wurzeln', 'wurzel wurzeln wurzelstock böschung hang abbruch erde roots root bank', 'Etwa 4 m breites Stück Erdhang mit freiliegenden Wurzeln für Böschung, Ufer und Hohlweg; in den Hang einsenken, Rückseite offen.', ['root_cluster_01'], 120, 0),
    'aeste_boden': ('totholz', 'Äste am Boden', 'ast äste zweig bruchholz waldboden branch twigs debris', 'Drei trockene Äste zum Streuen auf Waldboden und Wegen.', ['dry_branches_medium_01'], 45, 0),
}
meta = json.load(open(sys.argv[sys.argv.index('--') + 1])); aus = []; fehler = 0; summe = 0
for id, (gruppe, name, tags, wofuer, quellen, weite, stamm) in E.items():
    if not os.path.exists(f'{ZIEL}/{id}/{id}.fbx'): print('FEHLT', id); continue
    leer(); bpy.ops.import_scene.fbx(filepath=f'{ZIEL}/{id}/{id}.fbx'); teile = {}
    for o in sorted((o for o in bpy.context.scene.objects if o.type == 'MESH'), key=lambda o: o.name):
        t = teile.setdefault(re.sub(r'_LOD\d$', '', o.name), {}); t.setdefault('stufen', []).append(dreiecke(o))
        v = np.array([o.matrix_world @ Vector(c) for c in o.bound_box]); d = np.ptp(v, axis=0)
        if o.name.endswith('_LOD0'): t['masse'] = [round(float(d[0]), 2), round(float(d[2]), 2), round(float(d[1]), 2)]; t['unten'] = float(v[:, 2].min())
        for m in o.data.materials:
            n = re.sub(r'\.\d+$', '', m.name); da = os.listdir(f'{ZIEL}/{id}/textures')
            if not ({n + '_diff.png', n + '_diff.jpg'} & set(da)) or n + '_nor_gl.jpg' not in da or n + '_arm.jpg' not in da: print('BILD FEHLT', id, n); fehler += 1
    gr = sum(os.path.getsize(os.path.join(w, f)) for w, _, fs in os.walk(f'{ZIEL}/{id}') for f in fs if not f.endswith('.meta')); summe += gr
    gross = max(teile.values(), key=lambda t: t['masse'][1])
    e = dict(id=id, art='modell', gruppe=gruppe, name=name, tags=tags.split(), wofuer=wofuer, quelle='eigen', quellId=id, stufe='2k', masse=gross['masse'], dreiecke=max(t['stufen'][0] for t in teile.values()), satz=len(teile) > 1,
             teile=[dict(name=n, masse=t['masse'], dreiecke=t['stufen'][0], stufen=t['stufen']) for n, t in teile.items()], streuen=True, weite=weite, stamm=stamm,
             autoren=sorted({a for q in quellen for a in meta[q]['authors']}), lizenz='CC0', quellen=[dict(id=q, link=f'https://polyhaven.com/a/{q}', autoren=list(meta[q]['authors']), lizenz='CC0') for q in quellen])
    if id.startswith('felswand'): e['streuen'] = False
    aus.append(e); print(f'OK {id:18s} {gr / 1e6:5.1f} MB', {n: t['stufen'] for n, t in teile.items()}, 'Mass', gross['masse'], 'unten', [round(t['unten'], 2) for t in teile.values()])
p = os.path.normpath(os.path.join(HIER, '../../../tools/unity/repertoire/auswahl-natur.json')); json.dump(aus, open(p, 'w'), ensure_ascii=False, indent=1); print('GESAMT', round(summe / 1e6, 1), 'MB, Fehler', fehler)
