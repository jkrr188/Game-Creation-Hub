using System;
using UnityEngine;

/// Hängt am Motorrad und macht daraus eines der Bikes aus Mx.Bikes: blendet Motor und Auspuff ein und tauscht die Farben.
/// Gefüllt von Editor/MotocrossFuhrpark.cs. Kopien (Gegner, Geist) nehmen ihren Fuhrpark mit
public class Fuhrpark : MonoBehaviour
{
    [Serializable] public class Stoffsatz { public Material[] m; }
    /// je[i] = Stoffe dieses Teils für ids[i]
    [Serializable] public class Faerbe { public Renderer r; public Stoffsatz[] je; }
    /// Sichtbar nur bei diesen Bikes
    [Serializable] public class Teil { public GameObject o; public string[] bikes; }

    public string[] ids;
    public Faerbe[] faerben;
    public Teil[] teile;
    /// Startnummern und Aufkleber: Die Gegner haben eigene
    public GameObject[] dekor;
    public GameObject staender;
    /// Blauer Rauch der Zweitakter, steht am Ende des Auspuffs
    public ParticleSystem qualm;

    public void Setze(string id, bool mitDekor = true)
    {
        int i = Array.IndexOf(ids, id);
        if (i < 0) return;
        foreach (var t in teile) t.o.SetActive(Array.IndexOf(t.bikes, id) >= 0);
        foreach (var f in faerben) f.r.sharedMaterials = f.je[i].m;
        foreach (var d in dekor) d.SetActive(mitDekor);
        Stil.Schalter.Melde(gameObject);
    }
    public void Aufbocken(bool an) { if (staender && staender.activeSelf != an) staender.SetActive(an); }
}
