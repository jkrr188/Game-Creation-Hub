using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    // Markierungen, Zeiger, Vorschau und Pfeil. Alles aus Licht, nichts davon wirft Schatten.
    public sealed partial class Brett
    {
        const int KantenTeile = 60;

        sealed class Marke
        {
            public GameObject go; public MeshRenderer kante, flaeche, komet; public Mesh kometNetz;
            public List<Vector3> innen, aussen; public Vector3[] ecken;
        }

        readonly Dictionary<int, Marke> marken = new Dictionary<int, Marke>();
        readonly HashSet<int> markiert = new HashSet<int>();
        Material markeKante, markeFlaeche, markeKomet, zeigerKante, zeigerFlaeche, pfeilStoff;
        Marke zeigerMarke; int zeiger = -1; float markeAn, zeigerAn;
        BrettHolo vorschau; int vorschauFeld = -1, vorschauTeam; Tat vorschauTat; float vorschauZeit, vorschauFuss, vorschauHoch;
        GameObject pfeil; Mesh pfeilNetz; int pfeilVon = -1, pfeilNach = -1; readonly List<Vector3> pEcken = new List<Vector3>(), pNormalen = new List<Vector3>(); readonly List<int> pDreiecke = new List<int>();

        void RaeumeZeichen()
        {
            marken.Clear(); markiert.Clear(); zeigerMarke = null; zeiger = -1;
            vorschau?.Weg(); vorschau = null; vorschauFeld = -1;
            pfeil = null; pfeilNetz = null; pfeilVon = pfeilNach = -1;
            markeKante = markeFlaeche = markeKomet = zeigerKante = zeigerFlaeche = pfeilStoff = null;
        }

        Marke MacheMarke(BrettFeld b, float innen, float aussen, float ueber, Material kante, Material flaeche, Material komet)
        {
            var m = new Marke { go = new GameObject("Marke"), innen = land.Umriss(b.feld, innen, KantenTeile / 6, ueber), aussen = land.Umriss(b.feld, aussen, KantenTeile / 6, ueber) };
            m.go.transform.SetParent(b.wurzel, false);
            var n = new BrettNetz(); n.Band(m.aussen, m.innen, true);
            m.kante = BrettStoffe.Teil("Kante", m.go.transform, st.Merke(n.Mache("Brett Kante", false)), false, kante);
            m.flaeche = BrettStoffe.Teil("Fläche", m.go.transform, st.Merke(land.Decke(b.feld, innen, ueber - 0.004f, b.feld.land == Landschaft.Drache ? 30 : 18).Mache("Brett Fläche", false)), false, flaeche);
            if (komet == null) return m;
            m.ecken = new Vector3[2 * KometTeile * 2];
            var normalen = new Vector3[m.ecken.Length]; var d = new List<int>();
            for (int i = 0; i < normalen.Length; i++) normalen[i] = Vector3.up;
            for (int k = 0; k < 2; k++) for (int i = 0; i < KometTeile - 1; i++) { int e = (k * KometTeile + i) * 2; d.AddRange(new[] { e, e + 1, e + 2, e + 1, e + 3, e + 2 }); }
            m.kometNetz = st.Merke(new Mesh { name = "Brett Komet" }); m.kometNetz.MarkDynamic();
            m.kometNetz.vertices = m.ecken; m.kometNetz.normals = normalen; m.kometNetz.SetTriangles(d, 0); m.kometNetz.bounds = new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(2.2f, 2f, 2.2f));
            m.komet = BrettStoffe.Teil("Komet", m.go.transform, m.kometNetz, false, komet);
            return m;
        }

        const int KometTeile = 16;

        /// <summary>Zwei Lichter laufen gegenüber um das Feld.</summary>
        void LaufKomet(Marke m, float ort)
        {
            Vector3 P(List<Vector3> l, float a) { a = Mathf.Repeat(a, 1f) * l.Count; int i = (int)a % l.Count; return Vector3.Lerp(l[i], l[(i + 1) % l.Count], a - (int)a); }
            for (int k = 0; k < 2; k++)
                for (int i = 0; i < KometTeile; i++)
                {
                    float t = i / (KometTeile - 1f), a = ort + k * 0.5f - (1f - t) * 0.17f, breit = Mathf.Pow(t, 0.7f) * (t > 0.93f ? 0.55f : 1f);
                    Vector3 u = P(m.innen, a), v = P(m.aussen, a), c = (u + v) * 0.5f + Vector3.up * 0.007f; int e = (k * KometTeile + i) * 2;
                    m.ecken[e] = c + (u - v) * 0.62f * breit; m.ecken[e + 1] = c + (v - u) * 0.62f * breit;
                }
            m.kometNetz.vertices = m.ecken;
        }

        /// <summary>Leuchtender Rand um diese Felder; leer = aus.</summary>
        public void Markiere(IEnumerable<int> ziele, Color farbe)
        {
            if (land == null) return;
            var neu = new HashSet<int>();
            if (ziele != null) foreach (int i in ziele) if (felder.ContainsKey(i)) neu.Add(i);
            if (markeKante == null)
            {
                markeKante = st.Merke(st.Licht(farbe, 1500f, 0.5f, 0f)); markeFlaeche = st.Merke(st.Licht(farbe, 200f, 0.1f, 0f)); markeKomet = st.Merke(st.Licht(farbe, 3000f, 0.8f, 0f));
                if (markeKante == null) return;
            }
            markeKante.SetColor("_Farbe", farbe); markeFlaeche.SetColor("_Farbe", farbe); markeKomet.SetColor("_Farbe", Color.Lerp(farbe, Color.white, 0.45f));
            if (!neu.SetEquals(markiert)) markeAn = 0f;
            markiert.Clear(); markiert.UnionWith(neu);
            foreach (int i in neu) if (!marken.ContainsKey(i)) marken[i] = MacheMarke(felder[i], 0.155f, 0.118f, 0.028f, markeKante, markeFlaeche, markeKomet);
            foreach (var m in marken) m.Value.go.SetActive(neu.Contains(m.Key));
        }

        /// <summary>Feld unter der Maus hervorheben, -1 = keins.</summary>
        public void Zeiger(int feld)
        {
            if (land == null || feld == zeiger) return;
            zeiger = felder.ContainsKey(feld) ? feld : -1;
            if (zeigerMarke != null)
            {
                foreach (MeshRenderer r in new[] { zeigerMarke.kante, zeigerMarke.flaeche }) Destroy(r.GetComponent<MeshFilter>().sharedMesh);
                Destroy(zeigerMarke.go); zeigerMarke = null;
            }
            if (zeiger < 0) return;
            if (zeigerKante == null) { zeigerKante = st.Merke(st.Licht(new Color(1f, 0.95f, 0.82f), 900f, 0.4f, 0f)); zeigerFlaeche = st.Merke(st.Licht(new Color(1f, 0.93f, 0.78f), 130f, 0.05f, 0f)); }
            zeigerAn = 0f;
            zeigerMarke = MacheMarke(felder[zeiger], 0.105f, 0.085f, 0.032f, zeigerKante, zeigerFlaeche, null);
        }

        /// <summary>Bau-Hologramm an der Maus: was hier entstehen würde. feld = -1 blendet aus.</summary>
        public void Vorschau(Tat tat, int feld, int team)
        {
            if (land == null) return;
            if (vorschau != null && feld == vorschauFeld && tat == vorschauTat && team == vorschauTeam) return;
            vorschau?.Weg(); vorschau = null; vorschauFeld = -1;
            if (!felder.TryGetValue(feld, out BrettFeld b) || st.Katalog.hologramm == null) return;
            team = Mathf.Clamp(team, 0, 1);
            var huelle = new GameObject("Vorschau"); huelle.transform.SetParent(b.wurzel, false);
            int alt = b.besitzer; b.besitzer = team;
            switch (tat)
            {
                case Tat.Erschliessen: b.BaueFahne(huelle.transform, team, tuecher[0], out _, BrettFeld.FahneGross).transform.localPosition = b.FahnenOrt; break;
                case Tat.Dorf: b.BaueDorf(huelle.transform, team, 3); break;
                case Tat.Burg: b.BaueBurg(huelle.transform, team); break;
                case Tat.Hafen: b.BaueHafen(huelle.transform, team); break;
                case Tat.Wunder: b.BaueWunder(huelle.transform, team, Mathf.Clamp(b.wunder + 1, 1, 3)); break;
                case Tat.Ritter: b.BaueRitter(huelle.transform, team).transform.localPosition = b.RitterOrt(b.ritter.Count, b.ritter.Count + 1); break;
            }
            b.besitzer = alt;
            if (huelle.transform.childCount > 0)
            {
                vorschauFuss = Fuss(huelle); vorschauHoch = BrettStoffe.Hoch(huelle) + b.wurzel.position.y - vorschauFuss;
                vorschau = st.Holo(huelle, Color.Lerp(Mass.TeamLicht[team], Mass.Holo, 0.35f), b.wurzel);
                vorschauFeld = feld; vorschauTat = tat; vorschauTeam = team; vorschauZeit = 0f;
            }
            huelle.SetActive(false); Destroy(huelle);
        }

        static float Fuss(GameObject g)
        {
            float y = 1e9f; foreach (Transform t in g.transform) y = Mathf.Min(y, t.position.y);
            return y < 1e8f ? y : g.transform.position.y;
        }

        /// <summary>Leuchtender Bogenpfeil von Feld zu Feld (Ziehen oder Angriff). von = -1 blendet aus.</summary>
        public void Pfeil(int von, int nach, Color farbe)
        {
            if (land == null) return;
            bool an = von != nach && felder.ContainsKey(von) && felder.ContainsKey(nach);
            pfeilVon = an ? von : -1; pfeilNach = an ? nach : -1;
            if (!an) { if (pfeil != null) pfeil.SetActive(false); return; }
            if (pfeil == null)
            {
                pfeilStoff = st.Merke(st.Licht(farbe, 1300f, 0.55f, 0f)); pfeilNetz = st.Merke(new Mesh { name = "Brett Pfeil" }); pfeilNetz.MarkDynamic();
                pfeil = BrettStoffe.Teil("Pfeil", wurzel, pfeilNetz, false, pfeilStoff).gameObject;
            }
            if (pfeilStoff != null) pfeilStoff.SetColor("_Farbe", farbe);
            pfeil.SetActive(true); ZeichnePfeil();
        }

        void ZeichnePfeil()
        {
            Vector3 A(int f) { Vector3 p = transform.InverseTransformPoint(Ort(f)); p.y += 0.12f; return p; }
            Vector3 a = A(pfeilVon), b = A(pfeilNach); float weit = new Vector2(b.x - a.x, b.z - a.z).magnitude, hoch = 0.42f + 0.16f * weit;
            Vector3 quer = Vector3.Cross(Vector3.up, new Vector3(b.x - a.x, 0f, b.z - a.z)).normalized;
            Vector3 P(float t) => Vector3.Lerp(a, b, t) + Vector3.up * (4f * hoch * t * (1f - t));
            pEcken.Clear(); pNormalen.Clear(); pDreiecke.Clear();
            void Stueck(float t0, float t1, float b0, float b1)
            {
                int e = pEcken.Count; Vector3 p = P(t0), q = P(t1), n = Vector3.Cross(q - p, quer).normalized; if (n.y < 0f) n = -n;
                pEcken.Add(p - quer * b0); pEcken.Add(p + quer * b0); pEcken.Add(q - quer * b1); pEcken.Add(q + quer * b1);
                for (int i = 0; i < 4; i++) pNormalen.Add(n);
                pDreiecke.AddRange(new[] { e, e + 2, e + 1, e + 1, e + 2, e + 3 });
            }
            const float spitze = 0.84f; int zahl = Mathf.Max(5, Mathf.RoundToInt(weit * 5f)); float lauf = Mathf.Repeat(zeit * 1.3f, 1f);
            for (int i = -1; i < zahl; i++)
            {
                float t0 = (i + lauf) / zahl * spitze, t1 = t0 + 0.62f / zahl * spitze;
                t0 = Mathf.Clamp(t0, 0.03f, spitze - 0.015f); t1 = Mathf.Clamp(t1, 0.03f, spitze - 0.015f); if (t1 - t0 < 0.004f) continue;
                for (int k = 0; k < 3; k++) { float u = Mathf.Lerp(t0, t1, k / 3f), v = Mathf.Lerp(t0, t1, (k + 1) / 3f); Stueck(u, v, 0.022f + 0.026f * u, 0.022f + 0.026f * v); }
            }
            float s = 1f + 0.08f * Mathf.Sin(zeit * 5f);
            for (int k = 0; k < 4; k++) Stueck(Mathf.Lerp(spitze, 1f, k / 4f), Mathf.Lerp(spitze, 1f, (k + 1) / 4f), 0.125f * s * (1f - k / 4f), 0.125f * s * (1f - (k + 1) / 4f));
            pfeilNetz.Clear(); pfeilNetz.SetVertices(pEcken); pfeilNetz.SetNormals(pNormalen); pfeilNetz.SetTriangles(pDreiecke, 0); pfeilNetz.RecalculateBounds();
        }

        void ZeichenTick(float dt)
        {
            foreach (var p in felder)
            {
                float ziel = p.Key == zeiger ? 0.032f : 0f;
                if (!entsteht && p.Value.hebung != ziel) p.Value.hebung = Mathf.MoveTowards(p.Value.hebung, ziel, dt * 0.28f);
            }
            if (markiert.Count > 0 && markeKante != null)
            {
                markeAn = Mathf.MoveTowards(markeAn, 1f, dt * 4f);
                float puls = 0.5f + 0.5f * Mathf.Sin(zeit * 3.1f);
                markeKante.SetFloat("_Staerke", markeAn * (1150f + 550f * puls)); markeFlaeche.SetFloat("_Staerke", markeAn * (150f + 110f * puls)); markeKomet.SetFloat("_Staerke", markeAn * 3000f);
                foreach (int i in markiert) if (marken.TryGetValue(i, out Marke m) && m.kometNetz != null) LaufKomet(m, zeit * 0.22f + i * 0.13f);
            }
            if (zeigerMarke != null && zeigerKante != null)
            {
                zeigerAn = Mathf.MoveTowards(zeigerAn, 1f, dt * 7f);
                zeigerKante.SetFloat("_Staerke", 900f * zeigerAn); zeigerFlaeche.SetFloat("_Staerke", 150f * zeigerAn);
            }
            if (vorschau != null)
            {
                vorschauZeit += dt; float t = Mathf.Clamp01(vorschauZeit / 0.35f);
                vorschau.Oben = t < 1f ? vorschauFuss + (vorschauHoch + 0.06f) * (1f - (1f - t) * (1f - t)) : 999f;
                vorschau.Staerke = 230f + 45f * Mathf.Sin(vorschauZeit * 3.4f);
            }
            if (pfeilVon >= 0 && pfeil != null) ZeichnePfeil();
        }
    }
}
