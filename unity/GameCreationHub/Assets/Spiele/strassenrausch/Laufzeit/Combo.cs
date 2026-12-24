using System;

namespace Rausch
{
    /// Verkettet Abschüsse: Wer binnen sechs Sekunden nachlegt, steigt eine Stufe (höchstens 12), jede dritte heilt.
    /// Regeln wie rausch() in games/haeuserkampf/strasse.js, dazu Punkte (Stufe × 80) wie in der freien Straßenschlacht.
    /// Kennt keine Szene, Zeit läuft nur über Tick.
    public class Combo
    {
        public const int HOECHSTENS = 12, JE_STUFE = 80, NEBENZIEL = 5, HEILT_ALLE = 3;
        public const float HEILUNG = 20;

        public struct Schlag
        {
            public int stufe, punkte;
            public bool heilt;
        }

        /// Sekunden, die eine Combo ohne neuen Abschuss hält (Regler)
        public float fenster = 6;
        /// 0 = keine Combo
        public int Stufe { get; private set; }
        public int Beste { get; private set; }
        public int Punkte { get; private set; }
        /// Punkte der laufenden Kette
        public int Kette { get; private set; }
        public float Rest { get; private set; }
        public float Rest01 => fenster > 0 ? Rest / fenster : 0;
        /// 0…1: Wie heiß läuft es? Steuert Farbe, Ton und Bild
        public float Hitze => Stufe < 2 ? 0 : Math.Min(1, (Stufe - 1) / 7f);

        public event Action<Schlag> Getroffen;
        /// Eine Kette ab ×2 ist gerissen (letzte Stufe)
        public event Action<int> Vorbei;

        public Schlag Abschuss()
        {
            Stufe = Rest > 0 ? Math.Min(HOECHSTENS, Stufe + 1) : 1;
            if (Stufe == 1) Kette = 0;
            Rest = fenster;
            Beste = Math.Max(Beste, Stufe);
            var s = new Schlag { stufe = Stufe, punkte = Stufe * JE_STUFE, heilt = Stufe % HEILT_ALLE == 0 };
            Punkte += s.punkte;
            Kette += s.punkte;
            Getroffen?.Invoke(s);
            return s;
        }

        public void Tick(float dt)
        {
            if (Rest <= 0) return;
            Rest -= dt;
            if (Rest > 0) return;
            int alt = Stufe;
            Rest = 0;
            Stufe = 0;
            if (alt >= 2) Vorbei?.Invoke(alt);
        }

        /// Neuer Einsatz; beim Fortsetzen mit den Punkten des Zwischenstands
        public void Beginne(int punkte = 0, int beste = 0)
        {
            Stufe = Kette = 0;
            Rest = 0;
            Punkte = punkte;
            Beste = beste;
        }
    }
}
