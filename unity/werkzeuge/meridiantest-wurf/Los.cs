// Prüft ohne Unity die vorausgerechneten Würfelbahnen, den Zeitplan und den ganzen Ablauf der Schlacht (Unity-Klassen: Ersatz.cs).
//   dotnet run -c Release --project unity/werkzeuge/meridiantest-wurf [-- --bahn <datei.json>]   (--bahn schreibt einen Wurf 3 gegen 2 für Standbilder)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Spiele.Meridian;
using Spiele.Meridian.Regeln;
using UnityEngine;

int fehler = 0;
void Pruefe(bool gut, string was) { if (gut) return; if (fehler++ < 20) Console.WriteLine("FEHLER " + was); }

// ---------- Bahnen ----------
var zufall = new Zufall(4711);
const int Wuerfe = 4000;
var dauer = new List<float>(); var versuche = new List<int>(); var gezeigt = new int[7];
float tiefste = 9, sprung = 0; int not = 0, zeigeFalsch = 0;
var uhr = Stopwatch.StartNew();
for (int w = 0; w < Wuerfe; w++)
{
    int seite = w % 2 == 0 ? -1 : 1, n = seite < 0 ? 1 + w / 2 % 3 : 1 + w / 2 % 2;
    int[] zahlen = Enumerable.Range(0, n).Select(_ => zufall.Wuerfel()).ToArray();
    var b = new WuerfelBahn(zahlen, seite, zufall);
    dauer.Add(b.Dauer); versuche.Add(b.versuche); if (b.versuche > 90) not++;
    for (int i = 0; i < n; i++)
    {
        Vector3 p = b.orte[i][b.bilder - 1]; Quaternion q = b.lagen[i][b.bilder - 1];
        for (int z = 1; z <= 6; z++) Pruefe((q * WuerfelBahn.Seite[z]).y > .9999f == (z == zahlen[i]), $"Wurf {w}: Seite {z} statt {zahlen[i]} oben");
        gezeigt[zahlen[i]]++;
        Pruefe(Math.Abs(p.y - .5f) < 1e-4f, $"Wurf {w}: ruht nicht auf der Ablage ({p.y})");
        Pruefe(p.x * seite >= WuerfelBahn.Innen - .01f && p.x * seite <= WuerfelBahn.Aussen + .01f && Math.Abs(p.z) <= WuerfelBahn.Tief + .01f, $"Wurf {w}: liegt außerhalb ({p.x}, {p.z})");
        for (int j = 0; j < i; j++) Pruefe(!WuerfelBahn.Ueberlappt(p, q, b.orte[j][b.bilder - 1], b.lagen[j][b.bilder - 1], .5f), $"Wurf {w}: Würfel {i} und {j} überschneiden sich");
        for (int s = 0; s < b.bilder; s++)
        {
            // Tiefster Punkt des gerundeten Würfels: Eckkugeln mit Radius 0,1
            for (int e = 0; e < 8; e++) tiefste = Math.Min(tiefste, (b.orte[i][s] + b.lagen[i][s] * new Vector3((e & 1) == 0 ? -.4f : .4f, (e & 2) == 0 ? -.4f : .4f, (e & 4) == 0 ? -.4f : .4f)).y - .1f);
            if (s > 0) sprung = Math.Max(sprung, (b.orte[i][s] - b.orte[i][s - 1]).magnitude);
            Pruefe(b.orte[i][s].x * seite > .4f, $"Wurf {w}: gerät auf die andere Seite");
        }
        // Aufstellen: gewünschte Zahl zeigt zur Kamera, aufrecht
        Vector3 blick = new Vector3(.1f, .75f, -.65f).normalized, auf = Vector3.Cross(new Vector3(1, 0, 0), blick).normalized;
        Quaternion a = WuerfelBahn.Zeige(zahlen[i], blick, auf, q);
        if (Vector3.Dot(a * WuerfelBahn.Seite[zahlen[i]], blick) < .9999f) zeigeFalsch++;
    }
}
uhr.Stop();
dauer.Sort(); versuche.Sort();
Console.WriteLine($"{Wuerfe} Würfe in {uhr.ElapsedMilliseconds} ms ({uhr.Elapsed.TotalMilliseconds / Wuerfe:0.00} ms je Seite). Dauer {dauer[0]:0.00} bis {dauer[^1]:0.00} s, Mitte {dauer[dauer.Count / 2]:0.00} s. Anläufe Mitte {versuche[versuche.Count / 2]}, 99 % unter {versuche[versuche.Count * 99 / 100]}, höchstens {versuche[^1]}, Notlösung {not}");
Console.WriteLine($"Tiefster Punkt {tiefste:0.000} Kanten, größter Schritt je Bild {sprung:0.00} Kanten, Zahlen {string.Join(" ", gezeigt.Skip(1))}");
Pruefe(tiefste > -.08f, "Würfel taucht unter die Ablage"); Pruefe(dauer[^1] <= 1.45f, "Wurf dauert zu lang"); Pruefe(not == 0, "Notlösung gebraucht"); Pruefe(zeigeFalsch == 0, "Zeige dreht falsch"); Pruefe(versuche[versuche.Count * 99 / 100] <= 45, "zu viele Anläufe");

// ---------- Paare gegen die Regeln ----------
for (int w = 0; w < 20000; w++)
{
    var e = new Ereignis { nacht = zufall.Bis(2) == 0, bonus = zufall.Bis(2) == 0 };
    int[] an = Enumerable.Range(0, 1 + zufall.Bis(3)).Select(_ => zufall.Wuerfel()).ToArray(), ab = Enumerable.Range(0, 1 + zufall.Bis(2)).Select(_ => zufall.Wuerfel()).ToArray(), echt = ab.OrderByDescending(x => x).ToArray();
    int verlust = Chance.Vergleiche(an, ab, e.nacht, e.bonus);
    var wurf = new Wurf { angriff = an, abwehr = ab, verlustAngriff = verlust };
    Pruefe(Enumerable.Range(0, SchlachtPlan.Paare(wurf)).Count(i => !SchlachtPlan.AngriffGewinnt(e, wurf, i)) == verlust, "Gewinner der Paare passen nicht zu den Verlusten");
    Pruefe(Enumerable.Range(0, ab.Length).All(i => SchlachtPlan.Augen(e, wurf, false, i) == echt[i]), "Der Würfel zeigt nicht den echten Wurf");
}

// ---------- Zeitplan ----------
foreach (int n in new[] { 1, 2, 3, 4, 5, 8, 12, 20, 40, 80 })
{
    float[] z = SchlachtPlan.Zeiten(n); float ganz = z.Sum() + SchlachtPlan.Ausklang;
    Console.WriteLine($"{n,3} Würfe: {ganz:0.00} s  ({string.Join(" ", z.Take(12).Select(x => x.ToString("0.00")))}{(n > 12 ? " …" : "")})");
    Pruefe(ganz <= 7.05f, $"{n} Würfe dauern {ganz} s"); Pruefe(z.All(x => x > 0), "Zeit null");
}

// ---------- Schüsse über der Kugel ----------
for (float weite = .3f; weite < 9f; weite += .3f)
    foreach (bool schwer in new[] { false, true })
    {
        float r = 5.15f, h = weite / 2, unten = MathF.Sqrt(r * r - h * h), hoch = SchlachtPlan.Bogen(weite, r, schwer), min = 9;
        for (float t = 0; t <= 1; t += .02f) { float x = (t * 2 - 1) * h, y = unten + hoch * 4 * t * (1 - t); min = Math.Min(min, MathF.Sqrt(x * x + y * y)); }
        Pruefe(min > 5.07f, $"Schuss über {weite:0.0} geht durch den Boden ({min:0.00})");
    }

// ---------- Ganzer Ablauf mit Ersatzklassen: Verluste genau einmal, nichts bleibt hängen ----------
void Ruf(object x, string methode) => typeof(Schlacht).GetMethod(methode, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(x, null);
float laengste = 0;
for (int w = 0; w < 1500; w++)
{
    int a = 2 + zufall.Bis(w % 5 == 0 ? 40 : 8), d = 1 + zufall.Bis(w % 5 == 0 ? 40 : 6); bool sturm = zufall.Bis(3) > 0;
    var e = new Ereignis { was = Was.Kampf, von = 1, gebiet = 2, spieler = 0, gegner = zufall.Bis(3) - 1, truppenAngriff = a, truppenAbwehr = d, nacht = zufall.Bis(2) == 0, bonus = zufall.Bis(2) == 0, luft = zufall.Bis(4) == 0, wuerfe = new List<Wurf>() };
    do
    {
        int wa = Math.Min(3, a - 1), wd = Math.Min(2, d);
        var x = new Wurf { angriff = Enumerable.Range(0, wa).Select(_ => zufall.Wuerfel()).ToArray(), abwehr = Enumerable.Range(0, wd).Select(_ => zufall.Wuerfel()).ToArray() };
        x.verlustAngriff = Chance.Vergleiche(x.angriff, x.abwehr, e.nacht, e.bonus); x.verlustAbwehr = Math.Min(wa, wd) - x.verlustAngriff; a -= x.verlustAngriff; d -= x.verlustAbwehr; e.wuerfe.Add(x);
    } while (sturm && d > 0 && a > 1);
    e.gewonnen = d == 0;
    // Mal fehlt etwas: Kamera, Modelle, Erde, Armeen, Anzeige
    int luecke = w % 8;
    Camera.main = luecke == 1 ? null : new Camera(); Katalog.Da = luecke == 2 ? null : new Katalog(); if (luecke == 3) { Katalog.Da.wuerfel = Katalog.Da.flugzeug = Katalog.Da.bunker = Katalog.Da.soldat = null; }
    Erde.Da = luecke == 4 ? null : new Erde { Flach = w % 3 == 0 ? 1 : 0 }; Armeen.Da = luecke == 5 ? null : new Armeen(); Oberflaeche.Da = luecke == 6 ? null : new Oberflaeche();
    var s = new Schlacht(); Ruf(s, "Awake");
    float takt = w % 7 == 0 ? .1f : 1 / 60f, tempo = w % 4 == 0 ? 2 : 1, zeit = 0; int abkuerzen = w % 3 == 1 ? zufall.Bis(300) : -1, raeumen = w % 11 == 3 ? zufall.Bis(200) : -1, bild = 0; bool fertig = false;
    var lauf = s.Spiele(e, null, tempo); Time.deltaTime = takt;
    try
    {
        for (; bild < 3000; bild++)
        {
            Ruf(s, "Update");
            if (bild == abkuerzen) s.Abkuerzen = true;
            if (bild == raeumen) s.Raeume();
            if (!lauf.MoveNext()) { fertig = true; break; }
            Pruefe(lauf.Current == null, "Die Schlacht gibt etwas anderes als null zurück");
            Pruefe(s.Laeuft, "Laeuft ist falsch während der Schlacht");
            Ruf(s, "LateUpdate"); zeit += takt; Time.time += takt;
        }
    }
    catch (Exception x) { Pruefe(false, $"Schlacht {w} (Lücke {luecke}): {x.InnerException ?? x}"); continue; }
    Pruefe(fertig && !s.Laeuft, $"Schlacht {w} bleibt hängen");
    bool abgebrochen = raeumen >= 0 && bild >= raeumen;
    if (!abgebrochen && abkuerzen < 0 && takt < .05f) laengste = Math.Max(laengste, zeit * tempo - (e.luft ? SchlachtPlan.Anflug : 0));
    if (Oberflaeche.Da != null) { Pruefe(Oberflaeche.Da.e == null, "Kampfstand bleibt stehen"); if (!abgebrochen) Pruefe(Oberflaeche.Da.an == a && Oberflaeche.Da.ab == d, $"Schlacht {w}: Stand {Oberflaeche.Da.an}:{Oberflaeche.Da.ab} statt {a}:{d}"); }
    if (Armeen.Da != null && !abgebrochen) Pruefe(Armeen.Da.gefallen.GetValueOrDefault(1) == e.truppenAngriff - a && Armeen.Da.gefallen.GetValueOrDefault(2) == e.truppenAbwehr - d, $"Schlacht {w}: Verluste {Armeen.Da.gefallen.GetValueOrDefault(1)}:{Armeen.Da.gefallen.GetValueOrDefault(2)} statt {e.truppenAngriff - a}:{e.truppenAbwehr - d}");
    if (abkuerzen > 0 && bild > abkuerzen && !abgebrochen && takt < .05f) Pruefe(bild - abkuerzen < 60, $"Abkürzen dauert {bild - abkuerzen} Bilder");
}
Console.WriteLine($"1500 Schlachten abgespielt, längste {laengste:0.00} s (ohne Anflug), {Effekt.schuesse} Schüsse, {Effekt.explosionen} Explosionen");
Pruefe(laengste < 7.2f, "Schlacht zu lang");

int o = Array.IndexOf(args, "--bahn");
if (o >= 0)
{
    var t = new StringBuilder("["); var z = new Zufall(o + 1 < args.Length - 1 ? uint.Parse(args[o + 2]) : 7);
    foreach (var (zahlen, seite) in new[] { (new[] { 6, 4, 2 }, -1), (new[] { 5, 3 }, 1) })
    {
        var b = new WuerfelBahn(zahlen, seite, z);
        for (int i = 0; i < zahlen.Length; i++)
            t.Append(t.Length > 1 ? "," : "").Append($"{{\"zahl\":{zahlen[i]},\"seite\":{seite},\"bahn\":[" + string.Join(",", Enumerable.Range(0, b.bilder).Select(s => { var p = b.orte[i][s]; var q = b.lagen[i][s]; return FormattableString.Invariant($"[{p.x:0.####},{p.y:0.####},{p.z:0.####},{q.x:0.#####},{q.y:0.#####},{q.z:0.#####},{q.w:0.#####}]"); })) + "]}");
    }
    File.WriteAllText(args[o + 1], t.Append("]").ToString());
}
Console.WriteLine(fehler == 0 ? "ALLES GUT" : fehler + " Fehler");
return fehler == 0 ? 0 : 1;
