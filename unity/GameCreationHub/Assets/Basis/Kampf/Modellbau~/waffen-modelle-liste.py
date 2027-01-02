"""Modul: je Waffe Maßstab, Lage, Teile, Aufsätze, Griffe, Bilder"""
# ---------- Gemeinsame Aufsätze ----------
AR = Glb('gewehr_ar15_teile')
OBEN, UNTEN = AR.teile['Upper_low_texture_set_2_0'][4], AR.teile['Frame_low_texture_set_1_0'][4]
satz('ar_oben', AR, OBEN, orm=1024)
satz('ar_unten', AR, UNTEN, orm=1024)
stoff('ar_oben')
stoff('ar_unten')
RP = Glb('rotpunkt')
satz('rotpunkt', RP, 0, farbe=1024, normal=1024, orm=512)
stoff('rotpunkt')


def ar(n):
    """Teil des Gewehrs über den Anfang des Namens"""
    return next(v for k, v in AR.teile.items() if k.startswith(n + '_low'))


def daempfer(w, y, z, mass=1.):
    """Schalldämpfer auf die Laufachse (Höhe y), hinteres Ende bei z"""
    b = w.leg(ar('Suppressor'), 'ar_oben', an='schalldaempfer', A=VORN_MINUS_Z, mass=mass, ort=(0, y - .032 * mass, z - .347 * mass))
    w.aufsatz('schalldaempfer', muendung=(0, y, b[1][2]))


def rotpunkt(w, y, z, mass=1.2, ohne=''):
    """Rotpunkt auf die Schiene (Oberkante y)"""
    o = (0, y + .0245 * mass, z)
    for n, t in RP.teile.items():
        if 'Sphere' not in n:
            w.leg(t, 'rotpunkt', an='rotpunkt', A=VORN_PLUS_Z, mass=mass, ort=o)
    w.glas((0, o[1], z + .024 * mass), (.0128 * mass, .0128 * mass), 'rotpunkt')
    w.aufsatz('rotpunkt', sichtX=0, sichtY=o[1])


def magazin(w, teil, st, unter, um, **k):
    w.leg(teil, st, 'mag', ohne='erweitertes_magazin', **k)
    w.leg(teil, st, 'mag', an='erweitertes_magazin', form=laenger(unter, um), **k)


# ---------- Sturmgewehr ----------
w = Waffe('gewehr', VORN_MINUS_Z, 1.05, (0, .022, .028))
for n, t in AR.teile.items():
    k = n.split('_low')[0]
    st = 'ar_oben' if t[4] == OBEN else 'ar_unten'
    if k in ('Switch_scope', 'Switch_scope.001', 'Scope', 'Scope.001', 'Glass_scope', 'Glass_scope.001', 'Bolt.003', 'Mag', 'Suppressor'):
        continue
    if k.startswith('EOTech'):
        if 'Glass' not in k:
            w.leg(t, st, an='rotpunkt')
    elif k == 'Trigger':
        w.leg(t, st, 'abzug')
    elif k == 'Shutter':
        w.leg(t, st, 'verschluss')
    elif k == 'Handle':
        w.leg(t, st, an='griff')
    else:
        w.leg(t, st)
w.glas((0, .119, .072), (.0168, .0121), 'rotpunkt')
w.aufsatz('rotpunkt', sichtY=.119, zielZ=.2)
magazin(w, ar('Mag'), 'ar_unten', -.06, (0, -.06, .012))
AC = Glb('acog')
satz('acog', AC, 0, farbe=1024, normal=1024, orm=512)
b = w.leg(AC.teile['ACOG'], stoff('acog'), an='zielfernrohr', A=np.diag([-1, 1, -1]) @ VORN_PLUS_X, ort=(0, .087, .03))
w.aufsatz('zielfernrohr', sichtY=.128)
daempfer(w, .0556, .39)
w.alt(ohne='schalldaempfer,muendungsbremse', ort=(0, .0056, -.1))
w.alt('muendungsbremse', ort=(0, .0056, -.1))
w.alt(ohne='zielfernrohr,rotpunkt', ort=(0, -.0015, 0), lang=.86)
w.alt('laser', ort=(-.002, .004, -.06))
w.alt('schnellmagazin', ort=(0, .045, -.065))
w.anker(muendung=(0, .0556, .448), auswurf=(.024, .06, .03))
w.aufsatz('muendungsbremse', muendung=(0, .0556, .462))
w.aufsatz('schalldaempfer', muendung=(0, .0556, .655))
w.w['anker']['sichtY'] = .12
for a in w.w['aufsaetze']:
    if a['platz'] != 'Optik':
        a['anker']['sichtY'] = .12
    if 'laser' in a['anker']:
        a['anker']['laser'] = [a['anker']['laser'][0] - .002, a['anker']['laser'][1] + .004, a['anker']['laser'][2] - .06]
w.griff('links', 0, .006, -.015)
w.griff('mag', 0, .03, -.062)
w.griff('spann', .012, -.05, -.085)
for g in [w.w['griffe']] + [a['griffe'] for a in w.w['aufsaetze']]:
    if 'zug' in g:
        g['zug'] = {**g['spann'], 'ort': [g['spann']['ort'][0] + .012, *g['spann']['ort'][1:]]}
w.fertig()

# ---------- Pistole ----------
G = Glb('pistole_g19')
S = 960.
satz('pistole', G, G.teile['schlitten'][4], normal=1024, orm=1024, weg=[(a / S, b / S, c / S, d / S) for a, b, c, d in [
    (355, 650, 392, 676), (406, 650, 456, 676), (356, 526, 408, 544), (222, 92, 244, 142), (906, 20, 950, 40), (912, 242, 950, 258), (472, 104, 534, 128)]])
stoff('pistole')
w = Waffe('pistole', VORN_PLUS_Z, .95, (0, .0085, .028))
w.leg(G.teile['schlitten'], 'pistole', 'slide')
w.leg(G.teile['griffstueck'], 'pistole')
magazin(w, G.teile['magazin'], 'pistole', -.055, (0, -.03, -.01))
daempfer(w, .062, .118, .72)
w.alt('zielfernrohr', ort=(0, .003, -.02))
w.alt('laser', ort=(0, .008, -.03))
w.alt('schnellmagazin', ort=(0, .028, -.005))
w.anker(sichtY=.0803, muendung=(0, .062, .128), auswurf=(.015, .072, .03))
w.aufsatz('schalldaempfer', muendung=(0, .062, .3))
w.aufsatz('zielfernrohr', sichtY=.0915)
w.fertig()

# ---------- Maschinenpistole ----------
G = Glb('mp5')
satz('mp', G, G.teile['Receiver_low_low_0'][4], orm=1024, weg=[(.36, .795, .62, .815)])
satz('mp_magazin', G, G.teile['Mag_low_Maglow_0'][4], farbe=1024, normal=1024, orm=512)
stoff('mp')
stoff('mp_magazin')
w = Waffe('mp', VORN_PLUS_Z, 1, (0, 0, .008))
for n, t in G.teile.items():
    k = n.split('_low')[0]
    if k != 'Mag':
        w.leg(t, 'mp', {'Bolt': 'verschluss', 'Trigger': 'abzug', 'CH': 'spann'}.get(k, 'base'))
magazin(w, G.teile['Mag_low_Maglow_0'], 'mp_magazin', -.06, (0, -.05, .014))
daempfer(w, .072, .335, .85)
rotpunkt(w, .113, .055)
w.alt('muendungsbremse', ort=(0, .022, -.002))
w.alt('laser', ort=(-.001, .012, -.05))
w.alt('griff', ort=(0, -.009, -.02))
w.alt('schnellmagazin', ort=(0, .06, -.012))
w.anker(sichtY=.1255, zielZ=.21, muendung=(0, .072, .35), auswurf=(.024, .07, .055))
w.aufsatz('rotpunkt', sichtY=.113 + .0294)
w.aufsatz('muendungsbremse', muendung=(0, .072, .4))
w.aufsatz('schalldaempfer', muendung=(0, .072, .545))
w.griff('links', 0, -.008, -.01)
w.griff('mag', 0, .055, -.012)
w.griff('spann', 0, .038, .0875)
w.fertig()

# ---------- Schrotflinte ----------
G = Glb('schrotflinte')
satz('schrotflinte', G, 0, orm=1024)
stoff('schrotflinte')
w = Waffe('schrotflinte', VORN_PLUS_X, 1, (0, -.041, .1485))
t = G.teile['Remington870_Material_0']
k = stuecke(t[0] @ VORN_PLUS_X.T, t[3])
R = np.arange(len(t[3]))
SCHIENE = (13, 15, 17, 23)
w.leg(t, 'schrotflinte', nur=lambda P, I: ~np.isin(k, (2, 10, 25, 22)))
w.leg(t, 'schrotflinte', 'pump', nur=lambda P, I: np.isin(k, (2, 10, 25)))
w.leg(t, 'schrotflinte', 'abzug', nur=lambda P, I: k == 22)
rotpunkt(w, .067, .09, 1.1)
w.drehe('rechts', (12, 0, 0), um=(0, -.005, -.01))  # Hand liegt am Schafthals, es gibt keinen Pistolengriff
w.griff('rechts', 0, .004, -.002)
w.alt(gruppe='patrone')
w.alt('griff', gruppe='pump', ort=(0, -.013, .02))
w.alt('laser', ort=(0, -.01, -.02))
w.anker(sichtY=.0675, zielZ=.2, muendung=(0, .043, .645), auswurf=(.02, .045, .1))
w.aufsatz('rotpunkt', sichtY=.067 + .027)
w.fertig()

# ---------- Scharfschützengewehr ----------
G = Glb('scharfschuetzengewehr')
satz('scharfschuetze', G, 0, orm=1024)
stoff('scharfschuetze')
w = Waffe('scharfschuetze', VORN_PLUS_Z, 1, (0, -.021, -.0425))
for n, t in G.teile.items():
    k = n.split('_')[0]
    if k == 'mag':
        magazin(w, t, 'scharfschuetze', -.03, (0, -.035, 0))
    else:
        w.leg(t, 'scharfschuetze', {'bolt': 'bolt', 'boltback': 'bolt', 'trigger': 'abzug', 'bullet': 'mag'}.get(k, 'base'), an='zielfernrohr' if k == 'scope' else '')
daempfer(w, .0575, .8, 1.05)
w.ausschnitt('', 'zielfernrohr', -1, .3, (0, .0195, .18))
w.ausschnitt('', 'zielfernrohr', .3, 1, (0, .0195, -.36))
w.alt('schnellmagazin', ort=(0, .02, .025))
w.anker(kammerachse=(0, .056, 0), muendung=(0, .0575, .853), auswurf=(.02, .06, .06), sichtY=.127)
w.aufsatz('zielfernrohr', sichtY=.1105)
w.aufsatz('schalldaempfer', muendung=(0, .0575, 1.06))
w.griff('mag', 0, .02, .025)
w.fertig()

# ---------- Maschinengewehr ----------
G = Glb('mg')
satz('mg', G, 0, orm=1024)
stoff('mg')
w = Waffe('mg', VORN_PLUS_Z, 1, (0, -.019, -.0425))
for n, t in G.teile.items():
    k = n.split('_minimi')[0]
    if k == 'mag':
        magazin(w, t, 'mg', -.04, (0, -.04, 0))
    else:
        gr = 'mag' if k.startswith('bullet') else {'trigger': 'abzug', 'cover': 'deckel', 'loaderlid': 'deckel', 'bolt': 'verschluss'}.get(k, 'base')
        w.leg(t, 'mg', gr)
rotpunkt(w, .108, .02)
w.alt('muendungsbremse', ort=(0, .012, -.02))
w.alt('griff', ort=(0, -.017, 0))
w.alt('schnellmagazin', ort=(-.01, .01, -.03))
w.anker(sichtY=.119, muendung=(0, .064, .65), auswurf=(.03, .03, .07))
w.aufsatz('rotpunkt', sichtY=.108 + .0294)
w.aufsatz('muendungsbremse', muendung=(0, .064, .67))
w.w['deckelachse'] = [0, .09, .133]
w.griff('links', 0, -.017, 0)
w.griff('mag', -.01, .0, -.035)
w.griff('deckel', .008, .065, -.15, von='spann')
w.griff('deckelauf', 0, .105, .105, von='deckel')
w.fertig()

# ---------- Präzisionsgewehr ----------
G = Glb('dmr')
S = 960.
satz('dmr', G, G.teile['Body_0_mat0'][4], normal=1024, orm=1024, rechne=True, weg=[(a / S, b / S, c / S, d / S) for a, b, c, d in [
    (418, 52, 434, 116), (126, 68, 166, 82), (84, 72, 104, 84), (104, 94, 124, 108), (276, 156, 290, 182), (298, 180, 312, 202),
    (156, 290, 216, 304), (434, 226, 456, 350), (222, 308, 264, 330)]])
satz('dmr_zf', G, G.teile['Scope_3_mat0.003'][4], normal=1024, orm=512, rechne=True)
stoff('dmr')
stoff('dmr_zf')
w = Waffe('dmr', VORN_PLUS_X, 1, (0, -.022, -.067))
w.leg(G.teile['Body_0_mat0'], 'dmr')
w.leg(G.teile['Reciever_2_mat0.002'], 'dmr', 'verschluss')
w.leg(G.teile['Scope_3_mat0.003'], 'dmr_zf', an='zielfernrohr')
magazin(w, G.teile['Mag_1_mat0.001'], 'dmr', -.06, (0, -.05, .008))
daempfer(w, .043, .61, 1.)
rotpunkt(w, .08, .05)
w.alt(ohne='zielfernrohr,rotpunkt', ort=(0, -.01, 0))
w.alt('muendungsbremse', ort=(0, -.007, -.05))
w.alt('schnellmagazin', ort=(0, .02, -.055))
w.anker(sichtY=.1115, muendung=(0, .043, .632), auswurf=(.025, .045, .062))
w.aufsatz('zielfernrohr', sichtY=.119)
w.aufsatz('rotpunkt', sichtY=.08 + .0294)
w.aufsatz('schalldaempfer', muendung=(0, .043, .862))
w.aufsatz('muendungsbremse', muendung=(0, .043, .64))
w.griff('mag', 0, .02, -.055)
w.griff('spann', .012, -.05, -.085)
for g in [w.w['griffe']] + [a['griffe'] for a in w.w['aufsaetze']]:
    if 'zug' in g:
        g['zug'] = {**g['spann'], 'ort': [g['spann']['ort'][0] + .012, *g['spann']['ort'][1:]]}
w.fertig()

# ---------- Raketenwerfer ----------
G = Glb('raketenwerfer')
NAMEN = {'pCube12_black_metal_0': 'rohr', 'pCube12_plastek_0': 'griff', 'pCube12_wood_0': 'holz', 'pCube12_with_metal_0': 'abzug', 'pCube12_bast_0': 'band'}


def nachdunkeln(k, metall=None, saettigung=1.):
    def f(farbe, mr):
        l = farbe.mean(-1, keepdims=True)
        farbe = (l + (farbe - l) * saettigung) * k
        if metall is not None:
            mr[..., 2] *= metall
        return farbe, mr
    return f


T = {n: t[4] for n, t in G.teile.items()}
satz('rakw_rohr', G, T['pCube12_black_metal_0'], farbe=1024, normal=1024, orm=512, wandel=nachdunkeln(.62))
satz('rakw_griff', G, T['pCube12_plastek_0'], farbe=512, normal=512, orm=256, wandel=nachdunkeln(.45, saettigung=.55))
satz('rakw_holz', G, T['pCube12_wood_0'], farbe=1024, normal=1024, orm=512, wandel=nachdunkeln(.5, saettigung=.62))
satz('rakw_abzug', G, T['pCube12_with_metal_0'], farbe=512, normal=512, orm=256, weg=[(.70, 0, .86, .34)], wandel=nachdunkeln(.4))
satz('rakw_band', G, T['pCube12_bast_0'], farbe=512, normal=512, orm=256, wandel=nachdunkeln(.4))


def helle_schrift(f):
    m = (f.min(-1) > 175) & (np.indices(f.shape[:2])[1] > .4 * f.shape[1]) & (np.indices(f.shape[:2])[0] < .3 * f.shape[0])
    return binary_dilation(m, iterations=6)


def rakete_farbe(f, mr):
    blau = (f[..., 2] > f[..., 0] * 1.2)[..., None]  # türkise Spitze wird Stahl
    f = np.where(blau, f.mean(-1, keepdims=True) * .5, f)
    l = f.mean(-1, keepdims=True)
    return (l + (f - l) * .75) * .55, mr


satz('rakete', G, T['pCylinder8_rocket_0'], farbe=1024, normal=1024, orm=512, weg=[(.43, .02, .53, .25)], schrift=helle_schrift, wandel=rakete_farbe)
for n in ('rakw_rohr', 'rakw_griff', 'rakw_holz', 'rakw_abzug', 'rakw_band', 'rakete'):
    stoff(n)
w = Waffe('raketenwerfer', VORN_MINUS_Z, 1, (0, .01, -.16))
for n, t in G.teile.items():
    if n in NAMEN:
        w.leg(t, 'rakw_' + NAMEN[n])
RAK = (-.0595, .056 - .162, .136 + .06)  # Kopf sitzt vor der Mündung, Treibsatz im Rohr
w.leg(G.teile['pCylinder8_rocket_0'], 'rakete', 'rocket', ort=RAK)
w.anker(sichtX=-.026, sichtY=.147, zielZ=.34, muendung=(0, .056, .14))
w.griff('rakete', 0, -.03, -.27)
w.griff('davor', 0, 0, .24, von='rakete')
w.fertig()

# ---------- Granate ----------
G = Glb('splittergranate')


def gelbe_schrift(f):
    m = (f[..., 0] - f[..., 2] > 45) & (np.indices(f.shape[:2])[0] < .5 * f.shape[0])
    return binary_dilation(m, iterations=5)


satz('granate', G, 0, farbe=1024, normal=1024, orm=512, weg=[(.29, .47, .42, .56)], schrift=gelbe_schrift)
stoff('granate')
w = Waffe('granate', VORN_MINUS_Z, 1, (0, -.012, .0))
for n, t in G.teile.items():
    if '.001' not in n:
        w.leg(t, 'granate', 'nade')
w.fertig()
