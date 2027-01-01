using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Stimme = Kampf.Weltklang.Stimme;

namespace Kampf
{
    /// Was im Häuserkampf von Menschen zu hören ist: Stimmen am Ort des Sprechers, das Handy in der Jacke eines Toten, und nach dem eigenen Schuss
    /// die dumpfe Welt mit Ton im Ohr und zitterndem Atem. Weltklang legt es nur an, wenn das Spiel Menschen hat (KampfDaten.Menschen).
    /// Gerechnet wird nebenher, eine neue Stimme beginnt deshalb ein paar Bilder nach dem Aufruf
    public class Menschenklang : MonoBehaviour
    {
        /// Höchstens so viele Sätze bleiben gemerkt (je etwa 0,5 bis 1 MB)
        const int GEMERKT = 24;
        /// 0…1 wie in Weltklang: 1 = Menü oder Pause
        public float gedaempft;

        /// Eine Quelle für Stimmen
        sealed class Mund { public AudioSource q; public float laut; public bool aus; public float seit; }
        sealed class Satz { public AudioClip clip; public float zuletzt; }
        struct Wunsch { public (Stimme, string) satz; public Vector3 ort; public float bis; }

        readonly Dictionary<Stimme, Mund[]> muender = new();
        readonly Dictionary<(Stimme, string), Satz> saetze = new();
        readonly List<Wunsch> warten = new();
        readonly ConcurrentQueue<((Stimme, string) satz, float[] x)> fertig = new();
        readonly ConcurrentQueue<(AudioSource q, float[] x)> schleifen = new();
        readonly Nachhallverlauf verlauf = new();
        AudioSource atem, ton, handy;
        AudioLowPassFilter filter;
        AudioListener ohr;
        Transform traeger;
        float handyLaut, bisOhr;
        int rate;

        void Awake()
        {
            rate = AudioSettings.outputSampleRate;
            Lege(Stimme.Ruf, 5, 70, 100);
            Lege(Stimme.Gemurmel, 2, 30, 110);
            Lege(Stimme.Flehen, 4, 50, 60);
            Lege(Stimme.Fluestern, 1, 14, 30);
            // Das Flüstern eines Sterbenden bleibt auch in der dumpfen Welt zu verstehen, der Filter nähme ihm alles
            foreach (var m in muender[Stimme.Fluestern]) m.q.bypassListenerEffects = true;
            atem = Schleife("Eigener Atem", 20);
            ton = Schleife("Ton im Ohr", 20);
            atem.bypassListenerEffects = ton.bypassListenerEffects = true;
            handy = Schleife("Handy", 40);
            Raum(handy, 1.5f, 26);
            float r = rate;
            Task.Run(() =>
            {
                schleifen.Enqueue((ton, KlangBau.Tinnitus(5, r)));
                schleifen.Enqueue((atem, KlangBau.Zitteratem(9.3f, r)));
                schleifen.Enqueue((handy, KlangBau.Handy(r)));
            });
        }
        void Start() => Ohr(); // vor der Endstufe am Zuhörer, damit sie den fertigen Klang begrenzt
        void OnDestroy()
        {
            if (filter) Destroy(filter);
            foreach (var s in saetze.Values) if (s.clip) Destroy(s.clip);
            foreach (var q in new[] { atem, ton, handy }) if (q && q.clip) Destroy(q.clip);
        }

        void Lege(Stimme art, float nah, float weit, int rang)
        {
            var m = muender[art] = new Mund[2];
            for (int i = 0; i < m.Length; i++)
            {
                var q = Quelle(art + " " + i, rang);
                if (art == Stimme.Ruf) (q.spatialBlend, q.minDistance, q.maxDistance) = (1, nah, weit); // wie Weltklang.Zuruf
                else Raum(q, nah, weit);
                m[i] = new Mund { q = q };
            }
        }
        readonly System.Collections.Generic.HashSet<AudioSource> eigene = new();
        /// Stimmen, Handy und das eigene Ohr: bleiben, wenn die übrige Welt verstummt
        public bool Gehoert(AudioSource q) => eigene.Contains(q);
        AudioSource Quelle(string name, int rang)
        {
            var o = new GameObject(name);
            o.transform.SetParent(transform, false);
            var q = o.AddComponent<AudioSource>();
            q.playOnAwake = false;
            q.spatialBlend = 0;
            q.dopplerLevel = 0;
            q.priority = rang;
            eigene.Add(q);
            return q;
        }
        AudioSource Schleife(string name, int rang)
        {
            var q = Quelle(name, rang);
            q.loop = true;
            q.volume = 0;
            return q;
        }
        /// Natürlicher Abfall (doppelter Abstand = halb so laut), der bei `weit` wirklich auf null geht. Unitys eigene Kurve bliebe dahinter ewig leise hörbar
        static void Raum(AudioSource q, float nah, float weit)
        {
            const int N = 14;
            var k = new Keyframe[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float d = nah * Mathf.Pow(weit / nah, i / (float)N), t = (d - nah) / (weit - nah);
                k[i] = new Keyframe(d / weit, nah / d * (1 - t * t * t));
            }
            for (int i = 0; i <= N; i++)
            {
                k[i].inTangent = i > 0 ? (k[i].value - k[i - 1].value) / (k[i].time - k[i - 1].time) : 0;
                k[i].outTangent = i < N ? (k[i + 1].value - k[i].value) / (k[i + 1].time - k[i].time) : 0;
            }
            q.spatialBlend = 1;
            q.minDistance = nah;
            q.maxDistance = weit;
            q.rolloffMode = AudioRolloffMode.Custom;
            q.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(k));
        }

        // ---------- Stimmen ----------
        public void Sprich(Stimme art, string text, Vector3 ort)
        {
            if (string.IsNullOrEmpty(text)) return;
            float weit = muender[art][0].q.maxDistance + 4;
            if (art != Stimme.Ruf && Ohr() && (ohr.transform.position - ort).sqrMagnitude > weit * weit) return; // hört niemand
            var satz = (art, text);
            if (saetze.TryGetValue(satz, out var s) && s.clip) { Spiele(satz, s, ort); return; }
            warten.Add(new Wunsch { satz = satz, ort = ort, bis = Time.unscaledTime + 1 });
            if (s != null) return; // wird schon gerechnet
            saetze[satz] = new Satz { zuletzt = Time.unscaledTime };
            int silben = Silben(text), saat = Saat(text);
            float r = rate;
            Task.Run(() => fertig.Enqueue((satz, art switch
            {
                Stimme.Fluestern => KlangBau.Fluestern(Mathf.Clamp(silben, 2, 10), saat, r),
                Stimme.Gemurmel => KlangBau.Gemurmel(Mathf.Clamp(silben, 3, 22), saat, r),
                Stimme.Flehen => KlangBau.Flehen(Mathf.Clamp(silben, 2, 12), saat, r),
                _ => KlangBau.Zuruf(Mathf.Clamp(text.Length / 4, 2, 7), text.Length * 17 + text[0], r),
            })));
        }
        /// Wer hier gerade spricht, bricht ab (getroffen oder tot)
        public void Verstumme(Vector3 ort, float umkreis = 1.5f)
        {
            warten.RemoveAll(w => (w.ort - ort).sqrMagnitude < umkreis * umkreis);
            foreach (var l in muender.Values)
                foreach (var m in l)
                    if (m.q.isPlaying && (m.q.transform.position - ort).sqrMagnitude < umkreis * umkreis) m.aus = true;
        }
        void Spiele((Stimme art, string) satz, Satz s, Vector3 ort)
        {
            Verstumme(ort, .7f); // derselbe Mund sagt nicht zwei Dinge zugleich
            Mund m = null;
            foreach (var x in muender[satz.art]) if (m == null || (x.q.isPlaying ? x.seit : -1) < (m.q.isPlaying ? m.seit : -1)) m = x; // frei, sonst der älteste
            m.q.Stop();
            m.q.transform.position = ort;
            m.q.clip = s.clip;
            m.q.pitch = satz.art == Stimme.Ruf ? Random.Range(.92f, 1.06f) : Random.Range(.97f, 1.03f);
            m.q.volume = m.laut = 1;
            m.aus = false;
            m.seit = s.zuletzt = Time.unscaledTime;
            m.q.Play();
        }
        /// Selbstlaute am Stück sind eine Silbe: „Bitte nicht“ = 3
        static int Silben(string text)
        {
            int n = 0;
            bool war = false;
            foreach (char c in text)
            {
                bool ist = "aeiouyäöüAEIOUÄÖÜ".IndexOf(c) >= 0;
                if (ist && !war) n++;
                war = ist;
            }
            return n;
        }
        static int Saat(string text)
        {
            uint h = 2166136261;
            foreach (char c in text) h = (h ^ c) * 16777619;
            return (int)((h ^ h >> 15) & 0x7fffffff);
        }
        void Vergiss()
        {
            while (saetze.Count > GEMERKT)
            {
                (Stimme, string)? alt = null;
                float am = float.MaxValue;
                foreach (var (k, s) in saetze)
                    if (s.clip && s.zuletzt < am && !System.Array.Exists(muender[k.Item1], m => m.q.isPlaying && m.q.clip == s.clip)) (alt, am) = (k, s.zuletzt);
                if (alt == null) return;
                Destroy(saetze[alt.Value].clip);
                saetze.Remove(alt.Value);
            }
        }

        // ---------- Nachhall und Handy ----------
        /// Der Spieler hat getötet. staerke 0…1, unter .4 nur kurz und leicht
        public void Nachhall(float staerke) => verlauf.Melde(staerke);
        /// Klingelt an diesem Ort, bis null kommt oder der Ort verschwindet
        public void Handy(Transform wo)
        {
            if (wo && wo != traeger) { handy.Stop(); handyLaut = 0; }
            traeger = wo;
        }
        /// Sucht den Zuhörer und hängt den Filter an ihn. Nach einem Wechsel der Kamera zieht er um
        bool Ohr()
        {
            if (ohr && ohr.isActiveAndEnabled && filter) return true;
            if (Time.unscaledTime < bisOhr) return false;
            bisOhr = Time.unscaledTime + .25f;
            if (filter) Destroy(filter);
            filter = null;
            ohr = null;
            foreach (var o in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) if (o.isActiveAndEnabled) ohr = o;
            if (!ohr) return false;
            filter = ohr.gameObject.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 22000;
            filter.enabled = false;
            return true;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f), da = 1 - Mathf.Clamp01(gedaempft); // echte Zeit: Zeitlupe dehnt den Nachhall nicht
            while (schleifen.TryDequeue(out var l)) l.q.clip = Schrittklang.Clip(l.q.name, l.x, 1);
            if (fertig.TryDequeue(out var f) && saetze.TryGetValue(f.satz, out var s)) // höchstens einer je Bild
            {
                s.clip = Schrittklang.Clip(f.satz.Item1.ToString(), f.x, 1);
                for (int i = 0; i < warten.Count; i++)
                {
                    var w = warten[i];
                    if (w.satz != f.satz) continue;
                    warten.RemoveAt(i);
                    if (w.bis > Time.unscaledTime) Spiele(f.satz, s, w.ort);
                    break;
                }
                warten.RemoveAll(w => w.satz == f.satz);
                Vergiss();
            }
            foreach (var l in muender.Values)
                foreach (var m in l)
                {
                    if (!m.q.isPlaying) continue;
                    if (m.aus) m.laut = Mathf.MoveTowards(m.laut, 0, dt * 12);
                    m.q.volume = m.laut * da;
                    if (m.laut <= 0) m.q.Stop();
                }
            Dumpf(dt, da);
            Klingle(dt, da);
        }
        void Dumpf(float dt, float da)
        {
            verlauf.Schritt(dt);
            float grenze = verlauf.Dumpf ? 22000 * Mathf.Pow(verlauf.Grenze / 22000, da) : 22000; // im Menü geht die Welt weich auf
            bool an = grenze < 20000;
            if (Ohr())
            {
                if (an) filter.cutoffFrequency = grenze;
                if (filter.enabled != an) filter.enabled = an;
            }
            if (Lage.spieler is { Lebt: false }) da = 0; // Tote atmen nicht
            Laufe(ton, verlauf.Ton * Nachhallverlauf.TON_LAUT * da);
            Laufe(atem, verlauf.Atem * Nachhallverlauf.ATEM_LAUT * da);
        }
        /// Schleife nur laufen lassen, solange sie zu hören ist. Sie beginnt immer vorn, der Atem also mit dem Luftholen
        static void Laufe(AudioSource q, float laut)
        {
            q.volume = laut;
            if (laut > .0005f) { if (!q.isPlaying && q.clip) q.Play(); }
            else if (q.isPlaying) q.Stop();
        }
        void Klingle(float dt, float da)
        {
            bool an = traeger;
            if (an)
            {
                handy.transform.position = traeger.position;
                if (!handy.isPlaying && handy.clip) { handyLaut = 1; handy.Play(); }
            }
            else if (handy.isPlaying)
            {
                handyLaut = Mathf.MoveTowards(handyLaut, 0, dt / .18f);
                if (handyLaut <= 0) handy.Stop();
            }
            handy.volume = handyLaut * da;
        }
    }
}
