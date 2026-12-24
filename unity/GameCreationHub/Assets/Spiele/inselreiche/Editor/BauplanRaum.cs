using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Spiele.Inselreiche
{
    /// <summary>
    /// Das Zimmer hinter der Unschärfe. Nord: Kamin. Süd: Bücherregale mit Laterne. Ost: Fenster mit Mondlicht. West: Tür und Regal.
    /// Der Raum wirft keine Schatten, sonst käme das Brettlicht nicht herein.
    /// </summary>
    public static partial class Bauplan
    {
        const float Boden = -12f, RaumX = 34f, RaumZ = 31f, Decke = 17f;

        static void Raum()
        {
            Transform gruppe = Bau.Gruppe("Zimmer");
            dekoGruppe = gruppe;
            Material wand = Bau.Material("Wandtäfelung", "Texturen/wandholz", 9f, 0.8f, 1f, 0f, new Color(1f, 0.88f, 0.76f));
            Material dielen = Bau.Material("Dielen", "Texturen/tisch", 10f, 0.8f, 1f, 0f, new Color(0.66f, 0.56f, 0.50f));
            Material mauer = Bau.Material("Kaminstein", "Texturen/kamin", 7f, 0.7f, 1.2f, 0f, new Color(0.95f, 0.87f, 0.78f));
            Material balken = Bau.Material("Balken", "Texturen/tisch", 6f, 0.7f, 1f, 0f, new Color(0.62f, 0.52f, 0.46f));
            Material teppich = Bau.Farbe("Teppich", new Color(0.40f, 0.065f, 0.05f), 0.08f);
            Material borte = Bau.Farbe("Teppichborte", new Color(0.46f, 0.31f, 0.13f), 0.1f);
            Material russ = Bau.Farbe("Ruß", new Color(0.022f, 0.018f, 0.016f), 0.1f);
            Material nacht = Bau.Farbe("Nachtfenster", new Color(0.32f, 0.48f, 0.85f), 0.9f, 0f, 30f);

            Bau.Quader("Dielenboden", new Vector3(0f, Boden - 0.5f, 0f), new Vector3(RaumX * 2f, 0.5f, RaumZ * 2f), dielen, 0f, 0f, gruppe);
            Bau.Quader("Teppich", new Vector3(0f, Boden, 0f), new Vector3(46f, 0.12f, 38f), borte, 0f, 0.04f, gruppe);
            Bau.Quader("Teppich innen", new Vector3(0f, Boden + 0.06f, 0f), new Vector3(43.4f, 0.12f, 35.4f), teppich, 0f, 0.04f, gruppe);
            Bau.Quader("Decke", new Vector3(0f, Decke, 0f), new Vector3(RaumX * 2f, 0.5f, RaumZ * 2f), dielen, 0f, 0f, gruppe);
            for (int s = -1; s <= 1; s += 2)
            {
                Bau.Quader("Wand Nord Süd", new Vector3(0f, Boden, s * (RaumZ + 0.5f)), new Vector3(RaumX * 2f, Decke - Boden, 1f), wand, 0f, 0f, gruppe);
                Bau.Quader("Wand Ost West", new Vector3(s * (RaumX + 0.5f), Boden, 0f), new Vector3(1f, Decke - Boden, RaumZ * 2f), wand, 0f, 0f, gruppe);
                Bau.Quader("Sockelleiste", new Vector3(0f, Boden, s * (RaumZ - 0.15f)), new Vector3(RaumX * 2f, 1.3f, 0.4f), balken, 0f, 0.06f, gruppe);
                Bau.Quader("Sockelleiste", new Vector3(s * (RaumX - 0.15f), Boden, 0f), new Vector3(0.4f, 1.3f, RaumZ * 2f), balken, 0f, 0.06f, gruppe);
                for (int i = -2; i <= 2; i++) Bau.Quader("Deckenbalken", new Vector3(i * 13f + s * 3f, Decke - 1.6f, 0f), new Vector3(1.3f, 1.6f, RaumZ * 2f), balken, 0f, 0.1f, gruppe);
            }

            Kaminecke(gruppe, mauer, balken, russ);
            Suedwand(gruppe, balken);
            Fenster(gruppe, balken, nacht);
            foreach (int k in new[] { -1, 1 })
            {
                Wandleuchte(gruppe, new Vector3(k * 19f, -2.5f, RaumZ), Vector3.back);
                Wandleuchte(gruppe, new Vector3(k * 24.5f, -1.5f, -RaumZ), Vector3.forward);
                Wandleuchte(gruppe, new Vector3(k * RaumX, -2f, 0f), Vector3.left * k);
            }

            foreach (Renderer r in gruppe.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            foreach (GameObject v in dekoTeile.Values) if (v != null) Object.DestroyImmediate(v);
            dekoTeile.Clear();
        }

        /// <summary>Kamin im Norden. Aus der Spielersicht von Süden glüht er ganz oben im Bild, hinter dem Tisch.</summary>
        static void Kaminecke(Transform gruppe, Material mauer, Material balken, Material russ)
        {
            const float z = RaumZ - 2f, weit = 5.2f, hoch = 7.6f;
            for (int s = -1; s <= 1; s += 2)
            {
                Bau.Quader("Kaminwange", new Vector3(s * (weit + 1.5f), Boden, z), new Vector3(3f, hoch, 4.4f), mauer, 0f, 0.12f, gruppe);
                Bau.Quader("Kaminpfeiler", new Vector3(s * (weit + 0.9f), Boden, z - 2.4f), new Vector3(1.5f, hoch, 0.8f), mauer, 0f, 0.1f, gruppe);
            }
            Bau.Quader("Kaminsturz", new Vector3(0f, Boden + hoch, z - 0.2f), new Vector3(weit * 2f + 6.6f, 2f, 5f), mauer, 0f, 0.14f, gruppe);
            Bau.Quader("Kaminsims", new Vector3(0f, Boden + hoch + 2f, z - 0.5f), new Vector3(weit * 2f + 8f, 0.8f, 6f), balken, 0f, 0.12f, gruppe);
            Bau.Quader("Rauchfang", new Vector3(0f, Boden + hoch + 2.8f, z + 0.6f), new Vector3(weit * 2f + 3f, Decke - Boden - hoch - 2.8f, 3f), mauer, 0f, 0.1f, gruppe);
            Bau.Quader("Feuerraum", new Vector3(0f, Boden, z + 1.6f), new Vector3(weit * 2f, hoch, 0.4f), russ, 0f, 0f, gruppe);
            Bau.Quader("Herdplatte", new Vector3(0f, Boden, z - 3.4f), new Vector3(weit * 2f + 7f, 0.5f, 6.4f), mauer, 0f, 0.1f, gruppe);
            Material rinde = katalog.holz;
            for (int i = 0; i < 5; i++)
            {
                GameObject scheit = Bau.Zylinder("Scheit", Vector3.zero, 0.55f, 6.2f, russ, 0.48f, 14, gruppe);
                scheit.transform.localPosition = new Vector3(3.0f - i * 0.12f, Boden + 1.0f + (i / 3) * 0.85f, z - 0.9f + (i % 3) * 0.95f);
                scheit.transform.localRotation = Quaternion.Euler(0f, (i % 2 == 0 ? 9f : -12f) + i * 4f, 90f);
            }
            for (int i = 0; i < 6; i++)
            {
                GameObject holz = Bau.Zylinder("Holzstapel", Vector3.zero, 0.62f, 4.6f, rinde, 0.6f, 14, gruppe);
                holz.transform.localPosition = new Vector3(12.6f + (i < 3 ? i * 1.3f : i < 5 ? (i - 3) * 1.3f + 0.65f : 1.3f), Boden + 0.62f + (i < 3 ? 0f : i < 5 ? 1.1f : 2.2f), z - 2.4f);
                holz.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            Transform feuer = Bau.Gruppe("Kaminfeuer", gruppe);
            feuer.localPosition = new Vector3(0f, Boden + 1.0f, z - 0.9f);
            Flamme(feuer, new Vector3(0f, 0f, 0.5f), 5.6f, kamin, 7.4f);
            Flamme(feuer, new Vector3(-1.7f, 0f, 0f), 3.9f, kamin, 4.4f);
            Flamme(feuer, new Vector3(1.9f, 0f, -0.2f), 4.4f, kamin, 4.6f);
            Kaminlicht("Kaminlicht", new Vector3(0f, Boden + 3.8f, z - 3.2f), 380000f, 2050f, 52f, gruppe);
            // Auf dem Sims: Leuchter, Bücher und ein Modellschiff.
            GameObject k = Stell("kerze_a", -6.4f, Boden + hoch + 2.8f, z - 1.4f, 0f, 0.8f);
            if (k != null) Flamme(k.transform, new Vector3(-0.05f, 4.1f, 0.05f), 0.7f);
            GameObject k2 = Stell("kerze_a", 6.4f, Boden + hoch + 2.8f, z - 1.4f, 0f, 0.8f);
            if (k2 != null) Flamme(k2.transform, new Vector3(-0.05f, 4.1f, 0.05f), 0.7f);
            if (katalog.schiff != null)
            {
                GameObject schiff = Bau.Setze("Modellschiff", katalog.schiff, new Vector3(0f, Boden + hoch + 2.95f, z - 1.4f), 90f, 7f, gruppe);
                Bau.Fest(schiff);
            }
        }

        /// <summary>Bücherregale, Truhe und Laternen: der Hintergrund für die Spieler im Norden.</summary>
        static void Suedwand(Transform gruppe, Material balken)
        {
            const float z = -RaumZ + 2.6f;
            // Höhe der Regalböden im Modell
            float[] boeden = { 1.0f, 3.5f, 6.0f, 8.6f, 11.5f, 15.0f };
            for (int i = -1; i <= 1; i++)
            {
                float x = i * 14.6f;
                Stell("regal", x, Boden, z, 0f, 1.05f);
                for (int b = 0; b < boeden.Length; b++)
                    if ((b + i) % 5 != 3) Stell((b + i) % 2 == 0 ? "buchreihe_1" : "buchreihe_2", x, Boden + boeden[b] * 1.05f, z + 0.5f, 0f, 1f);
            }
            Stell("truhe", 7.4f, Boden, z + 6.2f, -14f, 1.25f);
            Laterne(gruppe, new Vector3(-7.2f, Boden, z + 5.6f), balken);
            Kaminlicht("Laternenlicht Süd", new Vector3(-7.2f, Boden + 4.2f, z + 7f), 260000f, 2200f, 42f, gruppe);
            GameObject k = Stell("kerze_c", 21.5f, Boden, z + 4.5f, 40f, 1f);
            if (k != null)
                foreach (Vector3 f in new[] { new Vector3(-0.08f, 9.61f, 0.07f), new Vector3(-2.14f, 8.6f, 0.07f), new Vector3(1.99f, 8.6f, 0.07f), new Vector3(-1.03f, 8.66f, 1.88f), new Vector3(1.08f, 8.66f, -1.69f), new Vector3(-1.14f, 8.66f, -1.84f), new Vector3(0.95f, 8.69f, 1.74f) })
                    Flamme(k.transform, f, 0.75f);
        }

        /// <summary>Stehende Laterne mit drei Stumpenkerzen zwischen Holzpfosten.</summary>
        static void Laterne(Transform gruppe, Vector3 ort, Material balken)
        {
            Bau.Quader("Laternenfuß", ort, new Vector3(4f, 0.5f, 4f), balken, 0f, 0.08f, gruppe);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    Bau.Quader("Laternenpfosten", ort + new Vector3(x * 1.7f, 0.5f, z * 1.7f), new Vector3(0.3f, 5f, 0.3f), balken, 0f, 0.04f, gruppe);
            Bau.Quader("Laternendach", ort + Vector3.up * 5.5f, new Vector3(4.2f, 0.4f, 4.2f), balken, 0f, 0.08f, gruppe);
            GameObject dach = Bau.Zylinder("Laternenspitze", ort + Vector3.up * 5.9f, 2.6f, 1.5f, balken, 0.4f, 4, gruppe);
            dach.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            Stumpen("stumpen_a", 1.9f, ort.x - 0.6f, ort.y + 0.5f, ort.z + 0.3f, 0f, 1.5f);
            Stumpen("stumpen_b", 1.25f, ort.x + 0.8f, ort.y + 0.5f, ort.z - 0.2f, 0f, 1.5f);
        }

        /// <summary>Fenster im Osten mit kühlem Mondlicht als Gegenstück zum Kerzenschein.</summary>
        static void Fenster(Transform gruppe, Material balken, Material nacht)
        {
            const float x = RaumX - 0.1f, unten = -3f, hoch = 13f, breit = 5.4f;
            foreach (float z in new[] { -9f, 9f })
            {
                Bau.Quader("Nachthimmel", new Vector3(x + 0.05f, unten, z), new Vector3(0.1f, hoch, breit * 2f), nacht, 0f, 0f, gruppe);
                for (int i = -2; i <= 2; i++) Bau.Quader("Sprosse", new Vector3(x - 0.2f, unten, z + i * breit * 0.5f), new Vector3(0.4f, hoch, i % 2 == 0 ? 0.5f : 0.22f), balken, 0f, 0.04f, gruppe);
                for (int i = 0; i <= 4; i++) Bau.Quader("Riegel", new Vector3(x - 0.2f, unten + i * hoch * 0.25f - 0.15f, z), new Vector3(0.4f, i % 4 == 0 ? 0.6f : 0.22f, breit * 2f + 0.5f), balken, 0f, 0.04f, gruppe);
                Bau.Quader("Fensterbank", new Vector3(x - 0.9f, unten - 0.6f, z), new Vector3(2f, 0.5f, breit * 2f + 2f), balken, 0f, 0.08f, gruppe);
            }
            var go = new GameObject("Mondlicht");
            go.transform.SetParent(gruppe, false);
            go.transform.position = new Vector3(RaumX - 2f, 12f, 0f);
            go.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -0.5f, 0f) - go.transform.position);
            HDAdditionalLightData hd = go.AddHDLight(LightType.Spot);
            Light l = go.GetComponent<Light>();
            l.lightUnit = LightUnit.Candela;
            l.intensity = 34000f; // etwa 30 lx auf dem Tisch
            l.useColorTemperature = true;
            l.color = new Color(0.80f, 0.89f, 1f);
            l.colorTemperature = 11000f;
            l.range = 70f;
            l.spotAngle = 62f;
            l.innerSpotAngle = 20f;
            l.shadows = LightShadows.None;
            hd.shapeRadius = 1.5f;
            hd.volumetricDimmer = 1.4f;
            Bau.Quader("Türblatt", new Vector3(-RaumX + 0.2f, Boden, 8f), new Vector3(0.5f, 17f, 9f), balken, 0f, 0.1f, gruppe);
            Stell("regal", -RaumX + 3f, Boden, -9f, 90f, 1.05f);
        }

        /// <summary>Messingarm mit Kerze an der Wand. Die Reichweite endet vor dem Brett, so wird nur der Raum heller.</summary>
        static void Wandleuchte(Transform gruppe, Vector3 ort, Vector3 vor)
        {
            Transform arm = Bau.Gruppe("Wandleuchte", gruppe);
            arm.localPosition = ort;
            arm.localRotation = Quaternion.LookRotation(vor);
            Bau.Quader("Wandplatte", new Vector3(0f, -0.9f, 0.08f), new Vector3(0.9f, 1.8f, 0.16f), katalog.messing, 0f, 0.05f, arm);
            Bau.Quader("Arm", new Vector3(0f, -0.5f, 0.75f), new Vector3(0.2f, 0.2f, 1.4f), katalog.messing, 0f, 0.04f, arm);
            Bau.Zylinder("Teller", new Vector3(0f, -0.35f, 1.4f), 0.6f, 0.14f, katalog.messing, 0.7f, 20, arm);
            Flamme(arm, new Vector3(0f, -0.2f, 1.4f), 1.5f);
            Light l = Bau.Lampe("Wandlicht", ort + vor * 5.5f + Vector3.up * 0.5f, 105000f, 2250f, 23f);
            l.transform.SetParent(gruppe, true);
            var hd = l.GetComponent<HDAdditionalLightData>();
            hd.shapeRadius = 1.6f;
            hd.volumetricDimmer = 0.5f;
        }

        static void Kaminlicht(string name, Vector3 ort, float lumen, float kelvin, float weite, Transform gruppe)
        {
            Light l = Bau.Lampe(name, ort, lumen, kelvin, weite);
            l.transform.SetParent(gruppe, true);
            l.GetComponent<HDAdditionalLightData>().shapeRadius = 1.6f;
        }
    }
}
