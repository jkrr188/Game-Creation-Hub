using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Falllinie
{
    /// Fahrer auf dem Downhill-Rad: steht tief über dem Rad, Arme und Beine federn (Zwei-Knochen-IK), Hände bleiben am Lenker,
    /// Füße auf den Pedalen, ein Finger liegt immer am Bremshebel. Netz und Knochen baut Editor/FalllinieReiter.cs.
    /// Aus dem Motocross-Fahrer weitergeführt. Orte bezogen auf den Rahmen (z nach vorn), Winkel in Grad
    public class Reiter : MonoBehaviour
    {
        /// wurzel = Schulter oder Hüftgelenk, huelse = Handschuhbund (nur Arme). a, b = Längen, s = Seite (rechts +1)
        [Serializable]
        public class Glied
        {
            public Transform wurzel, oben, unten, huelse, ende;
            public float a, b;
            public int s;
            [NonSerialized] public Vector3 knick, ziel;
        }

        /// Gelenke in Ruhe, bezogen auf die Hüftmitte (Lende, Brust, Kopf jeweils auf das Gelenk darunter). Das Netz nimmt dieselben Werte
        public static readonly Vector3 LENDE = new(0, .08f, 0), BRUST = new(0, .18f, 0), HALS = new(0, .315f, .012f);
        public static readonly Vector3 SCHULTER = new(.178f, .165f, -.004f), HUEFTE = new(.092f, -.02f, 0), HANDGELENK = new(0, .030f, -.085f);
        const float KNOECHEL = .077f, FUSS = -.050f; // Sohle bis Knöchel, Pedalachse bis Knöchel nach hinten
        /// Hüfte: locker stehend, tief geduckt, im Wiegetritt
        static readonly Vector3 STAND = new(0, 1.07f, -.43f), TIEF = new(0, .955f, -.55f), TRITT = new(0, 1.10f, -.30f);
        /// Augen in der Ego-Sicht und Schultern dazu (x außen, y, z)
        static readonly Vector3 AUGE = new(0, 1.60f, -.34f), EGO_SCHULTER = new(.235f, -.31f, -.13f);
        /// Aus nächster Nähe wirkt der Ärmel wuchtig, deshalb ist er in der Ego-Sicht etwas schmaler
        const float EGO_ARM = .84f;

        public Rad rad;
        public Transform becken, torso, brust, kopf;
        public Glied[] arme, beine;
        /// In der Ego-Sicht werfen diese Teile nur noch Schatten
        public Renderer[] rumpf;

        /// Gedämpfte Feder in festen kleinen Schritten: gleich bei jeder Bildrate. w = wie schnell, d = Dämpfung (1 = schwingt nicht)
        struct Feder
        {
            public Vector3 x, v;
            public void Zu(Vector3 ziel, float w, float d, float dt)
            {
                int n = Mathf.Clamp(Mathf.CeilToInt(dt * 240), 1, 24);
                float h = dt / n;
                for (int i = 0; i < n; i++)
                {
                    v += ((ziel - x) * (w * w) - v * (2 * d * w)) * h;
                    x += v * h;
                }
            }
            public void Ist(Vector3 z) { x = z; v = default; }
        }

        // haltung: Hocke, Wiegetritt, Kurve · hand: Whip, Bremse, Gewicht · auge: seitlich, Anheben, zurück · blick: Nicken, Drehen, Neigen
        Feder haltung, huefte, stoss, rumpfW, kopfW, hand, auge, blick, spreiz;
        Vector3 ortAlt, vAlt, sturzOrt;
        Quaternion sturzDreh;
        float zeit, sturzT;
        bool versteckt, neu = true, luftAlt;

        void Verstecke(bool v)
        {
            if (v == versteckt) return;
            versteckt = v;
            foreach (var r in rumpf) r.shadowCastingMode = v ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        static float Rausch(float t, float n) => Mathf.PerlinNoise(t, n * 7.3f + .5f) - .5f;
        static float Weich(float v, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v));
        /// Kommt der Grenze g nur immer näher, statt hart anzuschlagen
        static float Grenze(float v, float g) => g * (1 - Mathf.Exp(-v / g));

        /// y zeigt entlang des Glieds, z möglichst nach „vorn“ (Knie, Ellbogen), damit sich die Kleidung nicht verdreht
        static void Lege(Transform g, Vector3 von, Vector3 nach, Vector3 vorn)
        {
            var y = (nach - von).normalized;
            var z = (vorn - y * Vector3.Dot(vorn, y)).normalized;
            g.localPosition = von;
            g.localRotation = Quaternion.LookRotation(z, y);
        }

        /// Streckt das Glied von A nach C, pol = wohin Ellbogen oder Knie zeigen, ansatz = Richtung, in der der Stoff aus dem Rumpf kommt, dick = Umfang
        void Loese(Glied g, Vector3 A, Vector3 C, Vector3 pol, Vector3 ansatz, float dick = 1)
        {
            var d = C - A;
            float l = d.magnitude, dehn = Mathf.Clamp(l / ((g.a + g.b) * .985f), 1, 1.2f), la = g.a * dehn, lb = g.b * dehn;
            g.oben.localScale = g.unten.localScale = new Vector3(dick, dehn, dick);
            l = Mathf.Clamp(l, Mathf.Abs(la - lb) + .02f, la + lb - .002f);
            var u = d.normalized;
            float c = (la * la + l * l - lb * lb) / (2 * la * l), s = Mathf.Sqrt(Mathf.Max(0, 1 - c * c));
            var v = (pol - u * Vector3.Dot(pol, u)).normalized;
            g.knick = A + u * (la * c) + v * (la * s);
            Lege(g.oben, A, g.knick, v);
            Lege(g.unten, g.knick, A + u * l, v);
            g.wurzel.localPosition = A;
            g.wurzel.localRotation = Quaternion.FromToRotation(g.oben.localRotation * Vector3.up, ansatz) * g.oben.localRotation;
        }

        public void Zeige(Stand l, bool ego, float dt)
        {
            if (l.sturz) { Stuerze(l, ego, dt); return; }
            if (transform.parent != rad.koerper) { transform.SetParent(rad.koerper, false); neu = true; }
            sturzT = 0;
            Verstecke(ego);
            zeit += dt;
            if ((l.ort - ortAlt).sqrMagnitude > 9) neu = true;
            float tempo = Mathf.Abs(l.tempo), schnell = Mathf.Clamp01(tempo / 16);
            var fahrt = l.haltung * Vector3.forward;
            float neig = Mathf.Asin(Mathf.Clamp(fahrt.y, -1, 1)) * Mathf.Rad2Deg, yaw = Mathf.Atan2(fahrt.x, fahrt.z) * Mathf.Rad2Deg, kipp = l.kipp * Mathf.Rad2Deg;

            // ---- Was der Fahrer will ----
            float tritt = l.luft ? 0 : Mathf.Clamp01(l.pedal * 1.4f) * (1 - Mathf.Clamp01(l.bremse * 2));
            float bereit = Weich(tempo, 3, 9), duck = Mathf.Clamp01(Mathf.Max(l.hocke, .22f * bereit + (l.luft ? .12f : 0)));
            var zHaltung = new Vector3(duck, tritt, l.luft ? 0 : Mathf.Clamp(l.kipp / .6f, -1, 1));
            var zHand = new Vector3(Mathf.Clamp(l.whip / .8f, -1.25f, 1.25f), l.bremse, l.gewicht);
            Folge(ref haltung, zHaltung, 9, 1, dt);
            Folge(ref hand, zHand, 15, .9f, dt);
            float hocke = Mathf.Clamp01(haltung.x.x), wiege = Mathf.Clamp01(haltung.x.y), kurve = haltung.x.z, w = hand.x.x, wVor = w + hand.v.x * .06f;

            // ---- Trägheit: Wird das Rad unter ihm schneller oder langsamer, will der Körper weiter wie bisher ----
            if (neu) { stoss.Ist(default); spreiz.Ist(default); vAlt = fahrt * l.tempo; }
            else if (dt > 0)
            {
                var v = (l.ort - ortAlt) / dt;
                var dv = Vector3.ClampMagnitude(v - vAlt, 12);
                float yr = yaw * Mathf.Deg2Rad;
                vAlt = v;
                stoss.v += new Vector3(0, -dv.y * .52f, -(dv.x * Mathf.Sin(yr) + dv.z * Mathf.Cos(yr)) * .10f);
                if (luftAlt && !l.luft) stoss.v.y -= Mathf.Min(1.6f, Mathf.Max(0, dv.y) * .16f);
                stoss.v.y = Mathf.Clamp(stoss.v.y, -4.5f, 3);
                stoss.Zu(default, 11.5f, .62f, dt);
                spreiz.Zu(default, 9, 1, dt);
            }
            ortAlt = l.ort;
            luftAlt = l.luft;
            float tief = stoss.x.y < 0 ? -Grenze(-stoss.x.y, Mathf.Lerp(.25f, .15f, hocke)) : Grenze(stoss.x.y, .08f);
            float vor = Mathf.Clamp(stoss.x.z, -.1f, .1f), geduckt = -tief, zurueck = Mathf.Max(0, hand.x.z), nachVorn = Mathf.Max(0, -hand.x.z);

            // ---- Hüfte: schiebt in der Kurve zur Außenseite, beim Whip neben das Rad, beim Bremsen nach hinten ----
            var p = Vector3.Lerp(Vector3.Lerp(STAND, TIEF, hocke), TRITT, wiege * .8f);
            p.z += -zurueck * .13f + nachVorn * .10f - hand.x.y * .09f;
            p.x = kurve * .10f - Mathf.Clamp(wVor, -1.5f, 1.5f) * .10f + l.gewichtQuer * .05f + Rausch(zeit * 1.3f, 1) * .012f;
            p.y -= Mathf.Abs(w) * .05f + Mathf.Abs(kurve) * .03f;
            if (wiege > .01f) p.x += Mathf.Sin(l.kurbel) * .03f * wiege;
            Folge(ref huefte, p, 14, .85f, dt);
            p = huefte.x + new Vector3(0, tief, vor - geduckt * .30f);

            // ---- Oberkörper und Blick. Nicken + = nach vorn ----
            float zNick = Mathf.Lerp(Mathf.Lerp(50, 63, hocke), 42, wiege) + (l.luft ? -5 : 0) - hand.x.y * 6 - zurueck * 8 + nachVorn * 5;
            zNick += Mathf.Abs(w) * 5 - Mathf.Clamp(neig, -30, 25) * .35f;
            var zRumpf = new Vector3(zNick, -w * 18 + l.lenk * 7, -kipp * (l.luft ? .12f : .55f) + w * 24);
            var zKopf = new Vector3((l.luft ? 13 : 8) + neig * .8f, l.luft ? -Mathf.Clamp(l.whip * Mathf.Rad2Deg * .85f, -52, 52) : l.lenk * 24, -kipp * .65f);
            Folge(ref rumpfW, zRumpf, 9.5f, .7f, dt);
            Folge(ref kopfW, zKopf, 11, .9f, dt);
            float zittern = (l.luft ? .15f : 1) * schnell;
            float tx = rumpfW.x.x + geduckt * 55 + Rausch(zeit * 1.7f, 2) * 3 + Rausch(zeit * 9, 3) * 2.4f * zittern;
            float ty = rumpfW.x.y + Rausch(zeit * 1.1f, 4) * 3, tz = rumpfW.x.z;
            var R = Quaternion.Euler(0, 0, tz * .55f);
            becken.localRotation = Quaternion.Euler(tx * .62f, 0, 0);
            torso.localPosition = becken.localRotation * LENDE;
            torso.localRotation = Quaternion.Euler(tx, ty * .4f, tz * .2f);
            brust.localRotation = Quaternion.Euler(13 + geduckt * 22, ty * .6f, tz * .25f);
            var oben = torso.localRotation * brust.localRotation;
            Vector3 Schulter(int s) => torso.localPosition + torso.localRotation * BRUST + oben * new Vector3(s * SCHULTER.x, SCHULTER.y, SCHULTER.z);

            Sehen(l, neig, yaw, kipp, w, tief, schnell, dt);
            if (!ego)
                for (int i = 0; i < 4; i++)
                    foreach (var g in arme)
                    {   // Arme reichen immer bis zum Griff
                        var weg = rad.Griff(g.s, out _) - p - R * Schulter(g.s);
                        float zuWeit = weg.magnitude - .56f;
                        if (zuWeit > 0) p += Vector3.Scale(weg.normalized, new Vector3(1, .4f, 1)) * (zuWeit * .6f);
                    }
            transform.localPosition = p;
            transform.localRotation = R;
            var inv = Quaternion.Inverse(R);
            Vector3 Lok(Vector3 q) => inv * (q - p);
            var hin = Quaternion.Inverse(R * oben) * Quaternion.Euler(kopfW.x + new Vector3(Rausch(zeit * 1.9f, 5) * 2.5f + Rausch(zeit * 11, 6) * 1.6f * zittern, Rausch(zeit * .9f, 7) * 5, 0));
            float dreh = Quaternion.Angle(Quaternion.identity, hin);
            kopf.localRotation = dreh > 62 ? Quaternion.Slerp(Quaternion.identity, hin, (62 + Grenze(dreh - 62, 12)) / dreh) : hin;

            // Ego: Die Schultern hängen am Blick, deshalb kommen die Arme immer aus den unteren Bildecken
            var sicht = Quaternion.Inverse(rad.koerper.rotation) * rad.Auge.rotation;
            var augeK = rad.koerper.InverseTransformPoint(rad.Auge.position);
            var sichtFlach = Quaternion.Slerp(sicht, Quaternion.LookRotation(sicht * Vector3.forward), .35f);
            foreach (var g in arme)
            {
                int s = g.s;
                var gr = rad.Griff(s, out var achse);
                Vector3 sh;
                if (!ego) sh = p + R * Schulter(s);
                else
                {
                    sh = augeK + sichtFlach * new Vector3(s * EGO_SCHULTER.x, EGO_SCHULTER.y, EGO_SCHULTER.z);
                    var weg = gr - sh;
                    float zuWeit = weg.magnitude - .54f;
                    if (zuWeit > 0) sh += weg.normalized * Mathf.Min(zuWeit - Grenze(zuWeit, .04f), .22f);
                }
                // Ellbogen weit außen und hoch (Angriffshaltung), beim Einfedern noch weiter. In der Ego-Sicht tiefer, damit nichts vor der Bahn steht
                float hoch = ego ? -.10f - Mathf.Abs(w) * .5f : Mathf.Lerp(.26f, .50f, hocke) + Mathf.Max(0, kurve * s) * .08f;
                var pol = new Vector3(s, hoch + Rausch(zeit * 1.5f, 8 + s) * .2f, -.30f - geduckt);
                if (ego) pol = sichtFlach * pol;
                Vector3 zurElle = (sh + new Vector3(s * .16f, .02f, 0) - gr).normalized, hinten = default, rauf = default;
                for (int i = 0; i < 2; i++)
                {   // Die Hand liegt auf dem Griff, ihr Rücken folgt dem Unterarm
                    hinten = (zurElle - achse * Vector3.Dot(zurElle, achse)).normalized;
                    hinten = (hinten + new Vector3(0, .16f, -.55f)).normalized;
                    hinten = (hinten - achse * Vector3.Dot(hinten, achse)).normalized;
                    rauf = Vector3.Cross(achse, hinten);
                    var gelenk = Lok(gr + hinten * -HANDGELENK.z + rauf * HANDGELENK.y);
                    Loese(g, Lok(sh), gelenk, inv * pol, ego ? inv * new Vector3(s, .1f, -.3f) : oben * new Vector3(s, .10f, .12f), ego ? EGO_ARM : 1);
                    zurElle = (p + R * g.knick - gr).normalized;
                }
                if (ego)
                {   // der Ärmel läuft unter dem Bildrand weiter, nie ist sein Ende zu sehen
                    var hinab = sichtFlach * new Vector3(s * .10f, -.45f, -.32f);
                    g.wurzel.localPosition = Lok(sh + hinab);
                    g.wurzel.localRotation = Quaternion.FromToRotation(g.oben.localRotation * Vector3.up, inv * -hinab) * g.oben.localRotation;
                }
                Halte(g, Lok(gr), inv * Quaternion.LookRotation(-hinten, rauf));
            }
            foreach (var g in beine)
            {
                int s = g.s;
                float ab = spreiz.x.x;
                var f = rad.PedalOrt(s) + new Vector3(s * ab * .22f, ab * .10f, ab * .06f);
                // Ferse sinkt beim Bremsen und Einfedern; beim Treten geht sie mit der Kurbel mit
                float ferseTief = -4 - geduckt * 60 - hand.x.y * 12 + wiege * (10 + 12 * Mathf.Cos(l.kurbel + (s > 0 ? 0 : Mathf.PI)));
                var fuss = Quaternion.Euler(ferseTief, s * 9, 0);
                var ferse = f + fuss * new Vector3(0, KNOECHEL, FUSS);
                float auf = .34f + geduckt * .8f + Mathf.Max(0, -w * s) * .35f + Mathf.Max(0, -kurve * s) * .45f + Rausch(zeit * 1.4f, 11 + s) * .1f;
                var h = becken.localRotation * new Vector3(s * HUEFTE.x, HUEFTE.y, HUEFTE.z);
                Loese(g, h, Lok(ferse), inv * new Vector3(s * auf, .25f, 1), becken.localRotation * new Vector3(s * .12f, -1, .25f));
                g.ende.localPosition = g.ziel = Lok(ferse);
                g.ende.localRotation = inv * fuss;
            }
            neu = false;
        }

        void Folge(ref Feder f, Vector3 ziel, float w, float d, float dt)
        {
            if (neu) f.Ist(ziel);
            else if (dt > 0) f.Zu(ziel, w, d, dt);
        }

        // ---------- Sicht aus dem Helm ----------
        /// Tangens unter der Bildmitte, in dem die Griffe stehen sollen: höher verdeckt die Hand die Bahn, tiefer fällt sie aus dem Bild
        /// (unterer Bildrand bei 76° Blickwinkel: −.78)
        const float GRIFF_OBEN = -.38f, GRIFF_UNTEN = -.70f;

        void Sehen(Stand l, float neig, float yaw, float kipp, float w, float tief, float schnell, float dt)
        {
            // Der Kopf gleicht Nicken und Rollen zum Teil aus und schaut in die Kurve. Im Whip dreht und neigt er sich ein Stück mit dem Rad mit,
            // sonst steht der Lenker hochkant im Bild und die untere Hand verschwindet
            float whip = l.whip * Mathf.Rad2Deg, quer = l.luft ? Weich(Mathf.Abs(whip), 6, 40) : 0;
            float zNick = -neig * .82f + 12 + 6 * quer, zYaw = -whip * Mathf.Lerp(.55f, .40f, quer) + (l.luft ? 0 : l.lenk * 7);
            float zRoll = kipp * (l.luft ? Mathf.Lerp(.30f, .80f, quer) : .42f);
            Folge(ref blick, new Vector3(zNick, zYaw, zRoll), 15, 1, dt);
            float z = (l.luft ? .12f : 1) * schnell * l.effekte;
            var ruck = new Vector3(Rausch(zeit * 17, 21) * .45f, Rausch(zeit * 13, 22) * .32f, 0) * z;
            // Yaw läuft ohne Feder mit dem Rad mit, sonst hinge der Blick in schnellen Kurven nach
            var dreh = Quaternion.Euler(blick.x.x + ruck.x, yaw + blick.x.y + ruck.y, blick.x.z);
            var ort = AUGE + new Vector3(Rausch(zeit * 21, 23) * .004f * z, tief * .55f + Rausch(zeit * 27, 24) * .006f * z, -Mathf.Max(0, -tief) * .12f);

            // Steht ein Griff zu hoch im Bild, hebt sich der Kopf, bis die Bahn wieder frei ist, aber nur so weit, dass die andere Hand unten im Bild bleibt.
            // Reicht das nicht, geht er etwas zurück
            var inv = Quaternion.Inverse(dreh);
            var basis = rad.koerper.TransformPoint(ort + new Vector3(auge.x.x, 0, 0));
            float heben = 0, seite = 0, halten = 9;
            foreach (var g in arme)
            {
                var q = inv * (rad.koerper.TransformPoint(rad.Griff(g.s, out _)) - basis);
                q.z = Mathf.Max(.30f, q.z + auge.x.z);
                heben = Mathf.Max(heben, q.y - GRIFF_OBEN * q.z);
                halten = Mathf.Min(halten, q.y - GRIFF_UNTEN * q.z);
                seite += q.x * .5f;
            }
            heben = Mathf.Clamp(Mathf.Min(heben, halten), -.22f, .42f);
            Folge(ref auge, new Vector3(Mathf.Clamp(auge.x.x + seite * .5f, -.10f, .10f), heben, .12f * quer), 13, 1, dt);
            rad.Auge.position = basis + dreh * new Vector3(0, auge.x.y, -auge.x.z);
            rad.Auge.rotation = dreh;
        }

        static void Halte(Glied g, Vector3 ort, Quaternion dreh)
        {
            g.ende.localPosition = g.ziel = ort;
            g.ende.localRotation = dreh;
            g.huelse.localPosition = ort + dreh * HANDGELENK;
            g.huelse.localRotation = Quaternion.FromToRotation(dreh * Vector3.forward, g.unten.localRotation * Vector3.up) * dreh;
        }

        /// Sturz: löst sich vom Rad, überschlägt sich und rudert. Aus der letzten Haltung weich hinein
        void Stuerze(Stand l, bool ego, float dt)
        {
            Verstecke(false);
            var ort = l.fahrer + Vector3.up * .15f;
            var welt = rad.transform.parent;
            if (welt) ort = welt.TransformPoint(ort);
            if (sturzT == 0)
            {
                sturzOrt = transform.position - ort;
                sturzDreh = transform.rotation;
                transform.SetParent(welt, true);
            }
            zeit += dt;
            sturzT += dt;
            float t = zeit, an = Weich(sturzT, 0, .35f), yaw = Mathf.Atan2((l.haltung * Vector3.forward).x, (l.haltung * Vector3.forward).z) * Mathf.Rad2Deg;
            transform.position = ort + sturzOrt * (1 - an);
            transform.rotation = Quaternion.Slerp(sturzDreh, Quaternion.Euler(l.fahrerRoll * Mathf.Rad2Deg * .8f + 70, yaw, l.fahrerRoll * 20), an);
            if (dt > 0)
            {
                rumpfW.Zu(new Vector3(12 + Mathf.Sin(t * 7) * 14, 0, Mathf.Sin(t * 5) * 10), 10, .8f, dt);
                kopfW.Zu(new Vector3(Mathf.Sin(t * 6) * 12, Mathf.Sin(t * 4) * 15, 0), 10, .8f, dt);
            }
            becken.localRotation = Quaternion.Euler(rumpfW.x.x * .4f, 0, 0);
            torso.localPosition = becken.localRotation * LENDE;
            torso.localRotation = Quaternion.Euler(rumpfW.x);
            brust.localRotation = Quaternion.Euler(8, 0, 0);
            kopf.localRotation = Quaternion.Slerp(kopf.localRotation, Quaternion.Euler(kopfW.x), an);
            var oben = torso.localRotation * brust.localRotation;
            foreach (var g in arme)
            {
                int s = g.s;
                var c = Vector3.Lerp(g.ziel, new Vector3(s * (.5f + Mathf.Sin(t * 9 + s) * .15f), .6f + Mathf.Cos(t * 8 + s) * .3f, .15f), an);
                var z = g.ziel;
                var sch = torso.localPosition + torso.localRotation * BRUST + oben * new Vector3(s * SCHULTER.x, SCHULTER.y, SCHULTER.z);
                Loese(g, sch, c, new Vector3(s, -.4f, -.4f), oben * new Vector3(s, .10f, .12f));
                var dreh = Quaternion.Slerp(g.ende.localRotation, g.unten.localRotation * Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, 180, 0), an);
                Halte(g, c - dreh * HANDGELENK, dreh);
                g.ziel = z;
            }
            foreach (var g in beine)
            {
                int s = g.s;
                var c = Vector3.Lerp(g.ziel, new Vector3(s * (.35f + Mathf.Sin(t * 6 + s) * .2f), -.7f, .2f + Mathf.Cos(t * 7 + s * 2) * .3f), an);
                var h = becken.localRotation * new Vector3(s * HUEFTE.x, HUEFTE.y, HUEFTE.z);
                Loese(g, h, c, Vector3.forward, becken.localRotation * new Vector3(s * .12f, -1, .1f));
                g.ende.localPosition = c;
                g.ende.localRotation = Quaternion.Slerp(g.ende.localRotation, g.unten.localRotation * Quaternion.Euler(0, 0, 180), an);
            }
            // Ego: ruhiger Blick von schräg oben auf den gestürzten Fahrer, das ganze Gestrudel im Helm macht nur schlecht
            var q = Quaternion.Euler(24, yaw, 0);
            var soll = ort + Vector3.up * 1.5f - Quaternion.Euler(0, yaw, 0) * Vector3.forward * 2.6f;
            rad.Auge.position = Vector3.Lerp(rad.Auge.position, soll, 1 - Mathf.Exp(-4 * dt));
            rad.Auge.rotation = Quaternion.Slerp(rad.Auge.rotation, q, 1 - Mathf.Exp(-4 * dt));
        }
    }
}
