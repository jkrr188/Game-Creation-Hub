using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Basis.Hub.Editor;

/// Licht, Himmel, Dunst und Kamerabild aller Strecken an einer Stelle. Tiefe Sonne quer zur Bahn, warmes Licht gegen blauen Himmelsschatten, Dunst staffelt die Ferne.
/// Der Himmel wird vorher aufbereitet: Vorher warf er bis zu viermal so viel Licht wie eingestellt (HDRP nimmt an, dass jedes Bild genau 1 Lux wirft),
/// dadurch war der Schatten so hell wie die Sonne und alles flach. Jetzt stimmen die Lux, die gemalte Sonne zählt nicht doppelt, und von unten kommt Licht vom Boden statt vom Meer im Foto
public static class MotocrossLicht
{
    // ---------- Zahlen zum Nachstellen ----------
    class Ort
    {
        public string himmel;                    // Repertoire
        public float hoch, richtung;             // Sonne: Grad über dem Horizont, Himmelsrichtung, aus der sie scheint
        public float lux, blau;                  // Beleuchtung durch Sonne (senkrecht zum Strahl) und Himmel (auf den Boden)
        public Vector3 sonne;                    // Farbe des Sonnenlichts, linear
        public Vector3 boden;                    // Farbe des Bodens ringsum (linear): Rückstrahlung von unten
        public float sicht, dunsthoehe = 6500;   // Luft: Sichtweite am Boden in Metern (frei = 37 %), nach oben dünner: je 940 m auf 37 %, sonst stünden die Berge klar über einem Nebelband
        public Color dunst = Color.white;
        public float strahlen;                   // Lichtstrahlen zwischen Bäumen: Sichtweite im Walddunst, 0 = keine
        public Vector2 hell;                     // Grenzen der Belichtung (EV)
        public float korrektur, waerme, kontrast, saettigung;
        public float schatten; public Vector3 stufen; // Reichweite und Grenzen der Schattenstufen in Metern
        public float wolken;                     // wie dunkel ein Wolkenschatten ist, 0 = keine
        public float ausgleich;                  // Himmel: Schein um die Sonne sanfter, dafür die dunkle Seite heller, 0 = wie im Foto
        public float gold;                       // Himmel: färbt Horizont und Wolken zur Sonne hin golden, 0 = wie im Foto
        public float dunstschatten = 1;          // so dunkel ist der Schatten im Dunst. Unter 1: Neben der Kamera steht keine harte Kante zwischen Licht und Schatten in der Luft
        public float dunsthimmel = .6f, dunstweich = .5f;         // Himmelslicht in der nahen Luft, Unschärfe durch den Dunst
        public float buendel = .72f, streuung = 1.1f;             // Dunst: wie eng er das Sonnenlicht nach vorn wirft (größer = greller Hof um die Sonne), wie hell
        public bool film;                        // Filmkurve (ACES): tiefes Schwarz, helle Stellen laufen weich aus statt weiß auszureißen. Aus: neutrale Kurve
        public bool lichter;                     // Blick zur Sonne: holt alles über Weiß (bis zum Dreißigfachen) in einen sichtbaren Verlauf zurück, darunter bleibt das Bild gleich
        public float farbstich;                  // Minus = grüner, Plus = rosa
        public float himmelsblick = 1;           // so hell ist der sichtbare Himmel (und mit ihm der Dunst), das Licht im Schatten bleibt gleich. Unter 1: Der Himmel behält neben dunklem Boden sein Blau
        public Vector3 tiefen = new(.99f, 1, 1.02f); // Farbe der dunklen Stellen (1 = wie gerechnet)
        public float aufhellung = 1.25f;         // Licht im Schatten: steht für das, was der besonnte Boden ringsum zurückwirft (rechnet sonst niemand, SSGI ist aus)
        public float glanz = 1.15f;              // Spiegelung des Himmels auf Lack und Metall
        public bool sonnenglanz = true;          // Glanz der Sonne auf Oberflächen. Aus: Nasser Boden im Gegenlicht wird nicht weiß wie Schnee (der Himmel spiegelt sich weiter)
        public bool spiegel;                     // Spiegelungen auf nassem Boden (SSR, rund 1 ms)
    }
    /// Goldener Abend: Sonne schräg von links vorn, blaue Schatten, Wolkenbänder
    static readonly Ort HEIDE = new()
    {
        himmel = "rep:abend_wolken", hoch = 15, richtung = 305, lux = 46000, blau = 8000, sonne = new(1, .78f, .53f), boden = new(.16f, .13f, .07f),
        sicht = 5200, dunst = new(1, .98f, .96f), strahlen = 380, hell = new(9.8f, 13.6f), korrektur = 1, waerme = 2, kontrast = 22, saettigung = -8, film = true, lichter = true, buendel = .6f,
        schatten = 210, stufen = new(11, 34, 90), wolken = .55f,
    };
    /// Goldene Stunde im Tagebau: tiefe Sonne quer zu den langen Geraden, Wolkenbänke, die zur Sonne hin golden werden, lange Schatten.
    /// dunst: leicht blau, zur Sonne hin färbt ihn der goldene Himmel warm. streuung halb so hoch wie zuvor, sonst lag im Gegenlicht ein heller Schleier schon auf den ersten 100 m.
    /// Unter 18 Grad läge mehr als ein Zehntel der Bahn im Schatten der Wände. himmelsblick: Der Himmel behält neben dem dunklen Boden seine Farbe. tiefen: Blau in den Schatten auf 90 % (linear), dort lag es über Grün
    static readonly Ort GRUBE = new()
    {
        himmel = "rep:nachmittag_wolken", gold = 1, hoch = 19, richtung = 290, lux = 54000, blau = 9500, sonne = new(1, .79f, .52f), boden = new(.30f, .13f, .07f),
        himmelsblick = .78f, tiefen = new(1, 1, .955f), sicht = 6200, dunst = new(.90f, .97f, 1.10f), strahlen = 0, hell = new(10.1f, 14.2f), korrektur = .9f, waerme = 3, farbstich = -5, kontrast = 26, saettigung = -10, ausgleich = .15f, lichter = true, aufhellung = 1.15f, buendel = .64f, streuung = .55f, dunsthimmel = .45f,
        schatten = 200, stufen = new(11, 34, 90), wolken = .45f,
    };
    /// Klarer Morgen im Bergwald: Die Sonne kommt schräg durch die Stämme, der Frühdunst zeigt ihre Bahnen.
    /// Der Schleier vor nahen Bäumen war Sonnenlicht in der Luft, das auch im Schatten zu 40 % stehen blieb (dunstschatten .6). Jetzt bleiben 8 %: Die Luft im Schatten ist klar, die Bahnen
    /// heben sich fast wie vorher ab (streuung × dunstschatten .29 statt .36), und die Staffelung in der Tiefe macht allein die Sichtweite
    static readonly Ort WALD = new()
    {
        himmel = "rep:abend_schleier", hoch = 27, richtung = 135, lux = 46000, blau = 6800, sonne = new(1, .87f, .68f), boden = new(.07f, .07f, .04f),
        himmelsblick = .68f, glanz = 1.1f, sicht = 490, dunsthoehe = 260, dunst = new(.95f, .99f, 1.04f), hell = new(8.6f, 13.5f), korrektur = .8f, waerme = 0, kontrast = 9, saettigung = -10, ausgleich = .25f, sonnenglanz = false, film = true, lichter = true, buendel = .57f, streuung = .32f, dunstschatten = .92f, dunsthimmel = .35f, dunstweich = .3f,
        schatten = 110, stufen = new(10, 28, 60), wolken = 0, spiegel = true,
    };
    /// Früher Nachmittag am Berg: warme Sonne, Quellwolken, deren Schatten über die Hänge ziehen.
    /// Vorher stand sie mit 48 Grad so hoch, dass Rillen und Hänge keine Schattenseite hatten, der Himmel hellte auf ein Viertel der Sonne auf,
    /// und die neutrale Kurve hob die Tiefen (4 % Licht = 17 % im Bild): zusammen das flache, milchige Bild.
    /// Bewusst nur ein halber Schritt: Auf die Bilder mx-neu5 gerechnet fallen die dunkelsten 5 % von .15 auf .10, die Mitte bleibt (.48 auf .46). Dunkler: kontrast 12, blau 13500
    /// aufhellung 1.7 statt 1.35 und wärmere Tiefen: Auf freeride-sprung.jpg war dieselbe helle Erde im Baumschatten acht- bis zehnmal dunkler als in der Sonne und wirkte schwarz (echt: vier- bis sechsmal)
    static readonly Ort PARK = new()
    {
        himmel = "rep:mittag_wolken", hoch = 44, richtung = 215, lux = 90000, blau = 17000, sonne = new(1, .925f, .81f), boden = new(.12f, .13f, .06f),
        sicht = 8500, dunst = new(.98f, .99f, 1), strahlen = 300, hell = new(11, 15.1f), korrektur = 1.15f, waerme = 3, kontrast = 4, saettigung = -5, ausgleich = .1f, film = true, lichter = true, aufhellung = 1.7f, tiefen = new(1.02f, 1, .97f), buendel = .67f, streuung = .95f,
        schatten = 220, stufen = new(11, 36, 95), wolken = .6f,
    };
    static Ort L => Strecken.Aktiv switch { "grube" => GRUBE, "wald" => WALD, "freeride" => PARK, _ => HEIDE };

    /// Indirektes Licht aus dem Bild (SSGI): sieht im Wald etwas satter aus, kostet 2–3 ms. Aus: Himmelslicht und Umgebungsschatten allein.
    /// Vorgebackenes Licht (Adaptive Probe Volumes) lohnt hier nicht: Bäume und Pflanzen stellt erst Natur.cs beim Start auf, gebacken würde kahler Boden
    const bool SSGI = false;
    const float ECKSCHATTEN = 1.25f, ECKWEITE = 1.9f;  // Umgebungsschatten: Stärke, Reichweite in Metern
    const int SCHATTENKARTE = 2048;                    // je Stufe. Vier Stufen = 4096² × 4 Byte = 64 MB; 4096 wären 256 MB und kosteten allein 5 ms
    const float WOLKENMASS = 1100;                     // Meter, danach wiederholen sich die Wolkenschatten
    static readonly Keyframe[] LICHTER = { new(0, 0, 1, 1), new(.5f, .5f, 1, 1), new(.7f, .645f, .52f, .52f), new(.85f, .715f, .44f, .44f), new(1, .83f, 1, 1) };
    /// Himmel in Erzeugt neu rechnen, wenn sich hier etwas an ihm ändert
    const int STAND = 4;

    /// Himmel je Strecke, steht hier ganz, damit der Hub ihn vor dem Bau lädt
    public static string Himmel(string id) => id switch { "grube" => GRUBE.himmel, "wald" => WALD.himmel, "freeride" => PARK.himmel, _ => HEIDE.himmel };

    static Vector3 Mal(Vector3 a, Vector3 b) => new(a.x * b.x, a.y * b.y, a.z * b.z);
    static Vector3 ZurSonne(Ort l) { float a = l.richtung * Mathf.Deg2Rad, h = l.hoch * Mathf.Deg2Rad; return new(Mathf.Sin(a) * Mathf.Cos(h), Mathf.Sin(h), Mathf.Cos(a) * Mathf.Cos(h)); }

    /// Dasselbe Licht für alles, was fertig beleuchtet ins Bild kommt (Berge, Rand des Hügellands). Lux in Rot, Grün, Blau
    public static (Vector3 richtung, Vector3 sonne, Vector3 himmel, Vector3 boden) Fern()
    {
        var l = L; var (_, farbe) = Himmelsbild(l); var r = ZurSonne(l); var sonne = l.sonne * l.lux; var himmel = farbe * l.blau; return (r, sonne, himmel, Mal(l.boden, sonne * r.y + himmel));
    }
    public static Stimmung.Werte Werte()
    {
        var l = L; Color f = new(l.sonne.x, l.sonne.y, l.sonne.z); return new()
        {
            bild = Himmelsbild(l).pfad, sonne = new(l.hoch, l.richtung - 180, 0), farbe = f.gamma, lux = l.lux, himmel = l.blau * l.himmelsblick, sicht = l.sicht, nebelboden = 0, nebelhoehe = l.dunsthoehe, dunst = l.dunst, dunstlicht = new(1, .97f, .93f),
            waerme = l.waerme, kontrast = l.kontrast, saettigung = l.saettigung, schatten = l.schatten, belichtung = l.korrektur, hell = l.hell, schattenlicht = l.aufhellung / l.himmelsblick,
        };
    }

    // ---------- Himmel ----------
    static string fertig; static (string pfad, Vector3 farbe) bild;
    /// Bild aus dem Repertoire, auf genau 1 Lux gebracht. Rund um die Sonne gekappt (ihr Licht macht das Richtungslicht), unter dem Horizont der Boden der Gegend.
    /// farbe = Farbe des Himmelslichts (linear, Helligkeit 1)
    static (string pfad, Vector3 farbe) Himmelsbild(Ort l)
    {
        string id = Strecken.Aktiv, marke = $"{l.himmel[4..]}_{STAND}_{l.lux / l.blau:0.0}_{l.hoch:0}_{l.ausgleich:0.00}{(l.gold > 0 ? $"_g{l.gold:0.00}" : "")}".Replace(',', '.'), z = $"{MotocrossBau.Aus}/Texturen/himmel_{marke}.hdr", merk = Path.ChangeExtension(z, ".txt"); if (fertig == id + marke && File.Exists(z)) return bild;
        if (!File.Exists(z) || !File.Exists(merk))
        {
            var p = Lies(MotocrossOrt.Himmel(l.himmel), out int w, out int h); if (l.gold > 0) Golden(p, w, h, l.gold); var farbe = Bereite(p, w, h, l); Schreibe(z, p, w, h);
            File.WriteAllText(merk, string.Join(" ", new[] { farbe.x, farbe.y, farbe.z }.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture)))); AssetDatabase.ImportAsset(z);
        }
        var f = File.ReadAllText(merk).Split(' '); float Z(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture); fertig = id + marke; return bild = (z, new Vector3(Z(0), Z(1), Z(2)));
    }
    /// Radiance-Bild (RGBE, gepackte Zeilen)
    static Vector3[] Lies(string pfad, out int w, out int h)
    {
        var b = File.ReadAllBytes(pfad); int o = 0; string kopf; do { int e = System.Array.IndexOf(b, (byte)'\n', o); kopf = System.Text.Encoding.ASCII.GetString(b, o, e - o); o = e + 1; } while (!kopf.StartsWith("-Y"));
        var q = kopf.Split(' '); h = int.Parse(q[1]); w = int.Parse(q[3]); int W = w; var bild = new Vector3[w * h]; var zeile = new byte[w * 4];
        for (int y = 0; y < h; y++)
        {
            o += 4; for (int k = 0; k < 4; k++) for (int x = 0; x < W;) { int n = b[o++]; if (n > 128) { byte v = b[o++]; for (int i = 0; i < n - 128; i++) zeile[x++ * 4 + k] = v; } else for (int i = 0; i < n; i++) zeile[x++ * 4 + k] = b[o++]; }
            for (int x = 0; x < W; x++) { float m = Mathf.Pow(2, zeile[x * 4 + 3] - 136); bild[y * W + x] = new(zeile[x * 4] * m, zeile[x * 4 + 1] * m, zeile[x * 4 + 2] * m); }
        }
        return bild;
    }
    static void Schreibe(string pfad, Vector3[] p, int w, int h)
    {
        int block = w / 128 + (w % 128 > 0 ? 1 : 0), lang = 4 + 4 * (w + block); var daten = new byte[lang * h]; Parallel.For(0, h, y =>
        {
            int o = y * lang; daten[o] = daten[o + 1] = 2; daten[o + 2] = (byte)(w >> 8); daten[o + 3] = (byte)w; var z = new byte[w * 4];
            for (int x = 0; x < w; x++)
            {
                var c = p[y * w + x]; float m = Mathf.Max(c.x, Mathf.Max(c.y, c.z)); if (m < 1e-9f) continue; int e = Mathf.FloorToInt(Mathf.Log(m, 2)) + 1; float f = 256 * Mathf.Pow(2, -e);
                z[x * 4] = (byte)Mathf.Min(255, c.x * f); z[x * 4 + 1] = (byte)Mathf.Min(255, c.y * f); z[x * 4 + 2] = (byte)Mathf.Min(255, c.z * f); z[x * 4 + 3] = (byte)(e + 128);
            }
            int q = o + 4; for (int k = 0; k < 4; k++) for (int x = 0; x < w;) { int n = Mathf.Min(128, w - x); daten[q++] = (byte)n; for (int i = 0; i < n; i++) daten[q++] = z[x++ * 4 + k]; }
        });
        using var d = File.Create(pfad); var kopf = System.Text.Encoding.ASCII.GetBytes($"#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y {h} +X {w}\n"); d.Write(kopf, 0, kopf.Length); d.Write(daten, 0, daten.Length);
    }
    static float Hell(Vector3 c) => c.x * .2126f + c.y * .7152f + c.z * .0722f;
    /// So viele Grad um die Sonne wird gedämpft. SCHEIN_AB = bis dahin ganz, danach immer weniger
    const float SCHEIN_AB = 2.5f, SCHEIN = 16, SCHEIN_COS = .96126f;
    /// Ein heller Schein bleibt, die Glut geht. Die Grenze ist nirgends hart, weder in der Helligkeit (helle Wolken behalten ihre Zeichnung) noch im Abstand: Mit einer festen Grenze bei 6 Grad stand eine blasse Scheibe im Himmel
    static float Daempfe(float v, float grad, float ring)
    {
        float g = v / (ring * (1 + 6 * Mathf.Exp(-grad * grad / 1.2f))), t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(SCHEIN_AB, SCHEIN, grad)); return Mathf.Pow(1 + g * g * g * g, -.25f * (1 - t));
    }
    /// Goldene Stunde: Der Horizont und alles Graue (Wolken) werden warm, am stärksten zur Sonne hin. Das Blau oben bleibt
    static void Golden(Vector3[] p, int w, int h, float gold)
    {
        int best = 0; float max = -1; for (int i = 0; i < p.Length; i++) { float v = Hell(p[i]); if (v > max) { max = v; best = i; } } int mitte = best % w;
        Parallel.For(0, h, y =>
        {
            float hoch = Mathf.Max(0, 90 - (y + .5f) / h * 180), unten = Mathf.Exp(-hoch / 16), oben = .75f * Mathf.Exp(-hoch / 45);
            for (int x = 0; x < w; x++)
            {
                var c = p[y * w + x]; float nah = .5f + .5f * Mathf.Cos((x - mitte) * 2 * Mathf.PI / w), satt = Mathf.Clamp01((c.z - c.x) / Mathf.Max(1e-6f, Mathf.Max(c.x, Mathf.Max(c.y, c.z)))), wolke = 1 - Mathf.Clamp01((satt - .10f) / .45f);
                float k = Mathf.Clamp01(gold * (unten * (.45f + .55f * nah) + oben * wolke * (.5f + .5f * nah)) * (1 - .35f * satt)); p[y * w + x] = Mal(c, new(1 + .34f * k, 1 - .15f * k, 1 - .52f * k));
            }
        });
    }
    static Vector3 Bereite(Vector3[] p, int w, int h, Ort l)
    {
        int best = 0; float max = -1; for (int i = 0; i < p.Length; i++) { float v = Hell(p[i]); if (v > max) { max = v; best = i; } }
        Vector3 Richtung(float x, float y) { float a = (x + .5f) / w * 2 * Mathf.PI, t = (y + .5f) / h * Mathf.PI; return new(Mathf.Sin(t) * Mathf.Sin(a), Mathf.Cos(t), Mathf.Sin(t) * Mathf.Cos(a)); }
        var sonne = Richtung(best % w, best / w); float ring = 0; int zahl = 0; for (int y = 0; y < h; y += 4) for (int x = 0; x < w; x += 4) { float d = Vector3.Angle(sonne, Richtung(x, y)); if (d > 5 && d < 6) { ring += Mathf.Min(Hell(p[y * w + x]), max * .01f + 30); zahl++; } } ring /= Mathf.Max(1, zahl);
        double mitte = 0; int punkte = 0; for (int y = 0; y < h / 2; y += 8) for (int x = 0; x < w; x += 8) { mitte += Mathf.Log(Mathf.Max(1e-5f, Hell(p[y * w + x]))); punkte++; } float normal = Mathf.Exp((float)(mitte / punkte));
        var summen = new Vector3[h]; Parallel.For(0, h, y =>
        {
            float t = (y + .5f) / h * Mathf.PI, gewicht = Mathf.Max(0, Mathf.Cos(t)) * Mathf.Sin(t) * (Mathf.PI / h) * (2 * Mathf.PI / w); var s = Vector3.zero;
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x; float v = Hell(p[i]); var r = Richtung(x, y); if (Vector3.Dot(sonne, r) > SCHEIN_COS) p[i] *= Daempfe(v, Vector3.Angle(sonne, r), ring);
                if (l.ausgleich > 0) p[i] *= Mathf.Pow(Mathf.Max(.02f, Hell(p[i]) / normal), -l.ausgleich);
                s += p[i] * gewicht;
            }
            summen[y] = s;
        });
        var alles = Vector3.zero; foreach (var s in summen) alles += s; float lux = Hell(alles); var farbe = alles / lux; float hoch = Mathf.Sin(l.hoch * Mathf.Deg2Rad);
        var boden = Mal(l.boden, l.sonne * (l.lux / l.blau * hoch * .75f) + farbe) / Mathf.PI; // ein Viertel des Bodens liegt im Schatten
        Parallel.For(0, h, y => { float unter = (y + .5f) / h * 180 - 90, t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4, 15, unter)); for (int x = 0; x < w; x++) p[y * w + x] = Vector3.Lerp(p[y * w + x] / lux, boden, t); });
        Debug.Log($"LICHT {Strecken.Aktiv}: Himmelsbild warf {lux:0.00} statt 1 lx, Himmelsfarbe {farbe.x:0.00} {farbe.y:0.00} {farbe.z:0.00}, Sonne {l.lux * hoch:0} lx auf den Boden gegen {l.blau:0} lx Himmel"); return farbe;
    }

    // ---------- Nach Stimmung.Baue ----------
    public static void Nach(Transform welt, Strecke T, Bewuchs plan, GameObject kamera)
    {
        var l = L; var profil = AssetDatabase.LoadAssetAtPath<VolumeProfile>(MotocrossBau.Aus + "/Stimmung.asset"); T1 Hol<T1>() where T1 : VolumeComponent
        {
            if (profil.TryGet<T1>(out var da)) return da; var c = profil.Add<T1>(true); c.name = typeof(T1).Name; AssetDatabase.AddObjectToAsset(c, profil); foreach (var q in c.parameters) q.overrideState = false; return c;
        }
        var h = Hol<HDRISky>(); h.upperHemisphereLuxValue.Override(1);
        // Luft: Der Dunst nimmt fern die Farbe des Himmels genau dahinter an, so stehen die Bergketten gestaffelt davor
        var f = Hol<Fog>(); f.maxFogDistance.Override(6500); f.mipFogMaxMip.Override(.75f); f.mipFogFar.Override(1600); f.anisotropy.Override(l.buendel); f.depthExtent.Override(l.sicht < 1000 ? 80 : 96); f.globalLightProbeDimmer.Override(l.dunsthimmel); f.multipleScatteringIntensity.Override(l.dunstweich);
        // Vier Stufen: die erste nur für die Rillen vor dem Rad (rund 1 cm je Bildpunkt), die letzte grob für die Baumschatten in der Ferne
        var s = Hol<HDShadowSettings>(); s.maxShadowDistance.Override(l.schatten); s.cascadeShadowSplitCount.Override(4); s.cascadeShadowSplit0.Override(l.stufen.x / l.schatten); s.cascadeShadowSplit1.Override(l.stufen.y / l.schatten); s.cascadeShadowSplit2.Override(l.stufen.z / l.schatten);
        s.cascadeShadowBorder0.Override(.12f); s.cascadeShadowBorder1.Override(.12f); s.cascadeShadowBorder2.Override(.15f); s.cascadeShadowBorder3.Override(.25f);
        Hol<GlobalIllumination>().enable.Override(SSGI); Hol<ScreenSpaceReflection>().enabled.Override(l.spiegel);
        var ao = Hol<ScreenSpaceAmbientOcclusion>(); ao.intensity.Override(ECKSCHATTEN); ao.radius.Override(ECKWEITE); ao.directLightingStrength.Override(0);
        var ks = Hol<ContactShadows>(); ks.length.Override(.10f); ks.maxDistance.Override(28); ks.fadeDistance.Override(8);
        var e = Hol<Exposure>(); e.histogramPercentages.Override(new Vector2(20, 75)); e.adaptationSpeedDarkToLight.Override(3); e.adaptationSpeedLightToDark.Override(2.4f); // die hellsten 25 % sind Himmel: Gemessen wird der Boden
        // Bild: Weiß ist weiß, Schwarz bleibt schwarz. ACES drückte 3 % Licht auf ein Drittel seiner Helligkeit (8 statt 19 % im Bild) und färbte Rot und Braun gelblich:
        // Daher kamen die zugelaufenen Schatten. Die neutrale Kurve lässt sie stehen, den Biss holt der Kontrast (kontrast) zurück
        // Heide und Wald stehen im Gegenlicht: Dort riss die neutrale Kurve ab dem Zweifachen von Weiß aus, deshalb wieder ACES, jetzt mit heller Belichtung und genug Licht im Schatten
        Hol<Tonemapping>().mode.Override(l.film ? TonemappingMode.ACES : TonemappingMode.Neutral);
        var il = Hol<IndirectLightingController>(); il.reflectionLightingMultiplier.Override(l.glanz); // Spiegelungen sehen den abgedunkelten Himmel, deshalb getrennt vom Schattenlicht
        var smh = Hol<ShadowsMidtonesHighlights>(); smh.shadows.Override(new Vector4(l.tiefen.x, l.tiefen.y, l.tiefen.z, 0)); smh.highlights.Override(new Vector4(1, 1, 1, 0)); Hol<WhiteBalance>().tint.Override(l.farbstich);
        // Lichterkurve: waagrecht und senkrecht x/(x+1), .5 = Weiß eines hellen Blatts Papier
        if (l.lichter) Hol<ColorCurves>().master.Override(new TextureCurve(LICHTER, 0, false, new Vector2(0, 1)));
        var bl = Hol<Bloom>(); bl.intensity.Override(.10f); bl.scatter.Override(.66f); Hol<Vignette>().intensity.Override(.10f); Hol<FilmGrain>().intensity.Override(.12f); Hol<ChromaticAberration>().intensity.Override(.025f);
        EditorUtility.SetDirty(profil); foreach (var c in profil.components) EditorUtility.SetDirty(c);
        // Bewegungsunschärfe: Wie viel, stellt die Kamera im Spiel nach Tempo ein. Hier nur, dass sie rechnen darf
        if (kamera && kamera.TryGetComponent<HDAdditionalCameraData>(out var hd)) { hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.MotionBlur] = true; hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.MotionBlur, true); }

        foreach (var x in welt.GetComponentsInChildren<HDAdditionalLightData>()) if (x.name == "Sonne")
        {
            x.SetShadowResolution(SCHATTENKARTE); x.angularDiameter = .6f; x.volumetricDimmer = l.streuung; x.volumetricShadowDimmer = l.dunstschatten; x.affectSpecular = l.sonnenglanz; var licht = x.GetComponent<Light>(); if (l.wolken <= 0) continue;
            licht.cookie = Wolken(l.wolken); licht.cookieSize2D = Vector2.one * WOLKENMASS; x.gameObject.AddComponent<Wolkenzug>().groesse = WOLKENMASS;
            // Am Start scheint die Sonne: Die hellste Stelle der Schablone (Mitte) liegt dort
            var o = T.Ort(T.Start, 0, out _); x.transform.position = new(o.x, T.Sicht(o.x, o.z), o.z);
        }
        if (l.strahlen > 0) Walddunst(welt, T, plan, l.strahlen, l.buendel);
    }
    /// Dünner Dunst unter den Kronen, in dem die Sonne Bahnen zeichnet. Nur im Bereich des räumlichen Nebels, weiter weg gleitet er aus
    static void Walddunst(Transform welt, Strecke T, Bewuchs plan, float sicht, float buendel)
    {
        const float FELD = 72; const int HOECHSTENS = 60; var e = new GameObject("Walddunst").transform; e.SetParent(welt, false); int n = Mathf.FloorToInt(T.weit / FELD); var orte = new System.Collections.Generic.List<(float wald, Vector3 ort)>();
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
        {
            float x = T.x0 + (i + .5f) * FELD, z = T.z0 + (j + .5f) * FELD, w = 0, nah = 999; for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++) { float X = x + a * 16, Z = z + b * 16; w += plan.Wald(X, Z) / 25; nah = Mathf.Min(nah, T.lat[T.Zelle(X, Z)]); }
            if (w > .38f && nah < 40) orte.Add((w, new(x, T.Sicht(x, z) + 5, z))); // nur wo man vorbeifährt
        }
        foreach (var (_, ort) in orte.OrderByDescending(o => o.wald).Take(HOECHSTENS))
        {
            var o = new GameObject("Dunst"); o.transform.SetParent(e, false); o.transform.position = ort; var v = o.AddComponent<LocalVolumetricFog>();
            v.parameters = new LocalVolumetricFogArtistParameters(new Color(1, .97f, .92f), sicht, buendel) { size = new(FELD * 1.8f, 26, FELD * 1.8f), positiveFade = new(.42f, .6f, .42f), negativeFade = new(.42f, .1f, .42f), distanceFadeStart = 50, distanceFadeEnd = 92 };
        }
        Debug.Log($"LICHT {T.id}: {Mathf.Min(HOECHSTENS, orte.Count)} Dunstfelder im Wald");
    }
    /// Lockere Wolkendecke, von oben gesehen, in beide Richtungen nahtlos: weiß = Sonne
    static Texture2D Wolken(float dunkel)
    {
        const int G = 512; string z = $"{MotocrossBau.Aus}/Texturen/wolkenschatten_{STAND}_{dunkel * 100:0}.png"; if (!File.Exists(z))
        {
            static float Zahl(int x, int y, int n, int s) => Bewuchs.Zahl(((x % n) + n) % n, ((y % n) + n) % n, s); static float Rausch(float x, float y, int n, int s) { int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); float a = Mathf.SmoothStep(0, 1, x - i), b = Mathf.SmoothStep(0, 1, y - j); return Mathf.Lerp(Mathf.Lerp(Zahl(i, j, n, s), Zahl(i + 1, j, n, s), a), Mathf.Lerp(Zahl(i, j + 1, n, s), Zahl(i + 1, j + 1, n, s), a), b); }
            var p = new Color32[G * G]; Parallel.For(0, G, y => { for (int x = 0; x < G; x++)
            {
                float v = 0, a = .5f; for (int o = 0, n = 5; o < 5; o++, n *= 2, a *= .5f) v += a * Rausch(x * n / (float)G, y * n / (float)G, n, 710 + o);
                float r = new Vector2(x - G / 2f, y - G / 2f).magnitude / G; v -= .30f * Mathf.Exp(-r * r / .012f); byte h = (byte)(255 * (1 - dunkel * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.53f, .66f, v)))); p[y * G + x] = new Color32(h, h, h, 255);
            } });
            var t = new Texture2D(G, G, TextureFormat.RGB24, false, true); t.SetPixels32(p); File.WriteAllBytes(z, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z);
        }
        return Stoffe.Tex(z, linear: true, max: G, strom: false);
    }
}
