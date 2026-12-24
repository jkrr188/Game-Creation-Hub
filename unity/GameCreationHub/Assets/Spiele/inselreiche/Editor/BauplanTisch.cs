using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Spiele.Inselreiche
{
    /// <summary>Holztisch, Seekarte, Messingring und alles, was darum herum liegt.</summary>
    public static partial class Bauplan
    {
        const float KarteBreit = 22f, KarteTief = 17f;

        static void Tisch()
        {
            Transform gruppe = Bau.Gruppe("Tisch");
            // Um 90 Grad gedreht, damit die Bretter der Länge nach (Ost-West) laufen.
            Bau.Quader("Tischplatte", new Vector3(0f, Mass.Tisch - 1.3f, 0f), new Vector3(24f, 1.3f, 34f), holzTisch, 90f, 0.3f, gruppe);
            Bau.Quader("Zarge", new Vector3(0f, Mass.Tisch - 2.7f, 0f), new Vector3(20f, 1.4f, 30f), holzTisch, 90f, 0.05f, gruppe);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Bau.Zylinder("Tischbein", new Vector3(x * 13.6f, Boden, z * 8.6f), 0.55f, 5.6f, holzTisch, 0.95f, 24, gruppe);
                    Bau.Zylinder("Tischbein oben", new Vector3(x * 13.6f, Boden + 5.6f, z * 8.6f), 0.95f, Mass.Tisch - 2.7f - Boden - 5.6f, holzTisch, 0.8f, 24, gruppe);
                }
        }

        /// <summary>Pergament: gewelltes Blatt mit eingerissenem Rand. Farbe und Rand werden zu einem Bild mit Deckung zusammengesetzt.</summary>
        static void Seekarte()
        {
            Material m = Bau.Material("Seekarte", "Texturen/seekarte", 1f, 1f, 0.9f);
            Texture2D bild = KartenBild();
            if (bild != null)
            {
                m.SetTexture("_BaseColorMap", bild);
                m.SetFloat("_AlphaCutoffEnable", 1f);
                m.SetFloat("_AlphaCutoff", 0.5f);
            }
            m.SetFloat("_DoubleSidedEnable", 1f);
            m.SetFloat("_DoubleSidedNormalMode", 1f);
            m.SetFloat("_Smoothness", 0.22f);
            HDMaterial.ValidateMaterial(m);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);

            const int nx = 110, nz = 85;
            var orte = new Vector3[(nx + 1) * (nz + 1)];
            var uv = new Vector2[orte.Length];
            var ecken = new int[nx * nz * 6];
            for (int j = 0, i = 0; j <= nz; j++)
                for (int k = 0; k <= nx; k++, i++)
                {
                    float u = k / (float)nx, v = j / (float)nz, x = (u - 0.5f) * KarteBreit, z = (v - 0.5f) * KarteTief;
                    orte[i] = new Vector3(x, KartenHoehe(x, z), z);
                    uv[i] = new Vector2(u, v);
                }
            for (int j = 0, t = 0; j < nz; j++)
                for (int k = 0; k < nx; k++)
                {
                    int a = j * (nx + 1) + k, b = a + nx + 1;
                    ecken[t++] = a; ecken[t++] = b; ecken[t++] = a + 1;
                    ecken[t++] = a + 1; ecken[t++] = b; ecken[t++] = b + 1;
                }
            var netz = new Mesh { vertices = orte, uv = uv, triangles = ecken };
            netz.RecalculateNormals();
            netz.RecalculateTangents();
            netz.RecalculateBounds();
            Lege("Seekarte", Bau.Netz("seekarte", netz), m, Vector3.zero, null);
        }

        /// <summary>Leicht gewellt, unter dem Ring flach, am Rand hebt sich das Blatt ein wenig.</summary>
        static float KartenHoehe(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float frei = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mass.Ring + 0.9f, Mass.Ring + 2.6f, r));
            float welle = Mathf.PerlinNoise(x * 0.42f + 20f, z * 0.42f + 5f) * 0.07f + Mathf.PerlinNoise(x * 1.3f + 3f, z * 1.3f + 9f) * 0.02f;
            float rand = Mathf.Max(Mathf.Abs(x) / (KarteBreit * 0.5f), Mathf.Abs(z) / (KarteTief * 0.5f));
            float ecke = Mathf.Clamp01(Mathf.Abs(x) / (KarteBreit * 0.5f) + Mathf.Abs(z) / (KarteTief * 0.5f) - 1.55f) / 0.45f;
            float hoch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.88f, 1f, rand)) * 0.09f * Mathf.PerlinNoise(x * 0.6f + 50f, z * 0.6f + 70f) * 1.6f + ecke * ecke * 0.35f;
            return Mathf.Max(Mass.Tisch + 0.012f, Mass.Karte - 0.012f + frei * (welle + hoch));
        }

        static Texture2D KartenBild()
        {
            string ordner = Platte(Bau.Spielordner + "/Texturen/seekarte/"), ziel = Bau.Erzeugtordner + "/Material/Seekarte_bild.png";
            string farbe = ordner + "color.jpg", deckung = ordner + "deckung.png";
            if (!File.Exists(farbe) || !File.Exists(deckung)) { Bau.Hinweis("Die Bilder der Seekarte fehlen"); return null; }
            if (!File.Exists(Platte(ziel)) || File.GetLastWriteTimeUtc(Platte(ziel)) < File.GetLastWriteTimeUtc(farbe) || File.GetLastWriteTimeUtc(Platte(ziel)) < File.GetLastWriteTimeUtc(deckung))
            {
                var f = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                var d = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                f.LoadImage(File.ReadAllBytes(farbe));
                d.LoadImage(File.ReadAllBytes(deckung));
                Color32[] pf = f.GetPixels32(), pd = d.GetPixels32();
                int w = f.width, h = f.height, dw = d.width, dh = d.height;
                for (int y = 0; y < h; y++)
                {
                    int reihe = Mathf.Min(dh - 1, y * dh / h) * dw;
                    for (int x = 0; x < w; x++) pf[y * w + x].a = pd[reihe + Mathf.Min(dw - 1, x * dw / w)].r;
                }
                var neu = new Texture2D(w, h, TextureFormat.RGBA32, false);
                neu.SetPixels32(pf);
                File.WriteAllBytes(Platte(ziel), neu.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(f);
                UnityEngine.Object.DestroyImmediate(d);
                UnityEngine.Object.DestroyImmediate(neu);
                AssetDatabase.ImportAsset(ziel);
            }
            return Bild(ziel, true, 4096, TextureWrapMode.Clamp, true);
        }

        /// <summary>Profil des Rings: Radius, Höhe, Lage im Bild (0 innen unten bis 1 außen unten). Zwischen 0,34 und 0,66 liegt die Gradskala.</summary>
        static readonly Vector3[] RingProfil =
        {
            new Vector3(0f, -0.55f, 0f), new Vector3(0f, 0.015f, 0.17f), new Vector3(0.02f, 0.065f, 0.21f), new Vector3(0.065f, 0.105f, 0.25f), new Vector3(0.12f, 0.12f, 0.285f),
            new Vector3(0.165f, 0.108f, 0.315f), new Vector3(0.185f, 0.082f, 0.335f), new Vector3(0.60f, 0.074f, 0.665f), new Vector3(0.615f, 0.098f, 0.685f), new Vector3(0.66f, 0.112f, 0.715f),
            new Vector3(0.71f, 0.098f, 0.745f), new Vector3(0.745f, 0.05f, 0.78f), new Vector3(0.755f, -0.08f, 0.835f), new Vector3(0.80f, -0.10f, 0.855f), new Vector3(0.86f, -0.14f, 0.885f),
            new Vector3(0.885f, -0.21f, 0.915f), new Vector3(0.89f, -0.36f, 0.955f), new Vector3(0.93f, -0.40f, 0.97f), new Vector3(0.94f, -0.55f, 1f),
        };

        static void Ring()
        {
            const int teile = 240;
            int glieder = RingProfil.Length - 1;
            var orte = new List<Vector3>();
            var normalen = new List<Vector3>();
            var uv = new List<Vector2>();
            var ecken = new List<int>();
            var glied = new Vector2[glieder];
            for (int g = 0; g < glieder; g++)
            {
                Vector3 d = RingProfil[g + 1] - RingProfil[g];
                glied[g] = new Vector2(-d.y, d.x).normalized; // außen am Profil, x = vom Mittelpunkt weg
            }
            for (int g = 0; g < glieder; g++)
            {
                // Weiche Übergänge an flachen Knicken, scharfe Kanten an steilen.
                Vector2 na = g > 0 && Vector2.Dot(glied[g], glied[g - 1]) > 0.5f ? (glied[g] + glied[g - 1]).normalized : glied[g];
                Vector2 nb = g < glieder - 1 && Vector2.Dot(glied[g], glied[g + 1]) > 0.5f ? (glied[g] + glied[g + 1]).normalized : glied[g];
                int anfang = orte.Count;
                for (int i = 0; i <= teile; i++)
                {
                    float w = i / (float)teile * Mathf.PI * 2f;
                    var aus = new Vector3(Mathf.Sin(w), 0f, Mathf.Cos(w));
                    for (int e = 0; e < 2; e++)
                    {
                        Vector3 p = RingProfil[g + e];
                        Vector2 n = e == 0 ? na : nb;
                        orte.Add(aus * (Mass.Ring + p.x) + Vector3.up * p.y);
                        normalen.Add(aus * n.x + Vector3.up * n.y);
                        uv.Add(new Vector2(i / (float)teile * 6f, p.z)); // ein Bild zeigt 60 Grad
                    }
                }
                for (int i = 0; i < teile; i++)
                {
                    int a = anfang + i * 2;
                    // Im Uhrzeigersinn von außen gesehen (Unity: Vorderseite).
                    ecken.Add(a); ecken.Add(a + 1); ecken.Add(a + 2);
                    ecken.Add(a + 2); ecken.Add(a + 1); ecken.Add(a + 3);
                }
            }
            // Drehsinn einmal an den Normalen prüfen.
            Vector3 vorn = Vector3.Cross(orte[ecken[1]] - orte[ecken[0]], orte[ecken[2]] - orte[ecken[0]]);
            if (Vector3.Dot(vorn, normalen[ecken[0]]) < 0f) ecken.Reverse();
            var netz = new Mesh();
            netz.SetVertices(orte);
            netz.SetNormals(normalen);
            netz.SetUVs(0, uv);
            netz.SetTriangles(ecken, 0);
            netz.RecalculateTangents();
            netz.RecalculateBounds();
            Lege("Messingring", Bau.Netz("messingring", netz), messingRing, Vector3.zero, null);
            // Vier Zierknöpfe auf dem Ring: Norden, Osten, Süden, Westen.
            for (int i = 0; i < 4; i++)
            {
                Vector3 ort = Quaternion.Euler(0f, 45f + i * 90f, 0f) * new Vector3(0f, -0.10f, Mass.Ring + 0.83f);
                Bau.Zylinder("Zierknopf", ort, 0.17f, 0.10f, katalog.messing, 0.13f, 28);
                Bau.Zylinder("Zierstein", ort + Vector3.up * 0.10f, 0.085f, 0.05f, Bau.Farbe("Zierstein", new Color(0.72f, 0.05f, 0.05f), 0.85f), 0.05f, 8);
            }
        }

        static GameObject Lege(string name, Mesh netz, Material material, Vector3 ort, Transform eltern)
        {
            var go = new GameObject(name);
            if (eltern != null) go.transform.SetParent(eltern, false);
            go.transform.localPosition = ort;
            go.AddComponent<MeshFilter>().sharedMesh = netz;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return Bau.Fest(go);
        }

        // ---------- Deko ----------

        static readonly Dictionary<string, GameObject> dekoTeile = new Dictionary<string, GameObject>();
        static Transform dekoGruppe;
        static Mesh flammenNetz;

        /// <summary>Stellt ein Teil aus CC0/deko auf. Modelle stehen mit der Unterseite auf y = 0. lage dreht vor dem Aufstellen (liegende Bücher).</summary>
        static GameObject Stell(string teil, float x, float y, float z, float drehung, float groesse = 1f, Quaternion? lage = null)
        {
            if (!dekoTeile.TryGetValue(teil, out GameObject vorlage) || vorlage == null)
                dekoTeile[teil] = vorlage = Modell("CC0/deko/" + teil, false);
            if (vorlage == null) return null;
            var halter = new GameObject(teil);
            halter.transform.SetParent(dekoGruppe, false);
            GameObject go = UnityEngine.Object.Instantiate(vorlage, halter.transform, false);
            go.name = teil;
            go.transform.localRotation = (lage ?? Quaternion.identity) * go.transform.localRotation;
            halter.transform.localScale = Vector3.one * groesse;
            halter.transform.localRotation = Quaternion.Euler(0f, drehung, 0f);
            halter.transform.localPosition = Vector3.zero;
            // Gekippte Teile wieder genau auf die Unterlage setzen.
            halter.transform.localPosition = new Vector3(x, y - (lage == null ? 0f : Kasten(halter).min.y), z);
            return Bau.Fest(halter);
        }

        static void Flamme(Transform eltern, Vector3 ort, float hoehe = 0.62f, Material material = null, float breite = 0f)
        {
            material = material != null ? material : flamme;
            if (material == null) return;
            if (flammenNetz == null)
            {
                var netz = new Mesh
                {
                    vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 1f, 0f), new Vector3(0.5f, 1f, 0f) },
                    normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                    uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
                    triangles = new[] { 0, 2, 1, 1, 2, 3 },
                };
                // Der Shader dreht das Quad zur Kamera: Grenzen in alle Richtungen.
                netz.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1.4f, 1.4f, 1.4f));
                flammenNetz = Bau.Netz("flamme", netz);
            }
            var go = new GameObject("Flamme");
            go.transform.SetParent(eltern, false);
            go.transform.localPosition = ort;
            Vector3 g = eltern.lossyScale;
            go.transform.localScale = new Vector3((breite > 0f ? breite : hoehe * 0.62f) / g.x, hoehe / g.y, 1f / g.z);
            go.AddComponent<MeshFilter>().sharedMesh = flammenNetz;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>
        /// Kerzen, Kelche, Bücher und Kram an den Rändern. Beide Seiten bekommen dieselbe Ordnung, um 180 Grad gedreht.
        /// In der Mitte vorn und hinten nur flache Dinge: Nichts darf vor dem Brett stehen.
        /// </summary>
        static void Deko()
        {
            dekoTeile.Clear();
            flammenNetz = null;
            dekoGruppe = Bau.Gruppe("Deko");
            const float t = Mass.Tisch;
            var kerzen = new List<Light>();
            for (int s = 1; s >= -1; s -= 2)
            {
                float dreh = s > 0 ? 0f : 180f;
                bool nord = s > 0;

                // Großer Leuchter mit sieben Kerzen in der Ecke.
                GameObject gross = Stell("kerze_c", 14.4f * s, t, 9.0f * s, dreh + 24f, 0.62f);
                if (gross != null)
                    foreach (Vector3 f in new[] { new Vector3(-0.08f, 9.61f, 0.07f), new Vector3(-2.14f, 8.6f, 0.07f), new Vector3(1.99f, 8.6f, 0.07f), new Vector3(-1.03f, 8.66f, 1.88f), new Vector3(1.08f, 8.66f, -1.69f), new Vector3(-1.14f, 8.66f, -1.84f), new Vector3(0.95f, 8.69f, 1.74f) })
                        Flamme(gross.transform, f, 0.60f);
                kerzen.Add(Kerzenlicht(nord ? "Kerzenlicht Nordost" : "Kerzenlicht Südwest", new Vector3(13.6f * s, t + 6.9f, 8.4f * s), 34000f, nord));

                // Dreiarmiger Leuchter und Bücher in der anderen Ecke.
                GameObject drei = Stell("kerze_b", -13.6f * s, t, 8.7f * s, dreh - 32f, 0.8f);
                if (drei != null)
                    foreach (Vector3 f in new[] { new Vector3(-0.05f, 4.5f, 0.05f), new Vector3(1.22f, 4.28f, 0.05f), new Vector3(-1.32f, 4.27f, 0.05f) })
                        Flamme(drei.transform, f, 0.62f);
                kerzen.Add(Kerzenlicht(nord ? "Kerzenlicht Nordwest" : "Kerzenlicht Südost", new Vector3(-13.0f * s, t + 4.4f, 8.2f * s), 26000f, false));

                Quaternion liegt = Quaternion.Euler(0f, 0f, 90f);
                string[] stapel = nord ? new[] { "buch_a", "buch_d", "buch_b" } : new[] { "buch_d", "buch_a", "buch_c" };
                float y = t;
                for (int i = 0; i < stapel.Length; i++)
                {
                    GameObject b = Stell(stapel[i], -14.9f * s, y, 4.6f * s, dreh + new[] { 12f, -9f, 31f }[i], 1.12f, liegt);
                    if (b != null) y = Kasten(b).max.y;
                }
                Stumpen("stumpen_a", 1.9f, -14.6f * s, y, 4.7f * s, dreh, 0.72f);

                // Seiten: Kelche, Stumpenkerzen, Würfel und Münzen.
                Stell(nord ? "kelch_a" : "kelch_b", 13.5f * s, t, 3.3f * s, dreh, 0.72f);
                Stell(nord ? "kelch_b" : "kelch_a", 15.0f * s, t, 1.5f * s, dreh + 70f, 0.72f);
                Stumpen("stumpen_a", 1.9f, 12.9f * s, t, 6.2f * s, dreh, 0.85f);
                Stumpen("stumpen_b", 1.25f, 13.9f * s, t, 5.5f * s, dreh, 0.9f);
                Stell("muenzen", 12.7f * s, t, -0.6f * s, dreh, 0.7f);
                Stell("wuerfel", 12.4f * s, t, -2.6f * s, dreh + 15f, 0.8f);
                Stell("tinte", -12.6f * s, t, 1.6f * s, dreh + 200f, 0.9f);

                // Vor und hinter der Karte: nur Flaches.
                Stell("tannenzweig", -5.2f * s, t, 10.2f * s, dreh + 6f, 1.05f);
                Stell("dolch", 4.6f * s, t, 9.9f * s, dreh + 78f, 0.62f, Quaternion.Euler(90f, 0f, 0f));
                if (nord) Stell("kompass", 8.9f, t, 9.6f, 200f, 0.72f);
                else Stell("lupe", -8.7f, t, -9.7f, 60f, 0.9f, Quaternion.Euler(90f, 0f, 0f));
                Stell("muenzen", 0.6f * s, t, 10.3f * s, dreh + 130f, 0.55f);
            }
            katalog.kerzen = kerzen.ToArray();
            foreach (GameObject v in dekoTeile.Values) if (v != null) UnityEngine.Object.DestroyImmediate(v);
            dekoTeile.Clear();
        }

        static void Stumpen(string teil, float hoch, float x, float y, float z, float drehung, float groesse)
        {
            GameObject k = Stell(teil, x, y, z, drehung, groesse);
            if (k != null) Flamme(k.transform, new Vector3(-0.02f, hoch + 0.02f, 0f), 0.55f);
        }

        static Light Kerzenlicht(string name, Vector3 ort, float lumen, bool schatten)
        {
            Light l = Bau.Lampe(name, ort, lumen, 2150f, 26f, schatten);
            var hd = l.GetComponent<HDAdditionalLightData>();
            hd.shapeRadius = 0.7f; // mehrere Flammen: weicher Schatten
            hd.volumetricDimmer = 0.6f;
            if (schatten) hd.SetShadowResolutionLevel((int)ScalableSettingLevelParameter.Level.Medium);
            return l;
        }
    }
}
