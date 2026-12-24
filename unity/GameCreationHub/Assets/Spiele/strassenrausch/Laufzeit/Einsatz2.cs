using Kampf;
using UnityEngine;

namespace Rausch
{
    /// „Kreuzung halten“: nachts 90 Sekunden Stellung gegen drei Wellen aus den Seitenstraßen, die letzte mit einem Schweren.
    /// Danach die letzten Angreifer ausschalten (games/strassenrausch/missionen/s2.js)
    public class Einsatz2 : Mission
    {
        public override string Szene => Schauplatz.S2;
        const float RADIUS = 13;
        static readonly (float ab, int n, int schwere, string text)[] WELLEN =
        {
            (8, 4, 0, "Erste Welle!"),
            (36, 4, 0, "Zweite Welle, sie kommen von den Seiten"),
            (64, 5, 1, "Letzte Welle, mit einem Schweren!"),
        };

        public override void Aufbau(Einsatz M)
        {
            var mitte = M.Karte.Ziel("kreuzung") ?? M.Karte.Ziel("halten") ?? Plaetze.Kreuzungen(M.Karte)[0];
            M.Merkort("kreuzung", mitte, RADIUS);
            M.Ring("kreuzung");
            M.Nach(3, () => M.Tipp("Gleich greifen sie an, rein in die Stellung", 2.4f));
            foreach (var w in WELLEN)
                M.Nach(w.ab, () =>
                {
                    Trupps.Angriff(M, mitte, w.n, "welle", w.schwere);
                    M.Munition();
                    M.Tipp(w.text, 2.4f);
                });
        }
        public override void Phase(string ziel, Einsatz M)
        {
            // Alle schon erledigt, wenn die Zeit um ist: Dann gibt es nichts mehr auszuschalten
            if (ziel == "rest" && M.Lebend("welle") == 0) M.Erfuelle("rest");
        }
    }
}
