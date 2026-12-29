using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Rallye
{
    /// Rechnet Prüfungen ohne Bild: sauberer Bot, Vollgas-Bot und Menschen mit Tasten. Außerhalb von Unity: unity/werkzeuge/rallyetest
    public static class Fahrtest
    {
        public class Fahrt { public float zeit, mittel, ruck, drift, driftZeit, daneben, luft, ansage = 99, vmax, wechsel; public int kontakte, resets, spruenge; public bool imZiel, kaputt; public string orte = ""; }

        public static Fahrt Fahre(Strecke T, WagenWerte B, Func<Fahrwerk, Bot> wer, bool ansagen = true)
        {
            var f = new Fahrwerk(T, B); var bot = wer(f); var a = new Ansagen(T); var o = new Fahrt(); var orte = new List<string>(); var ruck = new List<float>(); f.Zurueck += w => orte.Add($"{f.prog:0} {w[0]}"); f.Kontakt += k => orte.Add($"{f.s:0}k{k:0}"); f.Landung += _ => o.spruenge++;
            var sagt = new Dictionary<Kurve, float>(); float gierAlt = 0, lenkAlt = 0; int n = 0; for (; n < 60 * 420 && !f.imZiel; n++)
            {
                var e = bot.Denk(); f.Schritt(e); a.Schritt(f.s, f.Tempo, Fahrwerk.DT); foreach (var k in a.Neu) sagt[k] = f.zeit; foreach (var k in T.Kurven) if (f.s > k.s && sagt.TryGetValue(k, out float t)) { o.ansage = Mathf.Min(o.ansage, f.zeit - t); sagt.Remove(k); }
                if (float.IsNaN(f.com.x)) { o.kaputt = true; break; } ruck.Add(Mathf.Abs(f.Gier - gierAlt) * 60); gierAlt = f.Gier; o.vmax = Mathf.Max(o.vmax, f.Tempo); if (e.lenken * lenkAlt < 0) o.wechsel++; if (e.lenken != 0) lenkAlt = e.lenken;
                float d = Mathf.Abs(f.Drift) * Mathf.Rad2Deg; if (d > 6) o.driftZeit += Fahrwerk.DT; if (d < 120) o.drift = Mathf.Max(o.drift, d); if (Mathf.Abs(f.quer) > T.pts[0].breite / 2) o.daneben += Fahrwerk.DT; if (f.luft) o.luft += Fahrwerk.DT;
            }
            o.zeit = f.Gesamtzeit; o.imZiel = f.imZiel; o.mittel = (T.Ziel - T.Start) / f.zeit; o.kontakte = f.kontakte; o.resets = f.resets; ruck.Sort(); o.ruck = ruck[(int)(ruck.Count * .99f)]; o.orte = string.Join(" ", orte); return o;
        }

        /// Einzelproben auf der Startgeraden: beschleunigen, bremsen, Handbremse ziehen und wieder abfangen
        public static string Proben(Strecke T, WagenWerte B)
        {
            var f = new Fahrwerk(T, B); float t = 0, auf = -1; while (t < 14 && auf < 0) { f.Schritt(new Steuer { gas = 1, lenken = Mathf.Clamp(-f.quer * .3f - f.Drift * 2, -1, 1) }); t += Fahrwerk.DT; if (f.Tempo > 100 / 3.6f) auf = t; }
            f.Setze(40, 80 / 3.6f); float von = f.s; t = 0; while (t < 12 && f.Tempo > .5f) { f.Schritt(new Steuer { gas = -1 }); t += Fahrwerk.DT; } float weg = f.s - von; if (t > 11.9f) weg = -1;
            f.Setze(45, 60 / 3.6f); var m = new TastenMensch(f, 200, .7f, 5); float drift = 0, ruhig = -1; t = 0; while (t < 5) { bool zieh = t < .55f; var e = m.Denk(); if (zieh) e = new Steuer { lenken = 1, gas = 0, handbremse = true, taste = true }; f.Schritt(e); t += Fahrwerk.DT; float d = Mathf.Abs(f.Drift) * 57.3f; drift = Mathf.Max(drift, d); if (d > 10) ruhig = t; }
            return FormattableString.Invariant($"  0–100 km/h {auf:0.0} s · Bremsweg aus 80 km/h {weg:0} m · Handbremse bei 60 km/h, 0,55 s mit vollem Einschlag: Heck kommt {drift:0}°, nach {ruhig:0.0} s wieder unter 10°, zurückgesetzt {f.resets}");
        }

        /// Wie antwortet der Wagen auf Tasten? Drehrate (°/s) und Driftwinkel (°) beim Drücken und Loslassen, beim Antippen, mit Gas und Handbremse
        public static string Gefuehl(Strecke T, WagenWerte B)
        {
            var o = new StringBuilder(); var c = CultureInfo.InvariantCulture; void Reihe(string name, float kmh, float dauer, Func<float, Steuer> was)
            {
                var f = new Fahrwerk(T, B) { ohneAnstoss = true }; f.Setze(45, kmh / 3.6f); for (int i = 0; i < 20; i++) f.Schritt(new Steuer { gas = .3f, taste = true });
                o.Append(string.Format(c, "    {0,-34} {1,3:0} km/h:", name, kmh)); int n = 0; for (float t = 0; t < dauer; t += Fahrwerk.DT, n++) { f.Schritt(was(t)); if (n % 9 == 8) o.Append(string.Format(c, " {0:0.0}s {1:0}/{2:0}/{3:0}", t + Fahrwerk.DT, f.Gier * 57.3f, f.Drift * 57.3f, f.Tempo * 3.6f)); } o.AppendLine();
            }
            foreach (float v in new[] { 50f, 90f })
            {
                Reihe("rechts 0,9 s, dann los", v, 1.8f, t => new Steuer { gas = 1, lenken = t < .9f ? 1 : 0, taste = true }); Reihe("antippen 0,12 s", v, .75f, t => new Steuer { gas = 1, lenken = t < .12f ? 1 : 0, taste = true });
                Reihe("rechts, dann links", v, 1.8f, t => new Steuer { gas = 1, lenken = t < .7f ? 1 : -1, taste = true }); Reihe("rechts ohne Gas", v, 1.4f, t => new Steuer { lenken = 1, taste = true }); Reihe("rechts mit Bremse", v, 1.4f, t => new Steuer { gas = -1, lenken = 1, taste = true });
                Reihe("Handbremse 0,4 s, dann Gas", v, 2.4f, t => new Steuer { gas = t < .4f ? 0 : 1, lenken = t < .8f ? 1 : 0, handbremse = t < .4f, taste = true });
            }
            return o.ToString();
        }

        public static string Lauf(WagenWerte B, int nur = -1, bool lang = false)
        {
            var o = new StringBuilder(); var c = CultureInfo.InvariantCulture; for (int v = 0; v < 3; v++)
            {
                if (nur >= 0 && nur != v) continue; var T = new Strecke(v); o.AppendLine(string.Format(c, "{0} ({1}), {2:0} m, Sollzeit {3:0} s", T.name, T.Belag, T.Ziel - T.Start, T.Sollzeit)); o.AppendLine(Proben(T, B)); o.Append(Gefuehl(T, B));
                void Zeile(string n, Fahrt r) => o.AppendLine(string.Format(c, "  {0,-22} {1} {2,6:0.0} s · {3,3:0} km/h im Mittel, {4,3:0} max · Kontakte {5}, zurückgesetzt {6}, daneben {7:0.0} s · Drift max {8:0}°, {9:0.0} s über 6° · Sprünge {10}, Luft {11:0.0} s · Ruck {12:0.0} rad/s² · Ansage ≥ {13:0.0} s vor der Kurve{14}",
                    n, r.kaputt ? "KAPUTT" : r.imZiel ? "Ziel" : "NICHT IM ZIEL", r.zeit, r.mittel * 3.6f, r.vmax * 3.6f, r.kontakte, r.resets, r.daneben, r.drift, r.driftZeit, r.spruenge, r.luft, r.ruck, r.ansage, lang || r.resets > 0 ? " [" + r.orte + "]" : ""));
                Zeile("Bot sauber", Fahre(T, B, f => new Bot(f))); Zeile("Bot am Limit", Fahre(T, B, f => new Bot(f, .98f))); Zeile("Bot nur Vollgas", Fahre(T, B, f => new Bot(f, .9f, true)));
                foreach (var (ms, eifer) in new[] { (150f, .8f), (200f, .7f), (250f, .6f), (200f, .9f) }) Zeile($"Tasten {ms:0} ms, Mut {eifer:0.0}", Fahre(T, B, f => new TastenMensch(f, ms, eifer, (uint)(ms + eifer * 100))));
            }
            return o.ToString();
        }
    }
}
