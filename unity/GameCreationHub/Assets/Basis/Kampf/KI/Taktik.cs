using UnityEngine;

namespace Kampf
{
    public enum Rolle { Keine, Feuer, Flanke, Vor, Halten }

    /// Taktik als reine Rechnung, Zahl für Zahl aus src/kit/foot/taktik.js: Rollen, Wert einer Deckung, Trefferchance, Granate.
    public static class Taktik
    {
        public const float FALL = 9.81f;
        public const float NIE = float.NegativeInfinity;

        /// Verteilt die Rollen im Trupp: einer hält nieder, ab drei Mann flankiert einer (ab fünf zwei), der Rest rückt vor.
        /// Wer unter 30 % Leben hat oder verwundet ist, hält sich zurück. Ergebnis steht in neu[i]
        public static void Rollen(System.Collections.Generic.List<Hirn> trupp, Vector3 spieler, Rolle[] neu)
        {
            int n = 0;
            float mx = 0, mz = 0;
            for (int i = 0; i < trupp.Count; i++)
            {
                neu[i] = Rolle.Keine;
                if (trupp[i].hp < trupp[i].maxHp * .3f || trupp[i].leid == Leidstand.Verwundet) { neu[i] = Rolle.Halten; continue; }
                n++;
                mx += trupp[i].ort.x;
                mz += trupp[i].ort.z;
            }
            if (n == 0) return;
            mx /= n;
            mz /= n;
            // Achse Trupp → Spieler; quer dazu liegt die Flanke
            float ax = spieler.x - mx, az = spieler.z - mz, al = Laenge(ax, az);
            if (al < .001f) al = 1;
            ax /= al;
            az /= al;
            if (n >= 2)
            {
                int best = -1;
                float wert = float.PositiveInfinity;
                for (int i = 0; i < trupp.Count; i++)
                {
                    if (neu[i] != Rolle.Keine) continue;
                    var e = trupp[i];
                    float s = (e.sieht ? 0 : 30) + Mathf.Abs(Flach(e.ort, spieler) - 22) + FeuerNeigung(e.typ);
                    if (s < wert) { wert = s; best = i; }
                }
                if (best >= 0) neu[best] = Rolle.Feuer;
            }
            for (int k = n >= 5 ? 2 : n >= 3 ? 1 : 0; k > 0; k--)
            {
                int best = -1;
                float wert = NIE;
                for (int i = 0; i < trupp.Count; i++)
                {
                    if (neu[i] != Rolle.Keine) continue;
                    var e = trupp[i];
                    float quer = Mathf.Abs((e.ort.x - mx) * -az + (e.ort.z - mz) * ax);
                    float s = quer + (e.typ == "schwer" || e.typ == "schild" || e.typ == "schuetze" ? -100 : e.typ == "sturm" ? 4 : 0);
                    if (s > wert) { wert = s; best = i; }
                }
                if (best >= 0) neu[best] = Rolle.Flanke;
            }
            for (int i = 0; i < trupp.Count; i++) if (neu[i] == Rolle.Keine) neu[i] = Rolle.Vor;
        }

        static float FeuerNeigung(string typ) => typ switch { "schwer" => -15, "schuetze" => -25, "sturm" => 15, "schild" => 15, _ => 0 };

        /// Größer ist besser, NIE = unbrauchbar: besetzt, gesperrt, andere Etage, zu weit, zu nah am Spieler,
        /// oder der Block liegt nicht zwischen Punkt und Spieler
        public static float DeckungsWert(Deckungspunkt p, Vector3 von, Vector3 spieler, Hirn ich, float zeit, bool vor, bool zurueck)
        {
            if (p.besetzt != null && p.besetzt != ich && p.besetzt.lebt) return NIE;
            if (p.gesperrtBis > zeit || Mathf.Abs(p.ort.y - von.y) > 1.5f) return NIE;
            float de = Flach(p.ort, von), dp = Flach(p.ort, spieler);
            if (de > 16 || dp < 6) return NIE;
            float jetzt = Flach(von, spieler);
            if (vor && dp > jetzt + 2 || zurueck && dp < jetzt - 2) return NIE; // nie in die falsche Richtung
            float schutz = ((spieler.x - p.ort.x) * -p.normale.x + (spieler.z - p.ort.z) * -p.normale.z) / dp;
            if (schutz < .55f) return NIE;
            float w = schutz * 6 - de - dp * .2f;
            if (vor) w += Mathf.Min(10, jetzt - dp) * 1.2f;
            if (zurueck) w += Mathf.Min(10, dp - jetzt) * 1.2f;
            return w;
        }

        /// quer = Tempo des Ziels quer zur Schusslinie (m/s), deckung 0…1, salve = wievielte seit Sichtkontakt.
        /// Die erste Salve (0) trifft nie, die zweite selten: Man sieht und hört den Beschuss, bevor er weh tut
        public static float Trefferchance(float dist, float quer, float deckung, bool unterFeuer, float genau, int salve)
        {
            if (salve < 1) return 0;
            float weit = Mathf.Clamp(1 - (dist - 8) / 62, .15f, 1);
            float p = genau * weit / (1 + Mathf.Max(0, quer) * .22f) * (1 - .6f * Mathf.Clamp01(deckung));
            p *= (unterFeuer ? .5f : 1) * (salve < 2 ? .55f : 1);
            return Mathf.Clamp(p, 0, .95f);
        }

        /// Nur wenn der Spieler länger als 4 s in derselben Deckung bleibt, die Bahn frei ist und keine Sperre läuft
        public static bool WillGranate(float sekunden, float dist, bool bahnFrei, bool sperre) => !sperre && bahnFrei && sekunden > 4 && dist >= 8 && dist <= 30;

        /// Wurfgeschwindigkeit für die Strecke d bei Flugzeit t
        public static Vector3 Wurf(Vector3 d, float t) => new(d.x / t, d.y / t + .5f * FALL * t, d.z / t);

        public static float Laenge(float x, float z) => Mathf.Sqrt(x * x + z * z);
        /// Abstand am Boden, ohne Höhe
        public static float Flach(Vector3 a, Vector3 b) => Laenge(a.x - b.x, a.z - b.z);
        /// Winkel auf −π … π
        public static float Wickle(float a) => a - 2 * Mathf.PI * Mathf.Floor((a + Mathf.PI) / (2 * Mathf.PI));
        /// Glättung unabhängig von der Schrittweite
        public static float Sanft(float von, float nach, float tempo, float dt) => von + (nach - von) * (1 - Mathf.Exp(-dt * tempo));
    }
}
