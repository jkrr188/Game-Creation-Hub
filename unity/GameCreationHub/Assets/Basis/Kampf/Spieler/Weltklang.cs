using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Klang der Welt: Wind zwischen den Häusern, Gefechte in der Ferne, prasselnde Feuer, Funk, Herzschlag bei wenig Leben
    public class Weltklang : MonoBehaviour
    {
        const int FEUERQUELLEN = 3;
        /// Wo es brennt (setzt der Szenenbau)
        public Vector3[] feuer = System.Array.Empty<Vector3>();
        /// 0…1 von außen: 1 = Menü oder Pause, die Welt wird leiser
        public float gedaempft;

        AudioSource wind, funk, herz;
        AudioSource[] fern, prasseln, rufe;
        readonly Dictionary<string, AudioClip> zurufe = new();
        int rufNr;
        AudioClip[] schuesse, einschlaege;
        float bisFern = 3, bisHerz, bisUmzug;
        readonly List<Vector3> nah = new();

        void Awake()
        {
            if (KampfDaten.Menschen != null) menschen = gameObject.AddComponent<Menschenklang>();
            float rate = AudioSettings.outputSampleRate;
            wind = Quelle("Wind", 0);
            wind.clip = Schrittklang.Clip("Wind", KlangBau.Wind(14, rate), 2);
            wind.loop = true;
            wind.volume = 0;
            wind.Play();
            funk = Quelle("Funk", 0);
            herz = Quelle("Herz", 0);
            herz.clip = Schrittklang.Clip("Herz", KlangBau.Herz(rate), 1);
            schuesse = new AudioClip[6];
            for (int i = 0; i < schuesse.Length; i++) schuesse[i] = Schrittklang.Clip("Ferne " + i, KlangBau.FerneSchuesse(new[] { 1, 3, 5, 8, 2, 4 }[i], new[] { 200, 700, 760, 640, 180, 820 }[i], 60 + i, rate), 1);
            einschlaege = new[] { Schrittklang.Clip("Einschlag 0", KlangBau.FerneExplosion(80, rate), 1), Schrittklang.Clip("Einschlag 1", KlangBau.FerneExplosion(81, rate), 1) };
            fern = new AudioSource[3];
            for (int i = 0; i < fern.Length; i++)
            {
                fern[i] = Quelle("Ferne " + i, 1);
                fern[i].minDistance = 40;
                fern[i].maxDistance = 400;
                fern[i].dopplerLevel = 0;
            }
            rufe = new AudioSource[2];
            for (int i = 0; i < rufe.Length; i++)
            {
                rufe[i] = Quelle("Zuruf " + i, 1);
                rufe[i].minDistance = 5;
                rufe[i].maxDistance = 70;
                rufe[i].dopplerLevel = 0;
            }
            var knistern = Schrittklang.Clip("Feuer", KlangBau.Feuer(7, rate), 1);
            prasseln = new AudioSource[FEUERQUELLEN];
            for (int i = 0; i < FEUERQUELLEN; i++)
            {
                var q = prasseln[i] = Quelle("Feuer " + i, 1);
                q.clip = knistern;
                q.loop = true;
                q.minDistance = 2.2f;
                q.maxDistance = 28;
                q.rolloffMode = AudioRolloffMode.Linear;
                q.volume = .55f;
                q.dopplerLevel = 0;
                q.timeSamples = knistern.samples * i / FEUERQUELLEN;
                if (feuer.Length > i) q.Play();
            }
        }
        AudioSource Quelle(string name, float raum)
        {
            var o = new GameObject(name);
            o.transform.SetParent(transform, false);
            var q = o.AddComponent<AudioSource>();
            q.playOnAwake = false;
            q.spatialBlend = raum;
            return q;
        }

        public void Funkspruch(string text)
        {
            if (!funk) return;
            int silben = Mathf.Clamp(text.Length / 6, 4, 26);
            funk.clip = Schrittklang.Clip("Funkspruch", KlangBau.Funk(silben, text.Length * 31 + text[0], AudioSettings.outputSampleRate), 1);
            funk.volume = .5f;
            funk.Play();
        }

        /// Zuruf eines Gegners an seinem Ort
        public void Zuruf(string text, Vector3 ort)
        {
            if (rufe == null || string.IsNullOrEmpty(text)) return;
            if (menschen) { menschen.Sprich(Stimme.Ruf, text, ort); return; } // dort nebenher gerechnet
            if (!zurufe.TryGetValue(text, out var c))
                zurufe[text] = c = Schrittklang.Clip("Zuruf", KlangBau.Zuruf(Mathf.Clamp(text.Length / 4, 2, 7), text.Length * 17 + text[0], AudioSettings.outputSampleRate), 1);
            var q = rufe[rufNr = (rufNr + 1) % rufe.Length];
            q.transform.position = ort;
            q.pitch = Random.Range(.92f, 1.06f);
            q.clip = c;
            q.Play();
        }

        // ---------- Menschen (Häuserkampf) ----------
        public enum Stimme { Ruf, Gemurmel, Flehen, Fluestern }
        /// Nur da, wenn das Spiel Menschen hat. In allen anderen Spielen entstehen diese Quellen und Klänge nie
        Menschenklang menschen;
        public void Sprich(Stimme art, string text, Vector3 ort)
        {
            if (menschen) menschen.Sprich(art, text, ort);
            else Zuruf(text, ort);
        }
        /// Wer an diesem Ort gerade spricht, bricht mitten im Wort ab (getroffen oder tot)
        public void Verstumme(Vector3 ort) { if (menschen) menschen.Verstumme(ort); }
        /// Der Spieler hat getötet: Die Welt wird dumpf, Ton im Ohr, eigener Atem. staerke 0…1, unter .4 nur kurz und leicht
        public void Nachhall(float staerke) { if (menschen) menschen.Nachhall(staerke); }
        /// Handy klingelt an diesem Ort und folgt ihm, null = verstummt
        public void Handy(Transform wo) { if (menschen) menschen.Handy(wo); }

        void Update()
        {
            float dt = Time.unscaledDeltaTime, welt = 1 - gedaempft * .65f;
            if (menschen) menschen.gedaempft = gedaempft;
            wind.volume = Mathf.MoveTowards(wind.volume, .22f * welt, dt * .3f);
            var s = Lage.spieler;
            var ohr = Camera.main ? Camera.main.transform.position : transform.position;
            Ferne(ohr, welt);
            Feuerstellen(ohr, welt);
            if (s is { Lebt: true } && gedaempft < .5f && s.Leben < s.MaxLeben * .32f)
            {
                bisHerz -= Time.deltaTime;
                if (bisHerz <= 0) { bisHerz = Mathf.Lerp(.72f, 1.05f, s.Leben / (s.MaxLeben * .32f)); herz.volume = .8f; herz.Play(); }
            }
            else bisHerz = 0;
        }

        void Ferne(Vector3 ohr, float welt)
        {
            bisFern -= Time.deltaTime;
            if (bisFern > 0) return;
            bisFern = Random.value < .35f ? Random.Range(.6f, 1.6f) : Random.Range(4f, 12f); // oft antwortet jemand
            var q = System.Array.Find(fern, x => !x.isPlaying);
            if (!q) return;
            float w = Random.value * Mathf.PI * 2, weit = Random.Range(90f, 170f);
            q.transform.position = ohr + new Vector3(Mathf.Cos(w) * weit, 12, Mathf.Sin(w) * weit);
            bool rumms = Random.value < .14f;
            q.clip = rumms ? einschlaege[Random.Range(0, einschlaege.Length)] : schuesse[Random.Range(0, schuesse.Length)];
            q.pitch = Random.Range(.88f, 1.08f);
            q.volume = (rumms ? .9f : .55f) * welt;
            q.Play();
        }
        /// Die wenigen Quellen wandern zu den nächsten Feuern. Wer schon an einem davon steht, bleibt stehen (kein Knacken)
        void Feuerstellen(Vector3 ohr, float welt)
        {
            if (feuer.Length == 0) return;
            foreach (var q in prasseln) q.volume = .55f * welt;
            bisUmzug -= Time.unscaledDeltaTime;
            if (bisUmzug > 0) return;
            bisUmzug = .5f;
            nah.Clear();
            nah.AddRange(feuer);
            nah.Sort((a, b) => (a - ohr).sqrMagnitude.CompareTo((b - ohr).sqrMagnitude));
            if (nah.Count > prasseln.Length) nah.RemoveRange(prasseln.Length, nah.Count - prasseln.Length);
            var frei = System.Array.FindAll(prasseln, q => !nah.Exists(p => Gleich(p, q.transform.position)));
            int n = 0;
            foreach (var p in nah)
                if (!System.Array.Exists(prasseln, q => Gleich(p, q.transform.position)) && n < frei.Length) frei[n++].transform.position = p;
        }
        static bool Gleich(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < .01f;
    }
}
