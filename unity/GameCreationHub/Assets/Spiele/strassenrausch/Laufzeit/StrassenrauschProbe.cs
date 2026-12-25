using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kampf;
using Rausch;
using UnityEngine;
using Brett = Kampf.Lage;

/// Zweiter Teil von Strassenrausch: Programm-Probe und Bilder ohne Hand an der Tastatur
public partial class Strassenrausch
{
    static List<string> probeZeilen;

    void Pruef(string name, bool ok, object wert)
    {
        string z = FormattableString.Invariant($"PROBE {(ok ? "ok" : "FEHLER")} {name}: {wert}");
        probeZeilen.Add(z);
        Debug.Log(z);
    }
    void Fertig(string bild)
    {
        File.WriteAllLines(Path.ChangeExtension(bild, ".txt"), probeZeilen);
        Ende();
    }
    static void Ende()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(0);
#else
        Application.Quit();
#endif
    }
    IEnumerator Wachhund(string bild)
    {
        yield return new WaitForSecondsRealtime(300);
        Pruef("Probe in der Zeit fertig", false, "nach 300 s abgebrochen");
        Fertig(bild);
    }

    IEnumerator Probe(string bild, int nr)
    {
        Application.runInBackground = true;
        AudioListener.volume = 0;
        probeZeilen = new List<string>();
        StartCoroutine(Wachhund(bild));
        IEnumerator Foto(string name)
        {
            yield return new WaitForEndOfFrame();
            Speichere(null, bild.Replace(".png", "-" + name + ".png"));
        }
        yield return new WaitForSeconds(2.5f);
        Pruef("Kampagne (Missionen)", Kampagne.missionen.Length == 3 && Kampagne.missionen.All(m => Kampagne.klassen.ContainsKey(m.id)), Kampagne.missionen.Length);
        Pruef("Gegner-KI und Schüsse angemeldet", Gegner.Stelle != null && Schuss.Feuere != null, Gegner.Stelle != null);
        Pruef("Bild-Volumen der Combo", rausch, rausch ? rausch.name : "fehlt");
        yield return Foto("menue");
        Beginne(nr, null);
        kaempfer.schadenFaktor = 0;
        yield return new WaitForSeconds(1.5f);
        Pruef("Leben und Gegnertempo", kaempfer.MaxLeben == 150 && Mathf.Abs(KampfDaten.GegnerW.basis.speed - 5) < .01f, $"{kaempfer.MaxLeben}, {KampfDaten.GegnerW.basis.speed}");
        if (Arg("-tempo") == null)
        {
            // Mission 2 hält eine Stellung: Wer zum Kartenrand läuft, hat verloren
            if (nr != 1) yield return Nachpruefung.Rand(kaempfer, new Karte(KampfDaten.eins.strasse.text).grenze, 3.6f, (n, gut, wert) => Pruef(n, gut, wert));
            yield return Nachpruefung.Waffen(kaempfer, waffen, (n, gut, wert) => Pruef(n, gut, wert));
        }
        // Testspieler: weicht nicht aus, er prüft den Ablauf und nicht die Schwierigkeit
        kaempfer.schadenFaktor = .1f;
        var bot = new Testspieler(kaempfer, einsatz);
        kaempfer.ersatz = bot.Denk;
        if (Arg("-tempo") is { Length: > 0 } wohin) { yield return Tempo(wohin, "s" + (nr + 1)); Ende(); yield break; }
        Time.timeScale = 2.5f;
        int bilder = 0;
        string altes = null;
        while (ImEinsatz && einsatz.Kette.Zeit < 420)
        {
            string ziel = einsatz.Kette.Aktuell?.werte.id;
            if (ziel != altes)
            {
                if (altes != null) Pruef($"Ziel {altes} geschafft (Sekunde)", true, einsatz.Kette.Zeit.ToString("0"));
                altes = ziel;
            }
            if (waffen.Reserve < 30) kaempfer.Munition(1);
            if (bilder < 3 && combo.Stufe >= 2 + bilder) yield return Foto("combo" + ++bilder);
            yield return null;
        }
        Time.timeScale = 1;
        Pruef("Einsatz geschafft", Ergebnis is { geschafft: true }, Ergebnis != null ? Ergebnis.punkte + " Punkte " + Ergebnis.text : "Ziel " + altes + " noch offen");
        Pruef("Combo gezählt", combo.Beste >= 2 && combo.Punkte > 0, $"beste ×{combo.Beste}, {combo.Punkte} Punkte");
        yield return new WaitForSecondsRealtime(4);
        yield return Foto("ergebnis");
        Fertig(bild);
    }

    /// -probe x.png -mission N -tempo <datei>: Der Testspieler spielt 60 s in echter Zeit, gemessen wird jedes Bild
    IEnumerator Tempo(string datei, string id)
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        yield return new WaitForSeconds(2);
        var zeiten = new List<float>();
        int meist = 0;
        for (float t = 0; t < 60 && ImEinsatz; t += Time.unscaledDeltaTime) { yield return null; zeiten.Add(Time.unscaledDeltaTime * 1000); meist = Mathf.Max(meist, Brett.gegner.Count); }
        zeiten.Sort();
        string z = FormattableString.Invariant($"TEMPO {id}: {1000 / zeiten.Average():0.0} Bilder/s, langsamstes 1 % {1000 / zeiten[(int)(zeiten.Count * .99f)]:0.0}, längstes Bild {zeiten[^1]:0} ms, bis {meist} Gegner, {Screen.width}×{Screen.height}");
        Debug.Log(z);
        File.WriteAllText(datei, z + "\n");
    }

    /// Ohne Fenster (-batchmode) zeichnet Unity nicht von selbst: Dann wird von Hand in ein Bild gerechnet, ohne Anzeige
    IEnumerator Fotos()
    {
        string ordner = Arg("-fotos");
        var nur = Arg("-nur")?.Split(',');
        bool Will(string n) => nur == null || nur.Contains(n);
        Directory.CreateDirectory(ordner);
        bool hand = Application.isBatchMode;
        RenderTexture rt = null;
        if (hand)
        {
            rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            kamera.targetTexture = rt;
            kamera.enabled = false;
        }
        AudioListener.volume = 0;
        Time.captureDeltaTime = Kaempfer.DT;
        IEnumerator Warte(int bilder) { for (int i = 0; i < bilder; i++) { yield return null; if (hand) kamera.Render(); } }
        IEnumerator Knips(string name)
        {
            if (!Will(name)) yield break;
            if (!hand) yield return new WaitForEndOfFrame();
            Speichere(rt, Path.Combine(ordner, name + ".png"));
            Debug.Log("BILD " + name);
        }
        yield return Warte(90);
        yield return Knips("menue");
        Beginne(0, null);
        kaempfer.schadenFaktor = 0;
        kaempfer.ersatz = _ => default;
        yield return Warte(80);
        yield return Knips("huefte");
        // Combo ×7 von Hand, im Moment des Schlags
        for (int i = 0; i < 7; i++) { combo.Abschuss(); yield return Warte(12); }
        yield return Knips("combo");
        var auge = kaempfer.transform;
        for (int i = 0; i < 3; i++)
        {
            var ort = auge.position + auge.forward * (13 + i * 3) + auge.right * (i * 2.2f - 2.2f);
            Gegner.Stelle?.Invoke(new Aufstellung { typ = new[] { "sturm", "schwer", "soldat" }[i], ort = Einsatz.Boden(ort), yaw = kaempfer.Yaw + 180, alarm = true, trupp = "bild" });
        }
        kaempfer.ersatz = new Testspieler(kaempfer, einsatz).Denk;
        yield return Warte(100);
        int m = waffen.Magazin; // auf den nächsten Schuss warten, damit Mündungsfeuer im Bild ist
        for (int i = 0; i < 90 && waffen.Magazin >= m; i++) { m = waffen.Magazin; yield return Warte(1); }
        yield return Knips("gefecht");
        Ende();
    }
    static void Speichere(RenderTexture rt, string datei)
    {
        Texture2D t;
        if (rt)
        {
            t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var alt = RenderTexture.active;
            RenderTexture.active = rt;
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = alt;
        }
        else t = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(datei, t.EncodeToPNG());
        Destroy(t);
    }
}
