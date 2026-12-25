using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basis.Hub;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>
    /// Der Ablauf: Titel, Auftritt der Insel, Züge, Übergabe des Laptops mit Rückblick, Kampf, Ende.
    /// Die Regeln stehen in <see cref="Spielstand"/>, hier wird nur gefragt, gespielt und gezeigt.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class Spiel : MonoBehaviour
    {
        /// <summary>Alles, was zum Weiterspielen nötig ist. Wird nach jeder Tat gespeichert.</summary>
        [Serializable]
        sealed class Sicherung { public Spielstand stand; public Partie partie; }

        public static Spiel Da { get; private set; }

        public Spielstand Stand { get; private set; }
        public Tischkamera Blick { get; private set; }
        /// <summary>Läuft gerade ein Film (Bauen, Kampf, Übergabe)? Dann nimmt das Brett keine Klicks.</summary>
        public bool Beschaeftigt { get; private set; }

        Partie partie = new Partie();
        Oberflaeche ui;
        Brett brett;
        WetterBild wetter;
        DrachenBild drache;
        Kampfbild kampf;

        Tat? tat;
        int von = -1, menge = 1, zeiger = -1;
        readonly List<string> zurueck = new List<string>();
        string zugAnfang = "";
        List<Ereignis> zugFilm = new List<Ereignis>();
        Aktion? gleich;
        Coroutine ablauf;
        bool autopilot, imSpiel;
        readonly Zufall botZufall = new Zufall(77);

        float Tempo => Mathf.Max(0.2f, HubWerte.Zahl("tempo", 1f));
        static string Datei => Path.Combine(Application.persistentDataPath, InselProbe.Ordner != null ? "inselreiche-probe.json" : "inselreiche.json");
        static string ParteiDatei => Path.Combine(Application.persistentDataPath, InselProbe.Ordner != null ? "inselreiche-teams-probe.json" : "inselreiche-teams.json");

        // ---------- Start ----------

        void Awake() { Da = this; }

        void Start()
        {
            ui = Oberflaeche.Da; brett = Brett.Da; wetter = WetterBild.Da; drache = DrachenBild.Da; kampf = Kampfbild.Da;
            Camera k = Camera.main;
            Blick = k.GetComponent<Tischkamera>();
            if (Blick == null) Blick = k.gameObject.AddComponent<Tischkamera>();
            if (!HubPruefung.Aktiv && InselProbe.Ordner == null) { QualitySettings.vSyncCount = 1; }

            ui.NeuesSpiel += p => Beginne(p, (uint)(DateTime.Now.Ticks & 0x7fffffff));
            ui.Fortsetzen += SetzeFort;
            ui.ZumTitel += Titelbild;
            ui.Beenden += Application.Quit;
            ui.TatGewaehlt += Waehle;
            ui.Gewollt += Wolle;
            ui.Rueckgaengig += NimmZurueck;

            partie = Lies<Partie>(ParteiDatei) ?? new Partie();
            Klang.Musik(1);
            Titelbild();
            // Neuladen mit F8: Die Partie wird nach jeder Tat gesichert, es genügt zu wissen, dass eine lief
            if (HubWeiter.Hole(out Verlauf _)) SetzeFort();
            HubWeiter.Sichern = () => imSpiel && !autopilot && Stand != null && Stand.sieger < 0 && File.Exists(Datei) ? new Verlauf { lief = true } : null;

            if (InselProbe.Ordner != null) gameObject.AddComponent<InselProbe>();
            else if (Stil.Stilprobe.Aktiv) Autopilot();
            else if (HubPruefung.Aktiv)
            {
                if (HubPruefung.Begonnen) Autopilot(); else HubPruefung.Beginn += Autopilot;
            }
        }

        [Serializable] class Verlauf { public bool lief; }
        void OnDestroy() { HubPruefung.Beginn -= Autopilot; if (Da == this) Da = null; }

        void Autopilot() { autopilot = true; Beginne(new Partie { computer = true, rueckblick = false, drehung = 0 }, 5); }

        void Titelbild()
        {
            Halte();
            imSpiel = false;
            // Hinter dem Titel lebt schon eine Insel.
            Spielstand schau = Spielstand.Neu((uint)(DateTime.Now.Ticks & 0xffff) + 1, "", "", out _);
            Stand = null;
            brett.Baue(schau);
            NachBau(schau);
            wetter.Setze(Wetter.Sonne);
            drache.Zeige(2, -1);
            Blick.Setze(0, true);
            Blick.Kreise(3f);
            Blick.frei = false;
            Klang.Musik(1);
            ui.Titel(File.Exists(Datei), partie);
        }

        void NachBau(Spielstand s) { wetter.Waelder(s.felder.Where(f => f.land == Landschaft.Wald).Select(f => brett.Ort(f.nummer)).ToList()); }

        /// <summary>Alles anhalten, was gerade läuft.</summary>
        void Halte()
        {
            StopAllCoroutines();
            ablauf = null;
            gleich = null;
            Beschaeftigt = false;
            HebeAuf();
            if (kampf != null) kampf.Raeume();
            if (Blick != null) { Blick.Loese(); Blick.Kreise(0f); Blick.frei = true; }
            ui.Schliesse();
            Ansicht(false);
            ui.Rueckblick(null);
        }

        public void Beginne(Partie p, uint keim)
        {
            Halte();
            partie = p;
            Schreibe(ParteiDatei, partie);
            Stand = Spielstand.Neu(keim, Name(p.team[0], "Team Rot"), Name(p.team[1], "Team Blau"), out List<Ereignis> start, p.spieler0, p.spieler1);
            Stand.teams[1].computer = p.computer;
            if (autopilot) Stand.teams[0].computer = true;
            zugFilm.Clear();
            zurueck.Clear();
            imSpiel = true;
            ablauf = StartCoroutine(Rahmen(Auftakt(start)));
        }

        static string Name(string s, string sonst) => string.IsNullOrWhiteSpace(s) ? sonst : s.Trim();

        void SetzeFort()
        {
            Sicherung alt = Lies<Sicherung>(Datei);
            if (alt == null || alt.stand == null || alt.stand.felder.Count == 0) { ui.Hinweis("Der alte Spielstand ist nicht lesbar", true); Titelbild(); return; }
            Halte();
            partie = alt.partie ?? partie;
            Stand = alt.stand;
            zugFilm.Clear();
            zurueck.Clear();
            imSpiel = true;
            brett.Baue(Stand);
            NachBau(Stand);
            wetter.Setze(Stand.wetter);
            drache.Zeige(Stand.glut, Stand.drachenTeam);
            Blick.Setze(Betrachter, true);
            zugAnfang = JsonUtility.ToJson(Stand);
            ablauf = StartCoroutine(Rahmen(WiederDa()));
        }

        IEnumerator WiederDa()
        {
            if (!Stand.Dran.computer) yield return ui.Uebergabe(Stand.Dran.name, Stand.amZug, MausHat(Stand.amZug), 0);
            Ansicht(true);
            Frisch();
        }

        // ---------- Rahmen für Filme ----------

        /// <summary>Sperrt das Brett, solange etwas läuft. Danach kommt eine vorgemerkte Tat oder der Computer dran.</summary>
        IEnumerator Rahmen(IEnumerator was)
        {
            Beschaeftigt = true;
            HebeAuf();
            yield return was;
            Beschaeftigt = false;
            ablauf = null;
            if (Stand == null || Stand.sieger >= 0) yield break;
            Sichere();
            if (Stand.Dran.computer) { ablauf = StartCoroutine(Rahmen(Computerzug())); yield break; }
            if (gleich.HasValue) { Aktion a = gleich.Value; gleich = null; Wolle(a); }
        }

        IEnumerator Computerzug()
        {
            for (float t = 0f; t < 0.35f / Tempo; t += Time.deltaTime) yield return null;
            Aktion a = Regeln.Bot.Naechste(Stand, botZufall);
            yield return Fuehre(a);
        }

        // ---------- Partie ----------

        /// <summary>Team, das gerade auf den Bildschirm schaut. Gegen den Computer bleibt die Kamera beim Menschen.</summary>
        int Betrachter => partie.drehung == 0 && !partie.computer ? Stand.amZug : Stand.teams[Stand.amZug].computer ? 0 : Stand.amZug;

        string MausHat(int team)
        {
            string[] s = Stand.teams[team].spieler;
            if (s == null) return "";
            var da = s.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
            return da.Count == 0 ? "" : da[Math.Max(0, Stand.teams[team].zuege - 1) % da.Count];
        }

        IEnumerator Auftakt(List<Ereignis> start)
        {
            brett.Baue(Stand);
            NachBau(Stand);
            wetter.Setze(Wetter.Sonne);
            drache.Zeige(0, -1);
            Blick.Setze(Betrachter, false);
            Klang.Musik(1);
            if (!autopilot)
            {
                Blick.Blick(Vector3.zero, 14f, 36f);
                yield return brett.Entstehe();
                yield return drache.Auftritt();
                Blick.Loese();
                yield return ui.Uebergabe(Stand.Dran.name, Stand.amZug, MausHat(Stand.amZug), 0);
            }
            yield return ZugFilm(start);
        }

        /// <summary>Zugbeginn: Wetter zieht auf, die Ernte kommt.</summary>
        IEnumerator ZugFilm(List<Ereignis> ereignisse)
        {
            zugAnfang = JsonUtility.ToJson(Stand);
            zugFilm = new List<Ereignis>();
            zurueck.Clear();
            Blick.Loese();
            foreach (Ereignis e in ereignisse) yield return Zeige(e, Tempo, false);
            Ansicht(true);
            Frisch();
        }

        /// <summary>Führt eine Tat aus und spielt, was daraus folgt.</summary>
        IEnumerator Fuehre(Aktion a)
        {
            if (a.tat == Tat.ZugEnde) { yield return Wechsel(); yield break; }
            bool umkehrbar = a.tat != Tat.Angriff && a.tat != Tat.Handel;
            string vorher = umkehrbar ? JsonUtility.ToJson(Stand) : null;
            if (a.tat == Tat.Angriff) kampf.Abwehr(Stand.felder[a.nach].ritter, Stand.felder[a.nach].bau);
            List<Ereignis> film = Stand.Tue(a);
            if (film.Count == 0) { ui.Hinweis(Stand.Grund(a) ?? "Das geht gerade nicht", true); yield break; }
            if (umkehrbar) zurueck.Add(vorher); else zurueck.Clear();
            zugFilm.AddRange(film);
            Sichere();
            bool gross = a.tat == Tat.Angriff || a.tat == Tat.Blitz;
            if (gross) Ansicht(false); else Frisch();
            foreach (Ereignis e in film) yield return Zeige(e, Tempo * (Stand.Dran.computer ? 1.35f : 1f), false);
            Blick.Loese();
            if (Stand.sieger >= 0) { yield return Finale(); yield break; }
            Ansicht(true);
            Frisch();
            // Nicht gleich geschafft: Die Kampfkarte fragt, ob die Übrigen nachsetzen.
            if (a.tat == Tat.Angriff && !Stand.Dran.computer && Stand.Erlaubt(Aktion.Greife(a.feld, a.nach, 1))) ui.Kampfkarte(Stand, a.feld, a.nach);
        }

        IEnumerator Wechsel()
        {
            Spielstand s = Stand;
            int alt = s.amZug;
            bool altComputer = s.Dran.computer;
            zurueck.Clear();
            List<Ereignis> film = s.Tue(Aktion.Beende());
            int schnitt = film.FindIndex(e => e.was == Was.ZugStart);
            List<Ereignis> hier = schnitt < 0 ? film : film.GetRange(0, schnitt), dann = schnitt < 0 ? new List<Ereignis>() : film.GetRange(schnitt, film.Count - schnitt);
            zugFilm.AddRange(hier);
            Sichere();
            ui.Schliesse();
            Ansicht(false);
            Klang.Spiel(Ton.ZugEnde);
            foreach (Ereignis e in hier) yield return Zeige(e, Tempo, false);
            Blick.Loese();
            if (s.sieger >= 0) { yield return Finale(); yield break; }

            if (!altComputer && !s.Dran.computer)
            {
                List<Ereignis> rueck = zugFilm.Where(Sehenswert).ToList();
                bool zeigen = partie.rueckblick && partie.drehung != 0 && rueck.Count > 0;
                IEnumerator karte = ui.Uebergabe(s.Dran.name, s.amZug, MausHat(s.amZug), partie.drehung);
                // Hinter dem Vollbild: Kamera auf die andere Seite, Brett zurück auf den Anfang des letzten Zugs.
                float t = 0f;
                bool umgestellt = false;
                while (karte.MoveNext())
                {
                    t += Time.deltaTime;
                    if (!umgestellt && t > 0.7f)
                    {
                        umgestellt = true;
                        Blick.Setze(s.amZug, false, true);
                        Blick.enabled = false;
                        if (zeigen) Stelle(JsonUtility.FromJson<Spielstand>(zugAnfang)); else Stelle(s);
                    }
                    object warte = karte.Current;
                    if (warte is IEnumerator unter) yield return StartCoroutine(MitZeit(unter, dt => t += dt)); else yield return warte;
                }
                if (!umgestellt) { Blick.Setze(s.amZug, false, true); if (zeigen) Stelle(JsonUtility.FromJson<Spielstand>(zugAnfang)); else Stelle(s); }
                Blick.enabled = true;
                for (float w = 0f; w < 1.3f; w += Time.deltaTime) yield return null;
                if (zeigen) yield return Rueckblick(rueck, s.teams[alt].name);
                Stelle(s, false);
            }
            else Stelle(s, false);
            yield return ZugFilm(dann);
        }

        static IEnumerator MitZeit(IEnumerator was, Action<float> melde) { while (was.MoveNext()) { melde(Time.deltaTime); yield return was.Current; } }

        static bool Sehenswert(Ereignis e)
        {
            switch (e.was)
            {
                case Was.ZugStart: case Was.WetterWechsel: case Was.Ernte: case Was.GlutSteigt: case Was.ZugEnde: case Was.SpielStart: case Was.Sieg: return false;
                default: return true;
            }
        }

        /// <summary>Kurzer Film vom Zug der anderen. Leertaste oder Esc bricht ab.</summary>
        IEnumerator Rueckblick(List<Ereignis> film, string name)
        {
            ui.RueckblickAbgebrochen = false;
            ui.Rueckblick("Das hat " + name + " gemacht");
            for (float w = 0f; w < 0.6f && !ui.RueckblickAbgebrochen; w += Time.deltaTime) yield return null;
            // Je mehr passiert ist, desto schneller; der Film bleibt etwa unter 20 Sekunden.
            float tempo = Mathf.Clamp(film.Count * 0.22f, 1.7f, 3.4f);
            foreach (Ereignis e in film)
            {
                if (ui.RueckblickAbgebrochen) break;
                if (e.text.Length > 0) ui.Rueckblick(e.text);
                Coroutine c = StartCoroutine(Zeige(e, tempo, true));
                filmLaeuft = true;
                float lang = 0f;
                while (filmLaeuft && !ui.RueckblickAbgebrochen) { lang += Time.deltaTime; yield return null; }
                if (filmLaeuft) { StopCoroutine(c); filmLaeuft = false; kampf.Raeume(); }
                // Sätze ohne Bild (Markt, Handel) kurz stehen lassen.
                for (; lang < 0.9f && !ui.RueckblickAbgebrochen; lang += Time.deltaTime) yield return null;
            }
            ui.Rueckblick(null);
            Blick.Loese();
        }

        bool filmLaeuft;

        void Stelle(Spielstand s, bool mitWetter = true)
        {
            brett.Zeige(s);
            drache.Zeige(s.glut, s.drachenTeam);
            if (mitWetter) wetter.Setze(s.wetter);
        }

        // ---------- Ereignisse zeigen ----------

        IEnumerator Zeige(Ereignis e, float tempo, bool rueck)
        {
            Vector3 ort = e.feld >= 0 ? brett.Ort(e.feld) : Vector3.zero;
            switch (e.was)
            {
                case Was.WetterWechsel:
                    StartCoroutine(brett.Spiele(e, tempo));
                    StartCoroutine(ui.Banner(Worte.Name(e.wetter), Worte.Wirkung(e.wetter), Mass.Holo, tempo));
                    yield return wetter.Spiele(e, tempo);
                    break;
                case Was.WetterGerufen:
                    yield return wetter.Spiele(e, tempo);
                    break;
                case Was.Kampf:
                case Was.DrachenKampf:
                case Was.BlitzSchlag:
                    yield return Schlacht(e, tempo, rueck);
                    break;
                case Was.DracheErwacht:
                    StartCoroutine(ui.Banner("Der Drache erwacht", e.text, new Color(1f, 0.45f, 0.15f), tempo * 0.7f));
                    Blick.Stoss(0.22f);
                    Klang.Musik(2);
                    yield return MitDrache(e, tempo);
                    break;
                case Was.FeldVerbrannt:
                    yield return MitDrache(e, tempo);
                    Blick.Blick(ort * 0.85f + Vector3.up * 0.3f, 7.5f, 34f);
                    Blick.Stoss(0.15f);
                    yield return brett.Spiele(e, tempo);
                    Klang.Musik(1);
                    break;
                case Was.DracheGezaehmt:
                    StartCoroutine(ui.Banner("Drache gezähmt", e.text, Mass.TeamLicht[e.team], tempo * 0.7f));
                    StartCoroutine(brett.Spiele(e, tempo));
                    yield return MitDrache(e, tempo);
                    break;
                case Was.GlutSteigt:
                    StartCoroutine(drache.Spiele(e, tempo));
                    break;
                case Was.HornGeblasen:
                    yield return drache.Spiele(e, tempo);
                    break;
                case Was.AuftragErfuellt:
                    Klang.Spiel(Ton.Auftrag);
                    yield return ui.Banner("Auftrag erfüllt: " + Worte.Name(e.auftrag), Stand.teams[e.team].name + " bekommt " + Zahlen.RuhmAuftrag + " Ruhm", Mass.TeamLicht[e.team], tempo);
                    break;
                case Was.GroesstesReich:
                    Klang.Spiel(Ton.Auftrag, 0.8f);
                    StartCoroutine(brett.Spiele(e, tempo));
                    yield return ui.Banner("Größtes Reich", Stand.teams[e.team].name + " bekommt " + Zahlen.RuhmReich + " Ruhm", Mass.TeamLicht[e.team], tempo);
                    break;
                default:
                    if (rueck && e.feld >= 0) Blick.Blick(ort * 0.75f, 11f, 44f);
                    yield return brett.Spiele(e, tempo);
                    break;
            }
            filmLaeuft = false;
        }

        /// <summary>Spielt ein Drachen-Ereignis ab, die Kamera folgt ihm dabei.</summary>
        IEnumerator MitDrache(Ereignis e, float tempo)
        {
            bool laeuft = true;
            StartCoroutine(Danach(drache.Spiele(e, tempo), () => laeuft = false));
            while (laeuft) { Blick.Blick(drache.BlickOrt, drache.BlickWeit, drache.BlickNeigung); yield return null; }
        }

        IEnumerator Schlacht(Ereignis e, float tempo, bool rueck)
        {
            Klang.Musik(2);
            Func<IEnumerator> warte = null;
            if (!rueck && !autopilot && e.was == Was.Kampf)
            {
                int gegner = 1 - e.team;
                if (!Stand.teams[gegner].computer) warte = () => ui.Abwehrruf(Stand.teams[gegner].name, gegner, e.wuerfelAbwehr.Length);
            }
            bool laeuft = true;
            StartCoroutine(Danach(kampf.Spiele(e, Blick.Team, tempo, warte), () => laeuft = false));
            yield return null;
            while (laeuft)
            {
                Blick.klar = kampf.Laeuft;
                if (kampf.Laeuft) Blick.Blick(kampf.Blickpunkt, kampf.BlickAbstand, kampf.BlickNeigung);
                yield return null;
            }
            Blick.klar = false;
            Blick.Blick(brett.Ort(e.feld) * 0.8f, 11f, 44f);
            yield return brett.Spiele(e, tempo);
            if (!e.gewonnen) Klang.Musik(1); else StartCoroutine(Spaeter(4f, () => Klang.Musik(1)));
            if (e.was == Was.DrachenKampf && !e.gewonnen) drache.Zeige(Stand.glut, Stand.drachenTeam);
        }

        static IEnumerator Danach(IEnumerator was, Action dann) { yield return was; dann(); }
        static IEnumerator Spaeter(float sek, Action dann) { yield return new WaitForSeconds(sek); dann(); }

        IEnumerator Finale()
        {
            ui.Schliesse();
            Ansicht(false);
            Klang.Musik(1);
            Klang.Spiel(Ton.Sieg);
            Team t = Stand.teams[Stand.sieger];
            StartCoroutine(ui.Banner(t.name + " gewinnt!", Stand.Ruhm(Stand.sieger) + " Ruhm nach " + Stand.runde + " Runden", Mass.TeamLicht[Stand.sieger], 0.45f));
            Blick.Loese();
            Blick.frei = false;
            Blick.Kreise(8f);
            List<Feld> ihre = Stand.felder.Where(f => f.besitzer == Stand.sieger).ToList();
            for (int i = 0; i < 16; i++)
            {
                Vector3 o = brett.Ort(ihre[(i * 5) % ihre.Count].nummer) + Vector3.up * (1.6f + (i % 3) * 0.7f);
                Effekt.Funken(o, i % 2 == 0 ? Mass.TeamLicht[Stand.sieger] : new Color(1f, 0.8f, 0.4f), 60, 2.4f, 1.4f);
                yield return new WaitForSeconds(0.24f);
            }
            try { File.Delete(Datei); } catch (Exception) { }
            ui.Ende(Stand);
        }

        // ---------- Wünsche aus den Anzeigen ----------

        void Wolle(Aktion a)
        {
            if (!imSpiel || Stand == null || Stand.sieger >= 0 || Stand.Dran.computer) return;
            // Während eines kurzen Films gedrückt: danach ausführen.
            if (Beschaeftigt) { gleich = a; return; }
            string grund = Stand.Grund(a);
            if (grund != null) { ui.Hinweis(grund, true); Klang.Spiel(Ton.Fehler); return; }
            ablauf = StartCoroutine(Rahmen(Fuehre(a)));
        }

        void Waehle(Tat? t)
        {
            HebeAuf(false);
            if (t == null || !imSpiel || Stand == null || Beschaeftigt || Stand.Dran.computer) { if (t != null) ui.Auswahl(null); return; }
            von = -1;
            menge = 1;
            if (t == Tat.Ziehen || t == Tat.Angriff) { von = ui.MenueFeld; menge = Mathf.Max(1, ui.MenueAnzahl); }
            List<int> ziele = Stand.Ziele(t.Value, von, menge);
            // Mehr Ritter, als irgendwo hinpassen: dann eben weniger.
            while (ziele.Count == 0 && t == Tat.Ziehen && menge > 1) ziele = Stand.Ziele(t.Value, von, --menge);
            if (ziele.Count == 0)
            {
                ui.Hinweis(WarumNirgends(t.Value), true);
                Klang.Spiel(Ton.Fehler);
                ui.Auswahl(null);
                return;
            }
            tat = t;
            brett.Markiere(ziele, t == Tat.Blitz || t == Tat.Angriff ? new Color(1f, 0.42f, 0.25f) : Mass.Holo);
        }

        string WarumNirgends(Tat t)
        {
            int[] k = Zahlen.Kosten(t);
            if (!Stand.Bezahlbar(Stand.amZug, k)) return "Dafür fehlen euch Waren";
            switch (t)
            {
                case Tat.Erschliessen: return "Neben eurem Reich ist kein freies Land mehr";
                case Tat.Dorf: return "Alle eure Felder sind schon bebaut oder verbrannt";
                case Tat.Burg: return "Ihr braucht zuerst ein Dorf";
                case Tat.Hafen: return "Ihr habt kein freies Küstenfeld";
                case Tat.Wunder: return "Das Wunder braucht eine Burg";
                case Tat.Ritter: return "Kein Dorf hat noch Platz für Ritter";
                case Tat.Blitz: return "Das andere Team hat keine Ritter auf dem Brett";
                default: return "Das geht gerade nirgends";
            }
        }

        void HebeAuf(bool auchLeiste = true)
        {
            tat = null;
            von = -1;
            zeiger = -1;
            if (brett != null) { brett.Markiere(new int[0], Mass.Holo); brett.Vorschau(Tat.Dorf, -1, 0); brett.Pfeil(-1, -1, Mass.Holo); brett.Zeiger(-1); }
            if (ui == null) return;
            ui.Feldkarte(Stand, -1, Vector2.zero);
            if (auchLeiste) ui.Auswahl(null);
        }

        void NimmZurueck()
        {
            if (Beschaeftigt || zurueck.Count == 0) return;
            HebeAuf();
            string alt = zurueck[zurueck.Count - 1];
            zurueck.RemoveAt(zurueck.Count - 1);
            int vorher = Stand.chronik.Count;
            Stand = JsonUtility.FromJson<Spielstand>(alt);
            int weg = Mathf.Min(zugFilm.Count, vorher - Stand.chronik.Count);
            zugFilm.RemoveRange(zugFilm.Count - weg, weg);
            Stelle(Stand);
            Klang.Spiel(Ton.HoloZu);
            ui.Schliesse();
            Frisch();
            Sichere();
        }

        void Frisch() { ui.Aktualisiere(Stand, zurueck.Count > 0 && !Stand.Dran.computer); }

        // ---------- Maus auf dem Brett ----------

        void Update()
        {
            // Die Fotos der Hub-Prüfung zeigen nur die Szene.
            if (HubPruefung.Aktiv && imSpiel && GameObject.Find("Hub Foto") != null) { Halte(); imSpiel = false; }
            if (!imSpiel || Stand == null || Blick == null) return;
            bool drauf = ui.MausDrauf;
            if (!drauf && !ui.Gesperrt) Blick.Zoome(Input.mouseScrollDelta.y);
            if (Input.GetKeyDown(KeyCode.K) && !ui.Gesperrt) Blick.vonOben = !Blick.vonOben;
            if (Beschaeftigt || Stand.Dran.computer || ui.Gesperrt) { if (zeiger >= 0) { zeiger = -1; brett.Zeiger(-1); ui.Feldkarte(Stand, -1, Vector2.zero); } return; }

            if (Blick.RechtsKlick && !drauf) { HebeAuf(); ui.Feldmenue(Stand, -1, Vector2.zero); }
            int f = drauf || InselProbe.Ordner != null || Input.GetMouseButton(1) ? -1 : brett.FeldUnter(Blick.Kamera.ScreenPointToRay(Input.mousePosition));
            if (f >= 0 && !Stand.felder[f].Fest) f = -1;
            if (f != zeiger)
            {
                zeiger = f;
                brett.Zeiger(f);
                Vorschau(f);
            }
            ui.Feldkarte(Stand, f, Input.mousePosition);
            if (!Input.GetMouseButtonDown(0) || drauf) return;
            if (f < 0) { ui.Feldmenue(Stand, -1, Vector2.zero); return; }
            if (tat == null) { ui.Feldmenue(Stand, f, Input.mousePosition); return; }
            Aktion a = tat == Tat.Ziehen ? Aktion.Ziehe(von, f, menge) : tat == Tat.Angriff ? Aktion.Greife(von, f, menge) : Aktion.Baue(tat.Value, f);
            string grund = Stand.Grund(a);
            if (grund != null) { ui.Hinweis(grund, true); Klang.Spiel(Ton.Fehler); return; }
            HebeAuf();
            Wolle(a);
        }

        /// <summary>Marken erst nach der Kamerafahrt setzen, sonst zittern sie.</summary>
        void LateUpdate()
        {
            if (ui == null || Blick == null) return;
            ui.Feldmarken(imSpiel && marken ? Stand : null, Blick.Kamera);
        }

        bool marken;
        void Ansicht(bool an) { marken = an; ui.Spielansicht(an); }

        void Vorschau(int f)
        {
            if (tat == null) return;
            if (tat == Tat.Ziehen || tat == Tat.Angriff)
            {
                bool geht = f >= 0 && Stand.Erlaubt(tat == Tat.Ziehen ? Aktion.Ziehe(von, f, menge) : Aktion.Greife(von, f, menge));
                brett.Pfeil(geht ? von : -1, geht ? f : -1, Mass.TeamLicht[Stand.amZug]);
                return;
            }
            bool ok = f >= 0 && tat != Tat.Blitz && Stand.Erlaubt(Aktion.Baue(tat.Value, f));
            brett.Vorschau(tat.Value, ok ? f : -1, Stand.amZug);
        }

        // ---------- Speichern ----------

        void Sichere() { if (!autopilot && Stand != null && Stand.sieger < 0) Schreibe(Datei, new Sicherung { stand = Stand, partie = partie }); }

        static void Schreibe(string datei, object was)
        {
            if (HubPruefung.Aktiv) return;
            try
            {
                string neu = datei + ".neu";
                File.WriteAllText(neu, JsonUtility.ToJson(was));
                if (File.Exists(datei)) File.Delete(datei);
                File.Move(neu, datei);
            }
            catch (Exception e) { Debug.LogWarning("Inselreiche: Speichern ging nicht: " + e.Message); }
        }

        static T Lies<T>(string datei) where T : class
        {
            try { return File.Exists(datei) ? JsonUtility.FromJson<T>(File.ReadAllText(datei)) : null; }
            catch (Exception) { return null; }
        }

        // ---------- Für die Bilderprobe ----------

        public void ProbeStand(Spielstand s)
        {
            Halte();
            Stand = s;
            imSpiel = true;
            brett.Baue(s);
            NachBau(s);
            Stelle(s);
            Blick.Setze(s.amZug, true);
            Ansicht(true);
            Frisch();
        }

        public void ProbeAnsicht(bool an) { Ansicht(an); }
        public void ProbeTat(Aktion a) { ui.Schliesse(); Wolle(a); }
        public bool ProbeZurueck() { if (zurueck.Count == 0) return false; NimmZurueck(); return true; }
        public void ProbeFort() { SetzeFort(); }
        public IEnumerator ProbeZeige(Ereignis e) { yield return Zeige(e, 1f, false); }
    }
}
