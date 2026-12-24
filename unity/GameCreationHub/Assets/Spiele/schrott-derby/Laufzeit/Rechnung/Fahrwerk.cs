using System;
using UnityEngine;

namespace Derby
{
    public struct Steuer
    {
        /// gas −1 … 1 (rückwärts bremst erst), lenken −1 links … 1 rechts
        public float gas, lenken;
        public bool handbremse, nitro, mg, rakete, aufrichten;
        /// Ziel des MG-Turms gegen Norden in Grad (Unity-Drehsinn). ziel = false: Turm schaut nach vorn
        public bool ziel;
        public float zielYaw;
    }

    /// Fahrgefühl. Die Zahlen von motor, haftung, einschlag und bremse sind die aus dem Browser-Original
    [Serializable] public class Fahrwerte
    {
        public float masse = 1250, motor = 2600, haftung = 2.4f, einschlag = .55f, bremse = 40, federung = 1.75f, lenktempo = 4.5f;

        public static Fahrwerte Von(string art) => art switch
        {
            "drift" => new Fahrwerte { masse = 1150, motor = 2400, haftung = 1.7f, einschlag = .65f, bremse = 35, federung = 1.7f, lenktempo = 5.5f },
            "truck" => new Fahrwerte { masse = 1900, motor = 2300, haftung = 2f, einschlag = .45f, bremse = 60, federung = 1.6f, lenktempo = 3.2f },
            _ => new Fahrwerte(),
        };
    }

    /// Starrer Körper mit vier Strahl-Rädern, gerechnet in festen Schritten. Kennt nur den Boden; Zusammenstöße macht Kollision.cs
    public sealed class Fahrwerk
    {
        public const float DT = 1 / 60f, G = 9.81f;
        const int TEILE = 2;

        public readonly Mass M;
        public Fahrwerte W;
        public float masse;
        /// Schwerpunkt über dem Boden im Stand
        public readonly float sp;
        public Vector3 p, v, w;
        public Quaternion q = Quaternion.identity;
        public float lenk, gas, gier, kopfueber, luftZeit, luftBest, drift;
        public bool wrack, handbremse, bremst;
        /// Extra-Schub 0 … 1
        public float nitro;
        public int raederAmBoden;
        public float aufrichten;
        public readonly float[] weg = new float[4], dreh = new float[4], schlupf = new float[4];
        /// Kräftigster Stoß gegen den Boden im letzten Schritt (m/s)
        public float landung;
        Vector3 traegheit;
        Quaternion aufVon, aufNach;

        public Fahrwerk(Mass m, Fahrwerte werte)
        {
            M = m;
            W = werte;
            masse = werte.masse;
            sp = m.rad + m.h * .14f;
            float h = m.h * .8f;
            traegheit = new Vector3(h * h + m.l * m.l, m.b * m.b + m.l * m.l, (m.b * m.b + h * h) * 1.4f) * (1 / 12f);
        }

        public Vector3 Vorn => q * Vector3.forward;
        public Vector3 Oben => q * Vector3.up;
        public Vector3 Rechts => q * Vector3.right;
        public Vector3 Fuss => p - Oben * sp;
        public float Tempo => Vector3.Dot(v, Vorn);
        public float Yaw => Mathf.Atan2(Vorn.x, Vorn.z) * Mathf.Rad2Deg;
        /// Spitze in m/s. 2600 sind 34 m/s
        public float Spitze => 34 * Mathf.Sqrt(Mathf.Max(200, W.motor) / 2600);

        public void Setze(Vector3 fuss, float yaw, float tempo)
        {
            q = Quaternion.AngleAxis(yaw, Vector3.up);
            p = fuss + Vector3.up * sp;
            v = Vorn * tempo;
            w = default;
        }

        // ---------- Stöße ----------
        Vector3 Dreh(Vector3 drehstoss)
        {
            var l = Quaternion.Inverse(q) * drehstoss;
            return q * new Vector3(l.x / traegheit.x, l.y / traegheit.y, l.z / traegheit.z) * (1 / masse);
        }
        public Vector3 Bei(Vector3 r) => v + Vector3.Cross(w, r);
        /// Wie leicht gibt der Wagen an der Stelle r in Richtung n nach (1/kg)
        public float Nachgiebig(Vector3 r, Vector3 n) => 1 / masse + Vector3.Dot(Vector3.Cross(Dreh(Vector3.Cross(r, n)), r), n);
        public void Stoss(Vector3 j, Vector3 r)
        {
            v += j / masse;
            w += Dreh(Vector3.Cross(r, j));
        }

        // ---------- Schritt ----------
        public void Schritt(in Steuer e, Feld F)
        {
            landung = 0;
            if (aufrichten > 0) { Hoch(F); return; }
            Lenken(e);
            for (int i = 0; i < TEILE; i++) Teil(e, F, DT / TEILE);
            luftZeit = raederAmBoden == 0 ? luftZeit + DT : 0;
            if (Oben.y < .35f && v.sqrMagnitude < 30) kopfueber += DT; else kopfueber = Mathf.Max(0, kopfueber - DT * 2);
            Vector3 flach = new Vector3(v.x, 0, v.z);
            drift = flach.magnitude > 5 && raederAmBoden > 2 ? Mathf.Atan2(Vector3.Dot(flach, Rechts), Mathf.Abs(Vector3.Dot(flach, Vorn))) * Mathf.Rad2Deg : 0;
            if (!wrack && (kopfueber > 1.5f || e.aufrichten && Oben.y < .7f)) Aufrichten();
        }

        void Lenken(in Steuer e)
        {
            // Bei Tempo weniger Einschlag, sonst wäre die Tastatur nicht zu halten. Im Drift bleibt mehr, damit Gegenlenken geht
            float t = Mathf.Abs(Tempo);
            float grenze = W.einschlag / (1 + t * t / 520);
            grenze = Mathf.Lerp(grenze, W.einschlag, Mathf.Clamp01(Mathf.Abs(drift) / 35));
            float ziel = wrack ? lenk : Mathf.Clamp(e.lenken, -1, 1) * grenze;
            lenk = Mathf.MoveTowards(lenk, ziel, W.lenktempo * DT * (Mathf.Abs(ziel) < Mathf.Abs(lenk) ? 1.6f : 1));
        }

        void Teil(in Steuer e, Feld F, float dt)
        {
            v.y -= G * dt;
            Vector3 oben = Oben, vorn = Vorn;
            float tempo = Vector3.Dot(v, vorn);
            float will = wrack ? 0 : Mathf.Clamp(e.gas, -1, 1);
            gas = will;
            bremst = will < 0 && tempo > 1.5f || will > 0 && tempo < -1.5f;
            handbremse = e.handbremse && !wrack;

            // Zug über alle Räder in m/s², zur Spitze hin schwächer
            float spitze = Spitze * (will < 0 ? .45f : 1 + .28f * nitro);
            float zug = bremst ? 0 : will * W.motor * 3.5f / 900 * (will < 0 ? .75f : 1 + .9f * nitro);
            zug *= Mathf.Clamp01(1.15f - Mathf.Pow(Mathf.Abs(tempo) / spitze, 2) * 1.15f);
            float halt = bremst ? W.bremse * .35f : will == 0 ? 1.6f : 0;
            if (wrack) halt = 3.5f;

            float f = 6.2832f * W.federung, steif = masse / 4 * f * f, daempf = masse / 4 * 2 * f * .42f, ruhe = G / (f * f);
            float griff = W.haftung * .5f * (wrack ? .45f : 1);
            raederAmBoden = 0;
            // Erst alle vier Räder aus derselben Lage rechnen, dann wirken lassen: sonst zieht der Wagen zur Seite
            Vector3 summe = default, drehung = default;
            for (int i = 0; i < 4; i++)
            {
                bool hinten = i >= 2;
                var r = q * new Vector3(i % 2 == 0 ? -M.spur : M.spur, -sp, hinten ? -M.achse : M.achse);
                var o = p + r;
                float h = F.Hoch(o.x, o.z, o.y + .75f, out var n);
                float ein = oben.y > .25f ? (h - o.y) / oben.y : -1;
                weg[i] = Mathf.Clamp(ein, -ruhe * 1.6f, .16f);
                if (ein + ruhe <= 0)
                {
                    schlupf[i] = 0;
                    dreh[i] += (hinten && will != 0 ? will * 30 : tempo) / M.rad * dt * Mathf.Rad2Deg;
                    continue;
                }
                raederAmBoden++;
                var vr = Bei(r);
                float rein = -Vector3.Dot(vr, n);
                if (rein > landung) landung = rein;
                float last = steif * (ein + ruhe) + daempf * rein;
                if (ein > .13f) last += steif * 5 * (ein - .13f) + daempf * 1.5f * Mathf.Max(0, rein);
                last = Mathf.Clamp(last, 0, masse * G * 4);
                summe += n * (last * dt);
                drehung += Vector3.Cross(r, n * (last * dt));

                // Reifen: Seitenkraft und Vortrieb teilen sich dieselbe Haftung
                float winkel = hinten ? 0 : lenk;
                var roll = Quaternion.AngleAxis(winkel * Mathf.Rad2Deg, oben) * vorn;
                roll = (roll - n * Vector3.Dot(roll, n)).normalized;
                var quer = Vector3.Cross(n, roll);
                float vl = Vector3.Dot(vr, roll), vq = Vector3.Dot(vr, quer);
                bool fest = handbremse && hinten;
                // Handbremse: hinten gleitet es, vorn auch etwas, damit der Schwung im Haken erhalten bleibt
                float mu = griff * (fest ? .30f : hinten ? .93f : handbremse ? .55f : 1);
                float max = mu * last * dt;
                float jq = -vq * masse * .25f * .55f;
                float jl = zug * masse * (hinten ? .32f : .18f) * dt;
                if (halt > 0) jl -= Mathf.Clamp(vl * masse * .25f * .7f, -halt * masse * .25f * dt, halt * masse * .25f * dt);
                if (fest) jl = -Mathf.Clamp(vl * masse * .25f * .5f, -max * .5f, max * .5f);
                float ganz = Mathf.Sqrt(jq * jq + jl * jl);
                if (ganz > max)
                {
                    // Rutscht: Vortrieb darf etwas mehr bleiben, dann lässt sich der Wagen mit Gas quer halten
                    float k = max / ganz;
                    jq *= k;
                    jl *= Mathf.Min(1, k * (fest ? 1 : 1.25f));
                }
                // Etwas über der Straße angesetzt: rollt und nickt sichtbar, kippt aber nicht um
                var js = roll * jl + quer * jq;
                summe += js;
                drehung += Vector3.Cross(r * .55f - oben * (sp * .1f), js);
                schlupf[i] = Mathf.Lerp(schlupf[i], Mathf.Clamp01((ganz / Mathf.Max(max, 1) - .9f) * .5f + (Mathf.Abs(vq) - 1.5f) / 7), .3f);
                dreh[i] = Mathf.Repeat(dreh[i] + (fest ? 0 : vl + (hinten && ganz > max ? will * 9 : 0)) / M.rad * dt * Mathf.Rad2Deg, 360);
            }
            v += summe / masse;
            w += Dreh(drehung);
            if (raederAmBoden >= 2 && !wrack) Fuehren(e, tempo, dt);
            else if (raederAmBoden == 0) Fliegen(e, dt);
            w *= 1 - (raederAmBoden > 0 ? 1.2f : .25f) * dt;
            v *= 1 - .03f * dt;
            float drehTempo = w.magnitude;
            if (drehTempo > 9) w *= 9 / drehTempo;

            p += v * dt;
            var d = w * (dt * .5f);
            var z = new Quaternion(d.x, d.y, d.z, 0) * q;
            q = new Quaternion(q.x + z.x, q.y + z.y, q.z + z.z, q.w + z.w).normalized;
            Aufsetzen(F);
        }

        /// Fahrhilfe: führt die Drehung zur gelenkten Bahn, hält Drifts bei etwa 45°, macht den Handbremsen-Haken
        void Fuehren(in Steuer e, float tempo, float dt)
        {
            var oben = Oben;
            float ist = Vector3.Dot(w, oben), t = Mathf.Abs(tempo);
            float soll = tempo * Mathf.Tan(lenk) / (2 * M.achse);
            float grenze = W.haftung * .5f * G / Mathf.Max(4, t) * 1.2f;
            soll = Mathf.Clamp(soll, -grenze, grenze);
            if (handbremse && t > 4) soll = Mathf.Clamp(e.lenken, -1, 1) * Mathf.Sign(tempo) * 2.7f;
            float straff = handbremse ? 5 : 7;
            // Zu weit quer: nichts mehr dazu, eher zurück zur Fahrtrichtung
            if (!handbremse && Mathf.Abs(drift) > 42 && Mathf.Sign(soll) != Mathf.Sign(drift) && tempo > 0) soll *= .1f;
            w += oben * ((soll - ist) * (1 - Mathf.Exp(-straff * dt)) * raederAmBoden / 4);
            gier = soll;
        }

        /// In der Luft: leichtes Geradestellen, damit Sprünge auf den Rädern enden, und etwas Nicken mit Gas und Bremse
        void Fliegen(in Steuer e, float dt)
        {
            if (wrack) return;
            var oben = Oben;
            if (oben.y < .1f) return;
            var kippen = Vector3.Cross(oben, Vector3.up);
            w += kippen * (4.5f * dt) + Rechts * (Mathf.Clamp(e.gas, -1, 1) * -.5f * dt);
            var quer = w - Vector3.up * w.y;
            w -= quer * Mathf.Min(1, 1.1f * dt);
        }

        /// Karosserie auf dem Boden: acht Ecken
        void Aufsetzen(Feld F)
        {
            float tief = 0;
            for (int i = 0; i < 8; i++)
            {
                float y = (i & 4) == 0 ? M.rad * .75f - sp : M.h - sp;
                float ein = (i & 4) == 0 ? 1 : .8f;
                var r = q * new Vector3((i & 1) == 0 ? -M.b / 2 * ein : M.b / 2 * ein, y, ((i & 2) == 0 ? -.5f : .5f) * M.l * ein * ein);
                var o = p + r;
                if (o.y > 2.5f) continue;
                float h = F.Hoch(o.x, o.z, o.y + .6f, out var n);
                float rein = h - o.y;
                if (rein <= 0) continue;
                if (rein > tief) tief = rein;
                var vo = Bei(r);
                float vn = Vector3.Dot(vo, n);
                if (vn >= 0) continue;
                if (-vn > landung) landung = -vn;
                float j = -vn * 1.12f / Nachgiebig(r, n);
                var rutsch = vo - n * vn;
                float vt = rutsch.magnitude;
                var jt = vt > .01f ? rutsch * (-Mathf.Min(.45f * j, vt / Nachgiebig(r, rutsch / vt) * .8f) / vt) : default;
                Stoss((n * j + jt) * .6f, r);
            }
            if (tief > .02f) p.y += (tief - .02f) * .35f;
        }

        void Aufrichten()
        {
            aufrichten = 1;
            kopfueber = 0;
            aufVon = q;
            float yaw = Vorn.x * Vorn.x + Vorn.z * Vorn.z > .05f ? Yaw : 0;
            aufNach = Quaternion.AngleAxis(yaw, Vector3.up);
        }
        void Hoch(Feld F)
        {
            aufrichten = Mathf.Max(0, aufrichten - DT * 2.2f);
            float t = 1 - aufrichten;
            q = Quaternion.Slerp(aufVon, aufNach, t * t * (3 - 2 * t));
            float ziel = F.Hoch(p.x, p.z) + sp + Mathf.Sin(t * Mathf.PI) * 1.2f;
            p = new Vector3(p.x, Mathf.Lerp(p.y, ziel, .3f), p.z);
            v = default;
            w = default;
        }

        public void Schreibe(ref Stand s)
        {
            s.ort = Fuss;
            s.haltung = q;
            s.lenk = lenk * Mathf.Rad2Deg;
            for (int i = 0; i < 4; i++)
            {
                s.federweg[i] = weg[i];
                s.raddreh[i] = dreh[i];
                s.schlupf[i] = schlupf[i];
            }
            s.tempo = Tempo;
            s.gas = gas;
            s.bremse = bremst ? 1 : 0;
            s.handbremse = handbremse;
        }
    }
}
