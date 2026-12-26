using Basis.Hub;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Spiele.Meridian
{
    /// <summary>
    /// Blick auf die Erde. Auf dem Globus dreht sich die Erde unter der Kamera (Ziehen mit der Maus, Pfeiltasten), auf der Karte wandert die Kamera.
    /// Je näher sie kommt, desto flacher schaut sie über die Oberfläche. M rollt den Globus aus.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public sealed class Weltkamera : MonoBehaviour
    {
        const float Weit = 15.2f, Nah = 7.6f, KarteWeit = 20.6f, KarteNah = 8f, KarteTiefer = -0.55f;

        public bool frei = true;

        Camera kamera;
        DepthOfField schaerfe;
        float laenge = 10f, breite = 20f, weit = Weit, istLaenge = 10f, istBreite = 20f, istWeit = Weit, schwungL, schwungB;
        Vector2 ort, istOrt;
        float karteWeit = KarteWeit, istKarteWeit = KarteWeit;
        float rolle, rolleZiel, startL, startB;
        Vector2? fokus; float fokusWeit; float altWeit; bool fokusAn;
        float kreisen, wackeln, traege = 4.5f;
        Vector3 altMaus; float gezogen; bool zieht; int taste;

        public Camera Kamera => kamera;
        /// <summary>Linksklick ohne Ziehen, in diesem Bild losgelassen.</summary>
        public bool Klick { get; private set; }
        public bool RechtsKlick { get; private set; }
        public bool Karte => rolleZiel > 0.5f;
        public bool Rollt => Mathf.Abs(rolle - rolleZiel) > 0.001f;
        public bool Zieht => zieht && gezogen > 7f;
        /// <summary>Darf Ziehen gerade beginnen? Setzt das Spiel, wenn die Maus nicht über einer Anzeige liegt.</summary>
        public bool darfZiehen = true;

        /// <summary>Kamera und Erde stehen für dieses Bild fest.</summary>
        public event System.Action NachBild;

        void Awake() { kamera = GetComponent<Camera>(); }

        void Start()
        {
            // Eigene Kopie des Profils: Der Regler ändert so nie die Datei
            if (Katalog.Da != null && Katalog.Da.himmel != null) Katalog.Da.himmel.profile.TryGet(out schaerfe);
        }

        // ---------- Aufträge ----------

        /// <summary>Blick auf einen Punkt der Erde. nah 0 = ganze Erde, 1 = ganz dicht. Bleibt, bis <see cref="Loese"/>.</summary>
        public void Blick(Vector2 punkt, float nah)
        {
            if (!fokusAn) { altWeit = Karte ? karteWeit : weit; fokusAn = true; }
            fokus = punkt;
            fokusWeit = nah;
            schwungL = schwungB = 0f;
            traege = 3.2f;
        }

        /// <summary>Zurück auf den alten Abstand, die Richtung bleibt.</summary>
        public void Loese()
        {
            if (!fokusAn) return;
            fokusAn = false; fokus = null;
            if (Karte) { karteWeit = altWeit; ort = istOrt; if (karteWeit > KarteWeit - 3f) ort = Vector2.zero; } else weit = altWeit;
            traege = 4.5f;
        }

        /// <summary>Dreht zu einem Punkt, ohne festzuhalten.</summary>
        public void Zeige(Vector2 punkt)
        {
            schwungL = schwungB = 0f;
            laenge = istLaenge + Mathf.DeltaAngle(istLaenge, punkt.x);
            breite = Mathf.Clamp(punkt.y * 0.85f, -62f, 62f);
            if (Karte && karteWeit < KarteWeit - 3f) ort = KartenOrt(punkt);
            traege = 3.2f;
        }

        public void Setze(Vector2 punkt, bool karte)
        {
            fokusAn = false; fokus = null;
            laenge = istLaenge = punkt.x; breite = istBreite = punkt.y;
            weit = istWeit = Weit; karteWeit = istKarteWeit = KarteWeit; ort = istOrt = Vector2.zero;
            rolle = rolleZiel = karte ? 1f : 0f;
            Erde.Da.Forme(rolle);
            startL = istLaenge; startB = istBreite;
        }

        /// <summary>Grad je Sekunde, 0 = aus.</summary>
        public float Laenge => istLaenge;
        public void Kreise(float grad) { kreisen = grad; }
        public void Stoss(float kraft) { wackeln = Mathf.Max(wackeln, kraft * 0.6f); }

        /// <summary>Globus und Karte wechseln.</summary>
        public void Rolle(bool karte)
        {
            if (Karte == karte) return;
            rolleZiel = karte ? 1f : 0f;
            fokusAn = false; fokus = null; schwungL = schwungB = 0f;
            if (karte) { startL = istLaenge; startB = istBreite; ort = istOrt = Vector2.zero; karteWeit = KarteWeit; }
            else { laenge = istLaenge = startL; breite = istBreite = startB; }
            Klang.Spiel(karte ? Ton.Ausrollen : Ton.Einrollen);
        }

        Vector2 KartenOrt(Vector2 punkt)
        {
            Vector3 p = Quaternion.Euler(KartenNeigung, 0f, 0f) * Gestalt.Ort(punkt.x, punkt.y, 0f, 1f);
            return new Vector2(p.x, p.y);
        }

        static float KartenNeigung => 32f;

        // ---------- Maus ----------

        void Update()
        {
            Klick = RechtsKlick = false;
            for (int t = 0; t < 2; t++)
            {
                if (Input.GetMouseButtonDown(t) && !zieht && darfZiehen) { zieht = true; taste = t; altMaus = Input.mousePosition; gezogen = 0f; }
                if (zieht && taste == t && !Input.GetMouseButton(t))
                {
                    zieht = false;
                    if (gezogen <= 7f) { if (t == 0) Klick = true; else RechtsKlick = true; schwungL = schwungB = 0f; }
                }
            }
            float dt = Mathf.Max(0.001f, Time.unscaledDeltaTime);
            if (zieht)
            {
                Vector3 d = Input.mousePosition - altMaus;
                altMaus = Input.mousePosition;
                gezogen += d.magnitude;
                if (frei && !fokusAn && gezogen > 7f) Ziehe(d, dt);
            }
            else if (frei && !fokusAn)
            {
                laenge += schwungL * dt; breite = Mathf.Clamp(breite + schwungB * dt, -72f, 72f);
                float k = Mathf.Exp(-3.2f * dt); schwungL *= k; schwungB *= k;
            }
        }

        void Ziehe(Vector3 d, float dt)
        {
            traege = 16f;
            float jePunkt = 2f * Mathf.Tan((kamera == null ? 40f : kamera.fieldOfView) * 0.5f * Mathf.Deg2Rad) / Mathf.Max(200f, Screen.height);
            if (Karte)
            {
                float s = jePunkt * istKarteWeit;
                ort = new Vector2(Mathf.Clamp(ort.x - d.x * s, -11f, 11f), Mathf.Clamp(ort.y - d.y * s, -5.5f, 5.5f));
                return;
            }
            // Der Punkt unter dem Zeiger bleibt etwa unter dem Zeiger
            float grad = jePunkt * (istWeit - Mass.Radius) / Mass.Radius * Mathf.Rad2Deg * 1.15f, dl = -d.x * grad / Mathf.Max(0.45f, Mathf.Cos(istBreite * Mathf.Deg2Rad)), db = -d.y * grad;
            laenge += dl; breite = Mathf.Clamp(breite + db, -72f, 72f);
            schwungL = Mathf.Lerp(schwungL, Mathf.Clamp(dl / dt, -160f, 160f), 0.4f); schwungB = Mathf.Lerp(schwungB, Mathf.Clamp(db / dt, -90f, 90f), 0.4f);
        }

        /// <summary>Mausrad und Pfeiltasten, nur wenn keine Anzeige offen ist.</summary>
        public void Steuere(float rad)
        {
            if (!frei || fokusAn) return;
            if (rad != 0f)
            {
                float f = Mathf.Pow(0.9f, Mathf.Clamp(rad, -3f, 3f));
                traege = 7f;
                if (Karte) { karteWeit = Mathf.Clamp(karteWeit * f, KarteNah, KarteWeit); if (karteWeit > KarteWeit - 0.6f) ort = Vector2.zero; }
                else weit = Mathf.Clamp(Mass.Radius + (weit - Mass.Radius) * f, Nah, Weit + 1.5f);
            }
            float x = (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) ? 1f : 0f), y = (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S) ? 1f : 0f);
            if (x == 0f && y == 0f) return;
            float dt = Time.unscaledDeltaTime;
            traege = 7f;
            if (Karte) ort = new Vector2(Mathf.Clamp(ort.x + x * 7f * dt, -11f, 11f), Mathf.Clamp(ort.y + y * 7f * dt, -5.5f, 5.5f));
            else { laenge += x * 85f * dt; breite = Mathf.Clamp(breite + y * 60f * dt, -72f, 72f); }
        }

        // ---------- Je Bild ----------

        void LateUpdate()
        {
            if (Erde.Da == null || !Erde.Da.Bereit()) return;
            float dt = Time.unscaledDeltaTime;
            if (kreisen != 0f) laenge += kreisen * dt;
            float zielWeit = weit, zielKarte = karteWeit;
            Vector2 zielOrt = ort;
            if (fokus.HasValue)
            {
                laenge = istLaenge + Mathf.DeltaAngle(istLaenge, fokus.Value.x);
                // Etwas über der Mitte, dann schaut die Kamera schräg von Süden auf die Figuren
                breite = Mathf.Clamp(fokus.Value.y - Mathf.Lerp(4f, 9f, fokusWeit), -70f, 70f);
                zielWeit = Mathf.Lerp(Weit, Nah, fokusWeit);
                zielKarte = Mathf.Lerp(KarteWeit, KarteNah + 1f, fokusWeit);
                zielOrt = KartenOrt(fokus.Value) * Mathf.Clamp01(fokusWeit * 1.6f) + new Vector2(0f, -0.5f);
            }
            float k = 1f - Mathf.Exp(-traege * dt);
            istLaenge = Mathf.Lerp(istLaenge, laenge, k); istBreite = Mathf.Lerp(istBreite, breite, k);
            istWeit = Mathf.Lerp(istWeit, zielWeit, k); istKarteWeit = Mathf.Lerp(istKarteWeit, zielKarte, k); istOrt = Vector2.Lerp(istOrt, zielOrt, k);
            if (Mathf.Abs(istLaenge) > 720f && !fokus.HasValue) { float weg = Mathf.Round(istLaenge / 360f) * 360f; istLaenge -= weg; laenge -= weg; }

            if (rolle != rolleZiel) rolle = Mathf.MoveTowards(rolle, rolleZiel, dt / 1.7f);
            float t = rolle * rolle * rolle * (rolle * (rolle * 6f - 15f) + 10f);
            // Erst dreht sich die Mitte der Karte nach vorn, dann rollt sie aus
            float vorn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(rolle * 1.8f)), rollen = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rolle - 0.18f) / 0.82f));
            float l = istLaenge, b = istBreite;
            if (rolle > 0f) { l = istLaenge + Mathf.DeltaAngle(istLaenge, Gestalt.Mitte) * vorn; b = istBreite * (1f - vorn); }
            Erde.Da.Forme(rollen);
            Transform w = Erde.Da.Wurzel;
            w.rotation = Quaternion.Euler(KartenNeigung * t, 0f, 0f) * Quaternion.Euler(-b, 0f, 0f) * Quaternion.Euler(0f, l - Gestalt.Mitte, 0f);

            // Globus: nah heißt auch schräg
            float naehe = Mathf.InverseLerp(Weit, Nah, istWeit), schraeg = naehe * naehe * 34f * Mathf.Deg2Rad;
            Vector3 fuss = new Vector3(0f, 0f, -Mass.Radius), kugel = fuss + new Vector3(0f, -Mathf.Sin(schraeg), -Mathf.Cos(schraeg)) * (istWeit - Mass.Radius), blickKugel = fuss - kugel;
            Vector3 karte = new Vector3(istOrt.x, istOrt.y + KarteTiefer, -istKarteWeit), auge = Vector3.Lerp(kugel, karte, t);
            Quaternion q = Quaternion.Slerp(Quaternion.LookRotation(blickKugel, Vector3.up), Quaternion.identity, t);
            if (wackeln > 0.001f)
            {
                float z = Time.unscaledTime * 23f;
                auge += q * new Vector3(Mathf.PerlinNoise(z, 1f) - 0.5f, Mathf.PerlinNoise(2f, z) - 0.5f, 0f) * wackeln;
                wackeln = Mathf.Lerp(wackeln, 0f, 1f - Mathf.Exp(-4f * dt));
            }
            transform.SetPositionAndRotation(auge, q);
            if (kamera != null) kamera.fieldOfView = HubWerte.Zahl("kamera", 40f);
            if (schaerfe != null)
            {
                float s = Mathf.Max(0.05f, HubWerte.Zahl("schaerfe", 1f)), fern = Mathf.Lerp(istWeit, istKarteWeit, t);
                schaerfe.nearFocusStart.Override(0.2f);
                schaerfe.nearFocusEnd.Override(1f);
                schaerfe.farFocusStart.Override(fern + 6f / s);
                schaerfe.farFocusEnd.Override(fern + 29f / s);
            }
            NachBild?.Invoke();
        }
    }
}
