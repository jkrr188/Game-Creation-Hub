using Basis.Hub;
using UnityEngine;

namespace Spiele.__NAMENSRAUM__
{
    /// <summary>Ich-Perspektive: Laufen, Rennen, Springen, Umsehen. Zahlen kommen live aus werte.json.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class Spielfigur : MonoBehaviour
    {
        /// <summary>Kamera als Kind dieses Objekts, setzt der Bauplan.</summary>
        public Camera kamera;

        [Header("Gefühl")]
        public float beschleunigung = 42f;
        public float bremsen = 34f;
        public float luftKontrolle = 11f;
        [Tooltip("So lange darf man nach der Kante noch springen (Sekunden)")]
        public float kantenZeit = 0.12f;
        [Tooltip("So lange merkt sich die Figur einen zu frühen Sprung (Sekunden)")]
        public float sprungPuffer = 0.13f;
        public float augenHoehe = 1.66f;

        /// <summary>Nur true, während die Runde läuft.</summary>
        public bool Steuerbar { get; set; }
        public Vector3 Tempo => tempo;
        public float MausTempo => HubWerte.Zahl("maus", 1f);

        CharacterController koerper;
        Vector3 tempo, start;
        float drehung, neigung;
        float seitBoden = 9f, seitSprungTaste = 9f;
        bool amBoden, ausSprung;
        float schritt, wackelStaerke, landung, landungTempo, rennAnteil;

        void Awake()
        {
            koerper = GetComponent<CharacterController>();
            if (kamera == null) kamera = GetComponentInChildren<Camera>();
            start = transform.position;
            drehung = transform.eulerAngles.y;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            if (Steuerbar) Umsehen();
            Bewegen(dt);
            KameraFuehren(dt);
            if (transform.position.y < start.y - 40f) Zuruecksetzen();
        }

        void Umsehen()
        {
            Vector2 b = HubEingabe.Blick * MausTempo;
            drehung += b.x;
            neigung = Mathf.Clamp(neigung - b.y, -87f, 87f);
            transform.rotation = Quaternion.Euler(0f, drehung, 0f);
        }

        void Bewegen(float dt)
        {
            Vector2 ein = Steuerbar ? HubEingabe.Bewegung : Vector2.zero;
            bool rennt = Steuerbar && HubEingabe.RennenGehalten && ein.y > 0.1f;
            float schwer = HubWerte.Zahl("schwerkraft", 20f);
            float ziel = HubWerte.Zahl("tempo", 4.6f) * (rennt ? HubWerte.Zahl("rennen", 1.65f) : 1f);

            // Waagerecht: schnell anlaufen, etwas weicher ausrollen, in der Luft nur nachlenken.
            Vector3 wunsch = (transform.right * ein.x + transform.forward * ein.y) * ziel;
            var flach = new Vector3(tempo.x, 0f, tempo.z);
            float rate = !amBoden ? luftKontrolle : ein.sqrMagnitude > 0.01f ? beschleunigung : bremsen;
            flach = Vector3.MoveTowards(flach, wunsch, rate * dt);

            // Springen: kurz nach der Kante und kurz vor der Landung zählt auch.
            seitBoden = amBoden ? 0f : seitBoden + dt;
            seitSprungTaste = Steuerbar && HubEingabe.SpringenGedrueckt ? 0f : seitSprungTaste + dt;
            float hoch = tempo.y;
            if (seitSprungTaste <= sprungPuffer && seitBoden <= kantenZeit)
            {
                hoch = Mathf.Sqrt(2f * schwer * Mathf.Max(0.05f, HubWerte.Zahl("sprung", 1.1f)));
                seitSprungTaste = seitBoden = 9f;
                amBoden = false;
                ausSprung = true;
            }
            else if (amBoden) hoch = -3f; // hält die Figur auf Schrägen am Boden

            // Taste früh losgelassen = kleiner Sprung, Fallen etwas schneller als Steigen.
            float zug = hoch < 0f ? 1.25f : ausSprung && !HubEingabe.SpringenGehalten ? 1.8f : 1f;
            if (!amBoden) hoch -= schwer * zug * dt;
            hoch = Mathf.Max(hoch, -45f);

            tempo = new Vector3(flach.x, hoch, flach.z);
            bool vorher = amBoden;
            CollisionFlags treffer = koerper.Move(tempo * dt);
            amBoden = koerper.isGrounded && tempo.y <= 0f;
            if ((treffer & CollisionFlags.Above) != 0 && tempo.y > 0f) tempo.y = 0f;
            if (amBoden)
            {
                if (!vorher) landungTempo -= Mathf.Clamp(-tempo.y - 3f, 0f, 14f) * 0.14f;
                ausSprung = false;
            }
            else if (vorher && !ausSprung && tempo.y < 0f) tempo.y = 0f; // über die Kante gelaufen: ohne Ruck fallen

            // An Wänden nicht weiter Schwung sammeln.
            if ((treffer & CollisionFlags.Sides) != 0)
            {
                Vector3 echt = koerper.velocity;
                tempo.x = echt.x;
                tempo.z = echt.z;
            }

            float flott = new Vector2(tempo.x, tempo.z).magnitude;
            schritt += flott * dt;
            wackelStaerke = Mathf.MoveTowards(wackelStaerke, amBoden ? Mathf.Clamp01(flott / 4.5f) : 0f, dt * 5f);
            rennAnteil = Mathf.MoveTowards(rennAnteil, rennt && flott > ziel * 0.6f ? 1f : 0f, dt * 5f);
        }

        void KameraFuehren(float dt)
        {
            if (kamera == null) return;
            // Kurzes Einknicken bei der Landung (gedämpfte Feder).
            landungTempo += (-landung * 190f - landungTempo * 19f) * dt;
            landung += landungTempo * dt;

            float w = wackelStaerke * HubWerte.Zahl("wackeln", 0.7f);
            float phase = schritt * Mathf.PI / 1.55f; // ein Schritt alle 1,55 m
            var ort = new Vector3(Mathf.Cos(phase * 0.5f) * 0.022f * w, augenHoehe + Mathf.Sin(phase) * 0.03f * w + landung, 0f);
            kamera.transform.localPosition = ort;
            kamera.transform.localRotation = Quaternion.Euler(neigung, 0f, Mathf.Cos(phase * 0.5f) * -0.25f * w);

            float weit = HubWerte.Zahl("blickwinkel", 60f) + 7f * Mathf.SmoothStep(0f, 1f, rennAnteil);
            kamera.fieldOfView = Mathf.Lerp(kamera.fieldOfView, weit, 1f - Mathf.Exp(-12f * dt));
        }

        /// <summary>Zurück an den Start, zum Beispiel nach einem Sturz aus der Welt.</summary>
        public void Zuruecksetzen() => Setze(start, drehung);

        public void Setze(Vector3 ort, float blick)
        {
            koerper.enabled = false;
            drehung = blick;
            transform.SetPositionAndRotation(ort, Quaternion.Euler(0f, blick, 0f));
            koerper.enabled = true;
            tempo = Vector3.zero;
        }
    }
}
