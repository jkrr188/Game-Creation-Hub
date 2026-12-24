using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Nachtflut
{
    using Lage = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

    /// Was man auf der Insel hört. Die Spannung kommt aus der Stille: Zwischen den Wellen nur Wind und Brandung, dann ruft die Horde
    /// aus ihrer Richtung, der tiefe Ton steigt, das Herz schlägt schneller, je näher der nächste ist
    public class Inselklang : MonoBehaviour
    {
        const int STIMMEN = 10, VARIANTEN = 6;
        readonly Dictionary<string, AudioClip[]> vorrat = new();
        AudioSource wind, meer, druck, herz, funk, horde, mast;
        readonly AudioSource[] mund = new AudioSource[STIMMEN];
        readonly float[] mundBis = new float[STIMMEN];
        float bisHerz, gefahr, stille;
        Hordenregie regie;
        /// 0…1: wie bedrohlich es gerade ist (auch für das Bild)
        public float Gefahr => gefahr;
        /// 0…1 von außen: 1 = Menü oder Pause
        public float gedaempft = 1;

        void Awake()
        {
            float rate = AudioSettings.outputSampleRate;
            AudioClip[] Satz(System.Func<int, float[]> bau)
            {
                var l = new AudioClip[VARIANTEN];
                for (int i = 0; i < VARIANTEN; i++) l[i] = Schrittklang.Clip("Stimme", bau(i + 1), 1);
                return l;
            }
            vorrat["stoehnen"] = Satz(i => Stimmen.Stoehnen(i, rate));
            vorrat["greifen"] = Satz(i => Stimmen.Greifen(i, rate));
            vorrat["schrei"] = Satz(i => Stimmen.Schrei(i, rate));
            vorrat["tod"] = Satz(i => Stimmen.Tod(i, rate));
            wind = Schleife("Wind", Schrittklang.Clip("Wind", KlangBau.Wind(14, rate), 2));
            meer = Schleife("Meer", Schrittklang.Clip("Meer", Stimmen.Meer(23, rate), 2));
            druck = Schleife("Druck", Schrittklang.Clip("Druck", Stimmen.Druck(rate), 1));
            herz = Quelle("Herz", 0);
            herz.clip = Schrittklang.Clip("Herz", KlangBau.Herz(rate), 1);
            funk = Quelle("Funk", 0);
            horde = Quelle("Horde", 1);
            horde.minDistance = 30;
            horde.maxDistance = 200;
            horde.clip = Schrittklang.Clip("Horde", Stimmen.Horde(4, rate), 1);
            mast = Quelle("Mast", 1);
            mast.minDistance = 7;
            mast.maxDistance = 90;
            mast.clip = Schrittklang.Clip("Entladung", Stimmen.Entladung(rate), 1);
            mast.transform.position = new Vector3(0, 3, 0);
            for (int i = 0; i < STIMMEN; i++)
            {
                mund[i] = Quelle("Mund " + i, 1);
                mund[i].minDistance = 2.5f;
                mund[i].maxDistance = 45;
                mund[i].rolloffMode = AudioRolloffMode.Logarithmic;
            }
        }
        void OnDestroy() { if (regie) regie.Stimme -= Sprich; }
        AudioSource Quelle(string name, float raum)
        {
            var o = new GameObject(name);
            o.transform.SetParent(transform, false);
            var q = o.AddComponent<AudioSource>();
            q.playOnAwake = false;
            q.spatialBlend = raum;
            q.dopplerLevel = 0;
            return q;
        }
        AudioSource Schleife(string name, AudioClip c)
        {
            var q = Quelle(name, 0);
            q.clip = c;
            q.loop = true;
            q.volume = 0;
            q.Play();
            return q;
        }

        void Sprich(Infizierter wer, string art)
        {
            if (!vorrat.TryGetValue(art, out var l)) return;
            var ohr = Camera.main ? Camera.main.transform.position : Vector3.zero;
            float d = Vector3.Distance(wer.transform.position, ohr);
            if (d > 42 || art == "stoehnen" && d > 26) return;
            // Ein freier Mund, sonst der, der am ehesten fertig ist; Stöhnen drängt niemanden weg
            int best = 0;
            for (int i = 1; i < STIMMEN; i++) if (mundBis[i] < mundBis[best]) best = i;
            if (mundBis[best] > Time.time && art == "stoehnen") return;
            var q = mund[best];
            q.transform.position = wer.transform.position + Vector3.up * 1.5f;
            q.clip = l[Random.Range(0, l.Length)];
            q.pitch = (wer.typ == "infiziert_brocken" ? .68f : wer.typ == "infiziert_laeufer" ? 1.16f : 1) * Random.Range(.92f, 1.08f);
            q.volume = art switch { "schrei" => 1, "greifen" => .9f, "tod" => .7f, _ => .55f };
            q.Play();
            mundBis[best] = Time.time + q.clip.length / q.pitch * .8f;
        }

        public void Funkspruch(string text)
        {
            int silben = Mathf.Clamp(text.Length / 6, 4, 26);
            funk.clip = Schrittklang.Clip("Funkspruch", KlangBau.Funk(silben, text.Length * 31 + text[0], AudioSettings.outputSampleRate), 1);
            funk.volume = .5f;
            funk.Play();
        }
        /// Die Horde ruft aus ihrer Richtung; davor wird es für einen Moment still
        public void Kuendige(float richtung)
        {
            stille = 1.2f;
            horde.transform.position = new Vector3(Mathf.Sin(richtung) * 40, 2, Mathf.Cos(richtung) * 40);
            horde.pitch = Random.Range(.9f, 1.06f);
            horde.volume = .95f;
            horde.PlayDelayed(1.1f);
        }
        public void Entlade() => mast.Play();

        void Update()
        {
            if (!regie && Hordenregie.eins) { regie = Hordenregie.eins; regie.Stimme += Sprich; }
            float dt = Time.unscaledDeltaTime, welt = 1 - gedaempft * .7f;
            var s = Lage.spieler;
            bool spielt = s is { Lebt: true } && gedaempft < .5f;
            float nah = spielt && regie ? regie.Horde.Naechster : 99;
            float soll = Mathf.Clamp01((24 - nah) / 20);
            gefahr = Mathf.MoveTowards(gefahr, soll, dt * (soll > gefahr ? .5f : .14f));
            stille -= dt;
            float leise = stille > 0 ? .25f : 1;
            wind.volume = Mathf.MoveTowards(wind.volume, .16f * welt * leise, dt * .4f);
            meer.volume = Mathf.MoveTowards(meer.volume, .24f * welt * leise * (1 - .4f * gefahr), dt * .4f);
            druck.volume = Mathf.MoveTowards(druck.volume, spielt ? gefahr * .34f : 0, dt * .3f);
            druck.pitch = 1 + gefahr * .12f;
            Herzschlag(s, spielt);
        }
        void Herzschlag(ISpieler s, bool spielt)
        {
            float not = spielt ? Mathf.Clamp01(1 - s.Leben / (s.MaxLeben * .4f)) : 0, k = Mathf.Max(gefahr * .75f, not);
            if (!spielt || k < .22f) { bisHerz = 0; return; }
            bisHerz -= Time.deltaTime;
            if (bisHerz > 0) return;
            bisHerz = Mathf.Lerp(1.15f, .56f, k);
            herz.volume = Mathf.Lerp(.15f, .85f, k);
            herz.Play();
        }
    }
}
