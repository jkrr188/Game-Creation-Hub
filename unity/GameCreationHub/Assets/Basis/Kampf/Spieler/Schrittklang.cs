using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Schritte, Absprung, Landung, Rutschen und Treffer am eigenen Körper. Der Untergrund kommt aus Name oder Stoff des Bodens
    public class Schrittklang : MonoBehaviour
    {
        const int VARIANTEN = 6;
        readonly Dictionary<KlangBau.Boden, AudioClip[]> tritte = new();
        readonly Dictionary<Collider, KlangBau.Boden> gemerkt = new();
        AudioClip landung, sprung, rutsch;
        AudioClip[] treffer;
        AudioSource[] quellen;
        int naechste, letzte = -1;

        void Awake()
        {
            float rate = AudioSettings.outputSampleRate;
            foreach (KlangBau.Boden b in System.Enum.GetValues(typeof(KlangBau.Boden)))
            {
                tritte[b] = new AudioClip[VARIANTEN];
                for (int i = 0; i < VARIANTEN; i++) tritte[b][i] = Clip("Tritt " + b + i, KlangBau.Tritt(b, i, rate), 1);
            }
            landung = Clip("Landung", KlangBau.Landung(rate), 1);
            sprung = Clip("Absprung", KlangBau.Stoff(.22f, rate, 3), 1);
            rutsch = Clip("Rutschen", KlangBau.Stoff(.75f, rate, 4), 1);
            treffer = new[] { Clip("Treffer 0", KlangBau.Koerpertreffer(0, rate), 1), Clip("Treffer 1", KlangBau.Koerpertreffer(1, rate), 1), Clip("Treffer 2", KlangBau.Koerpertreffer(2, rate), 1) };
            quellen = new AudioSource[4];
            for (int i = 0; i < quellen.Length; i++)
            {
                quellen[i] = gameObject.AddComponent<AudioSource>();
                quellen[i].playOnAwake = false;
                quellen[i].spatialBlend = 0;
            }
        }
        public static AudioClip Clip(string name, float[] d, int kanaele)
        {
            var c = AudioClip.Create(name, d.Length / kanaele, kanaele, AudioSettings.outputSampleRate, false);
            c.SetData(d, 0);
            return c;
        }
        void Spiele(AudioClip c, float laut, float hoehe = 1, float seite = 0)
        {
            var q = quellen[naechste = (naechste + 1) % quellen.Length];
            q.panStereo = seite;
            q.pitch = hoehe;
            q.clip = c;
            q.volume = laut;
            q.Play();
        }

        public void Tritt(Collider boden, float laut, float seite)
        {
            int v = Random.Range(0, VARIANTEN);
            if (v == letzte) v = (v + 1) % VARIANTEN;
            letzte = v;
            Spiele(tritte[Art(boden)][v], .34f * laut, Random.Range(.94f, 1.06f), seite);
        }
        public void Lande(float staerke, Collider boden)
        {
            Spiele(tritte[Art(boden)][0], .3f + .3f * staerke, .9f);
            Spiele(landung, .55f * staerke);
        }
        public void Absprung() => Spiele(sprung, .3f, Random.Range(.95f, 1.1f));
        public void Rutsche() => Spiele(rutsch, .5f);
        public void Getroffen() => Spiele(treffer[Random.Range(0, treffer.Length)], .75f, Random.Range(.92f, 1.08f));

        KlangBau.Boden Art(Collider c)
        {
            if (!c) return KlangBau.Boden.Asphalt;
            if (gemerkt.TryGetValue(c, out var b)) return b;
            string n = c.name.ToLowerInvariant();
            bool Hat(params string[] w) => System.Array.Exists(w, x => n.Contains(x));
            b = Hat("fahrbahn") ? KlangBau.Boden.Asphalt
                : Hat("crate", "barrikade", "holz", "kiste") ? KlangBau.Boden.Holz
                : Hat("auto", "car", "barrel", "gitter", "transporter", "gekippt", "utility") ? KlangBau.Boden.Metall
                : Hat("schutt", "streu", "säcke", "sandsaecke") ? KlangBau.Boden.Schutt
                : KlangBau.Boden.Stein;
            return gemerkt[c] = b;
        }
    }
}
