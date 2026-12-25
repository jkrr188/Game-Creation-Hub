using System;
using Basis.Hub;
using Mx;
using UnityEngine;
using Kampagne = Mx.Kampagne;

/// Weiterfahren nach dem Neuladen mit F8: gleiches Event, gleiche Stelle, gleiche Runde, gleiche Rennzeit.
/// Rennen starten mit einer kurzen Ampel und Schwung, alle Fahrer stehen, wo sie waren. K.o., Sturmfront und Geist beginnen von vorn:
/// Dort zählt die ganze Fahrt
public partial class Motocross
{
    [Serializable] class Verlauf
    {
        public string id, strecke;
        public bool faehrt;
        public float prog, x, z, yaw, zeit, gesamt;
        public int runde, stuerze;
        public Gegenueber[] gegner;
    }
    [Serializable] class Gegenueber { public float prog, gesamt, zielzeit; public int runde; public bool imZiel; }

    /// Wartet, bis die richtige Szene geladen ist
    static Verlauf weiter;

    partial void Weiterfahren(ref Lauf auftrag)
    {
        if (!probe && !vorfuehren) HubWeiter.Sichern = Verlaufen;
        if (auftrag != null || !HubWeiter.Hole(out weiter)) return;
        auftrag = Kampagne.Finde(weiter.id) ?? (Array.Exists(Strecken.Szenen, s => s.id == weiter.strecke) ? Freifahrt(weiter.strecke) : null);
    }

    object Verlaufen()
    {
        if (rennen == null || imMenue || bot != null || laedt != null || rennen.phase == Phase.Ziel) return null;
        var (x, z, yaw) = b.Halt;
        return new Verlauf
        {
            id = rennen.lauf.id, strecke = T.id, faehrt = rennen.phase == Phase.Fahrt && rennen.lauf.modus is Modus.Frei or Modus.Rennen,
            prog = b.prog, x = x, z = z, yaw = yaw, zeit = rennen.zeit, gesamt = b.gesamt, runde = b.runde, stuerze = b.stuerze,
            gegner = feld == null ? null : feld.alle.ConvertAll(r => new Gegenueber { prog = r.b.prog, gesamt = r.b.gesamt, runde = r.b.runde, imZiel = r.imZiel, zielzeit = r.zielzeit }).ToArray(),
        };
    }

    partial void SetzeEin()
    {
        if (weiter == null || rennen == null || T.id != weiter.strecke) return; // andere Strecke: erst nach dem Szenenwechsel
        var v = weiter;
        weiter = null;
        if (!v.faehrt || rennen.lauf.id != v.id) return;
        b.Fortsetzen(v.prog, v.runde, v.x, v.z, v.yaw);
        b.gesamt = v.gesamt;
        b.stuerze = v.stuerze;
        rennen.zeit = v.zeit;
        if (feld != null && v.gegner != null)
            for (int i = 0; i < feld.alle.Count && i < v.gegner.Length; i++)
            {
                var (r, g) = (feld.alle[i], v.gegner[i]);
                r.b.Fortsetzen(g.prog, g.runde, 0, 0, 0);
                r.b.gesamt = g.gesamt;
                r.imZiel = g.imZiel;
                r.zielzeit = g.zielzeit;
            }
        vor = nun = bild = Lage.Von(b);
        kam.Springe(bild, b.yaw);
    }
}
