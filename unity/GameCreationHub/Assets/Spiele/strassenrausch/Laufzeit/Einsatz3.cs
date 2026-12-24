using Kampf;
using UnityEngine;

namespace Rausch
{
    /// „Gegenangriff“: bei Regen zur Kreuzung vorrücken, zwei Trupps in zweieinhalb Minuten zerschlagen (der zweite kommt mit zwei
    /// Schweren, sobald vom ersten nur noch zwei stehen), dann in 45 s zur Abholung (games/strassenrausch/missionen/s3.js)
    public class Einsatz3 : Mission
    {
        public override string Szene => Schauplatz.S3;
        Vector3 kreuz, nord;
        bool aktiv, zweite;

        public override void Aufbau(Einsatz M)
        {
            var teile = M.Karte.Abschnitte(M.Karte.start.x);
            kreuz = M.Karte.Ziel("kreuzung") ?? M.Karte.Ziel("vor")
                ?? (teile.Count > 0 ? new Vector3(teile[0].x, 0, teile[0].z1 + M.Karte.halb) : Plaetze.Kreuzungen(M.Karte)[0]);
            nord = M.Karte.Ziel("abholung") ?? Schauplatz.Nordende(M);
            M.Merkort("kreuzung", kreuz, 6);
            M.Merkort("abholung", nord, 5);
            M.Ring("kreuzung");
            M.Ring("abholung");
        }
        public override void Phase(string ziel, Einsatz M)
        {
            switch (ziel)
            {
                case "konter":
                    Trupps.Angriff(M, kreuz, 5, "konter");
                    aktiv = true;
                    M.Munition();
                    M.Nach(.5f, () => M.Tipp("Gegenangriff aus den Seitenstraßen!", 2.4f));
                    if (M.Lebend("konter") == 0) { aktiv = false; M.Erfuelle("konter"); } // kein Platz für einen Trupp gefunden
                    break;
                case "abholung":
                    aktiv = false;
                    M.Heile(50);
                    // Nachzügler auf halbem Weg nach Norden
                    Trupps.Angriff(M, (kreuz + nord) * .5f, 3, "nachzug");
                    M.Nach(1, () => M.Tipp("Die Abholung wartet nicht, lauf!", 2.2f));
                    break;
            }
        }
        /// Zweiter Trupp, sobald vom ersten nur noch zwei stehen: So reißt der Druck nicht ab, und die Combo auch nicht
        public override void Schritt(Einsatz M, float dt)
        {
            if (!aktiv || zweite || M.Lebend("konter") > 2) return;
            zweite = true;
            Trupps.Angriff(M, kreuz, 5, "konter", 2);
            M.Tipp("Zweiter Trupp, zwei Schwere!", 2.4f);
        }
    }
}
