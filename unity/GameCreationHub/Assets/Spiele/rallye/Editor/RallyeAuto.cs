using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Rallye
{
    /// Setzt das Rallye-Auto zusammen: Teile aus Modelle/rallyeauto.glb (Modellbau~/rallye-auto.py), Bilder aus Texturen/
    /// (rallye-lack.py). Ein anderes Modell braucht nur die gleichen Knoten- und Materialnamen, siehe Modellbau~/VERTRAG.md.
    public static class RallyeAuto
    {
        const string ORDNER = "Assets/Spiele/rallye", MODELL = ORDNER + "/Modelle/rallyeauto.glb";
        const int STUFEN = 6, STAND = 9, EBENE = 20; // EBENE: nur der Wagen, damit ihn seine eigene Spiegelsonde nicht sieht
        // STAND erhöhen, wenn sich Lack oder Schmutz ändern
        static NetzLager lager;
        static Mesh Lege(Mesh m) { AssetDatabase.AddObjectToAsset(m, lager); return m; }
        /// Bild aus Texturen/. Fehlt es, gibt es eine Warnung und das Material kommt ohne aus
        static Texture2D Bild(string n, bool linear = false, bool normal = false, bool klemmen = true, int max = 2048)
        {
            string p = $"{ORDNER}/Texturen/{n}.png";
            if (File.Exists(p)) return Stoffe.Tex(p, normal: normal, linear: linear, klemmen: klemmen, max: max);
            Debug.LogWarning("RALLYE Bild fehlt: " + p);
            return null;
        }
        static Transform Leer(string n, Transform e, Vector3 ort = default, Quaternion? dreh = null)
        {
            var o = new GameObject(n).transform;
            o.SetParent(e, false);
            o.localPosition = ort;
            o.localRotation = dreh ?? Quaternion.identity;
            return o;
        }
        static GameObject Ding(string n, Transform e, Mesh m, IEnumerable<string> mats)
        {
            var o = new GameObject(n);
            o.transform.SetParent(e, false);
            o.AddComponent<MeshFilter>().sharedMesh = m;
            o.AddComponent<MeshRenderer>().sharedMaterials = mats.Select(Stoffe.Hol).ToArray();
            return o;
        }

        /// variante: 0 Schotter, 1 Asphalt, 2 Schnee (Farbe des Schmutzes). Ohne Angabe gilt die zuletzt mit RallyeBild.Baue gebaute Prüfung
        public static Wagen Baue(Transform eltern, int variante = -1)
        {
            if (variante < 0) variante = RallyeBild.Variante;
            Directory.CreateDirectory(Stoffe.Aus);
            string np = Stoffe.Aus + "/Wagen.asset";
            AssetDatabase.DeleteAsset(np);
            lager = ScriptableObject.CreateInstance<NetzLager>();
            AssetDatabase.CreateAsset(lager, np);
            Material(variante);
            var o = new GameObject("Rallye-Auto");
            o.transform.SetParent(eltern, false);
            var w = o.AddComponent<Wagen>();
            var a = w.aufbau = Leer("Aufbau", o.transform, new Vector3(0, 0, Wagen.VERSATZ));
            var teile = Glb.Lies(MODELL).ToDictionary(t => t.name);
            int summe = 0;
            GameObject Teil(string n, Transform e)
            {
                if (!teile.TryGetValue(n, out var t))
                {
                    Debug.LogError("RALLYE Teil fehlt im Modell: " + n);
                    return Leer(n, e).gameObject;
                }
                if (!AssetDatabase.Contains(t.mesh)) Lege(t.mesh);
                summe += t.mesh.triangles.Length / 3;
                return Ding(n, e, t.mesh, t.mats);
            }

            // Kleinkram wirft keinen Schatten: kaum zu sehen, kostet aber in jeder Schattenstufe
            void Schattenlos(Component c) { foreach (var r in c.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off; }

            // Karosserie; Glas und Scheibenschmutz werfen keinen Schatten
            w.karosse = Teil("karosse", a).GetComponent<MeshRenderer>();
            var km = teile["karosse"].mats;
            w.lackNr = System.Array.IndexOf(km, "lack");
            w.ruecklichtNr = System.Array.IndexOf(km, "ruecklicht");
            Scheinwerfer(a, teile["karosse"].mesh, System.Array.IndexOf(km, "birne"), variante == 1 ? 45000 : 90000);
            Teil("innenblech", a);
            foreach (var n in new[] { "scheiben", "frontschmutz" }) Schattenlos(Teil(n, a).transform);
            Teil("cockpit", a);
            var glas = Ding("Rückspiegel", a, Lege(Rueckspiegel.Flaeche(teile["cockpit"].mesh, System.Array.IndexOf(teile["cockpit"].mats, "spiegel"))), new[] { "spiegelbild" });
            glas.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            glas.AddComponent<Rueckspiegel>().heck = new Vector3(0, 1.12f, -2.15f);
            w.fahrer = Teil("fahrer", a);

            // Räder: Nabe lenkt und federt, darin dreht sich das Rad; der Sattel dreht nicht mit
            for (int i = 0; i < 4; i++)
            {
                var nabe = w.naben[i] = Leer("Nabe " + i, o.transform, Masse.Radmitte(i) + Vector3.right * ((i & 1) == 0 ? -Wagen.AUSSEN : Wagen.AUSSEN));
                w.raeder[i] = Teil("rad", nabe).transform;
                var seite = Quaternion.Euler(0, (i & 1) == 0 ? 0 : 180, 0);
                w.raeder[i].localRotation = seite;
                var sattel = Teil("sattel", nabe).transform;
                sattel.localRotation = seite;
                Schattenlos(sattel);
            }

            // Lenkrad, Hände, Arme
            var neig = Quaternion.Euler(Wagen.NEIG, 0, 0);
            w.lenkrad = Leer("Lenkrad", a, Wagen.LENKRAD, neig);
            Teil("lenkrad", w.lenkrad);
            w.haende = Leer("Hände", a, Wagen.LENKRAD, neig);
            Teil("hand_l", w.haende);
            Teil("hand_r", w.haende);
            for (int i = 0; i < 2; i++)
            {
                w.oberarme[i] = Teil("oberarm", a).transform;
                w.unterarme[i] = Teil("unterarm", a).transform;
            }

            // Anzeigen: Zeiger, Schaltblitze, Ziffern (je Ziffer ein Netz mit eigenem Bildausschnitt)
            var tafel = Leer("Tafel", a, Wagen.BLENDE, Quaternion.Euler(Wagen.TAFEL, 0, 0));
            w.zeiger = Leer("Zeiger", tafel, Wagen.ZEIGER);
            Teil("zeiger", w.zeiger);
            w.leds = Enumerable.Range(0, 10).Select(i => Teil("led" + i, a).GetComponent<MeshRenderer>()).ToArray();
            Mesh[] Ziffern(Mesh m, int zahl) => Enumerable.Range(0, zahl).Select(z => { var k = Object.Instantiate(m); k.name = m.name + "_" + z; k.uv = m.uv.Select(u =>
                new Vector2((z + u.x) / 16f, u.y)).ToArray(); return Lege(k); }).ToArray();
            var bilder = new List<Mesh>();
            for (int i = 0; i < 3; i++)
            {
                w.tempo[i] = Teil("tempo" + i, a).GetComponent<MeshFilter>();
                bilder.AddRange(Ziffern(w.tempo[i].sharedMesh, 13));
                w.tempo[i].sharedMesh = bilder[i * 13 + (i == 2 ? 0 : 12)];
            }
            w.tempoBilder = bilder.ToArray();
            w.gang = Teil("gang", a).GetComponent<MeshFilter>();
            w.gangBilder = Ziffern(w.gang.sharedMesh, 13);
            w.gang.sharedMesh = w.gangBilder[1];

            Schattenlos(tafel);
            foreach (var c in w.leds.Cast<Component>().Concat(w.tempo).Append(w.gang)) Schattenlos(c);

            w.auge = Leer("Auge", a, Wagen.AUGE);
            w.haube = Leer("Haube", a, Wagen.HAUBE);
            w.lack = Enumerable.Range(0, STUFEN).Select(i => Stoffe.Hol(i == 0 ? "lack" : "lack" + i)).ToArray();
            w.ruecklicht = new[] { Stoffe.Hol("ruecklicht"), Stoffe.Hol("ruecklicht_an") };
            w.blitz = new[] { "led", "led_gruen", "led_gelb", "led_rot" }.Select(Stoffe.Hol).ToArray();
            WageneffekteBau.Baue(w);
            foreach (var t in o.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = EBENE;
            Spiegelsonde(a);
            w.weg = variante == 1 ? 14000 : 4600;
            var s = Stand.Neu();
            w.Zeige(s, false, 0);
            w.gezeigt = false;
            EditorUtility.SetDirty(lager);
            // Staub, Spuren und Jubel hängen am Wagen des Spielers, nicht am Geist
            foreach (var u in eltern.GetComponentsInChildren<Umgebung>(true)) u.wagen = w;
            foreach (var z in eltern.GetComponentsInChildren<Zuschauer>(true)) z.rad = o.transform;
            Debug.Log($"RALLYE Wagen: {summe} Dreiecke, {o.GetComponentsInChildren<MeshRenderer>().Length} Teile");
            return w;
        }

        /// Was sich im Lack spiegelt: Straße, Bäume und Himmel rund um den Start, beim Laden einmal aufgenommen, ohne den Wagen selbst. Ohne sie spiegelt
        /// alles nur den Himmel, die Seiten wirken flach und blass. Die Box fährt mit und endet über der Straße, sonst wanderte dort ein Fleck mit
        static void Spiegelsonde(Transform a)
        {
            var o = Leer("Spiegelsonde", a, new Vector3(0, .95f, 0)).gameObject;
            o.AddComponent<ReflectionProbe>();
            var h = o.AddComponent<HDAdditionalReflectionData>();
            h.mode = ProbeSettings.Mode.Realtime;
            h.realtimeMode = ProbeSettings.RealtimeMode.OnEnable;
            h.influenceVolume.shape = InfluenceShape.Box;
            h.influenceVolume.boxSize = new Vector3(2.3f, 1.6f, 5);
            h.influenceVolume.boxBlendDistancePositive = h.influenceVolume.boxBlendDistanceNegative = Vector3.one * .08f;
            h.settingsRaw.cameraSettings.culling.cullingMask = ~(1 << EBENE);
            h.weight = .5f; // voll färbt der besonnte Schotter Weiß gelb und die Felge bronze
        }

        /// Zwei echte Lichtkegel vor den Birnen, ohne Schatten: In Sonne kaum zu sehen, in Wald und Schatten hellen sie die Straße auf
        static void Scheinwerfer(Transform a, Mesh m, int birne, float candela)
        {
            if (birne < 0) { Debug.LogWarning("RALLYE keine Birnen im Modell, der Wagen fährt ohne Lichtkegel"); return; }
            var v = m.vertices;
            var ecken = m.GetTriangles(birne).Distinct().Select(i => v[i]).ToArray();
            foreach (int seite in new[] { -1, 1 })
            {
                var q = ecken.Where(p => p.x * seite > 0).ToArray();
                if (q.Length == 0) continue;
                var ort = new Vector3(q.Average(p => p.x), q.Average(p => p.y), q.Max(p => p.z) + .05f);
                var o = Leer("Scheinwerfer " + (seite < 0 ? "links" : "rechts"), a, ort, Quaternion.Euler(3.5f, seite * 2.5f, 0)).gameObject;
                var hd = o.AddHDLight(LightType.Spot);
                var l = o.GetComponent<Light>();
                l.lightUnit = LightUnit.Candela;
                l.intensity = candela;
                l.useColorTemperature = false;
                l.color = new Color(1, .90f, .74f);
                l.range = 60;
                l.spotAngle = 48;
                l.innerSpotAngle = 20;
                l.shadows = LightShadows.None;
                hd.affectsVolumetric = false;
                hd.fadeDistance = 120;
                hd.shapeRadius = .08f;
            }
        }

        // ---------- Materialien ----------
        /// Nur HDRP/Lit: Die Stile (Taste T) tauschen genau diesen Shader aus. kachel = Breite eines Bildes in Metern, weil das UV in Metern liegt.
        /// Eigene Bilder (reifen, anzug, handschuh, aufkleber) liegen dagegen 0..1, so wie schau.py sie zeigt
        static void Material(int variante)
        {
            void G(string n, string farbe, float glatt, float metall = 0, System.Action<Material> mehr = null) => Stoffe.Glatt(n, farbe, glatt, metall, mehr);
            // Glatte Farbe mit Oberfläche: Narbung, Bürstung, Rippen
            void N(string n, string farbe, float glatt, Texture2D normal, float kachel, float nst, float metall = 0, System.Action<Material> mehr = null) =>
                Stoffe.Lit(n, new Stoffe.Satz { normal = normal }, kachel, Stoffe.Hex(farbe), 0, glatt, nst, x => { x.SetFloat("_Metallic", metall); mehr?.Invoke(x); });
            void Leuchte(string n, string bild, float nits) => Stoffe.Lit(n, new Stoffe.Satz { farbe = Bild(bild) }, 1, new Color(.12f, .12f, .12f), 0, .45f, 1, x =>
                Stoffe.Leuchtet(x, Color.white, nits, Bild(bild)));
            void Klar(Material x, float a) => x.SetFloat("_CoatMask", a);
            Texture2D narbe = Stoffe.Bib("innen", "leder").normal, stoff = Stoffe.Bib("innen", "polsterstoff").normal;
            var buerste = Stoffe.Bib("innen", "metall_gebuerstet");
            Texture2D korn = Normale("korn", 256, 1.6f, Korn(256, 48, 5)), rippen = Normale("rippen", 64, 2.2f, (x, y) => Mathf.Abs(Mathf.Sin(x / 64f * Mathf.PI * 4)));
            Lack(variante);

            // Außen. Glätte: Gummi stumpf .16, genarbter Kunststoff .46, schwarz lackiertes Blech .64, erst darüber Lack und Glas
            N("kunststoff", "#1b1c1e", .46f, narbe, .12f, .4f);
            N("gummi", "#141415", .16f, korn, .10f, .3f);
            N("schwarz", "#101113", .64f, korn, .10f, .06f);
            G("chrom", "#d6d8da", .93f, 1);
            G("chromdunkel", "#5a5d61", .70f, 1);
            void Metall(string n, string farbe, float g0, float g1, float nst) => Stoffe.Lit(n, new Stoffe.Satz { normal = buerste.normal, maske = buerste.maske }, .25f,
                Stoffe.Hex(farbe), g0, g1, nst, x => { x.SetFloat("_MetallicRemapMin", 1); x.SetFloat("_MetallicRemapMax", 1); });
            Metall("alu", "#b6b9bc", .30f, .78f, .4f);
            Metall("auspuff", "#8b7a68", .35f, .75f, .4f);
            Metall("bremse", "#7d7973", .40f, .85f, .5f);
            Stoffe.Lit("unterboden", new Stoffe.Satz { normal = korn }, .2f, Stoffe.Hex(variante == 2 ? "#4a4c4f" : variante == 1 ? "#2c2c2d" : "#40382f"), 0, .24f, .7f, x =>
                x.SetFloat("_Metallic", 0));
            N("lappen", "#16171a", .30f, korn, .12f, .5f);
            G("haken", "#d02c1a", .62f);
            N("sattel", "#d9a322", .58f, korn, .08f, .25f);
            G("feder", "#e2b426", .62f);
            // Carbon: Köper 2×2 mit 4 mm breiten Bündeln unter Klarlack. Jedes Bündel ist gewölbt, so wandert der Glanz beim Drehen
            bool Kette(int x, int y) => (x / 32 + y / 32) % 4 < 2;
            float Bund(int x, int y) => Mathf.Sin(((Kette(x, y) ? x : y) % 32 + .5f) / 32 * Mathf.PI);
            Stoffe.Lit("carbon", new Stoffe.Satz { farbe = Erzeugt("carbon", 128, false, false, (x, y) => { float h = (Kette(x, y) ? .16f : .27f) * (.7f + .3f * Bund(x, y));
                return new Color(h, h * 1.01f, h * 1.04f); }), normal = Normale("carbon_normal", 128, 3, Bund) }, .016f, Color.white, 0, .62f, .5f, x => { x.SetFloat("_Metallic", 0);
                Klar(x, 1); });
            // Luftgitter: dunkle Löcher und Stege im Bild, ohne Ausschneiden
            float Steg(int x, int y) { float a = Mathf.Abs((x % 32 + .5f) / 16 - 1), b = Mathf.Abs((y % 32 + .5f) / 16 - 1); return Mathf.Clamp01((Mathf.Max(a, b) - .72f) * 8); }
            Stoffe.Lit("netz", new Stoffe.Satz { farbe = Erzeugt("netz", 64, false, false, (x, y) => Color.Lerp(new Color(.02f, .02f, .02f), new Color(.24f, .24f, .25f), Steg(x, y))),
                normal = Normale("netz_normal", 64, 3, Steg) }, .016f, Color.white, 0, .38f, 1, x => x.SetFloat("_Metallic", 0));
            // Reifen: Bilder aus rad.py (Maske schon im HDRP-Format). Sie zeigen Schotterstaub, auf Asphalt und Schnee nimmt der Farbton das Braun heraus
            Texture2D gummibild = Bild("reifen", klemmen: false), gummimaske = Bild("reifen_maske", linear: true, klemmen: false);
            string dreck = variante == 1 ? "#1b1b1c" : variante == 0 ? "#2b251e" : "#2a2c2f", ton = variante == 1 ? "#949fb0" : variante == 0 ? "#ffffff" : "#c8dcff";
            Stoffe.Lit("reifen", new Stoffe.Satz { farbe = gummibild, normal = Bild("reifen_normal", normal: true, klemmen: false), maske = gummimaske }, 1,
                Stoffe.Hex(gummibild ? ton : dreck), 0, gummimaske ? 1 : .17f, 1, x => { x.SetFloat("_Metallic", 0); x.SetFloat("_MetallicRemapMax", 0); });
            // Felge: dieselben Bilder (Ecken im Reifenbogen), weiß unter .6 Rückstrahlung, sonst überstrahlt sie in der Sonne. Dünner Klarlack, denn darauf liegt Bremsstaub
            Stoffe.Lit("felge", new Stoffe.Satz { farbe = gummibild, normal = Bild("reifen_normal", normal: true, klemmen: false), maske = gummimaske }, 1,
                Stoffe.Hex(variante == 0 ? "#d6d2ca" : "#cfd1d4"), 0, gummimaske ? 1 : .55f, 1, x => { x.SetFloat("_MetallicRemapMax", 0); Klar(x, .35f); });
            // Licht: Birnen hell genug, um am Morgen und im Schatten zu blenden
            G("birne", "#b9b3a4", .9f, 0, x => Stoffe.Leuchtet(x, new Color(1, .88f, .66f), variante == 1 ? 9000 : 30000));
            N("blinker", "#e06a08", .80f, rippen, .012f, .3f, 0, x => Klar(x, 1));
            N("ruecklicht", "#8e0d08", .80f, rippen, .012f, .3f, 0, x => { Klar(x, 1); Stoffe.Leuchtet(x, new Color(1, .06f, .03f), 500); });
            N("ruecklicht_an", "#c01208", .80f, rippen, .012f, .3f, 0, x => { Klar(x, 1); Stoffe.Leuchtet(x, new Color(1, .07f, .035f), 26000); });
            // Scheiben: Spiegelung bleibt voll erhalten, der Rest ist leicht getönt. Die Farbe muss dunkel sein: Helles Glas streut Sonnenlicht und wird milchig
            void Glas(string n, string farbe, float a, float glatt, Texture2D normal = null, float nst = 1) => Stoffe.Lit(n, new Stoffe.Satz { normal = normal }, normal ? .02f : 1,
                Stoffe.Hex(farbe), 0, glatt, nst, x => { x.SetFloat("_Metallic", 0); Stoffe.Durchsichtig(x, a); x.SetFloat("_TransparentSortPriority", 1); });
            Glas("glas", "#141c1b", .30f, .97f);
            Glas("frontscheibe", "#0f1715", .12f, .98f);
            Glas("streuglas", "#161b1e", .08f, .97f, rippen, .25f);
            string schmier = variante == 2 ? "#dfe5ec" : variante == 1 ? "#4e4943" : "#66563f";
            Stoffe.Lit("scheibenschmutz", new Stoffe.Satz { farbe = Bild("scheibenschmutz") }, 1, Stoffe.Hex(schmier), 0, .1f, 1, x => { x.SetFloat("_Metallic", 0);
                Stoffe.Durchsichtig(x, variante == 1 ? .18f : .28f); x.SetFloat("_EnableBlendModePreserveSpecularLighting", 0); x.SetFloat("_TransparentSortPriority", 2); });

            // Cockpit
            G("spiegel", "#8d949b", .97f, 1);
            var sb = Stoffe.Neu("spiegelbild", "HDRP/Unlit");
            Stoffe.Fertig(sb);
            N("innenblech", "#8f959b", .55f, korn, .12f, .12f);
            N("kaefig", "#c6cacd", .66f, korn, .12f, .08f, 0, x => Klar(x, .4f));
            G("nabe", "#e4570f", .68f, .6f);
            N("mittelmarke", "#f2be1e", .3f, stoff, .05f, .4f);
            N("griff", "#121315", .2f, narbe, .08f, .8f);
            N("kabel", "#26282b", .45f, korn, .05f, .2f);
            G("schalter_rot", "#c62a1a", .6f);
            G("schalter_gelb", "#efb01f", .6f);
            G("schalter_gruen", "#2f9f4e", .6f);
            Stoffe.Lit("aufkleber", new Stoffe.Satz { farbe = Bild("aufkleber") }, 1, Color.white, 0, .55f, 1, x => x.SetFloat("_Metallic", 0));
            void Stoff(string n, string farbe, float kachel, float nst, float glatt = .18f) => N(n, farbe, glatt, stoff, kachel, nst);
            Stoff("flock", "#161719", .12f, .5f, .06f);
            Stoff("polster", "#141517", .12f, .4f);
            Stoff("boden", "#2b2d31", .3f, .5f, .3f);
            Stoff("gurt", "#b4221a", .06f, .9f, .3f);
            Stoff("sitzstoff", "#24272c", .10f, 1);
            Stoff("wildleder", "#18181a", .07f, .7f, .1f);

            // Fahrer: Falten und Nähte aus eigenen Bildern, sonst Stoffgewebe
            Texture2D falten = Bild("anzug_normal", normal: true, klemmen: false), naht = Bild("handschuh_normal", normal: true, klemmen: false);
            void Kleid(string n, string farbe, Texture2D eigen, float kachel, float nst, float glatt) => N(n, farbe, glatt, eigen ? eigen : stoff, eigen ? 1 : kachel, eigen ? 1 : nst);
            Kleid("handschuh", "#1d1f22", naht, .08f, .8f, .22f);
            Kleid("handschuh_grau", "#cfcdc6", naht, .08f, .5f, .3f);
            Kleid("handschuh_rot", "#dd5210", naht, .08f, .8f, .22f);
            Kleid("anzug", "#1b1f26", falten, .12f, .9f, .2f);
            Kleid("anzug_rot", "#e4570f", falten, .12f, .9f, .2f);
            Kleid("anzug_weiss", "#e2e0d8", falten, .12f, .9f, .2f);
            G("helm", "#dbd8d0", .80f, 0, x => Klar(x, 1));
            G("visier", "#101216", .96f, .5f);

            // Anzeigen
            Leuchte("zifferblatt", "zifferblatt", 1500);
            Leuchte("display", "display", 1500);
            Leuchte("trip", "trip", 1500);
            Leuchte("ziffern", "ziffern", 3200);
            G("zeiger", "#ff3a1a", .3f, 0, x => Stoffe.Leuchtet(x, new Color(1, .16f, .05f), 3000));
            G("led", "#1c2022", .7f);
            G("led_gruen", "#1c5a30", .7f, 0, x => Stoffe.Leuchtet(x, new Color(.10f, 1, .25f), 16000));
            G("led_gelb", "#6a5410", .7f, 0, x => Stoffe.Leuchtet(x, new Color(1, .70f, .08f), 16000));
            G("led_rot", "#6a1410", .7f, 0, x => Stoffe.Leuchtet(x, new Color(1, .06f, .03f), 22000));
        }

        // ---------- Lack ----------
        /// Graubild, weich abgetastet (u, v in 0..1). Fehlt die Datei, gilt überall der Ersatzwert
        class Grau
        {
            readonly byte[] p;
            readonly int w = 1, h = 1;
            public Grau(string n, byte sonst)
            {
                string datei = $"{ORDNER}/Texturen/{n}.png";
                if (File.Exists(datei)) p = System.Array.ConvertAll(Stoffe.Pixel(datei, out w, out h), c => c.r);
                else { Debug.LogWarning("RALLYE Bild fehlt: " + datei); p = new[] { sonst }; }
            }
            public float Bei(float u, float v)
            {
                float x = Mathf.Clamp(u * w - .5f, 0, w - 1), y = Mathf.Clamp(v * h - .5f, 0, h - 1);
                int a = (int)x, b = (int)y, a1 = Mathf.Min(a + 1, w - 1), b1 = Mathf.Min(b + 1, h - 1);
                x -= a;
                y -= b;
                return Mathf.Lerp(Mathf.Lerp(p[b * w + a], p[b * w + a1], x), Mathf.Lerp(p[b1 * w + a], p[b1 * w + a1], x), y) / 255f;
            }
        }

        /// Sechs Lackstufen von sauber bis dreckig: Der Schmutz (schmutz.png) kriecht von den Rädern und vom Schweller hoch, Farbe je nach Belag.
        /// Stufe 0 nimmt lack.png selbst in 4096, damit Schriften scharf sind. Die anderen rechnet der Bau in 2048 (zusammen mit den Masken rund 110 MB).
        /// Maske: R sauberer Lack (Klarlack über _CoatMaskMap, dazu METALL als feiner Metallic-Anteil), G Schatten in Fugen, B Feinstruktur, A Glätte des Grundlacks.
        /// Die Spiegelung macht der Klarlack (HDRP rechnet ihn immer spiegelglatt). Wo Schmutz liegt, sind Klarlack, Metallic und Glätte weg, daneben bleibt der Lack blank.
        /// Der Farbton unter 1 hält Weiß und Orange unter .8 Rückstrahlung: Darüber überdeckt das Streulicht jede Spiegelung, der Lack wirkt wie Kreide
        static void Lack(int variante)
        {
            const int G = 2048;
            const float METALL = .16f;
            var ton = variante switch { 0 => new Color(.46f, .37f, .27f), 1 => new Color(.23f, .21f, .19f), _ => new Color(.86f, .89f, .93f) };
            float rau = variante == 2 ? .30f : .14f;
            string T(string n) => $"{ORDNER}/Texturen/{n}.png";
            var quellen = new[] { T("lack"), T("schmutz"), T("lack_ao") }.Where(File.Exists).ToArray();
            // Auch ohne neuen STAND: Ein Bild, das jünger ist als das Ergebnis, zählt als geändert
            bool Alt(string ziel) => !File.Exists(ziel) || quellen.Any(q => File.GetLastWriteTimeUtc(q) > File.GetLastWriteTimeUtc(ziel));
            Color[] rein = null;
            Grau dreck = null, fugen = null;
            void Laden()
            {
                if (rein != null) return;
                dreck = new Grau("schmutz", 128);
                fugen = new Grau("lack_ao", 255);
                rein = new Color[G * G];
                if (!File.Exists(T("lack"))) { System.Array.Fill(rein, Color.white); return; }
                var p = Stoffe.Pixel(T("lack"), out int w, out int h);
                Parallel.For(0, G, y =>
                {   // auf 2048 verkleinern: Mittel aller Bildpunkte darunter
                    for (int x = 0; x < G; x++)
                    {
                        int x0 = x * w / G, x1 = Mathf.Max(x0 + 1, (x + 1) * w / G), y0 = y * h / G, y1 = Mathf.Max(y0 + 1, (y + 1) * h / G);
                        float r = 0, g = 0, b = 0, n = (x1 - x0) * (y1 - y0) * 255f;
                        for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) { var c = p[j * w + i]; r += c.r; g += c.g; b += c.b; }
                        rein[y * G + x] = new Color(r / n, g / n, b / n);
                    }
                });
            }
            Texture2D blech = Bild("lack_normal", normal: true, max: 4096), haut = Fein("orangenhaut", Korn(256, 26, 1), 0, Korn(256, 128, 1)), staub = Fein("staub", Korn(256, 40, 3), 1);
            for (int i = 0; i < STUFEN; i++)
            {
                float voll = i / (STUFEN - 1f) * (variante == 1 ? .55f : .92f);
                string z = $"{Stoffe.Aus}/Texturen/lack{i}_{STAND}", zf = z + ".png", zm = z + "_maske.png";
                if (Alt(zm) || i > 0 && Alt(zf))
                {
                    Laden();
                    var c = new Color32[G * G];
                    var m = new Color32[G * G];
                    bool sauber = i == 0;
                    Parallel.For(0, G, y =>
                    {
                        for (int x = 0; x < G; x++)
                        {
                            int k = y * G + x;
                            float u = (x + .5f) / G, v = (y + .5f) / G, q = dreck.Bei(u, v), ao = fugen.Bei(u, v);
                            float d = sauber ? 0 : Mathf.Clamp01((q + voll * 1.15f - 1) * 2.4f) * .94f;
                            // In Fugen und um Nieten bleibt Staub zuerst hängen, dazu ein hauchdünner Film überall
                            if (!sauber) d = Mathf.Max(d, Mathf.Clamp01((1 - ao) * 1.3f) * voll * .7f);
                            float film = Mathf.Max(d, voll * .05f), blank = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.04f, .70f, d));
                            c[k] = Color.Lerp(rein[k], ton * (.82f + .3f * q), film);
                            m[k] = new Color32((byte)(255 * blank * (1 - .10f * voll)), (byte)(255 * ao), (byte)(sauber ? 255 : 255 * Mathf.Max(d, .07f)),
                                (byte)(255 * Mathf.Lerp(rau, .76f, blank)));
                        }
                    });
                    if (!sauber) Schreibe(zf, c, G, G, false);
                    Schreibe(zm, m, G, G, true);
                }
                var maske = Stoffe.Tex(zm, linear: true, klemmen: true);
                var satz = new Stoffe.Satz { farbe = i == 0 ? Bild("lack", max: 4096) : Stoffe.Tex(zf, klemmen: true), normal = blech, maske = maske };
                Stoffe.Lit(i == 0 ? "lack" : "lack" + i, satz, 1, new Color(.92f, .92f, .92f), 0, 1, 1, x =>
                {
                    x.SetFloat("_MetallicRemapMin", 0);
                    x.SetFloat("_MetallicRemapMax", METALL);
                    x.SetFloat("_CoatMask", 1);
                    x.SetTexture("_CoatMaskMap", maske);
                    // Feinstruktur, im Lackbogen rund 20 cm je Kachel: sauber Orangenhaut mit Metallic-Korn im Grundlack, sonst Staubkorn (fast nur wo Schmutz liegt)
                    x.SetTexture("_DetailMap", i == 0 ? haut : staub);
                    x.SetTextureScale("_DetailMap", Vector2.one * 21);
                    x.SetFloat("_DetailNormalScale", i == 0 ? .05f : .7f);
                    x.SetFloat("_DetailAlbedoScale", i == 0 ? 0 : .6f);
                    x.SetFloat("_DetailSmoothnessScale", .3f);
                });
            }
        }

        // ---------- Gerechnete Bilder ----------
        /// Kachelbares Rauschen 0..1: n Zellen je Kachel, jede Lage doppelt so fein und halb so stark
        static System.Func<int, int, float> Korn(int g, int n, int lagen)
        {
            float Wert(int x, int y, int k) { uint h = (uint)(x * 374761393 + y * 668265263 + k * 974711); h = (h ^ h >> 13) * 1274126177; return ((h ^ h >> 16) & 0xffff) / 65535f; }
            return (px, py) =>
            {
                float s = 0, summe = 0, a = 1;
                for (int k = 0, z = n; k < lagen && z <= g / 2; k++, z *= 2, a *= .5f)
                {
                    float x = (float)px / g * z, y = (float)py / g * z;
                    int i = (int)x, j = (int)y, i1 = (i + 1) % z, j1 = (j + 1) % z;
                    x = Mathf.SmoothStep(0, 1, x - i);
                    y = Mathf.SmoothStep(0, 1, y - j);
                    s += a * Mathf.Lerp(Mathf.Lerp(Wert(i, j, k), Wert(i1, j, k), x), Mathf.Lerp(Wert(i, j1, k), Wert(i1, j1, k), x), y);
                    summe += a;
                }
                return s / summe;
            };
        }
        static Vector3 Neigung(System.Func<int, int, float> h, int g, int x, int y, float stark) => new Vector3((h((x + g - 1) % g, y) - h((x + 1) % g, y)) * stark,
            (h(x, (y + g - 1) % g) - h(x, (y + 1) % g)) * stark, 1).normalized;
        static Texture2D Normale(string n, int g, float stark, System.Func<int, int, float> h) => Erzeugt(n, g, true, true, (x, y) => { var v = Neigung(h, g, x, y, stark);
            return new Color(v.x * .5f + .5f, v.y * .5f + .5f, v.z * .5f + .5f); });
        /// HDRP-Feinbild: R Helligkeit, G Normale y, B Glätte (glanz, sonst wie R), A Normale x; .5 = ändert nichts
        static Texture2D Fein(string n, System.Func<int, int, float> h, float farbe, System.Func<int, int, float> glanz = null) => Erzeugt(n, 256, false, true, (x, y) =>
        {
            var v = Neigung(h, 256, x, y, 2.5f);
            float f = .5f + (h(x, y) - .5f) * farbe;
            return new Color(f, v.y * .5f + .5f, glanz?.Invoke(x, y) ?? f, v.x * .5f + .5f);
        });
        static Texture2D Erzeugt(string n, int g, bool normal, bool linear, System.Func<int, int, Color> bild)
        {
            string z = $"{Stoffe.Aus}/Texturen/auto_{n}_{STAND}.png";
            if (!File.Exists(z))
            {
                var c = new Color32[g * g];
                for (int y = 0; y < g; y++) for (int x = 0; x < g; x++) c[y * g + x] = bild(x, y);
                Schreibe(z, c, g, g, linear);
            }
            return Stoffe.Tex(z, normal: normal, linear: linear);
        }
        static void Schreibe(string p, Color32[] c, int w, int h, bool linear)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, linear);
            t.SetPixels32(c);
            File.WriteAllBytes(p, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(p);
        }
    }
}
