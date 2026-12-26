"""Zuschnitt der Weltkarte von Meridian: Welche Staaten und Provinzen bilden welches Gebiet, welche Region, welche Seewege gibt es.
Rein spielerisch, nach Geografie benannt. Grenzverläufe sind keine politische Aussage."""

# Kürzel, Name auf der Karte, Bonus an Truppen
REGIONEN = [
    ('arktis', 'Arktis', 3), ('nordamerika', 'Nordamerika', 5), ('suedamerika', 'Südamerika', 3), ('europa', 'Europa', 6), ('afrika', 'Afrika', 5),
    ('orient', 'Orient', 4), ('asien', 'Asien', 7), ('ozeanien', 'Ozeanien', 4), ('antarktis', 'Antarktis', 2),
]
# Kürzel, Name, Region, Vulkan (Länge, Breite) oder None, taugt als Hauptstadt
GEBIETE = [
    ('alaska', 'Alaska', 'arktis', None, 0), ('nunavut', 'Nunavut', 'arktis', None, 0), ('groenland', 'Grönland', 'arktis', None, 0), ('island', 'Island', 'arktis', (-19.0, 64.6), 0),
    ('westkanada', 'Westkanada', 'nordamerika', None, 0), ('ostkanada', 'Ostkanada', 'nordamerika', None, 1), ('weststaaten', 'Weststaaten', 'nordamerika', (-110.6, 44.5), 1),
    ('oststaaten', 'Oststaaten', 'nordamerika', None, 1), ('mexiko', 'Mexiko', 'nordamerika', (-98.6, 19.0), 1), ('karibik', 'Karibik', 'nordamerika', None, 0),
    ('orinoko', 'Orinoko', 'suedamerika', None, 1), ('amazonien', 'Amazonien', 'suedamerika', None, 0), ('brasilien', 'Brasilien', 'suedamerika', None, 1),
    ('anden', 'Anden', 'suedamerika', (-68.0, -17.5), 1), ('patagonien', 'Patagonien', 'suedamerika', None, 1),
    ('britannien', 'Britannien', 'europa', None, 1), ('nordland', 'Nordland', 'europa', None, 1), ('westeuropa', 'Westeuropa', 'europa', None, 1), ('mitteleuropa', 'Mitteleuropa', 'europa', None, 1),
    ('mittelmeer', 'Mittelmeer', 'europa', (14.6, 40.9), 1), ('dnjepr', 'Dnjepr', 'europa', None, 0), ('wolga', 'Wolga', 'europa', None, 1),
    ('sahara', 'Sahara', 'afrika', None, 1), ('westafrika', 'Westafrika', 'afrika', None, 1), ('niltal', 'Niltal', 'afrika', None, 1), ('ostafrika', 'Ostafrika', 'afrika', (37.3, -3.1), 1),
    ('kongo', 'Kongo', 'afrika', None, 1), ('suedafrika', 'Südafrika', 'afrika', None, 1), ('madagaskar', 'Madagaskar', 'afrika', None, 0),
    ('levante', 'Levante', 'orient', None, 1), ('arabien', 'Arabien', 'orient', None, 1), ('persien', 'Persien', 'orient', None, 1), ('turkestan', 'Turkestan', 'orient', None, 1),
    ('ural', 'Ural', 'asien', None, 0), ('sibirien', 'Sibirien', 'asien', None, 1), ('kamtschatka', 'Kamtschatka', 'asien', (160.6, 56.0), 0), ('mongolei', 'Mongolei', 'asien', None, 1),
    ('gelberfluss', 'Gelber Fluss', 'asien', None, 1), ('jangtse', 'Jangtse', 'asien', None, 1), ('japan', 'Japan', 'asien', (138.7, 35.4), 1), ('indochina', 'Indochina', 'asien', None, 1), ('indien', 'Indien', 'asien', None, 1),
    ('sundainseln', 'Sundainseln', 'ozeanien', (112.9, -7.9), 1), ('philippinen', 'Philippinen', 'ozeanien', None, 1), ('neuguinea', 'Neuguinea', 'ozeanien', None, 0),
    ('westaustralien', 'Westaustralien', 'ozeanien', None, 1), ('ostaustralien', 'Ostaustralien', 'ozeanien', None, 1), ('neuseeland', 'Neuseeland', 'ozeanien', (175.6, -39.2), 0),
    ('westantarktis', 'Westantarktis', 'antarktis', None, 0), ('koeniginmaud', 'Königin-Maud-Land', 'antarktis', None, 0), ('wilkesland', 'Wilkesland', 'antarktis', (167.2, -77.5), 0),
]
# Ganze Staaten (ISO-Kürzel von Natural Earth)
STAATEN = {
    'groenland': 'GRL', 'island': 'ISL FRO', 'mexiko': 'MEX', 'karibik': 'GTM BLZ HND SLV NIC CRI PAN CUB HTI DOM JAM PRI BHS TTO GLP',
    'orinoko': 'COL VEN GUY SUR ECU', 'anden': 'PER BOL', 'patagonien': 'ARG CHL URY PRY FLK',
    'britannien': 'GBR IRL IMN', 'nordland': 'NOR SWE FIN DNK EST LVA LTU ALD', 'westeuropa': 'FRA ESP PRT BEL NLD LUX AND CHE MCO', 'mitteleuropa': 'DEU POL CZE AUT SVK HUN LIE SVN',
    'mittelmeer': 'ITA HRV BIH SRB MNE KOS ALB MKD GRC BGR ROU MLT SMR VAT', 'dnjepr': 'UKR BLR MDA',
    'sahara': 'MAR SAH DZA TUN MRT MLI NER LBY', 'westafrika': 'SEN GMB GNB GIN SLE LBR CIV GHA TGO BEN NGA BFA CPV', 'niltal': 'EGY SDN SDS ERI TCD', 'ostafrika': 'ETH SOM SOL KEN UGA TZA DJI RWA BDI',
    'kongo': 'CMR CAF COD COG GAB GNQ AGO STP ZMB', 'suedafrika': 'ZAF NAM BWA ZWE MOZ MWI LSO SWZ', 'madagaskar': 'MDG COM MUS',
    'levante': 'TUR GEO ARM AZE SYR LBN ISR PSX JOR IRQ CYP CYN ESB WSB', 'arabien': 'SAU YEM OMN ARE QAT BHR KWT', 'persien': 'IRN AFG PAK', 'turkestan': 'KAZ UZB TKM KGZ TJK KAB',
    'mongolei': 'MNG', 'japan': 'JPN KOR PRK', 'indochina': 'MMR THA LAO KHM VNM', 'indien': 'IND NPL BTN BGD LKA KAS',
    'sundainseln': 'MYS BRN TLS SGP', 'philippinen': 'PHL TWN PLW', 'neuguinea': 'PNG SLB', 'neuseeland': 'NZL NCL VUT FJI',
}
# Einzelne Provinzen
PROVINZEN = {
    'CAN': {'nunavut': 'Nunavut|Northwest Territories', 'alaska': 'Yukon', 'westkanada': 'British Columbia|Alberta|Saskatchewan|Manitoba', 'ostkanada': '*'},
    'USA': {'alaska': 'Alaska', '-': 'Hawaii',
            'weststaaten': 'Washington|Oregon|California|Nevada|Idaho|Montana|Wyoming|Utah|Arizona|Colorado|New Mexico|North Dakota|South Dakota|Nebraska|Kansas|Oklahoma|Texas', 'oststaaten': '*'},
    'BRA': {'amazonien': 'Roraima|Pará|Acre|Amapá|Amazonas|Rondônia|Mato Grosso|Tocantins|Maranhão', 'brasilien': '*'},
    'AUS': {'-': 'Macquarie Island|Lord Howe Island', 'westaustralien': 'Western Australia|Northern Territory|South Australia', 'ostaustralien': '*'},
    'CHN': {'-': 'Paracel Islands', 'jangtse': 'Xizang|Yunnan|Guangxi|Guangdong|Hainan|Fujian|Zhejiang|Shanghai|Sichuan|Chongqing|Guizhou|Hunan|Jiangxi|Hubei|Anhui|Qinghai|Jiangsu', 'gelberfluss': '*'},
    'IDN': {'neuguinea': 'Papua|Papua Barat', 'sundainseln': '*'},
}
# Seewege: von, nach, Wegpunkte (Länge, Breite) übers Wasser. Alles, was sich berührt, ist ohnehin benachbart.
SEEWEGE = [
    ('alaska', 'kamtschatka', []), ('nunavut', 'groenland', []), ('groenland', 'island', []), ('island', 'britannien', []), ('island', 'nordland', []), ('ostkanada', 'groenland', []),
    ('oststaaten', 'karibik', []), ('oststaaten', 'westeuropa', [(-50, 41), (-28, 44)]), ('brasilien', 'westafrika', []),
    ('britannien', 'westeuropa', []), ('britannien', 'nordland', []), ('nordland', 'mitteleuropa', []), ('westeuropa', 'sahara', []), ('mittelmeer', 'sahara', []), 
    ('niltal', 'arabien', []), ('ostafrika', 'arabien', []), ('ostafrika', 'madagaskar', []), ('suedafrika', 'madagaskar', []), ('madagaskar', 'indien', []),
    ('arabien', 'indien', [(63, 17)]), ('japan', 'kamtschatka', []), ('japan', 'philippinen', []), ('philippinen', 'jangtse', []), ('philippinen', 'sundainseln', []), ('philippinen', 'neuguinea', []),
    ('sundainseln', 'westaustralien', []), ('neuguinea', 'ostaustralien', []), ('ostaustralien', 'neuseeland', []), ('madagaskar', 'westaustralien', [(80, -30)]),
    ('weststaaten', 'japan', [(-145, 40), (-169, 42), (165, 41)]),
    ('nunavut', 'sibirien', [(-96, 84), (104, 84)]),
    ('patagonien', 'westantarktis', []), ('suedafrika', 'koeniginmaud', []), ('westaustralien', 'wilkesland', []), ('neuseeland', 'wilkesland', []), ('neuseeland', 'westantarktis', [(-160, -62)]),
]

# Kleine Inseln etwas größer als in echt, damit eine Armee darauf passt: Faktor, Versatz in Grad (Ost, Nord)
GROESSER = {'island': (1.7, 0, 0), 'britannien': (1.28, -1.3, 0.9), 'neuseeland': (1.35, 1.0, 0), 'philippinen': (1.25, 0.8, 0), 'japan': (1.12, 1.0, 0)}
