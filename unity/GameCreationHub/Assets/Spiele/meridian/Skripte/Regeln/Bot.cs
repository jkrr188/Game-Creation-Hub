using System;
using System.Collections.Generic;
using System.Linq;

namespace Spiele.Meridian.Regeln
{
    /// <summary>Computergegner. <see cref="Naechste"/> liefert immer genau eine erlaubte Tat. Stufe 1 leicht, 2 normal, 3 stark (<see cref="Spieler.wer"/>).</summary>
    public static class Bot
    {
        /// <summary>Wie gern der Computer dieses Gebiet hätte. Berücksichtigt Regionen, offene Ziele, Geheimauftrag, Hauptstädte.</summary>
        static double Wert(Spielstand s, int ich, int g, int stufe)
        {
            double w = 1;
            int r = Welt.Region(g), alle = Welt.Gebiete[r].Length, unser = Welt.Gebiete[r].Count(x => s.Unser(ich, x)), feind = s.gebiete[g].besitzer;
            // Region vollmachen: je näher dran, desto wertvoller
            w += WeltDaten.Bonus[r] * Math.Pow((unser + 1.0) / alle, 2) * 1.3;
            if (unser + 1 == alle) w += WeltDaten.Bonus[r] * 0.9;
            if (stufe < 2) return w;
            if (feind >= 0)
            {
                w += 0.4;
                if (s.HatRegion(feind, r)) w += WeltDaten.Bonus[r] * 0.6;
                if (s.SterneSoll > 0) w += 0.5 * s.SterneVon(feind);
                if (s.Anzahl(feind) <= 2 && s.spieler[feind].aufstandVerbraucht) w += 2;
            }
            for (int i = 0; i < s.ziele.Count && s.sterneZumSieg > 0; i++)
            {
                if (s.zielVon[i] >= 0) continue;
                var z = (Ziel)s.ziele[i]; int soll = s.Soll(z), ist = s.Stand(z, ich); double fast = Math.Pow(Math.Min(1, (ist + 1.0) / soll), 2) * (stufe >= 3 ? 3.2 : 2.2);
                switch (z)
                {
                    case Ziel.Grossreich: case Ziel.Blitzzug: w += fast * 0.7; break;
                    case Ziel.Hauptstadtfall: if (s.gebiete[g].hauptstadtVon >= 0 && !s.Freund(ich, s.gebiete[g].hauptstadtVon)) w += stufe >= 3 ? 4.5 : 3; break;
                    case Ziel.PolZuPol: if ((r == 0 || r == Welt.Regionen - 1) && unser == 0) w += fast; break;
                    case Ziel.Weltenbummler: if (unser == 0) w += fast; break;
                    case Ziel.Seemacht: if (Welt.HatSeeweg(g)) w += fast * 0.7; break;
                    case Ziel.Vulkanfuerst: if (Welt.Vulkan(g)) w += fast; break;
                    case Ziel.Nachtjaeger: if (s.Nacht(g)) w += fast * 0.8; break;
                    case Ziel.Goliath: if (s.gebiete[g].truppen >= soll) w += 2.2; break;
                }
            }
            Geheimauftrag a = s.spieler[ich].geheim;
            if (!a.erfuellt && s.sterneZumSieg > 0)
            {
                double plus = stufe >= 3 ? 3 : 1.8;
                if (a.art == Geheimart.Region && r == a.region) w += plus * (0.4 + 0.6 * unser / alle);
                if (a.art == Geheimart.DreiOrte && Array.IndexOf(a.orte, g) >= 0) w += plus;
                if (a.art == Geheimart.Hauptstadt && g == s.spieler[a.spieler].hauptstadt) w += plus * 1.3;
            }
            if (s.gebiete[g].hauptstadtVon == ich) w += 2;
            return w;
        }

        /// <summary>Wert eines Gebiets samt dem, was danach erreichbar wird (Weg zu fernen Zielen).</summary>
        static double[] Werte(Spielstand s, int ich, int stufe)
        {
            var w = new double[Welt.Zahl];
            for (int g = 0; g < w.Length; g++) w[g] = s.Unser(ich, g) ? 0 : Wert(s, ich, g, stufe);
            if (stufe < 2) return w;
            for (int lauf = 0; lauf < 2; lauf++)
            {
                var neu = (double[])w.Clone();
                for (int g = 0; g < w.Length; g++) if (!s.Unser(ich, g)) { double m = 0; foreach (int n in Welt.Nachbarn[g]) if (!s.Unser(ich, n)) m = Math.Max(m, w[n] - 0.5 * s.gebiete[n].truppen / 3.0); neu[g] = Math.Max(w[g], w[g] * 0.75 + 0.35 * m); }
                w = neu;
            }
            return w;
        }

        /// <summary>Fremde Truppen, die dieses Gebiet angreifen könnten.</summary>
        static int Druck(Spielstand s, int ich, int g) { int n = 0; foreach (int x in Welt.Nachbarn[g]) if (s.gebiete[x].besitzer >= 0 && !s.Unser(ich, x) && s.Verbunden(g, x)) n += Math.Max(0, s.gebiete[x].truppen - 1); return n; }
        static bool Grenze(Spielstand s, int ich, int g) { foreach (int x in Welt.Nachbarn[g]) if (!s.Unser(ich, x)) return true; return false; }

        struct Plan { public int von, nach; public double wert, sieg; }

        /// <summary>Bester Angriff. extra = Truppen, die noch dazukommen könnten.</summary>
        static Plan Bester(Spielstand s, int ich, int stufe, double[] wert, int extra, double mindest, Zufall z)
        {
            var best = new Plan { von = -1, nach = -1, wert = double.MinValue };
            for (int g = 0; g < Welt.Zahl; g++)
            {
                if (s.gebiete[g].besitzer != ich) continue;
                int t = s.gebiete[g].truppen + extra;
                if (t < 3) continue;
                foreach (int n in Welt.Nachbarn[g])
                {
                    if (s.Unser(ich, n) || !s.Verbunden(g, n) || s.Ruhe(ich, s.gebiete[n].besitzer)) continue;
                    double p = Chance.Sieg(t, s.gebiete[n].truppen, s.Nacht(n), s.Bonus(n));
                    if (p < mindest) continue;
                    double rest = Chance.Rest(t, s.gebiete[n].truppen, s.Nacht(n), s.Bonus(n)), verlust = t - 1 - rest;
                    double w = wert[n] * p - verlust * 0.32 + rest * 0.06;
                    // Eine Karte je Zug ist fast geschenkt
                    if (s.zugErobert == 0) w += 1.2 * p;
                    if (stufe == 1) w += z.Eins() * 3;
                    if (w > best.wert) best = new Plan { von = g, nach = n, wert = w, sieg = p };
                }
            }
            return best;
        }

        public static Aktion Naechste(Spielstand s, Zufall z)
        {
            int ich = s.amZug, stufe = Math.Max(1, s.Dran.wer);
            double[] wert = Werte(s, ich, stufe);
            Aktion k = stufe >= 2 || z.Bis(4) == 0 ? SpieleKarte(s, ich, stufe, wert, z) : null;
            if (k != null && s.Erlaubt(k)) return k;
            Aktion a;
            switch (s.phase)
            {
                case Phase.Verstaerken: a = Verstaerke(s, ich, stufe, wert, z); break;
                case Phase.Angreifen: a = Greife(s, ich, stufe, wert, z); break;
                case Phase.Nachruecken: a = Ruecke(s, ich, wert); break;
                case Phase.Verlegen: a = Verlege(s, ich, stufe); break;
                default: return Aktion.Weiter();
            }
            if (s.Erlaubt(a)) return a;
            // Sollte nie vorkommen, hält die Partie aber sicher am Laufen
            if (s.phase == Phase.Verstaerken && s.vorrat > 0) return Aktion.Setze(s.Eigene(ich).First(), s.vorrat);
            return s.phase == Phase.Nachruecken ? Aktion.Ruecke(s.nachMin) : Aktion.Weiter();
        }

        static Aktion Verstaerke(Spielstand s, int ich, int stufe, double[] wert, Zufall z)
        {
            if (s.vorrat == 0) return Aktion.Weiter();
            List<int> rand = s.Eigene(ich).Where(g => Grenze(s, ich, g)).ToList();
            if (rand.Count == 0) return Aktion.Setze(s.Eigene(ich).First(), s.vorrat);
            // Hauptstadt und wertvolle Grenzen halten
            if (stufe >= 2)
            {
                bool bauer = s.sterneZumSieg > 0 && s.ziele.IndexOf((int)Ziel.Festungsbauer) is int f && f >= 0 && s.zielVon[f] < 0;
                int h = s.Dran.hauptstadt;
                if (s.vorrat >= Zahlen.BunkerKosten + (bauer ? 0 : 5))
                {
                    int b = rand.Where(g => !s.gebiete[g].bunker && (bauer || Druck(s, ich, g) > s.gebiete[g].truppen + 2)).OrderByDescending(g => Druck(s, ich, g) + (s.HatRegion(ich, Welt.Region(g)) ? 8 : 0)).DefaultIfEmpty(-1).First();
                    if (b >= 0 && (bauer || z.Bis(3) == 0)) return Aktion.Bunker(b);
                }
                if (h >= 0 && s.gebiete[h].besitzer == ich && Druck(s, ich, h) > s.gebiete[h].truppen * 1.6 + 1) return Aktion.Setze(h, Math.Min(s.vorrat, Math.Max(1, (int)(Druck(s, ich, h) / 1.6) - s.gebiete[h].truppen + 1)));
            }
            Plan p = Bester(s, ich, stufe, wert, s.vorrat, 0.35, z);
            if (stufe == 1 && z.Bis(2) == 0) return Aktion.Setze(rand[z.Bis(rand.Count)], Math.Max(1, s.vorrat / 2));
            if (p.von >= 0) return Aktion.Setze(p.von, s.vorrat);
            return Aktion.Setze(rand.OrderByDescending(g => Druck(s, ich, g) - s.gebiete[g].truppen).First(), Math.Max(1, (s.vorrat + 1) / 2));
        }

        static Aktion Greife(Spielstand s, int ich, int stufe, double[] wert, Zufall z)
        {
            double mindest = s.zugErobert == 0 ? 0.55 : stufe == 3 ? 0.66 : stufe == 2 ? 0.70 : 0.78;
            if (stufe == 1 && s.zugErobert >= 2 + z.Bis(2)) return Aktion.Weiter();
            if (s.luft > 0)
            {
                int von = s.Eigene(ich).OrderByDescending(g => s.gebiete[g].truppen).First();
                int nach = Enumerable.Range(0, Welt.Zahl).Where(g => !s.Unser(ich, g) && !s.Ruhe(ich, s.gebiete[g].besitzer) && s.Erlaubt(Aktion.Greife(von, g)) && Chance.Sieg(s.gebiete[von].truppen, s.gebiete[g].truppen, s.Nacht(g), s.Bonus(g)) > 0.7).OrderByDescending(g => wert[g] - s.gebiete[g].truppen * 0.4).DefaultIfEmpty(-1).First();
                if (nach >= 0) return Aktion.Stuerme(von, nach, 1);
            }
            Plan p = Bester(s, ich, stufe, wert, 0, mindest, z);
            if (p.von < 0 || p.wert < (stufe == 3 ? 0.5 : 0.8)) return Aktion.Weiter();
            return Aktion.Stuerme(p.von, p.nach, 1);
        }

        static Aktion Ruecke(Spielstand s, int ich, double[] wert)
        {
            int v = s.nachVon, n = s.nachNach;
            double hinten = Grenze(s, ich, v) ? 0.3 + Druck(s, ich, v) + (s.gebiete[v].hauptstadtVon == ich ? 3 : 0) : 0;
            double vorn = 1 + Druck(s, ich, n) + Welt.Nachbarn[n].Where(x => !s.Unser(ich, x)).Select(x => wert[x]).DefaultIfEmpty(0).Max() * 1.5;
            if (Welt.Nachbarn[n].All(x => s.Unser(ich, x))) vorn = 0.2;
            int alle = s.nachMax, mit = (int)Math.Round(alle * vorn / (vorn + hinten));
            return Aktion.Ruecke(Math.Max(s.nachMin, Math.Min(s.nachMax, mit)));
        }

        static Aktion Verlege(Spielstand s, int ich, int stufe)
        {
            if (s.verlegungen < 1) return Aktion.Weiter();
            // Größtes Heer im Hinterland an die bedrohteste Grenze
            int von = s.Eigene(ich).Where(g => s.gebiete[g].truppen > 1 && !Grenze(s, ich, g)).OrderByDescending(g => s.gebiete[g].truppen).DefaultIfEmpty(-1).First();
            if (von < 0 || stufe == 1 && s.gebiete[von].truppen < 4) return Aktion.Weiter();
            int nach = s.Verlegeziele(von).Where(g => s.gebiete[g].besitzer == ich && Grenze(s, ich, g)).OrderByDescending(g => Druck(s, ich, g) - s.gebiete[g].truppen + (s.HatRegion(ich, Welt.Region(g)) ? 4 : 0)).DefaultIfEmpty(-1).First();
            return nach < 0 ? Aktion.Weiter() : Aktion.Verlege(von, nach, s.gebiete[von].truppen - 1);
        }

        static Aktion SpieleKarte(Spielstand s, int ich, int stufe, double[] wert, Zufall z)
        {
            if (s.kartenGespielt >= Zahlen.KartenJeZug || s.Dran.karten.Count == 0 || s.phase == Phase.Nachruecken) return null;
            bool Hat(Karte k) => s.Dran.karten.Contains((int)k);
            bool voll = s.Dran.karten.Count >= Zahlen.KartenMax - 1;
            if (s.phase == Phase.Verstaerken && Hat(Karte.Nachschub))
            {
                Plan p = Bester(s, ich, stufe, wert, s.vorrat + Zahlen.NachschubTruppen, 0.5, z);
                if (p.von >= 0) return Aktion.Spiele(Karte.Nachschub, p.von);
            }
            if (s.phase == Phase.Angreifen)
            {
                Plan p = Bester(s, ich, stufe, wert, 0, 0.3, z);
                if (p.von >= 0 && p.sieg < 0.75)
                {
                    if (Hat(Karte.Sabotage) && s.gebiete[p.nach].truppen + (s.gebiete[p.nach].bunker ? 3 : 0) >= 3) return Aktion.Spiele(Karte.Sabotage, p.nach);
                    if (Hat(Karte.Verdunkelung) && !s.Nacht(p.nach) && s.gebiete[p.nach].truppen >= 3) return Aktion.Spiele(Karte.Verdunkelung, p.nach);
                }
                if (Hat(Karte.Luftlandung) && (voll || stufe >= 2))
                {
                    int von = s.Eigene(ich).OrderByDescending(g => s.gebiete[g].truppen).First(); int t = s.gebiete[von].truppen;
                    if (t >= 6 && Enumerable.Range(0, Welt.Zahl).Any(g => !s.Unser(ich, g) && wert[g] > 4.5 && !s.Ruhe(ich, s.gebiete[g].besitzer) && Welt.Weg(von, g) == -2 && Chance.Sieg(t, s.gebiete[g].truppen, s.Nacht(g), s.Bonus(g)) > 0.75)) return Aktion.Spiele(Karte.Luftlandung);
                }
            }
            if (s.phase == Phase.Verlegen)
            {
                if (Hat(Karte.Waffenruhe))
                {
                    int g = Enumerable.Range(0, s.spieler.Count).Where(x => !s.Freund(x, ich) && !s.spieler[x].raus).OrderByDescending(x => s.Eigene(ich).Sum(y => Welt.Nachbarn[y].Where(n => s.gebiete[n].besitzer == x).Sum(n => s.gebiete[n].truppen))).DefaultIfEmpty(-1).First();
                    if (g >= 0) return Aktion.Spiele(Karte.Waffenruhe, -1, g);
                }
                if (Hat(Karte.Eilmarsch) && (voll || s.Eigene(ich).Count(g => !Grenze(s, ich, g) && s.gebiete[g].truppen > 2) >= 2)) return Aktion.Spiele(Karte.Eilmarsch);
            }
            return null;
        }
    }
}
