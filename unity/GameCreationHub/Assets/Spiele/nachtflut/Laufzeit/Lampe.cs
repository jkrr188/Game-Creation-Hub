using Kampf;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Nachtflut
{
    using Lage = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

    /// Taschenlampe unter dem Lauf: Taste F, am Gamepad Steuerkreuz rechts (wenn nicht gezielt wird). Sie folgt dem Blick etwas träge,
    /// blendet Nahes nicht aus und lockt Infizierte an, die in den Kegel geraten
    [DefaultExecutionOrder(200)]
    public class Lampe : MonoBehaviour
    {
        public Kaempfer kaempfer;
        public Light licht;
        /// Weiches Streulicht um den Kegel, damit die Hand vor Augen zu sehen ist
        public Light rand;
        public AudioSource klick;
        public float weit = 26, winkel = 15;
        public bool An { get; private set; }
        float hell = -1, randHell, nah = 1;
        Quaternion lage = Quaternion.identity;

        void Awake()
        {
            hell = licht.intensity;
            randHell = rand ? rand.intensity : 0;
            Zeige(0);
            if (klick && !klick.clip) klick.clip = Schrittklang.Clip("Lampe", Stimmen.Klick(AudioSettings.outputSampleRate), 1);
        }
        public void Schalte(bool an)
        {
            if (an == An) return;
            An = an;
            if (klick && klick.clip) klick.Play();
        }
        void Zeige(float k)
        {
            licht.enabled = k > .01f;
            licht.intensity = hell * k;
            if (!rand) return;
            rand.enabled = licht.enabled;
            rand.intensity = randHell * k;
        }

        void LateUpdate()
        {
            if (hell < 0 || !kaempfer) return;
            bool da = kaempfer.aktiv && kaempfer.Lebt && !kaempfer.Bildkamera;
            if (da && Time.timeScale > 0 && Druck()) Schalte(!An);
            var k = kaempfer.kamera.transform;
            float dt = Time.deltaTime;
            lage = Quaternion.Slerp(lage, k.rotation, 1 - Mathf.Exp(-dt * 16));
            if (Quaternion.Angle(lage, k.rotation) > 12) lage = k.rotation;
            float runter = kaempfer.Rennt ? 22 : 0; // im Sprint zeigt die Waffe zu Boden
            var ort = k.position + k.right * .11f - k.up * .13f + k.forward * .38f;
            licht.transform.SetPositionAndRotation(ort, lage * Quaternion.Euler(runter * .5f, 0, 0));
            if (rand) rand.transform.SetPositionAndRotation(ort, licht.transform.rotation);
            // Dicht vor einer Wand würde der Kegel alles überstrahlen
            bool wand = Physics.Raycast(k.position, k.forward, out var h, 8, Ebene.WELT | 1 << Ebene.TREFFER, QueryTriggerInteraction.Ignore);
            nah = Mathf.Lerp(nah, wand ? Mathf.Clamp(Mathf.Pow(h.distance / 8, 1.6f), .03f, 1) : 1, 1 - Mathf.Exp(-dt * 10));
            Zeige(An && da ? nah : 0);
            if (Hordenregie.eins && Lage.spieler != null)
                Hordenregie.eins.Horde.lampe = new Lichtkegel { an = An && da, ort = ort, richtung = lage * Vector3.forward, weit = weit, winkel = winkel };
        }
        bool Druck()
        {
            if (Keyboard.current is { } t && t.fKey.wasPressedThisFrame) return true;
            return Gamepad.current is { } p && p.dpad.right.wasPressedThisFrame && !p.leftTrigger.isPressed;
        }
    }
}
