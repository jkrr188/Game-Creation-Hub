using System;
using UnityEngine;

namespace Figur
{
    /// Reihenfolge wie in Basis/Figuren/Modellbau~/figuren.py (NAMEN)
    public enum K
    {
        Becken, Bauch, Brust, Hals, Kopf, SchulterL, OberarmL, UnterarmL, HandL, SchulterR, OberarmR, UnterarmR, HandR,
        OberschenkelL, UnterschenkelL, FussL, ZehenL, OberschenkelR, UnterschenkelR, FussR, ZehenR
    }

    public enum Waffenart { Keine, Gewehr, Pistole }

    /// Maße der Figur in Ruhelage, in Metern, Füße auf 0, Blick +Z. Alle Knochen sind dort ungedreht
    [Serializable]
    public class Masse
    {
        public const int N = 21;
        public static readonly int[] ELTERN = { -1, 0, 1, 2, 3, 2, 5, 6, 7, 2, 9, 10, 11, 0, 13, 14, 15, 0, 17, 18, 19 };
        /// Ort jedes Knochens im Raum der Figur, danach Abstand zum Eltern-Knochen
        public Vector3[] ort = new Vector3[N], ab = new Vector3[N];
        /// Faust: Mitte und Lage des Griffs im Raum der Hand (Z = Fingerrichtung, Y = zum Zeigefinger)
        public Vector3 griffL, griffR, augen;
        public Quaternion griffDrehL = Quaternion.identity, griffDrehR = Quaternion.identity;
        public Waffenart art;
        /// Am Griff der Waffe (Ursprung): Vordergriff, Magazin, Ende der Schulterstütze
        public Vector3 vorn, magazin;
        public float stuetze = -.255f, visier = .098f;
        public bool schild;
    }

    /// Rechnet die Haltung einer Figur aus Tempo, Ziel und Ereignissen. Kein Zugriff auf Szene oder Transform: läuft auch ohne Unity
    /// (unity/werkzeuge/figurentest). Alles im Raum der Figur; nur die Füße merken sich ihren Platz in der Welt, darum rutschen sie nicht.
    public class Haltung
    {
        public readonly Masse m;
        public readonly Vector3[] ort = new Vector3[Masse.N];
        public readonly Quaternion[] dreh = new Quaternion[Masse.N];
        public Vector3 waffeOrt, schildOrt;
        public Quaternion waffeDreh = Quaternion.identity, schildDreh = Quaternion.identity;

        // ---------- Eingaben je Bild ----------
        /// Ort und Blick der Figur in der Welt; tempo in Weltrichtung
        public Vector3 weltOrt, tempo;
        public float weltYaw;
        /// Zielpunkt in der Welt
        public Vector3? ziel;
        public float hocke, lehnen, blind, offen;
        public bool schildDa;
        /// Bodenhöhe unter einem Weltpunkt (nur beim Aufsetzen gefragt)
        public Func<Vector3, float> boden = p => 0;
        /// Zittern der Infizierten, kleine Unterschiede im Atmen
        public float eigen;
        public bool infiziert;
        /// Zivilisten und Begleiter ohne Waffe: Arme schwingen mit, in Deckung schützen die Hände den Kopf
        public bool zivil;
        /// 0…1: gibt auf. Sinkt auf beide Knie, Hände offen neben dem Kopf, zittert. Die Waffe ist dann schon gefallen; 0 ändert keine Zahl
        public float ergeben;

        // ---------- Innerer Zustand ----------
        class Fuss
        {
            public bool luft;
            /// Ballen am Boden (Welt), Blick des Fußes, Anfang und Ende des Schwungs
            public Vector3 platz, von, nach;
            public float yaw, vonYaw, nachYaw, t, dauer, vonHeben;
            public float heben, hoch;
        }
        readonly Fuss[] fuss = { new Fuss(), new Fuss() };
        float phase, laufen, zielen, ducken, neigen, blindW, offenW, hueftYaw, senke, senkeTempo, zeit, brustYaw, blickYaw, blickNick;
        /// Aufgeben: 0…1 gleichmäßig in der Zeit, daraus die einzelnen Bewegungen; eigener Atem, damit er beim Umschalten nicht springt
        float ergT, ergAtem;
        const float ERG_DAUER = 1.35f, ERG_HEBEN = 66, ERG_KNIE = .075f;
        float ladeT = -1, ladeDauer, wurfT = -1, wurfDauer, hiebT = -1;
        Vector3 rueck, rueckTempo, neigTempo;
        Vector3 lokalWeich;
        bool erst = true;
        readonly Feder brust = new Feder(170, 15), becken = new Feder(190, 17), kopf = new Feder(260, 17), armL = new Feder(150, 14), armR = new Feder(150, 14), knie = new Feder(120, 13);

        /// Gedämpfte Feder für Zucken: Drehvektor in Grad
        class Feder
        {
            public Vector3 w, v;
            readonly float k, d;
            public Feder(float k, float d) { this.k = k; this.d = d; }
            public void Schritt(float dt)
            {
                v += (-w * k - v * d) * dt;
                w += v * dt;
                float g = w.magnitude;
                if (g > 34) w *= 34 / g;
            }
            public Quaternion Dreh { get { float g = w.magnitude; return g < .01f ? Quaternion.identity : Quaternion.AngleAxis(g, w / g); } }
        }

        public Haltung(Masse m)
        {
            this.m = m;
            for (int i = 0; i < Masse.N; i++) { ort[i] = m.ort[i]; dreh[i] = Quaternion.identity; }
        }

        // ---------- Ereignisse ----------
        public void Schuss(float staerke) { rueckTempo += new Vector3(0, 26 * staerke, -1.15f * staerke); hiebT = infiziert ? 0 : -1; }
        public void Lade(float s) { ladeT = 0; ladeDauer = Mathf.Max(.4f, s); }
        public void Wirf(float s) { wurfT = 0; wurfDauer = Mathf.Max(.3f, s); }
        public bool Laedt => ladeT >= 0;

        /// zone: 0 Rumpf, 1 Kopf, 2 Arm, 3 Bein, 4 Schild (wie Kampf.Zone); richtung und ort in der Welt
        public void Zuck(int zone, Vector3 richtung, Vector3 wo, float staerke)
        {
            var zurueck = Quaternion.Euler(0, -weltYaw, 0);
            var r = zurueck * richtung;
            var p = zurueck * (wo - weltOrt);
            r.y *= .3f;
            // Achse, um die ein Stoß in Richtung r den Körper kippt; dazu Drehung, wenn der Treffer neben der Mitte sitzt
            var kipp = Vector3.Cross(Vector3.up, r);
            var drall = Vector3.up * Mathf.Clamp(p.x * r.z * 5, -1, 1) * -1;
            float s = 230 * Mathf.Clamp(staerke, .3f, 1.8f);
            switch (zone)
            {
                case 1: kopf.v += (kipp * 3.1f + drall) * s; brust.v += kipp * s * .8f; break;
                case 2:
                    (p.x < 0 ? armL : armR).v += kipp * s * 2.4f;
                    brust.v += (kipp * .35f - Vector3.up * Mathf.Sign(p.x) * r.z * 1.1f) * s;
                    break;
                case 3: knie.v += new Vector3(p.x < 0 ? s : 0, p.x < 0 ? 0 : s, s * .5f); becken.v += (kipp * .5f - drall) * s; brust.v -= kipp * s * .45f; break;
                case 4: brust.v += kipp * s * .55f; becken.v += kipp * s * .25f; break;
                default: brust.v += (kipp * 1.5f + drall * 1.3f) * s; kopf.v -= kipp * s * 1.2f; becken.v += kipp * s * .35f; knie.v += new Vector3(1, 1, 1) * s * .22f; break;
            }
        }

        static float Naehe(float a, float b, float tempo, float dt) => Mathf.Lerp(a, b, 1 - Mathf.Exp(-tempo * dt));
        internal static float Weich(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static float Winkel(float a) { a = Mathf.Repeat(a + 180, 360); return a - 180; }

        /// Schritte je Sekunde (voller Zyklus) und Anteil am Boden, aus dem Tempo
        public static float Takt(float v) => .72f + .30f * v - .020f * v * v;
        public static float Standanteil(float v) => Mathf.Lerp(.64f, .34f, Weich(1.1f, 2.8f, v)) - .07f * Weich(3.5f, 6, v);

        // ---------- Rechnen ----------
        public void Rechne(float dt)
        {
            dt = Mathf.Clamp(dt, 1e-4f, .05f);
            zeit += dt;
            var zurueck = Quaternion.Euler(0, -weltYaw, 0);
            var lokal = zurueck * new Vector3(tempo.x, 0, tempo.z);
            lokalWeich = Vector3.Lerp(lokalWeich, lokal, 1 - Mathf.Exp(-9 * dt));
            float v = lokal.magnitude;
            laufen = Naehe(laufen, Weich(.12f, 1.1f, v), 9, dt);
            float sprint = Weich(4.6f, 6.2f, v) * (ziel == null ? 1 : .35f);
            zielen = Naehe(zielen, ziel != null ? 1 : 0, 7, dt);
            if (!(ergeben > 0)) ducken = Naehe(ducken, hocke, 7, dt); // aus der Hocke geht es ohne Aufstehen auf die Knie
            neigen = Naehe(neigen, lehnen, 8, dt);
            blindW = Naehe(blindW, blind, 9, dt);
            offenW = Naehe(offenW, offen, 9, dt);
            if (ergeben > 0 || ergT > 0)
            {
                // Ein Fuß, der gerade schwingt, bekommt von seinem jetzigen Ort aus ein neues Ziel
                if (ergT == 0) foreach (var f in fuss) if (f.luft) { f.platz.y += f.hoch; f.hoch = 0; Hebe(f, .42f); }
                // wer schon kniend eingeschaltet wird, sinkt nicht noch einmal
                ergT = erst ? Mathf.Clamp01(ergeben) : ergT + Mathf.Clamp(Mathf.Clamp01(ergeben) - ergT, -dt / ERG_DAUER, dt / ERG_DAUER);
                ergAtem += dt * (4.3f + .7f * Mathf.Sin(zeit * .43f + eigen)); // rund 42 Züge je Minute, mal hastiger, mal flacher
            }
            foreach (var f in new[] { brust, becken, kopf, armL, armR, knie }) f.Schritt(dt);
            rueckTempo += (-rueck * 420 - rueckTempo * 30) * dt;
            rueck += rueckTempo * dt;
            if (ladeT >= 0 && (ladeT += dt / ladeDauer) >= 1) ladeT = -1;
            if (wurfT >= 0 && (wurfT += dt / wurfDauer) >= 1) wurfT = -1;
            if (hiebT >= 0 && (hiebT += dt / .55f) >= 1) hiebT = -1;

            // Blick zum Ziel
            float gy = 0, gn = 0;
            if (ziel is { } z)
            {
                float tief = ducken * .42f;
                if (ergT > 0) tief = Mathf.Lerp(tief, .45f, ergT);
                var d = zurueck * (z - weltOrt) - new Vector3(0, m.ort[(int)K.OberarmR].y - tief, 0);
                gy = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -80, 80);
                gn = Mathf.Clamp(-Mathf.Atan2(d.y, Mathf.Sqrt(d.x * d.x + d.z * d.z)) * Mathf.Rad2Deg, -55, 55);
            }
            blickYaw = Naehe(blickYaw, gy, 14, dt);
            blickNick = Naehe(blickNick, gn, 14, dt);

            // Die Hüfte dreht sich ein Stück in die Laufrichtung: seitwärts und rückwärts wie echte Leute, nicht wie auf Schienen
            float richtung = v > .2f ? Mathf.Atan2(lokal.x, lokal.z) * Mathf.Rad2Deg : 0;
            if (Mathf.Abs(richtung) > 105) richtung = Winkel(richtung - 180);
            hueftYaw = Naehe(hueftYaw, richtung * .48f * laufen, 8, dt);

            Schritte(v, dt);
            Rumpf(v, sprint, dt);
            Arme(sprint);
            erst = false;
        }

        // Ruheplatz eines Fußes im Raum der Figur: Waffe im Anschlag heißt linker Fuß vorn; hockend kniet das rechte Bein
        Vector3 Ruhe(int i) => ergeben > 0 ? Vector3.Lerp(RuheStand(i), RuheKnie(i), ergeben) : RuheStand(i);
        /// Beide Knie am Boden, Füße dahinter auf den Ballen
        Vector3 RuheKnie(int i)
        {
            var ballen = Quaternion.Euler(ERG_HEBEN, 0, 0) * m.ab[(int)K.ZehenL];
            float lang = Lang(K.FussL), steigt = m.ort[(int)K.ZehenL].y - ballen.y - ERG_KNIE;
            return new Vector3((i == 0 ? 1 : -1) * m.ort[(int)K.FussL].x * .92f, 0, ERG_KNIE_VOR - Mathf.Sqrt(lang * lang - steigt * steigt) + ballen.z);
        }
        /// Knie etwas vor dem Ursprung, Hüfte dahinter: Das Gewicht sinkt Richtung Fersen
        const float ERG_KNIE_VOR = .10f, ERG_HUEFTE = -.07f;
        Vector3 RuheStand(int i)
        {
            float w = m.ort[(int)K.FussL].x * .78f;
            float k = ducken;
            float a = m.art == Waffenart.Gewehr ? 1 : .5f;
            return i == 0 ? new Vector3(w - .01f - .03f * k, 0, .13f * a + .16f * k + m.ab[(int)K.ZehenL].z * .5f)
                          : new Vector3(-w + .02f * k, 0, -.12f * a - .30f * k + m.ab[(int)K.ZehenR].z * .5f);
        }
        float RuheYaw(int i)
        {
            float y = i == 0 ? -7 : 24 - 20 * ducken;
            return ergeben > 0 ? Mathf.Lerp(y, i == 0 ? 4 : -4, ergeben) : y;
        }

        void Schritte(float v, float dt)
        {
            var W = Quaternion.Euler(0, weltYaw, 0);
            var tw = new Vector3(tempo.x, 0, tempo.z);
            bool geht = v > .22f;
            // seitwärts und rückwärts kleinere, schnellere Schritte
            float quer = v > .1f ? 1 - Mathf.Max(0, Vector3.Dot(lokalWeich / Mathf.Max(lokalWeich.magnitude, .1f), Vector3.forward)) : 0;
            float takt = Takt(v) * (1 + .22f * quer + .12f * ducken), stand = Standanteil(v) + .06f * ducken;
            stand = Mathf.Min(stand, .66f);
            if (geht) phase = Mathf.Repeat(phase + takt * dt, 1);
            for (int i = 0; i < 2; i++)
            {
                var f = fuss[i];
                float seite = i == 0 ? -1 : 1;
                var h = m.ort[(int)(i == 0 ? K.ZehenL : K.ZehenR)];
                if (erst) { f.platz = weltOrt + W * Ruhe(i); f.platz.y = Hoehe(f.platz); f.yaw = weltYaw + RuheYaw(i); }
                float p = Mathf.Repeat(phase + i * .5f, 1);
                if (geht)
                {
                    if (!f.luft && p >= stand && p < .97f) Hebe(f, (1 - p) / takt);
                    // Bein überdehnt (scharfer Haken, plötzlich schneller): sofort nachziehen
                    else if (!f.luft && Weite(f) > .62f * m.ort[(int)K.OberschenkelL].y && !fuss[1 - i].luft) Hebe(f, .22f);
                    if (f.luft)
                    {
                        // Landeplatz: dort, wo die Hüfte beim Aufsetzen sein wird, plus Vorlauf für die halbe Standzeit
                        float rest = Mathf.Max(0, (1 - f.t) * f.dauer), vorlauf = stand / takt * Mathf.Lerp(.47f, .40f, Weich(2, 5, v));
                        float breit = Mathf.Lerp(.72f, .34f, Weich(1, 4, v) * (1 - quer));
                        var mitte = weltOrt + tw * (rest + vorlauf);
                        f.nach = mitte + W * (Quaternion.Euler(0, hueftYaw, 0) * new Vector3(h.x * breit, 0, m.ab[(int)K.ZehenL].z * .55f));
                        f.nachYaw = weltYaw + hueftYaw + seite * (6 - 4 * Weich(1, 4, v));
                    }
                }
                else
                {
                    var r = weltOrt + W * Ruhe(i);
                    float schief = Mathf.Abs(Winkel(weltYaw + RuheYaw(i) - f.yaw)), weg = new Vector3(r.x - f.platz.x, 0, r.z - f.platz.z).magnitude;
                    var g = fuss[1 - i];
                    float gw = Abweichung(1 - i, W);
                    // Beim Hinknien zieht er beide Füße genau nach hinten, danach rutscht er nur nach, wenn es sein muss
                    float darf = ergeben > 0 && ergT < ergeben ? .03f : .13f;
                    if (!f.luft && !g.luft && (weg > darf || schief > 32) && weg + schief * .006f >= gw - .001f) Hebe(f, ergeben > 0 ? .42f : .30f);
                    if (f.luft) { f.nach = r; f.nachYaw = weltYaw + RuheYaw(i); }
                    if (v < .05f) phase = Weite(fuss[0]) > Weite(fuss[1]) ? .62f : .12f; // nächster Schritt beginnt mit dem hinteren Fuß
                }
                if (!f.luft) { AbrollenAmBoden(f, geht ? p / stand : .4f, v, i); continue; }
                f.t += dt / Mathf.Max(f.dauer, .08f);
                if (f.t >= 1) { f.luft = false; f.platz = f.nach; f.platz.y = Hoehe(f.nach); f.yaw = f.nachYaw; f.hoch = 0; f.heben = geht ? -14 * Weich(.4f, 1.6f, v) : ergeben > 0 ? ERG_HEBEN * ergeben : 0; continue; }
                float s = f.t * f.t * (3 - 2 * f.t), lauf = Weich(1.6f, 4.6f, v);
                float yb = f.nach.y;
                f.platz = Vector3.Lerp(f.von, f.nach, s);
                f.platz.y = Mathf.Lerp(f.von.y, yb, s);
                f.yaw = f.vonYaw + Winkel(f.nachYaw - f.vonYaw) * s;
                // Bogen: gehend knapp über dem Boden, laufend schwingt die Ferse zum Gesäß
                f.hoch = Mathf.Sin(Mathf.PI * Mathf.Pow(f.t, .72f)) * (geht ? Mathf.Lerp(.045f, .24f, lauf) * (1 - .5f * quer) : .05f + Mathf.Min(.05f, (f.nach - f.von).magnitude * .15f));
                float bis = -14 * Weich(.4f, 1.6f, v) * (geht ? 1 : 0);
                if (ergeben > 0 && !geht)
                {   // flach über den Boden, landet auf dem Ballen
                    bis = ERG_HEBEN * ergeben;
                    f.hoch *= 1 - .6f * ergeben;
                }
                f.heben = Mathf.Lerp(f.vonHeben + Mathf.Sin(Mathf.PI * f.t) * 26 * lauf, bis, Weich(.15f, .95f, f.t));
            }
        }

        float Abweichung(int i, Quaternion W)
        {
            var r = weltOrt + W * Ruhe(i);
            var f = fuss[i];
            return new Vector3(r.x - f.platz.x, 0, r.z - f.platz.z).magnitude + Mathf.Abs(Winkel(weltYaw + RuheYaw(i) - f.yaw)) * .006f;
        }
        float Weite(Fuss f) { var d = f.platz - weltOrt; return new Vector3(d.x, 0, d.z).magnitude; }
        float Hoehe(Vector3 p) => boden(p);
        void Hebe(Fuss f, float dauer) { f.luft = true; f.t = 0; f.von = f.platz; f.nach = f.platz; f.vonYaw = f.nachYaw = f.yaw; f.dauer = Mathf.Max(.12f, dauer); f.vonHeben = f.heben; }

        // Ferse setzt auf, Sohle flach, dann rollt der Fuß über den Ballen ab. q = 0…1 Anteil der Standzeit
        void AbrollenAmBoden(Fuss f, float q, float v, int i)
        {
            f.hoch = 0;
            float g = Weich(.4f, 1.6f, v), aufsetzen = -14 * g * (1 - Weich(0, .16f, q)), ab = Mathf.Lerp(24, 46, Weich(1, 4, v)) * g * Weich(.52f, 1, q);
            float kniet = i == 1 ? 62 * ducken * (1 - laufen) : 0;
            if (ergT > 0) kniet = Mathf.Lerp(kniet, ERG_HEBEN, Weich(.1f, .6f, ergT) * (1 - laufen));
            f.heben = laufen > .05f || v > .22f ? Mathf.Lerp(f.heben, aufsetzen + ab + kniet, .6f) : Mathf.Lerp(f.heben, kniet, .15f);
        }

        void Rumpf(float v, float sprint, float dt)
        {
            bool geht = v > .22f;
            float g = laufen, lauf = Weich(1.6f, 4.6f, v) * g, kniet = ducken * (1 - g), geduckt = ducken * g;
            float w = phase * Mathf.PI * 2;
            // Becken: Höhe, Wippen, Seitneigung zum Standbein, Schub beim Lehnen
            float hoehe = m.ort[0].y - .022f - .012f * g - .43f * kniet - .27f * geduckt - .035f * lauf;
            hoehe += Mathf.Cos(w * 2 + .5f) * Mathf.Lerp(.016f, .032f, lauf) * g;
            hoehe -= Mathf.Abs(knie.w.x + knie.w.y) * .0035f;
            var b = new Vector3(Mathf.Sin(w) * -.020f * g * (1 - lauf * .6f) + neigen * .13f, hoehe, -.03f * kniet - .06f * geduckt);
            float schwung = Mathf.Cos(w) * Mathf.Lerp(4, 9, lauf) * g;
            var vor = lokalWeich * Mathf.Lerp(2.0f, 2.3f, lauf); // Neigung in Laufrichtung, Grad
            var B = Quaternion.Euler(0, hueftYaw - schwung, 0) * Quaternion.Euler(vor.z * .55f + 6 * kniet + 16 * geduckt, 0, -vor.x * .35f + Mathf.Sin(w) * 2.2f * g);
            float erg = Weich(.05f, .95f, ergT);
            if (erg > 0)
            {   // Hüfte so hoch, dass die Knie gerade aufliegen
                B = Quaternion.Slerp(B, Quaternion.Euler(9, hueftYaw, 0), erg);
                float l = Lang(K.UnterschenkelL), vorn = ERG_KNIE_VOR - ERG_HUEFTE, seit = .07f;
                var hueft = new Vector3(neigen * .05f, ERG_KNIE + Mathf.Sqrt(l * l - vorn * vorn - seit * seit), ERG_HUEFTE);
                var mitte = m.ab[(int)K.OberschenkelL];
                b = Vector3.Lerp(b, hueft - B * new Vector3(0, mitte.y, mitte.z), erg);
            }
            B = becken.Dreh * B;

            // Brust: zum Ziel, Gewehr heißt linke Schulter voran
            float anschlag = m.art == Waffenart.Gewehr ? 36 : m.schild ? -6 : 10;
            float zy = Mathf.Lerp(infiziert ? 0 : 12 * (1 - sprint), blickYaw * .92f + anschlag * (1 - .75f * blindW), zielen);
            if (erg > 0) zy = Mathf.Lerp(zy, blickYaw * .3f, erg);
            brustYaw = erst ? zy : Naehe(brustYaw, zy, 12, dt);
            float atem = Mathf.Sin(zeit * 1.7f + eigen) * 1.1f * (1 - .5f * zielen);
            float nick = Mathf.Lerp(3, 7, zielen) + vor.z + 12 * sprint + 15 * geduckt + 9 * kniet + blickNick * .62f * zielen + blindW * 14 + atem + (infiziert ? 17 : 0);
            // Zusammengesunken, der Atem geht schnell und tief
            float zug = Mathf.Sin(ergAtem), bebt = Beben(0);
            if (erg > 0) nick = Mathf.Lerp(nick, 15 - 2.6f * zug + bebt * .5f, erg);
            var C = Quaternion.Euler(0, brustYaw + schwung * .8f * (1 - .7f * zielen), 0) * Quaternion.Euler(0, -brustYaw, 0)
                * Quaternion.Euler(0, 0, -neigen * 21 - vor.x * .4f) * Quaternion.Euler(0, brustYaw, 0) * Quaternion.Euler(nick, 0, 0);
            if (erg > 0) C = Quaternion.Euler(0, Beben(1) * .5f * erg, Beben(2) * .6f * erg) * C;
            C = brust.Dreh * C;
            if (wurfT >= 0)
            {
                float a = Weich(0, .35f, wurfT) * (1 - Weich(.42f, .60f, wurfT));
                float n = Weich(.40f, .58f, wurfT) * (1 - Weich(.7f, 1, wurfT));
                C = Quaternion.Euler(n * 12 - a * 8, -a * 34 + n * 22, 0) * C;
            }

            // Beine müssen den Boden erreichen: sonst Becken senken, weich
            float brauch = 0;
            for (int i = 0; i < 2; i++)
            {
                var f = fuss[i];
                float L = (Lang(i == 0 ? K.UnterschenkelL : K.UnterschenkelR) + Lang(i == 0 ? K.FussL : K.FussR)) * .988f;
                var h = b + B * m.ab[(int)(i == 0 ? K.OberschenkelL : K.OberschenkelR)];
                // Fuß in der Luft zählt erst kurz vor dem Aufsetzen, damit das Becken nicht springt
                float zaehlt = f.luft ? Weich(.35f, 1, f.t) : 1;
                float fehlt = Fehlt(h, Knoechel(i, out _), L);
                // hinten erst auf den Ballen rollen, dann das Becken senken
                if (!f.luft && f.heben >= 0 && geht) for (int n = 0; n < 6 && fehlt > .004f && f.heben < 60; n++) { f.heben += 5; fehlt = Fehlt(h, Knoechel(i, out _), L); }
                brauch = Mathf.Max(brauch, fehlt * zaehlt);
            }
            if (erst) senke = brauch;
            else senke += Mathf.Clamp(Naehe(senke, brauch, brauch > senke ? 28 : 9, dt) - senke, -.7f * dt, 1.5f * dt);
            b.y -= senke;

            Setz(K.Becken, b, B);
            Haenge(K.Bauch, Quaternion.Slerp(B, C, .5f));
            Haenge(K.Brust, C);
            // Kopf: schaut zum Ziel, Wange an der Schulterstütze
            float anlegen = zielen * (m.art == Waffenart.Gewehr ? 1 : 0) * (1 - blindW) * (ladeT >= 0 ? .4f : 1);
            var kopfZiel = Quaternion.Euler(Mathf.Lerp(infiziert ? 4 : 2 + 6 * sprint, blickNick, zielen) + blindW * 26 + 5 * anlegen,
                Mathf.Lerp(Mathf.Sin(zeit * .31f + eigen) * 16 * (1 - g), blickYaw, zielen), 0)
                * Quaternion.Euler(0, 0, -10 * anlegen + neigen * 9 + (infiziert ? 15 + Mathf.Sin(w) * 5 : 0));
            if (erg > 0)
            {   // Er sieht den Spieler an, hält es nicht aus, schaut zu Boden, sieht wieder hin. Ohne Ziel bleibt der Blick unten
                float schaut = zielen * Weich(-.55f, .15f, Mathf.Sin(zeit * .62f + eigen));
                kopfZiel = Quaternion.Slerp(kopfZiel, Quaternion.Euler(Mathf.Lerp(34 - 2 * zug, Mathf.Clamp(blickNick, -35, 20), schaut) + bebt * .7f,
                    Mathf.Clamp(blickYaw, -65, 65) * Mathf.Lerp(.25f, 1, schaut) + Beben(3) * .8f, Mathf.Sin(zeit * .37f + eigen) * 4), erg);
            }
            kopfZiel = kopf.Dreh * kopfZiel;
            Haenge(K.Hals, Quaternion.Slerp(C, kopfZiel, .5f));
            Haenge(K.Kopf, kopfZiel);
            for (int i = 0; i < 2; i++) Bein(i);
        }

        /// Zittern um 8 Hz, das an- und abschwillt (etwa −1…1); n = eigene Bewegung je Körperteil
        float Beben(int n)
        {
            float t = zeit + n * 1.37f;
            return (Mathf.Sin(t * 51 + eigen) * .6f + Mathf.Sin(t * 37.3f + n * 2.1f) * .4f) * (.6f + .4f * Mathf.Sin(t * 1.9f + eigen + n));
        }

        /// Wie viel tiefer müsste die Hüfte h sein, damit das Bein (Länge L) den Knöchel k erreicht
        static float Fehlt(Vector3 h, Vector3 k, float L)
        {
            float w = Mathf.Min(new Vector3(k.x - h.x, 0, k.z - h.z).magnitude, L * .96f);
            return Mathf.Max(0, h.y - k.y - Mathf.Sqrt(L * L - w * w));
        }

        float Lang(K k) => m.ab[(int)k].magnitude;
        void Setz(K k, Vector3 o, Quaternion q) { ort[(int)k] = o; dreh[(int)k] = q; }
        void Haenge(K k, Quaternion q) { int e = Masse.ELTERN[(int)k]; ort[(int)k] = ort[e] + dreh[e] * m.ab[(int)k]; dreh[(int)k] = q; }

        /// Knöchel aus Ballenplatz und Abrollen, im Raum der Figur
        Vector3 Knoechel(int i, out Quaternion q)
        {
            var f = fuss[i];
            var zr = Quaternion.Euler(0, -weltYaw, 0);
            var p = zr * (f.platz - weltOrt);
            q = Quaternion.Euler(0, f.yaw - weltYaw, 0) * Quaternion.Euler(f.heben, 0, 0);
            var ballen = m.ab[(int)(i == 0 ? K.ZehenL : K.ZehenR)];
            float yb = m.ort[(int)K.ZehenL].y;
            var o = new Vector3(p.x, p.y + yb + f.hoch, p.z);
            if (f.heben < 0)
            {   // auf der Ferse: Drehpunkt unter dem Knöchel, damit die Sohle nicht in den Boden taucht
                var ferse = new Vector3(0, -m.ort[(int)K.FussL].y, -.045f);
                var flach = Quaternion.Euler(0, f.yaw - weltYaw, 0);
                return o - flach * ballen + flach * ferse - q * ferse;
            }
            return o - q * ballen;
        }

        void Bein(int i)
        {
            K o = i == 0 ? K.OberschenkelL : K.OberschenkelR, u = o + 1, fu = o + 2, z = o + 3;
            float seite = i == 0 ? -1 : 1;
            var h = ort[0] + dreh[0] * m.ab[(int)o];
            var k = Knoechel(i, out var fq);
            var vorn = Quaternion.Slerp(dreh[0], Quaternion.Euler(0, fuss[i].yaw - weltYaw, 0), .55f) * new Vector3(seite * (.10f + .10f * ducken * (1 - laufen)), 0, 1);
            if (i == 1) vorn += Vector3.down * ducken * (1 - laufen) * .6f;
            Zwei(h, ref k, m.ab[(int)u], m.ab[(int)fu], vorn, out var kn, out var q1, out var q2);
            Setz(o, h, q1); Setz(u, kn, q2); Setz(fu, k, fq);
            // Zehen bleiben flach, wenn die Ferse steigt
            float heb = fuss[i].luft ? Mathf.Max(0, fuss[i].heben) * .25f : Mathf.Max(0, fuss[i].heben);
            Setz(z, k + fq * m.ab[(int)z], fq * Quaternion.Euler(-heb, 0, 0));
        }

        /// Zwei Glieder von a nach b; Knick zeigt nach pol. Drehungen gegen die Ruhelage, Knick-Ebene gibt die Verdrehung vor
        static void Zwei(Vector3 a, ref Vector3 b, Vector3 r1, Vector3 r2, Vector3 pol, out Vector3 knick, out Quaternion q1, out Quaternion q2)
        {
            float l1 = r1.magnitude, l2 = r2.magnitude;
            var d = b - a;
            float w = d.magnitude, max = (l1 + l2) * .9985f, min = Mathf.Abs(l1 - l2) + .03f;
            var n = w > 1e-4f ? d / w : Vector3.down;
            if (w > max) { w = max; b = a + n * w; }
            if (w < min) { w = min; b = a + n * w; }
            float x = (l1 * l1 - l2 * l2 + w * w) / (2 * w), h = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x));
            var p = pol - n * Vector3.Dot(pol, n);
            p = p.sqrMagnitude > 1e-6f ? p.normalized : Vector3.forward;
            knick = a + n * x + p * h;
            q1 = Rahmen(knick - a, p) * Quaternion.Inverse(Rahmen(r1, Vector3.forward));
            q2 = Rahmen(b - knick, p) * Quaternion.Inverse(Rahmen(r2, Vector3.forward));
        }
        static Quaternion Rahmen(Vector3 laengs, Vector3 vorn) => Quaternion.LookRotation(laengs.normalized, vorn);

        // ---------- Waffe, Schild, Arme ----------
        void Arme(float sprint)
        {
            Griffe(sprint);
            if (ergT > 0) HaendeHoch();
        }

        /// Hände vom letzten Griff nach oben: offen, Handflächen nach vorn, Ellbogen außen. Blendet über die fertige Armhaltung, darum springt nichts
        void HaendeHoch()
        {
            var C = dreh[(int)K.Brust];
            var aufrecht = Quaternion.Slerp(Quaternion.Euler(0, brustYaw, 0), C, .45f);
            float g = m.ort[(int)K.OberarmR].y / 1.37f, atmet = Mathf.Sin(ergAtem - .4f);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1, w = Weich(i == 0 ? 0 : .05f, i == 0 ? .68f : .75f, ergT);
                if (w <= 0) continue;
                K sch = i == 0 ? K.SchulterL : K.SchulterR, oa = sch + 1, ua = sch + 2, h = sch + 3;
                // Ausgang: wo die Hand gerade ist und wohin der Ellbogen zeigt
                var vonOrt = ort[(int)h] + dreh[(int)h] * (i == 0 ? m.griffL : m.griffR);
                var vonDreh = dreh[(int)h] * (i == 0 ? m.griffDrehL : m.griffDrehR);
                var vonPol = (ort[(int)ua] - (ort[(int)oa] + ort[(int)h]) * .5f).normalized;
                var vonSch = dreh[(int)sch];
                // Schlüsselbeine heben sich mit den Armen und mit dem Atem
                Haenge(sch, Quaternion.Slerp(vonSch, C * Quaternion.Euler(0, 0, s * (11 + 2 * atmet)), w));
                var a = ort[(int)sch] + dreh[(int)sch] * m.ab[(int)oa];
                // Die Arme werden müde: Die Hände sinken langsam und gehen wieder hoch
                float muede = (.5f + .5f * Mathf.Sin(zeit * .5f + eigen + i * .8f)) * .03f;
                var p = a + aufrecht * new Vector3(s * .17f, .27f - muede, .11f) * g + new Vector3(Beben(4 + i), Beben(6 + i), Beben(8 + i)) * .0045f;
                var q = aufrecht * Quaternion.LookRotation(new Vector3(s * .16f, 1, -.10f), new Vector3(-s, .12f, .12f)) * Quaternion.Euler(Beben(5 + i) * 1.8f, 0, Beben(7 + i) * 1.4f);
                p = Vector3.Lerp(vonOrt, p, w) + aufrecht * new Vector3(s * .07f, 0, .05f) * Mathf.Sin(Mathf.PI * w); // außen herum, nicht durch Gesicht oder Weste
                Hand(i, p, Quaternion.Slerp(vonDreh, q, w), Vector3.Lerp(vonPol, aufrecht * new Vector3(s, -.75f, -.25f).normalized, w));
            }
        }

        void Griffe(float sprint)
        {
            var C = dreh[(int)K.Brust];
            // Schlüsselbeine gehen ein Stück mit
            Haenge(K.SchulterL, C * Quaternion.Euler(0, 6 * zielen, 0));
            Haenge(K.SchulterR, C * Quaternion.Euler(0, 0, 0));
            if (zivil) { Haende(sprint); return; }
            if (m.art == Waffenart.Keine) { Klauen(); return; }

            float rs = rueck.z, rn = rueck.y;
            var zielDreh = Quaternion.Euler(blickNick, blickYaw, 0);
            var auge = ort[(int)K.Kopf] + dreh[(int)K.Kopf] * m.augen;
            var tasche = ort[(int)K.SchulterR] + dreh[(int)K.SchulterR] * (m.ab[(int)K.OberarmR] + new Vector3(-.055f, -.005f, .085f));
            Vector3 an, locker;
            Quaternion lockerDreh;
            if (m.art == Waffenart.Gewehr)
            {
                // Anschlag: Stütze in der Schulter, Visier vor dem Auge – ein Mittel aus beidem, der Kopf legt sich dazu
                var nachStuetze = tasche - zielDreh * new Vector3(0, -.012f, m.stuetze);
                var nachAuge = auge - zielDreh * new Vector3(0, m.visier + .004f, -.145f);
                an = Vector3.Lerp(nachStuetze, nachAuge, .45f);
                // locker: quer vor dem Bauch, Lauf nach links unten; im Sprint hochkant vor der Brust
                locker = ort[(int)K.Brust] + C * new Vector3(.135f, Mathf.Lerp(-.06f, .06f, sprint), .235f);
                lockerDreh = C * Quaternion.Euler(Mathf.Lerp(33, -28, sprint), Mathf.Lerp(-52, -48, sprint), 14);
            }
            else if (m.schild)
            {
                // Pistole schaut rechts am Schild vorbei; mit offenem Schild gestreckt
                an = tasche + zielDreh * new Vector3(Mathf.Lerp(.115f, -.06f, offenW), .03f, Mathf.Lerp(.36f, .44f, offenW));
                locker = ort[(int)K.Becken] + dreh[0] * new Vector3(.27f, .10f, .20f);
                lockerDreh = C * Quaternion.Euler(38, -6, 0);
            }
            else
            {
                an = tasche + zielDreh * new Vector3(-.10f, .07f, .44f);
                locker = ort[(int)K.Becken] + dreh[0] * new Vector3(.20f, .12f, .26f);
                lockerDreh = C * Quaternion.Euler(45, -14, 0);
            }
            float a = zielen * (1 - .55f * sprint);
            waffeOrt = Vector3.Lerp(locker, an, a);
            waffeDreh = Quaternion.Slerp(lockerDreh, zielDreh, Mathf.Clamp01(a * 1.15f));
            // Laufen wippt mit, Atem lässt den Lauf wandern
            float ph = phase * Mathf.PI * 2;
            waffeOrt += new Vector3(Mathf.Sin(ph) * .008f, -Mathf.Abs(Mathf.Sin(ph)) * .010f, 0) * laufen;
            if (blindW > .01f)
            {   // Blindfeuer: über den Kopf, Lauf nach vorn unten
                var hoch = ort[(int)K.Kopf] + new Vector3(.10f, .27f, .19f);
                waffeOrt = Vector3.Lerp(waffeOrt, hoch, blindW);
                waffeDreh = Quaternion.Slerp(waffeDreh, zielDreh * Quaternion.Euler(4, 0, 22), blindW);
            }
            Vector3 linksOrt = waffeOrt + waffeDreh * m.vorn;
            Quaternion linksDreh = waffeDreh * (m.art == Waffenart.Gewehr ? UNTER : Quaternion.Euler(0, 0, -20));
            if (ladeT >= 0) Nachladen(ref linksOrt, ref linksDreh);
            if (wurfT >= 0)
            {
                float s = Weich(0, .12f, wurfT) * (1 - Weich(.9f, 1, wurfT));
                waffeOrt += (ort[0] + dreh[0] * new Vector3(.17f, .16f, .24f) - waffeOrt) * s * .75f;
                waffeDreh = Quaternion.Slerp(waffeDreh, C * Quaternion.Euler(30, -35, 10), s * .8f);
            }
            // Rückstoß und Armtreffer
            waffeOrt += waffeDreh * new Vector3(0, 0, Mathf.Clamp(rs, -.05f, .02f));
            waffeDreh = waffeDreh * Quaternion.Euler(-Mathf.Clamp(rn, -3, 7), 0, 0);
            waffeDreh = armR.Dreh * waffeDreh;
            waffeOrt += new Vector3(armR.w.z, -Mathf.Abs(armR.w.x), -armR.w.x) * -.0035f + new Vector3(0, -(armR.w.magnitude + armL.w.magnitude) * .0022f, 0);

            // Rechte Hand am Pistolengriff
            var griffDreh = waffeDreh * GRIFF;
            Hand(1, waffeOrt + waffeDreh * new Vector3(0, -.045f, -.012f), griffDreh, C * new Vector3(.75f, -.75f, -.45f) + Vector3.right * .2f);
            var linksPol = C * new Vector3(-.45f, -1, -.05f);

            if (m.schild && schildDa)
            {
                float zu = 1 - offenW, tief = ducken * .30f;
                schildOrt = new Vector3(Mathf.Lerp(-.40f, -.095f, zu), Mathf.Lerp(1.08f, 1.12f, zu) - tief + Mathf.Sin(ph * 2) * .008f * laufen, Mathf.Lerp(.36f, .47f, zu))
                    + new Vector3(ort[0].x, 0, 0);
                schildOrt = Quaternion.Euler(0, blickYaw * .55f * zielen, 0) * schildOrt;
                schildDreh = brust.Dreh * Quaternion.Euler(-3 - brust.w.magnitude * .2f, blickYaw * .6f * zielen + Mathf.Lerp(-46, 0, 1 - offenW) * 1, Mathf.Lerp(5, 0, zu));
                linksOrt = schildOrt + schildDreh * new Vector3(0, .02f, -.075f);
                linksDreh = schildDreh * Quaternion.Euler(0, 62, 0) * Quaternion.Euler(0, 0, 8);
                linksPol = new Vector3(-.75f, -.65f, -.2f);
            }
            else if (m.schild && zielen < .5f && ladeT < 0) { linksOrt = Vector3.Lerp(ort[0] + dreh[0] * new Vector3(-.27f, .02f, .12f), linksOrt, zielen * 2); }
            if (wurfT >= 0) WurfArm(C, ref linksOrt, ref linksDreh, ref linksPol);
            if (armL.w.sqrMagnitude > 1) linksOrt += new Vector3(-armL.w.z, -Mathf.Abs(armL.w.x), armL.w.x) * .006f;
            Hand(0, linksOrt, linksDreh, linksPol);
        }

        // Griffrahmen: Y = zum Zeigefinger, Z = Finger nach vorn
        static readonly Quaternion GRIFF = Quaternion.Euler(-15, 0, 0);
        // Linke Hand unter dem Vorderschaft: Zeigefinger zur Mündung, Finger fassen nach rechts oben
        static readonly Quaternion UNTER = Quaternion.LookRotation(new Vector3(.80f, .42f, .42f), new Vector3(-.45f, .02f, .89f));

        void Nachladen(ref Vector3 lo, ref Quaternion ld)
        {
            float t = ladeT, kipp = Weich(0, .12f, t) * (1 - Weich(.84f, 1, t));
            waffeDreh = waffeDreh * Quaternion.Euler(-9 * kipp, 5 * kipp, 24 * kipp);
            waffeOrt += dreh[(int)K.Brust] * new Vector3(-.02f, -.055f, .01f) * kipp;
            var vorn = waffeOrt + waffeDreh * m.vorn;
            var mag = waffeOrt + waffeDreh * (m.magazin + new Vector3(0, -.03f, 0));
            var guertel = ort[(int)K.Bauch] + dreh[(int)K.Bauch] * new Vector3(-.10f, .06f, .25f);
            float zumMag = Weich(.03f, .15f, t), runter = Weich(.18f, .34f, t), rauf = Weich(.44f, .62f, t), zurueck = Weich(.80f, .97f, t);
            var p = Vector3.Lerp(vorn, mag, zumMag);
            p = Vector3.Lerp(p, guertel, runter);
            p = Vector3.Lerp(p, mag, rauf);
            p += waffeDreh * Vector3.up * Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - .62f) / .10f)) * .035f; // Klaps von unten
            lo = Vector3.Lerp(p, vorn, zurueck);
            var amMag = waffeDreh * Quaternion.LookRotation(new Vector3(.75f, .1f, .55f), new Vector3(-.1f, 1, .05f));
            ld = Quaternion.Slerp(ld, amMag, zumMag * (1 - zurueck));
        }

        void WurfArm(Quaternion C, ref Vector3 lo, ref Quaternion ld, ref Vector3 pol)
        {
            float t = wurfT, hol = Weich(0, .32f, t), vor = Weich(.38f, .56f, t), zur = Weich(.72f, 1, t);
            var s = ort[(int)K.SchulterL] + dreh[(int)K.SchulterL] * m.ab[(int)K.OberarmL];
            var hinten = s + C * new Vector3(-.16f, .30f, -.20f);
            var oben = s + C * new Vector3(-.05f, .48f, .12f);
            var vorn = s + C * new Vector3(.12f, .06f, .52f);
            var p = Vector3.Lerp(lo, hinten, hol);
            var bogen = Vector3.Lerp(Vector3.Lerp(hinten, oben, vor), Vector3.Lerp(oben, vorn, vor), vor);
            if (vor > 0) p = bogen;
            lo = Vector3.Lerp(p, lo, zur);
            var d = C * Quaternion.LookRotation(new Vector3(0, Mathf.Lerp(.9f, -.3f, vor), Mathf.Lerp(-.3f, 1, vor)), new Vector3(.9f, .2f, .1f));
            ld = Quaternion.Slerp(ld, d, hol * (1 - zur));
            pol = Vector3.Lerp(pol, C * new Vector3(-1, .1f, .25f), hol * (1 - zur));
        }

        void Haende(float sprint)
        {
            float ph = phase * Mathf.PI * 2, eng = Mathf.Max(sprint, Weich(2, 4.6f, lokalWeich.magnitude)), duck = ducken;
            var halb = Quaternion.Slerp(Quaternion.identity, dreh[(int)K.Brust], .5f);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1, schwung = Mathf.Sin(ph + (i == 0 ? 0 : Mathf.PI)) * laufen;
                K o = i == 0 ? K.SchulterL : K.SchulterR;
                var sch = ort[(int)o] + dreh[(int)o] * m.ab[(int)(o + 1)];
                var p = Vector3.Lerp(new Vector3(s * .07f, -.49f, .06f + schwung * .17f), new Vector3(-s * .02f, -.24f + schwung * .06f, .24f + schwung * .15f), eng);
                p = Vector3.Lerp(p, new Vector3(-s * .07f, .10f, .24f), duck * (1 - eng));
                var finger = Vector3.Lerp(Vector3.Lerp(new Vector3(0, -1, .2f), new Vector3(0, .15f, 1), eng), new Vector3(-s * .3f, 1, -.1f), duck * (1 - eng));
                Hand(i, sch + halb * p, Quaternion.LookRotation(halb * finger, new Vector3(-s, .3f, 0)), new Vector3(s * .5f, -.8f, -.6f), true);
            }
        }

        void Klauen()
        {
            float ph = phase * Mathf.PI * 2;
            var C = dreh[(int)K.Brust];
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1;
                var sch = ort[(int)(i == 0 ? K.SchulterL : K.SchulterR)] + dreh[(int)(i == 0 ? K.SchulterL : K.SchulterR)] * m.ab[(int)(i == 0 ? K.OberarmL : K.OberarmR)];
                var haengt = sch + new Vector3(s * .07f, -.50f, .10f + Mathf.Sin(ph + (i == 0 ? 0 : Mathf.PI)) * .16f * laufen);
                var greift = sch + Quaternion.Euler(blickNick, blickYaw, 0) * new Vector3(-s * .05f + Mathf.Sin(zeit * 2.3f + i * 2 + eigen) * .03f,
                    (i == 0 ? .03f : -.07f) + Mathf.Sin(ph + i) * .04f, i == 0 ? .47f : .40f);
                var p = Vector3.Lerp(haengt, greift, zielen);
                if (hiebT >= 0 && i == 1)
                {
                    float hol = Weich(0, .35f, hiebT) * (1 - Weich(.38f, .6f, hiebT)), zu = Weich(.36f, .6f, hiebT) * (1 - Weich(.7f, 1, hiebT));
                    p += C * (new Vector3(.18f, .34f, -.36f) * hol + new Vector3(-.30f, -.20f, .10f) * zu);
                }
                var finger = Vector3.Lerp(new Vector3(0, -1, .25f), new Vector3(0, .25f, 1), zielen);
                Hand(i, p, Quaternion.LookRotation(finger, new Vector3(-s, .3f, 0)) * Quaternion.Euler(0, 0, 0), new Vector3(s * .8f, -.7f, -.5f), true);
            }
        }

        /// Hand an einen Griff legen: Handgelenk aus dem Griffrahmen, Ellbogen über zwei Glieder, Unterarm nimmt die halbe Verdrehung mit
        void Hand(int i, Vector3 griff, Quaternion griffDreh, Vector3 pol, bool frei = false)
        {
            K sch = i == 0 ? K.SchulterL : K.SchulterR, o = sch + 1, u = sch + 2, h = sch + 3;
            var hq = griffDreh * Quaternion.Inverse(i == 0 ? m.griffDrehL : m.griffDrehR);
            var hp = griff - hq * (i == 0 ? m.griffL : m.griffR);
            var a = ort[(int)sch] + dreh[(int)sch] * m.ab[(int)o];
            float max = Lang(u) + Lang(h), w = (hp - a).magnitude;
            if (w > max * .97f)
            {   // Schulter geht mit, wenn der Arm nicht reicht
                var zug = (hp - a) / w * Mathf.Min(.075f, w - max * .97f);
                var soll = a + zug - ort[(int)sch];
                dreh[(int)sch] = Quaternion.FromToRotation(dreh[(int)sch] * m.ab[(int)o], soll) * dreh[(int)sch];
                a = ort[(int)sch] + dreh[(int)sch] * m.ab[(int)o];
            }
            var ziel = hp;
            ZweiArm(a, ref ziel, m.ab[(int)u], m.ab[(int)h], pol, dreh[(int)K.Brust], out var ell, out var q1, out var q2);
            // halbe Verdrehung der Hand auf den Unterarm
            var achse = (ziel - ell).normalized;
            var rel = hq * Quaternion.Inverse(q2);
            float teil = Vector3.Dot(new Vector3(rel.x, rel.y, rel.z), achse);
            float grad = Winkel(2 * Mathf.Atan2(teil, rel.w) * Mathf.Rad2Deg);
            q2 = Quaternion.AngleAxis(grad * .55f, achse) * q2;
            Setz(o, a, q1); Setz(u, ell, q2); Setz(h, ziel, hq);
        }
        static void ZweiArm(Vector3 a, ref Vector3 b, Vector3 r1, Vector3 r2, Vector3 pol, Quaternion eltern, out Vector3 knick, out Quaternion q1, out Quaternion q2)
        {
            float l1 = r1.magnitude, l2 = r2.magnitude;
            var d = b - a;
            float w = Mathf.Max(d.magnitude, 1e-3f), voll = (l1 + l2) * .998f;
            var n = d / w;
            if (w > voll) { w = voll; b = a + n * w; }
            if (w < .12f) { w = .12f; b = a + n * w; }
            float x = (l1 * l1 - l2 * l2 + w * w) / (2 * w), h = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x));
            var p = pol - n * Vector3.Dot(pol, n);
            p = p.sqrMagnitude > 1e-6f ? p.normalized : Vector3.down;
            knick = a + n * x + p * h;
            // kleinste Drehung aus der Ruhelage, dadurch verdreht sich die Schulter kaum
            q1 = Quaternion.FromToRotation(eltern * r1, knick - a) * eltern;
            q2 = Quaternion.FromToRotation(q1 * r2, b - knick) * q1;
        }

        // ---------- Für Prüfungen ----------
        public Vector3 BallenWelt(int i) => weltOrt + Quaternion.Euler(0, weltYaw, 0) * ort[(int)(i == 0 ? K.ZehenL : K.ZehenR)];
        public bool AmBoden(int i) => !fuss[i].luft;
        public float Heben(int i) => fuss[i].heben;
    }
}
