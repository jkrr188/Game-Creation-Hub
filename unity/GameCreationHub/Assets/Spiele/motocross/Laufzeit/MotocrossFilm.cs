using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Mx;
using UnityEngine;

/// Stürze in Bewegung prüfen: „-fotos <ordner> -sturzfilm“. Jede Sturzart von kurz davor bis nach dem Weiterfahren, 12 Bilder je Sekunde,
/// aus drei Sichten: spiel (Kamera wie im Spiel), ego, seite (Kamera neben Fahrer und Motorrad). Dazu eine Tabelle mit jedem Schritt:
/// wie weit Körperteile, Motorrad und Kamera springen und wie hoch alles über dem Boden liegt.
///   -sturzort <m>   Stelle auf der Strecke statt 30 m vor dem Tisch · -nur wackeln,front · -schritte <n> Bilder alle n Schritte
public partial class Motocross
{
    partial void Film(string ordner, RenderTexture rt, ref IEnumerator ablauf)
    {
        if (Hat("-sturzfilm")) ablauf = Sturzfilm(ordner, rt);
        if (Hat("-gefuehlsfilm")) ablauf = Gefuehlsfilm(ordner, rt); // MotocrossGefuehlfilm.cs
    }

    IEnumerator Sturzfilm(string ordner, RenderTexture rt)
    {
        const int DAVOR = 12, DANACH = 170;
        int jedes = int.TryParse(Arg("-schritte"), out int n) && n > 0 ? n : 5;
        float ort = float.TryParse(Arg("-sturzort"), NumberStyles.Float, CultureInfo.InvariantCulture, out float m) ? m : T.Rolle("tisch").s - 30;
        var nur = Arg("-nur")?.Split(',');
        foreach (string grund in new[] { "wackeln", "front", "hart", "überschlag" })
        {
            if (nur != null && System.Array.IndexOf(nur, grund) < 0) continue;
            foreach (string sicht in new[] { "spiel", "ego", "seite" })
            {
                kam.ego = sicht == "ego";
                NeuFuerBild();
                int bis = 0;
                while (bis < 7200 && b.prog < ort) { b.Schritt(bot.Denk()); bis++; }
                NeuFuerBild();
                var zeilen = new StringBuilder("schritt;sturz;hüfte;kopf;hand L;hand R;fuß L;fuß R;motorrad;kamera;dreht;hüfte hoch;kopf hoch;fuß L hoch;fuß R hoch;motorrad hoch;kamera hoch\n");
                var alt = new List<Vector3>();
                var altBlick = Quaternion.identity;
                float yaw = 0;
                for (int i = 0; i < bis + DANACH; i++)
                {
                    Rechne();
                    if (i == bis) { yaw = b.yaw; b.Stuerzen(grund); }
                    if (i < bis - 60)
                    {
                        bild = nun;
                        if (i <= bis - 200) continue;
                        rad.Zeige(bild, Fahrwerk.DT);
                        fahrer.ego = kam.ego;
                        fahrer.Zeige(bild, Fahrwerk.DT);
                        kam.Zeige(bild, Fahrwerk.DT, false);
                        continue;
                    }
                    Zeichne(1, Fahrwerk.DT);
                    if (sicht == "seite" && i >= bis - DAVOR) Daneben(i < bis ? b.yaw : yaw);
                    yield return null; // jetzt ist gezeichnet, was dieser Schritt gestellt hat
                    int k = i - bis;
                    if (k < -DAVOR) continue;
                    zeilen.AppendLine(Zeile(k, alt, ref altBlick));
                    if ((k + DAVOR) % jedes == 0) Schreibe(rt, Path.Combine(ordner, $"{grund}-{sicht}-{(k + DAVOR) / jedes:00}.png"));
                }
                File.WriteAllText(Path.Combine(ordner, $"{grund}-{sicht}.csv"), zeilen.ToString());
                Debug.Log($"FILM {grund} {sicht} bei {ort:0} m");
            }
        }
    }

    /// Neben beiden her: Der Abstand wächst, wenn Fahrer und Motorrad auseinanderfliegen
    void Daneben(float yaw)
    {
        var becken = fahrer.becken.position;
        var mitte = (becken + bild.ort) * .5f + Vector3.up * .3f;
        float weit = 3.4f + (becken - bild.ort).magnitude * .75f;
        var o = mitte + Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0) * new Vector3(weit, 1.0f, .5f);
        o.y = Mathf.Max(o.y, T.Sicht(o.x, o.z) + .5f);
        kamera.transform.SetPositionAndRotation(o, Quaternion.LookRotation(mitte - o));
        kamera.fieldOfView = 50;
    }

    string Zeile(int k, List<Vector3> alt, ref Quaternion altBlick)
    {
        var c = kamera.transform;
        var p = new List<Vector3> { fahrer.becken.position, fahrer.kopf.position };
        foreach (var g in fahrer.arme) p.Add(g.ende.position);
        foreach (var g in fahrer.beine) p.Add(g.ende.position);
        p.Add(rad.transform.position); // so, wie es gezeichnet wird, nicht wie gerechnet
        p.Add(c.position);
        var s = new StringBuilder($"{k};{(bild.sturz ? 1 : 0)}");
        string Z(float v) => ";" + v.ToString("0.000", CultureInfo.InvariantCulture);
        for (int i = 0; i < p.Count; i++) s.Append(Z(alt.Count == p.Count ? (p[i] - alt[i]).magnitude : 0));
        s.Append(Z(alt.Count == p.Count ? Quaternion.Angle(altBlick, c.rotation) : 0));
        foreach (int i in new[] { 0, 1, 4, 5, 6, 7 }) s.Append(Z(p[i].y - T.Sicht(p[i].x, p[i].z)));
        alt.Clear();
        alt.AddRange(p);
        altBlick = c.rotation;
        return s.ToString();
    }
}
