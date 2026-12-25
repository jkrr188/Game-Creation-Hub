using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Kampf;
using UnityEngine;

namespace Mx
{
    /// Kleine Karte einer Strecke aus ihren echten Punkten. Für Strecken, die nicht geladen sind, wird im Hintergrund gerechnet
    public class StreckenBild
    {
        const int N = 512;
        const float RAND = .06f;
        static readonly Dictionary<string, StreckenBild> alle = new();

        Task<StreckenBild> rechnet;
        Vector2[] punkte;
        float x0, z0, weite;
        int start;
        Texture2D linie, saum;
        public float Laenge { get; private set; }
        public int Spruenge { get; private set; }
        public bool Da => punkte != null;

        StreckenBild() { }
        StreckenBild(Strecke T)
        {
            float ax = 1e9f, bx = -1e9f, az = 1e9f, bz = -1e9f;
            punkte = new Vector2[T.N];
            for (int i = 0; i < T.N; i++)
            {
                var p = T.pts[i];
                punkte[i] = new Vector2(p.x, p.z);
                ax = Math.Min(ax, p.x);
                bx = Math.Max(bx, p.x);
                az = Math.Min(az, p.z);
                bz = Math.Max(bz, p.z);
            }
            weite = Math.Max(bx - ax, bz - az) * (1 + 2 * RAND);
            x0 = (ax + bx) / 2 - weite / 2;
            z0 = (az + bz) / 2 - weite / 2;
            start = T.Index(T.Start);
            Laenge = T.L;
            foreach (var f in T.teile) if (f.art == "sprung") Spruenge++;
        }

        /// Die geladene Strecke: sofort da
        public static StreckenBild Setze(Strecke T) => alle[T.id] = new StreckenBild(T);
        /// Beliebige Strecke: beim ersten Mal erst nach etwa einer Sekunde fertig (siehe Da)
        public static StreckenBild Hol(string id)
        {
            if (!alle.TryGetValue(id, out var b)) alle[id] = b = new StreckenBild { rechnet = Task.Run(() => new StreckenBild(new Strecke(id))) };
            if (b.rechnet is not { IsCompleted: true } t) return b;
            b.rechnet = null;
            if (t.Status == TaskStatus.RanToCompletion) return alle[id] = t.Result;
            Debug.LogWarning($"Karte {id}: {t.Exception?.InnerException?.Message}");
            return b;
        }

        /// Weltort → Ort im Rechteck r (Norden oben)
        public Vector2 Punkt(Rect r, float x, float z) => new(r.x + (x - x0) / weite * r.width, r.yMax - (z - z0) / weite * r.height);

        public void Zeichne(Rect r, Color farbe)
        {
            if (!Da || Event.current.type != EventType.Repaint) return;
            if (!linie)
            {
                linie = Male(5.5f);
                saum = Male(11);
            }
            Zeichen.Bild(r, saum, Color.black.Mit(.45f * farbe.a));
            Zeichen.Bild(r, linie, farbe);
            // Startlinie quer zur Fahrtrichtung
            var a = punkte[start];
            var b = punkte[(start + 4) % punkte.Length];
            var m = Punkt(r, a.x, a.y);
            float grad = Mathf.Atan2(a.y - b.y, b.x - a.x) * Mathf.Rad2Deg;
            Zeichner.Strich(m, r.width * .075f, 4, grad + 90, Zeichen.GELB.Mit(farbe.a));
        }
        public void Fahrer(Rect r, float x, float z, float gross, Color c)
        {
            if (!Da) return;
            var p = Punkt(r, x, z);
            Zeichen.Kreis(p.x, p.y, gross + 2, Zeichen.TINTE.Mit(.9f));
            Zeichen.Kreis(p.x, p.y, gross, c);
        }

        /// Dicke in Bildpunkten: um jeden Streckenpunkt ein weicher Kreis
        Texture2D Male(float dicke)
        {
            var a = new float[N * N];
            foreach (var p in punkte)
            {
                float u = (p.x - x0) / weite * N, v = (p.y - z0) / weite * N;
                int r = Mathf.CeilToInt(dicke / 2 + 1);
                for (int j = Mathf.Max(0, (int)v - r); j <= Mathf.Min(N - 1, (int)v + r); j++)
                    for (int i = Mathf.Max(0, (int)u - r); i <= Mathf.Min(N - 1, (int)u + r); i++)
                    {
                        float dx = i + .5f - u, dy = j + .5f - v;
                        a[j * N + i] = Mathf.Max(a[j * N + i], Mathf.Clamp01(dicke / 2 + .5f - Mathf.Sqrt(dx * dx + dy * dy)));
                    }
            }
            var o = new Color32[N * N];
            for (int i = 0; i < o.Length; i++) o[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * a[i]));
            return Zeichen.Fertig(N, o);
        }
    }
}
