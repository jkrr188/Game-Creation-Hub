// Der Wechsel zu Retro und zurück: Jede Fläche muss danach wieder genau ihre Originale tragen, und kein Original darf sich verändert haben.
//   dotnet run -c Release --project unity/werkzeuge/stiltest
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class Los
{
    static int fehler;
    static void Pruefe(bool ok, string was) { Console.WriteLine((ok ? "ok     " : "FEHLER ") + was); if (!ok) fehler++; }

    static readonly Shader LIT = new("HDRP/Lit"), SCHICHT = new("HDRP/LayeredLit"), GLAS = new("HDRP/Unlit"), RETRO = new("Basis/StilRetro"), BODEN = new("Basis/StilRetroGelaende"), GELAENDE = new("HDRP/TerrainLit");

    static Material Stoff(string name, Shader s, bool klar = false)
    {
        var m = new Material(s) { name = name, enableInstancing = true };
        m.SetFloat("_SurfaceType", klar ? 1 : 0);
        m.SetFloat("_AlphaCutoffEnable", name.Length % 2);
        m.SetFloat("_BaseColorMap", 0);
        m.shaderKeywords = new[] { "_NORMALMAP" };
        return m;
    }
    static T Flaeche<T>(params Material[] m) where T : Renderer, new() => new() { stoffe = m };

    static int Main()
    {
        // So groß wie der Freeride-Park: 34.826 Pflanzen, mit allen Detailstufen und Schattenstufen rund 84.000 Flächen
        const int ZAHL = 84000;
        var zufall = new Random(7);
        var stoffe = Enumerable.Range(0, 120).Select(i => Stoff("stoff" + new string('x', i % 5) + i, i % 10 == 0 ? SCHICHT : i % 10 == 1 ? GLAS : LIT, i % 10 == 2)).ToArray();
        Material Einer() => stoffe[zufall.Next(stoffe.Length)];
        var alle = new List<Renderer>();
        for (int i = 0; i < ZAHL; i++) alle.Add(i % 50 == 0 ? Flaeche<SkinnedMeshRenderer>(Einer()) : i % 3 == 0 ? Flaeche<MeshRenderer>(Einer(), Einer()) : Flaeche<MeshRenderer>(Einer()));
        alle.Add(Flaeche<ParticleSystemRenderer>(stoffe[0]));
        alle.Add(Flaeche<MeshRenderer>(null, stoffe[3]));
        var soll = alle.ToDictionary(r => r, r => r.stoffe.ToArray());
        var abdruck = stoffe.ToDictionary(m => m, m => m.Abdruck());
        var boden = new Terrain { materialTemplate = new Material(GELAENDE) { name = "Boden" } };
        var bodenAlt = boden.materialTemplate;
        Terrain.activeTerrains = new[] { boden };

        var tausch = new Stil.StoffTausch(new Material(RETRO), new Material(BODEN));
        var figuren = new HashSet<Renderer>(alle.Where((_, i) => i % 50 == 0));
        int gefragt = 0;
        bool Figur(Renderer r) { gefragt++; return figuren.Contains(r); }
        void Hin() { foreach (var r in alle) tausch.Hin(r, Figur); tausch.GelaendeHin(); }
        void Zurueck() { foreach (var r in alle) tausch.Zurueck(r); tausch.GelaendeZurueck(); }
        bool Echt() => alle.All(r => r.stoffe.Length == soll[r].Length && r.stoffe.Zip(soll[r]).All(p => ReferenceEquals(p.First, p.Second)));
        bool Unberuehrt() => stoffe.All(m => m.Abdruck() == abdruck[m]);
        void Null() { Shader.namen = Renderer.geholt = Renderer.gesetzt = gefragt = 0; }
        string Zaehler() => $"{Renderer.geholt} gelesen, {Renderer.gesetzt} gesetzt, {gefragt} Figur-Fragen, {Shader.namen} Shadernamen";

        Null(); Hin(); Console.WriteLine($"Hin:     {Zaehler()}");
        Pruefe(Shader.namen < 1000, "Shadernamen nur je Material gelesen, nicht je Fläche");
        Pruefe(alle.OfType<MeshRenderer>().SelectMany(r => r.stoffe).All(m => m is null || m.shader == RETRO || m.shader == GLAS || m.GetFloat("_SurfaceType") > .5f), "alles Undurchsichtige ist Retro, Glas bleibt");
        Pruefe(figuren.All(r => r.stoffe.All(m => m.shader != RETRO || m.GetFloat("_StilFigur") == 1)), "Figuren haben ihre eigene Fassung");
        Null(); Hin();
        Pruefe(Renderer.gesetzt == 0 && gefragt == 0, $"zweites Nachsehen fasst nichts an ({Zaehler()})");
        Null(); Zurueck(); Console.WriteLine($"Zurück:  {Zaehler()}");
        Pruefe(Echt(), "jede Fläche trägt wieder genau ihre Originale");
        Pruefe(Unberuehrt(), "kein Original wurde verändert");
        Pruefe(ReferenceEquals(boden.materialTemplate, bodenAlt) && boden.basemapDistance == 1000, "Gelände wie vorher");

        // Unterbrochen: auf halbem Weg wieder zurück
        for (int i = 0; i < alle.Count / 2; i++) tausch.Hin(alle[i], Figur);
        Zurueck();
        Pruefe(Echt(), "halber Wechsel und zurück");

        // Das Spiel greift während Retro ein
        tausch.Auffrischen(); Hin();
        var eigen = alle.OfType<MeshRenderer>().Where(r => r.stoffe.Length == 1 && r.stoffe[0].shader == RETRO).Take(40).ToArray();
        foreach (var r in eigen.Take(20)) { var k = r.material; Pruefe2(k, r); }
        foreach (var r in eigen.Skip(20)) { r.stoffe = new[] { stoffe[13] }; soll[r] = new[] { stoffe[13] }; }
        void Pruefe2(Material k, Renderer r) { if (!ReferenceEquals(tausch.Original(k), soll[r][0])) fehler++; }
        var geklont = Flaeche<MeshRenderer>(eigen[0].stoffe[0], stoffe[23]);
        alle.Add(geklont); soll[geklont] = new[] { soll[eigen[0]][0], stoffe[23] };
        tausch.Hin(geklont, Figur);
        Zurueck();
        Pruefe(Echt(), "renderer.material, neue Stoffe und kopierte Flächen während Retro finden zurück");

        // Zwischen zwei Wechseln ändert das Spiel Originale: Farbe neu, eines wird Glas, eines verschwindet
        stoffe[13].SetFloat("_AlphaCutoff", .77f); stoffe[14].SetFloat("_SurfaceType", 1);
        foreach (var r in alle) if (r.stoffe.Contains(stoffe[15])) { r.stoffe = r.stoffe.Select(m => ReferenceEquals(m, stoffe[15]) ? stoffe[16] : m).ToArray(); soll[r] = r.stoffe.ToArray(); }
        UnityEngine.Object.Destroy(stoffe[15]);
        foreach (int i in new[] { 13, 14 }) abdruck[stoffe[i]] = stoffe[i].Abdruck();
        tausch.Auffrischen(); Hin();
        Pruefe(tausch.Kopie(stoffe[13], false).GetFloat("_AlphaCutoff") == .77f, "geänderte Werte kommen in der Kopie an");
        Pruefe(ReferenceEquals(tausch.Kopie(stoffe[14], false), stoffe[14]) && !alle.Any(r => r.stoffe.Any(m => m is not null && m.tot)), "durchsichtig gewordenes bleibt, nichts Gelöschtes im Bild");
        for (int i = 0; i < 6; i++) { Zurueck(); tausch.Auffrischen(); Hin(); }
        int zahl = tausch.Zahl;
        Zurueck();
        Pruefe(Echt() && Unberuehrt(), "nach acht Wechseln immer noch genau die Originale");
        Pruefe(zahl <= stoffe.Length * 2, $"die Zahl der Kopien wächst nicht ({zahl})");

        var uhr = System.Diagnostics.Stopwatch.StartNew(); Hin(); double hin = uhr.Elapsed.TotalMilliseconds; uhr.Restart(); Zurueck();
        Console.WriteLine($"Nur der eigene Code, ohne Unitys Anteil: hin {hin:0.0} ms, zurück {uhr.Elapsed.TotalMilliseconds:0.0} ms für {alle.Count} Flächen");
        Console.WriteLine(fehler == 0 ? "ALLES GRÜN" : $"ROT: {fehler} Fehler");
        return fehler == 0 ? 0 : 1;
    }
}
