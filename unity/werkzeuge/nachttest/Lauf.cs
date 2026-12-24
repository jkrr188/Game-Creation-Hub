// Ein Einsatz als Rechnung: echte Zielkette, echte Wellen, echte Horde; nur Spieler und Treffer sind nachgestellt
using System;
using System.Collections.Generic;
using Kampf;
using Nachtflut;
using Newtonsoft.Json;
using UnityEngine;

class Lauf : IHordenwelt, Zielkette.IWelt
{
    public const float DT = 1 / 60f;
    public class Koennen { public string name; public float ziel = .62f, reaktion = .35f; public bool steht, laeuftNur; }
    public class Bilanz { public bool geschafft; public string grund; public float zeit, leben, schaden, haenger; public int welle, tote, schuesse, schreie, gleichzeitig; }

    readonly Insel insel;
    readonly Koennen k;
    readonly System.Random zufall;
    public readonly Horde horde;
    readonly Zielkette kette;
    readonly Wellenplan plan;
    readonly Mastimpuls mast = new();
    readonly Hordenfeld weg;
    readonly HashSet<Infiziertenhirn> laeufer = new();
    readonly GegnerWerte werte = JsonConvert.DeserializeObject<GegnerWerte>(Insel.Lies("Daten/nachtflut/gegner.json"));
    readonly SpielerWerte S = JsonConvert.DeserializeObject<SpielerWerte>(Insel.Lies("Daten/nachtflut/spieler.json"));
    readonly Dictionary<string, WaffenWerte> waffen = new();
    readonly Dictionary<string, (int mag, int res)> vorrat = new();
    public Bilanz B = new();
    Vector3 ort, alt;
    float leben, seitTreffer = 99, ausdauer = 1, schuss, lade, zielt, taste;
    string waffe = "gewehr";
    Infiziertenhirn ziel;
    bool benutzt, laeuft;

    public Lauf(Insel i, string mission, Koennen koennen, int saat, int stufe = 1)
    {
        insel = i;
        k = koennen;
        zufall = new System.Random(saat);
        foreach (var w in JsonConvert.DeserializeObject<WaffenWerte[]>(Insel.Lies("Daten/haeuserkampf/waffen.json"))) waffen[w.id] = w;
        foreach (var w in new[] { "gewehr", "schrotflinte", "pistole" }) vorrat[w] = (waffen[w].mag, waffen[w].reserve);
        horde = new Horde(i.boden, this, saat) { basis = werte.basis, stufe = werte.stufen[stufe] };
        weg = new Hordenfeld(i.boden);
        leben = S.hp;
        ort = alt = mission == "n3" ? new Vector3(0, 0, 3) : mission == "n2" ? new Vector3(0, 0, -6) : new Vector3(0, 0, -7);
        var R = Einsatzregeln.Fuer(mission);
        mast.strom = R.strom;
        plan = new Wellenplan(R, saat, () => 4, () => 30);
        plan.Kommt += (n, l) => { foreach (var q in l) { var h = horde.Stelle(Array.Find(werte.typen, t => t.id == q.typ), q.ort, 0, true, q.leben); if (q.typ == "infiziert_laeufer") laeufer.Add(h); } };
        foreach (var p in Schlaefer.Plaetze(insel.d, R.schlaefer)) horde.Stelle(werte.typen[0], p, (float)zufall.NextDouble() * 360, false, 60);
        var m = Array.Find(JsonConvert.DeserializeObject<MissionsWerte[]>(Insel.Lies("Daten/nachtflut/missionen.json")), x => x.id == mission);
        kette = new Zielkette(m, this);
        kette.ZielAktiv += z =>
        {
            if (z.id == "halten") { plan.Druck(); Fuelle(); mast.bis = 0; }
            if (z.id == "boot") plan.Locke(2);
            if (z.id == "warten") { plan.Locke(6); Fuelle(); leben = Mathf.Min(S.hp, leben + 40); }
        };
        kette.ZielFertig += (z, st) => { if (z.id.StartsWith("b") && z.typ == "erreichen") plan.Locke(5); };
        kette.Sieg += () => B.geschafft = true;
        kette.Gescheitert += g => B.grund = g;
        kette.Start();
        Bild();
    }
    void Fuelle() { foreach (var w in new List<string>(vorrat.Keys)) vorrat[w] = (vorrat[w].mag, Mathf.Min(waffen[w].reserve * 3, vorrat[w].res + waffen[w].mag)); }
    float Z() => (float)zufall.NextDouble();
    static float Flach(Vector3 a, Vector3 b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));
    // alt = Ort vor diesem Schritt
    void Bild() => horde.spieler = new SpielerBild { ort = ort, auge = ort + new Vector3(0, 1.62f, 0), tempo = (ort - alt) * 60, lebt = leben > 0 };

    public Bilanz Spiele(float hoechstens = 400)
    {
        while (kette.Laeuft && B.zeit < hoechstens)
        {
            B.zeit += DT;
            Denke();
            Bild();
            plan.Schritt(DT, horde.Lebende, ort);
            if (mast.Schritt(DT)) foreach (var h in horde.alle.ToArray()) if (h.lebt && Flach(h.ort, new Vector3()) < mast.Weite) Treffe(h, mast.Schaden, Zone.Rumpf, false, h.ort);
            horde.Schritt(DT);
            if (Environment.GetEnvironmentVariable("NACHT_SPUR") != null && (int)(B.zeit * 60) % 60 == 0) Console.WriteLine($"          {B.zeit:0} s {kette.Aktuell?.werte.id} {ort.x:0.0}|{ort.z:0.0} Leben {leben:0} Horde {horde.Lebende} nah {horde.Naechster:0.0} {waffe} {vorrat[waffe]} aus {ausdauer:0.0}");
            foreach (var h in horde.alle) B.haenger = Mathf.Max(B.haenger, h.haengt);
            B.gleichzeitig = Mathf.Max(B.gleichzeitig, horde.Lebende);
            horde.alle.RemoveAll(h => !h.lebt);
            if (leben <= 0) kette.Scheitere("tod");
            kette.Tick(DT);
        }
        if (Environment.GetEnvironmentVariable("NACHT_LOG") != null && !B.geschafft) Console.WriteLine($"        Ende {B.grund}: Spieler {ort.x:0.0}|{ort.z:0.0}, {horde.Lebende} leben, nächster {horde.Naechster:0.0} m, Waffe {waffe} {vorrat[waffe]}, Ziel {kette.ziele.Find(q => q.stand == Zielkette.Stand.Gescheitert)?.werte.id}, {B.zeit:0} s");
        B.leben = leben;
        B.welle = plan.welle;
        return B;
    }
    void Treffe(Infiziertenhirn h, float n, Zone z, bool ich, Vector3 richtung)
    {
        horde.Treffer(h, n, z, ich, richtung);
        if (h.lebt) return;
        B.tote++;
        if (Z() < werte.basis.drop) Fuelle(); // Kiste: gleich aufgehoben
    }

    // ---------- Der Bot ----------
    void Denke()
    {
        laeuft = Flach(ort, alt) > .02f;
        alt = ort;
        benutzt = false;
        if (leben <= 0) return;
        seitTreffer += DT;
        if (seitTreffer > S.regenDelay) leben = Mathf.Min(S.hp, leben + S.regen * DT);
        Infiziertenhirn best = null;
        float nah = 40;
        foreach (var h in horde.alle)
        {
            if (!h.lebt || h.lage == Infiziertenlage.Lauert) continue;
            float d = Flach(h.ort, ort) * (h == ziel ? .75f : 1);
            if (d < nah && insel.Sicht(ort + new Vector3(0, 1.62f, 0), h.ort + new Vector3(0, 1.3f, 0))) { nah = d; best = h; }
        }
        if (best != ziel) { ziel = best; zielt = 0; }
        zielt += DT;
        float weit = ziel != null ? Flach(ziel.ort, ort) : 99;
        if (!k.laeuftNur) Schiesse(weit);
        if (k.steht) return;
        // Wohin?
        var z = kette.Aktuell;
        Vector3 hin = ort;
        if (z != null)
        {
            var w = z.werte;
            float bestes = 1e9f;
            foreach (var q in kette.ziele)
            {   // die nächste offene Batterie zuerst
                if (q.stand != Zielkette.Stand.Aktiv || q.werte.optional || !Stelle(q.werte.ort, out var p, out _)) continue;
                float d = Flach(p, ort);
                if (d < bestes) { bestes = d; hin = p; w = q.werte; }
            }
            bool da = kette.ImOrt(ort, w);
            benutzt = w.typ == "benutzen" && da && weit > 5;
            if (da && w.typ is "benutzen" or "halten" || w.typ == "zeit" && w.dann != "erreichen" && bestes < 5) hin = ort;
        }
        weg.Setze(hin);
        weg.Schritt(6000);
        var v = new Vector3();
        if (Flach(hin, ort) > .4f && weg.Weiter(ort, out var marke, out _)) v = marke - ort;
        // Ausweichen: von sechzehn Richtungen die mit der besten Lücke, ein Stück zum Ziel hin und nicht ans Wasser gedrängt
        bool eng = false;
        foreach (var h in horde.alle) if (h.lebt && Flach(h.ort, ort) < 4.5f) eng = true;
        if (!benutzt && eng)
        {
            v.y = 0;
            if (v.magnitude > .01f) v = v * (1 / v.magnitude);
            float zug = z != null && z.werte.id == "boot" ? 5 : 1.5f, note = -1e9f;
            var wahl = new Vector3();
            for (int i = 0; i < 16; i++)
            {
                var r = new Vector3(Mathf.Sin(i * Mathf.PI / 8), 0, Mathf.Cos(i * Mathf.PI / 8));
                var p = ort + r * 1.8f;
                if (!insel.boden.Gerade(ort, p) && insel.boden.Frei(ort)) continue;
                float wert = Vector3.Dot(r, v) * zug - Mathf.Max(0, p.magnitude - 31) * .8f;
                foreach (var h in horde.alle) if (h.lebt) wert -= Mathf.Max(0, 4.5f - Flach(h.ort, p)) + Mathf.Max(0, 3 - Flach(h.ort, ort + r * .7f)) * 1.5f;
                if (wert > note) { note = wert; wahl = r; }
            }
            v = wahl;
        }
        v.y = 0;
        if (benutzt || v.magnitude < .1f) { ausdauer = Mathf.Min(1, ausdauer + DT / 9); return; }
        bool rennt = ausdauer > .02f && (ziel == null || weit > 16 || weit < 2.5f || k.laeuftNur);
        ausdauer = Mathf.Clamp01(ausdauer + (rennt ? -DT / S.stamina : DT / (S.stamina * 1.5f)));
        float tempo = S.speed * .93f * (rennt ? S.sprint : 1);
        v = v * (tempo * DT / v.magnitude);
        var n = new Vector3(ort.x + v.x, ort.y, ort.z + v.z);
        foreach (var p in new[] { n, new Vector3(n.x, ort.y, ort.z), new Vector3(ort.x, ort.y, n.z) })
        {
            var (frei, h) = insel.Boden(p.x, p.z, .33f);
            bool besetzt = false;
            foreach (var g in horde.alle) if (g.lebt && Flach(g.ort, p) < .6f && Flach(g.ort, p) < Flach(g.ort, ort)) besetzt = true;
            if (!frei || h > .35f || besetzt) continue;
            ort = p;
            break;
        }
        if ((taste -= DT) <= 0) { taste = .4f; horde.Hoere(ort, rennt ? 9 : 4, Seite.Spieler); }
    }
    void Schiesse(float weit)
    {
        schuss -= DT;
        if (lade > 0) { if ((lade -= DT) <= 0) { var (m, rest) = vorrat[waffe]; int n = Mathf.Min(waffen[waffe].mag - m, rest); vorrat[waffe] = (m + n, rest - n); } return; }
        var W = waffen[waffe];
        if (vorrat[waffe].mag == 0)
        {
            if (weit < 5 && waffe == "gewehr" && vorrat["schrotflinte"].mag > 0) { waffe = "schrotflinte"; schuss = .5f; return; }
            if (vorrat[waffe].res > 0) { lade = W.perShell ? W.reload * W.mag : W.reload; return; }
            foreach (var w in vorrat.Keys) if (vorrat[w].mag + vorrat[w].res > 0) { waffe = w; schuss = .5f; return; }
            return;
        }
        if (waffe != "gewehr" && weit > 9 && vorrat["gewehr"].mag + vorrat["gewehr"].res > 0) { waffe = "gewehr"; schuss = .5f; return; }
        if (weit > 25 && vorrat[waffe].mag < W.mag * .4f && vorrat[waffe].res > 0) { lade = W.reload; return; }
        if (ziel == null || zielt < k.reaktion || schuss > 0 || weit > 32) return;
        schuss = 60 / Mathf.Min(W.rpm, waffe == "pistole" ? 260 : 420); // Feuerstöße statt Dauerfeuer
        vorrat[waffe] = (vorrat[waffe].mag - 1, vorrat[waffe].res);
        B.schuesse++;
        horde.Hoere(ort, 60, Seite.Spieler);
        float p = k.ziel * Mathf.Clamp(1.15f - weit / 45, .3f, 1) * (laeuft ? .75f : 1); // im Laufen ungenauer
        var r = (ziel.ort - ort) * (1 / Mathf.Max(.1f, weit));
        for (int i = 0; i < Mathf.Max(1, W.pellets) && ziel.lebt; i++)
            if (Z() < p) Treffe(ziel, W.dmg * (waffe == "schrotflinte" && weit > 8 ? .6f : 1), Z() < .12f ? Zone.Kopf : Z() < .3f ? Zone.Bein : Zone.Rumpf, true, r);
    }

    // ---------- Schnittstellen ----------
    bool IHordenwelt.Sicht(Vector3 a, Vector3 b) => insel.Sicht(a, b);
    void IHordenwelt.Greift(Infiziertenhirn wer) { }
    void IHordenwelt.Trifft(Infiziertenhirn wer, float schaden) { leben -= schaden; B.schaden += schaden; seitTreffer = 0; }
    void IHordenwelt.Laut(Infiziertenhirn wer, string art) { if (art == "schrei") B.schreie++; }
    bool Zielkette.IWelt.Spieler(out Vector3 o, out float l) { o = ort; l = leben; return leben > 0; }
    int Zielkette.IWelt.Lebend(string tag) { int n = 0; foreach (var h in laeufer) if (h.lebt) n++; return n; }
    bool Zielkette.IWelt.Begleiter(string wer, out Vector3 o) { o = default; return false; }
    bool Zielkette.IWelt.Haelt(ZielWerte z) => benutzt && kette.ImOrt(ort, z);
    bool Stelle(string name, out Vector3 o, out float r)
    {
        foreach (var z in insel.d["ziele"]) if ((string)z["id"] == name) { o = new Vector3((float)z["ort"][0], 0, (float)z["ort"][2]); r = (float)z["radius"]; return true; }
        o = default;
        r = 2;
        return false;
    }
    bool Zielkette.IWelt.Ort(string name, out Vector3 o, out float r) => Stelle(name, out o, out r);
}
