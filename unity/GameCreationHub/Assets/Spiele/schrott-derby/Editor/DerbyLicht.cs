using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Derby
{
    /// Lichter des Derbys: tiefe Abendsonne mit Staub in der Luft, Flutlicht an den Masten, Warnlampen
    public static class DerbyLicht
    {
        /// Sonne steht im Nordwesten, knapp über der Mauer: Der Spieler startet mit Blick nach Norden schräg ins Gegenlicht
        public static readonly Vector3 SONNE = new(12.5f, 142, 0);

        public static void Stimmungsvoll(Transform welt)
        {
            Stimmung.Baue(welt, Stoffe.Aus, new Stimmung.Werte
            {
                sonne = SONNE,
                farbe = new Color(1, .66f, .38f),
                lux = 30000,
                himmel = 7200,
                schattenlicht = 1.7f,
                sicht = 210,
                nebelboden = 1,
                nebelhoehe = 26,
                waerme = 10,
                schatten = 150,
                belichtung = .75f,
                hell = new Vector2(9.8f, 12.8f),
                dunst = new Color(1, .82f, .62f),
                dunstlicht = new Color(1, .80f, .60f),
                kontrast = 8,
                saettigung = 2,
            });
            Stimmung.Sonde(welt, new Vector3(0, 3, 0), new Vector3(150, 40, 150));
        }

        public static void Punkt(GameObject o, Color farbe, float candela, float weit)
        {
            o.AddHDLight(LightType.Point);
            var l = o.GetComponent<Light>();
            l.color = farbe;
            l.lightUnit = LightUnit.Candela;
            l.intensity = candela;
            l.range = weit;
            l.shadows = LightShadows.None;
            o.GetComponent<HDAdditionalLightData>().fadeDistance = 110;
        }

        /// Flutlicht am Mast, zielt auf einen Punkt in der Arena. schatten nur bei wenigen, das kostet
        public static void Flut(Transform eltern, Vector3 ort, Vector3 ziel, bool schatten)
        {
            var o = new GameObject("Flutlicht");
            o.transform.SetParent(eltern, false);
            o.transform.SetPositionAndRotation(ort, Quaternion.LookRotation(ziel - ort));
            o.AddHDLight(LightType.Spot);
            var l = o.GetComponent<Light>();
            l.color = new Color(1, .80f, .56f);
            l.lightUnit = LightUnit.Candela;
            l.intensity = 3400000;
            l.range = 125;
            l.spotAngle = 62;
            l.innerSpotAngle = 30;
            l.shadows = schatten ? LightShadows.Soft : LightShadows.None;
            var h = o.GetComponent<HDAdditionalLightData>();
            h.affectsVolumetric = true;
            h.volumetricDimmer = .35f;
            h.fadeDistance = 400;
            if (!schatten) return;
            h.EnableShadows(true);
            h.SetShadowResolutionOverride(true);
            h.SetShadowResolution(1024);
        }
    }
}
