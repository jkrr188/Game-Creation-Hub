using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Schusslogik ohne Szene (Feuerarten, Munition, Nachladen, Rückstoß, Streuung) – Zahlen und Verhalten wie waffen.js.
    /// Winkel in rad, Zeiten in Sekunden. Die Szene hängt nur an den Ereignissen.
    public class WaffenLogik
    {
        /// Nachladen in drei Abschnitten: Magazin raus, Magazin rein, durchladen (Anteil der Nachladezeit)
        public static readonly float[] MARKEN = { .1f, .55f, .84f };
        public const float WECHSEL = .42f,
            RUECKHOL_PAUSE = .25f;

        public class Vorrat
        {
            public int magazin,
                reserve,
                art;
        }

        public readonly Dictionary<string, Vorrat> vorrat = new();
        public readonly List<string> waffen = new();
        public Func<string, WaffenStand> werte;
        public WaffenStand s;
        public int platz;
        public float ladeRest,
            ladeGanz,
            pause,
            pumpe,
            wechsel,
            zielen,
            blume,
            zug;
        public int salve;
        public bool granateGehalten,
            sprint;
        float selbstLaden = -1,
            wunsch;
        bool abzug;

        /// Schuss der aktiven Waffe / Granate geworfen (true = mit der linken Hand neben der Waffe) / Klangmarken −1…2, 3 = Patrone / leer / Wechsel
        public Action schuss,
            leer,
            gewechselt;
        public Action<bool> wurf;
        public Action<int> marke;

        readonly System.Random z;

        float Z() => (float)z.NextDouble();

        public WaffenLogik(int saat = 7) => z = new System.Random(saat);

        public string Id => waffen[platz];
        public Vorrat V => vorrat[Id];
        public bool Laedt => ladeRest > 0;
        public float Lade01 => Laedt && ladeGanz > 0 ? 1 - ladeRest / ladeGanz : 0;
        public float Pumpe01 => pumpe > 0 ? Mathf.Clamp01(1 - pumpe / (s.Pause * .9f)) : 0;
        public string Modus => s.w.modes is { Length: > 0 } m ? m[V.art % m.Length] : "semi";
        bool Granate => s.w.type == "grenade";

        public void Setze(IEnumerable<string> liste)
        {
            string alt = waffen.Count > 0 ? Id : null;
            waffen.Clear();
            // Die neue Waffe erbt weder Nachladen noch Salve noch eine gehaltene Granate der alten
            ladeRest = 0;
            salve = 0;
            granateGehalten = false;
            selbstLaden = -1;
            foreach (var id in liste)
                if (!waffen.Contains(id) && werte(id) != null)
                    waffen.Add(id);
            foreach (var id in waffen)
                if (!vorrat.ContainsKey(id))
                {
                    var w = werte(id).w;
                    vorrat[id] = new Vorrat { magazin = w.mag, reserve = w.reserve };
                }
            platz = Mathf.Max(0, waffen.IndexOf(alt));
            Neu();
            // Dieselbe Waffe war gerade leer und lud nach: von vorn anfangen, sonst bliebe sie leer (eine Granate käme gar nicht wieder)
            if (waffen.Count == 0)
                return;
            if (Granate)
                NachGranate();
            else if (V.magazin <= 0 && V.reserve > 0)
                selbstLaden = .25f;
        }

        /// Werte neu lesen (Aufsatz gewechselt); überzählige Schuss zurück in den Vorrat
        public void Neu()
        {
            if (waffen.Count == 0)
                return;
            s = werte(Id);
            foreach (var id in waffen)
            {
                int m = werte(id).w.mag;
                var v = vorrat[id];
                if (v.magazin > m)
                {
                    v.reserve += v.magazin - m;
                    v.magazin = m;
                }
            }
        }

        public void Munition(float anteil)
        {
            foreach (var id in waffen)
            {
                var w = werte(id).w;
                var v = vorrat[id];
                v.reserve = Mathf.Min(w.reserve * 3, v.reserve + Mathf.Max(1, Mathf.RoundToInt(w.reserve * anteil)));
            }
        }

        public void Waehle(int i)
        {
            i = (i % waffen.Count + waffen.Count) % waffen.Count;
            if (i == platz)
                return;
            platz = i;
            s = werte(Id);
            wechsel = WECHSEL;
            ladeRest = 0;
            salve = 0;
            granateGehalten = false;
            wunsch = 0;
            zielen = 0;
            selbstLaden = !Granate && V.magazin <= 0 && V.reserve > 0 ? .25f : -1;
            if (Granate)
                NachGranate();
            gewechselt?.Invoke();
        }

        void NachGranate()
        {
            if (vorrat.TryGetValue("granate", out var v) && v.magazin <= 0 && v.reserve > 0)
            {
                v.magazin = 1;
                v.reserve--;
            }
        }

        public void LadeNach()
        {
            if (Laedt || V.magazin >= s.w.mag || V.reserve <= 0 || Granate)
                return;
            ladeGanz = ladeRest = s.w.reload;
            salve = 0;
            marke?.Invoke(s.w.perShell ? 3 : -1);
        }

        void Fertig()
        {
            var v = V;
            ladeRest = 0;
            if (Granate)
            {
                NachGranate();
                return;
            }
            if (s.w.perShell)
            {
                if (v.reserve > 0 && v.magazin < s.w.mag)
                {
                    v.magazin++;
                    v.reserve--;
                }
                if (v.magazin < s.w.mag && v.reserve > 0)
                {
                    ladeRest = ladeGanz = s.w.reload;
                    marke?.Invoke(3);
                }
                return;
            }
            int n = Mathf.Min(s.w.mag - v.magazin, v.reserve);
            v.magazin += n;
            v.reserve -= n;
        }

        void Schiesse(bool geduckt)
        {
            V.magazin--;
            pause += s.Pause;
            schuss?.Invoke();
            Stoesse(geduckt);
            blume = Mathf.Min(s.w.spread * 2, blume + s.w.spread * .22f * (s.w.pellets > 1 ? 0 : 1));
            if (s.w.modes[0] is "pump" or "bolt")
                pumpe = s.Pause * .9f;
            if (V.magazin <= 0 && V.reserve > 0)
                selbstLaden = .25f;
        }

        /// Ein Zeitschritt. zu = Wand vor der Nase, Zielen geht nicht
        public void Schritt(in WaffenEingabe e, bool geduckt, bool zu, float dt)
        {
            if (waffen.Count == 0)
                return;
            if (e.waehle > 0 && e.waehle <= waffen.Count)
                Waehle(e.waehle - 1);
            else if (e.scroll != 0)
                Waehle(platz + (e.scroll > 0 ? 1 : -1));
            if (e.modus && s.w.modes.Length > 1)
            {
                V.art = (V.art + 1) % s.w.modes.Length;
                salve = 0;
                leer?.Invoke();
            }
            bool ziel = e.zielen && wechsel <= 0 && !zu && (!Laedt || s.w.perShell) && !Granate;
            zielen = Mathf.MoveTowards(zielen, ziel ? 1 : 0, dt / Mathf.Max(.05f, s.w.adsTime));

            // Pause unter null trägt den Rest ins nächste Bild: die Feuerrate stimmt bei jeder Bildrate
            pause = Mathf.Max(pause - dt, e.feuer && !Laedt ? -dt : 0);
            pumpe -= dt;
            zug = Mathf.Max(0, zug - dt * 7);
            Rueckhol(e.blick, dt);
            wunsch =
                e.feuerNeu || e.feuer && !abzug ? .14f
                : wechsel > 0 ? wunsch
                : wunsch - dt; // ein Druck kurz vor Ende der Pause geht nicht verloren
            blume = Mathf.Max(0, blume - dt * s.w.spread * 3);
            if (wechsel > 0)
            {
                wechsel -= dt;
                abzug = e.feuer;
                return;
            }
            bool neu = e.feuer && !abzug;
            int vorher = V.magazin;
            if (Laedt)
            {
                float vor = Lade01;
                ladeRest -= dt;
                float nach = ladeRest > 0 ? Lade01 : 1;
                if (!s.w.perShell && !Granate)
                    for (int i = 0; i < 3; i++)
                        if (vor < MARKEN[i] && nach >= MARKEN[i])
                            marke?.Invoke(i);
                if (s.w.perShell && neu && V.magazin > 0)
                    ladeRest = 0;
                else if (ladeRest <= 0)
                    Fertig();
            }
            if (selbstLaden >= 0)
            {
                selbstLaden -= dt;
                if (selbstLaden < 0)
                {
                    selbstLaden = -1;
                    LadeNach();
                }
            }
            if (e.laden)
                LadeNach();
            bool bereit = pause <= 0 && !Laedt && pumpe <= 0;
            string art = Modus;
            if (Granate)
            {
                if (e.feuer && bereit && V.magazin > 0)
                    granateGehalten = true;
                if (!e.feuer && granateGehalten)
                {
                    granateGehalten = false;
                    Wirf(false);
                }
            }
            else if (art == "auto")
            {
                for (int n = 0; n < 4 && e.feuer && !Laedt && pause <= 0 && pumpe <= 0 && V.magazin > 0; n++)
                {
                    Schiesse(geduckt);
                    zug = 1;
                }
            }
            else if (art == "burst")
            {
                if (wunsch > 0 && salve <= 0 && bereit && V.magazin > 0)
                {
                    wunsch = 0;
                    salve = 3;
                }
                if (salve > 0 && pause <= 0 && V.magazin > 0 && !Laedt)
                {
                    salve--;
                    Schiesse(geduckt);
                    zug = 1;
                    if (salve == 0)
                        pause = s.Pause * 2.5f;
                }
                if (V.magazin <= 0)
                    salve = 0;
            }
            else if (wunsch > 0 && bereit && V.magazin > 0)
            {
                wunsch = 0;
                pause = 0;
                Schiesse(geduckt);
                zug = 1;
            }
            if (neu && vorher <= 0 && V.magazin <= 0 && !Laedt && !Granate)
            {
                leer?.Invoke();
                LadeNach();
            }
            abzug = e.feuer;
            if (e.granate && !Granate && waffen.Contains("granate"))
            {
                NachGranate();
                if (vorrat["granate"].magazin > 0 && pause <= 0)
                    Wirf(true);
            }
        }

        void Wirf(bool links)
        {
            var g = werte("granate");
            var v = vorrat["granate"];
            v.magazin--;
            pause = g.Pause;
            wurf?.Invoke(links);
            if (links)
                NachGranate();
            else if (v.reserve > 0)
                ladeRest = ladeGanz = g.w.reload;
        }

        // ---------- Streuung und Rückstoß ----------
        public float Streuung(float tempo, bool boden, bool geduckt)
        {
            float st =
                Mathf.Lerp(s.w.spread, s.w.ads, zielen) + blume + (boden ? 0 : .05f) + Mathf.Min(1, tempo / 5) * Mathf.Lerp(s.w.spread * 1.2f, s.w.ads * 2, zielen);
            if (geduckt)
                st *= .75f;
            if (s.laser && zielen < .5f)
                st *= .75f;
            return st;
        }

        /// Rückstoß: 35 % bleiben im Blick, 65 % federn sofort zurück. Was blieb, holt Rueckhol() nach einer Feuerpause zurück
        Vector2 feder,
            blieb,
            offen;
        int nr,
            lauf,
            seite;
        float seit = 9;

        void Stoesse(bool geduckt)
        {
            float f = Mathf.Lerp(1, .75f, zielen) * (geduckt ? .85f : 1),
                summe = (s.w.kick[0] + s.w.kick[1]) * f,
                quer;
            if (nr < 3)
                quer = (Z() - .5f) * .16f * summe; // die ersten drei Schuss gehen steil hoch, danach wandert die Waffe seitlich
            else
            {
                if (--lauf <= 0)
                {
                    seite =
                        seite != 0 ? -seite
                        : Z() < .5f ? -1
                        : 1;
                    lauf = 3 + (int)(Z() * 4);
                }
                quer = seite * Mathf.Min(summe * .45f, s.w.kick[1] * f * (.7f + Z() * .6f));
            }
            float hoch = summe - Mathf.Abs(quer);
            var bleibt = new Vector2(quer * .4f, hoch * .35f);
            var weg = new Vector2(quer * .6f, hoch * .65f);
            blieb += bleibt;
            feder += weg;
            offen += bleibt + weg;
            nr++;
            seit = 0;
        }

        void Rueckhol(Vector2 blickGrad, float dt)
        {
            var d = blickGrad * Mathf.Deg2Rad; // zieht der Spieler selbst dagegen, zählt das mit
            if (blieb.y > 0 && d.y < 0)
                blieb.y = Mathf.Max(0, blieb.y + d.y);
            if (blieb.x * d.x < 0)
                blieb.x = Mathf.Abs(d.x) >= Mathf.Abs(blieb.x) ? 0 : blieb.x + d.x;
            var f = feder * (1 - Mathf.Exp(-dt * 9));
            feder -= f;
            offen -= f;
            seit += dt;
            if (seit <= RUECKHOL_PAUSE)
                return;
            nr = 0;
            seite = 0;
            lauf = 0;
            var r = blieb * (1 - Mathf.Exp(-dt * 9));
            blieb -= r;
            offen -= r;
        }

        /// Grad seit dem letzten Aufruf (x rechts, y hoch)
        public Vector2 NimmRueckstoss()
        {
            var r = offen * Mathf.Rad2Deg;
            offen = default;
            return r;
        }
    }
}
