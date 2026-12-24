using UnityEngine;

namespace Sternensprung
{
    /// Verfolger-Kamera: dreht sich beim Laufen sanft hinter die Figur, schaut voraus, folgt Sprüngen in der Höhe nur träge, blickt über
    /// Abgründen mehr von oben und weicht Hindernissen erst nach oben, dann nach vorn aus. Nur Rechnung, läuft auch in sterntest
    public sealed class Sicht
    {
        /// Blickrichtung mit Ausweich-Schwenk: „vorn“ auf der Tastatur ist immer da, wo man hinschaut
        public float Steuer => gier + seite;
        public float gier, neigung, abstand = 8, sichtfeld = 62;
        public Vector3 ort, blick;
        Vector3 ziel, voraus;
        float heben, seite, hebenV, seiteV, runter, handZeit = 9, siegGier, traege;
        bool neu = true, sieg;

        public void Springe(float neueGier) { gier = neueGier; neu = true; neigung = heben = seite = runter = 0; voraus = Vector3.zero; handZeit = 9; sieg = false; }
        static float Zu(float a, float b, float k, float dt) => Mathf.Lerp(a, b, 1 - Mathf.Exp(-k * dt));
        static float Winkel(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a));
        static Vector3 Richtung(float gier, float hoch) => new(-Mathf.Sin(gier) * Mathf.Cos(hoch), Mathf.Sin(hoch), -Mathf.Cos(gier) * Mathf.Cos(hoch));

        /// p = Figur (zwischengerechnet), v = ihr Tempo, dreh = Maus oder Stick in Bogenmaß dieses Bildes, boden = Höhe über Grund (negativ = Abgrund)
        public void Schritt(Welt welt, HeldWerte w, Vector3 p, Vector3 v, bool amBoden, bool dash, float boden, Vector2 dreh, bool jubel, float figurGier, float dt)
        {
            float lauf = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            float grund = Mathf.Atan2(w.hoehe, w.abstand), weit = Mathf.Sqrt(w.hoehe * w.hoehe + w.abstand * w.abstand);
            if (dreh.sqrMagnitude > 0) { handZeit = 0; traege = 0; } else handZeit += dt;
            gier += dreh.x;
            neigung = Mathf.Clamp(neigung - dreh.y, -.6f, .9f);
            if (handZeit > .9f && lauf > 1.5f && !jubel)
            {
                // Je schräger man wegläuft, desto stärker; läuft man auf die Kamera zu, bleibt sie stehen
                float d = Winkel(Mathf.Atan2(v.x, v.z) - gier);
                traege = Mathf.Min(1, traege + dt * 1.5f);
                float k = Mathf.Abs(d) > 2.4f ? 0 : w.nachfuehren * 2.2f * Mathf.Min(1, lauf / 6) * traege;
                gier += d * (1 - Mathf.Exp(-dt * k));
            }
            if (handZeit > 2.5f && !jubel) neigung = Zu(neigung, 0, 1.2f, dt);

            var kopf = p + Vector3.up * 1.15f;
            if (neu) { ziel = kopf; abstand = weit; }
            else
            {
                ziel.x = Zu(ziel.x, kopf.x, 14, dt); ziel.z = Zu(ziel.z, kopf.z, 14, dt);
                ziel.y = Zu(ziel.y, kopf.y, amBoden || kopf.y < ziel.y - 1.2f ? 6 : 2.2f, dt);
                ziel.y = Mathf.Clamp(ziel.y, kopf.y - 2.5f, kopf.y + 2.5f);
            }
            if (jubel)
            {
                if (!sieg) { sieg = true; siegGier = FreieSeite(welt, figurGier + Mathf.PI, weit); }
                gier += Winkel(siegGier - gier) * (1 - Mathf.Exp(-dt * 1.6f));
                neigung = Zu(neigung, .25f - grund, 2, dt);
            }
            bool luecke = !amBoden && !jubel && (boden > 3.2f || boden < 0) && v.y < 1;
            runter = Zu(runter, luecke ? .2f : 0, luecke ? 1.8f : 3, dt);
            float hoch = Mathf.Clamp(grund + neigung + runter, -.25f, 1.35f);
            Ausweichen(welt, hoch, weit, dt);
            hoch = Mathf.Min(1.45f, hoch + heben);
            var hin = Richtung(gier + seite, hoch);
            float frei = Mathf.Max(.9f, welt.Frei(ziel, hin, weit, .28f));
            abstand = neu ? frei : Zu(abstand, frei, frei < abstand ? 8 : 2.5f, dt);
            ort = ziel + hin * abstand;
            if (abstand > frei && welt.Abstand(ort, 1) < .2f) { abstand = frei; ort = ziel + hin * abstand; } // nie in einer Wand stehen
            var vor = lauf > .1f && !jubel ? new Vector3(v.x, 0, v.z) * (Mathf.Min(1, lauf / 8) * 1.4f / lauf) : Vector3.zero;
            voraus = neu ? Vector3.zero : new(Zu(voraus.x, vor.x, 2.5f, dt), 0, Zu(voraus.z, vor.z, 2.5f, dt));
            blick = ziel + voraus + Vector3.up * .1f;
            sichtfeld = Zu(sichtfeld, w.sicht + (dash ? 8 : 0) + Mathf.Min(6, lauf * .25f), 8, dt);
            neu = false;
        }

        /// Etwas steht im Weg: den kürzesten Schwenk suchen (nach oben oder zur Seite), der wieder freie Sicht gibt,
        /// statt bis an den Kopf heranzurücken
        void Ausweichen(Welt welt, float hoch, float weit, float dt)
        {
            if (neu) { heben = seite = hebenV = seiteV = 0; return; }
            float sollHoch = 0, sollSeite = 0, beste = Mathf.Min(welt.Frei(ziel, Richtung(gier, hoch), weit, .28f), weit) / weit;
            if (beste < .7f)
                for (int j = 0; j < 9; j++)
                {
                    float s = ((j + 1) / 2) * ((j & 1) == 0 ? .3f : -.3f);
                    for (int k = 0; k <= 5; k++)
                    {
                        float h = Mathf.Min(1.4f, hoch + k * .2f), f = welt.Frei(ziel, Richtung(gier + s, h), weit, .28f) / weit;
                        // lieber wenig schwenken, lieber dort bleiben, wo man schon ist
                        float wert = f - Mathf.Abs(s) * .22f - k * .05f - (Mathf.Abs(s - seite) + Mathf.Abs(h - hoch - heben)) * .06f;
                        if (wert > beste + .05f) { beste = wert; sollHoch = h - hoch; sollSeite = s; }
                    }
                }
            Feder(ref heben, ref hebenV, sollHoch, sollHoch > heben ? 9 : 2.5f, dt);
            Feder(ref seite, ref seiteV, sollSeite, sollSeite != 0 ? 9 : 2.5f, dt);
        }
        /// Gedämpfte Feder: läuft weich an und kommt ohne Überschwingen an, höchstens 2,6 rad/s
        static void Feder(ref float x, ref float v, float soll, float kraft, float dt)
        {
            v += (kraft * kraft * (soll - x) - 2 * kraft * v) * dt / (1 + 2 * kraft * dt);
            v = Mathf.Clamp(v, -2.6f, 2.6f);
            x += v * dt;
        }
        /// Sieg: von vorn auf die Figur schauen, wenn dort Platz ist
        float FreieSeite(Welt welt, float wunsch, float weit)
        {
            float beste = wunsch, wert = -1e9f;
            for (int k = 0; k < 24; k++)
            {
                float g = wunsch + k * Mathf.PI / 12, s = welt.Frei(ziel, Richtung(g, .25f), weit, .5f) / weit - Mathf.Abs(Winkel(g - wunsch)) * .08f;
                if (s > wert) { wert = s; beste = g; }
            }
            return beste;
        }
    }
}
