using Basis.Hub;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Spiele.__NAMENSRAUM__
{
    /// <summary>
    /// Ablauf der Runde: alle Leuchtsteine finden, dann die Stufen hinauf zum Pfeiler. Dazu Start-, Pause- und Endbild.
    /// Bei der Hub-Prüfung spielt ein Autopilot.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class Spiel : MonoBehaviour
    {
        const string Titel = "__TITEL__";
        const float SammelWeite = 1.7f, ZielWeite = 2.6f;

        public Spielfigur figur;
        public Transform[] leuchtsteine = new Transform[0];
        public Transform ziel;
        /// <summary>Licht am Ziel, geht an, wenn alle Steine gefunden sind.</summary>
        public Light zielLicht;

        enum Zustand { Start, Laeuft, Pause, Ende }

        static bool sofortLos;

        Zustand zustand;
        float zeit;
        int gefunden;
        Vector3[] ruhe;
        float zielHelligkeit;
        AudioSource ton;
        AudioClip klangFund, klangEnde;

        // ---------- Ablauf ----------

        void Start()
        {
            Time.timeScale = 1f;
            ruhe = new Vector3[leuchtsteine.Length];
            for (int i = 0; i < leuchtsteine.Length; i++) ruhe[i] = leuchtsteine[i].position;
            if (zielLicht != null) { zielHelligkeit = zielLicht.intensity; zielLicht.enabled = false; }

            ton = gameObject.AddComponent<AudioSource>();
            ton.spatialBlend = 0f;
            klangFund = Klang(0.5f, 880f, 1318.5f);
            klangEnde = Klang(1.4f, 523.3f, 659.3f, 784f, 1046.5f);

            BaueAnzeige();
            bool los = sofortLos || HubPruefung.Begonnen;
            sofortLos = false;
            if (HubPruefung.Aktiv && !HubPruefung.Begonnen) HubPruefung.Beginn += Los;
            if (HubWeiter.Hole(out Verlauf da)) Fortsetzen(da);
            else if (los) Los();
            else Wechsle(Zustand.Start);
            HubWeiter.Sichern = () => zustand == Zustand.Laeuft || zustand == Zustand.Pause ? Merke() : null;
        }

        // ---------- Weiterspielen nach dem Neuladen (F8 im Spiel) ----------

        /// <summary>Alles, was den Lauf ausmacht. Neue Dinge im Spiel (Punkte, Leben, Welle) gehören auch hierher, Stellwerte nie.</summary>
        [System.Serializable]
        class Verlauf
        {
            public Vector3 ort;
            public float blick, zeit;
            public bool[] geholt;
        }

        Verlauf Merke()
        {
            var v = new Verlauf { ort = figur.transform.position, blick = figur.transform.eulerAngles.y, zeit = zeit, geholt = new bool[leuchtsteine.Length] };
            for (int i = 0; i < leuchtsteine.Length; i++) v.geholt[i] = !leuchtsteine[i].gameObject.activeSelf;
            return v;
        }

        void Fortsetzen(Verlauf v)
        {
            Los();
            zeit = v.zeit;
            figur.Setze(v.ort + Vector3.up * 0.05f, v.blick);
            for (int i = 0; i < leuchtsteine.Length && i < v.geholt.Length; i++)
            {
                if (!v.geholt[i]) continue;
                leuchtsteine[i].gameObject.SetActive(false);
                gefunden++;
            }
            if (gefunden == leuchtsteine.Length && zielLicht != null) zielLicht.enabled = true;
        }

        void OnDestroy()
        {
            HubPruefung.Beginn -= Los;
            HubEingabe.Ersatz = null;
            Time.timeScale = 1f;
        }

        void Los()
        {
            zeit = 0f;
            Wechsle(Zustand.Laeuft);
        }

        void Wechsle(Zustand neu)
        {
            zustand = neu;
            bool laeuft = neu == Zustand.Laeuft;
            figur.Steuerbar = laeuft;
            Time.timeScale = neu == Zustand.Pause ? 0f : 1f;
            if (!HubPruefung.Aktiv)
            {
                Cursor.lockState = laeuft ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !laeuft;
            }
            ZeigeTafel();
        }

        void Update()
        {
            BewegeSteine();
            switch (zustand)
            {
                case Zustand.Start:
                    if (HubEingabe.SpringenGedrueckt || HubEingabe.FeuerGedrueckt || HubEingabe.AktionGedrueckt) Los();
                    break;
                case Zustand.Laeuft:
                    zeit += Time.deltaTime;
                    if (HubPruefung.Aktiv) Autopilot();
                    Pruefe();
                    if (zustand == Zustand.Laeuft && HubEingabe.PauseGedrueckt) Wechsle(Zustand.Pause);
                    break;
                case Zustand.Pause:
                    if (HubEingabe.NeustartGedrueckt) Neustart();
                    else if (HubEingabe.PauseGedrueckt || HubEingabe.FeuerGedrueckt) Wechsle(Zustand.Laeuft);
                    break;
                case Zustand.Ende:
                    if (HubEingabe.NeustartGedrueckt || HubEingabe.SpringenGedrueckt) Neustart();
                    break;
            }
            ZeigeHud();
        }

        void OnApplicationFocus(bool da)
        {
            if (!da && zustand == Zustand.Laeuft && !HubPruefung.Aktiv && !Application.isEditor) Wechsle(Zustand.Pause);
        }

        void Neustart()
        {
            sofortLos = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void Pruefe()
        {
            Vector3 hier = figur.transform.position + Vector3.up;
            for (int i = 0; i < leuchtsteine.Length; i++)
            {
                if (!leuchtsteine[i].gameObject.activeSelf || (ruhe[i] - hier).sqrMagnitude > SammelWeite * SammelWeite) continue;
                leuchtsteine[i].gameObject.SetActive(false);
                gefunden++;
                hudPuls = 1f;
                ton.PlayOneShot(klangFund, 0.5f);
                if (gefunden == leuchtsteine.Length && zielLicht != null) zielLicht.enabled = true;
            }
            if (gefunden == leuchtsteine.Length && ziel != null && (ziel.position - figur.transform.position).sqrMagnitude < ZielWeite * ZielWeite) Beende(true);
            float limit = HubWerte.Zahl("zeitlimit", 120f);
            if (zustand == Zustand.Laeuft && limit > 0f && zeit >= limit) Beende(false);
        }

        void Beende(bool gewonnen)
        {
            geschafft = gewonnen;
            if (gewonnen) ton.PlayOneShot(klangEnde, 0.5f);
            HubEingabe.Ersatz = null;
            Wechsle(Zustand.Ende);
        }

        void BewegeSteine()
        {
            for (int i = 0; i < leuchtsteine.Length; i++)
            {
                if (!leuchtsteine[i].gameObject.activeSelf) continue;
                leuchtsteine[i].position = ruhe[i] + Vector3.up * (Mathf.Sin(Time.time * 1.7f + i) * 0.1f);
                leuchtsteine[i].Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);
            }
            if (zielLicht != null && zielLicht.enabled) zielLicht.intensity = zielHelligkeit * (0.85f + 0.15f * Mathf.Sin(Time.time * 3f));
        }

        // ---------- Autopilot (nur bei der Hub-Prüfung) ----------

        float festSeit, ausweichen;

        void Autopilot()
        {
            HubEingabe.Vorgabe e = HubEingabe.Ersatz ?? (HubEingabe.Ersatz = new HubEingabe.Vorgabe());
            Transform f = figur.transform;
            Vector3? naechstes = null;
            for (int i = 0; i < leuchtsteine.Length && naechstes == null; i++)
                if (leuchtsteine[i].gameObject.activeSelf) naechstes = ruhe[i];
            if (naechstes == null && ziel != null) naechstes = ziel.position;
            if (naechstes == null) { e.bewegung = Vector2.zero; return; }

            Vector3 weg = naechstes.Value - f.position;
            weg.y = 0f;
            float soll = Mathf.Atan2(weg.x, weg.z) * Mathf.Rad2Deg;

            // Hindernis voraus: den kleinsten Schwenk suchen, bei dem der Weg frei ist.
            for (int i = 0; i <= 8; i++)
            {
                float versuch = soll + (i + 1) / 2 * 20f * (i % 2 == 0 ? 1f : -1f);
                Vector3 r = Quaternion.Euler(0f, versuch, 0f) * Vector3.forward;
                float weit = Mathf.Min(3f, weg.magnitude);
                if (Physics.SphereCast(f.position + Vector3.up * 0.95f, 0.35f, r, out _, weit, ~0, QueryTriggerInteraction.Ignore)) continue;
                soll = versuch;
                break;
            }

            // Hängt die Figur fest: kurz zur Seite und springen.
            Vector3 v = figur.Tempo;
            festSeit = new Vector2(v.x, v.z).magnitude < 0.6f ? festSeit + Time.deltaTime : 0f;
            if (festSeit > 0.5f) { ausweichen = 0.7f; festSeit = 0f; }
            ausweichen -= Time.deltaTime;

            float fehler = Mathf.DeltaAngle(f.eulerAngles.y, soll);
            float schritt = Mathf.Clamp(fehler * 7f, -260f, 260f) * Time.deltaTime;
            e.blick = new Vector2(schritt / Mathf.Max(0.05f, figur.MausTempo), 0f);
            e.bewegung = ausweichen > 0f ? new Vector2(0.9f, 0.4f) : new Vector2(0f, Mathf.Abs(fehler) < 60f ? 1f : 0.2f);
            e.rennen = Mathf.Abs(fehler) < 15f && weg.magnitude > 6f;
            e.springen = ausweichen > 0.6f;
        }

        // ---------- Anzeige ----------

        static readonly Color Hell = new Color(0.96f, 0.94f, 0.9f);
        static readonly Color Matt = new Color(0.96f, 0.94f, 0.9f, 0.72f);
        static readonly Color Akzent = new Color(1f, 0.72f, 0.36f);
        static readonly Color Dunkel = new Color(0.05f, 0.055f, 0.07f, 0.78f);

        Font schrift;
        GameObject tafel, hud;
        Text tafelTitel, tafelText, tafelTaste, hudZahl, hudZiel, hudZeit;
        float hudPuls;
        bool geschafft;

        void BaueAnzeige()
        {
            schrift = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Anzeige", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var skala = go.GetComponent<CanvasScaler>();
            skala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            skala.referenceResolution = new Vector2(1920f, 1080f);
            skala.matchWidthOrHeight = 0.5f;

            // HUD: links oben Aufgabe, rechts oben Zeit.
            hud = Rahmen(go.transform, "HUD", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            GameObject links = Rahmen(hud.transform, "Aufgabe", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -136f), new Vector2(468f, -44f), Dunkel);
            Rahmen(links.transform, "Strich", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f), Akzent);
            hudZahl = Schrift(links.transform, "Zahl", 40, FontStyle.Bold, Hell, TextAnchor.MiddleLeft, new Vector2(28f, 0f), new Vector2(-280f, 0f));
            hudZiel = Schrift(links.transform, "Ziel", 24, FontStyle.Normal, Matt, TextAnchor.MiddleLeft, new Vector2(146f, 0f), new Vector2(-16f, 0f));
            GameObject rechts = Rahmen(hud.transform, "Zeit", Vector2.one, Vector2.one, new Vector2(-228f, -136f), new Vector2(-48f, -44f), Dunkel);
            hudZeit = Schrift(rechts.transform, "Uhr", 40, FontStyle.Bold, Hell, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);

            // Tafel für Start, Pause und Ende: links angesetzt, damit die Szene sichtbar bleibt.
            tafel = Rahmen(go.transform, "Tafel", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(720f, 0f), Dunkel);
            Rahmen(tafel.transform, "Strich", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 206f), new Vector2(168f, 212f), Akzent);
            tafelTitel = Schrift(tafel.transform, "Titel", 72, FontStyle.Bold, Hell, TextAnchor.UpperLeft, new Vector2(92f, 0f), new Vector2(-40f, -354f));
            tafelTitel.resizeTextForBestFit = true;
            tafelTitel.resizeTextMinSize = 34;
            tafelTitel.resizeTextMaxSize = 72;
            tafelTitel.rectTransform.offsetMin = new Vector2(92f, 556f);
            tafelText = Schrift(tafel.transform, "Text", 28, FontStyle.Normal, Matt, TextAnchor.UpperLeft, new Vector2(96f, 250f), new Vector2(-72f, -550f));
            tafelText.lineSpacing = 1.35f;
            tafelTaste = Schrift(tafel.transform, "Taste", 28, FontStyle.Bold, Akzent, TextAnchor.LowerLeft, new Vector2(96f, 110f), new Vector2(-72f, 0f));
        }

        void ZeigeTafel()
        {
            bool zeigen = zustand != Zustand.Laeuft;
            tafel.SetActive(zeigen);
            hud.SetActive(!zeigen);
            switch (zustand)
            {
                case Zustand.Start:
                    tafelTitel.text = Titel;
                    tafelText.text = "Finde " + leuchtsteine.Length + " Leuchtsteine und bring sie\nhinauf zum Pfeiler.\n\nW A S D  laufen     Umschalt  rennen\nLeertaste  springen     Esc  Pause";
                    tafelTaste.text = "Leertaste oder Klick: Los";
                    break;
                case Zustand.Pause:
                    tafelTitel.text = "Pause";
                    tafelText.text = "Gefunden: " + gefunden + " von " + leuchtsteine.Length + "\nZeit: " + Uhr(zeit);
                    tafelTaste.text = "Esc: weiter     R: neu starten";
                    break;
                case Zustand.Ende:
                    tafelTitel.text = geschafft ? "Geschafft" : "Zeit um";
                    tafelText.text = geschafft
                        ? "Alle Leuchtsteine sind am Pfeiler.\nDeine Zeit: " + Uhr(zeit)
                        : "Du hast " + gefunden + " von " + leuchtsteine.Length + " Leuchtsteinen gefunden.";
                    tafelTaste.text = "Leertaste: noch einmal";
                    break;
            }
        }

        void ZeigeHud()
        {
            if (!hud.activeSelf) return;
            float limit = HubWerte.Zahl("zeitlimit", 120f);
            float rest = limit > 0f ? Mathf.Max(0f, limit - zeit) : zeit;
            Setze(hudZeit, Uhr(rest));
            hudZeit.color = limit > 0f && rest < 15f ? Akzent : Hell;
            Setze(hudZahl, gefunden + " / " + leuchtsteine.Length);
            Setze(hudZiel, gefunden < leuchtsteine.Length ? "Leuchtsteine finden" : "Zum Pfeiler hinauf");
            hudPuls = Mathf.MoveTowards(hudPuls, 0f, Time.deltaTime * 2.5f);
            hudZahl.transform.localScale = Vector3.one * (1f + 0.18f * hudPuls);
            hudZahl.color = Color.Lerp(Hell, Akzent, hudPuls);
        }

        static void Setze(Text t, string s)
        {
            if (t.text != s) t.text = s;
        }

        static string Uhr(float sekunden)
        {
            int s = Mathf.FloorToInt(sekunden);
            return s / 60 + ":" + (s % 60).ToString("00");
        }

        /// <summary>Fläche; von/bis sind die Abstände der Ecken zu den Ankern in Pixeln bei 1920 × 1080.</summary>
        static GameObject Rahmen(Transform eltern, string name, Vector2 ankerMin, Vector2 ankerMax, Vector2 von, Vector2 bis, Color farbe)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(eltern, false);
            r.anchorMin = ankerMin;
            r.anchorMax = ankerMax;
            r.offsetMin = von;
            r.offsetMax = bis;
            if (farbe.a > 0f)
            {
                var bild = go.AddComponent<Image>();
                bild.color = farbe;
                bild.raycastTarget = false;
            }
            return go;
        }

        Text Schrift(Transform eltern, string name, int groesse, FontStyle stil, Color farbe, TextAnchor lage, Vector2 von, Vector2 bis)
        {
            GameObject go = Rahmen(eltern, name, Vector2.zero, Vector2.one, von, bis, Color.clear);
            var t = go.AddComponent<Text>();
            t.font = schrift;
            t.fontSize = groesse;
            t.fontStyle = stil;
            t.color = farbe;
            t.alignment = lage;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        // ---------- Ton ----------

        /// <summary>Glockenton aus Sinuswellen, die Töne setzen nacheinander ein.</summary>
        static AudioClip Klang(float dauer, params float[] toene)
        {
            const int rate = 44100;
            var werte = new float[Mathf.CeilToInt(dauer * rate)];
            for (int i = 0; i < werte.Length; i++)
            {
                float t = i / (float)rate, s = 0f;
                for (int k = 0; k < toene.Length; k++)
                {
                    float u = t - k * 0.09f;
                    if (u <= 0f) continue;
                    float w = 2f * Mathf.PI * toene[k] * u;
                    s += (Mathf.Sin(w) + 0.35f * Mathf.Sin(w * 2f)) * Mathf.Exp(-u * 6f) * Mathf.Min(1f, u * 200f);
                }
                werte[i] = s / toene.Length * 0.7f * Mathf.Clamp01((dauer - t) * 20f);
            }
            AudioClip clip = AudioClip.Create("Klang", werte.Length, 1, rate, false);
            clip.SetData(werte, 0);
            return clip;
        }
    }
}
