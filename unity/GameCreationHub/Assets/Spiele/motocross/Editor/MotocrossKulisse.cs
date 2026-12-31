using UnityEngine;

/// Fahrerlager an der Startgeraden: Tribüne, Zelte, Zielturm, Fahnen. Wo was steht, plant Bewuchs.Lager
public static class MotocrossKulisse
{
    static readonly string[] ZELTE = { "zelt_blau", "zelt_weiss", "zelt_ocker", "zelt_rot", "zelt_schwarz" };
    public static void Material() { foreach (var (n, f) in new[] { ("zelt_blau", "#1b4aa0"), ("zelt_weiss", "#dfe0dc"), ("zelt_ocker", "#d9971c"), ("zelt_rot", "#a3241d"), ("zelt_schwarz", "#1d1f22") }) Stoffe.Glatt(n, f, .22f); Stoffe.Glatt("holzbank", "#8a6a48", .25f); }

    /// Jeder Platz ein eigenes Netz: Als ein einziges großes Netz fehlten Tribüne und Fahnen in manchen Bildern
    public static System.Collections.Generic.IEnumerable<(Mesh m, string[] mats, string name)> Baue(Strecke T)
    {
        var z = new Zufall(21); foreach (var p in Bewuchs.Lager(T))
        {
            var N = new Netz(); N.Push(p.ort, p.yaw * Mathf.Rad2Deg); // z zeigt zur Strecke
            switch (p.was) { case Bewuchs.Bau.Tribuene: Tribuene(N); break; case Bewuchs.Bau.Zelt: Zelt(N, ZELTE[p.nr % ZELTE.Length], z); break; case Bewuchs.Bau.Turm: Turm(N); break; case Bewuchs.Bau.Zaun: N.Push(Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0, 0, p.neigung * Mathf.Rad2Deg), Vector3.one)); Gitter(N, p.nr); N.Pop(); break; case Bewuchs.Bau.Posten: MotocrossStreckenrand.Podest(N, z); break; default: Fahne(N, p.nr, z); break; } N.Pop();
            var m = N.AlsMesh(p.was.ToString(), out var ms); yield return (m, ms, p.was.ToString());
        }
    }
    static void Tribuene(Netz N)
    {
        const float B = 8.8f; const int R = 6; for (int i = 0; i < R; i++) { float y = .45f + i * .42f, t = 1.6f - i * .78f; N.Kasten("holzbank", new(0, y + .40f, t - .1f), new(B, .05f, .30f)); N.Kasten("alu", new(0, y, t + .12f), new(B, .04f, .62f)); foreach (float x in new[] { -4.2f, -1.4f, 1.4f, 4.2f }) { N.Rohr("traverse", new(x, -.6f, t), new(x, y, t), .025f); N.Rohr("traverse", new(x, y, t - .1f), new(x, y + .38f, t - .1f), .02f); } }
        float h = .45f + (R - 1) * .42f, hin = 1.6f - (R - 1) * .78f - .42f; foreach (float x in new[] { -4.35f, -2.2f, 0, 2.2f, 4.35f }) { N.Rohr("traverse", new(x, -.6f, hin), new(x, h + 1.1f, hin), .028f); } foreach (float y in new[] { .55f, 1.1f }) N.Rohr("traverse", new(-4.35f, h + y, hin), new(4.35f, h + y, hin), .022f);
        foreach (float x in new[] { -4.4f, 4.4f }) { N.Rohr("traverse", new(x, .5f, 1.9f), new(x, h, hin), .03f); N.Rohr("traverse", new(x, 1.5f, 1.9f), new(x, h + 1.1f, hin), .022f); N.Rohr("traverse", new(x, -.6f, 1.9f), new(x, 1.5f, 1.9f), .025f); }
        foreach (int s in new[] { -1, 1 }) N.Flaeche("banner", new(-4.35f * s, h + .15f, hin - .05f * s), new(-4.35f * s, h + 1.05f, hin - .05f * s), new(4.35f * s, h + 1.05f, hin - .05f * s), new(4.35f * s, h + .15f, hin - .05f * s), new(0, 0, -s), new Rect(0, 0, 1, 1));
    }
    static void Zelt(Netz N, string stoff, Zufall z)
    {
        const float b = 2.2f, t = 2.6f, s = 3.5f; foreach (int x in new[] { -1, 1 }) foreach (int q in new[] { -1, 1 }) N.Rohr("traverse", new(x * b, -.5f, q * b), new(x * b, t, q * b), .022f);
        const float R = b + .06f; float wind = N.Ecken * .013f; // jedes Zelt ein wenig anders
        for (int i = 0; i < 4; i++)
        {
            N.Push(Vector3.zero, i * 90); float eigen = wind + i * 2.1f; N.Rohr("traverse", new(-b, t - .03f, b), new(b, t - .03f, b), .018f, -1, 6);
            // Dachseite: Zwischen den Graten hängt die Plane durch, von den Ecken laufen Zugfalten zur Mitte
            Tuch(N, stoff, 10, 6, (p, q) =>
            {
                float a = p * 2 - 1, breit = 1 - q, haengt = (1 - a * a) * Mathf.Sin(q * Mathf.PI) * .11f + .018f * Mathf.Sin(Mathf.Abs(a) * 11 + q * 5 + eigen) * (1 - a * a) * breit;
                return new(a * R * breit, Mathf.Lerp(t, s, q) - haengt, R * breit - haengt * .4f);
            });
            // Blende: hängt lose in Wellen, unten flattert sie weiter aus
            Tuch(N, stoff, 18, 2, (p, q) => { float a = p * 2 - 1, welle = Mathf.Sin(a * 9 + eigen) + .5f * Mathf.Sin(a * 21 + eigen * 1.7f); return new(a * R, t - q * (.30f + .025f * Mathf.Cos(a * 21 + eigen)), R + q * (.030f * welle + .02f)); });
            // Rückwand: an den Pfosten straff, dazwischen senkrechte Falten, unten bläht sie der Wind
            if (i == 2) Tuch(N, stoff, 26, 4, (p, q) => { float a = p * 2 - 1, los = 1 - a * a * a * a; return new(a * b, Mathf.Lerp(t, .05f, q), b + los * (.10f * Mathf.Sin(q * 2.2f) + (.012f + .035f * q) * (Mathf.Sin(a * 13 + eigen) + .5f * Mathf.Sin(a * 31 + eigen * 2)))); });
            N.Pop();
        }
        N.Kasten("holzbank", new(z.Z(-.6f, .6f), .74f, -1.1f), new(1.8f, .04f, .7f)); foreach (float x in new[] { -.7f, .7f }) N.Kasten("alu", new(x, .36f, -1.1f), new(.04f, .72f, .6f)); for (int i = 0; i < 3; i++) if (z.Ja(.7f)) N.Kasten(z.Aus("zelt_rot", "schwarzmetall", "zelt_weiss"), new(z.Z(-1.7f, 1.7f), .2f, z.Z(-.4f, 1.5f)), new(z.Z(.3f, .6f), .4f, z.Z(.25f, .4f)));
    }
    /// Stoffbahn über p, q = 0…1, von beiden Seiten zu sehen. Die Normalen folgen den Falten; ort liefert von außen gesehen links oder rechts herum dasselbe Bild
    static void Tuch(Netz N, string stoff, int nx, int ny, System.Func<float, float, Vector3> ort)
    {
        const float D = .01f;
        for (int seite = 1; seite >= -1; seite -= 2)
        {
            var e = new int[nx + 1, ny + 1];
            for (int j = 0; j <= ny; j++) for (int i = 0; i <= nx; i++)
            {
                float p = i / (float)nx, q = Mathf.Min(j / (float)ny, .995f); var n = Vector3.Cross(ort(p + D, q) - ort(p - D, q), ort(p, q + D) - ort(p, q - D)).normalized * seite;
                e[i, j] = N.Ecke(ort(p, q) + n * .003f, n);
            }
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
            {
                int a = e[i, j], b = e[i + 1, j], c = e[i + 1, j + 1], d = e[i, j + 1];
                if (seite > 0) { N.Dreieck(stoff, a, b, c); N.Dreieck(stoff, a, c, d); } else { N.Dreieck(stoff, a, c, b); N.Dreieck(stoff, a, d, c); }
            }
        }
    }
    static void Turm(Netz N)
    {
        const float b = 1.3f, h = 4.6f; foreach (int x in new[] { -1, 1 }) foreach (int q in new[] { -1, 1 }) N.Rohr("traverse", new(x * b, -.6f, q * b), new(x * b, h + 2.3f, q * b), .05f);
        for (int i = 0; i < 4; i++) { N.Push(Vector3.zero, i * 90); for (float y = 0; y < h - .5f; y += 1.5f) { N.Rohr("traverse", new(-b, y, b), new(b, y + 1.5f, b), .025f); N.Rohr("traverse", new(-b, y + 1.5f, b), new(b, y + 1.5f, b), .025f); } N.Kasten("zelt_blau", new(0, h + .55f, b + .06f), new(2 * b + .2f, 1f, .05f)); N.Pop(); }
        N.Kasten("holzbank", new(0, h, 0), new(2 * b + .3f, .08f, 2 * b + .3f)); N.Kasten("zelt_ocker", new(0, h + 2.35f, 0), new(2 * b + .9f, .10f, 2 * b + .9f)); N.Rohr("traverse", new(0, h + 2.4f, 0), new(0, h + 4.2f, 0), .02f);
    }
    /// Absperrgitter wie bei jedem Rennen: Rohrrahmen, Stäbe, Standfüße; an manchen hängt ein Werbetuch
    static void Gitter(Netz N, int nr)
    {
        const float b = Bewuchs.GITTER / 2 - .03f, u = .20f, h = 1.10f; foreach (int s in new[] { -1, 1 }) { N.Rohr("traverse", new(s * b, 0, 0), new(s * b, h - .06f, 0), .019f); N.Rohr("traverse", new(s * b, h - .06f, 0), new(s * (b - .06f), h, 0), .019f); N.Rohr("traverse", new(s * (b - .22f), .02f, -.30f), new(s * (b - .22f), .02f, .30f), .016f); N.Rohr("traverse", new(s * (b - .22f), .02f, 0), new(s * (b - .22f), u, 0), .016f); }
        N.Rohr("traverse", new(-b + .06f, h, 0), new(b - .06f, h, 0), .019f); N.Rohr("traverse", new(-b, u, 0), new(b, u, 0), .016f); 
        if (Bewuchs.Zahl(nr, 4, 61) < .16f) // einzelne Tücher, jedes anders und schief festgebunden
        {
            int motiv = (int)(Bewuchs.Zahl(nr, 5, 61) * 4);
            float l = .09f * Bewuchs.Zahl(nr, 6, 61), r = .09f * Bewuchs.Zahl(nr, 7, 61), o = h - .06f, d = u + .05f;
            foreach (int s in new[] { 1, -1 }) N.Flaeche("banden", new(b * .97f, d - r, .024f * s), new(b * .95f, o - r, .024f * s), new(-b * .95f, o - l, .024f * s), new(-b * .97f, d - l, .024f * s), new(0, 0, s), s > 0 ? new Rect(0, .25f * motiv, 1, .25f) : new Rect(1, .25f * motiv, -1, .25f));
            return;
        }
        for (int i = 1; i < 17; i++) { float x = -b + 2 * b * i / 17; N.Rohr("traverse", new(x, u, 0), new(x, h, 0), .0065f, -1, 5); }
    }
    static void Fahne(Netz N, int nr, Zufall z)
    {
        N.Rohr("traverse", new(0, -.3f, 0), new(0, 3.6f, 0), .022f); string m = ZELTE[(nr % 3 + 3) % 3]; const int n = 6; float a = z.Z(-.5f, .5f); // Segelfahne, leicht gewölbt
        // Beachflag: unten schmal, oben in einem Bogen zum Mast, vom Wind gewölbt
        const int hoch = 14; Vector3 P(int k, int j) { float h = j / (float)hoch, breit = .74f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * Mathf.Lerp(.16f, 1, h))), .55f), x = k / (float)n * breit, w = a + 1.57f; return new(Mathf.Sin(w) * x + Mathf.Cos(w) * .10f * x * Mathf.Sin(h * 5 + a * 9), .75f + h * 2.8f - x * .12f, Mathf.Cos(w) * x - Mathf.Sin(w) * .16f * x * Mathf.Sin(k * 1.1f + h * 4 + a * 7)); }
        // Eine Normale je Ecke, gemittelt über die Nachbarn: Mit einer je Fläche sah das Tuch aus wie aus Klötzchen. Die Spitze (j = hoch) hat keine Breite, dort gilt die Reihe darunter
        Vector3 Normale(int i, int j) { j = Mathf.Min(j, hoch - 1); return Vector3.Cross(P(i, j + 1) - P(i, Mathf.Max(0, j - 1)) + Vector3.up * .01f, P(Mathf.Min(n, i + 1), j) - P(Mathf.Max(0, i - 1), j)).normalized; }
        foreach (int k in new[] { 1, -1 })
        {
            var e = new int[n + 1, hoch + 1]; for (int i = 0; i <= n; i++) for (int j = 0; j <= hoch; j++) { var q = Normale(i, j) * k; e[i, j] = N.Ecke(P(i, j) + q * .003f, q); }
            for (int i = 0; i < n; i++) for (int j = 0; j < hoch; j++)
            {
                string st = j is 3 or 4 ? ZELTE[(nr % 3 + 4) % 3] : m; int a1 = e[i, j], b1 = e[i, j + 1], c1 = e[i + 1, j + 1], d1 = e[i + 1, j];
                if (k > 0) { N.Dreieck(st, a1, b1, c1); N.Dreieck(st, a1, c1, d1); } else { N.Dreieck(st, a1, c1, b1); N.Dreieck(st, a1, d1, c1); }
            }
        }
    }
}
