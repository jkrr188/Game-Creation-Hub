using System.Collections.Generic;
using System.IO;
using System.Linq;
using Figur;
using UnityEditor;
using UnityEngine;

namespace Figuren
{
    /// Baut die Daten für Publikum.cs aus Basis/Figuren/Modelle/Zivil: Stoffe, Nahstufe mit Haut und alle Haltungen als feste Netze.
    /// Jedes Spiel mit Zuschauern ruft PublikumBau.Baue() auf; steht schon alles, kommt nur die fertige Datei zurück
    public static class PublikumBau
    {
        /// Hochzählen, wenn sich hier oder in Posen.cs etwas ändert, das in den Netzen steckt
        const int FASSUNG = 2;
        const string QUELLE = "Assets/Basis/Figuren/Modelle/Zivil/", AUS = "Assets/Erzeugt/Publikum", DATEN = AUS + "/Publikum.asset";
        static readonly string[] LEUTE = { "jacke", "rucksack", "karo", "regen", "hoodie", "grau", "shirt", "muetze" };
        /// Platz der Haare im Blatt (HAAR in Basis/Figuren/Modellbau~/zivil.py): x, y von oben, Kante, Blattgröße
        const float HX = 0, HY = 804, HG = 220, BLATT = 1024;

        [MenuItem("Hub/Publikum neu bauen")]
        static void Neu() { AssetDatabase.DeleteAsset(DATEN); Baue(); }

        public static PublikumDaten Baue()
        {
            string stand = FASSUNG + "|" + string.Join("|", LEUTE.Select(n => n + new FileInfo(QUELLE + n + ".glb").Length));
            var da = AssetDatabase.LoadAssetAtPath<PublikumDaten>(DATEN);
            if (da && da.stand == stand && Heil(da)) return da;

            // Stoffe gehören gerade dem Spiel, das baut: Ziel umstellen und danach zurückgeben
            string vorher = Stoffe.Aus;
            Stoffe.Aus = AUS;
            try
            {
                foreach (var o in new[] { "Texturen", "Materialien" }) Directory.CreateDirectory($"{AUS}/{o}");
                AssetDatabase.Refresh();
                AssetDatabase.DeleteAsset(DATEN);
                AssetDatabase.DeleteAsset(AUS + "/Netze.asset");
                var lager = ScriptableObject.CreateInstance<NetzLager>();
                AssetDatabase.CreateAsset(lager, AUS + "/Netze.asset");
                var d = ScriptableObject.CreateInstance<PublikumDaten>();
                d.typen = LEUTE.Select(n => Einer(n, lager)).ToArray();
                d.dinge = Dinge();
                d.handy = Lege(Handy(), lager);
                d.fahne = Enumerable.Range(0, 6).Select(i => Lege(Fahne(i / 6f, i), lager)).ToArray();
                d.stand = stand;
                AssetDatabase.CreateAsset(d, DATEN);
                EditorUtility.SetDirty(lager);
                AssetDatabase.SaveAssets();
                Debug.Log($"PUBLIKUM gebaut: {LEUTE.Length} Leute, je {Posen.GESAMT} Haltungen, Dreiecke {string.Join(" ", d.typen.Select(t => $"{Zahl(t.nah)}/{Zahl(t.mittel[0])}/{Zahl(t.fern[0])}"))}");
                return d;
            }
            finally { Stoffe.Aus = vorher; }
        }

        static bool Heil(PublikumDaten d) => d.dinge && d.handy && d.typen.Length == LEUTE.Length && d.typen.All(t => t.nah && t.haar && t.stoff.All(s => s) && t.mittel.Length == Posen.GESAMT && t.mittel.All(m => m));
        static long Zahl(Mesh m) { long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return n; }
        static Mesh Lege(Mesh m, NetzLager l) { AssetDatabase.AddObjectToAsset(m, l); return m; }

        // ---------- Eine Figur ----------
        static PublikumDaten.Typ Einer(string name, NetzLager lager)
        {
            var q = Glb.Haut(QUELLE + name + ".glb");
            var masse = new Masse();
            for (int i = 0; i < Masse.N; i++)
            {
                string n = ((K)i).ToString();
                int e = Masse.ELTERN[i];
                masse.ab[i] = q.Hol(char.ToLower(n[0]) + n.Substring(1)).ort;
                masse.ort[i] = masse.ab[i] + (e < 0 ? Vector3.zero : masse.ort[e]);
            }
            masse.griffL = q.Hol("griffL").ort;
            masse.griffR = q.Hol("griffR").ort;
            masse.augen = q.Hol("augen").ort;

            var t = new PublikumDaten.Typ { name = name, masse = masse, stoff = Enumerable.Range(0, 3).Select(i => Stoff(name, i)).ToArray(), haar = Haar(name) };
            t.nah = q.netze[0];
            t.nah.name = "publikum " + name + " nah";
            t.nah.bounds = new Bounds(new Vector3(0, .9f, 0), new Vector3(2.4f, 3, 2.4f));
            if (t.nah.subMeshCount != 2 || q.mats[0][0] != "koerper") Debug.LogError($"PUBLIKUM {name}: Nahstufe hat {t.nah.subMeshCount} Teilnetze ({string.Join(", ", q.mats[0])}), erwartet Körper und Haare");
            Lege(t.nah, lager);
            var ecken = t.nah.vertices;
            var gewicht = t.nah.boneWeights;
            for (int i = 0; i < ecken.Length; i++) PosenMass.Miss(masse, ecken[i], gewicht[i].boneIndex0, ref t.umfang);

            t.mittel = new Mesh[Posen.GESAMT];
            t.fern = new Mesh[Posen.GESAMT];
            t.ding = new Matrix4x4[Posen.GESAMT];
            var P = new Vector3[Masse.N];
            var W = new Quaternion[Masse.N];
            var mittel = new Vorlage(q.netze[1]);
            var fern = new Vorlage(q.netze[2]);
            foreach (Satz s in System.Enum.GetValues(typeof(Satz))) for (int bild = 0; bild < Posen.BILDER[(int)s]; bild++)
            {
                int nr = Posen.ANFANG[(int)s] + bild;
                float p = Posen.Anteil(s, bild);
                Posen.Rechne(masse, Posen.Hole(masse, t.umfang, s, p), P, W);
                Posen.Ding(masse, s, p, P, W, out var ort, out var dreh);
                t.ding[nr] = Matrix4x4.TRS(ort, dreh, Vector3.one);
                t.mittel[nr] = Lege(mittel.Backe(masse, P, W, $"publikum {name} {s} {bild}"), lager);
                // Schleifen laufen in der Ferne mit jedem zweiten Bild: weniger Zeichenaufrufe
                t.fern[nr] = Posen.Schleife(s) && bild % 2 == 1 ? t.fern[nr - 1] : Lege(fern.Backe(masse, P, W, $"publikum {name} {s} {bild} fern"), lager);
            }
            return t;
        }

        /// Netz einer Fernstufe mit Gewichten; Backe gibt es in einer festen Haltung aus, alles als ein Teilnetz
        class Vorlage
        {
            readonly Vector3[] v, n;
            readonly Vector4[] t;
            readonly Vector2[] u;
            readonly BoneWeight[] w;
            readonly int[] dreiecke;

            public Vorlage(Mesh m)
            {
                v = m.vertices; n = m.normals; t = m.tangents; u = m.uv; w = m.boneWeights;
                dreiecke = Enumerable.Range(0, m.subMeshCount).SelectMany(i => m.GetTriangles(i)).ToArray();
            }

            public Mesh Backe(Masse m, Vector3[] P, Quaternion[] W, string name)
            {
                var ort = new Vector3[v.Length];
                var nor = new Vector3[v.Length];
                var tan = new Vector4[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 o = default, q = default, a = default;
                    void Dazu(int k, float g)
                    {
                        if (g <= 0) return;
                        o += (P[k] + W[k] * (v[i] - m.ort[k])) * g;
                        q += W[k] * n[i] * g;
                        a += W[k] * (Vector3)t[i] * g;
                    }
                    Dazu(w[i].boneIndex0, w[i].weight0);
                    Dazu(w[i].boneIndex1, w[i].weight1);
                    Dazu(w[i].boneIndex2, w[i].weight2);
                    Dazu(w[i].boneIndex3, w[i].weight3);
                    ort[i] = o;
                    nor[i] = q.normalized;
                    a = a.normalized;
                    tan[i] = new Vector4(a.x, a.y, a.z, t[i].w);
                }
                var r = new Mesh { name = name };
                r.SetVertices(ort);
                r.SetNormals(nor);
                r.SetTangents(tan);
                r.SetUVs(0, u);
                r.SetTriangles(dreiecke, 0);
                r.RecalculateBounds();
                return r;
            }
        }

        // ---------- Stoffe ----------
        static Material Stoff(string name, int fassung)
        {
            string q = QUELLE + name + "_";
            var s = new Stoffe.Satz { farbe = Stoffe.Tex(q + "farbe" + (fassung == 0 ? "" : fassung.ToString()) + ".jpg", klemmen: true, max: 1024, strom: false), normal = Stoffe.Tex(q + "normal.jpg", normal: true, klemmen: true, max: 1024, strom: false) };
            // Quelle: R Schatten, G Rauheit, B Metall. HDRP: R Metall, G Schatten, A Glätte
            string maske = $"{AUS}/Texturen/{name}_maske.png";
            if (File.Exists(maske) && File.GetLastWriteTimeUtc(q + "orm.jpg") > File.GetLastWriteTimeUtc(maske)) File.Delete(maske);
            s.maske = Stoffe.Maske(name, maske, () =>
            {
                var p = Stoffe.Pixel(q + "orm.jpg", out int w, out int h);
                for (int i = 0; i < p.Length; i++) p[i] = new Color32(p[i].b, p[i].r, 0, (byte)(255 - p[i].g));
                return (p, w, h);
            });
            return Stoffe.Lit($"publikum_{name}_{fassung}", s, 1);
        }

        /// Haare der Nahstufe: ausgeschnittene Karten. Ihre UV zeigen auf den Haarplatz im Blatt, das eigene Bild füllt genau diesen Platz
        static Material Haar(string name)
        {
            var s = new Stoffe.Satz { farbe = Stoffe.TexBlatt(QUELLE + name + "_haar.png") };
            var m = Stoffe.Blatt("publikum_haar_" + name, s, Color.white, .16f);
            float k = BLATT / HG;
            m.SetTextureScale("_BaseColorMap", new Vector2(k, k));
            // v zählt in Unity von unten
            m.SetTextureOffset("_BaseColorMap", new Vector2(-HX / HG, -(BLATT - HY - HG) / HG));
            Stoffe.Fertig(m);
            return m;
        }

        /// Ein kleines Bild für Handy und Fahnen: 4 × 1 Felder (Schwarz, Holz, Karo, Streifen)
        static Material Dinge()
        {
            string pfad = AUS + "/Texturen/dinge.png";
            const int N = 256, F = N / 4;
            var p = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                int feld = x / F, a = x % F, b = y % 64;
                p[y * N + x] = feld switch
                {
                    0 => new Color32(18, 19, 22, 255),
                    1 => new Color32(196, 172, 128, 255),
                    2 => (a / 11 + y / 22) % 2 == 0 ? new Color32(232, 230, 222, 255) : new Color32(24, 24, 28, 255),
                    _ => y < 88 ? new Color32(196, 44, 34, 255) : y < 168 ? new Color32(236, 232, 220, 255) : new Color32(222, 158, 30, 255)
                };
            }
            var t = new Texture2D(N, N, TextureFormat.RGB24, false);
            t.SetPixels32(p);
            File.WriteAllBytes(pfad, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(pfad);
            return Stoffe.Lit("publikum_dinge", new Stoffe.Satz { farbe = Stoffe.Tex(pfad, klemmen: true, max: 256, strom: false) }, 1, Color.white, 0, .3f, 1, x => { x.SetFloat("_Metallic", 0); x.SetFloat("_DoubleSidedEnable", 1); });
        }

        // ---------- Dinge ----------
        static Vector2 Feld(int f, float u, float v) => new((f + .06f + .88f * u) / 4, .03f + .94f * v);

        static Mesh Handy()
        {
            var v = new List<Vector3>();
            var u = new List<Vector2>();
            var d = new List<int>();
            Kasten(v, u, d, new Vector3(0, 0, 0), new Vector3(.0375f, .0775f, .0045f), 0);
            return Fertig("publikum handy", v, u, d);
        }

        /// Stange von −30 cm bis 1,20 m über der Hand, Tuch 90 × 60 cm. Es weht nach links, an der Stange bleibt es fest
        static Mesh Fahne(float p, int nr)
        {
            var v = new List<Vector3>();
            var u = new List<Vector2>();
            var d = new List<int>();
            Kasten(v, u, d, new Vector3(0, .45f, 0), new Vector3(.010f, .75f, .010f), 1);
            const int A = 10, B = 3;
            int o = v.Count;
            for (int j = 0; j <= B; j++) for (int i = 0; i <= A; i++)
            {
                float a = i / (float)A, b = j / (float)B, w = Mathf.Sin((a * 1.35f - p + b * .12f) * 2 * Mathf.PI);
                v.Add(new Vector3(-.012f - a * .86f, .585f + b * .60f - a * a * .07f + w * a * .018f, w * a * .10f));
                u.Add(Feld(2, a, b));
            }
            for (int j = 0; j < B; j++) for (int i = 0; i < A; i++)
            {
                int q = o + j * (A + 1) + i;
                d.AddRange(new[] { q, q + 1, q + A + 1, q + 1, q + A + 2, q + A + 1 });
            }
            return Fertig("publikum fahne " + nr, v, u, d);
        }

        static void Kasten(List<Vector3> v, List<Vector2> u, List<int> d, Vector3 m, Vector3 h, int feld)
        {
            foreach (var n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                var a = Mathf.Abs(n.y) > .5f ? Vector3.right : Vector3.up;
                var b = Vector3.Cross(n, a);
                int o = v.Count;
                foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                {
                    v.Add(m + Vector3.Scale(n + a * x + b * y, h));
                    u.Add(Feld(feld, (x + 1) * .5f, (y + 1) * .5f));
                }
                // Vorderseite in Unity im Uhrzeigersinn
                d.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
            }
        }

        static Mesh Fertig(string name, List<Vector3> v, List<Vector2> u, List<int> d)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetUVs(0, u);
            m.SetTriangles(d, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }
}
