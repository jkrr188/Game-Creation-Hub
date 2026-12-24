using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Falllinie
{
    /// Tempo-Effekte der Kamera: leichte Bewegungsunschärfe, dunkler Rand, Farbsaum. „effekte“ 0 = alles aus
    public class Linse
    {
        readonly Volume volumen; readonly MotionBlur wisch; readonly Vignette rand; readonly ChromaticAberration saum;
        public Linse(Transform wurzel)
        {
            var o = new GameObject("Linse"); o.transform.SetParent(wurzel, false); volumen = o.AddComponent<Volume>(); volumen.isGlobal = true; volumen.priority = 10; volumen.weight = 0;
            var p = volumen.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            wisch = p.Add<MotionBlur>(); wisch.intensity.Override(0); wisch.maximumVelocity.Override(110); wisch.cameraMotionBlur.Override(true);
            wisch.specialCameraClampMode.Override(CameraClampMode.Rotation); wisch.cameraRotationVelocityClamp.Override(.03f); // wenig Unschärfe beim Drehen, sonst wird einem schlecht
            rand = p.Add<Vignette>(); rand.intensity.Override(.2f); rand.smoothness.Override(.55f); saum = p.Add<ChromaticAberration>(); saum.intensity.Override(.03f);
        }
        /// schnell 0…1 · innen = Ego-Sicht (außen nur halb so stark)
        public void Zeige(float effekte, float schnell, bool innen)
        {
            float e = effekte * schnell * (innen ? 1 : .5f); volumen.weight = effekte > 0 ? 1 : 0;
            wisch.intensity.value = .55f * e; rand.intensity.value = .2f + .13f * e; saum.intensity.value = .02f + .10f * e * schnell;
        }
    }
}
