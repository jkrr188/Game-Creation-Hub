using System.Collections.Generic;
using UnityEngine;

namespace Rallye
{
    /// Spricht die Ansagen. Die Sätze sind vorab erzeugt und liegen in Resources/rallye (unity/werkzeuge/rallye-ansagen.py), es braucht keine Systemstimme.
    /// Fehlt eine Datei, bleibt es bei Text und Zeichen im Bild
    public class Beifahrer
    {
        readonly AudioSource quelle; readonly Queue<(AudioClip ton, float bis)> warte = new(); readonly Dictionary<string, AudioClip> toene = new(); float frei; public float laut = 1; public int gesprochen;
        /// Eigene Uhr, in der Pause steht sie: Eine wartende Ansage verfällt sonst, und auf eine angehaltene spräche gleich die nächste drauf
        float uhr;
        public Beifahrer(GameObject o, Strecke T)
        {
            var kind = new GameObject("Beifahrer"); kind.transform.SetParent(o.transform, false); quelle = kind.AddComponent<AudioSource>(); quelle.spatialBlend = 0; quelle.playOnAwake = false; quelle.priority = 0;
            foreach (var k in T.Kurven) Hol(Ansagen.Text(k)); Hol(Ansagen.SPRUNG); Hol("Ziel"); Hol("Los"); Hol("Vorsicht"); // alles vor dem Start laden, sonst ruckelt die erste Ansage
        }
        AudioClip Hol(string text) { string n = Ansagen.Datei(text); if (!toene.TryGetValue(n, out var c)) toene[n] = c = Resources.Load<AudioClip>("rallye/" + n); return c; }
        /// gueltig = so viele Sekunden darf die Ansage warten, danach wäre sie zu spät
        public void Sag(string text, float gueltig = 2.5f) { if (laut <= 0) return; var c = Hol(text); if (c) warte.Enqueue((c, uhr + gueltig)); }
        public void Still() { warte.Clear(); quelle.Stop(); frei = 0; }
        public void Schritt(bool pause)
        {
            if (pause)
            {
                if (quelle.isPlaying) quelle.Pause();
                return;
            }
            quelle.UnPause();
            uhr += Time.deltaTime;
            while (warte.Count > 0 && warte.Peek().bis < uhr) warte.Dequeue();
            if (warte.Count == 0 || uhr < frei) return;
            var (ton, _) = warte.Dequeue();
            quelle.volume = laut;
            quelle.PlayOneShot(ton);
            frei = uhr + ton.length + .06f;
            gesprochen++;
        }
        public bool Spricht => uhr < frei;
        public bool Toent => quelle.isPlaying;
    }
}
