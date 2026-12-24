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
            gerechnet = false;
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
            if (gerechnet)
                return;
            gerechnet = true;
            Task.Run(() => // Reihenfolge = Wichtigkeit
            {
                void Lege(string n, float[] x) => fertig.Enqueue((n, x));
                int s = 1;
                string[] arten = { "gewehr", "pistole", "mp", "schrot", "mg", "dmr", "sniper", "rakete" };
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
        }

        /// ort null = am eigenen Ohr. ab = Verzögerung in Sekunden
        public void Spiele(string name, Vector3? ort, float pegel, float ab = 0, float hoehe = 1, bool vorn = false)
        {
            if (!klaenge.TryGetValue(name, out var l) || pegel * laut < .004f)
                return;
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
            if (eigen)
            {
                Spiele(leise ? art + ":leise" : art, null, leise ? .42f : v * .9f, 0, 1, true);
                return;
            }
            var o = Lage.spieler;
            float weg = o != null ? Vector3.Distance(o.Auge, ort) : 10,
                fern = Mathf.Clamp01((weg - 35) / 45); // ab 35 m mischt sich die ferne Schicht mit Laufzeit des Schalls dazu
            if (fern < 1)
                Spiele(leise ? art + ":leise" : art, ort, (leise ? .3f : v) * (1 - .6f * fern));
            if (fern > 0 && !leise)
                Spiele(art + ":fern", ort, v * fern, Mathf.Min(.35f, weg / 343));
        }
    }
}
