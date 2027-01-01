using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using Mx;
using UnityEngine;

/// Abdruck, Scrub und Landung in Bewegung prüfen: „-fotos <ordner> -gefuehlsfilm“. Der Bot fährt, an einer Rampe greift ihm jemand in die Tasten.
/// Je Art (ohne, abdruck, scrub, whip) und Sicht (spiel, ego, seite) zehn Bilder je Sekunde vom Ducken bis nach der Landung, dazu eine Tabelle mit jedem Schritt.
/// Nur mit Fenster: Mit -batchmode hinkt die Haut des Fahrers ein Bild nach, die Hände schweben dann vor dem Lenker.
///   -rolle <name>   Sprung nach seiner Rolle statt „tisch“ · -nur abdruck,scrub · -schritte <n> Bilder alle n Schritte
public partial class Motocross
{
    IEnumerator Gefuehlsfilm(string ordner, RenderTexture rt)
    {
        const float DUCKEN = .75f, LOS = .11f; // Sekunden vor der Kante
        const int DANACH = 75;
        int jedes = int.TryParse(Arg("-schritte"), out int n) && n > 0 ? n : 6;
        var nur = Arg("-nur")?.Split(',');
        var f = T.Rolle(Arg("-rolle") ?? "tisch");
        float kante = f.s + f.rampe;
        string moment = "";
        void Merke(string art, float g) => moment += $"{art} {g.ToString("0.00", CultureInfo.InvariantCulture)} ";
        b.Moment += Merke;
        foreach (string art in new[] { "ohne", "abdruck", "scrub", "whip" })
        {
            if (nur != null && System.Array.IndexOf(nur, art) < 0) continue;
            foreach (string sicht in new[] { "spiel", "ego", "seite" })
            {
                kam.ego = sicht == "ego";
                NeuFuerBild();
                bool geflogen = false;
                int gelandet = 0, k = 0;
                float hoch = 0;
                eingriff = e =>
                {
                    float hin = (kante - b.s) / Mathf.Max(5, b.tempo);
                    if (hin is < -4 or > DUCKEN) return e;
                    if (art == "abdruck") e.vorn = b.boden && !geflogen && hin > LOS;
                    if (art == "scrub" && gelandet == 0) { e.vorn = true; if (hin < .2f) e.lenken = 1; }
                    if (art == "whip" && !b.boden) e.lenken = 1;
                    return e;
                };
                var zeilen = new StringBuilder("schritt;m bis Kante;km/h;hoch;vy;kick;spannung;whip;kipp;ducken;kamera hoch;kamera weg;blick nickt;sichtfeld;moment\n");
                var altBlick = Quaternion.identity;
                moment = "";
                for (int i = 0; i < 7200 && gelandet < DANACH; i++)
                {
                    Rechne();
                    float weg = kante - b.s;
                    if (weg > b.tempo * 2.5f || b.prog < 0) { bild = nun; moment = ""; continue; }
                    if (weg < 0 && !b.boden && !geflogen) geflogen = true;
                    if (geflogen && (b.boden || gelandet > 0)) gelandet++;
                    kam.kick = b.kick; // sonst setzt das Update
                    Zeichne(1, Fahrwerk.DT);
                    if (sicht == "seite") Neben();
                    yield return null;
                    if (weg > b.tempo * (DUCKEN + .15f)) continue;
                    hoch = Mathf.Max(hoch, b.y - T.Sicht(b.x, b.z));
                    var c = kamera.transform;
                    zeilen.AppendLine(Zahlen(k, weg, b.tempo * 3.6f, b.y - T.Sicht(b.x, b.z), b.vy, b.kick, b.spannung, b.Whip * Mathf.Rad2Deg, b.kipp * Mathf.Rad2Deg, b.ducken,
                        c.position.y - bild.ort.y, (c.position - bild.ort).magnitude, Mathf.DeltaAngle(altBlick.eulerAngles.x, c.eulerAngles.x), kamera.fieldOfView) + ";" + moment);
                    moment = "";
                    altBlick = c.rotation;
                    if (k++ % jedes == 0) Schreibe(rt, Path.Combine(ordner, $"{art}-{sicht}-{k / jedes:00}.png"));
                }
                File.WriteAllText(Path.Combine(ordner, $"{art}-{sicht}.csv"), zeilen.ToString());
                Debug.Log($"GEFÜHL {art} {sicht}: höchstens {hoch:0.0} m über dem Boden, {k} Schritte");
            }
        }
        eingriff = null;
        b.Moment -= Merke;
    }

    /// „-anzeigefilm <ordner> [-event <id>] [-linie <name>] [-dauer 60]“: Ein Bot lenkt, für das Spiel fährt aber ein Spieler (Tipps, Kette, Zwischenzeiten, Meldungen).
    /// Er drückt sich vor jedem Sprung ab, jedes vierte Mal zu früh, und stellt in der Luft quer. Schreibt wie ein Spieler in den Spielstand: nur mit eigenem XDG_CONFIG_HOME starten
    partial void Anzeigefilm(string ordner) => StartCoroutine(FilmeAnzeige(ordner));
    IEnumerator FilmeAnzeige(string ordner)
    {
        Application.runInBackground = true;
        Directory.CreateDirectory(ordner);
        float dauer = float.TryParse(Arg("-dauer"), NumberStyles.Float, CultureInfo.InvariantCulture, out float d) ? d : 60;
        var linie = AnLinie();
        var fahrer = linie != null ? new Bot(b) { linie = linie, vollgas = .5f } : new Bot(b);
        int spruenge = 0;
        float luft = 0;
        b.Absprung += () => spruenge++;
        eingriff = e =>
        {
            e = fahrer.Denk();
            luft = b.boden ? 0 : luft + Fahrwerk.DT;
            if (!b.boden) { if (luft is > .1f and < .5f) e.lenken = spruenge % 2 == 0 ? 1 : -1; return e; }
            foreach (var f in T.teile)
            {
                float hin = (f.s + f.rampe - b.s) / Mathf.Max(5, b.tempo);
                if (f.max > 0 && b.AufBahn && hin < .8f && hin > (spruenge % 4 == 3 ? .3f : .11f)) e.vorn = true;
            }
            return e;
        };
        for (int i = 0; i * .6f < dauer; i++)
        {
            yield return new WaitForSecondsRealtime(.6f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(ordner, $"{i:000}.png"));
        }
        yield return new WaitForSecondsRealtime(1);
        Application.Quit();
    }

    static string Zahlen(params float[] z) => string.Join(";", System.Array.ConvertAll(z, v => v.ToString("0.000", CultureInfo.InvariantCulture)));
    void Neben()
    {
        var mitte = bild.ort + Vector3.up * 1.0f;
        var o = mitte + Quaternion.Euler(0, bild.yaw * Mathf.Rad2Deg, 0) * new Vector3(3.6f, .3f, 1.6f);
        o.y = Mathf.Max(o.y, T.Sicht(o.x, o.z) + .4f);
        kamera.transform.SetPositionAndRotation(o, Quaternion.LookRotation(mitte - o));
        kamera.fieldOfView = 46;
    }
}
