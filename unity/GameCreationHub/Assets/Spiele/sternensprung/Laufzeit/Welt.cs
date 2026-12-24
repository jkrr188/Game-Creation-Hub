using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sternensprung
{
    public enum Form { Kasten, Rund, Umriss, Rampe }

    /// Fester Körper: eine Grundfläche und eine Höhe von `unten` bis `oben`, gemessen am Teil. Mehr braucht das Hüpfspiel nicht,
    /// und so rechnet es ohne Unity-Physik in jedem Lauf gleich (Geist, Bot und Prüfung)
    public struct Koerper
    {
        public Form form;
        public Vector2 mitte, halb;
        public float r, unten, oben, drehung, steigt;
    }

    public enum Broeckel { Ruhe, Wackelt, Faellt, Weg, Kommt }

    /// Ein Baustein zur Laufzeit: Lage, Fahrt, Drehung, Bröckeln
    public sealed class Teil
    {
        public Baustein b;
        public Vector3 pos, vorPos;
        /// Bogenmaß
        public float gier, vorGier;
        public Koerper[] koerper = Array.Empty<Koerper>();
        public float weite, hoch, tief;
        public bool fest = true, sichtbar = true, bewegt;
        public Broeckel broeckel;
        public float broeckelZeit, fallTempo, phase;
        /// Trampolin wurde gerade benutzt (1 → 0), nur fürs Bild
        public float stauch;
        public bool Trampolin => b.art == "trampolin";
        public bool Band => b.art == "band";
        public Vector3 Vorn => new(Mathf.Sin(gier), 0, Mathf.Cos(gier));
        public Teil Kopie() => (Teil)MemberwiseClone();
    }

    /// Alle Bausteine eines Levels: bewegen, Abstände messen, Boden finden
    public sealed class Welt
    {
        public readonly Level level;
        public readonly Teil[] teile;
        readonly Teil[] beweger;
        public readonly List<Teil> feste = new(), gefahren = new();
        public float zeit;

        public Welt(Level l)
        {
            level = l;
            teile = new Teil[l.teile.Length];
            for (int i = 0; i < teile.Length; i++) teile[i] = Neu(l.teile[i]);
            beweger = Array.FindAll(teile, t => t.bewegt);
            Sortiere();
        }
        Welt(Welt w)
        {
            level = w.level; zeit = w.zeit;
            teile = Array.ConvertAll(w.teile, t => t.bewegt ? t.Kopie() : t);
            beweger = Array.FindAll(teile, t => t.bewegt);
            Sortiere();
        }
        /// Zum Vorausrechnen: gleiche Lage aller Teile, ohne das Original zu berühren
        public Welt Kopie() => new(this);
        void Sortiere()
        {
            foreach (var t in teile)
            {
                if (t.koerper.Length > 0) feste.Add(t);
                if (t.b.art == "stacheln" || t.b.art == "balken") gefahren.Add(t);
            }
        }

        static Teil Neu(Baustein b)
        {
            var t = new Teil { b = b, pos = b.pos, vorPos = b.pos, gier = b.gier * Mathf.Deg2Rad, bewegt = b.Bewegt, phase = b.phase };
            t.vorGier = t.gier;
            Koerper Rund(float r, float unten, float oben) => new() { form = Form.Rund, r = r, unten = unten, oben = oben };
            Koerper Kasten(float x, float z, float unten, float oben, float mx = 0) =>
                new() { form = Form.Kasten, halb = new(x / 2, z / 2), unten = unten, oben = oben, mitte = new(mx, 0) };
            var g = b.groesse;
            switch (b.art)
            {
                case "insel":
                    t.koerper = new[] { new Koerper { form = Form.Umriss, r = b.r * 1.05f, unten = -.9f, oben = 0 }, Rund(b.r * .62f, -.8f - b.tiefe * .55f, -.9f) };
                    break;
                case "block": case "wackel": case "band": t.koerper = new[] { Kasten(g.x, g.z, -g.y, 0) }; break;
                case "scheibe": t.koerper = new[] { Rund(b.r, -b.hoehe, 0) }; break;
                case "trampolin": t.koerper = new[] { Rund(b.r, 0, .46f) }; break;
                case "stacheln": t.koerper = new[] { Kasten(g.x, g.z, 0, g.y) }; break;
                case "balken": t.koerper = new[] { Rund(.32f, 0, b.hoehe + .2f) }; break;
                case "checkpoint": t.koerper = new[] { Rund(.8f, 0, .16f) }; break;
                case "ziel": t.koerper = new[] { Rund(2.5f, 0, .3f), Kasten(.6f, .7f, .3f, 3.4f, -1.75f), Kasten(.6f, .7f, .3f, 3.4f, 1.75f) }; break;
                case "bruecke":
                {
                    float lang = new Vector2(b.bis.x, b.bis.z).magnitude;
                    t.koerper = new[] { new Koerper { form = Form.Rampe, halb = new(b.breite / 2, lang / 2), mitte = new(b.bis.x / 2, b.bis.z / 2),
                        drehung = Mathf.Atan2(b.bis.x, b.bis.z), unten = -.12f, oben = 0, steigt = b.bis.y } };
                    break;
                }
                case "deko":
                    if (b.sorte == "fels") t.koerper = new[] { Rund(.6f * b.s, 0, .5f * b.s) };
                    else if (b.sorte == "pilz") t.koerper = new[] { Rund(.3f * b.s, 0, .55f * b.s) };
                    else if (b.sorte != "blumen") t.koerper = new[] { Rund(.22f * b.s, 0, 1.8f * b.s) };
                    break;
            }
            foreach (var k in t.koerper)
            {
                t.weite = Mathf.Max(t.weite, k.mitte.magnitude + (k.form == Form.Kasten || k.form == Form.Rampe ? k.halb.magnitude : k.r));
                t.hoch = Mathf.Max(t.hoch, k.oben + Mathf.Max(0, k.steigt));
                t.tief = Mathf.Min(t.tief, k.unten + Mathf.Min(0, k.steigt));
            }
            return t;
        }

        // ---------- Bewegung ----------
        /// Punkt auf dem Fahrweg, u = 0…1
        static Vector3 Auf(Baustein b, float u, float laenge)
        {
            float s = u * laenge;
            var a = Vector3.zero;
            int n = b.weg.Length + (b.rund ? 1 : 0);
            for (int i = 0; i < n; i++)
            {
                var z = i < b.weg.Length ? b.weg[i] : Vector3.zero;
                float l = (z - a).magnitude;
                if (s <= l || i == n - 1) return Vector3.Lerp(a, z, l > 1e-5f ? s / l : 1);
                s -= l; a = z;
            }
            return a;
        }
        static float Laenge(Baustein b)
        {
            float l = 0; var a = Vector3.zero;
            foreach (var p in b.weg) { l += (p - a).magnitude; a = p; }
            return Mathf.Max(.01f, b.rund ? l + a.magnitude : l);
        }

        public void Schritt(float dt, float tempo)
        {
            zeit += dt;
            foreach (var t in beweger)
            {
                t.vorPos = t.pos; t.vorGier = t.gier;
                var b = t.b;
                if (b.weg.Length > 0)
                {
                    float l = Laenge(b);
                    t.phase += dt * b.tempo * tempo / (b.rund ? l : 2 * l);
                    float u = b.rund ? Mathf.Repeat(t.phase, 1) : (1 - Mathf.Cos(t.phase * Mathf.PI * 2)) / 2;
                    t.pos = b.pos + Auf(b, u, l);
                }
                if (b.dreh != 0) t.gier += b.dreh * Mathf.Deg2Rad * tempo * dt;
                if (b.art == "wackel") Broeckeln(t, dt);
            }
        }
        static void Broeckeln(Teil t, float dt)
        {
            if (t.broeckel == Broeckel.Ruhe) return;
            t.broeckelZeit += dt;
            void Weiter(Broeckel b) { t.broeckel = b; t.broeckelZeit = 0; }
            switch (t.broeckel)
            {
                case Broeckel.Wackelt: if (t.broeckelZeit > t.b.halt) { Weiter(Broeckel.Faellt); t.fallTempo = 0; } break;
                case Broeckel.Faellt:
                    t.fallTempo += 22 * dt; t.pos.y -= t.fallTempo * dt;
                    if (t.broeckelZeit > .35f) t.fest = false;
                    if (t.broeckelZeit > 1.4f) { Weiter(Broeckel.Weg); t.sichtbar = false; }
                    break;
                case Broeckel.Weg:
                    if (t.broeckelZeit > t.b.zurueck) { Weiter(Broeckel.Kommt); t.pos = t.vorPos = t.b.pos; t.fest = t.sichtbar = true; }
                    break;
                case Broeckel.Kommt: if (t.broeckelZeit > .35f) Weiter(Broeckel.Ruhe); break;
            }
        }

        /// Wohin ein Punkt, der auf dem Teil steht, in diesem Schritt mitgenommen wird
        public static Vector3 Mitnahme(Teil t, Vector3 p)
        {
            var d = p - t.vorPos;
            float w = t.gier - t.vorGier;
            if (w != 0) d = Drehe(d, w);
            return d + t.pos - p;
        }
        public static Vector3 Drehe(Vector3 p, float w)
        {
            float c = Mathf.Cos(w), s = Mathf.Sin(w);
            return new(p.x * c + p.z * s, p.y, -p.x * s + p.z * c);
        }

        // ---------- Abstände ----------
        /// Waagrechter Abstand zur Grundfläche (innen negativ), Richtung nach außen, Ober- und Unterkante an dieser Stelle
        public static float Flaeche(Teil t, in Koerper k, Vector3 p, out Vector3 nach, out float oben, out float unten)
        {
            var q = Drehe(new(p.x - t.pos.x, 0, p.z - t.pos.z), -t.gier);
            q.x -= k.mitte.x; q.z -= k.mitte.y;
            if (k.drehung != 0) q = Drehe(q, -k.drehung);
            float d, nx, nz;
            oben = t.pos.y + k.oben; unten = t.pos.y + k.unten;
            if (k.form == Form.Kasten || k.form == Form.Rampe)
            {
                float dx = Mathf.Abs(q.x) - k.halb.x, dz = Mathf.Abs(q.z) - k.halb.y, sx = q.x < 0 ? -1 : 1, sz = q.z < 0 ? -1 : 1;
                if (dx > 0 && dz > 0) { d = Mathf.Sqrt(dx * dx + dz * dz); nx = sx * dx / d; nz = sz * dz / d; }
                else if (dx > dz) { d = dx; nx = sx; nz = 0; }
                else { d = dz; nx = 0; nz = sz; }
                if (k.form == Form.Rampe)
                {
                    float h = k.steigt * Mathf.Clamp01(q.z / (2 * k.halb.y) + .5f);
                    oben += h; unten += h;
                }
            }
            else
            {
                float l = Mathf.Sqrt(q.x * q.x + q.z * q.z);
                d = l - (k.form == Form.Umriss ? t.b.Rand(Mathf.Atan2(q.z, q.x)) * .985f : k.r);
                nx = l > 1e-4f ? q.x / l : 1; nz = l > 1e-4f ? q.z / l : 0;
            }
            nach = Drehe(new(nx, 0, nz), k.drehung + t.gier);
            return d;
        }

        /// Abstand eines Punkts zum nächsten festen Körper (innen negativ), für die Kamera
        public float Abstand(Vector3 p, float hoechstens)
        {
            float m = hoechstens;
            foreach (var t in feste)
            {
                if (!t.fest || t.b.art is "checkpoint" or "deko" || t.broeckel == Broeckel.Faellt) continue; // Dünnes nimmt keine Sicht
                float dx = p.x - t.pos.x, dz = p.z - t.pos.z, w = t.weite + m;
                if (dx * dx + dz * dz > w * w || p.y > t.pos.y + t.hoch + m || p.y < t.pos.y + t.tief - m) continue;
                foreach (var k in t.koerper)
                {
                    float d = Flaeche(t, k, p, out _, out float oben, out float unten), v = Mathf.Max(p.y - oben, unten - p.y);
                    float a = d > 0 && v > 0 ? Mathf.Sqrt(d * d + v * v) : Mathf.Max(d, v);
                    if (a < m) m = a;
                }
            }
            return m;
        }
        /// Wie weit eine Kugel von `von` in Richtung `hin` kommt, ohne anzustoßen
        public float Frei(Vector3 von, Vector3 hin, float weit, float radius)
        {
            float s = .45f; // der Figur selbst nicht im Weg stehen
            for (int i = 0; i < 48 && s < weit; i++)
            {
                float d = Abstand(von + hin * s, 6) - radius;
                if (d < .01f) return s;
                s += Mathf.Max(.04f, d);
            }
            return weit;
        }

        /// Höchste Oberkante unter dem Punkt. false = nur Abgrund
        public bool Boden(Vector3 p, float rand, out float y, out Teil auf)
        {
            y = float.NegativeInfinity; auf = null;
            foreach (var t in feste)
            {
                if (!t.fest) continue;
                float dx = p.x - t.pos.x, dz = p.z - t.pos.z, w = t.weite + rand;
                if (dx * dx + dz * dz > w * w || t.pos.y + t.tief > p.y) continue;
                foreach (var k in t.koerper)
                {
                    if (Flaeche(t, k, p, out _, out float oben, out _) > rand || oben > p.y + .05f || oben <= y) continue;
                    y = oben; auf = t;
                }
            }
            return auf != null;
        }

        /// Stacheln oder Drehbalken am Fußpunkt der Figur
        public Teil Gefahr(Vector3 fuss)
        {
            foreach (var t in gefahren)
            {
                var q = Drehe(fuss - t.pos, -t.gier);
                if (t.b.art == "stacheln")
                {
                    if (Mathf.Abs(q.x) < t.b.groesse.x / 2 + .2f && Mathf.Abs(q.z) < t.b.groesse.z / 2 + .2f && q.y > -.4f && q.y < .7f) return t;
                }
                else if (Mathf.Abs(q.x) < t.b.laenge / 2 + .25f && Mathf.Abs(q.x) > .4f && Mathf.Abs(q.z) < .5f
                    && q.y > t.b.hoehe - Held.HOEHE + .05f && q.y < t.b.hoehe + .32f) return t;
            }
            return null;
        }
    }
}
