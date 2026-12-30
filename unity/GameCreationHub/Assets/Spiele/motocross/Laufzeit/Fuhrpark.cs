using System;
using Mx;
using UnityEngine;

/// Hängt am Motorrad und macht daraus eines der Bikes aus Mx.Bikes samt Tuning-Teilen: blendet Baugruppen ein und aus und tauscht Stoffe.
/// Gefüllt von Editor/MotocrossFuhrpark.cs, die Baugruppen baut unity/werkzeuge/motocross-bike. Kopien (Gegner, Geist) nehmen ihren Fuhrpark mit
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

    public string[] ids;
    public Faerbe[] faerben;
    public Stueck[] stuecke;
    public Tausch[] tausche;
    public GameObject staender;
    /// Blauer Rauch der Zweitakter, steht am Ende des Auspuffs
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
    }
    /// mitDekor bleibt für alte Aufrufe: Nummern sind jetzt Teil des Dekorbilds, die Gegner bekommen ein eigenes
    public void Setze(string bike, bool mitDekor = true) => Setze(bike, null);
    public void Aufbocken(bool an) { if (staender && staender.activeSelf != an) staender.SetActive(an); }

    static string Art(Aufbau a, Steck s) => a?.Hol(s)?.id is { Length: > 0 } id ? id : SERIE;
    static bool Passt(Stueck s, string bike, Aufbau a) =>
        (s.bikes.Length == 0 || Array.IndexOf(s.bikes, bike) >= 0) && (s.arten.Length == 0 || Array.IndexOf(s.arten, Art(a, s.steck)) >= 0);
}
