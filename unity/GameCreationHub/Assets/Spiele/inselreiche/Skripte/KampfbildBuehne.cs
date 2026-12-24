using System.Collections.Generic;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Bühne des Kampfs: Lichtkreis über dem Feld mit Kegel nach unten und das Würfeltablett davor.</summary>
    public sealed class KampfbildBuehne
    {
        public const float Radius = 2.45f, Hoehe = 4.2f, TablettBreit = 3.5f, TablettTief = 1.12f, Kippung = 20f;
        public readonly Transform wurzel;
        /// <summary>Mitte des Lichtkreises (Standfläche der Figuren) und des Tabletts.</summary>
        public readonly Vector3 kreis, tablett;
        public readonly Vector3 rechts, vor;
        /// <summary>Das Tablett ist zum Betrachter gekippt: Normale und Richtung nach hinten.</summary>
        public readonly Vector3 tablettHoch, tablettVor;

        readonly MeshRenderer ring, zacken, kegel, raster, boden, platte, rand;
        readonly EffektLicht licht, tablettLicht;
        readonly Color links, drueben;
        readonly float tiefe;

        /// <summary>seite = wer auf den Bildschirm schaut. links = Farbe der Angreifer, drueben = der Verteidiger.</summary>
        public KampfbildBuehne(Transform eltern, Vector3 feld, int seite, Color links, Color drueben, bool mitTablett)
        {
            this.links = links; this.drueben = drueben;
            vor = seite == 1 ? Vector3.back : Vector3.forward; rechts = seite == 1 ? Vector3.left : Vector3.right;
            // Schwebt hoch über der Insel und nie weiter außen als 3 Einheiten: So sieht jeder Kampf gleich groß aus, egal auf welchem Feld.
            var flach = new Vector3(feld.x, 0f, feld.z) * 0.6f;
            if (flach.magnitude > 3f) flach = flach.normalized * 3f;
            kreis = flach + Vector3.up * Hoehe;
            tablett = kreis - vor * 1.9f - Vector3.up * 1.7f;
            tablettHoch = Quaternion.AngleAxis(-Kippung, rechts) * Vector3.up; tablettVor = Quaternion.AngleAxis(-Kippung, rechts) * vor;
            wurzel = new GameObject("Buehne").transform;
            wurzel.SetParent(eltern, false);

            // Lokale Achsen: +X = rechts, +Z = vor, dadurch ist links immer die Angreiferfarbe
            Quaternion dreh = Quaternion.LookRotation(vor);
            Color Seite(float w) => Color.Lerp(links, drueben, Mathf.SmoothStep(0, 1, Mathf.Cos(w) * 2.5f + 0.5f));
            Material band = Effekt.BandStoff, holo = Flaeche();
            if (band != null)
            {
                var n = new EffektNetz();
                n.Kreis(0.965f, 0, 0, 1f, 0, 0.5f, Seite); n.Kreis(1f, 0, 0.5f, 1.035f, 0, 1f, Seite);
                n.Kreis(0.78f, 0, 0.74f, 1f, 0, 0.5f, w => Seite(w) * 0.16f); // weicher Schimmer nach innen
                n.Kreis(0.50f, 0, 1f, 0.78f, 0, 0.74f, w => Seite(w) * 0.16f);
                n.Kreis(1f, 0, 0.5f, 1.01f, 0.16f, 1f, w => Seite(w) * 0.5f); // Lichtsaum nach oben
                ring = Lege("Ring", n, band, dreh);
                n = new EffektNetz();
                for (int i = 0; i < 72; i++)
                {
                    float w = i * Mathf.PI / 36f, r = i % 6 == 0 ? 0.90f : 0.94f;
                    var d = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w));
                    n.Band(new[] { d * 1.05f, d * (1.03f + (0.98f - r)) }, i % 6 == 0 ? 0.022f : 0.012f, Vector3.up, Color.white * (i % 6 == 0 ? 0.7f : 0.35f));
                }
                zacken = Lege("Skala", n, band, dreh);
                n = new EffektNetz();
                // Lichtkegel vom Kreis schräg hinunter zum umkämpften Feld (Einheiten: Radius und Höhe je 1)
                Vector3 fuss = Quaternion.Inverse(dreh) * (feld - kreis) / Radius;
                fuss.y = 0f;
                tiefe = kreis.y - feld.y;
                const int teile = 72, stufen = 6;
                int start = 0;
                for (int k = 0; k <= stufen; k++)
                    for (int i = 0; i <= teile; i++)
                    {
                        float t = k / (float)stufen, w = i * Mathf.PI * 2f / teile, r = Mathf.Lerp(1f, 0.36f, t);
                        Color c = Seite(w) * (k == stufen ? 0f : Mathf.Lerp(0.55f, 0.30f, t) * (i % 6 == 0 ? 1.25f : 0.8f));
                        int e = n.Punkt(new Vector3(Mathf.Cos(w) * r, -t, Mathf.Sin(w) * r) + fuss * t, Vector3.up, new Vector2(0.5f, 0.68f), c);
                        if (k == 0 && i == 0) start = e;
                    }
                for (int k = 0; k < stufen; k++) for (int i = 0; i < teile; i++) { int a = start + k * (teile + 1) + i; n.Viereck(a, a + 1, a + teile + 2, a + teile + 1); }
                kegel = Lege("Kegel", n, band, dreh);
                Effekt.Tint(kegel, Color.clear);
            }
            if (band != null)
            {
                // Sechseckraster auf dem Boden, zum Rand hin heller
                var n = new EffektNetz();
                const float g = 0.40f / Radius;
                for (int q = -7; q <= 7; q++)
                    for (int r = -7; r <= 7; r++)
                    {
                        var m = new Vector3(1.5f * q * g, 0.004f, 1.7320508f * (r + q * 0.5f) * g);
                        for (int k = 0; k < 3; k++) // je Sechseck drei Kanten, die anderen gehören den Nachbarn
                        {
                            float w0 = k * Mathf.PI / 3f, w1 = w0 + Mathf.PI / 3f;
                            Vector3 a = m + new Vector3(Mathf.Cos(w0), 0, Mathf.Sin(w0)) * g, c = m + new Vector3(Mathf.Cos(w1), 0, Mathf.Sin(w1)) * g;
                            float weit = ((a + c) * 0.5f).magnitude;
                            if (weit > 0.95f) continue;
                            n.Band(new[] { a, c }, 0.016f, Vector3.up, Seite(Mathf.Atan2(a.z + c.z, a.x + c.x)) * Mathf.Lerp(0.25f, 1f, weit));
                        }
                    }
                raster = Lege("Raster", n, band, dreh);
            }
            if (holo != null)
            {
                var n = new EffektNetz();
                n.Koerper(Rund(64), 0.002f, 0.002f);
                boden = Lege("Boden", n, holo, dreh);
            }
            if (mitTablett)
            {
                Vector2[] umriss = Tablett();
                if (holo != null)
                {
                    var n = new EffektNetz();
                    n.Koerper(umriss, 0.02f, 0.02f);
                    platte = Lege("Tablett", n, holo, dreh);
                    platte.transform.SetPositionAndRotation(tablett - tablettHoch * 0.025f, Quaternion.LookRotation(tablettVor, tablettHoch));
                }
                if (band != null)
                {
                    var n = new EffektNetz();
                    Rand(n, umriss, 0.13f, 0f, 1f); Rand(n, umriss, 0.55f, 0f, 0.20f);
                    n.Band(new[] { new Vector3(0, 0.01f, -TablettTief * 0.8f), new Vector3(0, 0.01f, TablettTief * 0.8f) }, 0.05f, Vector3.up, Color.white * 0.35f);
                    rand = Lege("Rand", n, band, dreh);
                    rand.transform.SetPositionAndRotation(tablett, Quaternion.LookRotation(tablettVor, tablettHoch));
                }
                tablettLicht = Effekt.Licht("Tablettlicht", wurzel, new Color(1f, 0.90f, 0.78f), 7f);
                tablettLicht.Ort = tablett - rechts * 3.4f + Vector3.up * 1.9f + vor * 0.4f; // von der Seite: kein Spiegelbild auf den Flächen, die zur Kamera zeigen
            }
            licht = Effekt.Licht("Buehnenlicht", wurzel, Color.Lerp(links, drueben, 0.5f), 6f);
            licht.Ort = kreis + Vector3.up * 0.5f;
            Oeffne(0f, 0f);
        }

        static Material flaeche;
        /// <summary>Hologramm ohne Tiefe, vor allem anderen gezeichnet: Der Kegel und das Feld bleiben durch den Boden sichtbar.</summary>
        static Material Flaeche()
        {
            if (flaeche != null || Effekt.HoloStoff == null) return flaeche;
            flaeche = new Material(Effekt.HoloStoff) { renderQueue = 3008 };
            flaeche.SetShaderPassEnabled("TransparentBackface", false);
            return flaeche;
        }

        MeshRenderer Lege(string name, EffektNetz n, Material m, Quaternion dreh)
        {
            MeshRenderer r = Effekt.Teil(name, wurzel, n.Fertig(name), m);
            r.transform.SetPositionAndRotation(kreis, dreh);
            return r;
        }

        void Rand(EffektNetz n, Vector2[] u, float breite, float y, float hell)
        {
            int z = u.Length, start = 0;
            for (int i = 0; i <= z; i++) // links Angreiferfarbe, rechts Verteidigerfarbe
            {
                Vector2 p = u[i % z], v = u[(i + 1) % z] - u[(i + z - 1) % z];
                Vector3 q = new Vector3(v.y, 0, -v.x).normalized * (breite * 0.5f), o = new Vector3(p.x, y, p.y);
                Color c = Color.Lerp(links, drueben, Mathf.Clamp01(p.x / TablettBreit * 3f + 0.5f)) * hell;
                int e = n.Punkt(o - q, Vector3.up, new Vector2(0.5f, 0f), c);
                n.Punkt(o + q, Vector3.up, new Vector2(0.5f, 1f), c);
                if (i == 0) start = e;
            }
            for (int i = 0; i < z; i++) { int a = start + i * 2; n.Viereck(a, a + 1, a + 3, a + 2); }
        }

        static Vector2[] Rund(int n) { var p = new Vector2[n]; for (int i = 0; i < n; i++) { float w = i * Mathf.PI * 2f / n; p[i] = new Vector2(Mathf.Cos(w), Mathf.Sin(w)) * 1.02f; } return p; }

        static Vector2[] Tablett()
        {
            var p = new List<Vector2>();
            const float r = 0.45f;
            for (int e = 0; e < 4; e++)
            {
                var m = new Vector2((e == 0 || e == 3 ? 1 : -1) * (TablettBreit - r), (e < 2 ? 1 : -1) * (TablettTief - r));
                for (int i = 0; i <= 6; i++) { float w = (e + i / 6f) * Mathf.PI * 0.5f; p.Add(m + new Vector2(Mathf.Cos(w), Mathf.Sin(w)) * r); }
                if (e % 2 == 0) for (int i = 1; i < 10; i++) p.Add(new Vector2(Mathf.Lerp(m.x, -m.x, i / 10f), m.y + (e == 0 ? r : -r))); // Zwischenpunkte für den Farbverlauf
            }
            return p.ToArray();
        }

        /// <summary>auf und tisch 0 bis 1: wie weit Lichtkreis und Tablett offen sind.</summary>
        public void Oeffne(float auf, float tisch)
        {
            float s = Mathf.Max(0.001f, Radius * (1f - (1f - auf) * (1f - auf)));
            float puls = 0.92f + 0.08f * Mathf.Sin(Time.time * 5f);
            if (ring != null) { ring.transform.localScale = new Vector3(s, Radius, s); Effekt.Tint(ring, new Color(1, 1, 1, auf * puls * 0.50f)); }
            if (zacken != null) { zacken.transform.localScale = Vector3.one * s; zacken.transform.Rotate(0, 14f * Time.deltaTime, 0, Space.Self); Effekt.Tint(zacken, new Color(Mass.Holo.r, Mass.Holo.g, Mass.Holo.b, auf * 0.7f)); }
            if (kegel != null) { kegel.transform.localScale = new Vector3(s, tiefe, s); Effekt.Tint(kegel, new Color(1, 1, 1, auf * 0.24f * (1f - 0.8f * tisch) * puls)); }
            if (boden != null) { boden.transform.localScale = new Vector3(s, 1, s); boden.enabled = auf > 0.02f; Effekt.Holo(boden, new Color(0.06f, 0.16f, 0.26f), 22f * auf, deckung: 0.86f * auf, zeilen: 0f); }
            if (raster != null) { raster.transform.localScale = Vector3.one * s; Effekt.Tint(raster, new Color(1, 1, 1, auf * 0.14f)); }
            licht.Setze(auf * 0.35f * puls);
            float b = Mathf.Max(0.001f, tisch);
            if (platte != null) { platte.transform.localScale = new Vector3(b, 1, Mathf.Min(1f, 0.05f + b)); platte.enabled = tisch > 0.02f; Effekt.Holo(platte, new Color(0.08f, 0.20f, 0.28f), 40f, deckung: 0.95f * tisch, zeilen: 0f); }
            if (rand != null) { rand.transform.localScale = new Vector3(b, 1, Mathf.Min(1f, 0.05f + b)); Effekt.Tint(rand, new Color(1, 1, 1, tisch * 0.42f)); }
            tablettLicht?.Setze(tisch * 1.0f);
        }

        /// <summary>Kurzes Aufblitzen der Bühne in einer Farbe.</summary>
        public void Stoss(Color f, float staerke, float dauer) => Effekt.Schein(kreis + Vector3.up * 1f, f, staerke, dauer);
    }
}
