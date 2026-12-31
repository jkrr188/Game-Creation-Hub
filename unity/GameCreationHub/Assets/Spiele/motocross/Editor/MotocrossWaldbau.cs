using System.Collections.Generic;
using UnityEngine;
using Ding = Kulissenplan.Ding;

/// Netze für das Gebaute im Waldkessel: Blockhütte, Holzstapel, Bohlenstege und Absperrband. Reiner Netzbau;
/// wo es steht, sagt Laufzeit/Kulissenplan.cs, aufgestellt wird es in MotocrossOrt.Bauen. x quer, y hoch, z nach vorn, Boden bei y = 0
public static class MotocrossWaldbau
{
    const string HOLZ = "waldbretter", DUNKEL = "waldbalken", DACH = "moosdach", RINDE = "fichte_rinde", SCHNITT = "hirnholz";

    /// Eine Dachseite aus Reihen kurzer Schindeln, jede liegt auf der nächsten. s = Seite, First bei x = 0. Unten und in Gruppen sitzen flache Moospolster in den Fugen
    static void Schindeln(Netz N, int s, float schraeg, float lang)
    {
        const float REIHE = .34f;
        var z = new Zufall(s > 0 ? 61 : 67);
        int reihen = Mathf.CeilToInt(schraeg / REIHE);
        for (int i = 0; i < reihen; i++)
            for (float a = -lang / 2; a < lang / 2 - .01f;)
            {
                float b = Mathf.Min(lang / 2, a + z.Z(.45f, 1.3f)), breit = Mathf.Min(REIHE, schraeg - i * REIHE);
                if (lang / 2 - b < .3f) b = lang / 2;
                N.Push(Matrix4x4.TRS(new(s * (i * REIHE + breit / 2 + .03f), .075f + z.Z(0, .014f), (a + b) / 2), Quaternion.Euler(0, 0, s * 4.5f), Vector3.one));
                N.versatz = new(z.Z(0, 3), z.Z(0, 3)); N.Kasten(HOLZ, Vector3.zero, new(breit + .10f, .034f, b - a - .006f)); N.versatz = default;
                N.Pop();
                a = b;
            }
        // Moos wächst von der Traufe herauf, in Nestern über die Kanten der Schindeln hinweg
        for (int k = 0; k < MOOS; k++)
        {
            float x = schraeg * (1 - .85f * z.Z() * z.Z()), a = z.Z(-lang / 2 + .1f, lang / 2 - .1f); if (Bewuchs.Rausch(a * .9f + s * 7, x * .8f, 421) < .30f + .30f * (1 - x / schraeg)) continue;
            Polster(N, new(s * Mathf.Min(x, schraeg - .08f), .098f, a), z.Z(.06f, .20f), z.Z(.03f, .05f), z);
        }
    }
    const int MOOS = 130; // Versuche je Dachseite, gut die Hälfte wird ein Polster
    /// Flacher, unregelmäßiger Buckel aus Moos auf der Fläche y = 0
    static void Polster(Netz N, Vector3 m, float r, float hoch, Zufall z)
    {
        const int E = 12; var rand = new float[E]; float d1 = z.Z(0, 6.28f), d2 = z.Z(0, 6.28f), lang = z.Z(0, .22f); for (int i = 0; i < E; i++) { float w = i * 2 * Mathf.PI / E; rand[i] = r * (.88f + lang * Mathf.Cos(2 * w) + .13f * Mathf.Sin(2 * w + d1) + .09f * Mathf.Sin(3 * w + d2) + z.Z(-.04f, .04f)); }
        int Ecke(int i, float q, float y) { i %= E; float w = i * 2 * Mathf.PI / E; var raus = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)); return N.Ecke(m + raus * (rand[i] * q) + Vector3.up * y, (raus * (q * hoch * 2 / r + (q > .9f ? .5f : 0)) + Vector3.up).normalized); }
        int mitte = N.Ecke(m + Vector3.up * hoch, Vector3.up); var innen = new int[E + 1]; var aussen = new int[E + 1]; for (int i = 0; i <= E; i++) { innen[i] = Ecke(i, .84f, hoch * .62f); aussen[i] = Ecke(i, 1, -.03f); }
        for (int i = 0; i < E; i++) { N.Dreieck(DACH, mitte, innen[i + 1], innen[i]); N.Dreieck(DACH, innen[i], innen[i + 1], aussen[i + 1]); N.Dreieck(DACH, innen[i], aussen[i + 1], aussen[i]); }
    }
    public static void Baue(Netz N, Ding was, int nr, float tief)
    {
        if (was == Ding.Huette) Huette(N, tief); else if (was == Ding.Holzstapel) Stapel(N, nr);
    }

    static void Huette(Netz N, float tief)
    {
        const float B = 3.1f, T = 2.4f, H = 2.45f, F = 4.75f, vorn = 1.6f; // halbe Breite, halbe Tiefe, Wandhöhe, First, Tiefe der Veranda
        N.Kasten("sockelstein", new(0, -tief / 2 - .05f, -.2f), new(2 * B + .3f, tief + .5f, 2 * T + .4f));
        // Rundholzwände: liegende Stämme, an den Ecken überkreuz
        const int n = 10; float r = H / n / 2;
        for (int i = 0; i < n; i++)
        {
            float y = .22f + r + i * 2 * r;
            foreach (int s in new[] { -1, 1 })
            {
                bool tuer = s > 0 && y < 2.15f;
                if (tuer) { N.Rohr(DUNKEL, new(-B - .25f, y, T - .2f), new(-.55f, y, T - .2f), r * 1.08f, -1, 8, true); N.Rohr(DUNKEL, new(.55f, y, T - .2f), new(B + .25f, y, T - .2f), r * 1.08f, -1, 8, true); }
                else N.Rohr(DUNKEL, new(-B - .25f, y, s * (T - .2f)), new(B + .25f, y, s * (T - .2f)), r * 1.08f, -1, 8, true);
                N.Rohr(DUNKEL, new(s * B, y + r, -T - .05f), new(s * B, y + r, T + .05f), r * 1.08f, -1, 8, true);
            }
        }
        N.Kasten(DUNKEL, new(0, H / 2 + .2f, -.0f), new(2 * B - .1f, H, 2 * T - .7f)); // Kern gegen Lichtspalten
        // Giebel aus Brettern
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 a = new(-B, H + .2f, s * (T - .12f)), b = new(B, H + .2f, s * (T - .12f)), o = new(0, F - .1f, s * (T - .12f)); var nn = new Vector3(0, 0, s);
            int i = N.Ecke(a, nn), k = N.Ecke(b, nn), l = N.Ecke(o, nn); if (s > 0) N.Dreieck(HOLZ, i, k, l); else N.Dreieck(HOLZ, i, l, k);
            int i2 = N.Ecke(a - nn * .05f, nn * -1), k2 = N.Ecke(b - nn * .05f, nn * -1), l2 = N.Ecke(o - nn * .05f, nn * -1); if (s > 0) N.Dreieck(HOLZ, i2, l2, k2); else N.Dreieck(HOLZ, i2, k2, l2);
        }
        // Dach über Wand und Veranda
        float lang = T + .5f, front = T + vorn + .3f, w = Mathf.Atan2(F - H - .2f, B) * Mathf.Rad2Deg, schraeg = Mathf.Sqrt((F - H - .2f) * (F - H - .2f) + B * B) + .75f;
        foreach (int s in new[] { -1, 1 })
        {
            N.Push(Matrix4x4.TRS(new(0, F, (front - lang) / 2), Quaternion.Euler(0, 0, -s * w), Vector3.one));
            Schindeln(N, s, schraeg, front + lang); N.Kasten(HOLZ, new(s * schraeg / 2, -.01f, 0), new(schraeg - .06f, .06f, front + lang - .1f));
            for (int i = 0; i < 6; i++) N.Kasten(DUNKEL, new(s * schraeg / 2, -.11f, -(front + lang) / 2 + .3f + i * (front + lang - .6f) / 5), new(schraeg - .1f, .14f, .10f));
            N.Pop();
        }
        N.Rohr(DUNKEL, new(0, F - .12f, -lang), new(0, F - .12f, front), .11f, -1, 8, true);
        // Veranda
        N.Kasten(HOLZ, new(0, .14f, T + vorn / 2 - .1f), new(2 * B + .4f, .08f, vorn + .1f));
        foreach (float x in new[] { -B, -1.05f, 1.05f, B }) { N.Rohr(DUNKEL, new(x, -tief - .3f, T + vorn - .2f), new(x, H + .35f, T + vorn - .2f), .10f, -1, 8); if (Mathf.Abs(x) > 2) continue; foreach (float y in new[] { .55f, 1.0f }) N.Rohr(DUNKEL, new(x, y, T + vorn - .2f), new(Mathf.Sign(x) * B, y, T + vorn - .2f), .05f, -1, 6); }
        N.Rohr(DUNKEL, new(-B - .3f, H + .35f, T + vorn - .2f), new(B + .3f, H + .35f, T + vorn - .2f), .11f, -1, 8, true);
        for (int i = 0; i < 3; i++) N.Kasten(HOLZ, new(0, -.02f - i * .2f, T + vorn + .15f + i * .28f), new(1.7f, .07f, .32f));
        foreach (int s in new[] { -1, 1 }) N.Kasten(DUNKEL, new(s * .75f, -tief / 2 - .15f, T + vorn + .3f), new(.08f, tief + .3f, .7f));
        // Tür, warm erleuchtete Fenster, Kamin, Brennholz
        N.Kasten(HOLZ, new(0, 1.22f, T - .22f), new(1.05f, 2.0f, .08f), .01f); N.Rohr("traverse", new(.38f, 1.15f, T - .14f), new(.38f, 1.32f, T - .14f), .02f, -1, 6);
        foreach (float x in new[] { -1.85f, 1.85f })
        {
            N.Kasten(DUNKEL, new(x, 1.5f, T - .05f), new(1.2f, 1.0f, .08f)); N.Kasten("huettenlicht", new(x, 1.5f, T), new(1.02f, .82f, .04f));
            N.Kasten(DUNKEL, new(x, 1.5f, T + .025f), new(.05f, .84f, .03f)); N.Kasten(DUNKEL, new(x, 1.5f, T + .025f), new(1.02f, .05f, .03f));
        }
        N.Kasten("sockelstein", new(1.7f, 3.5f, -1.0f), new(.75f, 3.3f, .75f), .04f); N.Kasten("sockelstein", new(1.7f, 5.2f, -1.0f), new(.9f, .16f, .9f), .03f);
        var z = new Zufall(17);
        for (int j = 0; j < 7; j++) for (int i = 0; i < 9; i++) N.Rohr(RINDE, new(B + .42f, .12f + j * .17f, -1.7f + i * .19f + (j % 2) * .09f), new(B + .42f + z.Z(.42f, .5f), .12f + j * .17f, -1.7f + i * .19f + (j % 2) * .09f), z.Z(.075f, .092f), -1, 7);
        for (int j = 0; j < 7; j++) for (int i = 0; i < 9; i++) Schnitt(N, new(B + .90f, .12f + j * .17f, -1.7f + i * .19f + (j % 2) * .09f), Vector3.right, .078f);
    }
    static void Schnitt(Netz N, Vector3 p, Vector3 d, float r) => N.Rohr(SCHNITT, p, p + d * .012f, r, -1, 7, true);

    /// Polter aus Fichtenstämmen, 6 m lang, zwischen eingeschlagenen Pfählen
    static void Stapel(Netz N, int nr)
    {
        var z = new Zufall(100 + nr); int unten = 7; float r = .20f, y = r - .06f;
        for (int j = 0; j < 4; j++)
        {
            for (int i = 0; i < unten - j; i++)
            {
                float x = (i - (unten - j - 1) / 2f) * r * 2.02f, d = r * z.Z(.80f, 1.02f), a = -3 + z.Z(-.18f, .18f), b = 3 + z.Z(-.18f, .18f), dx = z.Z(-.03f, .03f);
                N.Rohr(RINDE, new(x - dx, y, a), new(x + dx, y, b), d, d * .88f, 10);
                foreach (int s in new[] { -1, 1 }) N.Rohr(SCHNITT, new(s < 0 ? x - dx : x + dx, y, s < 0 ? a : b), new(s < 0 ? x - dx : x + dx, y, (s < 0 ? a : b) + s * .01f), s < 0 ? d : d * .88f, -1, 10, true);
            }
            y += r * 1.72f;
        }
        foreach (int s in new[] { -1, 1 }) foreach (float q in new[] { -2, 2f }) N.Rohr(RINDE, new(s * (unten * r + .08f), -1.2f, q), new(s * (unten * r + .16f), 1.5f, q), .06f, .05f, 8, true);
        N.Kasten("ocker", new(.1f, y - r * 1.1f, 3.02f), new(.18f, .10f, .03f)); // Marke am Kopf
    }

    /// Bohlensteg in Weltmaßen um den Ursprung mitte: Bretter quer, zwei Längsbalken, Pfosten in den Grund, Handlauf auf einer Seite
    public static void Steg(Netz N, List<Vector3> l, Vector3 mitte, System.Func<float, float, float> boden, int keim)
    {
        var z = new Zufall(keim); const float B = .72f; float rest = 0;
        for (int i = 0; i + 1 < l.Count; i++)
        {
            Vector3 a = l[i] - mitte, b = l[i + 1] - mitte, d = (b - a).normalized; float lang = Vector3.Distance(a, b); var seit = Vector3.Cross(Vector3.up, d).normalized; var hoch = Vector3.Cross(d, seit);
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, neig = -Mathf.Asin(d.y) * Mathf.Rad2Deg;
            for (float s = rest; s < lang; s += .19f)
            {
                if (z.Ja(.03f)) { rest = s + .19f - lang; continue; } // hier und da fehlt ein Brett
                N.Push(Matrix4x4.TRS(a + d * s, Quaternion.Euler(neig, yaw + z.Z(-1.6f, 1.6f), z.Z(-1.2f, 1.2f)), Vector3.one));
                N.versatz = new(z.Z(0, 3), z.Z(0, 3)); N.Kasten(HOLZ, new(z.Z(-.04f, .04f), -.02f, 0), new(2 * B, .04f, .165f), .006f); N.versatz = default; N.Pop(); rest = s + .19f - lang;
            }
            foreach (int q in new[] { -1, 1 }) N.Rohr(DUNKEL, a + seit * (q * .5f) - hoch * .11f, b + seit * (q * .5f) - hoch * .11f, .06f, -1, 6);
            foreach (int q in new[] { -1, 1 })
            {
                var p = a + seit * (q * (B + .02f)); float unten = boden(p.x + mitte.x, p.z + mitte.z) - mitte.y - .6f; bool lauf = q > 0;
                N.Rohr(DUNKEL, new(p.x, unten, p.z), new(p.x, p.y + (lauf ? 1.0f : .10f), p.z), .055f, -1, 7, true);
                if (lauf) N.Rohr(DUNKEL, p + Vector3.up * .96f, b + seit * (q * (B + .02f)) + Vector3.up * .96f, .04f, -1, 6);
            }
        }
    }

    /// Rot-weißes Absperrband an Pflöcken, zwei Lagen dicht übereinander, dazwischen durchhängend
    public static void Band(Netz N, List<Vector3> l, Vector3 mitte, int keim)
    {
        var z = new Zufall(keim); var kopf = new List<Vector3>();
        foreach (var p in l) { var q = p - mitte; var o = q + new Vector3(z.Z(-.07f, .07f), 1.02f, z.Z(-.07f, .07f)); N.Rohr(HOLZ, q + Vector3.down * .35f, o + Vector3.up * .06f, .028f, .024f, 6, true); kopf.Add(o); }
        for (int i = 0; i + 1 < l.Count; i++)
        {
            Vector3 a = kopf[i], b = kopf[i + 1]; float lang = Vector3.Distance(a, b), haengt = z.Z(.06f, .20f), dreh = z.Z(-.5f, .5f); const int n = 14; var seit = Vector3.Cross(Vector3.up, b - a).normalized;
            Vector3 P(int k, float y) { float t = k / (float)n; var m = a + (b - a) * t; float v = dreh * Mathf.Sin(t * Mathf.PI); return m + Vector3.up * (y * Mathf.Cos(v) - haengt * 4 * t * (1 - t) - .08f) + seit * (y * Mathf.Sin(v) + .03f * Mathf.Sin(t * 19 + i)); }
            for (int k = 0; k < n; k++) foreach (int s in new[] { 1, -1 }) N.Flaeche(k % 2 == 0 ? "band_rot" : "band_weiss", P(k, 0) + seit * (.002f * s), P(k, .075f) + seit * (.002f * s), P(k + 1, .075f) + seit * (.002f * s), P(k + 1, 0) + seit * (.002f * s), seit * s);
        }
    }
}
