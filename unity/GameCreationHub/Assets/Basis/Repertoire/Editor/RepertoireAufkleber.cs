using System;
using System.Collections.Generic;
using System.Linq;
using Basis.Hub.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Basis.Repertoire
{
    // Schmutz, Risse, Pfützen und Spuren als Decals: liegen auf allem, was im Kasten des Projektors steht.
    public static partial class Repertoire
    {
        /// <summary>
        /// Klebt ein Decal auf eine Fläche. ort = Mitte auf der Fläche, richtung = in die Fläche hinein (Boden: Vector3.down).
        /// breite 0 = echte Größe aus dem Katalog, hoehe 0 = passend zum Bild. Einträge mit "kachelt" laufen in die Länge, statt sich zu strecken.
        /// drehung in Grad auf der Fläche, deckung 0 bis 1, tiefe = Dicke des Kastens in Metern (klein halten, sonst färbt er um die Ecke ab),
        /// sicht = ab dieser Entfernung ausgeblendet, reihenfolge = höher liegt oben.
        /// </summary>
        public static DecalProjector Aufkleber(string id, Vector3 ort, Vector3 richtung, float breite = 0f, float drehung = 0f, float deckung = 1f,
            float hoehe = 0f, float tiefe = 0.3f, float sicht = 70f, Color? toenung = null, float glaette = 1f, int reihenfolge = 0, Transform eltern = null)
        {
            RepertoireEintrag e = RepertoireKatalog.Zu(Verweis(id));
            Material material = AufkleberMaterial(e, toenung, glaette, reihenfolge, out float seiten);
            if (breite <= 0f) breite = hoehe > 0f ? hoehe * seiten : e.masse.x > 0f ? e.masse.x : 1f;
            if (hoehe <= 0f) hoehe = breite / seiten;

            var go = new GameObject("Aufkleber " + e.id);
            if (eltern != null) go.transform.SetParent(eltern, false);
            richtung = richtung.sqrMagnitude < 1e-6f ? Vector3.down : richtung.normalized;
            Vector3 oben = Mathf.Abs(richtung.y) > 0.9f ? Vector3.forward : Vector3.up;
            go.transform.SetPositionAndRotation(ort, Quaternion.LookRotation(richtung, oben) * Quaternion.Euler(0f, 0f, drehung));

            var p = go.AddComponent<DecalProjector>();
            p.material = material;
            p.scaleMode = DecalScaleMode.ScaleInvariant;
            p.pivot = Vector3.zero; // Kasten mittig auf der Fläche
            p.size = new Vector3(breite, hoehe, Mathf.Max(0.02f, tiefe));
            p.fadeFactor = Mathf.Clamp01(deckung);
            // Unity nimmt den kleineren Wert aus Projektor und HDRP-Asset (dort 120 m).
            p.drawDistance = Mathf.Max(1f, sicht);
            p.fadeScale = 0.75f;
            if (e.kachelt == "x") p.uvScale = new Vector2(Mathf.Max(0.01f, breite / (hoehe * seiten)), 1f);
            if (e.kachelt == "y") p.uvScale = new Vector2(1f, Mathf.Max(0.01f, hoehe * seiten / breite));
            // Nicht um Kanten ziehen. Das wertet HDRP nur mit eingeschalteten "Decal Layers" aus.
            if (HdrpWerte()?.supportDecalLayers == true)
            {
                p.startAngleFade = 45f;
                p.endAngleFade = 75f;
            }
            return p;
        }

        /// <summary>Spiegelt ein Decal waagrecht: aus einem Bild werden zwei.</summary>
        static void Spiegele(DecalProjector p)
        {
            Vector2 s = p.uvScale;
            p.uvScale = new Vector2(-s.x, s.y);
            p.uvBias = new Vector2(p.uvBias.x + s.x, p.uvBias.y);
        }

        static RenderPipelineSettings? HdrpWerte()
        {
            return GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset a ? a.currentPlatformRenderPipelineSettings : (RenderPipelineSettings?)null;
        }

        /// <summary>HDRP/Decal mit genau den Kanälen, für die es Bilder gibt. seiten = Breite durch Höhe des Bilds.</summary>
        static Material AufkleberMaterial(RepertoireEintrag e, Color? toenung, float glaette, int reihenfolge, out float seiten)
        {
            string name = "decal_" + e.id + (toenung == null ? "" : "_" + ColorUtility.ToHtmlStringRGB(toenung.Value)) + (glaette == 1f ? "" : "_g" + Zahl(glaette))
                + (reihenfolge == 0 ? "" : "_r" + reihenfolge);
            bool masse = e.masse.x > 0f && e.masse.y > 0f;
            seiten = masse ? e.masse.x / e.masse.y : 1f;
            Material schon = Fertiges(name);
            if (schon != null && masse) return schon;

            string ordner = Bau.Voll(Verweis(e.id));
            bool da = RepertoireKatalog.Vorhanden(e.id);
            List<KeyValuePair<string, string>> bilder = da ? Bau.Bilder(ordner) : new List<KeyValuePair<string, string>>();
            string farbe = Bau.FindeSatz(bilder, null, Bau.FarbArten), normal = Bau.FindeSatz(bilder, null, Bau.NormalArten), arm = Bau.FindeSatz(bilder, null, "arm");
            if (!masse && AssetImporter.GetAtPath(farbe ?? normal ?? "") is TextureImporter imp)
            {
                imp.GetSourceTextureWidthAndHeight(out int b, out int h);
                if (b > 0 && h > 0) seiten = b / (float)h;
            }
            if (schon != null) return schon;
            if (da && farbe == null) Bau.Hinweis("Kein Farbbild (_color.png) für den Aufkleber " + e.id);

            Material m = Bau.HoleMaterial(name, "HDRP/Decal");
            Color ton = toenung ?? e.toenung ?? Color.white;
            // Ohne Bild unsichtbar statt eines weißen Kastens.
            ton.a = farbe == null ? 0f : 1f;
            m.SetColor("_BaseColor", ton);
            m.SetTexture("_BaseColorMap", DecalBild(farbe, TextureImporterType.Default, true, e.kachelt));
            m.SetTexture("_NormalMap", DecalBild(normal, TextureImporterType.NormalMap, false, e.kachelt));
            Texture2D maske = arm == null ? null : DecalBild(Bau.MaskenDatei(name, null, null, null, 0f, arm), TextureImporterType.Default, false, e.kachelt);
            m.SetTexture("_MaskMap", maske);
            // Das Alpha des Farbbilds gilt für alle Kanäle, nicht der blaue Kanal der Maske.
            m.SetFloat("_DecalBlend", 1f);
            m.SetFloat("_NormalBlendSrc", 0f);
            m.SetFloat("_MaskBlendSrc", 0f);
            m.SetFloat("_DrawOrder", reihenfolge);
            // Metall und Umgebungsschatten kann HDRP nur mit "Metal and Ambient Occlusion Properties" (vierter Puffer) getrennt mischen.
            bool vierKanaele = maske != null && HdrpWerte()?.decalSettings.perChannelMask == true;
            m.SetFloat("_AffectAlbedo", 1f);
            m.SetFloat("_AffectNormal", normal != null ? 1f : 0f);
            m.SetFloat("_AffectSmoothness", maske != null ? 1f : 0f);
            m.SetFloat("_AffectMetal", vierKanaele ? 1f : 0f);
            m.SetFloat("_AffectAO", vierKanaele ? 1f : 0f);
            m.SetFloat("_AffectEmission", 0f);
            m.SetFloat("_SmoothnessRemapMin", 0f);
            m.SetFloat("_SmoothnessRemapMax", Mathf.Clamp01(glaette * e.glaette));
            return Merke(m);
        }

        /// <summary>Bild für ein Decal: Ränder geklemmt, damit die Gegenseite nicht durchblitzt; kachelnde laufen durch.</summary>
        static Texture2D DecalBild(string pfad, TextureImporterType art, bool farbe, string kachelt)
        {
            if (string.IsNullOrEmpty(pfad)) return null;
            if (!(AssetImporter.GetAtPath(pfad) is TextureImporter imp)) { Bau.Hinweis("Das Bild " + pfad + " lässt sich nicht einlesen"); return null; }
            Bau.StelleRepertoireBild(imp, art, farbe, false, string.IsNullOrEmpty(kachelt) ? TextureWrapMode.Clamp : TextureWrapMode.Repeat, 2048);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
        }

        // ---------- Verwittern ----------

        /// <summary>
        /// Macht eine Wand alt: Schmutzkante am Fuß, Läufer unter der Oberkante, Risse und abgeplatzte Stellen.
        /// von/bis = Fußpunkte auf der Oberfläche, von links nach rechts gesehen, wenn man vor der Wand steht. hoehe = Höhe der Wand in Metern.
        /// staerke 0 = fast neu, 0,5 = normal gealtert, 1 = verfallen. Gleicher Keim = gleiches Ergebnis. Feucht (moos) passt zu Wald, Hof und Nordseite.
        /// </summary>
        public static Transform Verwittern(string name, Vector3 von, Vector3 bis, float hoehe, float staerke = 0.5f, int keim = 1, bool feucht = false, Transform eltern = null)
        {
            Transform gruppe = Bau.Gruppe(name, eltern);
            staerke = Mathf.Clamp01(staerke);
            Vector3 strecke = bis - von;
            float lang = strecke.magnitude;
            if (lang < 0.3f || hoehe < 0.3f || staerke <= 0f) return gruppe;
            Vector3 rechts = strecke / lang, hinein = Vector3.Cross(rechts, Vector3.up).normalized;
            var wuerfel = new System.Random(keim);
            float Z(float a, float b) => a + (b - a) * (float)wuerfel.NextDouble();
            // Bruchteile auswürfeln: 2,3 Risse sind meistens zwei, manchmal drei.
            int Anzahl(float erwartet) => Mathf.FloorToInt(erwartet + Z(0f, 1f));

            // Schmutzkante: durchgehend, aus Stücken verschiedener Länge, damit sich nichts wiederholt.
            RepertoireEintrag[] kanten = Waehle("wand", "schmutzkante_wand", feucht ? "moos_fuss" : "schmutzkante_wand", staerke > 0.6f ? "schlammkante_wand" : "schmutzkante_wand");
            for (float x = 0f; kanten.Length > 0 && x < lang - 0.05f;)
            {
                RepertoireEintrag e = kanten[wuerfel.Next(kanten.Length)];
                float b = Mathf.Min(lang - x, Z(3f, 6f)), h = Mathf.Min(hoehe, Mathf.Max(0.3f, e.masse.y) * Mathf.Lerp(0.55f, 1.15f, staerke) * Z(0.85f, 1.2f));
                // Ein Stück unter den Boden: Gelände ist nie ganz eben.
                DecalProjector p = Aufkleber(e.id, von + rechts * (x + b * 0.5f) + Vector3.up * (h * 0.5f - 0.03f), hinein, b, 0f, Mathf.Lerp(0.45f, 1f, staerke), h, 0.25f, eltern: gruppe);
                p.uvBias = new Vector2(Z(0f, 1f), 0f);
                if (wuerfel.Next(2) == 0) Spiegele(p);
                x += b;
            }

            // Läufer: beginnen an der Oberkante, wo Wasser über den Rand kommt.
            RepertoireEintrag[] laeufer = Waehle("wand", "laeufer_regen_01", "laeufer_regen_02", staerke > 0.5f ? "laeufer_rost_02" : "laeufer_regen_02");
            for (int i = Anzahl(lang * staerke * 0.45f); laeufer.Length > 0 && i > 0; i--)
            {
                RepertoireEintrag e = laeufer[wuerfel.Next(laeufer.Length)];
                float h = Mathf.Min(hoehe * 0.85f, Mathf.Max(0.5f, e.masse.y) * Z(0.7f, 1.3f)), b = h * e.masse.x / Mathf.Max(0.1f, e.masse.y);
                if (b > lang) continue;
                DecalProjector p = Aufkleber(e.id, von + rechts * Z(b * 0.5f, lang - b * 0.5f) + Vector3.up * (hoehe - h * 0.5f), hinein, b, 0f, Z(0.45f, 0.95f) * Mathf.Lerp(0.6f, 1f, staerke), h, 0.25f, reihenfolge: 1, eltern: gruppe);
                if (wuerfel.Next(2) == 0) Spiegele(p);
            }

            // Risse und fehlender Putz: wenige, dafür sichtbar.
            RepertoireEintrag[] risse = Waehle("wand", "riss_wand_01", "riss_wand_02");
            Verstreue(risse, Anzahl(lang * hoehe * staerke * 0.035f), 2);
            if (staerke > 0.55f) Verstreue(Waehle("wand", "putz_ab_klein", "putz_ab_klein", "putz_ab_gross"), Anzahl(lang * hoehe * (staerke - 0.5f) * 0.05f), 3);
            return gruppe;

            void Verstreue(RepertoireEintrag[] auswahl, int anzahl, int reihenfolge)
            {
                for (int i = 0; auswahl.Length > 0 && i < Mathf.Min(anzahl, 40); i++)
                {
                    RepertoireEintrag e = auswahl[wuerfel.Next(auswahl.Length)];
                    float g = Z(0.7f, 1.15f), b = Mathf.Max(0.2f, e.masse.x) * g, h = Mathf.Max(0.2f, e.masse.y) * g;
                    if (b > lang || h > hoehe) continue;
                    Vector3 ort = von + rechts * Z(b * 0.5f, lang - b * 0.5f) + Vector3.up * Z(h * 0.5f, hoehe - h * 0.5f);
                    DecalProjector p = Aufkleber(e.id, ort, hinein, b, e.drehen ? Z(-12f, 12f) : 0f, Z(0.75f, 1f), h, 0.25f, reihenfolge: reihenfolge, eltern: gruppe);
                    if (wuerfel.Next(2) == 0) Spiegele(p);
                }
            }
        }

        /// <summary>
        /// Macht Straßen, Höfe und Hallenböden benutzt: Risse, Ölflecken, Reifenspuren, bei nass &gt; 0 Pfützen, mit laub auch Blätter.
        /// hoehe(x, z) = Bodenhöhe (null = eben bei 0), wo(x, z) = Wahrscheinlichkeit 0 bis 1 (null = überall). Höchstens 300 Stück.
        /// </summary>
        public static Transform BodenSchmutz(string name, Vector2 mitte, Vector2 groesse, float staerke = 0.5f, float nass = 0f, bool laub = false,
            Func<float, float, float> hoehe = null, Func<float, float, float> wo = null, int keim = 1, Transform eltern = null)
        {
            Transform gruppe = Bau.Gruppe(name, eltern);
            hoehe = hoehe ?? ((x, z) => 0f);
            var wuerfel = new System.Random(keim);
            float Z(float a, float b) => a + (b - a) * (float)wuerfel.NextDouble();
            float flaeche = groesse.x * groesse.y;

            Verteile(Waehle("boden", "riss_asphalt_lang", "riss_asphalt_netz"), flaeche * staerke / 45f, 0, 0.6f, 1f);
            Verteile(Waehle("boden", "oelfleck_01", "oelfleck_02", "oelfleck_02"), flaeche * staerke / 70f, 1, 0.4f, 0.9f);
            Verteile(Waehle("boden", "bremsspur", "reifen_gerade"), flaeche * staerke / 160f, 1, 0.35f, 0.8f);
            if (nass > 0f) Verteile(Waehle("boden", "pfuetze_01", "pfuetze_02"), flaeche * nass / 35f, 2, 0.85f, 1f);
            // laub_02 ist ein Streifen für Kanten, frei auf der Fläche sähe man seine gerade Seite.
            if (laub) Verteile(Waehle("boden", "laub_01"), flaeche / 22f, 3, 0.9f, 1f);
            return gruppe;

            void Verteile(RepertoireEintrag[] auswahl, float erwartet, int reihenfolge, float zart, float stark)
            {
                int anzahl = Mathf.Min(60, Mathf.FloorToInt(erwartet + Z(0f, 1f)));
                for (int i = 0; auswahl.Length > 0 && i < anzahl; i++)
                {
                    float x = mitte.x + Z(-0.5f, 0.5f) * groesse.x, z = mitte.y + Z(-0.5f, 0.5f) * groesse.y, wurf = Z(0f, 1f), dreh = Z(0f, 360f), g = Z(0.75f, 1.25f), d = Z(zart, stark);
                    RepertoireEintrag e = auswahl[wuerfel.Next(auswahl.Length)];
                    if (wo != null && wurf >= wo(x, z)) continue;
                    // Dem Gefälle folgen, sonst schneidet der flache Kasten den Hang nur an.
                    const float s = 0.5f;
                    var oben = new Vector3(hoehe(x - s, z) - hoehe(x + s, z), 2f * s, hoehe(x, z - s) - hoehe(x, z + s)).normalized;
                    DecalProjector p = Aufkleber(e.id, new Vector3(x, hoehe(x, z), z), -oben, Mathf.Max(0.3f, e.masse.x) * g, e.drehen ? dreh : 0f, d, 0f, 0.4f, 60f, reihenfolge: reihenfolge, eltern: gruppe);
                    if (wuerfel.Next(2) == 0) Spiegele(p);
                }
            }
        }

        /// <summary>
        /// Die gewünschten Decals, soweit sie da sind (doppelt genannte kommen öfter). Ist keins davon da: irgendwelche aus dem Katalog für diese Fläche,
        /// die im Namen dasselbe erste Wort haben. Sonst leer, mit Hinweis.
        /// </summary>
        static RepertoireEintrag[] Waehle(string flaeche, params string[] ids)
        {
            RepertoireEintrag[] da = ids.Select(RepertoireKatalog.Eintrag).Where(e => e != null && RepertoireKatalog.Vorhanden(e.id)).ToArray();
            if (da.Length > 0) return da;
            string wort = ids[0].Split('_')[0];
            da = Suche("decal").Where(e => e.id.StartsWith(wort, StringComparison.Ordinal) && (e.flaeche == "" || e.flaeche == flaeche) && RepertoireKatalog.Vorhanden(e.id)).ToArray();
            if (da.Length == 0) Bau.Hinweis("Für die Verwitterung fehlen im Repertoire: " + string.Join(", ", ids.Distinct()));
            return da;
        }
    }
}
