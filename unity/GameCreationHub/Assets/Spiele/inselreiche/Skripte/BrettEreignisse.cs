using System;
using System.Collections;
using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    // Abläufe: Bau-Hologramm, Ernte, Ritter, Eroberung, Brand und der Auftritt der Insel.
    public sealed partial class Brett
    {
        bool entsteht;

        // ---------- Ablaufhelfer ----------

        /// <summary>Lässt einen Ablauf samt Unterabläufen laufen. Ein Fehler beendet ihn, hält aber nie das Spiel an.</summary>
        static IEnumerator Sicher(IEnumerator e)
        {
            var stapel = new Stack<IEnumerator>(); stapel.Push(e);
            while (stapel.Count > 0)
            {
                bool weiter; object jetzt = null;
                try { weiter = stapel.Peek().MoveNext(); if (weiter) jetzt = stapel.Peek().Current; }
                catch (Exception x) { Debug.LogException(x); yield break; }
                if (!weiter) { stapel.Pop(); continue; }
                if (jetzt is IEnumerator innen) { stapel.Push(innen); continue; }
                yield return null;
            }
        }

        static IEnumerator Zugleich(IEnumerable<IEnumerator> alle)
        {
            var l = new List<IEnumerator>(); foreach (IEnumerator e in alle) l.Add(Sicher(e));
            while (true) { l.RemoveAll(e => !e.MoveNext()); if (l.Count == 0) yield break; yield return null; }
        }

        static IEnumerator Lauf(float dauer, Action<float> tue)
        {
            for (float t = 0f; t < dauer; t += Time.deltaTime) { tue(t / dauer); yield return null; }
            tue(1f);
        }

        static IEnumerator Warte(float s) { for (float t = 0f; t < s; t += Time.deltaTime) yield return null; }
        static float Aus(float t) { t = 1f - Mathf.Clamp01(t); return 1f - t * t * t; }
        static float Feder(float t) => t >= 1f ? 1f : 1f - Mathf.Exp(-6f * t) * Mathf.Cos(t * 13f) * (1f - t);

        /// <summary>Spielt ein Ereignis ab (Bauen, Ritter, Eroberung, Ernte, verbranntes Feld). Unbekannte ignorieren. tempo 1 = normal, 3 = Rückblick.</summary>
        public IEnumerator Spiele(Ereignis e, float tempo)
        {
            if (e == null || land == null) yield break;
            tempo = Mathf.Max(0.1f, tempo);
            if (e.was == Was.WetterWechsel) { wetter = e.wetter; yield break; }
            IEnumerator a = Ablauf(e, tempo);
            if (a == null) yield break;
            a = Sicher(a);
            while (a.MoveNext()) yield return null;
            if (land != null) Nachziehen();
        }

        IEnumerator Ablauf(Ereignis e, float tempo)
        {
            felder.TryGetValue(e.feld, out BrettFeld b); felder.TryGetValue(e.von, out BrettFeld von);
            switch (e.was)
            {
                case Was.Ernte: return Ernte(e, tempo);
                case Was.Erschlossen: return b == null ? null : Erschliesse(b, e.team, tempo);
                case Was.DorfGebaut: case Was.BurgGebaut: case Was.HafenGebaut: case Was.WunderGebaut: return b == null ? null : Baue(b, e, tempo);
                case Was.RitterAusgebildet: return b == null ? null : BildeAus(b, tempo);
                case Was.RitterGezogen: return b == null || von == null ? null : Ziehe(von, b, e.anzahl, tempo);
                case Was.Kampf: case Was.DrachenKampf: return Zugleich(new[] { Falle(von, e.verluste, tempo), Falle(e.was == Was.Kampf ? b : null, e.verluste2, tempo) });
                case Was.BlitzSchlag: return Falle(b, 1, tempo);
                case Was.FeldErobert: case Was.DracheGezaehmt: return b == null ? null : Erobere(b, von, e, tempo);
                case Was.FeldVerbrannt: return b == null ? null : Verbrenne(b, e, tempo);
                default: return null;
            }
        }

        Mesh Tuch(BrettFeld b) => tuecher[b.feld.nummer % tuecher.Length];

        // ---------- Bauen ----------

        /// <summary>Erst steht das Teil als Licht da, dann wächst das echte von unten nach und setzt sich mit einer Feder.</summary>
        IEnumerator BauHolo(GameObject echt, int team, float tempo, Ton ton, float radius)
        {
            if (echt == null) yield break;
            Vector3 gross = echt.transform.localScale, ort = echt.transform.position; float fuss = echt.transform.childCount > 0 && echt.name == "Dorf" ? Fuss(echt) : ort.y, hoch = Mathf.Max(0.12f, BrettStoffe.Hoch(echt) * gross.y + ort.y - fuss) + 0.02f, dauer = 1.4f / tempo;
            if (echt.name == "Dorf") ort = echt.transform.parent.position;
            BrettHolo holo = st.Holo(echt, Mass.TeamLicht[Mathf.Clamp(team, 0, 1)], kurz);
            BrettHolo ring = MacheLichtring(ort, Mass.TeamLicht[Mathf.Clamp(team, 0, 1)]);
            echt.SetActive(false);
            Klang.Spiel(Ton.HoloAuf, 0.8f, ort);
            int stufe = 0;
            for (float t = 0f; t < 1f; t += Time.deltaTime / dauer)
            {
                if (echt == null) break;
                float ringY, ringR = radius;
                if (t < 0.36f)
                {
                    float a = Aus(t / 0.36f); holo.Oben = ringY = fuss + a * hoch; holo.Staerke = 260f; ring.Staerke = 2200f;
                }
                else if (t < 0.8f)
                {
                    if (stufe == 0) { stufe = 1; echt.SetActive(true); holo.Oben = 999f; Klang.Spiel(ton, 1f, ort); }
                    float a = BrettNetz.Weich(0f, 1f, (t - 0.36f) / 0.44f); holo.Unten = ringY = fuss + a * hoch;
                    // Das Teil wächst mit dem Ring, das Licht darüber schrumpft weg
                    Skaliere(echt, gross, 1f, Mathf.Max(0.02f, a), fuss);
                }
                else
                {
                    if (stufe < 2) { stufe = 2; holo.Unten = -999f; if (holo.go != null) holo.go.transform.localScale = gross * 1.012f; Klang.Spiel(Ton.Fest, 0.9f, ort); }
                    float a = (t - 0.8f) / 0.2f, f = Mathf.Exp(-3.2f * a) * Mathf.Sin(a * 13f) * 0.085f;
                    Skaliere(echt, gross, 1f + f * 0.6f, 1f - f, fuss);
                    holo.Staerke = 620f * (1f - a) * (1f - a); holo.Deckung = 0.5f * (1f - a); ringY = fuss + 0.02f; ringR = radius * (1f + 0.55f * Aus(a)); ring.Staerke = 2200f * (1f - a);
                }
                if (ring.go != null) { ring.go.transform.position = new Vector3(ort.x, ringY + 0.01f, ort.z); ring.go.transform.localScale = Vector3.one * ringR; }
                yield return null;
            }
            holo.Weg(); ring.Weg();
            if (echt != null) { echt.SetActive(true); Skaliere(echt, gross, 1f, 1f, fuss); }
        }

        /// <summary>Skaliert vom Fuß aus. Beim Dorf liegt der Ursprung unter dem Boden, deshalb wird die Höhe ausgeglichen.</summary>
        static void Skaliere(GameObject g, Vector3 gross, float breit, float hoch, float fuss)
        {
            g.transform.localScale = new Vector3(gross.x * breit, gross.y * hoch, gross.z * breit);
            if (g.name == "Dorf") { Vector3 p = g.transform.localPosition; p.y = (fuss - g.transform.parent.position.y) * (1f - hoch); g.transform.localPosition = p; }
        }

        BrettHolo MacheLichtring(Vector3 ort, Color farbe)
        {
            Material m = st.Licht(Color.Lerp(farbe, Color.white, 0.25f), 2200f, 0.5f, 0f);
            if (m == null) return new BrettHolo(null, null);
            GameObject g = BrettStoffe.Teil("Lichtring", kurz, ringNetz, false, m).gameObject; g.transform.position = ort;
            return new BrettHolo(g, m);
        }

        IEnumerator Baue(BrettFeld b, Ereignis e, float tempo)
        {
            Ton ton = e.was == Was.BurgGebaut ? Ton.Burg : e.was == Was.HafenGebaut ? Ton.Hafen : e.was == Was.WunderGebaut ? Ton.Wunder : Ton.Bauen;
            GameObject neu; float radius = 0.44f;
            if (e.was == Was.DorfGebaut) { b.haeuser = 3; yield return Schrumpfe(b.fahne, 0.2f / tempo); b.SetzeBau(Bauwerk.Dorf, Tuch(b)); neu = b.dorf; radius = 0.62f; }
            else if (e.was == Was.BurgGebaut) { yield return Schrumpfe(b.dorf, 0.28f / tempo); b.SetzeBau(Bauwerk.Burg, Tuch(b)); neu = b.burg; radius = 0.6f; }
            else if (e.was == Was.HafenGebaut) { b.SetzeHafen(true); neu = b.hafenbau; radius = 0.34f; }
            else { b.SetzeWunder(e.anzahl > 0 ? Mathf.Min(3, e.anzahl) : Mathf.Min(3, b.wunder + 1)); neu = b.wunderbau; radius = 0.27f; }
            yield return BauHolo(neu, b.besitzer, tempo, ton, radius);
            if (e.was == Was.WunderGebaut && b.wunder >= 3) yield return Welle(b, new Color(1f, 0.85f, 0.45f), 0.7f / tempo);
        }

        IEnumerator Schrumpfe(GameObject g, float dauer)
        {
            if (g == null) yield break;
            Vector3 s = g.transform.localScale;
            yield return Lauf(dauer, t => { if (g != null) g.transform.localScale = s * Mathf.Max(0.01f, 1f - t * t); });
        }

        IEnumerator Erschliesse(BrettFeld b, int team, float tempo)
        {
            Klang.Spiel(Ton.Erschliessen, 1f, Ort(b.feld.nummer));
            yield return Welle(b, Mass.TeamLicht[Mathf.Clamp(team, 0, 1)], 0.6f / tempo);
            b.SetzeBesitzer(team, Tuch(b)); Nachziehen();
            yield return BauHolo(b.fahne, team, tempo * 1.5f, Ton.Bauen, 0.22f);
        }

        /// <summary>Lichtwelle, die sechseckig von der Mitte bis an die Grenze läuft.</summary>
        IEnumerator Welle(BrettFeld b, Color farbe, float dauer)
        {
            Material m = st.Licht(farbe, 1800f, 0.6f, 0f); if (m == null) yield break;
            var netz = new Mesh { name = "Brett Welle" }; netz.MarkDynamic(); MeshRenderer r = null;
            for (float t = 0f; t < 1f; t += Time.deltaTime / dauer)
            {
                if (b.wurzel == null) break;
                float a = Aus(t), vorn = Mathf.Lerp(0.78f, 0.05f, a), breit = 0.05f + 0.16f * (1f - a);
                List<Vector3> l = land.Umriss(b.feld, vorn, 8, 0.03f), q = land.Umriss(b.feld, Mathf.Min(0.84f, vorn + breit), 8, 0.028f);
                var n = new BrettNetz(); n.Band(l, q, true);
                netz.Clear(); netz.SetVertices(n.ecken); netz.SetNormals(n.normalen); netz.SetTriangles(n.teile[0], 0); netz.RecalculateBounds();
                if (r == null) r = BrettStoffe.Teil("Welle", kurz, netz, false, m);
                if (r != null) r.transform.position = b.wurzel.position;
                m.SetFloat("_Staerke", 2300f * (1f - t * t * t));
                yield return null;
            }
            if (r != null) Destroy(r.gameObject);
            Destroy(netz); Destroy(m);
        }

        // ---------- Ernte ----------

        IEnumerator Ernte(Ereignis e, float tempo)
        {
            var laeufe = new List<IEnumerator>(); int nr = 0;
            var quellen = new List<BrettFeld>();
            foreach (BrettFeld b in felder.Values) if (b.besitzer == e.team) quellen.Add(b);
            quellen.Sort((x, y) => x.mitte.x.CompareTo(y.mitte.x));
            foreach (BrettFeld b in quellen)
            {
                if (b.verbrannt > 0) { b.SetzeBrand(b.verbrannt - 1); continue; }
                int art = (int)Spielstand.WareVon(b.feld.land);
                if (e.ertrag != null && (art >= e.ertrag.Length || e.ertrag[art] <= 0)) continue;
                if (wetter == Wetter.Sturm && b.feld.kueste) continue;
                int zahl = b.feld.land == Landschaft.Drache ? 1 : 1 + (int)b.bau;
                for (int i = 0; i < zahl; i++) laeufe.Add(Fliege(b, art, e.team, (nr * 0.055f + i * 0.13f) / tempo, 0.95f / tempo, nr++));
            }
            yield return Zugleich(laeufe);
            var neu = new List<IEnumerator>();
            foreach (BrettFeld b in quellen)
            {
                GameObject h = b.Wachse(); if (h == null) continue;
                Vector3 s = h.transform.localScale; h.transform.localScale = s * 0.01f;
                neu.Add(Lauf(0.45f / tempo, t => { if (h != null) h.transform.localScale = s * Mathf.Max(0.01f, Feder(t)); }));
            }
            if (neu.Count > 0) { Klang.Spiel(Ton.Bauen, 0.35f); yield return Zugleich(neu); }
        }

        IEnumerator Fliege(BrettFeld b, int art, int team, float warte, float dauer, int nr)
        {
            yield return Warte(warte);
            var g = new GameObject("Ware"); g.transform.SetParent(kurz, false);
            (Mesh netz, Stoffart[] arten) = st.Form("Ware " + art, () => BrettFormen.Ware(art));
            var m = new Material[arten.Length]; for (int i = 0; i < m.Length; i++) m[i] = st.Art(arten[i], 0);
            BrettStoffe.Teil("Form", g.transform, netz, true, m);
            float streu = ((nr * 37) % 11 - 5) / 5f; Vector3 von = Ort(b.feld.nummer) + new Vector3(streu * 0.22f, 0.15f, ((nr * 53) % 7 - 3) * 0.06f);
            bool klang = false; Vector3 oben = von + Vector3.up * 0.75f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / dauer)
            {
                if (g == null) yield break;
                // Erst aus dem Feld ploppen, dann im Bogen zum Rand des eigenen Teams
                Vector3 ziel = Rand(team, streu), p; float gross;
                if (t < 0.34f) { float a = Aus(t / 0.34f); p = Vector3.Lerp(von, oben, a); gross = Feder(t / 0.34f); }
                else
                {
                    if (!klang) { klang = true; Klang.Spiel(Ton.Ware, 0.55f, von); }
                    float a = (t - 0.34f) / 0.66f; a = a * a * (1.6f - 0.6f * a); Vector3 hoch = Vector3.Lerp(oben, ziel, 0.45f) + Vector3.up * 0.9f; p = Vector3.Lerp(Vector3.Lerp(oben, hoch, a), Vector3.Lerp(hoch, ziel, a), a); gross = Mathf.Lerp(1f, 0.55f, a);
                }
                g.transform.position = p; g.transform.localScale = Vector3.one * Mathf.Max(0.01f, gross); g.transform.rotation = Quaternion.Euler(18f * Mathf.Sin(t * 5f + nr), t * 260f + nr * 40f, 12f * Mathf.Sin(t * 7f));
                yield return null;
            }
            if (g != null) Destroy(g);
        }

        /// <summary>Punkt knapp außerhalb des Bilds auf der Seite dieses Teams.</summary>
        static Vector3 Rand(int team, float streu)
        {
            Camera k = Camera.main; float seite = team == 1 ? 1f : -1f;
            if (k == null) return new Vector3(streu, 1.5f, seite * 7f);
            bool unten = Vector3.Dot(Vector3.ProjectOnPlane(k.transform.position, Vector3.up), new Vector3(0f, 0f, seite)) >= 0f;
            float tief = Mathf.Max(k.nearClipPlane + 0.5f, k.transform.position.magnitude * 0.5f);
            return k.ViewportToWorldPoint(new Vector3(0.5f + streu * 0.16f, unten ? -0.1f : 1.1f, tief));
        }

        // ---------- Ritter ----------

        IEnumerator BildeAus(BrettFeld b, float tempo)
        {
            BrettFeld.Figur r = b.NeuerRitter(); Nachziehen(); r.t.localRotation = Quaternion.Euler(0f, r.gier, 0f); r.gefuehrt = true;
            Vector3 vorher = r.t.localPosition; r.t.localPosition = r.soll = vorher;
            yield return BauHolo(r.t.gameObject, b.besitzer, tempo, Ton.Ritter, 0.22f);
            r.gefuehrt = false;
        }

        IEnumerator Ziehe(BrettFeld von, BrettFeld nach, int zahl, float tempo)
        {
            List<BrettFeld> weg = Weg(von, nach); zahl = Mathf.Min(zahl, von.ritter.Count);
            var laeufe = new List<IEnumerator>(); float dauer = Mathf.Min(0.42f, 1.5f / Mathf.Max(1, weg.Count - 1)) / tempo;
            var zieht = new List<BrettFeld.Figur>();
            for (int i = 0; i < zahl; i++) { BrettFeld.Figur r = von.ritter[von.ritter.Count - 1]; von.ritter.RemoveAt(von.ritter.Count - 1); zieht.Add(r); }
            Versetze(zieht, nach);
            for (int i = 0; i < zieht.Count; i++) laeufe.Add(Huepfe(zieht[i], weg, nach, i * 0.13f / tempo, dauer, (i - (zieht.Count - 1) * 0.5f) * 0.34f));
            yield return Zugleich(laeufe);
            von.Ordne();
        }

        static void Versetze(List<BrettFeld.Figur> zieht, BrettFeld nach)
        {
            foreach (BrettFeld.Figur r in zieht) { r.gefuehrt = true; if (r.t != null) r.t.SetParent(nach.aufbau, true); nach.ritter.Add(r); }
            nach.Ordne();
        }

        /// <summary>Wie von unsichtbarer Hand gezogen: Bogen von Feld zu Feld, kleiner Aufprall.</summary>
        IEnumerator Huepfe(BrettFeld.Figur r, List<BrettFeld> weg, BrettFeld nach, float warte, float dauer, float quer)
        {
            yield return Warte(warte);
            for (int h = 1; h < weg.Count && r.t != null; h++)
            {
                bool letzter = h == weg.Count - 1; Vector3 a = r.t.position, z = weg[h].Welt(letzter ? r.soll : weg[h].Auf(quer, 0f)), d = z - a; d.y = 0f;
                Quaternion blick = d.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(d) : r.t.rotation, vorher = r.t.rotation; float hoch = 0.4f + Mathf.Max(0f, z.y - a.y) * 0.3f;
                yield return Lauf(dauer, t =>
                {
                    if (r.t == null) return;
                    float s = BrettNetz.Weich(0f, 1f, t), kipp = Mathf.Sin(t * Mathf.PI);
                    r.t.position = Vector3.Lerp(a, z, s) + Vector3.up * (4f * hoch * t * (1f - t));
                    r.t.rotation = Quaternion.Slerp(vorher, blick, t * 4f) * Quaternion.Euler(-14f * Mathf.Cos(t * Mathf.PI) * kipp, 0f, 6f * kipp * Mathf.Sin(t * 9f));
                    r.t.localScale = new Vector3(1f - 0.05f * kipp, 1f + 0.08f * kipp, 1f - 0.05f * kipp);
                });
                Klang.Spiel(Ton.Marsch, letzter ? 0.9f : 0.6f, z);
                yield return Lauf(Mathf.Min(0.12f, dauer * 0.35f), t => { if (r.t != null) { float s = Mathf.Sin(t * Mathf.PI) * 0.16f; r.t.localScale = new Vector3(1f + s * 0.7f, 1f - s, 1f + s * 0.7f); } });
            }
            r.gefuehrt = false;
        }

        /// <summary>Kürzester Weg durchs eigene Reich.</summary>
        List<BrettFeld> Weg(BrettFeld von, BrettFeld nach)
        {
            var her = new Dictionary<BrettFeld, BrettFeld> { [von] = null }; var offen = new Queue<BrettFeld>(); offen.Enqueue(von);
            while (offen.Count > 0 && !her.ContainsKey(nach))
            {
                BrettFeld b = offen.Dequeue();
                for (int i = 0; i < 6; i++) { Feld n = land.Nachbar(b.feld, i); if (n != null && n.Fest && felder.TryGetValue(n.nummer, out BrettFeld c) && (c.besitzer == von.besitzer || c == nach) && !her.ContainsKey(c)) { her[c] = b; offen.Enqueue(c); } }
            }
            var weg = new List<BrettFeld>();
            if (!her.ContainsKey(nach)) return new List<BrettFeld> { von, nach };
            for (BrettFeld b = nach; b != null; b = her[b]) weg.Insert(0, b);
            return weg;
        }

        IEnumerator Falle(BrettFeld b, int zahl, float tempo)
        {
            if (b == null || zahl <= 0) yield break;
            zahl = Mathf.Min(zahl, b.ritter.Count); var laeufe = new List<IEnumerator>();
            for (int i = 0; i < zahl; i++)
            {
                BrettFeld.Figur r = b.ritter[b.ritter.Count - 1]; b.ritter.RemoveAt(b.ritter.Count - 1); r.gefuehrt = true;
                laeufe.Add(Kippe(r, b.besitzer, i * 0.15f / tempo, 0.75f / tempo, i));
            }
            yield return Zugleich(laeufe);
            b.Ordne();
        }

        IEnumerator Kippe(BrettFeld.Figur r, int team, float warte, float dauer, int nr)
        {
            yield return Warte(warte);
            if (r.t == null) yield break;
            Klang.Spiel(Ton.Fallen, 0.8f, r.t.position);
            Quaternion q = r.t.rotation; Vector3 o = r.t.position, achse = Quaternion.Euler(0f, nr * 73f + 20f, 0f) * Vector3.right;
            BrettHolo geist = st.Holo(r.t.gameObject, Mass.TeamLicht[Mathf.Clamp(team, 0, 1)], kurz, 0f);
            yield return Lauf(dauer, t =>
            {
                if (r.t == null) return;
                float k = Mathf.Clamp01(t / 0.5f), w = 88f * (k * k) - 7f * Mathf.Sin(Mathf.Clamp01((t - 0.5f) / 0.25f) * Mathf.PI), weg = Mathf.Clamp01((t - 0.72f) / 0.28f);
                r.t.rotation = Quaternion.AngleAxis(w, achse) * q; r.t.position = o + Vector3.up * (0.03f - 0.1f * weg); r.t.localScale = Vector3.one * Mathf.Max(0.01f, 1f - weg * 0.8f);
                // Das Lichtbild der Figur steigt auf und verblasst
                float g = Mathf.Clamp01((t - 0.25f) / 0.75f); geist.Staerke = 380f * Mathf.Sin(g * Mathf.PI); geist.Deckung = 0.3f * (1f - g);
                if (geist.go != null) geist.go.transform.position = o + Vector3.up * (0.55f * g);
            });
            geist.Weg(); if (r.t != null) Destroy(r.t.gameObject);
        }

        // ---------- Eroberung und Brand ----------

        IEnumerator Erobere(BrettFeld b, BrettFeld von, Ereignis e, float tempo)
        {
            int team = Mathf.Clamp(e.team, 0, 1);
            if (b.ritter.Count > 0) yield return Falle(b, b.ritter.Count, tempo);
            // Alte Fahne kippt
            GameObject alt = b.fahne != null ? b.fahne : b.tuchBurg != null ? b.tuchBurg.parent.gameObject : null;
            if (alt != null) { Quaternion q = alt.transform.localRotation; yield return Lauf(0.4f / tempo, t => { if (alt != null) alt.transform.localRotation = q * Quaternion.Euler(0f, 0f, -86f * t * t); }); }
            Klang.Spiel(Ton.Horn, 0.7f, Ort(b.feld.nummer));
            yield return Welle(b, Mass.TeamLicht[team], 0.55f / tempo);
            bool burg = b.bau == Bauwerk.Burg;
            if (burg) b.haeuser = 3;
            b.SetzeWunder(0); if (burg) b.SetzeBau(Bauwerk.Dorf, Tuch(b));
            b.SetzeBesitzer(team, Tuch(b)); Nachziehen();
            var laeufe = new List<IEnumerator>();
            GameObject neu = b.fahne != null ? b.fahne : b.dorf;
            if (neu != null) { Vector3 s = neu.transform.localScale; laeufe.Add(Lauf(0.5f / tempo, t => { if (neu != null) neu.transform.localScale = s * Mathf.Max(0.02f, Feder(t)); })); }
            if (von != null)
            {
                var zieht = new List<BrettFeld.Figur>(); int zahl = Mathf.Min(Mathf.Max(0, e.anzahl), von.ritter.Count);
                for (int i = 0; i < zahl; i++) { zieht.Add(von.ritter[von.ritter.Count - 1]); von.ritter.RemoveAt(von.ritter.Count - 1); }
                Versetze(zieht, b);
                for (int i = 0; i < zieht.Count; i++) laeufe.Add(Huepfe(zieht[i], new List<BrettFeld> { von, b }, b, i * 0.16f / tempo, 0.5f / tempo, 0f));
            }
            yield return Zugleich(laeufe);
            von?.Ordne();
        }

        IEnumerator Verbrenne(BrettFeld b, Ereignis e, float tempo)
        {
            b.SetzeBrand(2); // Der Feuerstoß selbst kommt vom DrachenBild
            if (b.bau == Bauwerk.Burg && b.wunder == 0) { b.haeuser = 3; b.SetzeBau(Bauwerk.Dorf, Tuch(b)); }
            yield return Zugleich(new[] { Falle(b, b.ritter.Count, tempo), Welle(b, new Color(1f, 0.35f, 0.08f), 0.9f / tempo) });
        }

        // ---------- Auftritt ----------

        /// <summary>Auftritt am Spielbeginn: Die Insel steigt als Hologramm aus der Seekarte und wird fest (etwa 6 s).</summary>
        public IEnumerator Entstehe()
        {
            if (land == null) yield break;
            entsteht = true;
            IEnumerator a = Sicher(EntsteheLauf());
            while (a.MoveNext()) yield return null;
            entsteht = false; grenzKraft = 1f;
            if (land == null) yield break;
            // Was auch passiert ist: Am Ende steht alles an seinem Platz
            meer.Fuelle(1f, false);
            foreach (BrettFeld b in felder.Values)
            {
                b.wurzel.gameObject.SetActive(true); b.aufbau.gameObject.SetActive(true); b.boden.enabled = true; b.natur.gameObject.SetActive(true); b.hebung = 0f; b.Gruen(1f, true);
                foreach (GameObject g in new[] { b.dorf, b.burg, b.hafenbau, b.wunderbau, b.fahne }) if (g != null) { g.SetActive(true); g.transform.localScale = Vector3.one * (g == b.fahne ? BrettFeld.FahneGross : 1f); }
                foreach (BrettFeld.Figur r in b.ritter) { r.gefuehrt = false; if (r.t != null) { r.t.gameObject.SetActive(true); r.t.localScale = Vector3.one; } }
            }
            foreach (var s in straende) if (s.t != null) { Vector3 p = s.t.localPosition; p.y = s.t.name == "Strand" ? 0f : -0.035f; s.t.localPosition = p; s.t.gameObject.SetActive(true); }
            foreach (Schiff s in schiffe) if (s.go != null) s.go.SetActive(true);
        }

        IEnumerator EntsteheLauf()
        {
            var liste = new List<(BrettFeld b, BrettHolo holo, float start, bool gruen)>();
            foreach (BrettFeld b in felder.Values)
            {
                Material m = st.Licht(Mass.Holo, 260f, 0.4f, 0.8f); BrettHolo h = new BrettHolo(null, m);
                if (m != null) { MeshRenderer r = BrettStoffe.Teil("Feldlicht", kurz, b.netz, false, m, m, m, m); r.gameObject.SetActive(false); h = new BrettHolo(r.gameObject, m); }
                liste.Add((b, h, 0.55f + Weit(b.feld) * 0.31f + (Mathf.Atan2(b.feld.Z, b.feld.X) + Mathf.PI) * 0.045f, false));
                b.boden.enabled = false; b.natur.gameObject.SetActive(false); b.Gruen(0f, false); b.aufbau.gameObject.SetActive(false);
            }
            grenzKraft = 0f; meer.Fuelle(0f, true);
            foreach (Schiff s in schiffe) if (s.go != null) s.go.SetActive(false);
            foreach (var s in straende) s.t.gameObject.SetActive(false);
            BrettHolo ring = MacheLichtring(new Vector3(0f, Mass.Karte + 0.03f, 0f), Mass.Holo);
            Klang.Spiel(Ton.HoloAuf); Klang.Spiel(Ton.Grollen, 0.6f);
            IEnumerator bauten = null; float naechsterTon = 1.2f;
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                meer.Fuelle(Mathf.Clamp01((t - 0.2f) / 2.6f), t < 4.6f);
                // Zwei Ringe tasten die Karte von der Mitte aus ab
                float lauf = Mathf.Repeat(t, 1.5f) / 1.5f; bool taste = t < 3f;
                if (ring.go != null) { ring.go.transform.localScale = Vector3.one * Mathf.Max(0.05f, 7.2f * Aus(lauf)); ring.go.transform.localPosition = new Vector3(0f, Mathf.Max(Mass.Karte + 0.03f, meer.Ort.localPosition.y + 0.03f), 0f); ring.Staerke = taste ? 2400f * (1f - lauf) : 0f; }
                if (t > naechsterTon && t < 3.4f) { naechsterTon += 0.55f; Klang.Spiel(Ton.Fest, 0.45f); }
                for (int i = 0; i < liste.Count; i++)
                {
                    (BrettFeld b, BrettHolo holo, float start, bool gruen) = liste[i];
                    float hoch = b.feld.land == Landschaft.Drache ? 1.6f : 0.95f, licht = (t - start) / 0.85f, fest = (t - start - 0.7f) / 0.85f;
                    if (licht > 0f && holo.go != null)
                    {
                        if (fest < 1.15f)
                        {
                            holo.go.SetActive(true); holo.go.transform.localPosition = b.mitte + Vector3.up * Mathf.Lerp(-0.62f, 0.012f, Aus(licht));
                            holo.Oben = licht < 1f ? -0.35f + (hoch + 0.35f) * Aus(licht) : 999f;
                            holo.Staerke = 260f * (1f + 1.4f * Mathf.Exp(-6f * Mathf.Abs(fest - 0.7f))) * Mathf.Clamp01((1.15f - fest) * 2.5f); holo.Deckung = 0.4f * Mathf.Clamp01((1.15f - fest) * 2f);
                        }
                        else holo.go.SetActive(false);
                    }
                    if (fest > 0f)
                    {
                        b.boden.enabled = true;
                        // Das Land steigt durch sein Lichtbild und federt leicht nach
                        float s = Mathf.Clamp01(fest); b.hebung = Mathf.LerpUnclamped(b.feld.land == Landschaft.Drache ? -1.7f : -0.75f, 0f, Aus(s)) + 0.05f * Mathf.Sin(s * Mathf.PI) * s;
                    }
                    if (fest > 0.85f && !gruen) { b.natur.gameObject.SetActive(true); b.Gruen(0f, true); liste[i] = (b, holo, start, true); }
                }
                foreach ((Transform s, float weit) in straende)
                {
                    float a = (t - 1.25f - weit * 0.31f) / 0.9f; if (a <= 0f) continue;
                    s.gameObject.SetActive(true); Vector3 p = s.localPosition; p.y = Mathf.Lerp(-0.5f, 0f, Aus(a)) + (s.name == "Strand" ? 0f : -0.035f); s.localPosition = p;
                }
                if (t > 4.1f)
                {
                    if (bauten == null)
                    {
                        var l = new List<IEnumerator>();
                        foreach (BrettFeld b in felder.Values)
                        {
                            b.aufbau.gameObject.SetActive(true);
                            foreach (GameObject g in new[] { b.dorf, b.burg, b.hafenbau, b.wunderbau, b.fahne }) if (g != null) l.Add(BauHolo(g, b.besitzer, 1.05f, Ton.Bauen, g == b.fahne ? 0.22f : 0.6f));
                            foreach (BrettFeld.Figur r in b.ritter) { r.gefuehrt = true; l.Add(BauHolo(r.t.gameObject, b.besitzer, 1.05f, Ton.Ritter, 0.22f)); }
                        }
                        foreach (Schiff s in schiffe) if (s.go != null) s.go.SetActive(true);
                        bauten = Zugleich(l);
                    }
                    bauten.MoveNext();
                    grenzKraft = Mathf.Clamp01((t - 4.7f) / 0.9f) * (1f + 1.2f * Mathf.Clamp01(1f - Mathf.Abs(t - 5.4f) / 0.5f));
                }
                yield return null;
            }
            while (bauten != null && bauten.MoveNext()) yield return null;
            foreach (var l in liste) l.holo.Weg();
            ring.Weg();
        }
    }
}
