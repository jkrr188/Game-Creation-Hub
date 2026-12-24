using System.Collections.Generic;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Bühne des Kampfs: Lichtkreis über dem Feld mit Kegel nach unten und das Würfeltablett davor.</summary>
    public sealed class KampfbildBuehne
    {
        public const float Radius = 2.45f, Hoch = 1.7f, TablettBreit = 4.45f, TablettTief = 1.5f;
        public readonly Transform wurzel;
        /// <summary>Mitte des Lichtkreises (Standfläche der Figuren) und des Tabletts.</summary>
        public readonly Vector3 kreis, tablett;
        public readonly Vector3 rechts, vor;

        readonly MeshRenderer ring, zacken, kegel, boden, platte, rand;
        readonly EffektLicht licht, tablettLicht;
        readonly Color links, drueben;

        /// <summary>seite = wer auf den Bildschirm schaut. links = Farbe der Angreifer, drueben = der Verteidiger.</summary>
        public KampfbildBuehne(Transform eltern, Vector3 feld, int seite, Color links, Color drueben, bool mitTablett)
        {
            this.links = links; this.drueben = drueben;
            vor = seite == 1 ? Vector3.back : Vector3.forward; rechts = seite == 1 ? Vector3.left : Vector3.right;
            kreis = feld + Vector3.up * Hoch;
            tablett = kreis - vor * 4.55f - Vector3.up * 0.55f;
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
                    n.Band(new[] { d * 1.05f, d * (1.05f + (0.98f - r)) }, i % 6 == 0 ? 0.022f : 0.012f, Vector3.up, Color.white * (i % 6 == 0 ? 0.9f : 0.5f));
                }
                zacken = Lege("Skala", n, band, dreh);
                n = new EffektNetz();
                n.Kreis(1f, 0, 0.62f, 0.72f, -0.45f, 0.78f, w => Seite(w) * 0.55f); n.Kreis(0.72f, -0.45f, 0.78f, 0.34f, -1f, 0.97f, w => Seite(w) * 0.55f);
                kegel = Lege("Kegel", n, band, dreh);
                Effekt.Tint(kegel, Color.clear);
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
                    platte.transform.position = tablett - Vector3.up * 0.025f;
                }
                if (band != null)
                {
                    var n = new EffektNetz();
                    Rand(n, umriss, 0.13f, 0f, 1f); Rand(n, umriss, 0.55f, 0f, 0.20f);
                    n.Band(new[] { new Vector3(0, 0.01f, -TablettTief * 0.8f), new Vector3(0, 0.01f, TablettTief * 0.8f) }, 0.05f, Vector3.up, Color.white * 0.35f);
                    rand = Lege("Rand", n, band, dreh);
                    rand.transform.position = tablett;
                }
                tablettLicht = Effekt.Licht("Tablettlicht", wurzel, new Color(1f, 0.90f, 0.78f), 7f);
                tablettLicht.Ort = tablett + Vector3.up * 2.6f - vor * 1.6f;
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
            if (ring != null) { ring.transform.localScale = new Vector3(s, Radius, s); Effekt.Tint(ring, new Color(1, 1, 1, auf * puls * 1.1f)); }
            if (zacken != null) { zacken.transform.localScale = Vector3.one * s; zacken.transform.Rotate(0, 14f * Time.deltaTime, 0, Space.Self); Effekt.Tint(zacken, new Color(Mass.Holo.r, Mass.Holo.g, Mass.Holo.b, auf * 0.7f)); }
            if (kegel != null) { kegel.transform.localScale = new Vector3(s, Hoch, s); Effekt.Tint(kegel, new Color(1, 1, 1, auf * 0.42f * puls)); }
            if (boden != null) { boden.transform.localScale = new Vector3(s, 1, s); boden.enabled = auf > 0.02f; Effekt.Holo(boden, new Color(0.10f, 0.22f, 0.30f), 36f * auf, deckung: 0.5f * auf, zeilen: 0f); }
            licht.Setze(auf * 0.55f * puls);
            float b = Mathf.Max(0.001f, tisch);
            if (platte != null) { platte.transform.localScale = new Vector3(b, 1, Mathf.Min(1f, 0.05f + b)); platte.enabled = tisch > 0.02f; Effekt.Holo(platte, new Color(0.08f, 0.20f, 0.28f), 40f, deckung: 0.85f * tisch, zeilen: 0f); }
            if (rand != null) { rand.transform.localScale = new Vector3(b, 1, Mathf.Min(1f, 0.05f + b)); Effekt.Tint(rand, new Color(1, 1, 1, tisch * 0.9f)); }
            tablettLicht?.Setze(tisch * 0.7f);
        }

        /// <summary>Kurzes Aufblitzen der Bühne in einer Farbe.</summary>
        public void Stoss(Color f, float staerke, float dauer) => Effekt.Schein(kreis + Vector3.up * 1f, f, staerke, dauer);
    }
}
