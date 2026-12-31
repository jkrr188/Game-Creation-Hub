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
        /// Nur im Freeride-Park: jede Linie in der Farbe ihrer Schilder
        Color[] farben;
        /// Nur im Freeride-Park: die Starttore der Events
        readonly List<Vector2> tore = new();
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
            int zahl = T.frei ? T.pts.Length : T.N;
            punkte = new Vector2[zahl];
            if (T.frei)
            {
                farben = new Color[zahl];
                foreach (var l in T.linien) for (int i = l.ab; i < l.bis; i++) farben[i] = l.Farbe;
            }
            for (int i = 0; i < zahl; i++)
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
            Laenge = T.frei ? zahl * Strecke.DS : T.L;
            foreach (var f in T.teile) if (f.art == "sprung") Spruenge++;
            if (!T.frei) return;
            foreach (var e in ParkEvents.Alle)
            {
                if (ParkEvents.LinieVon(T, e) == null) continue;
                var p = T.pts[T.Index(ParkEvents.TorS(T, e))];
                tore.Add(new Vector2(p.x, p.z));
            }
        }

        /// Die geladene Strecke: sofort da
        public static StreckenBild Setze(Strecke T) => alle[T.id] = new StreckenBild(T);
        /// Rechnet alle Karten nacheinander im Hintergrund vor, sobald das Hauptmenü offen ist. Vorher begann das erst beim Anklicken: Eine Sekunde lang fehlten Plan und Länge
        public static void Vorrat()
        {
            foreach (var s in Strecken.Szenen)
            {
                if (alle.ContainsKey(s.id)) continue;
                string id = s.id;
                Task<StreckenBild> t = kette.ContinueWith(_ => new StreckenBild(new Strecke(id, id == Strecken.Park.id)));
                kette = t;
                alle[id] = new StreckenBild { rechnet = t };
            }
        }
        static Task kette = Task.CompletedTask;
        /// Beliebige Strecke: beim ersten Mal erst nach etwa einer Sekunde fertig (siehe Da)
        public static StreckenBild Hol(string id)
        {
            if (!alle.TryGetValue(id, out var b)) alle[id] = b = new StreckenBild { rechnet = Task.Run(() => new StreckenBild(new Strecke(id, id == Strecken.Park.id))) };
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
            if (Event.current.type != EventType.Repaint) return;
            if (!Da)
            {
                Zeichner.Text(r.center.x, r.center.y, "Karte lädt", 22, farbe.Mit(farbe.a * .6f), Schnitt.Normal, Rand.Mitte);
                return;
            }
            if (!linie)
            {
                linie = Male(farben == null ? 8 : 7, farben);
                saum = Male(farben == null ? 15 : 13);
            }
            Zeichen.Bild(r, saum, Color.black.Mit(.45f * farbe.a));
            Zeichen.Bild(r, linie, farbe);
            // Startlinie quer zur Fahrtrichtung
            var a = punkte[start];
            var b = punkte[(start + 4) % punkte.Length];
            var m = Punkt(r, a.x, a.y);
            float grad = Mathf.Atan2(a.y - b.y, b.x - a.x) * Mathf.Rad2Deg;
            Zeichner.Strich(m, r.width * .075f, 4, grad + 90, Zeichen.Licht(Zeichen.GELB).Mit(farbe.a));
            // Tore als Rauten: Fahrer sind rund, so verwechselt man sie nicht
            float g = Mathf.Clamp(r.width * .05f, 13, 24);
            foreach (var t in tore)
            {
                var o = Punkt(r, t.x, t.y);
                Zeichner.Form("raute-voll", new Rect(o.x - g / 2 - 3, o.y - g / 2 - 3, g + 6, g + 6), Zeichen.TINTE.Mit(farbe.a));
                Zeichner.Form("raute-voll", new Rect(o.x - g / 2, o.y - g / 2, g, g), Zeichen.Licht(Zeichen.GELB).Mit(farbe.a));
            }
        }
        public void Fahrer(Rect r, float x, float z, float gross, Color c)
        {
            if (!Da) return;
            var p = Punkt(r, x, z);
            Zeichen.Kreis(p.x, p.y, gross + 2, Zeichen.TINTE.Mit(.9f));
            Zeichen.Kreis(p.x, p.y, gross, c);
        }

        /// Dicke in Bildpunkten: um jeden Streckenpunkt ein weicher Kreis
        Texture2D Male(float dicke, Color[] bunt = null)
        {
            var a = new float[N * N];
            var ton = new Color32[N * N];
            for (int nr = 0; nr < punkte.Length; nr++)
            {
                var p = punkte[nr];
                Color32 c = bunt == null ? Color.white : bunt[nr];
                float u = (p.x - x0) / weite * N, v = (p.y - z0) / weite * N;
                int r = Mathf.CeilToInt(dicke / 2 + 1);
                for (int j = Mathf.Max(0, (int)v - r); j <= Mathf.Min(N - 1, (int)v + r); j++)
                    for (int i = Mathf.Max(0, (int)u - r); i <= Mathf.Min(N - 1, (int)u + r); i++)
                    {
                        float dx = i + .5f - u, dy = j + .5f - v;
                        float v2 = Mathf.Clamp01(dicke / 2 + .5f - Mathf.Sqrt(dx * dx + dy * dy));
                        if (v2 <= a[j * N + i]) continue;
                        a[j * N + i] = v2;
                        ton[j * N + i] = c;
                    }
            }
            var o = new Color32[N * N];
            for (int i = 0; i < o.Length; i++) o[i] = new Color32(ton[i].r, ton[i].g, ton[i].b, (byte)Mathf.RoundToInt(255 * a[i]));
            return Zeichen.Fertig(N, o);
        }
    }
}
