using Basis.Hub;
using Kampf;
using Mx;
using UnityEngine;

/// Regler: Werte aus dem Hub (werte.json) und das Fenster im Spiel (F2). Die Liste REGLER steht in Motocross.cs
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

    void ReglerFenster()
    {
        const float BREIT = 460, ZEILE = 58;
        var std = new MotorradWerte();
        var f = new Rect(Zeichner.B - BREIT - 40, 40, BREIT, 228 + REGLER.Length * ZEILE);
        Zeichner.Flaeche(f, Zeichen.ERDE.Mit(.94f));
        Zeichner.Text(f.x + 28, f.y + 38, "Regler", 32, Zeichen.PAPIER, Schnitt.Fett);
        Zeichner.Text(f.xMax - 28, f.y + 38, "F2 schließt", 22, Zeichen.Matt, Schnitt.Normal, Rand.Rechts);
        for (int i = 0; i < REGLER.Length; i++)
        {
            var r = REGLER[i];
            float y = f.y + 88 + i * ZEILE, w = r.hol(werte);
            bool anders = !Mathf.Approximately(w, r.hol(std));
            string zahl = (r.faktor * w).ToString(r.max * r.faktor > 40 ? "0" : "0.0") + " " + r.einheit;
            Zeichner.Text(f.x + 28, y, r.name, 24, Zeichen.PAPIER, Schnitt.Normal);
            Zeichner.Text(f.xMax - 28, y, zahl.TrimEnd(), 24, anders ? Zeichen.GELB : Zeichen.Matt, Schnitt.Halbfett, Rand.Rechts);
            var bahn = new Rect(f.x + 28, y + 20, BREIT - 56, 6);
            float t = Mathf.InverseLerp(r.min, r.max, w), neu = Bedienung.Schieber(bahn, t, out bool hell);
            Zeichner.Flaeche(bahn, Zeichen.PAPIER.Mit(.22f));
            Zeichner.Flaeche(new Rect(bahn.x, bahn.y, bahn.width * t, 6), Zeichen.GELB);
            Zeichen.Kreis(bahn.x + bahn.width * t, bahn.center.y, hell ? 11 : 9, Zeichen.PAPIER);
            if (Mathf.Abs(neu - t) < 1e-5f) continue;
            r.setz(werte, Mathf.Lerp(r.min, r.max, neu));
            NeueWerte();
            if (!probe) PlayerPrefs.SetFloat("mx2-" + r.name, r.hol(werte));
        }
        // Bildgüte: gilt sofort, die Regelung darunter steht in Guete.cs
        float by = f.yMax - 136, bw = (BREIT - 56 - 100 - 16) / 3;
        Zeichner.Text(f.x + 28, by + 22, "Bild", 24, Zeichen.PAPIER, Schnitt.Normal);
        for (int i = 0; i < Guete.NAMEN.Length; i++)
        {
            var q = new Rect(f.x + 128 + i * (bw + 8), by, bw, 44);
            bool nimm = Bedienung.Knopf(q, out bool drauf), gilt = (int)Guete.Gewaehlt == i;
            Zeichner.Flaeche(q, gilt ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(drauf ? .30f : .12f));
            Zeichner.Text(q.center.x, q.center.y, Guete.NAMEN[i], 18, gilt ? Zeichen.TINTE : Zeichen.PAPIER, Schnitt.Halbfett, Rand.Mitte, false, q.width - 8);
            if (nimm) Guete.Waehle((Guete.Wahl)i);
        }
        var knopf = new Rect(f.x + 28, f.yMax - 60, BREIT - 56, 44);
        bool los = Bedienung.Knopf(knopf, out bool an);
        Zeichner.Flaeche(knopf, an ? Zeichen.GELB : Zeichen.PAPIER.Mit(.14f));
        Zeichner.Text(knopf.center.x, knopf.center.y, "Alles auf Standard", 24, an ? Zeichen.TINTE : Zeichen.PAPIER, Schnitt.Halbfett, Rand.Mitte);
        if (!los) return;
        foreach (var r in REGLER)
        {
            r.setz(werte, r.hol(std));
            PlayerPrefs.DeleteKey("mx2-" + r.name);
        }
        NeueWerte();
    }
}
