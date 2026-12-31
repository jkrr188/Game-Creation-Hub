using System;
using System.Collections.Generic;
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
        public bool faehrt, pause;
        public float prog, seite, x, z, yaw, zeit, gesamt, rundenzeit, flow, flowHoechst;
        public int runde, stuerze, perfekt, whips;
        public Gegenueber[] gegner;
    }
    [Serializable] class Gegenueber { public float prog, seite, gesamt, zielzeit; public int runde; public bool imZiel; }

    /// Wartet, bis die richtige Szene geladen ist
    static Verlauf weiter;

    partial void Weiterfahren(ref Lauf auftrag)
    {
        if (!probe && !vorfuehren)
        {
            HubWeiter.Sichern = Verlaufen;
            // K.o., Sturmfront, Geist und die Ergebnisseite wären nach dem Neuladen weg: erst mit F9
            HubWeiter.VonSelbst = () => rennen == null || imMenue || rennen.phase != Phase.Ziel && rennen.lauf.modus is Modus.Frei or Modus.Rennen;
        }
        if (auftrag != null || !HubWeiter.Hole(out weiter)) return;
        auftrag = Kampagne.Finde(weiter.id) ?? (Array.Exists(Strecken.Szenen, s => s.id == weiter.strecke) ? Freifahrt(weiter.strecke) : null);
    }

    object Verlaufen()
    {
        if (rennen == null || imMenue || bot != null || laedt != null || rennen.phase == Phase.Ziel) return null;
        var (x, z, yaw) = b.Halt;
        return new Verlauf
        {
            id = rennen.lauf.id, strecke = T.id, faehrt = (rennen.phase == Phase.Fahrt || rennen.zeit > 0) && rennen.lauf.modus is Modus.Frei or Modus.Rennen,
            pause = menue.seite is Menue.Seite.Pause or Menue.Seite.Einstellungen or Menue.Seite.Garage, seite = b.Seite, rundenzeit = b.rundenzeit, flow = rennen.flow.wert, flowHoechst = rennen.flow.hoechst, perfekt = rennen.flow.perfekt, whips = rennen.flow.whips,
            prog = b.prog, x = x, z = z, yaw = yaw, zeit = rennen.zeit, gesamt = b.gesamt, runde = b.runde, stuerze = b.stuerze,
            gegner = feld == null ? null : feld.alle.ConvertAll(r => new Gegenueber { prog = r.b.prog, seite = r.b.Seite, gesamt = r.b.gesamt, runde = r.b.runde, imZiel = r.imZiel, zielzeit = r.zielzeit }).ToArray(),
        };
    }

    partial void SetzeEin()
    {
        if (weiter == null || rennen == null || T.id != weiter.strecke) return; // andere Strecke: erst nach dem Szenenwechsel
        var v = weiter;
        weiter = null;
        if (rennen.lauf.id != v.id) return;
        if (v.pause) menue.Oeffne(Menue.Seite.Pause);
        if (!v.faehrt) return;
        Aufreihen(v);
        b.gesamt = v.gesamt;
        b.rundenzeit = v.rundenzeit;
        b.stuerze = v.stuerze;
        rennen.zeit = v.zeit;
        rennen.flow.Setze(v.flow, v.flowHoechst, v.perfekt, v.whips);
        if (feld != null && v.gegner != null)
            for (int i = 0; i < feld.alle.Count && i < v.gegner.Length; i++)
            {
                var (r, g) = (feld.alle[i], v.gegner[i]);
                r.b.gesamt = g.gesamt;
                r.imZiel = g.imZiel;
                r.zielzeit = g.zielzeit;
            }
        rennen.ZaehlePlatz();
        vor = nun = bild = Lage.Von(b);
        kam.Springe(bild, b.yaw);
    }

    /// Alle zurück auf die Strecke, der Vorderste zuerst. Jeder bleibt hinter dem vor ihm, auch wenn beide vor demselben Sprung neu anfahren
    void Aufreihen(Verlauf v)
    {
        const float LUECKE = 4;
        var alle = new List<(float prog, Action<float> setze, Fahrwerk f)> { (v.prog, vorn => b.Fortsetzen(v.prog, v.runde, v.x, v.z, v.yaw, v.seite, vorn), b) };
        if (feld != null && v.gegner != null)
            for (int i = 0; i < feld.alle.Count && i < v.gegner.Length; i++)
            {
                var (f, g) = (feld.alle[i].b, v.gegner[i]);
                alle.Add((g.prog, vorn => f.Fortsetzen(g.prog, g.runde, 0, 0, 0, g.seite, vorn), f));
            }
        alle.Sort((p, q) => q.prog.CompareTo(p.prog));
        // Bis die Ampel grün ist, stehen alle. Dann hat jeder den Schwung, den er für den nächsten Sprung braucht
        bool wartet = rennen.phase == Phase.Start;
        var schwung = new List<(Fahrwerk f, float tempo, float gas)>();
        float vorn = float.MaxValue;
        foreach (var (_, setze, f) in alle)
        {
            setze(vorn);
            vorn = f.prog - LUECKE;
            if (!wartet) continue;
            schwung.Add((f, f.tempo, f.gas));
            f.tempo = f.hv = f.gas = 0;
        }
        if (!wartet) return;
        var r = rennen;
        Action los = null;
        los = () =>
        {
            r.Los -= los;
            if (r.zeit != v.zeit) return; // inzwischen neu gestartet
            foreach (var (f, tempo, gas) in schwung) { f.tempo = f.hv = tempo; f.gas = gas; }
        };
        r.Los += los;
    }
}
