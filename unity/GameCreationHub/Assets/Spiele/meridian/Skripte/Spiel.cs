using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basis.Hub;
using Spiele.Meridian.Regeln;
using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>
    /// Der Ablauf: Titel, Geheimrunde, Züge, Übergabe des Laptops, Computergegner, Speichern, Siegerseite, Zeitraffer.
    /// Die Regeln stehen in <see cref="Spielstand"/>, hier wird nur gefragt, gespielt und gezeigt. Wie Ereignisse aussehen, steht in SpielFilm.cs.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed partial class Spiel : MonoBehaviour
    {
        /// <summary>Alles, was zum Weiterspielen nötig ist. Wird nach jeder Tat gespeichert.</summary>
        [Serializable]
        sealed class Sicherung { public Spielstand stand; public Partie partie; }

        public static Spiel Da { get; private set; }

        public Spielstand Stand { get; private set; }
        public Weltkamera Blick { get; private set; }
        /// <summary>Läuft gerade ein Film oder rechnet der Computer? Dann nimmt die Erde keine Klicks.</summary>
        public bool Beschaeftigt { get; private set; }

        Partie partie = new Partie();
        Oberflaeche ui;
        Erde erde;
        Armeen armeen;
        Schlacht schlacht;

        // Auswahl
        int von = -1, nach = -1, zeiger = -1;
        Karte? kartenWahl;
        bool bunkerWahl;

        readonly List<string> zurueck = new List<string>();
        Aktion gleich;
        bool autopilot, imSpiel, marken;
        /// <summary>Was die Marken gerade zeigen. Während eines Kampfs der Stand davor, sonst verrieten sie den Ausgang.</summary>
        Spielstand gezeigt;
        readonly Zufall botZufall = new Zufall(77);

        static string Datei => Path.Combine(Application.persistentDataPath, MeridianProbe.Ordner != null ? "meridian" + MeridianProbe.Anhang + ".json" : "meridian.json");
        static string ParteiDatei => Path.Combine(Application.persistentDataPath, MeridianProbe.Ordner != null ? "meridian-partie" + MeridianProbe.Anhang + ".json" : "meridian-partie.json");

        /// <summary>Tempo der Filme. Gehaltene Leertaste spult Computerzüge vor.</summary>
        float Tempo
        {
            get
            {
                float t = Mathf.Max(0.2f, HubWerte.Zahl("tempo", 1f));
                if (Stand != null && Stand.Dran.Computer) t *= Input.GetKey(KeyCode.Space) ? 4f : 1.35f;
                return t;
            }
        }

        int Menschen => Stand == null ? 0 : Stand.spieler.Count(p => !p.Computer && !(p.raus && p.aufstandVerbraucht));

        // ---------- Start ----------

        void Awake() { Da = this; }

        void Start()
        {
            ui = Oberflaeche.Da; erde = Erde.Da; armeen = Armeen.Da; schlacht = Schlacht.Da;
            Camera k = Camera.main;
            Blick = k.GetComponent<Weltkamera>();
            if (Blick == null) Blick = k.gameObject.AddComponent<Weltkamera>();
            if (!HubPruefung.Aktiv && MeridianProbe.Ordner == null) QualitySettings.vSyncCount = 1;

            ui.NeuesSpiel += p => Beginne(p, (uint)(DateTime.Now.Ticks & 0x7fffffff));
            ui.Fortsetzen += SetzeFort;
            ui.ZumTitel += Titelbild;
            ui.Beenden += Application.Quit;
            ui.Gewollt += Wolle;
            ui.Rueckgaengig += NimmZurueck;
            ui.KarteUmschalten += Umschalten;
            ui.ZeitrafferGewuenscht += () => { if (Stand != null && Stand.sieger >= 0) StartCoroutine(Zeitraffer()); };
            ui.KarteGewaehlt += k2 => { kartenWahl = k2; if (k2 != null) { bunkerWahl = false; von = nach = -1; } MaleAuswahl(); };
            ui.BunkerModus += an => { bunkerWahl = an; MaleAuswahl(); };
            ui.ZeigeGebiet += g => { if (g >= 0 && !Beschaeftigt) { Blick.Zeige(erde.Platz(g, 0)); erde.Blitz(g, Mass.Gold); } };
            ui.Abgebrochen += () => { nach = -1; MaleAuswahl(); };

            partie = Lies<Partie>(ParteiDatei) ?? new Partie();
            erde.Bereit();
            Blick.NachBild += LegeMarken;
            Stil.Schalter.Gewechselt += MeldeStil;
            Klang.Musik(1);
            Titelbild();
            // Neuladen mit F8: Die Partie wird nach jeder Tat gesichert, es genügt zu wissen, dass eine lief
            if (HubWeiter.Hole(out Verlauf _)) SetzeFort();
            HubWeiter.Sichern = () => imSpiel && !autopilot && Stand != null && Stand.sieger < 0 && File.Exists(Datei) ? new Verlauf { lief = true } : null;

            if (MeridianProbe.Ordner != null) gameObject.AddComponent<MeridianProbe>();
            else if (Stil.Stilprobe.Aktiv) Autopilot();
            else if (HubPruefung.Aktiv)
            {
                if (HubPruefung.Begonnen) Autopilot(); else HubPruefung.Beginn += Autopilot;
            }
        }

        [Serializable] sealed class Verlauf { public bool lief; }
        void MeldeStil(string stil) { if (imSpiel) ui.Hinweis("Stil: " + Stil.Schalter.Name(stil), false); }

        void OnDestroy() { HubPruefung.Beginn -= Autopilot; Stil.Schalter.Gewechselt -= MeldeStil; if (Da == this) Da = null; }

        void Autopilot() { autopilot = true; Beginne(new Partie { wer = new[] { 2, 2, 2, 2 } }, 5); }

        /// <summary>Hinter dem Titel dreht sich eine Welt, um die schon gekämpft wurde.</summary>
        void Titelbild()
        {
            Halte();
            imSpiel = false;
            Stand = null;
            Spielstand schau = Schauwelt((uint)(DateTime.Now.Ticks & 0xffff) + 1, 22);
            erde.Zeige(schau, true);
            armeen.Stelle(schau);
            Blick.Setze(new Vector2(12f, 18f), false);
            Blick.Kreise(5f);
            Blick.frei = false;
            Klang.Musik(1);
            ui.Titel(File.Exists(Datei), partie);
        }

        /// <summary>Partie, die der Computer so viele Züge weit gespielt hat.</summary>
        public static Spielstand Schauwelt(uint keim, int zuege, int spieler = 4)
        {
            Spielstand s = Spielstand.Neu(keim, new string[spieler], Enumerable.Repeat(2, spieler).ToArray(), false, 0, true, true, out _);
            var z = new Zufall(keim + 3);
            int fertig = 0;
            for (int i = 0; i < 6000 && fertig < zuege && s.sieger < 0; i++)
            {
                int wer = s.amZug;
                s.Tue(Regeln.Bot.Naechste(s, z));
                if (s.amZug != wer) fertig++;
            }
            return s;
        }

        /// <summary>Alles anhalten, was gerade läuft.</summary>
        void Halte()
        {
            StopAllCoroutines();
            gleich = null;
            Beschaeftigt = false;
            gezeigt = null;
            von = nach = zeiger = -1; kartenWahl = null; bunkerWahl = false;
            MaleAuswahl();
            schlacht.Raeume();
            Effekt.Raeume();
            Time.timeScale = 1f;
            if (Blick != null) { Blick.Loese(); Blick.Kreise(0f); Blick.frei = true; }
            ui.Schliesse();
            ui.Zeitraffer(null, 0f);
            erde.sonneWie = null;
            Ansicht(false);
        }

        public void Beginne(Partie p, uint keim)
        {
            Halte();
            partie = p;
            Schreibe(ParteiDatei, partie);
            Stand = Spielstand.Neu(keim, p.name, p.wer, p.teams, p.sterne, p.weltlage, p.geheim, out List<Ereignis> start);
            zurueck.Clear();
            imSpiel = true;
            StartCoroutine(Rahmen(Auftakt(start)));
        }

        void SetzeFort()
        {
            Sicherung alt = Lies<Sicherung>(Datei);
            if (alt == null || alt.stand == null || alt.stand.gebiete.Count != Welt.Zahl) { ui.Hinweis("Der alte Spielstand ist nicht lesbar", true); Titelbild(); return; }
            Halte();
            partie = alt.partie ?? partie;
            Stand = alt.stand;
            zurueck.Clear();
            imSpiel = true;
            erde.Zeige(Stand, true);
            armeen.Stelle(Stand);
            Blick.Setze(Heimat(Stand.amZug), false);
            StartCoroutine(Rahmen(WiederDa()));
        }

        IEnumerator WiederDa()
        {
            if (partie.geheim) yield return ui.Geheimrunde(Stand);
            if (!Stand.Dran.Computer && Menschen > 1) yield return ui.Uebergabe(Stand);
            Ansicht(true);
            Frisch();
        }

        Vector2 Heimat(int spieler)
        {
            int h = Stand.spieler[spieler].hauptstadt;
            if (h < 0 || Stand.gebiete[h].besitzer != spieler) { int g = Stand.Eigene(spieler).DefaultIfEmpty(-1).First(); if (g >= 0) h = g; }
            Vector2 p = erde.Platz(Mathf.Max(0, h), 0);
            return new Vector2(p.x, Mathf.Clamp(p.y * 0.8f, -50f, 50f));
        }

        // ---------- Rahmen ----------

        /// <summary>Sperrt die Erde, solange etwas läuft. Danach kommt eine vorgemerkte Tat oder der Computer dran.</summary>
        IEnumerator Rahmen(IEnumerator was)
        {
            Beschaeftigt = true;
            yield return was;
            // Computerzüge hier in einer Schleife, damit sich die Abläufe nicht stapeln
            while (Stand != null && Stand.sieger < 0 && Stand.Dran.Computer)
            {
                Sichere();
                for (float t = 0f; t < 0.22f / Tempo; t += Time.deltaTime) yield return null;
                yield return Fuehre(Regeln.Bot.Naechste(Stand, botZufall));
            }
            Beschaeftigt = false;
            gezeigt = null;
            if (Stand == null || Stand.sieger >= 0) yield break;
            Sichere();
            Frisch();
            NachTat();
            if (gleich != null) { Aktion a = gleich; gleich = null; Wolle(a); }
        }

        IEnumerator Auftakt(List<Ereignis> start)
        {
            armeen.Leere();
            erde.Zeige(Stand, true);
            Klang.Musik(1);
            if (!autopilot)
            {
                // Die flache Karte rollt sich zur Kugel ein, dann fallen die Heere darauf
                Blick.Setze(Heimat(Stand.amZug), true);
                yield return Warte(0.9f);
                Blick.Rolle(false);
                yield return null;
                while (Blick.Rollt) yield return null;
            }
            else Blick.Setze(Heimat(Stand.amZug), false);
            foreach (int g in Enumerable.Range(0, Welt.Zahl).OrderBy(g => Welt.Winkel(g, Stand.Dran.hauptstadt)))
            {
                armeen.Setze(Stand, g);
                if (g % 4 == 0) { Klang.Spiel(Ton.Truppe, 0.5f); yield return null; }
            }
            yield return Warte(0.8f);
            if (partie.geheim && !autopilot) yield return ui.Geheimrunde(Stand);
            if (!Stand.Dran.Computer && Menschen > 1) yield return ui.Uebergabe(Stand);
            Ansicht(true);
            ui.Aktualisiere(Stand, false, false);
            foreach (Ereignis e in start) yield return Zeige(e, Tempo);
        }

        static Spielstand Kopie(Spielstand s) => JsonUtility.FromJson<Spielstand>(JsonUtility.ToJson(s));

        /// <summary>Führt eine Tat aus und spielt, was daraus folgt.</summary>
        IEnumerator Fuehre(Aktion a)
        {
            bool zugEnde = a.tat == Tat.Weiter && Stand.phase == Phase.Verlegen, kampf = a.tat == Tat.Angriff || a.tat == Tat.Sturmangriff, computer = Stand.Dran.Computer;
            bool umkehrbar = !zugEnde && !kampf && a.tat != Tat.Nachruecken;
            string vorher = umkehrbar && !computer || kampf ? JsonUtility.ToJson(Stand) : null;
            int alterStern = Stand.Dran.sterne;
            von = nach = -1; kartenWahl = null; bunkerWahl = false;
            MaleAuswahl();

            List<Ereignis> film = Stand.Tue(a);
            if (film.Count == 0 && a.tat != Tat.Weiter) { ui.Hinweis(Stand.Grund(a) ?? "Das geht gerade nicht", true); yield break; }
            if (umkehrbar && !computer && Stand.Dran.sterne == alterStern) zurueck.Add(vorher); else zurueck.Clear();
            Sichere();
            if (kampf) { gezeigt = JsonUtility.FromJson<Spielstand>(vorher); ui.Aktualisiere(gezeigt, false, false); }
            else if (!zugEnde) ui.Aktualisiere(Stand, false, false);

            foreach (Ereignis e in film)
            {
                // Vor dem ersten Bild des neuen Zugs wird der Laptop weitergegeben
                if (e.was == Was.ZugStart || e.was == Was.Aufstand && film.IndexOf(e) < film.FindIndex(x => x.was == Was.ZugStart))
                    if (!uebergeben) { uebergeben = true; yield return Wechsel(); }
                yield return Zeige(e, Tempo);
                if (e.was == Was.Sieg) { uebergeben = false; yield return Finale(); yield break; }
            }
            uebergeben = false;
            gezeigt = null;
            Blick.Loese();
            if (!Beschaeftigt) yield break;
            ui.Aktualisiere(Stand, zurueck.Count > 0, false);
        }

        bool uebergeben;

        /// <summary>Der Nächste ist dran.</summary>
        IEnumerator Wechsel()
        {
            Blick.Loese();
            gezeigt = null;
            if (!Stand.Dran.Computer && Menschen > 1)
            {
                Ansicht(false);
                yield return ui.Uebergabe(Stand);
                Ansicht(true);
            }
            else Klang.Spiel(Ton.ZugEnde, 0.7f);
            ui.Aktualisiere(Stand, false, false);
            if (Stand.Anzahl(Stand.amZug) > 0) Blick.Zeige(Heimat(Stand.amZug));
        }

        // ---------- Wünsche aus den Anzeigen ----------

        void Wolle(Aktion a)
        {
            if (!imSpiel || Stand == null || Stand.sieger >= 0) return;
            // Während eines kurzen Films gedrückt: danach ausführen
            if (Beschaeftigt) { if (!Stand.Dran.Computer) gleich = a; return; }
            if (Stand.Dran.Computer) return;
            string grund = Stand.Grund(a);
            if (grund != null) { ui.Hinweis(grund, true); return; }
            StartCoroutine(Rahmen(Fuehre(a)));
        }

        /// <summary>Nach einer Tat: Welche Karte liegt jetzt offen, was ist ausgewählt?</summary>
        void NachTat()
        {
            if (Stand.Dran.Computer) return;
            if (Stand.phase == Phase.Nachruecken)
            {
                von = nach = -1; MaleAuswahl();
                erde.Pfeil(new[] { Stand.nachVon, Stand.nachNach }, Mass.Licht[Stand.amZug]);
                ui.Mengenkarte(Stand, Stand.nachVon, Stand.nachNach, Stand.nachMin, Stand.nachMax, true);
                return;
            }
            if (letzter != null && Stand.phase == Phase.Angreifen)
            {
                Aktion a = letzter;
                if (a.tat == Tat.Nachruecken || a.tat == Tat.Angriff || a.tat == Tat.Sturmangriff)
                {
                    // Nicht geschafft: Die Karte fragt, ob es weitergeht. Geschafft: Das neue Gebiet ist gleich gewählt
                    int g = a.nach, v = a.von;
                    if (g >= 0 && v >= 0 && Stand.gebiete[g].besitzer != Stand.amZug && Stand.Erlaubt(Aktion.Greife(v, g))) { von = v; nach = g; MaleAuswahl(); ui.Angriffskarte(Stand, von, nach); letzter = null; return; }
                    int neu = g >= 0 ? g : eingezogen;
                    if (neu >= 0 && Stand.gebiete[neu].besitzer == Stand.amZug && Stand.gebiete[neu].truppen > 1 && Stand.Angriffsziele(neu).Count > 0) von = neu;
                }
            }
            letzter = null;
            if (nachWeiter >= 0 && Stand.phase == Phase.Angreifen) von = nachWeiter;
            nachWeiter = -1;
            MaleAuswahl();
        }

        Aktion letzter;
        int eingezogen = -1;

        void NimmZurueck()
        {
            if (Beschaeftigt || zurueck.Count == 0) return;
            string alt = zurueck[zurueck.Count - 1];
            zurueck.RemoveAt(zurueck.Count - 1);
            Stand = JsonUtility.FromJson<Spielstand>(alt);
            von = nach = -1; kartenWahl = null; bunkerWahl = false;
            ui.Schliesse();
            Ansicht(true);
            erde.Zeige(Stand, false);
            for (int g = 0; g < Welt.Zahl; g++) armeen.Setze(Stand, g);
            Klang.Spiel(Ton.Papier);
            Frisch();
            MaleAuswahl();
            Sichere();
        }

        void Umschalten()
        {
            if (Blick.Rollt) return;
            Blick.Rolle(!Blick.Karte);
            ui.Flach(Blick.Karte);
            if (nach >= 0 || von >= 0) MaleAuswahl();
        }

        void Frisch() { ui.Aktualisiere(Stand, zurueck.Count > 0, !Beschaeftigt); }

        void Ansicht(bool an) { marken = an; ui.Spielansicht(an); }

        // ---------- Auswahl auf der Erde ----------

        void MaleAuswahl()
        {
            if (erde == null) return;
            bool handeln = imSpiel && Stand != null && !Beschaeftigt && !Stand.Dran.Computer && Stand.sieger < 0;
            erde.Pfeil(null, Color.white);
            if (!handeln) { erde.Auswahl(-1, Color.white); erde.Ziele(null, Color.white); ui.Hervorheben(-1); return; }
            int ich = Stand.amZug;
            Color meine = Mass.Licht[ich];
            IEnumerable<int> ziele = null;
            Color farbe = Mass.Gold;
            if (kartenWahl != null) { Karte k = kartenWahl.Value; ziele = Enumerable.Range(0, Welt.Zahl).Where(g => Stand.Erlaubt(Aktion.Spiele(k, g))); }
            else if (bunkerWahl) ziele = Stand.Eigene(ich).Where(g => Stand.Erlaubt(Aktion.Bunker(g)));
            else if (Stand.phase == Phase.Angreifen && von >= 0) { ziele = nach >= 0 ? new List<int> { nach } : Stand.Angriffsziele(von); farbe = Mass.Gefahr; }
            else if (Stand.phase == Phase.Verlegen && von >= 0) ziele = nach >= 0 ? new List<int> { nach } : Stand.Verlegeziele(von);
            erde.Auswahl(von, meine);
            erde.Ziele(ziele, farbe);
            ui.Hervorheben(von);
            if (von >= 0 && nach >= 0) erde.Pfeil(Stand.phase == Phase.Verlegen ? Stand.Route(von, nach) : new[] { von, nach }, meine);
        }

        void Klicke(int g)
        {
            if (g < 0) { if (von >= 0 || nach >= 0) { von = nach = -1; ui.Angriffskarte(null, -1, -1); if (Stand.phase != Phase.Nachruecken) ui.Mengenkarte(null, -1, -1, 0, 0, false); MaleAuswahl(); } return; }
            if (kartenWahl != null) { Wolle(Aktion.Spiele(kartenWahl.Value, g)); return; }
            if (bunkerWahl) { Wolle(Aktion.Bunker(g)); return; }
            int ich = Stand.amZug;
            bool mein = Stand.gebiete[g].besitzer == ich;
            switch (Stand.phase)
            {
                case Phase.Verstaerken:
                    if (Stand.vorrat > 0) { Wolle(Aktion.Setze(g, Mathf.Min(ui.Schritt, Stand.vorrat))); return; }
                    // Alles gesetzt: Ein Klick auf ein eigenes Gebiet beginnt gleich den Angriff
                    if (mein && Stand.gebiete[g].truppen > 1) { nachWeiter = g; Wolle(Aktion.Weiter()); }
                    return;
                case Phase.Angreifen:
                    if (mein) { Waehle(g, "Hier steht nur eine Truppe, sie muss bleiben"); return; }
                    if (von < 0) { ui.Hinweis("Wähle zuerst dein Gebiet, von dem aus du angreifst", true); return; }
                    string grund = Stand.Grund(Aktion.Greife(von, g));
                    if (grund != null) { ui.Hinweis(grund, true); return; }
                    nach = g;
                    Klang.Spiel(Ton.Waehlen);
                    MaleAuswahl();
                    ui.Angriffskarte(Stand, von, nach);
                    return;
                case Phase.Verlegen:
                    if (von < 0 || von == g) { if (!mein) { ui.Hinweis("Wähle ein eigenes Gebiet", true); return; } Waehle(von == g ? -1 : g, "Hier steht nur eine Truppe, sie muss bleiben"); return; }
                    string grund2 = Stand.Grund(Aktion.Verlege(von, g, 1));
                    if (grund2 != null) { if (mein) Waehle(g, grund2); else ui.Hinweis(grund2, true); return; }
                    nach = g;
                    Klang.Spiel(Ton.Waehlen);
                    MaleAuswahl();
                    ui.Mengenkarte(Stand, von, nach, 1, Stand.gebiete[von].truppen - 1, false);
                    return;
            }
        }

        int nachWeiter = -1;

        void Waehle(int g, string sonst)
        {
            ui.Angriffskarte(null, -1, -1);
            ui.Mengenkarte(null, -1, -1, 0, 0, false);
            nach = -1;
            if (g < 0 || g == von) { von = -1; MaleAuswahl(); return; }
            if (Stand.gebiete[g].truppen < 2) { ui.Hinweis(sonst, true); return; }
            von = g;
            Klang.Spiel(Ton.Waehlen);
            MaleAuswahl();
        }

        // ---------- Je Bild ----------

        void Update()
        {
            // Die Fotos der Hub-Prüfung zeigen nur die Szene
            if (HubPruefung.Aktiv && imSpiel && GameObject.Find("Hub Foto") != null) { Halte(); imSpiel = false; }
            if (Blick == null) return;
            bool drauf = ui.MausDrauf;
            Blick.darfZiehen = !drauf;
            if (!imSpiel || Stand == null) return;
            bool offen = !ui.Gesperrt;
            if (offen) Blick.Steuere(drauf ? 0f : Input.mouseScrollDelta.y);
            if (schlacht.Laeuft)
            {
                kampfZeit += Time.unscaledDeltaTime;
                if (kampfZeit > 0.5f && (Input.GetKeyDown(KeyCode.Space) || Blick.Klick)) schlacht.Abkuerzen = true;
            }
            else kampfZeit = 0f;
            bool handeln = !Beschaeftigt && !Stand.Dran.Computer && offen && Stand.sieger < 0;
            int g = drauf || !offen || Blick.Zieht || Blick.Rollt || MeridianProbe.Ordner != null ? -1 : erde.GebietUnter(Blick.Kamera.ScreenPointToRay(Input.mousePosition));
            if (g != zeiger) { zeiger = g; erde.Zeiger(g); zeigerSeit = Time.unscaledTime; }
            if (g >= 0 && handeln && nach < 0) Vorschau(g);
            ui.Gebietskarte(gezeigt ?? Stand, g >= 0 && Time.unscaledTime - zeigerSeit > 0.22f && !Beschaeftigt ? g : -1, Input.mousePosition);
            if (!handeln) return;
            if (Blick.RechtsKlick) Klicke(-1);
            else if (Blick.Klick && !drauf) Klicke(g);
        }

        float zeigerSeit, kampfZeit;
        int vorschauVon = -1, vorschauNach = -1;

        /// <summary>Pfeil zum Gebiet unter der Maus, wenn man dorthin ziehen könnte.</summary>
        void Vorschau(int g)
        {
            if (von < 0 || kartenWahl != null || bunkerWahl) { vorschauVon = vorschauNach = -1; return; }
            if (vorschauVon == von && vorschauNach == g) return;
            vorschauVon = von; vorschauNach = g;
            if (Stand.phase == Phase.Angreifen && Stand.Erlaubt(Aktion.Greife(von, g))) erde.Pfeil(new[] { von, g }, Mass.Licht[Stand.amZug]);
            else if (Stand.phase == Phase.Verlegen && Stand.Erlaubt(Aktion.Verlege(von, g, 1))) erde.Pfeil(Stand.Route(von, g), Mass.Licht[Stand.amZug]);
            else erde.Pfeil(null, Color.white);
        }

        /// <summary>Marken erst nach der Kamerafahrt setzen, sonst zittern sie. Ruft die Weltkamera auf.</summary>
        void LegeMarken()
        {
            bool an = imSpiel && marken && Stand != null && !Blick.Rollt;
            // Im Kampf zählen die Münzen mit den Würfeln herunter
            if (gezeigt != null && letzter != null && schlacht.Laeuft)
            {
                if (letzter.von >= 0) gezeigt.gebiete[letzter.von].truppen = schlacht.TruppenAngriff;
                gezeigt.gebiete[letzter.nach].truppen = schlacht.TruppenAbwehr;
            }
            ui.Marken(an ? gezeigt ?? Stand : null, MarkenOrt, MarkeDa, Blick.Kamera);
        }

        bool MarkeDa(int g) => erde.Zugewandt(g) > 0.2f;

        /// <summary>Südlich der Figuren, damit die Münze sie nicht verdeckt. Die Münze ist auf dem Bildschirm immer gleich groß, von weitem muss sie deshalb weiter weg.</summary>
        Vector3 MarkenOrt(int g)
        {
            Vector2 p = erde.Platz(g, 0);
            float weit = Mathf.Min(3.7f, 0.8f + 0.26f * Vector3.Distance(Blick.transform.position, erde.Ort(g)));
            erde.Lage(p.x, Mathf.Max(-89f, p.y - weit), 0.05f, out Vector3 ort, out _);
            return ort;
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
            catch (Exception e) { Debug.LogWarning("Meridian: Speichern ging nicht: " + e.Message); }
        }

        static T Lies<T>(string datei) where T : class
        {
            try { return File.Exists(datei) ? JsonUtility.FromJson<T>(File.ReadAllText(datei)) : null; }
            catch (Exception) { return null; }
        }

        // ---------- Für die Bilderprobe ----------

        public void ProbeStand(Spielstand s, bool karte = false)
        {
            Halte();
            Stand = s;
            imSpiel = true;
            zurueck.Clear();
            erde.Zeige(s, true);
            armeen.Stelle(s);
            Blick.Setze(Heimat(s.amZug), karte);
            ui.Flach(karte);
            Ansicht(true);
            Frisch();
        }

        public void ProbeAnsicht(bool an) { Ansicht(an); }
        public void ProbeTat(Aktion a) { ui.Schliesse(); Ansicht(true); Wolle(a); }
        public bool ProbeZurueck() { if (zurueck.Count == 0) return false; NimmZurueck(); return true; }
        public void ProbeFort() { SetzeFort(); }
        public void ProbeKlick(int g) { Klicke(g); }
        public IEnumerator ProbeZeige(Ereignis e) { yield return Zeige(e, 1f); }
        public IEnumerator ProbeZeitraffer() { yield return Zeitraffer(); }
    }
}
