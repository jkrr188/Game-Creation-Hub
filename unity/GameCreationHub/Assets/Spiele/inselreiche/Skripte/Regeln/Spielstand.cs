using System;
using System.Collections.Generic;
using System.Linq;

namespace Spiele.Inselreiche.Regeln
{
    /// <summary>
    /// Der ganze Spielstand (mit JsonUtility speicherbar) und die einzige Stelle, die ihn ändert: <see cref="Tue"/>.
    /// Jede Tat liefert Ereignisse, die die Anzeige abspielt.
    /// </summary>
    [Serializable]
    public sealed class Spielstand
    {
        public List<Feld> felder = new List<Feld>();
        public Team[] teams = { new Team(), new Team() };
        public int amZug, runde = 1;
        public Wetter wetter;
        /// <summary>Vorhersage für die nächsten zwei Züge.</summary>
        public Wetter[] vorhersage = new Wetter[2];
        public int glut;
        /// <summary>Drache gezähmt: Besitzer des Drachenbergs, sonst -1.</summary>
        public int drachenTeam = -1;
        /// <summary>Verbleibende Herzen des wilden Drachen in diesem Zug.</summary>
        public int drachenHerzen = 3;
        public Auftrag[] auftraege = new Auftrag[0];
        /// <summary>Wer den Auftrag erfüllt hat, -1 = noch offen. Gleiche Reihenfolge wie auftraege.</summary>
        public int[] auftragVon = new int[0];
        public int groesstesReich = -1;
        /// <summary>Feld, das in diesem Zug angegriffen wird; nur eins je Zug.</summary>
        public int angriffsziel = -1;
        public int sieger = -1;
        public Zufall zufall = new Zufall();
        /// <summary>Alle Ereignisse der Partie, neueste hinten.</summary>
        public List<Ereignis> chronik = new List<Ereignis>();

        [NonSerialized] List<Ereignis> neu;

        public Team Dran => teams[amZug];
        public Feld Berg => felder.First(f => f.land == Landschaft.Drache);

        /// <summary>Neue Partie. Liefert SpielStart, danach die Ereignisse des ersten Zugs (Wetter, Ernte).</summary>
        public static Spielstand Neu(uint keim, string name0, string name1, out List<Ereignis> start, string[] spieler0 = null, string[] spieler1 = null)
        {
            var s = new Spielstand { zufall = new Zufall(keim) };
            s.felder = InselMacher.Baue(s.zufall);
            s.teams[0].name = name0; s.teams[1].name = name1;
            if (spieler0 != null) s.teams[0].spieler = spieler0;
            if (spieler1 != null) s.teams[1].spieler = spieler1;
            for (int t = 0; t < 2; t++) s.teams[t].waren = (int[])Zahlen.Startwaren.Clone();
            s.teams[1].waren[(int)Ware.Korn]++; // Ausgleich für den zweiten Zug
            s.auftraege = s.zufall.Mische(Enum.GetValues(typeof(Auftrag)).Cast<Auftrag>().ToList()).Take(3).ToArray();
            s.auftragVon = new[] { -1, -1, -1 };
            s.amZug = s.zufall.Bis(2);
            s.teams[s.amZug].waren[(int)Ware.Korn] = Zahlen.Startwaren[(int)Ware.Korn];
            s.teams[1 - s.amZug].waren[(int)Ware.Korn] = Zahlen.Startwaren[(int)Ware.Korn] + 1;
            s.wetter = s.Wuerfelwetter();
            s.vorhersage = new[] { s.Wuerfelwetter(), s.Wuerfelwetter() };
            s.drachenHerzen = Zahlen.DrachenHerzen;
            s.neu = new List<Ereignis>();
            s.Melde(Was.SpielStart, s.amZug, text: s.Dran.name + " beginnt.");
            s.BeginneZug();
            start = s.neu; s.neu = null;
            return s;
        }

        Wetter Wuerfelwetter() => (Wetter)zufall.Bis(6);

        // ---------- Fragen ----------

        public int Ruhm(int team)
        {
            int p = 0;
            foreach (Feld f in felder)
            {
                if (f.besitzer != team) continue;
                p += (f.bau == Bauwerk.Dorf ? 1 : f.bau == Bauwerk.Burg ? 2 : 0) + f.wunder;
                if (f.land == Landschaft.Drache) p += Zahlen.RuhmBerg;
            }
            if (groesstesReich == team) p += Zahlen.RuhmReich;
            foreach (int v in auftragVon) if (v == team) p += Zahlen.RuhmAuftrag;
            return p;
        }

        public int Felder(int team) => felder.Count(f => f.besitzer == team);
        public int Ritter(int team) => felder.Where(f => f.besitzer == team).Sum(f => f.ritter);
        public int Kurs(int team) => felder.Any(f => f.besitzer == team && f.hafen) ? Zahlen.KursHafen : Zahlen.KursMarkt;
        public IEnumerable<Feld> Nachbarn(Feld f) => felder.Where(g => g.Fest && InselMacher.Benachbart(f, g));
        public bool Bezahlbar(int team, int[] kosten) { for (int i = 0; i < 4; i++) if (teams[team].waren[i] < kosten[i]) return false; return true; }

        /// <summary>Ertrag eines Felds bei diesem Wetter.</summary>
        public int Ertrag(Feld f, Wetter w)
        {
            if (f.verbrannt > 0 || f.land == Landschaft.Wasser) return 0;
            if (w == Wetter.Sturm && f.kueste) return 0;
            int n = f.land == Landschaft.Drache ? 1 : 1 + (int)f.bau;
            if ((w == Wetter.Sonne && f.land == Landschaft.Korn) || (w == Wetter.Regen && f.land == Landschaft.Wald) || (w == Wetter.Frost && f.land == Landschaft.Fels) || (w == Wetter.Sterne && f.land == Landschaft.Gold)) n++;
            return n;
        }

        public static Ware WareVon(Landschaft l) => l == Landschaft.Wald ? Ware.Holz : l == Landschaft.Fels ? Ware.Stein : l == Landschaft.Korn ? Ware.Korn : Ware.Gold;

        /// <summary>null = erlaubt, sonst der Grund als kurzer deutscher Satz.</summary>
        public string Grund(Aktion a)
        {
            if (sieger >= 0) return "Das Spiel ist vorbei";
            int t = amZug;
            Feld f = a.feld >= 0 && a.feld < felder.Count ? felder[a.feld] : null;
            Feld n = a.nach >= 0 && a.nach < felder.Count ? felder[a.nach] : null;
            int[] kosten = Zahlen.Kosten(a.tat);
            string geld = Bezahlbar(t, kosten) ? null : "Es fehlt: " + Fehlt(t, kosten);
            switch (a.tat)
            {
                case Tat.ZugEnde: return null;
                case Tat.Erschliessen:
                    if (f == null || !f.Fest) return "Kein Land";
                    if (f.land == Landschaft.Drache) return "Hier schläft der Drache";
                    if (f.besitzer >= 0) return f.besitzer == t ? "Gehört euch schon" : "Gehört dem anderen Team";
                    if (!Nachbarn(f).Any(g => g.besitzer == t)) return "Liegt nicht neben eurem Reich";
                    return geld;
                case Tat.Dorf:
                    if (f == null || f.besitzer != t) return "Nur auf eigenem Feld";
                    if (f.land == Landschaft.Drache) return "Auf dem Drachenberg baut niemand";
                    if (f.bau != Bauwerk.Nichts) return "Hier steht schon etwas";
                    if (f.verbrannt > 0) return "Das Feld ist verbrannt";
                    return geld;
                case Tat.Burg:
                    if (f == null || f.besitzer != t) return "Nur auf eigenem Feld";
                    if (f.bau != Bauwerk.Dorf) return f.bau == Bauwerk.Burg ? "Hier steht schon eine Burg" : "Erst ein Dorf bauen";
                    return geld;
                case Tat.Hafen:
                    if (f == null || f.besitzer != t) return "Nur auf eigenem Feld";
                    if (!f.kueste) return "Nur an der Küste";
                    if (f.hafen) return "Hier ist schon ein Hafen";
                    return geld;
                case Tat.Wunder:
                    if (f == null || f.besitzer != t) return "Nur auf eigenem Feld";
                    if (f.bau != Bauwerk.Burg) return "Nur bei einer Burg";
                    if (f.wunder >= Zahlen.WunderStufen) return "Das Wunder ist fertig";
                    if (f.wunder == 0 && felder.Any(g => g.besitzer == t && g.wunder > 0)) return "Euer Wunder steht schon woanders";
                    return geld;
                case Tat.Ritter:
                    if (f == null || f.besitzer != t) return "Nur auf eigenem Feld";
                    if (f.bau == Bauwerk.Nichts) return "Nur in Dorf oder Burg";
                    if (f.ritter >= Zahlen.MaxRitterJeFeld) return "Mehr Ritter passen hier nicht";
                    return geld;
                case Tat.Ziehen:
                    if (f == null || n == null || f == n || f.besitzer != t || n.besitzer != t) return "Nur zwischen eigenen Feldern";
                    if (a.anzahl < 1 || f.ritter < a.anzahl) return "Hier stehen nicht genug Ritter";
                    if (n.ritter + a.anzahl > Zahlen.MaxRitterJeFeld) return "Mehr Ritter passen dort nicht";
                    return Verbunden(f, n) ? null : "Kein Weg durch euer Reich";
                case Tat.Angriff:
                    if (f == null || n == null || f.besitzer != t) return "Von einem eigenen Feld aus";
                    if (n.besitzer == t || !n.Fest) return "Kein Ziel für einen Angriff";
                    if (n.besitzer < 0 && n.land != Landschaft.Drache) return "Freies Land könnt ihr erschließen";
                    if (!InselMacher.Benachbart(f, n)) return "Zu weit weg";
                    if (n.heimat) return "Die Heimat ist uneinnehmbar";
                    if (a.anzahl < 1 || f.ritter < a.anzahl || a.anzahl > Zahlen.MaxAngreifer) return "Dafür braucht ihr Ritter auf dem Nachbarfeld";
                    if (angriffsziel >= 0 && angriffsziel != n.nummer) return "Nur ein Angriffsziel je Zug";
                    return null;
                case Tat.Tausch:
                    if (a.gibt == a.will) return "Zwei verschiedene Waren wählen";
                    return Dran.waren[(int)a.gibt] >= Kurs(t) ? null : "Ihr braucht " + Kurs(t) + " " + Worte.Name(a.gibt);
                case Tat.Handel:
                    if (a.gibt == a.will || a.gibtMenge < 0 || a.willMenge < 0 || a.gibtMenge + a.willMenge == 0) return "Erst ein Angebot zusammenstellen";
                    if (Dran.waren[(int)a.gibt] < a.gibtMenge) return "So viel habt ihr nicht";
                    return teams[1 - t].waren[(int)a.will] < a.willMenge ? "So viel hat das andere Team nicht" : null;
                case Tat.Wetterzauber: return geld;
                case Tat.Blitz:
                    if (f == null || f.besitzer != 1 - t || f.ritter < 1) return "Nur auf ein Feld mit feindlichen Rittern";
                    return geld;
                case Tat.Drachenhorn:
                    if (drachenTeam >= 0) return "Der Drache ist gezähmt";
                    return geld;
            }
            return "Geht nicht";
        }

        public bool Erlaubt(Aktion a) => Grund(a) == null;

        string Fehlt(int team, int[] kosten)
        {
            var teile = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                int d = kosten[i] - teams[team].waren[i];
                if (d > 0) teile.Add(d + " " + Worte.Name((Ware)i));
            }
            return string.Join(", ", teile);
        }

        bool Verbunden(Feld a, Feld b)
        {
            var da = new HashSet<int> { a.nummer };
            var offen = new Queue<Feld>();
            offen.Enqueue(a);
            while (offen.Count > 0)
                foreach (Feld n in Nachbarn(offen.Dequeue()))
                    if (n.besitzer == a.besitzer && da.Add(n.nummer)) { if (n == b) return true; offen.Enqueue(n); }
            return false;
        }

        /// <summary>Alle Felder, auf denen diese Tat gerade erlaubt ist (für die Markierung auf dem Brett). Angriff und Ziehen: von = Ausgangsfeld.</summary>
        public List<int> Ziele(Tat tat, int von = -1, int anzahl = 1)
        {
            var l = new List<int>();
            foreach (Feld f in felder)
            {
                Aktion a = tat == Tat.Angriff || tat == Tat.Ziehen ? new Aktion { tat = tat, feld = von, nach = f.nummer, anzahl = anzahl } : Aktion.Baue(tat, f.nummer);
                if (Erlaubt(a)) l.Add(f.nummer);
            }
            return l;
        }

        // ---------- Taten ----------

        /// <summary>Führt die Tat aus. Leere Liste = nicht erlaubt, dann hat sich nichts geändert.</summary>
        public List<Ereignis> Tue(Aktion a)
        {
            neu = new List<Ereignis>();
            if (Grund(a) != null) { var leer = neu; neu = null; return leer; }
            int t = amZug;
            Bezahle(t, Zahlen.Kosten(a.tat));
            Feld f = a.feld >= 0 && a.feld < felder.Count ? felder[a.feld] : null;
            string wir = Dran.name;
            switch (a.tat)
            {
                case Tat.Erschliessen:
                    f.besitzer = t;
                    Melde(Was.Erschlossen, t, f.nummer, text: wir + " erschließt " + Akkusativ(f) + ".");
                    break;
                case Tat.Dorf:
                    f.bau = Bauwerk.Dorf;
                    Melde(Was.DorfGebaut, t, f.nummer, text: wir + " baut ein Dorf.");
                    break;
                case Tat.Burg:
                    f.bau = Bauwerk.Burg;
                    Melde(Was.BurgGebaut, t, f.nummer, text: wir + " baut eine Burg.");
                    break;
                case Tat.Hafen:
                    f.hafen = true;
                    Melde(Was.HafenGebaut, t, f.nummer, text: wir + " baut einen Hafen.");
                    break;
                case Tat.Wunder:
                    f.wunder++;
                    Melde(Was.WunderGebaut, t, f.nummer, f.wunder, text: wir + " baut am Wunder: Stufe " + f.wunder + " von " + Zahlen.WunderStufen + ".");
                    break;
                case Tat.Ritter:
                    f.ritter++;
                    Melde(Was.RitterAusgebildet, t, f.nummer, 1, text: wir + " bildet einen Ritter aus.");
                    break;
                case Tat.Ziehen:
                    f.ritter -= a.anzahl;
                    felder[a.nach].ritter += a.anzahl;
                    Melde(Was.RitterGezogen, t, a.nach, a.anzahl, f.nummer, wir + " verlegt " + (a.anzahl == 1 ? "einen Ritter." : a.anzahl + " Ritter."));
                    break;
                case Tat.Angriff: Kaempfe(f, felder[a.nach], a.anzahl); break;
                case Tat.Tausch:
                {
                    int kurs = Kurs(t);
                    Dran.waren[(int)a.gibt] -= kurs;
                    Dran.waren[(int)a.will]++;
                    Ereignis e = Melde(Was.Getauscht, t, text: wir + " tauscht " + kurs + " " + Worte.Name(a.gibt) + " gegen 1 " + Worte.Name(a.will) + ".");
                    e.ware = a.gibt; e.menge = kurs; e.ware2 = a.will; e.menge2 = 1;
                    break;
                }
                case Tat.Handel:
                {
                    Team o = teams[1 - t];
                    Dran.waren[(int)a.gibt] -= a.gibtMenge; o.waren[(int)a.gibt] += a.gibtMenge;
                    o.waren[(int)a.will] -= a.willMenge; Dran.waren[(int)a.will] += a.willMenge;
                    Ereignis e = Melde(Was.Gehandelt, t, text: wir + " gibt " + a.gibtMenge + " " + Worte.Name(a.gibt) + " und bekommt " + a.willMenge + " " + Worte.Name(a.will) + " von " + o.name + ".");
                    e.ware = a.gibt; e.menge = a.gibtMenge; e.ware2 = a.will; e.menge2 = a.willMenge;
                    break;
                }
                case Tat.Wetterzauber:
                    vorhersage[0] = a.wetter;
                    Melde(Was.WetterGerufen, t, text: wir + " ruft " + Worte.Name(a.wetter) + " für den nächsten Zug.").wetter = a.wetter;
                    break;
                case Tat.Blitz:
                    f.ritter--;
                    teams[1 - t].gefallen++;
                    Melde(Was.BlitzSchlag, t, f.nummer, 1, text: wir + " schleudert einen Blitz: Ein Ritter fällt.");
                    break;
                case Tat.Drachenhorn:
                    Melde(Was.HornGeblasen, t, text: wir + " bläst das Drachenhorn.");
                    Glut(Zahlen.GlutHorn);
                    break;
                case Tat.ZugEnde: BeendeZug(); break;
            }
            Pruefe();
            var fertig = neu;
            neu = null;
            return fertig;
        }

        void Bezahle(int team, int[] kosten) { for (int i = 0; i < 4; i++) teams[team].waren[i] -= kosten[i]; }

        /// <summary>Würfel der Verteidigung auf diesem Feld (für die Anzeige der Chancen). 0 = fällt ohne Kampf.</summary>
        public int Abwehrwuerfel(Feld f)
        {
            if (f.land == Landschaft.Drache && drachenTeam < 0) return Zahlen.DrachenWuerfel;
            return Math.Min(Zahlen.MaxAngreifer, f.ritter) + (int)f.bau + (f.land == Landschaft.Drache ? Zahlen.DrachenHilfe : 0);
        }

        public int Angriffswuerfel(int anzahl) => anzahl + (wetter == Wetter.Nebel ? 1 : 0);

        void Kaempfe(Feld von, Feld ziel, int anzahl)
        {
            int t = amZug;
            angriffsziel = ziel.nummer;
            bool wild = ziel.land == Landschaft.Drache && drachenTeam < 0;
            int[] an = Wirf(Angriffswuerfel(anzahl)), ab = Wirf(Abwehrwuerfel(ziel));
            int treffer = Math.Max(0, Zaehle(an, Seite.Schwert) - Zaehle(ab, Seite.Schild)), gegen = Math.Max(0, Zaehle(ab, Seite.Schwert) - Zaehle(an, Seite.Schild));
            if (ab.Length == 0) { treffer = 1; gegen = 0; }
            int tot = Math.Min(anzahl, gegen);
            von.ritter -= tot;
            teams[t].gefallen += tot;
            Ereignis e = Melde(wild ? Was.DrachenKampf : Was.Kampf, t, ziel.nummer, anzahl, von.nummer);
            e.wuerfelAngriff = an; e.wuerfelAbwehr = ab; e.verluste = tot;
            bool lebt = anzahl - tot > 0;
            if (wild)
            {
                e.verluste2 = Math.Min(drachenHerzen, treffer);
                drachenHerzen -= e.verluste2;
                e.gewonnen = drachenHerzen == 0 && lebt;
                e.text = Dran.name + " greift den Drachen an: " + e.verluste2 + (e.verluste2 == 1 ? " Treffer" : " Treffer") + ", " + Verluste(tot) + ".";
                if (drachenHerzen == 0 && !lebt) drachenHerzen = 1; // Der Drache fällt nur, wenn jemand den Berg besetzt.
            }
            else
            {
                int v = Math.Min(ziel.ritter, treffer);
                ziel.ritter -= v;
                teams[ziel.besitzer].gefallen += v;
                e.verluste2 = v;
                e.gewonnen = lebt && ziel.ritter == 0 && treffer > v || (lebt && ziel.ritter == 0 && treffer >= 1);
                e.text = Dran.name + " greift " + teams[ziel.besitzer].name + " an: " + Verluste(tot) + ", drüben " + Verluste(v) + ".";
            }
            if (e.gewonnen)
            {
                int alt = ziel.besitzer, sieger = anzahl - tot;
                von.ritter -= sieger;
                ziel.ritter = sieger;
                ziel.besitzer = t;
                Dran.erobert++;
                if (wild)
                {
                    drachenTeam = t;
                    glut = 0;
                    Dran.siegeGegenDrache++;
                    Dran.waren[(int)Ware.Gold] += 3;
                    Ereignis z = Melde(Was.DracheGezaehmt, t, ziel.nummer, sieger, von.nummer, Dran.name + " zähmt den Drachen und findet 3 Gold!");
                    z.ware = Ware.Gold; z.menge = 3;
                }
                else
                {
                    if (ziel.land == Landschaft.Drache) drachenTeam = t;
                    if (ziel.bau == Bauwerk.Burg) ziel.bau = Bauwerk.Dorf;
                    ziel.wunder = 0;
                    Ereignis z = Melde(Was.FeldErobert, t, ziel.nummer, sieger, von.nummer);
                    int beste = 0;
                    for (int i = 1; i < 4; i++) if (teams[alt].waren[i] > teams[alt].waren[beste]) beste = i;
                    if (teams[alt].waren[beste] > 0)
                    {
                        teams[alt].waren[beste]--; Dran.waren[beste]++;
                        z.ware = (Ware)beste; z.menge = 1;
                    }
                    z.text = Dran.name + " erobert " + Akkusativ(ziel) + (z.menge > 0 ? " und erbeutet 1 " + Worte.Name(z.ware) : "") + ".";
                }
            }
            if (drachenTeam < 0) Glut(Zahlen.GlutJeKampf);
        }

        static string Verluste(int n) => n == 0 ? "keine Verluste" : n == 1 ? "ein Ritter fällt" : n + " Ritter fallen";

        int[] Wirf(int n) { var w = new int[n]; for (int i = 0; i < n; i++) w[i] = (int)zufall.Wurf(); return w; }

        /// <summary>Schwerter oder Schilde in einem Wurf; Sterne zählen mit.</summary>
        public static int Zaehle(int[] wurf, Seite s) => wurf.Count(x => x == (int)s || x == (int)Seite.Stern);

        void Glut(int mehr)
        {
            glut = Math.Min(Zahlen.GlutVoll, glut + mehr);
            Melde(Was.GlutSteigt, amZug, anzahl: glut);
        }

        // ---------- Zugwechsel ----------

        void BeginneZug()
        {
            Dran.zuege++;
            angriffsziel = -1;
            drachenHerzen = Zahlen.DrachenHerzen;
            Melde(Was.ZugStart, amZug, text: "Runde " + runde + ": " + Dran.name + " ist dran.");
            Melde(Was.WetterWechsel, amZug, text: Worte.Name(wetter) + ": " + Worte.Wirkung(wetter) + ".").wetter = wetter;
            var ertrag = new int[4];
            foreach (Feld f in felder)
            {
                if (f.besitzer != amZug) continue;
                ertrag[(int)WareVon(f.land)] += Ertrag(f, wetter);
                if (f.verbrannt > 0) f.verbrannt--;
            }
            var teile = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                ertrag[i] = Math.Min(ertrag[i], Math.Max(0, Zahlen.LagerMax - Dran.waren[i]));
                Dran.waren[i] += ertrag[i];
                Dran.geerntet += ertrag[i];
                if (ertrag[i] > 0) teile.Add(ertrag[i] + " " + Worte.Name((Ware)i));
            }
            Melde(Was.Ernte, amZug, text: Dran.name + " erntet " + (teile.Count > 0 ? string.Join(", ", teile) : "nichts") + ".").ertrag = ertrag;
        }

        void BeendeZug()
        {
            Glut(Zahlen.GlutJeZug);
            if (glut >= Zahlen.GlutVoll) DrachenZorn();
            Melde(Was.ZugEnde, amZug);
            Pruefe();
            if (sieger >= 0) return;
            amZug = 1 - amZug;
            if (teams[0].zuege == teams[1].zuege) runde++;
            wetter = vorhersage[0];
            vorhersage[0] = vorhersage[1];
            vorhersage[1] = Wuerfelwetter();
            BeginneZug();
        }

        /// <summary>Der Drache trifft das Team mit mehr Ruhm, gezähmt immer den Gegner seines Herrn.</summary>
        void DrachenZorn()
        {
            glut = 0;
            int opfer = drachenTeam >= 0 ? 1 - drachenTeam : Ruhm(0) == Ruhm(1) ? amZug : Ruhm(0) > Ruhm(1) ? 0 : 1;
            Melde(Was.DracheErwacht, opfer, text: drachenTeam >= 0 ? "Der Drache fliegt für " + teams[drachenTeam].name + "!" : "Der Drache erwacht!");
            var wahl = felder.Where(f => f.besitzer == opfer && !f.heimat && f.land != Landschaft.Drache).OrderByDescending(f => (int)f.bau * 3 + f.ritter + zufall.Bis(3)).ToList();
            if (wahl.Count == 0) return;
            Feld z = wahl[0];
            teams[opfer].gefallen += z.ritter;
            int tot = z.ritter;
            z.ritter = 0;
            bool burg = z.bau == Bauwerk.Burg && z.wunder == 0;
            if (burg) z.bau = Bauwerk.Dorf;
            z.verbrannt = 2;
            Melde(Was.FeldVerbrannt, opfer, z.nummer, tot, text: "Drachenfeuer trifft " + Akkusativ(z) + " von " + teams[opfer].name + (burg ? ", aus der Burg wird ein Dorf" : "") + ". Zwei Ernten fallen aus.");
        }

        void Pruefe()
        {
            if (sieger >= 0) return;
            int a = Felder(0), b = Felder(1);
            int reich = groesstesReich;
            if (a >= Zahlen.ReichAb && a > b) reich = 0; else if (b >= Zahlen.ReichAb && b > a) reich = 1; else if (reich >= 0 && Felder(reich) < Zahlen.ReichAb) reich = -1;
            if (reich != groesstesReich)
            {
                groesstesReich = reich;
                if (reich >= 0) Melde(Was.GroesstesReich, reich, text: teams[reich].name + " hat jetzt das größte Reich.");
            }
            for (int i = 0; i < auftraege.Length; i++)
                for (int k = 0; k < 2 && auftragVon[i] < 0; k++)
                {
                    int t = k == 0 ? amZug : 1 - amZug;
                    if (!Erfuellt(auftraege[i], t)) continue;
                    auftragVon[i] = t;
                    Melde(Was.AuftragErfuellt, t, text: teams[t].name + " erfüllt den Auftrag " + Worte.Name(auftraege[i]) + ".").auftrag = auftraege[i];
                }
            for (int k = 0; k < 2 && sieger < 0; k++)
            {
                int t = k == 0 ? amZug : 1 - amZug;
                if (Ruhm(t) < Zahlen.Ziel) continue;
                sieger = t;
                Melde(Was.Sieg, t, text: teams[t].name + " gewinnt mit " + Ruhm(t) + " Ruhm!");
            }
        }

        public int Fortschritt(Auftrag a, int t)
        {
            switch (a)
            {
                case Auftrag.Kornkammer: return felder.Count(f => f.besitzer == t && f.land == Landschaft.Korn);
                case Auftrag.Holzbaron: return felder.Count(f => f.besitzer == t && f.land == Landschaft.Wald);
                case Auftrag.Steinreich: return felder.Count(f => f.besitzer == t && f.land == Landschaft.Fels);
                case Auftrag.Goldgrube: return felder.Count(f => f.besitzer == t && f.land == Landschaft.Gold);
                case Auftrag.Seefahrer: return felder.Count(f => f.besitzer == t && f.hafen);
                case Auftrag.Festung: return felder.Count(f => f.besitzer == t && f.bau == Bauwerk.Burg);
                case Auftrag.Eroberer: return teams[t].erobert;
                case Auftrag.Heerfuehrer: return Ritter(t);
                case Auftrag.Schatzkammer: return teams[t].waren[(int)Ware.Gold];
                default: return Felder(t);
            }
        }

        public static int Noetig(Auftrag a)
        {
            switch (a)
            {
                case Auftrag.Goldgrube: case Auftrag.Seefahrer: case Auftrag.Festung: case Auftrag.Eroberer: return 2;
                case Auftrag.Heerfuehrer: return 6;
                case Auftrag.Schatzkammer: return 7;
                case Auftrag.Entdecker: return 8;
                default: return 3;
            }
        }

        bool Erfuellt(Auftrag a, int t) => Fortschritt(a, t) >= Noetig(a);

        static string Akkusativ(Feld f)
        {
            switch (f.land)
            {
                case Landschaft.Wald: return "einen Wald";
                case Landschaft.Fels: return "ein Gebirge";
                case Landschaft.Korn: return "ein Kornfeld";
                case Landschaft.Gold: return "eine Goldmine";
                default: return "den Drachenberg";
            }
        }

        Ereignis Melde(Was was, int team, int feld = -1, int anzahl = 0, int von = -1, string text = "")
        {
            var e = new Ereignis { was = was, team = team, feld = feld, anzahl = anzahl, von = von, text = text, runde = runde };
            neu.Add(e);
            chronik.Add(e);
            return e;
        }
    }
}
