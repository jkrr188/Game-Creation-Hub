using System;
using UnityEngine;

namespace Sternensprung
{
    /// Pip bewegen: Haltung, Gesicht, Schal und Spross aus dem Stand des Spiels gerechnet (keine Animationsdateien).
    /// Gebaut von Editor/SternBildPip. Das Spiel ruft jedes Bild Zeige auf; Lage und Blickrichtung setzt es am Transform selbst
    public class PipBild : MonoBehaviour
    {
        // vom Baumeister gesetzt
        public Transform quetsch, dreh, koerper, kopf, spross, blattL, blattR;
        /// jeweils links (0), rechts (1)
        public Transform[] arm, unterarm, bein, fuss, auge, lidOben, lidUnten, braue;
        public SkinnedMeshRenderer mund;
        public MeshFilter schal;
        public Vector3[] knoten = new Vector3[2];

        /// Darf das Spiel setzen: Punkt in der Welt, den Pip anschaut (sonst nächster Stern)
        [NonSerialized] public Vector3? schau;
        /// Balancieren am Abgrund: 0…1, Richtung zum Abgrund im Raum der Figur
        [NonSerialized] public float rand;
        [NonSerialized] public Vector3 randRichtung = Vector3.forward;

        // Maße der Ruhelage (rechte Seite, x > 0)
        public static readonly Vector3 SCHULTER = new(.27f, .645f, 0), ELLE = new(.385f, .5f, .015f), HAND = new(.475f, .37f, .045f);
        public static readonly Vector3 HUEFTE = new(.145f, .33f, 0), KNOECHEL = new(.155f, .12f, .0f), AUGE = new(.168f, 1.02f, .272f);
        public const float MITTE = .68f, NACKEN = .74f;

        float zeit, phase, feder = 1, federV, jubelZeit, lidZeit = 2, lid, tauch, tauchV, lauf, flugZeit, giertVor, gierRest;
        bool amBoden = true, da;
        Vector3 letzterOrt, blick, tempoWelt;
        float letzteVy, kopfGier, kopfNick, munter, offen, oh, brauenHoch, brauenZorn, lidHalb, froh;
        readonly Vector3[] ober = { new(-.6f, -.8f, 0), new(.6f, -.8f, 0) }, unter = { new(-.5f, -.8f, .2f), new(.5f, -.8f, .2f) }, fussOrt = new Vector3[2];
        readonly float[] fussNick = new float[2];
        float neig, rolle, hueftGier, sprossX, sprossV, sprossZ, sprossZV;

        static float Weich(float a, float b, float k, float dt) => a + (b - a) * (1 - Mathf.Exp(-k * dt));
        static Vector3 Weich(Vector3 a, Vector3 b, float k, float dt) => a + (b - a) * (1 - Mathf.Exp(-k * dt));
        static float Glatt(float t) => t * t * (3 - 2 * t);

        public void Zeige(HeldStand s, float dt)
        {
            if (dt <= 0) return;
            dt = Mathf.Min(dt, .05f);
            zeit += dt;
            var ort = transform.position;
            if (!da || (ort - letzterOrt).sqrMagnitude > 9) { letzterOrt = ort; SchalNeu(); }
            tempoWelt = (ort - letzterOrt) / dt;
            letzterOrt = ort;
            da = true;

            // Feder fürs Stauchen und Strecken, dazu ein kurzes Einknicken beim Landen
            if (s.squash != 0) federV += s.squash * 9;
            if (s.grounded && !amBoden) tauchV -= Mathf.Clamp(-letzteVy, 0, 26) * .13f;
            federV += (-(feder - 1) * 260 - federV * 15) * dt;
            feder += federV * dt;
            tauchV += (-tauch * 210 - tauchV * 17) * dt;
            tauch = Mathf.Clamp(tauch + tauchV * dt, -.17f, .06f);
            flugZeit = s.grounded ? 0 : flugZeit + dt;
            amBoden = s.grounded;
            letzteVy = s.vy;

            Haltung(s, dt);
            Gesicht(s, dt);
            Pflanze(s, dt);
            SchalSchritt(s, dt);
        }

        // ---------- Haltung ----------
        void Haltung(HeldStand s, float dt)
        {
            float a = s.grounded ? Mathf.Clamp01(s.speed / Mathf.Max(1, s.maxSpeed)) : 0;
            lauf = Weich(lauf, a, 14, dt);
            a = lauf;
            if (s.grounded) phase += dt * (s.speed > .1f ? 4.4f + s.speed * 1.35f : 0);
            float atem = Mathf.Sin(zeit * 2.1f), still = 1 - Mathf.Clamp01(a * 4);
            float neigung = 0, roll = 0, hub = 0, gier = 0, sx = 1, sy = 1, sz = 1, spin = 0, huefte = 0;
            float schnell = 16;
            Vector3[] o = new Vector3[2], u = new Vector3[2], f = new Vector3[2];
            var fn = new float[2];
            for (int i = 0; i < 2; i++)
            {
                float q = i == 0 ? -1 : 1, p = phase + i * Mathf.PI;
                // Stehen: Arme locker neben dem Bauch, Gewicht wandert
                var o0 = new Vector3(q * .62f, -.78f + .03f * atem, .05f);
                var u0 = new Vector3(q * .42f, -.82f, .38f);
                // Laufen: runder Schritt, Arme schwingen gegengleich mit Ellbogen
                float vor = Mathf.Sin(p), heb = Mathf.Max(0, Mathf.Cos(p));
                var o1 = new Vector3(q * .62f, -.62f, -vor * .85f);
                var u1 = new Vector3(q * (.12f - .25f * Mathf.Max(0, -vor)), .12f - .55f * Mathf.Max(0, vor), .95f - .75f * Mathf.Max(0, vor));
                o[i] = Vector3.Lerp(o0, o1, a);
                u[i] = Vector3.Lerp(u0, u1, a);
                f[i] = new Vector3(0, heb * .19f, vor * .27f - .02f) * a;
                fn[i] = (-Mathf.Cos(p) * 34 + Mathf.Max(0, -vor) * 30) * a;
            }
            if (s.grounded)
            {
                neigung = 15 * a;
                hub = Mathf.Abs(Mathf.Sin(phase)) * .065f * a + atem * .006f * still;
                gier = Mathf.Sin(phase) * 9 * a;
                huefte = Mathf.Sin(phase) * -7 * a;
                roll = Mathf.Sin(phase) * 3 * a - s.neigung * .55f + Mathf.Sin(zeit * .8f) * 1.6f * still;
                if (s.ruhe > 5) Winken(s.ruhe, o, u, ref roll);
            }
            else if (s.pound == 0 && s.dash <= 0 && !s.wall)
            {
                float hoch = Mathf.Clamp01(s.vy / 6), fall = Mathf.Clamp01(-s.vy / 9), z = Mathf.Sin(zeit * 21), z2 = Mathf.Sin(zeit * 21 + 1.3f);
                // Absprung: rechte Faust hoch, ein Knie voraus. Fallen: Arme flattern, Beine strampeln
                o[1] = Vector3.Lerp(new(.82f, .42f, .1f), new(.30f, .92f, .22f), hoch);
                u[1] = Vector3.Lerp(new(.6f, .75f, .2f), new(.02f, 1, .12f), hoch);
                o[0] = Vector3.Lerp(new(-.82f, .42f, .1f), new(-.68f, -.42f, -.55f), hoch);
                u[0] = Vector3.Lerp(new(-.6f, .75f, .2f), new(-.75f, -.2f, -.5f), hoch);
                o[0] += new Vector3(-.1f, .30f * z, 0) * fall;
                o[1] += new Vector3(.1f, .30f * z2, 0) * fall;
                u[0] += new Vector3(-.25f, .35f * z2, 0) * fall;
                u[1] += new Vector3(.25f, .35f * z, 0) * fall;
                f[0] = new Vector3(0, .17f, .13f) * hoch + new Vector3(-.03f, .02f + .05f * z, .08f) * (1 - hoch);
                f[1] = new Vector3(0, -.02f, -.13f) * hoch + new Vector3(.03f, .02f - .05f * z, -.07f) * (1 - hoch);
                fn[0] = -14 * hoch + 18 * fall;
                fn[1] = 44 * hoch + 26 * fall;
                neigung = -7 * hoch + 7 * fall;
                sy = 1 + .07f * hoch + .05f * fall;
                sx = sz = 1 / Mathf.Sqrt(sy);
            }
            float salto = s.flip >= 0 ? s.flip : 0;
            if (s.flip >= 0)
            {
                // Doppelsprung: einrollen, drehen, am Ende aufgehen
                float zu = Mathf.Sin(Mathf.Clamp01(s.flip * 1.15f) * Mathf.PI);
                for (int i = 0; i < 2; i++)
                {
                    float q = i == 0 ? -1 : 1;
                    o[i] = Vector3.Lerp(o[i], new(q * .5f, -.45f, .75f), zu);
                    u[i] = Vector3.Lerp(u[i], new(-q * .35f, -.65f, .6f), zu);
                    f[i] = Vector3.Lerp(f[i], new(q * .02f, .24f, .17f), zu);
                    fn[i] = Mathf.Lerp(fn[i], -25, zu);
                }
                sy = Mathf.Lerp(sy, .88f, zu);
                sx = sz = Mathf.Lerp(sx, 1.05f, zu);
                schnell = 24;
            }
            if (s.wall)
            {
                // an der Wand: eine Hand bremst, Füße gegen die Wand
                int w = s.wallSide > 0 ? 1 : 0;
                float q = w == 1 ? 1 : -1;
                o[w] = new(q * .75f, .72f, .1f); u[w] = new(q * .55f, .85f, .05f);
                o[1 - w] = new(-q * .8f, -.05f, .25f); u[1 - w] = new(-q * .6f, .55f, .3f);
                f[0] = new(q * .10f, .13f, .06f); f[1] = new(q * .10f, .03f, -.05f);
                roll = -q * 9; neigung = -5;
            }
            if (s.skid && s.grounded)
            {
                o[0] = new(-.9f, .15f, -.25f); o[1] = new(.9f, .15f, -.25f);
                u[0] = new(-.7f, .6f, .2f); u[1] = new(.7f, .6f, .2f);
                f[0] = new(0, .02f, .27f); f[1] = new(0, 0, .13f);
                fn[0] = fn[1] = -24;
                neigung = -21; hub = -.03f; huefte = 0;
            }
            if (rand > 0 && s.grounded && a < .3f)
            {
                // Balancieren: Arme rudern, Körper kippt zum Abgrund und zurück
                float w = zeit * 9.5f, k = Mathf.Clamp01(rand) * (1 - a * 3);
                for (int i = 0; i < 2; i++)
                {
                    float q = i == 0 ? -1 : 1, e = w + i * 1.1f;
                    o[i] = Vector3.Lerp(o[i], new(q * .9f, .10f + .55f * Mathf.Sin(e), .5f * Mathf.Cos(e)), k);
                    u[i] = Vector3.Lerp(u[i], new(q * .8f, .25f + .7f * Mathf.Sin(e - .5f), .6f * Mathf.Cos(e - .5f)), k);
                }
                float kipp = (5 + 6 * Mathf.Sin(zeit * 3.4f)) * k;
                neigung += kipp * randRichtung.z;
                roll -= kipp * randRichtung.x;
                f[0] = new Vector3(0, .05f * Mathf.Max(0, Mathf.Sin(zeit * 6.8f)), 0) * k;
                hub -= .02f * k;
            }
            if (s.dash > 0)
            {
                neigung = 62; schnell = 30;
                o[0] = new(-.5f, -.72f, -.5f); o[1] = new(.5f, -.72f, -.5f);
                u[0] = new(-.35f, -.8f, -.5f); u[1] = new(.35f, -.8f, -.5f);
                f[0] = new(-.02f, .05f, -.12f); f[1] = new(.02f, .05f, -.2f);
                fn[0] = fn[1] = 48;
                sy = 1.16f; sx = sz = .92f;
            }
            if (s.pound == 1)
            {
                spin = zeit * 1500; schnell = 34;
                for (int i = 0; i < 2; i++) { float q = i == 0 ? -1 : 1; o[i] = new(q * .55f, -.3f, .7f); u[i] = new(-q * .5f, -.2f, .7f); f[i] = new(0, .21f, .08f); }
                sx = sz = 1.06f; sy = .88f; neigung = 0;
            }
            if (s.pound == 2)
            {
                schnell = 34;
                for (int i = 0; i < 2; i++) { float q = i == 0 ? -1 : 1; o[i] = new(q * .55f, .8f, 0); u[i] = new(q * .2f, 1, .05f); f[i] = new(-q * .03f, -.03f, .02f); fn[i] = 0; }
                sy = 1.2f; sx = sz = .91f; neigung = 0;
            }
            jubelZeit = s.happy > 0 ? jubelZeit + dt : 0;
            if (s.happy > 0)
            {
                // Jubel: zwei Hüpfer, Arme hoch, eine Drehung
                float h = Mathf.Abs(Mathf.Sin(jubelZeit * 7.5f)), w = Mathf.Sin(jubelZeit * 15);
                for (int i = 0; i < 2; i++)
                {
                    float q = i == 0 ? -1 : 1;
                    o[i] = new(q * (.62f + .10f * w), .8f, .08f); u[i] = new(q * (.25f - .25f * w), 1, .1f);
                    f[i] = new(q * .05f * h, .05f * h, -.05f * h * q); fn[i] = 28 * h;
                }
                hub = h * .24f; sy = 1 + .10f * h - .10f * (1 - h) * Mathf.Clamp01(jubelZeit * 8); sx = sz = 1 / Mathf.Sqrt(sy);
                spin = Glatt(Mathf.Clamp01(jubelZeit / .85f)) * 360;
                neigung = -6;
            }

            neig = Weich(neig, neigung, schnell, dt);
            rolle = Weich(rolle, roll, 11, dt);
            hueftGier = Weich(hueftGier, gier, 20, dt);
            float k0 = Mathf.Clamp(feder, .6f, 1.5f);
            // Volumen bleibt: wird Pip flach, wird er breit
            float yy = k0 * sy, xz = 1 / Mathf.Sqrt(k0);
            quetsch.localScale = new(xz * sx, yy, xz * sz);
            dreh.localPosition = new(0, MITTE + hub, 0);
            dreh.localRotation = Quaternion.Euler(salto * 360, spin, 0);
            koerper.localPosition = new(0, HUEFTE.y - MITTE + tauch, 0);
            koerper.localRotation = Quaternion.Euler(neig, hueftGier, rolle);

            for (int i = 0; i < 2; i++)
            {
                float q = i == 0 ? -1 : 1;
                ober[i] = Weich(ober[i], o[i], schnell, dt);
                unter[i] = Weich(unter[i], u[i], schnell * .85f, dt);
                fussOrt[i] = Weich(fussOrt[i], f[i], schnell * 1.4f, dt);
                fussNick[i] = Weich(fussNick[i], fn[i], schnell * 1.3f, dt);
                Vector3 r1 = Spiegel(ELLE - SCHULTER, q), r2 = Spiegel(HAND - ELLE, q);
                arm[i].localRotation = Quaternion.FromToRotation(r1, ober[i]);
                unterarm[i].localRotation = Quaternion.Inverse(arm[i].localRotation) * Quaternion.FromToRotation(r2, unter[i]);

                // Fuß im Raum von „Dreh“, Bein zielt vom Hüftpunkt darauf und wird passend lang
                var ziel = Spiegel(KNOECHEL, q) + fussOrt[i];
                ziel.y -= MITTE;
                if (s.dash > 0 || !s.grounded) ziel = Vector3.Lerp(ziel, koerper.localPosition + koerper.localRotation * (Spiegel(KNOECHEL - new Vector3(0, HUEFTE.y, 0), q) + fussOrt[i]), .85f);
                else ziel.y -= hub * (s.happy > 0 ? 0 : .8f);
                fuss[i].localPosition = ziel;
                fuss[i].localRotation = Quaternion.Euler(fussNick[i] + (s.grounded ? 0 : neig * .7f), q * 7, 0);
                var h = koerper.localPosition + koerper.localRotation * Spiegel(new(HUEFTE.x, 0, 0), q);
                var d = ziel - h;
                var ruhe = Spiegel(KNOECHEL - HUEFTE, q);
                bein[i].localPosition = h;
                bein[i].localRotation = Quaternion.FromToRotation(ruhe, d);
                bein[i].localScale = new(1, Mathf.Clamp(d.magnitude / ruhe.magnitude, .3f, 1.9f), 1);
            }
        }
        static Vector3 Spiegel(Vector3 v, float q) => new(v.x * q, v.y, v.z);

        /// Steht Pip lange still: umschauen, winken, wippen
        void Winken(float ruhe, Vector3[] o, Vector3[] u, ref float roll)
        {
            float t = Mathf.Repeat(ruhe - 5, 9);
            if (t > 2.6f) return;
            float k = Glatt(Mathf.Clamp01(t * 4)) * Glatt(Mathf.Clamp01((2.6f - t) * 4)), w = Mathf.Sin(t * 13);
            o[1] = Vector3.Lerp(o[1], new(.8f, .55f, .15f), k);
            u[1] = Vector3.Lerp(u[1], new(.18f + .45f * w, 1, .15f), k);
            roll += 5 * k;
        }

        // ---------- Gesicht ----------
        void Gesicht(HeldStand s, float dt)
        {
            // Wohin schauen? Vorgabe des Spiels, sonst nächster Stern vor der Nase, sonst geradeaus mit Umherblicken
            var ziel = Blickziel(s);
            blick = Weich(blick, ziel, 7, dt);
            float gier = Mathf.Clamp(Mathf.Atan2(blick.x, Mathf.Max(.2f, blick.z)) * Mathf.Rad2Deg, -65, 65);
            float nick = Mathf.Clamp(-Mathf.Atan2(blick.y, new Vector2(blick.x, blick.z).magnitude + .01f) * Mathf.Rad2Deg, -42, 32);
            kopfGier = Weich(kopfGier, gier * .62f, 8, dt);
            kopfNick = Weich(kopfNick, nick * .55f, 8, dt);
            // Kopf gleicht die Neigung des Körpers teilweise aus und hinkt der Drehung nach
            kopf.localRotation = Quaternion.Euler(kopfNick - neig * (s.dash > 0 ? .62f : .55f), kopfGier - hueftGier * .7f, -rolle * .5f + Mathf.Sin(zeit * .9f) * 1.5f);
            float ax = Mathf.Clamp(nick - kopfNick, -20, 18), ay = Mathf.Clamp(gier - kopfGier, -24, 24);

            bool faellt = !s.grounded && s.vy < -9 && s.pound == 0, freut = s.happy > 0, kraft = s.pound > 0 || s.dash > 0, steigt = !s.grounded && s.vy > 2;
            froh = Weich(froh, freut ? 1 : s.ruhe > 5 && Mathf.Repeat(s.ruhe - 5, 9) < 2.6f ? .75f : 0, 12, dt);
            offen = Weich(offen, freut ? 1 : steigt ? .75f : s.skid ? .3f : lauf * .22f, 14, dt);
            oh = Weich(oh, faellt || rand > .3f && s.grounded ? 1 : 0, 14, dt);
            brauenHoch = Weich(brauenHoch, faellt || rand > .3f ? 1 : steigt || freut ? .6f : 0, 12, dt);
            brauenZorn = Weich(brauenZorn, kraft ? 1 : s.skid ? .5f : 0, 16, dt);
            lidHalb = Weich(lidHalb, kraft ? .42f : faellt ? -.15f : 0, 14, dt);

            lidZeit -= dt;
            if (lidZeit <= 0) { lid = .15f; lidZeit = Mathf.Repeat(zeit * 7.13f, 1) < .2f ? .28f : 1.8f + Mathf.Repeat(zeit * 3.77f, 2.6f); }
            lid = Mathf.Max(0, lid - dt);
            float zu = Mathf.Max(Mathf.Sin(Mathf.Clamp01(lid / .15f) * Mathf.PI), lidHalb);
            for (int i = 0; i < 2; i++)
            {
                float q = i == 0 ? -1 : 1;
                auge[i].localRotation = Quaternion.Euler(ax, ay - q * 5, 0);
                lidOben[i].localRotation = Quaternion.Euler(Mathf.LerpUnclamped(-54, 30, zu) + froh * 6, 0, q * brauenZorn * 13);
                lidUnten[i].localRotation = Quaternion.Euler(Mathf.Lerp(62, 26, Mathf.Max(Mathf.Clamp01(zu), 0) * .75f + froh * .95f), 0, 0);
                braue[i].localPosition = BRAUE(q) + new Vector3(-q * .012f * brauenZorn, .035f * brauenHoch - .03f * brauenZorn - .02f * Mathf.Clamp01(zu) + .012f * froh, 0);
                braue[i].localRotation = Quaternion.Euler(0, q * 20, q * (-8 + 24 * brauenZorn - 13 * brauenHoch));
            }
            if (mund)
            {
                mund.SetBlendShapeWeight(0, Mathf.Clamp01(offen * (1 - oh)) * 100);
                mund.SetBlendShapeWeight(1, oh * 100);
            }
        }
        public static Vector3 BRAUE(float q) => new(q * .185f, 1.243f - NACKEN, .272f);

        Vector3 Blickziel(HeldStand s)
        {
            Vector3 ziel = new(0, 0, 4);
            var augen = kopf.position + Vector3.up * .28f;
            if (schau is { } p) ziel = transform.InverseTransformPoint(p) - transform.InverseTransformPoint(augen);
            else
            {
                float best = 15 * 15;
                foreach (var m in SternMarke.alle)
                {
                    if (!m) continue;
                    var d = m.transform.position - augen;
                    float q = d.sqrMagnitude;
                    if (q > best || q < .3f) continue;
                    var l = transform.InverseTransformDirection(d);
                    if (l.z < -.15f * Mathf.Sqrt(q)) continue;
                    best = q;
                    ziel = l;
                }
                if (best > 220 && s.grounded && s.ruhe > 1.5f)
                    ziel = new(Mathf.Sin(zeit * .55f) * 2.6f * Mathf.Clamp01(Mathf.Sin(zeit * .31f) * 3), .35f * Mathf.Sin(zeit * .4f), 4);
            }
            // beim Fallen zum Boden, am Rand in die Tiefe
            if (!s.grounded && s.vy < -10) ziel = new(0, -3, 3);
            if (rand > .3f && s.grounded) ziel = randRichtung * 2 + Vector3.down * 2.2f;
            return ziel.normalized * 4;
        }

        // ---------- Spross ----------
        void Pflanze(HeldStand s, float dt)
        {
            var v = transform.InverseTransformDirection(tempoWelt);
            float zielX = Mathf.Clamp(-v.z * 4.2f, -48, 30), zielZ = Mathf.Clamp(v.x * 4 + rolle, -40, 40);
            sprossV += ((zielX - sprossX) * 95 - sprossV * 6.5f + s.squash * 900) * dt;
            sprossX = Mathf.Clamp(sprossX + sprossV * dt, -70, 60);
            sprossZV += ((zielZ - sprossZ) * 95 - sprossZV * 6.5f) * dt;
            sprossZ = Mathf.Clamp(sprossZ + sprossZV * dt, -55, 55);
            spross.localRotation = Quaternion.Euler(sprossX + 3 * Mathf.Sin(zeit * 2.7f), 0, sprossZ + 4 * Mathf.Sin(zeit * 1.9f));
            // Blätter klappen beim Steigen an und beim Fallen auf
            float auf = Mathf.Clamp(-v.y * 3.2f, -34, 46) + sprossV * .012f + 3 * Mathf.Sin(zeit * 3.3f);
            blattL.localRotation = Quaternion.Euler(0, 0, -auf);
            blattR.localRotation = Quaternion.Euler(0, 0, auf);
        }

        // ---------- Schal ----------
        const int GLIEDER = 11, ECKEN = 8;
        const float GLIED = .062f, BREIT = .072f, DICK = .017f;
        static readonly int[] LANG = { 11, 8 };
        readonly Vector3[,] punkt = new Vector3[2, GLIEDER + 1], alt = new Vector3[2, GLIEDER + 1];
        Mesh netz;
        Vector3[] sv, sn;

        Vector3 Anker(int k) => koerper.TransformPoint(knoten[k]);
        void SchalNeu()
        {
            if (!koerper) return;
            for (int k = 0; k < 2; k++) for (int i = 0; i <= GLIEDER; i++)
                punkt[k, i] = alt[k, i] = Anker(k) + (transform.up * -.8f - transform.forward * .45f) * (GLIED * i);
        }

        void SchalSchritt(HeldStand s, float dt)
        {
            if (!schal) return;
            // feste Teilschritte, damit der Schal bei jeder Bildrate gleich weht
            int n = Mathf.Clamp(Mathf.CeilToInt(dt * 120), 1, 6);
            float h = dt / n, h2 = h * h;
            for (int m = 0; m < n; m++) for (int k = 0; k < 2; k++)
            {
                punkt[k, 0] = Anker(k);
                for (int i = 1; i <= GLIEDER; i++)
                {
                    var p = punkt[k, i];
                    var v = (p - alt[k, i]) * Mathf.Exp(-2.6f * h);
                    float w = zeit * 9 - i * .85f + k * 2;
                    float zug = Mathf.Clamp01(tempoWelt.magnitude / 7);
                    // Fahrtwind drückt nach hinten und lässt das Tuch in Wellen schlagen
                    var kraft = Vector3.down * 8.5f - tempoWelt * 2.1f + transform.right * (Mathf.Sin(w) * (2 + 15 * zug)) + Vector3.up * (Mathf.Sin(w * .8f + 1) * (1 + 13 * zug));
                    alt[k, i] = p;
                    punkt[k, i] = p + v + kraft * h2;
                }
                for (int r = 0; r < 5; r++)
                {
                    for (int i = 1; i <= GLIEDER; i++)
                    {
                        var d = punkt[k, i] - punkt[k, i - 1];
                        float l = d.magnitude;
                        if (l < 1e-5f) continue;
                        var q = d * ((l - GLIED) / l);
                        if (i == 1) punkt[k, i] -= q;
                        else { punkt[k, i] -= q * .5f; punkt[k, i - 1] += q * .5f; }
                    }
                    for (int i = 1; i <= GLIEDER; i++) punkt[k, i] = Draussen(punkt[k, i]);
                }
            }
            SchalNetz();
        }
        /// Tuch bleibt außerhalb von Schwanz, Bauch und Kopf und über dem Boden
        Vector3 Draussen(Vector3 p)
        {
            var q = transform.InverseTransformPoint(p);
            foreach (var (y, z, r) in KUGELN)
            {
                var d = q - new Vector3(0, y, z);
                float l = d.magnitude;
                if (l < r && l > 1e-4f) q = new Vector3(0, y, z) + d * (r / l);
            }
            if (amBoden && q.y < .03f) q.y = .03f;
            return transform.TransformPoint(q);
        }
        static readonly (float y, float z, float r)[] KUGELN = { (.33f, -.3f, .15f), (.48f, 0, .365f), (1, 0, .435f), (.72f, 0, .33f) }; // zuerst der Stummelschwanz

        void SchalNetz()
        {
            int R = GLIEDER + 1, V = 2 * R * ECKEN;
            if (!netz)
            {
                netz = new Mesh { name = "Schal", hideFlags = HideFlags.HideAndDontSave };
                netz.MarkDynamic();
                sv = new Vector3[V];
                sn = new Vector3[V];
                netz.vertices = sv;
                var uv = new Vector2[V];
                var t = new int[2 * (R - 1) * ECKEN * 6];
                int z = 0;
                for (int k = 0; k < 2; k++) for (int i = 0; i < R; i++) for (int e = 0; e < ECKEN; e++)
                {
                    int a = (k * R + i) * ECKEN + e, b = (k * R + i) * ECKEN + (e + 1) % ECKEN;
                    uv[a] = new(e / (float)ECKEN, .25f + .75f * Mathf.Min(1, i / (float)LANG[k]));
                    if (i == R - 1) continue;
                    t[z++] = a; t[z++] = a + ECKEN; t[z++] = b;
                    t[z++] = b; t[z++] = a + ECKEN; t[z++] = b + ECKEN;
                }
                netz.uv = uv;
                netz.triangles = t;
                schal.sharedMesh = netz;
            }
            for (int k = 0; k < 2; k++)
            {
                var quer = transform.right;
                for (int i = 0; i < R; i++)
                {
                    int g = Mathf.Min(i, LANG[k]);
                    var p = punkt[k, g];
                    var d = (punkt[k, Mathf.Min(LANG[k], g + 1)] - punkt[k, Mathf.Max(0, g - 1)]).normalized;
                    quer = (quer - d * Vector3.Dot(quer, d)).normalized;
                    if (quer.sqrMagnitude < .1f) quer = transform.right;
                    var hoch = Vector3.Cross(d, quer);
                    float f = g / (float)LANG[k], b = BREIT * (.62f + .5f * Mathf.Sqrt(f)) * (i > LANG[k] ? 0 : i == LANG[k] ? .94f : 1), dick = DICK * (i > LANG[k] ? 0 : 1.25f - .35f * f);
                    for (int e = 0; e < ECKEN; e++)
                    {
                        float w = e * Mathf.PI * 2 / ECKEN, c = Mathf.Cos(w), m = Mathf.Sin(w);
                        int nr = (k * R + i) * ECKEN + e;
                        sv[nr] = transform.InverseTransformPoint(p + quer * (c * b) + hoch * (m * dick));
                        sn[nr] = transform.InverseTransformDirection((quer * (c * .3f) + hoch * m).normalized);
                    }
                }
            }
            netz.vertices = sv;
            netz.normals = sn;
            netz.bounds = new Bounds(new Vector3(0, .7f, 0), Vector3.one * 3.2f);
        }
        void OnDestroy() { if (netz) DestroyImmediate(netz); }
    }
}
