using System.Collections.Generic;
using System.Threading.Tasks;
using Basis.Ton;
using UnityEngine;

namespace Derby
{
    /// Alle Geräusche: eigener V8, Motoren der nächsten Gegner (Gegnermotor), Schüsse, Explosionen, Blech. Kurze Klänge werden beim
    /// Start im Hintergrund gerechnet, bis dahin bleibt es dort still
    public class Derbyklang : MonoBehaviour
    {
        const int STIMMEN = 22, GEGNER = 4;
        public Motorquelle motor;
        /// 0 = Pause, 1 = Spiel
        public float laut = 1;
        public int gespielt;

        readonly Dictionary<string, List<AudioClip>> clips = new Dictionary<string, List<AudioClip>>();
        readonly AudioSource[] stimmen = new AudioSource[STIMMEN];
        readonly float[] bis = new float[STIMMEN], wichtig = new float[STIMMEN];
        readonly Motor[] motoren = new Motor[GEGNER];
        readonly Dictionary<string, float> zuletzt = new Dictionary<string, float>();
        Task<List<(string art, float[] x, int kan)>> bau;

        struct Motor
        {
            public AudioSource quelle;
            public Gegnermotor ton;
            public Wagen wagen;
        }

        void Awake()
        {
            bau = Task.Run(Rechne);
            for (int i = 0; i < STIMMEN; i++)
            {
                var a = Quelle("Stimme " + i, 7, 160);
                stimmen[i] = a;
            }
            for (int i = 0; i < GEGNER; i++)
            {
                var a = Quelle("Gegnermotor " + i, 5, 70);
                a.volume = 0;
                var t = a.gameObject.AddComponent<Gegnermotor>();
                t.saat = 20 + i * 7;
                motoren[i] = new Motor { quelle = a, ton = t };
            }
        }
        AudioSource Quelle(string n, float nah, float fern)
        {
            var o = new GameObject(n);
            o.transform.SetParent(transform, false);
            var a = o.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1;
            a.dopplerLevel = 0;
            a.minDistance = nah;
            a.maxDistance = fern;
            a.rolloffMode = AudioRolloffMode.Logarithmic;
            return a;
        }

        static List<(string, float[], int)> Rechne()
        {
            var l = new List<(string, float[], int)>();
            for (int i = 0; i < 4; i++) l.Add(("mg", new SchussKlang(20 + i).Schuss("mg", false, .35f), 2));
            for (int i = 0; i < 3; i++) l.Add(("mgfern", new SchussKlang(30 + i).Schuss("mp", false, .3f), 2));
            l.Add(("rakete", new SchussKlang(40).Schuss("rakete", false, .5f), 2));
            l.Add(("leer", new SchussKlang(41).Klein("leer"), 2));
            for (int i = 0; i < 3; i++) l.Add(("knall", new SchussKlang(50 + i).Explosion(), 2));
            for (int i = 0; i < 3; i++) l.Add(("einschlag", new SchussKlang(60 + i).Einschlag("metall"), 2));
            for (int i = 0; i < 2; i++) l.Add(("boden", new SchussKlang(70 + i).Einschlag("asphalt"), 2));
            var b = new BlechKlang(5);
            for (int i = 0; i < 3; i++) l.Add(("krach", b.Krach(.95f), 1));
            for (int i = 0; i < 4; i++) l.Add(("stoss", b.Krach(.4f), 1));
            for (int i = 0; i < 3; i++) l.Add(("schepper", b.Scheppern(), 1));
            for (int i = 0; i < 2; i++) l.Add(("holz", b.Holz(), 1));
            l.Add(("horn", b.Horn(), 1));
            l.Add(("geschenk", b.Geschenk(), 1));
            l.Add(("gong", b.Gong(), 1));
            return l;
        }
        public bool Bereit => clips.Count > 0;

        void Update()
        {
            if (bau == null || !bau.IsCompleted) return;
            var fertig = bau;
            bau = null;
            if (fertig.IsFaulted) { Debug.LogError("DERBY Klang: " + fertig.Exception); return; }
            foreach (var (art, x, kan) in fertig.Result)
            {
                var c = AudioClip.Create(art, x.Length / kan, kan, 48000, false);
                c.SetData(x, 0);
                if (!clips.TryGetValue(art, out var l)) clips[art] = l = new List<AudioClip>();
                l.Add(c);
            }
        }

        /// flach = ohne Richtung (eigener Wagen, Anzeige). pause = so lange kommt dieselbe Art nicht noch einmal
        public void Spiele(string art, Vector3 ort, float staerke, float hoehe = 1, bool flach = false, float pause = .03f)
        {
            if (staerke < .02f || laut <= 0 || !clips.TryGetValue(art, out var l)) return;
            if (zuletzt.TryGetValue(art, out float t) && Time.unscaledTime - t < pause) return;
            zuletzt[art] = Time.unscaledTime;
            // Freie Stimme, sonst die unwichtigste
            int best = 0;
            for (int i = 0; i < STIMMEN; i++)
            {
                if (Time.unscaledTime > bis[i]) { best = i; break; }
                if (wichtig[i] < wichtig[best]) best = i;
            }
            var a = stimmen[best];
            var c = l[Random.Range(0, l.Count)];
            a.Stop();
            a.clip = c;
            a.transform.position = ort;
            a.spatialBlend = flach ? 0 : .92f;
            a.volume = Mathf.Clamp01(staerke) * laut;
            a.pitch = hoehe * Random.Range(.94f, 1.06f) * Mathf.Lerp(.75f, 1, Mathf.Clamp01(Time.timeScale));
            a.Play();
            bis[best] = Time.unscaledTime + c.length / a.pitch;
            wichtig[best] = staerke;
            gespielt++;
        }

        /// Motoren der nächsten Gegner. Wer schon eine Stimme hat, behält sie, solange er zu den Nächsten gehört
        public void Motoren(List<Wagen> wagen, Vector3 ohr)
        {
            for (int i = 0; i < GEGNER; i++)
            {
                ref var m = ref motoren[i];
                if (m.wagen == null || !m.wagen.lebt || !wagen.Contains(m.wagen)) m.wagen = null;
            }
            foreach (var w in wagen)
            {
                if (w.spieler || !w.lebt) continue;
                int frei = -1, weit = -1;
                float d = (w.f.p - ohr).sqrMagnitude, fern = d + 60;
                bool hat = false;
                for (int i = 0; i < GEGNER; i++)
                {
                    if (motoren[i].wagen == w) hat = true;
                    else if (motoren[i].wagen == null) frei = i;
                    else if ((motoren[i].wagen.f.p - ohr).sqrMagnitude > fern) { fern = (motoren[i].wagen.f.p - ohr).sqrMagnitude; weit = i; }
                }
                if (!hat && (frei >= 0 || weit >= 0)) motoren[frei >= 0 ? frei : weit].wagen = w;
            }
            for (int i = 0; i < GEGNER; i++)
            {
                ref var m = ref motoren[i];
                bool an = m.wagen != null && laut > 0;
                m.ton.an = an;
                m.quelle.volume = Mathf.MoveTowards(m.quelle.volume, an ? .55f * laut : 0, Time.unscaledDeltaTime * 3);
                if (!an) continue;
                var f = m.wagen.f;
                m.quelle.transform.position = f.p;
                float t = Mathf.Abs(f.Tempo);
                m.ton.drehzahl = (m.wagen.boss ? 750 : 1100) + Mathf.Repeat(t, 11) / 11 * (m.wagen.boss ? 1400 : 3300) + t * 35 + Mathf.Abs(f.gas) * 250;
                m.ton.gas = Mathf.Abs(f.gas);
                m.ton.boden = f.raederAmBoden > 0;
            }
        }
        /// Zum Prüfen: so viele Gegnermotoren laufen gerade hörbar
        public int GegnerZuHoeren { get { int n = 0; foreach (var m in motoren) if (m.ton.an && m.quelle.isPlaying && m.quelle.volume > .05f) n++; return n; } }
    }
}
