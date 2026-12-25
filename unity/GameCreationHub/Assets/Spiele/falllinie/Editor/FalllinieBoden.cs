using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Falllinie
{
    /// Alles, was der Fahrer dicht vor dem Rad sieht: Bodenschichten, Reifenspuren, ausgefahrene Kehren, Nadeln und Laub am Weg.
    /// Bilder dazu: unity/werkzeuge/falllinie-boden.py. Aufruf nur aus FalllinieBild
    public static class FalllinieBoden
    {
        const string TEXTUREN = FalllinieBild.Spiel + "/Texturen/", REP = "Assets/Basis/Repertoire/Eigen/";
        /// Seitenlänge der Bilder wegspur und kehre in Metern (512 Bildpunkte je Meter)
        const float BILD = 4;
        /// Länge der Stücke mit Kleinkram. Kürzer als die Wegstücke, damit sie in der Ferne früh wegfallen
        public const float KLEIN = FalllinieWeg.STUECK / 3;

        // ---------- Bodenschichten ----------
        /// kachel = Meter je Bild. Verschiedene, nicht teilbare Maße: So wiederholt sich die Mischung erst nach vielen Metern
        struct Lage { public string id; public Stoffe.Satz satz; public float kachel, glatt, relief; public Vector3 ton; }

        static Lage[] Lagen() => new[]
        {
            new Lage { id = "moos", satz = Stoffe.Boden(FalllinieBild.Spiel + "/CC0", "waldmoos"), kachel = 2.6f, ton = new(.50f, .70f, .48f), glatt = .25f, relief = 1.3f },
            new Lage { id = "nadeln", satz = MotocrossNatur.Boden("waldboden_nadeln"), kachel = 2.1f, ton = new(.52f, .44f, .34f), glatt = .22f, relief = 1.5f },
            new Lage { id = "lehm_locker", satz = MotocrossNatur.Boden("lehm_locker"), kachel = 1.7f, ton = new(.64f, .56f, .49f), glatt = .28f, relief = 1.5f },
            // Der Scan ist schon dunkel, die alte Fahrspur machte ihn noch dunkler (zusammen 3 % Rückstrahlung). Jetzt knapp 6 %, wie feuchter Waldboden
            new Lage { id = "lehm_fest", satz = MotocrossNatur.Boden("lehm_fest"), kachel = 2.3f, ton = new(1.02f, .98f, .96f), glatt = .34f, relief = 1.5f },
        };

        public static TerrainLayer[] Schichten(string aus) => Lagen().Select(l =>
        {
            string pfad = $"{aus}/{l.id}.terrainlayer";
            AssetDatabase.DeleteAsset(pfad);
            var t = new TerrainLayer
            {
                diffuseTexture = l.satz.farbe, normalMapTexture = l.satz.normal, maskMapTexture = l.satz.maske,
                tileSize = new Vector2(l.kachel, l.kachel), normalScale = l.relief,
                diffuseRemapMin = Vector4.zero, diffuseRemapMax = new Vector4(l.ton.x, l.ton.y, l.ton.z, 1),
                maskMapRemapMin = Vector4.zero, maskMapRemapMax = new Vector4(0, 1, 1, l.glatt),
            };
            AssetDatabase.CreateAsset(t, pfad);
            if (l.satz.farbe) Debug.Log($"FALLLINIE Boden {l.id}: {l.satz.farbe.width / l.kachel:0} Bildpunkte je Meter");
            return t;
        }).ToArray();

        // ---------- Aufkleber ----------
        public static void Material()
        {
            var warm = new Color(1, .95f, .86f); // wie der Lehm darunter, sonst wirken die Spuren grau
            Aufkleber("wegspur", TEXTUREN + "wegspur_farbe.png", TEXTUREN + "wegspur_normal.jpg", .28f, 0, warm);
            Aufkleber("kehre", TEXTUREN + "kehre_farbe.png", TEXTUREN + "kehre_normal.jpg", .24f, 1, warm);
            Aufkleber("nadelstreu", TEXTUREN + "nadelstreu_farbe.png", TEXTUREN + "nadelstreu_normal.jpg", .22f, 2);
            Aufkleber("laubstreu", Kopie("laub_01", "color"), Kopie("laub_01", "normal"), .32f, 3, new Color(.86f, .74f, .62f));
            Stoffe.Lit("zapfen", Stoffe.Modell("Assets/Spiele/motocross/Material/Modelle/fichten/textures/fichte_rinde"), .4f, new Color(.80f, .56f, .40f), 0, .3f, 1.6f, x => x.SetFloat("_Metallic", 0));
        }

        /// Dateien des Repertoires nur kopieren: Dort gelten eigene Einstellungen für den Import
        static string Kopie(string id, string art)
        {
            string quelle = $"{REP}{id}/{id}_{art}.png", ziel = $"{FalllinieBild.Aus}/Texturen/{id}_{art}.png";
            if (File.Exists(ziel)) return ziel;
            File.Copy(quelle, ziel);
            AssetDatabase.ImportAsset(ziel);
            return ziel;
        }

        static void Aufkleber(string name, string farbe, string normal, float glatt, int reihe, Color? ton = null)
        {
            var x = Stoffe.Decal(name, Stoffe.Tex(farbe), Stoffe.Tex(normal, normal: true), ton ?? Color.white, glatt);
            // Die Deckung im Farbbild gilt auch für Relief und Glätte: Wo sie dünn ist, bleibt der scharfe Boden darunter stehen
            x.SetFloat("_MaskBlendSrc", 0);
            x.SetFloat("_NormalBlendSrc", 0);
            x.SetFloat("_DecalMeshBiasType", 1);
            x.SetFloat("_DecalMeshViewBias", .10f);
            x.SetFloat("_DrawOrder", reihe);
            Stoffe.Fertig(x);
        }

        class Netzbau
        {
            readonly List<Vector3> v = new();
            readonly List<Vector2> u = new();
            readonly List<int> t = new();
            public bool Leer => t.Count == 0;
            public int Ecke(Vector3 ort, float x, float y) { v.Add(ort); u.Add(new Vector2(x, y)); return v.Count - 1; }
            /// a, b = nahe Reihe von links nach rechts, c, d = die nächste Reihe
            public void Feld(int a, int b, int c, int d) => t.AddRange(new[] { a, c, b, b, c, d });
            public Mesh Netz(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v);
                m.SetUVs(0, u);
                m.SetTriangles(t, 0);
                m.RecalculateNormals();
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }
        }

        /// Die Spuren pendeln langsam hin und her: So sieht man nicht, dass sich das Bild alle 4 m wiederholt
        static float Pendeln(float s, float weit) => (Strecke.Rausch(s * .11f, 5, 46) - .5f) * weit;

        static bool AufHolz(Strecke T, float s) => T.Bei(s, 1) is { art: "northshore" } h && s < h.Kante;

        /// Reifenspuren auf dem ganzen Weg, je 70 m ein Netz. u läuft mit dem Weg, v von links nach rechts
        public static void Spur(Transform welt, Strecke T, System.Action<string, Transform, Mesh, string> ding)
        {
            const int Q = 10, JE = 140;
            var g = new GameObject("Spur").transform;
            g.SetParent(welt, false);
            for (int von = 0; von < T.N - 1; von += JE)
            {
                int n = Mathf.Min(JE, T.N - 1 - von);
                var b = new Netzbau();
                for (int i = 0; i <= n; i++)
                    for (int k = 0; k <= Q; k++)
                    {
                        float s = T.pts[von + i].s, q = (k / (float)Q - .5f) * BILD + Pendeln(s, .7f);
                        int c = b.Ecke(T.Ort(s, q, out _) + Vector3.up * .035f, s / BILD, k / (float)Q);
                        if (i < n && k < Q && !AufHolz(T, s)) b.Feld(c, c + 1, c + Q + 1, c + Q + 2);
                    }
                if (!b.Leer) ding("Spur " + von / JE, g, b.Netz("Spur " + von / JE), "wegspur");
            }
        }

        /// Kurven als (Anfang, Ende, Vorzeichen, stärkste Krümmung)
        public static List<(float von, float bis, int seite, float k)> Kurven(Strecke T, float ab)
        {
            var o = new List<(float, float, int, float)>();
            for (int i = 0; i < T.N; i++)
            {
                if (Mathf.Abs(T.pts[i].k) < ab) continue;
                int a = i, seite = T.pts[i].k > 0 ? 1 : -1;
                float k = 0;
                while (i < T.N && Mathf.Abs(T.pts[i].k) >= ab && T.pts[i].k * seite > 0) k = Mathf.Max(k, Mathf.Abs(T.pts[i++].k));
                o.Add((T.pts[a].s, T.pts[i - 1].s, seite, k));
            }
            return o;
        }

        /// Rinnen, Bremswellen und loser Dreck in den Kurven. Die Bildkante v = 1 liegt außen.
        /// Zu beiden Enden läuft das Netz schmal zu: Die Rinnen fädeln in die Fahrspur ein, ohne Kante
        public static void Kehren(Transform welt, Strecke T, System.Action<string, Transform, Mesh, string> ding)
        {
            const int Q = 12;
            const float EIN = 5, AUS = 3.5f;
            var g = new GameObject("Kehren").transform;
            g.SetParent(welt, false);
            int nr = 0;
            foreach (var (von, bis, seite, _) in Kurven(T, .030f))
            {
                float a = Mathf.Max(1, von - EIN), e = Mathf.Min(T.L - 1, bis + AUS);
                int n = Mathf.CeilToInt((e - a) / Strecke.DS);
                if (bis - von < 4) continue;
                var b = new Netzbau();
                for (int i = 0; i <= n; i++)
                {
                    float s = Mathf.Lerp(a, e, i / (float)n);
                    float breit = Mathf.Lerp(.06f, 1, Wald.Weich(a, a + EIN + 2, s) * Wald.Weich(e, e - AUS - 2, s));
                    for (int k = 0; k <= Q; k++)
                    {
                        float q = (k / (float)Q - .5f) * BILD * breit + Pendeln(s, .45f);
                        // Rechtskurve (seite 1): außen ist links, dort muss v = 1 liegen
                        int c = b.Ecke(T.Ort(s, q, out _) + Vector3.up * .045f, s / BILD, seite > 0 ? 1 - k / (float)Q : k / (float)Q);
                        if (i < n && k < Q && !AufHolz(T, s)) b.Feld(c, c + 1, c + Q + 1, c + Q + 2);
                    }
                }
                if (!b.Leer) ding("Kehre " + ++nr, g, b.Netz("Kehre " + nr), "kehre");
            }
        }

        /// Flache Flecken mit Nadeln und Laub: am Rand dicht, auf dem Weg wenige
        public static IEnumerable<(string stoff, int nr, Mesh netz)> Streu(Strecke T)
        {
            var z = new Zufall(81);
            var bau = new Dictionary<(string, int), Netzbau>();
            void Fleck(string stoff, float s, float quer, float gross)
            {
                const int F = 4;
                var schluessel = (stoff, Mathf.FloorToInt(s / KLEIN));
                if (!bau.TryGetValue(schluessel, out var b)) bau[schluessel] = b = new Netzbau();
                var m = T.Ort(s, quer, out _);
                float w = z.Z(0, 6.28f), si = Mathf.Sin(w) * gross, co = Mathf.Cos(w) * gross;
                for (int j = 0; j <= F; j++)
                    for (int i = 0; i <= F; i++)
                    {
                        float x = i / (float)F - .5f, y = j / (float)F - .5f, wx = m.x + x * co + y * si, wz = m.z - x * si + y * co;
                        int c = b.Ecke(new Vector3(wx, T.Hoch(wx, wz) + .04f, wz), x + .5f, y + .5f);
                        if (i < F && j < F) b.Feld(c, c + 1, c + F + 1, c + F + 2);
                    }
            }
            for (float s = 2; s < T.L - 3; s += .95f)
            {
                if (T.Bei(s, 2, 2) is { art: "northshore" }) continue;
                float halb = T.pts[T.Index(s)].breite / 2;
                int seite = z.Ja(.5f) ? 1 : -1;
                float quer = seite * (halb + z.Z(-.55f, 1.5f));
                if (z.Ja(.12f)) quer = z.Z(-halb, halb) * .6f;
                Fleck(z.Ja(.24f) ? "laubstreu" : "nadelstreu", s, quer, z.Z(1.1f, 1.7f));
            }
            return bau.Where(q => !q.Value.Leer).OrderBy(q => q.Key.Item1, System.StringComparer.Ordinal).ThenBy(q => q.Key.Item2)
                .Select(q => (q.Key.Item1, q.Key.Item2, q.Value.Netz($"{q.Key.Item1} {q.Key.Item2}")));
        }

        /// Blendet Kleinkram ab dieser Entfernung aus (Blickwinkel 60°, mit weiterem Winkel etwas früher)
        public static void NurNah(GameObject o, float meter)
        {
            var g = o.AddComponent<LODGroup>();
            var r = new Renderer[] { o.GetComponent<MeshRenderer>() };
            g.SetLODs(new[] { new LOD(.5f, r) });
            g.RecalculateBounds();
            float hoehe = g.size * 1.5f / (2 * meter * Mathf.Tan(30 * Mathf.Deg2Rad)); // 1,5 = QualitySettings.lodBias aus Stimmung.Pipeline
            g.SetLODs(new[] { new LOD(Mathf.Clamp(hoehe, .01f, .98f), r) });
        }

        // ---------- Licht in den engen Kehren ----------
        /// In den engen Kehren liegt der Weg im Baumschatten. Dort zählt das Himmelslicht mehr: ein Kasten je Kehre, der weich einblendet,
        /// sobald die Kamera hineinfährt. Sonne, Sonnenflecken und Himmel bleiben, wie sie sind, und es kostet keine Rechenzeit
        public static void Himmelslicht(Transform welt, Strecke T, string aus, float grund)
        {
            const float MEHR = 1.45f, WEICH = 9;
            string pfad = aus + "/Kehrenlicht.asset";
            AssetDatabase.DeleteAsset(pfad);
            var profil = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profil, pfad);
            var licht = profil.Add<IndirectLightingController>(true);
            licht.name = nameof(IndirectLightingController);
            foreach (var p in licht.parameters) p.overrideState = false;
            licht.indirectDiffuseLightingMultiplier.Override(grund * MEHR);
            AssetDatabase.AddObjectToAsset(licht, profil);
            EditorUtility.SetDirty(profil);

            var g = new GameObject("Kehrenlicht").transform;
            g.SetParent(welt, false);
            int zahl = 0;
            foreach (var (von, bis, _, _) in Kurven(T, .060f))
            {
                var b = new Bounds(T.Ort(von, 0, out _), Vector3.zero);
                for (float s = von; s <= bis; s += 1) b.Encapsulate(T.Ort(s, 0, out _));
                b.Expand(new Vector3(5, 10, 5));
                var o = new GameObject("Kehre " + ++zahl);
                o.transform.SetParent(g, false);
                o.transform.position = b.center;
                var k = o.AddComponent<BoxCollider>();
                k.isTrigger = true;
                k.size = b.size;
                var v = o.AddComponent<Volume>();
                v.isGlobal = false;
                v.blendDistance = WEICH;
                v.priority = 2; // über der Stimmung (1), unter der Linse (10)
                v.sharedProfile = profil;
            }
            Debug.Log($"FALLLINIE Kehrenlicht: {zahl} Kehren");
        }
    }
}
