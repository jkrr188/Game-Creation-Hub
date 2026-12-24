using Basis.Ton;
using UnityEngine;

namespace Nachtflut
{
    /// Klänge mit festem Ort auf der Insel: Der Mast brummt, am Strand brechen einzelne Wellen, Böen pfeifen im Gestänge.
    /// Ergänzt die Schleifen (Wind, Meer) des Spiels, damit man mit geschlossenen Augen weiß, wo Süden ist
    public class Kuestenton : MonoBehaviour
    {
        /// Gesamtlautstärke, vom Spiel für Pause oder Zwischenbild absenkbar
        [Range(0, 1)] public float laut = 1;
        const int FORMEN = 4;
        AudioClip[] brecher, boen;
        readonly AudioSource[] ufer = new AudioSource[3];
        readonly float[] bis = new float[3];
        AudioSource mast, boe;
        float bisBoe = 6;

        void Start()
        {
            float rate = AudioSettings.outputSampleRate;
            AudioClip Clip(string n, float[] d) { var c = AudioClip.Create(n, d.Length, 1, (int)rate, false); c.SetData(d, 0); return c; }
            brecher = new AudioClip[FORMEN];
            for (int i = 0; i < FORMEN; i++) brecher[i] = Clip("Brecher", KuestenKlang.Brecher(i + 1, rate));
            boen = new[] { Clip("Böe", KuestenKlang.Boe(1, rate)), Clip("Böe", KuestenKlang.Boe(2, rate)) };
            mast = Quelle("Mastbrummen", new Vector3(0, 2.2f, 0), 2.2f, 24);
            mast.clip = Clip("Mastbrummen", KuestenKlang.Mastbrummen(rate));
            mast.loop = true;
            mast.Play();
            boe = Quelle("Böen im Mast", new Vector3(0, 9, 0), 9, 70);
            for (int i = 0; i < 3; i++)
            {
                ufer[i] = Quelle("Brandung " + i, new Vector3(-13 + i * 13, InselForm.MEER, -32 + Mathf.Abs(i - 1) * 2), 7, 65);
                bis[i] = i * 2.3f;
            }
        }
        AudioSource Quelle(string name, Vector3 ort, float nah, float fern)
        {
            var o = new GameObject(name);
            o.transform.SetParent(transform, false);
            o.transform.localPosition = ort;
            var q = o.AddComponent<AudioSource>();
            q.playOnAwake = false;
            q.spatialBlend = 1;
            q.dopplerLevel = 0;
            q.spread = 50;
            q.minDistance = nah;
            q.maxDistance = fern;
            q.rolloffMode = AudioRolloffMode.Linear;
            return q;
        }
        void Update()
        {
            mast.volume = .32f * laut;
            for (int i = 0; i < 3; i++)
            {
                if ((bis[i] -= Time.deltaTime) > 0) continue;
                var q = ufer[i];
                q.clip = brecher[Random.Range(0, FORMEN)];
                q.pitch = Random.Range(.86f, 1.1f);
                q.volume = Random.Range(.35f, .6f) * laut;
                q.Play();
                bis[i] = q.clip.length / q.pitch + Random.Range(.2f, 2.4f);
            }
            if ((bisBoe -= Time.deltaTime) > 0) return;
            boe.clip = boen[Random.Range(0, 2)];
            boe.pitch = Random.Range(.8f, 1.15f);
            boe.volume = Random.Range(.12f, .28f) * laut;
            boe.Play();
            bisBoe = Random.Range(9f, 22);
        }
    }
}
