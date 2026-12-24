using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Basis.Hub;
using Basis.Hub.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Basis.Repertoire
{
    /// <summary>
    /// Fotografiert das ganze Repertoire, ohne ein Spiel zu brauchen:
    ///   Unity -batchmode -force-vulkan -projectPath . -executeMethod Basis.Repertoire.Schaukasten.Bilder -fotos &lt;ordner&gt; [-nur id,gruppe,art]
    /// (ohne -nographics; beendet Unity selbst). Es entstehen Tafeln in 1920 × 1080 und bericht.json: welches Bild was zeigt, was fehlt,
    /// rosa Flächen und geschätzter Grafikspeicher. -nur nimmt Kennungen, Gruppen, Arten (material, modell, himmel, decal), "verwittern" und "fern" (Bäume aus 150 m).
    /// </summary>
    public static class Schaukasten
    {
        const string Spiel = "_schaukasten";
        const int Breite = 1920, Hoehe = 1080;

        sealed class Befund
        {
            public string id, art, bild;
            public List<string> fehler = new List<string>();
            public double megabyte;
        }

        static readonly List<Befund> befunde = new List<Befund>();
        static string ziel;

        public static void Bilder()
        {
            // Im offenen Editor zuerst fragen: Danach wird die Szene mehrmals ersetzt.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            int ende = 0;
            bool strom = QualitySettings.streamingMipmapsActive, nachladen = ShaderUtil.allowAsyncCompilation;
            try
            {
                ziel = HubDatei.Argument("-fotos") ?? throw new ArgumentException("Es fehlt -fotos <ordner>");
                Directory.CreateDirectory(ziel);
                string grund = Bau.PipelineFehler();
                if (grund != null) throw new InvalidOperationException(grund);
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) throw new InvalidOperationException("Ohne Grafikkarte gibt es keine Bilder: -nographics weglassen");

                // Sonst sind auf den ersten Bildern türkise Platzhalter und verwaschene Texturen.
                ShaderUtil.allowAsyncCompilation = false;
                QualitySettings.streamingMipmapsActive = false;
                befunde.Clear();
                Bau.Beginne(Spiel);

                string[] nur = (HubDatei.Argument("-nur") ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(RepertoireKatalog.Schlicht).ToArray();
                RepertoireEintrag[] da = RepertoireKatalog.Alle
                    .Where(e => nur.Length == 0 || nur.Contains(RepertoireKatalog.Schlicht(e.id)) || nur.Contains(e.art) || nur.Contains(RepertoireKatalog.Schlicht(e.gruppe)))
                    .Where(e => RepertoireKatalog.Vorhanden(e.id)).OrderBy(e => e.gruppe, StringComparer.Ordinal).ThenBy(e => e.id, StringComparer.Ordinal).ToArray();
                Debug.Log("SCHAUKASTEN " + da.Length + " Einträge");

                Tafeln("material", da.Where(e => e.art == "material").ToArray(), 2, 2, ZeigeMaterial);
                Tafeln("modell", da.Where(e => e.art == "modell").ToArray(), 3, 2, ZeigeModell);
                Tafeln("decal", da.Where(e => e.art == "decal").ToArray(), 3, 2, ZeigeAufkleber);
                if (nur.Contains("fern")) Fern(RepertoireKatalog.Alle.Where(e => (e.gruppe == "baeume" || e.id == "busch_laub") && RepertoireKatalog.Vorhanden(e.id)).OrderBy(e => e.id, StringComparer.Ordinal).ToArray());
                if (nur.Length == 0 || nur.Contains("verwittern")) Landschaft(null);
                // Ohne Auswahl eine Stimmung je Art, sonst dauert es zu lange; mit -nur himmel alle.
                RepertoireEintrag[] himmel = da.Where(e => e.art == "himmel").ToArray();
                foreach (RepertoireEintrag e in nur.Length > 0 ? himmel : himmel.GroupBy(e => e.stimmung).Select(g => g.First())) Landschaft(e);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                befunde.Add(new Befund { id = "schaukasten", art = "abbruch", bild = "", fehler = { e.Message } });
                ende = 1;
            }
            finally
            {
                QualitySettings.streamingMipmapsActive = strom;
                ShaderUtil.allowAsyncCompilation = nachladen;
                Bau.Beende();
                if (ziel != null) Bericht();
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset("Assets/Spiele/" + Spiel);
                if (Application.isBatchMode) EditorApplication.Exit(ende);
            }
        }

        // ---------- Tafeln ----------

        /// <summary>Stellt jeden Eintrag einzeln ins selbe Licht und setzt mehrere Aufnahmen zu einem Bild zusammen.</summary>
        static void Tafeln(string art, RepertoireEintrag[] eintraege, int spalten, int zeilen, Func<RepertoireEintrag, Transform, Aufnahme> zeige)
        {
            int je = spalten * zeilen, b = Breite / spalten, h = Hoehe / zeilen;
            for (int seite = 0; seite * je < eintraege.Length; seite++)
            {
                Camera kamera = Studio();
                var tafel = new Texture2D(Breite, Hoehe, TextureFormat.RGB24, false);
                tafel.SetPixels32(Enumerable.Repeat(new Color32(24, 24, 26, 255), Breite * Hoehe).ToArray());
                string datei = art + "-" + (seite + 1).ToString("00", CultureInfo.InvariantCulture) + ".png";
                for (int i = 0; i < je && seite * je + i < eintraege.Length; i++)
                {
                    RepertoireEintrag e = eintraege[seite * je + i];
                    // Platz 1 ist links oben, wie man liest.
                    var befund = new Befund { id = e.id, art = art, bild = datei + "#" + (i + 1) };
                    befunde.Add(befund);
                    int vorher = Bau.Hinweise.Count;
                    Transform buehne = Bau.Gruppe("Bühne");
                    try
                    {
                        Aufnahme a = zeige(e, buehne);
                        Color32[] pixel = Knipse(kamera, a.von, a.auf, a.blickwinkel, b, h, 14);
                        tafel.SetPixels32(i % spalten * b, Hoehe - (i / spalten + 1) * h, b, h, pixel);
                        Pruefe(befund, buehne, pixel);
                    }
                    catch (Exception x) when (!(x is OutOfMemoryException))
                    {
                        befund.fehler.Add(x.Message);
                    }
                    befund.fehler.AddRange(Bau.Hinweise.Skip(vorher));
                    UnityEngine.Object.DestroyImmediate(buehne.gameObject);
                }
                tafel.Apply();
                File.WriteAllBytes(Path.Combine(ziel, datei), tafel.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tafel);
                Bau.Beende();
                EditorUtility.UnloadUnusedAssetsImmediate();
                Debug.Log("SCHAUKASTEN " + datei + ": " + string.Join(", ", eintraege.Skip(seite * je).Take(je).Select(e => e.id)));
            }
        }

        /// <summary>
        /// Bäume aus 150 m, je Zeile einer: vorletzte und letzte Detailstufe von Süden, dann dasselbe von Norden.
        /// Die Paare müssen gleich hell und gleich dicht sein, sonst sieht man den Wechsel im Spiel.
        /// </summary>
        static void Fern(RepertoireEintrag[] baeume)
        {
            const int je = 3, b = Breite / 4, h = Hoehe / je;
            for (int seite = 0; seite * je < baeume.Length; seite++)
            {
                Camera kamera = Studio();
                var tafel = new Texture2D(Breite, Hoehe, TextureFormat.RGB24, false);
                string datei = "fern-" + (seite + 1).ToString("00", CultureInfo.InvariantCulture) + ".png";
                for (int i = 0; i < je && seite * je + i < baeume.Length; i++)
                {
                    RepertoireEintrag e = baeume[seite * je + i];
                    var befund = new Befund { id = e.id, art = "fern", bild = datei + "#" + (i + 1) };
                    befunde.Add(befund);
                    Transform buehne = Bau.Gruppe("Bühne");
                    try
                    {
                        GameObject baum = Bau.Setze(e.id, Repertoire.Sorten(e.id)[0], Vector3.zero, 0f, 1f, buehne);
                        var gruppe = baum.GetComponentInChildren<LODGroup>();
                        Bounds k = Kasten(baum);
                        float winkel = 2f * Mathf.Atan(k.extents.magnitude / 150f) * Mathf.Rad2Deg;
                        for (int s = 0; s < 4; s++)
                        {
                            gruppe.ForceLOD(gruppe.lodCount - (s % 2 == 0 ? 2 : 1));
                            Vector3 von = k.center + new Vector3(0f, 12f, s < 2 ? -150f : 150f);
                            Color32[] pixel = Knipse(kamera, von, k.center, winkel, b, h, 14);
                            tafel.SetPixels32(s * b, Hoehe - (i + 1) * h, b, h, pixel);
                        }
                    }
                    catch (Exception x) when (!(x is OutOfMemoryException))
                    {
                        befund.fehler.Add(x.Message);
                    }
                    UnityEngine.Object.DestroyImmediate(buehne.gameObject);
                }
                tafel.Apply();
                File.WriteAllBytes(Path.Combine(ziel, datei), tafel.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tafel);
                Bau.Beende();
                Debug.Log("SCHAUKASTEN " + datei + ": " + string.Join(", ", baeume.Skip(seite * je).Take(je).Select(e => e.id)));
            }
        }

        struct Aufnahme
        {
            public Vector3 von, auf;
            public float blickwinkel;
        }

        /// <summary>Leere Szene mit seitlicher Sonne und neutralem Boden, für alle Tafeln gleich, damit man vergleichen kann.</summary>
        static Camera Studio()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Sonne von links vorn, flach genug, dass man das Relief sieht.
            Bau.Sonne(38f, 235f, 45000f, 5600f);
            var w = new HimmelWerte { nebelSicht = 0f, belichtungMin = 11f, belichtungMax = 14.5f, korrektur = 0.4f, vignette = 0f, korn = 0f, bluete = 0.05f, bewegungsunschaerfe = 0f };
            // Der berechnete Himmel braucht laufende Bilder und bleibt hier schwarz, ohne Licht in den Schatten. Ein heller Foto-Himmel füllt sie neutral.
            string himmel = Tageshimmel();
            if (himmel != null)
            {
                HimmelWerte foto = Repertoire.StimmungsWerte(himmel, 235f);
                w.hdri = foto.hdri; w.hdriDrehung = foto.hdriDrehung; w.hdriOberlicht = foto.hdriOberlicht; w.hdriLux = 14000f;
            }
            Bau.Himmel(w);
            Bau.Boden("Boden", 60f, 60f, Bau.Farbe("Studio", new Color(0.46f, 0.46f, 0.46f), 0.2f));
            return Kamera();
        }

        /// <summary>Geladener neutraler Himmel fürs Studio, sonst null.</summary>
        static string Tageshimmel()
        {
            string id = new[] { "bedeckt_hell", "mittag_klar", "vormittag_klar" }.FirstOrDefault(RepertoireKatalog.Vorhanden);
            if (id == null) Debug.LogWarning("SCHAUKASTEN ohne Foto-Himmel bleiben die Schatten schwarz: node tools/unity/repertoire.mjs laden bedeckt_hell");
            return id;
        }

        static Camera Kamera()
        {
            Camera kamera = Bau.Kamera(new Vector3(0f, 1.6f, -3f), Vector3.up);
            kamera.enabled = false; // zeichnet nur auf Zuruf
            // Zwischen zwei Aufnahmen vergeht im Editor keine Zeit: Die Belichtung muss springen statt sich langsam anzupassen, sonst bleiben Bilder zu dunkel.
            foreach (Volume v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.sharedProfile != null && v.sharedProfile.TryGet(out Exposure b)) b.adaptationMode.Override(AdaptationMode.Fixed);
            kamera.GetComponent<HDAdditionalCameraData>().hasPersistentHistory = true; // sonst vergisst HDRP Belichtung und Glättung zwischen zwei Bildern
            return kamera;
        }

        /// <summary>Wand 2 × 2 m und eine Kugel davor, dazu ein Stück Boden aus demselben Material.</summary>
        static Aufnahme ZeigeMaterial(RepertoireEintrag e, Transform buehne)
        {
            Material m = Repertoire.Oberflaeche(e.id, tiefe: e.tiefeCm >= 1f);
            Bau.Quader("Wand", new Vector3(0f, 0f, 0.1f), new Vector3(2f, 2f, 0.2f), m, eltern: buehne);
            Bau.Quader("Platte", new Vector3(0f, 0f, -0.85f), new Vector3(2.6f, 0.04f, 1.7f), m, eltern: buehne);
            Kugel(new Vector3(0.62f, 0.44f, -0.75f), 0.4f, m, buehne);
            return new Aufnahme { von = new Vector3(-0.75f, 1.35f, -2.75f), auf = new Vector3(0.05f, 0.85f, 0f), blickwinkel = 42f };
        }

        static Aufnahme ZeigeModell(RepertoireEintrag e, Transform buehne)
        {
            GameObject go;
            if (e.streuen)
            {
                GameObject[] sorten = Repertoire.Sorten(e.id);
                go = Bau.Gruppe(e.id, buehne).gameObject;
                // Bis zu vier Spielarten nebeneinander.
                float x = 0f;
                foreach (GameObject sorte in sorten.Take(4))
                {
                    GameObject s = Bau.Setze(sorte.name, sorte, new Vector3(x, 0f, 0f), 0f, 1f, go.transform);
                    float halb = Kasten(s).extents.x;
                    s.transform.localPosition = new Vector3(x + halb, 0f, 0f);
                    x += halb * 2f + 0.15f;
                }
            }
            else go = Bau.Modell(e.id, "rep:" + e.id, Vector3.zero, 180f, 1f, buehne); // Modelle schauen nach Norden (+Z), die Kamera steht im Süden

            Bounds k = Kasten(go);
            if (e.masse.y > 0f && !e.streuen)
            {
                // Hundertfach zu groß oder zu klein ist der häufigste Fehler beim Export.
                float soll = Mathf.Max(e.masse.x, e.masse.y, e.masse.z), ist = Mathf.Max(k.size.x, k.size.y, k.size.z);
                if (ist > soll * 1.3f || ist < soll / 1.3f)
                    Bau.Hinweis(e.id + ": größte Seite " + ist.ToString("0.00", CultureInfo.InvariantCulture) + " m, im Katalog " + soll.ToString("0.00", CultureInfo.InvariantCulture) + " m");
            }
            float r = Mathf.Max(0.05f, k.extents.magnitude);
            const float winkel = 34f;
            Vector3 richtung = new Vector3(-0.55f, 0.38f, -1f).normalized;
            return new Aufnahme { von = k.center + richtung * (r / Mathf.Sin(winkel * 0.5f * Mathf.Deg2Rad)) * 0.95f, auf = k.center, blickwinkel = winkel };
        }

        static Aufnahme ZeigeAufkleber(RepertoireEintrag e, Transform buehne)
        {
            float b = e.masse.x > 0f ? e.masse.x : 1f, h = e.masse.y > 0f ? e.masse.y : 1f, gross = Mathf.Max(b, h, 0.3f);
            bool boden = e.flaeche == "boden";
            // Untergrund, auf dem man die Farbe erkennt; echter Beton, wenn er geladen ist.
            Material grund = RepertoireKatalog.Vorhanden(boden ? "asphalt_alt" : "putz_sauber") ? Repertoire.Oberflaeche(boden ? "asphalt_alt" : "putz_sauber")
                : Bau.Farbe(boden ? "Decalboden" : "Decalwand", boden ? new Color(0.16f, 0.16f, 0.16f) : new Color(0.55f, 0.53f, 0.49f), 0.25f);
            if (boden)
            {
                Bau.Quader("Grund", Vector3.zero, new Vector3(gross * 2f, 0.05f, gross * 2f), grund, eltern: buehne);
                Repertoire.Aufkleber(e.id, new Vector3(0f, 0.05f, 0f), Vector3.down, tiefe: 0.08f, eltern: buehne);
                return new Aufnahme { von = new Vector3(-gross * 0.35f, gross * 1.25f, -gross * 1.15f), auf = new Vector3(0f, 0f, gross * 0.02f), blickwinkel = 45f };
            }
            Bau.Quader("Grund", new Vector3(0f, 0f, 0.1f), new Vector3(gross * 2f, gross * 1.6f, 0.2f), grund, eltern: buehne);
            Repertoire.Aufkleber(e.id, new Vector3(0f, gross * 0.75f, 0f), Vector3.forward, eltern: buehne);
            return new Aufnahme { von = new Vector3(-gross * 0.3f, gross * 0.85f, -gross * 1.7f), auf = new Vector3(0f, gross * 0.75f, 0f), blickwinkel = 45f };
        }

        // ---------- Landschaft ----------

        /// <summary>Kleine Testlandschaft: Boden, alte Wand, Straße, Felsen, Bäume, dazu eine graue und eine spiegelnde Kugel. e = null zeigt die Verwitterung.</summary>
        static void Landschaft(RepertoireEintrag e)
        {
            string name = e == null ? "verwittern" : "himmel-" + e.id;
            var befund = new Befund { id = e == null ? "verwittern" : e.id, art = e == null ? "verwittern" : "himmel", bild = name + "-mit.png, " + name + "-gegen.png" };
            befunde.Add(befund);
            int vorher = Bau.Hinweise.Count;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                const float richtung = 235f;
                bool regen = e != null && e.stimmung == "regen";
                if (e != null) Repertoire.Stimmung(e.id, richtung);
                else if (Tageshimmel() is string tag) Repertoire.Stimmung(tag, richtung);
                else { Bau.Sonne(32f, richtung, 80000f, 5400f); Bau.Himmel(new HimmelWerte { nebelSicht = 900f, belichtungMin = 10f, belichtungMax = 14f }); }

                float Huegel(float x, float z) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 60f, new Vector2(x, z).magnitude)) * (3f + 5f * Mathf.PerlinNoise(x * 0.03f + 7f, z * 0.03f + 3f));
                Bau.Boden("Gelände", 160f, 160f, Gelaende(), Huegel, 1f);
                Transform welt = Bau.Gruppe("Testlandschaft");

                Material putz = Erste(regen ? 0.5f : 0f, "putz_schmutzig", "backstein_alt", "beton_roh"), strasse = Erste(regen ? 0.8f : 0f, "asphalt_alt", "asphalt_neu");
                Bau.Quader("Straße", new Vector3(0f, -0.02f, 0f), new Vector3(20f, 0.05f, 6f), strasse, eltern: welt);
                Bau.Quader("Wand", new Vector3(0f, 0f, 4.2f), new Vector3(9f, 3.2f, 0.3f), putz, eltern: welt);
                Repertoire.Verwittern("Alte Wand", new Vector3(-4.5f, 0f, 4.05f), new Vector3(4.5f, 0f, 4.05f), 3.2f, 0.7f, 3, eltern: welt);
                Repertoire.BodenSchmutz("Alte Straße", Vector2.zero, new Vector2(18f, 5.4f), 1f, regen ? 1f : 0.25f, true, (x, z) => 0.03f, keim: 5, eltern: welt);
                Kugel(new Vector3(-2.2f, 0.53f, -1.2f), 0.5f, Bau.Farbe("Grau", new Color(0.46f, 0.46f, 0.46f), 0.1f), welt);
                Kugel(new Vector3(-0.9f, 0.53f, -1.2f), 0.5f, Bau.Farbe("Spiegel", new Color(0.95f, 0.95f, 0.95f), 0.98f, 1f), welt);
                Pflanze(welt, Huegel, new[] { "baum", "laubbaum", "nadelbaum", "tree" }, 260f, 14f, new Vector2(11f, 9f), new Vector2(-12f, 11f), new Vector2(15f, -6f), new Vector2(-16f, -10f));
                Pflanze(welt, Huegel, new[] { "fels", "felsen", "stein", "rock" }, 170f, 2f, new Vector2(7.5f, -5.5f), new Vector2(-7f, -6f), new Vector2(9f, 5f));

                Camera kamera = Kamera();
                // Wo die Sonne steht (Kompass, 235 = Südwest). "gegen" zeigt, ob Laub leuchtet und die Sonne im Bild dort steht, wo die Schatten herkommen.
                Vector3 zurSonne = Quaternion.Euler(0f, richtung, 0f) * Vector3.forward;
                Vector3 auge = new Vector3(3.4f, 1.65f, -8.5f), gegenAuge = -zurSonne * 9f + new Vector3(2f, 1.65f, -2f);
                Color32[] mit = Knipse(kamera, auge, new Vector3(-0.6f, 1.5f, 3f), 58f, Breite, Hoehe, 40);
                Speichere(name + "-mit.png", mit);
                Color32[] gegen = Knipse(kamera, gegenAuge, gegenAuge + zurSonne * 10f + Vector3.up * 1.2f, 62f, Breite, Hoehe, 40);
                Speichere(name + "-gegen.png", gegen);
                Pruefe(befund, null, mit);
                Debug.Log("SCHAUKASTEN " + name);
            }
            catch (Exception x) when (!(x is OutOfMemoryException))
            {
                befund.fehler.Add(x.Message);
            }
            befund.fehler.AddRange(Bau.Hinweise.Skip(vorher));
            Bau.Beende();
            EditorUtility.UnloadUnusedAssetsImmediate();
        }

        static Material Gelaende()
        {
            string[] da = new[] { "gras_kurz", "waldboden", "erde_trocken", "kies" }.Where(RepertoireKatalog.Vorhanden).ToArray();
            if (da.Length == 0) return Bau.Farbe("Gelände", new Color(0.16f, 0.17f, 0.09f), 0.1f);
            float Fleck(float x, float z, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.65f, Mathf.PerlinNoise(x * 0.09f + v, z * 0.09f + v)));
            return Repertoire.Untergrund("Gelände", 160f, 160f, (x, z) => new Color(Fleck(x, z, 11f), Fleck(x, z, 37f) * 0.8f, 0f), da.Take(3).Select(id => new BodenLage("rep:" + id)).ToArray());
        }

        /// <summary>Das erste geladene Material aus der Liste, sonst Grau.</summary>
        static Material Erste(float nass, params string[] ids)
        {
            string id = ids.FirstOrDefault(RepertoireKatalog.Vorhanden);
            return id == null ? Bau.Farbe("Ersatz " + ids[0], new Color(0.35f, 0.34f, 0.32f), 0.25f) : Repertoire.Oberflaeche(id, nass: nass);
        }

        static void Pflanze(Transform welt, Func<float, float, float> hoehe, string[] woerter, float weite, float hoechstens, params Vector2[] orte)
        {
            RepertoireEintrag e = Repertoire.Suche("modell", woerter).FirstOrDefault(m => m.streuen && RepertoireKatalog.Vorhanden(m.id));
            // Ohne geladene Pflanzen die Fichten und Felsen, die schon im Projekt liegen.
            string ersatz = "Assets/Spiele/motocross/Material/Modelle/" + (woerter[0] == "baum" ? "fichten/fichte_a.fbx" : "felsen_moos_grau");
            if (e == null && !File.Exists(ersatz) && !Directory.Exists(ersatz)) return;
            GameObject[] sorten = e != null ? Repertoire.Sorten(e.id, weite) : Bau.Sorten(ersatz, weite);
            for (int i = 0; i < orte.Length && sorten.Length > 0; i++)
            {
                GameObject go = Bau.Setze(woerter[0], sorten[i % sorten.Length], new Vector3(orte[i].x, hoehe(orte[i].x, orte[i].y) - 0.05f, orte[i].y), i * 77f, 1f, welt);
                float hoch = Kasten(go).size.y;
                if (hoch > hoechstens) go.transform.localScale *= hoechstens / hoch;
            }
        }

        // ---------- Aufnehmen ----------

        /// <summary>
        /// Zeichnet mehrmals hintereinander, bis Belichtung, Kantenglättung und Spiegelungen stehen, und liest das letzte Bild aus.
        /// Im Editor zählt HDRP jedes Zeichnen als neues Bild, deshalb braucht es keinen Spielmodus.
        /// </summary>
        static Color32[] Knipse(Camera kamera, Vector3 von, Vector3 auf, float blickwinkel, int b, int h, int runden)
        {
            kamera.transform.SetPositionAndRotation(von, Quaternion.LookRotation(auf - von, Vector3.up));
            kamera.fieldOfView = blickwinkel;
            var bild = new RenderTexture(b, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var lesen = new Texture2D(b, h, TextureFormat.RGBA32, false);
            RenderTexture alt = RenderTexture.active;
            try
            {
                bild.Create();
                kamera.targetTexture = bild;
                for (int i = 0; i < runden; i++) kamera.Render();
                RenderTexture.active = bild;
                lesen.ReadPixels(new Rect(0f, 0f, b, h), 0, 0);
                return lesen.GetPixels32();
            }
            finally
            {
                RenderTexture.active = alt;
                kamera.targetTexture = null;
                bild.Release();
                UnityEngine.Object.DestroyImmediate(bild);
                UnityEngine.Object.DestroyImmediate(lesen);
            }
        }

        static void Speichere(string datei, Color32[] pixel)
        {
            var bild = new Texture2D(Breite, Hoehe, TextureFormat.RGBA32, false);
            for (int i = 0; i < pixel.Length; i++) pixel[i].a = 255;
            bild.SetPixels32(pixel);
            File.WriteAllBytes(Path.Combine(ziel, datei), bild.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(bild);
        }

        /// <summary>Kugel mit Texturlage in Metern (die von Unity hat eine Kachel für alles).</summary>
        static void Kugel(Vector3 mitte, float radius, Material m, Transform eltern)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Kugel";
            Mesh netz = UnityEngine.Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            netz.uv = netz.uv.Select(u => new Vector2(u.x * 2f * Mathf.PI * radius, u.y * Mathf.PI * radius)).ToArray();
            netz.RecalculateTangents();
            go.GetComponent<MeshFilter>().sharedMesh = netz;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            go.transform.SetParent(eltern, false);
            go.transform.localPosition = mitte;
            go.transform.localScale = Vector3.one * radius * 2f;
        }

        static Bounds Kasten(GameObject go)
        {
            Renderer[] alle = go.GetComponentsInChildren<Renderer>(true);
            if (alle.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds k = alle[0].bounds;
            foreach (Renderer r in alle) k.Encapsulate(r.bounds);
            return k;
        }

        // ---------- Prüfen ----------

        static void Pruefe(Befund befund, Transform buehne, Color32[] pixel)
        {
            var materialien = new HashSet<Material>();
            if (buehne != null)
            {
                foreach (Renderer r in buehne.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.sharedMaterials.Any(m => m == null)) befund.fehler.Add("Objekt " + r.name + " hat einen leeren Material-Platz");
                    materialien.UnionWith(r.sharedMaterials.Where(m => m != null));
                }
                materialien.UnionWith(buehne.GetComponentsInChildren<DecalProjector>(true).Select(p => p.material).Where(m => m != null));
            }
            var bilder = new HashSet<Texture>();
            foreach (Material m in materialien)
            {
                if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader" || ShaderUtil.ShaderHasError(m.shader)) befund.fehler.Add("Material " + m.name + " ist rosa (Shader kaputt)");
                foreach (string feld in m.GetTexturePropertyNames())
                    if (m.GetTexture(feld) is Texture t && t != null) bilder.Add(t);
            }
            befund.megabyte = Math.Round(bilder.Sum(Megabyte), 1);
            foreach (Texture2D t in bilder.OfType<Texture2D>())
                if (Mathf.Max(t.width, t.height) < 512 && RepertoireKatalog.IstDatei(AssetDatabase.GetAssetPath(t))) befund.fehler.Add("Bild " + t.name + " ist nur " + t.width + " × " + t.height);

            // Rosa Fläche im Bild: Shader fehlt erst beim Zeichnen.
            int rosa = pixel.Count(p => p.r > 200 && p.b > 200 && p.g < 60), schwarz = pixel.Count(p => p.r + p.g + p.b < 6);
            if (rosa > pixel.Length / 200) befund.fehler.Add("Rosa Flächen im Bild (" + rosa * 100 / pixel.Length + " %)");
            if (schwarz > pixel.Length * 9 / 10) befund.fehler.Add("Das Bild ist schwarz");
        }

        /// <summary>Grafikspeicher eines Bilds mit allen Mip-Stufen, gerechnet statt gemessen: Der Editor hält manches doppelt.</summary>
        static double Megabyte(Texture t)
        {
            double bits = 32;
            if (t is Texture2D zwei)
                switch (zwei.format)
                {
                    case TextureFormat.DXT1: case TextureFormat.BC4: bits = 4; break;
                    case TextureFormat.DXT5: case TextureFormat.BC5: case TextureFormat.BC6H: case TextureFormat.BC7: case TextureFormat.R8: case TextureFormat.Alpha8: bits = 8; break;
                    case TextureFormat.RGB24: bits = 24; break;
                    case TextureFormat.R16: bits = 16; break;
                }
            return t.width * (double)t.height * bits / 8 / 1048576 * (t.mipmapCount > 1 ? 4.0 / 3 : 1);
        }

        static void Bericht()
        {
            var s = new StringBuilder("{\n \"zeit\": " + Text(DateTime.Now.ToString("s", CultureInfo.InvariantCulture)) + ",\n \"karte\": " + Text(SystemInfo.graphicsDeviceName)
                + ",\n \"fehler\": " + befunde.Count(b => b.fehler.Count > 0) + ",\n \"megabyteGesamt\": " + Wert(befunde.Sum(b => b.megabyte)) + ",\n \"eintraege\": [\n");
            s.Append(string.Join(",\n", befunde.Select(b => "  { \"id\": " + Text(b.id) + ", \"art\": " + Text(b.art) + ", \"bild\": " + Text(b.bild) + ", \"megabyte\": " + Wert(b.megabyte)
                + ", \"fehler\": [" + string.Join(", ", b.fehler.Distinct().Select(Text)) + "] }")));
            s.Append("\n ]\n}\n");
            HubDatei.SchreibeAtomar(Path.Combine(ziel, "bericht.json"), s.ToString());
            foreach (Befund b in befunde.Where(b => b.fehler.Count > 0)) Debug.LogWarning("SCHAUKASTEN " + b.id + ": " + string.Join(" · ", b.fehler.Distinct()));
            Debug.Log("SCHAUKASTEN fertig: " + befunde.Count + " Einträge, " + befunde.Count(b => b.fehler.Count > 0) + " mit Fehlern, Bericht in " + ziel);
        }

        static string Wert(double d)
        {
            return d.ToString("0.0", CultureInfo.InvariantCulture);
        }

        static string Text(string t)
        {
            var s = new StringBuilder("\"");
            foreach (char c in t ?? "")
                if (c == '"' || c == '\\') s.Append('\\').Append(c);
                else if (c < ' ') s.Append(' ');
                else s.Append(c);
            return s.Append('"').ToString();
        }
    }
}
