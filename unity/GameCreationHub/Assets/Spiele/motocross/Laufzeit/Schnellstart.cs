using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using Basis.Hub;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Kampagne = Mx.Kampagne;

/// Schneller Start: Gelände, Bewuchs und Rillen rechnen im Hintergrund, während Unity noch die Szene von der Platte holt.
/// Ist beim Start schon klar, wohin es geht (-strecke, -event, Prüfung im Hub, Weiterfahren nach F8), wird die erste Szene gar nicht erst aufgebaut.
/// Eine Zeile „LADEN …“ im Log sagt, wo die Zeit hinging
public partial class Motocross
{
    // ---------- Vorrechnen ----------
    sealed class Vorarbeit { public string id; public long ms; public Task<(Strecke T, Relief R)> arbeit; }
    static Vorarbeit vorarbeit;

    /// So früh wie möglich. Läuft in jedem Spiel der Sammlung, tut aber nur etwas, wenn die erste Szene eine von Motocross ist
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    static void Frueh()
    {
        vorarbeit = null;
        ersteSzene = true;
        if (Application.isEditor) return;
        string pfad = SceneUtility.GetScenePathByBuildIndex(0);
        var info = Array.Find(Strecken.Szenen, s => s.szene == pfad);
        if (info == null) return;
        zeiten.Append(FormattableString.Invariant($"Unity bereit {Time.realtimeSinceStartup:0.0} s"));
        Rechnet(Bestellt() ?? info.id);
    }
    /// Strecke und Relief sind reine Rechnung ohne Unity-Objekte. Jede Vorarbeit gilt für genau einen Aufbau: In das Relief graben sich Spuren
    static void Rechnet(string id)
    {
        if (vorarbeit?.id == id) return;
        var v = vorarbeit = new Vorarbeit { id = id };
        v.arbeit = Task.Run(() =>
        {
            var u = Stopwatch.StartNew();
            var t = new Strecke(id);
            var r = new Relief(t);
            v.ms = u.ElapsedMilliseconds;
            return (t, r);
        });
    }
    partial void Vorrechnen(string id) => Rechnet(id);
    partial void Vorgerechnet(ref Strecke t, ref Relief r)
    {
        var v = vorarbeit;
        vorarbeit = null;
        zeiten.Append(FormattableString.Invariant($" · Szene da {Time.realtimeSinceStartup:0.0} s"));
        teil.Restart();
        if (v == null || v.id != Strecken.Aktiv) return;
        try { (t, r) = v.arbeit.GetAwaiter().GetResult(); }
        catch (Exception e) { Debug.LogWarning("Vorrechnen: " + e.Message); return; } // dann rechnet Awake selbst
        zeiten.Append($" · Boden {v.ms} ms nebenher");
    }

    // ---------- Gleich in die richtige Szene ----------
    static bool ersteSzene;
    static bool ImProgramm(string id) => Array.Find(Strecken.Szenen, s => s.id == id) is { } info && SceneUtility.GetBuildIndexByScenePath(info.szene) >= 0;
    /// Strecke, die der Aufruf verlangt, in derselben Reihenfolge wie in Beginne. null = keine, dann kommt das Menü
    static string Bestellt()
    {
        string id = HubWeiter.Sieh(out Verlauf v) ? v.strecke : null;
        id ??= Kampagne.Finde(Arg("-event") ?? "")?.strecke;
        if (id == null && Arg("-strecke") is { } wo && Array.Exists(Strecken.Szenen, s => s.id == wo)) id = wo;
        if (id == null && HubPruefung.Szene is { } szene && ImProgramm(szene)) id = szene;
        if (id == null && HubPruefung.Aktiv) id = Strecken.Park.id;
        return id != null && ImProgramm(id) ? id : null;
    }
    /// Nur in der allerersten Szene. Was dort zu tun ist, fragt Beginne in der richtigen Szene noch einmal
    partial void Umleiten(ref bool weg)
    {
        bool erste = ersteSzene;
        ersteSzene = false;
        if (!erste || Application.isEditor || Bestellt() is not { } ziel || ziel == strecke) return;
        weg = true;
        enabled = false;
        if (!probe) gewechselt = true; // Ladebild, bis die ersten Bilder stehen
        SceneManager.LoadScene(Strecken.Info(ziel).szene);
    }

    // ---------- Wo die Zeit hingeht ----------
    static readonly StringBuilder zeiten = new();
    static readonly Stopwatch teil = new();
    /// Zeit seit der letzten Marke
    partial void Marke(string name)
    {
        zeiten.Append($" · {name} {teil.ElapsedMilliseconds} ms");
        teil.Restart();
    }
    partial void Aufgebaut() => StartCoroutine(ErstesBild());
    IEnumerator ErstesBild()
    {
        yield return null;
        yield return null; // -batchmode kennt kein WaitForEndOfFrame
        Debug.Log($"LADEN {T.id}: {zeiten} · bis nach dem ersten Bild {teil.ElapsedMilliseconds} ms, {Time.realtimeSinceStartup.ToString("0.0", CultureInfo.InvariantCulture)} s seit dem Start");
        zeiten.Clear();
    }
}
