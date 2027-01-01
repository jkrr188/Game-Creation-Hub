using System.Collections.Generic;
using Kampf;
using UnityEngine;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

/// Schmerz, Röcheln, Flehen und Rufe der Getroffenen, dazu Einschlag, Helm, Sturz und fallende Waffe. Die Stimme sitzt am Kopf und gehört fest
/// zu einem Menschen. Höchstens sechs reden zugleich. Nach einem Kopftreffer reißt sie mitten im Laut ab, danach kommt von ihm nichts mehr
public class Stimmen : WuchtTeil
{
    const int ZUGLEICH = 6, QUELLEN = 8, DINGE = 8;

    /// Was sich das Spiel zu einem Gegner merkt: seine Stimme bleibt dieselbe, kein Laut kommt zweimal hintereinander
    sealed class Wer
    {
        public Gegner g;
        public int person;
        public float ton, zuletzt = -9, einschlag = -9, schmerzAb = -1, schmerzStark, stilleBis;
        public readonly int[] letzte = new int[StimmVorrat.ARTEN];
        public Leidstand stand;
        public bool stumm, ohneWaffe;
    }
    sealed class Quelle
    {
        public AudioSource q; public AudioLowPassFilter dumpf; public Transform ort;
        public Wer wer; public int art; public float laut, hoehe, dicht, dichtZiel, pruefAb, ausBis = -1;
        public bool Redet => wer != null && ausBis < 0;
    }
    struct Sturz { public Wer wer; public Transform kopf; public float seit, hoch, grenze; }

    readonly Dictionary<Gegner, Wer> leute = new();
    readonly List<Wer> alle = new();
    readonly Quelle[] stimmen = new Quelle[QUELLEN], dinge = new Quelle[DINGE];
    readonly List<Sturz> stuerze = new();
    readonly int[] letztesDing = new int[StimmVorrat.DINGE];
    int letztePerson, naechstesDing;
    bool haelt;
    Transform ohr;

    public override void Beginne()
    {
        StimmVorrat.Rechne();
        for (int i = 0; i < QUELLEN; i++) stimmen[i] = Baue("Stimme " + i);
        for (int i = 0; i < DINGE; i++) dinge[i] = Baue("Körperklang " + i);
        Leid.Laut += Laut;
        Leid.Gewechselt += Gewechselt;
        Brett.Getroffen += Getroffen;
        Brett.Getoetet += Getoetet;
    }
    void OnDestroy()
    {
        Leid.Laut -= Laut;
        Leid.Gewechselt -= Gewechselt;
        Brett.Getroffen -= Getroffen;
        Brett.Getoetet -= Getoetet;
    }
    Quelle Baue(string name)
    {
        var o = new GameObject(name);
        o.transform.SetParent(transform, false);
        var q = o.AddComponent<AudioSource>();
        q.playOnAwake = false; q.spatialBlend = 1; q.dopplerLevel = 0; q.rolloffMode = AudioRolloffMode.Logarithmic; q.maxDistance = 120; q.spread = 20;
        var d = o.AddComponent<AudioLowPassFilter>();
        d.cutoffFrequency = 20000;
        return new Quelle { q = q, dumpf = d, ort = o.transform };
    }

    Wer Kenne(Gegner g)
    {
        if (leute.TryGetValue(g, out var w)) return w;
        // Nebeneinander stehen nie zwei mit derselben Stimme; die Schweren klingen tief
        letztePerson = (letztePerson + Random.Range(1, StimmVorrat.Personen)) % StimmVorrat.Personen;
        w = new Wer { g = g, person = g.typ == "schwer" ? 3 : letztePerson, ton = Random.Range(.95f, 1.05f) };
        for (int i = 0; i < w.letzte.Length; i++) w.letzte[i] = -1;
        alle.Add(w);
        return leute[g] = w;
    }
    static Vector3 Mund(Gegner g) => g.koerper && g.koerper.Kopf ? g.koerper.Kopf.position : g.transform.position + Vector3.up * 1.6f;
    Vector3 Ohr() { if (!ohr) { var k = wucht && wucht.kamera ? wucht.kamera : Camera.main; ohr = k ? k.transform : transform; } return ohr.position; }

    // ---------- Ereignisse ----------
    void Laut(Gegner g, string art, float staerke)
    {
        int a = StimmVorrat.Art(art);
        if (!g || a < 0) return;
        var w = Kenne(g);
        if (w.stumm || !g.Lebt && art != "tod") return;
        w.schmerzAb = -1;
        Sprich(w, a, staerke, art is "schmerz" or "schrei" ? Random.Range(.05f, .11f) : 0); // so lange braucht der Schmerz bis in die Kehle
    }
    void Gewechselt(Gegner g, Leidstand s, Treffer t)
    {
        if (!g) return;
        var w = Kenne(g);
        w.stand = s;
        if (s == Leidstand.AmBoden) { w.stilleBis = Time.time + Random.Range(5f, 8f); Falle(w, .95f); }
        if (s is Leidstand.AmBoden or Leidstand.Ergeben) WaffeWeg(w, .5f);
    }
    void Getroffen(Gegner g, Treffer t)
    {
        if (!g || t.zone == Zone.Schild || t.schaden <= 0) return;
        var w = Kenne(g);
        if (Time.time - w.einschlag > .05f && !t.explosion)
        {
            w.einschlag = Time.time;
            var ort = (t.ort - g.transform.position).sqrMagnitude < 9 ? t.ort : Mund(g);
            if (t.zone == Zone.Kopf) Ding("helm", ort, .95f, 5); else Ding("einschlag", ort, t.zone == Zone.Rumpf ? .85f : .6f, 3.5f);
        }
        if (!g.Lebt || w.stumm) return;
        // Ein Mensch braucht einen Augenblick, bis der Schmerz da ist. Sagt die KI vorher selbst etwas, gilt das
        if (Time.time - w.zuletzt > .45f && w.schmerzAb < 0) { w.schmerzAb = Time.time + Random.Range(.05f, .12f); w.schmerzStark = Mathf.Clamp(.55f + t.schaden / 90, .55f, 1); }
    }
    void Getoetet(Gegner g, Treffer t)
    {
        if (!g) return;
        var w = Kenne(g);
        bool stand = w.stand != Leidstand.AmBoden;
        w.stand = Leidstand.Tot;
        w.schmerzAb = -1;
        // Kopf oder Explosion: Stille, mitten im Laut. Alles andere lässt ihm noch einen Atemzug
        if (t.zone == Zone.Kopf || t.explosion) Schweig(w);
        else
        {
            int tod = StimmVorrat.Art("tod");
            bool schon = false;
            foreach (var q in stimmen) if (q.wer == w && q.Redet) { if (q.art == tod) schon = true; else Ende(q); }
            if (!schon) Sprich(w, tod, stand ? .9f : .7f, .09f);
        }
        w.stumm = true;
        if (stand) Falle(w, .6f);
        WaffeWeg(w, .42f);
    }

    // ---------- Stimme ----------
    static float Rang(int art) => StimmVorrat.NAMEN[art] switch { "tod" => 5, "schrei" => 4, "name" => 3.5f, "flehen" => 3, "schmerz" => 3, "roecheln" => 2, _ => 1.5f };
    float Gewicht(int art, float laut, Vector3 ort) => Rang(art) * laut / (1 + Vector3.Distance(ort, Ohr()) / 8);

    void Sprich(Wer w, int art, float staerke, float ab = 0)
    {
        float laut = Mathf.Lerp(.45f, 1, Mathf.Clamp01(staerke));
        Quelle frei = null, schwach = null;
        int reden = 0;
        float wenig = float.MaxValue;
        foreach (var q in stimmen)
        {
            if (q.wer == null) { frei ??= q; continue; }
            if (!q.Redet) continue;
            if (q.wer == w)
            {   // Er redet schon: Nur was mindestens so dringend ist, fällt ihm ins Wort. Wimmern unterbricht nichts
                bool fast = q.q.clip && q.q.time > q.q.clip.length * .75f;
                if (!fast && (Rang(art) < Rang(q.art) || Rang(art) < 3)) return;
                Ende(q);
                continue;
            }
            reden++;
            float g = Gewicht(q.art, q.laut, q.ort.position);
            if (g < wenig) { wenig = g; schwach = q; }
        }
        var ort = Mund(w.g);
        if (reden >= ZUGLEICH) { if (wenig >= Gewicht(art, laut, ort)) return; Ende(schwach); }
        if (frei == null) return;
        var clip = StimmVorrat.Hole(art, w.person, ref w.letzte[art]);
        if (!clip) return;
        string name = StimmVorrat.NAMEN[art];
        frei.wer = w; frei.art = art;
        Starte(frei, clip, ort, laut, w.ton * Random.Range(.975f, 1.025f), name is "schrei" or "name" ? 6 : name is "schmerz" or "flehen" ? 4 : 2.6f, ab);
        w.zuletzt = Time.time;
    }
    void Starte(Quelle q, AudioClip c, Vector3 ort, float laut, float hoehe, float nah, float ab)
    {
        q.ort.position = ort; q.laut = laut; q.hoehe = hoehe; q.ausBis = -1; q.pruefAb = Time.unscaledTime + Random.Range(.1f, .2f);
        q.dicht = q.dichtZiel = Verdeckt(ort) ? 1 : 0;
        q.q.Stop(); q.q.clip = c; q.q.minDistance = nah;
        Stelle(q);
        if (ab > 0) q.q.PlayDelayed(ab); else q.q.Play();
    }
    /// Leise stellen, gleich danach anhalten: Die Tonausgabe blendet über einen Puffer (20 ms) aus, es knackt nicht
    static void Ende(Quelle q) { q.q.volume = 0; q.ausBis = Time.unscaledTime + .06f; }
    void Schweig(Wer w) { foreach (var q in stimmen) if (q.wer == w && q.Redet) Ende(q); }

    // ---------- Körper ----------
    void Ding(string art, Vector3 ort, float laut, float nah, float ab = 0)
    {
        int d = StimmVorrat.Ding(art);
        var c = StimmVorrat.HoleDing(d, ref letztesDing[d]);
        if (!c) return;
        Quelle q = null;
        foreach (var x in dinge) if (!x.q.isPlaying && !haelt) { q = x; break; }
        q ??= dinge[naechstesDing = (naechstesDing + 1) % DINGE];
        Starte(q, c, ort, laut, Random.Range(.94f, 1.06f), nah, ab);
    }
    void WaffeWeg(Wer w, float ab)
    {
        if (w.ohneWaffe) return;
        w.ohneWaffe = true;
        Ding("waffenfall", w.g.transform.position + w.g.transform.forward * .5f, .6f, 2.5f, ab * Random.Range(.9f, 1.15f));
    }
    /// Der Aufschlag klingt, wenn der Kopf wirklich unten ist, nicht nach der Uhr
    void Falle(Wer w, float grenze)
    {
        var k = w.g.koerper ? w.g.koerper.Kopf : null;
        if (!k) return;
        float y = w.g.transform.position.y;
        if (k.position.y - y < grenze + .1f) return;
        for (int i = stuerze.Count - 1; i >= 0; i--) if (stuerze[i].wer == w) stuerze.RemoveAt(i);
        stuerze.Add(new Sturz { wer = w, kopf = k, hoch = y, seit = Time.time, grenze = grenze });
    }

    // ---------- Je Bild ----------
    void LateUpdate()
    {
        if (haelt != (Time.timeScale == 0))
        {
            haelt = !haelt;
            foreach (var q in stimmen) Halte(q);
            foreach (var q in dinge) Halte(q);
        }
        if (haelt) return;
        foreach (var q in stimmen)
        {
            if (q.wer == null) continue;
            if (q.ausBis >= 0 ? Time.unscaledTime > q.ausBis : !q.q.isPlaying) { q.q.Stop(); q.wer = null; q.ausBis = -1; continue; }
            if (q.ausBis >= 0) continue;
            if (!q.wer.g) { Ende(q); continue; }
            q.ort.position = Mund(q.wer.g);
            Lausche(q);
        }
        foreach (var q in dinge) if (q.q.isPlaying) Lausche(q);
        for (int i = stuerze.Count - 1; i >= 0; i--)
        {
            var s = stuerze[i];
            bool unten = s.kopf && s.kopf.position.y - s.hoch < s.grenze;
            if (unten && s.wer.g) Ding("fall", s.kopf.position, .8f, 3);
            if (unten || !s.kopf || Time.time - s.seit > 3) stuerze.RemoveAt(i);
        }
        float t = Time.time;
        foreach (var w in alle)
        {
            if (!w.g || w.stumm) continue;
            if (w.schmerzAb >= 0 && t >= w.schmerzAb)
            {
                w.schmerzAb = -1;
                if (w.g.Lebt) Sprich(w, StimmVorrat.Art(w.schmerzStark > .85f && Random.value < .35f ? "schrei" : "schmerz"), w.schmerzStark);
            }
            // Wer am Boden liegt und von der KI lange nichts zu sagen bekommt, atmet trotzdem hörbar
            if (w.stand == Leidstand.AmBoden && t > w.stilleBis && t - w.zuletzt > 7)
            {
                w.stilleBis = t + Random.Range(6f, 11f);
                if (w.g.Lebt) Sprich(w, StimmVorrat.Art(Random.value < .6f ? "roecheln" : "wimmern"), .6f);
            }
        }
    }
    void Halte(Quelle q) { if (haelt) q.q.Pause(); else q.q.UnPause(); }

    /// Steht eine Wand dazwischen, klingt es dumpf und leiser
    bool Verdeckt(Vector3 ort) => Physics.Linecast(Ohr(), ort, Ebene.SICHT, QueryTriggerInteraction.Ignore);
    void Lausche(Quelle q)
    {
        if (Time.unscaledTime > q.pruefAb) { q.pruefAb = Time.unscaledTime + .18f; q.dichtZiel = Verdeckt(q.ort.position) ? 1 : 0; }
        q.dicht = Mathf.MoveTowards(q.dicht, q.dichtZiel, Time.unscaledDeltaTime * 4);
        Stelle(q);
    }
    void Stelle(Quelle q)
    {
        // Luft und Entfernung nehmen die Höhen, eine Wand fast alles über 700 Hz
        float offen = Mathf.Lerp(16000, 4500, Vector3.Distance(Ohr(), q.ort.position) / 60);
        q.dumpf.cutoffFrequency = offen * Mathf.Pow(700 / offen, q.dicht);
        q.q.volume = q.laut * Mathf.Lerp(1, .55f, q.dicht);
        q.q.pitch = q.hoehe * Mathf.Lerp(.8f, 1, Time.timeScale); // Zeitlupe zieht auch die Stimme herunter
    }
}
