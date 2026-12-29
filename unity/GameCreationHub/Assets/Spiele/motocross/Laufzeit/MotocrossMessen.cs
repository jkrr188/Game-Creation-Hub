using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Mx;
using UnityEngine;

/// Messen im fertigen Programm. Das Bild geht in 2560 × 1440 in eine Leinwand, das Fenster kann klein bleiben.
///   -messen <datei>            eine Runde; die Zeile steht in <datei>, die Einzelheiten in <datei>-teile.txt
///   -messen <datei> -reihe     dieselbe Stelle immer wieder, jedes Mal fehlt etwas anderes: zeigt, was wie viel kostet
///   -reihe ssgi,ssr,gras       nur diese (Namen in MotocrossAbschalten.cs)
/// Dazu: -event <id> (mit Gegnern) oder -strecke <id> (ohne) · -ohne a,b weglassen · -bild 1920x1080 · -dauer <s> · -ab <s> Rennzeit beim Beginn
///       -guete schoen|ausgewogen|schnell feste Stufe statt der Regelung
public partial class Motocross
{
    Messgeraet geraet;

    partial void MessBeginn() { geraet = new Messgeraet(true); }
    partial void MessBild() => geraet?.Bild(b.s);
    partial void MessEnde(string datei, string zeile)
    {
        geraet.Auswerten();
        var s = new StringBuilder();
        s.AppendLine(zeile);
        s.AppendLine(Umgebung());
        s.Append(geraet.Bericht());
        geraet.Dispose();
        geraet = null;
        File.WriteAllText(Path.ChangeExtension(datei, null) + "-teile.txt", s.ToString());
    }
    string Umgebung() => $"{T.id}, {feld?.alle.Count ?? 0} Gegner, {bike.id} · {Guete.Text()} · {SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}\n{Messgeraet.Karte()}";

    partial void MessReihe(string datei, ref IEnumerator ablauf)
    {
        if (Arg("-reihe") is not { } liste) return;
        ablauf = Reihe(datei, (liste == "" || liste[0] == '-' ? REIHE : liste).Split(','));
    }

    /// Alles einmal, dann je ein Teil weggelassen, am Ende noch einmal alles: Weichen die beiden vollen Läufe ab, war die Karte warm oder gedrosselt
    IEnumerator Reihe(string datei, string[] teile)
    {
        float ab = Zahl("-ab", 10), dauer = Zahl("-dauer", 5);
        var was = new List<string> { "", "" };
        was.InsertRange(1, teile);
        var zeilen = new List<(string name, double gpu, double haupt, double bild, string text)>();
        string genau = "", karte = "";
        for (int i = 0; i < was.Count; i++)
        {
            yield return Stelle(ab);
            var heil = Weglassen(was[i]);
            for (float t = 0; t < 1.5f; t += Time.unscaledDeltaTime) yield return null;
            var g = new Messgeraet(i == 0);
            for (float t = 0; t < dauer; t += Time.unscaledDeltaTime)
            {
                yield return null;
                g.Bild(b.s);
            }
            g.Auswerten();
            if (i == 0) { genau = g.Bericht(); karte = Umgebung(); }
            zeilen.Add((was[i] == "" ? "alles" : was[i], g.Gpu, g.Haupt, g.Mittel, g.Zeile()));
            g.Dispose();
            heil();
            Debug.Log("MESSUNG ohne " + was[i] + ": " + zeilen[^1].text);
        }
        var s = new StringBuilder();
        s.AppendLine($"MESSREIHE {T.id}, {dauer:0} s ab Rennzeit {ab:0} s, {kamera.pixelWidth}×{kamera.pixelHeight}");
        s.AppendLine(karte);
        double gpu = (zeilen[0].gpu + zeilen[^1].gpu) / 2, haupt = (zeilen[0].haupt + zeilen[^1].haupt) / 2;
        s.AppendLine("\n== Ohne … spart es (ms Karte / ms Hauptablauf), größtes zuerst");
        foreach (var z in zeilen.Skip(1).Take(zeilen.Count - 2).OrderByDescending(z => gpu - z.gpu + .3 * (haupt - z.haupt)))
            s.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,7:0.00} / {1,6:0.00}  {2}", gpu - z.gpu, haupt - z.haupt, z.name));
        s.AppendLine("\n== Alle Läufe");
        foreach (var z in zeilen) s.AppendLine($"{z.name,-14} {z.text}");
        s.AppendLine("\n== Voller Lauf genau");
        s.Append(genau);
        File.WriteAllText(datei, s.ToString());
    }

    /// Fährt im Zeitraffer zu dieser Rennzeit, immer gleich: gleiche Stelle, gleiche Gegner
    IEnumerator Stelle(float zeit)
    {
        Neustart();
        FliegenderStartFallsNoetig();
        bot = new Bot(b);
        for (int i = 0; i < 60 * 300 && rennen.zeit < zeit; i++)
        {
            Rechne();
            if (i % 600 == 599) yield return null;
        }
        bild = nun;
        kam.Springe(bild, b.yaw);
        yield return null;
    }
    static float Zahl(string name, float sonst) => float.TryParse(Arg(name), NumberStyles.Float, CultureInfo.InvariantCulture, out float w) ? w : sonst;
}
