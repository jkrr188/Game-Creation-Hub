using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rallye
{
    /// Baut die sichtbare Landschaft einer Prüfung: Gelände, Fahrbahn, Ferne, Pflanzenvorlagen, Streckenrand (RallyeRand.cs),
    /// Staub und Licht. Formen und Farben rechnet Laufzeit/Landschaft.cs, hier entstehen nur Unity-Dinge daraus.
    /// variante: 0 = Schotter am Morgen, 1 = Asphalt-Kehren am Mittag, 2 = Schnee am Gipfel
    public static partial class RallyeBild
    {
        const string ORDNER = "Assets/Spiele/rallye", MOTOCROSS = "Assets/Spiele/motocross";
        /// Bei Änderungen an Bildern, die nur einmal gerechnet werden, erhöhen
        const int STAND = 3;
        /// Zuletzt gebaute Prüfung; RallyeAuto nimmt daraus die Farbe des Schmutzes
        public static int Variante { get; private set; }

        static NetzLager lager;
        static string Aus => Stoffe.Aus;

        public static void Baue(Transform welt, Strecke T, int variante)
        {
            Variante = variante;
            Directory.CreateDirectory(Aus + "/Natur");
            string lp = Aus + "/Landschaft.asset";
            AssetDatabase.DeleteAsset(lp);
            lager = ScriptableObject.CreateInstance<NetzLager>();
            AssetDatabase.CreateAsset(lager, lp);

            var e = new GameObject("Landschaft").transform;
            e.SetParent(welt, false);
            var L = new Landschaft(T);
            PflanzenStoffe(variante); // zuerst: das Gelände braucht die Gras-Stoffe
            Gelaende(e, L);
            Fahrbahn(e, L);
            Ferne(e, L);
            var u = new GameObject("Umgebung").AddComponent<Umgebung>();
            u.transform.SetParent(e, false);
            u.variante = variante;
            Pflanzen(u, variante);
            Wirbel(u, variante);
            Rand(e, T, variante);
            Licht(e, variante);
            EditorUtility.SetDirty(lager);
        }

        static Mesh Lege(Mesh m) { AssetDatabase.AddObjectToAsset(m, lager); return m; }

        static GameObject Ding(string name, Transform e, Mesh m, params Material[] s)
        {
            var o = new GameObject(name);
            o.transform.SetParent(e, false);
            o.AddComponent<MeshFilter>().sharedMesh = m;
            o.AddComponent<MeshRenderer>().sharedMaterials = s;
            return o;
        }

        static void Schreibe(string pfad, Color32[] c, int b, int h, bool linear)
        {
            var t = new Texture2D(b, h, TextureFormat.RGBA32, false, linear);
            t.SetPixels32(c);
            File.WriteAllBytes(pfad, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(pfad);
        }

        // ---------- Böden ----------
        struct Schicht
        {
            public Stoffe.Satz satz; public float kachel, glatt, normal; public Color ton; public bool ohneHoehe;
            public Schicht(Stoffe.Satz s, float k, Color t, float g, float n = 1, bool ohne = false) { satz = s; kachel = k; ton = t; glatt = g; normal = n; ohneHoehe = ohne; }
        }
        static Stoffe.Satz Boden(string id) => Stoffe.Boden(MOTOCROSS + "/Material/Boden", id);
        static Stoffe.Satz Schnee => Stoffe.CC0("snow_02");

        /// Reihenfolge wie Landschaft.Boden: Wiese oder Neuschnee, Fels, Waldboden oder harter Schnee, Straßenrand
        static Schicht[] GelaendeSchichten(int v) => v switch
        {
            0 => new[]
            {
                new Schicht(Boden("wiese"), 3.4f, new(.46f, .66f, .40f), .30f),
                new Schicht(Boden("fels_grau"), 7, new(.86f, .80f, .72f), .5f, 1.3f),
                new Schicht(Boden("waldboden_nadeln"), 3, new(.24f, .36f, .30f), .25f),
                new Schicht(Boden("schotter"), 2.6f, new(1.02f, .93f, .80f), .4f, 1.2f),
            },
            1 => new[]
            {
                new Schicht(Boden("wiese"), 3.4f, new(.52f, .70f, .50f), .25f),
                new Schicht(Boden("fels_grau"), 7, new(1, .95f, .85f), .5f, 1.3f),
                new Schicht(Boden("waldboden_nadeln"), 3, new(.36f, .48f, .40f), .25f),
                new Schicht(Boden("schotter"), 2.6f, new(1.1f, 1.05f, .95f), .4f, 1.2f),
            },
            _ => new[]
            {
                new Schicht(Schnee, 4.2f, new(1.12f, 1.14f, 1.18f), .45f, .9f, true),
                new Schicht(Boden("fels_grau"), 7, new(.78f, .80f, .84f), .5f, 1.3f),
                new Schicht(Schnee, 2.3f, new(1, 1.03f, 1.08f), .55f, .8f, true),
                new Schicht(Schnee, 3, new(1.06f, 1.08f, 1.13f), .5f, 1, true),
            },
        };

        // ---------- Gelände ----------
        static void Gelaende(Transform e, Landschaft L)
        {
            const int H = 1025, A = 1024;
            float g = Landschaft.KACHEL;
            var boeden = GelaendeSchichten(L.variante).Select((s, i) => Bodenart(s, i)).ToArray();
            var m = Stoffe.Neu("rallye_gelaende", "HDRP/TerrainLit");
            m.SetFloat("_EnableHeightBlend", 1);
            m.SetFloat("_HeightTransition", .25f);
            m.SetFloat("_EnableInstancedPerPixelNormal", 1);
            Stoffe.Fertig(m);

            // Höhen zuerst: Alle Kacheln brauchen denselben Bezug
            var hoehen = new float[L.kacheln][,];
            float W = L.T.pts[0].breite / 2, lo = 1e9f, hi = -1e9f;
            for (int k = 0; k < L.kacheln; k++)
            {
                var h = hoehen[k] = new float[H, H];
                float z0 = L.z0 + k * g;
                Parallel.For(0, H, j =>
                {
                    for (int i = 0; i < H; i++)
                    {
                        float x = L.x0 + i * g / (H - 1), z = z0 + j * g / (H - 1);
                        h[j, i] = L.Hoch(x, z) - (L.T.Abstand(x, z) < W + 1.6f ? Landschaft.SENKE : 0);
                    }
                });
                foreach (float y in h) { lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
            }
            lo -= 1;
            float hoch = hi - lo + 1;

            var gras = L.variante == 2 ? null : GrasArten();
            for (int k = 0; k < L.kacheln; k++)
            {
                var d = new TerrainData { heightmapResolution = H, alphamapResolution = A, baseMapResolution = 1024 };
                d.size = new Vector3(g, hoch, g);
                AssetDatabase.CreateAsset(d, $"{Aus}/Gelaende{k}.asset");
                var h = hoehen[k];
                for (int j = 0; j < H; j++) for (int i = 0; i < H; i++) h[j, i] = (h[j, i] - lo) / hoch;
                d.SetHeights(0, 0, h);
                d.terrainLayers = boeden;
                var a = new float[A, A, 4];
                float z0 = L.z0 + k * g;
                Parallel.For(0, A, j =>
                {
                    for (int i = 0; i < A; i++)
                    {
                        float x = L.x0 + (i + .5f) * g / A, z = z0 + (j + .5f) * g / A;
                        var c = L.Boden(x, z, L.Hoch(x, z), L.Normale(x, z));
                        a[j, i, 0] = c.r; a[j, i, 1] = c.g; a[j, i, 2] = c.b; a[j, i, 3] = c.a;
                    }
                });
                d.SetAlphamaps(0, 0, a);
                if (gras != null) Gras(d, L, z0, gras, a);

                var o = Terrain.CreateTerrainGameObject(d);
                o.name = "Gelände " + (k + 1);
                o.transform.SetParent(e, false);
                o.transform.position = new Vector3(L.x0, lo, z0);
                UnityEngine.Object.DestroyImmediate(o.GetComponent<TerrainCollider>()); // gefahren wird auf Strecke.Hoch
                var t = o.GetComponent<Terrain>();
                t.materialTemplate = m;
                t.heightmapPixelError = 3;
                t.basemapDistance = 500;
                t.detailObjectDistance = 55;
                t.detailObjectDensity = 1;
                t.drawInstanced = true;
                t.allowAutoConnect = true;
                t.groupingID = 17;
                t.shadowCastingMode = ShadowCastingMode.On;
                EditorUtility.SetDirty(d);
            }
            Debug.Log($"RALLYE Gelände: {L.kacheln} Kacheln, {lo:0} bis {hi:0} m");
        }

        static TerrainLayer Bodenart(Schicht s, int i)
        {
            // Die Höhe im blauen Kanal mischt die Schichten; Bilder ohne Höhe bekommen einen festen mittleren Wert
            float tief = s.ohneHoehe ? .5f : 0, hoch = s.ohneHoehe ? .5f : 1;
            var l = new TerrainLayer
            {
                diffuseTexture = s.satz.farbe, normalMapTexture = s.satz.normal, maskMapTexture = s.satz.maske, tileSize = Vector2.one * s.kachel, normalScale = s.normal,
                diffuseRemapMin = Vector4.zero, diffuseRemapMax = s.ton, maskMapRemapMin = new Vector4(0, 0, tief, 0), maskMapRemapMax = new Vector4(0, 1, hoch, s.glatt),
            };
            string p = $"{Aus}/Boden{i}.terrainlayer";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(l, p);
            return l;
        }

        // ---------- Gras am Straßenrand ----------
        static DetailPrototype[] GrasArten()
        {
            var w = Lies("gras_wiese");
            var h = Lies("gras_hoch");
            const string G1 = "grass_medium_01_", G2 = "grass_medium_02_";
            DetailPrototype D(string n, Mesh m, string stoff, float von, float bis) => new()
            {
                prototype = Einfach(n, m, false, Stoffe.Hol(stoff)), usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit,
                minWidth = von, maxWidth = bis, minHeight = von * .85f, maxHeight = bis * 1.1f, noiseSpread = .12f,
                healthyColor = Color.white, dryColor = Color.white, alignToGround = .8f, positionJitter = 1,
            };
            return new[]
            {
                D("rgras_1", Bueschel("rgras_1", w, 1, .42f, (G1 + "tall_a", 2, 1), (G1 + "tiny_a", 5, 1.7f), (G1 + "tiny_f", 5, 1.7f)), "gras_wiese", 1.1f, 1.9f),
                D("rgras_2", Bueschel("rgras_2", w, 2, .42f, (G1 + "tall_c", 2, 1), (G1 + "tiny_a", 4, 1.8f), (G1 + "tiny_e", 6, 1.6f)), "gras_wiese", 1.1f, 1.9f),
                D("rgras_hoch", Bueschel("rgras_hoch", h, 3, .3f, (G2 + "c", 1, 1.3f), (G2 + "a", 1, 1.6f)), "gras_hoch", 1.1f, 2),
            };
        }

        /// Büschel aus einzelnen Halmgruppen: wenige Dreiecke je Quadratmeter, trotzdem dicht
        static Mesh Bueschel(string name, Dictionary<string, MeshFilter> t, int saat, float weite, params (string teil, int zahl, float g)[] was)
        {
            var z = new Zufall(saat);
            var c = new List<CombineInstance>();
            foreach (var (teil, zahl, g) in was)
            {
                if (!t.TryGetValue(teil, out var f)) { Debug.LogError("RALLYE Gras fehlt: " + teil); continue; }
                var m = Back(f, teil, false, still: true);
                for (int i = 0; i < zahl; i++)
                {
                    float w = z.Z(0, 6.28f), r = weite * Mathf.Sqrt(z.Z());
                    var dreh = Quaternion.Euler(z.Z(-9, 9), z.Z(0, 360), z.Z(-9, 9));
                    c.Add(new CombineInstance { mesh = m, transform = Matrix4x4.TRS(new Vector3(Mathf.Cos(w) * r, 0, Mathf.Sin(w) * r), dreh, Vector3.one * g * z.Z(.8f, 1.2f)) });
                }
            }
            var b = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            b.CombineMeshes(c.ToArray(), true, true);
            b.RecalculateBounds();
            return Lege(b);
        }

        static void Gras(TerrainData d, Landschaft L, float z0, DetailPrototype[] arten, float[,,] boden)
        {
            const int A = 1024;
            d.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            d.SetDetailResolution(A, 16);
            d.detailPrototypes = arten;
            var a = arten.Select(_ => new int[A, A]).ToArray();
            float schritt = Landschaft.KACHEL / A, W = L.T.pts[0].breite / 2, dichte = L.variante == 0 ? 1 : .8f;
            int summe = 0;
            for (int j = 0; j < A; j++) for (int i = 0; i < A; i++)
            {
                float x = L.x0 + (i + .5f) * schritt, z = z0 + (j + .5f) * schritt, frei = L.T.Abstand(x, z) - W;
                if (frei < 1.6f || frei > 34) continue; // weiter weg sieht man die Halme nicht mehr
                float offen = Mathf.Clamp01(boden[j, i, 0] + boden[j, i, 2] * .45f) * dichte, p = Bewuchs.Zahl(i, j, 51);
                if (p > offen) continue;
                float hohes = Bewuchs.Rausch(x * .07f, z * .07f, 7);
                int art = hohes > .60f && Bewuchs.Zahl(i, j, 53) < .5f ? 2 : p < offen * .5f ? 0 : 1;
                a[art][j, i] = (art == 2 ? 1 : 2) + (int)(Bewuchs.Zahl(i, j, 52) * 2.99f);
                summe++;
            }
            for (int k = 0; k < arten.Length; k++) d.SetDetailLayer(0, 0, k, a[k]);
            Debug.Log($"RALLYE Gras: {summe} Büschelfelder");
        }

        // ---------- Fahrbahn ----------
        static void Fahrbahn(Transform e, Landschaft L)
        {
            // Unruhe für Spur und Rand; die Verteilung selbst steht in den Eckenfarben
            const int G = 512;
            string p = $"{Aus}/Texturen/bahnmaske_{STAND}.png";
            if (!File.Exists(p))
            {
                var c = new Color32[G * G];
                for (int j = 0; j < G; j++) for (int i = 0; i < G; i++)
                {
                    // Vier Lagen Rauschen mit weichem Übergang am Bildrand, damit es kachelt
                    float r = Kachelrauschen(i, j, G, 12), s = Kachelrauschen(i + 97, j + 31, G, 30);
                    c[j * G + i] = new Color32((byte)(255 * Mathf.Clamp01(.45f + r)), (byte)(255 * Mathf.Clamp01(.55f + s)), 0, 255);
                }
                Schreibe(p, c, G, G, true);
            }
            var maske = Stoffe.Tex(p, linear: true);
            Color Ton(float r, float g, float b) => new(r, g, b);
            var schotter = Boden("schotter");
            var stoff = L.variante switch
            {
                0 => Stoffe.Schichten("fahrbahn", maske,
                    (schotter, 2.6f, Ton(1.08f, .96f, .80f), 0, .45f, 1.4f),
                    (Stoffe.Bib("gelaende", "piste_steinig"), 3.1f, Ton(.80f, .74f, .66f), 0, .6f, 1.1f),
                    (schotter, 1.7f, Ton(.80f, .80f, .62f), 0, .3f, 1.4f)),
                1 => Stoffe.Schichten("fahrbahn", maske,
                    (Stoffe.Bib("stadt", "asphalt_alt"), 3.6f, Ton(1.25f, 1.25f, 1.25f), 0, .55f, 1),
                    (Stoffe.Bib("stadt", "asphalt_neu"), 3.2f, Ton(.95f, .95f, 1), .1f, .75f, .8f),
                    (schotter, 2.6f, Ton(1.1f, 1.05f, .95f), 0, .35f, 1.3f)),
                // In den Spuren blank gefahrenes Eis: bläulich und spiegelnd
                _ => Stoffe.Schichten("fahrbahn", maske,
                    (Schnee, 3, Ton(1.02f, 1.05f, 1.10f), .1f, .6f, .9f),
                    (Schnee, 2.2f, Ton(.50f, .62f, .74f), .80f, .95f, .35f),
                    (Schnee, 4.2f, Ton(1.12f, 1.14f, 1.18f), 0, .4f, 1)),
            };

            var bahn = new GameObject("Fahrbahn").transform;
            bahn.SetParent(e, false);
            int ende = Mathf.FloorToInt(L.T.L) - 1, summe = 0;
            for (int s = 0; s < ende; s += 100)
            {
                var m = Netz("Fahrbahn " + s, L.Fahrbahn(s, Mathf.Min(s + 100, ende)));
                m.RecalculateNormals();
                m.RecalculateTangents();
                Ding(m.name, bahn, Lege(m), stoff).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                summe += m.triangles.Length / 3;
            }
            Debug.Log($"RALLYE Fahrbahn: {summe} Dreiecke");
        }

        static float Kachelrauschen(int i, int j, int g, float zahl)
        {
            float u = (i % g) / (float)g, v = (j % g) / (float)g;
            float R(float a, float b) => Mathf.PerlinNoise(a * zahl + 40, b * zahl + 40);
            float oben = Mathf.Lerp(R(u, v), R(u - 1, v), u), unten = Mathf.Lerp(R(u, v - 1), R(u - 1, v - 1), u);
            return Mathf.Lerp(oben, unten, v);
        }

        static Mesh Netz(string name, Flaeche f)
        {
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(f.v);
            m.SetUVs(0, f.uv);
            m.SetUVs(1, f.uv1);
            m.SetColors(f.farbe);
            m.SetTriangles(f.t, 0);
            m.RecalculateBounds();
            return m;
        }

        // ---------- Ferne ----------
        /// Berge bis 3,4 km: 16 grobe Netze, die feinen Formen stecken in Farb- und Normalenbild. Der Dunst der Luft ist mit eingerechnet,
        /// weil der Nebel der Stimmung nur tief im Tal liegt. dunst = Leuchtdichte des Himmels am Horizont in nits
        static void Ferne(Transform e, Landschaft L)
        {
            const int B = 2048, TEILE = 4;
            int v = L.variante;
            var dunst = v switch { 0 => new Color(2050, 2200, 2530), 1 => new Color(3400, 3560, 4300), _ => new Color(4030, 4580, 5290) };
            float luft = v switch { 0 => 1900, 1 => 5200, _ => 6000 };
            string p = $"{Aus}/Texturen/ferne_", farbe = $"{p}farbe_{STAND}.png", normal = $"{p}normal_{STAND}.png", glut = $"{p}dunst_{STAND}.png";
            if (!File.Exists(farbe) || !File.Exists(normal) || !File.Exists(glut))
            {
                float gx = L.FernB / B, gz = L.FernL / B;
                var h = new float[(B + 1) * (B + 1)];
                Parallel.For(0, B + 1, j => { for (int i = 0; i <= B; i++) h[j * (B + 1) + i] = L.Hoch(L.FernX0 + i * gx, L.FernZ0 + j * gz); });
                var cf = new Color32[B * B];
                var cn = new Color32[B * B];
                var cd = new Color32[B * B];
                Parallel.For(0, B, j =>
                {
                    for (int i = 0; i < B; i++)
                    {
                        int k = j * (B + 1) + i, q = j * B + i;
                        float x = L.FernX0 + i * gx, z = L.FernZ0 + j * gz;
                        var n = new Vector3((h[k] - h[k + 1]) / gx, 1, (h[k] - h[k + B + 1]) / gz).normalized;
                        // Abstand zum nächsten Stück Strecke, höher oben ist die Luft klarer
                        float dx = Mathf.Max(0, Mathf.Abs(x - L.T.Feld.center.x) - L.T.Feld.width / 2 + 150), dz = Mathf.Max(0,
                            Mathf.Abs(z - L.T.Feld.center.y) - L.T.Feld.height / 2 + 150);
                        float weit = Mathf.Sqrt(dx * dx + dz * dz), klar = Mathf.Exp(-weit / luft * Mathf.Lerp(1.15f, .6f, Mathf.Clamp01(h[k] / 700)));
                        var c = L.Fernfarbe(x, z, h[k], n) * klar;
                        cf[q] = new Color(Mathf.LinearToGammaSpace(c.r), Mathf.LinearToGammaSpace(c.g), Mathf.LinearToGammaSpace(c.b), 1);
                        cn[q] = new Color(n.x * .5f + .5f, n.z * .5f + .5f, n.y * .5f + .5f, 1);
                        byte g = (byte)(255 * (1 - klar));
                        cd[q] = new Color32(g, g, g, 255);
                    }
                });
                Schreibe(farbe, cf, B, B, false);
                Schreibe(normal, cn, B, B, true);
                Schreibe(glut, cd, B, B, true);
            }
            var satz = new Stoffe.Satz { farbe = Stoffe.Tex(farbe, klemmen: true), normal = Stoffe.Tex(normal, normal: true, klemmen: true) };
            var stoff = Stoffe.Lit("ferne", satz, 1, Color.white, 0, v == 2 ? .28f : .08f, 1, x =>
            {
                x.SetFloat("_Metallic", 0);
                x.SetFloat("_ReceivesSSR", 0);
                Stoffe.Leuchtet(x, dunst, 1, Stoffe.Tex(glut, linear: true, klemmen: true));
            });

            var eltern = new GameObject("Ferne").transform;
            eltern.SetParent(e, false);
            int summe = 0;
            for (int i = 0; i < TEILE; i++) for (int j = 0; j < TEILE; j++)
            {
                var f = L.Ferne(i, j, TEILE);
                if (f.t.Count == 0) continue;
                var m = Netz($"Ferne {i}{j}", f);
                // Alle Normalen zeigen nach oben: Dadurch ist das Normalenbild einfach das Gelände von oben gesehen
                m.SetNormals(f.v.Select(_ => Vector3.up).ToArray());
                m.SetTangents(f.v.Select(_ => new Vector4(1, 0, 0, -1)).ToArray());
                var r = Ding(m.name, eltern, Lege(m), stoff).GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                summe += f.t.Count / 3;
            }
            Debug.Log($"RALLYE Ferne: {summe} Dreiecke");
        }

        // ---------- Licht ----------
        static void Licht(Transform e, int v)
        {
            string H(string n) => $"{ORDNER}/CC0/himmel/{n}.hdr";
            Stimmung.Baue(e, Aus, v switch
            {
                // Früher Morgen: tiefe warme Sonne, Nebel liegt unter der Straße im Tal
                0 => new()
                {
                    sonne = new(20, -112, 0), farbe = new(1, .82f, .62f), lux = 45000, himmel = 5000, sicht = 420, nebelboden = -75, nebelhoehe = 60, bild = H("morgen"),
                    waerme = 5, schatten = 190, belichtung = 1.05f, hell = new(9, 13.6f), dunst = new(1, .95f, .88f), dunstlicht = new(1, .92f, .82f),
                },
                // Klarer Mittag am Fels: hartes Licht, tiefblauer Himmel
                1 => new()
                {
                    sonne = new(46, -120, 0), farbe = new(1, .95f, .87f), lux = 85000, himmel = 14000, sicht = 5000, nebelboden = -20, nebelhoehe = 300, bild = H("mittag"),
                    waerme = 3, schatten = 190, belichtung = 1.0f, hell = new(10, 14.6f), dunst = Color.white, dunstlicht = Color.white,
                },
                // Gipfel im Schnee: flache klare Sonne, lange blaue Schatten
                _ => new()
                {
                    sonne = new(18.5f, 120, 0), farbe = new(1, .90f, .77f), lux = 70000, himmel = 8500, sicht = 3500, nebelboden = -40, nebelhoehe = 160, bild = H("klar"),
                    waerme = -3, schatten = 190, belichtung = 1.5f, hell = new(10, 15), dunst = Color.white, dunstlicht = new(.95f, .97f, 1),
                },
            });
        }
    }
}
