using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Basis.Hub.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Basis.Repertoire
{
    /// <summary>Feinheiten für <see cref="Repertoire.Untergrund"/>.</summary>
    public sealed class UntergrundWerte
    {
        /// <summary>Wie weich eine Lage nach Höhe in die nächste übergeht. Klein = Steine stehen hart aus dem Matsch.</summary>
        public float uebergangCm = 0.8f;
        /// <summary>Stärke der großen hellen und dunklen Flecken, 0 bis 1.</summary>
        public float flecken = 0.35f;
        /// <summary>Kachel der Flecken in Metern. Krumm zur Größe der Texturen, damit sich nichts deckt.</summary>
        public float fleckenMeter = 47f;
        /// <summary>Mischt die erste Lage ein zweites Mal größer und leicht anders gefärbt darunter, wenn noch eine der vier Lagen frei ist.</summary>
        public bool abwechslung = true;
        public int keim = 1;
    }

    /// <summary>
    /// Fertige Oberflächen, Stimmungen und Verwitterung aus dem gemeinsamen Repertoire (Assets/Basis/Repertoire/katalog.json).
    /// Baut auf HubSzenenBau auf und wird wie dieses im Bauplan benutzt. Kennungen gehen mit und ohne "rep:" davor.
    /// </summary>
    public static partial class Repertoire
    {
        /// <summary>Eintrag aus dem Katalog, null mit Hinweis, wenn es ihn nicht gibt.</summary>
        public static RepertoireEintrag Eintrag(string id)
        {
            RepertoireEintrag e = RepertoireKatalog.Eintrag(id);
            if (e == null) RepertoireKatalog.Ordner(Verweis(id)); // schreibt den Hinweis mit ähnlichen Kennungen
            return e;
        }

        /// <summary>Alle Einträge einer Art ("material", "modell", "himmel", "decal", "detail"), die zu einem der Wörter passen. Ohne Wörter alle.</summary>
        public static RepertoireEintrag[] Suche(string art, params string[] woerter)
        {
            return RepertoireKatalog.Alle.Where(e => e.art == art && (woerter.Length == 0 || e.Trifft(woerter))).OrderBy(e => e.id, StringComparer.Ordinal).ToArray();
        }

        static string Verweis(string id)
        {
            return RepertoireKatalog.IstVerweis(id) ? id : RepertoireKatalog.Vorsatz + id;
        }

        // ---------- Oberflächen ----------

        /// <summary>
        /// HDRP/Lit in bester Qualität: 4K-Bilder, dazu eine Detailkarte, die sich alle 25 bis 40 cm wiederholt und die Fläche auch aus
        /// 30 cm Abstand scharf hält. kachelMeter 0 = aus dem Katalog. tiefe = echte Tiefe in Fugen und Rissen (kostet, nur für Flächen nah am Spieler).
        /// nass 0 bis 1 = dunkler und spiegelnd. name leer = aus Kennung und Werten, gleiche Aufrufe teilen sich das Material.
        /// </summary>
        public static Material Oberflaeche(string id, float glaette = 1f, Color? toenung = null, float kachelMeter = 0f, bool tiefe = false, float nass = 0f, string name = null)
        {
            string verweis = Verweis(id);
            RepertoireEintrag e = RepertoireKatalog.Zu(verweis);
            nass = Mathf.Clamp01(nass);
            if (string.IsNullOrEmpty(name))
                name = "rep_" + e.id + (glaette == 1f ? "" : "_g" + Zahl(glaette)) + (toenung == null ? "" : "_" + ColorUtility.ToHtmlStringRGB(toenung.Value))
                    + (kachelMeter > 0f ? "_k" + Zahl(kachelMeter) : "") + (tiefe ? "_tief" : "") + (nass > 0f ? "_nass" + Zahl(nass) : "");
            if (Fertiges(name) is Material schon) return schon;

            float tief = tiefe ? (e.tiefeCm > 0f ? e.tiefeCm : 1.5f) : 0f;
            Material m = Bau.Material(name, verweis, kachelMeter, glaette, 1f, 0f, toenung, tief);
            if (tiefe)
            {
                if (m.GetTexture("_HeightMap") == null) Bau.Hinweis("Zu " + e.id + " gibt es kein Höhenbild, die Tiefe entfällt");
                // Sonst rechnet HDRP die Tiefe auf die Kachelgröße um: Bei 3 m wären aus 2 cm Fuge 6 cm geworden.
                m.SetFloat("_DisplacementLockTilingScale", 0f);
                m.SetFloat("_PPDMinSamples", 8f);
                m.SetFloat("_PPDMaxSamples", 28f);
                m.SetFloat("_PPDLodThreshold", 4f);
                // Schatten und Umgebungsschatten sehen die Fugen auch.
                m.SetFloat("_DepthOffsetEnable", 1f);
            }
            Detailkarte(m, e);
            // Feine 4K-Normalen flimmern auf Abstand, wenn sie glänzen.
            m.SetFloat("_EnableGeometricSpecularAA", 1f);
            m.SetFloat("_SpecularAAScreenSpaceVariance", 0.1f);
            m.SetFloat("_SpecularAAThreshold", 0.2f);
            if (nass > 0f) MacheNass(m, nass);
            return Merke(m);
        }

        /// <summary>
        /// Wasser füllt die Poren: Das Material wird dunkler und satter, die Fläche glatter, feine Unebenheiten verschwinden unter dem Film.
        /// </summary>
        static void MacheNass(Material m, float nass)
        {
            Color c = m.GetColor("_BaseColor");
            float dunkel = Mathf.Lerp(1f, 0.52f, nass);
            // Rot dunkelt am wenigsten nach: nasse Erde und nasser Ziegel wirken wärmer.
            m.SetColor("_BaseColor", new Color(c.r * dunkel, c.g * dunkel * Mathf.Lerp(1f, 0.98f, nass), c.b * dunkel * Mathf.Lerp(1f, 0.95f, nass), c.a));
            m.SetFloat("_SmoothnessRemapMin", Mathf.Lerp(0f, 0.55f, nass));
            m.SetFloat("_SmoothnessRemapMax", Mathf.Lerp(m.GetFloat("_SmoothnessRemapMax"), 0.96f, nass));
            m.SetFloat("_Smoothness", Mathf.Lerp(m.GetFloat("_Smoothness"), 0.85f, nass));
            m.SetFloat("_NormalScale", m.GetFloat("_NormalScale") * Mathf.Lerp(1f, 0.6f, nass));
            m.SetFloat("_DetailNormalScale", m.GetFloat("_DetailNormalScale") * Mathf.Lerp(1f, 0.35f, nass));
        }

        /// <summary>Detailkarte aus dem Katalog: "detail" im Eintrag, sonst die mit den meisten gemeinsamen Suchwörtern. Passt keine, bleibt es bei 4K.</summary>
        static void Detailkarte(Material m, RepertoireEintrag e)
        {
            RepertoireEintrag karte = !string.IsNullOrEmpty(e.detail) ? Eintrag(e.detail)
                : PassendeDetailkarte(e);
            if (karte == null) return;
            string pfad = DetailBild(karte.id);
            if (pfad == null) return;
            float n = 1f / (karte.kachelMeter > 0f ? karte.kachelMeter : 0.32f);
            // HDRP-Detailkarte: R = Helligkeit, G = Normale Y, B = Glätte, A = Normale X, überall Mittelgrau = nichts ändern.
            m.SetTexture("_DetailMap", Bau.Bild(pfad, TextureImporterType.Default, false));
            m.SetTextureScale("_DetailMap", new Vector2(n, n));
            m.SetFloat("_LinkDetailsWithBase", 0f); // eigene Kachelung, unabhängig von der großen
            m.SetFloat("_UVDetail", 0f);
            m.SetFloat("_DetailAlbedoScale", 0.6f);
            m.SetFloat("_DetailNormalScale", 0.7f);
            m.SetFloat("_DetailSmoothnessScale", 0.5f);
        }

        static RepertoireEintrag PassendeDetailkarte(RepertoireEintrag e)
        {
            var worte = new HashSet<string>(e.id.Split('_').Concat(e.tags).Append(e.gruppe).Select(RepertoireKatalog.Schlicht));
            // "boden" oder "wand" sagt nichts über das Material: Parkett bekäme sonst Erdkrümel.
            worte.ExceptWith(new[] { "boden", "wand", "korn", "fein", "strasse", "road" });
            if (worte.Overlaps(new[] { "lehm", "schlamm", "waldboden" })) worte.Add("erde");
            string erstes = RepertoireKatalog.Schlicht(e.id.Split('_')[0]), gruppe = RepertoireKatalog.Schlicht(e.gruppe);
            // Am meisten zählt der Anfang der Kennung (beton_rissig), dann die Gruppe (metall, holz, stoff), dann Suchwörter.
            int Punkte(RepertoireEintrag d) => d.tags.Select(RepertoireKatalog.Schlicht).Where(worte.Contains).Sum(t => t == erstes ? 5 : t == gruppe ? 3 : 1);
            return Suche("detail").Where(d => Punkte(d) > 0).OrderByDescending(Punkte).FirstOrDefault();
        }

        static string DetailBild(string id)
        {
            if (!RepertoireKatalog.Vorhanden(id)) { RepertoireKatalog.Ordner(Verweis(id)); return null; }
            List<KeyValuePair<string, string>> bilder = Bau.Bilder(Bau.Voll(Verweis(id)));
            string pfad = Bau.FindeSatz(bilder, null, "detail", "detailmap", "color") ?? bilder.Select(b => b.Key).FirstOrDefault();
            if (pfad == null) Bau.Hinweis("Kein Bild für die Detailkarte " + id);
            return pfad;
        }

        // ---------- Große Flächen ----------

        /// <summary>
        /// Boden für große Flächen, dem man die Kachelung nicht ansieht: bis zu vier Lagen, die sich nach Höhe verzahnen (Kies steht aus dem Matsch,
        /// statt durchzuscheinen), dazu große helle und dunkle Flecken. Für Bau.Boden mit denselben Maßen.
        /// anteile(x, z) wie bei BodenGemisch: r = zweite, g = dritte, b = vierte Lage; null = nur die erste.
        /// </summary>
        public static Material Untergrund(string name, float breite, float laenge, Func<float, float, Color> anteile, params BodenLage[] lagen)
        {
            return Untergrund(name, breite, laenge, anteile, new UntergrundWerte(), lagen);
        }

        /// <summary>Wie oben, mit eigenen Werten für Übergang und Flecken.</summary>
        public static Material Untergrund(string name, float breite, float laenge, Func<float, float, Color> anteile, UntergrundWerte w, params BodenLage[] lagen)
        {
            if (lagen.Length < 1 || lagen.Length > 4) throw new ArgumentException("Untergrund braucht eine bis vier Lagen");
            w = w ?? new UntergrundWerte();
            anteile = anteile ?? ((x, z) => Color.clear);
            Func<float, float, Color> deckung = anteile;
            BodenLage[] alle = lagen;
            if (lagen.Length < 4 && (w.abwechslung || lagen.Length < 2))
            {
                // Dieselbe Lage größer gekachelt und anders getönt, in weichen Flecken dazwischen: bricht das Muster und die Farbe.
                BodenLage a = lagen[0];
                RepertoireEintrag e = RepertoireKatalog.Zu(a.ordner);
                float kachel = a.kachelMeter > 0f ? a.kachelMeter : e != null && e.kachelMeter > 0f ? e.kachelMeter : 2f;
                var zweite = new BodenLage(a.ordner, kachel * 1.73f, a.toenung * new Color(0.93f, 0.87f, 0.78f), a.glaette, a.normalStaerke);
                alle = lagen.Append(zweite).ToArray();
                int kanal = lagen.Length - 1; // r, g oder b
                float vx = 17.3f * w.keim + 5f, vz = 9.1f * w.keim + 31f;
                deckung = (x, z) =>
                {
                    Color c = anteile(x, z);
                    // Unbenutzte Kanäle leeren, sonst zählt dort zufällig Gesetztes als Deckung.
                    if (kanal < 1) c.r = 0f;
                    if (kanal < 2) c.g = 0f;
                    c.b = 0f;
                    float frei = 1f - Mathf.Clamp01(c.r + c.g);
                    float fleck = Mathf.PerlinNoise(x * 0.071f + vx, z * 0.071f + vz) * 0.65f + Mathf.PerlinNoise(x * 0.29f + vz, z * 0.29f + vx) * 0.35f;
                    // Die neue Lage liegt oben und geht vor: Sie bekommt nur, was die anderen übrig lassen.
                    c[kanal] = frei * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.62f, fleck));
                    return c;
                };
            }

            Material m = Bau.GemischMaterial(name, breite, laenge, deckung, true, alle);
            m.SetFloat("_UseHeightBasedBlend", 1f);
            // In Metern: um so viel darf eine Lage tiefer liegen und scheint noch durch.
            m.SetFloat("_HeightTransition", Mathf.Clamp01(Mathf.Max(0.01f, w.uebergangCm) * 0.01f));
            Texture2D flecken = w.flecken > 0f ? FleckenBild(w.keim) : null;
            for (int i = 0; i < alle.Length; i++)
            {
                RepertoireEintrag e = RepertoireKatalog.Zu(alle[i].ordner);
                string hoehe = Bau.Finde(Bau.Voll(alle[i].ordner), "disp", "displacement", "height");
                m.SetTexture("_HeightMap" + i, hoehe == null ? null : Bau.HoehenBild(hoehe));
                m.SetFloat("_HeightMapParametrization" + i, 1f); // 1 = Spanne in cm um einen Mittelwert
                m.SetFloat("_HeightTessAmplitude" + i, e != null && e.tiefeCm > 0f ? e.tiefeCm : 2f);
                m.SetFloat("_HeightTessCenter" + i, 0.5f);
                m.SetFloat("_HeightOffset" + i, 0f);
                if (i == alle.Length - 1 && alle.Length > lagen.Length) m.SetTextureOffset("_BaseColorMap" + i, new Vector2(0.37f, 0.61f));
                if (flecken == null) continue;
                // Die Detailkarte von HDRP, nur riesig: ein Bild für Helligkeit und Glätte über alle Lagen hinweg.
                m.SetTexture("_DetailMap" + i, flecken);
                m.SetTextureScale("_DetailMap" + i, Vector2.one / Mathf.Max(5f, w.fleckenMeter));
                m.SetFloat("_LinkDetailsWithBase" + i, 0f);
                m.SetFloat("_UVDetail" + i, 0f);
                m.SetFloat("_DetailAlbedoScale" + i, Mathf.Clamp01(w.flecken) * 1.6f);
                m.SetFloat("_DetailSmoothnessScale" + i, Mathf.Clamp01(w.flecken) * 0.5f);
                m.SetFloat("_DetailNormalScale" + i, 0f);
            }
            return Merke(m);
        }

        /// <summary>Kachelbares Bild mit weichen großen Flecken im Format der HDRP-Detailkarte.</summary>
        static Texture2D FleckenBild(int keim)
        {
            string name = "repertoire_flecken_" + keim.ToString(CultureInfo.InvariantCulture);
            const int n = 512;
            var bild = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            var pixel = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float hell = 0f, glatt = 0f, gewicht = 0.5f;
                    for (int o = 0; o < 5; o++, gewicht *= 0.55f)
                    {
                        int raster = 3 << o;
                        hell += (Kachelrauschen(x * raster / (float)n, y * raster / (float)n, raster, keim * 101 + o) - 0.5f) * gewicht;
                        glatt += (Kachelrauschen(x * raster / (float)n, y * raster / (float)n, raster, keim * 211 + o) - 0.5f) * gewicht;
                    }
                    pixel[y * n + x] = new Color(Mathf.Clamp01(0.5f + hell), 0.5f, Mathf.Clamp01(0.5f + glatt), 0.5f);
                }
            bild.SetPixels(pixel);
            string pfad = Bau.SchreibePng(name, bild);
            UnityEngine.Object.DestroyImmediate(bild);
            return Bau.Bild(pfad, TextureImporterType.Default, false);
        }

        /// <summary>Weiches Rauschen 0 bis 1, das sich nach "raster" Feldern nahtlos wiederholt.</summary>
        static float Kachelrauschen(float x, float y, int raster, int keim)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float Ecke(int a, int b)
            {
                unchecked
                {
                    uint h = (uint)((a % raster) * 73856093) ^ (uint)((b % raster) * 19349663) ^ (uint)(keim * 83492791);
                    h = (h ^ (h >> 13)) * 1274126177u;
                    return ((h ^ (h >> 16)) & 0xffff) / 65535f;
                }
            }
            return Mathf.Lerp(Mathf.Lerp(Ecke(ix, iy), Ecke(ix + 1, iy), fx), Mathf.Lerp(Ecke(ix, iy + 1), Ecke(ix + 1, iy + 1), fx), fy);
        }

        // ---------- Pflanzen, Bäume, Felsen ----------

        /// <summary>
        /// Vorlagen für Bau.Setze und Bau.Streuen aus einem Eintrag, Sichtweite und Stamm aus dem Katalog (0 = von dort, stamm -1 = keine Kollision).
        /// Dasselbe wie Bau.Sorten("rep:…"); Laub leuchtet gegen die Sonne.
        /// </summary>
        public static GameObject[] Sorten(string id, float weite = 0f, float stamm = 0f, bool fest = false, Color? toenung = null, float glaette = 0.6f, int maxDreiecke = 0)
        {
            return Bau.Sorten(Verweis(id), weite, stamm, fest, toenung, glaette, maxDreiecke);
        }

        // ---------- Kleinkram ----------

        /// <summary>In diesem Lauf schon gebautes Material mit diesem Namen, sonst null.</summary>
        static Material Fertiges(string name)
        {
            string pfad = Bau.Erzeugtordner + "/Material/" + Bau.Dateiname(name) + ".mat";
            return Bau.fertig.Contains(pfad) ? AssetDatabase.LoadAssetAtPath<Material>(pfad) : null;
        }

        static Material Merke(Material m)
        {
            Bau.fertig.Add(AssetDatabase.GetAssetPath(m));
            return Bau.Speichere(m);
        }

        /// <summary>Zahl für Dateinamen, 0,75 → 75.</summary>
        static string Zahl(float wert)
        {
            return Mathf.RoundToInt(wert * 100f).ToString(CultureInfo.InvariantCulture);
        }
    }
}
