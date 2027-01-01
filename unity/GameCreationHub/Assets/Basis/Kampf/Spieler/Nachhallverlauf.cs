using System;

namespace Kampf
{
    /// Wie sich die Welt nach einem Tod schließt und wieder öffnet. Nur Zahlen, ohne Unity (klangtest hört es durch).
    /// Ein zweiter Tod addiert sich nicht: Der stärkere Wert gewinnt und beginnt von vorn
    public sealed class Nachhallverlauf
    {
        /// Darunter bleibt es bei einem kurzen, leichten Dumpfwerden: Im Gefecht muss man Schritte und Schüsse orten können
        public const float LEICHT = .4f;
        /// Lautstärke der AudioSource bei voller Stärke. Am Ohr: Ton etwa −35 LUFS (nie schmerzhaft), Atem −30 (unter den eigenen Schritten)
        public const float TON_LAUT = .45f, ATEM_LAUT = .5f;
        const float OFFEN = 22000, ZU = 700;
        float dumpfS, dumpfT = 99, atemS, atemT = 99;

        /// Grenze des Tiefpasses in Hz · Ton im Ohr 0…1 · eigener Atem 0…1
        public float Grenze { get; private set; } = OFFEN;
        public float Ton { get; private set; }
        public float Atem { get; private set; }
        /// Filter wird gebraucht
        public bool Dumpf => Grenze < 20000;
        public bool Ruhe => !Dumpf && Ton <= 0 && Atem <= 0 && Tiefe(dumpfS, dumpfT) <= 0 && Rest(atemS, atemT, 2.5f, 4.5f) <= 0;

        public void Melde(float staerke)
        {
            float s = Math.Max(0, Math.Min(1, staerke));
            if (s <= 0) return;
            if (Hub(s) >= Tiefe(dumpfS, dumpfT)) (dumpfS, dumpfT) = (s, 0);
            if (s > LEICHT && Schwer(s) >= Rest(atemS, atemT, 2.5f, 4.5f)) (atemS, atemT) = (s, 0);
        }
        public void Schritt(float dt)
        {
            dumpfT += dt;
            atemT += dt;
            // In Oktaven gerechnet, so öffnet es sich gleichmäßig. 30 ms zum Zugehen: schnell wie ein Schlag, aber ohne Knacks
            float soll = Tiefe(dumpfS, dumpfT), ist = (float)(Math.Log(Grenze / OFFEN) / Math.Log(ZU / OFFEN));
            ist = soll > ist ? Math.Min(soll, ist + dt / .03f) : soll;
            Grenze = ist <= .003f ? OFFEN : (float)(OFFEN * Math.Pow(ZU / OFFEN, ist));
            Ton = Gleite(Ton, Rest(atemS, atemT, .8f, 3.6f), dt, 6);
            Atem = Gleite(Atem, Rest(atemS, atemT, 2.5f, 4.5f), dt, 1.3f);
        }
        static float Gleite(float ist, float soll, float dt, float hoch) => soll > ist ? Math.Min(soll, ist + dt * hoch) : soll;
        static float Schwer(float s) => Math.Max(0, (s - LEICHT) / (1 - LEICHT));
        /// Wie weit sich der Filter höchstens schließt, 0…1
        static float Hub(float s) => s < LEICHT ? s * 1.2f : .48f + .52f * (float)Math.Pow(Schwer(s), .75);
        static float Tiefe(float s, float t)
        {
            float halt = s < LEICHT ? .12f : .2f + .3f * Schwer(s), auf = s < LEICHT ? .6f : 1 + 2 * Schwer(s);
            return Hub(s) * Weich(1 - (t - halt) / auf);
        }
        static float Rest(float s, float t, float halt, float aus) => Schwer(s) * Weich(1 - (t - halt) / aus);
        static float Weich(float x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }
    }
}
