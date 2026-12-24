using System;
using System.Collections;
using System.Collections.Generic;
using Basis.Hub;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    public enum Ton
    {
        Klick, Fehler, Waehlen, Ware, Erschliessen, Bauen, Fest, Burg, Wunder, Hafen, Ritter, Marsch, WuerfelRollen, WuerfelLiegt, Treffer, Block, Fallen, HoloAuf, HoloZu,
        Horn, Grollen, Bruellen, Feuer, Fluegel, Donner, Tausch, ZugEnde, Glocke, Auftrag, Sieg
    }

    /// <summary>Alle Klänge: einzelne Töne, Wetter-Bett, Kaminfeuer und ruhige Musik. Dateien: Resources/InselTon, gebaut von unity/werkzeuge/inselreiche-klang.py.</summary>
    public sealed class Klang : MonoBehaviour
    {
        public static Klang Da { get; private set; }

        const int Stimmen = 14;
        const float MusikPegel = 0.55f, KampfPegel = 0.5f, BettPegel = 0.5f, KaminPegel = 0.32f, BettBlende = 2.5f;

        /// <summary>Je Ton: Lautstärke, Streuung der Tonhöhe, wie stark und wie lange Musik und Wetter zurücktreten.</summary>
        readonly struct Art
        {
            public readonly float laut, streuung, ducken, dauer;
            public Art(float laut, float streuung, float ducken = 0f, float dauer = 0f) { this.laut = laut; this.streuung = streuung; this.ducken = ducken; this.dauer = dauer; }
        }

        static Art ArtVon(Ton t)
        {
            switch (t)
            {
                case Ton.Klick: return new Art(0.5f, 0.04f);
                case Ton.Fehler: return new Art(0.6f, 0.02f);
                case Ton.Waehlen: return new Art(0.5f, 0f);
                case Ton.Ware: return new Art(0.6f, 0.03f);
                case Ton.Bauen: return new Art(0.8f, 0.05f);
                case Ton.Marsch: return new Art(0.65f, 0.06f);
                case Ton.WuerfelRollen: return new Art(0.95f, 0.04f);
                case Ton.WuerfelLiegt: return new Art(0.8f, 0.08f);
                case Ton.Treffer: return new Art(0.9f, 0.06f);
                case Ton.Block: return new Art(0.8f, 0.06f);
                case Ton.Fallen: return new Art(0.75f, 0.05f);
                case Ton.HoloAuf: case Ton.HoloZu: return new Art(0.6f, 0f);
                case Ton.Horn: return new Art(1f, 0f, 0.6f, 4f);
                case Ton.Grollen: return new Art(1f, 0.05f, 0.45f, 3.5f);
                case Ton.Bruellen: return new Art(1f, 0.04f, 0.8f, 3.6f);
                case Ton.Feuer: return new Art(1f, 0.05f, 0.5f, 2.6f);
                case Ton.Fluegel: return new Art(0.8f, 0.07f);
                case Ton.Donner: return new Art(0.95f, 0.07f, 0.55f, 2.8f);
                case Ton.Glocke: return new Art(0.75f, 0f);
                case Ton.Wunder: return new Art(0.95f, 0f, 0.6f, 4f);
                case Ton.Auftrag: return new Art(0.95f, 0f, 0.5f, 2.6f);
                case Ton.Sieg: return new Art(1f, 0f, 1f, 9f);
                default: return new Art(0.8f, 0.02f);
            }
        }

        AudioSource[] pool;
        float[] frei;
        readonly Dictionary<Ton, AudioClip[]> clips = new Dictionary<Ton, AudioClip[]>();
        readonly Dictionary<Ton, int> letzte = new Dictionary<Ton, int>();
        readonly Dictionary<Ton, float> zuletzt = new Dictionary<Ton, float>();
        AudioSource tisch, kampf, kamin;
        readonly AudioSource[] betten = new AudioSource[2];
        readonly float[] bettStand = new float[2];
        int bett;
        bool musikLaeuft;
        float standTisch, standKampf, duckZiel, duckBis, duck;

        // Wünsche gelten auch, wenn sie vor Awake kommen (z. B. aus dem Startbild)
        static Wetter wunschWetter = Wetter.Sonne;
        static bool wunschBett;
        static int wunschMusik;
        Wetter geladen = (Wetter)(-1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zurueck() { Da = null; wunschBett = false; wunschMusik = 0; LautMusik = 0.5f; LautTon = 0.9f; }

        void Awake()
        {
            Da = this;
            pool = new AudioSource[Stimmen];
            frei = new float[Stimmen];
            for (int i = 0; i < Stimmen; i++) pool[i] = Quelle("Ton " + (i + 1), false);
            tisch = Quelle("Musik Tisch", true);
            kampf = Quelle("Musik Kampf", true);
            kamin = Quelle("Kaminfeuer", true);
            betten[0] = Quelle("Wetter A", true);
            betten[1] = Quelle("Wetter B", true);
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
            q.minDistance = 25f; // nur Richtung, kaum leiser mit der Entfernung
            q.maxDistance = 400f;
            q.spread = 50f;
            q.priority = schleife ? 0 : 128;
            q.volume = schleife ? 0f : 1f;
            return q;
        }

        IEnumerator Start()
        {
            ResourceRequest a = Resources.LoadAsync<AudioClip>("InselTon/MusikTisch"), b = Resources.LoadAsync<AudioClip>("InselTon/MusikKampf"), c = Resources.LoadAsync<AudioClip>("InselTon/Kamin");
            yield return a;
            yield return b;
            yield return c;
            tisch.clip = a.asset as AudioClip;
            kampf.clip = b.asset as AudioClip;
            kamin.clip = c.asset as AudioClip;
            if (kamin.clip != null) kamin.Play();
            foreach (AudioSource q in new[] { tisch, kampf })
                for (float t = 0f; t < 5f && q.clip != null && q.clip.loadState == AudioDataLoadState.Loading; t += Time.unscaledDeltaTime) yield return null;
            // Beide Schichten samplegenau zusammen starten, die Kampfschicht läuft stumm mit
            double start = AudioSettings.dspTime + 0.2;
            if (tisch.clip != null) tisch.PlayScheduled(start);
            if (kampf.clip != null) kampf.PlayScheduled(start);
            musikLaeuft = true;
            foreach (Ton t in (Ton[])Enum.GetValues(typeof(Ton))) { Lade(t); yield return null; }
            foreach (Wetter w in (Wetter[])Enum.GetValues(typeof(Wetter))) yield return Resources.LoadAsync<AudioClip>("InselTon/Bett" + w); // damit der Wechsel nicht ruckelt
        }

        AudioClip[] Lade(Ton t)
        {
            if (clips.TryGetValue(t, out AudioClip[] da)) return da;
            List<AudioClip> l = new List<AudioClip>();
            for (int i = 1; i <= 3; i++)
            {
                AudioClip c = Resources.Load<AudioClip>("InselTon/" + t + i);
                if (c == null) break;
                l.Add(c);
            }
            if (l.Count == 0)
            {
                AudioClip c = Resources.Load<AudioClip>("InselTon/" + t);
                if (c != null) l.Add(c);
            }
            return clips[t] = l.ToArray();
        }

        // Die Regler im Hub sind Faktoren auf die Einstellung im Spiel; auf ihrem Standardwert ändern sie nichts
        static float Musikfaktor => Mathf.Clamp01(LautMusik) * Mathf.Max(0f, HubWerte.Zahl("musik", 0.5f)) / 0.5f;
        static float Tonfaktor => Mathf.Clamp01(LautTon) * Mathf.Max(0f, HubWerte.Zahl("ton", 0.9f)) / 0.9f;

        void Update()
        {
            float dt = Time.unscaledDeltaTime, m = Musikfaktor, t = Tonfaktor;
            float ziel = Time.unscaledTime < duckBis ? duckZiel : 0f;
            duck = Mathf.MoveTowards(duck, ziel, dt * (ziel > duck ? 5f : 0.55f));
            float rest = 1f - duck;

            if (musikLaeuft)
            {
                standTisch = Mathf.MoveTowards(standTisch, wunschMusik > 0 ? 1f : 0f, dt / 3f);
                standKampf = Mathf.MoveTowards(standKampf, wunschMusik > 1 ? 1f : 0f, dt / (wunschMusik > 1 ? 0.8f : 3.5f));
                tisch.volume = Weich(standTisch) * MusikPegel * (1f - 0.25f * standKampf) * m * rest;
                kampf.volume = Weich(standKampf) * KampfPegel * m * rest;
            }
            kamin.volume = KaminPegel * t;

            if (wunschBett && wunschWetter != geladen)
            {
                geladen = wunschWetter;
                AudioClip c = Resources.Load<AudioClip>("InselTon/Bett" + geladen);
                bett = 1 - bett;
                betten[bett].Stop();
                betten[bett].clip = c;
                if (c != null) { betten[bett].timeSamples = UnityEngine.Random.Range(0, Mathf.Max(1, c.samples - 1)); betten[bett].Play(); }
            }
            for (int i = 0; i < 2; i++)
            {
                bettStand[i] = Mathf.MoveTowards(bettStand[i], wunschBett && i == bett ? 1f : 0f, dt / BettBlende);
                betten[i].volume = Mathf.Sin(bettStand[i] * Mathf.PI * 0.5f) * BettPegel * t * (1f - 0.6f * duck);
                if (bettStand[i] <= 0f && betten[i].isPlaying && i != bett) betten[i].Stop();
            }
        }

        static float Weich(float x) => x * x * (3f - 2f * x);

        /// <summary>Spielt einen Ton. ort = Weltposition für die Richtung, null = überall gleich.</summary>
        public static void Spiel(Ton t, float laut = 1f, Vector3? ort = null)
        {
            if (Da != null && Da.pool != null) Da.Los(t, laut, ort);
        }

        void Los(Ton t, float laut, Vector3? ort)
        {
            AudioClip[] l = Lade(t);
            float jetzt = Time.unscaledTime;
            if (l.Length == 0 || laut <= 0f || (zuletzt.TryGetValue(t, out float vor) && jetzt - vor < 0.04f)) return;
            zuletzt[t] = jetzt;
            Art art = ArtVon(t);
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

            if (art.ducken > 0f && laut > 0.3f)
            {
                duckZiel = jetzt < duckBis ? Mathf.Max(duckZiel, art.ducken) : art.ducken;
                duckBis = Mathf.Max(duckBis, jetzt + art.dauer);
            }
        }

        /// <summary>Blendet das Wetter-Bett um.</summary>
        public static void Wetterbett(Wetter w) { wunschWetter = w; wunschBett = true; }

        /// <summary>0 = still, 1 = Tischmusik, 2 = Kampf.</summary>
        public static void Musik(int stimmung) { wunschMusik = Mathf.Clamp(stimmung, 0, 2); }

        public static float LautMusik { get; set; } = 0.5f;
        public static float LautTon { get; set; } = 0.9f;
    }
}
