using System;
using UnityEngine;

namespace Sternensprung
{
    /// Eingabe eines Schritts. lauf zeigt in Weltrichtung (x, z), Länge 0…1
    public struct Eingabe
    {
        public Vector2 lauf;
        /// halten = Sprungtaste ist unten, die anderen drei gelten nur im Schritt des Drückens
        public bool halten, springen, dash, stampfen;
    }

    public enum Sprung { Boden, Doppel, Salto, Wand, Weit, Trampolin }

    /// Bewegung der Spielfigur in festen 1/60-s-Schritten: Kanten-Gnade, Sprungpuffer, variable Höhe, Doppelsprung, Salto aus dem
    /// Umdrehen, Wandsprung, Dash, Weitsprung aus dem Dash, Stampfer, Trampolin, Bänder. Plattformen tragen mit und geben beim
    /// Absprung ihren Schwung weiter. Verfahren und Zahlen aus src/kit/huepf/index.js
    public sealed class Held
    {
        public const float DT = 1 / 60f, RADIUS = .38f, HOEHE = 1.48f, MITTE = .74f;
        const float FUSS = .27f, STUFE = .34f, STAMPF_TEMPO = 34;

        public HeldWerte w;
        public Welt welt;
        public Vector3 pos, tempo;
        /// Schwung der Plattform, von der man abgesprungen ist
        public Vector3 schwung;
        /// Blickrichtung im Bogenmaß, 0 = Nord
        public float gier;
        public bool amBoden, warAmBoden, rutscht;
        public Teil boden;
        public float gnade, puffer, luftZeit, dashRest, dashPause, wandZeit, wandSperre, bremst, salto = -1, stampfZeit;
        public int luftSpruenge = 1, luftDash = 1, stampf;
        public Vector3 dashRichtung, wand;
        Vector3 letzteWand; bool hatWand, darfKappen, stampfLandung, ohneLenken; Teil absprung;
        /// Fürs Bild: sanfter Übergang beim Hochrutschen auf eine Kante, Stauchen und Strecken
        public float hub, stoss;
        /// So weit hat die Plattform die Figur in diesem Schritt gedreht (die Kamera dreht mit)
        public float mitgedreht;

        public event Action<Sprung> Gesprungen;
        public event Action<float, bool> Gelandet;
        public event Action<Teil> Trampolin, Knackst;
        public event Action Dasht, StampferBeginnt, Quietscht;

        public Held(Welt welt, HeldWerte w) { this.welt = welt; this.w = w; }
        /// Zum Vorausrechnen: gleicher Zustand in einer kopierten Welt, ohne Ereignisse
        public Held Kopie(Welt k)
        {
            var h = (Held)MemberwiseClone();
            h.Gesprungen = null; h.Gelandet = null; h.Trampolin = h.Knackst = null; h.Dasht = h.StampferBeginnt = h.Quietscht = null;
            h.welt = k;
            if (boden != null) h.boden = k.teile[boden.b.nr];
            if (absprung != null) h.absprung = k.teile[absprung.b.nr];
            return h;
        }

        public void Setze(Vector3 p, float blick)
        {
            pos = p; gier = blick; tempo = schwung = Vector3.zero;
            amBoden = warAmBoden = rutscht = false; boden = null;
            dashRest = dashPause = stampfZeit = bremst = wandZeit = wandSperre = gnade = puffer = luftZeit = hub = 0;
            stampf = 0; salto = -1; luftSpruenge = luftDash = 1; hatWand = darfKappen = stampfLandung = false; absprung = null;
        }

        static float Winkel(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a));
        float Fuer(float hoehe) => Mathf.Sqrt(2 * w.schwerkraft * hoehe);
        public float Laufen => Mathf.Sqrt(tempo.x * tempo.x + tempo.z * tempo.z);

        public void Schritt(Eingabe e)
        {
            const float dt = DT;
            warAmBoden = amBoden;
            Mitfahren(dt);
            var wunsch = new Vector3(e.lauf.x, 0, e.lauf.y);
            float wl = wunsch.magnitude;
            if (amBoden) ohneLenken = true;
            if (wl > .1f || Laufen > .5f) ohneLenken = false;
            if (wl > 1) { wunsch /= wl; wl = 1; }
            Zeiten(e, dt);
            Dash(e, wunsch, wl);
            if (e.stampfen && w.stampfer && !amBoden && stampf == 0 && dashRest <= 0 && luftZeit > .08f)
            {
                stampf = 1; stampfZeit = .17f; salto = -1; StampferBeginnt?.Invoke();
            }
            if (dashRest > 0 && puffer > 0 && (amBoden || gnade > 0)) Weitsprung();
            if (dashRest > 0) DashLauf(dt);
            else if (stampf > 0) StampfLauf(dt);
            else
            {
                Laufe(wunsch, wl, dt);
                if (puffer > 0) Springe(wunsch, wl);
                Falle(e, wunsch, wl, dt);
            }
            if (salto >= 0) { salto += dt / .42f; if (salto >= 1) salto = -1; }
            float vy = tempo.y;
            Bewege(dt);
            hub = Mathf.Lerp(hub, 0, 1 - Mathf.Exp(-18 * dt));
            if (amBoden && !warAmBoden) Lande(vy);
            Untergrund();
            float v = Laufen;
            if (dashRest > 0) gier = Mathf.Atan2(dashRichtung.x, dashRichtung.z);
            else if (v > .6f && wandSperre <= 0) gier += Mathf.Clamp(Winkel(Mathf.Atan2(tempo.x, tempo.z) - gier), -dt * 14, dt * 14);
        }

        /// Plattform nimmt mit (fahren und drehen), Förderband schiebt
        void Mitfahren(float dt)
        {
            mitgedreht = 0;
            if (!amBoden && absprung is { bewegt: true } && ohneLenken)
            {
                // Aus dem Stand hochgesprungen: über der Plattform bleiben, auch wenn sie gerade umkehrt
                var m = Welt.Mitnahme(absprung, pos) / dt;
                schwung.x = m.x; schwung.z = m.z;
            }
            if (!amBoden || boden == null) return;
            var alt = pos;
            if (boden.bewegt)
            {
                pos += Welt.Mitnahme(boden, pos);
                mitgedreht = boden.gier - boden.vorGier;
                gier += mitgedreht;
            }
            if (boden.Band) pos += boden.Vorn * (boden.b.tempo * w.plattformTempo * dt);
            schwung = (pos - alt) / dt;
        }

        void Zeiten(Eingabe e, float dt)
        {
            puffer -= dt; gnade -= dt; dashPause -= dt; wandZeit -= dt; wandSperre -= dt;
            if (e.springen) puffer = w.puffer;
            if (amBoden) { gnade = w.gnade; luftSpruenge = 1; luftDash = 1; luftZeit = 0; hatWand = false; }
            else luftZeit += dt;
        }

        void Dash(Eingabe e, Vector3 wunsch, float wl)
        {
            if (!e.dash || w.dash <= 0 || dashPause > 0 || dashRest > 0 || stampf > 0 || !(amBoden || luftDash > 0)) return;
            dashRichtung = wl > .2f ? wunsch / wl : new Vector3(Mathf.Sin(gier), 0, Mathf.Cos(gier));
            dashRest = w.dashZeit; dashPause = .45f; salto = -1;
            if (!amBoden) luftDash--;
            stoss = .25f; Dasht?.Invoke();
        }
        void DashLauf(float dt)
        {
            dashRest -= dt;
            tempo = new(dashRichtung.x * w.dash, Mathf.Max(tempo.y, 0) * .2f, dashRichtung.z * w.dash);
            if (amBoden) tempo.y = -.5f;
            if (dashRest > 0) return;
            float k = w.dash > 0 ? Mathf.Min(w.dash, w.speed * 1.08f) / w.dash : 0; // Regler auf 0: sonst 0 / 0
            tempo.x *= k; tempo.z *= k;
        }
        /// Sprung mitten aus dem Dash am Boden: flach und weit
        void Weitsprung()
        {
            float v = Mathf.Max(w.speed, Mathf.Min(w.dash * .74f, w.speed * 1.6f));
            dashRest = 0;
            tempo = new(dashRichtung.x * v, Fuer(w.sprung * .85f), dashRichtung.z * v);
            Ab(Sprung.Weit);
        }
        void StampfLauf(float dt)
        {
            tempo.x = tempo.z = 0; schwung = Vector3.zero;
            if (stampf == 1) { tempo.y = 0; stampfZeit -= dt; if (stampfZeit <= 0) stampf = 2; }
            if (stampf == 2) tempo.y = -STAMPF_TEMPO;
        }

        void Laufe(Vector3 wunsch, float wl, float dt)
        {
            float v = Laufen, zx = wunsch.x * w.speed, zz = wunsch.z * w.speed, a = w.accel * (amBoden ? 1 : w.luft);
            if (wl < .05f) a = amBoden ? w.accel * 1.5f : w.accel * w.luft * .15f;
            else if (tempo.x * zx + tempo.z * zz < 0) a *= 1.9f;
            if (wandSperre > 0) a *= .2f;
            // Rutschbremse beim Umdrehen aus vollem Lauf
            bremst = Mathf.Max(0, bremst - dt);
            if (amBoden && wl > .5f && v > w.speed * .55f && tempo.x * wunsch.x + tempo.z * wunsch.z < -.45f * v * wl)
            {
                if (bremst <= 0) Quietscht?.Invoke();
                bremst = .18f;
            }
            if (!amBoden && v > w.speed && wl > .05f)
            {
                // schneller als Laufen (nach Weitsprung oder Trampolin): nicht abbremsen, nur lenken. Gegensteuern bremst trotzdem
                float kurs = Mathf.Atan2(tempo.x, tempo.z), d = Winkel(Mathf.Atan2(zx, zz) - kurs);
                if (Mathf.Abs(d) < 1.9f)
                {
                    float neu = kurs + Mathf.Clamp(d, -dt * 2.5f, dt * 2.5f), n = v * (1 - dt * .6f);
                    tempo.x = Mathf.Sin(neu) * n; tempo.z = Mathf.Cos(neu) * n;
                    return;
                }
            }
            float dx = zx - tempo.x, dz = zz - tempo.z, l = Mathf.Sqrt(dx * dx + dz * dz);
            if (l < 1e-6f) return;
            float s = Mathf.Min(l, a * dt) / l;
            tempo.x += dx * s; tempo.z += dz * s;
        }

        void Springe(Vector3 wunsch, float wl)
        {
            if (amBoden && bremst > 0 && wl > .5f)
            {
                float k = w.speed * .45f / wl;
                tempo = new(wunsch.x * k, Fuer(w.sprung * 1.4f), wunsch.z * k);
                gier = Mathf.Atan2(wunsch.x, wunsch.z); salto = 0; bremst = 0;
                Ab(Sprung.Salto);
            }
            else if (amBoden || gnade > 0) { tempo.y = Fuer(w.sprung); Ab(Sprung.Boden); }
            // nur von einer ANDEREN Wand als der letzten, sonst klettert man eine Wand endlos hoch
            else if (w.wandsprung && wandZeit > 0 && !(hatWand && Vector3.Dot(letzteWand, wand) > .866f))
            {
                letzteWand = wand; hatWand = true;
                tempo = new(wand.x * 8, Fuer(w.sprung * .85f), wand.z * 8);
                wandSperre = .2f; gier = Mathf.Atan2(wand.x, wand.z); luftDash = 1; schwung = Vector3.zero;
                Ab(Sprung.Wand);
            }
            else if (w.doppel && luftSpruenge > 0)
            {
                luftSpruenge--; salto = 0;
                float v = Mathf.Max(Laufen, w.speed * .8f);
                tempo.y = Fuer(w.doppelHoehe);
                if (wl > .2f) { tempo.x = wunsch.x / wl * v; tempo.z = wunsch.z / wl * v; }
                Ab(Sprung.Doppel);
            }
        }
        void Ab(Sprung art)
        {
            // Plattform fährt nach oben: ihr Schwung hilft beim Absprung, abwärts bremst er nicht
            if (amBoden) { tempo.y += Mathf.Clamp(schwung.y, 0, 4); schwung.y = 0; }
            if (amBoden) absprung = boden;
            puffer = gnade = 0; amBoden = false; boden = null; darfKappen = true;
            stoss = art == Sprung.Doppel ? .35f : .5f;
            Gesprungen?.Invoke(art);
        }

        void Falle(Eingabe e, Vector3 wunsch, float wl, float dt)
        {
            if (!e.halten && darfKappen && tempo.y > 0) { tempo.y *= .45f; darfKappen = false; }
            if (tempo.y <= 0) darfKappen = false;
            float m = tempo.y < 0 ? w.fallMul : 1;
            if (e.halten && Mathf.Abs(tempo.y) < 2.2f && !amBoden) m *= .6f; // am Scheitel kurz schweben
            tempo.y = Mathf.Max(-w.maxFall, tempo.y - w.schwerkraft * m * dt);
            rutscht = !amBoden && wandZeit > .06f && tempo.y < 0 && w.wandsprung && wl > .2f && Vector3.Dot(wunsch, wand) < -.3f;
            if (rutscht) tempo.y = Mathf.Max(tempo.y, -3.2f);
        }

        // ---------- Bewegen und Anstoßen ----------
        void Bewege(float dt)
        {
            var weg = tempo * dt;
            if (!amBoden) { weg.x += schwung.x * dt; weg.z += schwung.z * dt; }
            int n = Mathf.Max(1, Mathf.CeilToInt(weg.magnitude / .16f));
            var teilweg = weg / n;
            bool war = amBoden;
            Teil auf = null;
            for (int i = 0; i < n && auf == null; i++)
            {
                float vorher = pos.y;
                pos += teilweg;
                auf = Loese(vorher, war);
            }
            // Bei Stufen abwärts und auf Rampen am Boden bleiben
            if (auf == null && war && tempo.y <= 0 && Finde(.3f, .01f, out float y, out var t)) { hub += pos.y - y; pos.y = y; auf = t; }
            amBoden = auf != null;
            boden = auf;
            if (!amBoden) return;
            if (tempo.y < 0) tempo.y = 0;
            schwung = Vector3.zero; absprung = null;
        }

        /// Höchste begehbare Oberkante zwischen pos.y − runter und pos.y + rauf
        bool Finde(float runter, float rauf, out float y, out Teil auf)
        {
            y = float.NegativeInfinity; auf = null;
            foreach (var t in welt.feste)
            {
                if (!Nah(t, FUSS)) continue;
                foreach (var k in t.koerper)
                {
                    if (Welt.Flaeche(t, k, pos, out _, out float oben, out _) > FUSS || oben > pos.y + rauf || oben < pos.y - runter || oben <= y) continue;
                    y = oben; auf = t;
                }
            }
            return auf != null;
        }
        bool Nah(Teil t, float rand)
        {
            if (!t.fest) return false;
            float dx = pos.x - t.pos.x, dz = pos.z - t.pos.z, r = t.weite + rand;
            return dx * dx + dz * dz <= r * r && pos.y - .5f < t.pos.y + t.hoch && pos.y + HOEHE + .5f > t.pos.y + t.tief;
        }

        Teil Loese(float vorher, bool war)
        {
            Teil auf = null;
            if (tempo.y <= 0)
            {
                // Boden. In der Luft hilft die Kante ein Stück nach: knapp zu tief zählt noch, die Figur zieht sich hoch
                float rauf = war ? STUFE : Mathf.Max(.28f, vorher - pos.y + .06f);
                if (Finde(.005f, rauf, out float y, out auf)) { if (y - pos.y > .08f && vorher < y) hub += pos.y - y; pos.y = y; }
            }
            foreach (var t in welt.feste)
            {
                if (!Nah(t, RADIUS)) continue;
                foreach (var k in t.koerper)
                {
                    float d = Welt.Flaeche(t, k, pos, out var nach, out float oben, out float unten);
                    if (d >= RADIUS || pos.y > oben - .02f || pos.y + HOEHE < unten) continue;
                    if (t.Trampolin && tempo.y <= .5f && stampf != 1) { auf = t; continue; } // seitlich angelaufen: hüpft trotzdem
                    if (tempo.y > 0 && vorher + HOEHE <= unten + .12f)
                    {
                        if (d < -.12f) { pos.y = unten - HOEHE - .001f; tempo.y = 0; darfKappen = false; continue; } // Kopf gestoßen
                    }
                    pos += nach * (RADIUS - d);
                    float v = Vector3.Dot(tempo, nach);
                    if (v < 0 && dashRest <= 0) tempo -= nach * v;
                    float s = Vector3.Dot(schwung, nach);
                    if (s < 0) schwung -= nach * s;
                    if (oben - pos.y > .5f) { wand = nach; wandZeit = .14f; }
                }
            }
            if (auf != null) wandZeit = 0;
            return auf;
        }

        void Lande(float vy)
        {
            float wucht = Mathf.Max(0, -vy);
            bool gestampft = stampf == 2;
            stampf = 0; salto = -1; stampfLandung = gestampft; rutscht = false;
            stoss = -Mathf.Min(.5f, .08f + wucht * .022f) * (gestampft ? 1.4f : 1);
            if (gestampft && boden != null && boden.b.art == "wackel" && boden.broeckel <= Broeckel.Wackelt)
            {
                boden.broeckel = Broeckel.Faellt; boden.broeckelZeit = 0; boden.fallTempo = 2;
            }
            Gelandet?.Invoke(wucht, gestampft);
        }

        /// Wackelplatte fängt an zu bröckeln, Trampolin wirft hoch (nach einem Stampfer noch höher)
        void Untergrund()
        {
            if (amBoden && boden != null)
            {
                var t = boden;
                if (t.b.art == "wackel" && t.broeckel == Broeckel.Ruhe) { t.broeckel = Broeckel.Wackelt; t.broeckelZeit = 0; Knackst?.Invoke(t); }
                if (t.Trampolin)
                {
                    tempo.y = Fuer(t.b.kraft * (stampfLandung ? 1.4f : 1));
                    amBoden = false; boden = null; luftSpruenge = luftDash = 1; luftZeit = 0; gnade = 0; darfKappen = false; dashRest = 0;
                    salto = stampfLandung ? 0 : -1; stoss = .6f; t.stauch = 1;
                    Trampolin?.Invoke(t);
                    Gesprungen?.Invoke(Sprung.Trampolin);
                }
            }
            stampfLandung = false;
        }

        /// Für PipBild
        public void Schreibe(ref HeldStand s)
        {
            s.speed = Laufen; s.maxSpeed = w.speed; s.vy = tempo.y; s.grounded = amBoden; s.flip = salto; s.dash = dashRest > 0 ? 1 : 0;
            s.wall = rutscht; s.pound = stampf; s.skid = bremst > 0;
            if (rutscht) s.wallSide = -(wand.x * Mathf.Cos(gier) - wand.z * Mathf.Sin(gier)) > 0 ? 1 : -1;
        }
    }
}
