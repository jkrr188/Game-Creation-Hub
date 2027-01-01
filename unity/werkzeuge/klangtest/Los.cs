using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Basis.Ton;
using Kampf;

/// Hörprobe ohne Unity. `dotnet run -c Release [Filter] [-o Ordner]` schreibt WAV und werte.tsv, danach malt `bilder.py Ordner` Wellenform und Spektrogramm
public static partial class Los
{
    const int R = Messung.RATE;
    sealed class Probe
    {
        public string gruppe, name;
        public float[] x;
        public int kan;
        public bool schleife, dauernd;
        public float pegel = 1; // Lautstärke, mit der das Spiel ihn abspielt (nah am Ohr)
        public double zuend, rechen; // erwartete Zündfrequenz, Millisekunden je Sekunde Klang
        public long speicher;
        public double von = -99, bis = 99; // erlaubte Lautheit im Spiel (LUFS am Ohr)
    }
    static readonly List<Probe> alle = new();
    static string filter = "";

    static void Clip(string g, string n, int kan, float pegel, Func<float[]> bau, bool schleife = false)
    {
        if (filter != "" && !(g + " " + n).Contains(filter)) return;
        var u = Stopwatch.StartNew();
        var x = bau();
        alle.Add(new Probe { gruppe = g, name = n, x = x, kan = kan, pegel = pegel, schleife = schleife, rechen = u.Elapsed.TotalMilliseconds / (x.Length / kan / (double)R) });
    }
    delegate void Zwei(out float l, out float r);
    /// Laufender Klang: Das Spiel stellt 60-mal je Sekunde, der Ton-Faden rechnet dazwischen. Die ersten 0,5 s (Einschwingen) fallen weg
    static void Lauf(string g, string n, float sek, Action<float> stelle, Zwei naechster, double zuend = 0, float vor = .5f)
    {
        if (filter != "" && !(g + " " + n).Contains(filter)) return;
        int v = (int)(vor * R), m = (int)(sek * R);
        var x = new float[m * 2];
        for (int i = 0; i < v; i++) { if (i % 800 == 0) stelle(0); naechster(out _, out _); }
        var u = Stopwatch.StartNew();
        long speicher = 0;
        for (int i = 0; i < m; i++)
        {
            if (i % 800 == 0) stelle(i / (float)R);
            if (i % 512 == 0) // nur das Rechnen zählt, nicht das Anmelden durch das Spiel
            {
                long vorher = GC.GetAllocatedBytesForCurrentThread();
                naechster(out x[i * 2], out x[i * 2 + 1]);
                speicher += GC.GetAllocatedBytesForCurrentThread() - vorher;
            }
            else naechster(out x[i * 2], out x[i * 2 + 1]);
        }
        alle.Add(new Probe { gruppe = g, name = n, x = x, kan = 2, dauernd = true, zuend = zuend, rechen = u.Elapsed.TotalMilliseconds / sek, speicher = speicher });
    }

    public static int Main(string[] arg)
    {
        System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        string ziel = "/tmp/klangtest";
        for (int i = 0; i < arg.Length; i++) if (arg[i] == "-o") ziel = arg[++i]; else filter = arg[i];
        Directory.CreateDirectory(ziel);
        Waffen();
        Koerper();
        Menschen();
        Insel();
        Rallye();
        DerbyKlang();
        Raeder();
        Stern();
        Combo();
        Alles();
        return Bericht(ziel) + (zuLaut ? 1 : 0);
    }

    static void Waffen()
    {
        const string G = "schuss";
        foreach (var a in new[] { "gewehr", "pistole", "mp", "schrot", "mg", "dmr", "sniper", "rakete" })
        {
            Clip(G, a, 2, SchussKlang.Laut(a) * .9f, () => new SchussKlang(3).Schuss(a));
            Clip(G, a + "_fern", 2, SchussKlang.Laut(a), () => new SchussKlang(4).Fern(a));
        }
        foreach (var a in new[] { "gewehr", "pistole", "mp", "sniper" }) Clip(G, a + "_leise", 2, .42f, () => new SchussKlang(5).Schuss(a, true));
        Clip(G, "explosion", 2, 1, () => new SchussKlang(6).Explosion());
        // Feuerstoß, wie ihn das Spiel mischt: drei Fassungen im Wechsel, Tonhöhe ±3,5 %
        Clip(G, "gewehr_dauerfeuer", 2, 1, () => Feuerstoss("gewehr", 10, .092f));
        Clip(G, "gewehr_dauerfeuer_endstufe", 2, 1, () => Endstufe(Feuerstoss("gewehr", 10, .092f)));
        Clip(G, "mp_dauerfeuer", 2, 1, () => Feuerstoss("mp", 12, .070f));
        foreach (var k in new[] { "griff", "raus", "rein", "spannen", "patrone", "pumpe", "kammer", "leer", "wechsel", "huelse", "magazin", "deckelauf", "deckelzu", "einschub", "wurf", "prall", "pfeif", "abpraller", "treffer", "kopf", "tot", "messer" })
            Clip("nachladen", k, 2, k is "huelse" ? .16f : k is "pfeif" ? .9f : k is "abpraller" ? .35f : .5f, () => new SchussKlang(7).Klein(k));
        foreach (var k in new[] { "putz", "ziegel", "asphalt", "metall", "holz", "glas", "erde", "mensch" }) Clip("einschlag", k, 2, .6f, () => new SchussKlang(8).Einschlag(k));
    }
    static float[] Feuerstoss(string art, int zahl, float takt)
    {
        var clips = Enumerable.Range(0, 3).Select(i => new SchussKlang(20 + i).Schuss(art)).ToArray();
        var x = new float[(int)((zahl * takt + 1.4f) * R) * 2];
        var z = new Random(1);
        for (int s = 0; s < zahl; s++)
        {
            var c = clips[z.Next(3)];
            double hoch = .965 + .07 * z.NextDouble(), p = 0;
            for (int i = (int)(s * takt * R); i < x.Length / 2 && p < c.Length / 2 - 2; i++, p += hoch)
            {
                int a = (int)p;
                float t = (float)(p - a), v = SchussKlang.Laut(art) * .9f;
                for (int k = 0; k < 2; k++) x[i * 2 + k] += (c[a * 2 + k] * (1 - t) + c[a * 2 + 2 + k] * t) * v;
            }
        }
        return x;
    }

    static void Koerper()
    {
        foreach (KlangBau.Boden b in Enum.GetValues(typeof(KlangBau.Boden)))
        {
            Clip("schritt", b.ToString().ToLower(), 1, .34f, () => KlangBau.Tritt(b, 1, R));
            Clip("schritt", b.ToString().ToLower() + "_gehen", 1, .34f, () => Gehen(b));
        }
        Clip("koerper", "landung", 1, .55f, () => KlangBau.Landung(R));
        Clip("koerper", "absprung", 1, .3f, () => KlangBau.Stoff(.22f, R, 3));
        Clip("koerper", "rutschen", 1, .5f, () => KlangBau.Stoff(.75f, R, 4));
        Clip("koerper", "getroffen", 1, .75f, () => KlangBau.Koerpertreffer(0, R));
        Clip("koerper", "herz", 1, .8f, () => KlangBau.Herz(R));
        Clip("stimme", "funk", 1, .5f, () => KlangBau.Funk(10, 99, R));
        Clip("stimme", "zuruf", 1, 1, () => KlangBau.Zuruf(4, 55, R));
        Clip("umgebung", "stadtwind", 2, .22f, () => KlangBau.Wind(14, R), true);
        Clip("umgebung", "feuer", 1, .55f, () => KlangBau.Feuer(7, R), true);
        Clip("umgebung", "ferne_schuesse", 1, .55f, () => KlangBau.FerneSchuesse(5, 760, 62, R));
        Clip("umgebung", "ferne_explosion", 1, .9f, () => KlangBau.FerneExplosion(80, R));
    }
    static float[] Gehen(KlangBau.Boden b)
    {
        var x = new float[(int)(4.2f * R)];
        var z = new Random(3);
        for (int s = 0; s < 8; s++)
        {
            var c = KlangBau.Tritt(b, z.Next(5), R);
            for (int i = 0, a = (int)((.05f + s * .5f) * R); i < c.Length && a + i < x.Length; i++) x[a + i] += c[i];
        }
        return x;
    }

    static void Insel()
    {
        const string G = "nachtflut";
        Clip(G, "meer", 2, .24f, () => Nachtflut.Stimmen.Meer(23, R), true);
        Clip(G, "brecher", 1, .5f, () => KuestenKlang.Brecher(1, R));
        Clip(G, "boe", 1, .2f, () => KuestenKlang.Boe(1, R));
        Clip(G, "mastbrummen", 1, .32f, () => KuestenKlang.Mastbrummen(R), true);
        Clip(G, "druck", 1, .34f, () => Nachtflut.Stimmen.Druck(R), true);
        Clip(G, "stoehnen", 1, .55f, () => Nachtflut.Stimmen.Stoehnen(1, R));
        Clip(G, "greifen", 1, .9f, () => Nachtflut.Stimmen.Greifen(1, R));
        Clip(G, "schrei", 1, 1, () => Nachtflut.Stimmen.Schrei(1, R));
        Clip(G, "tod", 1, .7f, () => Nachtflut.Stimmen.Tod(1, R));
        Clip(G, "horde", 1, .95f, () => Nachtflut.Stimmen.Horde(4, R));
        Clip(G, "entladung", 1, 1, () => Nachtflut.Stimmen.Entladung(R));
        Clip(G, "lampe", 1, .35f, () => Nachtflut.Stimmen.Klick(R));
    }

    static void Rallye()
    {
        void W(string n, float sek, Action<global::Rallye.WagenMischung, float> s, double zuend = 0)
        {
            var w = new global::Rallye.WagenMischung(R);
            Lauf("rallye", n, sek, t => s(w, t), w.Naechster, zuend);
        }
        W("leerlauf", 3, (w, t) => { w.Drehzahl = 950; }, 950 / 120.0 * 5);
        W("vollgas_6000", 3, (w, t) => { w.Drehzahl = 6000; w.Gas = 1; w.Tempo = 30; w.Lader = 1; }, 6000 / 120.0 * 5);
        W("cockpit_6000", 3, (w, t) => { w.Drehzahl = 6000; w.Gas = 1; w.Tempo = 30; w.Lader = 1; w.Innen = 1; }, 250);
        W("hochdrehen", 5, (w, t) => // zwei Gänge hoch, dann Gas weg: Abblasen und Knallen
        {
            float g = t < 1.9f ? t / 1.9f : t < 3.6f ? (t - 1.9f) / 1.7f : 1 - (t - 3.6f) / 1.4f;
            w.Schaltet = t > 1.9f && t < 2.02f;
            w.Drehzahl = t < 3.6f ? (t < 1.9f ? 2500 + 5000 * g : 5000 + 2500 * g) : 2500 + 5000 * Math.Max(0, g);
            w.Gas = t < 3.6f ? 1 : 0;
            w.Lader = t < 3.6f ? Math.Min(1, t) : Math.Max(0, 1 - (t - 3.6f) * 5);
            w.Tempo = 12 + Math.Min(t, 3.6f) * 6;
        });
        W("rutsch_asphalt", 3, (w, t) => { w.Belag = 1; w.Drehzahl = 4500; w.Gas = .4f; w.Tempo = 22; w.Schlupf = t < 2.3f ? .7f : 0; });
        W("rutsch_schotter", 3, (w, t) => { w.Drehzahl = 4500; w.Gas = .4f; w.Tempo = 22; w.Schlupf = .7f; });
        bool dran = false;
        W("landung", 2, (w, t) => { w.Drehzahl = 5200; w.Gas = .6f; w.Tempo = 28; w.Boden = t > .5f; if (t > .5f && !dran) { dran = true; w.Aufprall(9); } });
    }

    static void DerbyKlang()
    {
        void V(string n, float sek, Action<Derby.V8Klang, float> s, double zuend = 0)
        {
            var w = new Derby.V8Klang(R);
            Lauf("derby", n, sek, t => { w.Laut = .62f; s(w, t); }, w.Naechster, zuend);
        }
        V("leerlauf", 3, (w, t) => { w.Drehzahl = 900; }, 900 / 120.0 * 8);
        V("vollgas_4800", 3, (w, t) => { w.Drehzahl = 4800; w.Gas = 1; w.Tempo = 22; }, 4800 / 120.0 * 8);
        V("cockpit_4800", 3, (w, t) => { w.Drehzahl = 4800; w.Gas = 1; w.Tempo = 22; w.Innen = 1; }, 320);
        V("hochdrehen", 5, (w, t) => { w.Gas = t < 3.4f ? 1 : 0; w.Drehzahl = t < 3.4f ? 1200 + t % 1.7f / 1.7f * 4600 : 5800 - (t - 3.4f) * 2800; w.Tempo = t * 6; });
        V("nitro_rutsch", 3, (w, t) => { w.Drehzahl = 5600; w.Gas = 1; w.Nitro = 1; w.Tempo = 26; w.Schlupf = .6f; });
        MitGegner();
        var b = new Derby.BlechKlang(5);
        Clip("derby", "krach", 1, .9f, () => b.Krach(.95f));
        Clip("derby", "stoss", 1, .7f, () => b.Krach(.4f));
        Clip("derby", "schepper", 1, .5f, () => b.Scheppern());
        Clip("derby", "holz", 1, .8f, () => b.Holz());
        Clip("derby", "horn", 1, 1, () => b.Horn());
        Clip("derby", "geschenk", 1, .8f, () => b.Geschenk());
        Clip("derby", "gong", 1, .8f, () => b.Gong());
        Clip("derby", "mg", 2, .5f, () => new SchussKlang(20).Schuss("mg", false, .35f));
        Clip("derby", "knall", 2, .95f, () => new SchussKlang(50).Explosion());
        Clip("derby", "einschlag", 2, .5f, () => new SchussKlang(60).Einschlag("metall"));
    }
    static void MitGegner()
    {
        var m = new Derby.V8Klang(R, 20, true);
        Lauf("derby", "gegnermotor", 3, t => { m.Drehzahl = 1350 + t % 1.5f / 1.5f * 3300 + 500; m.Gas = 1; }, (out float l, out float r) => { m.Naechster(out l, out r); l = r = (l + r) * .5f * .55f; });
    }

    static void Raeder()
    {
        void F(string n, float sek, Action<Falllinie.RadKlang, float> s)
        {
            var w = new Falllinie.RadKlang(R);
            Lauf("mtb", n, sek, t => s(w, t), w.Naechster);
        }
        F("rollen_30", 3, (w, t) => { w.Tempo = 8.3f; w.Rau = .2f; });
        F("wurzeln_50", 3, (w, t) => { w.Tempo = 14; w.Rau = .8f; });
        F("bremsen", 3, (w, t) => { w.Tempo = 12 - t * 2.5f; w.Bremse = 1; w.Schlupf = .4f; });
        bool f1 = false, f2 = false;
        F("sprung", 3, (w, t) => { w.Tempo = 14; w.Rau = .3f; w.Boden = t < .6f || t > 1.7f; if (t > 1.7f && !f1) { f1 = true; w.Aufprall(8); } });
        F("sturz", 3, (w, t) => { w.Tempo = t < .4f ? 12 : 1; w.Boden = t < .4f; if (t > .4f && !f2) { f2 = true; w.Sturz(); w.Aufprall(9); } });
        bool f3 = false;
        F("glocke", 1.5f, (w, t) => { w.Tempo = 0; if (t > .1f && !f3) { f3 = true; w.Glocke(988, .5f); } });

        void M(string n, float sek, Action<MotorradMischung, float> s)
        {
            var w = new MotorradMischung(R);
            Lauf("motocross", n, sek, t => s(w, t), w.Naechster);
        }
        M("leerlauf", 3, (w, t) => { w.Drehzahl = .19f; });
        M("vollgas", 3, (w, t) => { w.Drehzahl = .8f; w.Gas = 1; w.Tempo = 20; });
        bool g1 = false;
        M("sprung", 4, (w, t) => { w.Drehzahl = .75f; w.Gas = 1; w.Tempo = 20; w.Boden = t < .8f || t > 2.4f; w.Whip = t > 1 && t < 2 ? .8f : 0; if (t > 2.4f && !g1) { g1 = true; w.Aufprall(9); } });

        M("matsch_wald", 4, (w, t) => { w.Drehzahl = .55f + .2f * MathF.Sin(t * 2); w.Gas = t % 1.4f < .9f ? .8f : 0; w.Tempo = 11; w.Schlupf = .4f; w.Nass = 1; w.Wald = 1; w.Rau = .5f; w.Federn = .5f; });
        M("wellen", 4, (w, t) => { w.Drehzahl = .7f; w.Gas = 1; w.Tempo = 18; w.Rau = .9f; w.Federn = MathF.Abs(MathF.Sin(t * 18)); });
        M("hinter_gegner", 3, (w, t) => { w.Drehzahl = .6f; w.Gas = .7f; w.Tempo = 16; w.Hagel = t < 2 ? 1 : 0; });
        bool g2 = false;
        M("alles_zugleich", 4, (w, t) => { w.Drehzahl = .95f; w.Gas = 1; w.Tempo = 30; w.Schlupf = 1; w.Rau = w.Federn = w.Hagel = w.Nass = w.Wald = 1; if (t > 1 && !g2) { g2 = true; w.Aufprall(14); w.Ritsch(); } });
        M("gas_weg", 4, (w, t) => { bool auf = t % 2 < 1.1f; w.Drehzahl = auf ? .85f : .6f; w.Gas = auf ? 1 : 0; w.Tempo = 16; });

        Bikes();
        Sprungboegen();
        Momente();
        foreach (WerkstattKlang.Art a in Enum.GetValues(typeof(WerkstattKlang.Art))) Clip("griff", a.ToString().ToLower(), 1, .9f, () => WerkstattKlang.Baue(a, R));

        void N(string n, float sek, Action<NaturKlang, float> s)
        {
            var w = new NaturKlang(R);
            Lauf("umgebung", n, sek, t => s(w, t), w.Naechster, 0, 3);
        }
        N("wald", 8, (w, t) => { w.Wald = 1; });
        N("publikum", 5, (w, t) => { w.Wald = .2f; w.Publikum = 1; });
        bool j = false;
        N("jubel", 5, (w, t) => { w.Wald = .2f; w.Publikum = 1; if (t > .5f && !j) { j = true; w.Jubel(1); } });
    }

    /// Die fünf Bikes aus Bikes.cs, jedes in denselben Lagen. `vergleich.py Ordner` prüft danach, ob man sie auseinanderhält
    static readonly (string name, float cm3, bool zwei, bool strom)[] BIKES = { ("wespe", 125, true, false), ("luchs", 250, false, false), ("donner", 450, false, false), ("furie", 500, true, false), ("volt", 0, false, true) };
    static void Bikes()
    {
        foreach (var (name, cm3, zwei, strom) in BIKES)
        {
            void B(string n, float sek, Action<MotorradMischung, float> s, float auspuff = 0, float vor = .5f)
            {
                var w = new MotorradMischung(R, cm3, 7, zwei, strom) { Auspuff = auspuff };
                Lauf("bike", name + "_" + n, sek, t => s(w, t), w.Naechster, 0, vor);
            }
            B("leer", 3, (w, t) => { w.Drehzahl = .19f; });
            B("mitte", 3, (w, t) => { w.Drehzahl = .5f; w.Gas = .5f; w.Tempo = 10; });
            B("voll", 3, (w, t) => { w.Drehzahl = .85f; w.Gas = 1; w.Tempo = 20; });
            B("schub", 3, (w, t) => { w.Drehzahl = .75f - .1f * t; w.Gas = 0; w.Tempo = 18 - 2 * t; }); // Gas zu, Motorbremse
            B("begrenzer", 3, (w, t) => { w.Drehzahl = 1; w.Gas = 1; w.Tempo = 32; });
            B("luft", 3, (w, t) => { w.Drehzahl = .75f; w.Gas = t < 1.2f ? 0 : t < 1.7f ? 1 : 0; w.Tempo = 18; w.Boden = false; }); // ohne Gas, Gasstoß, ohne Gas
            // Durch drei Gänge, Gas zu, Sprung mit Gasstoß
            B("fahrt", 10, (w, t) =>
            {
                float g = t < 1 ? 0 : t < 2.4f ? (t - 1) / 1.4f : t < 4.2f ? (t - 2.4f) / 1.8f : t < 6 ? (t - 4.2f) / 1.8f : 1 - (t - 6) / 2.4f;
                w.Schaltet = !strom && (t > 2.4f && t < 2.5f || t > 4.2f && t < 4.3f);
                w.Drehzahl = t < 1 ? .19f : strom ? Math.Clamp((t < 6 ? (t - 1) / 5 : 1 - (t - 6) / 3), .19f, 1) : t < 2.4f ? .25f + .7f * g : t < 6 ? .62f + .33f * g : .3f + .65f * Math.Max(0, g);
                w.Gas = t > 1 && t < 6 || t > 8.5f && t < 9 ? 1 : 0;
                w.Tempo = Math.Clamp((t - 1) * 5, 0, 24);
                w.Boden = t < 8 || t > 9.6f;
            });
            // Werkstatt: anlassen, dann zwei Gasstöße (wie MotocrossBikes.ZeigeGarage)
            bool an = false; float dreh = .19f;
            B("werkstatt", 3, (w, t) =>
            {
                if (!an) { an = true; w.Anlassen(); }
                float z = t + .1f - w.AnlassZeit; bool auf = z is > .35f and < .62f or > 1.05f and < 1.5f;
                dreh += ((auf ? .95f : .19f) - dreh) * (1 - MathF.Exp(-(auf ? 7 : 4) / 60f)); w.Drehzahl = dreh; w.Gas = auf ? 1 : 0; w.Laut = .42f * Math.Clamp(3.4f - z, 0, 1);
            }, 0, 0);
            // Im Helm: rollen, langer Sprung, Landung. Ohne Atem und mit
            foreach (float puste in new[] { 0, .7f })
            {
                bool da = false;
                B("helm_" + (puste > 0 ? "atem" : "ohne"), 9, (w, t) =>
                {
                    w.Innen = 1; w.Atem = puste; w.Tempo = 14; w.Drehzahl = .45f; w.Gas = t < 2 ? .5f : 0; w.Boden = t < 5 || t > 6.8f;
                    if (t > 6.8f && !da) { da = true; w.Aufprall(8); }
                });
            }
            if (strom) continue;
            foreach (var (art, wie) in new[] { ("titan", 1f), ("leise", -1f) })
            {
                B("voll_" + art, 3, (w, t) => { w.Drehzahl = .85f; w.Gas = 1; w.Tempo = 20; }, wie);
                B("schub_" + art, 3, (w, t) => { w.Drehzahl = .75f - .1f * t; w.Gas = 0; w.Tempo = 18 - 2 * t; }, wie);
            }
        }
    }

    /// Was rund um die Schläge zu hören ist: Anlieger, knapp vorbei, Fahrtwind innen und außen
    static void Momente()
    {
        foreach (var (name, cm3, zwei, strom) in BIKES)
        {
            void S(string n, float sek, Action<MotorradMischung, float> s, float innen = 1) { var w = new MotorradMischung(R, cm3, 7, zwei, strom) { Innen = innen }; Lauf("moment", name + "_" + n, sek, t => s(w, t), w.Naechster); }
            S("anlieger", 4, (w, t) => { bool drin = t is > 1 and < 2.6f; w.Tempo = 13; w.Drehzahl = .6f + .05f * t; w.Gas = drin ? 1 : .6f; w.Walken = drin ? 1 : 0; w.Kick = t > 2.6f ? MathF.Exp(-(t - 2.6f) / .7f) : 0; });
            bool auf2 = false;
            S("gas_im_flug", 4, (w, t) => // wie ein Könner: in der Luft zu, kurz vor dem Aufsetzen wieder auf, dann schiebt es
            {
                w.Boden = t is < .8f or > 2.4f; w.Tempo = 19; w.Drehzahl = .75f; w.Gas = t is > .8f and < 2.28f ? 0 : 1;
                if (t > 2.4f && !auf2) { auf2 = true; w.Aufprall(4.5f, 1); }
                w.Kick = t > 2.4f ? MathF.Max(0, 1 - (t - 2.4f) / 1.35f) : 0;
            });
            bool da = false;
            S("knapp", 2, (w, t) => { w.Tempo = 17; w.Drehzahl = .6f; w.Gas = .5f; if (t > .8f && !da) { da = true; w.Vorbei(1, 1); } });
            foreach (var (wo, innen) in new[] { ("helm", 1f), ("aussen", 0f) })
                S("wind_" + wo, 8, (w, t) => { w.Boden = false; w.Drehzahl = .19f; w.Tempo = t * 5; }, innen); // ausgerollt in der Luft: nur der Wind, 0 bis 40 m/s
            S("gaszu", 4, (w, t) => { bool auf = t % 2 < 1.1f; w.Tempo = 16; w.Gas = auf ? 1 : 0; w.Drehzahl = auf ? .5f + .4f * (t % 2) : .9f - .45f * (t % 2 - 1.1f); }, 0);
        }
    }

    /// Ein ganzer Sprung, Gas bleibt stehen (so fährt man mit der Tastatur): Anfahrt, Schwebe, Schlag. Oben muss es still werden, sonst wirkt die Landung nicht
    const float AB = 1.8f, SCHWEBE_MINDESTENS = 12; static bool zuLaut;
    static void Sprungboegen()
    {
        if (filter == "" || "bike bogen".Contains(filter) || filter.Contains("bogen")) Console.WriteLine($"{"Sprung",-26}{"Anfahrt",9}{"Abdruck",9}{"Schwebe",9}{"Schlag",9}{"Abstand",9}   ab 200 Hz:{"Schwebe",9}{"Schlag",9}{"Abstand",9}");
        foreach (var (name, cm3, zwei, strom) in BIKES)
            foreach (var (wie, innen, luft, hart, guete) in new[] { ("aussen", 0f, 1.6f, 4.5f, 1f), ("helm", 1, 1.6f, 4.5f, 1), ("kurz", 1, .8f, 5, .8f), ("weich", 1, .8f, 3, 1), ("hart", 1, 1.6f, 12, 0) })
            {
                var w = new MotorradMischung(R, cm3, 7, zwei, strom) { Innen = innen, Atem = .5f * innen };
                bool ab = false, auf = false; float kick = 0;
                string n = $"{name}_{wie}";
                int vorher = alle.Count;
                Lauf("bogen", n, 5, t =>
                {
                    float g = t < .7f ? t / .7f : t < .8f ? .1f : Math.Min(1, (t - .8f) / 1.1f);
                    w.Boden = t < AB || t >= AB + luft; w.Gas = 1; w.Schaltet = !strom && t > .7f && t < .8f; w.Drehzahl = t < .7f ? .62f + .33f * g : t > AB + luft ? Math.Min(.95f, .72f + .1f * (t - AB - luft)) : .66f + .22f * g;
                    w.Tempo = 14 + Math.Min(t, AB) * 3; w.Rau = w.Boden ? .25f : 0; w.Federn = w.Boden ? .2f : 0;
                    if (t >= AB && !ab) { ab = true; w.Abdruck(guete); }
                    if (t >= AB + luft && !auf) { auf = true; w.Aufprall(hart, guete); kick = guete; }
                    kick *= MathF.Exp(-1 / 60f / .7f); w.Kick = kick;
                }, w.Naechster);
                if (alle.Count > vorher) Bogen(n, alle[^1].x, luft);
            }
    }
    static void Bogen(string n, float[] x, float luft)
    {
        double Pegel(double von, double bis, bool hoch)
        {
            double e = 0, tief = 0, t2 = 0; int a = (int)(von * R), b = (int)(bis * R);
            for (int i = Math.Max(0, a - R / 20); i < b; i++) { double m = (x[i * 2] + x[i * 2 + 1]) * .5; tief += (m - tief) * .0258; double h = m - tief; t2 += (h - t2) * .0258; h -= t2; if (i >= a) e += hoch ? h * h : m * m; }
            return Messung.Db(Math.Sqrt(e / (b - a)));
        }
        double Schlag(bool hoch) { double s = -99; for (double t = AB + luft; t < AB + luft + .2; t += .02) s = Math.Max(s, Pegel(t, t + .08, hoch)); return s; }
        double ruhig = Pegel(AB + luft * .5, AB + luft - .02, false), ruhigH = Pegel(AB + luft * .5, AB + luft - .02, true), schlag = Schlag(false), schlagH = Schlag(true);
        zuLaut |= schlag - ruhig < SCHWEBE_MINDESTENS;
        Console.WriteLine($"{n,-26}{Pegel(AB - .8, AB, false),9:0.0}{Pegel(AB, AB + .15, false),9:0.0}{ruhig,9:0.0}{schlag,9:0.0}{schlag - ruhig,9:0.0}             {ruhigH,9:0.0}{schlagH,9:0.0}{schlagH - ruhigH,9:0.0}{(schlag - ruhig < SCHWEBE_MINDESTENS ? "   ZU WENIG ABSTAND" : "")}");
    }

    static void Stern()
    {
        for (int s = 0; s < 4; s++)
        {
            var m = new Sternensprung.SternMischung(R) { Stueck = s, Musik = .3f, Laut = .8f };
            Lauf("stern", "musik_" + s, 20, _ => { }, m.Naechster, 0, 9);
        }
        foreach (var (was, wert, sek) in new[] { ("sprung", 0f, .8f), ("doppel", 0, .8f), ("salto", 0, .8f), ("wand", 0, .8f), ("dash", 0, .8f), ("trampolin", 0, .8f), ("landen", 12, .6f), ("stampf", 0, .8f), ("schritt", 0, .4f), ("muenze", 2, 1), ("stern", 3, 1.6f), ("checkpoint", 0, 1.4f), ("stachel", 0, .8f), ("absturz", 0, 1), ("ziel", 0, 3.4f), ("rakete", 0, 1), ("klick", 0, .5f) })
        {
            var m = new Sternensprung.SternMischung(R) { Musik = 0, Laut = .8f };
            bool da = false;
            Lauf("stern", was, sek, t => { if (t > .04f && !da) { da = true; m.Spiele(was, wert); } }, m.Naechster);
        }
    }
    static void Combo()
    {
        foreach (int s in new[] { 1, 5, 12 }) Clip("strassenrausch", "stufe_" + s, 1, .42f + .3f * (s - 1) / 11f, () => Rausch.Rauschklang.Stufe(s, R));
        Clip("strassenrausch", "heilung", 1, .45f, () => Rausch.Rauschklang.Heilung(R));
        Clip("strassenrausch", "ende", 1, .5f, () => Rausch.Rauschklang.Ende(R));
        Clip("strassenrausch", "leiter", 1, .5f, () => // alle Stufen hintereinander
        {
            var x = new float[(int)(5.2f * R)];
            for (int s = 0; s < 12; s++)
            {
                var c = Rausch.Rauschklang.Stufe(s + 1, R);
                for (int i = 0, a = (int)(s * .36f * R); i < c.Length && a + i < x.Length; i++) x[a + i] += c[i] * .6f;
            }
            return x;
        });
    }

    /// Das Schlimmste, was zusammenkommt: Motor auf Vollgas, Dauerfeuer, drei Explosionen. Danach läuft die Endstufe darüber
    static void Alles()
    {
        Clip("summe", "ohne_endstufe", 2, 1, Gewitter);
        Clip("summe", "mit_endstufe", 2, 1, () => Endstufe(Gewitter()));
    }
    static float[] Endstufe(float[] x)
    {
        var g = new Begrenzer(R);
        var puffer = new float[2048];
        Array.Resize(ref x, x.Length / 2048 * 2048);
        for (int i = 0; i + 2048 <= x.Length; i += 2048) // wie Unity: blockweise
        {
            Array.Copy(x, i, puffer, 0, 2048);
            g.Rechne(puffer, 2);
            Array.Copy(puffer, 0, x, i, 2048);
        }
        return x;
    }
    static float[] Gewitter()
    {
        var x = Feuerstoss("mg", 30, .1f);
        Array.Resize(ref x, x.Length / 2048 * 2048);
        var m = new Derby.V8Klang(R) { Drehzahl = 4800, Gas = 1, Tempo = 22, Laut = .62f };
        for (int i = 0; i < x.Length / 2; i++) { m.Naechster(out float l, out float r); x[i * 2] += l; x[i * 2 + 1] += r; }
        for (int e = 0; e < 3; e++)
        {
            var k = new SchussKlang(90 + e).Explosion();
            for (int i = 0, a = (int)((.6f + e * .7f) * R) * 2; i < k.Length && a + i < x.Length; i++) x[a + i] += k[i];
        }
        return x;
    }

    static int Bericht(string ziel)
    {
        var zeilen = new List<string> { "gruppe\tname\tkan\tdauer\tspitze_db\tlufs\tlufs_spiel\tgleich\tnaht\tknacks\tknacks_s\tvoll\tstill\tschwerpunkt\tterzen\tstaerkster\tanstieg_ms\tzuend_db\tms_je_s\tspeicher" };
        int fehler = extra;
        Console.WriteLine($"{"Klang",-32}{"s",5}{"Spitze",8}{"LUFS",7}{"Spiel",7}{"Gleich",8}{"Naht",6}{"Knack",7}{"Hz",7}{"Terz",5}{"Zünd",6}{"ms/s",7}");
        foreach (var p in alle)
        {
            Messung.Wav(Path.Combine(ziel, p.gruppe + "_" + p.name + ".wav"), p.x, p.kan);
            var m = Messung.Von(p.x, p.kan, p.schleife);
            double spiel = m.laut + Messung.Db(p.pegel), zuend = p.zuend > 0 ? m.Linie(p.zuend) : 0;
            var arg = new List<string>();
            if (m.voll > 0 && !(p.name is "ohne_endstufe" or "gewehr_dauerfeuer")) arg.Add("übersteuert " + m.voll);
            if (Math.Abs(m.gleich) > .01) arg.Add("Gleichanteil");
            if (p.schleife && m.naht > 4) arg.Add("Naht knackt");
            if (!p.schleife && !p.dauernd && p.gruppe != "summe" && m.naht > .5) arg.Add("bricht ab");
            if (spiel < p.von || spiel > p.bis) arg.Add($"soll {p.von} bis {p.bis} LUFS");
            if (p.speicher > 0) arg.Add("Speicher " + p.speicher);
            fehler += arg.Count;
            Console.WriteLine($"{p.gruppe + " " + p.name,-32}{m.dauer,5:0.0}{Messung.Db(m.spitze),8:0.0}{m.laut,7:0.0}{spiel,7:0.0}{m.gleich,8:0.000}{m.naht,6:0.0}{m.knacks,7:0.0}{m.schwerpunkt,7:0}{m.breite,5:0}{zuend,6:0}{p.rechen,7:0.00}  {string.Join(", ", arg)}");
            zeilen.Add($"{p.gruppe}\t{p.name}\t{p.kan}\t{m.dauer:0.00}\t{Messung.Db(m.spitze):0.0}\t{m.laut:0.0}\t{spiel:0.0}\t{m.gleich:0.0000}\t{m.naht:0.00}\t{m.knacks:0.0}\t{m.knacksBei / (double)R:0.000}\t{m.voll}\t{m.still:0.00}\t{m.schwerpunkt:0}\t{m.breite}\t{m.ton:0}\t{m.anstieg:0.0}\t{zuend:0}\t{p.rechen:0.00}\t{p.speicher}");
        }
        File.WriteAllLines(Path.Combine(ziel, "werte.tsv"), zeilen);
        Console.WriteLine(fehler == 0 ? "GRÜN: nichts übersteuert, keine Naht knackt" : fehler + " Auffälligkeiten");
        return 0;
    }
}
