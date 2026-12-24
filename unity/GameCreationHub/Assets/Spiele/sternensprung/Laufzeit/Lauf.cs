using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sternensprung
{
    /// Stern oder Münze zum Einsammeln
    public sealed class Fund
    {
        public Baustein b;
        public Vector3 pos;
        public bool weg, stern;
        /// Zeit seit dem Einsammeln, fürs Bild
        public float t;
    }

    /// Ein Durchgang durch ein Level: Figur, Sterne, Münzen, Checkpoints, Gefahren, Ziel, Zeit. Ohne Unity-Objekte, läuft auch in sterntest
    public sealed class Lauf
    {
        public readonly Welt welt;
        public readonly Held held;
        public readonly HeldWerte werte;
        public readonly List<Fund> funde = new();
        public readonly List<Teil> checkpoints = new();
        public readonly Teil ziel;
        public readonly int sterneGesamt, muenzenGesamt;
        public float zeit;
        public int sterne, muenzen, stuerze, checkpoint = -1;
        public bool tot, fertig;
        public float totZeit, schutz, siegZeit;

        /// Name, Ort, Stärke. Namen: sprung doppel salto wand weit trampolin dash landen stampfStart stampf knacks quietsch
        /// stern muenze alleSterne checkpoint stachel absturz zurueck ziel
        public event Action<string, Vector3, float> Ereignis;
        void Melde(string was, Vector3 wo, float wert = 0) => Ereignis?.Invoke(was, wo, wert);

        public Lauf(Level l, HeldWerte w)
        {
            werte = w; welt = new Welt(l); held = new Held(welt, w);
            foreach (var t in welt.teile)
            {
                if (t.b.art == "stern" || t.b.art == "muenze") funde.Add(new Fund { b = t.b, pos = t.b.pos, stern = t.b.art == "stern" });
                if (t.b.art == "checkpoint") checkpoints.Add(t);
                if (t.b.art == "ziel") ziel = t;
            }
            sterneGesamt = funde.FindAll(f => f.stern).Count;
            muenzenGesamt = funde.Count - sterneGesamt;
            held.Setze(l.start + Vector3.up * .05f, l.startGier * Mathf.Deg2Rad);
            held.Gesprungen += a => Melde(a switch { Sprung.Doppel => "doppel", Sprung.Salto => "salto", Sprung.Wand => "wand", Sprung.Weit => "weit", Sprung.Trampolin => "trampolin", _ => "sprung" }, held.pos);
            held.Gelandet += (wucht, gestampft) => Melde(gestampft ? "stampf" : "landen", held.pos, wucht);
            held.Dasht += () => Melde("dash", held.pos);
            held.StampferBeginnt += () => Melde("stampfStart", held.pos);
            held.Quietscht += () => Melde("quietsch", held.pos);
            held.Knackst += t => Melde("knacks", t.pos);
        }

        public Vector3 Mitte => held.pos + Vector3.up * Held.MITTE;
        public Vector3 ZielMitte => ziel.pos + Vector3.up * 1.9f;

        public void Schritt(Eingabe e, bool zurueck = false)
        {
            const float dt = Held.DT;
            if (!fertig) zeit += dt; else siegZeit += dt;
            welt.Schritt(dt, werte.plattformTempo);
            foreach (var t in welt.teile) if (t.stauch > 0) t.stauch = Mathf.Max(0, t.stauch - dt * 4);
            foreach (var f in funde) if (f.weg) f.t += dt;
            if (tot)
            {
                totZeit += dt;
                if (totZeit > .45f) Wieder();
                return;
            }
            schutz -= dt;
            if (fertig) { held.Schritt(new Eingabe { springen = siegZeit > .3f && siegZeit < .3f + dt * 1.5f, halten = true }); return; }
            held.Schritt(e);
            if (zurueck) Stirb(null); else Pruefe(dt);
        }

        void Pruefe(float dt)
        {
            var c = Mitte;
            foreach (var f in funde)
            {
                if (f.weg) continue;
                float d = (f.pos - c).magnitude, sog = f.stern ? 2.4f : 1.9f;
                if (d > sog) continue;
                // Sog: die letzten Meter fliegt es auf Pip zu, knapp daneben zählt trotzdem
                f.pos = Vector3.Lerp(f.pos, c, 1 - Mathf.Exp(-dt * (sog - d) * (f.stern ? 9 : 12)));
                if ((f.pos - c).magnitude > (f.stern ? 1.3f : 1.1f)) continue;
                f.weg = true; f.t = 0;
                if (!f.stern) { muenzen++; Melde("muenze", f.pos, muenzen); continue; }
                sterne++; Melde("stern", f.pos, sterne);
                if (sterne == sterneGesamt) Melde("alleSterne", f.pos);
            }
            for (int i = checkpoint + 1; i < checkpoints.Count; i++)
            {
                var q = checkpoints[i].pos - held.pos;
                if (q.x * q.x + q.z * q.z > 1.7f * 1.7f || Mathf.Abs(q.y) > 2.5f) continue;
                checkpoint = i; Melde("checkpoint", checkpoints[i].pos, i + 1);
            }
            if (werte.gefahren && schutz <= 0 && welt.Gefahr(held.pos) != null) { Stirb("stachel"); return; }
            if (held.pos.y < welt.level.tief) { Stirb("absturz"); return; }
            if ((c - ZielMitte).magnitude < 1.8f)
            {
                fertig = true; siegZeit = 0; held.tempo = held.schwung = Vector3.zero;
                Melde("ziel", ZielMitte);
            }
        }

        void Stirb(string wie)
        {
            tot = true; totZeit = 0;
            if (wie != null) { stuerze++; Melde(wie, held.pos); }
        }
        void Wieder()
        {
            var l = welt.level;
            var p = checkpoint < 0 ? l.start : checkpoints[checkpoint].pos + Vector3.up * .3f;
            held.Setze(p + Vector3.up * .1f, BlickVon(checkpoint));
            tot = false; schutz = 1; held.stoss = .5f;
            Melde("zurueck", held.pos);
        }
        /// Blick zum nächsten Checkpoint, am letzten zum Portal
        float BlickVon(int i)
        {
            if (i < 0) return welt.level.startGier * Mathf.Deg2Rad;
            var d = (i + 1 < checkpoints.Count ? checkpoints[i + 1].pos : ziel.pos) - checkpoints[i].pos;
            return Mathf.Atan2(d.x, d.z);
        }
    }

    /// Spur eines Laufs, alle 0,1 s ein Punkt: x, y, z, Blick
    [Serializable]
    public sealed class Geist
    {
        public const int JE = 6;
        public float zeit;
        public List<float> d = new();
        public bool Da => d.Count > 32;
        public void Merke(Held h) { d.Add(h.pos.x); d.Add(h.pos.y); d.Add(h.pos.z); d.Add(h.gier); }
        public bool Bei(float t, out Vector3 ort, out float gier, out Vector3 tempo)
        {
            ort = tempo = default; gier = 0;
            float f = t / (JE * Held.DT); int i = Mathf.FloorToInt(f), n = d.Count / 4;
            if (i < 0 || i >= n - 1) return false;
            Vector3 P(int k) => new(d[k * 4], d[k * 4 + 1], d[k * 4 + 2]);
            var a = P(i); var b = P(i + 1);
            ort = Vector3.Lerp(a, b, f - i); tempo = (b - a) / (JE * Held.DT);
            if (tempo.magnitude > 60) tempo = Vector3.zero; // Sprung zurück zum Checkpoint
            float w = Mathf.DeltaAngle(d[i * 4 + 3] * Mathf.Rad2Deg, d[i * 4 + 7] * Mathf.Rad2Deg);
            gier = d[i * 4 + 3] + w * Mathf.Deg2Rad * (f - i);
            return true;
        }
    }

    public static class Wertung
    {
        public static readonly string[] STUFEN = { "Gemütlich", "Flink", "Blitz" };
        public static string Uhr(float t)
        {
            if (t < 0) return "–";
            int z = Mathf.FloorToInt(t * 100 + .5f), m = z / 6000; z -= m * 6000;
            return $"{m}:{z / 100:00},{z % 100:00}";
        }
        /// Portal 1000 · Zeit gegen die Sollzeit bis 1500 · je Stern 100, alle +300 · ohne Absturz 300 · Zeitziel 200 (wie im Browser)
        public static int Punkte(Lauf l, int stufe)
        {
            float soll = Soll(l.welt.level, stufe);
            int p = 1000 + Mathf.RoundToInt(1000 * Mathf.Clamp(2 - l.zeit / soll, 0, 1.5f));
            p += 100 * l.sterne + (l.sterne == l.sterneGesamt ? 300 : 0) + Mathf.Max(0, 300 - 100 * l.stuerze);
            return p + (l.zeit <= soll ? 200 : 0);
        }
        public static float Soll(Level l, int stufe) => l.soll.Length > stufe ? l.soll[stufe] : 120;
    }
}
