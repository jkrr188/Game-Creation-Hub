using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Basis.Hub.Editor;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Spiele.Meridian
{
    /// <summary>
    /// Die Sternwarte hinter der Unschärfe: runder Saal unter einer gemalten Sternenkuppel, rechts hinten der offene Kuppelspalt mit dem Teleskop davor,
    /// ringsum petrolfarbene Täfelung, Bücherschränke und Messingleuchten. Zwischen Kamera (0, 0, -15) und Globus steht nichts. Hinter der Kamera leuchtet ein großes Fenster:
    /// Man sieht es nie, aber Lack und Messing spiegeln es. Der Raum wirft keine Schatten, sonst käme das Hauptlicht nicht herein.
    /// Himmelsrichtungen in Grad: 0 = Nord (+Z, hinter dem Globus), 90 = Ost (+X).
    /// </summary>
    public static partial class Bauplan
    {
        /// <summary>Radius des Saals, Höhe der Wandkante (darüber beginnt die Kuppel), Richtung des Kuppelspalts.</summary>
        const float Saal = 30f, Wandkante = 2.6f, Spalt = 38f;

        static void Raum()
        {
            Transform gruppe = Bau.Gruppe("Sternwarte");
            Gestell();

            Material parkett = Bau.Material("Parkett", "rep:parkett", 15f, 0.85f, 0.8f, 0f, new Color(0.34f, 0.31f, 0.29f));
            Material stein = Bau.Material("Marmorband", "rep:marmor", 7f, 0.8f, 0.8f, 0f, new Color(0.20f, 0.26f, 0.29f));
            // Petrol lackierte Täfelung: kühl gegen das Messing, und anders als das Nussholz in Inselreiche.
            Material wand = Bau.Farbe("Wandlack", new Color(0.13f, 0.225f, 0.255f), 0.42f);

            const float b = Mass.Boden;
            // Boden: Parkett, darin zwei Ringe aus Messing mit einem Band aus dunklem Marmor.
            Drehflaeche("Boden Mitte", new[] { new Vector2(0.01f, b), new Vector2(11f, b) }, parkett, gruppe, Auflage.Boden);
            Drehflaeche("Bodenring innen", new[] { new Vector2(11f, b), new Vector2(11f, b + 0.03f), new Vector2(11.25f, b + 0.03f), new Vector2(11.25f, b) }, katalog.messing, gruppe);
            Drehflaeche("Marmorband", new[] { new Vector2(11.25f, b), new Vector2(14f, b) }, stein, gruppe, Auflage.Boden);
            Drehflaeche("Bodenring außen", new[] { new Vector2(14f, b), new Vector2(14f, b + 0.03f), new Vector2(14.25f, b + 0.03f), new Vector2(14.25f, b) }, katalog.messing, gruppe);
            Drehflaeche("Boden außen", new[] { new Vector2(14.25f, b), new Vector2(Saal, b) }, parkett, gruppe, Auflage.Boden);

            // Wand mit Sockel und Gesims, alles in einem Zug von unten nach oben: So zeigen die Flächen von selbst nach innen.
            Drehflaeche("Sockel", new[] { new Vector2(Saal - 0.7f, b), new Vector2(Saal - 0.7f, b + 1.1f), new Vector2(Saal - 0.45f, b + 1.35f), new Vector2(Saal, b + 1.4f) }, wand, gruppe);
            Drehflaeche("Rundwand", new[] { new Vector2(Saal, b + 1.4f), new Vector2(Saal, Wandkante - 1.2f) }, wand, gruppe);
            Drehflaeche("Gesims", new[] { new Vector2(Saal, Wandkante - 1.2f), new Vector2(Saal - 0.4f, Wandkante - 0.9f), new Vector2(Saal - 0.4f, Wandkante - 0.5f), new Vector2(Saal - 1.1f, Wandkante - 0.1f), new Vector2(Saal - 1.1f, Wandkante + 0.25f), new Vector2(Saal, Wandkante + 0.3f) }, wand, gruppe);
            Drehflaeche("Gesimsleiste", new[] { new Vector2(Saal - 1.1f, Wandkante - 0.02f), new Vector2(Saal - 1.18f, Wandkante + 0.02f), new Vector2(Saal - 1.18f, Wandkante + 0.18f), new Vector2(Saal - 1.1f, Wandkante + 0.22f) }, katalog.messing, gruppe);

            Kuppel(gruppe);
            Rundgang(gruppe, wand);
            Geraete(gruppe, stein);
            Spiegelfenster(gruppe);

            foreach (Renderer r in gruppe.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            // Spiegelungen auf Figuren, Meer und Ring: von vorn aufgenommen, weil dort hinschaut, was die Kamera sieht.
            Bau.Reflexionssonde("Spiegelung Sternwarte", new Vector3(0f, 2f, -9f), new Vector3(74f, 40f, 78f));
        }

        /// <summary>Meridianring mit Säule und der Arm mit der Sonne. Beide bewegen sich, deshalb nicht fest.</summary>
        static void Gestell()
        {
            katalog.gestell = Bau.Gruppe("Gestell");
            GameObject ring = Modell("Modelle/ring");
            if (ring != null) ring.transform.SetParent(katalog.gestell, false);
            // Bei Drehung 0 steht die Sonne bei +Z. Quaternion.Euler(0, w, 0) dreht sie um die Achse des Globus.
            // Sie läuft auf halber Höhe zum Pol: vorn über dem Bildrand, an den Seiten sichtbar, hinten vom Globus verdeckt.
            katalog.sonnenarm = Bau.Gruppe("Sonnenarm");
            GameObject arm = Modell("Modelle/sonne");
            if (arm != null)
            {
                arm.transform.SetParent(katalog.sonnenarm, false);
                // Sonst wandert sein Schatten über die Karte.
                foreach (Renderer r in arm.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            // Schwacher warmer Schein unter der Sonne, man sieht am Globus, wo sie steht.
            Light schein = Bau.Lampe("Sonnenschein", new Vector3(0f, 4.0f, 5.5f), 2400f, 2700f, 6.5f);
            schein.transform.SetParent(katalog.sonnenarm, false);
            schein.GetComponent<HDAdditionalLightData>().shapeRadius = 0.3f;
            katalog.sonnenarm.localRotation = Quaternion.Euler(0f, 112f, 0f);
        }

        // ---------- Kuppel ----------

        static void Kuppel(Transform gruppe)
        {
            Material himmel = Bau.Farbe("Kuppel", Color.white, 0.12f);
            Texture2D gemalt = Bild("Texturen/kuppel/color.jpg", true, 4096, TextureWrapMode.Clamp), sterne = Bild("Texturen/kuppel/leucht.jpg", true, 2048, TextureWrapMode.Clamp);
            if (gemalt != null) himmel.SetTexture("_BaseColorMap", gemalt);
            Leuchte(himmel, sterne, 42f);

            const int stufen = 24;
            var profil = new Vector2[stufen + 1];
            for (int i = 0; i <= stufen; i++) profil[i] = KuppelPunkt(i / (float)stufen * 89.8f, Saal);
            Drehflaeche("Kuppel", profil, himmel, gruppe, Auflage.Kuppel);

            // Rippen aus Messing auf den Stundenlinien, nur jede zweite. Am Spalt stehen eigene Schienen.
            for (int i = 0; i < 12; i++)
                if (Mathf.Abs(Mathf.DeltaAngle(i * 30f + 7.5f, Spalt)) > 12f) Rippe("Kuppelrippe", i * 30f + 7.5f, 0f, 78f, 0.30f, katalog.messing, gruppe);
            Drehflaeche("Scheitelring", new[] { KuppelPunkt(77f, Saal - 0.05f), KuppelPunkt(77f, Saal - 0.45f), KuppelPunkt(79f, Saal - 0.45f), KuppelPunkt(79f, Saal - 0.05f) }, katalog.messing, gruppe);

            // Spalt: Streifen Nachthimmel vor der Kuppel, seitlich Schienen, unten eine Schwelle.
            Material nacht = Bau.Farbe("Nachthimmel", Color.black, 0.1f);
            Leuchte(nacht, Bild("Texturen/spalt/leucht.jpg", true, 4096, TextureWrapMode.Clamp), 70f);
            const float halb = 7f, oben = 72f;
            var orte = new List<Vector3>();
            var normalen = new List<Vector3>();
            var uv = new List<Vector2>();
            var ecken = new List<int>();
            const int nh = 24, nb = 6;
            for (int i = 0; i <= nh; i++)
                for (int k = 0; k <= nb; k++)
                {
                    Vector2 p = KuppelPunkt(i / (float)nh * oben, Saal - 0.12f);
                    // Der Spalt bleibt gleich breit, statt zum Scheitel hin zusammenzulaufen.
                    float seite = (k / (float)nb * 2f - 1f) * Mathf.Sin(halb * Mathf.Deg2Rad) * (Saal - 0.12f), tief = Mathf.Sqrt(Mathf.Max(0f, p.x * p.x - seite * seite));
                    Vector3 ort = Quaternion.Euler(0f, Spalt, 0f) * new Vector3(seite, p.y, tief);
                    orte.Add(ort);
                    normalen.Add((new Vector3(0f, Wandkante, 0f) - ort).normalized);
                    uv.Add(new Vector2(k / (float)nb, i / (float)nh));
                }
            for (int i = 0; i < nh; i++)
                for (int k = 0; k < nb; k++)
                {
                    int a = i * (nb + 1) + k, c = a + nb + 1;
                    ecken.AddRange(new[] { a, c, a + 1, a + 1, c, c + 1 });
                }
            Lege("Nachthimmel", Bau.Netz("nachthimmel", Zusammen(orte, normalen, uv, ecken)), nacht, Vector3.zero, gruppe);
            for (int s = -1; s <= 1; s += 2) Schiene(s * Mathf.Sin(halb * Mathf.Deg2Rad) * Saal, oben, gruppe);
        }

        /// <summary>Punkt der Kuppel: x = Abstand von der Achse, y = Höhe. grad = 0 an der Wandkante, 90 im Scheitel.</summary>
        static Vector2 KuppelPunkt(float grad, float radius) => new Vector2(Mathf.Cos(grad * Mathf.Deg2Rad) * radius, Wandkante + Mathf.Sin(grad * Mathf.Deg2Rad) * radius);

        /// <summary>Schmale Leiste an der Kuppel entlang, von grad a bis b.</summary>
        static void Rippe(string name, float richtung, float a, float b, float breit, Material m, Transform gruppe)
        {
            const int n = 26;
            var weg = new Vector3[n + 1];
            for (int i = 0; i <= n; i++) { Vector2 p = KuppelPunkt(Mathf.Lerp(a, b, i / (float)n), Saal); weg[i] = new Vector3(0f, p.y, p.x); }
            Leiste(name, weg, breit, 0.32f, m, gruppe).transform.localRotation = Quaternion.Euler(0f, richtung, 0f);
        }

        static void Schiene(float seite, float oben, Transform gruppe)
        {
            const int n = 26;
            var weg = new Vector3[n + 1];
            for (int i = 0; i <= n; i++) { Vector2 p = KuppelPunkt(i / (float)n * oben, Saal); weg[i] = new Vector3(seite, p.y, Mathf.Sqrt(Mathf.Max(0f, p.x * p.x - seite * seite))); }
            Leiste("Spaltschiene", weg, 0.55f, 0.6f, katalog.messing, gruppe).transform.localRotation = Quaternion.Euler(0f, Spalt, 0f);
        }

        /// <summary>Rechteckiges Profil entlang eines Wegs in der Ebene x = fest: breit in x, dick zur Mitte des Saals hin.</summary>
        static GameObject Leiste(string name, Vector3[] weg, float breit, float dick, Material m, Transform gruppe)
        {
            var orte = new List<Vector3>();
            var normalen = new List<Vector3>();
            var uv = new List<Vector2>();
            var ecken = new List<int>();
            float x = breit * 0.5f, lang = 0f;
            var innen = new Vector3[weg.Length];
            for (int i = 0; i < weg.Length; i++) innen[i] = (new Vector3(weg[i].x, Wandkante, 0f) - weg[i]).normalized;
            void Streifen(System.Func<int, Vector3> p, System.Func<int, Vector3> q, System.Func<int, Vector3> n, float b)
            {
                lang = 0f;
                for (int i = 0; i < weg.Length; i++)
                {
                    if (i > 0) lang += (weg[i] - weg[i - 1]).magnitude;
                    int a = orte.Count;
                    orte.Add(p(i)); orte.Add(q(i));
                    normalen.Add(n(i)); normalen.Add(n(i));
                    uv.Add(new Vector2(0f, lang)); uv.Add(new Vector2(b, lang));
                    if (i == 0) continue;
                    ecken.AddRange(new[] { a - 2, a, a - 1, a - 1, a, a + 1 });
                }
            }
            Vector3 L = Vector3.left * x, R = Vector3.right * x;
            Streifen(i => weg[i] + innen[i] * dick + L, i => weg[i] + innen[i] * dick + R, i => innen[i], breit);
            Streifen(i => weg[i] + L, i => weg[i] + innen[i] * dick + L, i => Vector3.left, dick);
            Streifen(i => weg[i] + innen[i] * dick + R, i => weg[i] + R, i => Vector3.right, dick);
            // Alle Leisten mit gleichen Maßen teilen sich ein Netz.
            string netz = "leiste_" + name + "_" + Mathf.RoundToInt(weg[0].x * 100f) + "_" + weg.Length;
            return Lege(name, Bau.Netz(netz, Zusammen(orte, normalen, uv, ecken)), m, Vector3.zero, gruppe);
        }

        /// <summary>Leuchtbild auf ein Material aus <see cref="Bau.Farbe"/>. nits = Helligkeit von reinem Weiß im Bild.</summary>
        static void Leuchte(Material m, Texture2D bild, float nits)
        {
            if (bild == null) return;
            m.SetFloat("_UseEmissiveIntensity", 0f);
            m.SetTexture("_EmissiveColorMap", bild);
            m.SetColor("_EmissiveColor", Color.white * nits);
            HDMaterial.ValidateMaterial(m);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
        }

        // ---------- Einrichtung ----------

        /// <summary>Punkt im Saal: Richtung in Grad (0 = +Z, 90 = +X) und Abstand von der Mitte.</summary>
        static Vector3 Rund(float richtung, float abstand, float y) => new Vector3(Mathf.Sin(richtung * Mathf.Deg2Rad) * abstand, y, Mathf.Cos(richtung * Mathf.Deg2Rad) * abstand);

        /// <summary>Alle 15 Grad ein Pfeiler, dazwischen Bücherschränke. An jedem zweiten Pfeiler eine Leuchte.</summary>
        static void Rundgang(Transform gruppe, Material wand)
        {
            const float b = Mass.Boden;
            float hoch = Wandkante - 1.2f - b;
            GameObject schrank = Modell("Modelle/regal"), leuchte = Modell("Modelle/leuchte");
            for (int i = 0; i < 24; i++)
            {
                float w = i * 15f + 7.5f;
                Bau.Quader("Wandpfeiler", Rund(w, Saal - 0.35f, b), new Vector3(1.5f, hoch, 0.9f), wand, w, 0.08f, gruppe);
                Bau.Quader("Pfeilerband", Rund(w, Saal - 0.38f, b + hoch - 0.9f), new Vector3(1.62f, 0.22f, 1.0f), katalog.messing, w, 0.04f, gruppe);
                // Unter dem Spalt und hinter der Kamera bleiben die Felder frei.
                float mitte = i * 15f;
                bool frei = Mathf.Abs(Mathf.DeltaAngle(mitte, Spalt)) < 11f || Mathf.Abs(Mathf.DeltaAngle(mitte, 180f)) < 40f;
                if (!frei) Stell(schrank, "Bücherschrank", Rund(mitte, Saal - 0.75f, b), mitte + 180f, 1f, gruppe);
                if (i % 2 == 0) continue;
                Stell(leuchte, "Wandleuchte", Rund(w, Saal - 0.8f, b + 5.6f), w + 180f, 1.25f, gruppe);
                // Die Reichweite endet vor dem Globus: Die Lampen erhellen nur Wand und Boden.
                Light l = Bau.Lampe("Wandlicht", Rund(w, Saal - 3.4f, b + 7.6f), 80000f, 2750f, 18f);
                l.transform.SetParent(gruppe, true);
                var hd = l.GetComponent<HDAdditionalLightData>();
                hd.shapeRadius = 0.6f;
                hd.volumetricDimmer = 0.4f;
            }
            if (schrank != null) Object.DestroyImmediate(schrank);
            if (leuchte != null) Object.DestroyImmediate(leuchte);
        }

        /// <summary>Rechts das Teleskop vor dem Spalt, links Armillarsphäre und Büste. Beides so weit außen, dass man es neben dem Globus sieht.</summary>
        static void Geraete(Transform gruppe, Material stein)
        {
            const float b = Mass.Boden;
            GameObject teleskop = Modell("Modelle/teleskop"), armillar = Modell("Modelle/armillar");
            Bau.Zylinder("Teleskopsockel", Rund(43f, 23f, b), 3.6f, 0.45f, stein, 3.5f, 48, gruppe);
            Stell(teleskop, "Teleskop", Rund(43f, 23f, b + 0.45f), 66f, 1f, gruppe);
            Bau.Zylinder("Sockel Armillar", Rund(-49f, 21.5f, b), 1.9f, 2.4f, stein, 1.75f, 40, gruppe);
            Stell(armillar, "Armillarsphäre", Rund(-49f, 21.5f, b + 2.4f), 25f, 1.15f, gruppe);
            if (teleskop != null) Object.DestroyImmediate(teleskop);
            if (armillar != null) Object.DestroyImmediate(armillar);

            Bau.Zylinder("Säule Büste", Rund(-38f, 26.5f, b), 0.95f, 5.2f, stein, 0.85f, 32, gruppe);
            Fremd("Büste", "rep:bueste_marmor", Rund(-38f, 26.5f, b + 5.2f), 142f, 6f, gruppe);

            // Kleine Lampen: am Fuß des Teleskops und vor der Armillarsphäre.
            foreach (Vector3 ort in new[] { Rund(38f, 19f, b + 3.4f), Rund(-42f, 19f, b + 6.4f) })
            {
                Light l = Bau.Lampe("Leselicht", ort, 13000f, 2700f, 12f);
                l.transform.SetParent(gruppe, true);
                l.GetComponent<HDAdditionalLightData>().shapeRadius = 0.5f;
            }
        }

        /// <summary>Hohes Fenster hinter der Kamera, nur für Spiegelungen in Lack, Messing und Meer.</summary>
        static void Spiegelfenster(Transform gruppe)
        {
            Material kuehl = Bau.Farbe("Fenster kühl", new Color(0.80f, 0.90f, 1f), 0.5f, 0f, 260f), warm = Bau.Farbe("Fenster warm", new Color(1f, 0.80f, 0.56f), 0.5f, 0f, 150f);
            for (int s = 0; s < 3; s++)
                for (int z = 0; z < 2; z++)
                {
                    float w = 206f + s * 8.5f;
                    Bau.Quader("Fensterscheibe", Rund(w, Saal - 3f, 6.5f + z * 5.6f), new Vector3(3.6f, 5.0f, 0.1f), kuehl, w, 0f, gruppe);
                }
            for (int s = 0; s < 2; s++) Bau.Quader("Lampenfeld", Rund(140f + s * 9f, Saal - 3f, 2.8f), new Vector3(3.2f, 4.2f, 0.1f), warm, 140f + s * 9f, 0f, gruppe);
        }

        static void Stell(GameObject vorlage, string name, Vector3 ort, float drehung, float groesse, Transform eltern)
        {
            if (vorlage == null) return;
            GameObject go = Object.Instantiate(vorlage, eltern, false);
            go.name = name;
            go.transform.localPosition = ort;
            go.transform.localRotation = Quaternion.Euler(0f, drehung, 0f) * vorlage.transform.localRotation;
            go.transform.localScale = vorlage.transform.localScale * groesse;
            Bau.Fest(go);
        }

        /// <summary>Teil aus dem Repertoire. Ist es nicht geladen, baut die Szene ohne es weiter.</summary>
        static void Fremd(string name, string id, Vector3 fuss, float drehung, float groesse, Transform eltern)
        {
            if (Bau.Vorhanden(id)) Bau.Modell(name, id, fuss, drehung, groesse, eltern);
            else Bau.Hinweis(name + " fehlt, " + id + " ist nicht geladen");
        }

        // ---------- Drehflächen ----------

        /// <summary>Wie das Bild auf der Fläche liegt: Wand = Bogenlänge und Höhe, Boden = von oben, Kuppel = Fischauge mit dem Scheitel in der Mitte.</summary>
        enum Auflage { Wand, Boden, Kuppel }

        /// <summary>
        /// Profil (x = Abstand von der Achse, y = Höhe) um die Hochachse gedreht. Die sichtbare Seite liegt links vom Weg:
        /// am Boden nach außen gegangen zeigt sie nach oben, an der Wand nach oben gegangen nach innen.
        /// </summary>
        static void Drehflaeche(string name, Vector2[] profil, Material m, Transform gruppe, Auflage lage = Auflage.Wand)
        {
            const int teile = 144;
            var orte = new List<Vector3>();
            var normalen = new List<Vector3>();
            var uv = new List<Vector2>();
            var ecken = new List<int>();
            int glieder = profil.Length - 1;
            var links = new Vector2[glieder];
            for (int g = 0; g < glieder; g++)
            {
                Vector2 d = (profil[g + 1] - profil[g]).normalized;
                links[g] = new Vector2(-d.y, d.x);
            }
            float lang = 0f;
            for (int g = 0; g < glieder; g++)
            {
                Vector2 na = g > 0 && Vector2.Dot(links[g], links[g - 1]) > 0.8f ? (links[g] + links[g - 1]).normalized : links[g];
                Vector2 nb = g < glieder - 1 && Vector2.Dot(links[g], links[g + 1]) > 0.8f ? (links[g] + links[g + 1]).normalized : links[g];
                float weiter = lang + (profil[g + 1] - profil[g]).magnitude;
                int anfang = orte.Count;
                for (int i = 0; i <= teile; i++)
                {
                    float w = i / (float)teile * Mathf.PI * 2f;
                    var aus = new Vector3(Mathf.Sin(w), 0f, Mathf.Cos(w));
                    for (int e = 0; e < 2; e++)
                    {
                        Vector2 p = profil[g + e], n = e == 0 ? na : nb;
                        orte.Add(aus * p.x + Vector3.up * p.y);
                        normalen.Add((aus * n.x + Vector3.up * n.y).normalized);
                        if (lage == Auflage.Boden) uv.Add(new Vector2(aus.x * p.x, aus.z * p.x));
                        else if (lage == Auflage.Kuppel)
                        {
                            float r = 0.4925f * (1f - Mathf.Atan2(p.y - Wandkante, p.x) / (Mathf.PI * 0.5f));
                            uv.Add(new Vector2(0.5f + aus.x * r, 0.5f + aus.z * r));
                        }
                        else uv.Add(new Vector2(w * Saal, e == 0 ? lang : weiter));
                    }
                }
                for (int i = 0; i < teile; i++)
                {
                    int a = anfang + i * 2;
                    ecken.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                }
                lang = weiter;
            }
            Lege(name, Bau.Netz("dreh_" + name, Zusammen(orte, normalen, uv, ecken)), m, Vector3.zero, gruppe);
        }

        /// <summary>Netz aus Listen. Der Drehsinn der Dreiecke richtet sich je Dreieck nach den Normalen.</summary>
        static Mesh Zusammen(List<Vector3> orte, List<Vector3> normalen, List<Vector2> uv, List<int> ecken)
        {
            for (int i = 0; i < ecken.Count; i += 3)
            {
                int a = ecken[i], b = ecken[i + 1], c = ecken[i + 2];
                if (Vector3.Dot(Vector3.Cross(orte[b] - orte[a], orte[c] - orte[a]), normalen[a] + normalen[b] + normalen[c]) >= 0f) continue;
                ecken[i + 1] = c;
                ecken[i + 2] = b;
            }
            var netz = new Mesh();
            netz.SetVertices(orte);
            netz.SetNormals(normalen);
            netz.SetUVs(0, uv);
            netz.SetTriangles(ecken, 0);
            netz.RecalculateTangents();
            netz.RecalculateBounds();
            return netz;
        }

        // ---------- Licht ----------

        /// <summary>
        /// Hauptlicht von oben links vorn, schwaches Gegenlicht von rechts vorn, kühles Randlicht aus dem Kuppelspalt. Bei Belichtung 6 ist Weiß etwa 77 Nits:
        /// Auf dem Globus kommen in der Mitte etwa 400 lx an, elfenbeinfarbenes Land liegt damit knapp unter Weiß, im Raum bleiben Holz und Boden bei einem Zehntel.
        /// </summary>
        static void Licht()
        {
            // Zuerst das Gegenlicht: Sonne() trägt das zuletzt gebaute Licht als Sonne der Szene ein, das soll das Hauptlicht sein.
            Light gegen = Bau.Sonne(hoehe: 6f, richtung: 146f, lux: 105f, kelvin: 5200f);
            gegen.name = "Gegenlicht";
            gegen.transform.position = Vector3.zero;
            gegen.shadows = LightShadows.None;
            var hdGegen = gegen.GetComponent<HDAdditionalLightData>();
            hdGegen.angularDiameter = 12f;
            hdGegen.interactsWithSky = false;
            hdGegen.volumetricDimmer = 0f;

            Light haupt = Bau.Sonne(hoehe: 31f, richtung: 208f, lux: 370f, kelvin: 5000f);
            haupt.name = "Hauptlicht";
            haupt.transform.position = Vector3.zero;
            var hd = haupt.GetComponent<HDAdditionalLightData>();
            hd.angularDiameter = 5f; // großer Schein, sonst steht ein greller Punkt auf dem Meer
            hd.interactsWithSky = false;
            hd.volumetricDimmer = 0.5f;
            // Weicher Kreis um den Globus: voll bis Radius 15 (die flache Karte passt hinein), dahinter bleibt der Raum dunkel. Mitte = Ort des Lichts.
            Texture2D kegel = Bild("Texturen/lichtkegel.png", false, 512, TextureWrapMode.Clamp);
            if (kegel != null) hd.SetCookie(kegel, new Vector2(50f, 50f));
            katalog.hauptlicht = haupt;

            var go = new GameObject("Randlicht");
            go.transform.position = Rund(Spalt, 24f, 15f);
            go.transform.rotation = Quaternion.LookRotation(-go.transform.position);
            HDAdditionalLightData hdRand = go.AddHDLight(LightType.Spot);
            Light rand = go.GetComponent<Light>();
            rand.lightUnit = LightUnit.Candela;
            rand.intensity = 150000f; // etwa 190 lx am Globus
            rand.useColorTemperature = true;
            rand.color = new Color(0.72f, 0.86f, 1f);
            rand.colorTemperature = 9500f;
            rand.range = 60f;
            rand.spotAngle = 48f;
            rand.innerSpotAngle = 30f;
            rand.shadows = LightShadows.None;
            hdRand.shapeRadius = 1f;
            hdRand.volumetricDimmer = 1.2f;
            katalog.randlicht = rand;

            katalog.himmel = Himmel();
        }

        /// <summary>Umgebungslicht, Nebel, Belichtung, Bildlook. Umgebung ist ein eigenes Rundumbild der Sternwarte, den Himmel selbst sieht man nie.</summary>
        static Volume Himmel()
        {
            Volume v = Bau.Himmel(new HimmelWerte
            {
                // Das Bild wirft genau 1 lx auf den Boden, deshalb stimmt hdriLux ohne Umrechnen.
                hdri = "Texturen/sternwarte.hdr", hdriLux = 125f, hdriOberlicht = 1f, hdriDrehung = 0f,
                nebelSicht = 260f, nebelUnten = Mass.Boden, nebelHoehe = 60f, nebelTiefe = 60f, nebelFarbe = new Color(0.86f, 0.92f, 1f),
                belichtungMin = Belichtung, belichtungMax = Belichtung, korrektur = 0f,
                schattenWeite = 44f, umgebungsSchatten = 1.1f, bluete = 0.18f,
                kontrast = 8f, saettigung = 6f, waerme = 0f, vignette = 0.24f, korn = 0.07f, bewegungsunschaerfe = 0f,
            });
            VolumeProfile p = v.sharedProfile;
            if (p.TryGet(out Exposure belichtung))
            {
                belichtung.mode.Override(ExposureMode.Fixed);
                belichtung.fixedExposure.Override(Belichtung);
                belichtung.compensation.Override(0f);
            }
            if (p.TryGet(out Fog nebel))
            {
                nebel.maxFogDistance.Override(120f);
                nebel.anisotropy.Override(0.35f);
            }
            // Der Globus steht 10 bis 20 Einheiten entfernt, Figuren sind 0,2 bis 0,4 hoch: Schatten auf Miniaturen abstimmen.
            if (p.TryGet(out HDShadowSettings schatten))
            {
                schatten.cascadeShadowSplit0.Override(0.26f);
                schatten.cascadeShadowSplit1.Override(0.38f);
                schatten.cascadeShadowSplit2.Override(0.58f);
            }
            if (p.TryGet(out ContactShadows kontakt))
            {
                kontakt.length.Override(0.06f);
                kontakt.maxDistance.Override(34f);
                kontakt.thicknessScale.Override(0.1f);
            }
            if (p.TryGet(out ScreenSpaceAmbientOcclusion ao))
            {
                ao.radius.Override(0.45f);
                ao.directLightingStrength.Override(0.25f);
            }
            if (p.TryGet(out Bloom bluete)) bluete.scatter.Override(0.62f);
            if (p.TryGet(out DepthOfField schaerfe))
            {
                // Für Kameraabstand 15. Fährt die Kamera, müssen Nah und Fern mitwandern (wie Tischkamera in Inselreiche).
                schaerfe.focusMode.Override(DepthOfFieldMode.Manual);
                schaerfe.nearFocusStart.Override(1f);
                schaerfe.nearFocusEnd.Override(3f);
                schaerfe.farFocusStart.Override(21f);
                schaerfe.farFocusEnd.Override(44f);
                schaerfe.quality.Override((int)ScalableSettingLevelParameter.Level.Medium);
            }
            EditorUtility.SetDirty(p);
            foreach (VolumeComponent t in p.components) EditorUtility.SetDirty(t);
            AssetDatabase.SaveAssetIfDirty(p);
            return v;
        }
    }
}
