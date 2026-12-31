using Figur;
using UnityEngine;

namespace Figuren
{
    /// Eingebackene Bewegungen des Publikums. Jede hat feste Bilder (Posen.BILDER), Schleifen beginnen bei 0
    public enum Satz { Stehen, Verschraenkt, Taschen, Huefte, Gelaender, Klatschen, Handy, Fahne, Heben, Jubel, Faust, Sitzen, SitzKlatschen, SitzHeben, SitzJubel }

    /// Körpermaße, an denen Hände anliegen: vordere Fläche von Brust und Bauch (Z), halbe Hüftbreite. Ruhelage, Meter
    [System.Serializable] public struct Umfang { public float brust, bauch, huefte; }

    /// Eine Haltung vor dem Umrechnen auf Knochen. Armrichtungen im Raum der Brust (rechts, hoch, vorn), Winkel in Grad
    public struct Vorgabe
    {
        public Vector3 oR, uR, oL, uL;
        /// Drehung der Hand um den Unterarm, + = Daumen nach oben/außen
        public float handR, handL;
        /// Rumpf: vor, zur Seite, um die Hochachse; Kopf ebenso, zusätzlich zum Rumpf ausgeglichen
        public float nick, neig, dreh, kopfNick, kopfNeig, kopfDreh;
        /// Standbein: −1 links … +1 rechts
        public float stand;
        public bool sitzt;
    }

    /// Umfang aus den Ecken der Nahstufe messen: je Ecke aufrufen, knochen = der mit dem größten Gewicht
    public static class PosenMass
    {
        public static void Miss(Masse m, Vector3 v, int knochen, ref Umfang u)
        {
            float hueft = m.ort[(int)K.OberschenkelR].y;
            if (knochen > (int)K.Brust && knochen != (int)K.OberschenkelL && knochen != (int)K.OberschenkelR) return;
            if (knochen == (int)K.Brust && v.y > hueft + .30f && v.y < m.ort[(int)K.OberarmR].y - .02f) u.brust = Mathf.Max(u.brust, v.z);
            if (v.y > hueft && v.y < hueft + .30f) u.bauch = Mathf.Max(u.bauch, v.z);
            if (v.y > hueft - .06f && v.y < hueft + .08f) u.huefte = Mathf.Max(u.huefte, Mathf.Abs(v.x));
        }
    }

    /// Reine Rechnung ohne Szene: Der Bau backt damit die Netze der Ferne (Editor/PublikumBau.cs), Publikum.cs bewegt damit die Leute in der Nähe,
    /// unity/werkzeuge/publikumtest rechnet sie ohne Unity
    public static class Posen
    {
        public static readonly int[] BILDER = { 2, 1, 1, 1, 1, 6, 1, 10, 3, 10, 10, 3, 6, 2, 10 };
        public static readonly int[] ANFANG = Anfaenge();
        public static readonly int GESAMT = ANFANG[ANFANG.Length - 1] + BILDER[BILDER.Length - 1];

        static int[] Anfaenge()
        {
            var a = new int[BILDER.Length];
            for (int i = 1; i < a.Length; i++) a[i] = a[i - 1] + BILDER[i - 1];
            return a;
        }

        public static bool Sitzt(Satz s) => s >= Satz.Sitzen;
        public static bool Schleife(Satz s) => s is Satz.Klatschen or Satz.Fahne or Satz.Jubel or Satz.Faust or Satz.SitzKlatschen or Satz.SitzJubel;
        /// Bild → Anteil für Hole: Schleifen und Varianten i/n, das Heben der Arme liegt zwischen den beiden Enden
        public static float Anteil(Satz s, int bild) => s is Satz.Heben or Satz.SitzHeben ? (bild + 1f) / (BILDER[(int)s] + 1) : (float)bild / BILDER[(int)s];

        // ---------- Haltungen ----------
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static float Sin(float p, float mal = 1, float ab = 0) => Mathf.Sin((p * mal + ab) * 2 * Mathf.PI);

        /// Eigenart eines Typs 0…1 aus seiner Körpergröße. Jeder Typ hat eigene Netze: So steht jeder anders da, ohne dass ein Netz oder ein Aufruf dazukommt
        static float Eigen(Masse m, float mal) => Mathf.Repeat(m.ort[(int)K.Kopf].y * 97.31f * mal + m.ort[(int)K.HandR].x * 53.7f, 1);

        /// p = Anteil 0…1 der Schleife oder der Variante
        public static Vorgabe Hole(Masse m, Umfang f, Satz s, float p)
        {
            var v = Grund(m, f, s, p);
            // Heben mischt zwei fertige Haltungen
            if (s is Satz.Heben or Satz.SitzHeben) return v;
            float a = Eigen(m, 1) - .5f, b = Eigen(m, 3) - .5f, c = Eigen(m, 7) - .5f;
            v.neig += 3.5f * a;
            v.nick += 3 * b;
            v.dreh += 9 * c;
            v.kopfDreh += 16 * a - 6 * c;
            v.kopfNeig += 9 * b;
            v.kopfNick += 4 * c;
            return v;
        }
        static Vorgabe Grund(Masse m, Umfang f, Satz s, float p)
        {
            if (s == Satz.Heben) return Misch(Hole(m, f, Satz.Stehen, 0), Hole(m, f, Satz.Jubel, 0), Weich(p));
            if (s == Satz.SitzHeben) return Misch(Hole(m, f, Satz.Sitzen, 0), Hole(m, f, Satz.SitzJubel, 0), Weich(p));
            // Arme hängen locker, Ellbogen leicht gebeugt
            var v = new Vorgabe { oR = V(.17f, -1, -.04f), uR = V(.05f, -1, .24f), oL = V(-.19f, -1, -.02f), uL = V(-.04f, -1, .20f), sitzt = Sitzt(s), stand = .8f };
            float sch = m.ort[(int)K.OberarmR].y, hueft = m.ort[(int)K.OberschenkelR].y;
            switch (s)
            {
                case Satz.Stehen:
                    if (p <= .25f) break;
                    v.stand = -.8f;
                    v.kopfDreh = 9;
                    v.uR = V(.02f, -1, .34f);
                    switch ((int)(Eigen(m, 5) * 4))
                    {
                        case 0: // eine Hand in der Tasche
                            Arm(m, V(-f.huefte + .018f, hueft + .050f, .005f), V(-.9f, 0, -.9f), true, ref v);
                            break;
                        case 1: // Hand über den Augen gegen die Sonne
                            Arm(m, V(.165f, m.augen.y + m.ort[(int)K.Kopf].y + .005f, f.brust - .005f), V(1, .25f, .15f), false, ref v);
                            v.handR = 85;
                            break;
                        case 2: // Hände auf dem Rücken
                            Arm(m, V(.075f, hueft + .060f, -.165f), V(1, 0, -.5f), false, ref v);
                            Arm(m, V(-.055f, hueft + .085f, -.180f), V(-1, 0, -.5f), true, ref v);
                            break;
                        default: // Hand am Kinn
                            Arm(m, V(.050f, sch + .015f, f.brust + .115f), V(.7f, -1, .1f), false, ref v);
                            v.handR = 60;
                            v.kopfNick = 4;
                            break;
                    }
                    break;
                case Satz.Verschraenkt:
                    v.stand = Eigen(m, 2) < .5f ? -.9f : .7f;
                    v.nick = -2;
                    Gekreuzt(m, f, sch, ref v);
                    break;
                case Satz.Taschen:
                    v.stand = .9f;
                    Arm(m, V(f.huefte - .018f, hueft + .045f, .005f), V(.9f, 0, -.9f), false, ref v);
                    Arm(m, V(-f.huefte + .018f, hueft + .050f, .005f), V(-.9f, 0, -.9f), true, ref v);
                    break;
                case Satz.Huefte:
                    v.stand = -.9f;
                    Arm(m, V(f.huefte + .045f, hueft + .165f, .02f), V(1, 0, -.35f), false, ref v);
                    v.handR = -40;
                    break;
                case Satz.Gelaender:
                    v.nick = 7 + 6 * Eigen(m, 2);
                    v.kopfNick = -4;
                    v.stand = Eigen(m, 5) < .5f ? .9f : -.7f;
                    Arm(m, V(.24f, 1.17f, .42f), V(.6f, -.8f, -.1f), false, ref v);
                    Arm(m, V(-.27f, 1.17f, .40f), V(-.6f, -.8f, -.1f), true, ref v);
                    break;
                case Satz.Klatschen:
                case Satz.SitzKlatschen:
                {
                    float auf = .5f - .5f * Mathf.Cos(p * 2 * Mathf.PI), x = .035f + .13f * auf, h = sch - (v.sitzt ? .20f : .16f) + .13f * (Eigen(m, 5) - .6f);
                    Arm(m, V(x, h - .02f * auf, f.brust + .17f), V(.8f, -1, 0), false, ref v);
                    Arm(m, V(-x, h - .02f * auf, f.brust + .17f), V(-.8f, -1, 0), true, ref v);
                    v.handR = v.handL = 62;
                    v.kopfNick = 2;
                    break;
                }
                case Satz.Handy:
                    Arm(m, V(.085f, m.augen.y + m.ort[(int)K.Kopf].y - .155f, f.brust + .27f), V(.7f, -1, 0), false, ref v);
                    Arm(m, V(-.075f, m.augen.y + m.ort[(int)K.Kopf].y - .165f, f.brust + .26f), V(-.7f, -1, 0), true, ref v);
                    v.handR = v.handL = 55;
                    v.stand = -.4f;
                    break;
                case Satz.Fahne:
                {
                    float w = Sin(p);
                    v.oR = V(.62f + .25f * w, .42f, .52f);
                    v.uR = V(.10f + .55f * w, 1, .28f);
                    v.neig = 3 * w;
                    v.stand = .4f * w;
                    v.kopfNick = -5;
                    break;
                }
                case Satz.Jubel:
                case Satz.SitzJubel:
                {
                    // Einer streckt beide Arme steil, der andere winkelt sie an oder wirft sie weit auseinander
                    float w = Sin(p), w2 = Sin(p, 1, .12f + .3f * Eigen(m, 2)), weit = .5f * Eigen(m, 5), knick = .5f * Eigen(m, 7);
                    v.oR = V(.40f + weit + .12f * w, 1 - .7f * knick, .16f + knick * .4f);
                    v.uR = V(.06f - .3f * knick + .34f * w, 1, .10f);
                    v.oL = V(-.38f - weit + .12f * w2, 1 - .4f * knick, .20f);
                    v.uL = V(-.10f + .34f * w2, 1, .14f);
                    v.nick = -4;
                    v.neig = 2.5f * w;
                    v.kopfNick = -6;
                    v.stand = .3f * w;
                    break;
                }
                case Satz.Faust:
                {
                    float w = Sin(p);
                    v.oR = V(.52f, .85f + .15f * w, .34f);
                    v.uR = V(-.16f, 1, .10f + .16f * w);
                    v.handR = 20;
                    v.uL = V(-.10f, -.7f, .72f);
                    v.oL = V(-.30f, -1, .02f);
                    v.nick = -3 + 2 * w;
                    v.kopfNick = -4;
                    break;
                }
                case Satz.Sitzen:
                    if (p > .5f) // nach vorn gelehnt, Unterarme auf den Schenkeln
                    {
                        v.nick = 21;
                        v.kopfNick = -8;
                        Arm(m, V(.045f, hueft + .235f, f.bauch + .27f), V(1, -.3f, 0), false, ref v);
                        Arm(m, V(-.045f, hueft + .215f, f.bauch + .26f), V(-1, -.3f, 0), true, ref v);
                        v.handR = v.handL = 45;
                    }
                    else if (p > .2f) { v.nick = 3; Gekreuzt(m, f, sch, ref v); }
                    else // Hände auf den Schenkeln
                    {
                        v.nick = 5;
                        Arm(m, V(.135f, hueft + .165f, f.bauch + .15f), V(1, -.2f, -.5f), false, ref v);
                        Arm(m, V(-.125f, hueft + .165f, f.bauch + .17f), V(-1, -.2f, -.5f), true, ref v);
                    }
                    break;
            }
            return v;
        }

        static void Gekreuzt(Masse m, Umfang f, float sch, ref Vorgabe v)
        {
            float z = Mathf.Max(f.brust, f.bauch);
            Arm(m, V(-.055f, sch - .225f, z + .070f), V(.8f, -.7f, .75f), false, ref v);
            Arm(m, V(.060f, sch - .270f, z + .040f), V(-.8f, -.7f, .65f), true, ref v);
            v.handR = 20;
            v.handL = 15;
        }

        /// Arm so beugen, dass das Handgelenk am Ziel liegt (Ruhelage der Figur, Meter); pol = wohin der Ellbogen zeigt
        static void Arm(Masse m, Vector3 ziel, Vector3 pol, bool links, ref Vorgabe v)
        {
            int o = (int)(links ? K.OberarmL : K.OberarmR);
            Beuge(m.ort[o], ziel, m.ab[o + 1].magnitude, m.ab[o + 2].magnitude, pol, out var a, out var u);
            if (links) { v.oL = a; v.uL = u; } else { v.oR = a; v.uR = u; }
        }

        /// Zwei Glieder zum Ziel: Richtungen des ersten und zweiten
        static void Beuge(Vector3 von, Vector3 ziel, float l1, float l2, Vector3 pol, out Vector3 a, out Vector3 u)
        {
            var d = ziel - von;
            float l = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + .02f, l1 + l2 - .004f);
            d = d.normalized;
            float laengs = (l1 * l1 - l2 * l2 + l * l) / (2 * l), quer = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - laengs * laengs));
            var p = (pol - d * Vector3.Dot(pol, d)).normalized;
            var knick = d * laengs + p * quer;
            a = knick / l1;
            u = (d * l - knick) / l2;
        }

        public static float Weich(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }

        /// Arme schwingen dabei vorn herum, nicht durch den Körper
        static Vector3 Bogen(Vector3 a, Vector3 b, float t) => (a.normalized * (1 - t) + b.normalized * t + new Vector3(0, 0, .75f * t * (1 - t) * (1 - Vector3.Dot(a.normalized, b.normalized)))).normalized;

        public static Vorgabe Misch(in Vorgabe a, in Vorgabe b, float t)
        {
            if (t <= 0) return a;
            if (t >= 1) return b;
            float L(float x, float y) => x + (y - x) * t;
            return new Vorgabe
            {
                oR = Bogen(a.oR, b.oR, t), uR = Bogen(a.uR, b.uR, t), oL = Bogen(a.oL, b.oL, t), uL = Bogen(a.uL, b.uL, t),
                handR = L(a.handR, b.handR), handL = L(a.handL, b.handL), nick = L(a.nick, b.nick), neig = L(a.neig, b.neig), dreh = L(a.dreh, b.dreh),
                kopfNick = L(a.kopfNick, b.kopfNick), kopfNeig = L(a.kopfNeig, b.kopfNeig), kopfDreh = L(a.kopfDreh, b.kopfDreh), stand = L(a.stand, b.stand), sitzt = a.sitzt
            };
        }

        // ---------- Auf Knochen umrechnen ----------
        /// Rahmen aus Richtung und Beugeachse
        static Quaternion Rahmen(Vector3 richtung, Vector3 achse) => Quaternion.LookRotation(richtung, achse);

        /// P und W (je 21) im Raum der Figur: Ort und Drehung der Knochen. Ruhelage = m.ort und keine Drehung.
        /// Stehend liegen die Sohlen auf 0, sitzend liegt die Sitzfläche auf 0 und die Füße etwa 42 cm tiefer
        public static void Rechne(Masse m, in Vorgabe v, Vector3[] P, Quaternion[] W)
        {
            float kipp = v.sitzt ? 0 : 4.5f * v.stand;
            const int B = (int)K.Becken;
            var huefte = (m.ort[(int)K.OberschenkelL] + m.ort[(int)K.OberschenkelR]) * .5f;
            W[B] = v.sitzt ? Quaternion.Euler(-10, 0, 0) : Quaternion.Euler(0, 0, kipp * .6f);
            P[B] = v.sitzt ? new Vector3(0, .098f, -.02f) + (m.ort[B] - huefte) : m.ort[B] + new Vector3(.028f * v.stand, -.012f - .006f * Mathf.Abs(v.stand), 0);
            // Wirbelsäule gleicht das Becken aus und trägt die Neigung nach vorn
            float ruecken = v.sitzt ? 10 : 0;
            Dreh(m, P, W, K.Bauch, Quaternion.Euler((ruecken + v.nick) * .55f, v.dreh * .5f, v.neig * .5f - kipp * .5f));
            Dreh(m, P, W, K.Brust, Quaternion.Euler((ruecken + v.nick) * .45f, v.dreh * .5f, v.neig * .5f - kipp * .2f));
            Dreh(m, P, W, K.Hals, Quaternion.Euler(-v.nick * .45f + v.kopfNick * .4f, v.kopfDreh * .4f, -v.neig * .4f + v.kopfNeig * .4f));
            Dreh(m, P, W, K.Kopf, Quaternion.Euler(-v.nick * .45f + v.kopfNick * .6f, v.kopfDreh * .6f, -v.neig * .4f + v.kopfNeig * .6f));
            Arm(m, P, W, K.SchulterR, v.oR, v.uR, v.handR, 1);
            Arm(m, P, W, K.SchulterL, v.oL, v.uL, v.handL, -1);
            Bein(m, P, W, K.OberschenkelR, 1, v);
            Bein(m, P, W, K.OberschenkelL, -1, v);
        }

        static void Dreh(Masse m, Vector3[] P, Quaternion[] W, K k, Quaternion lokal)
        {
            int i = (int)k, e = Masse.ELTERN[i];
            W[i] = W[e] * lokal;
            P[i] = P[e] + W[e] * m.ab[i];
        }

        static void Arm(Masse m, Vector3[] P, Quaternion[] W, K schulter, Vector3 o, Vector3 u, float hand, int seite)
        {
            int s = (int)schulter;
            o = o.normalized;
            u = u.normalized;
            // Schlüsselbein geht mit, sobald der Arm über die Waagerechte steigt
            float hoch = Mathf.Clamp01(o.y * .5f + .5f);
            Dreh(m, P, W, schulter, Quaternion.Euler(0, -seite * 12 * Mathf.Max(0, o.z), seite * 30 * hoch * hoch));
            var brust = W[(int)K.Brust];
            Vector3 a = brust * o, b = brust * u;
            // Beugeachse des Ellbogens; bei fast gestrecktem Arm zeigt die Beuge nach vorn
            Vector3 a0 = m.ab[s + 2].normalized, b0 = m.ab[s + 3].normalized;
            Vector3 vorn = brust * new Vector3(-.35f * seite * hoch, .2f, 1);
            var achse = Vector3.Cross(a, b + vorn * .18f).normalized;
            Vector3 h0 = Vector3.Cross(a0, Vector3.forward).normalized;
            int k = s + 1;
            P[k] = P[s] + W[s] * m.ab[k];
            W[k] = Rahmen(a, achse) * Quaternion.Inverse(Rahmen(a0, h0));
            k = s + 2;
            P[k] = P[s + 1] + W[s + 1] * m.ab[k];
            var unten = Rahmen(b, achse) * Quaternion.Inverse(Rahmen(b0, h0));
            // Elle und Speiche drehen mit der Hand, halb und halb
            W[k] = Quaternion.AngleAxis(-seite * hand * .5f, b) * unten;
            k = s + 3;
            P[k] = P[s + 2] + W[s + 2] * m.ab[k];
            W[k] = Quaternion.AngleAxis(-seite * hand, b) * unten;
        }

        static void Bein(Masse m, Vector3[] P, Quaternion[] W, K schenkel, int seite, in Vorgabe v)
        {
            int o = (int)schenkel;
            P[o] = P[(int)K.Becken] + W[(int)K.Becken] * m.ab[o];
            // Fuß steht fest auf dem Boden: Standbein unter der Hüfte, Spielbein etwas vor und weiter außen
            float frei = Mathf.Clamp01(.5f - v.stand * seite * .5f), knoechel = m.ort[o + 2].y, aus = 9 + 9 * frei;
            var ziel = v.sitzt ? new Vector3(seite * (.115f + .03f * v.stand * seite), knoechel - .42f, .40f + .05f * seite * v.stand) : new Vector3(seite * (.095f + .055f * frei), knoechel, .07f * frei - .015f);
            var fuss = Quaternion.Euler(0, seite * aus, 0);
            Beuge(P[o], ziel, m.ab[o + 1].magnitude, m.ab[o + 2].magnitude, fuss * new Vector3(seite * (v.sitzt ? .25f : 0), v.sitzt ? .8f : 0, 1), out var a, out var u);
            var rechts = fuss * Vector3.right;
            var a0 = m.ab[o + 1].normalized;
            var u0 = m.ab[o + 2].normalized;
            W[o] = Rahmen(a, rechts) * Quaternion.Inverse(Rahmen(a0, Vector3.right));
            P[o + 1] = P[o] + W[o] * m.ab[o + 1];
            W[o + 1] = Rahmen(u, rechts) * Quaternion.Inverse(Rahmen(u0, Vector3.right));
            P[o + 2] = P[o + 1] + W[o + 1] * m.ab[o + 2];
            // Füße der Vorlage zeigen schon leicht nach außen
            var f0 = m.ab[o + 3];
            W[o + 2] = fuss * Quaternion.Euler(0, -Mathf.Atan2(f0.x, f0.z) * Mathf.Rad2Deg, 0);
            P[o + 3] = P[o + 2] + W[o + 2] * m.ab[o + 3];
            W[o + 3] = W[o + 2];
        }

        /// Handy oder Fahnenstange im Raum der Figur, aus der fertigen Haltung. Fahne: Y = Stange nach oben; Handy: Z = Blick der Kamera
        public static void Ding(Masse m, Satz s, float p, Vector3[] P, Quaternion[] W, out Vector3 ort, out Quaternion dreh)
        {
            const int H = (int)K.HandR, G = (int)K.HandL;
            var griff = P[H] + W[H] * m.griffR;
            if (s == Satz.Handy)
            {
                ort = (griff + P[G] + W[G] * m.griffL) * .5f + new Vector3(0, .015f, .012f);
                dreh = Quaternion.Euler(-4, 0, 90);
                return;
            }
            ort = griff;
            float w = Sin(p, 1, -.06f);
            dreh = Quaternion.Euler(12, 0, -38 * w - 4);
        }
    }
}
