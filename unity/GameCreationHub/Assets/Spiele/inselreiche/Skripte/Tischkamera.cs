using Basis.Hub;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Spiele.Inselreiche
{
    /// <summary>
    /// Kamera am Tisch: sitzt auf der Seite des Teams, das dran ist, lässt sich mit rechter Maustaste und Mausrad bewegen,
    /// fährt für Schlachten und Ereignisse näher heran und schwingt beim Übergeben um die Insel herum.
    /// </summary>
    public sealed class Tischkamera : MonoBehaviour
    {
        const float Weit = 15.6f, VorZiel = 0.95f;

        /// <summary>Darf der Spieler die Kamera gerade bewegen?</summary>
        public bool frei = true;
        /// <summary>Seekarte: Blick senkrecht von oben.</summary>
        public bool vonOben;

        Camera kamera;
        DepthOfField schaerfe;
        float fernAn = 21f, fernVoll = 32f, istKlar;
        /// <summary>Hinten nichts verwischen. Lichtfiguren haben keine Tiefe, sonst werden sie so unscharf wie die Wand dahinter.</summary>
        [System.NonSerialized] public bool klar;
        float seite, dreh, kipp, nah = 1f;
        float istAzimut, istNeigung = 44f, istWeit = 24f, traege = 3.2f;
        Vector3 istZiel;
        Vector3? fokus;
        float fokusWeit, fokusNeigung = 44f, kreisen;
        float wackeln;
        Vector3 altMaus;

        public int Team { get; private set; }
        public Camera Kamera => kamera;
        /// <summary>Wurde die rechte Taste gerade kurz geklickt (nicht gezogen)?</summary>
        public bool RechtsKlick { get; private set; }
        float gezogen;

        void Awake()
        {
            kamera = GetComponent<Camera>();
            istZiel = Vector3.zero;
        }

        void Start()
        {
            if (Katalog.Da == null || Katalog.Da.himmel == null) return;
            // Eigene Kopie des Profils: Der Regler ändert so nie die Datei.
            if (Katalog.Da.himmel.profile.TryGet(out schaerfe)) { fernAn = schaerfe.farFocusStart.value; fernVoll = schaerfe.farFocusEnd.value; }
        }

        /// <summary>Auf die Seite dieses Teams. sofort = ohne Schwenk; halb = beginnt auf halbem Weg und schwingt den Rest.</summary>
        public void Setze(int team, bool sofort, bool halb = false)
        {
            Team = team;
            float neu = team == 0 ? 0f : 180f;
            if (halb) istAzimut = neu - 120f;
            // Immer in derselben Drehrichtung weiter, wie der Laptop am Tisch.
            else if (!sofort) istAzimut = neu - Mathf.Repeat(neu - istAzimut, 360f);
            seite = neu;
            dreh = kipp = 0f; nah = 1f;
            vonOben = false;
            if (sofort) { istAzimut = neu; istNeigung = Neigung; istWeit = Abstand; istZiel = Ruheziel; }
        }

        float Neigung => HubWerte.Zahl("neigung", 43f);
        float Abstand => Weit;
        Vector3 Ruheziel => Quaternion.Euler(0f, seite, 0f) * new Vector3(0f, 0f, -VorZiel);

        /// <summary>Näher heran an diesen Ort, bis <see cref="Loese"/>.</summary>
        public void Blick(Vector3 ort, float weit, float neigung = 44f) { fokus = ort; fokusWeit = weit; fokusNeigung = neigung; }
        public void Loese() { fokus = null; klar = false; }
        /// <summary>Langsam um die Insel kreisen (Titel, Ende). Grad je Sekunde, 0 = aus.</summary>
        public void Kreise(float gradJeSekunde) { kreisen = gradJeSekunde; }
        /// <summary>Kurze Erschütterung, zum Beispiel beim Drachengebrüll.</summary>
        public void Stoss(float kraft) { wackeln = Mathf.Max(wackeln, kraft); }

        void Update()
        {
            RechtsKlick = false;
            if (Input.GetMouseButtonDown(1)) { altMaus = Input.mousePosition; gezogen = 0f; }
            if (Input.GetMouseButton(1))
            {
                Vector3 d = Input.mousePosition - altMaus;
                altMaus = Input.mousePosition;
                gezogen += d.magnitude;
                if (frei && gezogen > 6f)
                {
                    dreh = Mathf.Clamp(dreh + d.x * 0.18f, -75f, 75f);
                    kipp = Mathf.Clamp(kipp - d.y * 0.12f, 22f - Neigung, 82f - Neigung);
                }
            }
            if (Input.GetMouseButtonUp(1) && gezogen <= 6f) RechtsKlick = true;
        }

        /// <summary>Mausrad, nur wenn keine Anzeige darunter liegt.</summary>
        public void Zoome(float rad) { if (frei && rad != 0f) nah = Mathf.Clamp(nah * Mathf.Pow(0.9f, Mathf.Clamp(rad, -3f, 3f)), 0.5f, 1.25f); }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (kreisen != 0f) { seite += kreisen * dt; istAzimut += kreisen * dt; }
            Vector3 ziel = Ruheziel * Mathf.Clamp01(nah);
            float neigung = Neigung + kipp, weit = Abstand * nah, azimut = seite + dreh;
            if (vonOben) { neigung = 86f; weit = 16.5f; ziel = Vector3.zero; }
            if (fokus.HasValue) { ziel = fokus.Value; weit = fokusWeit; neigung = fokusNeigung; azimut = seite + dreh * 0.3f; }
            float k = 1f - Mathf.Exp(-traege * dt);
            istAzimut = Mathf.Lerp(istAzimut, azimut, k);
            istNeigung = Mathf.Lerp(istNeigung, neigung, k);
            istWeit = Mathf.Lerp(istWeit, weit, k);
            istZiel = Vector3.Lerp(istZiel, ziel, k);
            Quaternion q = Quaternion.Euler(istNeigung, istAzimut, 0f);
            Vector3 ort = istZiel - q * Vector3.forward * istWeit;
            if (wackeln > 0.001f)
            {
                float t = Time.unscaledTime * 23f;
                ort += q * new Vector3(Mathf.PerlinNoise(t, 1f) - 0.5f, Mathf.PerlinNoise(2f, t) - 0.5f, 0f) * wackeln;
                wackeln = Mathf.Lerp(wackeln, 0f, 1f - Mathf.Exp(-4f * dt));
            }
            transform.SetPositionAndRotation(ort, q);
            if (kamera != null) kamera.fieldOfView = HubWerte.Zahl("kamera", 45f);
            if (schaerfe != null)
            {
                float s = HubWerte.Zahl("schaerfe", 1f);
                // Nahaufnahmen: Was angeschaut wird, bleibt scharf
                schaerfe.nearFocusStart.Override(istWeit * 0.15f);
                schaerfe.nearFocusEnd.Override(istWeit * 0.45f);
                istKlar = Mathf.MoveTowards(istKlar, klar ? 60f : 0f, dt * 120f);
                schaerfe.farFocusStart.Override(istWeit + istKlar + (fernAn - Weit) / Mathf.Max(0.05f, s));
                schaerfe.farFocusEnd.Override(istWeit + istKlar + (fernVoll - Weit) / Mathf.Max(0.05f, s));
            }
        }
    }
}
