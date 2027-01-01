using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

/// Alle erfundenen Personen. Je Einsatz fest gemischt: Wer neu anfängt, trifft dieselben Leute wieder.
/// Wer in einem geschafften Einsatz gestorben ist, kommt in späteren nicht mehr vor
public class MenschKartei
{
    class Datei { public string funkWer; public MenschPerson[] menschen, fest; public string[][] ohne, funk; }
    /// Liegt als JSON im Benutzerordner, bei Prüfungen nur im Speicher
    class Stand
    {
        public List<string> tote = new();
        /// Liste zum letzten Zwischenstand
        public string mission;
        public List<MenschEintrag> liste = new();
    }

    const int GENUG = 60, MERKEN = 40;
    readonly Datei d;
    readonly List<MenschPerson> stapel = new();
    readonly HashSet<string> vergeben = new();
    int naechster, ersatz;
    string mission = "";

    static Stand stand;
    static bool standFest;
    readonly string pfad;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Zuruecksetzen() => stand = null;

    MenschKartei(Datei d, bool speichern)
    {
        this.d = d;
        if (speichern) pfad = Path.Combine(Application.persistentDataPath, "haeuserkampf-menschen.json");
        if (stand != null && standFest == speichern) return;
        standFest = speichern;
        try { if (pfad != null && File.Exists(pfad)) stand = JsonConvert.DeserializeObject<Stand>(File.ReadAllText(pfad)); else stand = null; }
        catch (Exception e) { Debug.LogWarning("MENSCHEN Stand unlesbar, es geht von vorn los: " + e.Message); stand = null; }
        stand ??= new Stand();
        stand.tote ??= new();
        stand.liste ??= new();
    }
    public static MenschKartei Lade(bool speichern)
    {
        var t = Resources.Load<TextAsset>("Wucht/menschen");
        if (!t) { Debug.LogError("MENSCHEN Resources/Wucht/menschen.json fehlt"); return null; }
        var d = JsonConvert.DeserializeObject<Datei>(t.text);
        return new MenschKartei(d, speichern);
    }

    public string FunkWer => d.funkWer;
    public string[] Funk(int nr) => d.funk[nr % d.funk.Length];
    public int Funkzahl => d.funk.Length;

    // ---------- Austeilen ----------
    /// liste = wer in diesem Einsatz schon gestorben ist (ab Zwischenstand)
    public void Mische(string mission, List<MenschEintrag> liste)
    {
        this.mission = mission;
        stapel.Clear();
        vergeben.Clear();
        naechster = ersatz = 0;
        foreach (var e in liste) vergeben.Add(e.name);
        // Reichen die Übrigen nicht mehr, kommen die ältesten zurück
        if (d.menschen.Length - stand.tote.Count < GENUG && stand.tote.Count > MERKEN) stand.tote.RemoveRange(0, stand.tote.Count - MERKEN);
        foreach (var p in d.menschen) if (!stand.tote.Contains(p.name)) stapel.Add(p);
        int saat = 17;
        foreach (char c in mission) saat = saat * 31 + c;
        var z = new System.Random(saat);
        for (int i = stapel.Count - 1; i > 0; i--)
        {
            int j = z.Next(i + 1);
            (stapel[i], stapel[j]) = (stapel[j], stapel[i]);
        }
    }
    public MenschPerson Naechster(string tag)
    {
        if (!string.IsNullOrEmpty(tag))
            foreach (var p in d.fest) if (p.mission == mission && p.tag == tag && vergeben.Add(p.name)) return p;
        while (naechster < stapel.Count)
        {
            var p = stapel[naechster++];
            if (vergeben.Add(p.name)) return p;
        }
        return Ersatz();
    }
    /// Mehr Gegner als Geschichten: neuer Name, fast leere Akte
    MenschPerson Ersatz()
    {
        int n = d.menschen.Length;
        for (; ; )
        {
            int i = ersatz++;
            string vor = d.menschen[(i * 7 + 3) % n].name, nach = d.menschen[(i * 7 + 14 + i / n) % n].name;
            string name = vor[..vor.IndexOf(' ')] + nach[nach.IndexOf(' ')..];
            if (!vergeben.Add(name) && i < 4 * n) continue;
            var o = d.ohne[i % d.ohne.Length];
            return new MenschPerson { name = name, alter = 20 + i * 17 % 37, leben = o[0], kurz = o[1] };
        }
    }

    // ---------- Merken ----------
    public List<MenschEintrag> Gemerkte(string mission) => stand.mission == mission ? new List<MenschEintrag>(stand.liste) : new List<MenschEintrag>();
    public void Merke(string mission, List<MenschEintrag> liste)
    {
        stand.mission = mission;
        stand.liste = new List<MenschEintrag>(liste);
        Sichere();
    }
    /// Einsatz geschafft: Diese Leute gibt es nicht mehr
    public void Begrabe(IEnumerable<string> namen)
    {
        foreach (string n in namen) if (!stand.tote.Contains(n)) stand.tote.Add(n);
        stand.mission = null;
        stand.liste = new();
        Sichere();
    }
    void Sichere()
    {
        if (pfad == null) return;
        try { File.WriteAllText(pfad, JsonConvert.SerializeObject(stand)); }
        catch (Exception e) { Debug.LogWarning("MENSCHEN Stand nicht gespeichert: " + e.Message); }
    }
}
