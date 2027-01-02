using System;
using Mx;
using UnityEngine;

/// Hängt am Motorrad und macht daraus eines der Bikes aus Mx.Bikes samt Tuning-Teilen: blendet Baugruppen ein und aus und tauscht Stoffe.
/// Gefüllt von Editor/MotocrossFuhrpark.cs, die Baugruppen baut Assets/Spiele/motocross/Modellbau~. Kopien (Gegner, Geist) nehmen ihren Fuhrpark mit
public class Fuhrpark : MonoBehaviour
{
    [Serializable] public class Stoffsatz { public Material[] m; }
    /// je[i] = Stoffe dieses Teils für ids[i]
    [Serializable] public class Faerbe { public Renderer r; public Stoffsatz[] je; }
    /// Sichtbar nur bei diesen Bikes (leer = alle) und nur, wenn im Steckplatz eines dieser Teile sitzt (leer = egal)
    [Serializable] public class Stueck { public GameObject o; public string[] bikes; public Steck steck; public string[] arten; }
    /// Sitzt im Steckplatz dieses Teil, bekommt das Netz an dieser Stelle einen anderen Stoff
    [Serializable] public class Tausch { public Renderer r; public int platz; public Steck steck; public string art; public Material m; }

    const string SERIE = "serie";
    /// So heißen die groben Netze, die nur Schatten werfen (MotocrossFuhrpark.Schattennetz). Wer am Schatten des Bikes dreht, geht über Wirf: Einfach „aus“ gestellt, stünden sie sichtbar im Bild
    public const string SCHATTEN = "Schattennetz";
    public static bool NurSchatten(Renderer r) => r.name == SCHATTEN;
    public static void Wirf(Renderer r, bool an)
    {
        if (NurSchatten(r)) r.forceRenderingOff = !an;
        else r.shadowCastingMode = an ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    public string[] ids;
    public Faerbe[] faerben;
    public Stueck[] stuecke;
    public Tausch[] tausche;
    public GameObject staender;
    /// Matte und Erde unter dem Bike, nur in der Werkstatt
    public Mx.Boxenplatz platz;
    /// Rauch am Ende des Auspuffs (Rauche)
    public ParticleSystem qualm;

    /// a == null heißt Serie
    public void Setze(string bike, Aufbau a)
    {
        int i = Array.IndexOf(ids, bike);
        if (i < 0) return;
        foreach (var s in stuecke) if (s.o) s.o.SetActive(Passt(s, bike, a));
        foreach (var f in faerben) if (f.r) f.r.sharedMaterials = f.je[i].m;
        foreach (var t in tausche)
        {
            if (!t.r || Art(a, t.steck) != t.art) continue;
            var m = t.r.sharedMaterials;
            m[t.platz] = t.m;
            t.r.sharedMaterials = m;
        }
        Stil.Schalter.Melde(gameObject);
        zweitakt = Array.Find(Bikes.Alle, b => b.id == bike) is { motor: MotorArt.Zweitakt };
    }

    /// Zweitakter verbrennen Öl mit: blaue Fahne, beim Gasgeben unten herum am dichtesten. Der Viertakter flimmert unter Last nur ganz leicht,
    /// nimmt man bei hoher Drehzahl das Gas weg, pufft es ein paar Mal (zu hören ist das schon in Basis/Ton/MotorKlang.cs)
    const float LEERLAUF = 5, UNTER_GAS = 34, VIERTAKT = 7, PUFFT = .55f, PUFFER = 9;
    /// Deckung am dichtesten Punkt. Über .2 sieht man einzelne Wattebälle statt einer Fahne
    static readonly Color OEL = new(.80f, .88f, 1, .19f), HEISS = new(1, .96f, .90f, .06f), PUFF = new(.62f, .60f, .58f, .13f);
    /// Ein Knall schiebt so viele Teilchen hintereinander heraus
    const int WOLKE = 4;
    bool zweitakt;
    float gasVorher, schub, naechster;
    public void Rauche(float gas, float drehzahl, bool an, float dt)
    {
        if (!qualm) return;
        var e = qualm.emission;
        var h = qualm.main;
        e.enabled = an;
        if (zweitakt) { h.startColor = OEL; e.rateOverTime = LEERLAUF + UNTER_GAS * gas * Mathf.Lerp(1, .45f, drehzahl); return; }
        h.startColor = HEISS;
        e.rateOverTime = VIERTAKT * gas;
        gasVorher = Mathf.Max(gas, gasVorher - dt * 3); // so viel Gas lag eben noch an
        if (gas > .2f) schub = 0;
        else if (gasVorher > .7f && drehzahl > .45f) (schub, gasVorher) = (PUFFT, 0);
        if (schub <= 0 || !an) return;
        schub -= dt;
        naechster -= dt;
        if (naechster > 0) return;
        naechster = UnityEngine.Random.Range(.5f, 1.6f) / PUFFER;
        for (int i = 0; i < WOLKE; i++)
            qualm.Emit(new ParticleSystem.EmitParams { startColor = PUFF, startLifetime = UnityEngine.Random.Range(.3f, .6f), startSize = UnityEngine.Random.Range(.16f, .34f) }, 1);
    }
    /// Kopien (Gegner, Geist) ruft niemand mit Rauche: Beim Neustart mitten in der Fahrt übernähmen sie den laufenden Rauch und qualmten das ganze Rennen
    public void OhneRauch() { if (qualm) qualm.gameObject.SetActive(false); }
    /// mitDekor bleibt für alte Aufrufe: Nummern sind jetzt Teil des Dekorbilds, die Gegner bekommen ein eigenes
    public void Setze(string bike, bool mitDekor = true) => Setze(bike, null);
    public void Aufbocken(bool an) { if (staender && staender.activeSelf != an) staender.SetActive(an); }

    /// Meter, ab denen die mittlere und die ferne Stufe reichen. Gegner sind nur zum Anfassen nah fein: Am Start stehen fünf nebeneinander
    const float MITTEL = 9, FERN = 30, GEGNER_MITTEL = 2.6f, GEGNER_FERN = 14;
    /// Gilt bei 60° Sichtfeld und der LOD-Einstellung des Spiels (Basis/Editor/Stimmung.cs: 1,5)
    const float LOD_GRUND = 1.5f, BILDHOEHE = 1.1547f;
    /// sicht = Einstellung „Sichtweite“ (Guete.cs senkt damit den LOD-Bias für alles): Das eigene Bike behält seine Meter, sonst fehlen aus der Nähe die Tuning-Teile. mittel = eigene Meter bis zur mittleren Stufe
    public static void Stufen(LODGroup g, bool gegner, float sicht = 1, float mittel = 0)
    {
        if (!g || g.lodCount < 3) return;
        var l = g.GetLODs();
        float Ab(float meter) => g.size * LOD_GRUND * sicht / (BILDHOEHE * meter);
        l[0].screenRelativeTransitionHeight = Mathf.Min(.98f, Ab(mittel > 0 ? mittel : gegner ? GEGNER_MITTEL : MITTEL));
        l[1].screenRelativeTransitionHeight = Mathf.Min(.9f, Ab(gegner ? GEGNER_FERN : FERN));
        g.SetLODs(l);
    }

    static string Art(Aufbau a, Steck s) => a?.Hol(s)?.id is { Length: > 0 } id ? id : SERIE;
    static bool Passt(Stueck s, string bike, Aufbau a) =>
        (s.bikes.Length == 0 || Array.IndexOf(s.bikes, bike) >= 0) && (s.arten.Length == 0 || Array.IndexOf(s.arten, Art(a, s.steck)) >= 0);
}
