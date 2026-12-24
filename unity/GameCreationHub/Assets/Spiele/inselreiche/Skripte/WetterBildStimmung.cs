using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Alles, was ein Wetter ausmacht. Zwischen zwei Stimmungen wird überblendet. Farben in Nits, Licht relativ zum Startwert der Szene.</summary>
    public struct WetterStimmung
    {
        /// <summary>Hauptlicht: Stärke, Farbtemperatur, Neigung (positiv = steiler), Drehung in Grad. Kerzen: Stärke.</summary>
        public float sonne, kelvin, neigung, drehung, kerzen;
        public Color ton;
        /// <summary>Mengen von 0 bis 1.</summary>
        public float wolken, regen, schnee, glitzer, nebel, schatten, reif, naesse, gluehwuermchen, moewen;
        /// <summary>Wolkentempo, Deckung vor dem Brett, Falltempo des Regens, Schräge des Regens, Häufigkeit von Sternschnuppen und Blitzen.</summary>
        public float tempo, durch, fall, schraege, schnuppen, blitze;
        public Color wolkeHell, wolkeDunkel, regenFarbe;

        public static WetterStimmung Von(Wetter w)
        {
            WetterStimmung s = new WetterStimmung { sonne = 1f, kelvin = 5000f, kerzen = 1f, ton = Color.white, tempo = 1f, durch = 0.07f, fall = 5.5f, regenFarbe = new Color(66f, 76f, 92f) };
            switch (w)
            {
                case Wetter.Sonne: // warmes, tiefes Licht, kleine Wolken, Möwen
                    s.sonne = 1.12f; s.kelvin = 4100f; s.neigung = -14f; s.ton = new Color(1f, 0.95f, 0.86f);
                    s.wolken = 0.26f; s.schatten = 0.42f; s.moewen = 1f; s.durch = 0.045f;
                    s.wolkeHell = new Color(104f, 90f, 68f); s.wolkeDunkel = new Color(33f, 36f, 44f);
                    break;
                case Wetter.Regen: // graue Decke, kühles, gedämpftes Licht
                    s.sonne = 0.52f; s.kelvin = 7400f; s.neigung = 12f; s.drehung = 25f; s.kerzen = 1.02f; s.ton = new Color(0.90f, 0.96f, 1f);
                    s.wolken = 0.95f; s.regen = 0.72f; s.naesse = 0.16f; s.tempo = 1.6f; s.schraege = 0.07f; s.durch = 0.035f;
                    s.wolkeHell = new Color(17f, 19f, 22f); s.wolkeDunkel = new Color(6f, 7f, 9f);
                    break;
                case Wetter.Frost: // klar und kalt
                    s.sonne = 0.95f; s.kelvin = 8600f; s.drehung = -30f; s.kerzen = 0.92f; s.ton = new Color(0.90f, 0.96f, 1f);
                    s.wolken = 0.16f; s.schnee = 0.85f; s.glitzer = 1f; s.reif = 0.62f; s.tempo = 0.5f;
                    s.wolkeHell = new Color(84f, 94f, 108f); s.wolkeDunkel = new Color(32f, 40f, 54f);
                    break;
                case Wetter.Sterne: // Mondlicht, Sternschnuppen, Glühwürmchen
                    s.sonne = 0.42f; s.kelvin = 11500f; s.neigung = 14f; s.drehung = 60f; s.kerzen = 0.95f; s.ton = new Color(0.66f, 0.82f, 1f);
                    s.wolken = 0.10f; s.gluehwuermchen = 1f; s.schnuppen = 1f; s.tempo = 0.4f;
                    s.wolkeHell = new Color(19f, 25f, 38f); s.wolkeDunkel = new Color(5f, 7f, 13f);
                    break;
                case Wetter.Sturm: // dunkle schnelle Wolken, Schrägregen, Blitze
                    s.sonne = 0.36f; s.kelvin = 8000f; s.neigung = 6f; s.drehung = 40f; s.kerzen = 1.08f; s.ton = new Color(0.84f, 0.93f, 1f);
                    s.wolken = 1f; s.regen = 1f; s.naesse = 0.24f; s.blitze = 1f; s.tempo = 5f; s.fall = 8.5f; s.schraege = 0.5f; s.durch = 0.05f;
                    s.wolkeHell = new Color(9.5f, 11f, 14f); s.wolkeDunkel = new Color(3f, 3.6f, 5.2f); s.regenFarbe = new Color(48f, 56f, 70f);
                    break;
                case Wetter.Nebel: // Morgenlicht über Schwaden
                    s.sonne = 0.80f; s.kelvin = 4600f; s.neigung = -20f; s.drehung = -25f; s.kerzen = 0.95f; s.ton = new Color(1f, 0.91f, 0.82f);
                    s.wolken = 0.12f; s.nebel = 0.88f; s.tempo = 0.6f;
                    s.wolkeHell = new Color(74f, 62f, 52f); s.wolkeDunkel = new Color(26f, 30f, 36f);
                    break;
            }
            return s;
        }

        public static WetterStimmung Misch(in WetterStimmung a, in WetterStimmung b, float t)
        {
            float M(float x, float y) => x + (y - x) * t;
            return new WetterStimmung
            {
                sonne = M(a.sonne, b.sonne), kelvin = M(a.kelvin, b.kelvin), neigung = M(a.neigung, b.neigung), drehung = M(a.drehung, b.drehung), kerzen = M(a.kerzen, b.kerzen),
                wolken = M(a.wolken, b.wolken), regen = M(a.regen, b.regen), schnee = M(a.schnee, b.schnee), glitzer = M(a.glitzer, b.glitzer), nebel = M(a.nebel, b.nebel),
                schatten = M(a.schatten, b.schatten), reif = M(a.reif, b.reif), naesse = M(a.naesse, b.naesse), gluehwuermchen = M(a.gluehwuermchen, b.gluehwuermchen), moewen = M(a.moewen, b.moewen),
                tempo = M(a.tempo, b.tempo), durch = M(a.durch, b.durch), fall = M(a.fall, b.fall), schraege = M(a.schraege, b.schraege), schnuppen = M(a.schnuppen, b.schnuppen), blitze = M(a.blitze, b.blitze),
                ton = Color.Lerp(a.ton, b.ton, t), wolkeHell = Color.Lerp(a.wolkeHell, b.wolkeHell, t), wolkeDunkel = Color.Lerp(a.wolkeDunkel, b.wolkeDunkel, t), regenFarbe = Color.Lerp(a.regenFarbe, b.regenFarbe, t)
            };
        }

        /// <summary>Farbe des Wetterzeichens beim Rufen, in Nits.</summary>
        public static Color Zeichenfarbe(Wetter w)
        {
            switch (w)
            {
                case Wetter.Sonne: return new Color(460f, 310f, 80f);
                case Wetter.Regen: return new Color(90f, 230f, 460f);
                case Wetter.Frost: return new Color(230f, 380f, 470f);
                case Wetter.Sterne: return new Color(270f, 230f, 520f);
                case Wetter.Sturm: return new Color(430f, 390f, 190f);
                default: return new Color(230f, 300f, 320f);
            }
        }
    }
}
