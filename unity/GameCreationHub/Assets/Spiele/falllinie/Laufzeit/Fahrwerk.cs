using System;
using System.Collections.Generic;
using UnityEngine;

namespace Falllinie
{
    /// Eingabe für einen Rechenschritt
    public struct Steuer
    {
        /// 1 = treten, −1 = beide Bremsen (der Fahrer geht dabei von selbst nach hinten). In der Luft Nase hoch / runter
        public float gas;
        /// Nur die Vorderradbremse, 0…1. Bremst hart, wirft aber über den Lenker, wenn man sie bergab festhält
        public float vorn;
        /// −1 links … 1 rechts · −1 vorn … 1 hinten · −1 links … 1 rechts
        public float lenken, gewicht, gewichtQuer;
        /// pumpen = in die Knie gehen und drücken · springen: halten lädt, loslassen springt
        public bool pumpen, springen, zuruecksetzen, pad;
    }

    public struct Flugbericht { public string name; public float zeit, weite, aufprall, whip; public int note, daneben, punkte; }

    /// Fahrphysik eines Downhill-Rads: reiner Rechenkern in festen 1/60-s-Schritten, ohne Unity-Physik.
    /// Verfahren wie beim Motocross (Fahrwerk.cs dort), aber ohne Motor: Tempo kommt vom Hang, vom Treten bis 49 km/h und vom Pumpen.
    /// Lage: x/y/z = Aufstandspunkt, yaw rechts +, neig + = Nase hoch, kipp − = rechts.
    public class Fahrwerk
    {
        public const float DT = 1 / 60f, WHIP = 1.25f, LEGEN = .9f, STEIF = 14, NICK = .6f, RAD = .365f, FEDERWEG = .2f;
        public const float STRAFE = 2, TOR = 150, AUSSEN = 7, STURZDAUER = 1.6f;

        public readonly Strecke T;
        public Werte B;
        public float x, y, z, yaw, neig, kipp, tempo, vx, vy, vz, hd, hv;
        public float lenk, pedal, brems, vorn, gewicht, heben, hocke, laden, last = 1, gabel, daempfer, kurbel, schlupf, aufprall, rau;
        public readonly float[] raddreh = new float[2];
        public bool boden = true;
        /// Treibt gerade die Kette (sonst knattert der Freilauf)?
        public bool tritt;
        public float sturz, fahrerRoll; public Vector3 fahrerOrt;

        // Lauf
        public float s, quer, zeit, punkte, strafe, flugzeit;
        public int tor, verpasst, stuerze, resets;
        public bool imZiel;
        public readonly List<Flugbericht> fluege = new();
        public readonly List<(string warum, float s)> sturzOrte = new();
        /// Stämme und Felsen: x, y, z, Halbmesser
        public readonly List<Vector4> hindernisse = new();
        public Action<string> Sturz; public Action<Flugbericht> Landung; public Action<bool> TorDurch; public Action Absprung, Ziel, Zurueckgesetzt;

        float pv, yv, gp, wh, rutsch = .6f, gabelV, daempferV, hebRate, stoss, quertrieb, vorrat = 1, nachWhip, sturzRoll, sturzNick, sturzSeite, daneben;
        float lT, lWhip, lDreh, lx, lz; bool lScharf, hop, springt; Teil lF; Vector3 fahrerV;

        static float K(float v, float a, float b) => Mathf.Clamp(v, a, b);
        static float Dreh(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a));
        static float Weich(float a, float b, float q) { float t = Mathf.Clamp01((q - a) / (b - a)); return t * t * (3 - 2 * t); }
        float Hoch(float a, float b) => T.Hoch(a, b);

        public Fahrwerk(Strecke t, Werte b) { T = t; B = b; Neustart(); }

        public void Neustart()
        {
            zeit = punkte = strafe = flugzeit = 0; tor = verpasst = stuerze = resets = 0; imZiel = false; fluege.Clear(); sturzOrte.Clear(); kurbel = 0; gewertet = float.MinValue;
            Setze(T.Start, 0);
        }
        public void Setze(float wo, float v)
        {
            var p = T.Ort(wo, 0, out yaw); x = p.x; y = p.y; z = p.z; s = wo; quer = 0; tempo = hv = v; hd = yaw;
            vx = vy = vz = pv = yv = 0; kipp = lenk = brems = vorn = gewicht = heben = hebRate = hocke = laden = schlupf = quertrieb = sturz = wh = 0;
            gabel = daempfer = gabelV = daempferV = nachWhip = daneben = 0; last = vorrat = 1; rutsch = .6f; boden = true; hop = springt = false; lF = null;
            gp = neig = T.Neigung(x, z, yaw, -.6f, .6f); hv = v * Mathf.Cos(gp); vy = v * Mathf.Sin(gp);
        }
        /// Vor dem verpatzten oder nächsten Sprung einsetzen, mit dem Tempo, das er braucht; sonst ein Stück zurück
        public void Zuruecksetzen(bool kostet)
        {
            if (kostet) { zeit += STRAFE; strafe += STRAFE; }
            resets++; Teil t = null;
            foreach (var f in T.Teile) if (f.Springt && s > f.s - 25 && s < f.ende + 6) t = f;
            if (t != null) { float d = Mathf.Min(t.anlauf, 12) - 1, v = (t.vRoll + t.vTritt) / 2; Setze(Mathf.Max(T.Start, t.s - d), Mathf.Sqrt(Mathf.Max(30, v * v - 2 * d * .8f))); }
            else Setze(Mathf.Max(T.Start, s - 5), 7);
            Zurueckgesetzt?.Invoke();
        }
        public void Stuerzen(string warum)
        {
            if (sturz > 0) return;
            stuerze++; sturzOrte.Add((warum, s)); neig += heben; heben = 0; sturz = STURZDAUER;
            if (boden) { vx = Mathf.Sin(hd) * tempo; vz = Mathf.Cos(hd) * tempo; vy = 1.5f; }
            fahrerOrt = new Vector3(x, y + 1.1f, z); fahrerV = new Vector3(vx * .8f, Mathf.Abs(vy) * .3f + 3, vz * .8f); fahrerRoll = 0;
            vx *= .5f; vz *= .5f; vy = 2.5f; sturzRoll = kipp; sturzSeite = kipp >= 0 ? 1 : -1; sturzNick = warum == "überschlag" ? -7 : 3; boden = false; Sturz?.Invoke(warum);
        }

        public float Whip => boden || Mathf.Sqrt(vx * vx + vz * vz) < 1 ? 0 : Dreh(yaw - Mathf.Atan2(vx, vz));
        public bool Neben => Mathf.Abs(quer) > T.pts[T.Index(s)].breite / 2 + .6f;

        public void Schritt(Steuer e)
        {
            aufprall = 0; if (!imZiel) zeit += DT;
            if (sturz > 0) { if (e.zuruecksetzen && !imZiel) { sturz = 0; Zuruecksetzen(false); } else SturzSchritt(); return; } // R kürzt den Sturz ab
            if (e.zuruecksetzen && !imZiel) { Zuruecksetzen(true); return; }
            Eingabe(ref e);
            if (boden) Am_Boden(e); else In_der_Luft(e);
            if (sturz > 0) return;
            Federung(); Kurbeln(e);
            float whip = Whip, soll = boden ? -Mathf.Atan(quertrieb / Werte.G) * .8f - lenk * .05f : K(-whip * .8f - e.lenken * .08f, -LEGEN, LEGEN);
            kipp += (soll - kipp) * Mathf.Min(1, DT * (boden ? 9 : 10));
            foreach (var b in hindernisse)
                if ((b.x - x) * (b.x - x) + (b.z - z) * (b.z - z) < b.w * b.w && y < b.y + 4) { Stuerzen("baum"); return; }
            Fortschritt();
        }

        // ---------- Eingabe ----------
        void Eingabe(ref Steuer e)
        {
            static float Geh(float a, float b, float auf, float ab) => a + Mathf.Clamp(b - a, -ab * DT, auf * DT);
            if (imZiel) e = new Steuer { gas = tempo > 1 ? -.5f : 0, lenken = e.lenken };
            e.lenken = K(e.lenken, -1, 1); e.gas = K(e.gas, -1, 1);
            pedal = Geh(pedal, boden && heben < .2f ? Mathf.Max(0, e.gas) : 0, 5, 9);
            brems = Geh(brems, Mathf.Max(0, -e.gas), 7, 12); vorn = Geh(vorn, K(e.vorn, 0, 1), 6, 14);
            gewicht += (e.gewicht - gewicht) * Mathf.Min(1, DT * 9);
            // Wer den Whip beim Aufsetzen noch hält, will nicht sofort abbiegen: Die Taste zählt am Boden erst nach kurzer Zeit wieder
            if (boden && nachWhip != 0) { if (e.lenken * nachWhip <= 0) nachWhip = 0; else { nachWhip = Mathf.MoveTowards(nachWhip, 0, DT); e.lenken = 0; } }
            // Tasten kennen nur an und aus: Der Lenker läuft in 0,1 bis 0,2 s ein und kommt schneller zurück. Der Stick ist schon stufenlos
            if (e.pad) lenk += (e.lenken - lenk) * Mathf.Min(1, DT * 14);
            else
            {
                bool rein = Mathf.Abs(e.lenken) > Mathf.Abs(lenk) && e.lenken * lenk >= 0;
                lenk = Mathf.MoveTowards(lenk, e.lenken, DT * (rein ? Mathf.Lerp(10, 6, Mathf.Abs(tempo) / 20) : 12));
            }
            // Leertaste halten = in die Knie, loslassen = abspringen
            springt = !e.springen && laden > 0 && boden;
            if (e.springen) laden = Mathf.Min(1, laden + DT / .32f); else if (!springt) laden = 0;
            float tief = Mathf.Max(e.pumpen ? .75f : 0, e.springen ? laden : 0); hocke += (tief - hocke) * Mathf.Min(1, DT * 13);
            vorrat = K(vorrat + (e.pumpen ? -DT / .42f : DT / .3f), 0, 1);
        }

        // ---------- Boden ----------
        void Am_Boden(Steuer e)
        {
            int i = T.Index(s); var p = T.pts[i]; var teil = T.Bei(s); bool neben = Neben;
            rau = neben ? .45f : teil?.art == "steinfeld" ? 1 : teil?.art == "wurzeln" ? .75f : .12f;
            if (T.Neigung(x, z, hd, 0, .8f) > 1.05f) { if (tempo > 7) { Stuerzen("wand"); return; } tempo = Mathf.Min(tempo, -1); }
            float gn = T.Neigung(x, z, hd, -.35f, .35f), v = Mathf.Abs(tempo);

            // Längs: Hang, Treten, Rollen, Bremsen. Steine und Wurzeln kosten Tempo, tief in den Knien nur halb so viel
            float rollen = Werte.ROLLEN + (neben ? 3.2f : 0) + (rau > .5f && !neben ? rau * 1.1f * (1 - .5f * hocke) : 0);
            float schub = B.Zug(tempo, pedal * (neben ? .6f : 1), gn, rollen) + Pumpen(e, gn);
            float halt = (neben ? .7f : 1) * (rau > .5f && !neben ? .85f : 1), bremse = Mathf.Min(B.bremse * Mathf.Max(brems, vorn * .75f), B.grip * halt * K(last, .4f, 1.3f));
            schub -= tempo > .3f ? bremse : 0; tempo += schub * DT;
            if (brems > .1f && tempo < .3f || tempo < -1.5f) tempo = Mathf.Max(0, tempo);
            wh += (K(schub * .008f, -.07f, .05f) - wh) * Mathf.Min(1, DT * 8);
            if (Nase(gn)) { Stuerzen("überschlag"); return; }

            Lenke(e, p, halt, neben, v);

            float druck = Dreh(gn - gp) / DT * tempo; gp = gn;
            last += (K(Mathf.Cos(gn) + druck / Werte.G, 0, 2.4f) - last) * Mathf.Min(1, DT * 12);
            // Der Boden kann nur drücken: Fällt er schneller weg als die Schwerkraft zieht, fliegt das Rad.
            // Über Wellen und Kuppen schluckt der Fahrer das mit Armen und Beinen, an Sprungkanten nicht
            bool kante = T.Bei(s, .5f, 1) is { Springt: true };
            float frei = vy - Werte.G * DT, ober = Mathf.Sin(gn) * tempo, zieh = kante ? 0 : 2.4f * Werte.G * DT;
            bool fliegt = tempo > 3 && frei - zieh > ober + .1f || springt && tempo > 1;
            if (springt) { float kraft = Sprungkraft(); vy = Mathf.Max(frei, ober) + kraft; hop = true; laden = 0; }
            else if (fliegt) { vy = frei; tempo = Mathf.Sqrt(hv * hv + frei * frei); }
            else { vy = ober; hv = Mathf.Cos(gn) * tempo; }
            vx = Mathf.Sin(hd) * hv; vz = Mathf.Cos(hd) * hv; x += vx * DT; y += vy * DT; z += vz * DT;
            if (!fliegt) { pv += (Dreh(gn - neig) * 800 - pv * 48) * DT; neig += pv * DT; }
            float h = Hoch(x, z);
            if (springt || y - h > (fliegt ? .06f : .22f)) Abheben(e); else if (!fliegt || y < h) y = h;
        }

        /// Drücken, wo es hinuntergeht, gibt Tempo; drücken, wo es hinaufgeht, kostet welches. Nach 0,4 s sind die Beine gestreckt, dann loslassen.
        /// Wer nur tritt, nimmt in den Wellen von selbst etwas Schwung mit
        float Pumpen(Steuer e, float gn)
        {
            float ab = -Mathf.Sin(gn - Mathf.Atan(T.Grundsteigung(s))); var t = T.Bei(s); if (t != null && t.Springt && s < t.Landung) return 0;
            float druck = e.pumpen ? vorrat > 0 ? 1 : 0 : e.gas > .1f && ab > 0 ? .3f : 0;
            return Mathf.Abs(ab) < .03f || tempo < 3 ? 0 : 13 * B.pumpen * ab * druck * (tempo > B.spitze ? 0 : 1);
        }

        /// Gewicht hinten hebt das Vorderrad ein Stück (Manual). Nur Vorderbremse, bergab und ohne Gewicht hinten: Das Hinterrad steigt, nach gut 0,7 s über den Lenker
        bool Nase(float gn)
        {
            float bremst = vorn * B.bremse * .75f * K((tempo - 2.5f) / 2, 0, 1) * K(last, 0, 1.3f), kippen = bremst - Werte.G * Mathf.Sin(gn) - 5.8f - 3.6f * gewicht;
            if (vorn > .3f && kippen > 0) { hebRate -= kippen * 1.05f * DT; heben += hebRate * DT; return heben < -1; }
            float soll = gewicht > .3f && brems < .1f && tempo > 2.5f ? .42f * gewicht : 0; float k = soll > 0 ? 26 : 60;
            hebRate += ((soll - heben) * k - hebRate * 2 * Mathf.Sqrt(k)) * DT; heben += hebRate * DT; return false;
        }

        /// Bis zur Haftgrenze fährt das Rad den Bogen, den der Lenker will. Darüber rutscht es gutmütig: Es verliert Tempo und fängt sich beim Loslassen
        void Lenke(Steuer e, Punkt p, float halt, bool neben, float v)
        {
            float innen = K(e.gewichtQuer * (Mathf.Abs(lenk) > .05f ? Mathf.Sign(lenk) : 0), -1, 1);
            float rate = (1 + .12f * innen) * (1 - .6f * K(Mathf.Abs(heben), 0, 1)) * Mathf.Min(B.lenkung, v * .45f) / (1 + v * .035f), will = lenk * rate * (tempo < 0 ? -1 : 1);
            if (!neben && tempo > 3)
            {   // Der Anlieger trägt halb mit, den Rest muss man lenken. Auf Geraden zieht es sanft in Wegrichtung, Rampen und Holzsteg führen stärker
                var t = T.Bei(s, 12); float fuehrt = t is { Springt: true } && s < t.Kante ? 1 : 0, zu = Dreh(p.yaw - quer * .035f - hd);
                if (Mathf.Abs(zu) < 1)
                {
                    float hilfe = K(zu * (2.4f + 1.8f * fuehrt), -.6f, .6f) * (Mathf.Abs(p.k) > .01f ? .45f : 1) * (1 - Mathf.Min(1, Mathf.Abs(lenk) * 2) * (1 - .4f * fuehrt));
                    will = will * (1 - .5f * fuehrt) + p.k * tempo * .55f + hilfe;
                }
            }
            float kurve = 0;
            if (v > 1.5f)
            {
                rutsch = Mathf.Max(.55f, rutsch - DT * 1.2f);
                // Im Anlieger trägt die Schräge mit, weiter außen am Rand noch mehr
                float bank = neben ? 0 : Mathf.Abs(p.bank) * (p.k * will > 0 ? 1 : 0) * (1 + .7f * K(-Mathf.Sign(p.k) * quer / (p.breite * .5f), 0, 1)) * Werte.G;
                float max = (B.grip * halt + bank) * (1 + .12f * innen) * K(last, .3f, 1.35f) / v, slip = K(Dreh(yaw - hd), -rutsch, rutsch);
                float drift = K(Mathf.Abs(will) / max - 1, 0, 1) * (.24f + .21f * brems) * K(1.3f - v * .02f, .6f, 1), soll = K(will, -max, max) / STEIF + Mathf.Sign(will) * drift;
                kurve = K(slip * STEIF, -max, max);
                yv = Mathf.MoveTowards(yv, yv + (K(K(will, -max, max) + (soll - slip) * 7, -3.6f, 3.6f) - yv) * DT * 18, DT * 22);
                yaw = hd + slip + yv * DT; hd += kurve * DT; schlupf = Mathf.Abs(slip);
                tempo -= Mathf.Sign(tempo) * Mathf.Max(0, schlupf - .14f) * 14 * DT;
            }
            else { yv = will; yaw += yv * DT; hd = yaw; schlupf = 0; }
            quertrieb = kurve * tempo;
        }

        float Sprungkraft()
        {
            // An gebauten Sprüngen reicht ein kleiner Zusatz, sonst springt man über den Landehang hinaus
            bool gebaut = T.Bei(s, 1, 1) is { Springt: true }; return B.sprung * (.5f + .5f * laden) * (gebaut ? .22f : 1);
        }
        void Abheben(Steuer e)
        {
            if (!hop && laden > 0) { vy += Sprungkraft(); laden = 0; } // noch in den Knien über die Kante: springt mit
            neig += heben; heben = hebRate = 0; boden = false; lF = T.Bei(s, 1, 2); if (lF is { Springt: false }) lF = null;
            pv = Bogen() * (hop && lF == null ? .5f : 1); yv = lF == null ? yv * .3f : K(lenk * 1.6f, -1.6f, 1.6f); // wer schon einlenkt, nimmt den Schwung in den Whip mit
            lT = lWhip = lDreh = 0; lx = x; lz = z; lScharf = !(e.gas > 0); Einteilen(); Absprung?.Invoke();
        }
        /// An gebauten Sprüngen teilt sich der Fahrer den Absprung ein: bis 14 % kürzer oder weiter, je nachdem was der Landehang braucht
        void Einteilen()
        {
            if (lF == null || s < lF.Kante - 2) return;
            float h = Mathf.Sqrt(vx * vx + vz * vz), v = Mathf.Sqrt(h * h + vy * vy); if (v < 4) return;
            float q = Mathf.Lerp(1, K(lF.vKante / v, .86f, 1.14f), K(B.landehilfe / 3, 0, 1)); vx *= q; vy *= q; vz *= q;
        }
        float Bogen() { float h = Mathf.Sqrt(vx * vx + vz * vz), v2 = h * h + vy * vy; return v2 > 9 ? -Werte.G * h / v2 : 0; }

        // ---------- Luft ----------
        float BisBoden()
        {
            for (float t = .1f; t < .6f; t += .1f) if (y + vy * t - Werte.G * t * t / 2 <= Hoch(x + vx * t, z + vz * t)) return t;
            return .6f;
        }
        void In_der_Luft(Steuer e)
        {
            lT += DT; vy -= Werte.G * DT; wh *= 1 - Mathf.Min(1, DT * 5); if (e.gas <= 0) lScharf = true; hop = false;
            float h = Mathf.Sqrt(vx * vx + vz * vz), d = h > 1 ? Mathf.Atan2(vx, vz) : yaw, luft = 1 - .0012f * Mathf.Sqrt(h * h + vy * vy) * DT; vx *= luft; vy *= luft; vz *= luft;
            float bis = BisBoden(); Fuehre(ref d, h);

            // Nase: W hebt, S senkt, Gewicht (Q, E, rechter Stick) dreht frei. Ohne Eingabe folgt sie der Flugkurve und legt sich vor dem Boden in den Hang
            float p = e.gewicht != 0 ? e.gewicht : lScharf ? e.gas : 0;
            if (e.gewicht != 0 && bis > .3f) pv = K(pv + e.gewicht * 13 * DT, -5, 5);
            else
            {
                float t = bis, hang = T.Neigung(x + vx * t, z + vz * t, d, -.6f, .6f), nah = (1 - Weich(.2f, .6f, bis)) * Mathf.Min(1, B.landehilfe / 2.5f);
                float neigen = Mathf.Abs(p) > .1f ? p * NICK : 0, soll = Mathf.Lerp(Mathf.Atan2(vy, Mathf.Max(h, 1)) + neigen, hang + neigen * .25f, nah);
                float zug = Mathf.Lerp(neigen != 0 ? 18 : B.landehilfe * 2, 60, nah), daempf = Mathf.Lerp(neigen != 0 ? 7 : 4, 13, nah);
                pv += (Dreh(soll - neig) * zug - (pv - Bogen() * (1 - nah)) * daempf) * DT;
            }
            // Whip: A/D schwingt das Heck hinaus, solange man hält; vor dem Boden kommt es von selbst zurück
            float ab = Dreh(yaw - d), heim = (1 - Weich(.15f, .55f, bis)) * Mathf.Min(1, B.landehilfe / 2), ein = K(e.lenken + e.gewichtQuer * .5f, -1, 1) * (1 - heim);
            float ziel = Mathf.Abs(ein) > .1f ? ein * WHIP * (lF == null ? .35f : 1) : 0, k = ziel != 0 ? B.whip * 4 : 40 + 45 * heim;
            yv = K(yv + ((ziel - ab) * k - yv * 1.88f * Mathf.Sqrt(k)) * DT, -5.2f, 5.2f);
            neig += pv * DT; yaw += yv * DT; lDreh += pv * DT; lWhip = Mathf.Max(lWhip, Mathf.Abs(ab));
            x += vx * DT; y += vy * DT; z += vz * DT; schlupf = 0; tempo = Mathf.Sqrt(h * h + vy * vy);
            if (y <= Hoch(x, z)) Landen();
        }
        /// Die Landehilfe führt die Flugbahn ganz leicht über den Weg zurück: Ein paar Grad schief abgesprungen ist nach 20 m sonst schon daneben
        void Fuehre(ref float d, float h)
        {
            var tp = T.pts[T.Index(s)]; if (h < 5 || Mathf.Abs(quer) > 6) return;
            if (Mathf.Abs(tp.k) > .01f)
            {   // im Bogen abgehoben: Die Flugbahn krümmt sich ein gutes Stück mit, sonst landet jeder Hüpfer im Wald
                float b = (tp.k * h * .7f + lenk * .25f) * Mathf.Min(1.3f, B.landehilfe / 3) * DT, sb = Mathf.Sin(b), cb = Mathf.Cos(b), v = vx;
                vx = v * cb + vz * sb; vz = vz * cb - v * sb; yaw += b; d += b; return;
            }
            float zu = Dreh(tp.yaw - K(quer * .05f, -.14f, .14f) - d); if (Mathf.Abs(zu) > .6f) return;
            float w = K(zu * 1.6f, -.16f, .16f) * Mathf.Min(1.5f, B.landehilfe / 3) * DT, si = Mathf.Sin(w), co = Mathf.Cos(w), a = vx;
            vx = a * co + vz * si; vz = vz * co - a * si; yaw += w; d += w;
        }
        float gewertet = float.MinValue; // Strecken-Meter der letzten gewerteten Landung
        void Landen()
        {
            float h = Mathf.Sqrt(vx * vx + vz * vz), d = h > 2 ? Mathf.Atan2(vx, vz) : yaw, querstand = h > 2 ? Mathf.Abs(Dreh(yaw - d)) : 0;
            float hang = T.Neigung(x, z, yaw, -.6f, .6f), gs = T.Neigung(x, z, d, -.6f, .6f), kopf = Mathf.Abs(Dreh(neig - hang));
            if (T.Neigung(x, z, d, -.3f, .5f) > 1) { Stuerzen("wand"); return; }
            if (lT > .35f && (kopf > (hang > .1f ? 1.3f : .95f) || querstand > 1.4f)) { Stuerzen("schief"); return; }
            float sp = h * Mathf.Cos(gs) + vy * Mathf.Sin(gs), auf = Mathf.Max(0, h * Mathf.Sin(gs) - vy * Mathf.Cos(gs)); if (auf > 15) { Stuerzen("hart"); return; }
            gabelV += auf * K(.6f + (hang - neig) * .7f, .2f, 1.1f); daempferV += auf * K(.6f + (neig - hang) * .7f, .2f, 1.1f); aufprall = auf;
            boden = true; y = Hoch(x, z); gp = gs; pv *= .4f; yv *= .5f; rutsch = Mathf.Max(.55f, querstand); last = 1.6f; tempo = sp; hd = d; hv = sp * Mathf.Cos(gs); vy = sp * Mathf.Sin(gs);
            nachWhip = lWhip > .25f && Mathf.Abs(lenk) > .3f ? Mathf.Sign(lenk) * .3f : 0; if (lT < .3f) return;

            int neben = lF == null ? 0 : s < lF.Landung - 1 ? -1 : s > lF.ende + 1 ? 1 : 0; float schief = Mathf.Max(kopf, querstand * .8f);
            if (lF is { art: "table" } && neben < 0 && auf < 6) neben = 0; // auf dem Tisch gelandet: unschön, aber heil
            int note = schief < .26f && auf < 6 && neben == 0 ? 2 : schief < .6f && auf < 9 ? 1 : 0;
            tempo *= (note == 2 ? 1 : note == 1 ? .98f : .85f) * (1 - .18f * K((querstand - .35f) / .9f, 0, 1)) * (1 - Strecke.Landeverlust(auf));
            float grad = lWhip * Mathf.Rad2Deg; int p = note == 0 ? 0 : Mathf.RoundToInt(100 * lT * (note == 2 ? 1.5f : 1) + (grad > 20 ? grad : 0) + (Mathf.Abs(lDreh) > 5 ? 400 : 0));
            string name = lF?.name ?? "Absprung"; if (Mathf.Abs(lDreh) > 5) name += lDreh > 0 ? " · Backflip" : " · Frontflip"; else if (grad > 25) name += $" · Whip {grad:0}°";
            var q = new Flugbericht { name = name, zeit = lT, weite = Mathf.Sqrt((x - lx) * (x - lx) + (z - lz) * (z - lz)), aufprall = auf, whip = lWhip, note = note, daneben = neben, punkte = p };
            if (s - q.weite < gewertet - 3) q.punkte = p = 0; else if (p > 0) gewertet = s; // dieselbe Stelle zählt nach dem Zurücksetzen nicht noch einmal
            if (!imZiel) { punkte += p; flugzeit += lT; } fluege.Add(q); Landung?.Invoke(q);
        }

        // ---------- Federung, Kurbel, Räder ----------
        /// Kleine Stöße, die nur Federung, Kamera und Klang spüren
        float Holper(float a, float b) => ((Strecke.Rausch(a * 2.1f, b * 2.1f, 9) - .5f) * .16f + (Strecke.Rausch(a * 5, b * 5, 10) - .5f) * .06f) * rau;
        void Federung()
        {
            float vo = 0, hi = 0;
            if (boden)
            {
                float dx = Mathf.Sin(hd) * .62f, dz = Mathf.Cos(hd) * .62f, t = .62f * Mathf.Tan(gp);
                vo = K(Hoch(x + dx, z + dz) - y - t + Holper(x + dx, z + dz), -.1f, .16f); hi = K(Hoch(x - dx, z - dz) - y + t + Holper(x - dx, z - dz), -.1f, .16f);
            }
            float l = boden ? K(last, 0, 2.2f) : 0, v = K(-wh * .5f - gewicht * .02f + hocke * .02f, -.05f, .07f);
            float g = boden ? l * .04f + v + vo - .04f : -.05f, d = boden ? l * .045f - v + hocke * .05f + hi - .045f : -.05f;
            gabelV += ((g - gabel) * 210 - gabelV * 17) * DT; daempferV += ((d - daempfer) * 170 - daempferV * 15) * DT;
            gabel = K(gabel + gabelV * DT, -.05f, FEDERWEG); daempfer = K(daempfer + daempferV * DT, -.05f, FEDERWEG);
        }
        void Kurbeln(Steuer e)
        {
            float v = Mathf.Abs(tempo); tritt = boden && pedal > .05f && tempo < Werte.KURBEL * 1.02f; const float RUND = 2 * Mathf.PI;
            if (tritt) kurbel += K(1.5f + v * .75f, 1.5f, 11.5f) * DT;
            else { float ziel = Mathf.Ceil(kurbel / RUND - .02f) * RUND; kurbel = Mathf.MoveTowards(kurbel, ziel, 5 * DT); } // beim Rollen stehen die Pedale waagerecht
            raddreh[0] += (boden ? tempo * (vorn > .8f ? .5f : 1) : tempo * .97f) / RAD * DT; raddreh[1] += (boden && brems > .9f && v > 3 ? tempo * .35f : tempo) / RAD * DT;
        }

        // ---------- Lauf ----------
        void Fortschritt()
        {
            float alt = s; bool da = T.Lage(x, z, out float ns, out float q); int i = T.Index(ns);
            if (!da || Mathf.Abs(ns - alt) > 14 || Mathf.Abs(q) > T.pts[i].breite / 2 + AUSSEN) { daneben += DT; if (boden || daneben > 1.5f) { Zuruecksetzen(true); sturzOrte.Add(("weg verlassen", s)); } return; }
            daneben = 0; s = ns; quer = q; if (imZiel) return;
            while (tor < T.Tore.Count && s >= T.Tore[tor].s)
            {
                bool durch = Mathf.Abs(quer - T.Tore[tor].quer) < T.pts[T.Index(T.Tore[tor].s)].breite * .31f; tor++;
                if (durch) punkte += TOR; else { verpasst++; zeit += STRAFE; strafe += STRAFE; } TorDurch?.Invoke(durch);
            }
            if (s >= T.Ziel) { imZiel = true; Ziel?.Invoke(); }
        }

        void SturzSchritt()
        {
            sturz -= DT; var o = new Vector3(x, y, z); var v = new Vector3(vx, vy, vz);
            void Koerper(ref Vector3 p, ref Vector3 w, float hoehe, ref float kv)
            {
                w.y -= 13 * DT; p += w * DT; float h = Hoch(p.x, p.z) + hoehe; if (p.y >= h) return;
                bool hart = w.y < -2.5f; p.y = h; w.y = hart ? -w.y * .3f : 0; if (hart) { w.x *= .8f; w.z *= .8f; kv *= .45f; } float r = Mathf.Exp(-DT * 2.6f); w.x *= r; w.z *= r;
            }
            float leer = 0; Koerper(ref o, ref v, .15f * Mathf.Abs(Mathf.Sin(sturzRoll)), ref sturzNick); Koerper(ref fahrerOrt, ref fahrerV, .22f, ref leer);
            x = o.x; y = o.y; z = o.z; vx = v.x; vy = v.y; vz = v.z; fahrerRoll += DT * 8 * K(new Vector2(fahrerV.x, fahrerV.z).magnitude / 8, 0, 1);
            sturzNick *= Mathf.Exp(-DT * 1.5f); neig = Dreh(neig + sturzNick * DT); if (y <= Hoch(x, z) + .35f) neig += Dreh(T.Neigung(x, z, yaw, -.6f, .6f) - neig) * Mathf.Min(1, DT * 4);
            sturzRoll += (sturzSeite * 1.45f - sturzRoll) * Mathf.Min(1, DT * 4); kipp = sturzRoll; pedal = 0; tempo = Mathf.Sqrt(vx * vx + vz * vz); Federung();
            if (sturz <= 0) { sturz = 0; Zuruecksetzen(false); }
        }

        /// Bild dieses Augenblicks für Rad, Fahrer und Kamera
        public Stand Bild() => new()
        {
            ort = new Vector3(x, y, z), haltung = Quaternion.Euler(-(neig + heben) * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, kipp * Mathf.Rad2Deg), tempo = tempo, lenk = lenk,
            bremse = Mathf.Max(brems, vorn), pedal = tritt ? pedal : 0, kurbel = kurbel, whip = Whip, kipp = kipp, gabel = gabel, daempfer = daempfer, raddreh = new[] { raddreh[0], raddreh[1] },
            luft = !boden, sturz = sturz > 0, gewicht = gewicht, gewichtQuer = K(-kipp, -1, 1), hocke = hocke, fahrer = fahrerOrt, fahrerRoll = fahrerRoll,
        };
    }
}
