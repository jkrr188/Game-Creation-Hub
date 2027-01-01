using System;
using System.Collections.Generic;
using System.Linq;
using Kampf;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// Ein Lauf: Bot-Spieler (vereinfacht nach src/kit/foot/bot.js) gegen echte Köpfe, dazu alle Messwerte
class Gefecht : IAusfuehrung
{
    const float DT = 1 / 60f, SICHT = 45, TRAEGE = .15f;
    public readonly Strasse str;
    public readonly Fuehrung F;
    readonly GegnerWerte W;
    readonly WaffenWerte gewehr;
    readonly System.Random zufall;
    readonly int stufe;
    public bool gott, still, sieg;
    public Action<Hirn, bool> beimSchuss;

    // Spieler
    Vector3 ort, tempo, zielP, streu;
    bool geduckt, konter;
    float hp = 100, schonzeit, planT, reaktion, feuerT, stossT, ladeT;
    bool feuert;
    int magazin = 30;
    Hirn feind;
    readonly Vector3[] weg = new Vector3[64];
    int wegN, wegI, schritt;

    // Messwerte
    public float ersterSchuss = 99, ersterTreffer = 99, schaden, ersteGranate, kampfzeit, laufzeit, botTreffer, botSchuesse;
    public int gezielt, treffer, blind, maxZielende, haenger, inWand, ersteSalve, gefallen, granaten, ruckT, wenden;
    readonly int[] quoteN = new int[6], quoteT = new int[6];
    readonly Dictionary<string, float[]> typZeit = new(); // Schüsse, Treffer, Schaden, Lebenszeit im Kampf
    readonly float[] rollenZeit = new float[5], zustandZeit = new float[7];
    readonly Dictionary<string, int> rufe = new();
    readonly Dictionary<Hirn, Vector3> bildAlt = new();
    readonly Dictionary<Hirn, Vector3> richtung = new();
    readonly HashSet<(Hirn, int)> gemeldet = new();
    // Aufgeben
    public int ergeben, entkommen, maxErgeben, ruckErgeben, schussNachher, falscheErgeben;
    public float ersteAufgabe = 999, kuerzesterAbstand = 999;
    float letzteAufgabe = -999;
    /// Lässt Kniende in Ruhe (sonst schießt der Bot auf alles, was lebt)
    public bool schont = true;
    /// Prüfsumme über alle Bewegungen und Schüsse: gleich = bitgleicher Lauf
    public ulong summe = 14695981039346656037;
    void Rechne(float v) => summe = (summe ^ (uint)BitConverter.SingleToInt32Bits(v)) * 1099511628211;
    static readonly bool LOG = Environment.GetEnvironmentVariable("KAMPF_LOG") == "1";

    public Gefecht(Strasse s, GegnerWerte w, Dictionary<string, WaffenWerte> waffen, int stufe, uint saat)
    {
        str = s;
        W = w;
        this.stufe = stufe;
        gewehr = waffen["gewehr"];
        zufall = new System.Random((int)saat);
        F = new Fuehrung(s, this, saat) { basis = w.basis, stufe = w.stufen[stufe], granatenErlaubt = stufe > 0 };
        F.deckung.Fuelle(s.deckung);
        Bild();
    }
    float Z() => (float)zufall.NextDouble();
    public void Spieler(Vector3 p) { ort = p; Bild(); }
    public Hirn Stelle(GegnerTyp t, Vector3 p, float yaw, string trupp, bool halten, bool alarm, bool jagt)
    {
        str.Boden(p, 5, out p);
        return F.Stelle(t, p, yaw, new Aufstellung { typ = t.id, ort = p, yaw = yaw, trupp = trupp, halten = halten, alarm = alarm, jagt = jagt });
    }
    static Vector3 V(JToken t) => new((float)t[0], 0, (float)t[2]);
    public void StelleMission()
    {
        Spieler(V(str.daten["start"]["ort"]));
        StelleGruppen(g => g != "konter");
    }
    void StelleGruppen(Func<string, bool> welche)
    {
        foreach (var g in str.daten["gegner"])
            if (welche((string)g["gruppe"]))
                Stelle(W.typen.First(t => t.id == (string)g["typ"]), V(g["ort"]), (float?)g["yaw"] ?? 0, (string)g["gruppe"], (bool)g["wartet"], (bool)g["jagt"], (bool)g["jagt"]);
    }
    public void Bild() => F.spieler = new SpielerBild { ort = ort, auge = ort + new Vector3(0, geduckt ? 1.02f : 1.62f, 0), tempo = tempo, geduckt = geduckt, lebt = hp > 0 };

    bool Feind(Hirn h) => h.lebt && !(schont && h.Ergeben);

    public void Laufe(float sekunden)
    {
        for (int i = 0; i < sekunden * 60 && hp > 0 && !sieg; i++) Schritt();
    }
    public void Schritt()
    {
        schritt++;
        if (!still) Bot();
        Bild();
        F.Schritt(DT);
        schonzeit += DT;
        if (schonzeit > 4) hp = Mathf.Min(100, hp + 9 * W.stufen[stufe].regen * DT);
        Miss();
        for (int i = F.alle.Count - 1; i >= 0; i--) if (F.alle[i].entkommen) { entkommen++; F.Entferne(F.alle[i]); } // wie Regie
        if (still || F.alle.Any(Feind)) return;
        if (!konter) { konter = true; StelleGruppen(g => g == "konter"); }
        else sieg = true;
    }

    // ---------- Bot ----------
    void Bot()
    {
        if (schritt % 6 == 0 || feind != null && !Feind(feind))
        {
            var alt = feind;
            feind = null;
            float nah = SICHT;
            foreach (var h in F.alle)
            {
                if (!Feind(h)) continue;
                float d = Taktik.Flach(h.ort, ort);
                if (d < nah && str.Sicht(F.spieler.auge, h.ort + new Vector3(0, h.geduckt ? .9f : 1.5f, 0))) { nah = d; feind = h; }
            }
            if (feind != alt && feind != null) { reaktion = TRAEGE + .1f; zielP = feind.ort; Streue(nah); }
        }
        if (ladeT > 0 && (ladeT -= DT) <= 0) magazin = gewehr.mag;
        tempo = default;
        if (feind != null) { Kaempfe(); return; }
        geduckt = false;
        if (magazin < 12 && ladeT <= 0) ladeT = gewehr.reload;
        // zum nächsten Gegner
        planT -= DT;
        if (planT <= 0 || wegI >= wegN)
        {
            planT = 2.5f;
            var n = F.alle.Where(Feind).OrderBy(h => Taktik.Flach(h.ort, ort)).FirstOrDefault();
            wegI = 0;
            if (n == null || !str.Weg(ort, n.ort, weg, out wegN)) { wegN = 0; return; }
        }
        while (wegI < wegN && Taktik.Flach(weg[wegI], ort) < .3f) wegI++;
        if (wegI >= wegN) return;
        var r = weg[wegI] - ort;
        tempo = r * (4.4f * 1.6f / Mathf.Max(.01f, Taktik.Laenge(r.x, r.z)));
        str.Rand(ort, ort + tempo * DT, out ort, out _);
        if (schritt % 30 == 0) F.Hoere(ort, 9, Seite.Spieler);
    }
    void Streue(float d) { float s = .05f + d * .004f; streu = new((Z() - Z()) * s, (Z() - Z()) * s, (Z() - Z()) * s); }
    void Kaempfe()
    {
        var h = feind;
        float d = Taktik.Flach(h.ort, ort);
        geduckt = d > 10;
        zielP += (h.ort - zielP) * (1 - Mathf.Exp(-DT / TRAEGE));
        feuerT -= DT;
        if ((reaktion -= DT) > 0 || ladeT > 0) return;
        if (magazin <= 0) { ladeT = gewehr.reload; return; }
        if ((stossT -= DT) <= 0) { feuert = !feuert; stossT = feuert ? .25f + Z() * .25f : .12f + Z() * .15f; if (feuert) Streue(d); }
        if (!feuert || feuerT > 0) return;
        feuerT = 60 / gewehr.rpm;
        magazin--;
        botSchuesse++;
        F.Hoere(ort, 60, Seite.Spieler);
        float auf = gewehr.ads + .008f, hoch = h.geduckt ? .8f : 1.15f;
        var von = F.spieler.auge;
        var zu = zielP + streu + new Vector3((Z() - Z()) * auf * d, hoch + (Z() - Z()) * auf * d, (Z() - Z()) * auf * d);
        F.KugelFlog(von, zu, Seite.Spieler);
        float quer = Taktik.Flach(zu, h.ort), hoehe = zu.y - h.ort.y;
        if (quer > .3f || hoehe < 0 || hoehe > (h.geduckt ? 1.2f : 1.8f) || !str.Sicht(von, zu)) return;
        botTreffer++;
        float winkel = Mathf.Abs(Taktik.Wickle(Mathf.Atan2(ort.x - h.ort.x, ort.z - h.ort.z) - h.yaw));
        var zone = h.HatSchild && h.offen < .5f && winkel < .9f && hoehe > .48f ? Zone.Schild : hoehe > (h.geduckt ? 1 : 1.55f) ? Zone.Kopf : hoehe < .6f ? Zone.Bein : Zone.Rumpf;
        h.Treffer(gewehr.dmg, zone, true, out _);
        if (!h.lebt) gefallen++;
    }

    // ---------- Was die Köpfe verlangen ----------
    void IAusfuehrung.Schiesse(Hirn h, Vector3 von, Vector3 ziel, bool scharf)
    {
        beimSchuss?.Invoke(h, scharf);
        if (h.hatAufgegeben) schussNachher++;
        Rechne(ziel.x); Rechne(ziel.y); Rechne(ziel.z);
        if (ersterSchuss > 98) ersterSchuss = F.zeit;
        var t = Typ(h);
        t[0]++;
        bool gez = h.zieltBis > F.zeit && h.sieht;
        if (!gez) { blind++; if (scharf) ersteSalve++; return; }
        gezielt++;
        float d = Taktik.Flach(h.ort, ort);
        int e = Mathf.Min(5, (int)(d / 8));
        quoteN[e]++;
        if (!scharf || !str.Sicht(von, ziel)) return;
        quoteT[e]++;
        treffer++;
        t[1]++;
        if (ersterTreffer > 98) ersterTreffer = F.zeit;
        float n = W.basis.damage * F.stufe.schaden * h.art.schaden * (.8f + F.Z() * .4f);
        schaden += n;
        t[2] += n;
        schonzeit = 0;
        if (!gott) hp -= n;
    }
    void IAusfuehrung.HoltAus(Hirn h, float s) { }
    void IAusfuehrung.Wirf(Hirn h, Vector3 von, Vector3 tempo) { if (granaten++ == 0) ersteGranate = F.zeit; }
    void IAusfuehrung.Lade(Hirn h, float s) { }
    void IAusfuehrung.Rufe(Hirn h, string art, string text) { rufe.TryGetValue(art, out int n); rufe[art] = n + 1; }
    void IAusfuehrung.Ergib(Hirn h)
    {
        ergeben++;
        if (h.art.id == "schwer" || h.HatSchild || h.flieht.HasValue) falscheErgeben++;
        ersteAufgabe = Mathf.Min(ersteAufgabe, F.zeit);
        kuerzesterAbstand = Mathf.Min(kuerzesterAbstand, F.zeit - letzteAufgabe);
        letzteAufgabe = F.zeit;
        if (LOG) Console.WriteLine($"    Gibt auf {F.zeit:F1} s {h.typ} bei {h.ort.x:F1}/{h.ort.z:F1}, Leben {h.hp:F0}, Spieler {Taktik.Flach(h.ort, ort):F0} m weit, Trupp {h.trupp.name} {h.trupp.alle.Count(q => q.lebt)} von {h.trupp.groesse}");
    }
    public int Rufe(string art) => rufe.TryGetValue(art, out int n) ? n : 0;
    float[] Typ(Hirn h) => typZeit.TryGetValue(h.typ, out var t) ? t : typZeit[h.typ] = new float[4];

    // ---------- Messen ----------
    void Miss()
    {
        int zielende = 0;
        bool kampf = false;
        int kniende = 0;
        foreach (var h in F.alle)
        {
            if (!h.lebt) continue;
            if (h.Ergeben) { kniende++; if (h.ImGefecht || h.zieltBis > F.zeit || h.deckung != null) falscheErgeben++; }
            Rechne(h.ort.x); Rechne(h.ort.z); Rechne(h.yaw); Rechne(h.hocke); Rechne(h.hp);
            if (h.zieltBis > F.zeit) zielende++;
            zustandZeit[(int)h.zustand] += DT;
            if (h.ImGefecht) { kampf = true; rollenZeit[(int)h.rolle] += DT; Typ(h)[3] += DT; }
            if (str.Drin(h.ort.x, h.ort.z, .2f)) inWand++;
            var bild = h.ort + h.versatz;
            if (bildAlt.TryGetValue(h, out var b) && Taktik.Flach(bild, b) > .15f) { ruckT++; if (h.Ergeben) ruckErgeben++; if (LOG) Console.WriteLine($"    Ruck {F.zeit:F1} s {h.typ} {h.zustand} {h.rolle} bei {h.ort.x:F2}/{h.ort.z:F2} um {Taktik.Flach(bild, b):F2} m, {h.Spur}"); }
            bildAlt[h] = bild;
            if (Taktik.Laenge(h.tempo.x, h.tempo.z) > .4f)
            {
                laufzeit += DT;
                if (richtung.TryGetValue(h, out var r) && r.x * h.tempo.x + r.z * h.tempo.z < 0) wenden++;
                richtung[h] = h.tempo;
            }
            if (LOG && h.haenger > 0 && gemeldet.Add((h, h.haenger))) Console.WriteLine($"    Hänger {F.zeit:F1} s {h.typ} {h.zustand} {h.rolle} bei {h.ort.x:F2}/{h.ort.z:F2}, {h.letzte}");
        }
        haenger = F.alle.Sum(h => h.haenger);
        maxZielende = Math.Max(maxZielende, zielende);
        maxErgeben = Math.Max(maxErgeben, kniende);
        if (kampf) kampfzeit += DT;
    }
    public void Addiere(Gefecht g)
    {
        schaden += g.schaden; laufzeit += g.laufzeit; wenden += g.wenden; kampfzeit += g.kampfzeit; gezielt += g.gezielt; treffer += g.treffer; blind += g.blind; granaten += g.granaten;
        haenger += g.haenger; inWand += g.inWand; ersteSalve += g.ersteSalve; ruckT += g.ruckT; botSchuesse += g.botSchuesse; botTreffer += g.botTreffer;
        maxZielende = Math.Max(maxZielende, g.maxZielende);
        for (int i = 0; i < 6; i++) { quoteN[i] += g.quoteN[i]; quoteT[i] += g.quoteT[i]; }
        for (int i = 0; i < 7; i++) zustandZeit[i] += g.zustandZeit[i];
        for (int i = 0; i < 5; i++) rollenZeit[i] += g.rollenZeit[i];
        ergeben += g.ergeben; entkommen += g.entkommen; schussNachher += g.schussNachher; falscheErgeben += g.falscheErgeben; ruckErgeben += g.ruckErgeben; gefallen += g.gefallen;
        maxErgeben = Math.Max(maxErgeben, g.maxErgeben);
        ersteAufgabe = Mathf.Min(ersteAufgabe, g.ersteAufgabe);
        kuerzesterAbstand = Mathf.Min(kuerzesterAbstand, g.kuerzesterAbstand);
        foreach (var (k, v) in g.typZeit) { if (!typZeit.TryGetValue(k, out var t)) typZeit[k] = t = new float[4]; for (int i = 0; i < 4; i++) t[i] += v[i]; }
        foreach (var (k, v) in g.rufe) { rufe.TryGetValue(k, out int n); rufe[k] = n + v; }
    }
    static string P(float a, float b) => b > 0 ? (a / b * 100).ToString("F0") + " %" : "–";
    public void Zeige(GegnerWerte w)
    {
        Console.WriteLine($"  Schaden {schaden / Math.Max(1, kampfzeit):F1}/s im Kampf ({kampfzeit:F0} s), gezielte Schüsse {gezielt}, nur Niederhalten {blind}, Granaten {granaten}, Bot trifft {P(botTreffer, botSchuesse)}");
        Console.WriteLine("  Trefferquote nach Abstand: " + string.Join("  ", Enumerable.Range(0, 6).Select(i => $"{i * 8}+ m {P(quoteT[i], quoteN[i])}")));
        Console.WriteLine("  Rollen: " + string.Join("  ", Enumerable.Range(0, 5).Select(i => $"{(Rolle)i} {P(rollenZeit[i], rollenZeit.Sum())}")));
        Console.WriteLine("  Zustand: " + string.Join("  ", Enumerable.Range(0, 5).Select(i => $"{(Zustand)i} {P(zustandZeit[i], zustandZeit.Sum())}")));
        Console.WriteLine("  Typen: " + string.Join("  ", typZeit.Select(t => $"{t.Key} {t.Value[2] / Math.Max(1, t.Value[3]):F2}/s")));
        Console.WriteLine("  Rufe: " + string.Join("  ", rufe.OrderByDescending(r => r.Value).Select(r => $"{r.Key} {r.Value}")));
    }
}
