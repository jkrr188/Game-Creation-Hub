using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Falllinie
{
    /// Aufzeichnung der besten Fahrt: 15 Lagen je Sekunde und die Zeit an jedem Tor. Liegt als kleine Datei im Spielstand-Ordner
    public class Geist
    {
        const int TAKT = 4, FASSUNG = 1;
        struct Lage { public float x, y, z, nick, yaw, roll, lenk, tempo; public bool luft; }
        readonly List<Lage> bahn = new();
        public readonly List<float> tore = new();
        int schritte;
        public bool Da => bahn.Count > 2;

        public void Leeren() { bahn.Clear(); tore.Clear(); schritte = 0; }
        public void Merke(Fahrwerk b)
        {
            if (schritte++ % TAKT != 0) return;
            bahn.Add(new Lage { x = b.x, y = b.y, z = b.z, nick = b.neig + b.heben, yaw = b.yaw, roll = b.kipp, lenk = b.lenk, tempo = b.tempo, luft = !b.boden });
        }
        /// Lage nach t Sekunden Fahrt (ohne Strafen)
        public Stand Bei(float t)
        {
            float f = Mathf.Clamp(t / (TAKT * Fahrwerk.DT), 0, bahn.Count - 1.001f); int i = (int)f; f -= i; var a = bahn[i]; var b = bahn[i + 1]; float weg = a.tempo * t;
            static Quaternion Q(Lage l) => Quaternion.Euler(-l.nick * Mathf.Rad2Deg, l.yaw * Mathf.Rad2Deg, l.roll * Mathf.Rad2Deg);
            return new Stand
            {
                ort = Vector3.Lerp(new Vector3(a.x, a.y, a.z), new Vector3(b.x, b.y, b.z), f), haltung = Quaternion.Slerp(Q(a), Q(b), f), tempo = a.tempo, lenk = Mathf.Lerp(a.lenk, b.lenk, f),
                kipp = Mathf.Lerp(a.roll, b.roll, f), luft = a.luft, hocke = .25f, raddreh = new[] { weg / Fahrwerk.RAD, weg / Fahrwerk.RAD },
            };
        }
        /// Fahrzeit der Aufzeichnung ohne Strafen
        public float Dauer => bahn.Count * TAKT * Fahrwerk.DT;

        static string Datei(int variante) => Path.Combine(Application.persistentDataPath, $"falllinie-geist-{variante}.bin");
        public void Speichere(int variante)
        {
            try
            {
                using var w = new BinaryWriter(File.Create(Datei(variante))); w.Write(FASSUNG); w.Write(bahn.Count); w.Write(tore.Count); foreach (float t in tore) w.Write(t);
                foreach (var l in bahn) { w.Write(l.x); w.Write(l.y); w.Write(l.z); w.Write(l.nick); w.Write(l.yaw); w.Write(l.roll); w.Write(l.lenk); w.Write(l.tempo); w.Write(l.luft); }
            }
            catch (Exception e) { Debug.LogWarning("Geist nicht gespeichert: " + e.Message); }
        }
        public static Geist Lade(int variante)
        {
            var g = new Geist(); if (!File.Exists(Datei(variante))) return g;
            try
            {
                using var r = new BinaryReader(File.OpenRead(Datei(variante))); if (r.ReadInt32() != FASSUNG) return g;
                int n = r.ReadInt32(), m = r.ReadInt32(); for (int i = 0; i < m; i++) g.tore.Add(r.ReadSingle());
                float F() => r.ReadSingle(); for (int i = 0; i < n; i++) g.bahn.Add(new Lage { x = F(), y = F(), z = F(), nick = F(), yaw = F(), roll = F(), lenk = F(), tempo = F(), luft = r.ReadBoolean() });
            }
            catch (Exception e) { Debug.LogWarning("Geist nicht lesbar: " + e.Message); g.Leeren(); }
            return g;
        }
    }
}
