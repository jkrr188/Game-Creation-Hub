using System.Collections.Generic;
using Basis.Hub;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Das Meer im Messingring: gerechnete Tiefenfarben, kleine Wellen, Schaumsaum, der atmet.</summary>
    public sealed class BrettMeer
    {
        const float Gitter = 0.078f, Breite = 2f * Mass.Ring;
        readonly BrettLand land;
        readonly GameObject go; readonly MeshRenderer wasser;
        readonly Mesh netz, schaumNetz;
        readonly Material stoff, schaumStoff;
        readonly Texture2D farbe, normal;
        readonly bool detail;
        NativeArray<Vector3> ruhe, ort, richtung;
        NativeArray<Vector2> uv;
        NativeArray<float> hub;
        JobHandle lauf;
        bool rechnet, frei;
        float zeit;
        readonly List<List<Vector4>> ufer;
        Vector3[] schaum; float[] schaumPhase;
        /// <summary>Kürzester Weg um die Insel für Schiffe, Radius je Winkel.</summary>
        readonly float[] rand = new float[180];

        public Transform Ort => go.transform;

        public BrettMeer(BrettLand land, BrettStoffe st, Transform eltern)
        {
            this.land = land;
            go = new GameObject("Meer");
            go.transform.SetParent(eltern, false);
            go.transform.localPosition = new Vector3(0f, Mass.Meer, 0f);

            const int n = 256;
            var weite = new float[(n + 1) * (n + 1)];
            for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++) { float x = (i / (float)n - 0.5f) * Breite, z = (j / (float)n - 0.5f) * Breite; weite[i + j * (n + 1)] = land.Weite(x, z) - BrettLand.Strandbreite(x, z); }
            float Tiefe(float x, float z)
            {
                float a = Mathf.Clamp((x / Breite + 0.5f) * n, 0f, n - 0.001f), b = Mathf.Clamp((z / Breite + 0.5f) * n, 0f, n - 0.001f); int i = (int)a, j = (int)b; a -= i; b -= j; int k = i + j * (n + 1);
                return Mathf.Lerp(Mathf.Lerp(weite[k], weite[k + 1], a), Mathf.Lerp(weite[k + n + 1], weite[k + n + 2], a), b);
            }

            farbe = st.Merke(MacheFarbe(Tiefe)); normal = st.Merke(MacheNormalen());
            Material quelle = st.Erstes(st.Katalog.wasser);
            stoff = quelle != null ? st.Merke(new Material(quelle)) : null;
            if (stoff != null)
            {
                stoff.name = "Brett Meer";
                if (stoff.HasProperty("_BaseColorMap")) { stoff.SetTexture("_BaseColorMap", farbe); stoff.SetTextureScale("_BaseColorMap", Vector2.one); stoff.SetTextureOffset("_BaseColorMap", Vector2.zero); }
                if (stoff.HasProperty("_BaseColor")) { Color c = Color.white; c.a = stoff.GetColor("_BaseColor").a; stoff.SetColor("_BaseColor", c); }
                if (stoff.HasProperty("_NormalMap")) stoff.SetTexture("_NormalMap", normal);
                if (stoff.HasProperty("_MaskMap") && stoff.GetTexture("_MaskMap") != null)
                {
                    stoff.SetTexture("_MaskMap", null);
                    BrettStoffe.Zahl(stoff, "_MetallicRemapMin", 0f); BrettStoffe.Zahl(stoff, "_MetallicRemapMax", 0f); BrettStoffe.Zahl(stoff, "_SmoothnessRemapMin", 0.9f); BrettStoffe.Zahl(stoff, "_SmoothnessRemapMax", 0.9f);
                }
                detail = stoff.HasProperty("_DetailMap") && stoff.IsKeywordEnabled("_DETAIL_MAP");
                if (detail) { BrettStoffe.Zahl(stoff, "_LinkDetailsWithBase", 0f); stoff.SetTextureScale("_DetailMap", Vector2.one * 11f); }
            }

            // Gitter bis unter den Strand, am Ring auf den Kreis gezogen
            var b = new BrettNetz(2); var nr = new Dictionary<int, int>(); var h = new List<float>();
            int m = Mathf.CeilToInt(Mass.Ring / Gitter);
            int Punkt(int i, int j)
            {
                int k = i + m + (j + m) * (2 * m + 1);
                if (nr.TryGetValue(k, out int e)) return e;
                var p = new Vector2(i, j) * Gitter; if (p.magnitude > Mass.Ring) p = p.normalized * Mass.Ring;
                float t = Tiefe(p.x, p.y);
                h.Add(Mathf.Clamp01(t * 1.6f + 0.35f) * Mathf.Clamp01((Mass.Ring - p.magnitude) * 2.5f));
                return nr[k] = b.Ecke(new Vector3(p.x, 0f, p.y), Vector3.up, p / Breite + Vector2.one * 0.5f);
            }
            for (int j = -m; j < m; j++)
                for (int i = -m; i < m; i++)
                {
                    float x = (i + 0.5f) * Gitter, z = (j + 0.5f) * Gitter;
                    if (x * x + z * z > (Mass.Ring + Gitter * 0.7f) * (Mass.Ring + Gitter * 0.7f)) continue;
                    b.teil = Tiefe(x, z) < -0.21f ? 1 : 0; // Teil 1 liegt später unter dem Land und ist nur im Auftritt zu sehen
                    int a = Punkt(i, j), c = Punkt(i, j + 1), d = Punkt(i + 1, j + 1), e = Punkt(i + 1, j);
                    b.Dreieck(a, c, d); b.Dreieck(a, d, e);
                }
            netz = st.Merke(b.Mache("Brett Meer", true, true));
            int zahl = b.ecken.Count;
            ruhe = new NativeArray<Vector3>(b.ecken.ToArray(), Allocator.Persistent); hub = new NativeArray<float>(h.ToArray(), Allocator.Persistent);
            ort = new NativeArray<Vector3>(zahl, Allocator.Persistent); richtung = new NativeArray<Vector3>(zahl, Allocator.Persistent); uv = new NativeArray<Vector2>(zahl, Allocator.Persistent);
            wasser = BrettStoffe.Teil("Wasser", go.transform, netz, false, stoff);

            ufer = land.Ufer(0f);
            schaumNetz = MacheSchaum(st);
            schaumStoff = st.Merke(st.Licht(new Color(0.88f, 0.97f, 1f), 520f, 0.3f, 0f));
            BrettStoffe.Teil("Schaum", go.transform, schaumNetz, false, schaumStoff);

            foreach (var l in ufer) foreach (Vector4 p in l) { int w = Winkel(p.x, p.y); rand[w] = Mathf.Max(rand[w], Mathf.Sqrt(p.x * p.x + p.y * p.y)); }
            for (int g = 0; g < 2; g++) { var alt = (float[])rand.Clone(); for (int i = 0; i < rand.Length; i++) { float s = 0f; for (int q = -7; q <= 7; q++) s = Mathf.Max(s, alt[(i + q + rand.Length) % rand.Length]); rand[i] = s; } }
            for (int g = 0; g < 10; g++) { var alt = (float[])rand.Clone(); for (int i = 0; i < rand.Length; i++) rand[i] = (alt[(i + rand.Length - 1) % rand.Length] + alt[i] * 2f + alt[(i + 1) % rand.Length]) * 0.25f; }
        }

        int Winkel(float x, float z) => Mathf.FloorToInt((Mathf.Atan2(z, x) / (Mathf.PI * 2f) + 1f) * rand.Length) % rand.Length;

        /// <summary>Punkt auf der Schiffsrunde.</summary>
        public Vector3 Runde(float winkel)
        {
            float a = Mathf.Repeat(winkel / (Mathf.PI * 2f), 1f) * rand.Length; int i = (int)a % rand.Length; float r = Mathf.Lerp(rand[i], rand[(i + 1) % rand.Length], a - (int)a);
            r = Mathf.Min(r + 0.42f, Mass.Ring - 0.42f);
            return new Vector3(Mathf.Cos(winkel) * r, Mass.Meer, Mathf.Sin(winkel) * r);
        }

        static Color Misch(Color a, Color b, float t) => Color.Lerp(a, b, Mathf.Clamp01(t));

        static Texture2D MacheFarbe(System.Func<float, float, float> tiefe)
        {
            const int n = 1024;
            var p = new Color32[n * n];
            Color sand = new Color(0.80f, 0.74f, 0.55f), seicht = new Color(0.36f, 0.78f, 0.72f), mittel = new Color(0.06f, 0.50f, 0.58f), tief = new Color(0.02f, 0.22f, 0.37f), grund = new Color(0.012f, 0.105f, 0.22f), weiss = new Color(0.95f, 0.98f, 0.98f);
            System.Threading.Tasks.Parallel.For(0, n, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    float x = ((i + 0.5f) / n - 0.5f) * Breite, z = ((j + 0.5f) / n - 0.5f) * Breite, d = tiefe(x, z), fleck = BrettNetz.Rausch3(x * 0.9f, z * 0.9f, 71), fein = BrettNetz.Rausch3(x * 5f, z * 5f, 73);
                    float t = d + fleck * 0.22f * Mathf.Clamp01(d * 2f) + fein * 0.03f;
                    Color c = Misch(sand, seicht, t / 0.24f);
                    c = Misch(c, mittel, (t - 0.16f) / 0.6f); c = Misch(c, tief, (t - 0.6f) / 1.1f); c = Misch(c, grund, (t - 1.5f) / 2f);
                    // Lichtnetz auf dem flachen Grund
                    float netz = Mathf.Pow(1f - Mathf.Abs(BrettNetz.Rausch(x * 6.5f + fein, z * 6.5f - fein, 75)), 9f) * Mathf.Clamp01(d * 8f) * Mathf.Clamp01(1f - d / 0.75f);
                    c = Misch(c, weiss, netz * 0.28f);
                    float bruch = BrettNetz.Rausch3(x * 11f, z * 11f, 77);
                    float saum = Mathf.Clamp01(1f - Mathf.Abs(d - 0.012f) / (0.035f + 0.022f * bruch));
                    float zwei = Mathf.Clamp01(1f - Mathf.Abs(d - 0.135f - 0.025f * fein) / 0.02f) * Mathf.Clamp01(bruch * 3f + 0.45f), drei = Mathf.Clamp01(1f - Mathf.Abs(d - 0.27f - 0.05f * fleck) / 0.014f) * Mathf.Clamp01(bruch * 3f - 0.1f);
                    c = Misch(c, weiss, Mathf.Max(saum, Mathf.Max(zwei * 0.62f, drei * 0.4f)));
                    p[i + j * n] = c;
                }
            });
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, false) { name = "Brett Meerfarbe", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            tex.SetPixels32(p); tex.Apply(true, true);
            return tex;
        }

        /// <summary>Feines Gekräusel über das ganze Meer, die Bewegung kommt aus den Wellen und der wandernden UV.</summary>
        static Texture2D MacheNormalen()
        {
            const int n = 1024; const float texel = Breite / n;
            var h = new float[n * n]; var p = new Color32[n * n];
            System.Threading.Tasks.Parallel.For(0, n, j =>
            {
                for (int i = 0; i < n; i++) { float x = i * texel, z = j * texel, w = BrettNetz.Rausch(x * 1.3f, z * 1.3f, 81) * 0.5f; h[i + j * n] = 0.0075f * BrettNetz.Rausch(x * 6.2f + w, z * 7.6f - w, 83) + 0.0035f * BrettNetz.Rausch(x * 13f - z * 4f, z * 13f + x * 3f, 85); }
            });
            System.Threading.Tasks.Parallel.For(0, n, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    float dx = (h[(i + 1) % n + j * n] - h[(i + n - 1) % n + j * n]) / (2f * texel), dz = (h[i + (j + 1) % n * n] - h[i + (j + n - 1) % n * n]) / (2f * texel);
                    Vector3 v = new Vector3(-dx, -dz, 1f).normalized;
                    p[i + j * n] = new Color32((byte)(v.x * 127f + 128f), (byte)(v.y * 127f + 128f), 255, 255);
                }
            });
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "Brett Meernormalen", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            tex.SetPixels32(p); tex.Apply(true, true);
            return tex;
        }

        Mesh MacheSchaum(BrettStoffe st)
        {
            int zahl = 0; foreach (var l in ufer) zahl += l.Count;
            schaum = new Vector3[zahl * 2]; schaumPhase = new float[zahl];
            var normalen = new Vector3[zahl * 2]; var dreiecke = new List<int>(); int s = 0;
            foreach (var l in ufer)
            {
                for (int i = 0; i < l.Count; i++)
                {
                    schaumPhase[s + i] = BrettNetz.Rausch(l[i].x * 1.7f, l[i].y * 1.7f, 91) * 4f;
                    int a = (s + i) * 2, b = (s + (i + 1) % l.Count) * 2;
                    // Land links der Laufrichtung, innen = a, außen = a + 1: von oben im Uhrzeigersinn
                    dreiecke.Add(a); dreiecke.Add(b); dreiecke.Add(a + 1); dreiecke.Add(b); dreiecke.Add(b + 1); dreiecke.Add(a + 1);
                }
                s += l.Count;
            }
            for (int i = 0; i < normalen.Length; i++) normalen[i] = Vector3.up;
            var m = new Mesh { name = "Brett Schaum" }; m.MarkDynamic();
            Atme(); m.vertices = schaum; m.normals = normalen; m.SetTriangles(dreiecke, 0); m.bounds = new Bounds(Vector3.zero, new Vector3(Breite, 1f, Breite));
            return st.Merke(m);
        }

        void Atme()
        {
            int s = 0;
            foreach (var l in ufer)
                for (int i = 0; i < l.Count; i++, s++)
                {
                    Vector4 p = l[i]; float atem = Mathf.Sin(zeit * 0.8f + schaumPhase[s]), ab = 0.055f + 0.05f * atem, breit = 0.013f + 0.012f * (1f - atem) * (0.6f + 0.4f * Mathf.Sin(schaumPhase[s] * 5f + i * 0.13f));
                    schaum[s * 2] = new Vector3(p.x + p.z * ab, 0.012f, p.y + p.w * ab); schaum[s * 2 + 1] = new Vector3(p.x + p.z * (ab + breit), 0.011f, p.y + p.w * (ab + breit));
                }
        }

        struct Wellen : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Vector3> ruhe; [ReadOnly] public NativeArray<float> hub;
            [WriteOnly] public NativeArray<Vector3> ort, richtung; [WriteOnly] public NativeArray<Vector2> uv;
            public float t, kraft;

            public void Execute(int i)
            {
                Vector3 p = ruhe[i]; float y = 0f, dx = 0f, dz = 0f;
                Welle(p, 0.94f, 0.34f, 3.4f, 1.25f, 0.0090f, ref y, ref dx, ref dz);
                Welle(p, -0.62f, 0.78f, 5.3f, 1.55f, 0.0055f, ref y, ref dx, ref dz);
                Welle(p, 0.25f, -0.97f, 8.1f, 1.9f, 0.0034f, ref y, ref dx, ref dz);
                Welle(p, -0.88f, -0.47f, 11.7f, 2.4f, 0.0021f, ref y, ref dx, ref dz);
                Welle(p, 0.71f, 0.70f, 16.3f, 3.0f, 0.0013f, ref y, ref dx, ref dz);
                float h = hub[i] * kraft;
                ort[i] = new Vector3(p.x, y * h, p.z);
                richtung[i] = new Vector3(-dx * h, 1f, -dz * h).normalized;
                uv[i] = new Vector2((p.x + dx * h * 0.16f) / Breite + 0.5f, (p.z + dz * h * 0.16f) / Breite + 0.5f);
            }

            void Welle(Vector3 p, float rx, float rz, float zahl, float tempo, float hoch, ref float y, ref float dx, ref float dz)
            {
                float w = (p.x * rx + p.z * rz) * zahl + t * tempo, c = (float)System.Math.Cos(w) * hoch * zahl;
                y += (float)System.Math.Sin(w) * hoch; dx += c * rx; dz += c * rz;
            }
        }

        /// <summary>Einmal je Bild: Ergebnis des letzten Bilds einsetzen, nächstes anstoßen.</summary>
        public void Tick(float dt)
        {
            if (frei) return;
            if (rechnet)
            {
                lauf.Complete(); rechnet = false;
                netz.SetVertices(ort); netz.SetNormals(richtung); netz.SetUVs(0, uv);
            }
            zeit += dt;
            lauf = new Wellen { ruhe = ruhe, hub = hub, ort = ort, richtung = richtung, uv = uv, t = zeit, kraft = Mathf.Clamp(HubWerte.Zahl("wellen", 1f), 0f, 3f) }.Schedule(ruhe.Length, 512);
            rechnet = true;
            JobHandle.ScheduleBatchedJobs();
            Atme(); schaumNetz.vertices = schaum;
            if (detail) stoff.SetTextureOffset("_DetailMap", new Vector2(zeit * 0.035f, zeit * -0.022f));
        }

        /// <summary>Höhe der Dünung für Schiffe.</summary>
        public float Hoch(float x, float z) => Mass.Meer + 0.009f * Mathf.Sin((x * 0.94f + z * 0.34f) * 3.4f + zeit * 1.25f) + 0.0055f * Mathf.Sin((-x * 0.62f + z * 0.78f) * 5.3f + zeit * 1.55f);

        /// <summary>Auftritt 0 bis 1: Das Wasser läuft aus der Mitte über die Seekarte und steigt.</summary>
        public void Fuelle(float t, bool unterLand)
        {
            float breit = 1f - (1f - Mathf.Clamp01(t * 1.5f)) * (1f - Mathf.Clamp01(t * 1.5f)), hoch = BrettNetz.Weich(0.35f, 1f, t);
            go.transform.localScale = new Vector3(Mathf.Max(0.001f, breit), 1f, Mathf.Max(0.001f, breit));
            go.transform.localPosition = new Vector3(0f, Mathf.Lerp(Mass.Karte + 0.03f, Mass.Meer, hoch), 0f);
            go.SetActive(t > 0f);
            wasser.sharedMaterials = unterLand ? new[] { stoff, stoff } : new[] { stoff };
        }

        public void Weg()
        {
            if (frei) return;
            frei = true;
            if (rechnet) lauf.Complete();
            ruhe.Dispose(); ort.Dispose(); richtung.Dispose(); uv.Dispose(); hub.Dispose();
            if (go != null) Object.Destroy(go);
        }
    }
}
