using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Mx
{
    /// Licht für Hauptmenü und Werkstatt wie bei einer Produktaufnahme: eine große warme Fläche schräg von oben führt, eine schwache hellt Motor und Rahmen auf, zwei schmale Leisten
    /// zeichnen von hinten eine helle Kante um Lack, Metall und Fahrer. Die Flächen spiegeln sich im Lack als lange Streifen.
    /// Es dreht mit der Kamera mit, deshalb stimmt es in jeder Ansicht. Beim Fahren ist es ganz aus und kostet nichts, im Menü vier Lichter, eines davon mit Schatten
    public class Werkstattlicht
    {
        // ---- Zum Nachstellen in Unity ----
        /// Winkel neben der Blickrichtung (Grad, 0 = von der Kamera, 180 = genau gegenüber) · Abstand und Höhe in Metern · Breite und Höhe der Fläche ·
        /// staerke = Beleuchtung am Bike als Anteil der Sonne (Lux) · Farbe linear
        struct Leuchte { public string name; public float winkel, ab, hoch, breit, lang, staerke; public Color farbe; }
        static readonly Leuchte[] LEUCHTEN =
        {
            new() { name = "Führung", winkel = -32, ab = 2.3f, hoch = 3.5f, breit = 2, lang = 1.3f, staerke = 1, farbe = new(1, .80f, .58f) }, // hängt hoch: Der Schatten liegt unter dem Bike, sonst scheint es zu schweben
            new() { name = "Aufheller", winkel = 40, ab = 3.4f, hoch = .95f, breit = 1.8f, lang = 1, staerke = .30f, farbe = new(1, .93f, .84f) }, // holt Motor und Rahmen aus dem Schwarz
            new() { name = "Kante", winkel = 156, ab = 2.9f, hoch = 1.9f, breit = .45f, lang = 2.2f, staerke = .55f, farbe = new(1, .95f, .88f) },
            new() { name = "Gegenkante", winkel = -150, ab = 3.1f, hoch = 1.7f, breit = .35f, lang = 2, staerke = .30f, farbe = new(.78f, .88f, 1) },
        };
        /// Mitte des Bikes über dem Boden · so weit reichen die Lichter · so schnell folgen sie der Kamera (1/s)
        const float MITTE = .75f, REICHT = 9, FOLGT = 2.2f;

        GameObject wurzel;
        Light strahler;
        float winkel;

        /// ort = Bike am Boden. Muss auch mit an = false gerufen werden, damit es ausgeht
        public void Zeige(bool an, Vector3 ort, Camera kamera, float dt)
        {
            an &= kamera && Stil.Schalter.Aktuell == Stil.Schalter.REALISTISCH; // die anderen Stile haben ihr eigenes Licht
            bool war = wurzel && wurzel.activeSelf;
            if (!an)
            {
                if (war) wurzel.SetActive(false);
                return;
            }
            var weg = kamera.transform.position - ort;
            float soll = Mathf.Atan2(weg.x, weg.z) * Mathf.Rad2Deg;
            if (!wurzel) Baue();
            if (!war)
            {
                Stelle();
                wurzel.SetActive(true);
                winkel = soll;
            }
            winkel = Mathf.LerpAngle(winkel, soll, 1 - Mathf.Exp(-dt * FOLGT));
            wurzel.transform.SetPositionAndRotation(ort + Vector3.up * MITTE, Quaternion.Euler(0, winkel, 0));
        }

        void Baue()
        {
            wurzel = new GameObject("Werkstattlicht");
            wurzel.SetActive(false);
            foreach (var q in LEUCHTEN)
            {
                var o = new GameObject(q.name);
                o.transform.SetParent(wurzel.transform, false);
                var ort = Quaternion.Euler(0, q.winkel, 0) * Vector3.forward * q.ab + Vector3.up * (q.hoch - MITTE);
                o.transform.localPosition = ort;
                o.transform.localRotation = Quaternion.LookRotation(-ort);
                var hd = o.AddHDLight(LightType.Rectangle);
                hd.affectsVolumetric = false; // sonst leuchtet der Dunst um das Bike
                var l = o.GetComponent<Light>();
                l.useColorTemperature = false;
                l.color = q.farbe.gamma;
                l.areaSize = new Vector2(q.breit, q.lang);
                l.range = REICHT;
                l.shadows = LightShadows.None;
                if (q.name != "Führung") continue;
                // Flächenlichter werfen hier keinen sichtbaren Schatten, dann scheint das Bike zu schweben: Die Fläche macht nur den Glanz, das Licht samt Schatten kommt aus einem Strahler an derselben Stelle
                hd.affectDiffuse = false;
                var s = new GameObject("Strahler");
                s.transform.SetParent(o.transform, false);
                var sd = s.AddHDLight(LightType.Spot);
                sd.affectsVolumetric = false;
                sd.affectSpecular = false;
                sd.SetShadowResolutionOverride(true);
                sd.SetShadowResolution(1024);
                strahler = s.GetComponent<Light>();
                strahler.useColorTemperature = false;
                strahler.color = q.farbe.gamma;
                strahler.spotAngle = 95;
                strahler.innerSpotAngle = 40;
                strahler.range = REICHT;
                strahler.shadows = LightShadows.Soft;
            }
        }

        /// Hell genug neben der Sonne der Strecke, sonst sähe man im Freien nichts davon
        void Stelle()
        {
            float lux = 50000;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.isActiveAndEnabled) lux = l.intensity;
            for (int i = 0; i < LEUCHTEN.Length; i++)
            {
                var q = LEUCHTEN[i];
                var l = wurzel.transform.GetChild(i).GetComponent<Light>();
                float weit = q.ab * q.ab + (q.hoch - MITTE) * (q.hoch - MITTE);
                l.lightUnit = LightUnit.Nits; // Beleuchtung am Bike × Abstand² ÷ Fläche
                l.intensity = q.staerke * lux * weit / (q.breit * q.lang);
                if (q.name != "Führung") continue;
                strahler.lightUnit = LightUnit.Candela;
                strahler.intensity = q.staerke * lux * weit;
            }
        }
    }
}
