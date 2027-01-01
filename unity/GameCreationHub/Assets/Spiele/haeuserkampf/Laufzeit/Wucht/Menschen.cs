using System.Collections.Generic;
using Kampf;
using UnityEngine;
using UnityEngine.InputSystem;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

/// Jeder Polizist hat Namen und Leben (Resources/Wucht/menschen.json). Wer vor einem Toten stehen bleibt, sieht seinen Ausweis,
/// manchmal klingelt ein Telefon oder die Zentrale fragt nach ihm. Am Schluss steht, wer durch den Spieler gestorben ist
public class Menschen : WuchtTeil
{
    const float NAH = 2.1f, RUHE = 4, SCHAM = .5f; // Sekunden am Boden oder mit erhobenen Händen, ab denen es kein Versehen mehr war

    public static Menschen Eins { get; private set; }

    readonly Dictionary<Gegner, MenschAkte> akten = new();
    readonly List<MenschAkte> liegende = new();
    List<MenschEintrag> tote = new();
    readonly MenschAusweis ausweis = new();
    readonly MenschListe liste = new();
    MenschKartei kartei;
    MenschTelefon telefon;
    MenschFunk funk;
    string mission;
    float laut = -99, missionsfunk = -99, takt, wuerfelTakt, naechstes;
    bool zuletztFunk;
    int funkNr;
    MenschAkte blick;

    public override void Beginne()
    {
        kartei = MenschKartei.Lade(!wucht.pruefung);
        if (kartei == null) { enabled = false; return; }
        Eins = this;
        // Nichts Zufälliges im Prüflauf
        if (!wucht.pruefung) { telefon = MenschTelefon.Baue(transform); funk = MenschFunk.Baue(transform); }
        funkNr = Random.Range(0, kartei.Funkzahl);
        naechstes = Time.time + 60;
        Leid.Gewechselt += Gewechselt;
        Brett.Getroffen += Getroffen;
        Brett.Getoetet += Getoetet;
        Brett.Laerm += Laerm;
        wucht.einsatz.Gemerkt += Gemerkt;
        wucht.einsatz.Vorbei += Vorbei;
        wucht.einsatz.FunkSpruch += Missionsfunk;
        Hud.Dazu = Zeichne;
        if (!wucht.pruefung) Menue.Vorspann = liste.Zeichne;
    }
    void OnDestroy()
    {
        if (Eins != this) return;
        Eins = null;
        Leid.Gewechselt -= Gewechselt;
        Brett.Getroffen -= Getroffen;
        Brett.Getoetet -= Getoetet;
        Brett.Laerm -= Laerm;
        Hud.Dazu = null;
        Menue.Vorspann = null;
        if (!wucht.einsatz) return;
        wucht.einsatz.Gemerkt -= Gemerkt;
        wucht.einsatz.Vorbei -= Vorbei;
        wucht.einsatz.FunkSpruch -= Missionsfunk;
    }

    // ---------- Wer ist wer ----------
    /// Die Person hinter einem Gegner, für alle Bausteine
    public MenschAkte Von(Gegner g)
    {
        if (akten.TryGetValue(g, out var a)) return a;
        Bereite();
        return akten[g] = new MenschAkte(kartei.Naechster(g.tag2), g, akten.Count);
    }
    /// Beim ersten Gegner eines Einsatzes: Kartei mischen, ab Zwischenstand die Toten von vorher dazu
    void Bereite()
    {
        string id = wucht.einsatz.Werte?.id ?? "";
        if (id == mission) return;
        mission = id;
        tote = wucht.einsatz.Fortgesetzt ? kartei.Gemerkte(id) : new List<MenschEintrag>();
        kartei.Mische(id, tote);
    }

    // ---------- Was ihnen geschieht ----------
    void Gewechselt(Gegner g, Leidstand s, Treffer t)
    {
        var a = Von(g);
        if (s == Leidstand.Tot) { Stirbt(a, a.letzterVomSpieler); return; }
        a.ergab = s == Leidstand.AmBoden && (a.ergab || a.stand == Leidstand.Ergeben && Time.time - a.standSeit > SCHAM);
        a.stand = s;
        a.standSeit = Time.time;
        if (s == Leidstand.AmBoden && !liegende.Contains(a)) liegende.Add(a);
    }
    void Getroffen(Gegner g, Treffer t)
    {
        var a = Von(g);
        a.letzterVomSpieler = t.von == Seite.Spieler;
        a.trefferZeit = Time.time;
    }
    void Getoetet(Gegner g, Treffer t)
    {
        var a = Von(g);
        // Verblutet er, zählt, wer zuletzt getroffen hat
        Stirbt(a, t.von == Seite.Spieler || a.letzterVomSpieler && a.trefferZeit < Time.time);
    }
    void Stirbt(MenschAkte a, bool vomSpieler)
    {
        a.totVomSpieler |= vomSpieler;
        if (a.Tot) return;
        a.totSeit = Time.time;
        if (!liegende.Contains(a)) liegende.Add(a);
    }
    /// Erst einen Augenblick später einordnen: Treffer, Wechsel und Tod melden sich im selben Bild in beliebiger Folge
    void Ordne()
    {
        foreach (var a in liegende)
        {
            if (!a.Tot || a.gezaehlt) continue;
            a.gezaehlt = true;
            if (!a.totVomSpieler) continue;
            bool geschossen = a.trefferZeit == a.totSeit, lange = a.totSeit - a.standSeit > SCHAM;
            bool wehrlos = a.stand is Leidstand.AmBoden or Leidstand.Ergeben;
            int art = a.ergab ? MenschEintrag.HAENDE
                : !wehrlos ? MenschEintrag.TOT
                : !geschossen ? MenschEintrag.VERBLUTET
                : !lange ? MenschEintrag.TOT
                : a.stand == Leidstand.Ergeben ? MenschEintrag.HAENDE : MenschEintrag.AM_BODEN;
            tote.Add(Eintrag(a, art));
        }
    }
    static MenschEintrag Eintrag(MenschAkte a, int art) => new() { name = a.person.name, kurz = a.person.kurz, alter = a.person.alter, art = art };

    void Gemerkt(Merkpunkt m) { Bereite(); Ordne(); kartei.Merke(mission, tote); }
    void Vorbei(Ergebnis e)
    {
        Bereite();
        Ordne();
        telefon?.Aus();
        funk?.Aus();
        ausweis.Weg();
        var alle = new List<MenschEintrag>(tote);
        // Nur nach dem Einsatz: Wer noch lebt, obwohl er am Boden liegt oder aufgegeben hat
        if (e.geschafft)
        {
            foreach (var a in akten.Values)
                if (!a.Tot && (a.stand == Leidstand.Ergeben || a.stand == Leidstand.AmBoden && a.letzterVomSpieler))
                    alle.Add(Eintrag(a, a.stand == Leidstand.Ergeben ? MenschEintrag.ERGEBEN_LEBT : MenschEintrag.VERLETZT_LEBT));
            var namen = new List<string>();
            foreach (var a in tote) namen.Add(a.name);
            kartei.Begrabe(namen);
        }
        liste.Setze(e.geschafft, alle);
    }
    void Laerm(Vector3 ort, float weite, Seite von)
    {
        if (weite >= 14 && (ort - wucht.kamera.transform.position).sqrMagnitude < 80 * 80) laut = Time.time;
    }
    void Missionsfunk(string wer, string text) { missionsfunk = Time.time; funk?.Aus(); }

    // ---------- Je Bild ----------
    void Update()
    {
        var da = Brett.gegner;
        for (int i = 0; i < da.Count; i++) if (da[i] && !akten.ContainsKey(da[i])) Von(da[i]);
        Ordne();
        float dt = Time.deltaTime;
        if (liste.Offen)
        {
            if (Weiter()) liste.Weiter();
            liste.Schritt(Time.unscaledDeltaTime);
            return;
        }
        if (dt <= 0) return; // Pause
        if ((takt -= dt) <= 0) { takt = .1f; blick = wucht.einsatz.Laeuft && wucht.kaempfer.Lebt && !wucht.kaempfer.Rennt && Time.time - laut > RUHE ? SuchBlick() : null; }
        ausweis.Schritt(blick, dt);
        if (!telefon) return;
        telefon.Lies(wucht.kamera, dt);
        funk.Schritt(wucht.kamera.transform.position, dt);
        if ((wuerfelTakt -= dt) <= 0) { wuerfelTakt = 1; Wuerfle(); }
    }
    static bool Weiter() =>
        Keyboard.current is { } k && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame)
        || Gamepad.current is { } p && (p.buttonSouth.wasPressedThisFrame || p.buttonEast.wasPressedThisFrame || p.startButton.wasPressedThisFrame);

    /// Wer liegt vor ihm, keine zwei Meter weg, und er sieht hin?
    MenschAkte SuchBlick()
    {
        var k = wucht.kamera.transform;
        var fuss = wucht.kaempfer.transform.position;
        MenschAkte best = null;
        float eng = 30;
        for (int i = liegende.Count - 1; i >= 0; i--)
        {
            var a = liegende[i];
            if (!a.gegner) { if (a.gezaehlt) liegende.RemoveAt(i); continue; }
            if (!a.Tot && a.stand != Leidstand.AmBoden) { liegende.RemoveAt(i); continue; } // ist wieder aufgestanden
            if (Time.time - (a.Tot ? a.totSeit : a.standSeit) < 1.5f) continue;
            Vector3 ort = a.Ort, kopf = a.Kopf;
            if (Mathf.Abs(ort.y - fuss.y) > 1.2f || Mathf.Min(Flach(ort - fuss), Flach(kopf - fuss)) > NAH) continue;
            float w = Mathf.Min(Vector3.Angle(k.forward, ort - k.position), Mathf.Min(Vector3.Angle(k.forward, kopf - k.position), Vector3.Angle(k.forward, (ort + kopf) / 2 - k.position)));
            if (w >= eng || Physics.Linecast(k.position, ort + Vector3.up * .25f, Ebene.SICHT, QueryTriggerInteraction.Ignore)) continue;
            eng = w;
            best = a;
        }
        return best;
    }
    static float Flach(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    /// Selten, und jeder Tote höchstens einmal: ein Telefon oder die Zentrale
    void Wuerfle()
    {
        if (Time.time < naechstes || telefon.An || funk.An || !wucht.einsatz.Laeuft || !wucht.kaempfer.Lebt) return;
        if (Time.time - laut < 6 || Time.time - missionsfunk < 10) return;
        var hier = wucht.kaempfer.transform.position;
        foreach (var a in liegende)
        {
            if (a.gewuerfelt || !a.Tot || !a.gegner || Time.time - a.totSeit < 6) continue;
            var v = a.Ort - hier;
            if (Mathf.Abs(v.y) > 1.5f || Flach(v) > 6) continue;
            a.gewuerfelt = true;
            if (Random.value > .5f) continue;
            bool los = a.person.anruf != null && (zuletztFunk || Random.value < .6f) && telefon.Klingle(a, hier);
            zuletztFunk = !los;
            if (!los) funk.Rufe(a, kartei.FunkWer, kartei.Funk(funkNr++));
            naechstes = Time.time + Random.Range(150f, 260f);
            return;
        }
    }

    void Zeichne()
    {
        ausweis.Zeichne();
        if (!telefon) return;
        telefon.Zeichne(ausweis.Unten);
        funk.Zeichne();
    }
}
