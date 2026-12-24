#if HUB_HDRP
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Basis.Hub
{
    /// <summary>
    /// Hält die Bildrate auf großen Monitoren: Über Full HD rechnet jedes Spiel nur etwa so viele Bildpunkte wie bei Full HD,
    /// und Unitys STP setzt daraus ein scharfes Bild in der Auflösung des Monitors zusammen. Texte und Anzeigen bleiben in voller Auflösung.
    /// Bis Full HD ändert sich nichts. Startargument "-hubSchaerfe 100" schaltet es ab, "-hubSchaerfe 60" erzwingt 60 %.
    /// </summary>
    static class HubAufloesung
    {
        /// <summary>So viele Bildpunkte rechnet die Grafikkarte höchstens, etwas mehr als Full HD.</summary>
        const float MaxPunkte = 1920f * 1080f * 1.1f;
        const int KleinsteProzent = 50;
        /// <summary>Bei fast voller Größe kostet das Hochrechnen mehr, als es spart.</summary>
        const int AbProzent = 95;

        static int jetzt = 100, erzwungen;
        static Vector2Int fenster;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Beginne()
        {
            // Im Editor nie: Die Einstellung gehört der Projektdatei und bliebe dort gespeichert.
            if (Application.isEditor) return;
            int.TryParse(HubDatei.Argument("-hubSchaerfe"), NumberStyles.Integer, CultureInfo.InvariantCulture, out erzwungen);
            RenderPipelineManager.beginContextRendering += VorDemBild;
            Application.onBeforeRender += Passe;
            Passe();
        }

        internal static int Prozent(int breite, int hoehe)
        {
            if (breite < 1 || hoehe < 1) return 100;
            int p = Mathf.RoundToInt(100f * Mathf.Sqrt(MaxPunkte / ((float)breite * hoehe)));
            return p >= AbProzent ? 100 : Mathf.Max(KleinsteProzent, p);
        }

        /// <summary>Beim Start und wenn sich die Fenstergröße ändert.</summary>
        static void Passe()
        {
            var groesse = new Vector2Int(Screen.width, Screen.height);
            if (groesse == fenster) return;
            fenster = groesse;
            int soll = erzwungen > 0 ? Mathf.Clamp(erzwungen, KleinsteProzent, 100) : Prozent(groesse.x, groesse.y);
            if (soll == jetzt || !(GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset datei)) return;
            jetzt = soll;

            RenderPipelineSettings alles = datei.currentPlatformRenderPipelineSettings;
            GlobalDynamicResolutionSettings w = alles.dynamicResolutionSettings;
            w.enabled = soll < 100;
            // Feste Stufe statt ständigem Wechsel: Das braucht STP, wenn die Karte die Größe nicht selbst umschalten kann, und nichts flackert.
            w.forceResolution = true;
            w.forcedPercentage = soll;
            w.minPercentage = Mathf.Min(w.minPercentage, soll);
            w.dynResType = DynamicResolutionType.Software;
            w.useMipBias = true; // Texturen so scharf laden wie bei voller Auflösung
            alles.dynamicResolutionSettings = w;
            datei.currentPlatformRenderPipelineSettings = alles;
            Debug.Log("Hub: " + groesse.x + " x " + groesse.y + ", gerechnet mit " + soll + " %");
        }

        static void VorDemBild(ScriptableRenderContext _, List<Camera> kameras)
        {
            foreach (Camera k in kameras)
                if (k != null && k.cameraType == CameraType.Game && k.targetTexture == null && k.TryGetComponent(out HDAdditionalCameraData hd))
                    hd.allowDynamicResolution = jetzt < 100;
        }
    }
}
#endif
