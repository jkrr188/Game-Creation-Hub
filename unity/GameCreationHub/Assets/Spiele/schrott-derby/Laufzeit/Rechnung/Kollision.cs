using UnityEngine;

namespace Derby
{
    /// Zusammenstöße. Im Grundriss gerechnet (gedrehte Rechtecke und Kreise), der Stoß wirkt aber auf Höhe der Stoßstange
    /// auf den ganzen Körper: schwere Treffer lassen Wagen steigen, kippen und sich überschlagen
    public static class Kollision
    {
        public struct Treffer
        {
            /// Von A nach B, Tempo aufeinander zu, Punkt in der Welt
            public Vector3 n, punkt;
            public float wucht;
        }

        /// Umriss eines Wagens im Grundriss
        struct Kasten
        {
            public Vector2 m, f, r;
            public float l, b, unten, oben;

            public Kasten(Fahrwerk w)
            {
                var v = w.Vorn;
                var g = new Vector2(v.x, v.z);
                float n = g.magnitude;
                // Steht der Wagen auf der Nase, zählt seine Unterseite
                if (n < .3f) { var o = w.Oben; g = new Vector2(o.x, o.z) * -1; n = Mathf.Max(.01f, g.magnitude); }
                f = g * (1 / n);
                r = new Vector2(f.y, -f.x);
                float kipp = Mathf.Abs(w.Rechts.y), nick = Mathf.Abs(v.y);
                l = w.M.l / 2 * Mathf.Max(.45f, Mathf.Sqrt(Mathf.Max(0, 1 - nick * nick)));
                b = Mathf.Lerp(w.M.b, w.M.h, kipp) / 2;
                var mitte = w.p + w.Oben * (w.M.h * .5f - w.sp);
                m = new Vector2(mitte.x, mitte.z);
                float h = Mathf.Lerp(Mathf.Lerp(w.M.h, w.M.b, kipp), w.M.l, nick) / 2;
                unten = mitte.y - h + .12f;
                oben = mitte.y + h;
            }
            public Vector2 Ecke(int i) => m + f * ((i & 1) == 0 ? l : -l) + r * ((i & 2) == 0 ? b : -b);
            public float Weite(Vector2 a) => l * Mathf.Abs(Vector2.Dot(f, a)) + b * Mathf.Abs(Vector2.Dot(r, a));
            public bool Drin(Vector2 o)
            {
                var d = o - m;
                return Mathf.Abs(Vector2.Dot(d, f)) <= l + .02f && Mathf.Abs(Vector2.Dot(d, r)) <= b + .02f;
            }
            /// Nächster Punkt im Rechteck
            public Vector2 Naechster(Vector2 o)
            {
                var d = o - m;
                return m + f * Mathf.Clamp(Vector2.Dot(d, f), -l, l) + r * Mathf.Clamp(Vector2.Dot(d, r), -b, b);
            }
        }

        static Vector3 V3(Vector2 a, float y = 0) => new Vector3(a.x, y, a.y);

        /// Wagen gegen Wagen. wums > 1 schleudert den Getroffenen weiter, als es die Masse hergibt
        public static bool Wagen(Fahrwerk A, Fahrwerk B, out Treffer t)
        {
            t = default;
            var d = B.p - A.p;
            float reich = (A.M.l + B.M.l) * .62f;
            if (d.x * d.x + d.z * d.z > reich * reich) return false;
            var a = new Kasten(A);
            var b = new Kasten(B);
            float hoch = Mathf.Min(a.oben, b.oben) - Mathf.Max(a.unten, b.unten);
            if (hoch <= 0) return false;
            float tief = 1e9f;
            Vector2 n = default;
            for (int i = 0; i < 4; i++)
            {
                var achse = i == 0 ? a.f : i == 1 ? a.r : i == 2 ? b.f : b.r;
                float ab = Vector2.Dot(b.m - a.m, achse), ueber = a.Weite(achse) + b.Weite(achse) - Mathf.Abs(ab);
                if (ueber <= 0) return false;
                if (ueber >= tief) continue;
                tief = ueber;
                n = achse * (ab < 0 ? -1 : 1);
            }

            // Berührpunkt: Mittel der Ecken, die im anderen stecken
            Vector2 summe = default;
            int zahl = 0;
            for (int i = 0; i < 4; i++)
            {
                if (b.Drin(a.Ecke(i))) { summe += a.Ecke(i); zahl++; }
                if (a.Drin(b.Ecke(i))) { summe += b.Ecke(i); zahl++; }
            }
            var punkt = zahl > 0 ? summe * (1f / zahl) : (a.Naechster(b.m) + b.Naechster(a.m)) * .5f;

            if (hoch < .55f && hoch < tief)
            {
                // Einer steht auf dem Dach des anderen
                bool bOben = B.p.y > A.p.y;
                t.n = bOben ? Vector3.up : Vector3.down;
                t.punkt = V3(punkt, bOben ? b.unten : a.unten);
                t.wucht = Stoss(A, B, t.n, t.punkt, 0, .4f);
                float teil = B.masse / (A.masse + B.masse);
                (bOben ? B : A).p.y += Mathf.Min(hoch, .12f) * .5f;
                (bOben ? A : B).p.y -= 0 * teil;
                return true;
            }
            t.n = V3(n);
            float y = Mathf.Max(a.unten, b.unten) + Mathf.Min(hoch * .4f, .5f);
            t.punkt = V3(punkt, y);
            t.wucht = Stoss(A, B, t.n, t.punkt, .22f, .35f);
            float weg = Mathf.Max(0, tief - .01f) * .7f, m = A.masse + B.masse;
            A.p -= t.n * (weg * B.masse / m);
            B.p += t.n * (weg * A.masse / m);
            return true;
        }

        static float Stoss(Fahrwerk A, Fahrwerk B, Vector3 n, Vector3 punkt, float rueck, float reib)
        {
            Vector3 ra = punkt - A.p, rb = punkt - B.p, rel = B.Bei(rb) - A.Bei(ra);
            float vn = -Vector3.Dot(rel, n);
            if (vn <= 0) return 0;
            float j = vn * (1 + rueck) / (A.Nachgiebig(ra, n) + B.Nachgiebig(rb, n));
            var quer = rel + n * vn;
            float vt = quer.magnitude;
            var J = n * j;
            if (vt > .05f)
            {
                var t = quer / vt;
                J -= t * Mathf.Min(reib * j, vt * .7f / (A.Nachgiebig(ra, t) + B.Nachgiebig(rb, t)));
            }
            A.Stoss(J * -1, ra);
            B.Stoss(J, rb);
            return vn;
        }

        static float Fest(Fahrwerk W, Vector3 n, Vector3 punkt, float rueck, float reib)
        {
            var r = punkt - W.p;
            var v = W.Bei(r);
            float vn = -Vector3.Dot(v, n);
            if (vn <= 0) return 0;
            float j = vn * (1 + rueck) / W.Nachgiebig(r, n);
            var quer = v + n * vn;
            float vt = quer.magnitude;
            var J = n * j;
            if (vt > .05f) J -= quer / vt * Mathf.Min(reib * j, vt * .7f / W.Nachgiebig(r, quer / vt));
            W.Stoss(J, r);
            return vn;
        }

        /// Wagen gegen Mauer, Felsen und die Seiten der Rampen. torfrei: darf durch das Tor
        public static bool Umgebung(Fahrwerk W, Feld F, bool torfrei, out Treffer t)
        {
            t = default;
            var k = new Kasten(W);
            bool da = false;
            float y = k.unten + .35f;
            if (!torfrei)
            {
                float R = F.A.halbmesser, tief = 0;
                Vector2 ecke = default;
                for (int i = 0; i < 4; i++)
                {
                    var e = k.Ecke(i);
                    float raus = e.magnitude - R;
                    if (raus <= 0) continue;
                    var n = V3(e * (-1 / e.magnitude));
                    float wucht = Fest(W, n, V3(e, y), .28f, .18f);
                    Merke(ref t, n, V3(e, y), wucht);
                    if (raus > tief) { tief = raus; ecke = e; }
                    da = true;
                }
                if (tief > 0) W.p += V3(ecke * (-1 / ecke.magnitude)) * tief;
            }
            foreach (var f in F.A.felsen)
            {
                var m = new Vector2(f.x, f.z);
                if ((m - k.m).sqrMagnitude > (f.r + W.M.l) * (f.r + W.M.l) || k.unten > f.hoehe * .85f) continue;
                da |= Kreis(W, k, m, f.r, y, ref t);
            }
            foreach (var r in F.Keile) da |= Rampe(W, k, r, y, ref t);
            return da;
        }

        static void Merke(ref Treffer t, Vector3 n, Vector3 punkt, float wucht)
        {
            if (wucht < t.wucht) return;
            t.n = n;
            t.punkt = punkt;
            t.wucht = wucht;
        }

        static bool Kreis(Fahrwerk W, in Kasten k, Vector2 m, float r, float y, ref Treffer t)
        {
            var o = k.Naechster(m);
            var d = o - m;
            float ab = d.magnitude;
            if (ab >= r) return false;
            Vector2 n = ab > .05f ? d * (1 / ab) : (k.m - m).magnitude > .05f ? (k.m - m) * (1 / (k.m - m).magnitude) : k.f * -1;
            var N = V3(n);
            Merke(ref t, N, V3(o, y), Fest(W, N, V3(o, y), .25f, .3f));
            W.p += N * (r - ab);
            return true;
        }

        /// Seiten und Rückwand einer Rampe: nur für Punkte, über denen sie deutlich höher ist als der Wagenboden
        static bool Rampe(Fahrwerk W, in Kasten k, in Feld.Keil r, float y, ref Treffer t)
        {
            if ((new Vector2(r.x, r.z) - k.m).sqrMagnitude > 100) return false;
            float tief = 0;
            Vector3 n = default;
            Vector2 punkt = default;
            for (int i = 0; i < 8; i++)
            {
                Vector2 e = i < 4 ? k.Ecke(i) : (k.Ecke(i - 4) + k.Ecke(i == 4 ? 1 : i == 5 ? 3 : i == 6 ? 0 : 2)) * .5f;
                r.Lokal(e.x, e.y, out float u, out float v);
                if (!r.Drin(u, v)) continue;
                var lage = e - k.m;
                float boden = W.Fuss.y + Vector2.Dot(lage, k.f) * W.Vorn.y / Mathf.Max(.3f, Mathf.Sqrt(1 - W.Vorn.y * W.Vorn.y));
                if (r.Hoch(v) < boden + .4f) continue;
                float su = r.halbB - Mathf.Abs(u), sv = r.halbL - v, s = Mathf.Min(su, sv);
                if (s <= tief) continue;
                tief = s;
                punkt = e;
                n = su < sv ? r.Welt(u < 0 ? -1 : 1, 0) : r.Welt(0, 1);
            }
            if (tief <= 0) return false;
            Merke(ref t, n, V3(punkt, y), Fest(W, n, V3(punkt, y), .2f, .3f));
            W.p += n * Mathf.Min(tief, .5f);
            return true;
        }

        /// Wagen gegen Fass oder Kiste
        public static bool Leicht(Fahrwerk W, Ding d, out float wucht)
        {
            wucht = 0;
            float weit = W.M.l * .55f + d.halb;
            float dx = d.p.x - W.p.x, dz = d.p.z - W.p.z;
            if (dx * dx + dz * dz > weit * weit) return false;
            var k = new Kasten(W);
            if (d.p.y - d.halb > k.oben || d.p.y + d.halb < k.unten) return false;
            var m = new Vector2(d.p.x, d.p.z);
            var o = k.Naechster(m);
            var ab = m - o;
            float a = ab.magnitude;
            if (a >= d.halb) return false;
            Vector2 n2 = a > .02f ? ab * (1 / a) : (m - k.m) * (1 / Mathf.Max(.05f, (m - k.m).magnitude));
            var n = V3(n2);
            var punkt = V3(o, Mathf.Min(d.p.y, k.oben));
            var r = punkt - W.p;
            wucht = Vector3.Dot(W.Bei(r) - d.v, n);
            d.p += n * (d.halb - a);
            if (wucht <= 0) return true;
            float j = wucht * 1.35f / (1 / d.masse + W.Nachgiebig(r, n));
            W.Stoss(n * -j, r);
            d.v += n * (j / d.masse) + Vector3.up * Mathf.Min(5, wucht * .16f);
            d.w += Vector3.Cross(Vector3.up, n) * (wucht * .7f);
            return true;
        }

        /// Entfernung eines Strahls bis zum Wagen oder −1 (Kasten im Wagen, volle Drehung)
        public static float Strahl(Fahrwerk W, Vector3 von, Vector3 richtung, out Vector3 normal)
        {
            var zurueck = Quaternion.Inverse(W.q);
            Vector3 o = zurueck * (von - W.p), d = zurueck * richtung;
            float y0 = .15f - W.sp, y1 = W.M.h - W.sp;
            float rein = -1e9f, raus = 1e9f;
            normal = -richtung;
            for (int i = 0; i < 3; i++)
            {
                float oi = i == 0 ? o.x : i == 1 ? o.y - (y0 + y1) / 2 : o.z, di = i == 0 ? d.x : i == 1 ? d.y : d.z;
                float g = i == 0 ? W.M.b / 2 : i == 1 ? (y1 - y0) / 2 : W.M.l / 2;
                if (Mathf.Abs(di) < 1e-6f)
                {
                    if (Mathf.Abs(oi) > g) return -1;
                    continue;
                }
                float a = (-g - oi) / di, b = (g - oi) / di;
                if (a > b) (a, b) = (b, a);
                if (a > rein)
                {
                    rein = a;
                    float s = di > 0 ? -1 : 1;
                    normal = W.q * (i == 0 ? new Vector3(s, 0, 0) : i == 1 ? new Vector3(0, s, 0) : new Vector3(0, 0, s));
                }
                raus = Mathf.Min(raus, b);
            }
            return raus < Mathf.Max(0, rein) ? -1 : Mathf.Max(0, rein);
        }
    }

    /// Fass oder Kiste: rollt, fliegt, prallt ab
    public sealed class Ding
    {
        public Dingart art;
        public int nummer;
        public Platz platz;
        public Vector3 p, v, w;
        public Quaternion q = Quaternion.identity;
        public float halb, hoch, masse, leben;
        /// Läuft rückwärts, wenn das Fass angestoßen wurde: bei 0 geht es hoch. −1 = scharf ist es nicht
        public float lunte = -1;
        public bool da = true;

        public Ding(Dingart a, int n, Platz o)
        {
            art = a;
            nummer = n;
            platz = o;
            bool fass = a == Dingart.Fass;
            halb = fass ? .45f : .66f;
            hoch = fass ? .55f : .6f;
            masse = fass ? 60 : 80;
            Neu();
        }
        public void Neu()
        {
            da = true;
            leben = art == Dingart.Fass ? 14 : 30;
            lunte = -1;
            p = new Vector3(platz.x, hoch, platz.z);
            q = Quaternion.AngleAxis(platz.yaw, Vector3.up);
            v = w = default;
        }

        public void Schritt(Feld F, float dt)
        {
            if (lunte > 0) lunte -= dt;
            if (v.sqrMagnitude < .003f && w.sqrMagnitude < .01f && p.y < F.Hoch(p.x, p.z) + hoch + .02f) { v = w = default; return; }
            v.y -= Fahrwerk.G * dt;
            p += v * dt;
            // Wie viel vom Ding steht unter der Mitte: stehend hoch, liegend halb
            float steht = Mathf.Abs((q * Vector3.up).y), unten = Mathf.Lerp(halb, hoch, steht);
            float h = F.Hoch(p.x, p.z, p.y + .5f, out var n) + unten;
            if (p.y < h)
            {
                p.y = h;
                float vn = Vector3.Dot(v, n);
                if (vn < 0) v -= n * (vn * (vn < -2 ? 1.35f : 1));
                bool liegt = steht < .6f;
                float bremse = Mathf.Clamp01((art == Dingart.Fass && liegt ? .5f : 3.2f) * dt);
                v = new Vector3(v.x * (1 - bremse), v.y, v.z * (1 - bremse));
                w *= 1 - Mathf.Clamp01(4 * dt);
                // Liegend rollt es mit, stehend richtet es sich aus
                if (art == Dingart.Fass && liegt) w = Vector3.Lerp(w, new Vector3(v.z, 0, -v.x) * (1 / halb), .2f);
            }
            float r = Mathf.Sqrt(p.x * p.x + p.z * p.z), R = F.A.halbmesser - halb;
            if (r > R)
            {
                var nach = new Vector3(-p.x / r, 0, -p.z / r);
                p += nach * (r - R);
                float vn = Vector3.Dot(v, nach);
                if (vn < 0) v -= nach * (vn * 1.4f);
            }
            foreach (var f in F.A.felsen)
            {
                float dx = p.x - f.x, dz = p.z - f.z, ab = Mathf.Sqrt(dx * dx + dz * dz), soll = f.r + halb;
                if (ab >= soll || ab < .01f || p.y > f.hoehe + hoch) continue;
                var nach = new Vector3(dx / ab, 0, dz / ab);
                p += nach * (soll - ab);
                float vn = Vector3.Dot(v, nach);
                if (vn < 0) v -= nach * (vn * 1.4f);
            }
            float t = w.magnitude;
            if (t > .01f) q = (Quaternion.AngleAxis(t * dt * Mathf.Rad2Deg, w / t) * q).normalized;
        }
    }
}
