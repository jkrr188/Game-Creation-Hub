using System;
using System.Collections.Generic;
using System.Linq;

namespace Spiele.Inselreiche.Regeln
{
    /// <summary>Einfacher Gegner: spielt für den Hub-Autopiloten, für Probepartien und auf Wunsch als Computer-Team.</summary>
    public static class Bot
    {
        /// <summary>Die nächste Tat des Teams am Zug. Irgendwann immer ZugEnde.</summary>
        public static Aktion Naechste(Spielstand s, Zufall z)
        {
            Aktion beste = Aktion.Beende();
            float wert = 0.5f;
            void Pruefe(Aktion a, float w)
            {
                w += z.Bis(100) * 0.004f;
                if (w > wert && s.Erlaubt(a)) { wert = w; beste = a; }
            }
            int t = s.amZug, nah = Zahlen.Ziel - s.Ruhm(t);
            int[] w4 = s.Dran.waren;
            List<Feld> eigen = s.felder.Where(f => f.besitzer == t).ToList();

            // Laufender oder lohnender Angriff
            foreach (Feld von in eigen.Where(f => f.ritter > 0))
                foreach (Feld ziel in s.Nachbarn(von).Where(n => n.besitzer != t && (n.besitzer >= 0 || n.land == Landschaft.Drache) && !n.heimat))
                {
                    int n = Math.Min(Zahlen.MaxAngreifer, von.ritter), ab = s.Abwehrwuerfel(ziel);
                    float vorteil = s.Angriffswuerfel(n) - ab * 0.9f;
                    bool wild = ziel.land == Landschaft.Drache && s.drachenTeam < 0;
                    if (wild && (von.ritter < 3 && s.drachenHerzen > 1)) continue;
                    if (vorteil < (wild ? -1.2f : 0.4f)) continue;
                    Pruefe(Aktion.Greife(von.nummer, ziel.nummer, n), 5f + vorteil + (int)ziel.bau * 2 + (ziel.land == Landschaft.Drache ? 3f : 0f));
                }
            foreach (Feld f in eigen)
            {
                Pruefe(Aktion.Baue(Tat.Wunder, f.nummer), 8f);
                Pruefe(Aktion.Baue(Tat.Burg, f.nummer), 6.5f + s.Ertrag(f, Wetter.Nebel) * 0.2f);
                Pruefe(Aktion.Baue(Tat.Dorf, f.nummer), 6f + (f.kueste ? 0f : 0.3f) + (f.land == Landschaft.Fels || f.land == Landschaft.Gold ? 0.4f : 0f));
                if (s.Kurs(t) == Zahlen.KursMarkt) Pruefe(Aktion.Baue(Tat.Hafen, f.nummer), 3f);
                int feind = s.Nachbarn(f).Count(n => n.besitzer == 1 - t || n.land == Landschaft.Drache);
                Pruefe(Aktion.Baue(Tat.Ritter, f.nummer), 1.6f + feind * 0.7f - f.ritter * 0.5f + (w4[3] > 3 ? 1.5f : 0f));
            }
            foreach (Feld f in s.felder.Where(f => f.Fest && f.besitzer < 0))
                Pruefe(Aktion.Baue(Tat.Erschliessen, f.nummer), 4.5f - eigen.Count * 0.15f + (eigen.All(e => e.land != f.land) ? 1.5f : 0f) + (f.land == Landschaft.Gold ? 0.7f : 0f));
            // Untätige Ritter an die Grenze
            foreach (Feld f in eigen.Where(f => f.ritter > 0 && !s.Nachbarn(f).Any(n => n.besitzer == 1 - t || n.land == Landschaft.Drache)))
                foreach (Feld g in eigen.Where(g => s.Nachbarn(g).Any(n => (n.besitzer == 1 - t || n.land == Landschaft.Drache) && !n.heimat)))
                    Pruefe(Aktion.Ziehe(f.nummer, g.nummer, 1), 1.2f + g.ritter * 0.3f);
            if (wert > 0.95f) return beste;

            // Tauschen: für das nächste große Ziel
            int[] plan = eigen.Any(f => f.bau == Bauwerk.Burg) && (nah <= 4 || w4.Sum() > 8) ? Zahlen.KostenWunder
                : eigen.Any(f => f.bau == Bauwerk.Nichts && f.land != Landschaft.Drache) ? Zahlen.KostenDorf : eigen.Any(f => f.bau == Bauwerk.Dorf) ? Zahlen.KostenBurg : Zahlen.KostenErschliessen;
            int kurs = s.Kurs(t);
            for (int g = 0; g < 4; g++)
                for (int w = 0; w < 4; w++)
                    if (g != w && w4[w] < plan[w] && w4[g] - kurs >= plan[g]) return Aktion.Tausche((Ware)g, (Ware)w);
            if (w4[3] >= 6)
            {
                foreach (int f in s.Ziele(Tat.Blitz)) return Aktion.Baue(Tat.Blitz, f);
            }
            return Aktion.Beende();
        }
    }
}
