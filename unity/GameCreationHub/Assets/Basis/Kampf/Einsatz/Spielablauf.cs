using System;
using System.Collections.Generic;
using Basis.Hub;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Kampf
{
    /// Der rote Faden eines Ego-Shooters: Missionswahl → Einsatz → Ergebnis, dazu Pause, Waffenschrank, Anzeige und Ton.
    /// Jedes Spiel leitet davon ab und nennt nur seine Kampagne. Ein Neustart lädt die Szene neu, dann ist alles wieder heil.
    public abstract class Spielablauf : MonoBehaviour
    {
        public Camera kamera;
        public Kaempfer kaempfer;
        public Bewaffnung waffen;
        public Einsatz einsatz;
        public Weltklang welt;
        /// Kamerafahrten hinter der Missionswahl: Anfang, Ende im Wechsel
        public Transform[] menueblicke = Array.Empty<Transform>();

        protected abstract Kampagne Beschreibe();
        /// Regler aus dem Hub auf die Werte anwenden (beim Start und bei jeder Änderung)
        protected virtual void Regler() { }

        enum Lauf { Menue, Einsatz, Pause, Ende }
        /// Was nach dem Neuladen der Szene losgeht (überlebt das Laden)
        class Auftrag { public int mission; public bool weiter; public Merkpunkt merkpunkt; }
        static Auftrag naechster;
        static int letzteMission = -1;

        public Fortschritt Stand { get; private set; }
        public Ausruestung Ausruestung { get; private set; }
        public Menue Menue { get; private set; }
        public Kampagne Kampagne { get; private set; }
        public Ergebnis Ergebnis { get; private set; }
        public bool ImEinsatz => lauf == Lauf.Einsatz;
        public bool InPause => lauf == Lauf.Pause;
        /// Kein Spielstand, keine gefangene Maus, Standardwerte: Prüfungen und Bilder
        protected virtual bool Pruefung => HubPruefung.Aktiv;

        readonly HudDaten hud = new();
        /// Nur wenn das Spiel Menschen hat (menschen.json), sonst null
        protected Gewissen gewissen;
        Lauf lauf = Lauf.Menue;
        bool schrankImSpiel;
        float schwarz = 1, funkZeit, rufZeit, bannerZeit, hinweisZeit, meldungZeit, lebenZeit, endeZeit, blickZeit, altesLeben;
        int magazinAlt = -1, trefferBild = -1;
        string waffeAlt;
        readonly List<(Vector3 richtung, float zeit)> wunden = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() { naechster = null; letzteMission = -1; }

        // ---------- Start ----------
        protected virtual void Start()
        {
            useGUILayout = false; // alles wird an festen Stellen gezeichnet, der Layout-Durchgang entfällt
            Kampagne = Beschreibe();
            Kampagne.missionen = JsonConvert.DeserializeObject<MissionsWerte[]>(KampfDaten.eins.missionen.text);
            Stand = new Fortschritt(Kampagne, !Pruefung);
            Einstellungen.Lade(KampfDaten.SpielerW.fov, !Pruefung);
            Regler();
            HubWerte.Geaendert += Regler;
            Ausruestung = new Ausruestung(Stand, KampfDaten.SpielerW.loadout, KampfDaten.eins.aufsaetze.text);
            Grafikstufe.Setze(kamera, Einstellungen.grafik);
            Menue = new Menue { stand = Stand, ausruestung = Ausruestung };
            Menue.Starten = (m, weiter) => Lade(m, weiter);
            Menue.Weiter = () => Halte(false);
            Menue.ZurWahl = () => { letzteMission = Menue.mission; naechster = null; NeueSzene(); };
            Menue.Beenden = Beende;
            Menue.Neugrafik = () => Grafikstufe.Setze(kamera, Einstellungen.grafik);
            Menue.WaffenGeaendert = () => waffen.Tausche(Ausruestung.dabei);
            Menue.AufsatzGeaendert = (w, a, an) => waffen.Aufsatz(w, a, an);
            Menue.mission = letzteMission >= 0 ? letzteMission : Vorschlag();
            Verbinde();
            if (KampfDaten.Menschen != null)
            {
                hud.stumm = true;
                gewissen = gameObject.AddComponent<Gewissen>();
                (gewissen.einsatz, gewissen.kaempfer, gewissen.welt, gewissen.stand, gewissen.hud) = (einsatz, kaempfer, welt, Stand, hud);
                gewissen.ruf = (text, sek) => { hud.ruf = text; rufZeit = sek; };
                gewissen.verstummt = () => rufZeit = Mathf.Min(rufZeit, .15f);
                gewissen.hinweisWeg = () => hinweisZeit = Mathf.Min(hinweisZeit, .1f);
                gewissen.Beginne();
            }
            waffen.Starte(kamera, kaempfer, Ausruestung.dabei, Ausruestung.an);
            Lage.stufe = Stand.stand.stufe;
            if (naechster != null)
            {
                var a = naechster;
                naechster = null;
                Beginne(a.mission, a.weiter ? a.merkpunkt : null);
            }
            else if (HubWeiter.Hole(out Merkpunkt hier) && Array.FindIndex(Kampagne.missionen, m => m.id == hier.mission) is >= 0 and var nr) Beginne(nr, hier);
            else InsMenue();
            if (!Pruefung) HubWeiter.Sichern = () => lauf is Lauf.Einsatz or Lauf.Pause && kaempfer.Lebt ? einsatz.MerkeJetzt() : null;
        }
        protected virtual void OnDestroy()
        {
            HubWerte.Geaendert -= Regler;
            Kommandos.Ruf -= Gerufen;
            Time.timeScale = 1;
            AudioListener.pause = false;
        }
        /// Die erste spielbare Mission ohne Sterne, sonst die erste
        int Vorschlag()
        {
            for (int i = 0; i < Kampagne.missionen.Length; i++) if (Stand.Spielbar(i) && Stand.Von(Kampagne.missionen[i].id) == null) return i;
            return 0;
        }

        void Verbinde()
        {
            einsatz.FunkSpruch += (wer, text) =>
            {
                hud.funkWer = wer;
                hud.funkText = text;
                funkZeit = Mathf.Clamp(2.2f + text.Length * .055f, 3.5f, 9);
                if (welt) welt.Funkspruch(text);
            };
            einsatz.Banner += (titel, text) => { hud.bannerTitel = titel; hud.bannerText = text; bannerZeit = 3.4f; };
            einsatz.Hinweis += (text, sek) => { hud.hinweis = text; hinweisZeit = sek + .4f; };
            einsatz.Meldung += text => { hud.meldung = text; meldungZeit = 3; };
            einsatz.Vorbei += Abschluss;
            // Gleich sichern: Wer danach zur Missionswahl geht oder das Spiel beendet, behält ihn
            einsatz.Gemerkt += m => { Stand.stand.merkpunkt = m; Stand.Sichere(); };
            kaempfer.Getroffen += t =>
            {
                einsatz.Zaehler.erlitten += t.schaden * kaempfer.schadenFaktor;
                if (kaempfer.schritte) kaempfer.schritte.Getroffen();
                if (t.richtung != Vector3.zero && t.waffe != "sturz") wunden.Add((-t.richtung, 1.6f));
                if (wunden.Count > 6) wunden.RemoveAt(0);
            };
            kaempfer.Gefallen += () => { if (einsatz.Laeuft) einsatz.Scheitere("tod"); };
            waffen.HatGetroffen += Getroffen;
            Lage.Getoetet += (g, t) => { if (t.von == Seite.Spieler) einsatz.Zaehler.abschuesse++; };
            Kommandos.Ruf += Gerufen;
        }
        void Getroffen(Treffer t, bool tot)
        {
            var z = einsatz.Zaehler;
            if (trefferBild != Time.frameCount)
            {   // eine Schrotladung zählt als ein Treffer
                trefferBild = Time.frameCount;
                z.treffer++;
                if (t.zone == Zone.Kopf) z.kopf++;
            }
            z.schaden += t.schaden;
            int art = tot ? 2 : t.zone == Zone.Kopf ? 1 : 0;
            if (hud.trefferDa < .4f || art >= hud.trefferArt) hud.trefferArt = art;
            hud.trefferDa = 1;
        }
        void Gerufen(Gegner wer, string art, string text, Vector3 ort)
        {
            if (!ImEinsatz || string.IsNullOrEmpty(text)) return;
            if (Vector3.Distance(ort, kamera.transform.position) > 55) return;
            hud.ruf = text;
            bool ergibt = art == "ergibt";
            rufZeit = ergibt ? 3.6f : 2.4f;
            if (gewissen) gewissen.sprecher = wer;
            if (!welt) return;
            if (ergibt) welt.Sprich(Weltklang.Stimme.Flehen, text, ort);
            else welt.Zuruf(text, ort);
        }

        // ---------- Zustände ----------
        void InsMenue()
        {
            lauf = Lauf.Menue;
            kaempfer.aktiv = false;
            kaempfer.Bildkamera = menueblicke.Length > 0;
            Waffenbild(false);
            Menue.Oeffne(Menue.Seite.Missionen);
        }
        /// Die Ego-Waffe liegt auf eigener Ebene: im Menü ausblenden
        void Waffenbild(bool an)
        {
            int maske = 1 << Ebene.WAFFE;
            kamera.cullingMask = an ? kamera.cullingMask | maske : kamera.cullingMask & ~maske;
        }
        /// Einsatz aus dem Menü. Ist die Szene noch unberührt, geht es ohne Laden los
        void Lade(int mission, bool weiter)
        {
            var punkt = einsatz.Merkpunkt ?? Stand.stand.merkpunkt;
            letzteMission = mission;
            if (!Kampagne.klassen.ContainsKey(Kampagne.missionen[mission].id)) { Debug.LogError("ABLAUF Mission fehlt: " + Kampagne.missionen[mission].id); return; }
            if (lauf == Lauf.Menue && SzeneOffen(mission)) { Beginne(mission, weiter ? punkt : null); return; }
            naechster = new Auftrag { mission = mission, weiter = weiter, merkpunkt = punkt };
            NeueSzene(SzeneVon(mission));
        }
        /// Szene einer Mission: Mission.Szene, sonst „<Id>.unity“ neben der offenen Szene, für die erste Mission die Hauptszene.
        /// null = steckt nicht im Programm, dann läuft die Mission auf der offenen Straße
        protected virtual string SzeneVon(int mission)
        {
            string id = Kampagne.missionen[mission].id;
            string eigene = Kampagne.klassen.TryGetValue(id, out var klasse) ? klasse().Szene : null;
            string offen = SceneManager.GetActiveScene().path, ordner = offen[..(offen.LastIndexOf('/') + 1)];
            foreach (var pfad in new[] { eigene, ordner + id.ToUpperInvariant() + ".unity", mission == 0 ? ordner + "Strasse.unity" : null })
                if (!string.IsNullOrEmpty(pfad) && (pfad == offen || SceneUtility.GetBuildIndexByScenePath(pfad) >= 0)) return pfad;
            Debug.LogWarning($"ABLAUF Szene für {id} fehlt im Programm, die Mission läuft auf {offen}");
            return null;
        }
        bool SzeneOffen(int mission)
        {
            string soll = SzeneVon(mission);
            return soll == null || soll == SceneManager.GetActiveScene().path;
        }
        void NeueSzene(string szene = null)
        {
            Time.timeScale = 1;
            schwarz = 1;
            SceneManager.LoadScene(string.IsNullOrEmpty(szene) ? SceneManager.GetActiveScene().path : szene);
        }
        protected void Beginne(int nr, Merkpunkt weiterAb)
        {
            var werte = Kampagne.missionen[nr];
            letzteMission = Menue.mission = nr;
            if (!SzeneOffen(nr))
            {   // direkter Sprung (-mission, Prüfung) auf eine andere Straße: Nach dem Laden geht es in Start weiter
                naechster = new Auftrag { mission = nr, weiter = weiterAb != null, merkpunkt = weiterAb };
                NeueSzene(SzeneVon(nr));
                return;
            }
            if (weiterAb != null && weiterAb.Passt(werte)) Lage.stufe = weiterAb.stufe;
            else { weiterAb = null; Lage.stufe = Stand.stand.stufe; }
            var karte = new Karte(KampfDaten.eins.strasse.text);
            if (KartenrandNoetig && !rand) rand = Kartenrand(karte.grenze);
            schwarz = 1;
            Ergebnis = null;
            waffen.Tausche(Ausruestung.dabei);
            kaempfer.Bildkamera = false;
            kaempfer.Frisch();
            if (weiterAb != null) kaempfer.Stelle(new Vector3(weiterAb.x, weiterAb.y, weiterAb.z), weiterAb.yaw);
            else kaempfer.Stelle(Einsatz.Boden(karte.start), karte.startYaw);
            kaempfer.aktiv = true;
            Waffenbild(true);
            lauf = Lauf.Einsatz;
            altesLeben = kaempfer.Leben;
            Maus(true);
            einsatz.Beginne(werte, Kampagne.klassen[werte.id](), karte, weiterAb);
        }
        /// true = die Straßen laufen als Kulisse weiter, der Spieler muss am Rand der Karte aufgehalten werden
        protected virtual bool KartenrandNoetig => false;
        GameObject rand;
        /// Vier unsichtbare Wände knapp hinter den äußeren Häuserfronten (wie im Original).
        /// Ebene 2 (Ignore Raycast): hält Figuren auf, nicht Schüsse und Blicke
        static GameObject Kartenrand(Bounds g)
        {
            const float ABSTAND = 3.5f, DICK = 1, HOCH = 40;
            var o = new GameObject("Kartenrand") { layer = 2 };
            float x = g.extents.x + ABSTAND + DICK / 2, z = g.extents.z + ABSTAND + DICK / 2;
            void Wand(float dx, float dz, float breit, float tief)
            {
                var b = o.AddComponent<BoxCollider>();
                b.center = new Vector3(g.center.x + dx, HOCH / 2 - 2, g.center.z + dz);
                b.size = new Vector3(breit, HOCH, tief);
            }
            Wand(x, 0, DICK, 2 * z + DICK);
            Wand(-x, 0, DICK, 2 * z + DICK);
            Wand(0, z, 2 * x + DICK, DICK);
            Wand(0, -z, 2 * x + DICK, DICK);
            return o;
        }
        void Halte(bool an)
        {
            if (an && lauf != Lauf.Einsatz || !an && lauf != Lauf.Pause) return;
            lauf = an ? Lauf.Pause : Lauf.Einsatz;
            Time.timeScale = an ? 0 : 1;
            AudioListener.pause = false;
            schrankImSpiel = false;
            if (an)
            {
                Menue.ziele = new List<HudDaten.Zielzeile>(hud.ziele);
                Menue.hatZwischenstand = einsatz.Merkpunkt != null;
                Menue.Oeffne(Menue.Seite.Pause);
            }
            Maus(!an);
        }
        void OeffneSchrank()
        {
            Halte(true);
            schrankImSpiel = true;
            Menue.Oeffne(Menue.Seite.Schrank);
        }
        void Abschluss(Ergebnis e)
        {
            Ergebnis = e;
            if (e.geschafft)
            {   // nur der Zwischenstand dieser Mission ist verbraucht, der einer anderen bleibt
                if (Stand.stand.merkpunkt?.mission == e.mission) Stand.stand.merkpunkt = null;
                Stand.Melde(e);
            }
            Menue.ergebnis = e;
            lauf = Lauf.Ende;
            endeZeit = e.grund == "tod" ? 2.2f : 1.3f;
            if (e.geschafft) kaempfer.aktiv = false;
            hud.marken.Clear();
            if (gewissen) gewissen.Ende();
        }
        void Beende()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        void Maus(bool fest)
        {
            if (Pruefung) return;
            Cursor.lockState = fest ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !fest;
        }

        // ---------- Je Bild ----------
        protected virtual void Update()
        {
            float dt = Time.unscaledDeltaTime;
            AudioListener.volume = Pruefung ? 0 : Einstellungen.laut * Mathf.Clamp01(1.2f - schwarz); // Prüfungen und Bilder laufen lautlos
            schwarz = Mathf.MoveTowards(schwarz, 0, dt * 1.6f);
            if (welt) welt.gedaempft = Mathf.MoveTowards(welt.gedaempft, lauf == Lauf.Einsatz ? 0 : 1, dt * 2);
            Menue.seit += dt;
            if (lauf == Lauf.Einsatz) Spiele();
            else Menuetasten();
            if (lauf == Lauf.Menue) Kamerafahrt(dt);
            if (lauf == Lauf.Ende && endeZeit > 0 && (endeZeit -= dt) <= 0)
            {
                kaempfer.aktiv = false;
                Maus(false);
                Menue.Oeffne(Menue.Seite.Ergebnis);
            }
            Fuelle(Time.deltaTime);
        }

        void Spiele()
        {
            var k = Keyboard.current;
            var p = Gamepad.current;
            einsatz.benutzt = kaempfer.Eingabe.benutzen;
            einsatz.Schritt(Time.deltaTime);
            if (lauf != Lauf.Einsatz) return;
            if (gewissen) gewissen.Schritt(Time.deltaTime, kaempfer.Eingabe.benutzen, Benutzbar() == null);
            // Nur das neue Bild der Eingabe zählt, und ein Ziel zum Benutzen geht vor dem Waffenschrank
            bool pause = k != null && (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) || p != null && p.startButton.wasPressedThisFrame;
            if (pause || !Application.isFocused && !Pruefung && kaempfer.ersatz == null) { Halte(true); return; }
            bool schrank = p != null && p.dpad.up.wasPressedThisFrame || kaempfer.Eingabe.benutzenNeu && Benutzbar() == null && !(gewissen && gewissen.Hilft);
            if (schrank && kaempfer.Lebt) OeffneSchrank();
        }
        ZielWerte Benutzbar()
        {
            foreach (var z in einsatz.Kette.ziele)
                if (z.stand == Zielkette.Stand.Aktiv && z.werte.typ == "benutzen" && einsatz.Nah(z.werte)) return z.werte;
            return null;
        }

        void Menuetasten()
        {
            if (lauf == Lauf.Ende && endeZeit > 0) return;
            int dx = 0, dy = 0;
            bool ja = false, zurueck = false;
            if (Keyboard.current is { } k)
            {
                dx = (k.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (k.leftArrowKey.wasPressedThisFrame ? 1 : 0);
                dy = (k.downArrowKey.wasPressedThisFrame ? 1 : 0) - (k.upArrowKey.wasPressedThisFrame ? 1 : 0);
                ja = k.enterKey.wasPressedThisFrame;
                zurueck = k.escapeKey.wasPressedThisFrame || schrankImSpiel && k.eKey.wasPressedThisFrame;
            }
            if (Gamepad.current is { } p)
            {
                dx += (p.dpad.right.wasPressedThisFrame ? 1 : 0) - (p.dpad.left.wasPressedThisFrame ? 1 : 0);
                dy += (p.dpad.down.wasPressedThisFrame ? 1 : 0) - (p.dpad.up.wasPressedThisFrame && !schrankImSpiel ? 1 : 0);
                ja |= p.buttonSouth.wasPressedThisFrame;
                zurueck |= p.buttonEast.wasPressedThisFrame || p.startButton.wasPressedThisFrame;
            }
            if (dx != 0 || dy != 0) Bedienung.Bewege(dx, dy);
            if (ja) Bedienung.Druecke();
            if (zurueck) Menue.Zurueck();
            // Der Schrank aus dem Spiel heraus geht zurück ins Spiel, nicht in die Pause
            if (schrankImSpiel && lauf == Lauf.Pause && Menue.seite == Menue.Seite.Pause) Halte(false);
        }

        void Kamerafahrt(float dt)
        {
            if (menueblicke.Length < 2) return;
            const float DAUER = 16;
            blickZeit += dt;
            int n = menueblicke.Length / 2, i = (int)(blickZeit / DAUER) % n;
            float t = blickZeit % DAUER / DAUER;
            var a = menueblicke[i * 2];
            var b = menueblicke[i * 2 + 1];
            kamera.transform.SetPositionAndRotation(Vector3.Lerp(a.position, b.position, t), Quaternion.Slerp(a.rotation, b.rotation, t));
            kamera.fieldOfView = 50;
        }

        // ---------- Anzeige füllen ----------
        void Fuelle(float dt)
        {
            float Aus(ref float zeit) { zeit = Mathf.Max(0, zeit - dt); return Mathf.Clamp01(zeit * 2.5f); }
            hud.funkDa = Aus(ref funkZeit);
            hud.rufDa = Aus(ref rufZeit);
            hud.bannerDa = Aus(ref bannerZeit);
            hud.hinweisDa = Aus(ref hinweisZeit);
            hud.meldungDa = Aus(ref meldungZeit);
            hud.trefferDa = Mathf.Max(0, hud.trefferDa - dt * (hud.trefferArt == 2 ? 3 : 5));
            hud.leben01 = kaempfer.Leben / Mathf.Max(1, kaempfer.MaxLeben);
            hud.ausdauer01 = kaempfer.Ausdauer;
            if (kaempfer.Leben != altesLeben) { altesLeben = kaempfer.Leben; lebenZeit = 3; }
            hud.lebenZeigen = hud.leben01 < .5f ? 1 : Aus(ref lebenZeit);
            hud.blick = kamera.transform.eulerAngles.y;
            FuelleWaffe();
            hud.wunden.Clear();
            for (int i = wunden.Count - 1; i >= 0; i--)
            {
                var (richtung, zeit) = wunden[i];
                zeit -= dt;
                if (zeit <= 0) { wunden.RemoveAt(i); continue; }
                wunden[i] = (richtung, zeit);
                hud.wunden.Add(new HudDaten.Wunde { winkel = Mathf.DeltaAngle(hud.blick, Mathf.Atan2(richtung.x, richtung.z) * Mathf.Rad2Deg), da = zeit });
            }
            if (einsatz.Kette != null && lauf != Lauf.Ende) FuelleZiele();
        }
        void FuelleWaffe()
        {
            var w = waffen.Aktiv;
            if (w == null) return;
            // Schüsse zählen: Das Magazin derselben Waffe wird leerer
            if (w.id == waffeAlt && waffen.Magazin < magazinAlt && ImEinsatz) einsatz.Zaehler.schuesse += magazinAlt - waffen.Magazin;
            waffeAlt = w.id;
            magazinAlt = waffen.Magazin;
            hud.waffe = w.kurz ?? w.name;
            hud.modus = waffen.Modus switch { "auto" => "Dauerfeuer", "burst" => "Feuerstoß", "semi" => "Einzelfeuer", "pump" => "Pumpe", "bolt" => "Repetierer", _ => "" };
            hud.magazin = waffen.Magazin;
            hud.magazinVoll = Mathf.Max(waffen.Magazin, Mathf.RoundToInt(Ausruestung.an.ContainsKey(w.id) ? Ausruestung.Wert(w.id, "mag") : w.mag));
            hud.reserve = waffen.Reserve;
            hud.granaten = waffen.Granaten;
            hud.zielen01 = waffen.Zielen01;
            hud.fadenkreuz = !kaempfer.Rennt && !kaempfer.Steigt && kaempfer.Lebt;
            // Streuung (Radiant) → Abstand im Bild
            hud.streuung = Mathf.Tan(waffen.Streuung) / Mathf.Tan(kamera.fieldOfView * .5f * Mathf.Deg2Rad) * Zeichner.H / 2;
        }
        void FuelleZiele()
        {
            hud.ziele.Clear();
            hud.uhr = hud.balken = -1;
            hud.uhrRuhig = false;
            foreach (var z in einsatz.Kette.ziele)
            {
                if (z.stand == Zielkette.Stand.Offen) continue;
                bool aktiv = z.stand == Zielkette.Stand.Aktiv;
                var zeile = new HudDaten.Zielzeile { text = z.werte.text, neben = z.werte.optional, fertig = z.stand == Zielkette.Stand.Geschafft, verpasst = !aktiv && z.stand != Zielkette.Stand.Geschafft };
                if (aktiv && z.werte.typ == "ausschalten" && z.max > 0) zeile.zahl = gewissen ? z.lebend <= 3 ? $"noch {z.lebend}" : null : $"{z.max - z.lebend} von {z.max}"; // Menschen zählt man nicht herunter
                hud.ziele.Add(zeile);
                if (!aktiv) continue;
                if (z.Uhr >= 0 && (hud.uhr < 0 || z.Uhr < hud.uhr)) { hud.uhr = z.Uhr; hud.uhrRuhig = z.werte.frist <= 0 && z.werte.dann != "erreichen"; }
                if (z.werte.typ == "benutzen" && z.t > 0) { hud.balken = z.Fortschritt; hud.balkenText = z.werte.text; }
                if (z.Draussen >= 0) { hud.balken = z.Draussen / z.werte.maxDraussen; hud.balkenText = $"Zurück in die Stellung, {Mathf.CeilToInt(z.Draussen)} s"; }
            }
            // höchstens vier Zeilen: Die ältesten erledigten fallen weg
            while (hud.ziele.Count > 4 && hud.ziele[0].fertig) hud.ziele.RemoveAt(0);
            var b = Benutzbar();
            hud.benutzen = b == null ? null : (b.marke ?? b.text) + " (halten)";
            if (gewissen) gewissen.Anzeige();
            hud.kompass.Clear();
            hud.marken.Clear();
            foreach (var m in einsatz.marken) hud.marken.Add(Marke(m));
        }
        HudDaten.Marke Marke(Einsatz.Marke m)
        {
            var o = m.Ort;
            var weg = o - kamera.transform.position;
            float richtung = Mathf.Atan2(weg.x, weg.z) * Mathf.Rad2Deg;
            hud.kompass.Add((richtung, m.gegner));
            var v = kamera.WorldToViewportPoint(o);
            float b = Zeichner.B, h = Zeichner.H;
            var r = new HudDaten.Marke { text = m.text, gegner = m.gegner, zielen01 = hud.zielen01, meter = new Vector2(weg.x, weg.z).magnitude, ort = new Vector2(v.x * b, (1 - v.y) * h) };
            r.rand = v.z < 0 || v.x < .03f || v.x > .97f || v.y < .06f || v.y > .92f;
            if (r.rand)
            {   // an den Rand schieben, in Blickrichtung zum Ziel
                float w = Mathf.DeltaAngle(hud.blick, richtung) * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Sin(w), -Mathf.Cos(w));
                if (v.z > 0) d = (r.ort - new Vector2(b / 2, h / 2)).normalized;
                float k = Mathf.Min((b / 2 - 90) / Mathf.Max(.01f, Mathf.Abs(d.x)), (h / 2 - 130) / Mathf.Max(.01f, Mathf.Abs(d.y)));
                r.ort = new Vector2(b / 2, h / 2) + d * k;
                r.winkel = Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg;
            }
            else r.blickNaehe = Mathf.Clamp01(1 - Vector2.Distance(r.ort, new Vector2(b / 2, h / 2)) / 260);
            return r;
        }

        // ---------- Zeichnen ----------
        /// Bilder ohne Anzeige (Fotopunkte)
        protected virtual bool OhneAnzeige => false;
        protected virtual void OnGUI()
        {
            if (OhneAnzeige || Menue == null) return;
            Zeichner.Beginne();
            if (Event.current.type == EventType.Repaint && (lauf == Lauf.Einsatz || lauf == Lauf.Ende && endeZeit > 0)) Hud.Zeichne(hud);
            if (lauf is Lauf.Menue or Lauf.Pause || lauf == Lauf.Ende && endeZeit <= 0) Menue.Zeichne();
            if (schwarz > 0) Zeichner.Flaeche(new Rect(0, 0, Zeichner.B, Zeichner.H), new Color(0, 0, 0, Mathf.Clamp01(schwarz * 1.4f)));
        }
    }
}
