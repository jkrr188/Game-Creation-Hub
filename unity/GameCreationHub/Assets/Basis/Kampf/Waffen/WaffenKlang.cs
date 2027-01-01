using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Basis.Ton;
using UnityEngine;

namespace Kampf
{
    /// Spielt die gerechneten Klänge aus einem festen Topf von 28 Quellen. Gerechnet wird nebenher beim Start, nie beim Schuss
    public class WaffenKlang : MonoBehaviour
    {
        const int STIMMEN = 28;
        static WaffenKlang eins;
        public static WaffenKlang Eins
        {
            get
            {
                if (!eins)
                {
                    eins = new GameObject("WaffenKlang").AddComponent<WaffenKlang>();
                }
                return eins;
            }
        }

        /// Gesamtlautstärke der Waffen (Regler)
        public static float laut = 1;

        // Ein fertiges Bündel je Klang bleibt über Szenenwechsel erhalten
        static readonly ConcurrentQueue<(string name, float[] x)> fertig = new();
        static readonly Dictionary<string, List<AudioClip>> klaenge = new();
        static bool gerechnet;
        readonly AudioSource[] quellen = new AudioSource[STIMMEN];
        readonly float[] bis = new float[STIMMEN];
        readonly bool[] wichtig = new bool[STIMMEN];

        /// Harter Schuss (Häuserkampf): trockener Knall, Antwort der Häuser, Schallweg, kein Trefferpiepen, kurzer Stoß in EgoAnsicht.
        /// Setzt WaffenwuchtSpiel, bevor die Waffen starten. Aus = alles klingt und federt wie immer
        public static bool hart;

        // ---------- Nur mit hart: eigener Schuss aus trockenem Knall und Umgebung ----------
        const int HALLE = 6;
        const float HALL_LAUT = .8f;
        /// Setzt das Spiel laufend: 1 = Raum mit Decke und Wänden · Zeit, bis die Fassaden antworten (s) · wie viele Fassaden da sind 0…1
        [System.NonSerialized] public float innen, echo = .03f, fassaden = 1;
        readonly AudioSource[] halle = new AudioSource[HALLE];
        readonly float[] hallZiel = new float[HALLE];
        int hallNr;
        float letzter = -9, salve;
        readonly struct Namen
        {
            public readonly string hart, innen, strasse;
            public Namen(string a) => (hart, innen, strasse) = (a + ":hart", a + ":innen", a + ":strasse");
        }
        static readonly Dictionary<string, Namen> namen = new();
        static Namen N(string art) => namen.TryGetValue(art, out var n) ? n : namen[art] = new Namen(art);
        static readonly string[] KLEIN =
        {
            "griff",
            "raus",
            "rein",
            "spannen",
            "patrone",
            "pumpe",
            "kammer",
            "leer",
            "wechsel",
            "huelse",
            "magazin",
            "deckelauf",
            "deckelzu",
            "einschub",
            "wurf",
            "prall",
            "pfeif",
            "abpraller",
            "treffer",
            "kopf",
            "tot",
            "messer",
        };
        static readonly string[] GRUND = { "putz", "ziegel", "asphalt", "metall", "holz", "glas", "erde", "mensch" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Neu()
        {
            klaenge.Clear();
            gerechnet = hart = false;
            while (fertig.TryDequeue(out _)) { }
        }

        void Awake()
        {
            for (int i = 0; i < STIMMEN; i++)
            {
                var o = new GameObject("Stimme " + i);
                o.transform.SetParent(transform, false);
                var q = o.AddComponent<AudioSource>();
                q.playOnAwake = false;
                q.dopplerLevel = 0;
                q.rolloffMode = AudioRolloffMode.Logarithmic;
                q.minDistance = 3;
                q.maxDistance = 220;
                q.spread = 40;
                quellen[i] = q;
            }
            if (hart)
                for (int i = 0; i < HALLE; i++)
                {
                    var o = new GameObject("Hall " + i);
                    o.transform.SetParent(transform, false);
                    var q = halle[i] = o.AddComponent<AudioSource>();
                    q.playOnAwake = false;
                    q.dopplerLevel = 0;
                    q.priority = 48;
                }
            if (gerechnet)
                return;
            gerechnet = true;
            bool mitHart = hart;
            Task.Run(() => // Reihenfolge = Wichtigkeit
            {
                void Lege(string n, float[] x) => fertig.Enqueue((n, x));
                int s = 1;
                string[] arten = { "gewehr", "pistole", "mp", "schrot", "mg", "dmr", "sniper", "rakete" };
                if (mitHart)
                {
                    int h = 1000; // eigene Saat: Die Klänge darunter bleiben, wie sie sind
                    for (int k = 0; k < 3; k++)
                        foreach (var a in arten)
                        {
                            Lege(a + ":hart", new SchussKlang(h++).Hart(a));
                            if (k == 2)
                                continue;
                            Lege(a + ":strasse", new SchussKlang(h++).Nachhall(a));
                            Lege(a + ":innen", new SchussKlang(h++).Innen(a));
                        }
                    for (int k = 0; k < 3; k++)
                    {
                        Lege("trifft:rumpf", new SchussKlang(h++).Trifft(false));
                        Lege("trifft:kopf", new SchussKlang(h++).Trifft(true));
                    }
                    Lege("ohr", new SchussKlang(h++).Ohr());
                }
                for (int k = 0; k < 3; k++)
                    foreach (var a in arten)
                    {
                        Lege(a, new SchussKlang(s++).Schuss(a));
                        if (k == 0 && a == "gewehr")
                            foreach (var n in KLEIN)
                                Lege(n, new SchussKlang(s++).Klein(n));
                    }
                foreach (var a in arten)
                {
                    Lege(a + ":fern", new SchussKlang(s++).Fern(a));
                    if (a is not ("schrot" or "mg" or "rakete"))
                        for (int k = 0; k < 2; k++)
                            Lege(a + ":leise", new SchussKlang(s++).Schuss(a, true));
                }
                for (int k = 0; k < 2; k++)
                {
                    Lege("knall", new SchussKlang(s++).Explosion());
                    foreach (var g in GRUND)
                        Lege("ein:" + g, new SchussKlang(s++).Einschlag(g));
                }
            });
        }

        void Update()
        {
            for (int k = 0; k < 2 && fertig.TryDequeue(out var f); k++)
            {
                var c = AudioClip.Create(f.name, f.x.Length / 2, 2, SchussKlang.RATE, false);
                c.SetData(f.x, 0);
                if (!klaenge.TryGetValue(f.name, out var l))
                    klaenge[f.name] = l = new();
                l.Add(c);
            }
            if (halle[0]) // Die Quelle, die als Nächste dran ist, wird vorher leise: sonst knackt der alte Nachhall beim Abschneiden
                for (int i = 0; i < HALLE; i++)
                    if (halle[i].volume != hallZiel[i])
                        halle[i].volume = Mathf.MoveTowards(halle[i].volume, hallZiel[i], Time.unscaledDeltaTime * 14);
        }

        /// Fertig gerechneter Klang, oder null, solange er noch entsteht
        public AudioClip Clip(string name) => klaenge.TryGetValue(name, out var l) ? l[0] : null;

        /// So lange braucht der Schall von dort bis ans Ohr
        static float Schallweg(Vector3 ort)
        {
            var o = Lage.spieler;
            float weg = o != null ? Vector3.Distance(o.Auge, ort) : 0;
            return weg < 5 ? 0 : Mathf.Min(1.2f, weg / 343);
        }

        /// Eigener Schuss: draußen trockener Knall und die Antwort der Häuser, drinnen hart und kurz mit dem Raum
        void Eigen(in Namen n, float v)
        {
            float t = Time.unscaledTime, seit = t - letzter;
            letzter = t;
            // Im Dauerfeuer macht das Ohr zu: Der erste Schuss ist der lauteste, sonst drückt der Begrenzer alles platt
            salve = seit < .2f ? Mathf.Lerp(1, salve, .6f) : 0;
            float dicht = salve * Mathf.Clamp01(2 - seit * 10), k = .95f * (.6f * v + .4f);
            bool drin = innen > .5f;
            Spiele(drin ? n.innen : n.hart, null, k * (1 - (drin ? .34f : .24f) * dicht), 0, 1, true);
            float h = k * HALL_LAUT * (1 - .45f * dicht) * (1 - .85f * innen) * (.45f + .55f * fassaden) * laut;
            if (h < .02f || !halle[0] || !klaenge.TryGetValue(n.strasse, out var l))
                return;
            var q = halle[hallNr];
            q.Stop();
            q.clip = l[Random.Range(0, l.Count)];
            q.pitch = Random.Range(.96f, 1.04f);
            q.volume = hallZiel[hallNr] = Mathf.Clamp01(h);
            q.PlayDelayed(echo);
            hallNr = (hallNr + 1) % HALLE;
            hallZiel[hallNr] = 0;
        }

        /// ort null = am eigenen Ohr. ab = Verzögerung in Sekunden
        public void Spiele(string name, Vector3? ort, float pegel, float ab = 0, float hoehe = 1, bool vorn = false)
        {
            if (!klaenge.TryGetValue(name, out var l) || pegel * laut < .004f)
                return;
            if (hart)
            {
                if (name is "treffer" or "kopf" or "tot") // kein Piepen als Lohn: Waffenwucht spielt den Einschlag selbst
                    return;
                if (ort.HasValue && ab == 0 && (name == "abpraller" || name.StartsWith("ein:", System.StringComparison.Ordinal)))
                    ab = Schallweg(ort.Value);
            }
            float t = Time.unscaledTime;
            int i = -1;
            for (int k = 0; k < STIMMEN && i < 0; k++)
                if (bis[k] <= t)
                    i = k;
            if (i < 0)
            {
                if (!vorn)
                    return;
                float b = 1e9f;
                for (int k = 0; k < STIMMEN; k++)
                    if ((!wichtig[k] || i < 0) && bis[k] < b)
                    {
                        b = bis[k];
                        i = k;
                    }
            }
            var q = quellen[i];
            var c = l[Random.Range(0, l.Count)];
            q.Stop();
            q.clip = c;
            q.volume = Mathf.Clamp01(pegel * laut);
            q.pitch = hoehe * Random.Range(.965f, 1.035f);
            q.spatialBlend = ort.HasValue ? 1 : 0;
            if (ort.HasValue)
                q.transform.position = ort.Value;
            q.priority = vorn ? 32 : 160;
            if (ab > 0)
                q.PlayDelayed(ab);
            else
                q.Play();
            bis[i] = t + ab + c.length / q.pitch * .92f;
            wichtig[i] = vorn;
        }

        public void Schuss(string art, bool leise, Vector3 ort, bool eigen)
        {
            if (!klaenge.ContainsKey(art))
                art = "gewehr";
            float v = SchussKlang.Laut(art);
            var n = N(art);
            if (eigen && !leise && hart && klaenge.ContainsKey(n.hart) && klaenge.ContainsKey(n.innen))
            {
                Eigen(n, v);
                return;
            }
            if (eigen)
            {
                Spiele(leise ? art + ":leise" : art, null, leise ? .42f : v * .9f, 0, 1, true);
                return;
            }
            var o = Lage.spieler;
            float weg = o != null ? Vector3.Distance(o.Auge, ort) : 10,
                fern = Mathf.Clamp01((weg - 35) / 45); // ab 35 m mischt sich die ferne Schicht mit Laufzeit des Schalls dazu
            if (fern < 1)
                Spiele(leise ? art + ":leise" : art, ort, (leise ? .3f : v) * (1 - .6f * fern), hart ? Schallweg(ort) : 0);
            if (fern > 0 && !leise)
                Spiele(art + ":fern", ort, v * fern, Mathf.Min(.35f, weg / 343));
        }
    }
}
