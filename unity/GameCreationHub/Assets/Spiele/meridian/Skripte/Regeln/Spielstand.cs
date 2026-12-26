using System;
using System.Collections.Generic;
using System.Linq;

namespace Spiele.Meridian.Regeln
{
    /// <summary>
    /// Der ganze Stand einer Partie und alle Regeln. <see cref="Tue"/> führt eine Tat aus und liefert, was passiert ist; <see cref="Grund"/> sagt, warum eine Tat nicht geht.
    /// Alles liegt in öffentlichen Feldern, damit JsonUtility es speichern kann.
    /// </summary>
    [Serializable]
    public sealed class Spielstand
    {
        public List<Gebiet> gebiete = new List<Gebiet>();
        public List<Spieler> spieler = new List<Spieler>();
        public bool teams, weltlage = true;
        /// <summary>Sterne bis zum Sieg (Teams zusammen). 0 = Weltherrschaft.</summary>
        public int sterneZumSieg = 3;
        public int amZug, runde = 1, ersterSpieler;
        public Phase phase;
        /// <summary>Noch zu setzende Truppen.</summary>
        public int vorrat;
        public int verlegungen, kartenGespielt, zugErobert, zugDunkel, zugSterne;
        /// <summary>Nach einer Eroberung: woher und wohin nachgerückt wird, mindestens und höchstens.</summary>
        public int nachVon = -1, nachNach = -1, nachMin, nachMax;
        /// <summary>Luftlandung: 0 = keine, 1 = bereit (Ziel frei wählbar), 2 = läuft zwischen luftVon und luftNach.</summary>
        public int luft, luftVon = -1, luftNach = -1;
        /// <summary>Durch Verdunkelung in diesem Zug dunkel, -1 = keins.</summary>
        public int verdunkelt = -1;
        /// <summary>Länge, über der gerade die Sonne steht.</summary>
        public float sonne;
        public Weltlage lage, lageDann;
        /// <summary>Sturm: zwei Seewege. Vulkan: ein Gebiet. Aufschwung: eine Region.</summary>
        public int[] lageOrt = new int[0], lageOrtDann = new int[0];
        public List<int> ziele = new List<int>();
        /// <summary>Wer das Ziel geholt hat, -1 = noch offen. Gleiche Reihenfolge wie ziele.</summary>
        public List<int> zielVon = new List<int>();
        /// <summary>Größte besiegte Besatzung in diesem Zug (für Goliath).</summary>
        public int zugGoliath;
        public List<int> stapel = new List<int>();
        /// <summary>-1 = läuft noch, sonst der Spieler, der gewonnen hat (bei Teams sein ganzes Team).</summary>
        public int sieger = -1;
        public Zufall zufall = new Zufall();
        public List<string> chronik = new List<string>();
        public List<Schnappschuss> verlauf = new List<Schnappschuss>();

        [NonSerialized] List<Ereignis> film;

        public Spieler Dran => spieler[amZug];
        public int SterneSoll => sterneZumSieg <= 0 ? 0 : sterneZumSieg + (teams ? Zahlen.TeamMehr : 0);

        // ---------- Aufbau ----------

        public static Spielstand Neu(uint keim, string[] namen, int[] wer, bool teams, int sterne, bool weltlage, bool geheim, out List<Ereignis> start)
        {
            var s = new Spielstand { zufall = new Zufall(keim), sterneZumSieg = sterne, weltlage = weltlage };
            int n = Math.Max(2, Math.Min(6, wer.Length));
            s.teams = teams && n >= 4 && n % 2 == 0;
            for (int i = 0; i < n; i++)
                s.spieler.Add(new Spieler { name = string.IsNullOrWhiteSpace(namen[i]) ? Worte.Farbe[i] : namen[i].Trim(), wer = wer[i], team = s.teams ? i % 2 : i });
            for (int g = 0; g < Welt.Zahl; g++) s.gebiete.Add(new Gebiet { truppen = Zahlen.FreiMin + s.zufall.Bis(Zahlen.FreiMax - Zahlen.FreiMin + 1) });
            s.VerteileHauptstaedte(n);
            // Ein Aufschlag für die Letzten gleicht den Vorteil der Ersten aus.
            for (int i = 0; i < n; i++) s.gebiete[s.spieler[i].hauptstadt].truppen += i * 2 / n;

            var alle = Enumerable.Range(0, Enum.GetValues(typeof(Ziel)).Length).ToList();
            s.zufall.Mische(alle);
            for (int i = 0; i < Zahlen.OffeneZiele; i++) { s.ziele.Add(alle[i]); s.zielVon.Add(-1); }
            if (geheim) for (int i = 0; i < n; i++) s.spieler[i].geheim = s.WuerfleGeheim(i); else foreach (Spieler p in s.spieler) p.geheim.erfuellt = p.geheimGesehen = true;
            foreach (Spieler p in s.spieler) if (p.Computer) p.geheimGesehen = true;

            s.sonne = s.zufall.Bis(360) - 169.5f;
            s.lage = Weltlage.Ruhig;
            s.film = new List<Ereignis>();
            s.WuerfleLage();
            s.Merke("Die Partie beginnt");
            s.Melde(new Ereignis { was = Was.SpielStart, text = "Die Partie beginnt" });
            s.BeginneZug();
            start = s.film; s.film = null;
            return s;
        }

        /// <summary>Hauptstädte weit auseinander, jede mit zwei Nachbargebieten.</summary>
        void VerteileHauptstaedte(int n)
        {
            int[] best = null; double bestWert = -1;
            for (int v = 0; v < 400; v++)
            {
                var k = WeltDaten.Hauptstadt.ToList(); zufall.Mische(k);
                int[] wahl = k.Take(n).ToArray(); double nah = 999;
                for (int i = 0; i < n; i++) for (int j = 0; j < i; j++) nah = Math.Min(nah, Welt.Winkel(wahl[i], wahl[j]) + 14 * Math.Min(4, Schritte(wahl[i], wahl[j])));
                // Freie Nachbarn in der eigenen Region sollen für alle ähnlich viele sein
                double spread = wahl.Max(g => Welt.Nachbarn[g].Length) - wahl.Min(g => Welt.Nachbarn[g].Length);
                nah -= spread * 6 + zufall.Eins() * 12;
                if (nah > bestWert || best == null) { bestWert = nah; best = wahl; }
            }
            for (int i = 0; i < n; i++)
            {
                spieler[i].hauptstadt = best[i];
                Gebiet h = gebiete[best[i]]; h.besitzer = i; h.hauptstadtVon = i; h.truppen = Zahlen.StartHauptstadt;
            }
            for (int r = 0; r < Zahlen.StartNachbarn; r++)
                for (int i = 0; i < n; i++)
                {
                    var frei = Eigene(i).SelectMany(g => Welt.Nachbarn[g]).Where(g => gebiete[g].besitzer < 0).Distinct()
                        .OrderBy(g => Welt.Region(g) == Welt.Region(best[i]) ? 0 : 1).ThenBy(g => Welt.Winkel(g, best[i])).ToList();
                    if (frei.Count == 0) continue;
                    gebiete[frei[0]].besitzer = i; gebiete[frei[0]].truppen = Zahlen.StartNachbar;
                }
        }

        static int Schritte(int a, int b)
        {
            var d = new int[Welt.Zahl]; for (int i = 0; i < d.Length; i++) d[i] = -1;
            var q = new Queue<int>(); q.Enqueue(a); d[a] = 0;
            while (q.Count > 0) { int x = q.Dequeue(); if (x == b) return d[x]; foreach (int n in Welt.Nachbarn[x]) if (d[n] < 0) { d[n] = d[x] + 1; q.Enqueue(n); } }
            return 99;
        }

        Geheimauftrag WuerfleGeheim(int i)
        {
            var g = new Geheimauftrag { art = (Geheimart)zufall.Bis(3) };
            int heim = spieler[i].hauptstadt;
            if (g.art == Geheimart.Region)
            {
                // Eine Region mit vier bis sechs Gebieten, nicht die am anderen Ende der Welt
                var r = Enumerable.Range(0, Welt.Regionen).Where(x => Welt.Gebiete[x].Length >= 4 && Welt.Gebiete[x].Length <= 6).OrderBy(x => Welt.Gebiete[x].Min(y => Schritte(heim, y))).Take(4).ToList();
                g.region = r[zufall.Bis(r.Count)];
            }
            else if (g.art == Geheimart.DreiOrte)
            {
                var k = Enumerable.Range(0, Welt.Zahl).Where(x => gebiete[x].besitzer != i).ToList(); zufall.Mische(k);
                var orte = new List<int>();
                foreach (int x in k) { int w = Schritte(heim, x); if (w < 2 || w > 5 || orte.Any(o => Welt.Region(o) == Welt.Region(x) || Schritte(o, x) < 3)) continue; orte.Add(x); if (orte.Count == 3) break; }
                if (orte.Count < 3) { g.art = Geheimart.Hauptstadt; }
                g.orte = orte.ToArray();
            }
            if (g.art == Geheimart.Hauptstadt)
            {
                var geg = Enumerable.Range(0, spieler.Count).Where(x => spieler[x].team != spieler[i].team).ToList();
                g.spieler = geg[zufall.Bis(geg.Count)]; g.orte = new int[0];
            }
            return g;
        }

        // ---------- Fragen ----------

        public IEnumerable<int> Eigene(int s) { for (int g = 0; g < gebiete.Count; g++) if (gebiete[g].besitzer == s) yield return g; }
        public int Anzahl(int s) { int n = 0; foreach (Gebiet g in gebiete) if (g.besitzer == s) n++; return n; }
        public int Truppen(int s) { int n = 0; foreach (Gebiet g in gebiete) if (g.besitzer == s) n += g.truppen; return n; }
        public bool Freund(int a, int b) => a >= 0 && b >= 0 && spieler[a].team == spieler[b].team;
        /// <summary>Gehört das Gebiet dem Team dieses Spielers?</summary>
        public bool Unser(int s, int g) => Freund(s, gebiete[g].besitzer);
        public int SterneVon(int s) { int n = 0; foreach (Spieler p in spieler) if (p.team == spieler[s].team) n += p.sterne; return n; }
        public bool Ruhe(int a, int b) => a >= 0 && b >= 0 && (spieler[a].ruheMit == b || spieler[b].ruheMit == a);
        public bool Bonus(int g) => gebiete[g].bunker || gebiete[g].hauptstadtVon >= 0;
        public bool Nacht(int g) => lage == Weltlage.Finsternis || verdunkelt == g || Welt.Dunkel(g, sonne);
        /// <summary>Liegt es im Dunkeln, wenn dieser Spieler das nächste Mal dran ist (ohne Finsternis und Karten)?</summary>
        public bool NachtBald(int g) => Welt.Dunkel(g, sonne - Zahlen.NachtJeRunde);
        public bool SeewegZu(int seeweg) => lage == Weltlage.Sturm && Array.IndexOf(lageOrt, seeweg) >= 0;
        /// <summary>Kann man gerade direkt von a nach b?</summary>
        public bool Verbunden(int a, int b) { int w = Welt.Weg(a, b); return w == -1 || w >= 0 && !SeewegZu(w); }

        /// <summary>Hält das Team dieses Spielers die ganze Region?</summary>
        public bool HatRegion(int s, int r) { foreach (int g in Welt.Gebiete[r]) if (!Unser(s, g)) return false; return true; }
        /// <summary>Wer den Bonus dieser Region bekommt: der Besitzer, im Team der mit den meisten Gebieten darin. -1 = niemand.</summary>
        public int BonusFuer(int r)
        {
            int erster = gebiete[Welt.Gebiete[r][0]].besitzer;
            if (erster < 0 || !HatRegion(erster, r)) return -1;
            int best = -1, viele = 0;
            for (int s = 0; s < spieler.Count; s++) { int n = Welt.Gebiete[r].Count(g => gebiete[g].besitzer == s); if (n > viele) { viele = n; best = s; } }
            return best;
        }

        /// <summary>Truppen beim Verstärken: aus Gebieten, Regionen, Hauptstadt, Prämie.</summary>
        public int[] Nachschub(int s)
        {
            int land = Math.Max(Zahlen.MindestTruppen, Anzahl(s) / Zahlen.GebieteJeTruppe), reg = 0;
            for (int r = 0; r < Welt.Regionen; r++) if (BonusFuer(r) == s) reg += WeltDaten.Bonus[r] * (lage == Weltlage.Aufschwung && lageOrt[0] == r ? 2 : 1);
            int haupt = spieler[s].hauptstadt >= 0 && gebiete[spieler[s].hauptstadt].besitzer == s ? Zahlen.HauptstadtTruppen : 0;
            return new[] { land, reg, haupt, spieler[s].praemie };
        }

        /// <summary>Stand eines offenen Ziels für diesen Spieler (bei Teams zusammen).</summary>
        public int Stand(Ziel z, int s)
        {
            switch (z)
            {
                case Ziel.ZweiRegionen: { int n = 0; for (int r = 0; r < Welt.Regionen; r++) if (HatRegion(s, r)) n++; return n; }
                case Ziel.Grossreich: return Zaehle(s, g => true);
                case Ziel.Blitzzug: return Freund(s, amZug) ? zugErobert : 0;
                case Ziel.Hauptstadtfall: return Zaehle(s, g => gebiete[g].hauptstadtVon >= 0 && !Freund(s, gebiete[g].hauptstadtVon));
                case Ziel.PolZuPol: return (Zaehle(s, g => Welt.Region(g) == 0) > 0 ? 1 : 0) + (Zaehle(s, g => Welt.Region(g) == Welt.Regionen - 1) > 0 ? 1 : 0);
                case Ziel.Weltenbummler: { int n = 0; for (int r = 0; r < Welt.Regionen; r++) if (Welt.Gebiete[r].Any(g => Unser(s, g))) n++; return n; }
                case Ziel.Festungsbauer: return Zaehle(s, g => gebiete[g].bunker);
                case Ziel.Nachtjaeger: return Freund(s, amZug) ? zugDunkel : 0;
                case Ziel.Seemacht: return Zaehle(s, Welt.HatSeeweg);
                case Ziel.Heerfuehrer: { int n = 0; for (int p = 0; p < spieler.Count; p++) if (Freund(s, p)) n += Truppen(p); return n; }
                case Ziel.Vulkanfuerst: return Zaehle(s, Welt.Vulkan);
                case Ziel.Goliath: return Freund(s, amZug) ? zugGoliath : 0;
                default: return 0;
            }
        }
        int Zaehle(int s, Func<int, bool> was) { int n = 0; for (int g = 0; g < gebiete.Count; g++) if (Unser(s, g) && was(g)) n++; return n; }
        public int Soll(Ziel z) => Zahlen.Soll(z, spieler.Count, teams);

        public bool GeheimGeschafft(int s)
        {
            Geheimauftrag a = spieler[s].geheim;
            switch (a.art)
            {
                case Geheimart.Region: return a.region >= 0 && HatRegion(s, a.region);
                case Geheimart.DreiOrte: return a.orte.Length > 0 && a.orte.All(g => Unser(s, g));
                default: return a.spieler >= 0 && Unser(s, spieler[a.spieler].hauptstadt);
            }
        }

        public string GeheimText(int s)
        {
            Geheimauftrag a = spieler[s].geheim;
            string wir = teams ? "Dein Team hält" : "Du hältst";
            switch (a.art)
            {
                case Geheimart.Region: return wir + " die ganze Region " + WeltDaten.Region[a.region];
                case Geheimart.DreiOrte: return wir + " gleichzeitig " + Welt.Name(a.orte[0]) + ", " + Welt.Name(a.orte[1]) + " und " + Welt.Name(a.orte[2]);
                default: return wir + " " + Welt.Name(spieler[a.spieler].hauptstadt) + ", die Hauptstadt von " + spieler[a.spieler].name;
            }
        }

        /// <summary>Ein Satz zur Weltlage. dann = die nächste Runde.</summary>
        public string LageText(bool dann)
        {
            Weltlage l = dann ? lageDann : lage; int[] o = dann ? lageOrtDann : lageOrt;
            switch (l)
            {
                case Weltlage.Sturm: return "Gesperrt: " + string.Join(" und ", o.Select(w => Welt.Name(WeltDaten.Seeweg[w * 2]) + " – " + Welt.Name(WeltDaten.Seeweg[w * 2 + 1])));
                case Weltlage.Vulkan: return dann ? Welt.Name(o[0]) + " verliert die Hälfte seiner Truppen" : Welt.Name(o[0]) + " ist ausgebrochen";
                case Weltlage.Aufschwung: return WeltDaten.Region[o[0]] + " bringt doppelt so viele Truppen";
                case Weltlage.Finsternis: return "Überall Nacht: Gleichstand gewinnt der Angreifer";
                default: return "Nichts Besonderes";
            }
        }

        // ---------- Erlaubt? ----------

        public bool Erlaubt(Aktion a) => Grund(a) == null;

        /// <summary>null = geht, sonst der Grund in einem Satz.</summary>
        public string Grund(Aktion a)
        {
            if (sieger >= 0) return "Die Partie ist vorbei";
            if (phase == Phase.Nachruecken && a.tat != Tat.Nachruecken) return "Rücke zuerst nach";
            switch (a.tat)
            {
                case Tat.Setzen:
                    if (phase != Phase.Verstaerken) return "Verstärken geht nur am Anfang des Zugs";
                    if (!Mein(a.nach)) return "Das ist nicht dein Gebiet";
                    if (a.anzahl < 1 || a.anzahl > vorrat) return "So viele Truppen hast du nicht mehr";
                    return null;
                case Tat.BunkerBauen:
                    if (phase != Phase.Verstaerken) return "Bunker baust du beim Verstärken";
                    if (!Mein(a.nach)) return "Das ist nicht dein Gebiet";
                    if (gebiete[a.nach].bunker) return "Hier steht schon ein Bunker";
                    if (vorrat < Zahlen.BunkerKosten) return "Ein Bunker kostet " + Zahlen.BunkerKosten + " Truppen";
                    return null;
                case Tat.Angriff:
                case Tat.Sturmangriff:
                    if (phase == Phase.Verstaerken && vorrat > 0) return "Setze zuerst deine Truppen";
                    if (phase != Phase.Angreifen) return "Angreifen geht jetzt nicht";
                    if (!Mein(a.von)) return "Wähle ein eigenes Gebiet";
                    if (a.nach < 0 || a.nach >= gebiete.Count) return "Wähle ein Ziel";
                    if (Unser(amZug, a.nach)) return "Das ist kein Gegner";
                    if (gebiete[a.von].truppen < 2) return "Eine Truppe muss immer stehen bleiben";
                    if (Ruhe(amZug, gebiete[a.nach].besitzer)) return "Mit " + spieler[gebiete[a.nach].besitzer].name + " gilt Waffenruhe";
                    if (LuftGeht(a.von, a.nach)) return null;
                    int w = Welt.Weg(a.von, a.nach);
                    if (w >= 0 && SeewegZu(w)) return "Dieser Seeweg ist wegen Sturm gesperrt";
                    return w == -2 ? "Von dort kommst du nicht hin" : null;
                case Tat.Nachruecken:
                    if (phase != Phase.Nachruecken) return "Es gibt nichts nachzurücken";
                    return a.anzahl < nachMin || a.anzahl > nachMax ? "Zwischen " + nachMin + " und " + nachMax + " Truppen" : null;
                case Tat.Verlegen:
                    if (phase != Phase.Verlegen) return "Verlegen geht nach dem Angreifen";
                    if (verlegungen < 1) return "Du hast schon verlegt";
                    if (!Mein(a.von)) return "Wähle ein eigenes Gebiet";
                    if (a.nach < 0 || a.nach == a.von || !Unser(amZug, a.nach)) return "Wähle ein anderes eigenes Gebiet";
                    if (a.anzahl < 1 || a.anzahl > gebiete[a.von].truppen - 1) return "Eine Truppe muss immer stehen bleiben";
                    return Route(a.von, a.nach) == null ? "Dorthin gibt es keinen Weg durch eigenes Gebiet" : null;
                case Tat.Karte: return GrundKarte(a);
                default:
                    return phase == Phase.Verstaerken && vorrat > 0 ? "Setze zuerst alle Truppen" : null;
            }
        }

        string GrundKarte(Aktion a)
        {
            if (!Dran.karten.Contains((int)a.karte)) return "Diese Karte hast du nicht";
            if (kartenGespielt >= Zahlen.KartenJeZug) return "Nur eine Karte je Zug";
            if (phase == Phase.Verlegen && a.karte != Karte.Eilmarsch && a.karte != Karte.Waffenruhe && a.karte != Karte.Nachschub) return "Diese Karte spielst du vor dem Verlegen";
            bool da = a.nach >= 0 && a.nach < gebiete.Count;
            switch (a.karte)
            {
                case Karte.Nachschub: return da && Mein(a.nach) ? null : "Wähle ein eigenes Gebiet";
                case Karte.Sabotage:
                    if (!da || Unser(amZug, a.nach)) return "Wähle ein fremdes Gebiet";
                    return gebiete[a.nach].bunker || gebiete[a.nach].truppen > 1 ? null : "Hier gibt es nichts zu sabotieren";
                case Karte.Verdunkelung: return !da ? "Wähle ein Gebiet" : Nacht(a.nach) ? "Dort ist es schon dunkel" : null;
                case Karte.Waffenruhe: return a.spieler >= 0 && a.spieler < spieler.Count && !Freund(a.spieler, amZug) && !spieler[a.spieler].raus ? null : "Wähle einen Gegner";
                default: return null;
            }
        }

        bool Mein(int g) => g >= 0 && g < gebiete.Count && gebiete[g].besitzer == amZug;
        bool LuftGeht(int von, int nach) => luft == 1 || luft == 2 && luftVon == von && luftNach == nach;

        /// <summary>Alle Gebiete, die man von hier aus angreifen darf.</summary>
        public List<int> Angriffsziele(int von) { var l = new List<int>(); for (int g = 0; g < gebiete.Count; g++) if (Erlaubt(Aktion.Greife(von, g))) l.Add(g); return l; }
        /// <summary>Alle Gebiete, in die man von hier aus verlegen darf.</summary>
        public List<int> Verlegeziele(int von) { var l = new List<int>(); for (int g = 0; g < gebiete.Count; g++) if (Erlaubt(Aktion.Verlege(von, g, 1))) l.Add(g); return l; }

        /// <summary>Kürzester Weg durch Gebiete des Teams, null = keiner.</summary>
        public int[] Route(int von, int nach)
        {
            var her = new int[gebiete.Count]; for (int i = 0; i < her.Length; i++) her[i] = -1;
            var q = new Queue<int>(); q.Enqueue(von); her[von] = von;
            while (q.Count > 0)
            {
                int x = q.Dequeue();
                if (x == nach) { var w = new List<int> { x }; while (x != von) { x = her[x]; w.Add(x); } w.Reverse(); return w.ToArray(); }
                foreach (int n in Welt.Nachbarn[x]) if (her[n] < 0 && Unser(amZug, n) && Verbunden(x, n)) { her[n] = x; q.Enqueue(n); }
            }
            return null;
        }

        // ---------- Handeln ----------

        /// <summary>Führt die Tat aus. Leere Liste = war nicht erlaubt.</summary>
        public List<Ereignis> Tue(Aktion a)
        {
            film = new List<Ereignis>();
            if (Erlaubt(a))
                switch (a.tat)
                {
                    case Tat.Setzen:
                        gebiete[a.nach].truppen += a.anzahl; vorrat -= a.anzahl;
                        Melde(new Ereignis { was = Was.Gesetzt, gebiet = a.nach, anzahl = a.anzahl, text = Dran.name + " verstärkt " + Welt.Name(a.nach) + " um " + a.anzahl });
                        PruefeZiele();
                        break;
                    case Tat.BunkerBauen:
                        gebiete[a.nach].bunker = true; vorrat -= Zahlen.BunkerKosten;
                        Melde(new Ereignis { was = Was.BunkerGebaut, gebiet = a.nach, text = Dran.name + " baut einen Bunker in " + Welt.Name(a.nach) });
                        PruefeZiele();
                        break;
                    case Tat.Angriff: Kaempfe(a.von, a.nach, false, 1); break;
                    case Tat.Sturmangriff: Kaempfe(a.von, a.nach, true, Math.Max(1, a.anzahl)); break;
                    case Tat.Nachruecken: Rueck(a.anzahl); break;
                    case Tat.Verlegen: Verlege(a); break;
                    case Tat.Karte: SpieleKarte(a); break;
                    default: Weiter(); break;
                }
            List<Ereignis> f = film; film = null;
            return f;
        }

        void Melde(Ereignis e)
        {
            if (e.spieler < 0 && e.was != Was.SpielStart && e.was != Was.RundenStart && e.was != Was.LageWechsel && e.was != Was.Vulkanausbruch) e.spieler = amZug;
            e.runde = runde;
            film.Add(e);
            if (e.text.Length > 0) { chronik.Add(e.text); if (chronik.Count > 400) chronik.RemoveAt(0); }
        }

        void Kaempfe(int von, int nach, bool bisEnde, int bleiben)
        {
            Gebiet a = gebiete[von], d = gebiete[nach];
            bool nacht = Nacht(nach), bonus = Bonus(nach), ausLuft = Welt.Weg(von, nach) == -2 || !Verbunden(von, nach);
            if (luft == 1 && ausLuft) { luft = 2; luftVon = von; luftNach = nach; }
            int alt = d.besitzer, vorher = d.truppen, wa = 0;
            var e = new Ereignis { was = Was.Kampf, gebiet = nach, von = von, gegner = alt, truppenAngriff = a.truppen, truppenAbwehr = d.truppen, nacht = nacht, bonus = bonus, luft = ausLuft, wuerfe = new List<Wurf>() };
            do
            {
                wa = Math.Min(3, a.truppen - 1); int wd = Math.Min(2, d.truppen);
                var w = new Wurf { angriff = new int[wa], abwehr = new int[wd] };
                for (int i = 0; i < wa; i++) w.angriff[i] = zufall.Wuerfel();
                for (int i = 0; i < wd; i++) w.abwehr[i] = zufall.Wuerfel();
                w.verlustAngriff = Chance.Vergleiche(w.angriff, w.abwehr, nacht, bonus);
                w.verlustAbwehr = Math.Min(wa, wd) - w.verlustAngriff;
                a.truppen -= w.verlustAngriff; d.truppen -= w.verlustAbwehr;
                e.wuerfe.Add(w);
            } while (bisEnde && d.truppen > 0 && a.truppen > bleiben && a.truppen > 1);
            int va = e.wuerfe.Sum(x => x.verlustAngriff), vd = e.wuerfe.Sum(x => x.verlustAbwehr);
            Dran.gefallen += va; Dran.besiegt += vd;
            if (alt >= 0) { spieler[alt].gefallen += vd; spieler[alt].besiegt += va; }
            e.gewonnen = d.truppen == 0;
            string gegen = alt < 0 ? Welt.Name(nach) : Welt.Name(nach) + " (" + spieler[alt].name + ")";
            e.text = e.gewonnen ? "" : Dran.name + " greift " + gegen + " an: " + va + " gegen " + vd + " Verluste";
            Melde(e);
            if (!e.gewonnen) { if (a.truppen < 2 && luft == 2) luft = 0; return; }

            if (ausLuft) { luft = 0; luftVon = luftNach = -1; }
            d.besitzer = amZug; d.truppen = 0; d.bunker = false;
            zugErobert++; if (nacht) zugDunkel++; zugGoliath = Math.Max(zugGoliath, vorher);
            Dran.erobert++; if (alt >= 0) spieler[alt].verloren++;
            Melde(new Ereignis { was = Was.Erobert, gebiet = nach, von = von, gegner = alt, text = Dran.name + " erobert " + gegen + (va == 0 ? " ohne Verluste" : ", " + va + (va == 1 ? " Truppe" : " Truppen") + " verloren") });
            nachVon = von; nachNach = nach; nachMin = Math.Min(wa, a.truppen - 1); nachMax = a.truppen - 1;
            // Eine Truppe rückt immer sofort ein, damit nie ein leeres Gebiet auf dem Brett steht.
            phase = Phase.Nachruecken;
            if (nachMin >= nachMax) Rueck(nachMax);
            if (alt >= 0 && Anzahl(alt) == 0) ScheideAus(alt);
        }

        void Rueck(int n)
        {
            gebiete[nachVon].truppen -= n; gebiete[nachNach].truppen += n;
            Melde(new Ereignis { was = Was.Nachgerueckt, gebiet = nachNach, von = nachVon, anzahl = n });
            nachVon = nachNach = -1;
            phase = Phase.Angreifen;
            PruefeZiele();
        }

        void ScheideAus(int s)
        {
            Spieler p = spieler[s];
            p.raus = true;
            int n = 0;
            foreach (int k in p.karten) if (Dran.karten.Count < Zahlen.KartenMax) { Dran.karten.Add(k); n++; } else stapel.Add(k);
            p.karten.Clear();
            Melde(new Ereignis { was = Was.Ausgeschieden, spieler = s, gegner = amZug, anzahl = n, text = p.name + " hat kein Gebiet mehr" + (p.aufstandVerbraucht ? " und ist ausgeschieden" : ", ein Aufstand braut sich zusammen") });
            // Niemand mehr da, der noch zurückkommen kann?
            PruefeAllein();
        }

        void PruefeAllein()
        {
            if (sieger >= 0) return;
            foreach (Spieler p in spieler) if (p.team != Dran.team && !(p.raus && p.aufstandVerbraucht)) return;
            Siege(amZug, Dran.name + " beherrscht die Welt");
        }

        void Verlege(Aktion a)
        {
            int[] weg = Route(a.von, a.nach);
            gebiete[a.von].truppen -= a.anzahl; gebiete[a.nach].truppen += a.anzahl; verlegungen--;
            Melde(new Ereignis { was = Was.Verlegt, von = a.von, gebiet = a.nach, anzahl = a.anzahl, weg = weg, text = Dran.name + " verlegt " + a.anzahl + " von " + Welt.Name(a.von) + " nach " + Welt.Name(a.nach) });
        }

        void SpieleKarte(Aktion a)
        {
            Dran.karten.Remove((int)a.karte); stapel.Insert(0, (int)a.karte); kartenGespielt++;
            var e = new Ereignis { was = Was.KarteGespielt, karte = a.karte, gebiet = a.nach, gegner = a.spieler, text = Dran.name + " spielt " + Worte.Name(a.karte) };
            Gebiet g = a.nach >= 0 ? gebiete[a.nach] : null;
            switch (a.karte)
            {
                case Karte.Nachschub: g.truppen += Zahlen.NachschubTruppen; e.anzahl = Zahlen.NachschubTruppen; e.text += " in " + Welt.Name(a.nach); break;
                case Karte.Luftlandung: luft = 1; luftVon = luftNach = -1; break;
                case Karte.Sabotage:
                    e.gegner = g.besitzer; e.text += " in " + Welt.Name(a.nach);
                    if (g.bunker) { g.bunker = false; e.text += ": Der Bunker ist zerstört"; }
                    else { e.anzahl = Math.Min(Zahlen.SabotageTruppen, g.truppen - 1); g.truppen -= e.anzahl; e.text += ": " + e.anzahl + (e.anzahl == 1 ? " Truppe fällt" : " Truppen fallen"); }
                    break;
                case Karte.Waffenruhe: Dran.ruheMit = a.spieler; e.text += " mit " + spieler[a.spieler].name; break;
                case Karte.Eilmarsch: verlegungen = Math.Max(verlegungen, 0) + Zahlen.EilmarschZuege - 1; break;
                case Karte.Verdunkelung: verdunkelt = a.nach; e.text += " über " + Welt.Name(a.nach); break;
            }
            Melde(e);
            PruefeZiele();
        }

        // ---------- Ablauf ----------

        void Weiter()
        {
            if (phase == Phase.Verstaerken) { phase = Phase.Angreifen; return; }
            if (phase == Phase.Angreifen) { phase = Phase.Verlegen; luft = 0; return; }
            // Zug zu Ende
            PruefeZiele(true);
            if (sieger >= 0) return;
            if (zugErobert > 0 && Dran.karten.Count < Zahlen.KartenMax)
            {
                int k = Ziehe(); Dran.karten.Add(k);
                Melde(new Ereignis { was = Was.KarteGezogen, karte = (Karte)k, text = Dran.name + " zieht eine Befehlskarte" });
            }
            Dran.meisteGebiete = Math.Max(Dran.meisteGebiete, Anzahl(amZug));
            Merke(Dran.name);
            Melde(new Ereignis { was = Was.ZugEnde });
            for (int i = 0; i < spieler.Count; i++)
            {
                amZug = (amZug + 1) % spieler.Count;
                sonne -= Zahlen.NachtJeRunde / spieler.Count;
                if (sonne < -169.5f) sonne += 360f;
                if (amZug == ersterSpieler) { NeueRunde(); if (sieger >= 0) return; }
                if (!Dran.raus || !Dran.aufstandVerbraucht) break;
            }
            BeginneZug();
        }

        void NeueRunde()
        {
            if (Zahlen.RundenMax > 0 && sterneZumSieg > 0 && runde >= Zahlen.RundenMax)
            {
                int b = Enumerable.Range(0, spieler.Count).OrderByDescending(SterneVon).ThenByDescending(s => Enumerable.Range(0, spieler.Count).Where(x => Freund(x, s)).Sum(Anzahl)).First();
                Siege(b, spieler[b].name + " hat nach " + runde + " Runden die meisten Sterne");
                return;
            }
            runde++;
            Melde(new Ereignis { was = Was.RundenStart, anzahl = runde });
            lage = lageDann; lageOrt = lageOrtDann;
            WuerfleLage();
            Melde(new Ereignis { was = Was.LageWechsel, lage = lage, gebiet = lage == Weltlage.Vulkan ? lageOrt[0] : -1, text = lage == Weltlage.Ruhig || lage == Weltlage.Vulkan ? "" : Worte.Name(lage) + ". " + LageText(false) });
            if (lage == Weltlage.Vulkan)
            {
                Gebiet g = gebiete[lageOrt[0]]; int weg = g.truppen / 2; g.truppen -= weg;
                Melde(new Ereignis { was = Was.Vulkanausbruch, gebiet = lageOrt[0], anzahl = weg, gegner = g.besitzer, text = "Vulkanausbruch: " + Welt.Name(lageOrt[0]) + (weg > 0 ? " verliert " + weg + (weg == 1 ? " Truppe" : " Truppen") : " hatte Glück, alle Truppen stehen noch") });
            }
        }

        void WuerfleLage()
        {
            lageDann = Weltlage.Ruhig; lageOrtDann = new int[0];
            if (!weltlage) return;
            int w = zufall.Bis(10); // 3 Sturm, 2 Vulkan, 2 Aufschwung, 1 Finsternis, 2 ruhig
            Weltlage neu = w < 3 ? Weltlage.Sturm : w < 5 ? Weltlage.Vulkan : w < 7 ? Weltlage.Aufschwung : w < 8 ? Weltlage.Finsternis : Weltlage.Ruhig;
            if (neu == lage && neu != Weltlage.Ruhig) neu = Weltlage.Ruhig;
            lageDann = neu;
            if (neu == Weltlage.Sturm) { int a = zufall.Bis(Welt.Seewege), b = zufall.Bis(Welt.Seewege - 1); if (b >= a) b++; lageOrtDann = new[] { a, b }; }
            else if (neu == Weltlage.Vulkan) lageOrtDann = new[] { WeltDaten.Vulkan[zufall.Bis(WeltDaten.Vulkan.Length)] };
            else if (neu == Weltlage.Aufschwung) lageOrtDann = new[] { zufall.Bis(Welt.Regionen) };
        }

        void BeginneZug()
        {
            Spieler p = Dran;
            zugSterne = zugErobert = zugDunkel = zugGoliath = kartenGespielt = 0; verlegungen = 1; luft = 0; luftVon = luftNach = -1; verdunkelt = -1; p.ruheMit = -1; p.zuege++;
            phase = Phase.Verstaerken;
            if (p.raus) StarteAufstand();
            int[] n = Nachschub(amZug); vorrat = n.Sum(); p.praemie = 0;
            Melde(new Ereignis { was = Was.ZugStart, anzahl = vorrat });
        }

        /// <summary>Wer alles verloren hat, kommt einmal zurück: Das am schwächsten besetzte fremde Gebiet läuft über.</summary>
        void StarteAufstand()
        {
            Spieler p = Dran; p.raus = false; p.aufstandVerbraucht = true;
            int g = Enumerable.Range(0, gebiete.Count).Where(x => gebiete[x].hauptstadtVon < 0 && !Unser(amZug, x))
                .OrderBy(x => gebiete[x].besitzer < 0 ? 1 : 0).ThenBy(x => gebiete[x].truppen).ThenBy(x => Welt.Winkel(x, p.hauptstadt)).First();
            int alt = gebiete[g].besitzer;
            gebiete[g].besitzer = amZug; gebiete[g].truppen = Zahlen.AufstandTruppen + runde / 4; gebiete[g].bunker = false;
            Melde(new Ereignis { was = Was.Aufstand, gebiet = g, gegner = alt, anzahl = gebiete[g].truppen, text = "Aufstand in " + Welt.Name(g) + ": " + p.name + " ist zurück" });
            if (alt >= 0 && Anzahl(alt) == 0) { int dran = amZug; spieler[alt].raus = true; amZug = dran; }
        }

        int Ziehe()
        {
            if (stapel.Count < 4) { for (int i = 0; i < 6; i++) for (int k = 0; k < (i == (int)Karte.Nachschub ? 3 : 2); k++) stapel.Add(i); zufall.Mische(stapel); }
            int x = stapel[stapel.Count - 1]; stapel.RemoveAt(stapel.Count - 1); return x;
        }

        void PruefeZiele(bool ende = false)
        {
            if (sieger >= 0) return;
            for (int i = 0; i < ziele.Count && sterneZumSieg > 0; i++)
            {
                if (zielVon[i] >= 0 || zugSterne >= Zahlen.SterneJeZug) continue;
                var z = (Ziel)ziele[i];
                if (Stand(z, amZug) < Soll(z)) continue;
                zielVon[i] = amZug; zugSterne++; Dran.sterne++; Dran.praemie += Zahlen.SternPraemie;
                Melde(new Ereignis { was = Was.ZielErfuellt, ziel = z, text = Dran.name + " holt den Stern „" + Worte.Name(z) + "“" });
                PruefeSterne();
                if (sieger >= 0) return;
            }
            if (ende && sterneZumSieg > 0 && zugSterne < Zahlen.SterneJeZug && !Dran.geheim.erfuellt && GeheimGeschafft(amZug))
            {
                Dran.geheim.erfuellt = true; zugSterne++; Dran.sterne++; Dran.praemie += Zahlen.SternPraemie;
                Melde(new Ereignis { was = Was.GeheimErfuellt, text = "Geheimauftrag von " + Dran.name + " erfüllt: " + GeheimText(amZug) });
                PruefeSterne();
            }
        }

        void PruefeSterne() { if (SterneVon(amZug) >= SterneSoll) Siege(amZug, Dran.name + " hat genug Sterne"); }

        void Siege(int s, string text)
        {
            if (sieger >= 0) return;
            // Fällt die Entscheidung mitten in einer Eroberung, zieht die Mindestzahl noch ein
            if (nachNach >= 0) { gebiete[nachVon].truppen -= nachMin; gebiete[nachNach].truppen += nachMin; nachVon = nachNach = -1; }
            sieger = s; phase = Phase.Vorbei;
            Merke("Sieg");
            Melde(new Ereignis { was = Was.Sieg, spieler = s, text = text });
        }

        void Merke(string text) => verlauf.Add(new Schnappschuss { runde = runde, spieler = amZug, text = text, besitzer = gebiete.Select(g => g.besitzer).ToArray() });
    }
}
