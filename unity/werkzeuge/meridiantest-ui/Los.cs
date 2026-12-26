using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Spiele.Meridian;
using Spiele.Meridian.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Stellt alle Anzeigen mit echten Spielständen nach und schreibt je Szene den Elementbaum. Aufruf: dotnet run -c Release -- &lt;Zielordner&gt; [Breite Höhe]</summary>
static class Los
{
    static string ziel;
    static Oberflaeche o;
    static readonly List<string> szenen = new List<string>();
    static int fehler;
    static float breite = 1920, hoehe = 1080;

    static VisualElement Grund => o.dokument.rootVisualElement.kinder[0];
    static void Pruefe(bool gut, string was) { if (!gut) { fehler++; Console.WriteLine("FALSCH: " + was); } }

    static void Ruf(string name, params object[] a)
    {
        var m = typeof(Oberflaeche).GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        if (m == null) throw new Exception("Methode fehlt: " + name);
        m.Invoke(o, a);
    }

    static void Uhr(float s) { for (float t = 0; t < s; t += 0.02f) { Time.unscaledTime += 0.02f; Plan.Schritt(); Ruf("Update"); Input.Taste = KeyCode.None; } }

    /// <summary>Lässt eine Coroutine so viele Sekunden laufen. true = sie ist fertig.</summary>
    static bool Lauf(Stack<IEnumerator> s, float sek)
    {
        for (float t = 0; t < sek && s.Count > 0; t += 0.02f)
        {
            while (s.Count > 0) { if (!s.Peek().MoveNext()) { s.Pop(); continue; } if (s.Peek().Current is IEnumerator tief) { s.Push(tief); continue; } break; }
            Time.unscaledTime += 0.02f; Plan.Schritt();
        }
        return s.Count == 0;
    }

    static void Halte(string name, string hintergrund)
    {
        var b = new StringBuilder();
        foreach (VisualElement v in o.dokument.rootVisualElement.kinder) v.Schreibe(b);
        File.WriteAllText(Path.Combine(ziel, name + ".html"), b.ToString());
        szenen.Add(name + " " + hintergrund);
    }

    static VisualElement Mit(string text) => Grund.Alle().Last(v => (v as Label)?.text == text).parent;
    static void Klick(string text) { VisualElement v = Mit(text); if (v is Button b) b.Druecke(); else { while (v != null) { v.Sende(new ClickEvent()); v = v.parent; break; } } }

    static Spielstand Spiel(uint keim, string[] namen, int[] wer, bool teams, int runden, int sterne = 3, Phase halt = Phase.Verstaerken)
    {
        var s = Spielstand.Neu(keim, namen, wer, teams, sterne, true, true, out _);
        var z = new Zufall(keim + 5);
        for (int i = 0; i < 20000 && s.sieger < 0 && !(s.runde >= runden && s.phase == halt && wer[s.amZug] == 0); i++)
        {
            Aktion a = Bot.Naechste(s, z);
            if (s.Tue(a).Count == 0 && a.tat != Tat.Weiter) s.Tue(Aktion.Weiter());
        }
        return s;
    }

    // ---------- Kameras zu den beiden Entwurfsbildern ----------
    static Vector3 Ort(int g) => new Vector3(WeltDaten.Laenge[g], WeltDaten.Breite[g], 0);
    static Vector3 Kugel(int g)
    {
        double lo = (WeltDaten.Laenge[g] - 11) * Math.PI / 180, la = WeltDaten.Breite[g] * Math.PI / 180, b0 = 12 * Math.PI / 180;
        double x = Math.Cos(la) * Math.Sin(lo), y = Math.Sin(la) * Math.Cos(b0) - Math.Cos(la) * Math.Cos(lo) * Math.Sin(b0), z = Math.Sin(la) * Math.Sin(b0) + Math.Cos(la) * Math.Cos(lo) * Math.Cos(b0);
        return new Vector3((float)x, (float)y, (float)z);
    }
    static readonly Camera globusKamera = new Camera { Bild = p => { double k = 1322 / (3.2 - p.z); return new Vector3((float)((800 + p.x * k * 1.0) / 1600), (float)(1 - (449 - p.y * k) / 900), p.z > 0.36 ? 1 : -1); } };
    static readonly Camera kartenKamera = new Camera { Bild = p =>
    {
        double la = p.y * Math.PI / 180, lo = (p.x - 10.5) * Math.PI / 180; if (lo > Math.PI) lo -= 2 * Math.PI; if (lo < -Math.PI) lo += 2 * Math.PI;
        double t = Math.Asin(Math.Sqrt(3) / 2 * Math.Sin(la)), t2 = t * t, t6 = t2 * t2 * t2, y = t * (1.340264 - 0.081106 * t2 + t6 * (0.000893 + 0.003796 * t2)), x = 2 * Math.Sqrt(3) * lo * Math.Cos(t) / (3 * (9 * 0.003796 * t6 * t2 + 7 * 0.000893 * t6 + 3 * -0.081106 * t2 + 1.340264));
        double n = -y / 1.3173, f = 1 - 0.1627 * n;
        return new Vector3((float)((800 + x / 2.706 * 800 / f) / 1600), (float)(1 - (449 + 344 * n / f) / 900), 1);
    } };

    static void Feldbild(string name, Spielstand s, bool karte = false, bool zurueck = true)
    {
        o.Spielansicht(true);
        o.Flach(karte);
        o.Aktualisiere(s, zurueck, true);
        if (karte) o.Marken(s, Ort, null, kartenKamera); else o.Marken(s, Kugel, null, globusKamera);
        Halte(name, karte ? "karte" : "globus");
    }

    static int Main(string[] arg)
    {
        ziel = arg[0];
        Directory.CreateDirectory(ziel);
        if (arg.Length > 2) { breite = float.Parse(arg[1]); hoehe = float.Parse(arg[2]); }
        Resources.Ordner = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../GameCreationHub/Assets/Spiele/meridian/Resources"));
        Screen.width = (int)breite; Screen.height = (int)hoehe;
        float mass = (float)Math.Pow(2, 0.5 * Math.Log2(breite / 1920) + 0.5 * Math.Log2(hoehe / 1080));
        RuntimePanelUtils.Mass = mass;
        o = new Oberflaeche();
        Ruf("Awake"); Ruf("Start");
        Grund.resolvedStyle.width = breite / mass; Grund.resolvedStyle.height = hoehe / mass;
        Aussicht();

        // Ereignisse mitschreiben
        var log = new List<string>();
        o.NeuesSpiel += p => log.Add("NeuesSpiel " + p.wer.Length); o.Gewollt += a => log.Add("Gewollt " + a.tat + " " + a.von + " " + a.nach + " " + a.anzahl + " " + a.karte + " " + a.spieler);
        o.KarteGewaehlt += k => log.Add("Karte " + k); o.BunkerModus += b => log.Add("Bunker " + b); o.Rueckgaengig += () => log.Add("Zurueck"); o.KarteUmschalten += () => log.Add("Umschalten"); o.ZeigeGebiet += g => log.Add("Zeige " + g);
        o.ZumTitel += () => log.Add("Titel"); o.Fortsetzen += () => log.Add("Fortsetzen"); o.ZeitrafferGewuenscht += () => log.Add("Zeitraffer"); o.Beenden += () => log.Add("Beenden"); o.Abgebrochen += () => log.Add("Abgebrochen");
        void Kam(string was) { Pruefe(log.Contains(was), "erwartet „" + was + "“, kam: " + string.Join(" | ", log)); log.Clear(); }

        // Titel
        var partie = new Partie();
        o.Titel(false, partie); Halte("01-titel", "raum");
        o.Titel(true, partie); Halte("02-titel-fortsetzen", "raum");
        Klick("Neue Partie"); Halte("03-aufbau-4", "raum");
        Klick("6"); partie.name[1] = "Maximilian Anna"; partie.wer[4] = 2; partie.wer[5] = 3; partie.teams = true; Ruf("MaleAufbau"); Halte("04-aufbau-6-teams", "raum");
        Klick("Partie beginnen"); Kam("NeuesSpiel 6");
        o.Titel(true, new Partie());
        Klick("Regeln");
        for (int i = 0; i < 5; i++) { Uhr(0.1f); Halte("1" + i + "-regeln-" + (i + 1), "raum"); if (i < 4) Klick("Weiter"); }
        Klick("Fertig");
        Klick("Einstellungen"); Uhr(0.1f); Halte("15-einstellungen", "raum"); Klick("Fertig");

        string[] vier = { "Anna", "Sebastian", "Papa", "Mama" }, sechs = { "Anna", "Maximilian Ann", "Papa", "Grossmutter Mi", "", "Onyx" };
        // Übergabe und Geheimrunde
        Spielstand s = Spielstand.Neu(12, vier, new[] { 0, 0, 0, 0 }, false, 3, true, true, out _);
        o.Schliesse();
        var c = new Stack<IEnumerator>(); c.Push(o.Geheimrunde(s)); Lauf(c, 0.5f); Halte("20-geheim-wer", "globus"); o.ProbeKlick(); Lauf(c, 0.5f); Halte("21-geheim-auftrag", "globus");
        for (int i = 0; i < 12 && c.Count > 0; i++) { o.ProbeKlick(); Lauf(c, 0.6f); }
        Pruefe(c.Count == 0 && s.spieler.All(p => p.geheimGesehen), "Geheimrunde zu Ende, alle haben gesehen");
        Spielstand s6 = Spiel(31, sechs, new[] { 0, 0, 0, 0, 2, 3 }, true, 4);
        c.Push(o.Uebergabe(s)); Lauf(c, 0.5f); Halte("22-uebergabe", "globus"); o.ProbeKlick(); Pruefe(Lauf(c, 1f), "Übergabe zu Ende");
        c.Push(o.Uebergabe(s6)); Lauf(c, 0.5f); Halte("23-uebergabe-team", "globus"); o.ProbeKlick(); Lauf(c, 1f);
        Oberflaeche.Selbst = true; c.Push(o.Uebergabe(s)); Pruefe(Lauf(c, 1.2f), "Übergabe bestätigt sich selbst"); Oberflaeche.Selbst = false;

        // Spielansicht
        Feldbild("30-start", s, zurueck: false);
        o.Aktualisiere(s, false, true); Klick("Zum Angriff"); Pruefe(log.Count == 0, "Weiter geht nicht, solange Truppen da sind"); Uhr(0.1f); Halte("31-hinweis-fehler", "globus"); Uhr(6f);
        Spielstand m = Spiel(3, vier, new[] { 0, 0, 0, 0 }, false, 7);
        m.Dran.karten = new List<int> { 0, 0, 1, 2, 3 };
        Feldbild("32-verstaerken", m);
        Uhr(0.5f); Input.Taste = KeyCode.Alpha1 + 1; Uhr(0.1f); Pruefe(o.Schritt == 5, "Taste 2 = 5 Truppen, ist " + o.Schritt); Input.Taste = KeyCode.Z; Uhr(0.1f); Kam("Zurueck"); Input.Taste = KeyCode.M; Uhr(0.1f); Kam("Umschalten");

        var knoten = Grund.Alle().OfType<Label>().First(l => l.text == "Nachschub ×2").parent.parent; knoten.Sende(new ClickEvent()); Kam("Karte Nachschub"); Halte("33-karte-gewaehlt", "globus");
        Input.Taste = KeyCode.Escape; Uhr(0.1f); Kam("Karte ");
        if (m.vorrat >= 3) { Klick("Bunker bauen"); Kam("Bunker True"); Uhr(0.1f); Halte("34-bunkermodus", "globus"); Input.Taste = KeyCode.Escape; Uhr(0.1f); Kam("Bunker False"); }
        Uhr(6f);
        // Geheimauftrag gedrückt
        var gk = Grund.Alle().OfType<Button>().First(b => b.ClassListContains("geheimknopf")); gk.Sende(new PointerDownEvent()); Halte("35-geheim-gehalten", "globus"); gk.Sende(new PointerUpEvent());
        Pruefe(Grund.Q(className: "geheimblatt").ClassListContains("aus"), "Geheimblatt nach dem Loslassen weg");

        while (m.vorrat > 0) { int g = m.Eigene(m.amZug).OrderByDescending(x => m.Angriffsziele(x).Count + Welt.Nachbarn[x].Count(n => !m.Unser(m.amZug, n))).First(); m.Tue(Aktion.Setze(g, 1)); }
        m.Tue(Aktion.Weiter());
        Feldbild("40-angreifen", m);
        var paare = m.Eigene(m.amZug).SelectMany(v => m.Angriffsziele(v).Select(n => (v, n))).OrderByDescending(p => m.gebiete[p.v].truppen).ToList();
        var (von, nach) = paare[0];
        o.Hervorheben(von); o.Marken(m, Kugel, null, globusKamera); o.Angriffskarte(m, von, nach); Uhr(0.6f); Halte("41-angriffskarte", "globus");
        int amu = Welt.Finde("koeniginmaud"), afrika = Welt.Finde("suedafrika"), wild = Welt.Finde("westantarktis");
        var kopie = m.gebiete[amu]; m.gebiete[amu] = new Gebiet { besitzer = m.amZug, truppen = 23 }; var kop2 = m.gebiete[wild]; m.gebiete[wild] = new Gebiet { besitzer = (m.amZug + 1) % 4, truppen = 17, bunker = true };
        o.Angriffskarte(m, amu, wild); Uhr(0.6f); Halte("42-angriffskarte-lang", "globus");
        Input.Taste = KeyCode.Space; Uhr(0.1f); Kam("Gewollt Angriff " + amu + " " + wild + " 1 Nachschub -1");
        o.Angriffskarte(m, amu, wild); Uhr(0.6f); Input.Taste = KeyCode.Return; Uhr(0.1f); Kam("Gewollt Sturmangriff " + amu + " " + wild + " 1 Nachschub -1");
        o.Mengenkarte(m, amu, wild, 3, 22, true); Uhr(0.6f); Halte("43-mengenkarte", "globus"); Input.Taste = KeyCode.Escape; Uhr(0.1f); Input.Taste = KeyCode.Escape; Uhr(0.1f);
        o.Mengenkarte(m, amu, wild, 3, 22, true); Uhr(0.6f); Input.Taste = KeyCode.LeftArrow; Uhr(0.04f); Input.Taste = KeyCode.Return; Uhr(0.1f); Kam("Gewollt Nachruecken -1 -1 21 Nachschub -1");
        o.Mengenkarte(m, amu, afrika, 1, 22, false); Uhr(0.6f);
        m.gebiete[amu] = kopie; m.gebiete[wild] = kop2; o.Mengenkarte(null, -1, -1, 0, 0, false); o.Hervorheben(-1);
        int hs = m.spieler[1].hauptstadt; o.Marken(m, Kugel, null, globusKamera);
        o.Gebietskarte(m, hs, new Vector2(900 * mass, 500 * mass)); Halte("44-gebietskarte", "globus");
        o.Gebietskarte(m, amu, new Vector2(1000 * mass, 180 * mass)); Halte("45-gebietskarte-lang", "globus"); o.Gebietskarte(m, -1, default);
        o.Kampfstand(new Ereignis { was = Was.Kampf, spieler = m.amZug, gegner = (m.amZug + 1) % 4, nacht = true, bonus = true, wuerfe = Enumerable.Range(0, 12).Select(x => new Wurf()).ToList() }, 2, 14, 9); Halte("46-kampfstand", "raum"); o.Kampfstand(null, 0, 0, 0);
        Ruf("ZeigeChronik", true); Halte("47-chronik", "globus"); Ruf("ZeigeChronik", false);
        Feldbild("48-karte-flach", m, true);
        o.Angriffskarte(m, von, nach); Halte("49-karte-angriff", "karte"); o.Angriffskarte(null, -1, -1); o.Flach(false);
        m.Tue(Aktion.Weiter()); Feldbild("50-verlegen", m);
        Input.Taste = KeyCode.Escape; Uhr(0.1f); Halte("51-menue", "globus"); Klick("Weiterspielen");
        Uhr(0.6f); Input.Taste = KeyCode.Space; Uhr(0.1f); Kam("Gewollt Weiter -1 -1 1 Nachschub -1");
        s6.Dran.karten = new List<int> { 0, 1, 2, 4, 5 };
        Feldbild("52-sechs-teams", s6);
        Feldbild("53-sechs-flach", s6, true); o.Flach(false);
        s6.Dran.karten = new List<int> { 3 }; Feldbild("54-eine-karte", s6); Ruf("OeffneWaffenruhe"); Uhr(0.1f); Halte("55-waffenruhe", "globus"); Ruf("SchliesseFenster");
        Spielstand f = Spiel(9, new[] { "Anna", "Papa" }, new[] { 0, 2 }, false, 5); f.lage = Weltlage.Finsternis; f.lageOrt = new int[0]; Feldbild("56-zwei-finsternis", f);

        c.Push(o.Banner("Sonnenfinsternis", "Überall Nacht: Gleichstand gewinnt der Angreifer", new Color(0.13f, 0.19f, 0.35f), 1f)); Lauf(c, 0.6f); Halte("60-banner", "globus"); Lauf(c, 5f);
        c.Push(o.Banner("Maximilian Ann holt einen Stern", "Besitze je ein Gebiet in Arktis und Antarktis", Mass.Farbe[1], 1f)); Lauf(c, 0.6f); Halte("61-banner-lang", "globus"); Pruefe(Lauf(c, 5f), "Banner zu Ende");
        o.Spielansicht(false);
        o.Zeitraffer("Runde 5: Anna erobert Mitteleuropa", 0.42f); Halte("62-zeitraffer", "globus");
        Spielstand e4 = Spiel(3, vier, new[] { 0, 0, 0, 0 }, false, 99), e6 = Spiel(31, sechs, new[] { 0, 0, 0, 0, 2, 3 }, true, 99);
        o.Ende(e4); Uhr(0.1f); Halte("70-ende", "globus"); o.Ende(e6); Uhr(0.1f); Halte("71-ende-teams", "globus"); Klick("Zeitraffer ansehen"); Kam("Zeitraffer");

        File.WriteAllLines(Path.Combine(ziel, "szenen.txt"), szenen);
        foreach (string x in Resources.Fehlt) Pruefe(false, "Bild fehlt: " + x);
        Console.WriteLine(szenen.Count + " Szenen, " + (fehler == 0 ? "GRÜN" : "ROT: " + fehler + " Fehler"));
        return fehler == 0 ? 0 : 1;
    }

    /// <summary>Die eigene Rechnung mit Abbruch muss ohne Abbruch genau Chance.Sieg ergeben.</summary>
    static void Aussicht()
    {
        foreach (var (a, d, n, b) in new[] { (8, 3, false, false), (8, 6, true, false), (20, 15, false, true), (3, 2, true, true), (50, 40, false, false) })
        {
            Oberflaeche.Aussicht.Rechne(a, d, n, b, 1, out double sieg, out double va, out double vd);
            Pruefe(Math.Abs(sieg - Chance.Sieg(a, d, n, b)) < 1e-9, "Siegchance " + a + " gegen " + d);
            Oberflaeche.Aussicht.Rechne(a, d, n, b, a - 1, out double s2, out _, out _);
            Pruefe(s2 <= sieg + 1e-9, "Früher abbrechen gewinnt nicht öfter");
        }
    }
}
