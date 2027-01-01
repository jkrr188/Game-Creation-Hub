using System.Collections.Generic;
using Kampf;
using UnityEngine;
using static Kampf.Zeichner;

/// Die stille Liste vor dem Ergebnis: Namen links, ein Halbsatz rechts, einer nach dem anderen. Keine Zahlen außer dem Alter
public class MenschListe
{
    struct Reihe { public string links, rechts; public float ab, y; }

    const float REIHE = 46, OBEN = 236, AUF = 1.1f, ZU = .5f;
    static readonly (int art, string einer, string viele)[] TEILE =
    {
        (MenschEintrag.TOT, null, null),
        (MenschEintrag.VERBLUTET, "Am Boden verblutet", "Am Boden verblutet"),
        (MenschEintrag.AM_BODEN, "Lag schon am Boden", "Lagen schon am Boden"),
        (MenschEintrag.HAENDE, "Hatte die Hände oben", "Hatten die Hände oben"),
        (MenschEintrag.VERLETZT_LEBT, "Lebte noch, als du gegangen bist", "Lebten noch, als du gegangen bist"),
        (MenschEintrag.ERGEBEN_LEBT, "Hat sich ergeben und lebt", "Haben sich ergeben und leben"),
    };
    readonly List<Reihe> reihen = new();
    string kopf;
    float seit, rolle, letzte, zu = -1;
    bool da, offen;

    /// Nach dem Einsatz füllen. Ab Zwischenstand gescheitert und niemand neu: keine Liste
    public void Setze(bool geschafft, List<MenschEintrag> alle)
    {
        int tote = 0, neu = 0;
        foreach (var e in alle)
        {
            if (e.art > MenschEintrag.HAENDE) continue;
            tote++;
            if (!e.gezeigt) neu++;
        }
        reihen.Clear();
        seit = rolle = 0;
        zu = -1;
        offen = false;
        da = geschafft || neu > 0;
        if (!da) return;
        kopf = tote == 0 ? "Heute ist niemand durch dich gestorben." : tote == 1 ? "Ein Mensch ist heute durch dich gestorben." : tote + " Menschen sind heute durch dich gestorben.";
        // Viele Namen kommen zügiger, aber nie gehetzt. Schon gelesene stehen gleich da
        float t = 2.4f, takt = Mathf.Clamp(30f / Mathf.Max(1, neu), .5f, 1.1f), y = 0;
        foreach (var (art, einer, viele) in TEILE)
        {
            int n = 0;
            bool frisch = false;
            foreach (var e in alle) if (e.art == art) { n++; frisch |= !e.gezeigt; }
            if (n == 0) continue;
            if (einer != null)
            {
                if (y > 0) y += 34;
                if (frisch) t += .5f;
                reihen.Add(new Reihe { links = n == 1 ? einer : viele, ab = frisch ? t : 1.6f, y = y });
                if (frisch) t += takt;
                y += REIHE + 6;
            }
            foreach (var e in alle)
            {
                if (e.art != art) continue;
                reihen.Add(new Reihe { links = e.name + ", " + e.alter, rechts = e.kurz, ab = e.gezeigt ? 1.6f : t, y = y });
                if (!e.gezeigt) t += takt;
                e.gezeigt = true;
                y += REIHE;
            }
        }
        letzte = t;
    }

    /// true = die Seite steht gerade, Tasten gelten ihr
    public bool Offen => offen;
    public void Weiter() { if (offen && zu < 0 && seit > 1) zu = 0; }
    public void Schritt(float dt)
    {
        if (!offen) return;
        seit += dt;
        if (zu >= 0 && (zu += dt) >= ZU) { offen = da = false; return; }
        // Abspann: Was unten neu dazukommt, schiebt den Rest nach oben hinaus
        float unterste = 0;
        foreach (var r in reihen) if (r.ab <= seit + .3f) unterste = Mathf.Max(unterste, r.y);
        float ziel = Mathf.Max(0, OBEN + unterste - (H - 190));
        rolle = Mathf.Lerp(rolle, ziel, 1 - Mathf.Exp(-dt * 2.2f));
    }

    /// Anstelle der Ergebnisseite; false = fertig, das Ergebnis ist dran
    public bool Zeichne()
    {
        if (!da) return false;
        offen = true;
        var e = Event.current;
        // Loslassen verbrauchen, sonst drückt derselbe Klick auf der nächsten Seite einen Knopf
        if (e.type == EventType.MouseUp && e.button == 0) { Weiter(); e.Use(); return true; }
        if (e.type != EventType.Repaint) return true;
        float aus = zu < 0 ? 1 : 1 - zu / ZU, mx = B / 2;
        Flaeche(new Rect(0, 0, B, H), Color.black.Mit(.96f * Mathf.Clamp01(seit / AUF) * Mathf.Lerp(.35f, 1, aus)), false);
        Text(mx, 132, kopf, 28, Papier.Mit(.92f * Blende(seit - 1) * aus), Schnitt.Halbfett, Rand.Mitte);
        foreach (var r in reihen)
        {
            float y = OBEN + r.y - rolle, a = Blende((seit - r.ab) / 1.2f) * Mathf.Clamp01((y - 176) / 40) * Mathf.Clamp01((H - 96 - y) / 40) * aus;
            if (a <= 0) continue;
            if (r.rechts == null) { Text(mx, y, r.links, 20, Papier.Mit(.5f * a), Schnitt.Normal, Rand.Mitte); continue; }
            Text(mx - 20, y, r.links, 25, Papier.Mit(a), Schnitt.Halbfett, Rand.Rechts);
            Text(mx + 20, y, r.rechts, 21, Papier.Mit(.66f * a));
        }
        Text(mx, H - 52, "Weiter mit Klick oder Enter", 17, Papier.Mit(.38f * Blende(seit - Mathf.Min(5, letzte)) * aus), Schnitt.Normal, Rand.Mitte);
        return true;
    }
    static float Blende(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
}
