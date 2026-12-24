using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Kampf
{
    /// Schaltet teure Effekte der Spielkamera: 0 niedrig, 1 mittel, 2 hoch (= wie der Szenenbau sie einstellt)
    public static class Grafikstufe
    {
        static readonly (FrameSettingsField feld, int ab)[] FELDER =
        {
            (FrameSettingsField.SSGI, 2), (FrameSettingsField.ContactShadows, 2), (FrameSettingsField.SSR, 1),
            (FrameSettingsField.Volumetrics, 1), (FrameSettingsField.ReprojectionForVolumetrics, 1), (FrameSettingsField.SSAO, 0),
        };
        public static void Setze(Camera kamera, int stufe)
        {
            QualitySettings.lodBias = new[] { .7f, 1.2f, 2 }[Mathf.Clamp(stufe, 0, 2)];
            if (!kamera || !kamera.TryGetComponent(out HDAdditionalCameraData h)) return;
            h.customRenderingSettings = true;
            foreach (var (feld, ab) in FELDER)
            {
                h.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)feld] = true;
                h.renderingPathCustomFrameSettings.SetEnabled(feld, stufe >= ab);
            }
        }
    }
}
