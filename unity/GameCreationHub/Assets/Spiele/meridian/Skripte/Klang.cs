using System;
using System.Collections;
using System.Collections.Generic;
using Basis.Hub;
using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>Alle Klänge: einzelne Töne, Raumton der Sternwarte, Weltmusik mit Kampfschicht und Siegesmusik.
    /// Dateien: Resources/MeridianTon, gebaut von unity/werkzeuge/meridian/klang.py. Fehlt eine Datei, bleibt es an der Stelle still.</summary>
    public sealed class Klang : MonoBehaviour
    {
        public static Klang Da { get; private set; }

        const string Ordner = "MeridianTon/";
        const int Stimmen = 16;
        const float MusikNormal = 0.6f, TonNormal = 0.8f;
        // Welt und Kampf liegen als Datei bei -18 LUFS, der Raumton bei -27: ergibt am Ohr etwa -23 und -29
        const float WeltPegel = 0.94f, KampfPegel = 0.8f, SiegPegel = 1f, RaumPegel = 1f;

        /// <summary>Je Ton: Lautstärke, Streuung der Tonhöhe, wie stark und wie lange Musik und Raumton zurücktreten.</summary>
        readonly struct Art
        {
            public readonly float laut, streuung, ducken, dauer;
            public Art(float laut, float streuung, float ducken = 0f, float dauer = 0f) { this.laut = laut; this.streuung = streuung; this.ducken = ducken; this.dauer = dauer; }
        }

        static Art ArtVon(Ton t)
        {
            switch (t)
            {
                case Ton.Klick: return new Art(0.55f, 0.04f);
                case Ton.Fehler: return new Art(0.65f, 0f);
                case Ton.Waehlen: return new Art(0.6f, 0f);
                case Ton.Papier: return new Art(0.65f, 0.05f);
                case Ton.Truppe: return new Art(0.75f, 0.07f);
                case Ton.Marsch: return new Art(0.75f, 0.05f);
                case Ton.WuerfelRollen: return new Art(0.95f, 0.04f);
                case Ton.WuerfelLiegt: return new Art(0.85f, 0.07f);
                case Ton.Schuss: return new Art(0.7f, 0.09f);
                case Ton.Kanone: return new Art(0.85f, 0.06f, 0.15f, 0.5f);
                case Ton.Einschlag: return new Art(0.75f, 0.08f);
                case Ton.Explosion: return new Art(0.9f, 0.06f, 0.3f, 1f);
                case Ton.Fallen: return new Art(0.7f, 0.08f);
                case Ton.Erobert: return new Art(0.9f, 0f, 0.5f, 2.2f);
                case Ton.Verloren: return new Art(0.9f, 0f, 0.6f, 2.8f);
                case Ton.Hauptstadt: return new Art(1f, 0f, 0.75f, 4f);
                case Ton.Bunker: return new Art(0.85f, 0.03f);
                case Ton.Karte: return new Art(0.75f, 0.04f);
                case Ton.KarteSpielen: return new Art(0.85f, 0f, 0.25f, 1.2f);
                case Ton.Flugzeug: return new Art(0.8f, 0.05f, 0.25f, 2.6f);
                case Ton.Sabotage: return new Art(0.85f, 0f, 0.35f, 2f);
                case Ton.Sturm: return new Art(0.95f, 0.04f, 0.5f, 3.8f);
                case Ton.Vulkan: return new Art(1f, 0.03f, 0.65f, 4.2f);
                case Ton.Finsternis: return new Art(0.95f, 0f, 0.8f, 5f);
                case Ton.Aufschwung: return new Art(0.85f, 0f, 0.45f, 2.2f);
                case Ton.ZugEnde: return new Art(0.75f, 0f, 0.2f, 1f);
                case Ton.Glocke: return new Art(0.8f, 0f, 0.35f, 2.5f);
                case Ton.Stern: return new Art(1f, 0f, 0.7f, 3.4f);
                case Ton.Geheim: return new Art(0.85f, 0f, 0.6f, 3.2f);
                case Ton.Aufstand: return new Art(1f, 0f, 0.65f, 3f);
                case Ton.Sieg: return new Art(0.8f, 0f, 1f, 9.5f);
                default: return new Art(0.8f, 0f); // Ausrollen, Einrollen
            }
        }

        AudioSource[] pool;
        float[] frei;
        readonly Dictionary<Ton, AudioClip[]> clips = new Dictionary<Ton, AudioClip[]>();
        readonly Dictionary<Ton, int> letzte = new Dictionary<Ton, int>();
        readonly Dictionary<Ton, float> zuletzt = new Dictionary<Ton, float>();
        AudioSource welt, kampf, sieg, raum;
        bool musikLaeuft;
        float standWelt, standKampf, standRaum, duckZiel, duckBis, duck;

        // Der Wunsch gilt auch, wenn er vor Awake kommt (z. B. aus dem Startbild)
        static int wunschMusik;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zurueck() { Da = null; wunschMusik = 0; LautMusik = MusikNormal; LautTon = TonNormal; }

        void Awake()
        {
            Da = this;
            pool = new AudioSource[Stimmen];
            frei = new float[Stimmen];
            for (int i = 0; i < Stimmen; i++) pool[i] = Quelle("Ton " + (i + 1), false);
            welt = Quelle("Musik Welt", true);
            kampf = Quelle("Musik Kampf", true);
            raum = Quelle("Raumton", true);
            sieg = Quelle("Musik Sieg", false);
            sieg.priority = 0;
        }

        void OnDestroy() { if (Da == this) Da = null; }

        AudioSource Quelle(string name, bool schleife)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(transform, false);
            AudioSource q = g.AddComponent<AudioSource>();
            q.playOnAwake = false;
            q.loop = schleife;
            q.dopplerLevel = 0f;
            q.rolloffMode = AudioRolloffMode.Linear;
            q.minDistance = 30f; // nur Richtung, kaum leiser mit der Entfernung
            q.maxDistance = 400f;
            q.spread = 60f;
            q.priority = schleife ? 0 : 128;
            q.volume = schleife ? 0f : 1f;
            return q;
        }

        IEnumerator Start()
        {
            ResourceRequest a = Resources.LoadAsync<AudioClip>(Ordner + "MusikWelt"), b = Resources.LoadAsync<AudioClip>(Ordner + "MusikKampf"),
                c = Resources.LoadAsync<AudioClip>(Ordner + "Raumton"), d = Resources.LoadAsync<AudioClip>(Ordner + "MusikSieg");
            yield return a;
            yield return b;
            yield return c;
            yield return d;
            welt.clip = a.asset as AudioClip;
            kampf.clip = b.asset as AudioClip;
            raum.clip = c.asset as AudioClip;
            sieg.clip = d.asset as AudioClip;
            if (raum.clip != null) raum.Play();
            foreach (AudioSource q in new[] { welt, kampf })
            {
                if (q.clip != null && q.clip.loadState == AudioDataLoadState.Unloaded) q.clip.LoadAudioData();
                for (float t = 0f; t < 5f && q.clip != null && q.clip.loadState == AudioDataLoadState.Loading; t += Time.unscaledDeltaTime) yield return null;
            }
            // Beide Schichten samplegenau zusammen starten, die Kampfschicht läuft stumm mit
            double start = AudioSettings.dspTime + 0.2;
            if (welt.clip != null) welt.PlayScheduled(start);
            if (kampf.clip != null) kampf.PlayScheduled(start);
            musikLaeuft = true;
            foreach (Ton t in (Ton[])Enum.GetValues(typeof(Ton))) // damit der erste Ton nicht ruckelt
            {
                foreach (AudioClip clip in Lade(t)) if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                yield return null;
            }
        }

        AudioClip[] Lade(Ton t)
        {
            if (clips.TryGetValue(t, out AudioClip[] da)) return da;
            List<AudioClip> l = new List<AudioClip>();
            for (int i = 1; i <= 3; i++)
            {
                AudioClip c = Resources.Load<AudioClip>(Ordner + t + i);
                if (c == null) break;
                l.Add(c);
            }
            if (l.Count == 0)
            {
                AudioClip c = Resources.Load<AudioClip>(Ordner + t);
                if (c != null) l.Add(c);
            }
            return clips[t] = l.ToArray();
        }

        // Die Regler im Hub sind Faktoren auf die Einstellung im Spiel; auf ihrem Standardwert ändern sie nichts
        static float Musikfaktor => Mathf.Clamp01(LautMusik) * Mathf.Max(0f, HubWerte.Zahl("musik", MusikNormal)) / MusikNormal;
        static float Tonfaktor => Mathf.Clamp01(LautTon) * Mathf.Max(0f, HubWerte.Zahl("ton", TonNormal)) / TonNormal;

        void Update()
        {
            float dt = Time.unscaledDeltaTime, m = Musikfaktor, ziel = Time.unscaledTime < duckBis ? duckZiel : 0f;
            duck = Mathf.MoveTowards(duck, ziel, dt * (ziel > duck ? 5f : 0.5f));

            if (musikLaeuft)
            {
                standWelt = Mathf.MoveTowards(standWelt, wunschMusik > 0 ? 1f : 0f, dt / 3f);
                standKampf = Mathf.MoveTowards(standKampf, wunschMusik > 1 ? 1f : 0f, dt / (wunschMusik > 1 ? 1f : 4f));
                // Im Kampf tritt das Klavier etwas zurück, damit die Streicher treiben
                welt.volume = Mathf.Clamp01(Weich(standWelt) * WeltPegel * (1f - 0.25f * standKampf) * m * (1f - duck));
                kampf.volume = Mathf.Clamp01(Weich(standKampf) * KampfPegel * m * (1f - duck));
            }
            sieg.volume = Mathf.Clamp01(SiegPegel * m);
            standRaum = Mathf.MoveTowards(standRaum, 1f, dt / 2f);
            raum.volume = Mathf.Clamp01(standRaum * RaumPegel * Tonfaktor * (1f - 0.6f * duck));
        }

        static float Weich(float x) => x * x * (3f - 2f * x);

        /// <summary>Spielt einen Ton. ort = Weltposition für die Richtung, null = überall gleich. Ton.Sieg startet auch die Siegesmusik.</summary>
        public static void Spiel(Ton t, float laut = 1f, Vector3? ort = null)
        {
            if (Da != null && Da.pool != null) Da.Los(t, laut, ort);
        }

        void Los(Ton t, float laut, Vector3? ort)
        {
            float jetzt = Time.unscaledTime;
            if (laut <= 0f || (zuletzt.TryGetValue(t, out float vor) && jetzt - vor < 0.04f)) return;
            zuletzt[t] = jetzt;
            Art art = ArtVon(t);
            bool musik = t == Ton.Sieg && sieg.clip != null;
            if (musik) { sieg.Stop(); sieg.volume = Mathf.Clamp01(SiegPegel * Musikfaktor); sieg.Play(); }

            AudioClip[] l = Lade(t);
            if (l.Length == 0 && !musik) return;
            if (art.ducken > 0f && laut > 0.3f)
            {
                duckZiel = jetzt < duckBis ? Mathf.Max(duckZiel, art.ducken) : art.ducken;
                duckBis = Mathf.Max(duckBis, jetzt + art.dauer);
            }
            if (l.Length == 0) return;

            int n = l.Length == 1 ? 0 : UnityEngine.Random.Range(0, l.Length);
            if (l.Length > 1 && letzte.TryGetValue(t, out int alt) && alt == n) n = (n + 1) % l.Length;
            letzte[t] = n;

            int platz = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (!pool[i].isPlaying) { platz = i; break; }
                if (frei[i] < frei[platz]) platz = i;
            }
            AudioSource q = pool[platz];
            q.Stop();
            q.clip = l[n];
            q.pitch = 1f + UnityEngine.Random.Range(-art.streuung, art.streuung);
            q.volume = Mathf.Clamp01(art.laut * laut * Tonfaktor);
            q.spatialBlend = ort.HasValue ? 0.6f : 0f;
            q.transform.position = ort ?? Vector3.zero;
            q.Play();
            frei[platz] = jetzt + l[n].length;
        }

        /// <summary>0 = aus, 1 = Welt, 2 = Welt und Kampf.</summary>
        public static void Musik(int stufe) { wunschMusik = Mathf.Clamp(stufe, 0, 2); }

        /// <summary>Lautstärken aus den Einstellungen im Spiel, 0 bis 1.</summary>
        public static float LautMusik = MusikNormal, LautTon = TonNormal;
    }
}
