using System;
using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>
    /// Rechnet Länge und Breite in Orte um, für jeden Zustand zwischen Globus (t = 0) und flacher Karte (t = 1).
    /// Beim Ausrollen nimmt nur die Krümmung ab. Achsen: Kamera bei -Z, Norden +Y, Osten +X, Länge <see cref="Mitte"/> schaut nach vorn. Kennt keine Szene, läuft auch neben dem Hauptfaden.
    /// </summary>
    public static class Gestalt
    {
        /// <summary>Mitte der Karte und linker Rand: Hier wird die Erde aufgeschnitten.</summary>
        public const float Mitte = 10.5f, Schnitt = -169.5f;
        const double G = Math.PI / 180, R = Mass.Radius, KleinsteKruemmung = 0.012;

        static double Kruemmung(double t) => Math.Max(KleinsteKruemmung, 1 - t);
        static double Verkleinert(double t) => 1 - 0.2 * t;
        /// <summary>Kürzt die Breitenkreise zu den Polen hin, damit Grönland und die Antarktis auf der Karte nicht riesig werden.</summary>
        static double Stauchung(double breite, double t) => 1 - 0.47 * Math.Pow(Math.Abs(breite) / 90, 2.18) * t;
        static double Drueck(double breite, double t) => breite < -60 ? breite + t * 0.5 * (-60 - breite) : breite;

        /// <summary>Länge in den Bereich der Karte bringen: von Schnitt bis Schnitt + 360.</summary>
        public static float Norm(float laenge) { while (laenge < Schnitt) laenge += 360f; while (laenge >= Schnitt + 360f) laenge -= 360f; return laenge; }

        /// <summary>Ort und Achsen (Osten, Norden, Oben) eines Punktes, hoehe über dem Meer.</summary>
        public static void Ort(float laenge, float breite, float hoehe, float t, out Vector3 ort, out Vector3 ost, out Vector3 nord, out Vector3 oben)
        {
            double c = Kruemmung(t), s = Verkleinert(t), breit = Drueck(breite, t), b = breit * G * c, l = (laenge - Mitte) * G * Stauchung(breit, t) * c;
            double r = R / c, q = r + hoehe, sb = Math.Sin(b), cb = Math.Cos(b), sl = Math.Sin(l), cl = Math.Cos(l);
            ort = new Vector3((float)(q * cb * sl * s), (float)(q * sb * s), (float)((r - q * cb * cl - R * (1 - t)) * s));
            oben = new Vector3((float)(cb * sl), (float)sb, (float)(-cb * cl));
            ost = new Vector3((float)cl, 0f, (float)sl);
            nord = new Vector3((float)(-sb * sl), (float)cb, (float)(sb * cl));
        }

        public static Vector3 Ort(float laenge, float breite, float hoehe, float t) { Ort(laenge, breite, hoehe, t, out Vector3 p, out _, out _, out _); return p; }

        /// <summary>Umkehrung: Welcher Punkt der Erde liegt an diesem Ort (im Raum der Erde)?</summary>
        public static void Umkehrung(Vector3 ort, float t, out float laenge, out float breite)
        {
            double c = Kruemmung(t), s = Verkleinert(t), zc = R / c - R * (1 - t), x = ort.x / s, y = ort.y / s, z = zc - ort.z / s, q = Math.Sqrt(x * x + y * y + z * z);
            double breit = Math.Asin(Math.Max(-1, Math.Min(1, y / q))) / c / G;
            breite = (float)(breit < -60 ? (breit + 30 * t) / (1 - 0.5 * t) : breit);
            laenge = (float)(Math.Atan2(x, z) / c / G / Stauchung(Math.Max(-90, Math.Min(90, breit)), t) + Mitte);
        }

        /// <summary>Trifft ein Strahl (im Raum der Erde) die Oberfläche? Gibt Länge und Breite.</summary>
        public static bool Treffer(Vector3 von, Vector3 richtung, float hoehe, float t, out float laenge, out float breite)
        {
            double c = Kruemmung(t), s = Verkleinert(t), r = (R / c + hoehe) * s, zc = (R / c - R * (1 - t)) * s;
            double ox = von.x, oy = von.y, oz = von.z - zc, dx = richtung.x, dy = richtung.y, dz = richtung.z, n = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            dx /= n; dy /= n; dz /= n;
            double b = ox * dx + oy * dy + oz * dz, k = ox * ox + oy * oy + oz * oz - r * r, w = b * b - k;
            laenge = breite = 0f;
            if (w < 0) return false;
            double weit = -b - Math.Sqrt(w);
            if (weit < 0) return false;
            Umkehrung(new Vector3((float)(von.x + dx * weit), (float)(von.y + dy * weit), (float)(von.z + dz * weit)), t, out laenge, out breite);
            return laenge >= Schnitt && laenge <= Schnitt + 360f && breite >= -90f && breite <= 90f;
        }

        /// <summary>Punkt auf dem kürzesten Weg über die Kugel, k von 0 bis 1.</summary>
        public static Vector2 Zwischen(Vector2 a, Vector2 b, float k)
        {
            double la = a.x * G, ba = a.y * G, lb = b.x * G, bb = b.y * G;
            double ax = Math.Cos(ba) * Math.Cos(la), ay = Math.Cos(ba) * Math.Sin(la), az = Math.Sin(ba), bx = Math.Cos(bb) * Math.Cos(lb), by = Math.Cos(bb) * Math.Sin(lb), bz = Math.Sin(bb);
            double w = Math.Acos(Math.Max(-1, Math.Min(1, ax * bx + ay * by + az * bz)));
            double p = w < 1e-6 ? 1 - k : Math.Sin((1 - k) * w) / Math.Sin(w), q = w < 1e-6 ? k : Math.Sin(k * w) / Math.Sin(w);
            double x = ax * p + bx * q, y = ay * p + by * q, z = az * p + bz * q;
            return new Vector2(Norm((float)(Math.Atan2(y, x) / G)), (float)(Math.Atan2(z, Math.Sqrt(x * x + y * y)) / G));
        }

        /// <summary>Winkel zwischen zwei Punkten in Grad.</summary>
        public static float Winkel(Vector2 a, Vector2 b)
        {
            double c = Math.Sin(a.y * G) * Math.Sin(b.y * G) + Math.Cos(a.y * G) * Math.Cos(b.y * G) * Math.Cos((a.x - b.x) * G);
            return (float)(Math.Acos(Math.Max(-1, Math.Min(1, c))) / G);
        }
    }
}
