using System;
using UnityEngine;

namespace Figur
{
    /// Rechnet die Bewegung der Infizierten: schlurfen, rennen, greifen, zucken, klettern, stürzen und hochrappeln. Keine Animationsdateien,
    /// kein Zugriff auf Szene oder Transform, darum auch ohne Unity prüfbar (unity/werkzeuge/inseltest). Alles im Raum der Figur;
    /// Füße merken sich ihren Platz in der Welt, Hände hängen an weichen Federn. Aus „eigen“ entsteht für jeden ein anderer Gang.
    public class InfiziertHaltung
    {
        public enum Art { Schlurfer, Laeufer, Brocken }

        public readonly Masse m;
        public readonly Vector3[] ort = new Vector3[Masse.N];
        public readonly Quaternion[] dreh = new Quaternion[Masse.N];

        // ---------- Eingaben je Bild ----------
        public Vector3 weltOrt, tempo;
        public float weltYaw;
        /// Wohin er schaut und greift (Welt), null = er dämmert vor sich hin
        public Vector3? ziel;
        /// 0…1: Arme nach vorn, an einer Kante hochziehen
        public float greifen, klettern;
        public Func<Vector3, float> boden = p => 0;

        // ---------- Eigenheiten, einmal gewürfelt ----------
        readonly Art art;
        readonly int schlepp;
        readonly float hinken, buckel, schief, kopfSchief, armHoch0, armHoch1, takt, wiegen, wirr;

        class Fuss
        {
            public bool luft;
            public Vector3 platz, von, nach;
            public float yaw, vonYaw, nachYaw, t, dauer, heben, vonHeben, hoch;
        }
        class Hand { public Vector3 p, v; }

        readonly Fuss[] fuss = { new Fuss(), new Fuss() };
        readonly Hand[] hand = { new Hand(), new Hand() };
        Vector3 brustW, brustV, kopfW, kopfV, beckenW, beckenV, knie;
        Vector3 lokalWeich, letzterOrt, wurf;
        float zeit, phase, laufen, rennen, greift, klettert, hiebW, blickYaw, blickNick, senke, brustYaw;
        float zuckBis, hiebT = -1, sturzT = -1, liegeZeit;
        bool erst = true;
        uint zufall;

        /// Dauer des Falls, des Aufstehens in Sekunden
        const float FALL = .60f, AUF = 1.9f;
        /// Liegt oder steht gerade auf: So lange kann er weder laufen noch greifen
        public bool Liegt => sturzT >= 0;
        /// 0 steht … 1 liegt flach
        public float Boden01 { get; private set; }

        public InfiziertHaltung(Masse m, Art art, int saat)
        {
            this.m = m;
            this.art = art;
            zufall = unchecked((uint)saat * 2654435761u) | 1u;
            Z(); Z();
            schlepp = Z() < .5f ? 0 : 1;
            hinken = art == Art.Laeufer ? .25f * Z() : .25f + .75f * Z();
            buckel = art switch { Art.Laeufer => 10 + 12 * Z(), Art.Brocken => 8 + 9 * Z(), _ => 9 + 17 * Z() };
            schief = (Z() * 2 - 1) * (art == Art.Laeufer ? 5 : 9);
            kopfSchief = (Z() < .5f ? -1 : 1) * (6 + 17 * Z());
            armHoch0 = Z();
            armHoch1 = Z() < .3f ? 0 : Z(); // manche haben einen toten Arm
            takt = .92f + .16f * Z();
            wiegen = (art == Art.Brocken ? 1.35f : .8f) + .4f * Z();
            wirr = .6f + .8f * Z();
            phase = Z();
            zeit = Z() * 40;
            zuckBis = 1 + 4 * Z();
            for (int i = 0; i < Masse.N; i++) { ort[i] = m.ort[i]; dreh[i] = Quaternion.identity; }
        }

        float Z() { zufall ^= zufall << 13; zufall ^= zufall >> 17; zufall ^= zufall << 5; return (zufall & 0xffffff) / 16777216f; }
        static float Naehe(float a, float b, float k, float dt) => a + (b - a) * (1 - Mathf.Exp(-k * dt));
        static float Weich(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static float Winkel(float a) => Mathf.Repeat(a + 180, 360) - 180;
        static Quaternion Dreh(Vector3 w) { float g = w.magnitude; return g < .01f ? Quaternion.identity : Quaternion.AngleAxis(g, w / g); }
        float Lang(K k) => m.ab[(int)k].magnitude;

        // ---------- Ereignisse ----------
        /// Zuschlagen: Der Schlag sitzt nach etwa 0,3 s
        public void Greif() { if (!Liegt) hiebT = 0; }

        /// zone: 0 Rumpf, 1 Kopf, 2 Arm, 3 Bein (wie Kampf.Zone); richtung und ort in der Welt
        public void Zuck(int zone, Vector3 richtung, Vector3 wo, float staerke)
        {
            var zr = Quaternion.Euler(0, -weltYaw, 0);
            var r = zr * richtung;
            var p = zr * (wo - weltOrt);
            r.y *= .3f;
            var kipp = Vector3.Cross(Vector3.up, r);
            var drall = Vector3.up * -Mathf.Clamp(p.x * r.z * 5, -1, 1);
            float s = 250 * Mathf.Clamp(staerke, .3f, 1.8f) * (art == Art.Brocken ? .45f : 1);
            switch (zone)
            {
                case 1: kopfV += (kipp * 3.2f + drall) * s; brustV += kipp * s; break;
                case 2:
                    brustV += (kipp * .4f - Vector3.up * Mathf.Sign(p.x) * r.z * 1.6f) * s;
                    hand[p.x < 0 ? 0 : 1].v += richtung * (5.5f * staerke) + Vector3.up * 1.2f;
                    break;
                case 3: knie += new Vector3(p.x < 0 ? .16f : 0, p.x < 0 ? 0 : .16f, 0) * Mathf.Clamp(staerke, .5f, 1.4f); beckenV += (kipp * .8f - drall) * s; brustV -= kipp * s * .6f; break;
                default: brustV += (kipp * 1.6f + drall * 1.4f) * s; kopfV -= kipp * s * 1.3f; beckenV += kipp * s * .45f; knie += new Vector3(.05f, .05f, 0); break;
            }
        }

        /// Wirft ihn um; nach liegen Sekunden rappelt er sich von selbst hoch
        public void Stuerze(Vector3 richtung, float liegen = .7f)
        {
            if (Liegt) return;
            var r = Quaternion.Euler(0, -weltYaw, 0) * richtung;
            wurf = new Vector3(Mathf.Clamp(r.x, -1, 1) * .18f, 0, 0);
            sturzT = 0;
            liegeZeit = Mathf.Max(0, liegen);
            hiebT = -1;
            foreach (var h in hand) h.v += richtung * 1.5f + Vector3.up * 2;
        }
        /// Beginnt am Boden (kriecht aus Strand oder Gras) und steht nach liegen Sekunden auf
        public void Beginne(float liegen = .3f)
        {
            wurf = default;
            sturzT = FALL;
            liegeZeit = Mathf.Max(0, liegen);
            erst = true;
        }

        // ---------- Rechnen ----------
        public void Rechne(float dt)
        {
            dt = Mathf.Clamp(dt, 1e-4f, .14f);
            // weit weg wird selten gerechnet: Federn trotzdem in kleinen Schritten, sonst schwingen sie auf
            int teile = dt > .034f ? dt > .068f ? 4 : 2 : 1;
            zeit += dt;
            var zr = Quaternion.Euler(0, -weltYaw, 0);
            var lokal = zr * new Vector3(tempo.x, 0, tempo.z);
            if (Liegt) lokal = default;
            lokalWeich = Vector3.Lerp(lokalWeich, lokal, 1 - Mathf.Exp(-7 * dt));
            float v = lokal.magnitude;
            laufen = Naehe(laufen, Weich(.10f, .8f, v), 7, dt);
            rennen = Naehe(rennen, Weich(1.9f, 3.5f, v), 5, dt);
            greift = Naehe(greift, Liegt ? 0 : greifen, 5, dt);
            klettert = Naehe(klettert, Liegt ? 0 : klettern, 11, dt);
            if (hiebT >= 0 && (hiebT += dt / .85f) >= 1) hiebT = -1;
            hiebW = Naehe(hiebW, hiebT >= 0 && hiebT < .85f ? 1 : 0, 14, dt);
            if (sturzT >= 0 && (sturzT += dt) >= FALL + liegeZeit + AUF) sturzT = -1;
            for (int i = 0; i < teile; i++)
            {
                float d = dt / teile;
                Feder(ref brustW, ref brustV, 130, 12, 38, d);
                Feder(ref kopfW, ref kopfV, 170, 11, 44, d);
                Feder(ref beckenW, ref beckenV, 170, 16, 25, d);
            }
            knie *= Mathf.Exp(-4.5f * dt);
            Ticks(dt);

            // Blick
            float gy = Mathf.Sin(zeit * .37f + wirr) * 22 * (1 - laufen), gn = 8;
            if (ziel is { } z)
            {
                var d = zr * (z - weltOrt) - new Vector3(0, m.ort[(int)K.Kopf].y * .93f, 0);
                gy = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -75, 75);
                gn = Mathf.Clamp(-Mathf.Atan2(d.y, Mathf.Sqrt(d.x * d.x + d.z * d.z)) * Mathf.Rad2Deg, -40, 40);
            }
            blickYaw = Naehe(blickYaw, gy, 6, dt);
            blickNick = Naehe(blickNick, gn, 6, dt);

            Schritte(v, dt);
            Rumpf(dt);
            Arme(dt, teile);
            letzterOrt = weltOrt;
            erst = false;
        }

        static void Feder(ref Vector3 w, ref Vector3 v, float k, float d, float max, float dt)
        {
            v += (-w * k - v * d) * dt;
            w += v * dt;
            float g = w.magnitude;
            if (g > max) w *= max / g;
        }

        /// Kopf ruckt, eine Schulter fährt hoch: unregelmäßig und kurz, das macht ihn unheimlich
        void Ticks(float dt)
        {
            if ((zuckBis -= dt) > 0) return;
            zuckBis = (Z() < .35f ? .18f : 1.4f + 4.5f * Z()) / wirr;
            float s = (120 + 260 * Z()) * wirr;
            kopfV += new Vector3((Z() - .4f) * .6f, Z() - .5f, Z() < .5f ? -1 : 1) * s;
            if (Z() < .4f) brustV += new Vector3(0, Z() - .5f, Z() - .5f) * s * .8f;
            if (Z() < .5f) hand[Z() < .5f ? 0 : 1].v += new Vector3(Z() - .5f, Z() * .8f, Z() - .5f) * 2.2f;
        }

        // ---------- Füße ----------
        Vector3 Ruhe(int i)
        {
            float w = Mathf.Abs(m.ort[(int)K.FussL].x) * (art == Art.Brocken ? 1.15f : .92f), s = i == 0 ? -1 : 1;
            float vor = i == schlepp ? -.10f * hinken : .06f;
            return new Vector3(s * w + schief * .002f, 0, vor + m.ab[(int)K.ZehenL].z * .5f);
        }
        float RuheYaw(int i) => (i == 0 ? -1 : 1) * (i == schlepp ? 14 + 22 * hinken * (1 - rennen) : 9);

        void Hebe(Fuss f, float dauer)
        {
            f.luft = true;
            f.t = 0;
            f.dauer = Mathf.Max(.12f, dauer);
            f.von = f.platz;
            f.vonYaw = f.yaw;
            f.vonHeben = f.heben;
        }

        void Schritte(float v, float dt)
        {
            var W = Quaternion.Euler(0, weltYaw, 0);
            var tw = Liegt ? default : new Vector3(tempo.x, 0, tempo.z);
            bool geht = v > .18f;
            float cad = (Haltung.Takt(v) + .10f * (1 - rennen)) * takt * (art == Art.Brocken ? .86f : 1);
            float stand = Mathf.Min(.68f, Haltung.Standanteil(v) + .05f * (1 - rennen));
            if (geht) phase = Mathf.Repeat(phase + cad * dt, 1);
            for (int i = 0; i < 2; i++)
            {
                var f = fuss[i];
                bool zieht = i == schlepp;
                float schleif = zieht ? hinken * (1 - rennen) : 0;
                if (erst || Liegt)
                {   // am Boden führt Rumpf() die Füße, der Platz folgt nur
                    f.platz = weltOrt + W * Ruhe(i);
                    f.platz.y = boden(f.platz);
                    f.yaw = weltYaw + RuheYaw(i);
                    f.luft = false;
                    f.heben = f.hoch = 0;
                    continue;
                }
                // Das schlechte Bein kommt später und bleibt kürzer in der Luft
                float p = Mathf.Repeat(phase + i * .5f + (zieht ? -.06f * hinken * (1 - rennen) : 0), 1);
                if (geht)
                {
                    float weg = new Vector3(f.platz.x - weltOrt.x, 0, f.platz.z - weltOrt.z).magnitude;
                    if (!f.luft && (p >= stand && p < .96f)) Hebe(f, (1 - p) / cad);
                    else if (!f.luft && weg > .66f * m.ort[(int)K.OberschenkelL].y && !fuss[1 - i].luft) Hebe(f, .24f);
                    if (f.luft)
                    {
                        float rest = (1 - f.t) * f.dauer;
                        f.nach = weltOrt + tw * (rest + stand * .5f / cad * (zieht ? 1 - .30f * schleif : 1)) + W * Ruhe(i);
                        f.nachYaw = weltYaw + RuheYaw(i);
                    }
                }
                else if (!f.luft && !fuss[1 - i].luft)
                {   // im Stand: nachsetzen, wenn der Platz nicht mehr passt; ab und zu ein Taumelschritt
                    var soll = weltOrt + W * Ruhe(i);
                    float ab = new Vector3(f.platz.x - soll.x, 0, f.platz.z - soll.z).magnitude;
                    if (ab > .17f || Mathf.Abs(Winkel(f.yaw - weltYaw - RuheYaw(i))) > 34)
                    {
                        Hebe(f, .42f);
                        f.nach = soll + W * new Vector3((Z() - .5f) * .10f, 0, (Z() - .5f) * .12f);
                        f.nachYaw = weltYaw + RuheYaw(i);
                    }
                }
                if (f.luft)
                {
                    f.t += dt / f.dauer;
                    if (f.t >= 1)
                    {
                        f.luft = false;
                        f.platz = f.nach;
                        f.platz.y = boden(f.nach);
                        f.yaw = f.nachYaw;
                        f.heben = 0;
                        f.hoch = 0;
                    }
                    else
                    {
                        float t = f.t, w = Weich(0, 1, t);
                        f.platz = Vector3.Lerp(f.von, f.nach, w);
                        f.yaw = f.vonYaw + Winkel(f.nachYaw - f.vonYaw) * w;
                        float bogen = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 1.05f));
                        f.hoch = bogen * Mathf.Lerp(.055f, .20f, rennen) * (1 - .85f * schleif);
                        // Ferse hoch beim Abstoßen; das Schleppbein zieht die Zehen über den Boden
                        float ab = Mathf.Lerp(28, 62, rennen);
                        f.heben = Mathf.Lerp(Mathf.Lerp(f.vonHeben, ab, Weich(0, .3f, t)), -6 + 16 * schleif, Weich(.35f, .95f, t));
                        f.heben = Mathf.Max(f.heben, 34 * schleif * (1 - Weich(.75f, 1, t)));
                    }
                }
                else
                {
                    // Abrollen: je weiter die Hüfte schon vor dem Fuß ist, desto höher die Ferse
                    var hinten = Quaternion.Euler(0, -weltYaw, 0) * (weltOrt - f.platz);
                    float vorn = Vector3.Dot(hinten, lokalWeich / Mathf.Max(lokalWeich.magnitude, .1f));
                    f.heben = Naehe(f.heben, geht ? Weich(.12f, .55f, vorn) * Mathf.Lerp(30, 50, rennen) : 0, 16, dt);
                    f.hoch = 0;
                }
            }
        }

        // ---------- Rumpf, Kopf, Beine ----------
        /// Stützpunkte des Aufstehens: Zeit, Höhe des Beckens (Anteil), Becken vor, Neigung Becken, Neigung Brust
        static readonly float[,] AUFSTEHEN =
        {
            { 0, .130f, .34f, 86, 84 }, { .16f, .150f, .32f, 84, 66 }, { .42f, .430f, .16f, 66, 74 }, { .60f, .500f, .06f, 48, 66 }, { .80f, .790f, .02f, 26, 52 }, { 1, 1, 0, 0, 0 },
        };
        static void Lies(float t, out float hoch, out float vor, out float becken, out float brust)
        {
            int n = AUFSTEHEN.GetLength(0) - 1, i = 0;
            while (i < n - 1 && t > AUFSTEHEN[i + 1, 0]) i++;
            float w = Weich(AUFSTEHEN[i, 0], AUFSTEHEN[i + 1, 0], t);
            float M(int s) => Mathf.Lerp(AUFSTEHEN[i, s], AUFSTEHEN[i + 1, s], w);
            hoch = M(1); vor = M(2); becken = M(3); brust = M(4);
        }
        float fallen, aufstehen;

        void Rumpf(float dt)
        {
            fallen = 0;
            aufstehen = 1;
            Boden01 = 0;
            if (Liegt)
            {
                fallen = Mathf.Clamp01(sturzT / FALL);
                aufstehen = Mathf.Clamp01((sturzT - FALL - liegeZeit) / AUF);
                Boden01 = Mathf.Min(fallen, 1 - Weich(.3f, .9f, aufstehen));
            }
            float w = phase * Mathf.PI * 2, g = laufen, r = rennen, steh = 1 - Boden01;
            float seite = schlepp == 0 ? 1 : -1;
            float hieb = hiebT >= 0 ? Weich(.10f, .36f, hiebT) * (1 - Weich(.50f, 1, hiebT)) : 0;
            float holt = hiebT >= 0 ? Weich(0, .16f, hiebT) * (1 - Weich(.16f, .34f, hiebT)) : 0;

            // Becken: wiegt über das Standbein, knickt über dem schlechten Bein ein
            float einknick = Mathf.Max(0, Mathf.Sin(w + (schlepp == 0 ? 0 : Mathf.PI))) * hinken * (1 - r) * g;
            float hoehe = m.ort[0].y * (1 - .030f - .012f * hinken - .035f * r) - .045f * einknick;
            hoehe += Mathf.Cos(w * 2 + .5f) * Mathf.Lerp(.014f, .034f, r) * g - (knie.x + knie.y) * .55f + .10f * klettert;
            float wieg = Mathf.Sin(w) * -.042f * wiegen * g * (1 - .65f * r) + Mathf.Sin(zeit * .8f + wirr * 5) * .018f * wiegen * (1 - g);
            var b = new Vector3(wieg + seite * .012f * hinken, hoehe, .05f * hieb - .05f * holt + .02f * r);
            float schwung = Mathf.Cos(w) * Mathf.Lerp(6, 11, r) * g;
            var vor = lokalWeich * Mathf.Lerp(1.3f, 2.6f, r);
            float beckenNick = 4 + buckel * .15f + vor.z * .6f + 8 * r;
            float beckenRoll = Mathf.Sin(w) * 3.4f * wiegen * g + einknick * 6 * -seite;

            // Brust: Buckel, Vorlage beim Rennen, Schwanken in eigenem Takt
            float schwank = Mathf.Sin(zeit * 1.13f + wirr * 9) * 3.5f + Mathf.Sin(zeit * .71f) * 2.5f;
            float brustNick = 6 + buckel + vor.z + 13 * r + 9 * greift + 26 * hieb - 14 * holt + 16 * klettert + Mathf.Sin(zeit * 1.9f) * 1.6f + Mathf.Sin(w * 2) * 2 * g;
            float brustRoll = schief + schwank * (1 - .5f * r) - Mathf.Sin(w) * 5 * wiegen * g * (1 - .5f * r) - vor.x * .5f;
            brustYaw = Naehe(brustYaw, blickYaw * (.45f + .35f * greift) + (armHoch0 - armHoch1) * 14 * greift, 7, dt);

            if (Liegt)
            {
                float hB, vB, nB, nC;
                if (fallen < 1)
                {   // fällt nach vorn: Knie geben zuerst nach, dann schlägt die Brust auf
                    float k = Weich(0, .55f, fallen), f = Weich(.12f, 1, fallen * fallen);
                    hB = Mathf.Lerp(Mathf.Lerp(1, .52f, k), .13f, f); vB = .34f * f; nB = 86 * f; nC = Mathf.Lerp(buckel + 20 * k, 84, f);
                }
                else Lies(aufstehen, out hB, out vB, out nB, out nC);
                float ende = fallen < 1 ? 0 : Weich(.75f, 1, aufstehen), wackel = Mathf.Sin(zeit * 7) * 2.5f * Weich(.05f, .3f, aufstehen) * (1 - ende);
                b = Vector3.Lerp(new Vector3(wurf.x * hB * .5f + wackel * .004f, m.ort[0].y * hB, vB), b, ende);
                beckenNick = Mathf.Lerp(nB, beckenNick, ende);
                beckenRoll = Mathf.Lerp(wackel, beckenRoll, ende);
                brustNick = Mathf.Lerp(nC, brustNick, ende);
                brustRoll = Mathf.Lerp(schief * .4f + wackel * 1.6f, brustRoll, ende);
                brustYaw *= ende;
                schwung = 0;
            }
            var B = Dreh(beckenW) * Quaternion.Euler(0, -schwung, 0) * Quaternion.Euler(beckenNick, 0, beckenRoll);
            var C = Dreh(brustW) * Quaternion.Euler(0, brustYaw + schwung * .9f, 0) * Quaternion.Euler(brustNick, 0, brustRoll);

            // Reicht ein Bein nicht bis zum Boden, sinkt das Becken
            float brauch = 0;
            for (int i = 0; i < 2; i++)
            {
                var f = fuss[i];
                float L = (Lang(i == 0 ? K.UnterschenkelL : K.UnterschenkelR) + Lang(i == 0 ? K.FussL : K.FussR)) * .985f;
                var h = b + B * m.ab[(int)(i == 0 ? K.OberschenkelL : K.OberschenkelR)];
                float fehlt = Fehlt(h, Knoechel(i, out _), L);
                if (!f.luft && laufen > .3f && !Liegt) for (int n = 0; n < 5 && fehlt > .004f && f.heben < 60; n++) { f.heben += 6; fehlt = Fehlt(h, Knoechel(i, out _), L); }
                brauch = Mathf.Max(brauch, fehlt * (f.luft ? Weich(.4f, 1, f.t) : 1));
            }
            if (Liegt) brauch *= 1 - Boden01;
            senke = erst ? brauch : senke + Mathf.Clamp(Naehe(senke, brauch, brauch > senke ? 26 : 8, dt) - senke, -.8f * dt, 1.8f * dt);
            b.y -= senke;

            Setz(K.Becken, b, B);
            Haenge(K.Bauch, Quaternion.Slerp(B, C, .5f));
            Haenge(K.Brust, C);
            // Kopf: hängt schief, sucht das Ziel; am Boden hebt er sich zuletzt
            float nick = blickNick + Mathf.Lerp(10, -4, Mathf.Max(greift, r)) - 16 * hieb;
            if (Liegt) nick = Mathf.Lerp(nick, 62 - 40 * Weich(.05f, .35f, aufstehen), Boden01);
            var kopfZiel = Quaternion.Euler(nick, blickYaw * steh, 0) * Quaternion.Euler(0, 0, kopfSchief * (1 - .45f * greift) + Mathf.Sin(w) * 4 * g + schwank * .6f);
            kopfZiel = Dreh(kopfW) * kopfZiel;
            Haenge(K.Hals, Quaternion.Slerp(C, kopfZiel, .5f));
            Haenge(K.Kopf, kopfZiel);
            for (int i = 0; i < 2; i++) Bein(i);
        }

        static float Fehlt(Vector3 h, Vector3 k, float L)
        {
            float w = Mathf.Min(new Vector3(k.x - h.x, 0, k.z - h.z).magnitude, L * .96f);
            return Mathf.Max(0, h.y - k.y - Mathf.Sqrt(L * L - w * w));
        }
        void Setz(K k, Vector3 o, Quaternion q) { ort[(int)k] = o; dreh[(int)k] = q; }
        void Haenge(K k, Quaternion q) { int e = Masse.ELTERN[(int)k]; ort[(int)k] = ort[e] + dreh[e] * m.ab[(int)k]; dreh[(int)k] = q; }

        /// Knöchel aus Ballenplatz und Abrollen, im Raum der Figur
        Vector3 Knoechel(int i, out Quaternion q)
        {
            var f = fuss[i];
            var p = Quaternion.Euler(0, -weltYaw, 0) * (f.platz - weltOrt);
            float heben = f.heben, yaw = f.yaw - weltYaw, hoch = f.hoch;
            if (Liegt)
            {   // liegt: Beine nach hinten gestreckt auf den Zehen; beim Aufstehen kommt erst der gute, dann der schlechte Fuß vor
                float s = i == 0 ? -1 : 1, da = i == schlepp ? Weich(.55f, .86f, aufstehen) : Weich(.28f, .58f, aufstehen);
                float weg = fallen < 1 ? Weich(.25f, 1, fallen) : 1 - da, zug = fallen < 1 ? 0 : Mathf.Sin(Mathf.PI * da) * .07f;
                var lang = new Vector3(p.x + s * .05f, p.y, -(m.ort[(int)K.OberschenkelL].y) * .86f + .34f + (i == schlepp ? 0 : .12f));
                p = Vector3.Lerp(p, lang, weg);
                heben = Mathf.Lerp(heben, 78, weg);
                yaw = Mathf.Lerp(yaw, s * 10, weg);
                hoch += zug;
            }
            if (klettert > .01f)
            {   // Füße suchen abwechselnd Halt an der Wand
                float s = i == 0 ? 0 : Mathf.PI, k = klettert;
                p = Vector3.Lerp(p, new Vector3(p.x, p.y + .22f + .20f * Mathf.Sin(zeit * 11 + s), .20f), k);
                heben = Mathf.Lerp(heben, 40, k);
            }
            q = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(heben, 0, 0);
            var o = new Vector3(p.x, p.y + m.ort[(int)K.ZehenL].y + hoch, p.z);
            var ballen = m.ab[(int)(i == 0 ? K.ZehenL : K.ZehenR)];
            if (heben >= 0) return o - q * ballen;
            var ferse = new Vector3(0, -m.ort[(int)K.FussL].y, -.045f);
            var flach = Quaternion.Euler(0, yaw, 0);
            return o - flach * ballen + flach * ferse - q * ferse;
        }

        void Bein(int i)
        {
            K o = i == 0 ? K.OberschenkelL : K.OberschenkelR, u = o + 1, fu = o + 2, z = o + 3;
            float seite = i == 0 ? -1 : 1;
            var h = ort[0] + dreh[0] * m.ab[(int)o];
            var k = Knoechel(i, out var fq);
            // Knie zeigt nach vorn; liegt der Körper, ist „vorn“ am Boden
            var fussYaw = Quaternion.Euler(0, (fuss[i].yaw - weltYaw) * .7f, 0);
            var vorn = Quaternion.Slerp(dreh[0], fussYaw, .5f * (1 - Boden01)) * new Vector3(seite * (.10f + .25f * Boden01), 0, 1);
            Zwei(h, ref k, m.ab[(int)u], m.ab[(int)fu], vorn, out var kn, out var q1, out var q2);
            Setz(o, h, q1);
            Setz(u, kn, q2);
            Setz(fu, k, fq);
            float heb = Boden01 > .5f ? 40 : Mathf.Max(0, fuss[i].heben) * (fuss[i].luft ? .25f : 1);
            Setz(z, k + fq * m.ab[(int)z], fq * Quaternion.Euler(-heb, 0, 0));
        }

        /// Zwei Glieder von a nach b; der Knick zeigt nach pol
        static void Zwei(Vector3 a, ref Vector3 b, Vector3 r1, Vector3 r2, Vector3 pol, out Vector3 knick, out Quaternion q1, out Quaternion q2)
        {
            float l1 = r1.magnitude, l2 = r2.magnitude, max = (l1 + l2) * .9985f, min = Mathf.Abs(l1 - l2) + .03f;
            var d = b - a;
            float w = d.magnitude;
            var n = w > 1e-4f ? d / w : Vector3.down;
            if (w > max || w < min) { w = Mathf.Clamp(w, min, max); b = a + n * w; }
            float x = (l1 * l1 - l2 * l2 + w * w) / (2 * w), h = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x));
            var p = pol - n * Vector3.Dot(pol, n);
            p = p.sqrMagnitude > 1e-6f ? p.normalized : Vector3.forward;
            knick = a + n * x + p * h;
            q1 = Rahmen(knick - a, p) * Quaternion.Inverse(Rahmen(r1, Vector3.forward));
            q2 = Rahmen(b - knick, p) * Quaternion.Inverse(Rahmen(r2, Vector3.forward));
        }
        static Quaternion Rahmen(Vector3 laengs, Vector3 vorn) => Quaternion.LookRotation(laengs.normalized, vorn);

        // ---------- Arme ----------
        /// Die Hände sind Pendel in der Welt: Sie laufen dem Körper nach und schwingen über. Dadurch schlenkern die Arme von allein
        void Arme(float dt, int teile)
        {
            var C = dreh[(int)K.Brust];
            var W = Quaternion.Euler(0, weltYaw, 0);
            float w = phase * Mathf.PI * 2;
            Haenge(K.SchulterL, C * Quaternion.Euler(0, 8 * greift * armHoch0, 0));
            Haenge(K.SchulterR, C * Quaternion.Euler(0, -8 * greift * armHoch1, 0));
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1, hoch = i == 0 ? armHoch0 : armHoch1;
                K sk = i == 0 ? K.SchulterL : K.SchulterR, ok = sk + 1, uk = sk + 2, hk = sk + 3;
                var sch = ort[(int)sk] + dreh[(int)sk] * m.ab[(int)ok];
                float L = Lang(uk) + Lang(hk), gegen = w + (i == 0 ? 0 : Mathf.PI);
                // hängen: senkrecht nach unten, einer vor dem Bauch angewinkelt
                var p = new Vector3(s * (.09f + .05f * hoch), -L * (.95f - .20f * hoch * (1 - rennen)), .05f + .16f * hoch + Mathf.Sin(gegen) * .13f * laufen);
                // rennen: hinterher geschleudert, weit außen
                var renn = new Vector3(s * (.26f + .10f * Mathf.Cos(gegen * 2)), -L * (.62f - .22f * Mathf.Sin(gegen + .6f)), -.16f + .42f * Mathf.Sin(gegen));
                p = Vector3.Lerp(p, renn, rennen * (art == Art.Brocken ? .45f : 1));
                // greifen: nach dem Ziel, Hände fahren suchend auf und ab
                var hin = Quaternion.Euler(blickNick * .8f, blickYaw, 0);
                float weit = L * (.80f + .14f * hoch) + Mathf.Sin(zeit * (2.1f + wirr) + i * 2.4f) * .05f;
                var greif = hin * new Vector3(-s * .03f + Mathf.Sin(zeit * 1.7f + i * 2) * .05f, -.10f + .16f * hoch + Mathf.Sin(zeit * 2.6f * wirr + i * 1.9f) * .06f, weit);
                p = Vector3.Lerp(p, greif, greift * (.55f + .45f * hoch) * (1 - .3f * rennen));
                float fest = 60 + 90 * greift, brems = 7.5f + 7 * greift;
                if (hiebT >= 0)
                {   // beide Arme holen aus und reißen nach vorn unten
                    float hol = Weich(0, .16f, hiebT) * (1 - Weich(.18f, .32f, hiebT)), zu = Weich(.16f, .36f, hiebT) * (1 - Weich(.55f, .95f, hiebT));
                    p = Vector3.Lerp(p, hin * new Vector3(s * .22f, .24f, .10f), hol);
                    p = Vector3.Lerp(p, hin * new Vector3(-s * .10f, -.16f, L * .97f), zu);
                    fest = 420;
                    brems = 32;
                }
                if (klettert > .01f) p = Vector3.Lerp(p, new Vector3(s * .10f, L * (.55f + .22f * Mathf.Sin(zeit * 9 + i * 3)), L * .55f), klettert);
                var pos = sch + p;
                float stuetz = 0;
                if (Liegt)
                {   // Hände fangen den Sturz ab und drücken ihn wieder hoch
                    stuetz = fallen < 1 ? Weich(.35f, .9f, fallen) : 1 - Weich(.52f, .74f, aufstehen);
                    float unterm = fallen < 1 ? 1 : Weich(.05f, .30f, aufstehen);
                    var am = new Vector3(sch.x + s * Mathf.Lerp(.16f, .08f, unterm), .035f, sch.z + Mathf.Lerp(.24f, .06f, unterm));
                    pos = Vector3.Lerp(pos, am, stuetz);
                    fest = Mathf.Lerp(fest, 500, stuetz);
                    brems = Mathf.Lerp(brems, 36, stuetz);
                }
                var zw = weltOrt + W * pos;
                var h = hand[i];
                if (erst || (h.p - zw).sqrMagnitude > 4) { h.p = zw; h.v = default; }
                var mit = (weltOrt - letzterOrt) / dt; // Tempo des Körpers: gebremst wird gegen ihn, nicht gegen die Welt
                if (erst || mit.sqrMagnitude > 100) mit = default;
                for (int n = 0; n < teile; n++)
                {
                    float d = dt / teile;
                    h.v += ((zw - h.p) * fest + (mit * .85f - h.v) * brems) * d;
                    h.p += h.v * d;
                }
                var hp = Quaternion.Euler(0, -weltYaw, 0) * (h.p - weltOrt);
                hp.y = Mathf.Max(hp.y, .03f);
                // Handfläche: hängend zum Bein, greifend nach unten, am Boden flach
                float vorn = Mathf.Max(greift * (1 - .4f * rennen), hiebW);
                var finger = Vector3.Lerp(Vector3.Lerp(new Vector3(-s * .1f, -1, .25f + .5f * rennen), new Vector3(-s * .12f, .22f - .5f * (1 - hoch), 1), vorn), new Vector3(s * .25f, .02f, 1), stuetz);
                if (klettert > .01f) finger = Vector3.Lerp(finger, new Vector3(0, .8f, .6f), klettert);
                var daumen = Vector3.Lerp(Vector3.Lerp(new Vector3(0, .15f, 1), new Vector3(s, .25f, 0), Mathf.Max(vorn, klettert)), new Vector3(s, 0, .2f), stuetz);
                var hq = Quaternion.LookRotation(finger, daumen) * Quaternion.Euler(Mathf.Sin(zeit * 3.1f + i * 2) * 9, 0, 0) * Quaternion.Inverse(i == 0 ? m.griffDrehL : m.griffDrehR);
                var pol = Vector3.Lerp(new Vector3(s * .45f, -.1f, -1), new Vector3(s * .85f, -.75f, -.35f), Mathf.Max(vorn, klettert));
                pol = Vector3.Lerp(pol, new Vector3(s, .55f, -.45f), stuetz);
                Arm(sk, sch, hp, hq, pol);
            }
        }

        void Arm(K sk, Vector3 a, Vector3 ziel, Quaternion hq, Vector3 pol)
        {
            K o = sk + 1, u = sk + 2, h = sk + 3;
            Vector3 r1 = m.ab[(int)u], r2 = m.ab[(int)h];
            float l1 = r1.magnitude, l2 = r2.magnitude;
            var d = ziel - a;
            float w = Mathf.Max(d.magnitude, 1e-3f);
            var n = d / w;
            w = Mathf.Clamp(w, .13f, (l1 + l2) * .995f);
            ziel = a + n * w;
            float x = (l1 * l1 - l2 * l2 + w * w) / (2 * w), hoch = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x));
            var p = pol - n * Vector3.Dot(pol, n);
            p = p.sqrMagnitude > 1e-6f ? p.normalized : -Vector3.forward;
            var ell = a + n * x + p * hoch;
            var S = dreh[(int)sk];
            var q1 = Quaternion.FromToRotation(S * r1, ell - a) * S;
            var q2 = Quaternion.FromToRotation(q1 * r2, ziel - ell) * q1;
            // Der Unterarm nimmt die halbe Verdrehung der Hand mit
            var achse = (ziel - ell).normalized;
            var rel = hq * Quaternion.Inverse(q2);
            float grad = Winkel(2 * Mathf.Atan2(Vector3.Dot(new Vector3(rel.x, rel.y, rel.z), achse), rel.w) * Mathf.Rad2Deg);
            q2 = Quaternion.AngleAxis(grad * .5f, achse) * q2;
            Setz(o, a, q1);
            Setz(u, ell, q2);
            Setz(h, ziel, hq);
        }

        // ---------- Für Prüfungen ----------
        public Vector3 BallenWelt(int i) => weltOrt + Quaternion.Euler(0, weltYaw, 0) * ort[(int)(i == 0 ? K.ZehenL : K.ZehenR)];
        public bool AmBoden(int i) => !fuss[i].luft;
        public float Heben(int i) => fuss[i].heben;
    }
}
