using System;
using System.Collections;
using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>
    /// Die Insel: Felder, Wald, Korn, Berge, Meer, Gebäude, Ritter, Grenzen, Markierungen und Bau-Hologramme.
    /// Führt einen eigenen sichtbaren Stand; Ereignisse ändern ihn mit Bewegung, <see cref="Zeige"/> gleicht hart ab.
    /// BrettLand = Höhen und Netze, BrettFeld = ein Feld, BrettMeer = Wasser, BrettEreignisse = Abläufe, BrettZeichen = Markierungen.
    /// </summary>
    public sealed partial class Brett : MonoBehaviour
    {
        public static Brett Da { get; private set; }
        void Awake() { Da = this; }

        sealed class Schiff { public GameObject go; public int feld; public float winkel, sinn; }

        BrettLand land; BrettStoffe st; BrettMeer meer;
        Transform wurzel, kurz;
        readonly Dictionary<int, BrettFeld> felder = new Dictionary<int, BrettFeld>();
        readonly List<(Transform t, float weit)> straende = new List<(Transform, float)>();
        readonly List<Schiff> schiffe = new List<Schiff>();
        readonly Material[] grenzStoff = new Material[2];
        /// <summary>Weicher Saum innen an der Grenze, je Team vier Streifen von hell nach blass.</summary>
        readonly Material[,] saumStoff = new Material[2, SaumTeile];
        const int SaumTeile = BrettFeld.SaumTeile;
        readonly Mesh[] tuecher = new Mesh[3];
        readonly Vector3[] tuchEcken = new Vector3[36], tuchNormalen = new Vector3[36];
        Mesh ringNetz;
        string kennung = "";
        Wetter wetter;
        float zeit, grenzKraft = 1f;
        int bild;

        // ---------- Aufbau ----------

        /// <summary>Baut die Insel aus dem Spielstand neu auf (sofort sichtbar).</summary>
        public void Baue(Spielstand s)
        {
            if (Da == null) Da = this;
            Raeume();
            if (s == null || s.felder == null || s.felder.Count == 0) return;
            kennung = Kennung(s);
            wurzel = new GameObject("Insel").transform; wurzel.SetParent(transform, false);
            kurz = new GameObject("Kurz").transform; kurz.SetParent(wurzel, false);
            Katalog k = Katalog.Da != null ? Katalog.Da : FindFirstObjectByType<Katalog>();
            if (k == null) k = gameObject.AddComponent<Katalog>();
            st = new BrettStoffe(k, wurzel);
            land = new BrettLand(s.felder);
            for (int i = 0; i < tuecher.Length; i++) tuecher[i] = st.Merke(MacheTuch());
            for (int t = 0; t < 2; t++) { grenzStoff[t] = st.Merke(st.Licht(Mass.TeamLicht[t], 1500f, 0.8f, 0f)); for (int i = 0; i < SaumTeile; i++) saumStoff[t, i] = st.Merke(st.Licht(Mass.TeamLicht[t], 0f, 0f, 0f)); }
            ringNetz = st.Merke(MacheRing());
            foreach (Feld f in land.land) felder[f.nummer] = new BrettFeld(f, land, st, wurzel);
            BaueStrand();
            meer = new BrettMeer(land, st, wurzel);
            foreach (Feld f in s.felder) if (f.Fest) felder[f.nummer].haeuser = Mathf.Clamp(3 + (f.heimat ? 1 : 0) + s.runde / 3, 3, 7);
            Zeige(s);
        }

        static string Kennung(Spielstand s) { var b = new System.Text.StringBuilder(); foreach (Feld f in s.felder) b.Append((int)f.land); return b.ToString(); }

        void Raeume()
        {
            RaeumeZeichen();
            meer?.Weg(); meer = null;
            foreach (BrettFeld f in felder.Values) if (f.wurzel != null) f.wurzel.gameObject.SetActive(false);
            felder.Clear(); straende.Clear(); schiffe.Clear();
            if (wurzel != null) { wurzel.gameObject.SetActive(false); Destroy(wurzel.gameObject); wurzel = null; }
            st?.Weg(); st = null; land = null; grenzKraft = 1f;
        }

        void OnDestroy() { meer?.Weg(); meer = null; st?.Weg(); if (Da == this) Da = null; }

        void BaueStrand()
        {
            var eltern = new GameObject("Strand").transform; eltern.SetParent(wurzel, false);
            Material sand = st.Sand;
            for (int q = -InselMacher.Radius - 1; q <= InselMacher.Radius + 1; q++)
                for (int r = -InselMacher.Radius - 1; r <= InselMacher.Radius + 1; r++)
                {
                    Feld f = land.Hol(q, r); if (f != null && f.Fest) continue;
                    BrettNetz b = land.Strandnetz(q, r); if (b == null || b.Dreiecke == 0) continue;
                    MeshRenderer t = BrettStoffe.Teil("Strand", eltern, st.Merke(b.Mache("Brett Strand")), false, sand);
                    t.transform.localPosition = new Vector3(1.5f * q, 0f, 1.7320508f * (r + q * 0.5f));
                    float nah = 99f; foreach (Feld g in land.land) if ((new Vector2(g.X, g.Z) - new Vector2(1.5f * q, 1.7320508f * (r + q * 0.5f))).magnitude < 1.8f) nah = Mathf.Min(nah, Weit(g));
                    straende.Add((t.transform, nah));
                }
            // Ein paar Klippen im flachen Wasser
            var z = new System.Random(land.land.Count * 31 + land.land[0].nummer);
            foreach (var linie in land.Ufer(0f))
                for (int i = z.Next(10, 50); i < linie.Count; i += z.Next(35, 85))
                {
                    Vector4 p = linie[i]; float a = 0.03f + 0.12f * (float)z.NextDouble(); int art = i % 3, nr = i;
                    GameObject g = st.Stelle("Felsen " + art, BrettStoffe.Waehle(st.Katalog.felsen, nr), () => BrettFormen.Felsen(art), eltern, new Vector3(p.x + p.z * a, -0.035f, p.y + p.w * a), i * 47f, 0.06f + 0.07f * (float)z.NextDouble(), 0.2f, -1, true, true);
                    straende.Add((g.transform, new Vector2(p.x, p.y).magnitude));
                }
        }

        static float Weit(Feld f) => new Vector2(f.X, f.Z).magnitude;

        /// <summary>Gleicht Besitzer, Gebäude und Ritter mit dem Spielstand ab, ohne die Landschaft neu zu bauen.</summary>
        public void Zeige(Spielstand s)
        {
            if (s == null) return;
            if (land == null || kennung != Kennung(s)) { Baue(s); return; }
            wetter = s.wetter;
            for (int i = kurz.childCount - 1; i >= 0; i--) Destroy(kurz.GetChild(i).gameObject);
            foreach (Feld f in s.felder)
            {
                if (!f.Fest || !felder.TryGetValue(f.nummer, out BrettFeld b)) continue;
                b.SetzeBesitzer(f.besitzer, tuecher[f.nummer % tuecher.Length]);
                if (f.bau == Bauwerk.Dorf && b.bau != Bauwerk.Dorf && b.bau != Bauwerk.Nichts) b.haeuser = Mathf.Min(b.haeuser, 4);
                b.SetzeBau(f.bau, tuecher[f.nummer % tuecher.Length]);
                b.SetzeWunder(f.wunder); b.SetzeHafen(f.hafen); b.SetzeRitter(f.ritter); b.SetzeBrand(f.verbrannt);
                foreach (GameObject g in new[] { b.dorf, b.burg, b.hafenbau, b.wunderbau, b.fahne }) if (g != null) { g.SetActive(true); g.transform.localScale = Vector3.one * (g == b.fahne ? BrettFeld.FahneGross : 1f); }
                if (b.fahne != null) { b.fahne.transform.localPosition = b.FahnenOrt; b.fahne.transform.localRotation = Quaternion.identity; }
                b.aufbau.gameObject.SetActive(true); b.wurzel.gameObject.SetActive(true); b.hebung = 0f;
            }
            Nachziehen();
        }

        /// <summary>Grenzen, Blickrichtungen und Schiffe nach einer Änderung.</summary>
        void Nachziehen()
        {
            foreach (BrettFeld b in felder.Values) b.ZeichneGrenze(f => felder.TryGetValue(f.nummer, out BrettFeld n) ? n.besitzer : -1, grenzStoff, saumStoff);
            foreach (BrettFeld b in felder.Values)
            {
                if (b.ritter.Count == 0) continue;
                Vector3? ziel = null; float best = 1e9f;
                foreach (BrettFeld g in felder.Values)
                {
                    if (g.besitzer < 0 || g.besitzer == b.besitzer) continue;
                    float w = (g.mitte - b.mitte).magnitude - (g.ritter.Count > 0 ? 2.5f : 0f);
                    if (w < best) { best = w; ziel = g.mitte; }
                }
                b.BlickeZu(ziel);
            }
            schiffe.RemoveAll(x => { if (x.go != null && felder.TryGetValue(x.feld, out BrettFeld b) && b.hafen) return false; if (x.go != null) Destroy(x.go); return true; });
            foreach (BrettFeld b in felder.Values)
            {
                if (!b.hafen || b.besitzer < 0) continue;
                Schiff da = schiffe.Find(x => x.feld == b.feld.nummer);
                if (da != null && da.go.name == "Schiff " + b.besitzer) continue;
                float w = Mathf.Atan2(b.feld.Z, b.feld.X);
                if (da != null) { w = da.winkel; Destroy(da.go); schiffe.Remove(da); }
                GameObject g = st.Stelle("Schiff", st.Katalog.schiff, BrettFormen.Schiff, wurzel, meer.Runde(w), 0f, 0f, 0.62f, b.besitzer);
                g.name = "Schiff " + b.besitzer;
                schiffe.Add(new Schiff { go = g, feld = b.feld.nummer, winkel = w, sinn = b.besitzer == 0 ? 1f : -1f });
            }
        }

        // ---------- Fragen ----------

        /// <summary>Oberfläche in der Feldmitte.</summary>
        public Vector3 Ort(int feld)
        {
            if (land == null || !felder.TryGetValue(feld, out BrettFeld b)) return new Vector3(0f, Mass.Land, 0f);
            return transform.TransformPoint(new Vector3(b.mitte.x, land.Hoehe(b.mitte.x, b.mitte.z), b.mitte.z));
        }

        /// <summary>Feld unter dem Strahl, -1 = keins. Tastet das echte Gelände ab, also auch Vulkan und Felsen.</summary>
        public int FeldUnter(Ray strahl)
        {
            if (land == null) return -1;
            Vector3 o = transform.InverseTransformPoint(strahl.origin), d = transform.InverseTransformDirection(strahl.direction).normalized;
            const float oben = BrettLand.DrachenHoehe + Mass.Land + 0.1f;
            if (d.y > -0.02f) return -1;
            float t = Mathf.Max(0f, (oben - o.y) / d.y), ende = (Mass.Meer - o.y) / d.y;
            if (ende < 0f) return -1;
            float schritt = Mathf.Max(0.02f, (ende - t) / 90f), vor = t;
            for (int i = 0; i <= 91; i++, vor = t, t += schritt)
            {
                t = Mathf.Min(t, ende); Vector3 p = o + d * t; Feld f = land.Bei(p.x, p.z);
                if (f == null) { if (t >= ende) return -1; continue; }
                if (p.y > land.Hoehe(p.x, p.z) && t < ende) continue;
                // Treffer eingrenzen, damit die Kante genau stimmt
                float a = vor, b = t; for (int k = 0; k < 7; k++) { float m = (a + b) * 0.5f; Vector3 q = o + d * m; if (land.Bei(q.x, q.z) != null && q.y <= land.Hoehe(q.x, q.z)) b = m; else a = m; }
                p = o + d * b; f = land.Bei(p.x, p.z) ?? f;
                return f.nummer;
            }
            return -1;
        }

        // ---------- Laufend ----------

        void Update()
        {
            if (land == null) return;
            float dt = Time.deltaTime; zeit += dt; bild++;
            meer?.Tick(dt);
            for (int i = 0; i < tuecher.Length; i++) WehtTuch(tuecher[i], i * 2.1f);
            float puls = 1500f + 260f * Mathf.Sin(zeit * 1.9f);
            for (int t = 0; t < 2; t++) if (grenzStoff[t] != null) { grenzStoff[t].SetFloat("_Staerke", puls * grenzKraft); grenzStoff[t].SetFloat("_Deckung", 0.8f * Mathf.Clamp01(grenzKraft)); }
            for (int t = 0; t < 2; t++) for (int i = 0; i < SaumTeile; i++) if (saumStoff[t, i] != null) { float a = 1f - i / (float)SaumTeile; saumStoff[t, i].SetFloat("_Staerke", 330f * a * a * grenzKraft); saumStoff[t, i].SetFloat("_Deckung", 0.30f * a * Mathf.Clamp01(grenzKraft)); }
            foreach (BrettFeld b in felder.Values) b.Tick(zeit, dt, bild);
            foreach (Schiff s in schiffe)
            {
                if (s.go == null) continue;
                Vector3 p = meer.Runde(s.winkel), v = meer.Runde(s.winkel + s.sinn * 0.05f) - p;
                s.winkel += s.sinn * 0.15f * dt / Mathf.Max(1f, new Vector2(p.x, p.z).magnitude);
                p.y = meer.Hoch(p.x, p.z) + 0.005f;
                s.go.transform.localPosition = p;
                s.go.transform.localRotation = Quaternion.Slerp(s.go.transform.localRotation, Quaternion.LookRotation(new Vector3(v.x, 0f, v.z)) * Quaternion.Euler(2.2f * Mathf.Sin(zeit * 1.4f), 0f, 4f * Mathf.Sin(zeit * 1.05f + s.feld)), 1f - Mathf.Exp(-3f * dt));
            }
            ZeichenTick(dt);
        }

        // ---------- Kleine Netze ----------

        const int TuchTeile = 8;
        Mesh MacheTuch()
        {
            var m = new Mesh { name = "Brett Tuch" }; m.MarkDynamic();
            var uv = new Vector2[36]; var d = new List<int>();
            for (int s = 0; s < 2; s++)
                for (int i = 0; i <= TuchTeile; i++)
                {
                    int e = s * 18 + i * 2; uv[e] = new Vector2(i / (float)TuchTeile, 1f); uv[e + 1] = new Vector2(i / (float)TuchTeile, 0f);
                    if (i == TuchTeile) continue;
                    if (s == 0) d.AddRange(new[] { e, e + 2, e + 1, e + 2, e + 3, e + 1 }); else d.AddRange(new[] { e, e + 1, e + 2, e + 2, e + 1, e + 3 });
                }
            WehtTuch(m, 0f); m.uv = uv; m.SetTriangles(d, 0); m.RecalculateTangents();
            m.bounds = new Bounds(new Vector3(0.1f, -0.06f, 0f), new Vector3(0.3f, 0.2f, 0.2f));
            return m;
        }

        /// <summary>Alle Fahnen teilen sich drei wehende Netze.</summary>
        void WehtTuch(Mesh m, float phase)
        {
            if (m == null) return;
            for (int i = 0; i <= TuchTeile; i++)
            {
                float t = i / (float)TuchTeile, w = zeit * 6.5f + phase - t * 6.2f, aus = 0.024f * t, z = Mathf.Sin(w) * aus, steil = (Mathf.Cos(w) * -6.2f * aus + Mathf.Sin(w) * 0.024f) / 0.19f;
                var n = new Vector3(steil, 0f, -1f).normalized; float x = 0.19f * t, y = -0.012f * t - 0.006f * Mathf.Sin(w * 0.5f) * t, spitz = 0.018f * t;
                for (int s = 0; s < 2; s++) { int e = s * 18 + i * 2; tuchEcken[e] = new Vector3(x, y - spitz, z); tuchEcken[e + 1] = new Vector3(x, y - 0.115f + spitz, z); tuchNormalen[e] = tuchNormalen[e + 1] = s == 0 ? n : -n; }
            }
            m.vertices = tuchEcken; m.normals = tuchNormalen;
        }

        /// <summary>Liegender Lichtring mit Radius 1.</summary>
        static Mesh MacheRing()
        {
            var b = new BrettNetz(); const int n = 64;
            foreach ((float a, float c, float y) in new[] { (0.955f, 1f, 0f), (0.90f, 0.915f, 0f) })
            {
                var l = new List<Vector3>(); var r = new List<Vector3>();
                for (int i = 0; i < n; i++) { float w = i * Mathf.PI * 2f / n; var v = new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w)); l.Add(v * a + Vector3.up * y); r.Add(v * c + Vector3.up * y); }
                b.Band(l, r, true);
            }
            return b.Mache("Brett Ring", false);
        }
    }
}
