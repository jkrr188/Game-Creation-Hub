using System;
using Basis.Hub;
using Kampf;
using Mx;
using UnityEngine;
using Einstellungen = Mx.Einstellungen;
using Menue = Mx.Menue;

/// Regler der Fahrphysik: Werte aus dem Hub (werte.json), im Menü unter „Einstellungen“ und beim Fahren im Fenster (F2). Die Liste REGLER steht in Motocross.cs.
/// Dazu alles, was die Einstellungen (Einstellungen.cs) hier in der Szene bewirken: Lautstärken, Sicht, Bildraten-Anzeige
public partial class Motocross
{
    // Werte aus dem Hub in Anzeige-Einheiten. Ein im Hub geänderter Wert schlägt den F2-Regler, sonst gilt F2
    readonly float[] hub = new float[REGLER.Length];
    void HubNeu() => VomHub(false);
    void VomHub(bool start)
    {
        var std = new MotorradWerte();
        for (int i = 0; i < REGLER.Length; i++)
        {
            var r = REGLER[i];
            float w = HubWerte.Zahl(r.key, r.hol(std) * r.faktor) / r.faktor;
            bool neu = start ? Mathf.Abs(w - r.hol(std)) > 1e-3f * r.max : w != hub[i];
            hub[i] = w;
            if (!neu) continue;
            r.setz(werte, w);
            PlayerPrefs.DeleteKey("mx2-" + r.name);
        }
        NeueWerte();
    }
    void LadeRegler()
    {
        foreach (var r in REGLER) if (PlayerPrefs.HasKey("mx2-" + r.name)) r.setz(werte, PlayerPrefs.GetFloat("mx2-" + r.name));
    }
    static readonly MotorradWerte WERK = new();
    static string Zahl(Regler r, float w) => ((r.faktor * w).ToString(r.max * r.faktor > 40 ? "0" : "0.0").Replace('.', ',') + " " + r.einheit).TrimEnd();
    void Stelle(Regler r, float w)
    {
        r.setz(werte, w);
        NeueWerte();
        neuZeigen = true;
        if (probe) return;
        if (Mathf.Approximately(w, r.hol(WERK))) PlayerPrefs.DeleteKey("mx2-" + r.name); else PlayerPrefs.SetFloat("mx2-" + r.name, w);
    }

    // ---------- Anschluss ans Menü ----------
    /// In der Pause hat sich etwas geändert, das man im stehenden Bild sehen soll
    bool neuZeigen;
    /// Ein Satz je Regler, wie im Hub (werte.json)
    static string Hilfe(string key) => key switch
    {
        "motor.leistung" => "Mehr zieht schneller aus der Kurve und ist schwerer zu bändigen.",
        "motor.spitze" => "Höchsttempo auf der Geraden.",
        "motor.gewicht" => "Leichter beschleunigt stärker.",
        "fahrwerk.bremse" => "Wie stark die Bremsen zupacken.",
        "fahrwerk.grip" => "Wenig heißt: Es rutscht in den Kurven.",
        "fahrwerk.lenkung" => "Wie schnell das Motorrad einlenkt.",
        "fahrwerk.sturz" => "0 heißt kaum Stürze, bei 200 zählt jeder Fehler.",
        "luft.nicken" => "Wie schnell sich das Motorrad in der Luft vor und zurück dreht.",
        "luft.whip" => "Wie schnell es in der Luft quer geht.",
        "luft.landehilfe" => "Teilt Sprünge ein und dreht das Motorrad vor der Landung in den Hang. Bei 0 machst du alles selbst.",
        "kamera.sicht" => "Wie viel du aus dem Helm siehst.",
        "kamera.effekte" => "Wackeln, Fliehkraft und Unschärfe bei Tempo. Bei 0 bleibt alles ruhig.",
        _ => "",
    };
    static float Schritt(string key) => key switch { "motor.leistung" => .5f, "motor.spitze" => 1 / 3.6f, "motor.gewicht" => 5, "fahrwerk.bremse" or "kamera.sicht" => 1, "luft.nicken" or "luft.whip" or "fahrwerk.grip" => .5f, "fahrwerk.lenkung" or "luft.landehilfe" => .1f, _ => .05f };
    Menue.Posten Posten(string key)
    {
        int i = Array.FindIndex(REGLER, r => r.key == key);
        if (i < 0) return null;
        var r = REGLER[i];
        return new() { name = r.name, hilfe = Hilfe(key), min = r.min, max = r.max, schritt = Schritt(key), std = r.hol(WERK), hol = () => r.hol(werte), setz = w => Stelle(r, w), text = w => Zahl(r, w) };
    }
    void EinstellungenAn()
    {
        menue.Regler = Posten;
        menue.physik = new[] { "motor.leistung", "motor.spitze", "motor.gewicht", "fahrwerk.bremse", "fahrwerk.grip", "fahrwerk.lenkung", "luft.nicken", "luft.whip" };
        menue.sicht = new()
        {
            name = "Start-Sicht", hilfe = "So startest du. Beim Fahren wechselst du mit der Taste für die Ego-Sicht.", wahl = new[] { "Verfolger", "Ego" }, max = 1,
            hol = () => kam.ego ? 1 : 0, setz = v => SetzeSicht(v > .5f),
        };
        menue.Lage = () => (rennen.lauf.name, rennen.Endlos ? T.frei ? "Freies Fahren im Park" : $"Freies Fahren, Runde {rennen.Runde}" : (rennen.Runden > 1 ? $"Runde {rennen.Runde} von {rennen.Runden}" : Wertung.Uhr(rennen.zeit)) + (rennen.feld != null ? $", Platz {rennen.platz} von {rennen.Gesamt}" : ""));
        menue.Klang = gedrueckt => toene.Klick(gedrueckt);
        Einstellungen.Geaendert += Eingestellt;
        Eingestellt();
    }
    void Eingestellt()
    {
        neuZeigen = true;
        klang.regler = Einstellungen.Motor.Zahl;
        umgebung.regler = Einstellungen.Umgebung.Zahl;
        toene.regler = Einstellungen.Effekte.Zahl;
        if (!probe) AudioListener.volume = Einstellungen.Gesamt.Zahl;
    }
    void SetzeSicht(bool ego)
    {
        kam.ego = ego;
        neuZeigen = true;
        if (!probe) PlayerPrefs.SetInt("mx2-ego", ego ? 1 : 0);
    }
    /// Das Spiel steht: das Bild einmal neu aufbauen, damit man Sicht und Kamera gleich beurteilen kann
    void ZeigeNeu()
    {
        if (!neuZeigen) return;
        neuZeigen = false;
        Zeichne(rest / Fahrwerk.DT, 0);
        kam.Springe(bild, b.yaw);
    }

    // ---------- Ladebild ----------
    static bool gewechselt;
    int gezeigt;
    /// Nach einem Szenenwechsel sind die ersten Bilder noch schwarz: So lange bleibt das Ladebild stehen
    void Vorhang()
    {
        if (!gewechselt) return;
        Menue.Ladebild(T.id, Strecken.Info(T.id).name);
        if (Event.current.type == EventType.Repaint && ++gezeigt > 8) gewechselt = false;
    }

    // ---------- Bilder je Sekunde ----------
    float bildZeit;
    int bildZahl, bildRate;
    void Bildrate()
    {
        if (Event.current.type != EventType.Repaint) return;
        bildZeit += Time.unscaledDeltaTime;
        bildZahl++;
        if (bildZeit >= .5f) { bildRate = Mathf.RoundToInt(bildZahl / bildZeit); bildZeit = bildZahl = 0; }
        if (!Einstellungen.Zaehler.An || bildRate <= 0) return;
        Zeichen.Flaeche(new Rect(Zeichner.B / 2 - 71, 0, 142, 34), Zeichen.ERDE.Mit(.92f), false);
        Zeichner.Text(Zeichner.B / 2, 17, bildRate + " Bilder/s", 20, Zeichen.PAPIER, Schnitt.Halbfett, Rand.Mitte); // oben in der Mitte ist auch beim Fahren frei
    }

    // ---------- Fenster beim Fahren (F2) ----------
    void ReglerFenster()
    {
        const float BREIT = 460, ZEILE = 58;
        var f = new Rect(Zeichner.B - BREIT - 40, 40, BREIT, 160 + REGLER.Length * ZEILE);
        Zeichen.Flaeche(f, Zeichen.ERDE.Mit(.94f));
        Zeichen.Schrift(f.x + 28, f.y + 42, "Physik", 36, Zeichen.PAPIER);
        Zeichner.Text(f.xMax - 28, f.y + 42, "F2 schließt", 22, Zeichen.Matt, Schnitt.Normal, Rand.Rechts);
        for (int i = 0; i < REGLER.Length; i++)
        {
            var r = REGLER[i];
            float y = f.y + 96 + i * ZEILE, w = r.hol(werte);
            Zeichner.Text(f.x + 28, y, r.name, 24, Zeichen.PAPIER, Schnitt.Normal);
            Zeichner.Text(f.xMax - 28, y, Zahl(r, w), 24, Mathf.Approximately(w, r.hol(WERK)) ? Zeichen.Matt : Zeichen.GELB, Schnitt.Halbfett, Rand.Rechts);
            var bahn = new Rect(f.x + 28, y + 20, BREIT - 56, 6);
            float t = Mathf.InverseLerp(r.min, r.max, w), neu = Bedienung.Schieber(bahn, t, out bool hell);
            Zeichen.Flaeche(bahn, Zeichen.PAPIER.Mit(.22f), false);
            Zeichen.Flaeche(new Rect(bahn.x, bahn.y, bahn.width * t, 6), Zeichen.GELB, false);
            Zeichen.Kreis(bahn.x + bahn.width * t, bahn.center.y, hell ? 11 : 9, Zeichen.PAPIER);
            if (Mathf.Abs(neu - t) > 1e-5f) Stelle(r, Mathf.Lerp(r.min, r.max, neu));
        }
        var knopf = new Rect(f.x + 28, f.yMax - 60, BREIT - 56, 44);
        bool los = Bedienung.Knopf(knopf, out bool an);
        Zeichen.Schild(knopf, an ? Zeichen.GELB : Zeichen.PAPIER.Mit(.14f));
        Zeichner.Text(knopf.center.x, knopf.center.y, "Alles auf Standard", 24, an ? Zeichen.TINTE : Zeichen.PAPIER, Schnitt.Halbfett, Rand.Mitte);
        if (los) foreach (var r in REGLER) Stelle(r, r.hol(WERK));
    }
}
