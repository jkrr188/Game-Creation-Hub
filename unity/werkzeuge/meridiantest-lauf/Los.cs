using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Spiele.Meridian;
using Spiele.Meridian.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Spielt ganze Partien durch den echten Ablauf, mit Übergabe, Kampf, Zurücknehmen, Speichern und Laden, und prüft nach jeder Tat, ob Figuren und Farben zum Spielstand passen.
/// Aufruf: dotnet run -c Release [-- partien | affe | &lt;Ordner&gt;]. Mit Ordner schreibt es dazu feste Szenen als Datei, die szene.py mit Blender zeichnet.
/// </summary>
static class Los
{
    static int fehler; static Spiel spiel;
    static void Pruefe(bool gut, string was) { if (!gut && fehler++ < 25) Console.WriteLine("FALSCH: " + was); }
    static void Laufe(float sek, float dt = 1 / 30f) { for (float t = 0; t < sek; t += dt) Motor.Bild(dt); }
    static T Feld<T>(object o, string name) => (T)o.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).GetValue(o);

    static void Main(string[] args)
    {
        string hier = AppContext.BaseDirectory; while (!Directory.Exists(Path.Combine(hier, "unity/GameCreationHub"))) hier = Path.GetDirectoryName(hier);
        Resources.Ordner = Path.Combine(hier, "unity/GameCreationHub/Assets/Spiele/meridian/Resources"); Directory.CreateDirectory(Application.persistentDataPath);
        foreach (string f in Directory.GetFiles(Application.persistentDataPath)) File.Delete(f);
        Szene(); var uhr = System.Diagnostics.Stopwatch.StartNew(); Laufe(1f); Console.WriteLine("Aufbau samt erster Sekunde " + uhr.ElapsedMilliseconds + " ms"); spiel = Spiel.Da; VisualElement w0 = Oberflaeche.Da.dokument.rootVisualElement.Alle().First(v => v.ClassListContains("meridian")); w0.resolvedStyle.width = 1920; w0.resolvedStyle.height = 1080;
        for (int g = 0; g < Welt.Zahl; g++) { Vector2 p = Erde.Da.Platz(g, 0); Pruefe(Erde.Da.Boden(p) > .04f, "Hauptplatz im Meer: " + Welt.Name(g)); }
        string nur = args.Length > 0 ? args[0] : ""; if (nur != "" && nur != "partien" && nur != "affe") { Szenen(nur); return; }
        Umkehrung(); Klicks();
        if (nur != "affe")
        {
            Oberflaeche.Selbst = true;
            Partie("vier Menschen", new Partie(), 21); Partie("Teams mit Computern", new Partie { teams = true, wer = new[] { 0, 2, 0, 3 } }, 22); Partie("sechs", new Partie { name = new string[6], wer = new[] { 0, 1, 2, 3, 0, 2 } }, 23); Partie("zwei, flache Karte", new Partie { name = new string[2], wer = new[] { 0, 0 } }, 24, true); Partie("allein gegen drei, Weltherrschaft", new Partie { wer = new[] { 0, 3, 2, 3 }, sterne = 0 }, 25);
        }
        if (nur != "partien") { Oberflaeche.Selbst = false; for (uint i = 1; i <= 4; i++) Affe(i); }
        Console.WriteLine("Töne: " + string.Join(", ", Klang.gespielt.OrderBy(k => k.Key).Select(k => k.Key + " " + k.Value))); Console.WriteLine("Nie zu hören: " + string.Join(", ", Enum.GetValues<Ton>().Where(t => !Klang.gespielt.ContainsKey(t))));
        Console.WriteLine(fehler + Debug.fehler == 0 ? "ALLES GUT" : "ROT: " + (fehler + Debug.fehler) + " Fehler"); Environment.Exit(fehler + Debug.fehler == 0 ? 0 : 1);
    }

    static GameObject Muster(string name) { var g = new GameObject(name) { modell = name, activeSelf = false }; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = new[] { Katalog.Da.lack[0] }; return g; }
    static Material Stoff(string n) => new Material { name = n };

    static void Szene()
    {
        var k = new GameObject("Kamera"); Camera.main = k.AddComponent<Camera>(); k.transform.position = new Vector3(0, 0, -15.2f);
        var s = new GameObject("Spiel"); var kat = s.AddComponent<Katalog>();
        for (int i = 0; i < 6; i++) kat.lack[i] = Stoff("Lack" + i); kat.lackFrei = Stoff("Lack-1");
        kat.soldat = Muster("soldat"); kat.panzer = Muster("panzer"); kat.laeufer = Muster("laeufer"); kat.bunker = Muster("bunker"); kat.hauptstadt = Muster("hauptstadt"); kat.flugzeug = Muster("flugzeug"); kat.vulkan = Muster("vulkan"); kat.wuerfel = Muster("wuerfel");
        kat.land = Stoff("land"); kat.meer = Stoff("meer"); kat.kante = Stoff("kante"); kat.nacht = Stoff("nacht"); kat.band = Stoff("band"); kat.funken = Stoff("funken"); kat.wirbel = Stoff("wirbel"); kat.messing = Stoff("messing");
        kat.gestell = new GameObject("Gestell").transform; kat.sonnenarm = new GameObject("Sonnenarm").transform; kat.himmel = new GameObject("Himmel").AddComponent<UnityEngine.Rendering.Volume>();
        s.AddComponent<Oberflaeche>(); s.AddComponent<Erde>(); s.AddComponent<Armeen>(); s.AddComponent<Schlacht>(); s.AddComponent<Spiel>(); k.AddComponent<Weltkamera>();
    }

    static void Umkehrung()
    {
        var z = new System.Random(3);
        for (int i = 0; i < 20000; i++)
        {
            float t = i % 3 == 0 ? 0 : i % 3 == 1 ? 1 : (float)z.NextDouble(), l = -169f + 358f * (float)z.NextDouble(), b = -86f + 172f * (float)z.NextDouble();
            Gestalt.Umkehrung(Gestalt.Ort(l, b, .05f, t), t, out float l2, out float b2);
            Pruefe(Math.Abs(Mathf.DeltaAngle(l, l2)) * Math.Cos(b * Math.PI / 180) < .05 && Math.Abs(b - b2) < .05, "Umkehrung bei t " + t + ": " + l + "/" + b + " wird " + l2 + "/" + b2);
        }
    }

    /// <summary>Trifft die Maus auf dem Bild des Hauptplatzes wirklich dieses Gebiet, auf Globus und Karte?</summary>
    static void Klicks()
    {
        Spielstand s = Spiel.Schauwelt(11, 12); foreach (var p in s.spieler) p.wer = 0;
        spiel.ProbeStand(s); int gut = 0;
        for (int g = 0; g < Welt.Zahl; g++)
        {
            spiel.Blick.Setze(new Vector2(Erde.Da.Platz(g, 0).x + 8, Erde.Da.Platz(g, 0).y * .8f), false); Laufe(.1f);
            Vector3 p = Camera.main.WorldToViewportPoint(Erde.Da.Ort(g)); int t = Erde.Da.GebietUnter(Camera.main.ScreenPointToRay(new Vector3(p.x * 1920, p.y * 1080))); Pruefe(t == g, "Klick auf dem Globus trifft statt " + Welt.Name(g) + " " + (t < 0 ? "nichts" : Welt.Name(t))); if (t == g) gut++;
        }
        spiel.Blick.Setze(default, true); Laufe(.2f);
        for (int g = 0; g < Welt.Zahl; g++)
        {
            Vector3 p = Camera.main.WorldToViewportPoint(Erde.Da.Ort(g)); int t = Erde.Da.GebietUnter(Camera.main.ScreenPointToRay(new Vector3(p.x * 1920, p.y * 1080))); Pruefe(t == g, "Klick auf der Karte trifft statt " + Welt.Name(g) + " " + (t < 0 ? "nichts" : Welt.Name(t))); if (t == g) gut++;
            Pruefe(p.x > .01f && p.x < .99f && p.y > .06f && p.y < .99f, Welt.Name(g) + " liegt auf der Karte außerhalb des Bilds: " + p.x.ToString("0.00") + "/" + p.y.ToString("0.00"));
        }
        Console.WriteLine("Klicks: " + gut + " von " + 2 * Welt.Zahl + " richtig");
    }

    static void Passt(string wo)
    {
        Spielstand s = spiel.Stand; if (s == null) return;
        var trupps = (Array)typeof(Armeen).GetField("trupps", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(Armeen.Da);
        for (int g = 0; g < Welt.Zahl; g++)
        {
            object t = trupps.GetValue(g); int n = Feld<int>(t, "truppen"), b = Feld<int>(t, "besitzer"); Gebiet x = s.gebiete[g];
            Pruefe(n == x.truppen && b == x.besitzer && Feld<bool>(t, "bunker") == x.bunker, wo + ": " + Welt.Name(g) + " zeigt " + n + " von " + b + ", richtig " + x.truppen + " von " + x.besitzer);
            Pruefe(x.truppen == 0 || Armeen.Da.Figuren(g).Count > 0, wo + ": " + Welt.Name(g) + " hat keine Figuren");
        }
    }

    static void Partie(string name, Partie p, uint keim, bool karte = false)
    {
        spiel.Beginne(p, keim); Time.timeScale = 6f; Laufe(.5f); if (karte) { while (spiel.Blick.Rollt) Laufe(.1f); spiel.Blick.Rolle(true); Oberflaeche.Da.Flach(true); }
        var z = new Zufall(keim); int taten = 0, zurueck = 0, geladen = 0, still = 0, bilder = 0; string marke = "";
        while (spiel.Stand != null && spiel.Stand.sieger < 0)
        {
            Spielstand s = spiel.Stand; string m = s.verlauf.Count + "/" + s.phase + "/" + s.vorrat + "/" + s.gebiete.Sum(g => g.truppen); if (m != marke) { marke = m; still = 0; } else if (++still > 3000) { Pruefe(false, name + " bleibt stehen: Runde " + s.runde + " Phase " + s.phase + " beschäftigt " + spiel.Beschaeftigt + ", " + s.chronik.Last()); break; }
            if (!spiel.Beschaeftigt && !s.Dran.Computer)
            {
                Passt(name + " nach Tat " + taten);
                if (taten % 11 == 10 && zurueck <= taten / 11) { if (spiel.ProbeZurueck()) zurueck++; taten++; Motor.Bild(1 / 30f); continue; }
                if (s.runde == 3 && geladen == 0) { geladen++; string v = JsonUtility.ToJson(s); spiel.ProbeFort(); Time.timeScale = 6f; Pruefe(JsonUtility.ToJson(spiel.Stand) == v, name + ": Laden ergibt einen anderen Stand"); Motor.Bild(1 / 30f); continue; }
                taten++; spiel.ProbeTat(Bot.Naechste(s, z));
            }
            else if (taten % 7 == 3 && Schlacht.Da.Laeuft) Schlacht.Da.Abkuerzen = true;
            Motor.Bild(1 / 30f); bilder++;
        }
        Time.timeScale = 1f; int runde = spiel.Stand?.runde ?? 0, sieger = spiel.Stand?.sieger ?? -1; for (int i = 0; i < 40 && !Oberflaeche.Da.Gesperrt; i++) Laufe(1f); Pruefe(Oberflaeche.Da.Gesperrt, name + ": Siegerseite fehlt");
        var lauf = spiel.ProbeZeitraffer(); spiel.StartCoroutine(lauf); Laufe(28f); Pruefe(Oberflaeche.Da.Gesperrt, name + ": nach dem Zeitraffer fehlt die Siegerseite"); Passt(name + " nach dem Zeitraffer");
        Console.WriteLine(name + ": Sieger " + sieger + " nach " + runde + " Runden, " + taten + " Taten, " + zurueck + "x zurück, " + geladen + "x geladen, etwa " + (bilder / 30f * 6f / 60f).ToString("0") + " Minuten Film, Objekte " + GameObject.welt.Count(g => g.transform.parent != null));
    }

    static bool Offen(VisualElement v) { for (; v != null; v = v.parent) if (v.ClassListContains("aus") || v.ClassListContains("gesperrt")) return false; return true; }

    /// <summary>Drückt blind Knöpfe, Tasten und Gebiete, wie es kein Mensch täte. Danach muss sich die Partie noch zu Ende spielen lassen.</summary>
    static void Affe(uint keim)
    {
        spiel.Beginne(new Partie { wer = new[] { 0, 0, 1, 0 } }, keim); Laufe(4f); Time.timeScale = 2f; var z = new System.Random((int)keim); var tasten = new[] { KeyCode.Space, KeyCode.Return, KeyCode.M, KeyCode.C, KeyCode.Z, KeyCode.Escape, KeyCode.Alpha1, KeyCode.LeftArrow }; int klicks = 0, titel = 0; var spur = new Queue<string>();
        try
        {
            for (int i = 0; i < 2500; i++)
            {
                double w = z.NextDouble();
                if (w < .45 && spiel.Stand != null)
                {
                    int g = z.Next(Welt.Zahl); if (z.Next(2) == 0) { var eig = spiel.Stand.Eigene(spiel.Stand.amZug).ToList(); if (eig.Count > 0) { g = eig[z.Next(eig.Count)]; if (z.Next(2) == 0) g = Welt.Nachbarn[g][z.Next(Welt.Nachbarn[g].Length)]; } }
                    Vector3 p = Camera.main.WorldToViewportPoint(Erde.Da.Ort(g)); Input.mousePosition = new Vector3(p.x * 1920, p.y * 1080); int t = z.Next(8) == 0 ? 1 : 0; spur.Enqueue("Maus " + t + " " + Welt.Name(g)); Input.jetzt[t] = Input.unten[t] = true; Motor.Bild(1 / 30f); Input.unten[t] = false; Input.auf[t] = true; klicks++;
                }
                else if (w < .85)
                {
                    var k = Oberflaeche.Da.dokument.rootVisualElement.Alle().OfType<Button>().Where(Offen).ToList(); if (k.Count > 0) { Button b = k[z.Next(k.Count)]; string t = string.Join(" ", b.Alle().OfType<Label>().Select(l => l.text)); if (t.Contains("Titelbild") && z.Next(4) > 0) continue; spur.Enqueue("Knopf " + t); b.Druecke(); }
                }
                else { Input.Taste = tasten[z.Next(tasten.Length)]; spur.Enqueue("Taste " + Input.Taste); }
                if (spiel.Stand == null) titel++; while (spur.Count > 12) spur.Dequeue();
                for (int n = z.Next(1, 12); n > 0; n--) Motor.Bild(1 / 30f); if (!spiel.Beschaeftigt) Passt("Affe " + keim + " Schritt " + i);
            }
        }
        catch (Exception e) { fehler++; Console.WriteLine("ABSTURZ im Affen " + keim + ": " + e + "\n  davor: " + string.Join(" | ", spur)); return; }
        Oberflaeche.Selbst = true; int r = spiel.Stand?.runde ?? 0; if (spiel.Stand == null) { spiel.Beginne(new Partie(), keim); Laufe(4f); }
        Oberflaeche.Da.Schliesse(); Time.timeScale = 6f; var zu = new Zufall(keim); int still = 0; string marke = "";
        while (spiel.Stand.sieger < 0 && still < 4000) { Spielstand s = spiel.Stand; string m = s.verlauf.Count + "/" + s.phase + "/" + s.vorrat + "/" + s.gebiete.Sum(g => g.truppen); if (m == marke) still++; else { still = 0; marke = m; } if (!spiel.Beschaeftigt && !s.Dran.Computer) { Passt("nach Affe " + keim); spiel.ProbeTat(Bot.Naechste(s, zu)); } Motor.Bild(1 / 30f); }
        Pruefe(spiel.Stand.sieger >= 0, "nach Affe " + keim + " bleibt die Partie stehen, Phase " + spiel.Stand.phase + " beschäftigt " + spiel.Beschaeftigt + "\n  davor: " + string.Join(" | ", spur)); Time.timeScale = 1f; Oberflaeche.Selbst = false;
        Console.WriteLine("Affe " + keim + ": " + klicks + " Klicks auf die Erde, " + titel + " Schritte im Titel, Runde " + r + " erreicht, danach zu Ende gespielt");
    }

    // ---------- Szenen für Blender ----------

    static void Szenen(string ziel)
    {
        Directory.CreateDirectory(ziel); Oberflaeche ui = Oberflaeche.Da;
        Spielstand s = null; for (uint k = 1; k < 1500 && s == null; k++) { Spielstand v = Spiel.Schauwelt(k, 16); if (v.sieger < 0 && v.amZug == 0 && Enumerable.Range(0, 4).All(i => v.Anzahl(i) > 6)) { s = v; Console.WriteLine("Schauwelt " + k); } } // eine Partie, in der noch alle gut im Rennen sind
        string[] namen = { "Jonas", "Mama", "Papa", "Lena" }; for (int i = 0; i < 4; i++) { s.spieler[i].wer = 0; s.spieler[i].name = namen[i]; } s.sterneZumSieg = 3; s.spieler[0].sterne = 1; s.spieler[2].sterne = 2;
        Laufe(1f); Halte(ziel, "titel");
        spiel.ProbeStand(s); Laufe(3f); Halte(ziel, "spiel");
        spiel.Blick.Blick(Erde.Da.Platz(Welt.Finde("mitteleuropa"), 0), 1f); Laufe(3f); Halte(ziel, "nah"); spiel.Blick.Loese();
        spiel.ProbeStand(s, true); Laufe(2f); Halte(ziel, "karte");
        spiel.ProbeStand(s); Laufe(1f); spiel.Blick.Rolle(true); Laufe(1.0f); Halte(ziel, "rollt");
        Spielstand a = JsonUtility.FromJson<Spielstand>(JsonUtility.ToJson(s)); a.phase = Phase.Angreifen; a.vorrat = 0; int von = -1, nach = -1; float best = -1;
        foreach (int g in a.Eigene(a.amZug).ToList()) foreach (int x in Welt.Nachbarn[g]) { if (a.Unser(a.amZug, x)) continue; float w = (a.gebiete[x].besitzer >= 0 ? 10 : 0) + (Welt.Weg(g, x) == -1 ? 3 : 0) - Welt.Winkel(g, x) * .1f; if (w > best) { best = w; von = g; nach = x; } }
        Console.WriteLine($"Angriff von {Welt.Name(von)} ({a.gebiete[von].besitzer}) nach {Welt.Name(nach)} ({a.gebiete[nach].besitzer}), am Zug {a.amZug}, Grund: {a.Grund(Aktion.Stuerme(von, nach))}"); a.gebiete[von].truppen = 14; a.gebiete[nach].truppen = 8; spiel.ProbeStand(a); Laufe(.5f); spiel.Blick.Zeige(Erde.Da.Platz(von, 0)); Laufe(2f); spiel.ProbeKlick(von); Laufe(.7f); spiel.ProbeKlick(nach); Laufe(1f); Halte(ziel, "angriff");
        spiel.ProbeTat(Aktion.Stuerme(von, nach)); Console.WriteLine("läuft " + Schlacht.Da.Laeuft + " beschäftigt " + spiel.Beschaeftigt); Laufe(2.3f); Halte(ziel, "kampf"); Laufe(1.6f); Halte(ziel, "kampf2");
        a = JsonUtility.FromJson<Spielstand>(JsonUtility.ToJson(s)); a.lage = Weltlage.Sturm; a.lageOrt = new[] { 7, 8 }; a.sonne = 100; spiel.ProbeStand(a); spiel.Blick.Setze(new Vector2(-35, 35), false); Laufe(3f); Halte(ziel, "sturm");
        Console.WriteLine("Szenen in " + ziel + (Resources.Fehlt.Count > 0 ? ", Bilder fehlen: " + string.Join(", ", Resources.Fehlt) : ""));
    }

    /// <summary>Alle sichtbaren Netze und Modelle, die Kamera und die Anzeigen dieses Augenblicks.</summary>
    static void Halte(string ziel, string name)
    {
        using var f = new BinaryWriter(File.Create(Path.Combine(ziel, name + ".szene"))); void V(Vector3 v) { f.Write(v.x); f.Write(v.y); f.Write(v.z); } void L(Transform t) { V(t.position); V(t.right * t.lossyScale.x); V(t.up * t.lossyScale.y); V(t.forward * t.lossyScale.z); }
        L(Camera.main.transform); f.Write(Camera.main.fieldOfView); f.Write(Erde.Da.SonnenLaenge); L(Katalog.Da.gestell); L(Katalog.Da.sonnenarm);
        var bilder = GameObject.welt.Where(g => g.activeInHierarchy && g.GetComponent<MeshRenderer>() is MeshRenderer r && r.enabled).ToList(); var modelle = bilder.Where(g => g.modell != null).ToList(); var netze = bilder.Where(g => g.modell == null && g.GetComponent<MeshFilter>()?.sharedMesh?.v.Length > 0 && g.GetComponent<MeshRenderer>().sharedMaterial != null).ToList();
        f.Write(modelle.Count); foreach (var g in modelle) { f.Write(g.modell); f.Write(g.GetComponent<MeshRenderer>().sharedMaterial.name); L(g.transform); }
        f.Write(netze.Count);
        foreach (var g in netze)
        {
            Mesh m = g.GetComponent<MeshFilter>().sharedMesh; var r = g.GetComponent<MeshRenderer>(); f.Write(g.name); L(g.transform); f.Write(m.v.Length); foreach (var v in m.v) V(v); foreach (var v in m.n.Length == m.v.Length ? m.n : m.v) V(v); foreach (var u in m.u.Length == m.v.Length ? m.u : new Vector2[m.v.Length]) { f.Write(u.x); f.Write(u.y); }
            int teile = Math.Min(m.t.Count, r.sharedMaterials.Length); f.Write(teile);
            for (int i = 0; i < teile; i++)
            {
                Material s = r.sharedMaterials[i]; f.Write(s.name); var w = new Dictionary<int, object>(s.w); if (r.block.TryGetValue(-1, out var b)) foreach (var x in b) w[x.Key] = x.Value; if (r.block.TryGetValue(i, out b)) foreach (var x in b) w[x.Key] = x.Value;
                Color C(string n) => w.TryGetValue(Shader.PropertyToID(n), out var o) ? o is Color c ? c : o is Vector4 v ? new Color(v.x, v.y, v.z, v.w) : Color.white : Color.white; float F(string n, float sonst) => w.TryGetValue(Shader.PropertyToID(n), out var o) && o is float x ? x : sonst;
                Color g1 = C("_BaseColor"), g2 = w.ContainsKey(Shader.PropertyToID("_EmissiveColor")) ? C("_EmissiveColor") : Color.clear, g3 = C("_Farbe"); foreach (Color c in new[] { g1, g2, g3 }) { f.Write(c.r); f.Write(c.g); f.Write(c.b); f.Write(c.a); }
                f.Write(F("_Nits", 100)); f.Write(F("_Muster", 0)); f.Write(F("_Finster", 0)); f.Write(m.t[i].Length); foreach (int x in m.t[i]) f.Write(x);
            }
        }
        var h = new StringBuilder(); foreach (VisualElement v in Oberflaeche.Da.dokument.rootVisualElement.kinder) v.Schreibe(h); Directory.CreateDirectory(Path.Combine(ziel, "roh")); File.WriteAllText(Path.Combine(ziel, "roh", name + ".html"), h.ToString());
    }
}
