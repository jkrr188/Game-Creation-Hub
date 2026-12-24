using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Rausch
{
    /// „Vorstoß“: drei Straßenabschnitte nacheinander räumen und zum Nordende durchbrechen. Der erste schaut weg, die hinteren
    /// erwarten den Spieler mit einem Schweren (games/strassenrausch/missionen/s1.js)
    public class Einsatz1 : Mission
    {
        public override string Szene => Schauplatz.S1;
        List<Karte.Abschnitt> teile;
        readonly HashSet<string> gesetzt = new();

        public override void Aufbau(Einsatz M)
        {
            teile = M.Karte.Abschnitte(M.Karte.start.x);
            for (int i = 0; i < 3; i++)
            {
                string id = "a" + (i + 1);
                var ersatz = teile.Count > 0 ? teile[Mathf.Min(i, teile.Count - 1)].Mitte : M.Karte.start;
                M.Merkort(id, M.Karte.Ziel(id) ?? ersatz);
            }
            M.Merkort("ende", M.Karte.Ziel("ende") ?? Schauplatz.Nordende(M), 4);
            M.Ring("ende");
            if (M.Fortgesetzt) return; // die Phase des aktiven Ziels stellt auf, was noch fehlt
            Setze(M, 0);
            Setze(M, 1);
            M.Nach(4, () => M.Tipp("Abschüsse binnen 6 Sekunden verketten: Combo"));
            M.Nach(12, () => M.Tipp("Jede dritte Combo-Stufe heilt"));
        }
        void Setze(Einsatz M, int i)
        {
            // Gibt es weniger als drei Abschnitte, bleibt der fehlende leer und gilt als geräumt
            if (i < teile.Count && gesetzt.Add("a" + (i + 1))) Trupps.Besetze(M, teile[i], "a" + (i + 1), i > 0);
        }

        public override void Phase(string ziel, Einsatz M)
        {
            int i = ziel switch { "a1" => 0, "a2" => 1, "a3" => 2, _ => -1 };
            if (i < 0) return;
            Setze(M, i);
            if (i < 2) Setze(M, i + 1); // der nächste Abschnitt steht schon, bevor man ihn sieht
            if (M.Lebend(ziel) == 0) { M.Erfuelle(ziel); return; }
            if (i == 0) return;
            M.Heile(30);
            M.Munition();
            M.Nach(2.5f, () => M.Tipp("Leben und Munition aufgefüllt", 2));
        }
    }
}
