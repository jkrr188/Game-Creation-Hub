using System;
using UnityEngine;

namespace Figur
{
    public enum Wundlage { Keine, Verwundet, Boden, Knien }

    /// Haltung eines Verletzten: hinkt, hält sich die Wunde, bricht zusammen, liegt, kriecht, kniet mit erhobenen Händen.
    /// Am Boden ersetzt diese Rechnung die normale. Jeder Winkel läuft über eine gedämpfte Feder, darum gibt es keine Sprünge;
    /// die Höhe kommt aus der Auflage am Boden, darum schwebt nichts und nichts versinkt. Geprüft in unity/werkzeuge/leidtest.
    public partial class Haltung
    {
        // ---------- Eingaben ----------
        /// Auge dessen, der ihn ansieht (Welt): dorthin hebt er den Kopf und streckt die Hand
        public Vector3? betrachter;
        /// Jemand zielt auf ihn: Er wendet den Kopf weg und hält eine Hand vor das Gesicht
        public bool bedroht;
        /// Freier Weg vom Körper in eine Weltrichtung (Grad), Meter. Danach sucht er sich aus, wohin er fällt
        public Func<float, float> frei = yaw => 9;
        /// Breite der Ausrüstung, wie bei den Trefferzonen in FigurenBau
        public float dick = 1;

        // ---------- Auskunft ----------
        public Wundlage Lage => lage;
        /// 0 frisch verwundet … 1 kaum noch da
        public float Schwach => schwach;
        /// Sekunden in dieser Lage
        public float LageZeit => lageT;

        enum Fall { Seite, Ruecken, Lehnt }
        // Winkel in Grad: Rumpf vor/seit/dreh, Kopf, je Bein Hüfte beugen, abspreizen, nach außen drehen, Knie, Fuß strecken; TRAG = die Beine tragen
        const int VOR = 0, SEIT = 1, DREH = 2, KNICK = 3, KSEIT = 4, KDREH = 5, HUEFTE = 6, AB = 8, AUS = 10, KNIE = 12, FUSS = 14, TRAG = 16, NF = 17;
        const int RUHT = 0, WUNDE = 1, GREIFT = 2, HOCH = 3, KRIECHT = 4, NH = 5;

        Wundlage lage;
        Fall fall;
        int wZone, wSeite;
        float wund, leidW, lageT, schwach, sr = 1, kopfYaw, yawZ, pitchZ, rollZ, kippZ, kriechPhase, kriecht, grundKopf, grundFuss, grundT, hoeheL, wandWeg;
        bool baeuchlings, sterbend, zusammen;
        readonly float[] soll = new float[NF], ist = new float[NF], lauf = new float[NF];
        readonly float[] hw = new float[2 * NH], hSoll = new float[2 * NH];
        readonly Quaternion[] alt = new Quaternion[Masse.N], handLok = { Quaternion.identity, Quaternion.identity }, vorher = new Quaternion[Masse.N];
        readonly float[] handRoll = new float[2];
        Quaternion bq = Quaternion.identity;
        Vector3 bqTempo, weg, wegSoll, wegTempo;
        bool handErst;

        // ---------- Befehle ----------
        public void Leide(Wundlage l, int zone, bool links)
        {
            if (zone != 4) { wZone = zone; wSeite = links ? 0 : 1; }
            if (l == lage) return;
            bool lag = lage >= Wundlage.Boden;
            lage = l;
            lageT = 0;
            if (l < Wundlage.Boden) return;
            if (!lag && leidW <= 0) Uebernimm();
            if (l == Wundlage.Boden) WaehleFall();
            else { yawZ = weltYaw; pitchZ = rollZ = kippZ = 0; wegSoll = weg; }
            zusammen = false;
            baeuchlings = false;
        }

        /// Tödlich getroffen, steht noch: die nächsten Schritte torkelt er
        public void Taumle(int zone, bool links) { sterbend = true; wund = Mathf.Max(wund, .5f); Leide(Wundlage.Verwundet, zone, links); }
        /// Tödlich getroffen: Die Knie geben nach. Danach übernimmt die Ragdoll
        public void Einknicken(int zone, bool links)
        {
            sterbend = true;
            Leide(Wundlage.Boden, zone, links);
            zusammen = false;
        }

        /// Übergang aus der laufenden Haltung: Federn beginnen genau dort, wo der Körper gerade ist
        void Uebernimm()
        {
            var W = Quaternion.Euler(0, weltYaw, 0);
            bq = W * dreh[0];
            bqTempo = wegTempo = default;
            weg = W * new Vector3(ort[0].x, 0, ort[0].z);
            for (int i = 0; i < NF; i++) lauf[i] = ist[i] = 0;
            ist[TRAG] = 1;
            for (int i = 0; i < 2; i++)
            {
                K o = i == 0 ? K.OberschenkelL : K.OberschenkelR;
                var z = Quaternion.Inverse(dreh[0]) * (ort[(int)o + 1] - ort[(int)o]);
                var u = Quaternion.Inverse(dreh[0]) * (ort[(int)o + 2] - ort[(int)o + 1]);
                ist[HUEFTE + i] = Mathf.Atan2(z.z, -z.y) * Mathf.Rad2Deg;
                ist[KNIE + i] = Mathf.Clamp(ist[HUEFTE + i] + Mathf.Atan2(-u.z, -u.y) * Mathf.Rad2Deg, 0, 120);
            }
            for (int i = 0; i < hw.Length; i++) hw[i] = 0;
            hw[RUHT] = hw[NH + RUHT] = 1;
            grundKopf = grundFuss = 0;
            grundT = 0;
            handErst = true;
            schwach = 0;
            yawS = weltYaw;
            for (int i = 0; i < Masse.N; i++) vorher[i] = W * dreh[i];
        }

        float Zufall(float n) { float x = Mathf.Sin(eigen * 91.7f + n * 37.3f) * 437.5f; return Mathf.Repeat(x, 1); }

        /// Wohin fällt er? Dorthin, wo Platz ist; an einer nahen Wand rutscht er herunter und lehnt
        void WaehleFall()
        {
            float hurt = wSeite == 0 ? -1 : 1, wand = frei(weltYaw + 180);
            // Armtreffer: auf die gesunde Seite, sonst wie es kommt
            sr = wZone == 2 ? -hurt : wZone == 3 ? hurt : Zufall(1) < .5f ? -1 : 1;
            wandWeg = 0;
            if (!sterbend && wand < .85f && wZone != 1) { fall = Fall.Lehnt; kopfYaw = weltYaw + 180; wandWeg = wand; return; }
            float best = -9;
            for (int i = 0; i < 4; i++)
            {
                float y = weltYaw + (i == 0 ? 90 * sr : i == 1 ? -90 * sr : i == 2 ? 180 : 180 + 35 * sr);
                float platz = Mathf.Min(frei(y), 1.25f) + Mathf.Min(frei(y + 180), .9f) * .8f;
                bool seite = i < 2;
                float mag = (wZone is 2 or 3) == !seite ? .30f : 0;
                mag += i == 0 ? .12f : i == 1 && wZone == 2 ? -.3f : 0;
                mag += (Zufall(2 + i) - .5f) * .35f;
                if (platz + mag <= best) continue;
                best = platz + mag;
                fall = seite ? Fall.Seite : Fall.Ruecken;
                kopfYaw = y;
            }
            if (fall == Fall.Seite) sr = Winkel(kopfYaw - weltYaw) > 0 ? 1 : -1;
        }

        // ---------- Verwundet, aber auf den Beinen ----------
        partial void LeidVor(float dt)
        {
            lageT += dt;
            if (lage == Wundlage.Keine && wund <= 0 && leidW <= 0) return;
            wund = Naehe(wund, lage == Wundlage.Verwundet ? 1 : 0, sterbend ? 12 : 4, dt);
            if (wund < .002f && lage != Wundlage.Verwundet) wund = 0;
            leidVoll = lage >= Wundlage.Boden && leidW >= 1;
        }

        float Hinkt => wZone == 3 ? wund : 0;
        /// Auf dem verletzten Bein steht er nur kurz
        partial void WundStand(int i, ref float stand) { if (wund > 0 && i == wSeite) stand *= 1 - .24f * Hinkt; }

        partial void WundRumpf(ref Vector3 b, ref Quaternion C)
        {
            if (wund <= 0) return;
            float s = wSeite == 0 ? -1 : 1, g = laufen, hink = Hinkt;
            float p = Mathf.Repeat(phase + wSeite * .5f, 1), last = Weich(0, .10f, p) * (1 - Weich(.38f, .52f, p)) * g;
            // Einknicken bei jedem Schritt auf das verletzte Bein, im Stand Gewicht auf dem gesunden
            b.y -= wund * (.030f - .012f * hink) + hink * .055f * last;
            b.x += -s * .045f * hink * (1 - g);
            float vor = wZone switch { 0 => 17, 1 => 9, 2 => 9, _ => 7 + 6 * last } + Mathf.Sin(zeit * 3.1f + eigen) * 1.7f;
            float seit = wZone switch { 0 => s * 5, 2 => s * 7, 3 => s * (9 * last - 4 * (1 - g)), _ => Mathf.Sin(zeit * 1.1f + eigen) * 3 };
            C = Quaternion.Euler(vor * wund * (1 - .35f * zielen), 0, -seit * wund) * C;
        }

        partial void WundKopf(ref Quaternion k)
        {
            if (wund <= 0) return;
            float s = wSeite == 0 ? -1 : 1, locker = 1 - .75f * zielen;
            k = Quaternion.Euler((8 + Mathf.Sin(zeit * 3.1f + eigen) * 1.5f) * wund * locker, 0, (wZone == 1 ? -s * 11 : -s * 3) * wund * locker) * k;
        }

        /// Lauf wandert, der getroffene Arm trägt kaum
        partial void WundWaffe()
        {
            if (wund <= 0) return;
            float a = wund * (wZone == 2 ? 2.6f : 1.1f);
            waffeDreh = waffeDreh * Quaternion.Euler((Mathf.Sin(zeit * 2.3f + eigen) + .35f * Mathf.Sin(zeit * 11.3f)) * a + (wZone == 2 ? 2.5f * wund : 0), Mathf.Sin(zeit * 1.7f + eigen * 2) * a, 0);
            waffeOrt += new Vector3(0, wZone == 2 ? -.022f : -.006f, 0) * wund;
        }

        /// Linke Hand: hält den rechten Arm oder die Wunde, solange er nicht schießt. Ist der linke Arm getroffen, drückt er ihn an den Bauch
        partial void WundHand(ref Vector3 ort, ref Quaternion dreh, ref Vector3 pol)
        {
            if (wund <= 0 || m.schild && schildDa) return;
            bool arm = wZone == 2 && wSeite == 0;
            float w = wund * (arm ? 1 : 1 - Weich(.1f, .8f, zielen)) * (wurfT >= 0 ? 1 - Weich(0, .1f, wurfT) * (1 - Weich(.85f, 1, wurfT)) : 1)
                * (ladeT >= 0 ? 1 - Weich(0, .1f, ladeT) * (1 - Weich(.88f, 1, ladeT)) : 1);
            if (wZone is 1 or 3 || w <= 0) return;
            var z = arm ? AmBauch(0, -.05f) : Wunde(0);
            ort = Vector3.Lerp(ort, z.p, w);
            dreh = Quaternion.Slerp(dreh, z.q, w);
            pol = Vector3.Lerp(pol, z.pol, w);
        }

        // ---------- Ziele für die Hände ----------
        struct Griff { public Vector3 p, pol; public Quaternion q; }

        Griff AmBauch(int i, float x)
        {
            float s = i == 0 ? -1 : 1;
            var B = dreh[(int)K.Bauch];
            return new Griff { p = ort[(int)K.Bauch] + B * new Vector3(x, .07f, .175f * dick), q = B * Quaternion.LookRotation(new Vector3(-s, .22f, .12f), new Vector3(s * .22f, 1, 0)), pol = B * new Vector3(s * .8f, -.55f, -.35f) };
        }

        /// Hand i auf der Wunde. Bei einem Armtreffer muss der verletzte Arm schon gerechnet sein
        Griff Wunde(int i)
        {
            float s = i == 0 ? -1 : 1, h = wSeite == 0 ? -1 : 1;
            var C = dreh[(int)K.Brust];
            switch (wZone)
            {
                case 1:
                {
                    var Q = dreh[(int)K.Kopf];
                    return new Griff { p = ort[(int)K.Kopf] + Q * new Vector3(s * .135f, .06f, .05f), q = Q * Quaternion.LookRotation(new Vector3(-s * .15f, 1, -.25f), new Vector3(0, .25f, 1)), pol = C * new Vector3(s, -.5f, .3f) };
                }
                case 2 when i != wSeite:
                {
                    K o = wSeite == 0 ? K.OberarmL : K.OberarmR;
                    var p = Vector3.Lerp(ort[(int)o], ort[(int)o + 1], .62f);
                    return new Griff { p = p + C * new Vector3(-h * .03f, 0, .065f * dick), q = C * Quaternion.LookRotation(new Vector3(h, .1f, -.25f), new Vector3(0, 1, .2f)), pol = C * new Vector3(s * .5f, -1, .1f) };
                }
                case 2: return AmBauch(i, s * .03f);
                case 3:
                {
                    K o = wSeite == 0 ? K.OberschenkelL : K.OberschenkelR;
                    var T = dreh[(int)o];
                    bool gleich = i == wSeite;
                    var p = Vector3.Lerp(ort[(int)o], ort[(int)o + 1], gleich ? .52f : .66f);
                    return new Griff { p = p + T * new Vector3(s * (gleich ? .05f : .02f), 0, .095f * dick), q = T * Quaternion.LookRotation(new Vector3(-s * .85f, -.5f, 0), new Vector3(-s * .5f, -.85f, 0)), pol = C * new Vector3(s, -.35f, -.2f) };
                }
                default: return AmBauch(i, Mathf.Lerp(-.07f, .07f, Zufall(7)) + s * .01f);
            }
        }

        // ---------- Am Boden und auf Knien ----------
        static float Feder1(ref float x, ref float v, float ziel, float w, float dt)
        {
            float d = x - ziel, t = (v + w * d) * dt, e = Mathf.Exp(-w * dt);
            v = (v - w * t) * e;
            return x = ziel + (d + t) * e;
        }
        static Vector3 Dreher(Quaternion q)
        {
            if (q.w < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            var a = new Vector3(q.x, q.y, q.z);
            float s = a.magnitude;
            return s < 1e-6f ? default : a * (2 * Mathf.Atan2(s, q.w) * Mathf.Rad2Deg / s);
        }
        static Quaternion AusDreher(Vector3 v) { float g = v.magnitude; return g < 1e-4f ? Quaternion.identity : Quaternion.AngleAxis(g, v / g); }
        static float Hin(float a, float b, float schritt) => a + Mathf.Clamp(b - a, -schritt, schritt);

        void Rumpfform(float vor, float seit, float dr) { soll[VOR] = vor; soll[SEIT] = seit; soll[DREH] = dr; }
        void Kopfform(float nick, float seit, float dr) { soll[KNICK] = nick; soll[KSEIT] = seit; soll[KDREH] = dr; }
        void Beinform(int i, float huefte, float ab, float aus, float knie, float fussStreck) { soll[HUEFTE + i] = huefte; soll[AB + i] = ab; soll[AUS + i] = aus; soll[KNIE + i] = knie; soll[FUSS + i] = fussStreck; }
        static float Puls(float t, float abstand, float dauer) { float p = Mathf.Repeat(t, abstand); return Weich(0, .8f, p) * (1 - Weich(dauer - 1, dauer, p)); }

        partial void LeidNach(float dt)
        {
            bool unten = lage >= Wundlage.Boden;
            if (!unten && leidW <= 0) return;
            leidW = Mathf.Clamp01(leidW + (unten ? dt / .42f : -dt / .6f));
            // Solange die alte Haltung noch mitspielt: ihre Gelenke merken
            if (leidW < 1) { for (int i = 0; i < Masse.N; i++) { int e = Masse.ELTERN[i]; alt[i] = e < 0 ? dreh[0] : Quaternion.Inverse(dreh[e]) * dreh[i]; } hoeheL = ort[0].y; }
            var altOrt = ort[0];

            for (int i = 0; i < hSoll.Length; i++) hSoll[i] = 0;
            yawS += Winkel(yawZ - yawS) * (1 - Mathf.Exp(-5 * dt));
            schutz = Naehe(schutz, bedroht && lage == Wundlage.Knien ? 1 : 0, 6, dt);
            float wq = 7;
            if (lage == Wundlage.Knien) Kniet();
            else wq = Liegt(dt);

            // Federn
            for (int i = 0; i < NF; i++) Feder1(ref ist[i], ref lauf[i], soll[i], i < KNICK ? wq : i < HUEFTE ? 6 : wq, dt);
            var bs = Quaternion.Euler(0, yawZ, 0) * Quaternion.Euler(-pitchZ, 0, 0) * Quaternion.Euler(0, rollZ, 0) * Quaternion.Euler(0, 0, -kippZ);
            {
                var d = Dreher(bq * Quaternion.Inverse(bs));
                var t = (bqTempo + d * wq) * dt;
                float e = Mathf.Exp(-wq * dt);
                bqTempo = (bqTempo - t * wq) * e;
                bq = AusDreher((d + t) * e) * bs;
            }
            Feder1(ref weg.x, ref wegTempo.x, wegSoll.x, 5, dt);
            Feder1(ref weg.z, ref wegTempo.z, wegSoll.z, 5, dt);
            for (int i = 0; i < hw.Length; i++) hw[i] = Naehe(hw[i], hSoll[i], 4.5f, dt);

            Stelle(altOrt, dt);
        }

        void Kniet()
        {
            float t = lageT, zitter = Mathf.Sin(zeit * 47 + eigen) * .5f + Mathf.Sin(zeit * 61 + eigen * 3) * .5f;
            float atem = Mathf.Sin(zeit * 4.1f + eigen), angst = bedroht ? 1 : 0, ab = Zufall(3) < .5f ? -1 : 1;
            pitchZ = -3 - 3 * angst;
            rollZ = 0;
            kippZ = Mathf.Sin(zeit * .9f + eigen) * 1.2f;
            Rumpfform(9 + atem * 2.4f + 9 * angst + zitter * 1.1f, zitter * .7f, ab * 11 * angst);
            Kopfform(10 + 9 * angst + zitter * 1.3f, ab * 7 * angst, ab * 29 * angst);
            for (int i = 0; i < 2; i++) { float h = 7 + 4 * angst + (i == wSeite ? 2 : 0); Beinform(i, h, 8, 3, 90 + h + pitchZ, 58); }
            soll[TRAG] = 1;
            // Erst fangen die Hände den Sturz ab, dann gehen sie hoch
            float hoch = t > .55f ? 1 : 0;
            bool lahm = wZone == 2;
            for (int i = 0; i < 2; i++) { hSoll[i * NH + HOCH] = hoch * (lahm && i == wSeite ? .45f : 1); hSoll[i * NH + RUHT] = 1 - hSoll[i * NH + HOCH]; }
        }

        /// Gibt zurück, wie straff die Federn ziehen
        float Liegt(float dt)
        {
            float t = lageT, h = wSeite == 0 ? -1 : 1;
            int krank = wSeite, heil = 1 - krank;
            var W = Quaternion.Euler(0, weltYaw, 0);
            // ---------- Die Knie geben nach ----------
            float knien = sterbend ? 9 : wZone == 1 ? .22f : wZone == 3 ? .50f : .62f;
            if (!zusammen)
            {
                yawZ = weltYaw;
                pitchZ = wZone == 1 ? 8 : -5;
                rollZ = 0;
                kippZ = wZone == 3 ? h * 15 : 0;
                Rumpfform(wZone == 0 ? 30 : 20, wZone is 2 or 3 ? h * 6 : 0, 0);
                Kopfform(sterbend ? 30 : 16, 0, 0);
                if (wZone == 3) { Beinform(krank, 10, 8, 0, 100, 50); Beinform(heil, 78, 10, 6, 72, 0); }
                else { Beinform(0, 12, 9, 4, 96, 50); Beinform(1, 20, 9, 4, 104, 50); }
                soll[TRAG] = 1;
                wegSoll = W * new Vector3(wZone == 3 ? h * .05f : 0, 0, wZone == 1 ? -.05f : .08f);
                hSoll[RUHT] = hSoll[NH + RUHT] = .25f;
                for (int i = 0; i < 2; i++) { bool presst = !sterbend && (wZone == 3 || wZone == 0 || (wZone == 1 ? i == krank : true)); hSoll[i * NH + WUNDE] = presst ? 1 : 0; }
                if (t < knien) return 8.5f;
                zusammen = true;
                // Richtung und Lage am Boden: ab hier fällt er
                yawZ = kopfYaw + 180;
                var hin = Quaternion.Euler(0, kopfYaw, 0) * Vector3.forward;
                if (fall == Fall.Lehnt) wegSoll = hin * Mathf.Clamp(wandWeg - .36f * dick, -.25f, .5f);
                else wegSoll = hin * Mathf.Min(.24f, Mathf.Max(0, frei(kopfYaw) - 1.0f));
            }

            // ---------- Liegt ----------
            float u = t - knien;
            schwach = Mathf.Clamp01((u - 5) / 42);
            float wach = 1 - schwach, flau = Weich(.45f, .95f, schwach);
            // Atem: erst schnell und stoßend, dann flach und mit Pausen
            float atem = Mathf.Sin(zeit * Mathf.Lerp(3.5f, 2.1f, schwach) + eigen) * Mathf.Lerp(3.6f, 1.6f, schwach) * Mathf.Lerp(1, .35f + .65f * Weich(-.3f, .5f, Mathf.Sin(zeit * .55f)), flau);
            float winden = Mathf.Sin(zeit * 1.25f + eigen) * wach, reiben = Mathf.Sin(zeit * 1.9f + eigen * 2) * wach;
            float schmerz = Puls(u + eigen, 5.3f, 2.2f) * wach; // krümmt sich in Wellen
            float hebt = u > 1.4f ? Puls(u - 1.4f + eigen * .4f, 7.1f, 3.4f) * (1 - Weich(.5f, .9f, schwach)) : 0;
            kippZ = 0;
            soll[TRAG] = 0;

            var v = new Vector3(tempo.x, 0, tempo.z);
            float weit = v.magnitude;
            bool los = weit > .04f && u > 1.1f;
            kriecht = Naehe(kriecht, los ? 1 : 0, 3, dt);
            if (los)
            {
                baeuchlings = true;
                kriechPhase = Mathf.Repeat(kriechPhase + weit * dt / KriechWeg, 1);
                float z = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg + 180;
                yawZ = yawZ + Mathf.Clamp(Winkel(z - yawZ), -75 * dt, 75 * dt);
            }

            if (baeuchlings)
            {
                float zug = Mathf.Sin(kriechPhase * Mathf.PI * 2) * kriecht, still = 1 - kriecht;
                pitchZ = Hin(pitchZ, 90, 90 * dt);
                rollZ = Hin(rollZ, sr * (168 - 22 * still), 115 * dt);
                Rumpfform(-8 * kriecht + atem * .6f, zug * 7, zug * 8);
                Kopfform(Mathf.Lerp(-4 - 20 * hebt, -24 + 10 * flau, kriecht), sr * 8 * still, sr * 20 * still + zug * 6);
                for (int i = 0; i < 2; i++)
                {
                    float q = .5f - .5f * Mathf.Cos((kriechPhase + i * .5f + .25f) * Mathf.PI * 2);
                    if (wZone == 3 && i == krank) q = .05f; // schleift nach
                    q *= kriecht;
                    Beinform(i, 4 + 38 * q, 9 + 26 * q, 14 + 34 * q, 12 + 62 * q + 5 * still * (1 + reiben), 48);
                }
            }
            else if (fall == Fall.Lehnt)
            {
                pitchZ = Mathf.Lerp(20, 27, schwach);
                rollZ = sr * 5 * schwach;
                kippZ = sr * (3 + 7 * flau);
                Rumpfform(13 + atem + 7 * schmerz, sr * (3 + 9 * flau), 0);
                Kopfform(Mathf.Lerp(16, 31, flau) - 16 * hebt + 5 * schmerz, sr * (4 + 14 * flau), 0);
                Beinform(krank, 72, 9, 14, (wZone == 3 ? 20 : 44) + 7 * winden, 22);
                Beinform(heil, 68, 12, 22, 16 + 10 * schmerz + 4 * reiben, 26);
            }
            else if (fall == Fall.Seite)
            {
                pitchZ = 90;
                rollZ = sr * (66 - 24 * flau + 5 * winden);
                Rumpfform(24 + atem + 11 * schmerz - 12 * flau, 0, -sr * 6);
                Kopfform(14 + 10 * schmerz - 22 * hebt, sr * (24 - 24 * hebt), 0);
                int unter = sr > 0 ? 1 : 0;
                Beinform(unter, 44 + 14 * schmerz - 14 * flau, 2, 4, 74 + 9 * reiben - 20 * flau, 30);
                Beinform(1 - unter, 62 + 16 * schmerz + 5 * winden - 22 * flau, 4, 2, 84 + 8 * winden - 22 * flau, 32);
            }
            else
            {
                // Halb aufgerichtet, solange die Kraft reicht
                float auf = wZone is 2 or 3 ? 1 - Weich(.15f, .55f, schwach) : .25f * wach;
                pitchZ = 90 - 20 * auf;
                rollZ = sr * (10 + 4 * winden);
                Rumpfform(8 + 20 * auf + atem + 7 * schmerz, 0, 0);
                Kopfform(6 + 8 * auf + 7 * schmerz + 14 * hebt - 8 * flau, sr * 6 * flau, sr * 8 * flau);
                Beinform(krank, (wZone == 3 ? 56 : 46) + 9 * schmerz - 30 * flau, 8, 8 + 20 * flau, (wZone == 3 ? 72 : 92) + 7 * winden - 60 * flau, 20);
                Beinform(heil, 13 + 24 * schmerz + 7 * reiben, 10, 24, 20 + 46 * schmerz + 11 * reiben, 28);
            }
            if (hebt > 0 && betrachter is { } auge)
            {   // schaut den an, der vor ihm steht
                var d = Quaternion.Inverse(dreh[(int)K.Brust]) * (Quaternion.Euler(0, -weltYaw, 0) * (auge - weltOrt) - ort[(int)K.Kopf]);
                float gy = Mathf.Clamp(Mathf.Atan2(d.x, Mathf.Max(d.z, .05f)) * Mathf.Rad2Deg, -31, 31), gn = Mathf.Clamp(-Mathf.Atan2(d.y, Mathf.Sqrt(d.x * d.x + d.z * d.z)) * Mathf.Rad2Deg, -30, 38);
                soll[KDREH] = Mathf.Lerp(soll[KDREH], gy, hebt * .9f);
                soll[KNICK] = Mathf.Lerp(soll[KNICK], gn, hebt * .7f);
            }

            // ---------- Hände ----------
            int hand = wZone is 1 ? krank : wZone == 2 ? heil : sr > 0 ? 1 : 0; // die presst; bei Seitenlage die untere, die obere ist frei
            for (int i = 0; i < 2; i++)
            {
                int a = i * NH;
                bool presst = i == hand, lahm = wZone == 2 && i == krank;
                float halt = (presst ? 1 : wZone == 3 ? 1 - Weich(.2f, .45f, schwach) : 0) * (1 - .8f * Weich(.72f, .97f, schwach));
                float greift = !presst && !lahm && u > 1.6f && betrachter != null ? Puls(u - 1.6f + eigen * .7f, 8.7f, 3.9f) * (1 - Weich(.5f, .82f, schwach)) : 0;
                if (kriecht > .5f) { bool zieht = Zieht(i); hSoll[a + KRIECHT] = zieht ? 1 : 0; halt = zieht ? 0 : 1; greift = 0; }
                hSoll[a + GREIFT] = greift;
                hSoll[a + WUNDE] = halt * (1 - greift);
                hSoll[a + RUHT] = Mathf.Max(0, 1 - hSoll[a + WUNDE] - greift - hSoll[a + KRIECHT]);
            }
            return u < 1.3f ? 6.2f : 4.2f;
        }

        /// Mit einem Arm zieht er sich, wenn der andere verletzt ist oder auf der Wunde liegt
        bool Zieht(int i) => wZone == 3 || wZone == 1 || (wZone == 2 ? i != wSeite : i != (sr > 0 ? 1 : 0));
        const float ZUG = .34f;
        float KriechHalt => wZone is 1 or 3 ? .56f : .68f;
        float KriechWeg => ZUG / KriechHalt;

        // ---------- Gelenke setzen ----------
        /// Boden unter einem Punkt (Raum der Figur): Gerade zwischen Kopfende und Fußende, selten nachgemessen
        float Grund(Vector3 p)
        {
            var d = Quaternion.Euler(0, yawS + 180 - weltYaw, 0) * Vector3.forward;
            float l = (p.x - ort[0].x) * d.x + (p.z - ort[0].z) * d.z;
            return Mathf.Lerp(grundFuss, grundKopf, .5f + l / 1.5f);
        }

        float Auflage(K k, Vector3 mitte, Vector3 halb)
        {
            float hoch = -9;
            for (int i = 0; i < 8; i++)
            {
                var p = ort[(int)k] + dreh[(int)k] * (mitte + new Vector3((i & 1) == 0 ? halb.x : -halb.x, (i & 2) == 0 ? halb.y : -halb.y, (i & 4) == 0 ? halb.z : -halb.z));
                hoch = Mathf.Max(hoch, Grund(p) - p.y);
            }
            return hoch;
        }
        float Punkt(Vector3 p, float r) => Grund(p) + r - p.y;

        /// Wie weit der tiefste Punkt des Fußes unter dem Knöchel liegt
        float Sohle(int i, Quaternion q)
        {
            var z = m.ab[(int)(i == 0 ? K.ZehenL : K.ZehenR)];
            float fy = m.ort[(int)K.FussL].y, zy = m.ort[(int)K.ZehenL].y, t = .035f;
            t = Mathf.Max(t, -(q * new Vector3(0, -fy, -.045f)).y);
            t = Mathf.Max(t, -(q * (z + new Vector3(.03f, -zy, 0))).y);
            t = Mathf.Max(t, -(q * (z + new Vector3(-.03f, -zy, 0))).y);
            t = Mathf.Max(t, -(q * (z + new Vector3(0, -zy, .06f))).y);
            return Mathf.Max(t, -(q * (z + new Vector3(0, .03f, .05f))).y);
        }

        /// Endpunkt eines Glieds nicht tiefer als min: Glied hebt sich um sein oberes Ende, Länge bleibt
        void Hebt(K oben, K ende, float min, Vector3 wohin)
        {
            int e = (int)oben, c = (int)ende;
            var v = ort[c] - ort[e];
            if (ort[c].y >= min) return;
            float l = v.magnitude, ny = Mathf.Clamp((min - ort[e].y) / l, -.999f, .999f);
            // steht das Glied fast senkrecht, kippt es in die vorgegebene Richtung
            var flach = new Vector3(v.x, 0, v.z) + wohin * (.25f * l);
            flach = flach.magnitude > 1e-4f ? flach.normalized : Vector3.forward;
            var n = flach * (l * Mathf.Sqrt(1 - ny * ny)) + Vector3.up * (l * ny);
            dreh[e] = Quaternion.FromToRotation(v, n) * dreh[e];
            ort[c] = ort[e] + n;
        }

        void Stelle(Vector3 altOrt, float dt)
        {
            float g = m.ort[(int)K.Kopf].y / 1.625f, w = Weich(0, 1, leidW), wBein = Weich(0, .85f, leidW), wArm = Weich(.05f, 1, leidW);
            bool misch = leidW < 1;
            var zr = Quaternion.Euler(0, -weltYaw, 0);
            if ((grundT -= dt) <= 0)
            {
                grundT = .22f;
                var d = Quaternion.Euler(0, yawZ + 180, 0) * Vector3.forward * .75f;
                messKopf = boden(weltOrt + weg + d) - weltOrt.y;
                messFuss = boden(weltOrt + weg - d) - weltOrt.y;
            }
            grundKopf = Naehe(grundKopf, messKopf, 5, dt);
            grundFuss = Naehe(grundFuss, messFuss, 5, dt);

            // ---------- Rumpf, zunächst auf Höhe 0 ----------
            var B = zr * bq;
            if (misch) B = Quaternion.Slerp(alt[0], B, w);
            var o0 = zr * weg;
            if (misch) o0 = Vector3.Lerp(altOrt, o0, w);
            o0.y = 0;
            Setz(K.Becken, o0, B);
            var halbC = Quaternion.Euler(ist[VOR] * .5f, ist[DREH] * .5f, -ist[SEIT] * .5f);
            Lokal(K.Bauch, halbC, w, misch);
            Lokal(K.Brust, halbC, w, misch);
            if (brust.w.sqrMagnitude > .01f && !misch) dreh[(int)K.Brust] = Quaternion.Slerp(Quaternion.identity, brust.Dreh, .45f) * dreh[(int)K.Brust];
            var halbK = Quaternion.Euler(ist[KNICK] * .5f, ist[KDREH] * .5f, -ist[KSEIT] * .5f);
            Lokal(K.Hals, halbK, w, misch);
            Lokal(K.Kopf, halbK, w, misch);
            if (kopf.w.sqrMagnitude > .01f && !misch) dreh[(int)K.Kopf] = Quaternion.Slerp(Quaternion.identity, kopf.Dreh, .5f) * dreh[(int)K.Kopf];
            Lokal(K.SchulterL, Quaternion.identity, w, misch);
            Lokal(K.SchulterR, Quaternion.identity, w, misch);

            // ---------- Beine ----------
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1;
                K o = i == 0 ? K.OberschenkelL : K.OberschenkelR;
                Lokal(o, Quaternion.Euler(-ist[HUEFTE + i], 0, s * ist[AB + i]) * Quaternion.Euler(0, s * ist[AUS + i], 0), wBein, misch);
                Lokal(o + 1, Quaternion.Euler(Mathf.Max(0, ist[KNIE + i]), 0, 0), wBein, misch);
                Lokal(o + 2, Quaternion.Euler(ist[FUSS + i], 0, 0), wBein, misch);
            }

            // ---------- Auflage ----------
            float unten = Auflage(K.Becken, new Vector3(0, -.01f, 0) * g, new Vector3(.17f * dick, .11f, .12f * dick) * g);
            unten = Mathf.Max(unten, Auflage(K.Brust, new Vector3(0, .07f, .045f) * g, new Vector3(.17f * dick, .25f, .165f * dick) * g));
            for (int i = 0; i < 2; i++) unten = Mathf.Max(unten, Punkt(ort[(int)(i == 0 ? K.SchulterL : K.SchulterR)] + dreh[(int)(i == 0 ? K.SchulterL : K.SchulterR)] * m.ab[(int)(i == 0 ? K.OberarmL : K.OberarmR)], .062f * dick * g));
            float beine = unten;
            for (int i = 0; i < 2; i++)
            {
                K o = i == 0 ? K.OberschenkelL : K.OberschenkelR;
                beine = Mathf.Max(beine, Punkt(ort[(int)o + 1], .065f * g));
                beine = Mathf.Max(beine, Punkt(ort[(int)o + 2], Sohle(i, dreh[(int)o + 2])));
            }
            float y = Mathf.Lerp(unten, beine, ist[TRAG]);
            if (misch) y = Mathf.Lerp(hoeheL, y, Weich(0, .7f, leidW));
            for (int i = 0; i < Masse.N; i++) ort[i].y += y;

            // ---------- Was unter den Boden geriete, hebt sich ----------
            var fussw = Quaternion.Euler(0, yawS - weltYaw, 0) * Vector3.forward;
            for (int i = 0; i < 2; i++)
            {
                K o = i == 0 ? K.OberschenkelL : K.OberschenkelR;
                Hebt(o, o + 1, Mathf.Lerp(ort[(int)o + 1].y, Grund(ort[(int)o + 1]) + .062f * g, wBein), fussw);
                Zaehme(o, dt);
                Haenge(o + 1, dreh[(int)o + 1]);
                Haenge(o + 2, dreh[(int)o + 2]);
                Hebt(o + 1, o + 2, Mathf.Lerp(ort[(int)o + 2].y, Grund(ort[(int)o + 2]) + Sohle(i, dreh[(int)o + 2]), wBein), fussw);
                Zaehme(o + 1, dt);
                Haenge(o + 2, dreh[(int)o + 2]);
                Zaehme(o + 2, dt);
                Haenge(o + 3, dreh[(int)o + 2]);
            }
            {
                float r = (dick > 1.05f ? .15f : .13f) * g;
                var mitte = ort[(int)K.Kopf] + dreh[(int)K.Kopf] * (new Vector3(0, .055f, .015f) * g);
                var v = mitte - ort[(int)K.Hals];
                float min = Grund(mitte) + r, l = v.magnitude;
                if (mitte.y < min)
                {
                    float ny = Mathf.Clamp((min - ort[(int)K.Hals].y) / l, -.999f, .999f);
                    var flach = new Vector3(v.x, 0, v.z);
                    flach = flach.magnitude > 1e-4f ? flach.normalized : Vector3.forward;
                    var R = Quaternion.FromToRotation(v, flach * Mathf.Sqrt(1 - ny * ny) + Vector3.up * ny);
                    dreh[(int)K.Hals] = R * dreh[(int)K.Hals];
                    Haenge(K.Kopf, R * dreh[(int)K.Kopf]);
                }
            }

            // ---------- Arme: erst der verletzte, die andere Hand fasst danach ----------
            for (int n = 0; n < 2; n++) Arm(n == 0 ? wSeite : 1 - wSeite, zr, wArm, misch, g, dt);
            handErst = false;
        }
        float messKopf, messFuss, schutz, yawS;

        /// Gelenk über seine eigene Drehung setzen, beim Übergang gemischt mit der alten Haltung
        void Lokal(K k, Quaternion q, float w, bool misch)
        {
            if (misch) q = Quaternion.Slerp(alt[(int)k], q, w);
            Haenge(k, dreh[Masse.ELTERN[(int)k]] * q);
        }

        void Arm(int i, Quaternion zr, float w, bool misch, float g, float dt)
        {
            float s = i == 0 ? -1 : 1;
            K sch = i == 0 ? K.SchulterL : K.SchulterR;
            var C = dreh[(int)K.Brust];
            var a = ort[(int)sch] + dreh[(int)sch] * m.ab[(int)sch + 1];
            float ruht = Mathf.Max(hw[i * NH + RUHT], .001f), summe = ruht;
            var z = Ruht(i, s, a, C);
            for (int k = 1; k < NH; k++)
            {
                float h = hw[i * NH + k];
                if (h < .002f) continue;
                var q = k switch { WUNDE => Wunde(i), GREIFT => Greift(s, a, C, zr), HOCH => Hoch(i, s, a), _ => Kriecht(i, s, a, zr) };
                summe += h;
                float t = h / summe;
                z.p = Vector3.Lerp(z.p, q.p, t);
                z.q = Quaternion.Slerp(z.q, q.q, t);
                z.pol = Vector3.Lerp(z.pol, q.pol, t);
            }
            z.p.y = Mathf.Max(z.p.y, Grund(z.p) + .045f);
            Greifarm(i, z, C, dt);
            if (misch)
                for (int k = 0; k < 4; k++)
                {
                    int b = (int)sch + k, e = Masse.ELTERN[b];
                    dreh[b] = Quaternion.Slerp(dreh[e] * alt[b], dreh[b], w);
                    ort[b] = ort[e] + dreh[e] * m.ab[b];
                }
            var weg = C * (Vector3.right * s);
            weg.y = 0;
            Hebt(sch + 1, sch + 2, Grund(ort[(int)sch + 2]) + .05f * dick * g, weg);
            Zaehme(sch + 1, dt);
            Haenge(sch + 2, dreh[(int)sch + 2]);
            Haenge(sch + 3, dreh[(int)sch + 3]);
            Hebt(sch + 2, sch + 3, Grund(ort[(int)sch + 3]) + .042f, weg);
            Zaehme(sch + 2, dt);
            Haenge(sch + 3, dreh[(int)sch + 3]);
            Zaehme(sch + 3, dt);
        }

        /// Kein Glied dreht sich schneller, als ein Mensch es kann: fängt die seltenen Stellen ab, an denen ein Gelenk umschlagen würde
        void Zaehme(K k, float dt)
        {
            int i = (int)k;
            var W = Quaternion.Euler(0, weltYaw, 0);
            var d = Dreher(W * dreh[i] * Quaternion.Inverse(vorher[i]));
            float g = d.magnitude, max = 760 * dt;
            if (g > max) dreh[i] = Quaternion.Inverse(W) * (AusDreher(d * (max / g)) * vorher[i]);
            vorher[i] = W * dreh[i];
        }

        /// Arm zum Griff. Handgelenk und Unterarm bleiben in dem, was ein Gelenk kann
        void Greifarm(int i, in Griff z, Quaternion C, float dt)
        {
            K sch = i == 0 ? K.SchulterL : K.SchulterR, o = sch + 1, u = sch + 2, h = sch + 3;
            var a = ort[(int)sch] + dreh[(int)sch] * m.ab[(int)o];
            var hq = z.q * Quaternion.Inverse(i == 0 ? m.griffDrehL : m.griffDrehR);
            var ziel = z.p - hq * (i == 0 ? m.griffL : m.griffR);
            ZweiArm(a, ref ziel, m.ab[(int)u], m.ab[(int)h], z.pol, C, out var ell, out var q1, out var q2);
            var achse = (Quaternion.Inverse(q2) * (ziel - ell)).normalized;
            var rel = Quaternion.Inverse(q2) * hq;
            float roll = Winkel(2 * Mathf.Atan2(Vector3.Dot(new Vector3(rel.x, rel.y, rel.z), achse), rel.w) * Mathf.Rad2Deg);
            var knick = Dreher(rel * Quaternion.Inverse(Quaternion.AngleAxis(roll, achse)));
            float k = knick.magnitude;
            if (k > 62) knick = knick * (62 / k);
            roll = Mathf.Clamp(roll, -105, 105);
            handRoll[i] = handErst ? roll : Naehe(handRoll[i], roll, 10, dt);
            handLok[i] = handErst ? AusDreher(knick) : Quaternion.Slerp(handLok[i], AusDreher(knick), 1 - Mathf.Exp(-12 * dt));
            var hand = q2 * handLok[i] * Quaternion.AngleAxis(handRoll[i], achse);
            q2 = q2 * Quaternion.AngleAxis(handRoll[i] * .55f, achse);
            Setz(o, a, q1); Setz(u, ell, q2); Setz(h, ziel, hand);
        }

        // Palme nach unten, Finger nach f: Zeigefinger liegt zur Körpermitte hin
        static Quaternion Flach(Vector3 f, float s) => Quaternion.LookRotation(f, Vector3.Cross(Vector3.up, f) * -s);

        Griff Ruht(int i, float s, Vector3 a, Quaternion C)
        {
            // Aufrecht hängt der Arm, im Liegen liegt er neben dem Körper auf dem Boden
            float steht = Weich(.35f, .8f, (C * Vector3.up).y);
            var kopfwaerts = Quaternion.Euler(0, yawS + 180 - weltYaw, 0) * Vector3.forward;
            Vector3 seit = C * (Vector3.right * s), vorn = C * Vector3.forward;
            seit.y = vorn.y = 0;
            var p = a + seit * .26f + vorn * .26f - kopfwaerts * .25f;
            p.y = Grund(p) + .045f;
            var f = seit * .5f + vorn * .7f - kopfwaerts * .55f;
            var haengt = a + C * new Vector3(s * .06f, 0, .05f) + Vector3.down * .47f;
            return new Griff
            {
                p = Vector3.Lerp(p, haengt, steht),
                q = Quaternion.Slerp(Flach(f.normalized, s), Quaternion.LookRotation(C * new Vector3(0, -1, .25f), C * new Vector3(-s * .3f, .2f, 1)), steht),
                pol = Vector3.Lerp(Vector3.up * .5f + seit * .7f - vorn * .2f, C * new Vector3(s * .5f, -.4f, -.8f), steht)
            };
        }

        Griff Greift(float s, Vector3 a, Quaternion C, Quaternion zr)
        {
            var d = betrachter is { } auge ? zr * (auge - weltOrt) - a : C * Vector3.forward;
            d = (d.normalized + Vector3.up * .22f).normalized;
            // nicht durch den eigenen Rücken greifen
            float hinten = Vector3.Dot(d, C * Vector3.forward);
            if (hinten < .25f) d = (d + C * Vector3.forward * (.25f - hinten)).normalized;
            float z = .012f + .012f * schwach;
            var p = a + d * (.44f - .10f * schwach) + new Vector3(Mathf.Sin(zeit * 21 + eigen), Mathf.Sin(zeit * 17.3f), Mathf.Sin(zeit * 24.1f)) * z * .6f;
            return new Griff { p = p, q = Quaternion.LookRotation(d, Vector3.up * .8f + C * new Vector3(-s * .4f, .3f, .2f)), pol = Vector3.down * .5f + C * new Vector3(s * .6f, -.5f, 0) };
        }

        Griff Hoch(int i, float s, Vector3 a)
        {
            var v = dreh[(int)K.Brust] * Vector3.forward;
            var Y = Quaternion.Euler(0, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, 0);
            float vor = schutz * (i == 0 ? 1 : .35f);
            var zitter = new Vector3(Mathf.Sin(zeit * 44 + i * 2 + eigen), Mathf.Sin(zeit * 52 + i + eigen), Mathf.Sin(zeit * 39 + i * 3)) * (.006f + .004f * schutz);
            var p = Vector3.Lerp(new Vector3(s * .15f, .27f, .12f), new Vector3(-s * .05f, .17f, .37f), vor);
            return new Griff { p = a + Y * (p + zitter), q = Y * Quaternion.LookRotation(Vector3.Lerp(new Vector3(s * .12f, 1, -.05f), new Vector3(-s * .25f, 1, .30f), vor), new Vector3(-s, .1f, .1f)), pol = Y * new Vector3(s, -.7f, -.05f + .3f * vor) };
        }

        Griff Kriecht(int i, float s, Vector3 a, Quaternion zr)
        {
            var d = Quaternion.Euler(0, yawS + 180 - weltYaw, 0) * Vector3.forward;
            var quer = Vector3.Cross(Vector3.up, d);
            // auf dem Bauch liegt die linke Schulter links von der Kriechrichtung
            float q = Mathf.Repeat(kriechPhase + i * .5f, 1), halt = KriechHalt, laengs, hoch = 0;
            if (q < halt) laengs = Mathf.Lerp(ZUG, 0, q / halt);
            else { float x = (q - halt) / (1 - halt); laengs = ZUG * (x * x * (3 - 2 * x)); hoch = Mathf.Sin(Mathf.PI * x) * .07f; }
            var p = a + d * (.06f + laengs) + quer * s * .10f;
            p.y = Grund(p) + .045f + hoch;
            return new Griff { p = p, q = Flach((d - quer * s * .2f).normalized, s), pol = quer * s + Vector3.up * .45f - d * .2f };
        }
    }
}
