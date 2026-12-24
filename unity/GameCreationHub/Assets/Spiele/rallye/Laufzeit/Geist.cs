using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Rallye
{
    /// Fahrt aufzeichnen und wieder abspielen: alle 0,1 s Ort, Haltung, Lenkung, Tempo und Streckenmeter. Etwa 60 kB je Prüfung
    public class Geist
    {
        const float TAKT = .1f; const int FELDER = 10, KENNUNG = 0x52414C32; readonly List<float> d = new(); Stand bild = Stand.Neu();
        public int Bilder => d.Count / FELDER; public bool Da => Bilder > 10; public float Zeit;
        public void Leer() => d.Clear();

        public void Merke(float zeit, float s, in Stand l)
        {
            if (zeit < Bilder * TAKT) return; var q = l.haltung;
            d.Add(l.ort.x); d.Add(l.ort.y); d.Add(l.ort.z); d.Add(q.x); d.Add(q.y); d.Add(q.z); d.Add(q.w); d.Add(l.lenk); d.Add(l.tempo); d.Add(s);
        }
        /// Lage zur Uhrzeit t; false, wenn der Geist schon im Ziel ist
        public bool Bei(float t, out Stand o)
        {
            o = bild; float f = t / TAKT; int i = (int)f, n = Bilder; if (i < 0 || i + 1 >= n) return false; float u = f - i; int a = i * FELDER, b = a + FELDER; float M(int k) => d[a + k] + (d[b + k] - d[a + k]) * u;
            var p = new Vector3(d[a], d[a + 1], d[a + 2]); var z = new Vector3(d[b], d[b + 1], d[b + 2]); o.ort = (z - p).sqrMagnitude > 100 ? p : Vector3.Lerp(p, z, u); // Sprung = Geist wurde zurückgesetzt
            o.haltung = Quaternion.Slerp(new Quaternion(d[a + 3], d[a + 4], d[a + 5], d[a + 6]), new Quaternion(d[b + 3], d[b + 4], d[b + 5], d[b + 6]), u); o.lenk = M(7); o.tempo = M(8); float rollt = t * o.tempo / Masse.RAD * Mathf.Rad2Deg; for (int k = 0; k < 4; k++) o.raddreh[k] = Mathf.Repeat(rollt, 360); bild = o; return true;
        }
        /// Wann war der Geist an diesem Streckenmeter? −1 = nie
        public float ZeitBei(float s)
        {
            int lo = 0, hi = Bilder - 1; if (hi < 1 || d[hi * FELDER + 9] < s) return -1; while (hi - lo > 1) { int m = (lo + hi) / 2; if (d[m * FELDER + 9] < s) lo = m; else hi = m; }
            float a = d[lo * FELDER + 9], b = d[hi * FELDER + 9]; return (lo + (b > a ? Mathf.Clamp01((s - a) / (b - a)) : 0)) * TAKT;
        }

        public void Sichere(string pfad, float zeit)
        {
            Zeit = zeit; try { using var w = new BinaryWriter(File.Create(pfad)); w.Write(KENNUNG); w.Write(zeit); w.Write(d.Count); foreach (var x in d) w.Write(x); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Geist nicht gespeichert: " + e.Message); }
        }
        public static Geist Lade(string pfad, float laenge)
        {
            var g = new Geist(); try
            {
                if (!File.Exists(pfad)) return g; using var r = new BinaryReader(File.OpenRead(pfad)); if (r.ReadInt32() != KENNUNG) return g; g.Zeit = r.ReadSingle(); int n = r.ReadInt32(); if (n < 0 || n > 200000 || n % FELDER != 0) return g; for (int i = 0; i < n; i++) g.d.Add(r.ReadSingle());
                if (g.Da && g.d[(g.Bilder - 1) * FELDER + 9] > laenge) g.d.Clear();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { g.d.Clear(); } return g;
        }
        public Geist Kopie() { var g = new Geist { Zeit = Zeit }; g.d.AddRange(d); return g; }
    }
}
