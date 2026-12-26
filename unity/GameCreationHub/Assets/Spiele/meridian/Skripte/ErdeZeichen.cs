using System;
using System.Collections.Generic;
using Basis.Hub;
using Spiele.Meridian.Regeln;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spiele.Meridian
{
    /// <summary>Was auf der Erde gezeichnet wird: Farben der Besitzer, Auswahl und Ziele, Regionsgrenzen, Seewege, Pfeile, Sonne und Nacht, Sturm, Vulkane.</summary>
    public sealed partial class Erde
    {
        static readonly int Farbe = Shader.PropertyToID("_Farbe"), Nits = Shader.PropertyToID("_Nits"), Tempo = Shader.PropertyToID("_Tempo"), Muster = Shader.PropertyToID("_Muster"),
            Sonne = Shader.PropertyToID("_Sonne"), Finster = Shader.PropertyToID("_Finster"), Grund = Shader.PropertyToID("_BaseColor"), Glut = Shader.PropertyToID("_EmissiveColor"), Kraft = Shader.PropertyToID("_Kraft");

        static readonly Color SeewegFarbe = new Color(1f, 0.90f, 0.66f), GrenzFarbe = new Color(1f, 0.84f, 0.52f), Bernstein = new Color(1f, 0.62f, 0.16f);

        sealed class Band { public MeshRenderer bild; public Color farbe; public float nits, muster, tempo; public Color istFarbe; public float istNits = -1f, istMuster = -1f, istTempo; }
        sealed class Umriss { public Band band; public Color farbe; public float nits, blitz; public Color blitzFarbe; }

        Material nachtStoff, nachtVoll;
        /// <summary>Helligkeit der Stadtlichter in Nits. Weiß liegt bei etwa 80.</summary>
        const float Stadtlicht = 120f;
        float nachtRegler = -1f, lichtRegler = -1f, hauptVoll, randVoll;
        MaterialPropertyBlock block;
        Band[] seeband;
        Band grenzen;
        readonly Dictionary<int, Umriss> umrisse = new Dictionary<int, Umriss>();
        readonly HashSet<int> ziele = new HashSet<int>();
        Color zielFarbe;
        int zeiger = -1, auswahl = -1, dunkelGebiet = -1;
        Color auswahlFarbe = Mass.Gold;
        float sonneIst, sonneZiel, finsterIst, finsterZiel;
        bool sonneDa;
        Weltlage lage = Weltlage.Ruhig, lageDann = Weltlage.Ruhig;
        int[] lageOrt = new int[0], lageOrtDann = new int[0];
        readonly List<Transform> stuerme = new List<Transform>();
        readonly List<Material> sturmStoffe = new List<Material>();
        readonly List<float> sturmKraft = new List<float>();
        MeshRenderer pfeilBild;
        Mesh pfeilNetz;
        float rauchIn = 1f;

        /// <summary>Länge, über der die Sonne gerade steht (wandert weich).</summary>
        public float SonnenLaenge => sonneIst;
        /// <summary>Solange gesetzt, bestimmt das den Stand der Sonne statt der Partie (Zeitraffer).</summary>
        public System.Func<float> sonneWie;

        // ---------- Aufbau ----------

        void BaueZeichen()
        {
            block = new MaterialPropertyBlock();
            Katalog k = Katalog.Da;
            var linien = new List<Vector2[]>();
            for (int g = 0; g < stuecke.Length; g++) foreach (Vector2[] u in stuecke[g].umrisse) Regionsgrenze(g, u, linien);
            grenzen = NeuesBand("Regionsgrenzen", linien, 0.034f, 0.010f, Wurzel);
            Setze(grenzen, GrenzFarbe, 30f, 0f, 0f);
            seeband = new Band[wege.Count];
            for (int i = 0; i < seeband.Length; i++) seeband[i] = NeuesBand("Seeweg " + i, new List<Vector2[]> { Glaette(wege[i]) }, 0.075f, 0.022f, Wurzel);
            for (int i = 0; i < WeltDaten.Vulkan.Length && k.vulkan != null; i++)
            {
                int g = WeltDaten.Vulkan[i];
                GameObject v = Instantiate(k.vulkan, stuecke[g].halter);
                v.name = "Vulkan"; v.SetActive(true);
                var o = new Vector2(WeltDaten.VulkanOrt[i * 2], WeltDaten.VulkanOrt[i * 2 + 1]);
                Klebe(v.transform, o.x, o.y, Boden(o) - 0.012f, i * 47f, 14f, 0.6f);
                stuecke[g].vulkan = v.transform;
            }
            var p = new GameObject("Pfeil");
            p.transform.SetParent(Wurzel, false);
            pfeilNetz = new Mesh { name = "Pfeil" };
            pfeilNetz.MarkDynamic();
            p.AddComponent<MeshFilter>().sharedMesh = pfeilNetz;
            pfeilBild = p.AddComponent<MeshRenderer>();
            pfeilBild.sharedMaterial = k.band;
            pfeilBild.shadowCastingMode = ShadowCastingMode.Off;
            pfeilBild.enabled = false;
            MaleSeewege();
        }

        /// <summary>Stücke des Umrisses, hinter denen eine andere Region liegt.</summary>
        void Regionsgrenze(int g, Vector2[] u, List<Vector2[]> linien)
        {
            var zug = new List<Vector2>();
            for (int i = 0; i <= u.Length; i++)
            {
                Vector2 a = u[i % u.Length], b = u[(i + 1) % u.Length], h = (a + b) * 0.5f, d = b - a;
                float c = Mathf.Max(0.05f, Mathf.Cos(h.y * Mathf.Deg2Rad));
                Vector2 r = new Vector2(d.y, -d.x * c).normalized;
                bool grenze = false;
                Vector2 innen = Vector2.zero;
                for (int s = -1; s <= 1; s += 2)
                    for (float w = 0.3f; w < 0.75f; w += 0.2f)
                    {
                        int da = wo[Bildpunkt(h.x + r.x * s * w / c, h.y + r.y * s * w)] - 1;
                        if (da >= 0 && da != g && Welt.Region(da) != Welt.Region(g)) { grenze = true; innen = new Vector2(-r.x * s / c, -r.y * s) * 0.24f; }
                    }
                if (grenze && i < u.Length)
                {
                    if (zug.Count == 0) zug.Add(a + innen);
                    zug.Add(b + innen);
                }
                else { if (zug.Count > 1) linien.Add(zug.ToArray()); zug.Clear(); }
            }
        }

        /// <summary>Seewege haben wenige Punkte: dichter setzen, damit sie der Kugel folgen.</summary>
        static Vector2[] Glaette(Vector2[] p)
        {
            var l = new List<Vector2>();
            for (int i = 0; i + 1 < p.Length; i++)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(Gestalt.Winkel(p[i], p[i + 1]) / 1.2f));
                for (int k = 0; k < n; k++) l.Add(Gestalt.Zwischen(p[i], p[i + 1], k / (float)n));
            }
            l.Add(p[p.Length - 1]);
            return l.ToArray();
        }

        /// <summary>Streifen entlang von Linien. breit und hoehe in Einheiten, hoehe über dem Boden.</summary>
        Band NeuesBand(string name, List<Vector2[]> linien, float breit, float hoehe, Transform eltern, bool geschlossen = false)
        {
            var punkt = new List<float>(); var norm = new List<float>(); var uv = new List<Vector4>(); var ecken = new List<int>();
            float grad = breit * 0.5f / Mass.Radius * Mathf.Rad2Deg;
            foreach (Vector2[] l in linien)
            {
                int n = l.Length, m = geschlossen ? n + 1 : n, ab = punkt.Count / 3;
                float lang = 0f;
                for (int i = 0; i < m; i++)
                {
                    Vector2 p = l[i % n], vor = geschlossen ? l[(i + n - 1) % n] : l[Mathf.Max(0, i - 1)], nach = geschlossen ? l[(i + 1) % n] : l[Mathf.Min(n - 1, i + 1)];
                    float c = Mathf.Max(0.04f, Mathf.Cos(p.y * Mathf.Deg2Rad)), dl = Mathf.DeltaAngle(vor.x, nach.x) * c, db = nach.y - vor.y;
                    Vector2 q = new Vector2(db, -dl).normalized * grad;
                    if (i > 0) lang += Gestalt.Winkel(l[i - 1], p) * Mathf.Deg2Rad * Mass.Radius;
                    // Auf dem Land die Höhe der Platte nehmen, sonst taucht das Band an der Küste ein
                    float h = Mathf.Max(Boden(p), Mathf.Max(Boden(new Vector2(p.x + q.x / c, p.y + q.y)), Boden(new Vector2(p.x - q.x / c, p.y - q.y)))) + hoehe;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        punkt.Add(p.x + q.x * s / c); punkt.Add(Mathf.Clamp(p.y + q.y * s, -89.9f, 89.9f)); punkt.Add(h);
                        norm.Add(0f); norm.Add(0f); norm.Add(1f);
                        uv.Add(new Vector4(lang, s * 0.5f + 0.5f, 0f, 0f));
                    }
                    if (i == 0 || Mathf.Abs(l[i - 1].x - p.x) > 180f) continue;
                    int a = ab + (i - 1) * 2;
                    ecken.Add(a); ecken.Add(a + 1); ecken.Add(a + 3); ecken.Add(a); ecken.Add(a + 3); ecken.Add(a + 2);
                }
            }
            var teil = new Netzteil(name, punkt, norm, uv, false, ecken.ToArray());
            if (Flach > 0f) { teil.Rechne(Flach); teil.Lade(); }
            teile.Add(teil);
            var go = new GameObject(name);
            go.transform.SetParent(eltern, false);
            go.AddComponent<MeshFilter>().sharedMesh = teil.netz;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Katalog.Da.band;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.enabled = Katalog.Da.band != null;
            return new Band { bild = r };
        }

        void Setze(Band b, Color farbe, float nits, float muster, float tempo)
        {
            if (b.istNits == nits && b.istFarbe == farbe && b.istMuster == muster && b.istTempo == tempo) return;
            b.istNits = nits; b.istFarbe = farbe; b.istMuster = muster; b.istTempo = tempo;
            bool an = nits > 0.05f && Katalog.Da.band != null;
            if (b.bild.enabled != an) b.bild.enabled = an;
            if (!an) return;
            Faerbe(b.bild, farbe, nits, muster, tempo);
        }

        void Faerbe(Renderer r, Color farbe, float nits, float muster, float tempo)
        {
            block.Clear();
            block.SetColor(Farbe, farbe); block.SetFloat(Nits, nits); block.SetFloat(Muster, muster); block.SetFloat(Tempo, tempo);
            r.SetPropertyBlock(block);
        }

        // ---------- Besitzer ----------

        static Color Landfarbe(int spieler) => spieler < 0 ? Mass.Frei : Mass.Karte[spieler % 6];
        static Color Lichtfarbe(int spieler) => spieler < 0 ? Mass.Gold : Mass.Licht[spieler % 6];

        public void Besitzer(int gebiet, int spieler, bool sofort)
        {
            Bereit();
            Stueck s = stuecke[gebiet];
            Color neu = Landfarbe(spieler);
            if (s.farbeZiel == neu && !sofort) return;
            s.farbeZiel = neu;
            if (sofort) { s.farbe = neu; s.wechsel = 1f; s.land.SetColor(Grund, neu); return; }
            s.wechsel = 0f;
            Blitz(gebiet, Lichtfarbe(spieler));
        }

        /// <summary>Alle Besitzer, dazu Sonne und Weltlage.</summary>
        public void Zeige(Spielstand s, bool sofort)
        {
            Bereit();
            for (int g = 0; g < stuecke.Length; g++) Besitzer(g, s.gebiete[g].besitzer, sofort);
            Wetter(s, sofort);
        }

        /// <summary>Kurzes Aufleuchten eines Gebiets.</summary>
        public void Blitz(int gebiet, Color farbe) { Umriss u = HoleUmriss(gebiet); u.blitz = 1f; u.blitzFarbe = farbe; }

        // ---------- Auswahl ----------

        /// <summary>Gebiet unter der Maus, -1 = keins.</summary>
        public void Zeiger(int gebiet) { zeiger = gebiet; }
        public void Auswahl(int gebiet, Color farbe) { auswahl = gebiet; auswahlFarbe = farbe; }
        /// <summary>Gebiete, die man jetzt anklicken kann. null = keine.</summary>
        public void Ziele(IEnumerable<int> gebiete, Color farbe) { ziele.Clear(); zielFarbe = farbe; if (gebiete != null) foreach (int g in gebiete) ziele.Add(g); }

        Umriss HoleUmriss(int g)
        {
            Bereit();
            if (umrisse.TryGetValue(g, out Umriss u)) return u;
            u = new Umriss { band = NeuesBand("Umriss " + g, stuecke[g].umrisse, 0.085f, 0.014f, stuecke[g].halter, true) };
            Setze(u.band, Color.white, 0f, 0f, 0f);
            umrisse[g] = u;
            return u;
        }

        // ---------- Wege und Pfeile ----------

        /// <summary>Punkt auf dem Bogen von a nach b, im Raum der Erde. bogen = Höhe in der Mitte.</summary>
        public Vector3 Bahn(Vector2 a, Vector2 b, float k, float bogen, out Vector3 oben)
        {
            Vector2 p = Flach > 0.5f && Mathf.Abs(a.x - b.x) < 180f ? Vector2.Lerp(a, b, k) : Gestalt.Zwischen(a, b, k);
            float h = Mathf.Lerp(Boden(a), Boden(b), k);
            h = Mathf.Max(h, Boden(p)) + Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * bogen;
            Gestalt.Ort(p.x, p.y, h, Flach, out Vector3 ort, out _, out _, out oben);
            return ort;
        }

        /// <summary>Leuchtender Pfeil über Gebiete hinweg. weg null = kein Pfeil.</summary>
        public void Pfeil(int[] weg, Color farbe)
        {
            Bereit();
            if (weg == null || weg.Length < 2 || Katalog.Da.band == null) { pfeilBild.enabled = false; return; }
            var orte = new List<Vector3>(); var uv = new List<Vector4>(); var ecken = new List<int>(); var norm = new List<Vector3>();
            var linie = new List<Vector3>(); var hoch2 = new List<Vector3>();
            for (int i = 0; i + 1 < weg.Length; i++)
            {
                Vector2 a = Platz(weg[i], 0), b = Platz(weg[i + 1], 0);
                float w = Gestalt.Winkel(a, b), hoehe = weg.Length > 2 ? 0.12f : Mathf.Clamp(w * 0.013f, 0.16f, 1.5f);
                int n = Mathf.Clamp(Mathf.CeilToInt(w / 1.5f), 10, 70);
                for (int k = i == 0 ? 0 : 1; k <= n; k++) { Vector3 p = Bahn(a, b, k / (float)n, hoehe, out Vector3 o); linie.Add(p + o * 0.06f); hoch2.Add(o); }
            }
            float lang = 0f;
            var laengen = new List<float>();
            for (int i = 0; i < linie.Count; i++) { if (i > 0) lang += Vector3.Distance(linie[i], linie[i - 1]); laengen.Add(lang); }
            float vorn = 0.24f * Massstab, spitze = Mathf.Min(0.30f * Massstab, lang * 0.4f), ende = lang - 0.10f;
            for (int i = 0; i < linie.Count; i++)
            {
                Vector3 vor = (linie[Mathf.Min(linie.Count - 1, i + 1)] - linie[Mathf.Max(0, i - 1)]).normalized, quer = Vector3.Cross(hoch2[i], vor).normalized;
                float l = laengen[i], breit = l < vorn ? 0f : l > ende ? 0f : l > ende - spitze ? 0.20f * (ende - l) / spitze : 0.075f * Mathf.Clamp01((l - vorn) / 0.3f + 0.3f);
                breit *= Massstab;
                for (int s = -1; s <= 1; s += 2) { orte.Add(linie[i] + quer * (breit * s)); norm.Add(hoch2[i]); uv.Add(new Vector4(l, s * 0.5f + 0.5f, 0f, 0f)); }
                if (i == 0 || Vector3.Distance(linie[i], linie[i - 1]) > 3f) continue;
                int e = (i - 1) * 2;
                ecken.Add(e); ecken.Add(e + 1); ecken.Add(e + 3); ecken.Add(e); ecken.Add(e + 3); ecken.Add(e + 2);
            }
            pfeilNetz.Clear();
            pfeilNetz.SetVertices(orte); pfeilNetz.SetNormals(norm); pfeilNetz.SetUVs(0, uv); pfeilNetz.SetTriangles(ecken, 0);
            pfeilNetz.RecalculateBounds();
            pfeilBild.enabled = true;
            Faerbe(pfeilBild, farbe, 210f, 2f, 1.3f);
        }

        // ---------- Weltlage ----------

        public void Wetter(Spielstand s, bool sofort)
        {
            Bereit();
            sonneZiel = s.sonne;
            if (sofort || !sonneDa) { sonneIst = sonneZiel; sonneDa = true; }
            finsterZiel = s.lage == Weltlage.Finsternis ? 1f : 0f;
            if (sofort) finsterIst = finsterZiel;
            lage = s.lage; lageDann = s.lageDann; lageOrt = s.lageOrt; lageOrtDann = s.lageOrtDann;
            if (dunkelGebiet != s.verdunkelt)
            {
                if (dunkelGebiet >= 0) Schleier(dunkelGebiet, nachtStoff);
                dunkelGebiet = s.verdunkelt;
                if (dunkelGebiet >= 0) Schleier(dunkelGebiet, nachtVoll);
            }
            MaleSeewege();
            Stuerme();
        }

        void Schleier(int g, Material m)
        {
            if (nachtStoff == null) return;
            Material[] l = stuecke[g].bild.sharedMaterials;
            l[2] = m;
            stuecke[g].bild.sharedMaterials = l;
        }

        void MaleSeewege()
        {
            for (int i = 0; i < seeband.Length; i++)
            {
                bool zu = lage == Weltlage.Sturm && Array.IndexOf(lageOrt, i) >= 0, bald = lageDann == Weltlage.Sturm && Array.IndexOf(lageOrtDann, i) >= 0;
                if (zu) Setze(seeband[i], Mass.Gefahr, 26f, 1f, 0f);
                else if (bald) Setze(seeband[i], Bernstein, 95f, 1f, 0.12f);
                else Setze(seeband[i], SeewegFarbe, 62f, 1f, 0.12f);
            }
        }

        void Stuerme()
        {
            int n = lage == Weltlage.Sturm && Katalog.Da.wirbel != null ? lageOrt.Length : 0;
            while (stuerme.Count < n)
            {
                var m = new Material(Katalog.Da.wirbel);
                var go = new GameObject("Sturm");
                go.transform.SetParent(Wurzel, false);
                go.AddComponent<MeshFilter>().sharedMesh = Scheibe();
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                stuerme.Add(go.transform); sturmStoffe.Add(m); sturmKraft.Add(0f);
                Klebe(go.transform, 0f, 0f, 0.2f);
            }
            for (int i = 0; i < n; i++)
            {
                Vector2[] w = wege[lageOrt[i]];
                Vector2 p = w.Length > 2 ? w[w.Length / 2] : Gestalt.Zwischen(w[0], w[w.Length - 1], 0.5f);
                Haftend h = haftend.Find(x => x.t == stuerme[i]);
                h.laenge = p.x; h.breite = p.y; h.hoehe = 0.20f; h.groesse = 1.7f;
                Hefte(h);
            }
        }

        static Mesh scheibe;
        /// <summary>Flache Scheibe, leicht gewölbt wie die Erde darunter.</summary>
        static Mesh Scheibe()
        {
            if (scheibe != null) return scheibe;
            const int n = 32, ringe = 5;
            var p = new List<Vector3> { Vector3.zero }; var u = new List<Vector2> { new Vector2(0.5f, 0.5f) }; var e = new List<int>();
            for (int r = 1; r <= ringe; r++)
                for (int i = 0; i < n; i++)
                {
                    float w = i * Mathf.PI * 2f / n, k = r / (float)ringe * 0.5f;
                    p.Add(new Vector3(Mathf.Cos(w) * k, -k * k * 0.17f, Mathf.Sin(w) * k)); u.Add(new Vector2(0.5f + Mathf.Cos(w) * k, 0.5f + Mathf.Sin(w) * k));
                    int a = 1 + (r - 1) * n + i, b = 1 + (r - 1) * n + (i + 1) % n;
                    if (r == 1) { e.Add(0); e.Add(b); e.Add(a); }
                    else { int c = a - n, d = b - n; e.Add(c); e.Add(b); e.Add(a); e.Add(c); e.Add(d); e.Add(b); }
                }
            scheibe = new Mesh { name = "Scheibe" };
            scheibe.SetVertices(p); scheibe.SetUVs(0, u); scheibe.SetTriangles(e, 0);
            scheibe.RecalculateNormals(); scheibe.RecalculateBounds();
            return scheibe;
        }

        /// <summary>Öffnung eines Vulkans, für Effekt.Vulkan. false = hier steht keiner.</summary>
        public bool Krater(int gebiet, out Vector3 ort, out Vector3 oben)
        {
            Bereit();
            Transform v = stuecke[gebiet].vulkan;
            ort = v == null ? Ort(gebiet) : v.position + v.up * (0.29f * v.localScale.y);
            oben = v == null ? Oben(gebiet) : v.up;
            return v != null;
        }

        // ---------- Je Bild ----------

        void Update()
        {
            if (!fertig) return;
            float dt = Time.deltaTime, uhr = Time.time, atem = 0.5f + 0.5f * Mathf.Sin(uhr * 4.2f);
            int region = zeiger < 0 ? -1 : Welt.Region(zeiger);
            for (int g = 0; g < stuecke.Length; g++)
            {
                Stueck s = stuecke[g];
                bool ziel = ziele.Contains(g);
                s.hebZiel = g == auswahl ? 0.075f : g == zeiger ? 0.055f : ziel ? 0.022f : 0f;
                if (Mathf.Abs(s.heb - s.hebZiel) > 0.0003f || s.heb > 0f)
                {
                    s.heb = Mathf.Lerp(s.heb, s.hebZiel, 1f - Mathf.Exp(-14f * dt));
                    if (s.heb < 0.0004f && s.hebZiel == 0f) s.heb = 0f;
                    Gestalt.Ort(s.plaetze[0].x, s.plaetze[0].y, 0f, Flach, out _, out _, out _, out Vector3 oben);
                    s.halter.localPosition = oben * s.heb;
                }
                if (s.wechsel < 1f)
                {
                    s.wechsel = Mathf.Min(1f, s.wechsel + dt / 0.7f);
                    s.farbe = Color.Lerp(s.farbe, s.farbeZiel, s.wechsel * s.wechsel);
                    if (s.wechsel >= 1f) s.farbe = s.farbeZiel;
                    s.land.SetColor(Grund, s.farbe);
                }
                Color e = Color.black;
                if (g == zeiger) e += s.farbe * 13f; else if (Welt.Region(g) == region) e += s.farbe * 4f;
                if (g == auswahl) e += auswahlFarbe * (9f + 6f * atem);
                if (ziel) e += zielFarbe * (4f + 8f * atem);
                if (lage == Weltlage.Aufschwung && lageOrt.Length > 0 && Welt.Region(g) == lageOrt[0]) e += Mass.Gold * (3f + 3f * Mathf.Sin(uhr * 1.6f));
                if (umrisse.TryGetValue(g, out Umriss u))
                {
                    u.blitz = Mathf.MoveTowards(u.blitz, 0f, dt / 1.1f);
                    e += u.blitzFarbe * (46f * u.blitz * u.blitz);
                }
                if (g == auswahl || ziel || g == zeiger && umrisse.ContainsKey(g) || u != null)
                {
                    if (u == null) u = HoleUmriss(g);
                    Color f = g == auswahl ? auswahlFarbe : ziel ? zielFarbe : g == zeiger ? Color.white : u.blitzFarbe;
                    float nits = g == auswahl ? 260f : ziel ? 110f + 90f * atem : g == zeiger ? 60f : 0f;
                    if (u.blitz * 400f > nits) { nits = u.blitz * 400f; f = u.blitzFarbe; }
                    Setze(u.band, f, nits, 0f, 0f);
                }
                if (e != s.glut) { s.glut = e; e.a = 1f; s.land.SetColor(Glut, e); s.kante.SetColor(Glut, e * 0.8f); }
            }

            if (sonneWie != null) { sonneZiel = sonneWie(); finsterZiel = 0f; }
            sonneIst += Mathf.DeltaAngle(sonneIst, sonneZiel) * (1f - Mathf.Exp(-1.6f * dt));
            finsterIst = Mathf.MoveTowards(finsterIst, finsterZiel, dt / 2.2f);
            if (nachtStoff != null)
            {
                nachtStoff.SetFloat(Sonne, sonneIst); nachtStoff.SetFloat(Finster, finsterIst);
                nachtVoll.SetFloat(Sonne, sonneIst);
                float n = Mathf.Clamp(HubWerte.Zahl("nacht", 1f), 0f, 1.3f);
                if (n != nachtRegler)
                {
                    nachtRegler = n;
                    foreach (Material m in new[] { nachtStoff, nachtVoll }) { m.SetFloat("_Dichte", 0.56f * n); m.SetFloat("_Stadt", Stadtlicht * n); }
                }
            }
            Katalog kat = Katalog.Da;
            float hell = Mathf.Max(0f, HubWerte.Zahl("licht", 1f));
            if (hell != lichtRegler)
            {
                if (lichtRegler < 0f) { hauptVoll = kat.hauptlicht == null ? 0f : kat.hauptlicht.intensity; randVoll = kat.randlicht == null ? 0f : kat.randlicht.intensity; }
                lichtRegler = hell;
                if (kat.hauptlicht != null) kat.hauptlicht.intensity = hauptVoll * hell;
                if (kat.randlicht != null) kat.randlicht.intensity = randVoll * hell;
            }
            for (int i = 0; i < stuerme.Count; i++)
            {
                bool an = lage == Weltlage.Sturm && i < lageOrt.Length;
                sturmKraft[i] = Mathf.MoveTowards(sturmKraft[i], an ? 1f : 0f, dt / 1.5f);
                if (stuerme[i].gameObject.activeSelf != sturmKraft[i] > 0f) stuerme[i].gameObject.SetActive(sturmKraft[i] > 0f);
                sturmStoffe[i].SetFloat(Kraft, sturmKraft[i]);
            }
            Umgebung();

            // Der Vulkan der nächsten Runde raucht schon
            rauchIn -= dt;
            if (rauchIn <= 0f)
            {
                rauchIn = 0.55f;
                if (lageDann == Weltlage.Vulkan && lageOrtDann.Length > 0 && Zugewandt(lageOrtDann[0]) > 0f && Krater(lageOrtDann[0], out Vector3 ort, out Vector3 oben)) Effekt.Rauch(ort, oben, 0.16f * Massstab, 2.6f);
            }
        }

        /// <summary>Messingring und Sonnenarm: folgen der Drehung, versinken beim Ausrollen im Boden.</summary>
        void Umgebung()
        {
            Katalog k = Katalog.Da;
            float weg = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Flach * 1.6f)) * -17.5f;
            if (k.gestell != null) k.gestell.position = new Vector3(0f, weg, 0f);
            if (k.sonnenarm == null) return;
            Gestalt.Ort(sonneIst, 0f, 0f, 0f, out _, out _, out _, out Vector3 dahin);
            dahin = Wurzel.rotation * dahin;
            k.sonnenarm.position = new Vector3(0f, weg, 0f);
            if (Flach < 0.3f) k.sonnenarm.rotation = Quaternion.Euler(0f, Mathf.Atan2(dahin.x, dahin.z) * Mathf.Rad2Deg, 0f);
        }
    }
}
