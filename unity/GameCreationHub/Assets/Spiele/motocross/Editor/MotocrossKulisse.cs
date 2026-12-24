using UnityEngine;

/// Fahrerlager an der Startgeraden: Tribüne, Zelte, Zielturm, Fahnen. Wo was steht, plant Bewuchs.Lager
public static class MotocrossKulisse
{
    static readonly string[] ZELTE = { "zelt_blau", "zelt_weiss", "zelt_ocker", "zelt_rot", "zelt_schwarz" };
    public static void Material() { foreach (var (n, f) in new[] { ("zelt_blau", "#1b4aa0"), ("zelt_weiss", "#dfe0dc"), ("zelt_ocker", "#d9971c"), ("zelt_rot", "#a3241d"), ("zelt_schwarz", "#1d1f22") }) Stoffe.Glatt(n, f, .22f); Stoffe.Glatt("holzbank", "#8a6a48", .25f); Kleider(); }

    /// Jeder Platz ein eigenes Netz: Als ein einziges großes Netz fehlten Tribüne und Fahnen in manchen Bildern
    public static System.Collections.Generic.IEnumerable<(Mesh m, string[] mats, string name)> Baue(Strecke T)
    {
        var z = new Zufall(21); foreach (var p in Bewuchs.Lager(T))
        {
            var N = new Netz(); N.Push(p.ort, p.yaw * Mathf.Rad2Deg); // z zeigt zur Strecke
            switch (p.was) { case Bewuchs.Bau.Tribuene: Tribuene(N); break; case Bewuchs.Bau.Zelt: Zelt(N, ZELTE[p.nr % ZELTE.Length], z); break; case Bewuchs.Bau.Turm: Turm(N); break; default: Fahne(N, p.nr, z); break; } N.Pop();
            var m = N.AlsMesh(p.was.ToString(), out var ms); yield return (m, ms, p.was.ToString());
        }
    }
    // ---------- Zuschauer: stehen und sitzen nur weiter weg von der Fahrbahn, deshalb wenige Dreiecke ----------
    static readonly (string n, string f)[] KLEIDER = { ("jacke_marine", "#22304d"), ("jacke_oliv", "#4d5236"), ("jacke_grau", "#77797a"), ("jacke_rot", "#8c2f28"), ("jacke_sand", "#a58d67"), ("jacke_schwarz", "#222326"), ("jacke_weiss", "#c9c7bf"), ("jacke_petrol", "#28565d") }, HOSEN = { ("jeans", "#34435c"), ("jeans_dunkel", "#23293a"), ("chino", "#75664d"), ("hose_schwarz", "#1d1e20") }, HAUT = { ("haut_a", "#c08e70"), ("haut_b", "#a87353"), ("haut_c", "#6e4732") }, HAAR = { ("haar_braun", "#33241a"), ("haar_blond", "#8d714a"), ("haar_schwarz", "#17140f"), ("ocker", null) };
    static string Aus((string n, string f)[] l, Zufall z) => l[z.I(0, l.Length)].n;
    static void Mensch(Form f, Vector3 fuss, float yaw, bool sitzt, Zufall z)
    {
        float g = z.Z(.92f, 1.06f), breit = z.Z(.92f, 1.14f); var M = Matrix4x4.TRS(fuss, Quaternion.Euler(0, yaw + z.Z(-22, 22), 0), Vector3.one * g); string ja = Aus(KLEIDER, z), ho = Aus(HOSEN, z), ha = Aus(HAUT, z), kopf = Aus(HAAR, z); float h = sitzt ? .46f : .88f, vor = z.Z(-2, sitzt ? 16 : 5); Vector3 P(float x, float y, float q) => M.MultiplyPoint3x4(new(x, y, q));
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * (.095f + z.Z(0, .05f)), q = z.Z(-.06f, .06f); if (sitzt) { f.Schlauch(ho, .078f * g, P(s * .09f, h, 0), P(x * 1.3f, h + .03f, .42f)); f.Schlauch(ho, .058f * g, P(x * 1.3f, h + .02f, .42f), P(x * 1.3f, .07f, .40f + q)); } else { f.Loft(ho, new[] { new Vector4(.07f, .056f, .062f, q), new(.46f, .066f, .072f, q * .5f + .012f), new(h, .092f, .10f, 0) }, 9, 2, M * Matrix4x4.Translate(new(x, 0, 0))); }
            f.Kasten("hose_schwarz", P(sitzt ? x * 1.3f : x, .045f, (sitzt ? .45f : .05f) + q), new Vector3(.09f, .09f, .26f) * g, M.rotation, 3);
        }
        var R = M * Matrix4x4.TRS(new(0, h - .06f, 0), Quaternion.Euler(vor, 0, z.Z(-3, 3)), new(breit, 1, breit)); f.Loft(ja, new[] { new Vector4(0, .155f, .115f, 0), new(.16f, .165f, .12f, .005f), new(.36f, .195f, .125f, 0), new(.50f, .175f, .105f, -.01f), new(.57f, .07f, .065f, 0) }, 12, 2, R, 2.4f);
        f.Loft(ha, new[] { new Vector4(.52f, .05f, .052f, .005f), new(.66f, .05f, .052f, .015f) }, 8, 1, R); f.Kugel(ha, R.MultiplyPoint3x4(new(0, .735f, .02f)), new Vector3(.076f, .112f, .094f) * g, R.rotation, 10); f.Kugel(kopf, R.MultiplyPoint3x4(new(0, .765f, .002f)), new Vector3(.084f, .098f, .10f) * g, R.rotation, 10); if (kopf == "ocker") f.Kasten(kopf, R.MultiplyPoint3x4(new(0, .775f, .115f)), new Vector3(.13f, .014f, .10f) * g, R.rotation, 3);
        int pose = z.I(0, 10); foreach (int s in new[] { -1, 1 })
        {
            Vector3 a = new(s * .20f, .47f, 0), b, c; if (pose < 2) { b = new(s * .34f, .62f + z.Z(-.04f, .08f), .06f); c = new(s * .27f, .90f + z.Z(-.06f, .06f), .08f); } // jubelt
            else if (pose < 4 || (pose == 4 && s > 0)) { b = new(s * .26f, .26f, .10f); c = new(s * .05f, .56f, .30f); } // filmt mit dem Handy
            else if (pose < 7) { b = new(s * .27f, .22f, .02f); c = new(s * -.02f, .24f + s * .03f, .17f); } // Arme verschränkt
            else { b = new(s * .26f, .20f, -.03f); c = sitzt ? new(s * .16f, .05f, .24f) : new(s * .24f, -.04f, .05f); }
            Vector3 A = R.MultiplyPoint3x4(a), B = R.MultiplyPoint3x4(b), C = R.MultiplyPoint3x4(c); f.Schlauch(ja, .052f * g, A, B); f.Schlauch(ja, .043f * g, B, C); f.Kugel(ja, B, Vector3.one * .049f * g, null, 8); f.Kugel(ha, C + (C - B).normalized * .04f, Vector3.one * .043f * g, null, 8);
        }
    }
    /// Je Gruppe ein eigenes Netz, damit nur gezeichnet wird, was im Bild ist
    public static System.Collections.Generic.IEnumerable<(Mesh m, string[] mats, int zahl)> Leute(Strecke T)
    {
        var z = new Zufall(77); foreach (var p in Bewuchs.Lager(T)) { if (p.was != Bewuchs.Bau.Tribuene) continue; var f = new Form(); int n = 0; var q = Quaternion.Euler(0, p.yaw * Mathf.Rad2Deg, 0); for (int i = 0; i < 6; i++) for (float x = -4; x < 4; x += .62f) { if (!z.Ja(.55f)) continue; Mensch(f, p.ort + q * new Vector3(x + z.Z(-.05f, .05f), .47f + i * .42f, 1.6f - i * .78f - .14f), p.yaw * Mathf.Rad2Deg, true, z); n++; } if (n > 0) yield return (f.AlsMesh("Zuschauer", out var ms), ms, n); }
        foreach (var (wo, von, bis, seite) in new[] { ("Holeshot", -30f, 40f, 1), ("Whip-Table", 10f, 80f, 1), ("Whip-Table", 20f, 70f, -1), ("Vollgas-Sprung", 20f, 75f, -1), ("Zielsprung", 5f, 60f, 1), ("Zielsprung", 10f, 60f, -1), ("Klippe", 30f, 75f, 1) })
        {
            var f = new Form(); int n = 0; float s0 = T.teile.Find(t => t.name == wo).s; for (float s = von; s < bis; s += z.Z(1.2f, 7)) { int gruppe = z.I(1, 5); float quer = T.W + z.Z(5.2f, 7.5f); for (int k = 0; k < gruppe; k++) { float m = Mathf.Repeat(s0 + s + k * .75f, T.L); var o = T.Ort(m, seite * (quer + z.Z(-.3f, .5f)), out float yaw); if (T.lat[T.Zelle(o.x, o.z)] < T.W + 4.4f || T.erde[T.Zelle(o.x, o.z)] > .5f) continue; o.y = T.Sicht(o.x, o.z); Mensch(f, o, yaw * Mathf.Rad2Deg - seite * 90 + z.Z(-25, 25), false, z); n++; } }
            if (n > 0) yield return (f.AlsMesh("Zuschauer " + wo, out var ms), ms, n);
        }
    }
    public static void Kleider() { foreach (var l in new[] { KLEIDER, HOSEN, HAUT, HAAR }) foreach (var (n, f) in l) if (f != null) Stoffe.Glatt(n, f, .22f); }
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
        for (int i = 0; i < 4; i++) { N.Push(Vector3.zero, i * 90); var nn = new Vector3(0, b, s - t).normalized; Vector3 l = new(-b - .06f, t, b + .06f), r = new(b + .06f, t, b + .06f), o = new(0, s, 0);
            foreach (int k in new[] { 1, -1 }) { var ab = nn * (.004f * k); N.Dreieck(stoff, N.Ecke(l + ab, nn * k), N.Ecke((k > 0 ? r : o) + ab, nn * k), N.Ecke((k > 0 ? o : r) + ab, nn * k)); N.Flaeche(stoff, l + ab, l + ab + Vector3.down * .32f, r + ab + Vector3.down * .32f, r + ab, new(0, 0, k)); }
            if (i == 2) foreach (int k in new[] { 1, -1 }) N.Flaeche(stoff, new(-b, .05f, b + .01f * k), new(-b, t, b + .01f * k), new(b, t, b + .01f * k), new(b, .05f, b + .01f * k), new(0, 0, k)); N.Pop(); } // Rückwand
        N.Kasten("holzbank", new(z.Z(-.6f, .6f), .74f, -1.1f), new(1.8f, .04f, .7f)); foreach (float x in new[] { -.7f, .7f }) N.Kasten("alu", new(x, .36f, -1.1f), new(.04f, .72f, .6f)); for (int i = 0; i < 3; i++) if (z.Ja(.7f)) N.Kasten(z.Aus("zelt_rot", "schwarzmetall", "zelt_weiss"), new(z.Z(-1.7f, 1.7f), .2f, z.Z(-.4f, 1.5f)), new(z.Z(.3f, .6f), .4f, z.Z(.25f, .4f)));
    }
    static void Turm(Netz N)
    {
        const float b = 1.3f, h = 4.6f; foreach (int x in new[] { -1, 1 }) foreach (int q in new[] { -1, 1 }) N.Rohr("traverse", new(x * b, -.6f, q * b), new(x * b, h + 2.3f, q * b), .05f);
        for (int i = 0; i < 4; i++) { N.Push(Vector3.zero, i * 90); for (float y = 0; y < h - .5f; y += 1.5f) { N.Rohr("traverse", new(-b, y, b), new(b, y + 1.5f, b), .025f); N.Rohr("traverse", new(-b, y + 1.5f, b), new(b, y + 1.5f, b), .025f); } N.Kasten("zelt_blau", new(0, h + .55f, b + .06f), new(2 * b + .2f, 1f, .05f)); N.Pop(); }
        N.Kasten("holzbank", new(0, h, 0), new(2 * b + .3f, .08f, 2 * b + .3f)); N.Kasten("zelt_ocker", new(0, h + 2.35f, 0), new(2 * b + .9f, .10f, 2 * b + .9f)); N.Rohr("traverse", new(0, h + 2.4f, 0), new(0, h + 4.2f, 0), .02f);
    }
    static void Fahne(Netz N, int nr, Zufall z)
    {
        N.Rohr("traverse", new(0, -.3f, 0), new(0, 3.6f, 0), .022f); string m = ZELTE[(nr % 3 + 3) % 3]; const int n = 6; float a = z.Z(-.5f, .5f); // Segelfahne, leicht gewölbt
        // Beachflag: unten schmal, oben in einem Bogen zum Mast, vom Wind gewölbt
        const int hoch = 14; Vector3 P(int k, int j) { float h = j / (float)hoch, breit = .74f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(.16f, 1, h)), .55f), x = k / (float)n * breit, w = a + 1.57f; return new(Mathf.Sin(w) * x + Mathf.Cos(w) * .10f * x * Mathf.Sin(h * 5 + a * 9), .75f + h * 2.8f - x * .12f, Mathf.Cos(w) * x - Mathf.Sin(w) * .16f * x * Mathf.Sin(k * 1.1f + h * 4 + a * 7)); }
        for (int i = 0; i < n; i++) for (int j = 0; j < hoch; j++) { var q = Vector3.Cross(P(i, j + 1) - P(i, j) + Vector3.up * .01f, P(i + 1, j) - P(i, j)).normalized; string st = j is 3 or 4 ? ZELTE[(nr % 3 + 4) % 3] : m; foreach (int k in new[] { 1, -1 }) N.Flaeche(st, P(i, j) + q * (.003f * k), P(i, j + 1) + q * (.003f * k), P(i + 1, j + 1) + q * (.003f * k), P(i + 1, j) + q * (.003f * k), q * k); }
    }
}
