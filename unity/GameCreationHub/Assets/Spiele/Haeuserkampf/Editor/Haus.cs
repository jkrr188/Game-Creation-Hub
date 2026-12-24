using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Altbau: Fassade mit echter Tiefe (Laibungen, Faschen, Verdachungen, Gesimse, Balkone, Bossen im Erdgeschoss),
/// Mansarddach, Schornsteine, Fallrohre und auf Wunsch Granatlöcher mit offenem Zimmer dahinter.
/// Lokal: X = Breite, Y = hoch, +Z = Straße, Ursprung = Mitte der Grundfläche.
public class Haus
{
    public struct Stueck { public string art; public Vector3 p; public float yaw; public int variante; } // gemeinsam benutzte Teile (Fenster, Balkone …)
    public struct Fleck { public string mat; public Vector3 p, richtung; public Vector2 g; public float dreh; public Rect uv; }
    public readonly Netz N = new(); public readonly List<Stueck> stuecke = new(); public readonly List<Fleck> flecken = new(); public readonly List<Vector3> loecher = new();
    readonly Zufall z; readonly int ton; readonly string wand, stuck, sockel; readonly int stil; readonly float schaden;
    public readonly int etagen; public const float EG = 4.3f, H = 3.45f, LEIB = .30f; public float Hoehe => EG + (etagen - 1) * H + .75f;
    public readonly int laden; // Feld auf dem Schilder-Blatt, −1 = kein Laden

    public Haus(int saat, float schaden, int etagen = 0)
    {
        z = new Zufall(saat); ton = z.I(0, Materialien.Putz.Length); stil = z.I(0, 10) switch { < 5 => 0, < 8 => 1, _ => 2 }; this.schaden = schaden;
        this.etagen = etagen > 0 ? etagen : z.I(4, 6); wand = stil == 2 ? z.Aus("klinker", "klinker", "klinker_hell") : "putz" + ton + (schaden < .3f ? "a" : schaden < .62f ? "b" : "c"); stuck = "stuck" + ton; sockel = "sockel" + ton; laden = z.Ja(.5f) ? z.I(0, 16) : -1;
        N.versatz = new Vector2(z.Z(0, 40), z.Z(0, 40));
    }

    // Maske: R Ziegel frei, G Schmutz, B Flecken – unten und unter dem Dach mehr
    void Farbe(float y, float extra = 0)
    {
        float unten = Mathf.Clamp01(1 - y / 3.2f), oben = Mathf.Clamp01((y - Hoehe + 2.2f) / 2);
        N.farbe = new Color(1, Mathf.Clamp01(.45f + schaden * .4f + unten * .4f + oben * .3f + extra), 1, 1);
    }
    void Wand(string mat, float x0, float x1, float y0, float y1, float zz = 0)
    {   // in Streifen, damit die Masken-Gewichte über die Höhe wechseln
        for (float y = y0; y < y1 - 1e-3f;) { float b = Mathf.Min(y1, y + 1.2f); int i = N.Ecken; Farbe((y + b) / 2); N.Wand(mat, x0, x1, y, b, zz); y = b; }
        N.farbe = Color.white;
    }
    /// Öffnung mit Laibung: Wandstücke links/rechts/oben/unten macht der Aufrufer
    void Laibung(string mat, float xm, float w, float y0, float y1, float t, float z0 = 0)
    {
        float a = xm - w / 2, b = xm + w / 2; N.farbe = new Color(.1f, .6f, .6f, 1);
        N.Flaeche(mat, new(a, y0, z0), new(a, y1, z0), new(a, y1, z0 - t), new(a, y0, z0 - t), Vector3.right); N.Flaeche(mat, new(b, y0, z0), new(b, y1, z0), new(b, y1, z0 - t), new(b, y0, z0 - t), Vector3.left);
        N.Flaeche(mat, new(a, y1, z0), new(b, y1, z0), new(b, y1, z0 - t), new(a, y1, z0 - t), Vector3.down); N.Flaeche(stuck, new(a, y0, z0), new(b, y0, z0), new(b, y0, z0 - t), new(a, y0, z0 - t), Vector3.up); N.farbe = Color.white;
    }
    static readonly Vector2[] GURT = { new(0, 0), new(.05f, 0), new(.05f, .05f), new(.09f, .09f), new(.14f, .11f), new(.14f, .17f), new(.10f, .20f), new(.04f, .24f), new(0, .26f) };
    static readonly Vector2[] BANK = { new(0, 0), new(.06f, 0), new(.10f, .03f), new(.17f, .05f), new(.17f, .10f), new(0, .125f) };
    static readonly Vector2[] KRANZ = { new(0, 0), new(.06f, 0), new(.06f, .10f), new(.12f, .16f), new(.12f, .30f), new(.20f, .34f), new(.44f, .38f), new(.50f, .40f), new(.50f, .52f), new(.55f, .55f), new(.60f, .62f), new(.60f, .68f), new(0, .75f) };
    static readonly Vector2[] FASCHE = { new(0, 0), new(.045f, 0), new(.06f, .02f), new(.06f, .13f), new(.04f, .15f), new(0, .15f) };
    static readonly Vector2[] DACHL = { new(0, 0), new(.05f, 0), new(.08f, .05f), new(.16f, .08f), new(.22f, .10f), new(.22f, .15f), new(.18f, .18f), new(0, .22f) };

    void Einfassung(float xm, float w, float y0, float y1, int kopf)
    {
        float a = xm - w / 2, b = xm + w / 2;
        foreach (var (x, s) in new[] { (a, -1), (b, 1) })
        {   // senkrechte Faschen als gebrochener Kasten
            N.Kasten(stuck, new(x + s * .075f, (y0 + y1) / 2, .03f), new(.15f, y1 - y0, .06f), .015f);
        }
        N.Profil(stuck, FASCHE, a - .15f, b + .15f, y1, 0); N.Profil(stuck, BANK, a - .22f, b + .22f, y0 - .125f, 0);
        if (kopf == 1) { N.Kasten(stuck, new(xm, y1 + .26f, .035f), new(w + .2f, .22f, .07f), .01f); N.Profil(stuck, DACHL, a - .26f, b + .26f, y1 + .36f, 0); foreach (var s in new[] { -1, 1 }) N.Kasten(stuck, new(xm + s * (w / 2 + .12f), y1 + .22f, .09f), new(.11f, .30f, .18f), .03f); }
        if (kopf == 2)
        {   // Dreiecksgiebel
            N.Profil(stuck, DACHL, a - .28f, b + .28f, y1 + .20f, 0); float h = .46f, l = w / 2 + .28f, y = y1 + .40f;
            N.Dreieck(stuck, N.Ecke(new(xm + l, y, .05f), Vector3.forward), N.Ecke(new(xm, y + h, .05f), Vector3.forward), N.Ecke(new(xm - l, y, .05f), Vector3.forward));
            foreach (var s in new[] { -1, 1 }) { var wi = Mathf.Atan2(h, l) * Mathf.Rad2Deg; N.Push(Matrix4x4.TRS(new(xm + s * l / 2, y + h / 2, 0), Quaternion.Euler(0, 0, -s * wi), Vector3.one)); float hl = Mathf.Sqrt(l * l + h * h) / 2 + .02f; N.Profil(stuck, DACHL, -hl, hl, -.02f, 0); N.Pop(); }
        }
        if (kopf == 3) { N.Kasten(stuck, new(xm, y1 + .16f, .07f), new(.26f, .40f, .14f), .03f); N.Profil(stuck, DACHL, a - .2f, b + .2f, y1 + .34f, 0); }
    }

    /// Eine Fassade: Breite w, Mitte bei x = 0, Ebene z = 0. haupt = Straßenseite mit Tür/Laden; loch = Etage mit Granatloch
    float breite;
    void Fassade(float w, bool haupt, bool reich, int loch)
    {
        breite = w;
        int n = Mathf.Max(2, Mathf.RoundToInt(w / 2.75f)); float a = w / n; float X(int i) => w / 2 - a * (i + .5f);
        int tuer = haupt ? z.I(0, n) : -1; bool tor = haupt && a > 2.6f && z.Ja(.35f); bool ladenHier = haupt && laden >= 0 && n >= 3; int lochX = loch > 0 ? z.I(0, Mathf.Max(1, n - 1)) : -1;
        // Erdgeschoss
        float sH = .75f; string eg = stil == 2 ? sockel : wand; bool bossen = stil == 0 && reich;
        for (int i = 0; i < n; i++)
        {
            float xm = X(i), l = xm - a / 2, r = xm + a / 2, ow, y0, y1; string art;
            if (i == tuer) { ow = tor ? 2.3f : 1.5f; y0 = 0; y1 = tor ? 3.35f : 3.15f; art = tor ? "tor" : "tuer"; }
            else if (ladenHier && Mathf.Abs(i - tuer) <= 3) { ow = Mathf.Min(a - .5f, 2.2f); ow = 2.05f; y0 = .55f; y1 = 3.05f; art = "laden"; if (ow > a - .3f) { ow = 1.2f; art = "fenster"; y0 = 1.15f; y1 = 3.3f; } }
            else { ow = 1.2f; y0 = 1.15f; y1 = 3.3f; art = "fenster"; }
            Wand(sockel, l, xm - ow / 2, 0, Mathf.Min(sH, 9), .07f); Wand(sockel, xm + ow / 2, r, 0, sH, .07f); if (y0 > sH) Wand(sockel, xm - ow / 2, xm + ow / 2, 0, sH, .07f); else if (y0 > 0) Wand(sockel, xm - ow / 2, xm + ow / 2, 0, y0, .07f);
            if (y0 < sH) { foreach (var s in new[] { -1, 1 }) N.Flaeche(sockel, new(xm + s * ow / 2, y0, .07f), new(xm + s * ow / 2, sH, .07f), new(xm + s * ow / 2, sH, 0), new(xm + s * ow / 2, y0, 0), Vector3.left * s); }
            if (bossen)
            {   // waagrechte Fugen: Schichten springen 4 cm vor
                for (float y = sH; y < EG - .35f; y += .42f) foreach (var (p, q) in new[] { (l, xm - ow / 2), (xm + ow / 2, r), (xm - ow / 2, xm + ow / 2) })
                {
                    bool mitte = p == xm - ow / 2 && q == xm + ow / 2; float yo = Mathf.Min(EG - .35f, y + .42f); if (mitte && (y < y1 && yo > y0)) { if (yo > y1) Wand(eg, p, q, Mathf.Max(y, y1), yo); if (y < y0) Wand(eg, p, q, y, y0); continue; }
                    Farbe(y); float f = .035f, d = .045f; N.Wand(eg, p, q, y + f, yo - f, d); N.Flaeche(eg, new(p, yo - f, d), new(q, yo - f, d), new(q, yo, 0), new(p, yo, 0), new Vector3(0, .8f, .6f)); N.Flaeche(eg, new(p, y + f, d), new(q, y + f, d), new(q, y, 0), new(p, y, 0), new Vector3(0, -.8f, .6f)); N.farbe = Color.white;
                }
            }
            else { Wand(eg, l, xm - ow / 2, sH, EG - .35f); Wand(eg, xm + ow / 2, r, sH, EG - .35f); if (y0 > sH) Wand(eg, xm - ow / 2, xm + ow / 2, sH, y0); Wand(eg, xm - ow / 2, xm + ow / 2, y1, EG - .35f); }
            Laibung(eg, xm, ow, y0, y1, LEIB); int var = z.I(0, 100);
            if (art == "fenster") { if (!bossen) Einfassung(xm, ow, y0, y1, 0); else N.Kasten(stuck, new(xm, y1 + .2f, .07f), new(.3f, .42f, .16f), .03f); }
            stuecke.Add(new Stueck { art = art, p = new(xm, y0, -LEIB), variante = var });
            if (art == "laden" && z.Ja(.4f)) stuecke.Add(new Stueck { art = "markise", p = new(xm, y1 + .12f, .02f), variante = var });
            if (haupt && i == tuer) { N.Kasten("bordstein", new(xm, .07f, .22f), new(ow + .3f, .14f, .5f), .02f); if (!tor && stil != 1) Einfassung(xm, ow, y0 + .1f, y1, 2); }
        }
        foreach (var s in new[] { -1, 1 }) { N.Kasten(sockel, new(s * w / 2, sH / 2, 0), new(.14f, sH, .14f)); if (bossen) { N.farbe = new Color(1, .6f, 1, 1); N.Kasten(eg, new(s * w / 2, (sH + EG - .35f) / 2, 0), new(.088f, EG - .35f - sH, .088f)); N.farbe = Color.white; } } // Ecken schließen
        N.Profil(sockel, new[] { new Vector2(.07f, 0), new Vector2(.09f, .02f), new Vector2(0, .1f) }, -w / 2, w / 2, sH, 0, false);
        if (ladenHier) { int f = laden; float bx = X(Mathf.Clamp(tuer + (tuer >= n / 2 ? -1 : 1), 0, n - 1)); float bw = Mathf.Min(w * .6f, 4f); bx = Mathf.Clamp(bx, -w / 2 + bw / 2 + .1f, w / 2 - bw / 2 - .1f); N.Kasten("rahmen1", new(bx, 3.55f, .11f), new(bw + .1f, bw / 4 * .8f + .1f, .1f), .02f); float hh = bw / 4 * .4f; N.Flaeche("schilder", new(bx + bw / 2, 3.55f - hh, .165f), new(bx + bw / 2, 3.55f + hh, .165f), new(bx - bw / 2, 3.55f + hh, .165f), new(bx - bw / 2, 3.55f - hh, .165f), Vector3.forward, new Rect(f % 2 * .5f + .004f, 1 - (f / 2 + 1) * .125f + .004f, .492f, .117f)); }
        Wand(eg, -w / 2, w / 2, EG - .35f, EG - .001f); N.Profil(stuck, GURT, -w / 2, w / 2, EG - .28f, 0);
        // Obergeschosse
        for (int e = 1; e < etagen; e++)
        {
            float y = EG + (e - 1) * H; bool bel = e == 1 && stil == 0 && reich; float ow = 1.2f, y0 = y + (bel ? .55f : .85f), y1 = y0 + 2.15f; int kopf = !reich ? 0 : stil == 1 ? (e == 1 ? 1 : 0) : e == 1 ? 2 : e == 2 ? 1 : e == etagen - 1 ? 0 : 3;
            for (int i = 0; i < n; i++)
            {
                float xm = X(i), l = xm - a / 2, r = xm + a / 2;
                if (loch == e && (i == lochX || i == lochX + 1 && n > 3 && schaden > .5f)) { Loch(l, r, y, y + H); continue; }
                Wand(wand, l, xm - ow / 2, y, y + H); Wand(wand, xm + ow / 2, r, y, y + H); Wand(wand, xm - ow / 2, xm + ow / 2, y, y0); Wand(wand, xm - ow / 2, xm + ow / 2, y1, y + H); Laibung(wand, xm, ow, y0, y1, LEIB);
                Einfassung(xm, ow, y0, y1, kopf == 2 && i % 2 == 1 ? 1 : kopf); stuecke.Add(new Stueck { art = "fenster", p = new(xm, y0, -LEIB), variante = z.I(0, 100) });
                if (reich && kopf != 0 && stil == 0) N.Kasten(stuck, new(xm, (y + y0) / 2 + .06f, .025f), new(ow + .1f, Mathf.Max(.1f, y0 - y - .45f), .05f), .02f); // Brüstungsfeld
            }
            if (e < etagen - 1 && reich) N.Profil(stuck, GURT, -w / 2, w / 2, y + H - .13f, 0);
        }
        // Balkone in einer Achse, übereinander
        if (reich && haupt && n >= 3 && z.Ja(.72f)) foreach (int ax in n >= 5 && z.Ja(.6f) ? new[] { 1, n - 2 } : new[] { z.I(1, n - 1) }) for (int e = 1; e < etagen - (z.Ja(.5f) ? 1 : 0); e++) if (loch != e && loch != e + 1 && loch != e - 1) stuecke.Add(new Stueck { art = "balkon", p = new(X(ax), EG + (e - 1) * H + (e == 1 && stil == 0 ? .40f : .70f), 0), variante = z.I(0, 100) });
        // Kranzgesims mit Konsolen
        float yk = EG + (etagen - 1) * H; N.Profil(stuck, KRANZ, -w / 2, w / 2, yk, 0); if (reich && stil != 1) for (float x = -w / 2 + .3f; x < w / 2 - .2f; x += .62f) N.Kasten(stuck, new(x, yk + .25f, .24f), new(.15f, .22f, .32f), .03f);
        if (reich && stil == 0 && z.Ja(.6f)) foreach (var s in new[] { -1, 1 }) for (float y = EG + .1f; y < yk - .4f; y += .5f) N.Kasten(stuck, new(s * (w / 2 - ((int)(y / .5f) % 2 == 0 ? .26f : .2f)), y + .24f, .03f), new((int)(y / .5f) % 2 == 0 ? .52f : .40f, .46f, .07f), .02f); // Eckquader
        // Spuren
        Vector3 vor = Vector3.forward; for (int i = 0; i < w * (reich ? 1.0f : .3f) * (.4f + schaden); i++) Fl(new Fleck { mat = "d_einschuss", p = new(z.Z(-w / 2 + .3f, w / 2 - .3f), z.Z(.6f, 1) * z.Z(1.2f, 9), 0), richtung = vor, g = Vector2.one * z.Z(.25f, .7f), dreh = z.Z(0, 360), uv = new Rect(z.I(0, 4) * .25f, z.I(0, 4) * .25f, .25f, .25f) });
        for (int i = 0; i < w / 2.6f; i++) Fl(new Fleck { mat = "d_lauf", p = new(z.Z(-w / 2 + 1, w / 2 - 1), z.Z(3, Hoehe - 2.5f), 0), richtung = vor, g = new(z.Z(1.2f, 2.6f), z.Z(2, 4.5f)), uv = new Rect(0, 0, 1, 1) });
        if (z.Ja(schaden * .8f)) { int i = z.I(0, n), e = z.I(1, etagen); Fl(new Fleck { mat = "d_russ", p = new(X(i), EG + (e - 1) * H + 4.1f, 0), richtung = vor, g = new(2.8f, 3.6f), uv = new Rect(0, 0, 1, 1) }); }
        if (haupt && z.Ja(.5f)) { int k = z.I(0, 4); for (int i = 0; i < z.I(1, 4); i++) Fl(new Fleck { mat = "d_plakat" + k, p = new(X(Mathf.Clamp(tuer + (tuer > 0 ? -1 : 1), 0, n - 1)) + a / 2 + i * .02f, 1.75f, .07f), richtung = vor, g = new(.62f, 1.24f), dreh = z.Z(-3, 3), uv = new Rect(k * .25f, 0, .25f, 1) }); }
    }
    void Fl(Fleck f) { f.p = N.M.MultiplyPoint3x4(f.p); f.richtung = N.M.MultiplyVector(f.richtung); flecken.Add(f); }

    /// Granatloch: Wand in Ziegelgröße gerastert, im Loch fehlen die Ziegel → gezackter Rand mit Wandstärke, dahinter ein Zimmer
    void Loch(float l, float r, float y0, float y1)
    {
        const float bx = .25f, by = .125f, D = .42f; int nx = Mathf.RoundToInt((r - l) / bx), ny = Mathf.RoundToInt((y1 - y0) / by); float dx = (r - l) / nx, dy = (y1 - y0) / ny; var weg = new bool[nx, ny]; var nah = new bool[nx, ny]; float s = z.Z(0, 90), cx = (r - l) / 2, cy = 1.75f;
        for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
        {
            float x = (i + .5f) * dx - cx + (j % 2) * .06f, y = (j + .5f) * dy - cy, d = Mathf.Sqrt(x * x / 1.35f + y * y / 1.9f) + (Mathf.PerlinNoise(s + i * .33f, s + j * .19f) - .5f) * .75f; weg[i, j] = d < .82f; nah[i, j] = d < 1.12f;
        }
        bool W(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny && weg[i, j];
        for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
        {
            float x0 = l + i * dx, x1 = x0 + dx, a = y0 + j * dy, b = a + dy; if (weg[i, j]) continue; float vor = nah[i, j] ? -.035f + z.Z(-.012f, .012f) : 0; Farbe(a, .35f); if (nah[i, j]) { const float u = .07f; N.Wand("ziegel", x0 - (W(i - 1, j) ? 0 : u), x1 + (W(i + 1, j) ? 0 : u), a - (W(i, j - 1) ? 0 : u), b + (W(i, j + 1) ? 0 : u), vor); /* Überlapp, sonst Schlitze zum Himmel */ } else N.Wand(wand, x0, x1, a, b, vor); N.farbe = Color.white;
            if (W(i - 1, j)) N.Flaeche("ziegel", new(x0, a, vor), new(x0, b, vor), new(x0, b, -D), new(x0, a, -D), Vector3.left); if (W(i + 1, j)) N.Flaeche("ziegel", new(x1, a, vor), new(x1, b, vor), new(x1, b, -D), new(x1, a, -D), Vector3.right);
            if (W(i, j - 1)) N.Flaeche("ziegel", new(x0, a, vor), new(x1, a, vor), new(x1, a, -D), new(x0, a, -D), Vector3.down); if (W(i, j + 1)) N.Flaeche("ziegel", new(x0, b, vor), new(x1, b, vor), new(x1, b, -D), new(x0, b, -D), Vector3.up);
        }
        // Zimmer dahinter: Tapete, Dielen, Decke, herabhängende Balken
        float t = -4.2f, L = Mathf.Max(l - .4f, -breite / 2 + .45f), R = Mathf.Min(r + .4f, breite / 2 - .45f); /* nie durch die Nachbarfassade */ N.farbe = Color.white; N.Wand("tapete", L, R, y0 + .2f, y1, t); N.Flaeche("tapete", new(L, y0, -D), new(L, y1, -D), new(L, y1, t), new(L, y0, t), Vector3.right); N.Flaeche("tapete", new(R, y0, -D), new(R, y1, -D), new(R, y1, t), new(R, y0, t), Vector3.left);
        N.Kasten("dielen", new((l + r) / 2, y0 + .1f, (t - D) / 2 + .1f), new(R - L, .22f, -t - D + .3f)); N.Flaeche("altputz", new(L, y1 - .02f, -D), new(R, y1 - .02f, -D), new(R, y1 - .02f, t), new(L, y1 - .02f, t), Vector3.down);
        for (int i = 0; i < 4; i++) { var p = new Vector3(z.Z(l + .4f, r - .4f), y1 - .1f, z.Z(-1.6f, -.5f)); N.Rohr("bretter", p, p + new Vector3(z.Z(-.5f, .5f), -z.Z(.5f, 1.4f), z.Z(.1f, .9f)), .05f, .04f, 4, true); }
        for (int i = 0; i < 24; i++) N.Brocken(z.Aus("ziegel", "beton", "altputz"), new(z.Z(l + .3f, r - .3f), y0 + .25f, z.Z(-1.6f, -.1f)), Vector3.one * z.Z(.08f, .3f), z.r);
        loecher.Add(N.M.MultiplyPoint3x4(new((l + r) / 2, 0, 0))); Fl(new Fleck { mat = "d_russ", p = new((l + r) / 2, y1 + 1.0f, 0), richtung = Vector3.forward, g = new(r - l + .8f, 3.4f), uv = new Rect(0, 0, 1, 1) });
    }

    /// seiten: 0 vorn, 1 rechts (+X), 2 hinten, 3 links. art: 0 = verdeckt, 1 = Brandwand/Hof, 2 = Straße
    public void Baue(float w, float t, int[] seiten, int loch)
    {
        for (int s = 0; s < 4; s++)
        {
            float b = s % 2 == 0 ? w : t, d = s % 2 == 0 ? t / 2 : w / 2; N.Push(Matrix4x4.TRS(Quaternion.Euler(0, s * 90, 0) * new Vector3(0, 0, d), Quaternion.Euler(0, s * 90, 0), Vector3.one)); int von = stuecke.Count;
            if (seiten[s] == 2) Fassade(b, s == 0, true, s == 0 ? loch : 0); else if (seiten[s] == 1) { Wand("altputz", -b / 2, b / 2, 0, Hoehe - .1f); if (s == 2) Hof(b); }
            for (int i = von; i < stuecke.Count; i++) { var q = stuecke[i]; q.p = N.M.MultiplyPoint3x4(q.p); q.yaw = s * 90; stuecke[i] = q; }
            N.Pop();
        }
        Dach(w, t, seiten);
    }
    void Hof(float b) { int n = Mathf.Max(2, Mathf.RoundToInt(b / 3)); for (int e = 0; e < etagen; e++) for (int i = 0; i < n; i++) { float x = -b / 2 + b / n * (i + .5f), y = e == 0 ? 1.2f : EG + (e - 1) * H + .8f; N.Wand("glas_leer", x - .55f, x + .55f, y, y + 1.8f, .01f); N.Profil(stuck, BANK, x - .65f, x + .65f, y - .12f, 0); } }

    void Dach(float w, float t, int[] seiten)
    {
        float y = Hoehe - .02f, h1 = 2.7f, ein = 1.0f, h2 = 1.1f; string mat = stil == 1 ? "schiefer" : "dach"; float x0 = -w / 2, x1 = w / 2, za = t / 2 + .45f, zb = -t / 2 - .3f;
        var p = new[] { new Vector3(0, y, za), new Vector3(0, y + h1, t / 2 - ein), new Vector3(0, y + h1 + h2, 0), new Vector3(0, y + h1, -t / 2 + ein), new Vector3(0, y, zb) };
        for (int i = 0; i < 4; i++) { Vector3 a = p[i], b = p[i + 1], d = b - a; var nn = Vector3.Cross(d, Vector3.right).normalized; if (nn.y < 0) nn = -nn; float l = d.magnitude, u = N.versatz.x; Vector3 A = a, B = b; N.Flaeche(mat, new(x1, A.y, A.z), new(x1, B.y, B.z), new(x0, B.y, B.z), new(x0, A.y, A.z), nn, new Rect(u, 0, w, l)); }
        foreach (var s in new[] { -1, 1 }) { float x = s < 0 ? x0 : x1; var nn = Vector3.right * s; int m = N.Ecke(new(x, y, 0), nn); for (int i = 0; i < 4; i++) { int a = N.Ecke(p[i] + Vector3.right * x, nn), b = N.Ecke(p[i + 1] + Vector3.right * x, nn); if (s > 0) N.Dreieck("altputz", m, b, a); else N.Dreieck("altputz", m, a, b); } }
        N.Rohr("blech", new(x0, y + .02f, za + .06f), new(x1, y + .02f, za + .06f), .085f, -1, 8, true); // Rinne
        float fx = x1 - .22f; N.Rohr("blech", new(fx, y, za), new(fx, y - .7f, t / 2 + .12f), .05f); for (float yy = y - .7f; yy > .3f; yy -= 3) N.Rohr("blech", new(fx, yy, t / 2 + .12f), new(fx, Mathf.Max(.25f, yy - 3), t / 2 + .12f), .055f, -1, 10); for (float yy = 1.2f; yy < y - 1; yy += 2.4f) N.Kasten("eisen", new(fx, yy, t / 2 + .08f), new(.16f, .05f, .16f));
        int n = Mathf.Max(1, Mathf.RoundToInt(w / 3.4f)); for (int i = 0; i < n; i++)
        {   // Gauben
            float x = x0 + w / n * (i + .5f), zf = t / 2 + .02f, yb = y + .55f; if (z.Ja(.15f)) continue; N.Kasten("blech", new(x, yb + .85f, zf - .75f), new(1.5f, 1.8f, 1.5f), .02f); N.Kasten(stuck, new(x, yb + .82f, zf + .02f), new(1.36f, 1.62f, .08f), .02f);
            float u = z.I(0, 8) is 3 or 7 ? 0 : z.Aus(0, 1, 2); N.Flaeche("scheibe", new(x + .48f, yb + .2f, zf + .07f), new(x + .48f, yb + 1.45f, zf + .07f), new(x - .48f, yb + 1.45f, zf + .07f), new(x - .48f, yb + .2f, zf + .07f), Vector3.forward, new Rect(u * .25f, .5f, .25f, .5f)); N.Kasten("rahmen0", new(x, yb + .82f, zf + .09f), new(.07f, 1.28f, .04f), .01f);
            N.Push(new Vector3(x, yb + 1.76f, zf - .7f)); foreach (var s in new[] { -1, 1 }) { N.Push(Matrix4x4.TRS(new(s * .42f, .16f, 0), Quaternion.Euler(0, 0, -s * 24), Vector3.one)); N.Kasten(mat, Vector3.zero, new(1.0f, .07f, 1.75f), .01f); N.Pop(); } N.Pop();
        }
        for (int i = 0; i < z.I(1, 4); i++) { float x = z.Z(x0 + 1, x1 - 1), zz = z.Z(-1.5f, 1.5f), hh = z.Z(1.2f, 2); N.Kasten("ziegel", new(x, y + h1 + h2 + hh / 2 - .5f, zz), new(z.Z(.6f, 1.3f), hh + .6f, .55f), .01f); N.Kasten("beton", new(x, y + h1 + h2 + hh - .16f, zz), new(1.4f, .1f, .7f), .01f); N.Rohr("rost", new(x, y + h1 + h2 + hh - .1f, zz), new(x, y + h1 + h2 + hh + .35f, zz), .1f, -1, 10); }
        if (z.Ja(.5f)) { float x = z.Z(x0 + 1, x1 - 1); var u = new Vector3(x, y + h1 + h2 - .2f, .4f); N.Rohr("eisen", u, u + Vector3.up * 2.4f, .02f); for (int i = 0; i < 4; i++) N.Rohr("eisen", u + new Vector3(-.5f + i * .06f, 1.5f + i * .25f, 0), u + new Vector3(.5f - i * .06f, 1.5f + i * .25f, 0), .008f, -1, 4); }
    }

    // ---- Gemeinsame Teile: einmal als Netz, hundertfach gesetzt ----
    public static readonly string[] FensterArten = { "f0", "f1", "f2", "f3", "f4", "f5", "f6", "f7", "kaputt0", "kaputt1", "bretter" };
    /// Fenster 1,20 × 2,15 m, Ursprung unten Mitte, Vorderkante der Laibung liegt bei +LEIB
    public static Netz Fenster(int art, int rahmen, int saat)
    {
        var N = new Netz(); var z = new Zufall(saat); const float w = 1.2f, h = 2.15f, k = 1.42f, d = .06f; string R = "rahmen" + rahmen; float zz = .05f;
        void B(float x, float y, float bw, float bh, float t = d, float dz = 0) => N.Kasten(R, new(x, y, zz + dz), new(bw, bh, t), .008f);
        B(0, .04f, w, .08f); B(0, h - .04f, w, .08f); B(-w / 2 + .04f, h / 2, .08f, h); B(w / 2 - .04f, h / 2, .08f, h); B(0, k, w, .10f, .09f, .012f); B(0, k / 2, .10f, k, .08f, .01f); B(0, (k + h) / 2, .06f, h - k);
        foreach (var s in new[] { -1, 1 }) { float x = s * .29f; B(x, .115f, .46f, .055f, .05f, .02f); B(x, k - .085f, .46f, .055f, .05f, .02f); B(x - .235f, k / 2, .05f, k - .16f, .05f, .02f); B(x + .235f, k / 2, .05f, k - .16f, .05f, .02f); B(x, k * .56f, .44f, .03f, .03f, .02f); }
        if (art < 8) N.Flaeche("scheibe", new(w / 2, .05f, zz), new(w / 2, h - .05f, zz), new(-w / 2, h - .05f, zz), new(-w / 2, .05f, zz), Vector3.forward, new Rect(art % 4 * .25f + .002f, art < 4 ? .502f : .002f, .246f, .496f));
        else
        {   // kaputt: dunkles Zimmer dahinter, Scherben im Rahmen
            float t = -1.6f; N.Wand("dunkel", -w / 2 - .5f, w / 2 + .5f, -.2f, h + .1f, t); N.Flaeche("tapete", new(-w / 2, 0, zz), new(-w / 2, h, zz), new(-w / 2 - .5f, h, t), new(-w / 2 - .5f, 0, t), Vector3.right); N.Flaeche("tapete", new(w / 2, 0, zz), new(w / 2, h, zz), new(w / 2 + .5f, h, t), new(w / 2 + .5f, 0, t), Vector3.left); N.Flaeche("altputz", new(-w / 2, h, zz), new(w / 2, h, zz), new(w / 2 + .5f, h, t), new(-w / 2 - .5f, h, t), Vector3.down); N.Flaeche("dielen", new(-w / 2, 0, zz), new(w / 2, 0, zz), new(w / 2 + .5f, 0, t), new(-w / 2 - .5f, 0, t), Vector3.up);
            if (art < 10) foreach (var (cx, cy, bw, bh) in new[] { (-.29f, k / 2, .44f, k - .2f), (.29f, k / 2, .44f, k - .2f), (-.28f, (k + h) / 2, .46f, .5f), (.28f, (k + h) / 2, .46f, .5f) }) for (int i = 0; i < 7; i++)
            {
                int s = i % 4; float q = z.Z(-.5f, .5f), l = z.Z(.12f, .42f), br = z.Z(.12f, .3f); Vector3 a, b, c; if (s < 2) { float x = (s * 2 - 1) * bw / 2; a = new(x, q * bh - br, 0); b = new(x, q * bh + br, 0); c = new(x - (s * 2 - 1) * l * bw, q * bh + z.Z(-.1f, .1f), 0); } else { float y = (s * 2 - 5) * bh / 2; a = new(q * bw - br * .5f, y, 0); b = new(q * bw + br * .5f, y, 0); c = new(q * bw, y - (s * 2 - 5) * l * bh, 0); }
                var o = new Vector3(cx, cy, zz + .01f); foreach (var g in new[] { 1f, -1f }) { int ia = N.Ecke(o + a, Vector3.forward * g), ib = N.Ecke(o + b, Vector3.forward * g), ic = N.Ecke(o + c, Vector3.forward * g); if (Vector3.Cross(b - a, c - a).z * g >= 0) N.Dreieck("glas_leer", ia, ib, ic); else N.Dreieck("glas_leer", ia, ic, ib); }
            }
            if (art == 8) for (int i = 0; i < 2; i++) { float x = i * .75f - .38f; for (int j = 0; j < 7; j++) { float u = j * .045f; N.Flaeche("sandsack", new(x + u, h - .1f, -.12f + (j % 2) * .05f), new(x + u + .045f, h - .1f, -.12f + ((j + 1) % 2) * .05f), new(x + u + .06f, .3f + z.Z(0, .3f), -.12f + ((j + 1) % 2) * .06f), new(x + u + .01f, .3f + z.Z(0, .3f), -.12f + (j % 2) * .06f), Vector3.forward); } }
            if (art == 10) for (int i = 0; i < 6; i++) { N.Push(Matrix4x4.TRS(new(0, .2f + i * .36f, zz + .09f + i % 2 * .02f), Quaternion.Euler(0, 0, z.Z(-7, 7)), Vector3.one)); N.versatz = new(z.Z(0, 9), z.Z(0, 9)); N.Kasten("bretter", Vector3.zero, new(1.28f, z.Z(.16f, .24f), .028f), .004f); N.Pop(); }
        }
        return N;
    }
    public static Netz Tuer(bool tor, int art)
    {
        var N = new Netz(); float w = tor ? 2.3f : 1.5f, h = tor ? 3.35f : 3.15f, k = 2.45f; string T = art switch { 0 => "holz", 1 => "tuer_gruen", _ => "tuer_rot" };
        N.Kasten(T, new(0, h - .05f, .05f), new(w, .1f, .12f), .01f); foreach (var s in new[] { -1, 1 }) N.Kasten(T, new(s * (w / 2 - .05f), h / 2, .05f), new(.1f, h, .12f), .01f); N.Kasten(T, new(0, k, .06f), new(w, .12f, .14f), .015f);
        foreach (var s in new[] { -1, 1 })
        {
            float b = w / 2 - .1f, x = s * b / 2; N.Kasten(T, new(x, k / 2, .02f), new(b - .01f, k - .1f, .05f), .004f); foreach (var (y, hh) in new[] { (.42f, .6f), (1.05f, .5f), (1.85f, .9f) }) { N.Kasten(T, new(x, y, .055f), new(b - .18f, hh, .03f), .012f); N.Kasten(T, new(x, y, .075f), new(b - .34f, hh - .16f, .03f), .014f); }
            N.Flaeche("scheibe", new(x + b / 2 - .04f, k + .1f, .05f), new(x + b / 2 - .04f, h - .12f, .05f), new(x - b / 2 + .04f, h - .12f, .05f), new(x - b / 2 + .04f, k + .1f, .05f), Vector3.forward, new Rect(.502f, .7f, .24f, .29f));
        }
        N.Kasten(T, new(0, k / 2, .07f), new(.09f, k - .1f, .06f), .015f); N.Rohr("chrom", new(.09f, 1.02f, .06f), new(.09f, 1.02f, .15f), .012f); N.Rohr("chrom", new(.09f, 1.02f, .15f), new(.21f, 1.0f, .15f), .012f, -1, 8, true); return N;
    }
    /// Schaufenster 2,05 × 2,50 m; art 0–2 mit Glas und Auslage, 3 = Rollladen, 4 = zerschlagen
    public static Netz Laden(int art, int saat)
    {
        var N = new Netz(); var z = new Zufall(saat); const float w = 2.05f, h = 2.5f; string R = art % 2 == 0 ? "rahmen1" : "rahmen2"; void B(float x, float y, float bw, float bh) => N.Kasten(R, new(x, y, .06f), new(bw, bh, .1f), .012f);
        B(0, .05f, w, .1f); B(0, h - .05f, w, .1f); B(-w / 2 + .05f, h / 2, .1f, h); B(w / 2 - .05f, h / 2, .1f, h); B(0, h - .55f, w, .07f);
        if (art == 3) { for (int i = 0; i < 24; i++) N.Kasten("blech", new(0, .12f + i * .095f, .12f + (i % 2) * .004f), new(w - .16f, .088f, .03f), .012f); return N; }
        float t = -1.5f; N.Wand("tapete", -w / 2, w / 2, 0, h, t); N.Flaeche("tapete", new(-w / 2, 0, 0), new(-w / 2, h, 0), new(-w / 2, h, t), new(-w / 2, 0, t), Vector3.right); N.Flaeche("tapete", new(w / 2, 0, 0), new(w / 2, h, 0), new(w / 2, h, t), new(w / 2, 0, t), Vector3.left); N.Flaeche("altputz", new(-w / 2, h, 0), new(w / 2, h, 0), new(w / 2, h, t), new(-w / 2, h, t), Vector3.down); N.Flaeche("dielen", new(-w / 2, 0, 0), new(w / 2, 0, 0), new(w / 2, 0, t), new(-w / 2, 0, t), Vector3.up);
        for (int r = 0; r < 3; r++) { N.Kasten("bretter", new(0, .35f + r * .62f, -1.25f), new(w - .1f, .04f, .4f)); for (int i = 0; i < 9; i++) if (z.Ja(art == 4 ? .3f : .75f)) N.Kasten(z.Aus("markise0", "markise1", "papier", "holz", "tuer_rot"), new(-.85f + i * .21f, .37f + r * .62f + .14f, -1.2f), new(z.Z(.1f, .18f), z.Z(.16f, .3f), .15f), .01f); }
        if (art < 3) N.Flaeche("autoglas", new(w / 2 - .1f, .1f, .05f), new(w / 2 - .1f, h - .1f, .05f), new(-w / 2 + .1f, h - .1f, .05f), new(-w / 2 + .1f, .1f, .05f), Vector3.forward);
        else for (int i = 0; i < 26; i++) { float x = z.Z(-.95f, .95f), l = z.Z(.1f, .7f); bool ob = i % 3 == 0; float y = ob ? h - .6f : .1f; var a = new Vector3(x - .1f, y, .05f); var b = new Vector3(x + .12f, y, .05f); var c = new Vector3(x + z.Z(-.1f, .1f), y + (ob ? -l * .5f : l), .05f); foreach (var g in new[] { 1f, -1f }) { int ia = N.Ecke(a, Vector3.forward * g), ib = N.Ecke(b, Vector3.forward * g), ic = N.Ecke(c, Vector3.forward * g); if (Vector3.Cross(b - a, c - a).z * g >= 0) N.Dreieck("glas_leer", ia, ib, ic); else N.Dreieck("glas_leer", ia, ic, ib); } }
        return N;
    }
    /// Balkon 2,3 × 0,95 m mit Konsolen und Eisengeländer
    public static Netz Balkon(int art)
    {
        var N = new Netz(); const float w = 2.3f, t = .95f; string S = "stuck5"; N.Kasten(S, new(0, -.07f, t / 2), new(w, .14f, t), .02f); N.Kasten(S, new(0, -.16f, t / 2 - .03f), new(w - .12f, .07f, t - .08f), .02f);
        foreach (var s in new[] { -1, 1 }) for (int i = 0; i < 6; i++) N.Kasten(S, new(s * .8f, -.24f - i * .075f, (t - .15f - i * i * .026f) / 2), new(.16f, .08f, t - .15f - i * i * .026f), .015f);
        const float h = .98f; void Seite(Vector3 a, Vector3 b)
        {
            N.Rohr("eisen", a + Vector3.up * h, b + Vector3.up * h, .022f, -1, 6); N.Rohr("eisen", a + Vector3.up * .1f, b + Vector3.up * .1f, .012f, -1, 4); N.Rohr("eisen", a + Vector3.up * (h - .14f), b + Vector3.up * (h - .14f), .01f, -1, 4); int n = Mathf.RoundToInt(Vector3.Distance(a, b) / .115f);
            for (int i = 0; i <= n; i++) { var p = Vector3.Lerp(a, b, i / (float)n); N.Rohr("eisen", p, p + Vector3.up * h, i % n == 0 ? .018f : .0075f, -1, 5); if (art == 0 && i % 3 == 1 && i < n) for (int q = 0; q < 8; q++) { float u = q * Mathf.PI / 4, o = (q + 1) * Mathf.PI / 4; var d = (b - a).normalized; var m = p + Vector3.up * .5f + d * .055f; N.Rohr("eisen", m + (d * Mathf.Cos(u) + Vector3.up * Mathf.Sin(u) * 1.6f) * .09f, m + (d * Mathf.Cos(o) + Vector3.up * Mathf.Sin(o) * 1.6f) * .09f, .007f, -1, 4); } }
        }
        float x = w / 2 - .05f, zz = t - .05f; Seite(new(-x, 0, .02f), new(-x, 0, zz)); Seite(new(-x, 0, zz), new(x, 0, zz)); Seite(new(x, 0, zz), new(x, 0, .02f)); return N;
    }
    public static Netz Markise(int art, int saat)
    {
        var N = new Netz(); var z = new Zufall(saat); string S = "markise" + art; const int n = 10; const float w = 2.2f, t = 1.15f; float D(int i) => .05f * Mathf.Sin(i * 1.3f) - .03f;
        for (int i = 0; i < n; i++) { if (z.Ja(.16f)) continue; float a = -w / 2 + w / n * i, b = a + w / n; Vector3 p0 = new(a, .2f, 0), p1 = new(b, .2f, 0), q0 = new(a, -.35f + D(i), t), q1 = new(b, -.35f + D(i + 1), t), nn = new Vector3(0, .9f, .43f); N.Flaeche(i % 2 == 0 ? S : "papier", p0, p1, q1, q0, nn); N.Flaeche(i % 2 == 0 ? S : "papier", p0, p1, q1, q0, -nn); var u = Vector3.down * z.Z(.1f, .24f); N.Flaeche(i % 2 == 0 ? S : "papier", q0, q1, q1 + u, q0 + u, Vector3.forward); N.Flaeche(i % 2 == 0 ? S : "papier", q0, q1, q1 + u, q0 + u, Vector3.back); }
        foreach (var s in new[] { -1, 1 }) { N.Rohr("eisen", new(s * w / 2, -.25f, 0), new(s * w / 2, -.36f, t), .014f); N.Rohr("eisen", new(s * w / 2, .2f, 0), new(s * w / 2, -.35f, t), .014f); } N.Rohr("eisen", new(-w / 2, -.35f, t), new(w / 2, -.35f, t), .016f); return N;
    }
}
