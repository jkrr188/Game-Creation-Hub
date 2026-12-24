using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rallye
{
    /// Setzt das Rallye-Auto zusammen: Teile aus Modelle/rallyeauto.glb (unity/werkzeuge/rallye/rallye-auto.py), Bilder aus Texturen/
    /// (rallye-lack.py). Ein anderes Modell braucht nur die gleichen Knoten- und Materialnamen.
    public static class RallyeAuto
    {
        const string ORDNER = "Assets/Spiele/rallye", MODELL = ORDNER + "/Modelle/rallyeauto.glb";
        const int STUFEN = 6, STAND = 5;
        // STAND erhöhen, wenn sich Lack oder Schmutz ändern
        static NetzLager lager;
        static Mesh Lege(Mesh m) { AssetDatabase.AddObjectToAsset(m, lager); return m; }
        static Texture2D Bild(string n, bool linear = false) => Stoffe.Tex($"{ORDNER}/Texturen/{n}.png", linear: linear, klemmen: true);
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

            // Karosserie; Glas und Scheibenschmutz werfen keinen Schatten
            w.karosse = Teil("karosse", a).GetComponent<MeshRenderer>();
            var km = teile["karosse"].mats;
            w.lackNr = System.Array.IndexOf(km, "lack");
            w.ruecklichtNr = System.Array.IndexOf(km, "ruecklicht");
            Teil("innenblech", a);
            foreach (var n in new[] { "scheiben", "frontschmutz" })
            {
                var r = Teil(n, a).GetComponent<MeshRenderer>();
                if (r) r.shadowCastingMode = ShadowCastingMode.Off;
            }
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
                Teil("sattel", nabe).transform.localRotation = seite;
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

            w.auge = Leer("Auge", a, Wagen.AUGE);
            w.haube = Leer("Haube", a, Wagen.HAUBE);
            w.lack = Enumerable.Range(0, STUFEN).Select(i => Stoffe.Hol(i == 0 ? "lack" : "lack" + i)).ToArray();
            w.ruecklicht = new[] { Stoffe.Hol("ruecklicht"), Stoffe.Hol("ruecklicht_an") };
            w.blitz = new[] { "led", "led_gruen", "led_gelb", "led_rot" }.Select(Stoffe.Hol).ToArray();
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

        // ---------- Materialien ----------
        static void Material(int variante)
        {
            void G(string n, string farbe, float glatt, float metall = 0, System.Action<Material> mehr = null) => Stoffe.Glatt(n, farbe, glatt, metall, mehr);
            void Leuchte(string n, string bild, float nits) => Stoffe.Lit(n, new Stoffe.Satz { farbe = Bild(bild) }, 1, new Color(.12f, .12f, .12f), 0, .45f, 1, x =>
                Stoffe.Leuchtet(x, Color.white, nits, Bild(bild)));
            Lack(variante);
            G("kunststoff", "#17181a", .42f);
            G("schwarz", "#0f1012", .35f);
            G("chrom", "#d6d8da", .90f, 1);
            G("chromdunkel", "#5a5d61", .68f, 1);
            G("alu", "#b2b5b8", .58f, 1);
            G("auspuff", "#8b8177", .60f, 1);
            G("bremse", "#7a766f", .60f, 1);
            G("lappen", "#b3281a", .25f);
            G("haken", "#d02c1a", .55f);
            G("sattel", "#d9a322", .6f);
            G("feder", "#e2b426", .6f);
            G("felge", "#e6e3da", .70f, 0, x => x.SetFloat("_CoatMask", .5f));
            Stoffe.Lit("carbon", Stoffe.Bib("innen", "polsterstoff"), .05f, new Color(.09f, .095f, .10f), 0, .55f, .35f, x => { x.SetFloat("_Metallic", 0);
                x.SetFloat("_CoatMask", .7f); });
            string dreck = variante == 1 ? "#1b1b1c" : variante == 0 ? "#2b251e" : "#2a2c2f";
            G("reifen", dreck, .14f);
            // Licht: Birnen hell genug, um am Morgen und im Schatten zu blenden
            G("birne", "#fff4dc", .8f, 0, x => Stoffe.Leuchtet(x, new Color(1, .90f, .70f), variante == 1 ? 9000 : 42000));
            G("blinker", "#ff8a12", .85f);
            G("ruecklicht", "#8e0d08", .88f, 0, x => Stoffe.Leuchtet(x, new Color(1, .06f, .03f), 500));
            G("ruecklicht_an", "#c01208", .88f, 0, x => Stoffe.Leuchtet(x, new Color(1, .07f, .035f), 26000));
            // Scheiben: Spiegelung bleibt voll erhalten, der Rest ist fast klar
            void Glas(string n, string farbe, float a, float glatt) => Stoffe.Lit(n, default, 1, Stoffe.Hex(farbe), 0, glatt, 1, x => { x.SetFloat("_Metallic", 0);
                Stoffe.Durchsichtig(x, a); x.SetFloat("_TransparentSortPriority", 1); });
            Glas("glas", "#141a1c", .38f, .97f);
            Glas("frontscheibe", "#1c2426", .055f, .97f);
            Glas("streuglas", "#dfe6ea", .16f, .95f);
            string schmier = variante == 2 ? "#dfe5ec" : variante == 1 ? "#6b645a" : "#8b7455";
            Stoffe.Lit("scheibenschmutz", new Stoffe.Satz { farbe = Bild("scheibenschmutz") }, 1, Stoffe.Hex(schmier), 0, .1f, 1, x => { x.SetFloat("_Metallic", 0);
                Stoffe.Durchsichtig(x, variante == 1 ? .40f : .62f); x.SetFloat("_EnableBlendModePreserveSpecularLighting", 0); x.SetFloat("_TransparentSortPriority", 2); });
            // Cockpit
            G("spiegel", "#6d747b", .97f, 1);
            var sb = Stoffe.Neu("spiegelbild", "HDRP/Unlit");
            Stoffe.Fertig(sb);
            G("innenblech", "#8f959b", .55f);
            G("kaefig", "#c6cacd", .62f, 0, x => x.SetFloat("_CoatMask", .3f));
            G("nabe", "#1b49b4", .6f);
            G("mittelmarke", "#f2be1e", .3f);
            G("griff", "#121315", .2f);
            G("schalter_rot", "#c62a1a", .6f);
            G("schalter_gelb", "#efb01f", .6f);
            G("schalter_gruen", "#2f9f4e", .6f);
            void Stoff(string n, string farbe, float kachel, float nst, float glatt = .18f) => Stoffe.Lit(n, new Stoffe.Satz { normal = Stoffe.Bib("innen",
                "polsterstoff").normal }, kachel, Stoffe.Hex(farbe), 0, glatt, nst, x => x.SetFloat("_Metallic", 0));
            Stoff("flock", "#161719", .12f, .5f, .06f);
            Stoff("polster", "#141517", .12f, .4f);
            Stoff("boden", "#2b2d31", .3f, .5f, .3f);
            Stoff("gurt", "#b4221a", .06f, .9f, .3f);
            Stoff("sitzstoff", "#24272c", .10f, 1);
            Stoff("wildleder", "#18181a", .07f, .7f, .1f);
            Stoff("handschuh", "#26292e", .05f, .8f);
            Stoff("handschuh_grau", "#cfcdc6", .05f, .5f, .3f);
            Stoff("handschuh_rot", "#b82819", .05f, .8f);
            Stoff("anzug", "#1b3c94", .07f, .9f);
            Stoff("anzug_rot", "#b92a1a", .07f, .9f);
            Stoff("anzug_weiss", "#e2e0d8", .07f, .9f);
            G("helm", "#efede6", .85f, 0, x => x.SetFloat("_CoatMask", 1));
            G("visier", "#101216", .96f, .5f);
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

        /// Sechs Lackbilder von sauber bis dreckig: Der Schmutz (Texturen/schmutz.png) kriecht von den Rädern und vom Schweller hoch. Farbe je nach Belag
        static void Lack(int variante)
        {
            var ton = variante switch { 0 => new Color(.46f, .37f, .27f), 1 => new Color(.23f, .21f, .19f), _ => new Color(.86f, .89f, .93f) };
            Color32[] rein = null, dreck = null;
            int w = 0, h = 0, dw = 0, dh = 0;
            bool faerbt = variante != 2;
            for (int i = 0; i < STUFEN; i++)
            {
                float voll = i / (STUFEN - 1f) * (variante == 1 ? .55f : .92f);
                string z = $"{Stoffe.Aus}/Texturen/lack{i}_{STAND}";
                if (!File.Exists(z + ".png") || !File.Exists(z + "_maske.png"))
                {
                    rein ??= Stoffe.Pixel($"{ORDNER}/Texturen/lack.png", out w, out h);
                    dreck ??= Stoffe.Pixel($"{ORDNER}/Texturen/schmutz.png", out dw, out dh);
                    var c = new Color32[w * h];
                    var m = new Color32[dw * dh];
                    var decke = new float[dw * dh];
                    for (int k = 0; k < decke.Length; k++)
                    {
                        float d = dreck[k].r / 255f;
                        decke[k] = Mathf.Clamp01((d + voll * 1.15f - 1) * 2.4f) * .94f;
                        m[k] = new Color32(0, 255, 0, (byte)(255 * Mathf.Lerp(.92f, faerbt ? .12f : .30f, decke[k])));
                    }
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    {   // Schmutz weich aus dem halb so großen Bild
                        float fx = Mathf.Clamp((x + .5f) * dw / w - .5f, 0, dw - 1.001f), fy = Mathf.Clamp((y + .5f) * dh / h - .5f, 0, dh - 1.001f);
                        int a = (int)fx, b = (int)fy;
                        fx -= a;
                        fy -= b;
                        int q = b * dw + a;
                        float d = Mathf.Lerp(Mathf.Lerp(decke[q], decke[q + 1], fx), Mathf.Lerp(decke[q + dw], decke[q + dw + 1], fx), fy);
                        var s = (Color)rein[y * w + x];
                        c[y * w + x] = Color.Lerp(s, ton * (.82f + .3f * dreck[q].r / 255f), d);
                    }
                    Schreibe(z + ".png", c, w, h, false);
                    Schreibe(z + "_maske.png", m, dw, dh, true);
                }
                float klar = 1 - .55f * voll;
                Stoffe.Lit(i == 0 ? "lack" : "lack" + i, new Stoffe.Satz { farbe = Stoffe.Tex(z + ".png", klemmen: true), maske = Stoffe.Tex(z + "_maske.png",
                    linear: true, klemmen: true) }, 1, Color.white, 0, 1, 1, x => { x.SetFloat("_MetallicRemapMax", 0); x.SetFloat("_CoatMask", klar); });
            }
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
