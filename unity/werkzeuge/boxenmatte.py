"""Gummimatte unter dem Bike in der Werkstatt: Texturen/boxenmatte_farbe.jpg, _normal.png, _maske.png (2048 × 980, 2,72 × 1,30 m).
Riffelung aus kurzen Stegen, umlaufender Rand, eigener Schriftzug, dazu Staub, Reifenspuren und Erdkrümel. Alles gerechnet, keine fremden Bilder.
Aufruf: python3 unity/werkzeuge/boxenmatte.py  (braucht numpy und pillow)"""
import pathlib
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HIER = pathlib.Path(__file__).resolve().parents[1] / 'GameCreationHub/Assets'
ZIEL = HIER / 'Spiele/motocross/Texturen'
B, H, METER = 2048, 980, 2048 / 2.72
rng = np.random.default_rng(12)
Y, X = np.mgrid[0:H, 0:B] / METER  # Meter, X entlang des Bikes, Y vom Bike weg nach rechts


def rausch(fein, stufen=4):
    """Weiches Rauschen 0…1; fein = Wellen je Meter in der gröbsten Stufe"""
    o, w, s = np.zeros((H, B)), 1, 0
    for _ in range(stufen):
        a, b = max(2, int(H / METER * fein) + 2), max(2, int(B / METER * fein) + 2)
        k = Image.fromarray(rng.random((a, b)).astype('float32')).resize((B, H), Image.BICUBIC)
        o += w * np.asarray(k); s += w; w *= .5; fein *= 2.1
    o /= s
    return np.clip((o - .5) * 1.8 + .5, 0, 1)


def stufe(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


# ---------- Form (Höhe in Millimetern) ----------
rand = np.minimum(np.minimum(X, B / METER - X), np.minimum(Y, H / METER - Y))
innen = stufe(.050, .056, rand)
# Stege abwechselnd längs und quer, 26 mm im Raster
R = .026
zx, zy = np.floor(X / R), np.floor(Y / R); u, v = X / R - zx - .5, Y / R - zy - .5
quer = (zx + zy) % 2 == 0
a, b = np.where(quer, u, v), np.where(quer, v, u)
steg = 1 - stufe(.10, .17, np.hypot(np.maximum(abs(a) - .26, 0), b))
hoch = 1.6 * steg * innen + 1.6 * (1 - innen) - 1.2 * (stufe(.044, .047, rand) - stufe(.053, .056, rand))
# Feld für den Schriftzug: glatt, auf der Seite zum Betrachter
schrift = ImageFont.truetype(str(HIER / 'Basis/Kampf/Anzeige/Resources/Schrift/Aileron-Heavy.ttf'), 74)
druck = Image.new('L', (B, H)); z = ImageDraw.Draw(druck); TEXT = 'GAME CREATION HUB'; LUFT = 9
weit = sum(z.textlength(c, font=schrift) + LUFT for c in TEXT) - LUFT; x = (B - weit) / 2; my = H - int(.142 * METER)
feld = Image.new('L', (B, H)); ImageDraw.Draw(feld).rounded_rectangle((x - 46, my - 52, x + weit + 46, my + 52), 14, fill=255)
for c in TEXT: z.text((x, my), c, font=schrift, fill=255, anchor='lm'); x += z.textlength(c, font=schrift) + LUFT
feld = np.asarray(feld.filter(ImageFilter.GaussianBlur(1.5))) / 255.; druck = np.asarray(druck.filter(ImageFilter.GaussianBlur(.6))) / 255.
hoch = hoch * (1 - feld) + 1.0 * feld

# ---------- Schmutz ----------
grob, mittel, fein = rausch(2.2), rausch(9), rausch(60, 3)
tief = 1 - np.clip(hoch / 1.6, 0, 1)  # Staub liegt zwischen den Stegen
staub = np.clip(.14 + .55 * stufe(.52, 1, grob * .7 + mittel * .3) + .5 * stufe(.12, .0, rand) * mittel, 0, 1) * (.22 + .78 * tief) * (.6 + .8 * fein)
# Zwei Reifenspuren entlang der Mitte: Stollenmuster aus Erde, zum Ende hin schwächer
mitte = H / METER / 2; spur = np.zeros((H, B))
for versatz, von, bis, kraft in ((-.015, 0, 1.15, .95), (.045, .35, 2.72, .60)):
    q = Y - mitte - versatz - .018 * np.sin(X * 2.1 + versatz * 40); p = (X + (abs(q) > .028) * .021) / .042
    klotz = (stufe(.36, .26, abs(p - np.floor(p) - .5))) * np.clip(stufe(.027, .021, abs(q)) + stufe(.013, .009, abs(abs(q) - .046)), 0, 1)
    spur = np.maximum(spur, klotz * kraft * stufe(von - .02, von + .2, X) * stufe(bis + .02, bis - .45, X) * stufe(.28, .62, mittel * .5 + fein * .5))
# Einzelne Krümel, am Rand und an den Spuren mehr
kruemel = np.zeros((H, B)); bild = Image.new('L', (B, H)); z = ImageDraw.Draw(bild)
for _ in range(520):
    kx = rng.random() * B; ky = (rng.normal(.5, .16) if rng.random() < .55 else rng.random()) * H; g = rng.uniform(1.2, 3.2) * (1 + 1.6 * (rng.random() < .10))
    w = rng.random(7) * .6 + .7; z.polygon([(kx + g * w[i] * np.cos(i * .9), ky + g * w[i] * np.sin(i * .9)) for i in range(7)], fill=int(rng.uniform(150, 255)))
kruemel = np.asarray(bild.filter(ImageFilter.GaussianBlur(.7))) / 255.
erde = np.clip(np.maximum(staub * .55, np.maximum(spur * .88, kruemel)), 0, 1)

# ---------- Kontaktschatten ----------
# Das Bike steht immer gleich auf der Matte (Boxenplatz.cs), sein weicher Schatten liegt deshalb fest im Bild. Ohne ihn schien es zu schweben: Reifen .74 m vor und hinter der Mitte
laengs, seit = X - B / METER / 2, Y - H / METER / 2
schatten = .42 * np.exp(-(laengs / .95) ** 4 - (seit / .27) ** 2)
for m in (-.74, .74):
    schatten = 1 - (1 - schatten) * (1 - .55 * np.exp(-((laengs - m) / .30) ** 2 - (seit / .13) ** 2)) * (1 - .80 * np.exp(-((laengs - m) / .13) ** 2 - (seit / .065) ** 2))
frei = 1 - schatten

# ---------- Bilder ----------
gummi = np.array([31, 32, 34.]) * (1 + .22 * (fein - .5) + .16 * (mittel - .5) + .42 * np.clip(hoch / 1.6, 0, 1) - .16)[..., None]
abrieb = np.clip(druck * (.84 - .22 * stufe(.52, .85, mittel) - .22 * stufe(.60, .72, fein)), 0, 1)
f = gummi * (1 - abrieb[..., None]) + np.array([176, 172, 162.]) * abrieb[..., None]
lehm = np.array([112, 88, 66.]) * (.78 + .44 * fein)[..., None]
f = (f * (1 - erde[..., None]) + lehm * erde[..., None]) * frei[..., None]
Image.fromarray(f.clip(0, 255).astype('uint8')).save(ZIEL / 'boxenmatte_farbe.jpg', quality=93, subsampling=0)
h = (hoch + 1.4 * kruemel + .9 * spur + .18 * fein + .25 * staub) / 1000 * METER  # in Bildpunkten
gx, gy = (np.roll(h, 1, 1) - np.roll(h, -1, 1)) / 2, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2  # Grün zeigt nach oben (OpenGL)
n = np.dstack([gx, gy, np.ones_like(h)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
Image.fromarray(((n * .5 + .5) * 255).round().astype('uint8')).save(ZIEL / 'boxenmatte_normal.png', optimize=True)
glatt = np.clip((.40 + .10 * np.clip(hoch / 1.6, 0, 1) - .12 * mittel) * (1 - erde) + .12 * erde, 0, 1) * (.35 + .65 * frei)
ao = np.clip(1 - .35 * tief * innen * (1 - feld), 0, 1) * frei
# Gummi ist so dunkel, dass man fast nur seinen Glanz sieht. Schwarz und „Metall“ zusammen spiegeln nichts: So wird es im Kontaktschatten wirklich dunkel
metall = stufe(.25, .75, schatten)
Image.fromarray((np.dstack([metall, ao, np.ones_like(h) * .5, glatt]) * 255).astype('uint8')).save(ZIEL / 'boxenmatte_maske.png', optimize=True)
