using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Mx
{
    /// Folgt einer Größe mit Masse: Gleichmäßige Bewegung macht sie ohne Rückstand mit, kurze Stöße kommen nur gedämpft an, nach einem Schlag schwingt sie einmal durch.
    /// Rechnet in kleinen Schritten, damit es bei 60 und 144 Bildern je Sekunde gleich aussieht
    public struct Traeger
    {
        public float wert, tempo;
        float letztes;
        public void Setze(float w) { wert = letztes = w; tempo = 0; }
        /// steif = wie schnell sie folgt (1/s) · daempf = 1 schwingt nicht nach, 0,6 schwingt sichtbar
        public void Folge(float ziel, float steif, float daempf, float dt)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(dt * 240), 1, 24);
            float h = dt / n;
            for (int i = 1; i <= n; i++)
            {
                float e = Mathf.Lerp(letztes, ziel, i / (float)n) - wert;
                tempo += steif * steif * e * h;
                wert += (tempo + 2 * daempf * steif * e) * h;
            }
            letztes = ziel;
        }
    }

    /// Bildeffekte, die vom Tempo abhängen: Bewegungsunschärfe an Umgebung und Rädern, Rand und Farbsaum in der Ego-Sicht, Tiefenschärfe nur im Menü.
    /// Tonwerte, Bloom und Belichtung macht der Bau (Licht), hier wird nichts davon angefasst
    public sealed class Tempobild
    {
        // ---- Zum Nachstellen in Unity ----
        /// Unschärfe bei Vollgas (1 = Verschluss das ganze Bild offen), Verfolger und Ego. Längste Spur in Bildpunkten bei 1080 Zeilen
        const float WISCH = .42f, WISCH_EGO = .46f, SPUR = 60;
        /// Darunter ist alles scharf, darüber voll (m/s)
        const float AB = 9, VOLL = 32;
        const float RAND = .12f, SAUM = .05f;

        readonly Volume linse;
        readonly MotionBlur wisch;
        readonly Vignette rand;
        readonly ChromaticAberration saum;
        readonly DepthOfField schaerfe;
        readonly ColorAdjustments farbe;

        public Tempobild(Transform wurzel)
        {
            var o = new GameObject("Tempobild");
            o.transform.SetParent(wurzel, false);
            linse = o.AddComponent<Volume>();
            linse.isGlobal = true;
            linse.priority = 10;
            linse.weight = 1;
            var p = linse.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            wisch = p.Add<MotionBlur>();
            wisch.intensity.Override(0);
            wisch.maximumVelocity.Override(SPUR);
            wisch.cameraMotionBlur.Override(true);
            wisch.specialCameraClampMode.Override(CameraClampMode.Rotation);
            wisch.cameraRotationVelocityClamp.Override(.03f); // nur wenig Unschärfe beim Drehen, sonst wird einem schlecht
            rand = p.Add<Vignette>();
            rand.intensity.Override(.12f);
            rand.smoothness.Override(.55f);
            saum = p.Add<ChromaticAberration>();
            saum.intensity.Override(0);
            schaerfe = p.Add<DepthOfField>();
            schaerfe.focusMode.Override(DepthOfFieldMode.Manual);
            schaerfe.nearFocusStart.Override(0);
            schaerfe.nearFocusEnd.Override(.6f);
            schaerfe.farFocusStart.Override(9);
            schaerfe.farFocusEnd.Override(60);
            farbe = p.Add<ColorAdjustments>();
            farbe.colorFilter.Override(Color.white);
            Still();
        }

        /// Kurz zu und wieder auf, 0 = ganz offen, 1 = schwarz: nach einem Sturz, wenn es ein Stück weiter vorn oder hinten weitergeht
        public void Blende(float zu)
        {
            farbe.active = zu > .001f;
            if (farbe.active) farbe.colorFilter.value = Color.Lerp(Color.white, Color.black, zu);
        }

        /// Fahren: effekte 0 = aus … 1. Das Motorrad bleibt scharf, weil es sich mit der Kamera bewegt
        public void Fahrt(float tempo, float effekte, bool ego)
        {
            float t = Mathf.Clamp01((Mathf.Abs(tempo) - AB) / (VOLL - AB)), schnell = t * t * (3 - 2 * t) * effekte / .6f;
            wisch.intensity.value = Mathf.Min(1, (ego ? WISCH_EGO : WISCH) * schnell * Einstellungen.Unschaerfe.Zahl);
            rand.active = saum.active = ego && effekte > 0; // in der Verfolgersicht gilt der Rand, den das Licht eingestellt hat
            rand.intensity.value = .12f + RAND * schnell;
            saum.intensity.value = .02f + SAUM * schnell * schnell;
            schaerfe.active = false;
        }
        /// Menü und Garage: Das Motorrad steht nah vor der Kamera scharf, dahinter läuft alles weich aus
        public void Schau(float abstand, float tief = 34)
        {
            rand.active = saum.active = farbe.active = false;
            wisch.intensity.value = 0;
            schaerfe.active = true;
            schaerfe.farFocusStart.value = abstand + 2.2f;
            schaerfe.farFocusEnd.value = abstand + tief;
        }
        public void Still()
        {
            rand.active = saum.active = schaerfe.active = farbe.active = false;
            wisch.intensity.value = 0;
        }
    }
}
