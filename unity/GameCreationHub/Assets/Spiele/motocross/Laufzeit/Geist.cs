using System;
using System.Collections.Generic;
using System.IO;

namespace Mx
{
    /// Aufzeichnung einer Fahrt: 15 Lagen je Sekunde. Das Bild dazu macht GeistFahrer
    public class Geist
    {
        const int TAKT = 4, FASSUNG = 1, BREITE = 27, LAENGSTE = 15 * 400;
        const float SCHRITT = TAKT * Fahrwerk.DT;
        readonly List<float[]> bahn = new();
        int schritte, zeiger;
        /// Fahrzeit bis ins Ziel, 0 = noch keine
        public float zeit;
        /// Womit er gefahren ist (Aufbau.AlsText), leer = unbekannt
        public string aufbau = "";
        public bool Da => zeit > 0 && bahn.Count > 20;
        public int Zahl => bahn.Count;

        public void Leeren() { bahn.Clear(); schritte = zeiger = 0; zeit = 0; aufbau = ""; }
        /// Von vorn abspielen
        public void Neustart() => zeiger = 0;

        /// Einmal je Rechenschritt, beginnend mit dem Startschuss
        public void Merke(Fahrwerk b)
        {
            if (schritte++ % TAKT != 0 || bahn.Count >= LAENGSTE) return;
            bahn.Add(new[]
            {
                b.x, b.y, b.z, b.yaw, b.neig, b.kipp, b.heben, b.gabel, b.daempfer, b.lenk, b.schlupf, b.tempo, b.gas, b.brems,
                b.gewicht, b.trick, b.seite, b.Whip, b.rueck, b.last, b.boden ? 0 : 1, b.sturz > 0 ? 1 : 0,
                b.fahrerOrt.x, b.fahrerOrt.y, b.fahrerOrt.z, b.fahrerRoll, b.prog,
            });
        }
        /// Die zwei Aufzeichnungen um den Zeitpunkt t und der Anteil dazwischen
        public (float[] a, float[] b, float t) Bei(float t)
        {
            float f = Math.Clamp(t / SCHRITT, 0, bahn.Count - 1.001f);
            int i = (int)f;
            return (bahn[i], bahn[i + 1], f - i);
        }
        /// Ist die Aufzeichnung zu diesem Zeitpunkt schon zu Ende?
        public bool Vorbei(float t) => t > zeit + .5f;

        /// Sekunden hinter (+) oder vor (−) dem Geist: Wann war er an derselben Stelle?
        public float Abstand(float prog, float t)
        {
            // Nach dem Zurücksetzen steht man weiter hinten als vorher
            while (zeiger > 0 && bahn[zeiger][BREITE - 1] > prog) zeiger--;
            while (zeiger < bahn.Count - 2 && bahn[zeiger + 1][BREITE - 1] < prog) zeiger++;
            float p0 = bahn[zeiger][BREITE - 1], p1 = bahn[zeiger + 1][BREITE - 1];
            float teil = p1 - p0 > .01f ? Math.Clamp((prog - p0) / (p1 - p0), 0, 1) : 0;
            return t - (zeiger + teil) * SCHRITT;
        }

        /// laenge = Streckenlänge: Wird die Strecke umgebaut, passt der alte Geist nicht mehr und wird beim Laden verworfen
        public void Speichere(string datei, float laenge)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(datei));
            using var w = new BinaryWriter(File.Create(datei));
            w.Write(FASSUNG);
            w.Write(BREITE);
            w.Write(laenge);
            w.Write(zeit);
            w.Write(bahn.Count);
            foreach (var l in bahn) foreach (float v in l) w.Write(v);
            w.Write(aufbau ?? ""); // steht hinten: Ältere Fassungen lesen die Datei weiter, und ältere Dateien hören hier einfach auf
        }
        /// Fehlt die Datei oder passt sie nicht, kommt ein leerer Geist zurück
        public static Geist Lade(string datei, float laenge)
        {
            var g = new Geist();
            if (!File.Exists(datei)) return g;
            try
            {
                using var r = new BinaryReader(File.OpenRead(datei));
                if (r.ReadInt32() != FASSUNG || r.ReadInt32() != BREITE || Math.Abs(r.ReadSingle() - laenge) > .5f) return g;
                float zeit = r.ReadSingle();
                int n = r.ReadInt32();
                if (n > LAENGSTE) return g;
                for (int i = 0; i < n; i++)
                {
                    var l = new float[BREITE];
                    for (int k = 0; k < BREITE; k++) l[k] = r.ReadSingle();
                    g.bahn.Add(l);
                }
                if (r.BaseStream.Position < r.BaseStream.Length) g.aufbau = r.ReadString();
                g.zeit = zeit;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) { g.Leeren(); }
            return g;
        }
    }
}
