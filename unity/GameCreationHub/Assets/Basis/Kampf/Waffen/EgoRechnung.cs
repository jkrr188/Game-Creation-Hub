using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Was die Ego-Ansicht je Bild wissen muss
    public struct EgoLage
    {
        public float zielen,
            lade,
            wechsel,
            pumpe,
            tempoSeite,
            tempoHoch,
            tempoFlach,
            wand;
        public bool rennt,
            boden,
            laedt,
            einzeln,
            granateHoch;
        public int munition;
        public Vector2 blick;
        public bool blickRuhe;
    }

    /// Haltung von Waffe, beweglichen Teilen und Händen vor der Kamera (Vorlage viewmodel.js). Reine Rechnung im System der Kamera:
    /// x rechts, y oben, z vorn. Der Drehpunkt der Waffe ist der Griff der Schusshand.
    public class EgoRechnung
    {
        public struct Feder
        {
            public float x,
                v;

            /// zweiter Ordnung: Eigenfrequenz w (rad/s), Dämpfung d (unter 1 schwingt nach)
            public void Schritt(float w, float d, float dt)
            {
                v += (-w * w * x - 2 * d * w * v) * dt;
                x += v * dt;
            }

            /// Dasselbe genau gelöst (d unter 1): gleiches Ergebnis bei 30 und 144 Bildern je Sekunde, auch bei harten Federn
            public void Genau(float w, float d, float dt)
            {
                float wd = w * Mathf.Sqrt(1 - d * d),
                    e = Mathf.Exp(-d * w * dt),
                    c = Mathf.Cos(wd * dt),
                    s = Mathf.Sin(wd * dt),
                    b = (v + d * w * x) / wd,
                    neu = e * (x * c + b * s);
                v = e * wd * (b * c - x * s) - d * w * neu;
                x = neu;
            }
        }

        public struct Lage2
        {
            public Vector3 ort;
            public Quaternion dreh;
        }

        // Linke Hand beim Nachladen: Zeit und Griff, dazwischen weich. „gurt“ = unten an der Weste, „unter“ = Magazin kurz unter dem Schacht
        static readonly float RAUS = WaffenLogik.MARKEN[0],
            REIN = WaffenLogik.MARKEN[1],
            ZU = WaffenLogik.MARKEN[2];
        static readonly (float t, string g)[] LADEN =
        {
            (0, "links"),
            (.03f, "links"),
            (.24f, "gurt"),
            (.27f, "gurt"),
            (REIN - .08f, "unter"),
            (REIN, "mag"),
            (REIN + .055f, "mag"),
            (ZU - .1f, "spann"),
            (ZU - .075f, "spann"),
            (ZU, "zug"),
            (ZU + .03f, "zug"),
            (1, "links"),
        };
        // Maschinengewehr: Deckel auf, Kasten samt Gurt tauschen, Deckel zu
        static readonly (float t, string g)[] LADEN_MG =
        {
            (0, "links"),
            (.02f, "links"),
            (.08f, "deckel"),
            (.13f, "deckelauf"),
            (KASTEN_RAUS - .03f, "mag"),
            (KASTEN_RAUS, "mag"),
            (.33f, "gurt"),
            (.37f, "gurt"),
            (REIN - .07f, "unter"),
            (REIN, "mag"),
            (REIN + .05f, "mag"),
            (.72f, "deckelauf"),
            (.75f, "deckelauf"),
            (ZU, "deckel"),
            (ZU + .03f, "deckel"),
            (1, "links"),
        };

        // Raketenwerfer: Rakete aus der Trage holen, vor die Mündung halten, einschieben
        static readonly (float t, string g)[] LADEN_RAKETE =
        {
            (0, "links"),
            (.04f, "links"),
            (.2f, "gurt"),
            (.24f, "gurt"),
            (.4f, "davor"),
            (.44f, "davor"),
            (REIN, "rakete"),
            (REIN + .06f, "rakete"),
            (ZU, "links"),
            (1, "links"),
        };
        const float KASTEN_RAUS = .22f;
        static readonly (float t, string g)[] WURF = { (0, "links"), (.2f, "aus"), (.45f, "hoch"), (.62f, "vor"), (1, "links") };
        static readonly Vector3 SCHULTER_L = new(-.2f, -.42f, -.06f),
            SCHULTER_R = new(.25f, -.33f, -.14f);
        public const float UNTERARM = .29f,
            OBERARM = .34f;

        public WaffenModell m;
        public WaffenStand s;

        /// Harter, kurzer Stoß in die Schulter statt weichem Nachfedern (setzt EgoAnsicht nach WaffenKlang.hart)
        public bool hart;

        // Ergebnis
        public Vector3 ort;
        public Quaternion dreh = Quaternion.identity;
        public Lage2 handL,
            handR,
            aermelL,
            aermelR;
        public Quaternion ellbogenL = Quaternion.identity,
            ellbogenR = Quaternion.identity;
        public string haltungL = "griff",
            haltungR = "pistole";
        public float abzug,
            neigung;
        public float pumpeZ,
            abzugZ,
            spannZ,
            verschlussZ,
            schlittenZ,
            kammerDreh,
            kammerZ;
        public bool magSichtbar = true,
            magFaellt,
            raketeDa,
            granateDa,
            patroneDa;
        public Lage2 magazin,
            patrone,
            rakete,
            deckel;

        Feder stoss,
            kipp,
            drehF,
            roll,
            fall;
        Vector2 schwung;
        float quer,
            sprint,
            schrot,
            hoch,
            zurueck,
            lauf,
            zug,
            wurfZeit,
            wurfDauer,
            gang,
            gangStaerke,
            uhr;
        bool magWeg,
            neueWaffe = true,
            linksWurf;
        Vector3 oL,
            oR;
        Quaternion dL = Quaternion.identity,
            dR = Quaternion.identity;
        readonly System.Random z = new(3);
        public float Zurueck => zurueck;
        public float Wurf01 => wurfZeit > 0 ? 1 - wurfZeit / wurfDauer : 1;

        public void Waffe(WaffenModell modell, WaffenStand stand)
        {
            neueWaffe |= m != modell;
            m = modell;
            s = stand;
            magWeg = false;
        }

        /// Federn anstoßen (ein Schuss)
        public void Stoss(float k)
        {
            float r = (float)z.NextDouble() - .5f;
            if (hart)
            {
                stoss.v += k * 5.8f; // nur Tempo, kein Versatz: Der Lauf fährt in zwei Hundertstel zurück, statt zu springen
                kipp.v += k * 5;
                drehF.v += k * r * 4.6f;
                roll.v += k * (r > 0 ? .30f + r * .2f : r * .2f - .30f);
                lauf = 1;
                zug = 1;
                return;
            }
            stoss.x += k * .019f;
            stoss.v += k * 1.15f;
            kipp.x += k * .018f;
            kipp.v += k * 1.2f;
            drehF.v += k * r * 2;
            roll.v += k * (r > 0 ? .13f + r * .1f : r * .1f - .13f);
            lauf = 1;
            zug = 1;
        }

        public void Wirf(bool links)
        {
            linksWurf = links;
            wurfDauer = wurfZeit = links ? .5f : .34f;
            if (!links)
                Stoss(.8f);
        }

        static float Stufe(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3 - 2 * t);
        }

        static float Puls(float x, float mitte, float breite)
        {
            float t = Mathf.Clamp01(1 - Mathf.Abs(x - mitte) / breite);
            return t * t * (3 - 2 * t);
        }

        static float Hin(float rate, float dt) => 1 - Mathf.Exp(-dt * rate);

        static Quaternion Achse(float rad, Vector3 a) => Quaternion.AngleAxis(rad * Mathf.Rad2Deg, a);

        static float Klemm(float v, float a, float b) => Mathf.Clamp(v, a, b);

        public void Rechne(in EgoLage l, float dt)
        {
            if (!m || dt <= 0)
                return;
            uhr += dt;
            var a = m.aktiv;
            float e = l.zielen * l.zielen * (3 - 2 * l.zielen),
                frei = 1 - e; // voll im Visier: kein Schwanken → Kimme und Korn bleiben genau auf der Bildmitte
            if (m.schaft && m.schaft.activeSelf != e < .7f)
                m.schaft.SetActive(e < .7f);
            var h = m.huefte;
            float px = Mathf.Lerp(h.x, -a.sichtX, e),
                py = Mathf.Lerp(h.y, -a.sichtY, e),
                pz = Mathf.Lerp(h.z, a.zielZ, e);
            // Drehungen: rx = Mündung hoch, ry = Mündung links, rz = Kippen nach links
            float bogen = Mathf.Sin(e * Mathf.PI),
                rx = .046f * frei + bogen * .02f,
                ry = .026f * frei,
                rz = -.045f * frei - bogen * .05f;
            py -= bogen * .006f;

            // Trägheit beim Drehen (Blicktempo in rad/s; links und hoch sind positiv)
            float vy = l.blickRuhe ? 0 : -l.blick.x * Mathf.Deg2Rad / dt,
                vx = l.blickRuhe ? 0 : l.blick.y * Mathf.Deg2Rad / dt;
            schwung.x = Mathf.Lerp(schwung.x, Klemm(vy * .02f, -.08f, .08f), Hin(10, dt));
            schwung.y = Mathf.Lerp(schwung.y, Klemm(vx * .02f, -.08f, .08f), Hin(10, dt));
            px -= schwung.x * .2f * frei;
            py -= schwung.y * .2f * frei;
            ry += schwung.x * .6f * frei;
            rx += schwung.y * .6f * frei;
            rz += schwung.x * .7f * frei;
            // Seitwärts laufen neigt die Waffe, Springen und Landen lässt sie nachfedern
            quer = Mathf.Lerp(quer, Klemm(l.tempoSeite / 5, -1, 1), Hin(8, dt));
            rz -= quer * .05f * frei;
            px -= quer * .004f * frei;
            fall.v += (Klemm(-l.tempoHoch * .006f, -.03f, .045f) - fall.x) * Mathf.Min(1, dt * 60) * 3;
            // Atmen und Gehen: liegende Acht
            gang += dt * l.tempoFlach * (l.rennt ? 1.55f : 1.9f);
            gangStaerke = Mathf.Lerp(gangStaerke, l.boden ? Mathf.Min(1, l.tempoFlach / 5) : 0, Hin(8, dt));
            float b = gang,
                k = gangStaerke * frei * (l.rennt ? 1.7f : 1),
                t = uhr;
            px += Mathf.Sin(b) * .0085f * k + Mathf.Sin(t * .83f) * .0008f * frei;
            py += -Mathf.Abs(Mathf.Cos(b)) * .0095f * k + Mathf.Sin(t * 1.6f) * .0014f * frei;
            rz += Mathf.Sin(b) * .022f * k;
            rx += Mathf.Sin(t * 1.6f + .9f) * .0032f * frei + Mathf.Cos(b * 2) * .008f * k;
            ry += Mathf.Sin(b) * .014f * k + Mathf.Sin(t * .83f + 1) * .003f * frei;
            // Sprint: Waffe quer vor der Brust, Mündung nach links oben; Pistole hoch
            sprint = Mathf.Lerp(sprint, l.rennt ? 1 : 0, Hin(9, dt));
            float sp = sprint * frei;
            bool granate = s.w.type == "grenade";
            if (m.zweihand || granate)
            {
                py -= sp * .03f;
                rx += sp * .55f;
                ry += sp * .15f;
                pz -= sp * .03f;
            }
            else
            {
                px -= sp * .02f;
                py -= sp * .036f;
                pz -= sp * .035f;
                ry += sp * .72f;
                rx += sp * .1f;
                rz += sp * .34f;
            }

            // Rückstoß-Federn (in kleinen Schritten, unabhängig von der Bildrate)
            for (float rest = Mathf.Min(dt, .1f); rest > 1e-5f; rest -= 1 / 120f)
            {
                float d = Mathf.Min(rest, 1 / 120f);
                fall.Schritt(13, .5f, d);
                if (hart)
                    continue;
                stoss.Schritt(25, .58f, d);
                kipp.Schritt(17, .4f, d);
                drehF.Schritt(21, .42f, d);
                roll.Schritt(26, .45f, d);
            }
            if (hart)
            {
                float d = Mathf.Min(dt, .1f);
                stoss.Genau(48, .78f, d);
                kipp.Genau(36, .7f, d);
                drehF.Genau(34, .62f, d);
                roll.Genau(40, .6f, d);
            }
            stoss.x = Klemm(stoss.x, -.03f, .07f);
            kipp.x = Klemm(kipp.x, -.05f, .13f);
            drehF.x = Klemm(drehF.x, -.08f, .08f);
            roll.x = Klemm(roll.x, -.012f, .012f);
            fall.x = Klemm(fall.x, -.03f, .05f);
            pz -= stoss.x * Mathf.Lerp(1, .6f, e);
            rx += kipp.x * frei;
            py += kipp.x * .05f * frei;
            rz += drehF.x * .7f * frei;
            ry += drehF.x * .35f * frei; // im Visier nur gerade nach hinten
            py += fall.x * .5f * frei;
            rx -= fall.x * .9f * frei;
            neigung = -roll.x * Mathf.Rad2Deg;

            // Nachladen: Magazin raus – Magazin rein – durchladen
            float rl = l.laedt ? l.lade : 0;
            bool mitMag = l.laedt && !l.einzeln && !granate;
            schrot = Mathf.Lerp(schrot, l.laedt && l.einzeln ? 1 : 0, Hin(12, dt));
            if (schrot > .001f)
            {
                float q = schrot * frei,
                    p = Puls(rl, .96f, .14f);
                rz -= q * .62f;
                rx += q * (.16f + p * .05f);
                ry += q * .2f;
                py += q * (.028f + p * .006f);
                px -= q * .03f;
            }
            if (mitMag)
            {
                float halt = Stufe(0, RAUS + .03f, rl) * (1 - Stufe(REIN + .05f, ZU - .09f, rl)),
                    ruck = Puls(rl, RAUS + .03f, .06f),
                    rein = Puls(rl, REIN + .015f, .05f),
                    such = Puls(rl, RAUS + .2f, .2f);
                float spann = Stufe(REIN + .08f, ZU - .08f, rl) * (1 - Stufe(ZU + .05f, 1, rl)),
                    zieh = Stufe(ZU - .075f, ZU, rl) * (1 - Stufe(ZU + .025f, ZU + .05f, rl)),
                    schnapp = Puls(rl, ZU + .055f, .035f);
                rz += (-halt * .5f + spann * .3f - ruck * .07f) * frei;
                ry += (halt * .26f - spann * .16f) * frei;
                rx += (halt * .24f - such * .05f + rein * .085f - ruck * .05f + spann * .08f - schnapp * .05f) * frei;
                py += (halt * .03f - such * .008f + rein * .016f - ruck * .01f + spann * .012f) * frei;
                px -= (halt * .03f + spann * .012f) * frei;
                if (m.zweihand)
                {
                    py += halt * .062f * frei;
                    px -= halt * .035f * frei;
                    pz -= halt * .03f * frei;
                }
                pz -= (halt * .012f + zieh * .03f - schnapp * .022f) * frei;
                if (m.rakete) // Mündung zu sich ziehen, damit der Arm davor kommt
                {
                    pz -= halt * .13f * frei;
                    ry += halt * .30f * frei;
                    px += halt * .05f * frei;
                }
            }
            // Wechseln: neue Waffe kommt von unten hoch und fängt sich
            float wt = Mathf.Clamp01(l.wechsel / WaffenLogik.WECHSEL);
            if (wt > 0)
            {
                float w = wt * wt * (3 - 2 * wt),
                    u = Mathf.Sin(wt * Mathf.PI);
                py -= w * .3f;
                rx -= w * .75f;
                rz += w * .5f - u * .06f;
                px += w * .03f;
            }
            // Granate: ausgeholt neben dem Kopf, nach dem Wurf schwingt der Arm durch
            wurfZeit -= dt;
            hoch = Mathf.Lerp(hoch, granate && l.granateHoch ? 1 : 0, Hin(16, dt));
            if (hoch > .001f)
            {
                pz -= hoch * .09f;
                py += hoch * .07f;
                px += hoch * .05f;
                rx += hoch * .7f;
                rz -= hoch * .25f;
            }
            if (granate && wurfZeit > 0)
            {
                float q = Wurf01,
                    u = Mathf.Sin(q * Mathf.PI);
                pz += u * .2f;
                py += u * .05f - q * .12f;
                px -= u * .06f;
                rx -= u * .9f;
            }
            // Wand vor der Nase: Waffe zurück und hoch
            zurueck = Mathf.Lerp(zurueck, l.wand, Hin(12, dt));
            pz -= zurueck * .12f * frei;
            py -= zurueck * .03f * frei;
            rx += zurueck * .62f * frei;

            ort = new Vector3(px, py, pz);
            dreh = Achse(-rx, Vector3.right) * Achse(-ry, Vector3.up) * Achse(rz, Vector3.forward);
            Teile(l, rl, mitMag, dt, granate);
            Haende(l, rl, wt, mitMag, dt, granate);
        }

        void Teile(in EgoLage l, float rl, bool mitMag, float dt, bool granate)
        {
            lauf = Mathf.Max(0, lauf - dt * 15);
            zug = Mathf.Max(0, zug - dt * 7);
            abzug = zug;
            abzugZ = -zug * .004f;
            float hub = lauf > 0 ? Mathf.Sin(Mathf.Min(1, lauf * 1.25f) * Mathf.PI) : 0,
                pu = l.pumpe,
                schub = pu > 0 ? Stufe(.22f, .42f, pu) - Stufe(.5f, .72f, pu) : 0;
            pumpeZ = -schub * .078f;
            float gezogen = mitMag ? Stufe(ZU - .075f, ZU, rl) * (1 - Stufe(ZU + .03f, ZU + .045f, rl)) : 0,
                offen = l.munition <= 0 && !(mitMag && rl > ZU + .03f) ? 1 : 0;
            spannZ = -gezogen * .066f;
            verschlussZ = -Mathf.Max(Mathf.Max(hub, gezogen), Mathf.Max(offen * .9f, m.pumpe ? schub : 0)) * .05f;
            schlittenZ = -Mathf.Max(hub * .03f, Mathf.Max(gezogen * .03f, offen * .026f));
            raketeDa = l.munition > 0 || mitMag && rl > .22f;
            float auf = m.deckel && mitMag ? Stufe(.08f, .13f, rl) * (1 - Stufe(.75f, ZU, rl)) : 0;
            var klapp = Achse(auf * 1.15f, Vector3.right);
            deckel = new Lage2 { dreh = klapp, ort = m.deckelachse - klapp * m.deckelachse };
            granateDa = l.munition > 0 && !l.laedt;
        }

        Vector3 zO;
        Quaternion zQ;
        string zH;

        void Nach((float t, string g)[] plan, float t)
        {
            int i = 0;
            while (i + 2 < plan.Length && plan[i + 1].t <= t)
                i++;
            var A = m.G(plan[i].g) ?? m.G("links");
            var B = m.G(plan[i + 1].g) ?? m.G("links");
            float k = Stufe(plan[i].t, plan[i + 1].t, t);
            zO = Vector3.Lerp(A.ort, B.ort, k);
            zQ = Quaternion.Slerp(A.dreh, B.dreh, k);
            zH = k > .4f ? B.haltung : A.haltung;
        }

        void Haende(in EgoLage l, float rl, float wt, bool mitMag, float dt, bool granate)
        {
            Griff links = m.G("links"),
                rechts = m.G("rechts"),
                gurt = m.G("gurt"),
                lade = m.G("lade");
            if (mitMag)
                Nach(m.deckel ? LADEN_MG : m.rakete ? LADEN_RAKETE : LADEN, rl);
            else if (l.laedt && l.einzeln && lade != null)
            {
                bool hin = rl < .42f;
                float q = hin ? Stufe(.08f, .42f, rl) : 1 - Stufe(.55f, .93f, rl);
                var B = hin ? gurt : m.G("vorlade") ?? gurt;
                zO = Vector3.Lerp(lade.ort, B.ort, q * (hin ? .55f : 1));
                zQ = Quaternion.Slerp(lade.dreh, B.dreh, q * .6f);
                zH = "patrone";
            }
            else if (wurfZeit > 0 && linksWurf && !granate)
                Nach(WURF, Wurf01);
            else
            {
                zO = links.ort;
                zQ = links.dreh;
                zH = links.haltung;
                if (wt > .3f)
                {
                    float q = Stufe(.3f, .75f, wt);
                    zO = Vector3.Lerp(zO, gurt.ort, q);
                    zQ = Quaternion.Slerp(zQ, gurt.dreh, q);
                }
                if (m.linksAn == "pump")
                    zO.z += pumpeZ;
            }
            float fl = neueWaffe ? 1 : Hin(mitMag || wurfZeit > 0 ? 55 : 24, dt);
            oL = Vector3.Lerp(oL, zO, fl);
            dL = Quaternion.Slerp(dL, zQ, fl);
            haltungL = zH;

            zO = rechts.ort;
            zQ = rechts.dreh;
            zH = l.rennt || mitMag && rl < .9f ? "lang" : rechts.haltung;
            kammerDreh = 0;
            kammerZ = 0;
            // Repetieren nach dem Schuss, und einmal, wenn das neue Magazin sitzt
            float rep = mitMag ? Mathf.Clamp01((rl - .62f) / .34f) : l.pumpe;
            if (m.kammer && rep > 0 && rep < 1 && m.G("kammer") is { } kg)
            {
                float p = rep,
                    hin = Stufe(.12f, .28f, p) * (1 - Stufe(.82f, .98f, p)),
                    auf = Stufe(.28f, .38f, p) * (1 - Stufe(.7f, .8f, p));
                kammerZ = -(Stufe(.38f, .5f, p) - Stufe(.56f, .7f, p)) * .075f;
                kammerDreh = auf * .95f;
                zO = Vector3.Lerp(zO, kg.ort, hin);
                zO.y += auf * .035f;
                zO.z += kammerZ;
                zQ = Quaternion.Slerp(zQ, kg.dreh, hin);
                if (hin > .4f)
                    zH = "haken";
            }
            float fr = neueWaffe ? 1 : Hin(60, dt);
            oR = Vector3.Lerp(oR, zO, fr);
            dR = Quaternion.Slerp(dR, zQ, fr);
            haltungR = zH;
            neueWaffe = false;
            Arm(true, oL, dL, SCHULTER_L, ref handL, ref aermelL, ref ellbogenL);
            Arm(false, oR, dR, SCHULTER_R, ref handR, ref aermelR, ref ellbogenR);

            // Patrone und neues Magazin hängen an der linken Hand
            patroneDa = l.laedt && l.einzeln && rl > .3f && rl < .95f && lade != null;
            if (patroneDa)
                patrone = AnHand(lade);
            rakete = new Lage2 { dreh = Quaternion.identity };
            if (m.rakete && mitMag && rl > .22f && rl < REIN && m.G("rakete") is { } rk)
                rakete = AnHand(rk);
            var mg = m.G("mag");
            float raus = m.deckel ? KASTEN_RAUS : RAUS;
            magFaellt = false;
            magazin = new Lage2 { dreh = Quaternion.identity };
            if (!mitMag || rl < raus || rl >= REIN || mg == null)
            {
                magSichtbar = true;
                magWeg = false;
            }
            else
            {
                magFaellt = !magWeg;
                magWeg = true;
                magSichtbar = rl > (m.deckel ? .35f : .25f);
                magazin = AnHand(mg);
            }
        }

        Lage2 AnHand(Griff g)
        {
            var q = dL * Quaternion.Inverse(g.dreh);
            return new Lage2 { dreh = q, ort = oL - q * g.ort };
        }

        /// Zwei-Glieder-Rechnung: Hand fest, Schulter hinter der Kamera, der Ellbogen folgt
        void Arm(bool links, Vector3 o, Quaternion d, Vector3 schulter, ref Lage2 hand, ref Lage2 aermel, ref Quaternion ellbogen)
        {
            hand.ort = ort + dreh * o;
            hand.dreh = dreh * d;
            var w = hand.ort + hand.dreh * new Vector3(0, -.004f, -.018f);
            var zu = schulter - w;
            float l = zu.magnitude,
                max = (UNTERARM + OBERARM) * .985f;
            if (l > max)
            {
                schulter = w + zu * (max / l);
                zu = schulter - w;
                l = max;
            }
            l = Mathf.Max(l, .1f);
            float a = (UNTERARM * UNTERARM - OBERARM * OBERARM + l * l) / (2 * l),
                h = Mathf.Sqrt(Mathf.Max(0, UNTERARM * UNTERARM - a * a));
            zu /= l;
            var pol = new Vector3(links ? -.75f : .75f, -1, -.15f);
            pol = (pol - zu * Vector3.Dot(pol, zu)).normalized;
            var e = w + zu * a + pol * h;
            aermel.ort = w;
            aermel.dreh = Quaternion.LookRotation(w - e, hand.dreh * Vector3.up);
            ellbogen = Quaternion.FromToRotation(Vector3.back, Quaternion.Inverse(aermel.dreh) * (schulter - e).normalized);
        }
    }
}
