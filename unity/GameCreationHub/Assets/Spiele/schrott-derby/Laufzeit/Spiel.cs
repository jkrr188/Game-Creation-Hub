using System;
using System.Collections.Generic;
using Basis.Hub;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Derby
{
    /// Ablauf: Menü → Gefecht → Ergebnis. Eingabe → feste 1/60-s-Schritte (Rechnung/Gefecht.cs) → Bild dazwischen gemittelt.
    /// Anzeigen in SpielAnzeige.cs, Startargumente in SpielProbe.cs
    public partial class Spiel : MonoBehaviour
    {
        enum Phase { Menue, Gefecht, Ende }

        [Tooltip("arena.json")] public TextAsset arenaDaten;
        public Camera kamera;
        [Tooltip("Vorlagen muscle, pickup, buggy, bosstruck (abgeschaltet)")] public WagenbildVertrag[] vorlagen = new WagenbildVertrag[0];
        public Funkenwerk funken;
        public Derbyklang klang;
        [Tooltip("Fässer und Kisten aus DerbyBild")] public Feldding[] feld = new Feldding[0];

        Arena arena;
        Regeln regeln = new Regeln();
        Gefecht G;
        Pruefer bot;
        Vorrat vorrat;
        readonly Sicht sicht = new Sicht();
        readonly Dictionary<Wagen, Bildwagen> bilder = new Dictionary<Wagen, Bildwagen>();
        readonly Dictionary<Ding, Transform> dinge = new Dictionary<Ding, Transform>();
        readonly Dictionary<int, Transform> raketen = new Dictionary<int, Transform>();
        readonly Dictionary<int, Transform> geschenke = new Dictionary<int, Transform>();
        readonly List<int> weg = new List<int>();

        Phase phase;
        Steuer ein;
        bool pause, regler, foto, aufrichten;
        int stufe = 1, best;
        float rest, lupe, stopp, uhr, zielWinkel, zielRuhe = 9, endeZeit, ruettel, schramm;
        bool rekord;

        static string Arg(string n)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, n);
            return i >= 0 ? i + 1 < a.Length ? a[i + 1] : "" : null;
        }
        static bool Pruefend => HubPruefung.Aktiv || Arg("-fotos") != null || Arg("-messen") != null || Arg("-probe") != null;
        string BestSchluessel => "schrottderby-best-" + stufe;
        string WelleSchluessel => "schrottderby-welle-" + stufe;

        void Awake()
        {
            arena = JsonUtility.FromJson<Arena>(arenaDaten.text);
            vorrat = new Vorrat(transform, vorlagen);
            stufe = Mathf.Clamp(PlayerPrefs.GetInt("schrottderby-stufe", 1), 0, 2);
            sicht.blick = Pruefend ? Blick.Verfolger : (Blick)Mathf.Clamp(PlayerPrefs.GetInt("schrottderby-kamera", 0), 0, 2);
            Regler();
            HubWerte.Geaendert += Regler;
            if (Pruefend) AudioListener.volume = 0;
        }
        /// Erst hier: Funken und Klang müssen ihr Awake hinter sich haben
        void Start()
        {
            if (Pruefend || Arg("-vorfuehren") != null) Los(true);
            else if (HubWeiter.Hole(out Verlauf da)) Fortsetzen(da);
            else Menue();
            if (!Pruefend) HubWeiter.Sichern = () => phase == Phase.Gefecht && bot == null && G.ich.lebt
                ? new Verlauf { stufe = stufe, welle = G.welle, punkte = wellePunkte, abschuesse = welleAbschuesse, raketen = G.ich.raketen, leben = G.ich.leben, ort = G.ich.f.Fuss, yaw = G.ich.f.Yaw } : null;
            Probelauf();
        }
        /// Gefecht nach dem Neuladen (F8): gleiche Stelle, die laufende Welle beginnt noch einmal
        [Serializable] class Verlauf { public int stufe, welle, punkte, abschuesse, raketen; public float leben, yaw; public Vector3 ort; }
        int wellePunkte, welleAbschuesse;
        void Fortsetzen(Verlauf a)
        {
            stufe = Mathf.Clamp(a.stufe, 0, 2);
            Los();
            G.Fortsetzen(a.welle, wellePunkte = a.punkte, welleAbschuesse = a.abschuesse);
            var ich = G.ich;
            ich.f.Setze(new Vector3(a.ort.x, G.F.Hoch(a.ort.x, a.ort.z, a.ort.y + .5f, out _), a.ort.z), a.yaw, 0);
            ich.leben = Mathf.Clamp(a.leben, ich.voll * .3f, ich.voll);
            ich.raketen = a.raketen;
            bilder[ich].Schritt();
            bilder[ich].Schritt(); // zweimal: auch das Bild davor steht dann schon hier
            sicht.Neu();
        }
        void OnDestroy()
        {
            HubWerte.Geaendert -= Regler;
            Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None;
        }
        void OnDisable() => Gamepad.current?.SetMotorSpeeds(0, 0);
        /// Fenster gewechselt: anhalten, sonst wird der stehende Wagen zerlegt
        void OnApplicationFocus(bool da)
        {
            if (!da && !pause && phase == Phase.Gefecht && bot == null && !Pruefend) { pause = true; knopf = 0; }
        }

        /// Werte aus werte.json (Regler im Hub). Namen und Zahlen wie tune im Browser-Original
        void Regler()
        {
            var art = Fahrwerte.Von(HubWerte.Text("auto.verhalten", "arcade"));
            float faktor(string verhalten, float normal) => verhalten == "arcade" ? 1 : normal;
            string v = HubWerte.Text("auto.verhalten", "arcade");
            var a = regeln.auto;
            a.masse = art.masse;
            a.federung = art.federung;
            a.lenktempo = art.lenktempo;
            a.motor = HubWerte.Zahl("auto.motor", 260) * 10;
            a.haftung = HubWerte.Zahl("auto.grip", 2.4f) * faktor(v, v == "drift" ? .68f : .9f);
            a.einschlag = HubWerte.Zahl("auto.lenkung", 31.5f) * Mathf.Deg2Rad;
            a.bremse = HubWerte.Zahl("auto.bremse", 40);
            regeln.mgSchaden = HubWerte.Zahl("waffen.mgSchaden", 7);
            regeln.mgPause = 1 / Mathf.Max(1, HubWerte.Zahl("waffen.mgRate", 11));
            regeln.raketeSchaden = HubWerte.Zahl("waffen.raketeSchaden", 70);
            regeln.raketeKreis = HubWerte.Zahl("waffen.raketeKreis", 7);
            regeln.raketen = HubWerte.Ganz("waffen.raketen", 10);
            regeln.ramm = HubWerte.Zahl("regeln.ramm", 100) / 100;
            regeln.bossAlle = Mathf.Max(1, HubWerte.Ganz("regeln.bossAlle", 4));
            regeln.zeitlupe = HubWerte.Zahl("bild.zeitlupe", 100) / 100;
            sicht.weite = HubWerte.Zahl("bild.abstand", 100) / 100;
            sicht.wackeln = HubWerte.Zahl("bild.wackeln", 100) / 100;
        }

        // ---------- Ablauf ----------
        void Menue()
        {
            Aufbauen(3);
            phase = Phase.Menue;
            bot = new Pruefer(G); // im Hintergrund fährt der Computer
            pause = false;
            Gamepad.current?.SetMotorSpeeds(0, 0);
        }
        void Los(bool mitBot = false)
        {
            Aufbauen(mitBot ? 7 : Environment.TickCount);
            phase = Phase.Gefecht;
            bot = mitBot ? new Pruefer(G) : null;
            pause = regler = false;
            best = PlayerPrefs.GetInt(BestSchluessel, 0);
            wellePunkte = welleAbschuesse = 0;
        }
        void Aufbauen(int seed)
        {
            foreach (var b in bilder.Values) if (b.bild) Destroy(b.bild.gameObject);
            bilder.Clear();
            foreach (var t in raketen.Values) Destroy(t.gameObject);
            foreach (var t in geschenke.Values) Destroy(t.gameObject);
            raketen.Clear();
            geschenke.Clear();
            funken.Aufraeumen();
            Abfallteil.Weg();
            regeln.stufe = Arg("-stufe") is { } s && int.TryParse(s, out int n) ? Mathf.Clamp(n, 0, 2) : stufe;
            G = new Gefecht(arena, regeln, seed);
            dinge.Clear();
            foreach (var d in G.dinge)
                foreach (var f in feld)
                    if (f && f.art == d.art && f.nummer == d.nummer) { dinge[d] = f.transform; break; }
            sicht.Neu();
            rest = lupe = stopp = endeZeit = 0;
            zielWinkel = 0;
            rekord = false;
            meldungen.Clear();
            zahlen.Clear();
            schaden = 0;
            aufrichten = false;
            Time.timeScale = 1;
            Bilder();
            Zeichne(1, 0);
        }

        // ---------- Eingabe ----------
        static bool Taste(Func<Keyboard, bool> g) => Keyboard.current is { } k && g(k);
        static bool Pad(Func<Gamepad, bool> g) => Gamepad.current is { } p && g(p);
        static float Achse(float v)
        {
            float x = Mathf.Clamp01((Mathf.Abs(v) - .12f) / .88f);
            return Mathf.Sign(v) * x * (.5f + .5f * x);
        }

        Steuer Eingabe(float dt)
        {
            var e = new Steuer();
            float schwenk = 0;
            if (Keyboard.current is { } k)
            {
                if (k.wKey.isPressed) e.gas += 1;
                if (k.sKey.isPressed) e.gas -= 1;
                if (k.dKey.isPressed) e.lenken += 1;
                if (k.aKey.isPressed) e.lenken -= 1;
                e.handbremse = k.spaceKey.isPressed;
                e.mg = k.leftShiftKey.isPressed;
                e.rakete = k.eKey.isPressed || k.upArrowKey.isPressed;
                e.nitro = k.qKey.isPressed || k.leftCtrlKey.isPressed;
                if (k.rightArrowKey.isPressed) schwenk += 1;
                if (k.leftArrowKey.isPressed) schwenk -= 1;
                if (k.downArrowKey.wasPressedThisFrame) { zielWinkel = 0; zielRuhe = 9; }
                if (k.rKey.wasPressedThisFrame) aufrichten = true;
            }
            if (Mouse.current is { } m)
            {
                e.mg |= m.leftButton.isPressed;
                e.rakete |= m.rightButton.isPressed;
                if (sicht.blick != Blick.Oben)
                {
                    float x = m.delta.ReadValue().x * .11f;
                    if (Mathf.Abs(x) > .01f) { zielWinkel += x; zielRuhe = 0; }
                }
                else
                {
                    // Von oben: Zielpunkt unter dem Mauszeiger
                    if (m.delta.ReadValue().sqrMagnitude > .5f) zielRuhe = 0;
                    var s = kamera.ScreenPointToRay(m.position.ReadValue());
                    if (zielRuhe < 6 && s.direction.y < -.01f)
                    {
                        var o = s.origin - s.direction * (s.origin.y / s.direction.y) - G.ich.f.p;
                        zielWinkel = Mathf.DeltaAngle(G.ich.f.Yaw, Mathf.Atan2(o.x, o.z) * Mathf.Rad2Deg);
                    }
                }
            }
            if (Gamepad.current is { } p)
            {
                float rt = p.rightTrigger.ReadValue(), lt = p.leftTrigger.ReadValue(), q = Achse(p.leftStick.ReadUnprocessedValue().x);
                if (rt > .04f || lt > .04f) e.gas = rt - lt;
                if (q != 0) e.lenken = q;
                e.handbremse |= p.buttonEast.isPressed;
                e.mg |= p.rightShoulder.isPressed;
                e.rakete |= p.leftShoulder.isPressed;
                e.nitro |= p.buttonSouth.isPressed;
                var r = p.rightStick.ReadUnprocessedValue();
                if (r.sqrMagnitude > .12f)
                {
                    zielWinkel = Mathf.MoveTowardsAngle(zielWinkel, Mathf.Atan2(r.x, r.y) * Mathf.Rad2Deg, 420 * dt);
                    zielRuhe = 0;
                }
                if (p.buttonWest.wasPressedThisFrame) aufrichten = true;
            }
            if (schwenk != 0) { zielWinkel += schwenk * 150 * dt; zielRuhe = 0; }
            // Kein Ziel mehr angesagt: Turm und Kamera drehen wieder nach vorn
            zielRuhe += dt;
            if (e.mg) zielRuhe = Mathf.Min(zielRuhe, 1);
            if (zielRuhe > 1.8f) zielWinkel = Mathf.MoveTowardsAngle(zielWinkel, 0, (40 + Mathf.Abs(zielWinkel) * 3) * dt);
            zielWinkel = Mathf.DeltaAngle(0, zielWinkel);
            e.ziel = Mathf.Abs(zielWinkel) > .5f;
            e.zielYaw = G.ich.f.Yaw + zielWinkel;
            return e;
        }

        void Update()
        {
            if (foto) return;
            float echt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            uhr += echt;
            vorrat.Fuelle();
            Bedienung();
            bool zeiger = phase != Phase.Gefecht || pause || regler || bot != null;
            Cursor.visible = zeiger;
            if (Stil.Schalter.Da) Stil.Schalter.Da.hinweisImMenue = phase != Phase.Gefecht; // unten rechts stehen im Gefecht Raketen und Tempo
            Cursor.lockState = zeiger ? CursorLockMode.None : sicht.blick == Blick.Oben ? CursorLockMode.Confined : CursorLockMode.Locked;
            klang.laut = pause ? 0 : phase == Phase.Menue ? .25f : 1;
            Zeitlauf(echt);
            float dt = Mathf.Min(Time.deltaTime, .1f);
            Toene();
            if (pause) { Gamepad.current?.SetMotorSpeeds(0, 0); return; }
            if (phase == Phase.Gefecht && bot == null) ein = Eingabe(echt);
            rest += dt;
            while (rest >= Gefecht.DT) { rest -= Gefecht.DT; Rechne(); }
            Zeichne(rest / Gefecht.DT, dt);
        }

        void Bedienung()
        {
            if (phase == Phase.Menue) { MenueTasten(); return; }
            if (bot != null && Arg("-vorfuehren") != null && Taste(k => k.anyKey.wasPressedThisFrame)) { Menue(); return; }
            if (phase == Phase.Ende)
            {
                if (endeZeit < 1.6f) return;
                if (Taste(k => k.enterKey.wasPressedThisFrame || k.nKey.wasPressedThisFrame) || Pad(p => p.buttonSouth.wasPressedThisFrame)) Los();
                else if (Taste(k => k.escapeKey.wasPressedThisFrame) || Pad(p => p.buttonEast.wasPressedThisFrame)) Menue();
                return;
            }
            if (Taste(k => k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) || Pad(p => p.startButton.wasPressedThisFrame)) { pause = !pause; knopf = 0; return; }
            if (pause)
            {
                Waehle(PAUSE.Length);
                if (Bestaetigt()) PauseTat(knopf);
                return;
            }
            if (Taste(k => k.cKey.wasPressedThisFrame) || Pad(p => p.buttonNorth.wasPressedThisFrame)) KameraWeiter();
        }
        void KameraWeiter()
        {
            sicht.blick = (Blick)(((int)sicht.blick + 1) % 3);
            sicht.Neu();
            zielWinkel = 0;
            PlayerPrefs.SetInt("schrottderby-kamera", (int)sicht.blick);
            Sag("Kamera: " + Sicht.NAMEN[(int)sicht.blick], .9f, HELL, 26);
        }

        /// Zeitlupe und kurzer Halt bei Volltreffern
        void Zeitlauf(float echt)
        {
            stopp = Mathf.Max(0, stopp - echt);
            lupe = Mathf.Max(0, lupe - echt);
            float soll = pause ? 0 : stopp > 0 ? .04f : lupe > 0 ? Mathf.Lerp(1, .28f, Mathf.Clamp01(lupe * 3)) : 1;
            Time.timeScale = soll;
        }
        void Lupe(float sek)
        {
            if (!Pruefend) lupe = Mathf.Max(lupe, sek * regeln.zeitlupe);
        }
        void Halt(float sek)
        {
            if (!Pruefend) stopp = Mathf.Max(stopp, sek * regeln.zeitlupe);
        }

        void Rechne()
        {
            if (bot != null) ein = bot.Denke();
            ein.aufrichten = aufrichten;
            aufrichten = false;
            G.Schritt(ein);
            foreach (var b in bilder.Values) b.Schritt();
            foreach (var e in G.neu) Melde(e);
            Bilder();
        }

        /// Neue Wagen bekommen ein Modell, verschwundene geben es ab
        void Bilder()
        {
            foreach (var w in G.wagen)
                if (!bilder.ContainsKey(w)) bilder[w] = new Bildwagen(w, vorrat.Hol(w.typ, w.nummer));
        }

        // ---------- Bild ----------
        void Zeichne(float t, float dt)
        {
            var ich = bilder[G.ich];
            foreach (var b in bilder.Values)
            {
                b.Zeige(t, dt, b.W.spieler && sicht.blick == Blick.Cockpit);
                if (b.W.versinkt <= 0) funken.Reifen(b.W, b.zeig, G.F.Hoch(b.zeig.ort.x, b.zeig.ort.z, b.zeig.ort.y + .5f, out _), dt);
            }
            foreach (var p in dinge)
            {
                var d = p.Key;
                if (p.Value.gameObject.activeSelf != d.da) p.Value.gameObject.SetActive(d.da);
                if (d.da) p.Value.SetPositionAndRotation(d.p, d.q);
            }
            Raketen(t);
            Geschenke();
            sicht.Zeige(kamera, ich.zeig, G.ich.f.v, ich.bild, phase == Phase.Menue ? uhr * 6 : zielWinkel, G.F, dt);
            if (phase == Phase.Ende) endeZeit += Time.unscaledDeltaTime;
            ruettel = Mathf.Max(0, ruettel - Time.unscaledDeltaTime * 3);
            if (Gamepad.current is { } g && bot == null) g.SetMotorSpeeds(Mathf.Clamp01(ruettel), ein.mg && phase == Phase.Gefecht ? .25f : Mathf.Clamp01(ruettel * .6f));
        }

        void Raketen(float t)
        {
            weg.Clear();
            weg.AddRange(raketen.Keys);
            foreach (var r in G.raketen)
            {
                weg.Remove(r.nummer);
                if (!raketen.TryGetValue(r.nummer, out var o))
                {
                    o = Instantiate(funken.rakete, transform).transform;
                    o.gameObject.SetActive(true);
                    Stil.Schalter.Melde(o.gameObject);
                    raketen[r.nummer] = o;
                }
                o.SetPositionAndRotation(r.p + r.r * (regeln.raketeTempo * Gefecht.DT * (t - 1)), Quaternion.LookRotation(r.r) * Quaternion.Euler(0, 0, r.zeit * 500));
                if (Time.deltaTime > 0) funken.Raketenrauch(o.position - r.r * .5f, r.r * regeln.raketeTempo);
            }
            foreach (int n in weg) { Destroy(raketen[n].gameObject); raketen.Remove(n); }
        }
        void Geschenke()
        {
            weg.Clear();
            weg.AddRange(geschenke.Keys);
            foreach (var g in G.geschenke)
            {
                weg.Remove(g.nummer);
                if (!geschenke.TryGetValue(g.nummer, out var o))
                {
                    o = Instantiate(g.leben ? funken.geschenkLeben : funken.geschenkRaketen, transform).transform;
                    o.gameObject.SetActive(true);
                    Stil.Schalter.Melde(o.gameObject);
                    geschenke[g.nummer] = o;
                }
                // Kurz vor dem Verschwinden blinken
                bool da = g.zeit < 15 || Mathf.Repeat(g.zeit * 4, 1) < .6f;
                float auf = Mathf.Clamp01(g.zeit * 3);
                o.localScale = Vector3.one * (da ? auf : .001f);
                o.SetPositionAndRotation(g.p + Vector3.up * (Mathf.Sin(g.zeit * 3) * .2f), Quaternion.Euler(0, g.zeit * 115, 0));
            }
            foreach (int n in weg) { Destroy(geschenke[n].gameObject); geschenke.Remove(n); }
        }

        void Toene()
        {
            var f = G.ich.f;
            if (klang.motor && klang.motor.Klang is { } k)
            {
                float v = Mathf.Abs(f.Tempo), durch = 0;
                for (int i = 0; i < 4; i++) durch = Mathf.Max(durch, f.schlupf[i]);
                // Vier Gänge nur für das Ohr
                float gang = Mathf.Repeat(v, 10.5f) / 10.5f, hoch = v > 31 ? 1 : gang;
                float dreh = 900 + Mathf.Abs(f.gas) * 500 + hoch * 3900 + v * 28 + f.nitro * 700;
                if (f.raederAmBoden == 0 && f.gas > 0) dreh = 6400;
                k.Drehzahl = dreh * Mathf.Lerp(.55f, 1, Time.timeScale);
                k.Gas = Mathf.Abs(f.gas);
                k.Nitro = f.nitro;
                k.Tempo = v;
                k.Schlupf = f.raederAmBoden > 0 ? durch : 0;
                k.Boden = f.raederAmBoden > 0;
                k.Innen = sicht.blick == Blick.Cockpit ? 1 : 0;
                k.Laut = klang.laut * .62f;
                k.An = G.ich.lebt;
            }
            klang.Motoren(G.wagen, kamera.transform.position);
        }

        // ---------- Was gerade passiert ist ----------
        void Melde(in Ereignis e)
        {
            bool ich = e.wagen != null && e.wagen.spieler, mitMir = ich || e.anderer != null && e.anderer.spieler;
            float nah = 1 / (1 + (e.ort - kamera.transform.position).magnitude * .05f);
            switch (e.was)
            {
                case Was.Schuss:
                {
                    var b = bilder.TryGetValue(e.wagen, out var w) && w.bild && w.bild.mg ? w.bild.mg.position : e.ort;
                    funken.Muendung(b, e.richt, ich);
                    funken.Leuchtspur(b, e.ort + e.richt * e.kraft);
                    klang.Spiele(ich ? "mg" : "mgfern", e.ort, ich ? .42f : .5f, 1, ich, ich ? .05f : .04f);
                    if (ich) { sicht.Beben(.045f); ruettel = Mathf.Max(ruettel, .2f); }
                    break;
                }
                case Was.Querschlaeger:
                    funken.Querschlaeger(e.ort, e.richt, e.kraft > 0);
                    klang.Spiele(e.kraft > 0 ? "einschlag" : "boden", e.ort, .35f, 1, false, .05f);
                    if (e.wagen != null && bilder.TryGetValue(e.wagen, out var z) && z.bild) z.bild.Blitz();
                    break;
                case Was.Rakete:
                    klang.Spiele("rakete", e.ort, .7f, 1, ich);
                    sicht.Beben(.3f);
                    break;
                case Was.Leer: klang.Spiele("leer", e.ort, .5f, 1, true, .3f); break;
                case Was.Explosion:
                    funken.Explosion(e.ort, e.kraft);
                    klang.Spiele("knall", e.ort, .95f, Mathf.Lerp(1.15f, .8f, e.kraft / 9), false, .04f);
                    sicht.Beben(Mathf.Clamp01(e.kraft * .16f * nah * 1.6f));
                    ruettel = Mathf.Max(ruettel, nah);
                    break;
                case Was.Ramm:
                {
                    funken.Krach(e.ort, e.richt, e.kraft);
                    klang.Spiele(e.kraft > 14 ? "krach" : "stoss", e.ort, Mathf.Clamp01(.25f + e.kraft / 22) * (mitMir ? 1 : .7f), 1, false, .05f);
                    if (!mitMir) break;
                    sicht.Stoss(e.richt * (ich ? 1 : -1), e.kraft);
                    ruettel = Mathf.Clamp01(e.kraft / 16);
                    break;
                }
                case Was.Aufprall:
                    if (e.kraft > 7) funken.Krach(e.ort, e.richt, e.kraft * .5f); else funken.Schramme(e.ort, e.wagen.f.v * .4f);
                    klang.Spiele(e.kraft > 9 ? "stoss" : "schepper", e.ort, Mathf.Clamp01(e.kraft / 20), 1, false, .12f);
                    if (ich) { sicht.Stoss(e.richt, e.kraft * .7f); ruettel = Mathf.Max(ruettel, e.kraft / 22); }
                    break;
                case Was.Landung:
                    klang.Spiele("stoss", e.ort, Mathf.Clamp01(e.kraft / 16) * .6f, .8f, false, .2f);
                    if (ich) sicht.Stoss(Vector3.down, e.kraft * .9f);
                    break;
                case Was.Beule:
                    if (bilder.TryGetValue(e.wagen, out var v) && v.bild) v.bild.Beule(e.ort, e.kraft);
                    break;
                case Was.Treffer:
                    if (e.text != null)
                    {
                        // Volltreffer des Spielers
                        Sag($"{e.text}  +{e.zahl}", 1, GELB, 46);
                        Halt(.05f);
                        Lupe(.35f);
                    }
                    else { schaden = Mathf.Min(1, schaden + e.kraft / 28); if (e.kraft > 3) sicht.Beben(.18f); }
                    break;
                case Was.Abschuss:
                    if (bilder.TryGetValue(e.wagen, out var a) && a.bild) a.bild.Wrack();
                    Zahl(e.ort, "+" + e.zahl + (G.combo > 1 ? "  ×" + G.combo : ""), e.wagen.boss ? ROT : GELB);
                    Zuschauer.Jubel(e.ort, e.wagen.boss ? 1 : .7f);
                    if (e.wagen.boss) { Sag("SCHROTTKÖNIG ZERLEGT!", 2.6f, GELB, 60); Lupe(1.4f); }
                    else { Halt(.04f); if (e.kraft > 0) Lupe(.28f); }
                    break;
                case Was.FassScharf: klang.Spiele("schepper", e.ort, .8f); break;
                case Was.KisteBruch:
                    funken.Holz(e.ort, e.richt);
                    klang.Spiele("holz", e.ort, .8f);
                    break;
                case Was.Geschenk:
                    klang.Spiele("geschenk", e.ort, .8f, 1, true);
                    Sag(e.text, .9f, GRUEN, 32);
                    break;
                case Was.Horn: klang.Spiele("horn", e.ort, 1); break;
                case Was.Welle:
                    wellePunkte = G.punkte;
                    welleAbschuesse = G.abschuesse;
                    klang.Spiele("gong", e.ort, .8f, 1, true);
                    Sag(e.text, 2.2f, e.text.Contains("KÖNIG") ? ROT : HELL, 60);
                    if (e.text.Contains("KÖNIG")) Sag("Vorn gepanzert. Das Heck ist weich, Raketen gehen immer.", 4, HELL, 26);
                    break;
                case Was.WelleGeschafft: Sag(e.text, 2.4f, GRUEN, 44); break;
                case Was.Kaputt:
                    if (bilder.TryGetValue(e.wagen, out var k)) { if (k.bild) Destroy(k.bild.gameObject); bilder.Remove(e.wagen); }
                    break;
                case Was.Spielende: Schluss(); break;
            }
        }

        void Schluss()
        {
            if (bilder[G.ich].bild) bilder[G.ich].bild.Wrack();
            if (phase == Phase.Menue) { nochmal = 5; return; }
            phase = Phase.Ende;
            endeZeit = 0;
            Lupe(2);
            if (bot != null) return;
            rekord = G.punkte > best;
            if (rekord) PlayerPrefs.SetInt(BestSchluessel, best = G.punkte);
            if (G.welle > PlayerPrefs.GetInt(WelleSchluessel, 0)) PlayerPrefs.SetInt(WelleSchluessel, G.welle);
            PlayerPrefs.Save();
        }
    }
}
